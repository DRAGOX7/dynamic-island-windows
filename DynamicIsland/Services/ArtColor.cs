using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>Picks a vivid accent colour from album art for the visualiser and glow.</summary>
    public static class ArtColor
    {
        public static readonly Color Fallback = Color.FromRgb(0xF5, 0xF5, 0xF7);

        public static Color Extract(BitmapSource src)
        {
            if (src == null) return Fallback;
            try
            {
                var small = new TransformedBitmap(src, new ScaleTransform(24.0 / src.PixelWidth, 24.0 / src.PixelHeight));
                var conv = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
                int w = conv.PixelWidth, h = conv.PixelHeight;
                var px = new byte[w * h * 4];
                conv.CopyPixels(px, w * 4, 0);

                double r = 0, g = 0, b = 0, total = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    double B = px[i] / 255.0, G = px[i + 1] / 255.0, R = px[i + 2] / 255.0;
                    double max = Math.Max(R, Math.Max(G, B)), min = Math.Min(R, Math.Min(G, B));
                    double sat = max <= 0 ? 0 : (max - min) / max;
                    // Prefer saturated, reasonably bright pixels; ignore near-black and near-white.
                    double weight = Math.Pow(sat, 2) * Math.Pow(max, 1.5) + 0.002;
                    r += R * weight; g += G * weight; b += B * weight; total += weight;
                }
                r /= total; g /= total; b /= total;

                RgbToHsv(r, g, b, out double hh, out double s, out double v);
                if (s < 0.12) return Fallback;            // greyscale cover → neutral white bars
                s = Math.Clamp(s * 1.25, 0.45, 0.9);
                v = Math.Max(v, 0.9);
                HsvToRgb(hh, s, v, out r, out g, out b);
                return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255));
            }
            catch { return Fallback; }
        }

        /// <summary>
        /// The colour of the cover and a second one that goes with it: another colour that covers a fair part of the picture, or the
        /// first one turned a little when there is none.
        /// </summary>
        public static (Color first, Color second) Pair(BitmapSource src)
        {
            var first = Extract(src);
            if (src == null || first == Fallback) return (first, first);
            try
            {
                RgbToHsv(first.R / 255.0, first.G / 255.0, first.B / 255.0, out double hue, out _, out _);
                var conv = new FormatConvertedBitmap(new TransformedBitmap(src, new ScaleTransform(24.0 / src.PixelWidth, 24.0 / src.PixelHeight)), PixelFormats.Bgra32, null, 0);
                var px = new byte[conv.PixelWidth * conv.PixelHeight * 4];
                conv.CopyPixels(px, conv.PixelWidth * 4, 0);
                var bins = new double[12];
                double all = 0;
                for (int i = 0; i < px.Length; i += 4)
                {
                    RgbToHsv(px[i + 2] / 255.0, px[i + 1] / 255.0, px[i] / 255.0, out double h, out double s, out double v);
                    double weight = s * s * Math.Pow(v, 1.5);
                    all += weight;
                    if (Apart(h, hue) >= 35) bins[(int)(h / 30) % 12] += weight;
                }
                int best = Array.IndexOf(bins, System.Linq.Enumerable.Max(bins));
                if (bins[best] < all * 0.12) return With(first);
                HsvToRgb(best * 30 + 15, 0.8, 0.95, out double r, out double g, out double b);
                return (first, Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255)));
            }
            catch { return With(first); }
        }

        /// <summary>A colour and its neighbour.</summary>
        public static (Color first, Color second) With(Color first)
        {
            RgbToHsv(first.R / 255.0, first.G / 255.0, first.B / 255.0, out double h, out double s, out double v);
            if (s < 0.12) return (first, first);
            HsvToRgb((h + 345) % 360, s, v, out double r, out double g, out double b);
            return (first, Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(b * 255)));
        }

        static double Apart(double a, double b) { double d = Math.Abs(a - b) % 360; return d > 180 ? 360 - d : d; }

        static void RgbToHsv(double r, double g, double b, out double h, out double s, out double v)
        {
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            v = max; s = max == 0 ? 0 : d / max;
            if (d == 0) { h = 0; return; }
            if (max == r) h = ((g - b) / d) % 6;
            else if (max == g) h = (b - r) / d + 2;
            else h = (r - g) / d + 4;
            h *= 60; if (h < 0) h += 360;
        }

        static void HsvToRgb(double h, double s, double v, out double r, out double g, out double b)
        {
            double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
            (r, g, b) = h switch
            {
                < 60 => (c, x, 0.0),
                < 120 => (x, c, 0.0),
                < 180 => (0.0, c, x),
                < 240 => (0.0, x, c),
                < 300 => (x, 0.0, c),
                _ => (c, 0.0, x),
            };
            r += m; g += m; b += m;
        }
    }
}
