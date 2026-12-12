using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using DynamicIsland.Interop;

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
    /// Reserve space: the island registers as a top app bar, so maximized windows start below it.
    /// </summary>
    public partial class MainWindow
    {
        const double GhostOpacity = 0.12;
        const int EdgeDwellMs = 180;

        DispatcherTimer _ghostPoll;
        bool _clickThrough, _ghosted, _appBelow, _dragFromOutside, _lButtonWasDown, _openedFromEdge;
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
            else { _ghostPoll.Stop(); _appBelow = false; SetGhost(false); SetClickThrough(false); }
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

        void ReleaseAppBar() { try { _appBar?.Release(); } catch { } }

        double Dpi => VisualTreeHelper.GetDpi(this).DpiScaleX;

        /// <summary>The island's current outline on screen, in physical pixels.</summary>
        Int32Rect IslandRectPx()
        {
            double s = Dpi;
            double w = Math.Max(_w.Value, 0), h = Math.Max(_h.Value, 0);
            double left = Left + (WinW - w) / 2, top = Top + IslandTop;
            return new Int32Rect((int)(left * s), (int)(top * s), (int)(w * s), (int)(h * s));
        }

        static bool Inside(Int32Rect r, Native.POINT p, int pad = 0) =>
            p.X >= r.X - pad && p.X < r.X + r.Width + pad && p.Y >= r.Y - pad && p.Y < r.Y + r.Height + pad;

        /// <summary>Called on the 200 ms tick: is a real app window under the island right now?</summary>
        void TickGhost()
        {
            if (!_settings.GhostOverApps || _hwnd == IntPtr.Zero) return;
            var r = IslandRectPx();
            int midY = r.Y + r.Height / 2;
            _appBelow = Native.IsAppWindowBelow(_hwnd, r.X + 6, midY)
                     || Native.IsAppWindowBelow(_hwnd, r.X + r.Width / 2, midY)
                     || Native.IsAppWindowBelow(_hwnd, r.X + r.Width - 6, midY);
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
            if (_bubbleTab != null && !_expanded) r.Width += (int)((BubbleGap + Bubble.Width) * Dpi);
            bool inside = Inside(r, p);
            bool down = LeftButtonDown;

            // A drag that started outside the island (a file from Explorer) must be able to land on it.
            if (down && !_lButtonWasDown) _dragFromOutside = !inside;
            if (!down) _dragFromOutside = false;
            _lButtonWasDown = down;

            bool canGhost = _settings.GhostOverApps && !_expanded && !_hiddenForFullscreen && !_typing
                            && !Asking && _appBelow && !(_dragFromOutside && down);

            SetClickThrough(canGhost);
            SetGhost(canGhost && inside);

            // Open from the top edge: the one place a click-through island can still be reached by pointer.
            bool atEdge = canGhost && !down && p.Y <= ScreenTopPx() + 1 && p.X >= r.X && p.X < r.X + r.Width;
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

        static readonly string FakeCursorFile = Environment.GetEnvironmentVariable("DI_TEST_CURSOR");

        /// <summary>The pointer position, or "x,y" from a file in tests so they never move the real mouse.</summary>
        static bool ReadCursor(out Native.POINT p)
        {
            if (string.IsNullOrEmpty(FakeCursorFile)) return Native.GetCursorPos(out p);
            p = default;
            try
            {
                var xy = System.IO.File.ReadAllText(FakeCursorFile).Split(',');
                p = new Native.POINT { X = int.Parse(xy[0]), Y = int.Parse(xy[1]) };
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
            ContentHost.BeginAnimation(OpacityProperty, anim);
            if (_bubbleTab != null) Bubble.BeginAnimation(OpacityProperty, anim);
        }
    }
}
