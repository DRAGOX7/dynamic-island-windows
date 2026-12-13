using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>
    /// The Ink look: glossy black liquid. The island itself stays black; these are the wet parts of it, as see-through pictures that sit at
    /// its corners: light caught on the surface, drops, and strands that creep along the top of the screen. Each is worked out once.
    /// </summary>
    public static class Ink
    {
        public enum Piece { TopLeft, TopRight, LowLeft, LowRight, SmallTopLeft, SmallTopRight, SmallLowLeft, SmallLowRight, DropTop, DropLow, Grip }

        /// <summary>Size of a piece, and the point in it that sits on the island's corner, in the window's own units.</summary>
        public static (double w, double h, double x, double y) Frame(Piece p) => p switch
        {
            Piece.TopLeft => (112, 26, 100, 0),
            Piece.TopRight => (112, 26, 12, 0),
            Piece.LowLeft => (330, 226, 22, 176),
            Piece.LowRight => (290, 234, 268, 176),
            Piece.SmallTopLeft => (64, 16, 54, 0),
            Piece.SmallTopRight => (64, 16, 10, 0),
            Piece.SmallLowLeft => (64, 48, 4, 26),
            Piece.SmallLowRight => (64, 54, 60, 26),
            Piece.DropTop => (420, 30, 210, 0),
            Piece.DropLow => (420, 50, 210, 24),
            _ => (250, 228, 0, 0),
        };

        // Everything below is in half units, with the island's corner at 0,0 and y pointing down.

        sealed class Strand { public double[] X, Y, R; }

        /// <summary>A curved thread that gets thinner, as a row of points.</summary>
        static Strand Thread(double[] at, double[] thick)
        {
            const int n = 26;
            var s = new Strand { X = new double[n], Y = new double[n], R = new double[n] };
            int m = at.Length / 2;
            for (int i = 0; i < n; i++)
            {
                double u = i / (n - 1.0);
                var q = (double[])at.Clone();
                for (int k = m - 1; k > 0; k--)
                    for (int j = 0; j < k * 2; j++) q[j] = q[j] * (1 - u) + q[j + 2] * u;
                s.X[i] = q[0]; s.Y[i] = q[1];
                double v = u * (thick.Length - 1);
                int a = Math.Min((int)v, thick.Length - 2);
                s.R[i] = thick[a] + (thick[a + 1] - thick[a]) * (v - a);
            }
            return s;
        }

        static double Bell(Random r) => Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());

        /// <summary>A raised strand under the surface, with one or two branches.</summary>
        static void Vein(List<Strand> into, Random rnd, double x, double y, double angle, double length, double r, double bend, int branches)
        {
            const int n = 5;
            var at = new double[(n + 1) * 2];
            at[0] = x; at[1] = y;
            double a = angle;
            for (int i = 1; i <= n; i++)
            {
                a += bend + Bell(rnd) * 0.07;
                at[i * 2] = at[i * 2 - 2] + Math.Cos(a) * length / n;
                at[i * 2 + 1] = at[i * 2 - 1] + Math.Sin(a) * length / n;
            }
            var s = Thread(at, new[] { r, r * 0.8, r * 0.5, r * 0.12 });
            into.Add(s);
            for (int i = 0; i < branches; i++)
            {
                int j = rnd.Next(1, 4), k = j * 5;
                Vein(into, rnd, s.X[k], s.Y[k], angle + bend * j + (rnd.Next(2) == 0 ? -1 : 1) * (0.22 + rnd.NextDouble() * 0.2), length * (0.4 + rnd.NextDouble() * 0.2), r * 0.6, bend, branches - 1);
            }
        }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }

        /// <summary>Along the side and the bottom of a page there is never anything to read.</summary>
        static double Margin(double x, double y) => Math.Max(Smooth(42, 30, x), Smooth(-38, -28, y));

        /// <summary>How deep inside a box with round corners a point is.</summary>
        static double Box(double x, double y, double x0, double y0, double x1, double y1, double r)
        {
            double dx = Math.Max(x0 + r - x, x - (x1 - r)), dy = Math.Max(y0 + r - y, y - (y1 - r));
            return r - Math.Sqrt(Math.Pow(Math.Max(dx, 0), 2) + Math.Pow(Math.Max(dy, 0), 2)) - Math.Min(Math.Max(dx, dy), 0);
        }

        sealed class Sheet
        {
            public int W, H;
            public double Step, X0, Y0;
            public double X(int i) => X0 + (i + 0.5) * Step;
            public double Y(int j) => Y0 + (j + 0.5) * Step;
        }

        /// <summary>Melts the threads into what is already there, so they grow out of it and don't just lie on top.</summary>
        static void Melt(Sheet s, float[] depth, List<Strand> strands, double soft)
        {
            var sum = new double[depth.Length];
            for (int i = 0; i < sum.Length; i++) sum[i] = Math.Exp(Math.Clamp(depth[i] / soft, -30, 8));
            foreach (var t in strands)
            {
                double lx = double.MaxValue, hx = double.MinValue, ly = lx, hy = hx;
                for (int i = 0; i < t.X.Length; i++) { lx = Math.Min(lx, t.X[i]); hx = Math.Max(hx, t.X[i]); ly = Math.Min(ly, t.Y[i]); hy = Math.Max(hy, t.Y[i]); }
                const double pad = 46;
                int i0 = Math.Max(0, (int)((lx - pad - s.X0) / s.Step)), i1 = Math.Min(s.W, (int)((hx + pad - s.X0) / s.Step)), j0 = Math.Max(0, (int)((ly - pad - s.Y0) / s.Step)), j1 = Math.Min(s.H, (int)((hy + pad - s.Y0) / s.Step));
                for (int j = j0; j < j1; j++)
                    for (int i = i0; i < i1; i++)
                    {
                        double x = s.X(i), y = s.Y(j), best = -1e3;
                        for (int k = 0; k < t.X.Length - 1; k++)
                        {
                            double vx = t.X[k + 1] - t.X[k], vy = t.Y[k + 1] - t.Y[k], px = x - t.X[k], py = y - t.Y[k];
                            double u = Math.Clamp((px * vx + py * vy) / Math.Max(vx * vx + vy * vy, 1e-6), 0, 1);
                            double ex = px - u * vx, ey = py - u * vy;
                            best = Math.Max(best, t.R[k] + (t.R[k + 1] - t.R[k]) * u - Math.Sqrt(ex * ex + ey * ey));
                        }
                        sum[j * s.W + i] += Math.Exp(Math.Clamp(best / soft, -30, 8)) * Math.Clamp(1 + best / pad, 0, 1);
                    }
            }
            for (int i = 0; i < sum.Length; i++) depth[i] = (float)(soft * Math.Log(sum[i] + 1e-9));
        }

        static void Blur(float[] v, int w, int h, double sigma)
        {
            int n = Math.Max(1, (int)Math.Ceiling(sigma * 2.6));
            var k = new double[n + 1];
            double all = 0;
            for (int i = 0; i <= n; i++) { k[i] = Math.Exp(-i * i / (2 * sigma * sigma)); all += i == 0 ? k[i] : 2 * k[i]; }
            var t = new float[v.Length];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double s = 0;
                    for (int d = -n; d <= n; d++) s += v[j * w + Math.Clamp(i + d, 0, w - 1)] * k[Math.Abs(d)];
                    t[j * w + i] = (float)(s / all);
                }
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double s = 0;
                    for (int d = -n; d <= n; d++) s += t[Math.Clamp(j + d, 0, h - 1) * w + i] * k[Math.Abs(d)];
                    v[j * w + i] = (float)(s / all);
                }
        }

        /// <summary>What the liquid reflects: a dark room with one long window overhead, and a little cold light from below and the side.</summary>
        static (double r, double g, double b) Room(double nx, double ny, double nz)
        {
            double rx = 2 * nz * nx, ry = 2 * nz * ny;
            double top = Smooth(-0.50, -0.62, ry) * Smooth(-0.97, -0.88, ry) * Smooth(-0.85, -0.25, rx) * Smooth(1.0, 0.5, rx) * 1.15;
            double low = Smooth(0.72, 0.84, ry) * Smooth(0.995, 0.93, ry) * 0.10, left = Smooth(-0.80, -0.9, rx) * Smooth(0.5, 0.1, Math.Abs(ry)) * 0.10;
            double haze = Math.Pow(Math.Clamp(-ry, 0, 1), 2) * 0.045, rim = Math.Pow(Math.Clamp(1 - nz, 0, 1), 3) * 0.10;
            return (top * 0.858 + low * 0.254 + left * 0.493 + haze * 0.280 + rim * 0.114,
                    top * 0.896 + low * 0.363 + left * 0.563 + haze * 0.389 + rim * 0.160,
                    top * 1.000 + low * 0.688 + left * 0.825 + haze * 0.741 + rim * 0.333);
        }

        /// <summary>Paints one piece. The radius is that of the island's lower corners.</summary>
        public static BitmapSource Paint(Piece piece, double scale, double radius)
        {
            var (w, h, ax, ay) = Frame(piece);
            int pw = (int)Math.Round(w * scale), ph = (int)Math.Round(h * scale), fine = scale < 1.6 ? 3 : 2;
            var s = new Sheet { W = pw * fine, H = ph * fine, Step = 2 / (scale * fine), X0 = -ax * 2, Y0 = -ay * 2 };
            var rnd = new Random(piece is Piece.LowRight or Piece.SmallLowRight ? 5 : 11);
            double r = radius * 2, fat = 30, far = 4000;
            var drops = new List<Strand>();
            var veins = new List<Strand>();
            Func<double, double, double> inside = (_, _) => -60, calm = (_, _) => 1;

            switch (piece)
            {
                case Piece.TopLeft:
                    inside = (x, y) => x;
                    drops.Add(Thread(new double[] { -2, 0, -46, 5, -92, 3, -182, 1 }, new[] { 15, 8, 4, 0.8 }));
                    drops.Add(Thread(new double[] { -10, 8, -46, 20, -66, 12, -92, 20 }, new[] { 9, 5, 2.6, 0.7 }));
                    break;
                case Piece.TopRight:
                    inside = (x, y) => -x;
                    drops.Add(Thread(new double[] { 2, 0, 46, 6, 100, 3, 190, 1 }, new[] { 15, 8, 4, 0.8 }));
                    drops.Add(Thread(new double[] { 12, 8, 46, 22, 70, 12, 102, 22 }, new[] { 9, 5, 2.6, 0.7 }));
                    break;
                case Piece.SmallTopLeft:
                    inside = (x, y) => x;
                    drops.Add(Thread(new double[] { 2, 0, -24, 4, -50, 3, -96, 1 }, new[] { 12, 6, 3, 0.7 }));
                    drops.Add(Thread(new double[] { -4, 6, -26, 14, -38, 8, -54, 13 }, new[] { 7, 4, 2, 0.6 }));
                    break;
                case Piece.SmallTopRight:
                    inside = (x, y) => -x;
                    drops.Add(Thread(new double[] { -2, 0, 24, 4, 54, 3, 100, 1 }, new[] { 12, 6, 3, 0.7 }));
                    drops.Add(Thread(new double[] { 4, 6, 24, 15, 40, 8, 58, 14 }, new[] { 7, 4, 2, 0.6 }));
                    break;
                case Piece.LowLeft:
                    inside = (x, y) => Box(x, y, 0, -far, far, 0, r);
                    drops.Add(Thread(new double[] { 77, -8, 80, 20, 76, 42, 78, 64 }, new[] { 22, 5, 2.4, 5.2 }));
                    drops.Add(Thread(new double[] { 131, -4, 133, 8, 132, 16 }, new[] { 18, 7, 3.4 }));
                    Vein(veins, rnd, 21, -18, 0.01, 380, 11, 0, 0);
                    Vein(veins, rnd, 12, -56, -1.52, 250, 9, 0.004, 1);
                    Vein(veins, rnd, 14, -130, -1.50, 190, 6, 0.004, 0);
                    Vein(veins, rnd, 59, -7, -0.005, 560, 7, -0.004, 0);
                    calm = (x, y) => Smooth(620, 480, x) * Smooth(-350, -290, y) * Margin(x, y);
                    break;
                case Piece.LowRight:
                    inside = (x, y) => Box(x, y, -far, -far, 0, 0, r);
                    drops.Add(Thread(new double[] { -68, -16, -64, 30, -68, 56, -66, 92 }, new[] { 24, 5, 2, 4.6 }));
                    drops.Add(Thread(new double[] { -116, -4, -114, 10, -116, 22 }, new[] { 18, 6, 3.6 }));
                    Vein(veins, rnd, -18, -18, 3.135, 330, 11, 0, 0);
                    Vein(veins, rnd, -12, -41, -1.60, 250, 9, -0.004, 1);
                    Vein(veins, rnd, -22, -7, 3.145, 480, 6, 0.003, 0);
                    calm = (x, y) => Smooth(-530, -400, x) * Smooth(-350, -290, y) * Margin(-x, y);
                    break;
                case Piece.SmallLowLeft:
                    inside = (x, y) => Box(x, y, 0, -far, far, 0, r);
                    fat = 20;
                    drops.Add(Thread(new double[] { 60, -6, 62, 10, 60, 24 }, new[] { 14, 4, 4.2 }));
                    Vein(veins, rnd, 12, -15, 0.02, 108, 6, 0, 0);
                    calm = (x, y) => Smooth(120, 84, x) * Smooth(-24, -16, y);
                    break;
                case Piece.SmallLowRight:
                    inside = (x, y) => Box(x, y, -far, -far, 0, 0, r);
                    fat = 20;
                    drops.Add(Thread(new double[] { -58, -6, -56, 18, -59, 40 }, new[] { 14, 3.4, 4.4 }));
                    Vein(veins, rnd, -10, -14, 3.14, 104, 6, 0, 0);
                    calm = (x, y) => Smooth(-112, -80, x) * Smooth(-24, -16, y);
                    break;
                case Piece.DropTop:
                    inside = (x, y) => Box(x, y, -420, 0, 420, far, r);
                    fat = 20;
                    drops.Add(Thread(new double[] { 0, -40, 0, -10, 0, 14 }, new double[] { 5, 8, 26 }));
                    // the window is seen mostly on one side of it
                    calm = (x, y) => Smooth(34, 18, y) * (0.10 + 0.80 * Math.Exp(-Math.Pow((x + 270) / 85, 2)) + 0.40 * Math.Exp(-Math.Pow((x - 320) / 45, 2)));
                    break;
                case Piece.DropLow:
                    inside = (x, y) => Box(x, y, -420, -far, 420, 0, r);
                    fat = 20;
                    drops.Add(Thread(new double[] { 50, -8, 52, 16, 50, 36 }, new[] { 18, 4, 4.4 }));
                    drops.Add(Thread(new double[] { -214, -6, -213, 4, -214, 10 }, new double[] { 16, 6, 3 }));
                    Vein(veins, rnd, 385, -22, 3.10, 190, 6, 0.01, 0);
                    Vein(veins, rnd, -372, -16, 0.02, 200, 6, 0, 0);
                    calm = (x, y) => Smooth(-30, -18, y);
                    break;
                case Piece.Grip:
                    // Five fingers of it, over the corner of the cover, and what runs along under them. Nothing is written there.
                    Vein(veins, rnd, 21, 436, -0.06, 300, 12, 0.004, 1);
                    Vein(veins, rnd, 29, 420, -0.13, 200, 9, 0.05, 1);
                    calm = (x, y) => y > 366 ? Smooth(262, 200, x) : 1;
                    inside = (x, y) => -60;
                    fat = 17;
                    drops.Add(Thread(new double[] { 9, 400, 35, 380, 59, 366 }, new double[] { 34, 30, 12 }));
                    drops.Add(Thread(new double[] { 21, 385, 42, 340, 35, 280, 59, 236, 55, 196 }, new[] { 26, 17, 11, 7, 1.5 }));
                    drops.Add(Thread(new double[] { 39, 372, 69, 318, 89, 300, 97, 262 }, new[] { 20, 11, 6, 1.4 }));
                    drops.Add(Thread(new double[] { 44, 378, 99, 338, 131, 326, 163, 296 }, new[] { 22, 12, 7, 1.4 }));
                    drops.Add(Thread(new double[] { 44, 385, 109, 366, 179, 372, 229, 346 }, new[] { 24, 15, 9, 1.6 }));
                    break;
            }

            int n = s.W * s.H;
            double spot = 1 / s.Step;                              // spots in half a unit
            var own = new float[n];
            for (int j = 0; j < s.H; j++) for (int i = 0; i < s.W; i++) own[j * s.W + i] = (float)inside(s.X(i), s.Y(j));
            var depth = new float[n];
            for (int i = 0; i < n; i++) depth[i] = Math.Min(own[i], 60);
            Melt(s, depth, drops, 7);
            // Where a drop leaves the island it is solid for a little way inside too, or the edge between them would show.
            var joint = new float[n];
            for (int i = 0; i < n; i++) joint[i] = own[i] > 0 && own[i] < 8 ? (float)(Smooth(0.15, 0.8, depth[i] - own[i]) * Smooth(8, 4, own[i])) : 0;
            Blur(depth, s.W, s.H, 0.6 * spot);

            var high = new float[n];
            for (int i = 0; i < n; i++) { double e = Math.Clamp(depth[i], 0, fat) / fat; high[i] = (float)(fat * 0.85 * Math.Sqrt(Math.Clamp(1 - (1 - e) * (1 - e), 0, 1))); }
            if (veins.Count > 0)
            {
                var v = new float[n];
                Array.Fill(v, -40f);
                Melt(s, v, veins, 3);
                for (int i = 0; i < n; i++)
                {
                    double q = Math.Clamp(v[i], 0, 9) / 9, skirt = Math.Exp(-Math.Clamp(-v[i], 0, 60) / 9) * 3;
                    high[i] += (float)(v[i] > 0 ? Math.Sqrt(q * (2 - q)) * 9 + 3 : skirt);
                }
            }
            Blur(high, s.W, s.H, 0.9 * spot);

            var px = new byte[pw * ph * 4];
            Parallel.For(0, ph, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, y =>
            {
                for (int x = 0; x < pw; x++)
                {
                    double R = 0, G = 0, B = 0, A = 0;
                    for (int v = 0; v < fine; v++)
                        for (int u = 0; u < fine; u++)
                        {
                            int i = x * fine + u, j = y * fine + v, at = j * s.W + i;
                            int l = Math.Max(i - 1, 0), m = Math.Min(i + 1, s.W - 1), t = Math.Max(j - 1, 0), d = Math.Min(j + 1, s.H - 1);
                            double nx = -(high[j * s.W + m] - high[j * s.W + l]) / ((m - l) * s.Step), ny = -(high[d * s.W + i] - high[t * s.W + i]) / ((d - t) * s.Step), q = 1 / Math.Sqrt(nx * nx + ny * ny + 1);
                            var (cr, cg, cb) = Room(nx * q, ny * q, q);
                            double X = s.X(i), Y = s.Y(j), solid = own[at] > 0 ? joint[at] : Smooth(-0.8, 0.8, depth[at]);
                            bool onGrip = piece == Piece.Grip;
                            double lit = calm(X, Y) * (onGrip ? Math.Max(solid, Smooth(364, 376, Y)) : own[at] > 0 ? Math.Max(joint[at], Smooth(0.5, 5, own[at])) : solid);
                            if (piece is Piece.TopLeft or Piece.TopRight or Piece.SmallTopLeft or Piece.SmallTopRight) lit *= own[at] > 0 ? 0 : Smooth(0, 8, Y);
                            if (piece == Piece.Grip) { double page = Smooth(-0.5, 0.5, Box(X, Y, 0, -far, far, 456, r)); lit *= page; solid *= page; }
                            R += cr * lit; G += cg * lit; B += cb * lit; A += solid;
                        }
                    int k = fine * fine, o = (y * pw + x) * 4;
                    byte b = Level(B / k), g = Level(G / k), e = Level(R / k);
                    px[o] = b; px[o + 1] = g; px[o + 2] = e;
                    // Inside the island only the light is drawn: it is black there already, whatever shape it has at that moment.
                    px[o + 3] = (byte)Math.Max(Math.Round(Math.Min(1, A / k) * 255), Math.Max(b, Math.Max(g, e)));
                }
            });
            var bmp = BitmapSource.Create(pw, ph, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, pw * 4);
            bmp.Freeze();
            return bmp;
        }

        static byte Level(double v) => v < 0.0004 ? (byte)0 : (byte)Math.Clamp(Math.Round(Math.Pow(Math.Clamp(v, 0, 1), 1 / 2.2) * 255), 0, 255);
    }
}
