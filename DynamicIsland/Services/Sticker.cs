using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The Sticker look's still pictures: white paper with a pink grid, a pastel bar behind the tabs and a small blue window beside the music.</summary>
    public static class Sticker
    {
        public static readonly Color Line = C(0xA8506F), Pink = C(0xFBC4D8), Yellow = C(0xFFE9A3), Green = C(0xC5EFB4), Blue = C(0xC4DDFA), Shade = C(0xF9C4D9), Fill = C(0xF396B8);
        static readonly Color Grid = C(0xFCE4EE), Mint = C(0xBFEFE4), Cream = C(0xFFF0CB), Lilac = C(0xE4E2F8); // mint and pink alone would meet in grey

        public const double Bar = 40;
        /// <summary>The small window beside the music, from the middle of the island, and from its top and foot.</summary>
        const double PanelLeft = 134, PanelRight = 304, PanelTop = 47, PanelFoot = 13, Frame = 5;

        static Color C(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        static Color Mix(Color a, Color b, double k) => Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k));

        public static BitmapSource Paint(Suit.Cut cut, double scale, double islandHeight)
        {
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 420) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            var px = new int[w * h];
            // Words is as tall as the longest question, so that the grid does not end above its foot.
            bool bar = cut is Suit.Cut.Home or Suit.Cut.Page;
            // The grid: whole pixels, counted from the middle, so that it is the same on both sides.
            int step = Math.Max(4, (int)Math.Round(22 * scale)), thick = Math.Max(1, (int)Math.Round(1.3 * scale)), top = bar ? (int)Math.Round(Bar * scale) : 0;
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int a = ((i - w / 2) % step + step) % step, b = ((j - top) % step + step) % step;
                    Color c = a < thick || b < thick && j >= top + thick ? Grid : Colors.White;
                    if (j < top) { double k = (double)i / w * 2; c = k < 0.5 ? Mix(Mint, Lilac, k * 2) : k < 1 ? Mix(Lilac, Pink, k * 2 - 1) : Mix(Pink, Cream, k - 1); }
                    px[j * w + i] = 255 << 24 | c.R << 16 | c.G << 8 | c.B;
                }
            void Round(double x0, double y0, double x1, double y1, double r, Color c)
            {
                double cx = (x0 + x1) / 2, cy = (y0 + y1) / 2, hx = (x1 - x0) / 2 - r, hy = (y1 - y0) / 2 - r;
                for (int j = Math.Max(0, (int)(y0 * scale) - 1); j < Math.Min(h, (int)(y1 * scale) + 2); j++)
                    for (int i = Math.Max(0, (int)(x0 * scale) - 1); i < Math.Min(w, (int)(x1 * scale) + 2); i++)
                    {
                        double dx = Math.Abs((i + 0.5) / scale - cx) - hx, dy = Math.Abs((j + 0.5) / scale - cy) - hy;
                        double far = Math.Sqrt(Math.Max(dx, 0) * Math.Max(dx, 0) + Math.Max(dy, 0) * Math.Max(dy, 0)) + Math.Min(Math.Max(dx, dy), 0) - r;
                        double k = Math.Clamp(0.5 - far * scale, 0, 1); // how much of the pixel is inside
                        if (k <= 0) continue;
                        int o = px[j * w + i];
                        var m = Mix(Color.FromRgb((byte)(o >> 16), (byte)(o >> 8), (byte)o), c, k);
                        px[j * w + i] = 255 << 24 | m.R << 16 | m.G << 8 | m.B;
                    }
            }
            if (bar) Round(-9, Bar, size.Width + 9, Bar + 2, 0, Line);
            if (cut == Suit.Cut.Home)
            {
                double m = size.Width / 2, x0 = m + PanelLeft, x1 = m + PanelRight, y0 = PanelTop, y1 = islandHeight - PanelFoot;
                Round(x0 + 2, y0 + 3, x1 + 6, y1 + 6, 12, Shade);
                Round(x0 - 2, y0 - 2, x1 + 2, y1 + 2, 12, Line);
                Round(x0, y0, x1, y1, 10, Blue);
                Round(x0 + Frame - 1.6, y0 + Frame - 1.6, x1 - Frame + 1.6, y1 - Frame + 1.6, 7.6, Line);
                Round(x0 + Frame, y0 + Frame, x1 - Frame, y1 - Frame, 6, Colors.White);
            }
            var pic = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, px, w * 4);
            pic.Freeze();
            return pic;
        }

        /// <summary>Pink with paler stripes, for what a slider has filled.</summary>
        public static readonly Brush Stripes = MakeStripes();
        static Brush MakeStripes()
        {
            var g = new DrawingGroup();
            g.Children.Add(new GeometryDrawing(new SolidColorBrush(Fill), null, new RectangleGeometry(new Rect(0, 0, 10, 10))));
            g.Children.Add(new GeometryDrawing(new SolidColorBrush(Pink), null, Geometry.Parse("M0,10 L10,0 H5 L0,5 Z M10,10 V5 L5,10 Z")));
            var b = new DrawingBrush(g) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 10, 10), ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 10, 10) };
            b.Freeze();
            return b;
        }
    }
}
