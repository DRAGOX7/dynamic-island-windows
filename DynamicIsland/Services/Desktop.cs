using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The Window look's still pictures: grey with a blue title bar and a sunken panel, and a cover in large pixels.</summary>
    public static class Desktop
    {
        public static readonly Color Ink = C(0x10131C), Grey = C(0xD5D3CE), Light = C(0xFFFFFF), Dark = C(0x8B8983), Blue = C(0x1E4DB7), Panel = C(0xF4F3F0);
        static readonly Color Shine = C(0x3E6DD8);

        public const double Bar = 40;
        /// <summary>The sunken panel beside the music, from the middle of the island, and from its top and foot.</summary>
        const double PanelLeft = 135, PanelRight = 307, PanelTop = 47, PanelFoot = 12;

        static Color C(int rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        public static BitmapSource Paint(Suit.Cut cut, double scale, double islandHeight)
        {
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 150) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            var px = new int[w * h];
            void Box(double x0, double y0, double x1, double y1, Color c)
            {
                int v = 255 << 24 | c.R << 16 | c.G << 8 | c.B, a = Math.Max(0, (int)Math.Round(x0 * scale)), b = Math.Min(w, (int)Math.Round(x1 * scale));
                for (int j = Math.Max(0, (int)Math.Round(y0 * scale)); j < Math.Min(h, (int)Math.Round(y1 * scale)); j++)
                    for (int i = a; i < b; i++) px[j * w + i] = v;
            }
            Box(0, 0, size.Width, size.Height, Grey);
            if (cut is Suit.Cut.Home or Suit.Cut.Page)
            {
                Box(0, 0, size.Width, Bar, Blue);
                Box(0, 4, size.Width, 6, Shine);
            }
            if (cut == Suit.Cut.Home)
            {
                double m = size.Width / 2, x0 = m + PanelLeft, x1 = m + PanelRight, y0 = PanelTop, y1 = islandHeight - PanelFoot;
                Box(x0 - 2, y0 - 2, x1 + 2, y1 + 2, Ink);
                Box(x0, y0, x1, y1, Dark);
                Box(x0 + 2, y0 + 2, x1, y1, Light);
                Box(x0 + 2, y0 + 2, x1 - 2, y1 - 2, Panel);
            }
            var pic = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, px, w * 4);
            pic.Freeze();
            return pic;
        }

        /// <summary>A cover in large pixels, each a whole number of the display's own.</summary>
        public static BitmapSource Pixels(BitmapSource art, double side, double dot, double scale)
        {
            int full = Math.Max(1, (int)Math.Round(side * scale)), cell = Math.Max(1, (int)Math.Round(dot * scale)), n = (full + cell - 1) / cell;
            var c = Retro.Small(art, n);
            var px = new int[full * full];
            for (int j = 0; j < full; j++)
                for (int i = 0; i < full; i++)
                {
                    int o = (j / cell * n + i / cell) * 4;
                    px[j * full + i] = 255 << 24 | c[o + 2] << 16 | c[o + 1] << 8 | c[o];
                }
            var pic = BitmapSource.Create(full, full, 96 * scale, 96 * scale, PixelFormats.Bgra32, null, px, full * 4);
            pic.Freeze();
            return pic;
        }

        /// <summary>The colours of a level meter, in lit blocks: green, then yellow, then red at the top.</summary>
        public static readonly Brush Meter = MakeMeter();
        static Brush MakeMeter()
        {
            var g = new DrawingGroup();
            for (int i = 0; i < 6; i++)
                g.Children.Add(new GeometryDrawing(new SolidColorBrush(C(i < 1 ? 0xE7424F : i < 3 ? 0xF2C230 : 0x3DBB63)), null, new RectangleGeometry(new Rect(0, i * 3.7, 104, 2.6))));
            var b = new DrawingBrush(g) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 104, 22), ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 104, 22), Stretch = Stretch.None, TileMode = TileMode.None };
            b.Freeze();
            return b;
        }
    }
}
