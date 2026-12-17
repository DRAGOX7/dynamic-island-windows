using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>Where the island sits over the desktop picture: the picture (or its plain colour), how Windows lays it on the screen,
    /// and where the island's window is on that screen, all in screen pixels.</summary>
    public sealed record GlassScene(BitmapSource Wall, Color Plain, int Style, Rect Monitor, Point Window, double Scale, double IslandWidth);

    public static class Glass
    {
        /// <summary>The Glass look: the part of the desktop picture behind the island, frosted, bent a little near the edge as a lens
        /// would, kept dark enough under words, with a light rim. A still picture, one spot per pixel of the screen.</summary>
        public static BitmapSource Paint(Suit.Cut cut, double scale, bool floating, GlassScene scene)
        {
            var size = cut == Suit.Cut.Words ? new Size(Suit.SizeOf(cut).Width, 150) : Suit.SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            double W = size.Width, H = size.Height;

            // ---- the desktop picture behind it, small and blurred: one cell for every 4 points, with a margin for the bending
            const double Cell = 4, Margin = 32;
            int gw = (int)((W + 2 * Margin) / Cell) + 2, gh = (int)((H + 2 * Margin) / Cell) + 2;
            var grid = new double[gw * gh * 3];
            byte[] wall = null; int ww = 0, wh = 0;
            if (scene.Wall != null)
            {
                ww = scene.Wall.PixelWidth; wh = scene.Wall.PixelHeight;
                var conv = new FormatConvertedBitmap(scene.Wall, PixelFormats.Bgra32, null, 0);
                wall = new byte[ww * wh * 4];
                conv.CopyPixels(wall, ww * 4, 0);
            }
            double mw = scene.Monitor.Width, mh = scene.Monitor.Height;
            // how the picture is laid on the screen: 10 fill (the usual), 6 fit, 2 stretch, 0 centre
            double kx, ky, ox, oy;
            if (scene.Style == 2) { kx = mw / Math.Max(1, ww); ky = mh / Math.Max(1, wh); ox = oy = 0; }
            else
            {
                double k = scene.Style switch { 6 => Math.Min(mw / Math.Max(1, ww), mh / Math.Max(1, wh)), 0 => 1, _ => Math.Max(mw / Math.Max(1, ww), mh / Math.Max(1, wh)) };
                kx = ky = k; ox = (mw - ww * k) / 2; oy = (mh - wh * k) / 2;
            }
            double left = scene.Window.X - scene.Monitor.X + (880 / 2.0 - W / 2) * scene.Scale, top = scene.Window.Y - scene.Monitor.Y;
            for (int gy = 0; gy < gh; gy++)
                for (int gx = 0; gx < gw; gx++)
                {
                    double r = 0, g = 0, b = 0; int n = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                        {
                            double x = (gx * Cell - Margin + sx * Cell / 3) * scene.Scale + left, y = (gy * Cell - Margin + sy * Cell / 3) * scene.Scale + top;
                            int u = (int)((x - ox) / kx), v = (int)((Math.Max(0, y) - oy) / ky);
                            if (wall != null && u >= 0 && v >= 0 && u < ww && v < wh)
                            {
                                int o = (v * ww + u) * 4;
                                b += wall[o]; g += wall[o + 1]; r += wall[o + 2];
                            }
                            else { r += scene.Plain.R; g += scene.Plain.G; b += scene.Plain.B; }
                            n++;
                        }
                    int i = (gy * gw + gx) * 3;
                    grid[i] = r / n; grid[i + 1] = g / n; grid[i + 2] = b / n;
                }
            for (int pass = 0; pass < 3; pass++) grid = BoxBlur(grid, gw, gh, 2);

            // ---- the island's own outline, for the rim and the bending
            double corner = cut switch { Suit.Cut.Home or Suit.Cut.Page => floating ? 42 : 30, Suit.Cut.Words when H > 100 => 26, _ => H / 2 };
            double hTop = floating ? 0 : -80, mid = W / 2;
            double Rim(double x, double y)
            {
                double qx = Math.Abs(x - mid) - (mid - corner), qy = Math.Abs(y - (hTop + H) / 2) - ((H - hTop) / 2 - corner);
                return corner - Math.Sqrt(Math.Pow(Math.Max(qx, 0), 2) + Math.Pow(Math.Max(qy, 0), 2)) - Math.Min(Math.Max(qx, qy), 0);
            }

            var px = new byte[w * h * 4];
            var cores = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, h, cores, py =>
            {
                var noise = new Random(py * 7919 + (int)cut * 31 + 11);
                for (int qx = 0; qx < w; qx++)
                {
                    double x = (qx + 0.5) / scale, y = (py + 0.5) / scale;
                    double d = Rim(x, y), nx = Rim(x + 1, y) - Rim(x - 1, y), ny = Rim(x, y + 1) - Rim(x, y - 1), nl = Math.Sqrt(nx * nx + ny * ny) + 1e-9;
                    nx /= nl; ny /= nl;                                                     // points inwards
                    // a lens near the edge: what is behind is drawn in from further out
                    // (only on the music page, whose size never changes: elsewhere the island is not as wide as the picture)
                    double bend = cut == Suit.Cut.Home && d < 18 ? Math.Pow(1 - d / 18, 2) * 16 : 0;
                    double sx = x - nx * bend, sy = y - ny * bend;
                    var (r, g, b) = Sample(grid, gw, gh, (sx + Margin) / Cell, (sy + Margin) / Cell);
                    // livelier colour, then dark enough that words on it stay easy to read
                    double grey = (r + g + b) / 3;
                    r = grey + (r - grey) * 1.35; g = grey + (g - grey) * 1.35; b = grey + (b - grey) * 1.35;
                    r = Math.Clamp(r, 0, 255) * 0.55; g = Math.Clamp(g, 0, 255) * 0.55; b = Math.Clamp(b, 0, 255) * 0.55;
                    // a faint sheen from above, then dark enough that even coloured words on it stay easy to read
                    double sheen = 6 * Math.Exp(-Math.Max(0, y - Math.Max(0, hTop)) / (H * 0.35));
                    r += sheen; g += sheen; b += sheen + 2;
                    double lum = Lum(r, g, b), cap = 0.032;
                    if (lum > cap) { double k = Math.Pow(cap / lum, 1 / 2.2); r *= k; g *= k; b *= k; }
                    // the music page's own rim (the island's outline carries a fine light line everywhere else)
                    if (cut == Suit.Cut.Home)
                    {
                        double up = Math.Max(0, ny), rim = d < 1.3 ? 0.55 + 0.25 * up : d < 3.5 ? 0.10 * (1 - (d - 1.3) / 2.2) : 0;
                        r += (255 - r) * rim; g += (255 - g) * rim; b += (255 - b) * rim;
                    }
                    double grain = (noise.NextDouble() - 0.5) * 2.2;
                    int o = (py * w + qx) * 4;
                    px[o] = (byte)Math.Clamp(b + grain + 0.5, 0, 255); px[o + 1] = (byte)Math.Clamp(g + grain + 0.5, 0, 255); px[o + 2] = (byte)Math.Clamp(r + grain + 0.5, 0, 255); px[o + 3] = 255;
                }
            });
            var bmp = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        static double Lum(double r, double g, double b)
        {
            static double L(double c) { c /= 255; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(r) + 0.7152 * L(g) + 0.0722 * L(b);
        }

        static (double r, double g, double b) Sample(double[] grid, int gw, int gh, double fx, double fy)
        {
            fx = Math.Clamp(fx, 0, gw - 1.001); fy = Math.Clamp(fy, 0, gh - 1.001);
            int x0 = (int)fx, y0 = (int)fy; double tx = fx - x0, ty = fy - y0;
            double At(int x, int y, int c) => grid[(y * gw + x) * 3 + c];
            double Mix(int c) => (At(x0, y0, c) * (1 - tx) + At(x0 + 1, y0, c) * tx) * (1 - ty) + (At(x0, y0 + 1, c) * (1 - tx) + At(x0 + 1, y0 + 1, c) * tx) * ty;
            return (Mix(0), Mix(1), Mix(2));
        }

        static double[] BoxBlur(double[] src, int w, int h, int r)
        {
            var tmp = new double[src.Length]; var dst = new double[src.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        double s = 0; int n = 0;
                        for (int k = -r; k <= r; k++) { int xx = Math.Clamp(x + k, 0, w - 1); s += src[(y * w + xx) * 3 + c]; n++; }
                        tmp[(y * w + x) * 3 + c] = s / n;
                    }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    for (int c = 0; c < 3; c++)
                    {
                        double s = 0; int n = 0;
                        for (int k = -r; k <= r; k++) { int yy = Math.Clamp(y + k, 0, h - 1); s += tmp[(yy * w + x) * 3 + c]; n++; }
                        dst[(y * w + x) * 3 + c] = s / n;
                    }
            return dst;
        }
    }
}
