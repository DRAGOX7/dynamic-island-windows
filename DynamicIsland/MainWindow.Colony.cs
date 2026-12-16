using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DynamicIsland
{
    /// <summary>
    /// The Colony look: a black island with a small bat hanging upside down from it. When the island opens, or you click it, bats burst
    /// out, loop around the edge and fly back in; now and then one flits out on the beat. A message comes with a thrown blade: it spins
    /// in, strikes the island, and the message opens from there; when the message goes, the blade pulls free and spins away.
    /// Between those moments nothing moves and nothing is drawn.
    /// </summary>
    public partial class MainWindow
    {
        sealed class Flyer
        {
            public Point Home;
            public Vector Out, Side;
            public double Age, Life, Phase, Size, Reach, Sweep, Flap, Turn, Side1;
            public double Frac = -1;                // where on the edge it lives, as a share of the outline; -1 for a fixed spot
        }

        readonly List<Flyer> _flyers = new();
        readonly Random _colonyRandom = new();
        double _colonyBeatAt, _colonyLevel, _colonyIdleAt = 8;
        int _batsLaunched, _bladesThrown;           // for the tests

        // The blade: 0 none, 1 on its way in, 2 struck (hidden inside the message), 3 on its way out.
        int _bladeStage;
        double _bladeAge, _bladeTime;
        Point _bladeFrom, _bladeTo, _bladeHit;
        bool _bladeLanded;
        readonly List<Point> _bladeTrail = new();

        bool ColonyOn => _settings.Look == "colony";
        bool ColonyFree => ColonyOn && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

        void InitColony()
        {
            Root.PreviewMouseDown += (_, e) => { if (ColonyFree) Swarm(e.GetPosition(Root), 3); };
            ColonyBlade.Data = BladeShape();
            ColonyBlade.RenderTransform = new TransformGroup { Children = { new RotateTransform(), new TranslateTransform() } };
        }

        /// <summary>Called from ApplyMode before the mode changes. Returns false when the change must wait for the blade to strike.</summary>
        bool ColonyModeChange(Mode from, Mode to)
        {
            if (!ColonyOn || from == to) return true;
            if (to == Mode.Message && !_bladeLanded && ColonyFree && _bladeStage != 2)
            {
                if (_bladeStage != 1) ThrowBlade();
                return false; // the message opens when the blade strikes
            }
            if (from == Mode.Message && _bladeStage == 2) PullBlade();
            if (to == Mode.Expanded) Dispatcher.BeginInvoke(DispatcherPriority.Render, () => Swarm(null, 7, fromHanging: true));
            return true;
        }

        /// <summary>When another look is chosen: stop everything, and let a waiting message open at once.</summary>
        void ApplyColony()
        {
            bool waiting = _bladeStage == 1;
            ClearColony();
            PlaceHangingBat();
            if (waiting && !ColonyOn) UpdateMode();
        }

        void ClearColony()
        {
            _flyers.Clear();
            ColonyBats.Data = null;
            _bladeStage = 0;
            _bladeTrail.Clear();
            ColonyBlade.Visibility = Visibility.Collapsed;
            BladeTrail.Data = null;
        }

        // ------------------------------------------------------------------ the bats

        /// <summary>Bats out of the island: from where it was clicked, or from all round.</summary>
        void Swarm(Point? from, int count, bool fromHanging = false)
        {
            if (!ColonyFree) return;
            var loops = Outline();
            if (loops.Count == 0) return;
            var line = loops[0];
            double start = from is { } p ? Nearest(line, p) : _colonyRandom.NextDouble() * line.Length;
            for (int i = 0; i < count; i++)
            {
                double along = from == null ? start + line.Length / count * i : start + (i - (count - 1) / 2.0) * 28;
                along += (_colonyRandom.NextDouble() - 0.5) * 20;
                var (pt, normal) = line.At(along);
                if (fromHanging && i == 0 && HangingBat.Tag is Point hung) { Launch(hung, new Vector(0, 1), 1); continue; }
                // The island may still be growing: the bat keeps to its place on the edge as it does.
                Launch(pt, normal, 1, ((along % line.Length) + line.Length) % line.Length / line.Length);
            }
        }

        void Launch(Point at, Vector normal, double strength, double frac = -1)
        {
            if (_flyers.Count > 14) _flyers.RemoveAt(0);
            double turn = (_colonyRandom.NextDouble() - 0.5) * 1.1, cos = Math.Cos(turn), sin = Math.Sin(turn);
            var dir = new Vector(normal.X * cos - normal.Y * sin, normal.X * sin + normal.Y * cos);
            _flyers.Add(new Flyer
            {
                Home = at + normal * 4,
                Out = dir,
                Side1 = _colonyRandom.Next(2) == 0 ? 1 : -1,
                Side = new Vector(-dir.Y, dir.X),
                Turn = turn,
                Frac = frac,
                Life = 1.0 + _colonyRandom.NextDouble() * 0.5,
                Phase = _colonyRandom.NextDouble() * 6.3,
                Size = (11 + _colonyRandom.NextDouble() * 5) * strength,
                Reach = 36 + _colonyRandom.NextDouble() * 38,
                Sweep = 24 + _colonyRandom.NextDouble() * 30,
                Flap = 10 + _colonyRandom.NextDouble() * 4,
            });
            _batsLaunched++;
            StartRendering();
        }

        /// <summary>Every 200 ms: now and then one bat flits out while the island is open. Closed, it rests.</summary>
        void TickColony()
        {
            if (!ColonyOn) return;
            double now = _clock.Elapsed.TotalSeconds;
            if (now < _colonyIdleAt) return;
            _colonyIdleAt = now + 7 + _colonyRandom.NextDouble() * 6;
            if (ColonyFree && _expanded) Swarm(null, 1);
        }

        /// <summary>Once per frame. Returns false when nothing is flying.</summary>
        bool StepColony(double dt)
        {
            PlaceHangingBat();
            if (!ColonyOn) { if (_flyers.Count > 0 || _bladeStage != 0 || ColonyBats.Data != null) ClearColony(); return false; }

            // On the beat a single bat flits out: one that stands out, not every loud moment.
            if (_media is { IsPlaying: true } && BarsVisible && ColonyFree)
            {
                double level = (_barLevels[0] + _barLevels[1]) / 2, now = _clock.Elapsed.TotalSeconds;
                if (level > 0.62 && level > _colonyLevel + 0.12 && now - _colonyBeatAt > 1.0)
                {
                    _colonyBeatAt = now;
                    Swarm(null, 1);
                }
                _colonyLevel += (level - _colonyLevel) * Math.Min(1, dt * 8);
            }

            bool blade = StepBlade(dt);
            if (!ColonyFree && _flyers.Count > 0) _flyers.Clear();
            foreach (var f in _flyers) f.Age += dt;
            _flyers.RemoveAll(f => f.Age >= f.Life);
            if (_flyers.Count == 0) { if (ColonyBats.Data != null) ColonyBats.Data = null; return blade; }
            DrawBats();
            return true;
        }

        void DrawBats()
        {
            var loops = Outline();
            var line = loops.Count > 0 ? loops[0] : null;
            var g = new StreamGeometry();
            using (var c = g.Open())
                foreach (var f in _flyers)
                {
                    if (f.Frac >= 0 && line != null)
                    {
                        var (pt, normal) = line.At(f.Frac * line.Length);
                        double cos = Math.Cos(f.Turn), sin = Math.Sin(f.Turn);
                        f.Home = pt + normal * 4;
                        f.Out = new Vector(normal.X * cos - normal.Y * sin, normal.X * sin + normal.Y * cos);
                        f.Side = new Vector(-f.Out.Y, f.Out.X);
                    }
                    // Out from the edge and back again, swinging to one side on the way.
                    double u = f.Age / f.Life, arc = Math.Sin(Math.PI * u);
                    var at = f.Home + f.Out * (f.Reach * arc) + f.Side * (f.Side1 * f.Sweep * arc * (1 - 2 * u) * 1.4) + new Vector(0, Math.Sin(f.Age * 7 + f.Phase) * 3);
                    double s = f.Size * (0.45 + 0.55 * arc);
                    if (s < 2.5) continue;
                    Bat(c, at, s, Math.Sin(f.Age * f.Flap * 2 * Math.PI + f.Phase));
                }
            g.Freeze();
            ColonyBats.Data = g;
        }

        /// <summary>A bat seen from below, wings at <paramref name="w"/>: 1 up, -1 down. <paramref name="s"/> is half its span.</summary>
        static void Bat(StreamGeometryContext c, Point at, double s, double w)
        {
            Point P(double x, double y) => new(at.X + x * s, at.Y + y * s);
            // From between the ears, out along the front of the wing to its tip, then back along the scalloped edge to the tail.
            var left = new[]
            {
                (-0.04, -0.22), (-0.08, -0.36), (-0.13, -0.19), (-0.22, -0.16), (-0.46, -0.30 - 0.28 * w), (-0.72, -0.24 - 0.40 * w),
                (-1.0, -0.10 - 0.50 * w), (-0.84, 0.10 + 0.08 * w), (-0.72, -0.01 + 0.07 * w), (-0.58, 0.20 + 0.05 * w), (-0.45, 0.05 + 0.04 * w),
                (-0.31, 0.25 + 0.02 * w), (-0.17, 0.15), (-0.07, 0.30),
            };
            c.BeginFigure(P(0, -0.20), true, true);
            foreach (var (x, y) in left) c.LineTo(P(x, y), true, true);
            c.LineTo(P(0, 0.24), true, true);
            for (int i = left.Length - 1; i >= 0; i--) c.LineTo(P(-left[i].Item1, left[i].Item2), true, true);
        }

        /// <summary>The bat that hangs under the closed island, a little to the right of the middle. It is there only while the island is
        /// closed: when it opens, it is the first to fly out.</summary>
        void PlaceHangingBat()
        {
            bool show = ColonyOn && _mode is Mode.Idle or Mode.Music && !Thin(_mode) && !_hiddenForFullscreen && _h.Value > 8 && _h.IsSettled;
            var v = show ? Visibility.Visible : Visibility.Collapsed;
            if (HangingBat.Visibility != v) HangingBat.Visibility = v;
            if (!show) return;
            double x = WinW / 2 + _w.Value * 0.26, y = _top.Value + _h.Value - 0.5;
            Canvas.SetLeft(HangingBat, x);
            Canvas.SetTop(HangingBat, y);
            HangingBat.Tag = new Point(x, y + 10);
        }

        // ------------------------------------------------------------------ the blade

        /// <summary>A bat-winged throwing blade of our own drawing, centred on 0,0, about 52 across: long swept-up tips, two scallops
        /// under each wing, two small ears and a rivet.</summary>
        static Geometry BladeShape()
        {
            var g = Geometry.Parse("M -26,-9 C -19,-7 -10,-7 -4,-3 L -3,-10 L -0.8,-5 L 0.8,-5 L 3,-10 L 4,-3 C 10,-7 19,-7 26,-9 C 23,-3 21,2 17,7 C 15,2 11,1 9,5 C 7,1 3,2 0,11 C -3,2 -7,1 -9,5 C -11,1 -15,2 -17,7 C -21,2 -23,-3 -26,-9 Z M -1.6,0 A 1.6,1.6 0 1 0 1.6,0 A 1.6,1.6 0 1 0 -1.6,0 Z");
            g.Freeze();
            return g;
        }

        Point HitPoint() => new(WinW / 2, _top.Value + Math.Max(8, _h.Value) - 2);

        void ThrowBlade()
        {
            _bladeHit = HitPoint();
            _bladeFrom = new Point(22, _bladeHit.Y + 58);
            _bladeTo = _bladeHit;
            _bladeTime = 0.55;
            _bladeAge = 0;
            _bladeStage = 1;
            _bladeTrail.Clear();
            _bladesThrown++;
            ColonyBlade.Visibility = Visibility.Visible;
            StartRendering();
        }

        void PullBlade()
        {
            _bladeFrom = _bladeHit;
            _bladeTo = new Point(WinW - 22, _bladeHit.Y + 62);
            _bladeTime = 0.55;
            _bladeAge = 0;
            _bladeStage = 3;
            _bladeTrail.Clear();
            ColonyBlade.Visibility = Visibility.Visible;
            StartRendering();
        }

        bool StepBlade(double dt)
        {
            if (_bladeStage is not (1 or 3)) return false;
            if (!ColonyFree) { Strike(); return false; } // see-through, Still or hidden: no throw, the message just opens
            _bladeAge += dt;
            double t = Math.Min(1, _bladeAge / _bladeTime), e = _bladeStage == 1 ? 1 - Math.Pow(1 - t, 2.2) : t * t;
            // A curved flight: up from below on the way in, down and away on the way out.
            var mid = new Point((_bladeFrom.X + _bladeTo.X) / 2, Math.Max(_bladeFrom.Y, _bladeTo.Y) + 34);
            double a = 1 - e;
            var at = new Point(a * a * _bladeFrom.X + 2 * a * e * mid.X + e * e * _bladeTo.X, a * a * _bladeFrom.Y + 2 * a * e * mid.Y + e * e * _bladeTo.Y);
            var group = (TransformGroup)ColonyBlade.RenderTransform;
            ((RotateTransform)group.Children[0]).Angle = (_bladeStage == 1 ? 1 : -1) * _bladeAge * 720;
            ((TranslateTransform)group.Children[1]).X = at.X;
            ((TranslateTransform)group.Children[1]).Y = at.Y;
            _bladeTrail.Add(at);
            if (_bladeTrail.Count > 7) _bladeTrail.RemoveAt(0);
            var trail = new StreamGeometry();
            using (var c = trail.Open())
            {
                c.BeginFigure(_bladeTrail[0], false, false);
                for (int i = 1; i < _bladeTrail.Count; i++) c.LineTo(_bladeTrail[i], true, true);
            }
            trail.Freeze();
            BladeTrail.Data = trail;
            if (t < 1) return true;
            if (_bladeStage == 1) Strike();
            else { _bladeStage = 0; ColonyBlade.Visibility = Visibility.Collapsed; BladeTrail.Data = null; }
            return false;
        }

        /// <summary>The blade strikes: two or three bats startle out from where it hit, and the waiting message opens.</summary>
        void Strike()
        {
            _bladeStage = 2;
            ColonyBlade.Visibility = Visibility.Collapsed;
            BladeTrail.Data = null;
            _bladeTrail.Clear();
            if (ColonyFree)
                for (int i = 0; i < 3; i++) Launch(_bladeHit + new Vector((i - 1) * 14, 0), new Vector((i - 1) * 0.5, 1), 0.85);
            _bladeLanded = true;
            try { UpdateMode(); }
            finally { _bladeLanded = false; }
            if (_mode != Mode.Message) _bladeStage = 0; // the message had gone before the blade got there
        }
    }
}
