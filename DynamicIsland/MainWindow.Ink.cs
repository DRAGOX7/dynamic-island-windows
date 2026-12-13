using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Ink look. The island stays black and a living liquid sits on its edge: it drips, holds the cover, and takes hold of the pointer
    /// when that leaves. It moves while the island is open or the pointer is near, and comes to rest when nobody does anything with it.
    /// </summary>
    public partial class MainWindow
    {
        readonly Ink _ink = new();
        DispatcherTimer _inkWatch;
        double _inkDue, _inkUntil, _inkMoved;  // since the last picture; how long it stays awake; when the pointer last moved
        double _inkSpent;                      // how long the pictures took, and how many there were: for the tests
        int _inkDrawn;
        Point _inkPointer, _inkLooked;
        double _inkBye;                        // until when it stays dark, after the ropes broke
        (double, double, double, double, double) _inkLast; // how the island lay when the ink came to rest
        bool _inkOut, _ghostable, _inkCalm;
        (Mode, FrameworkElement, bool, bool, int, int, double) _inkSeen;

        bool InkOn => _settings.Look == "ink";
        /// <summary>The ropes have hold of the pointer. The island stays open until they break or slide back.</summary>
        bool InkHolds => InkOn && _inkOut && _rendering && !ReducedMotion && _ink.Holding;

        bool InkOpen => _mode is Mode.Expanded or Mode.Approve or Mode.Question or Mode.Prompter or Mode.Alert;

        void InitInk()
        {
            // While everything rests, only this looks whether the pointer comes near.
            _inkWatch = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(100) };
            _inkWatch.Tick += (_, _) =>
            {
                if (_hiddenForFullscreen || InkPointer() is not { } p || p == _inkLooked) return;
                _inkLooked = p;
                InkClicks();
                if (!_rendering && !_ghostable && (p - _inkPointer).Length > 1.5 && InkNear(p)) WakeInk(1.5);
            };
            Root.PreviewMouseDown += (_, e) => { if (InkOn && !ReducedMotion) { _ink.Touch(e.GetPosition(Root)); WakeInk(2); } };
        }

        /// <summary>Called after every change of state.</summary>
        void UpdateInk()
        {
            if (_inkWatch == null) return;
            if (!InkOn)
            {
                if (!_inkOut) return;
                _inkOut = false;
                _inkWatch.Stop();
                InkPicture.Source = null;
                InkDusk.Opacity = 0; InkDusk.Visibility = Visibility.Collapsed;
                _ink.Reset();
                if (!_settings.GhostOverApps) SetClickThrough(false);
                return;
            }
            if (!_inkOut) { _inkOut = true; _inkSeen = default; _ink.Reset(); _inkWatch.Start(); }
            var now = (_mode, _tabPanel, Thin(_mode), Floating, _settings.ClosedSize, _motion, Dpi);
            if (now == _inkSeen) return; // asked many times a minute
            _inkSeen = now;
            WakeInk(InkOpen ? 9 : 1.2);
        }

        void WakeInk(double seconds)
        {
            _inkUntil = Math.Max(_inkUntil, _clock.Elapsed.TotalSeconds + seconds);
            _inkCalm = false;
            StartRendering();
        }

        /// <summary>The pointer in the window's own units.</summary>
        Point? InkPointer() => ReadCursor(out var p) ? new Point(p.X / Dpi - Left, p.Y / Dpi - Top) : null;

        bool InkNear(Point p)
        {
            double far = InkOpen ? 150 : 62, half = _w.Value / 2;
            return Math.Abs(p.X - WinW / 2) < half + far && p.Y < _top.Value + _h.Value + far;
        }

        /// <summary>Whether the pointer is over ink beside the island. A click there belongs to the window below.</summary>
        bool InkUnderPointer()
        {
            if (!InkOn || Mouse.Captured != null || InkPointer() is not { } p || !InkNear(p)) return false;
            double half = _w.Value / 2 + 1, right = half + (_bubbleTab != null ? BubbleGap + Bubble.Width : 0), x = p.X - WinW / 2, low = _top.Value + _h.Value;
            if (x >= -half && x <= right && p.Y >= _top.Value - 1 && p.Y <= low + 1) return false;
            return !(_hang.Value > 0.01 && Math.Abs(x) <= _hangW / 2 + 1 && p.Y <= low + ThreadLength + _hangH.Value + 1);
        }

        void InkClicks() { if (!_settings.GhostOverApps) SetClickThrough(InkUnderPointer()); else PollGhost(); }

        /// <summary>Once per frame. Returns false when the ink has come to rest.</summary>
        bool StepInk(double dt)
        {
            if (!InkOn || !_inkOut || _hiddenForFullscreen) return false;
            double now = _clock.Elapsed.TotalSeconds;
            bool rest = now > _inkUntil;
            // Smooth while something happens, half as often while it only drips.
            bool shape = !_w.IsSettled || !_h.IsSettled || !_top.IsSettled || !_hang.IsSettled || !_hangH.IsSettled, busy = now - _inkMoved < 1.2;
            _inkDue += dt;
            // It must never be behind the island's own outline.
            if (!shape && _inkDue < (busy ? 0.012 : 0.028)) return true;
            double step = Math.Min(_inkDue, 0.05);
            _inkDue = 0;

            Point? pointer = ReducedMotion ? null : InkPointer();
            if (pointer is { } p)
            {
                bool near = InkNear(p) && !_ghostable;
                if ((p - _inkPointer).Length > 0.8 && near) { _inkMoved = now; _inkUntil = Math.Max(_inkUntil, now + (InkOpen ? 9 : 1.2)); rest = false; }
                _inkPointer = p;
                if (!near) pointer = null;
                InkClicks();
            }

            // The sound bars keep the frames coming while music plays. Ink that lies still is not drawn again for them.
            var lies = (_w.Value, _top.Value + _h.Value, _r.Value, _hang.Value, Dpi);
            if (_inkCalm && rest && lies == _inkLast) return false;

            double wide = Math.Max(0, _w.Value), low = _top.Value + Math.Max(0, _h.Value);
            var s = new Ink.Scene
            {
                X0 = (WinW - wide) / 2, X1 = (WinW + wide) / 2, Top = _top.Value, Low = low, Radius = Math.Max(1, _r.Value),
                Floating = Floating, Open = InkOpen, Line = Thin(_mode), Alive = !rest, Still = ReducedMotion, Pointer = pointer,
                Patience = 1.1 + _settings.CloseDelay * 0.004, Message = Rect.Empty, Cover = InkCover(), Hang = _hang.Value, HangSpeed = _hang.Velocity,
                Beat = InkOpen && _media.IsPlaying ? Math.Clamp((_barLevels[0] + _barLevels[1]) / 2, 0, 1) : 0,
            };
            if (_hang.Value > 0.01)
            {
                double k = Math.Clamp(_hang.Value, 0, 1), w = 40 + (_hangW - 40) * k, h = 14 + (_hangH.Value - 14) * k;
                s.Message = new Rect(WinW / 2 - w / 2, low - h + (ThreadLength + h) * _hang.Value, w, h);
            }

            long started = Stopwatch.GetTimestamp();
            bool moving = _ink.Step(step, s);
            if (_ink.Snapped)
            {
                // That was the goodbye: close at once, unless the pointer is back or the island was not going to close.
                _ink.Snapped = false;
                if (_hoverClose.IsEnabled) { _inkBye = now + 0.4; Dispatcher.BeginInvoke(DispatcherPriority.Input, CloseIfLeft); }
            }
            InkDim(_ink.Holding ? _ink.Strain : now < _inkBye && !Root.IsMouseOver ? 1 : 0);
            double scale = Dpi;
            int pw = (int)Math.Ceiling(WinW * scale), ph = (int)Math.Ceiling(Math.Max(WinH, Height) * scale);
            if (InkPicture.Source is not WriteableBitmap pic || pic.PixelWidth != pw || pic.PixelHeight < ph)
            {
                InkPicture.Source = pic = new WriteableBitmap(pw, ph, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null);
                _ink.Renew();
            }
            _ink.Draw(pic, scale);
            _inkSpent += Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            _inkDrawn++;
            _inkCalm = rest && !moving && InkDusk.Opacity == 0;
            _inkLast = lies;
            return moving || InkDusk.Opacity > 0 || (!rest && !ReducedMotion);
        }

        /// <summary>The page goes darker as the ropes give way: this is how you see that it is about to close.</summary>
        void InkDim(double strain)
        {
            double k = Math.Clamp((strain - 0.58) / 0.42, 0, 1), want = 0.66 * k * k * (3 - 2 * k), now = InkDusk.Opacity;
            if (now == want) return;
            now += (want - now) * 0.35;
            InkDusk.Opacity = Math.Abs(now - want) < 0.01 ? want : now;
            InkDusk.Visibility = InkDusk.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Where the cover is, while the music page shows one.</summary>
        Rect InkCover()
        {
            if (_mode != Mode.Expanded || _tabPanel != HomeTab || EArt.ActualWidth < 60 || !MusicView.IsVisible || Editing) return Rect.Empty;
            // Without the page's own little zoom on the way in, or the fingers would shake with it.
            double x = 0, y = 0;
            for (DependencyObject e = EArt; e is Visual v && e != Root; e = VisualTreeHelper.GetParent(e)) { var o = VisualTreeHelper.GetOffset(v); x += o.X; y += o.Y; }
            return new Rect(x, y, EArt.ActualWidth, EArt.ActualHeight);
        }
    }
}
