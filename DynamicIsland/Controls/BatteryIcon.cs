using System.Windows;
using System.Windows.Media;

namespace DynamicIsland.Controls
{
    /// <summary>iOS style battery glyph: outlined body, nub, level fill, bolt while charging.</summary>
    public class BatteryIcon : FrameworkElement
    {
        public static readonly DependencyProperty LevelProperty = DependencyProperty.Register(
            nameof(Level), typeof(double), typeof(BatteryIcon),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ChargingProperty = DependencyProperty.Register(
            nameof(Charging), typeof(bool), typeof(BatteryIcon),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Level { get => (double)GetValue(LevelProperty); set => SetValue(LevelProperty, value); }
        public bool Charging { get => (bool)GetValue(ChargingProperty); set => SetValue(ChargingProperty, value); }

        static readonly Brush Green = Frozen(Color.FromRgb(0x30, 0xD1, 0x58));
        static readonly Brush Red = Frozen(Color.FromRgb(0xFF, 0x45, 0x3A));
        static readonly Brush Outline = Frozen(Color.FromArgb(0x8C, 255, 255, 255));
        static readonly Brush Nub = Frozen(Color.FromArgb(0x8C, 255, 255, 255));

        static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        protected override void OnRender(DrawingContext dc)
        {
            double W = ActualWidth, H = ActualHeight;
            if (W <= 0 || H <= 0) return;
            double nubW = W * 0.07;
            double bodyW = W - nubW - 1;
            double stroke = System.Math.Max(1, H * 0.09);
            double r = H * 0.28;
            var body = new Rect(stroke / 2, stroke / 2, bodyW - stroke, H - stroke);
            dc.DrawRoundedRectangle(null, new Pen(Outline, stroke), body, r, r);
            dc.DrawRoundedRectangle(Nub, null, new Rect(bodyW + 0.5, H * 0.32, nubW, H * 0.36), nubW / 2, nubW / 2);

            double pad = stroke + H * 0.09;
            var inner = new Rect(pad, pad, body.Width - pad * 2 + stroke, H - pad * 2);
            double lv = System.Math.Clamp(Level, 0, 1);
            Brush fill = Charging ? Green : lv <= 0.2 ? Red : Brushes.White;
            if (lv > 0)
                dc.DrawRoundedRectangle(fill, null, new Rect(inner.X, inner.Y, System.Math.Max(1.5, inner.Width * lv), inner.Height), r * 0.6, r * 0.6);

            if (Charging)
            {
                // Lightning bolt centred on the body.
                double cx = body.X + body.Width / 2, cy = H / 2, s = H * 0.5;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx + s * 0.15, cy - s), true, true);
                    c.LineTo(new Point(cx - s * 0.45, cy + s * 0.12), true, true);
                    c.LineTo(new Point(cx - s * 0.02, cy + s * 0.12), true, true);
                    c.LineTo(new Point(cx - s * 0.15, cy + s), true, true);
                    c.LineTo(new Point(cx + s * 0.45, cy - s * 0.12), true, true);
                    c.LineTo(new Point(cx + s * 0.02, cy - s * 0.12), true, true);
                }
                g.Freeze();
                dc.DrawGeometry(Brushes.White, new Pen(Brushes.Black, H * 0.06), g);
            }
        }
    }
}
