using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>The other half of the ink: one picture of it, drawn in small squares and only where there is an edge to see.</summary>
    public sealed partial class Ink
    {
        const int Tile = 16, Wide = Tile + 2;
        int[] _px = Array.Empty<int>();
        int _w, _h;
        Int32Rect _was;
        static readonly byte[] Levels = MakeLevels();

        static byte[] MakeLevels()
        {
            var l = new byte[2049];
            for (int i = 1; i < l.Length; i++) l[i] = (byte)Math.Round(255 * Math.Pow(i / 2048.0, 1 / 2.2));
            return l;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static byte Level(float v) => Levels[(int)(Math.Clamp(v, 0, 1) * 2048)];
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Soft(float a, float b, float x) { float t = (x - a) / (b - a); t = t < 0 ? 0 : t > 1 ? 1 : t; return t * t * (3 - 2 * t); }

        /// <summary>The next picture starts empty.</summary>
        public void Renew() => _w = 0;

        /// <summary>How deep inside a box with round corners a point is.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static float Box(float x, float y, float x0, float y0, float x1, float y1, float r)
        {
            float dx = Math.Max(x0 + r - x, x - (x1 - r)), dy = Math.Max(y0 + r - y, y - (y1 - r));
            float ox = Math.Max(dx, 0), oy = Math.Max(dy, 0);
            return r - MathF.Sqrt(ox * ox + oy * oy) - Math.Min(Math.Max(dx, dy), 0);
        }

        /// <summary>Two surfaces melt together where they meet. The second number is how round the surface is there.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static void Melt(ref float a, ref float fa, float b, float fb, float k)
        {
            float w = Math.Clamp(0.5f + 0.5f * (b - a) / k, 0, 1), h = Math.Max(k - Math.Abs(a - b), 0) / k;
            float more = h * h * k * 0.25f;
            a = Math.Max(a, b) + more;
            fa += (fb - fa) * w + more; // what grows deeper gets rounder too, or the middle of it would be flat
        }

        /// <summary>Melts a strand in. It flows widely where it leaves the edge and stays a rope of its own further out.</summary>
        static void Melt(ref float a, ref float fa, in Piece p, float x, float y)
        {
            var s = p.Strand;
            float[] X = s.X, Y = s.Y, R = s.R, Short = s.Short;
            float best = -1e3f, round = 4, along = 0;
            for (int i = p.From; i < p.To; i++)
            {
                float vx = X[i + 1] - X[i], vy = Y[i + 1] - Y[i], px = x - X[i], py = y - Y[i], u = (px * vx + py * vy) * Short[i];
                u = u < 0 ? 0 : u > 1 ? 1 : u;
                float ex = px - u * vx, ey = py - u * vy, r = R[i] + (R[i + 1] - R[i]) * u, d = r - MathF.Sqrt(ex * ex + ey * ey);
                if (d > best) { best = d; round = r; along = i + u; }
            }
            if (a - best > s.Blend) return; // too far away to matter
            along /= s.X.Length - 1;
            Melt(ref a, ref fa, best, Math.Max(round, 0.6f), s.Blend * (1 - 0.72f * Math.Min(1, along * 1.5f)));
        }

        /// <summary>The part of a strand that matters for one square.</summary>
        readonly struct Piece
        {
            public readonly Strand Strand; public readonly int From, To;
            public Piece(Strand s, int from, int to) => (Strand, From, To) = (s, from, to);
        }

        static void Pick(List<Strand> all, List<Piece> into, float x, float y, float step)
        {
            into.Clear();
            foreach (var s in all)
            {
                float far = Math.Max(4, s.Blend) + 1;
                if (s.Left - far > x + step || s.Right + far < x || s.Top - far > y + step || s.Low + far < y) continue;
                int from = -1, to = 0;
                for (int i = 0; i < s.X.Length - 1; i++)
                {
                    float r = Math.Max(s.R[i], s.R[i + 1]) + far;
                    if (Math.Min(s.X[i], s.X[i + 1]) - r > x + step || Math.Max(s.X[i], s.X[i + 1]) + r < x || Math.Min(s.Y[i], s.Y[i + 1]) - r > y + step || Math.Max(s.Y[i], s.Y[i + 1]) + r < y) continue;
                    if (from < 0) from = i;
                    to = i + 1;
                }
                if (from >= 0) into.Add(new Piece(s, from, to));
            }
        }

        struct Flow { public float Swell, Wet, Nx, Ny, Round; }

        /// <summary>Slow currents: where the surface is thicker, where it is wetter, and how the light on it wanders.</summary>
        Flow Current(double x, double y)
        {
            double t = _time, a = Math.Sin(x * 0.041 + t * 0.55 + 1.3 * Math.Sin(y * 0.027 - t * 0.21)), b = Math.Sin(x * 0.019 - t * 0.37 + y * 0.045 + 2), c = Math.Sin((x + y) * 0.083 + t * 0.8);
            return new Flow
            {
                Swell = (float)((0.5 + 0.5 * a * b) * (1.0 + 3.4 * _stir + 1.9 * _beat)),
                Wet = (float)Math.Clamp(0.46 + 0.34 * b + 0.26 * a * c, 0.05, 1),
                Nx = (float)(0.10 * b + 0.05 * c),
                Ny = (float)(0.09 * a - 0.04 * c),
                Round = (float)(1 + 0.28 * a),
            };
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static Flow Mix(in Flow a, in Flow b, float t) => new()
        {
            Swell = a.Swell + (b.Swell - a.Swell) * t, Wet = a.Wet + (b.Wet - a.Wet) * t, Nx = a.Nx + (b.Nx - a.Nx) * t, Ny = a.Ny + (b.Ny - a.Ny) * t, Round = a.Round + (b.Round - a.Round) * t,
        };

        /// <summary>
        /// The light on one point, by how far the surface leans there and which way: a long soft window above, a narrow one on the left, a
        /// little coming back from below and the right, and a cold edge that keeps the outline visible in front of something dark.
        /// It is wet in some places and only smooth in others, so the shine breaks off and begins again.
        /// </summary>
        static (float r, float g, float b) Light(float depth, float round, float scale, float gx, float gy, in Flow f)
        {
            // On something thin the steep part is narrower than a point of the screen, and light on it would break into dashes.
            float e = Math.Clamp(depth / round, Math.Clamp(0.8f / (round * scale), 0.02f, 0.45f), 1);
            if (e >= 1) return default;
            // Where two ropes meet the surface has no clear lean, and light there would be only specks.
            float clear = Soft(0.30f, 0.85f, gx * gx + gy * gy);
            if (clear <= 0) return default;
            float slope = (1 - e) / MathF.Sqrt(e * (2 - e)), fade = Math.Min(1, (1 - e) * 3);
            float nx = -gx * slope + f.Nx * fade, ny = -gy * slope + f.Ny * fade, q = 1 / MathF.Sqrt(nx * nx + ny * ny + 1);
            nx *= q; ny *= q;
            float lean = MathF.Sqrt(nx * nx + ny * ny), to = 1 / Math.Max(lean, 1e-4f), dx = nx * to, dy = ny * to;
            float above = Soft(0.15f, 0.85f, -dy), left = Soft(0.40f, 0.95f, -dx), right = Soft(0.45f, 0.95f, dx), below = Soft(0.25f, 0.90f, dy);
            float wet = 0.10f + 1.05f * f.Wet * f.Wet;
            float line = Soft(0.40f, 0.58f, lean) * Soft(0.86f, 0.70f, lean), thin = Soft(0.46f, 0.56f, lean) * Soft(0.74f, 0.62f, lean), edge = Soft(0.86f, 0.93f, lean) * Soft(1.0f, 0.95f, lean);
            // Something thin takes its light from one side only. Lit all round, it would look drawn with a pen.
            float body = Soft(2.2f, 7.5f, round); below *= 0.25f + 0.75f * body; right *= 0.15f + 0.85f * body;
            float white = line * above * wet * 0.85f + line * left * (0.07f + 0.62f * f.Wet * f.Wet) + thin * below * wet * 0.50f + thin * right * (0.06f + 0.20f * f.Wet) + edge * (above * 0.10f + left * 0.06f) * f.Wet;
            white *= clear;
            float sheen = lean * lean * (0.006f + 0.016f * f.Wet) * (1 - 0.4f * below), m = lean * lean, rim = m * m * m * m * (0.026f + 0.019f * body);
            return (white * 0.90f + sheen * 0.62f + rim * 0.50f, white * 0.94f + sheen * 0.74f + rim * 0.62f, white + sheen + rim);
        }

        sealed class Desk
        {
            public readonly float[] Own = new float[Wide * Wide], A = new float[Wide * Wide], Fa = new float[Wide * Wide], B = new float[Wide * Wide], Fb = new float[Wide * Wide];
            public readonly List<Piece> Under = new(), Over = new();
            public int Left = int.MaxValue, Top = int.MaxValue, Right = -1, Low = -1;
        }

        /// <summary>Draws this moment into the picture.</summary>
        public void Draw(WriteableBitmap to, double scale)
        {
            if (_w != to.PixelWidth || _h != to.PixelHeight) { (_w, _h) = (to.PixelWidth, to.PixelHeight); _px = new int[_w * _h]; _was = new Int32Rect(0, 0, _w, _h); }
            for (int y = _was.Y; y < _was.Y + _was.Height; y++) Array.Clear(_px, y * _w + _was.X, _was.Width);

            Shape();
            int cols = (_w + Tile - 1) / Tile, rows = (_h + Tile - 1) / Tile, left = int.MaxValue, top = int.MaxValue, right = -1, low = -1;
            float there = (float)Math.Clamp(_there.Value, 0, 1);
            if (there > 0.02f)
            {
                var gate = new object();
                Parallel.For(0, rows, new ParallelOptions { MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 3, 1, 4) }, () => new Desk(), (row, _, desk) =>
                {
                    for (int col = 0; col < cols; col++) Square(desk, col, row, (float)scale, there);
                    return desk;
                }, desk => { lock (gate) { left = Math.Min(left, desk.Left); right = Math.Max(right, desk.Right); top = Math.Min(top, desk.Top); low = Math.Max(low, desk.Low); } });
            }

            var now = right < 0 ? default : new Int32Rect(left, top, right - left + 1, low - top + 1);
            var both = _was.Width == 0 ? now : now.Width == 0 ? _was : Union(_was, now);
            if (both.Width > 0) to.WritePixels(both, _px, _w * 4, both.Y * _w + both.X);
            _was = now;
        }

        void Square(Desk desk, int col, int row, float scale, float there)
        {
            float st = 1 / scale, step = Tile * st, around = step * 0.75f, bx = col * step, by = row * step;
            float x0 = (float)_s.X0, x1 = (float)_s.X1, up = _s.Floating ? (float)_s.Top : -4000, lo = (float)_s.Low, rad = Math.Min((float)_s.Radius, Math.Min(x1 - x0, lo - up) / 2);
            float round = (float)(9 + 3.5 * Math.Clamp(_open.Value, 0, 1));
            bool hung = !_s.Message.IsEmpty;
            float mx = 0, my = 0, mr = 0, mb = 0, mrad = 0;
            if (hung) (mx, my, mr, mb, mrad) = ((float)_s.Message.X, (float)_s.Message.Y, (float)_s.Message.Right, (float)_s.Message.Bottom, (float)Math.Min(30, _s.Message.Height / 2));

            float mid = Box(bx + step / 2, by + step / 2, x0, up, x1, lo, rad);
            if (hung) mid = Math.Max(mid, Box(bx + step / 2, by + step / 2, mx, my, mr, mb, mrad));
            Pick(_under, desk.Under, bx, by, step); Pick(_over, desk.Over, bx, by, step);
            bool edge = mid < 17 + around * 0.9f && (mid > -8 - around || desk.Under.Count > 0), over = desk.Over.Count > 0;
            if (!edge && !over) return;

            Flow c00 = Current(bx, by), c10 = Current(bx + step, by), c01 = Current(bx, by + step), c11 = Current(bx + step, by + step);
            float swell = (float)(Math.Max(0, _swell.Value) * (2.6 + 3.2 * Math.Clamp(_open.Value, 0, 1))) * there, hx = (float)_rootX.Value, hy = (float)_rootY.Value, wide = (float)(22 + 22 * Math.Clamp(_open.Value, 0, 1));
            float[] own = desk.Own, a = desk.A, fa = desk.Fa, b = desk.B, fb = desk.Fb;
            for (int j = 0; j < Wide; j++)
            {
                float v = (j - 0.5f) / Tile, y = by + (j - 0.5f) * st;
                // Only what shapes the surface is needed for every point; the rest waits until there is light to work out.
                float sl = c00.Swell + (c01.Swell - c00.Swell) * v, sr = c10.Swell + (c11.Swell - c10.Swell) * v, rl = c00.Round + (c01.Round - c00.Round) * v, rr = c10.Round + (c11.Round - c10.Round) * v;
                for (int i = 0; i < Wide; i++)
                {
                    int n = j * Wide + i;
                    float x = bx + (i - 0.5f) * st;
                    float u = (i - 0.5f) / Tile, thick = sl + (sr - sl) * u, rounder = rl + (rr - rl) * u;
                    own[n] = Box(x, y, x0, up, x1, lo, rad);
                    if (edge)
                    {
                        float d = own[n], ro = round * rounder;
                        if (hung) { float m = Box(x, y, mx, my, mr, mb, mrad); own[n] = Math.Max(d, m); Melt(ref d, ref ro, m, 10 * rounder, 8); }
                        d += thick * there;
                        if (swell > 0.05f) { float sx = (x - hx) / wide, sy = (y - hy) / wide, far = sx * sx + sy * sy; if (far < 1) d += swell * (1 - far) * (1 - far); }
                        foreach (var w in _waves)
                        {
                            float wx = x - (float)w.X, wy = y - (float)w.Y, away = MathF.Sqrt(wx * wx + wy * wy) - (float)w.Age * 430;
                            if (Math.Abs(away) < 46) { float bell = 1 - away * away / 2116; d += MathF.Sin(away * 0.14f) * bell * bell * 3.4f * MathF.Exp(-(float)w.Age * 2.2f); }
                        }
                        float flat = ro;
                        foreach (var s in desk.Under) Melt(ref d, ref ro, s, x, y);
                        // Inside the island the surface keeps its own roundness, whatever grows out of it there.
                        a[n] = d; fa[n] = ro + (Math.Max(flat, ro) - ro) * Soft(-5, 3, own[n]);
                    }
                    if (over)
                    {
                        float d = -1e3f, ro = 4;
                        foreach (var s in desk.Over) Melt(ref d, ref ro, s, x, y);
                        b[n] = d; fb[n] = ro;
                    }
                }
            }

            for (int j = 1; j <= Tile; j++)
            {
                int py = row * Tile + j - 1;
                if (py >= _h) break;
                Flow fl = Mix(c00, c01, (j - 0.5f) / Tile), fr = Mix(c10, c11, (j - 0.5f) / Tile);
                for (int i = 1; i <= Tile; i++)
                {
                    int px = col * Tile + i - 1;
                    if (px >= _w) break;
                    int n = j * Wide + i;
                    float R = 0, G = 0, B = 0, A = 0;
                    if (edge && a[n] > -6)
                    {
                        float cover = Math.Clamp(a[n] * scale + 0.5f, 0, 1);
                        // Solid at the edge, only light further in: what is written there stays as it is.
                        A = Math.Max(cover * (1 - Soft(3, 9, own[n])), own[n] > -1 ? 0 : Soft(-6, 0, a[n]) * 0.16f);
                        if (cover > 0 && a[n] < fa[n])
                        {
                            (R, G, B) = Light(a[n], fa[n], scale, (a[n + 1] - a[n - 1]) / (2 * st), (a[n + Wide] - a[n - Wide]) / (2 * st), Mix(fl, fr, (i - 0.5f) / Tile));
                            R = Level(R) * cover; G = Level(G) * cover; B = Level(B) * cover;
                        }
                    }
                    if (over && b[n] > -9)
                    {
                        float cover = Math.Clamp(b[n] * scale + 0.5f, 0, 1), shade = Math.Max(cover, Soft(-9, 0, b[n]) * 0.42f) * Math.Clamp(own[n] + 1, 0, 1); // never beyond the island
                        cover = Math.Min(cover, shade);
                        R *= 1 - shade; G *= 1 - shade; B *= 1 - shade; A = A * (1 - shade) + shade;
                        if (cover > 0)
                        {
                            var (r, g, l) = Light(b[n], fb[n], scale, (b[n + 1] - b[n - 1]) / (2 * st), (b[n + Wide] - b[n - Wide]) / (2 * st), Mix(fl, fr, (i - 0.5f) / Tile));
                            R += Level(r) * cover; G += Level(g) * cover; B += Level(l) * cover;
                        }
                    }
                    int ir = (int)(R * there + 0.5f), ig = (int)(G * there + 0.5f), ib = (int)(B * there + 0.5f), ia = Math.Min(255, Math.Max((int)(A * there * 255 + 0.5f), Math.Max(ir, Math.Max(ig, ib))));
                    if (ia == 0) continue;
                    _px[py * _w + px] = ia << 24 | ir << 16 | ig << 8 | ib;
                    desk.Left = Math.Min(desk.Left, px); desk.Right = Math.Max(desk.Right, px); desk.Top = Math.Min(desk.Top, py); desk.Low = Math.Max(desk.Low, py);
                }
            }
        }

        static Int32Rect Union(Int32Rect a, Int32Rect b)
        {
            int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            return new Int32Rect(x, y, Math.Max(a.X + a.Width, b.X + b.Width) - x, Math.Max(a.Y + a.Height, b.Y + b.Height) - y);
        }
    }
}
