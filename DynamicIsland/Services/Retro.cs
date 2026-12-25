using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The Retro look's still pictures: cream paper with the line under the title bar, a cover in dots, and the dots that shade a slider.</summary>
    public static class Retro
    {
        public static readonly Color Ink = Color.FromRgb(0x33, 0x32, 0x2E), Cream = Color.FromRgb(0xFB, 0xF4, 0xE8);

        /// <summary>Where the line under the tabs lies, and how thick it is.</summary>
        public const double Bar = 40, Line = 2;
        /// <summary>The scroll bar of the music page: its left edge from the middle of the island, and its width.</summary>
        public const double ScrollLeft = 124, ScrollWidth = 16, ScrollArrow = 16;

        /// <summary>The order in which the dots of a 4 by 4 patch turn dark.</summary>
        static readonly int[] Order = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

        static int Bgra(Color c) => 255 << 24 | c.R << 16 | c.G << 8 | c.B;

        static BitmapSource Picture(int[] px, int w, int h, double scale)
        {
            var pic = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, px, w * 4);
            pic.Freeze();
            return pic;
        }

        public static BitmapSource Paint(Suit.Cut cut, double scale, double islandHeight)
        {
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 150) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            var px = new int[w * h];
            Array.Fill(px, Bgra(Cream));
            int ink = Bgra(Ink);
            void Box(double x0, double y0, double x1, double y1, Func<int, int, bool> dark = null)
            {
                for (int j = Math.Max(0, (int)Math.Round(y0 * scale)); j < Math.Min(h, (int)Math.Round(y1 * scale)); j++)
                    for (int i = Math.Max(0, (int)Math.Round(x0 * scale)); i < Math.Min(w, (int)Math.Round(x1 * scale)); i++)
                        if (dark == null || dark(i, j)) px[j * w + i] = ink;
            }
            if (cut is Suit.Cut.Home or Suit.Cut.Page) Box(0, Bar, size.Width, Bar + Line);
            if (cut == Suit.Cut.Home)
            {
                double x = size.Width / 2 + ScrollLeft, top = Bar + Line, foot = islandHeight;
                int cell = Cell(scale);
                Box(x, top + ScrollArrow, x + ScrollWidth, foot - ScrollArrow, (i, j) => (i / cell + j / cell) % 2 == 0);
                Box(x - Line, top, x, foot);
                Box(x + ScrollWidth, top, x + ScrollWidth + Line, foot);
                Box(x, top + ScrollArrow, x + ScrollWidth, top + ScrollArrow + 1.4);
                Box(x, foot - ScrollArrow - 1.4, x + ScrollWidth, foot - ScrollArrow);
                for (int k = 0; k < 5; k++) // two small arrows, in steps
                {
                    Box(x + 8 - 1 - k, top + 5 + k, x + 8 + 1 + k, top + 6 + k);
                    Box(x + 8 - 1 - k, foot - 6 - k, x + 8 + 1 + k, foot - 5 - k);
                }
            }
            return Picture(px, w, h, scale);
        }

        /// <summary>One dot of the shading, in whole pixels of the display.</summary>
        static int Cell(double scale) => Math.Max(1, (int)Math.Round(1.6 * scale));

        static (double scale, ImageBrush brush) _dots;
        /// <summary>The scale of the display the island is on. The dots are drawn in its own pixels.</summary>
        public static double Scale { get; set; } = 1;

        /// <summary>Ink dots in a chequered pattern, with nothing between them.</summary>
        public static Brush Dots
        {
            get
            {
                if (_dots.brush != null && _dots.scale == Scale) return _dots.brush;
                int cell = Cell(Scale), n = cell * 2;
                var px = new int[n * n];
                for (int i = 0; i < px.Length; i++) if ((i % n / cell + i / n / cell) % 2 == 0) px[i] = Bgra(Ink);
                var b = new ImageBrush(Picture(px, n, n, Scale)) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, n / Scale, n / Scale), Stretch = Stretch.Fill };
                b.Freeze();
                _dots = (Scale, b);
                return b;
            }
        }

        /// <summary>The middle of a cover, n by n: four bytes a dot, blue first.</summary>
        internal static byte[] Small(BitmapSource art, int n)
        {
            var v = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var dc = v.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, n, n));
                dc.DrawRectangle(new ImageBrush(art) { Stretch = Stretch.UniformToFill }, null, new Rect(0, 0, n, n));
            }
            var small = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32);
            small.Render(v);
            var c = new byte[n * n * 4];
            small.CopyPixels(c, n * 4, 0);
            return c;
        }

        /// <summary>A cover in ink dots on cream. Each dot is a whole number of the display's pixels, so it stays sharp.</summary>
        public static BitmapSource Dither(BitmapSource art, double side, double dot, double scale)
        {
            int full = Math.Max(1, (int)Math.Round(side * scale)), cell = Math.Max(1, (int)Math.Round(dot * scale)), n = (full + cell - 1) / cell;
            var c = Small(art, n);
            var light = new double[n * n];
            for (int i = 0; i < light.Length; i++) light[i] = (0.114 * c[i * 4] + 0.587 * c[i * 4 + 1] + 0.299 * c[i * 4 + 2]) / 255;
            // Its darkest parts become ink and its lightest paper, or a dark cover would be one black square.
            var sorted = (double[])light.Clone();
            Array.Sort(sorted);
            double low = sorted[sorted.Length * 4 / 100], high = sorted[sorted.Length * 96 / 100], span = Math.Max(0.12, high - low);
            int ink = Bgra(Ink), cream = Bgra(Cream);
            var px = new int[full * full];
            for (int j = 0; j < full; j++)
                for (int i = 0; i < full; i++)
                {
                    int a = i / cell, b = j / cell;
                    double l = 0.04 + 0.92 * Math.Clamp((light[b * n + a] - low) / span, 0, 1);
                    px[j * full + i] = l > (Order[b % 4 * 4 + a % 4] + 0.5) / 16 ? cream : ink;
                }
            return Picture(px, full, full, scale);
        }
    }
}
