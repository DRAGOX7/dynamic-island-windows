using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Retro look: a cream window from an old desktop, with bold outlines and a hard shadow. The tabs sit in its title bar, a message is a
    /// small window with the app's name in the bar, and the cover is drawn in dots. The scroll bar beside the music shows how far the song is.
    /// Nothing here moves by itself.
    /// </summary>
    public partial class MainWindow
    {
        const double MessageBarHeight = 25;
        static readonly FontFamily Heavy = new("Segoe UI Black, Segoe UI Variable Display, Segoe UI");
        bool _retroWas;

        bool RetroOn => _settings.Look == "retro";
        /// <summary>The looks on light paper. Their colours are in <see cref="Tones"/>.</summary>
        bool PaperOn => DoodleOn || RetroOn || WindowOn || StickerOn;

        /// <summary>After a look was chosen, and after <see cref="ApplyDoodle"/>, which puts back the usual letters and corners.</summary>
        void ApplyRetro()
        {
            bool on = RetroOn;
            var there = on ? Visibility.Visible : Visibility.Collapsed;
            RetroScale();
            if (on)
            {
                Application.Current.Resources["Display"] = Heavy;
                CoverBox.CornerRadius = EArt.CornerRadius = new CornerRadius(8);
            }
            HomeGap.Width = new GridLength(on ? 32 : 18);
            MessageBarRow.Height = new GridLength(Titled ? MessageBarHeight : 0);
            MessageBar.Visibility = Titled ? Visibility.Visible : Visibility.Collapsed;
            RetroThumb.Visibility = RetroCover.Visibility = RetroKeys.Visibility = there;
            MessageApp.Visibility = Titled ? Visibility.Collapsed : Visibility.Visible; // it is in the title bar
            IslandShadow.Opacity = Thin(_mode) ? 0.15 : Titled ? 0 : 0.4;
            ShapeRetro();
            MoveThumb();
            if (on != _retroWas && _media != null) OnArtChanged(_media.Art); // in dots, or in colour again
            _retroWas = on;
        }

        void RetroScale() => Retro.Scale = Dpi;

        /// <summary>The outline follows the island (on Sticker too), and so does its shadow, which is the same shape in one colour a little to the right and below.</summary>
        void ShapeRetro()
        {
            if (!RetroOn && !StickerOn) { RetroEdge.Data = RetroShade.Data = null; return; }
            bool line = Thin(_mode) || _h.Value <= 8;
            var paper = Tones.Of(line ? "Dash" : "Page"); // as a thin line, cream alone would be lost over a white window
            if (IslandShape.Fill != paper) IslandShape.Fill = paper;
            RetroEdge.Data = RetroShade.Data = line ? null : IslandShape.Data;
            double big = Math.Clamp((_h.Value - 40) / 120, 0, 1);
            RetroShadeShift.X = 3.5 + 2.5 * big;
            RetroShadeShift.Y = 3.5 + 2 * big;
        }

        /// <summary>How far the song is, on the scroll bar.</summary>
        void MoveThumb()
        {
            if (!RetroOn || !HomeTab.IsVisible) return;
            double top = Retro.Bar + Retro.Line + Retro.ScrollArrow + 1.4, foot = PageHeight - Retro.ScrollArrow - 1.4 - RetroThumb.Height;
            double here = HomeTab.TranslatePoint(default, ExpandedPanel).Y;
            RetroThumbShift.Y = top - here + (foot - top) * (EProgress.Visibility == Visibility.Visible ? EProgress.Value : 0);
        }

        /// <summary>The cover for a place of that size: in dots on the Retro look, in large pixels on Window.</summary>
        Brush CoverBrush(BitmapSource art, double side, double dot)
        {
            var b = new ImageBrush(RetroOn ? Retro.Dither(art, side, dot, Dpi) : WindowOn ? Desktop.Pixels(art, side, side > 50 ? 4 : 2, Dpi) : art) { Stretch = Stretch.UniformToFill };
            b.Freeze();
            return b;
        }
    }
}
