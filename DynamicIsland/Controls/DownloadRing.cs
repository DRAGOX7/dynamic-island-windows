using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland.Controls
{
    /// <summary>
    /// An arrow with a ring turning around it while a file comes in. The ring says "still going", not how far:
    /// the unfinished file does not tell its full size. When the file is done the ring closes and the arrow becomes a tick.
    /// </summary>
    public sealed class DownloadRing : Grid
    {
        const double Size = 20, Thick = 2.25, Part = 0.28;
        const double Full = Math.PI * (Size - Thick) / Thick; // once around, in stroke widths, which is how dashes are measured

        static readonly Geometry ArrowMark = Geometry.Parse("M10,5.8 V13.4 M6.9,10.6 L10,13.7 L13.1,10.6"), Tick = Geometry.Parse("M6.4,10.3 L9,12.9 L13.7,7.6");
        readonly Ellipse _track, _arc;
        readonly Path _mark;
        readonly RotateTransform _turn = new();
        readonly ScaleTransform _pop = new(1, 1);
        bool _done, _turning, _arrow = true;
        double? _fraction;

        /// <summary>The arrow inside, for a download; a long job shows the ring alone.</summary>
        public bool Arrow { get => _arrow; set { if (_arrow == value) return; _arrow = value; Paint(); } }

        /// <summary>How far, when it is known: the ring fills from the top and stands still. Null: a part of it turns.</summary>
        public double? Fraction
        {
            get => _fraction;
            set
            {
                if (_fraction == value) return;
                bool was = _fraction != null;
                _fraction = value is double f ? Math.Clamp(f, 0, 1) : null;
                if (!_done)
                {
                    _arc.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
                    _arc.StrokeDashOffset = Full * (1 - (_fraction ?? Part));
                }
                Turn();
                if (_fraction != null) _turn.Angle = -90; // from the top
                else if (was) _turn.Angle = 0;
            }
        }

        /// <summary>Set by the window, which knows about the app's own motion setting as well as Windows'.</summary>
        public Func<bool> Calm { get; set; } = () => !SystemParameters.ClientAreaAnimation;

        public DownloadRing()
        {
            Width = Height = Size;
            _track = new Ellipse { StrokeThickness = Thick };
            _arc = new Ellipse { StrokeThickness = Thick, StrokeDashArray = new DoubleCollection { Full, Full }, StrokeDashOffset = Full * (1 - Part), RenderTransform = _turn, RenderTransformOrigin = new Point(.5, .5) };
            _mark = new Path { StrokeThickness = 1.8, Stroke = Tones.Of("Text"), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, RenderTransform = _pop, RenderTransformOrigin = new Point(.5, .5) };
            Children.Add(_track); Children.Add(_arc); Children.Add(_mark);
            IsVisibleChanged += (_, _) => Turn(); // nothing moves while nobody can see it
            Loaded += (_, _) => Paint();
        }

        public bool Done
        {
            get => _done;
            set
            {
                if (_done == value) return;
                _done = value;
                Paint();
                bool move = value && !Calm();
                _arc.BeginAnimation(Shape.StrokeDashOffsetProperty, move ? new DoubleAnimation(0, TimeSpan.FromMilliseconds(380)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } } : null);
                _arc.StrokeDashOffset = value ? 0 : Full * (1 - (_fraction ?? Part));
                if (move)
                {
                    var pop = new DoubleAnimation(.4, 1, TimeSpan.FromMilliseconds(420)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } };
                    _pop.BeginAnimation(ScaleTransform.ScaleXProperty, pop); _pop.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
                }
                Turn();
            }
        }

        void Paint()
        {
            _track.Stroke = Tones.Of(_done ? "GreenDim" : "BlueDim");
            _arc.Stroke = Tones.Of(_done ? "Green" : "Blue");
            _mark.Data = _done ? Tick : _arrow ? ArrowMark : null;
        }

        void Turn()
        {
            bool on = IsVisible && !_done && _fraction == null && !Calm();
            if (on == _turning) return;
            _turning = on;
            if (!on) { double at = _turn.Angle % 360; _turn.BeginAnimation(RotateTransform.AngleProperty, null); _turn.Angle = at; return; }
            var spin = new DoubleAnimation(_turn.Angle, _turn.Angle + 360, TimeSpan.FromSeconds(1.15)) { RepeatBehavior = RepeatBehavior.Forever };
            Timeline.SetDesiredFrameRate(spin, 40);
            _turn.BeginAnimation(RotateTransform.AngleProperty, spin);
        }
    }
}
