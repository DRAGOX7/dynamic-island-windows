using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Sticker look: white paper with a pink grid, thick rose outlines and soft pink shadows. The tabs sit in a pastel bar, a message is a
    /// small window with three coloured buttons drawn in its bar, and a cat looks over the cover. It nods while music plays; otherwise nothing moves.
    /// </summary>
    public partial class MainWindow
    {
        static readonly FontFamily Rounded = new("Comic Sans MS, Segoe UI Variable Display, Segoe UI");

        bool StickerOn => _settings.Look == "sticker";

        /// <summary>After a look was chosen, and after <see cref="ApplyWindow"/>, which puts the title bars back.</summary>
        void ApplySticker()
        {
            bool on = StickerOn;
            var there = on ? Visibility.Visible : Visibility.Collapsed;
            StickerCat.Visibility = StickerKeys.Visibility = there;
            var dots = BarDots.Children.OfType<Ellipse>().ToArray();
            var fills = new[] { Sticker.Yellow, Sticker.Green, Sticker.Blue };
            for (int i = 0; i < dots.Length; i++)
                if (on) dots[i].Fill = new SolidColorBrush(fills[i]);
                else if (i == 0) dots[i].SetResourceReference(Shape.FillProperty, "Edge");
                else dots[i].ClearValue(Shape.FillProperty);
            BarDots.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            BarDots.Margin = new Thickness(on ? 0 : 13, 0, on ? 13 : 0, 0);
            MessageBar.CornerRadius = new CornerRadius();
            if (!on) { StickerNod.Y = 0; return; }

            Application.Current.Resources["Display"] = Rounded;
            CoverBox.CornerRadius = EArt.CornerRadius = new CornerRadius(8);
            HomeGap.Width = new GridLength(24);
            RetroCover.Visibility = Visibility.Visible;
            SideHost.Margin = new Thickness(0, 7, 5, 7); // inside the blue window
            BarTitle.HorizontalAlignment = HorizontalAlignment.Left;
            BarTitle.Margin = new Thickness(14, 0, 0, 0);
            MessageBar.Background = new SolidColorBrush(Sticker.Pink);
            if (Floating) MessageBar.CornerRadius = new CornerRadius(13, 13, 0, 0);
            HeaderBar.Resources["Picked"] = Brushes.White; // on the pastel bar
        }

        /// <summary>The cat nods with the low notes.</summary>
        void Nod(bool playing)
        {
            if (!StickerOn) return;
            StickerNod.Y = playing && _mode == Mode.Expanded ? 4.5 * Math.Clamp((_barLevels[0] * 0.7 + _barLevels[1] * 0.3 - 0.3) / 0.7, 0, 1) : 0;
        }
    }
}
