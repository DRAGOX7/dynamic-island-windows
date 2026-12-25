using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Controls;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Doodle look: ink on white paper, drawn by hand. A thick uneven line runs round the island, the cover sits in a crooked frame and
    /// the play button is a crooked black block. While music plays, and for a moment when the island opens or a message comes, the lines
    /// are drawn again four times a second, each time a little differently, as in a hand-drawn film. Otherwise nothing moves.
    /// It is the one look on light paper, so every colour comes from <see cref="Tones"/>.
    /// </summary>
    public partial class MainWindow
    {
        const double DoodleEvery = 0.25, DoodleAfter = 1.4; // seconds between two drawings, and how long it lives after something happened
        static readonly FontFamily Hand = new("Ink Free, Segoe UI Variable Display, Segoe UI");
        FontFamily _display;
        double _doodleLeft, _doodleDue;
        int _doodleTurn, _doodleDrawn;                // which drawing, and how many there were: for the tests
        (Geometry shape, int turn, bool home) _doodleFor;

        bool DoodleOn => _settings.Look == "doodle";
        bool DoodleFree => DoodleOn && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

        void InitDoodle() => _display = (FontFamily)Application.Current.Resources["Display"];

        /// <summary>After a look was chosen: handwriting and crooked frames, or what was there before.</summary>
        void ApplyDoodle()
        {
            bool on = DoodleOn;
            _doodleLeft = 0;
            _doodleTurn = 0;
            _doodleFor = (null, -1, false); // nothing is drawn yet for this look, not even an empty island
            var family = on ? Hand : _display;
            if (!Equals(Application.Current.Resources["Display"], family)) Application.Current.Resources["Display"] = family;

            // The cover is cut with scissors instead of having round corners.
            CoverBox.CornerRadius = EArt.CornerRadius = new CornerRadius(on ? 0 : 16);
            if (on) CoverBox.Background = Brushes.Transparent; else CoverBox.SetResourceReference(Border.BackgroundProperty, "Raised");
            if (on)
            {
                BtnPlay.Foreground = Tones.Of("OnPicked");
                MessageTitle.FontFamily = MessageApp.FontFamily = Hand;
                MessageApp.Foreground = Tones.Of("OnPicked");
                MessageApp.Background = InkTag;
                MessageApp.Padding = new Thickness(8, 1, 8, 2);
            }
            else if (MessageApp.Background != null)
            {
                BtnPlay.ClearValue(Control.ForegroundProperty);
                if (NeonOn) BtnPlay.Foreground = _neonCyan.Ink;
                MessageTitle.ClearValue(TextBlock.FontFamilyProperty);
                MessageApp.ClearValue(TextBlock.FontFamilyProperty);
                MessageApp.SetResourceReference(TextBlock.ForegroundProperty, "Secondary");
                MessageApp.Background = null;
                MessageApp.Padding = default;
            }
            DrawDoodles();
            ShapeDoodle();
            Redraw(ContentHost);
        }

        /// <summary>The sliders and the battery draw themselves, so they have to be told that the colours are others now.</summary>
        static void Redraw(DependencyObject from)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                var child = VisualTreeHelper.GetChild(from, i);
                if (child is PillSlider or BatteryIcon) ((UIElement)child).InvalidateVisual();
                else Redraw(child);
            }
        }

        /// <summary>A black label, cut a little crooked. It is stretched to the words on it.</summary>
        static readonly Brush InkTag = CrookedTag();
        static Brush CrookedTag()
        {
            var b = new DrawingBrush(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x0A, 0x0A, 0x0A)), null, Geometry.Parse("M0,2 L60,0 L98,1.5 L100,19 L55,20 L2,18.5 Z"))) { Stretch = Stretch.Fill };
            b.Freeze();
            return b;
        }

        /// <summary>White, but grey at the very top: where the open island widens into the edge of the screen, beside the band behind the tabs.</summary>
        static readonly Brush GreyTop = MakeGreyTop();
        static Brush MakeGreyTop()
        {
            var band = Color.FromRgb(0xDC, 0xDC, 0xD9);
            var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, EndPoint = new Point(0, 100) };
            foreach (var (c, at) in new[] { (band, 0), (band, 0.24), (Colors.White, 0.24), (Colors.White, 1) }) b.GradientStops.Add(new GradientStop(c, at));
            b.Freeze();
            return b;
        }

        /// <summary>A hand that is never quite steady: slow drift, with a finer tremble on it. About one either way.</summary>
        static double Shaky(double d, int turn) => 0.55 * Math.Sin(d * 0.043 + turn * 2.4) + 0.33 * Math.Sin(d * 0.127 + turn * 4.1 + 1.3) + 0.18 * Math.Sin(d * 0.37 + turn * 1.7 + 0.4);

        /// <summary>The ink line round the island, with a heavier stroke below. Drawn again when the island changes shape or the hand moves.</summary>
        void ShapeDoodle()
        {
            bool line = Thin(_mode) || _h.Value <= 8, show = DoodleOn && !line && !_hiddenForFullscreen;
            if (DoodleOn)
            {
                // As a thin line there is no room for an outline: white alone would be lost over a white window.
                Brush paper = line ? Tones.Of("Dash") : _mode == Mode.Expanded && !Floating && !Searching ? GreyTop : Tones.Of("Page");
                if (IslandShape.Fill != paper) IslandShape.Fill = paper;
            }
            var key = (show ? IslandShape.Data : null, _doodleTurn, _mode == Mode.Expanded && _tabPanel == HomeTab);
            if (key == _doodleFor) return;
            _doodleFor = key;
            if (!show || Outline(whole: true) is not { Count: > 0 } loops) { DoodleEdge.Data = DoodleDashes.Data = null; return; }
            _doodleDrawn++;

            var edge = loops[0];
            double big = Math.Clamp((_h.Value - 40) / 120, 0, 1);
            int n = Math.Max(12, (int)(edge.Length / 5));
            var outside = new Point[n + 1];
            var inside = new Point[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double d = edge.Length * i / n, phase = d;
                if (!edge.Open) { double seam = Math.Min(d, edge.Length - d); phase = edge.Length / 2 - seam; } // the ends meet
                var (pt, normal) = edge.At(edge.Open ? d : d % edge.Length);
                double below = Math.Max(0, normal.Y);
                outside[i] = pt + normal * (0.8 + 0.5 * big + 0.45 * Shaky(phase, _doodleTurn) + below * (1.2 + 2.2 * big));
                inside[i] = pt - normal * (1.1 + 0.7 * big + 0.4 * Shaky(phase * 1.3 + 50, _doodleTurn + 1));
            }
            var g = new StreamGeometry { FillRule = FillRule.EvenOdd };
            using (var c = g.Open())
            {
                c.BeginFigure(outside[0], true, true);
                c.PolyLineTo(outside, false, false);
                if (!edge.Open) c.BeginFigure(inside[^1], true, true);
                Array.Reverse(inside);
                c.PolyLineTo(inside, false, false);
            }
            g.Freeze();
            DoodleEdge.Data = g;
            DoodleDashes.Data = Dashes();
        }

        /// <summary>A few quick dashes in the lower corners of the music page.</summary>
        Geometry Dashes()
        {
            if (!_doodleFor.home || _h.Value < 150) return null;
            double left = WinW / 2 - _w.Value / 2 + 10, right = WinW / 2 + _w.Value / 2 - 10, foot = _top.Value + _h.Value - 9;
            var g = new StreamGeometry();
            using (var c = g.Open())
                foreach (var (x, inward) in new[] { (left, 1), (right, -1) })
                {
                    double S(double k) => 0.7 * Shaky(k * 31 + x, _doodleTurn);
                    void Dash(double x0, double y0, double x1, double y1, double k)
                    {
                        c.BeginFigure(new Point(x0 + S(k), y0 + S(k + 1)), false, false);
                        c.LineTo(new Point(x1 + S(k + 2), y1 + S(k + 3)), true, true);
                    }
                    Dash(x, foot - 62, x, foot - 50, 1);
                    Dash(x, foot - 43, x, foot - 29, 5);
                    Dash(x + inward * 1.5, foot - 21, x + inward * 7, foot - 10, 9);
                    Dash(x + inward * 15, foot - 3.5, x + inward * 28, foot - 2, 13);
                    Dash(x + inward * 36, foot - 2, x + inward * 47, foot - 2.5, 17);
                }
            g.Freeze();
            return g;
        }

        /// <summary>The cover's frame, torn a little at the top, and the block behind the play button.</summary>
        void DrawDoodles()
        {
            if (!DoodleOn) { DoodleCover.Data = DoodlePlay.Data = null; EArt.Clip = null; return; }
            Geometry Crooked(double shake, params (double x, double y)[] at)
            {
                var g = new StreamGeometry();
                using (var c = g.Open())
                    for (int i = 0; i < at.Length; i++)
                    {
                        var p = new Point(at[i].x + shake * Shaky(i * 71, _doodleTurn), at[i].y + shake * Shaky(i * 71 + 33, _doodleTurn + 2));
                        if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true);
                    }
                g.Freeze();
                return g;
            }
            EArt.Clip = DoodleCover.Data = Crooked(1.1, (2, 5), (43, 2.5), (48, 8), (55, 2), (102, 1), (101, 52), (103, 101), (50, 100), (1.5, 103), (3, 55));
            DoodlePlay.Data = Crooked(1.2, (-6, 5), (46, 0.5), (48, 22), (45, 44), (-3, 46));
        }

        /// <summary>When the island opens and when a message comes, the hand moves for a moment.</summary>
        void DoodleModeChange(Mode from, Mode to)
        {
            if (to == from || !DoodleFree) return;
            if (to is not (Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question)) return;
            _doodleLeft = DoodleAfter;
            StartRendering();
        }

        /// <summary>Once per frame. Returns false when the drawing rests.</summary>
        bool StepDoodle(double dt)
        {
            if (!DoodleOn) { if (DoodleEdge.Data != null) ShapeDoodle(); return false; }
            bool free = DoodleFree, music = free && _media is { IsPlaying: true } && BarsVisible;
            if (_doodleLeft > 0) _doodleLeft -= dt;
            bool alive = music || free && _doodleLeft > 0;
            if (alive && (_doodleDue += dt) >= DoodleEvery)
            {
                _doodleDue = 0;
                _doodleTurn = (_doodleTurn + 1) % 5;
                if (_expanded) DrawDoodles();
            }
            ShapeDoodle();
            return alive;
        }
    }
}
