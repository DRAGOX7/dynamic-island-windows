using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Ink look. The island stays black, and wet pieces sit at its corners and go wherever they go: they stretch while it moves and
    /// are still pictures once it rests. Messages pull out of the closed island like a drop.
    /// </summary>
    public partial class MainWindow
    {
        Dictionary<Ink.Piece, Image> _ink;
        (double scale, bool floating, int size) _inkPainted;
        int _inkTurn;
        bool? _inkLarge; // which set is out: the open island's, the closed one's, or none

        bool InkOn => _settings.Look == "ink";

        void InitInk()
        {
            _ink = new();
            foreach (Ink.Piece p in Enum.GetValues<Ink.Piece>())
            {
                var (w, h, x, y) = Ink.Frame(p);
                var image = p == Ink.Piece.Grip ? InkGrip : new Image { Opacity = 0, Stretch = Stretch.Fill };
                image.Width = w; image.Height = h;
                _ink[p] = image;
                if (p == Ink.Piece.Grip) continue;
                // It stretches from the edge it hangs on.
                image.RenderTransform = new TransformGroup { Children = { new ScaleTransform(1, 1, x, y), new TranslateTransform() } };
                InkLayer.Children.Add(image);
            }
        }

        /// <summary>Which pieces are out now. Called after every change of state.</summary>
        void UpdateInk()
        {
            if (_ink == null) return;
            if (!InkOn)
            {
                if (_inkPainted == default) return;
                _inkTurn++;
                _inkPainted = default;
                _inkLarge = null;
                foreach (var image in _ink.Values) { image.BeginAnimation(OpacityProperty, null); image.Opacity = 0; image.Source = null; }
                return;
            }
            if (_inkPainted != (Dpi, Floating, _settings.ClosedSize)) PaintInk();
            bool? large = Thin(_mode) ? null : _mode is Mode.Expanded or Mode.Approve or Mode.Question or Mode.Prompter or Mode.Alert;
            if (large == _inkLarge) return;
            _inkLarge = large;
            void Show(bool on, params Ink.Piece[] pieces)
            {
                foreach (var p in pieces) _ink[p].BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(ReducedMotion ? 0 : on ? 260 : 120)));
            }
            Show(large == true, Ink.Piece.LowLeft, Ink.Piece.LowRight);
            Show(large == false, Ink.Piece.SmallLowLeft, Ink.Piece.SmallLowRight);
            Show(large == true && !Floating, Ink.Piece.TopLeft, Ink.Piece.TopRight);
            Show(large == false && !Floating, Ink.Piece.SmallTopLeft, Ink.Piece.SmallTopRight);
            InkGrip.Opacity = 1; // it is part of the music page and comes and goes with that
        }

        async void PaintInk()
        {
            _inkPainted = (Dpi, Floating, _settings.ClosedSize);
            _inkLarge = null;
            double scale = _inkPainted.scale, open = RadiusFor(Mode.Expanded, 228), h = FullSize(Mode.Idle).h, closed = Floating ? h / 2 : h / 2 - 1;
            int turn = ++_inkTurn;
            foreach (var p in new[] { Ink.Piece.SmallTopLeft, Ink.Piece.SmallTopRight, Ink.Piece.SmallLowLeft, Ink.Piece.SmallLowRight, Ink.Piece.DropTop, Ink.Piece.DropLow, Ink.Piece.TopLeft, Ink.Piece.TopRight, Ink.Piece.Grip, Ink.Piece.LowLeft, Ink.Piece.LowRight })
            {
                double r = p is Ink.Piece.DropTop or Ink.Piece.DropLow ? 30 : p is Ink.Piece.SmallLowLeft or Ink.Piece.SmallLowRight ? closed : open;
                var pic = await Task.Run(() => Ink.Paint(p, scale, r));
                if (turn != _inkTurn) return; // another look, size or display since
                _ink[p].Source = pic;
            }
        }

        /// <summary>Every frame while the island moves: each piece goes to its corner, and what hangs stretches with the speed.</summary>
        void PlaceInk()
        {
            if (!InkOn || _ink == null) return;
            double cx = WinW / 2, w = Math.Max(0, _w.Value), top = _top.Value, low = top + Math.Max(0, _h.Value);
            double pull = ReducedMotion ? 1 : 1 + Math.Clamp(Math.Abs(_h.Velocity) / 2600, 0, 0.6);
            void Put(Ink.Piece p, double x, double y, double sx = 1, double sy = 1)
            {
                var (_, _, ax, ay) = Ink.Frame(p);
                var g = (TransformGroup)_ink[p].RenderTransform;
                ((ScaleTransform)g.Children[0]).ScaleX = sx;
                ((ScaleTransform)g.Children[0]).ScaleY = sy;
                ((TranslateTransform)g.Children[1]).X = x - ax;
                ((TranslateTransform)g.Children[1]).Y = y - ay;
            }
            double x0 = cx - w / 2, x1 = cx + w / 2, room = Math.Clamp((x0 - 2) / 100, 0.15, 1); // a wide page leaves less room beside it
            Put(Ink.Piece.TopLeft, x0, top, room); Put(Ink.Piece.TopRight, x1, top, room);
            Put(Ink.Piece.SmallTopLeft, x0, top); Put(Ink.Piece.SmallTopRight, x1, top);
            Put(Ink.Piece.LowLeft, x0, low, 1, pull); Put(Ink.Piece.LowRight, x1, low, 1, pull);
            Put(Ink.Piece.SmallLowLeft, x0, low, 1, pull); Put(Ink.Piece.SmallLowRight, x1, low, 1, pull);

            // the message's own, once it is nearly its full width
            double t = _hang.Value, k = Math.Clamp(t, 0, 1), seen = Math.Clamp((t - 0.85) / 0.15, 0, 1), body = 14 + (_hangH.Value - 14) * k, y = low - body + (ThreadLength + body) * t;
            _ink[Ink.Piece.DropTop].Opacity = _ink[Ink.Piece.DropLow].Opacity = seen;
            if (seen <= 0) return;
            double wide = (40 + (_hangW - 40) * k) / _hangW, tug = ReducedMotion ? 1 : 1 + Math.Clamp(Math.Abs(_hang.Velocity) / 9, 0, 0.6);
            Put(Ink.Piece.DropTop, cx, y, wide);
            Put(Ink.Piece.DropLow, cx, y + body, wide, tug);
        }

        /// <summary>What joins the message to the island: thick when it leaves, a thread when it hangs.</summary>
        static Geometry Neck(double cx, double from, double to, double k)
        {
            if (to - from < 1) return null;
            double thin = 10 + (2.4 - 10) * k, mid = (from + to) / 2, q = (to - from) / 4;
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(cx - 18, from - 1), true, true);
                c.BezierTo(new Point(cx - 7, from), new Point(cx - thin, mid - q), new Point(cx - thin, mid), true, true);
                c.BezierTo(new Point(cx - thin, mid + q), new Point(cx - 8, to - 1), new Point(cx - 22, to + 1.5), true, true);
                c.LineTo(new Point(cx + 22, to + 1.5), true, true);
                c.BezierTo(new Point(cx + 8, to - 1), new Point(cx + thin, mid + q), new Point(cx + thin, mid), true, true);
                c.BezierTo(new Point(cx + thin, mid - q), new Point(cx + 7, from), new Point(cx + 18, from - 1), true, true);
            }
            g.Freeze();
            return g;
        }
    }
}
