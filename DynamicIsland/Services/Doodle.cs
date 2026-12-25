using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The Doodle look's paper: white, with a grey band behind the tabs whose lower edge was cut by hand. A still picture.</summary>
    public static class Doodle
    {
        /// <summary>The band is light enough for the dimmest words to stay easy to read on it.</summary>
        const byte Band = 0xDC;

        /// <summary>Where the band ends, in slow uneven steps rather than a smooth wave.</summary>
        static double Cut(double x) => 39 + 2.6 * Math.Sin(x * 0.011 + 0.6) + 1.5 * Math.Sin(x * 0.029 + 2.1) + 0.5 * Math.Sin(x * 0.11);

        public static BitmapSource Paint(Suit.Cut cut, double scale)
        {
            // The words picture is made taller than usual: a message lies on it too.
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 150) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            bool open = cut is Suit.Cut.Home or Suit.Cut.Page;
            var px = new byte[w * h * 4];
            Array.Fill(px, (byte)0xFF);
            if (open)
                for (int i = 0; i < w; i++)
                {
                    double end = Cut((i + 0.5) / scale) * scale;
                    for (int j = 0; j < h && j < end; j++)
                    {
                        double part = Math.Min(1, end - j); // the last spot is only partly covered, which keeps the edge smooth
                        byte v = (byte)Math.Round(255 - (255 - Band) * part);
                        int o = (j * w + i) * 4;
                        px[o] = (byte)(v - 3 * part);       // a touch warm
                        px[o + 1] = px[o + 2] = v;
                    }
                }
            var pic = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, px, w * 4);
            pic.Freeze();
            return pic;
        }
    }
}
