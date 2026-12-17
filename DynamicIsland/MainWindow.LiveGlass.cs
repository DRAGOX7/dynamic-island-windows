using System;
using System.Windows;
using System.Windows.Media;
using DynamicIsland.Interop;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        // ------------------------------------------------------------------ the Glass look, live: what is behind the island, blurred

        GlassPane _pane;
        bool _glassHooked;

        /// <summary>The real glass: what is behind the island, blurred as it changes. When Windows' transparency effects are off, or
        /// the glass cannot be made here, the Glass look paints frosted glass from the desktop picture instead.</summary>
        bool LiveGlass => GlassOn && _pane != null;

        static bool TransparencyOn()
        {
            if (Environment.GetEnvironmentVariable("DI_GLASS") == "painted") return false;
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("EnableTransparency") is not int v || v != 0;
            }
            catch { return true; }
        }

        /// <summary>After the look was chosen, and when Windows' transparency effects are turned on or off.</summary>
        void ApplyLiveGlass()
        {
            bool want = GlassOn && _hwnd != IntPtr.Zero && TransparencyOn();
            if (want && _pane == null)
            {
                _pane = GlassPane.TryMake();
                if (_pane != null && _settings.HideFromCapture) Native.HideFromCapture(_pane.Handle, true);
            }
            else if (!want && _pane != null) { _pane.Dispose(); _pane = null; }
            if (!_glassHooked && _pane != null)
            {
                _glassHooked = true;
                LocationChanged += (_, _) => PlaceGlass();
                SizeChanged += (_, _) => PlaceGlass();
                DpiChanged += (_, _) => { PlaceGlass(); ShapeGlass(); };
                Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) =>
                {
                    if (e.Category is Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color)
                        Dispatcher.BeginInvoke(() => { bool before = LiveGlass; ApplyLiveGlass(); if (before != LiveGlass) { _clothPainted = default; ApplyLook(); } });
                };
            }
            // the island itself: a tint over the glass, darker below, so words stay easy to read on anything behind it
            IslandShape.Fill = LiveGlass ? GlassTint : Brushes.Black;
            Bubble.Background = Bubble.BorderBrush = LiveGlass ? GlassBubble : Brushes.Black;
            MessageBody.Foreground = LiveGlass ? MessageOnGlass : MessageGrey;
            PlaceGlass();
            ShapeGlass();
        }

        static readonly Brush GlassTint = Frozen(new LinearGradientBrush(Color.FromArgb(0xA8, 0x0C, 0x0E, 0x14), Color.FromArgb(0xB8, 0x08, 0x09, 0x0D), 90));
        static readonly Brush MessageOnGlass = Frozen(new SolidColorBrush(Color.FromRgb(0xE8, 0xEA, 0xEF)));
        static readonly Brush MessageGrey = Frozen(new SolidColorBrush(Color.FromRgb(0xD1, 0xD1, 0xD6)));
        static readonly Brush GlassBubble = Frozen(new SolidColorBrush(Color.FromArgb(0xF0, 0x12, 0x14, 0x1A)));

        bool GlassVisible => !_hiddenForFullscreen && IsVisible;

        void PlaceGlass()
        {
            if (_pane == null || _hwnd == IntPtr.Zero) return;
            var (win, _) = Native.Placement(_hwnd);
            _pane.Place(_hwnd, win.Left, win.Top, win.Right - win.Left, win.Bottom - win.Top, GlassVisible);
        }

        /// <summary>With every step of the island's spring: the glass takes the island's body.</summary>
        void ShapeGlass()
        {
            if (_pane == null) return;
            double s = Dpi, w = Math.Max(0, _w.Value), h = Math.Max(0, _h.Value), r = Math.Max(0, _r.Value), x0 = WinW / 2 - w / 2;
            Rect body;
            if (Floating) { r = Math.Min(r, Math.Min(w, h) / 2); body = new Rect(x0, _top.Value, w, h); }
            else { r = Math.Min(r, Math.Min(h, w / 2)); body = new Rect(x0, -r, w, h + r); } // glued to the top: its upper corners lie above the screen
            _pane.Shape(new Rect(body.X * s, body.Y * s, body.Width * s, body.Height * s), r * s);
        }

        /// <summary>Back under the island, when the island is put on top again.</summary>
        void GlassBelowIsland() { if (_pane != null) PlaceGlass(); }

        void FadeGlass(double to, double ms) => _pane?.Fade(to, ms);
    }
}
