using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland.Controls
{
    /// <summary>iOS Control Center style slider: a rounded track with a solid fill and no thumb.
    /// Grows slightly on hover; tracks the pointer 1:1 while dragging.</summary>
    public class PillSlider : FrameworkElement
    {
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
            nameof(Value), typeof(double), typeof(PillSlider),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender, null,
                (d, v) => Math.Clamp((double)v, 0, 1)));

        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
            nameof(Fill), typeof(Brush), typeof(PillSlider),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
            nameof(Track), typeof(Brush), typeof(PillSlider),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackHeightProperty = DependencyProperty.Register(
            nameof(TrackHeight), typeof(double), typeof(PillSlider),
            new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
        public double TrackHeight { get => (double)GetValue(TrackHeightProperty); set => SetValue(TrackHeightProperty, value); }

        /// <summary>A round knob at the end of the filled part, on the paper looks.</summary>
        public bool Knob { get; set; }
        public bool Interactive { get; set; } = true;
        public bool IsDragging { get; private set; }

        /// <summary>Raised continuously while dragging.</summary>
        public event EventHandler<double> ValueChanging;
        /// <summary>Raised when the pointer is released.</summary>
        public event EventHandler<double> ValueCommitted;

        public PillSlider()
        {
            Cursor = Cursors.Hand;
            Fill = Tones.Of("Text"); // not as defaults: those are frozen, and these change with the look
            Track = Tones.Of("Track");
            SnapsToDevicePixels = true;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); // for the dots on the Retro look
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, H = ActualHeight;
            if (w <= 0 || H <= 0) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, H)); // generous hit area
            if (Tones.IsRetro) { RenderRetro(dc, w, H); return; }
            if (Tones.IsWindow) { RenderWindow(dc, w, H); return; }
            if (Tones.IsSticker) { RenderSticker(dc, w, H); return; }
            double th = TrackHeight * (Interactive && (IsMouseOver || IsDragging) ? 1.45 : 1);
            th = Math.Min(th, H);
            var track = new Rect(0, (H - th) / 2, w, th);
            double r = th / 2;
            dc.DrawRoundedRectangle(Track, null, track, r, r);
            double fw = w * Value;
            if (fw > 0.5)
            {
                dc.PushClip(new RectangleGeometry(track, r, r));
                dc.DrawRectangle(Fill, null, new Rect(track.X, track.Y, fw, th));
                dc.Pop();
            }
            if (!Tones.Paper) return;
            // On paper: outlined in ink, and with a knob where there is room for one.
            dc.DrawRoundedRectangle(null, new Pen(Tones.Of("Edge"), 1.4), track, r, r);
            if (Knob) dc.DrawEllipse(Fill, null, new Point(Math.Clamp(fw, 5, Math.Max(5, w - 5)), H / 2), 5.4, 5.4);
        }

        /// <summary>Whether it is the look's own colour of that name. A colour that has been animated is stored in fractions, so neither == nor its text will do.</summary>
        static bool Same(Color c, string key) { var t = Tones.Now(key); return (c.A, c.R, c.G, c.B) == (t.A, t.R, t.G, t.B); }

        /// <summary>On the Sticker look: a white pill with a rose outline that fills up in stripes, and a round yellow knob.</summary>
        void RenderSticker(DrawingContext dc, double w, double H)
        {
            bool held = Interactive && (IsMouseOver || IsDragging);
            double th = Math.Min(H - 2, Math.Max(TrackHeight, Interactive ? 9 : 6)), fw = w * Value, r = th / 2;
            var box = new Rect(0.8, (H - th) / 2, Math.Max(0, w - 1.6), th);
            var line = new Pen(Tones.Of("Edge"), 1.6);
            dc.DrawRoundedRectangle(Tones.Of("Card"), null, box, r, r);
            dc.PushClip(new RectangleGeometry(box, r, r));
            // The plain colours become stripes. One that says something stays as it is.
            bool plain = Fill is SolidColorBrush f && (Same(f.Color, "Text") || Same(f.Color, "Accent"));
            dc.DrawRectangle(plain ? Sticker.Stripes : Fill, null, new Rect(0, box.Y, fw, th));
            dc.Pop();
            dc.DrawRoundedRectangle(null, line, box, r, r);
            if (!Interactive) return;
            double k = held ? 7.2 : 6.2;
            dc.DrawEllipse(new SolidColorBrush(Sticker.Yellow), line, new Point(Math.Clamp(fw, k + 0.8, Math.Max(k + 0.8, w - k - 0.8)), H / 2), k, k);
        }

        /// <summary>On the Window look: a sunken box that fills up in blocks.</summary>
        void RenderWindow(DrawingContext dc, double w, double H)
        {
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            double P(double v) => Math.Round(v * dpi) / dpi; // whole pixels, so that the edges are hard
            double th = P(Math.Min(H, Math.Max(TrackHeight + 3, Interactive ? 13 : 9))), y = P((H - th) / 2), line = P(1.2), lip = Interactive ? line : 0;
            dc.DrawRectangle(Tones.Of("Edge"), null, new Rect(0, y, w, th));
            dc.DrawRectangle(new SolidColorBrush(Desktop.Dark), null, new Rect(line, y + line, Math.Max(0, w - 2 * line), th - 2 * line));
            double x0 = line + lip, room = Math.Max(0, w - x0 - line), top = y + line + lip, tall = Math.Max(0, th - 2 * line - lip);
            dc.DrawRectangle(Tones.Of("FieldFill"), null, new Rect(x0, top, room, tall));
            var fill = Fill is SolidColorBrush f && Same(f.Color, "Text") ? Tones.Of("Blue") : Fill;
            double gap = P(1.6), block = P(Interactive ? 7 : 4), end = x0 + room * Value;
            for (double x = x0 + gap; x < end - 0.5; x += block + gap)
                dc.DrawRectangle(fill, null, new Rect(x, top + gap, Math.Min(block, end - x), Math.Max(0, tall - 2 * gap)));
        }

        /// <summary>On the Retro look: a box, shaded with dots as far as it goes, and an upright bar to hold.</summary>
        void RenderRetro(DrawingContext dc, double w, double H)
        {
            bool held = Interactive && (IsMouseOver || IsDragging);
            double th = Math.Min(H - 2, Math.Max(TrackHeight, Interactive ? 9 : 5)), fw = w * Value;
            var box = new Rect(0.8, (H - th) / 2, Math.Max(0, w - 1.6), th);
            double r = Math.Min(3, th / 2);
            dc.DrawRoundedRectangle(Tones.Of("Card"), null, box, r, r);
            dc.PushClip(new RectangleGeometry(box, r, r));
            // Ink becomes dots. A colour that says something stays as it is.
            bool ink = Fill is SolidColorBrush f && Same(f.Color, "Text");
            dc.DrawRectangle(ink ? Retro.Dots : Fill, null, new Rect(0, box.Y, fw, th));
            dc.Pop();
            dc.DrawRoundedRectangle(null, new Pen(Tones.Of("Edge"), 1.6), box, r, r);
            if (!Interactive) return;
            double bar = held ? 6 : 4.6, tall = Math.Min(H, th + 6);
            dc.DrawRoundedRectangle(Tones.Of("Edge"), null, new Rect(Math.Clamp(fw - bar / 2, 0, Math.Max(0, w - bar)), (H - tall) / 2, bar, tall), 1, 1);
        }

        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!Interactive) return;
            IsDragging = true;
            CaptureMouse();
            Track1to1(e.GetPosition(this));
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (IsDragging) Track1to1(e.GetPosition(this));
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!IsDragging) return;
            IsDragging = false;
            ReleaseMouseCapture();
            InvalidateVisual();
            ValueCommitted?.Invoke(this, Value);
            e.Handled = true;
        }

        void Track1to1(Point p)
        {
            Value = ActualWidth > 0 ? p.X / ActualWidth : 0;
            ValueChanging?.Invoke(this, Value);
        }
    }
}
