using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DynamicIsland.Interop;

namespace DynamicIsland
{
    /// <summary>
    /// A still picture of the screen under the pointer, to drag a box on or to take a colour from.
    /// The picture stays in memory and is let go as soon as this closes. Esc, a right-click or switching away cancels.
    /// </summary>
    internal sealed class ScreenPicker : Window
    {
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Native.POINT p, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public Native.RECT rcMonitor, rcWork; public uint dwFlags; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int sx, int sy, uint op);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);

        readonly BitmapSource _shot;
        readonly bool _colour;
        readonly Canvas _canvas = new();
        readonly System.Windows.Shapes.Path _dim = new() { Fill = new SolidColorBrush(Color.FromArgb(0x73, 0, 0, 0)) };
        readonly Rectangle _box = new() { Stroke = Brushes.White, StrokeThickness = 1.5, Visibility = Visibility.Collapsed };
        Border _loupe; TextBlock _hex; Ellipse _swatch; ImageBrush _zoom;
        Point? _from;
        bool _closing;

        public Int32Rect? Area { get; private set; }
        public Color? Picked { get; private set; }

        /// <summary>The part of the screen you drew a box around, or null if you changed your mind.</summary>
        public static async Task<BitmapSource> PickAreaAsync()
        {
            var w = await ShowAsync(colour: false);
            if (w?.Area is not { } a) return null;
            // A crop keeps the whole screenshot alive, so copy just the part that was asked for.
            var copy = new WriteableBitmap(new CroppedBitmap(w._shot, a));
            copy.Freeze();
            return copy;
        }

        public static async Task<Color?> PickColourAsync() => (await ShowAsync(colour: true))?.Picked;

        static async Task<ScreenPicker> ShowAsync(bool colour)
        {
            if (!Native.GetCursorPos(out var p)) return null;
            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(MonitorFromPoint(p, 2), ref mi)) return null;
            var r = mi.rcMonitor;
            var shot = Capture(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            if (shot == null) return null;
            var w = new ScreenPicker(shot, colour);
            w.SourceInitialized += (_, _) => SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(-1), r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, 0x40);
            w.Left = r.Left; w.Top = r.Top;
            var done = new TaskCompletionSource();
            w.Closed += (_, _) => done.TrySetResult();
            w.Show();
            w.Activate();
            w.Focus();
            await done.Task;
            return w;
        }

        internal static BitmapSource Capture(int x, int y, int w, int h)
        {
            IntPtr screen = GetDC(IntPtr.Zero), dc = CreateCompatibleDC(screen), bmp = CreateCompatibleBitmap(screen, w, h), old = SelectObject(dc, bmp);
            try
            {
                if (!BitBlt(dc, 0, 0, w, h, screen, x, y, 0x40CC0020 /* SRCCOPY | CAPTUREBLT */)) return null;
                SelectObject(dc, old);
                var raw = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                var b = new FormatConvertedBitmap(raw, PixelFormats.Bgr32, null, 0);
                b.Freeze();
                return b;
            }
            catch { return null; }
            finally { SelectObject(dc, old); DeleteObject(bmp); DeleteDC(dc); ReleaseDC(IntPtr.Zero, screen); }
        }

        internal ScreenPicker(BitmapSource shot, bool colour)
        {
            _shot = shot; _colour = colour;
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Focusable = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = 800; Height = 600;
            Background = Brushes.Black; Cursor = Cursors.Cross; Title = colour ? "Pick a colour" : "Copy text";
            var img = new Image { Source = shot, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.NearestNeighbor);
            var root = new Grid();
            root.Children.Add(img);
            root.Children.Add(_canvas);
            if (!colour) { _canvas.Children.Add(_dim); _canvas.Children.Add(_box); }
            else BuildLoupe();
            root.Children.Add(new Border
            {
                Background = Brushes.Black, CornerRadius = new CornerRadius(18), Padding = new Thickness(18, 9, 18, 10), Margin = new Thickness(0, 28, 0, 0), IsHitTestVisible = false,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Child = new TextBlock
                {
                    Text = colour ? "Click a colour to copy it. Esc cancels." : "Drag a box around the text to copy it. Esc cancels.",
                    Foreground = Brushes.White, FontSize = 14, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"),
                },
            });
            Content = root;
            SizeChanged += (_, _) => Dim(null);
            Deactivated += (_, _) => Finish();
            KeyDown += (_, e) => { if (e.Key == Key.Escape) Finish(); };
            MouseRightButtonDown += (_, _) => Finish();
            MouseLeftButtonDown += (_, e) => Press(e.GetPosition(this));
            MouseMove += (_, e) => Move(e.GetPosition(this));
            MouseLeftButtonUp += (_, e) => Release(e.GetPosition(this));
        }

        void Finish() { if (_closing) return; _closing = true; Close(); }

        double ScaleX => _shot.PixelWidth / Math.Max(1, ActualWidth);
        double ScaleY => _shot.PixelHeight / Math.Max(1, ActualHeight);

        internal void Press(Point p)
        {
            if (_colour) { Picked = ColourAt(p); Finish(); return; }
            _from = p;
            CaptureMouse();
        }

        internal void Move(Point p)
        {
            if (_colour) { MoveLoupe(p); return; }
            if (_from is not { } a) return;
            var r = new Rect(a, p);
            Canvas.SetLeft(_box, r.X); Canvas.SetTop(_box, r.Y);
            _box.Width = r.Width; _box.Height = r.Height; _box.Visibility = Visibility.Visible;
            Dim(r);
        }

        internal void Release(Point p)
        {
            if (_colour || _from is not { } a) return;
            _from = null;
            ReleaseMouseCapture();
            var r = new Rect(a, p);
            if (r.Width < 6 || r.Height < 6) { _box.Visibility = Visibility.Collapsed; Dim(null); return; } // a click, not a box: try again
            int x = (int)Math.Clamp(r.X * ScaleX, 0, _shot.PixelWidth - 1), y = (int)Math.Clamp(r.Y * ScaleY, 0, _shot.PixelHeight - 1);
            Area = new Int32Rect(x, y, Math.Clamp((int)Math.Round(r.Width * ScaleX), 1, _shot.PixelWidth - x), Math.Clamp((int)Math.Round(r.Height * ScaleY), 1, _shot.PixelHeight - y));
            Finish();
        }

        void Dim(Rect? hole)
        {
            if (_colour) return;
            var all = new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight));
            _dim.Data = hole is { } h ? new CombinedGeometry(GeometryCombineMode.Exclude, all, new RectangleGeometry(h)) : all;
        }

        Color ColourAt(Point p)
        {
            var px = new byte[4];
            _shot.CopyPixels(new Int32Rect((int)Math.Clamp(p.X * ScaleX, 0, _shot.PixelWidth - 1), (int)Math.Clamp(p.Y * ScaleY, 0, _shot.PixelHeight - 1), 1, 1), px, 4, 0);
            return Color.FromRgb(px[2], px[1], px[0]);
        }

        void BuildLoupe()
        {
            _zoom = new ImageBrush(_shot) { ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(_zoom, BitmapScalingMode.NearestNeighbor);
            var view = new Grid { Width = 121, Height = 121 };
            view.Children.Add(new Rectangle { Fill = _zoom });
            view.Children.Add(new Rectangle { Width = 13, Height = 13, Stroke = Brushes.White, StrokeThickness = 1.5 });
            view.Children.Add(new Rectangle { Width = 15, Height = 15, Stroke = Brushes.Black, StrokeThickness = 1 });
            _hex = new TextBlock { Foreground = Brushes.White, FontSize = 14, FontWeight = FontWeights.SemiBold, FontFamily = new FontFamily("Cascadia Mono, Consolas"), VerticalAlignment = VerticalAlignment.Center };
            _swatch = new Ellipse { Width = 14, Height = 14, Margin = new Thickness(0, 0, 8, 0), Stroke = new SolidColorBrush(Color.FromArgb(0x66, 255, 255, 255)) };
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            row.Children.Add(_swatch); row.Children.Add(_hex);
            var stack = new StackPanel(); stack.Children.Add(view); stack.Children.Add(row);
            _loupe = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(14), Padding = new Thickness(9), Child = stack, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
            _canvas.Children.Add(_loupe);
        }

        void MoveLoupe(Point p)
        {
            var c = ColourAt(p);
            _hex.Text = Hex(c);
            _swatch.Fill = new SolidColorBrush(c);
            _zoom.Viewbox = new Rect(Math.Floor(p.X * ScaleX) - 5, Math.Floor(p.Y * ScaleY) - 5, 11, 11);
            _loupe.Visibility = Visibility.Visible;
            const double w = 139, h = 168, gap = 22;
            Canvas.SetLeft(_loupe, p.X + gap + w > ActualWidth ? p.X - gap - w : p.X + gap);
            Canvas.SetTop(_loupe, p.Y + gap + h > ActualHeight ? p.Y - gap - h : p.Y + gap);
        }

        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    }
}
