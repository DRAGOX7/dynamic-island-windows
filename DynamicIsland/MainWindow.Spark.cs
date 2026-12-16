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
            public int Branches;
        }

        readonly List<Bolt> _bolts = new();
        readonly Random _sparkRandom = new();
        double _sparkDue, _sparkBeatAt, _sparkIdleAt = 8, _sparkLevel;
        int _sparks;                                  // how many there have been: for the tests

        bool SparkOn => _settings.Look == "spark";

        /// <summary>Whether sparks may show at all just now.</summary>
        bool SparkFree => SparkOn && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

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
                Add(start + spread + (_sparkRandom.NextDouble() - 0.5) * 30, 42 + _sparkRandom.NextDouble() * 62, 0.26 + _sparkRandom.NextDouble() * 0.16, 1 + _sparkRandom.Next(3));
            }
        }

        void Add(double at, double length, double life, int branches)
        {
            if (_bolts.Count > 9) _bolts.RemoveAt(0);
            _bolts.Add(new Bolt { At = at, Length = length, Life = life, Branches = branches, Wander = _sparkRandom.NextDouble() * 6.3 });
            _sparks++;
            StartRendering();
        }

        /// <summary>Every 200 ms, with everything else that is slow: now and then a small crackle by itself, while the island is open.
        /// Closed it rests completely, as the black island does, unless music plays or something happens.</summary>
        void TickSpark()
        {
            if (!SparkOn) return;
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
            if (!SparkOn) { if (_bolts.Count > 0 || SparkCore.Data != null) ClearSparks(); return false; }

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

        /// <summary>The island's outline, without the part along the top of the screen.</summary>
        sealed class Line
        {
            public readonly List<Point> Points = new();
            public readonly List<double> Along = new();
            public double Length;
            public bool Clockwise;

            /// <summary>A point at this distance round the outline, and which way is out from there.</summary>
            public (Point at, Vector normal) At(double d)
            {
                d %= Length;
                if (d < 0) d += Length;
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

        List<Line> Outline()
        {
            var loops = new List<Line>();
            if (IslandShape.Data is not Geometry shape) return loops;
            var flat = shape.GetFlattenedPathGeometry(0.5, ToleranceType.Absolute);
            double screenTop = Floating ? -1 : _top.Value + 3;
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
                foreach (var p in all) if (p.Y > screenTop) line.Points.Add(p);
                if (line.Points.Count < 3) continue;
                double run = 0;
                for (int i = 0; i < line.Points.Count; i++)
                {
                    line.Along.Add(run);
                    var step = (line.Points[(i + 1) % line.Points.Count] - line.Points[i]).Length;
                    run += step < 40 || Floating ? step : 0; // the jump across the open top is not part of it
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
