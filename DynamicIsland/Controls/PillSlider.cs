using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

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
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackProperty = DependencyProperty.Register(
            nameof(Track), typeof(Brush), typeof(PillSlider),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromArgb(0x3D, 255, 255, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty TrackHeightProperty = DependencyProperty.Register(
            nameof(TrackHeight), typeof(double), typeof(PillSlider),
            new FrameworkPropertyMetadata(6.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double Value { get => (double)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
        public double TrackHeight { get => (double)GetValue(TrackHeightProperty); set => SetValue(TrackHeightProperty, value); }

        public bool Interactive { get; set; } = true;
        public bool IsDragging { get; private set; }

        /// <summary>Raised continuously while dragging.</summary>
        public event EventHandler<double> ValueChanging;
        /// <summary>Raised when the pointer is released.</summary>
        public event EventHandler<double> ValueCommitted;

        public PillSlider()
        {
            Cursor = Cursors.Hand;
            SnapsToDevicePixels = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, H = ActualHeight;
            if (w <= 0 || H <= 0) return;
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, H)); // generous hit area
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
