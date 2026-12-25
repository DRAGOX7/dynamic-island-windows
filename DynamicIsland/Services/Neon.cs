using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The Neon look's wall: dark bricks, with the light of the sign resting on them. A still picture, one spot per pixel of the
    /// screen, kept dark enough everywhere to read words on it.</summary>
    public static class Neon
    {
        public static readonly Color Pink = Color.FromRgb(0xFF, 0x4A, 0x96), Cyan = Color.FromRgb(0x46, 0xD6, 0xFF), Amber = Color.FromRgb(0xFF, 0xB0, 0x4C);

        /// <summary>The greys used on the wall. The usual ones are too dim on lit bricks.</summary>
        public static readonly Color Secondary = Color.FromRgb(0xD2, 0xC8, 0xCE), Tertiary = Color.FromRgb(0xB6, 0xAB, 0xB2);

        /// <summary>The brightest a spot of the wall may be: on the music page, and on the pages that are all words.</summary>
        const double MostHome = 0.034, MostPage = 0.020;

        public static BitmapSource Paint(Suit.Cut cut, double scale)
        {
            // The words picture is made taller than usual: a message lies on it too.
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 150) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            double W = size.Width, H = size.Height;
            bool home = cut == Suit.Cut.Home, page = cut == Suit.Cut.Page, open = home || page;
            double bw = open ? 30 : 15, bh = open ? 12 : 6, joint = open ? 1.3 : 0.9, most = page ? MostPage : MostHome;

            // where light falls: middle, reach, colour, strength
            var lamps = home ? new[] { (520.0, 60.0, 190.0, Pink, 0.26), (300.0, 190.0, 170.0, Cyan, 0.16), (80.0, 110.0, 150.0, Amber, 0.10) }
                : page ? new[] { (W * 0.82, 30.0, 300.0, Pink, 0.15), (W * 0.22, 330.0, 300.0, Cyan, 0.09) }
                : new[] { (W / 2, 14.0, 170.0, Pink, 0.20) };

            var px = new byte[w * h * 4];
            for (int j = 0; j < h; j++)
            {
                double y = (j + 0.5) / scale;
                int row = (int)Math.Floor(y / bh);
                double inY = y - row * bh;
                for (int i = 0; i < w; i++)
                {
                    double x = (i + 0.5) / scale, shifted = x + (row % 2) * bw / 2;
                    int col = (int)Math.Floor(shifted / bw);
                    double inX = shifted - col * bw;
                    double r, g, b, takes; // the paint, and how much light it takes
                    if (inX < joint || inY < joint) { (r, g, b) = (10, 6, 8); takes = 0.45; }
                    else
                    {
                        double q = Hash(col, row), grain = (Hash(i + 911, j + 57) - 0.5) * 3.2;
                        (r, g, b) = (29 + q * 13 + grain, 17 + q * 7 + grain, 19 + q * 8 + grain);
                        if (inY < joint + 1.1) { r += 5; g += 3.5; b += 4; }    // light catches the upper edge of a brick
                        takes = 0.8 + 0.35 * q;
                    }
                    foreach (var (lx, ly, reach, c, strength) in lamps)
                    {
                        double d = Math.Sqrt((x - lx) * (x - lx) + (y - ly) * (y - ly)) / reach;
                        if (d >= 1) continue;
                        double k = (1 - d) * (1 - d) * strength * takes;
                        r += c.R * k; g += c.G * k; b += c.B * k;
                    }
                    r = Math.Clamp(r, 0, 255); g = Math.Clamp(g, 0, 255); b = Math.Clamp(b, 0, 255);
                    double lum = 0.2126 * Math.Pow(r / 255, 2.2) + 0.7152 * Math.Pow(g / 255, 2.2) + 0.0722 * Math.Pow(b / 255, 2.2);
                    if (lum > most) { double k = Math.Pow(most / lum, 1 / 2.2); r *= k; g *= k; b *= k; }
                    int o = (j * w + i) * 4;
                    px[o] = (byte)b; px[o + 1] = (byte)g; px[o + 2] = (byte)r; px[o + 3] = 255;
                }
            }
            var pic = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            pic.Freeze();
            return pic;
        }

        static double Hash(int a, int b)
        {
            unchecked
            {
                uint n = (uint)(a * 374761393 + b * 668265263);
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0;
            }
        }

        public static Color Mix(Color a, Color b, double t) =>
            Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }
}
