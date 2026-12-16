using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>
    /// The Suit look: red knitted fabric with a raised web, lit from above. Each piece is worked out once, off the main thread, and is
    /// a still picture from then on. Wherever there are words, the fabric is kept dark enough to read them.
    /// </summary>
    public static class Suit
    {
        public enum Cut { Small, Words, Message, Home, Page }

        /// <summary>The greys used on fabric. The usual ones are too dim on red.</summary>
        public static readonly Color Secondary = Color.FromRgb(0xC9, 0xC1, 0xC4), Tertiary = Color.FromRgb(0xA8, 0x9F, 0xA3);

        /// <summary>The brightest the fabric may be behind small words, behind everything on a page, and behind large buttons.</summary>
        public const double MostWords = 0.055, MostPage = 0.033, MostButtons = 0.11;

        sealed class Pattern
        {
            public double W, H;                                    // in the page's own units
            public double X, Y;                                    // where the web starts, in half units like everything below
            public double First, Grow, Reach, Cord, Turn, Head;
            public double LampX, LampY, LampZ;
            public int Spokes;
            public bool Seam;                                      // red on the left, navy on the right
            public bool Spark;                                     // the black suit: black knit, a thin red web
            public (Rect at, double most)[] Quiet = Array.Empty<(Rect, double)>();
        }

        static Pattern For(Cut cut, bool floating, bool spark)
        {
            var p = For(cut, floating);
            if (spark) { p.Spark = true; p.Seam = false; p.Cord *= 0.6; }
            return p;
        }

        static Pattern For(Cut cut, bool floating) => cut switch
        {
            // The web comes out from behind the cover, and a seam runs between the music and the calendar.
            Cut.Home => new Pattern
            {
                W = 640, H = 228, X = 149, Y = 258, Spokes = 18, First = 25.4, Grow = 1.36, Reach = 900, Cord = 2.5, Turn = 0.02, Head = floating ? 10 : 58,
                LampX = -40, LampY = -190, LampZ = 430, Seam = true,
                Quiet = new[]
                {
                    (new Rect(22, 12, 596, 24), MostWords), (new Rect(140, 46, 316, 124), MostWords),
                    (new Rect(220, 174, 180, 34), MostButtons), (new Rect(468, 44, 154, 170), MostPage),
                },
            },
            // Everything else that is open. Words can be anywhere, so it is dark all over.
            Cut.Page => new Pattern
            {
                W = 880, H = 420, X = 880, Y = -40, Spokes = 26, First = 30, Grow = 1.40, Reach = 1000, Cord = 2.4, Turn = 0.01, Head = floating ? 10 : 46,
                LampX = 700, LampY = -190, LampZ = 430, Quiet = new[] { (new Rect(0, 0, 880, 420), MostPage) },
            },
            Cut.Message => new Pattern
            {
                W = 420, H = 80, X = 420, Y = -26, Spokes = 15, First = 30, Grow = 1.50, Reach = 560, Cord = 2.2, Turn = 0.03, Head = 1,
                LampX = 300, LampY = -180, LampZ = 300, Quiet = new[] { (new Rect(62, 12, 344, 56), 0.04) },
            },
            _ => new Pattern
            {
                W = 640, H = 64, X = 640, Y = -34, Spokes = 20, First = 40, Grow = 1.46, Reach = 620, Cord = 2.2, Turn = 0.01, Head = floating ? 1 : 10,
                LampX = 580, LampY = -120, LampZ = 260, Quiet = cut == Cut.Words ? new[] { (new Rect(0, 0, 640, 64), MostPage) } : Array.Empty<(Rect, double)>(),
            },
        };

        public static Size SizeOf(Cut cut) { var p = For(cut, false); return new Size(p.W, p.H); }

        /// <summary>The Colony look's armour: a dark bar across the top with a notch hanging from it, a soft charcoal plate with a
        /// lighter chest piece, a wide bat of our own drawing pressed faintly into it, thin seams, hatched panels in the lower corners,
        /// a small tab at each side and a thin light rim. A still picture, one spot per pixel of the screen. Everything behind words
        /// is kept dim, so that they stay easy to read.</summary>
        public static BitmapSource Armor(Cut cut, double scale, bool floating)
        {
            // The words picture is made taller than usual: a message lies on it too.
            var size = cut == Cut.Words ? new Size(SizeOf(cut).Width, 150) : SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            double W = size.Width, H = size.Height, mid = W / 2;
            bool home = cut == Cut.Home, page = cut == Cut.Page, open = home || page;
            var recessed = new System.Collections.Generic.List<(double x, double y)[]>();
            var hatched = new System.Collections.Generic.List<(double x, double y)[]>();
            var seams = new System.Collections.Generic.List<(double ax, double ay, double bx, double by)>();
            (double x, double y)[] chest = null, notch = null, bat = null;
            void Both(System.Collections.Generic.List<(double x, double y)[]> list, params (double x, double y)[] p)
            { list.Add(p); var m = new (double x, double y)[p.Length]; for (int i = 0; i < p.Length; i++) m[i] = (W - p[i].x, p[i].y); list.Add(m); }
            void Seam(double ax, double ay, double bx, double by) { seams.Add((ax, ay, bx, by)); seams.Add((W - ax, ay, W - bx, by)); }

            // The right half of the bat, from the top of the head round to the tail; the left is its mirror.
            var half = new (double x, double y)[] { (0, -2.5), (2, -3), (4, -8.5), (6, -2), (9.5, -3), (15, -8), (25, -13.5), (23, -6), (23.5, 1), (17.5, 0.5), (13.5, 5.5), (8.5, 4), (4, 7.5), (0, 13) };
            (double x, double y)[] Bat(double cx, double cy, double s)
            {
                var p = new (double x, double y)[half.Length * 2 - 2];
                for (int i = 0; i < half.Length; i++) p[i] = (cx + half[i].x * s, cy + half[i].y * s);
                for (int i = 1; i < half.Length - 1; i++) p[p.Length - i] = (cx - half[i].x * s, cy + half[i].y * s);
                return p;
            }

            if (open)
            {
                double cy = home ? 128 : 205, s = home ? 6 : 8.5;
                chest = home ? new (double, double)[] { (mid - 116, 50), (mid + 116, 50), (mid + 62, 134), (mid - 62, 134) }
                             : new (double, double)[] { (mid - 160, 50), (mid + 160, 50), (mid + 86, 214), (mid - 86, 214) };
                notch = new (double, double)[] { (mid - 80, 39), (mid + 80, 39), (mid + 70, 50), (mid - 70, 50) };
                bat = Bat(mid, cy, s);
            }
            if (home)
            {
                Both(recessed, (-4, 94), (13, 108), (13, 142), (-4, 156));
                Both(hatched, (-4, 100), (8, 111), (8, 139), (-4, 150));
                Both(hatched, (48, 212), (146, 212), (166, 232), (68, 232));
                Seam(28, 40, 6, 96); Seam(27, 196, 48, 212); Seam(48, 212, 4, 150);
                Seam(146, 212, 196, 212); Seam(196, 212, 216, 220); Seam(216, 220, 320, 220);
                Seam(mid - 116, 50, mid - 190, 92);
                Seam(mid + 292, 42, mid + 304, 62); Seam(mid + 304, 62, mid + 284, 196); Seam(mid + 284, 196, mid + 262, 232);
            }
            else if (page)
            {
                Both(hatched, (mid - 290, 340), (mid - 180, 340), (mid - 146, 424), (mid - 262, 424));
                Seam(mid - 180, 340, mid - 110, 340); Seam(mid - 110, 340, mid - 70, 366); Seam(mid - 70, 366, mid, 366);
                Seam(mid - 160, 50, mid - 270, 110);
            }
            else if (cut == Cut.Message)
            {
                Both(hatched, (-4, 56), (34, 56), (52, 84), (-4, 84));
                Seam(34, 56, 4, 14); Seam(96, 76, 124, 68); Seam(124, 68, W / 2, 68);
            }
            else if (cut == Cut.Words)
            {
                Both(hatched, (mid - 214, 60), (mid - 180, 60), (mid - 162, 86), (mid - 214, 86));
                Seam(mid - 162, 76, mid - 120, 70); Seam(mid - 120, 70, mid, 70);
            }
            else
            {
                bat = Bat(mid, 17, 1.15);
                Both(hatched, (mid - 128, -4), (mid - 100, -4), (mid - 72, 34), (mid - 100, 34));
                Seam(mid - 66, -4, mid - 46, 24); Seam(mid - 46, 24, mid - 20, 34);
            }

            static double ToSegment(double x, double y, double ax, double ay, double bx, double by)
            {
                double dx = bx - ax, dy = by - ay, len = dx * dx + dy * dy, t = len > 0 ? Math.Clamp(((x - ax) * dx + (y - ay) * dy) / len, 0, 1) : 0;
                return Math.Sqrt((x - ax - dx * t) * (x - ax - dx * t) + (y - ay - dy * t) * (y - ay - dy * t));
            }
            // How far a spot is from the edge of a shape: positive inside it.
            static double Depth((double x, double y)[] p, double x, double y)
            {
                bool inside = false; double best = 1e9;
                for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                {
                    if (p[i].y > y != p[j].y > y && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
                    best = Math.Min(best, ToSegment(x, y, p[i].x, p[i].y, p[j].x, p[j].y));
                }
                return inside ? best : -best;
            }

            // The island's own outline, for the rim: rounded at the bottom, and at the top too when it floats.
            double corner = floating ? 42 : 30, topEdge = floating ? 0 : -80;
            double Rim(double x, double y)
            {
                double qx = Math.Abs(x - mid) - (mid - corner), qy = Math.Abs(y - (topEdge + H) / 2) - ((H - topEdge) / 2 - corner);
                return corner - Math.Sqrt(Math.Pow(Math.Max(qx, 0), 2) + Math.Pow(Math.Max(qy, 0), 2)) - Math.Min(Math.Max(qx, qy), 0);
            }

            var px = new byte[w * h * 4];
            var cores = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, h, cores, py =>
            {
                var noise = new Random(py * 7919 + (int)cut * 31 + 3);
                double brushed = new Random(py * 31 + 5).NextDouble() - 0.5;      // the grain of the metal runs sideways
                for (int qx = 0; qx < w; qx++)
                {
                    double sum = 0;
                    for (int j = 0; j < 2; j++)
                        for (int i = 0; i < 2; i++)
                        {
                            double x = (qx + 0.25 + i * 0.5) / scale, y = (py + 0.25 + j * 0.5) / scale;
                            double v = 29 - 7 * Math.Clamp((y - 40) / (H - 40), 0, 1) + 9 * Math.Exp(-Math.Pow((x - mid) / (W * 0.27), 2) - Math.Pow((y - 66) / 90.0, 2));
                            if (chest != null)
                            {
                                double d = Depth(chest, x, y);
                                if (d > 0) v += 7 * Math.Clamp(1 - (y - 50) / (chest[2].y - 50), 0, 1) + (d < 1.2 ? 4 : 0);
                            }
                            if (bat != null)
                            {
                                double d = Depth(bat, x, y);
                                if (d > 0) v = v - (page ? 3 : 8) + 3 * Math.Exp(-d / 6);
                                if (Math.Abs(d) < 0.8) v += page ? 4 : 8; else if (d is <= -0.8 and > -5) v -= 3 * (1 + d / 5);
                            }
                            foreach (var p in recessed)
                            {
                                double d = Depth(p, x, y);
                                if (d > 0) v = 17; if (Math.Abs(d) < 0.8) v = 52;
                            }
                            foreach (var p in hatched)
                            {
                                double d = Depth(p, x, y);
                                if (d > 0) v = ((x + (x < mid ? y : -y) + 4000) % 5.4) < 2.4 ? 33 : 16;
                                if (Math.Abs(d) < 0.8) v = 54; else if (d is <= -0.8 and > -4) v *= 0.75;
                            }
                            foreach (var (ax, ay, bx, by) in seams)
                            {
                                double d = ToSegment(x, y, ax, ay, bx, by);
                                if (d < 0.7) v = 10; else if (d < 1.7) v += 11;          // a groove with a lit lip
                            }
                            if (open)
                            {
                                // the bar along the top, its lit lower edge, and the notch under it
                                if (y < 40) v = 17 - 3 * (y / 40);
                                else if (y < 48) v *= 0.72 + 0.28 * (y - 40) / 8;
                                if (y is >= 39.4 and < 40.6) v = 54;
                                double d = Depth(notch, x, y);
                                if (d > 0 && y >= 40.6) v = 19;
                                if (Math.Abs(d) < 0.8 && y >= 40.6) v = 56;
                            }
                            if (home)
                            {
                                double d = Rim(x, y);
                                if (d < 1.5) v = 66 - 20 * Math.Clamp(y / H, 0, 1); else if (d < 9) v *= 0.8 + 0.2 * (d - 1.5) / 7.5;
                            }
                            sum += v;
                        }
                    double g = Math.Clamp(sum / 4 + brushed * 1.4 + (noise.NextDouble() - 0.5) * 2.2, 0, 72);
                    int o = (py * w + qx) * 4;
                    px[o] = (byte)Math.Clamp(g * 1.07 + 0.5, 0, 255); px[o + 1] = (byte)Math.Clamp(g * 1.01 + 0.5, 0, 255); px[o + 2] = (byte)Math.Clamp(g * 0.98 + 0.5, 0, 255); px[o + 3] = 255;
                }
            });
            var bmp = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        /// <summary>The Sketch look's paper: near-black with a fine grain, a little cloudy, and now and then a pale fleck. One spot per
        /// pixel of the screen, so the grain stays sharp. It never gets brighter than #262626, so every word on it stays easy to read.</summary>
        public static BitmapSource Grain(Cut cut, double scale)
        {
            var size = SizeOf(cut);
            int w = (int)Math.Round(size.Width * scale), h = (int)Math.Round(size.Height * scale);
            var px = new byte[w * h * 4];
            var half = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, h, half, y =>
            {
                var r = new Random(y * 7919 + (int)cut * 104729 + 11);
                double v = y / scale;
                for (int x = 0; x < w; x++)
                {
                    double u = x / scale;
                    // soft clouds, as on paper, then the fine grain on top
                    double cloud = 1.6 * Math.Sin(u * 0.021 + v * 0.013) + 1.2 * Math.Sin(u * 0.047 - v * 0.031 + 1.7) + 0.8 * Math.Sin(u * 0.09 + v * 0.07 + 4.1);
                    double grain = (r.NextDouble() + r.NextDouble() + r.NextDouble() - 1.5) * 9;
                    double fleck = r.NextDouble() < 0.0035 ? 10 + r.NextDouble() * 14 : 0;
                    byte g = (byte)Math.Clamp(9 + cloud + grain + fleck, 0, 38);
                    int at = (y * w + x) * 4;
                    px[at] = px[at + 1] = px[at + 2] = g;
                    px[at + 3] = 255;
                }
            });
            var bmp = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        // The spokes are not evenly spread, or it looks like a target and not like a web.
        static readonly double[] Uneven = { -.133, -.084, .096, .026, -.13, -.021, -.007, -.109, .075, -.124, -.035, .005, -.022, .028, .076, .146, -.069, .048 };
        const double Sag = 0.17;

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Clamp((x - a) / (b - a), 0, 1);
            return t * t * (3 - 2 * t);
        }
        static double Mix(double a, double b, double t) => a + (b - a) * t;
        static double Round(double x) => Math.Sqrt(Math.Clamp(1 - x * x, 0, 1));
        static (double r, double g, double b) Lin(int hex) => (Math.Pow((hex >> 16 & 255) / 255.0, 2.2), Math.Pow((hex >> 8 & 255) / 255.0, 2.2), Math.Pow((hex & 255) / 255.0, 2.2));
        static readonly (double r, double g, double b) RedDeep = Lin(0x3A060B), RedLit = Lin(0xE0141F), NavyDeep = Lin(0x0A1226), NavyLit = Lin(0x24467F), CordColour = Lin(0x15161B), Shine = Lin(0xF2F4FF), Warm = Lin(0xFF6A5E);
        // The black suit: the knit is the dark part and the web is the colour.
        static readonly (double r, double g, double b) BlackDeep = Lin(0x030304), BlackLit = Lin(0x16171B), WebRed = Lin(0x5A0C16), RedSheen = Lin(0xC81E32), DimShine = Lin(0x8A8E9C);

        /// <summary>How far each side of the seam a point is. It bows out around the words, as the panel on a suit does.</summary>
        static double SeamAt(double y) => 919 - 150 * Math.Pow(Math.Abs((y - 215) / 240), 3);

        /// <summary>A fine six-sided knit, 1 in the middle of a stitch.</summary>
        static double Knit(double x, double y)
        {
            const double p = 4.6, q = p * 1.7320508;
            double best = 9;
            for (int o = 0; o < 2; o++)
            {
                double a = x / p + o * 0.5, b = y / q + o * 0.5;
                a = a - Math.Floor(a) - 0.5;
                b = (b - Math.Floor(b) - 0.5) * 1.7320508;
                best = Math.Min(best, a * a + b * b);
            }
            return Math.Clamp(1 - Math.Sqrt(best) / 0.58, 0, 1);
        }

        struct Spot { public float Height, Line, Cord, Side, Quiet, Most, Stitch; }

        static Spot Look(Pattern p, double[] edges, double x, double y)
        {
            var s = new Spot();

            // How close the nearest words are: 0 on them, 1 well away from them.
            double far = 1, most = 1.2;
            foreach (var (at, limit) in p.Quiet)
            {
                double dx = Math.Max(0, Math.Max(at.Left * 2 - x, x - at.Right * 2)), dy = Math.Max(0, Math.Max(at.Top * 2 - y, y - at.Bottom * 2));
                double k = Smooth(0, 34, Math.Sqrt(dx * dx + dy * dy));
                far = Math.Min(far, k);
                most = Math.Min(most, Math.Exp(Mix(Math.Log(limit), Math.Log(1.2), k)));
            }
            s.Most = (float)most;
            double still = Mix(0.34, 1, far);
            s.Quiet = (float)still;

            // The web: straight spokes, and rings that hang a little between them.
            double X = x - p.X, Y = y - p.Y, r = Math.Sqrt(X * X + Y * Y) + 1e-3;
            double a = Math.Atan2(Y, X) / (2 * Math.PI) + p.Turn;
            a = (a - edges[0]) - Math.Floor(a - edges[0]) + edges[0];
            int i = Math.Clamp((int)((a - edges[0]) * p.Spokes), 0, p.Spokes - 1);
            while (i > 0 && a < edges[i]) i--;
            while (i < p.Spokes - 1 && a >= edges[i + 1]) i++;
            double lo = edges[i], hi = edges[i + 1], t = (a - lo) / (hi - lo);
            double spoke = r < p.First * 0.6 ? 99 : r * Math.Sin(Math.Min(Math.Min(a - lo, hi - a) * 2 * Math.PI, Math.PI / 2));
            double k2 = Math.Log(r / (1 - Sag * 4 * t * (1 - t)) / p.First) / Math.Log(p.Grow);
            double slope = 4 * Sag * (1 - 2 * t) / Math.Max((hi - lo) * 2 * Math.PI, 0.05);
            double ring = k2 < -0.5 ? 99 : Math.Abs(k2 - Math.Round(k2)) * Math.Log(p.Grow) * r / Math.Sqrt(1 + slope * slope);

            double side = p.Seam ? SeamAt(y) - x : 999;
            double cord = p.Cord * Mix(1, 0.62, Smooth(150, p.Reach, r));
            double line = side > 2 ? Math.Min(spoke / 1.08, ring) / cord : 99;
            s.Side = (float)side;
            s.Cord = (float)cord;
            s.Line = (float)line;
            s.Stitch = (float)Knit(x, y);
            double red = Smooth(-0.6, 0.6, side);
            double puff = 1 - Math.Exp(-Math.Min(Math.Min(spoke, ring), 40) / 9);
            double fold = 5 * (Math.Sin(x * 0.0071 + y * 0.0113 + 0.6) + 0.7 * Math.Sin(x * 0.0167 - y * 0.0093 + 2.1) + 0.5 * Math.Sin(x * 0.0049 - y * 0.0211));
            s.Height = (float)(Round(Math.Min(line, 1)) * cord * Mix(0.35, 1, still) + puff * 2.6 * Mix(0.4, 1, still) * red + Round(Math.Min(Math.Abs(side) / 3.2, 1)) * 3.2
                + s.Stitch * 0.62 * Mix(0.4, 1, still) + fold);
            return s;
        }

        static double Pow(double v, int n) { double r = 1; while (n > 0) { if ((n & 1) == 1) r *= v; v *= v; n >>= 1; } return r; }

        public static BitmapSource Paint(Cut cut, double scale, bool floating, bool spark = false)
        {
            var p = For(cut, floating, spark);
            int w = (int)Math.Round(p.W * scale), h = (int)Math.Round(p.H * scale);
            int fine = scale < 1.6 ? 2 : 1;                       // the cords are thin: on an ordinary display they need smoothing
            int W = w * fine, H = h * fine;
            double step = 2 / (scale * fine);                     // half units from one spot to the next
            var edges = new double[p.Spokes + 1];
            for (int i = 0; i < p.Spokes; i++) edges[i] = (i + Uneven[i % Uneven.Length]) / p.Spokes;
            edges[p.Spokes] = edges[0] + 1;

            var spots = new Spot[W * H];
            var half = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) };
            Parallel.For(0, H, half, y => { for (int x = 0; x < W; x++) spots[y * W + x] = Look(p, edges, (x + 0.5) * step, (y + 0.5) * step); });

            var px = new byte[w * h * 4];
            Parallel.For(0, h, half, py =>
            {
                var noise = new Random(py * 7919 + 7);
                for (int qx = 0; qx < w; qx++)
                {
                    double R = 0, G = 0, B = 0;
                    for (int j = 0; j < fine; j++)
                        for (int i = 0; i < fine; i++)
                        {
                            Light(p, spots, W, H, qx * fine + i, py * fine + j, step, out double r, out double g, out double b);
                            R += r; G += g; B += b;
                        }
                    int at = (py * w + qx) * 4, n = fine * fine;
                    // A little noise hides the steps between dark shades.
                    px[at] = Byte(B / n, noise); px[at + 1] = Byte(G / n, noise); px[at + 2] = Byte(R / n, noise); px[at + 3] = 255;
                }
            });
            var bmp = BitmapSource.Create(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        static byte Byte(double v, Random noise) => (byte)Math.Clamp(Math.Pow(Math.Clamp(v, 0, 1), 1 / 2.2) * 255 + noise.NextDouble(), 0, 255);

        static void Light(Pattern p, Spot[] spots, int W, int H, int ix, int iy, double step, out double r, out double g, out double b)
        {
            ref var s = ref spots[iy * W + ix];
            int l = Math.Max(ix - 1, 0), m = Math.Min(ix + 1, W - 1), u = Math.Max(iy - 1, 0), d = Math.Min(iy + 1, H - 1);
            double nx = -(spots[iy * W + m].Height - spots[iy * W + l].Height) / ((m - l) * step), ny = -(spots[d * W + ix].Height - spots[u * W + ix].Height) / ((d - u) * step);
            double nl = 1 / Math.Sqrt(nx * nx + ny * ny + 1), nz = nl;
            nx *= nl; ny *= nl;

            double x = (ix + 0.5) * step, y = (iy + 0.5) * step;
            (double diffuse, double towards) Lamp(double lx, double ly, double lz)
            {
                lx -= x; ly -= y;
                double q = 1 / Math.Sqrt(lx * lx + ly * ly + lz * lz);
                lx *= q; ly *= q; lz *= q;
                double hz = lz + 1, e = 1 / Math.Sqrt(lx * lx + ly * ly + hz * hz);
                return (Math.Max(0, nx * lx + ny * ly + nz * lz), Math.Max(0, (nx * lx + ny * ly + nz * hz) * e));
            }
            var (dif, spec) = Lamp(p.LampX, p.LampY, p.LampZ);
            spec = Pow(spec, 46);
            double sheen = Pow(Lamp(p.LampX + 60, p.LampY, p.LampZ * 1.2).towards, 9);

            double cx = x - p.X + 30, cy = (y - p.Y) * 1.2, fall = Math.Exp(-Math.Pow(Math.Sqrt(cx * cx + cy * cy) / (p.Reach * 0.44), 1.5));
            double red = Smooth(-0.6, 0.6, s.Side), still = s.Quiet, kr = fall * 0.95 + 0.03, kn = Smooth(480, 60, Math.Abs(y - p.H * 0.3) + 60) * 0.55;
            double knit = 0.5 + 0.5 * Math.Pow(s.Stitch, 0.6), rim = Math.Exp(-Math.Clamp(s.Line - 1, 0, 9) * s.Cord / 3.2);
            double shade = s.Line > 1 ? 1 - 0.55 * rim * Mix(0.4, 1, still) : 1;
            double dark = Math.Max(Math.Sqrt(Math.Clamp(1.15 - s.Line, 0, 1)), Math.Clamp(1.2 - Math.Abs(s.Side) / 3.2, 0, 1)), cover = dark * Mix(0.72, 1, still);
            double white = spec * Mix(0.10, 1.5, dark) * Mix(0.12, 1, still) * Mix(0.35, 1, fall), warm = sheen * 0.05 * fall * (1 - dark), lit = dif * 1.25 + 0.05;
            double top = Mix(0.02, 1, Smooth(0, p.Head, y));       // black where it meets the edge of the screen

            double One(double nd, double nt, double rd, double rt, double c, double w, double o) =>
                (Mix(Mix(Mix(nd, nt, kn), Mix(rd, rt, kr), red) * knit * shade, c, cover) * lit + white * w + warm * o) * top;
            if (p.Spark)
            {
                // Mostly black: the web is a dark red that only shows where the light catches it.
                r = One(BlackDeep.r, BlackLit.r, BlackDeep.r, BlackLit.r, WebRed.r, DimShine.r, RedSheen.r);
                g = One(BlackDeep.g, BlackLit.g, BlackDeep.g, BlackLit.g, WebRed.g, DimShine.g, RedSheen.g);
                b = One(BlackDeep.b, BlackLit.b, BlackDeep.b, BlackLit.b, WebRed.b, DimShine.b, RedSheen.b);
            }
            else
            {
                r = One(NavyDeep.r, NavyLit.r, RedDeep.r, RedLit.r, CordColour.r, Shine.r, Warm.r);
                g = One(NavyDeep.g, NavyLit.g, RedDeep.g, RedLit.g, CordColour.g, Shine.g, Warm.g);
                b = One(NavyDeep.b, NavyLit.b, RedDeep.b, RedLit.b, CordColour.b, Shine.b, Warm.b);
            }

            // Never brighter than the words on it allow. It levels off slowly, so the web can still be seen.
            double bright = 0.2126 * r + 0.7152 * g + 0.0722 * b;
            if (s.Most < 1 && bright > 1e-6)
            {
                double k = s.Most * (1 - Math.Exp(-bright / s.Most)) / bright;
                r *= k; g *= k; b *= k;
            }
        }
    }
}
