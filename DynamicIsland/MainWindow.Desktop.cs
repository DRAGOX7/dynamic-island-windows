using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Window look: a grey window from the nineties with raised edges and square corners. The tabs sit in its blue title bar, a message has
    /// the app's name and a button to close it there, the song fills up in blocks and the bars under the cover are a level meter.
    /// Nothing here moves by itself.
    /// </summary>
    public partial class MainWindow
    {
        static readonly FontFamily System90 = new("Tahoma, Segoe UI Variable Display, Segoe UI");
        bool _windowWas;

        bool WindowOn => _settings.Look == "window";
        /// <summary>The looks that are windows: a message has a title bar.</summary>
        bool Titled => RetroOn || WindowOn || StickerOn;

        /// <summary>After a look was chosen, and after <see cref="ApplyRetro"/>.</summary>
        void ApplyWindow()
        {
            bool on = WindowOn;
            var there = on ? Visibility.Visible : Visibility.Collapsed;
            if (on)
            {
                Application.Current.Resources["Display"] = System90;
                CoverBox.CornerRadius = EArt.CornerRadius = new CornerRadius(0);
                HomeGap.Width = new GridLength(24);
            }
            WindowCover.Visibility = WindowKeys.Visibility = WindowMeter.Visibility = BarClose.Visibility = there;
            BtnMessageClose.Visibility = on ? Visibility.Collapsed : Visibility.Visible; // it is in the title bar
            BarDots.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            BarTitle.HorizontalAlignment = on ? HorizontalAlignment.Left : HorizontalAlignment.Center;
            BarTitle.Margin = new Thickness(on ? 14 : 0, on ? 2 : 0, 0, 0);
            SideHost.Margin = new Thickness(0, on ? 5 : 0, 0, on ? 2 : 0); // inside the sunken panel

            // The title bar is blue, so what stands on it has colours of its own.
            foreach (var area in new[] { HeaderBar.Resources, MessageBar.Resources })
            {
                area.Clear();
                if (!on) continue;
                foreach (var (key, hex) in new[] { ("Text", "#FFFFFF"), ("Secondary", "#E6ECFC"), ("Shade", "#FFFFFF"), ("Fill2", "#33FFFFFF"), ("Hover", "#40FFFFFF"),
                                                   ("Picked", "#D5D3CE"), ("OnPicked", "#10131C"), ("Red", "#FFB3AB"), ("Green", "#9BE8AE"), ("Accent", "#FFFFFF") })
                {
                    var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
                    b.Freeze();
                    area[key] = b;
                }
            }
            if (on) MessageBar.Background = Tones.Of("Picked"); else MessageBar.ClearValue(Border.BackgroundProperty);
            CoverSpectrum.Fill = on ? Desktop.Meter : _accent;
            ShapeWindow();
            Redraw(ContentHost);
            if (on != _windowWas && _media != null) OnArtChanged(_media.Art);
            _windowWas = on;
        }

        /// <summary>A black line round the window, and inside it the raised edge: white above and on the left, dark below and on the right.</summary>
        void ShapeWindow()
        {
            if (!WindowOn) { WindowEdge.Data = WindowLight.Data = WindowDark.Data = null; return; }
            bool line = Thin(_mode) || _h.Value <= 8;
            var grey = Tones.Of(line ? "Dash" : "Page");
            if (IslandShape.Fill != grey) IslandShape.Fill = grey;
            if (line) { WindowEdge.Data = WindowLight.Data = WindowDark.Data = null; return; }
            WindowEdge.Data = IslandShape.Data;
            double x0 = WinW / 2 - _w.Value / 2 + 2, x1 = WinW / 2 + _w.Value / 2 - 2, y0 = _top.Value + 2, y1 = _top.Value + _h.Value - 2;
            WindowLight.Data = Corner(new Point(x0, y1), new Point(x0, y0), new Point(x1, y0));
            WindowDark.Data = Corner(new Point(x1, y0), new Point(x1, y1), new Point(x0, y1));

            static Geometry Corner(Point a, Point b, Point c)
            {
                var g = new StreamGeometry();
                using (var d = g.Open()) { d.BeginFigure(a, false, false); d.LineTo(b, true, false); d.LineTo(c, true, false); }
                g.Freeze();
                return g;
            }
        }
    }
}
