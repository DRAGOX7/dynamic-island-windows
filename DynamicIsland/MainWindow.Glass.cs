using System;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        // ------------------------------------------------------------------ the Glass look

        bool GlassOn => _settings.Look == "glass";

        static readonly Brush GlassRim = Frozen(new LinearGradientBrush(Color.FromArgb(0xB8, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x48, 0xFF, 0xFF, 0xFF), 90));
        static Brush Frozen(Brush b) { b.Freeze(); return b; }

        void InitGlass()
        {
            // A new desktop picture, or another screen: the glass is made again.
            void Again() => Dispatcher.BeginInvoke(RepaintGlass);
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) => { if (e.Category == Microsoft.Win32.UserPreferenceCategory.Desktop) Again(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Again();
        }

        void RepaintGlass() { if (GlassOn) { _clothPainted = default; UpdateSuit(); } }

        /// <summary>The desktop picture and where the island is over it. Read here, painted on another thread.</summary>
        GlassScene Scene()
        {
            var (path, style, plain) = Interop.Native.Wallpaper();
            var test = Environment.GetEnvironmentVariable("DI_TEST_WALLPAPER");
            if (!string.IsNullOrEmpty(test)) (path, style) = (test, 10);
            var hwnd = new WindowInteropHelper(this).Handle;
            var (window, monitor) = Interop.Native.Placement(hwnd);
            BitmapSource wall = null;
            try
            {
                if (path != null && File.Exists(path))
                {
                    var pic = new BitmapImage();
                    pic.BeginInit();
                    pic.CacheOption = BitmapCacheOption.OnLoad;
                    pic.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    pic.DecodePixelWidth = Math.Max(400, Math.Min(1600, monitor.Right - monitor.Left)); // fine enough for something this blurred
                    pic.UriSource = new Uri(path);
                    pic.EndInit();
                    pic.Freeze();
                    wall = pic;
                }
            }
            catch { } // not a picture: its plain colour does
            double s = Dpi;
            return new GlassScene(wall, plain, style, new Rect(monitor.Left, monitor.Top, monitor.Right - monitor.Left, monitor.Bottom - monitor.Top),
                new Point(window.Left, window.Top), s, 0);
        }

        /// <summary>A band of light sweeps across the glass: when a message comes and when the island opens.</summary>
        void Glint()
        {
            if (!GlassOn || ReducedMotion || _ghosted || _hiddenForFullscreen) return;
            var ease = new CubicEase { EasingMode = EasingMode.EaseInOut };
            GlintShift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-_w.Target / 2 - 160, _w.Target / 2 + 160, TimeSpan.FromMilliseconds(850)) { EasingFunction = ease });
            var fade = new DoubleAnimationUsingKeyFrames();
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(650))));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(850))));
            GlassGlint.BeginAnimation(OpacityProperty, fade);
            _glints++;
        }

        int _glints;

        void GlassModeChange(Mode from, Mode to)
        {
            if (to == from) return;
            if (to == Mode.Message || to == Mode.Expanded) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Render, Glint);
        }
    }
}
