using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace DynamicIsland
{
    /// <summary>
    /// The Spark look: the black suit with a thin red web (the fabric is the Suit's, in other colours) and electricity that crackles along
    /// the island's edge. Sparks only live for a moment: on the low notes, when you click, when the island opens or a message comes, and
    /// now and then by themselves. Between them nothing is drawn.
    /// </summary>
    public partial class MainWindow
    {
        sealed class Bolt
        {
            public double At, Length, Life, Age, Wander;
            public int Branches, Seed, Kind;            // Sketch: kind 0 is a fan of pencil lines, 1 a brush zigzag
        }

        readonly List<Bolt> _bolts = new();
        readonly Random _sparkRandom = new();
        double _sparkDue, _sparkBeatAt, _sparkIdleAt = 8, _sparkLevel;
        int _sparks;                                  // how many there have been: for the tests

        bool SparkOn => _settings.Look == "spark";
        /// <summary>The Sketch look: black, outlined in pencil, with strokes that fan out on the beat and brush marks on a click or message.
        /// It lives on the same moments as the sparks.</summary>
        bool SketchOn => _settings.Look == "sketch";
        bool EdgeLives => SparkOn || SketchOn;

        /// <summary>Whether sparks (or strokes) may show at all just now.</summary>
        bool SparkFree => EdgeLives && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

        void InitSpark()
        {
            Root.PreviewMouseDown += (_, e) => { if (SparkFree) Jolt(e.GetPosition(Root), 3); };
        }

        /// <summary>A jolt from one place, or from all round when there is none.</summary>
        void Jolt(Point? from, int count)
        {
            if (!SparkFree) return;
            var loops = Outline();
            if (loops.Count == 0) return;
            double total = loops[0].Length, start = from is { } p ? Nearest(loops[0], p) : _sparkRandom.NextDouble() * total;
            for (int i = 0; i < count; i++)
            {
                double spread = from == null ? total / count * i : (i - (count - 1) / 2.0) * 46;
                Add(start + spread + (_sparkRandom.NextDouble() - 0.5) * 30, 42 + _sparkRandom.NextDouble() * 62, 0.26 + _sparkRandom.NextDouble() * 0.16, 1 + _sparkRandom.Next(3),
                    SketchOn && i % 2 == 0 ? 1 : 0);
            }
        }

        void Add(double at, double length, double life, int branches, int kind = 0)
        {
            if (_bolts.Count > 9) _bolts.RemoveAt(0);
            if (SketchOn) life += 0.25; // pencil lines linger a little longer than electricity
            _bolts.Add(new Bolt { At = at, Length = length, Life = life, Branches = branches, Wander = _sparkRandom.NextDouble() * 6.3, Seed = _sparkRandom.Next(), Kind = kind });
            _sparks++;
            StartRendering();
        }

        /// <summary>Every 200 ms, with everything else that is slow: now and then a small crackle by itself, while the island is open.
        /// Closed it rests completely, as the black island does, unless music plays or something happens.</summary>
        void TickSpark()
        {
            if (!EdgeLives) return;
            double now = _clock.Elapsed.TotalSeconds;
            if (now < _sparkIdleAt) return;
            _sparkIdleAt = now + 6 + _sparkRandom.NextDouble() * 8;
            if (!SparkFree || !_expanded) return;
            var loops = Outline();
            if (loops.Count > 0) Add(_sparkRandom.NextDouble() * loops[0].Length, 28 + _sparkRandom.NextDouble() * 24, 0.18, 1);
        }

        /// <summary>Once per frame. Returns false when there are none left.</summary>
        bool StepSpark(double dt)
        {
            DrawPencilEdge();
            if (!EdgeLives) { if (_bolts.Count > 0 || SparkCore.Data != null) ClearSparks(); return false; }

            // The low notes: a spark on each beat that stands out, not on every loud moment.
            if (_media is { IsPlaying: true } && BarsVisible && SparkFree)
            {
                double level = (_barLevels[0] + _barLevels[1]) / 2, now = _clock.Elapsed.TotalSeconds;
                if (level > 0.62 && level > _sparkLevel + 0.12 && now - _sparkBeatAt > 0.3)
                {
                    _sparkBeatAt = now;
                    var loops = Outline();
                    if (loops.Count > 0) Add(_sparkRandom.NextDouble() * loops[0].Length, 40 + 70 * level, 0.20 + 0.10 * level, level > 0.8 ? 2 : 1);
                }
                _sparkLevel += (level - _sparkLevel) * Math.Min(1, dt * 8);
            }

            if (_bolts.Count == 0) { if (SparkCore.Data != null) ClearSparks(); return false; }
            if (!SparkFree) { ClearSparks(); return false; }
            foreach (var b in _bolts) b.Age += dt;
            _bolts.RemoveAll(b => b.Age >= b.Life);
            if (_bolts.Count == 0) { ClearSparks(); return false; }

            if (SketchOn) { DrawSketch(); return true; }

            // Electricity does not glide: it jumps to a new path about thirty times a second.
            _sparkDue += dt;
            if (_sparkDue < 1 / 30.0) return true;
            _sparkDue = 0;
            DrawSparks();
            return true;
        }

        void ClearSparks()
        {
            _bolts.Clear();
            SparkHalo.Data = SparkGlow.Data = SparkCore.Data = null;
        }

        void DrawSparks()
        {
            var loops = Outline();
            if (loops.Count == 0) { ClearSparks(); return; }
            var line = loops[0];
            var g = new StreamGeometry();
            double strongest = 0;
            using (var c = g.Open())
            {
                foreach (var b in _bolts)
                {
                    double left = 1 - b.Age / b.Life, grow = Math.Min(1, b.Age / 0.05);
                    strongest = Math.Max(strongest, left);
                    // Out from its middle, then it dies away.
                    double half = b.Length * grow / 2, mid = b.At + b.Length / 2 + Math.Sin(b.Age * 9 + b.Wander) * 6;
                    int n = Math.Max(3, (int)(half * 2 / 3.5));
                    var points = new Point[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        double u = i / (double)n, along = mid - half + half * 2 * u, bell = Math.Sin(Math.PI * u);
                        var (pt, normal) = line.At(along);
                        // It zigzags: out and back in sharp steps, more in the middle than at its ends.
                        double off = 3 + (2 + 8 * _sparkRandom.NextDouble()) * bell * (i % 2 == 0 ? 1 : -0.2);
                        points[i] = new Point(pt.X + normal.X * off, pt.Y + normal.Y * off);
                    }
                    c.BeginFigure(points[0], false, false);
                    for (int i = 1; i <= n; i++)
                        // Where the outline is open (along the top of the screen) it does not jump across.
                        if ((points[i] - points[i - 1]).Length > 24) c.BeginFigure(points[i], false, false);
                        else c.LineTo(points[i], true, true);

                    for (int k = 0; k < b.Branches; k++)
                    {
                        // A short fork that leaps off the edge.
                        double along = mid + (_sparkRandom.NextDouble() - 0.5) * half * 1.4;
                        var (pt, normal) = line.At(along);
                        var tangent = new Vector(-normal.Y, normal.X);
                        var at = pt + normal * 2;
                        c.BeginFigure(at, false, false);
                        double reach = (11 + _sparkRandom.NextDouble() * 18) * left;
                        for (int s = 1; s <= 3; s++)
                        {
                            at += normal * (reach / 3) + tangent * ((_sparkRandom.NextDouble() - 0.5) * reach * 0.7);
                            c.LineTo(at, true, true);
                        }
                    }
                }
            }
            g.Freeze();
            SparkHalo.Data = SparkGlow.Data = SparkCore.Data = g;
            double flicker = 0.82 + 0.18 * _sparkRandom.NextDouble();
            SparkLayer.Opacity = Math.Clamp(Math.Pow(strongest, 0.35) * flicker, 0, 1);
        }

        // ------------------------------------------------------------------ Sketch

        Geometry _pencilFor;

        /// <summary>The colours of the edge for the look: cyan electricity, or white pencil and grey brush.</summary>
        void StyleEdge()
        {
            static Brush B(uint argb) { var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)); b.Freeze(); return b; }
            if (SketchOn) { SparkHalo.Stroke = B(0xFF8C8C8C); SparkHalo.StrokeThickness = 5.5; SparkCore.Stroke = B(0xFFF4F4F4); SparkCore.StrokeThickness = 1.3; }
            else { SparkHalo.Stroke = B(0x507FE3FF); SparkHalo.StrokeThickness = 13; SparkCore.Stroke = B(0xFFFFFFFF); SparkCore.StrokeThickness = 2.2; }
            ClearSparks();
            _pencilFor = null;
            SketchLine.Data = null;
            DrawPencilEdge();
        }

        /// <summary>The island outlined in pencil: two loose passes that wander a little off the true edge, drawn again only when the
        /// island changes shape.</summary>
        void DrawPencilEdge()
        {
            bool show = SketchOn && !Thin(_mode) && _h.Value > 8 && !_hiddenForFullscreen;
            var shape = show ? IslandShape.Data : null;
            if (shape == _pencilFor) return;
            _pencilFor = shape;
            if (shape == null) { SketchLine.Data = null; return; }
            var loops = Outline();
            if (loops.Count == 0) { SketchLine.Data = null; return; }
            var line = loops[0];
            var g = new StreamGeometry();
            using (var c = g.Open())
                for (int pass = 0; pass < 2; pass++)
                {
                    // The second pass is shorter and sits a little further out, as a quick sketch does.
                    double from = pass == 0 ? 0 : line.Length * 0.06, to = pass == 0 ? line.Length : line.Length * 0.9, phase = pass * 2.3;
                    bool open = false;
                    Point last = default;
                    for (double d = from; d <= to; d += 4)
                    {
                        var (pt, normal) = line.At(d);
                        double off = (pass == 0 ? 0.2 : 1.6) + 0.55 * Math.Sin(d * 0.045 + phase) + 0.35 * Math.Sin(d * 0.13 + phase * 3);
                        var p = pt + normal * off;
                        if (!open || (p - last).Length > 24) { c.BeginFigure(p, false, false); open = true; }
                        else c.LineTo(p, true, true);
                        last = p;
                    }
                }
            g.Freeze();
            SketchLine.Data = g;
        }

        /// <summary>The strokes for the moments: a fan of pencil lines out from the edge, or a grey brush zigzag beside it. Each is the same
        /// drawing from start to end (a pencil does not flicker); it grows out quickly and then fades.</summary>
        void DrawSketch()
        {
            var loops = Outline();
            if (loops.Count == 0) { ClearSparks(); return; }
            var line = loops[0];
            var pencil = new StreamGeometry();
            var brush = new StreamGeometry();
            double strongest = 0;
            using (var p = pencil.Open())
            using (var br = brush.Open())
                foreach (var b in _bolts)
                {
                    var r = new Random(b.Seed);
                    double left = 1 - b.Age / b.Life, t = Math.Min(1, b.Age / 0.12), grow = 1 - (1 - t) * (1 - t);
                    strongest = Math.Max(strongest, left);
                    if (b.Kind == 0)
                    {
                        int n = 3 + (int)(b.Length / 22);
                        for (int i = 0; i < n; i++)
                        {
                            double along = b.At + (i / (double)Math.Max(1, n - 1) - 0.5) * b.Length * 0.8 + (r.NextDouble() - 0.5) * 6;
                            var (pt, normal) = line.At(along);
                            double turn = (r.NextDouble() - 0.5) * 0.7, cos = Math.Cos(turn), sin = Math.Sin(turn);
                            var dir = new Vector(normal.X * cos - normal.Y * sin, normal.X * sin + normal.Y * cos);
                            double reach = (14 + r.NextDouble() * 26) * grow;
                            var a = pt + normal * 3;
                            p.BeginFigure(a, false, false);
                            p.LineTo(a + dir * reach, true, true);
                            if (r.NextDouble() < 0.5)
                            {
                                // a second, shorter stroke beside it, as pencil lines go
                                var side = new Vector(-dir.Y, dir.X) * 1.8;
                                p.BeginFigure(a + side + dir * 2, false, false);
                                p.LineTo(a + side + dir * (reach * 0.6), true, true);
                            }
                        }
                    }
                    else
                    {
                        var (pt, normal) = line.At(b.At);
                        var tangent = new Vector(-normal.Y, normal.X);
                        double out_ = 9 + r.NextDouble() * 8, step = 8 + r.NextDouble() * 3;
                        int zigs = 5 + r.Next(2), shown = Math.Max(2, (int)Math.Ceiling((zigs + 1) * grow));
                        var start = pt + normal * out_ - tangent * step * zigs / 2;
                        br.BeginFigure(start, false, false);
                        for (int k = 1; k < shown; k++)
                            br.LineTo(start + tangent * step * k + normal * (k % 2 == 1 ? 6 : 0), true, true);
                    }
                }
            pencil.Freeze();
            brush.Freeze();
            SparkCore.Data = pencil;
            SparkHalo.Data = brush;
            SparkGlow.Data = null;
            SparkLayer.Opacity = Math.Clamp(Math.Pow(strongest, 0.6), 0, 1);
        }

        /// <summary>The island's outline, without the part along the top of the screen.</summary>
        sealed class Line
        {
            public readonly List<Point> Points = new();
            public readonly List<double> Along = new();
            public double Length;
            public bool Clockwise, Open;                 // open: cut along the top of the screen, so it has two ends

            /// <summary>A point at this distance round the outline, and which way is out from there.</summary>
            public (Point at, Vector normal) At(double d)
            {
                if (Open) d = Math.Clamp(d, 0, Length - 1e-6);
                else
                {
                    d %= Length;
                    if (d < 0) d += Length;
                }
                int lo = 0, hi = Along.Count - 1;
                while (hi - lo > 1) { int m = (lo + hi) / 2; if (Along[m] <= d) lo = m; else hi = m; }
                Point a = Points[lo], b = Points[(lo + 1) % Points.Count];
                double seg = Math.Max(1e-6, Along[lo + 1 < Along.Count ? lo + 1 : lo] - Along[lo]);
                if (lo + 1 >= Along.Count) seg = Math.Max(1e-6, Length - Along[lo]);
                var t = b - a;
                if (t.Length < 1e-6) t = new Vector(1, 0);
                t.Normalize();
                // y grows downwards: going round clockwise, out is to the left of the way it goes
                var normal = Clockwise ? new Vector(t.Y, -t.X) : new Vector(-t.Y, t.X);
                return (a + (b - a) * Math.Clamp((d - Along[lo]) / seg, 0, 1), normal);
            }
        }

        /// <summary>The outlines of the island and of a message hanging under it. <paramref name="whole"/>: right up to the top of the screen.</summary>
        List<Line> Outline(bool whole = false)
        {
            var loops = new List<Line>();
            if (IslandShape.Data is not Geometry shape) return loops;
            var flat = shape.GetFlattenedPathGeometry(0.5, ToleranceType.Absolute);
            double screenTop = Floating ? -1 : _top.Value + (whole ? 0.05 : 3);
            foreach (var figure in flat.Figures)
            {
                var all = new List<Point> { figure.StartPoint };
                foreach (var seg in figure.Segments)
                    if (seg is PolyLineSegment pl) all.AddRange(pl.Points);
                    else if (seg is LineSegment l) all.Add(l.Point);
                double area = 0;
                for (int i = 0; i < all.Count; i++) { var a = all[i]; var b = all[(i + 1) % all.Count]; area += a.X * b.Y - b.X * a.Y; }
                var line = new Line { Clockwise = area > 0 };
                // Along the top edge of the screen there is nothing to crackle against.
                // Where points were left out, the outline is cut: it starts again just after the cut, so that going round never
                // jumps across it. (A long straight side is not a cut: it is measured like any other.)
                int cut = -1;
                Point start = default, end = default;       // where it leaves the top of the screen, and where it comes back
                for (int i = 0; i < all.Count; i++)
                {
                    if (all[i].Y <= screenTop) continue;
                    var before = all[(i - 1 + all.Count) % all.Count];
                    if (cut < 0 && before.Y <= screenTop) { cut = line.Points.Count; start = before; }
                    line.Points.Add(all[i]);
                    if (whole && all[(i + 1) % all.Count].Y <= screenTop) end = all[(i + 1) % all.Count];
                }
                if (line.Points.Count < 3) continue;
                if (cut > 0)
                {
                    var turned = new List<Point>(line.Points.Count);
                    for (int i = 0; i < line.Points.Count; i++) turned.Add(line.Points[(cut + i) % line.Points.Count]);
                    line.Points.Clear();
                    line.Points.AddRange(turned);
                }
                line.Open = cut >= 0;
                if (whole && line.Open) { line.Points.Insert(0, start); line.Points.Add(end); }
                double run = 0;
                for (int i = 0; i < line.Points.Count; i++)
                {
                    line.Along.Add(run);
                    if (i + 1 < line.Points.Count || !line.Open) run += (line.Points[(i + 1) % line.Points.Count] - line.Points[i]).Length;
                }
                line.Length = run;
                if (run > 20) loops.Add(line);
            }
            loops.Sort((a, b) => b.Length.CompareTo(a.Length));
            return loops;
        }

        static double Nearest(Line line, Point p)
        {
            double best = double.MaxValue, at = 0;
            for (int i = 0; i < line.Points.Count; i++)
            {
                double d = (line.Points[i] - p).LengthSquared;
                if (d < best) { best = d; at = line.Along[i]; }
            }
            return at;
        }
    }
}
