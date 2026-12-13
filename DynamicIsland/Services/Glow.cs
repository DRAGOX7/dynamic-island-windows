using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The soft light behind the song. Painted once for each cover, then it is only a picture: nothing moves or is worked out again.</summary>
    public static class Glow
    {
        /// <summary>How bright the light may get, so that the writing on it stays readable (contrast of at least 4.5 to 1).</summary>
        public const double MostNear = 0.042, MostFar = 0.018;

        static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        public static double Luminance(Color c) => 0.2126 * Linear(c.R / 255.0) + 0.7152 * Linear(c.G / 255.0) + 0.0722 * Linear(c.B / 255.0);
        public static double Contrast(Color a, Color b)
        {
            double x = Luminance(a) + 0.05, y = Luminance(b) + 0.05;
            return Math.Max(x, y) / Math.Min(x, y);
        }

        /// <summary>The same colour, only as bright as allowed. Yellow and green look far brighter than red or blue, so each needs its own amount.</summary>
        public static Color Dim(Color c, double most)
        {
            double lo = 0, hi = 1;
            if (Luminance(c) <= most) return c;
            for (int i = 0; i < 16; i++)
            {
                double k = (lo + hi) / 2;
                if (Luminance(Scale(c, k)) > most) hi = k; else lo = k;
            }
            return Scale(c, lo);
        }

        /// <summary>The same colour mixed with white until small numbers in it can be read on top of the light.</summary>
        public static Color Readable(Color c)
        {
            var worst = Color.FromRgb(0, 0, 0);
            double need = 4.6 * (MostNear + 0.05) - 0.05;
            for (double k = 0; k <= 1; k += 0.04)
            {
                worst = Color.FromRgb((byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));
                if (Luminance(worst) >= need) break;
            }
            return worst;
        }

        static Color Scale(Color c, double k) => Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>1 in the middle and 0 from the given distance to each side on. It falls quickly at first and then slowly, as light does.</summary>
        static double Light(double dx, double dy, double left, double right, double up, double down)
        {
            dx /= dx < 0 ? left : right;
            dy /= dy < 0 ? up : down;
            double d = 1 - dx * dx - dy * dy;
            return d <= 0 ? 0 : Math.Pow(d, 2.2);
        }

        /// <summary>
        /// Two lights, one beside the cover and a fainter one further right. Each reaches out differently to every side, so that it has
        /// faded away by itself where the page ends: the top has to stay black to look like part of the screen's frame. Sizes are in the page's own units; <paramref name="scale"/> is the display's.
        /// </summary>
        public static BitmapSource Paint(Color near, Color far, double width, double height, double scale)
        {
            int w = (int)Math.Round(width * scale), h = (int)Math.Round(height * scale);
            var px = new byte[w * h * 4];
            near = Dim(near, MostNear);
            far = Dim(far, MostFar);
            var noise = new Random(7);
            for (int y = 0; y < h; y++)
            {
                double Y = (y + 0.5) / scale, up = Smooth(4, 60, Y);
                for (int x = 0; x < w; x++)
                {
                    double X = (x + 0.5) / scale;
                    double a = Light(X - 146, Y - 134, 146, 440, 134, height - 134) * up;
                    double b = Light(X - 430, Y - 160, 340, width - 430, 150, height - 160) * up * (1 - a);
                    // A little noise hides the steps between dark shades, which would show as rings.
                    double n = noise.NextDouble();
                    int i = (y * w + x) * 4;
                    double alpha = Math.Min(1, a + b);
                    if (alpha <= 0) continue;
                    px[i] = (byte)(near.B * a + far.B * b + n);
                    px[i + 1] = (byte)(near.G * a + far.G * b + n);
                    px[i + 2] = (byte)(near.R * a + far.R * b + n);
                    px[i + 3] = (byte)Math.Clamp(Math.Ceiling(alpha * 255), Math.Max(px[i], Math.Max(px[i + 1], px[i + 2])), 255);
                }
            }
            var bmp = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }
    }
}
