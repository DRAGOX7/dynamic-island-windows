using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Keeps the island from getting in the way of whatever is underneath it (browser tabs, title bars).
    ///
    /// Ghost mode: when an app window sits under the compact island, the island lets every click fall
    /// through to it, and fades almost away while the pointer is over it, so you can see and click the
    /// tab beneath. To open the island there, push the pointer against the top edge of the screen for a
    /// moment (or press Ctrl+Alt+I). Over the bare desktop it behaves as before.
    ///
    /// Thin line (the usual choice): while a window is under it, the closed island is only a line at the very top, so
    /// tabs stay in view. It grows when there is something to tell you. Pointing at the line opens the island.
    ///
    /// Reserve space: the island registers as a top app bar, so maximized windows start below it.
    /// </summary>
    public partial class MainWindow
    {
        const double GhostOpacity = 0.12;
        const int EdgeDwellMs = 180;

        DispatcherTimer _ghostPoll;
        bool _clickThrough, _ghosted, _appBelow, _dragFromOutside, _dragFromAfar, _lButtonWasDown, _openedFromEdge;
        DateTime? _edgeSince;
        AppBar _appBar;

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        static bool LeftButtonDown => (GetAsyncKeyState(GetSystemMetricsSwapped() ? 0x02 : 0x01) & 0x8000) != 0;
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        static bool GetSystemMetricsSwapped() => GetSystemMetrics(23 /* SM_SWAPBUTTON */) != 0;

        void InitGhost()
        {
            // 25 Hz cursor poll: one GetCursorPos and a rectangle test, so it costs next to nothing.
            _ghostPoll = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(40) };
            _ghostPoll.Tick += (_, _) => PollGhost();
            ApplyGhostSetting();
            ApplyReserveSetting();
        }

        void ApplyGhostSetting()
        {
            if (_settings.GhostOverApps) _ghostPoll.Start();
            else { _ghostPoll.Stop(); _appBelow = _ghostable = false; SetGhost(false); SetClickThrough(false); }
            UpdateThin();
        }

        void ApplyReserveSetting()
        {
            if (_hwnd == IntPtr.Zero) return;
            if (_settings.ReserveTop)
            {
                _appBar ??= new AppBar(_hwnd);
                double dip = (Floating ? 48 : 33) + (_settings.ClosedSize == 2 ? 6 : 0); // tallest compact island plus a hair of breathing room
                if (ChosenScreen() is { } screen) _appBar.Reserve((int)Math.Ceiling(dip * Dpi), screen.Area);
            }
            else _appBar?.Release();
        }

        // ------------------------------------------------------------------ the thin line

        const double LineWidth = 132, LineHeight = 6, LineTop = 2;
        // Solid: the see-through orange turns to mud over the grey line.
        static readonly Brush AgentLine = new SolidColorBrush(Color.FromRgb(0xA8, 0x68, 0x10));
        bool _thin, _agentWaited;
        int _belowTicks;
        DateTime _grownUntil;

        /// <summary>Only what can wait becomes a line. Anything that has news keeps its full size.</summary>
        bool Thin(Mode m) => _thin && m is (Mode.Idle or Mode.Music or Mode.Timer or Mode.Agent or Mode.Download or Mode.Job);

        void UpdateThin()
        {
            _belowTicks = _appBelow ? _belowTicks + 1 : 0;
            // Two looks in a row, so switching between windows doesn't make it twitch.
            bool thin = _settings.GhostOverApps && _settings.ThinLine && (_thin ? _appBelow : _belowTicks >= 2)
                        && DateTime.Now >= _grownUntil && !BeingHandedSomething();
            if (thin == _thin) return;
            bool was = Thin(_mode);
            _thin = thin;
            if (Thin(_mode) != was) ApplyMode(_mode, force: true);
        }

        /// <summary>
        /// Something is being dragged to where the closed island would be: be big enough to drop it on.
        /// The press must have started elsewhere, or clicking a tab under the island would make it pop up.
        /// </summary>
        bool BeingHandedSomething() => _dragFromAfar && ReadCursor(out var p) && Inside(ClosedRectPx(), p, (int)(10 * Dpi));

        /// <summary>After every change of state: the parts that look different as a line.</summary>
        void OnLineMaybeChanged()
        {
            bool thin = Thin(_mode);
            IslandShadow.Opacity = thin ? 0.15 : Titled ? 0 : 0.4;
            if (thin) DrawLine();
            StyleBubble();
            if (_bubble != null) DrawBubble();
        }

        /// <summary>How far the song or the timer is, in its own colour.</summary>
        void DrawLine()
        {
            var (part, brush) = _mode switch
            {
                Mode.Music => (_media.Duration.TotalSeconds > 1 ? _media.LivePosition.TotalSeconds / _media.Duration.TotalSeconds : 1, _accent),
                Mode.Timer => (RingFraction, TimerRing.Stroke),
                Mode.Agent => (1, _agents.Primary?.State == AgentState.Waiting ? Res("Orange") : AgentLine),
                Mode.Download => (1, Res("Accent")),
                Mode.Job => (_jobs?.Current?.Fraction ?? 1, Res("Accent")),
                _ => (0d, (Brush)null),
            };
            LineFill.Visibility = brush == null ? Visibility.Collapsed : Visibility.Visible;
            if (brush == null) return;
            LineFill.Background = brush;
            LineFill.Width = Math.Max(3, (LineWidth - 8) * Math.Clamp(part, 0, 1));
        }

        /// <summary>A coding agent that starts waiting for you shows itself in full for a moment, then goes back to a line.</summary>
        void NoticeAgentWaiting()
        {
            bool waiting = _agents?.Primary?.State == AgentState.Waiting;
            if (waiting && !_agentWaited) { _grownUntil = DateTime.Now.AddSeconds(5); UpdateThin(); }
            _agentWaited = waiting;
        }

        void ReleaseAppBar() { try { _appBar?.Release(); } catch { } }

        double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

        /// <summary>The island's current outline on screen, in physical pixels.</summary>
        Int32Rect IslandRectPx()
        {
            double s = Dpi;
            double w = Math.Max(_w.Value, 0), h = Math.Max(_h.Value, 0);
            double left = Left + (WinW - w) / 2, top = Top + _top.Value;
            return new Int32Rect((int)(left * s), (int)(top * s), (int)(w * s), (int)(h * s));
        }

        /// <summary>Where the closed island is at its full size. Measuring the line itself would make it grow and shrink in turns.</summary>
        Int32Rect ClosedRectPx()
        {
            var (w, h) = FullSize(_mode is Mode.Music or Mode.Timer or Mode.Agent or Mode.Download or Mode.Job ? _mode : Mode.Idle);
            double s = Dpi;
            return new Int32Rect((int)((Left + (WinW - w) / 2) * s), (int)((Top + IslandTop) * s), (int)(w * s), (int)(h * s));
        }

        static bool Inside(Int32Rect r, Native.POINT p, int pad = 0) =>
            p.X >= r.X - pad && p.X < r.X + r.Width + pad && p.Y >= r.Y - pad && p.Y < r.Y + r.Height + pad;

        /// <summary>Called on the 200 ms tick: is a real app window under the island right now?</summary>
        void TickGhost()
        {
            if (!_settings.GhostOverApps || _hwnd == IntPtr.Zero) return;
            var r = ClosedRectPx();
            int midY = r.Y + r.Height / 2;
            _appBelow = Native.IsAppWindowBelow(_hwnd, r.X + 6, midY)
                     || Native.IsAppWindowBelow(_hwnd, r.X + r.Width / 2, midY)
                     || Native.IsAppWindowBelow(_hwnd, r.X + r.Width - 6, midY);
            UpdateThin();
            PollGhost();
        }

        void PollGhost()
        {
            if (!ReadCursor(out var p)) return;
            var r = IslandRectPx();

            // Opened from the edge, then flicked away before the island ever saw the mouse enter:
            // there is no MouseLeave to close it, so do it here.
            if (!_expanded) _openedFromEdge = false;
            else if (_openedFromEdge)
            {
                if (Root.IsMouseOver) _openedFromEdge = false; // normal hover handling takes over
                else if (Inside(r, p, (int)(14 * Dpi))) _hoverClose.Stop();
                else if (!_hoverClose.IsEnabled) _hoverClose.Start();
            }
            // The second bubble sits to the right and counts as part of the island.
            bool line = Thin(_mode);
            if (_bubbleTab != null && !_expanded && !line) r.Width += (int)((BubbleGap + Bubble.Width) * Dpi);
            bool inside = Inside(r, p);
            bool down = string.IsNullOrEmpty(FakeCursorFile) ? LeftButtonDown : _fakeDown;

            // A drag that started outside the island (a file from Explorer) must be able to land on it.
            if (down && !_lButtonWasDown)
            {
                _dragFromOutside = !inside;
                _dragFromAfar = !Inside(ClosedRectPx(), p, (int)(10 * Dpi));
            }
            if (!down) _dragFromOutside = _dragFromAfar = false;
            _lButtonWasDown = down;

            bool canGhost = _settings.GhostOverApps && !_expanded && !_hiddenForFullscreen && !_typing
                            && !Asking && _appBelow && !(_dragFromOutside && down);

            _ghostable = canGhost;
            SetClickThrough(canGhost || InkUnderPointer());
            SetGhost(canGhost && inside && !line); // the line is thin enough to see around

            // Open from the top edge: the one place a click-through island can still be reached by pointer.
            bool atEdge = canGhost && !down && p.Y <= (line ? r.Y + r.Height : ScreenTopPx() + 1) && p.X >= r.X && p.X < r.X + r.Width;
            if (atEdge)
            {
                _edgeSince ??= DateTime.Now;
                if ((DateTime.Now - _edgeSince.Value).TotalMilliseconds >= EdgeDwellMs)
                {
                    _edgeSince = null;
                    App.Trace("Ghost: opened from top edge");
                    SetGhost(false);
                    SetClickThrough(false);
                    _openedByShortcut = false;
                    _openedFromEdge = true;
                    Expand();
                }
            }
            else _edgeSince = null;
        }

        int ScreenTopPx() => (int)(Top * Dpi);

        static bool _fakeDown;
        static readonly string FakeCursorFile = Environment.GetEnvironmentVariable("DI_TEST_CURSOR");

        /// <summary>The pointer position, or "x,y" (and "x,y,down") from a file in tests so they never move the real mouse.</summary>
        static bool ReadCursor(out Native.POINT p)
        {
            if (string.IsNullOrEmpty(FakeCursorFile)) return Native.GetCursorPos(out p);
            p = default;
            try
            {
                var xy = System.IO.File.ReadAllText(FakeCursorFile).Split(',');
                p = new Native.POINT { X = int.Parse(xy[0]), Y = int.Parse(xy[1]) };
                _fakeDown = xy.Length > 2;
                return true;
            }
            catch { return false; }
        }

        void SetClickThrough(bool on)
        {
            if (on == _clickThrough || _hwnd == IntPtr.Zero) return;
            _clickThrough = on;
            if (on) _hoverOpen.Stop();
            Native.SetClickThrough(_hwnd, on);
            App.Trace($"Ghost: click-through {on}");
        }

        void SetGhost(bool on)
        {
            if (on == _ghosted) return;
            _ghosted = on;
            var dur = TimeSpan.FromMilliseconds(on ? 140 : 220);
            var anim = new DoubleAnimation(on ? GhostOpacity : 1, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            // Opacity on the shape and content, not Root, so the full-screen hide (which animates Root) stays independent.
            IslandShape.BeginAnimation(OpacityProperty, anim);
            FadeGlass(on ? GhostOpacity : 1, dur.TotalMilliseconds);
            ContentHost.BeginAnimation(OpacityProperty, anim);
            InkLayer.BeginAnimation(OpacityProperty, anim);
            SketchLayer.BeginAnimation(OpacityProperty, anim);
            NeonLayer.BeginAnimation(OpacityProperty, anim);
            DoodleLayer.BeginAnimation(OpacityProperty, anim);
            RetroShade.BeginAnimation(OpacityProperty, anim);
            WindowLayer.BeginAnimation(OpacityProperty, anim);
            RetroEdge.BeginAnimation(OpacityProperty, anim);
            ColonyLayer.BeginAnimation(OpacityProperty, anim);
            if (_bubbleTab != null) Bubble.BeginAnimation(OpacityProperty, anim);
        }
    }
}
