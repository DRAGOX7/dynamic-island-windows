using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using DynamicIsland.Animation;

namespace DynamicIsland.Services
{
    /// <summary>
    /// The Ink look: a black liquid that lives on the island. The island, its drips, the tendrils and a hanging message are one surface that
    /// melts together, worked out again for every frame while it moves. Only the wet edge is drawn; further in the island is black already.
    /// All measures are the window's own units. This half is the movement; the light is in Ink.Light.cs.
    /// </summary>
    public sealed partial class Ink
    {
        /// <summary>What the island is doing at this moment.</summary>
        public struct Scene
        {
            public double X0, X1, Top, Low, Radius;
            public bool Floating, Open, Line;      // Line: shrunk to a thin line, with no ink at all
            public bool Alive;                     // may move by itself
            public bool Still;                     // "Still" in Settings: no movement of its own, ever
            public Rect Message, Cover;            // empty when there is none
            public double Hang, HangSpeed;         // how far a message has come down
            public Point? Pointer;
            public double Beat;                    // how loud the low notes are, 0 to 1
            public double Patience;                // how many seconds the ropes hold a pointer that rests outside
        }

        sealed class Drip
        {
            public double At, SmallAt, Length, SmallLength, Thick, Period, Phase;
            public readonly Spring Len = new(0, 0.05), Sway = new(0, 0.05);
        }

        sealed class Finger
        {
            public double[] Path, Radii;
            public double Wait;                    // they do not all move at once
            public readonly Spring Grown = new(0, 0.004);
        }

        /// <summary>A rope from the island's edge to the pointer.</summary>
        sealed class Arm
        {
            public double At, Wait, Round, Breaks; // where along the edge, how late it starts, where on the pointer it holds, how much strain it bears
            public bool Gone;                      // it has broken, the others may still hold
            public readonly Spring Grown = new(0, 0.004);
            public double Torn, RootX, RootY, MidX, MidY, EndX, EndY; // since it broke, and how it lay at that moment
            public readonly Spring Back = new(0, 0.004);
        }

        sealed class Fall { public double X, Y, R, V; }
        sealed class Wave { public double X, Y, Age; }

        // Distances are from the nearer side: minus means from the right.
        readonly Drip[] _drips =
        {
            new() { At = 46, SmallAt = 27, Length = 30, SmallLength = 8, Thick = 1.0, Period = 7.5, Phase = 0.35 },
            new() { At = 78, SmallAt = 44, Length = 9, SmallLength = 0, Thick = 0.75, Period = 99 },
            new() { At = -42, SmallAt = -25, Length = 44, SmallLength = 13, Thick = 1.1, Period = 10.5 },
            new() { At = -74, SmallAt = -44, Length = 12, SmallLength = 0, Thick = 0.8, Period = 99 },
            new() { At = -232, SmallAt = -60, Length = 7, SmallLength = 0, Thick = 0.7, Period = 99 },
        };

        // Over the cover, from its lower left corner. Each is a curve of four points and how thick it is along the way.
        readonly Finger[] _fingers =
        {
            new() { Path = new double[] { -11, 26, -5, -8, -9, -36, 10, -70 }, Radii = new[] { 13, 8.5, 5.5, 1.2 }, Wait = 0.10 },
            new() { Path = new double[] { -8, 24, 8, -6, 14, -26, 36, -50 }, Radii = new[] { 13, 8, 5, 1.2 }, Wait = 0.02 },
            new() { Path = new double[] { -2, 26, 20, 4, 34, -6, 64, -24 }, Radii = new[] { 13, 8, 5, 1.2 }, Wait = 0.06 },
            new() { Path = new double[] { 0, 30, 30, 22, 52, 14, 86, 12 }, Radii = new[] { 12, 7.5, 4.5, 1.0 }, Wait = 0.14 },
        };

        readonly Arm[] _arms =
        {
            new() { At = -1.00, Wait = 0.07, Round = 3.6, Breaks = 0.66 }, new() { At = -0.56, Wait = 0.02, Round = 2.7, Breaks = 0.86 }, new() { At = -0.17, Wait = 0.00, Round = 1.9, Breaks = 9 },
            new() { At = 0.22, Wait = 0.03, Round = 1.1, Breaks = 0.93 }, new() { At = 0.62, Wait = 0.05, Round = 0.3, Breaks = 0.79 }, new() { At = 1.00, Wait = 0.09, Round = -0.7, Breaks = 0.73 },
        };

        readonly Spring _open = new(0, 0.004), _there = new(0, 0.004), _swell = new(0, 0.01);
        readonly Spring _handX = new(0, 0.05), _handY = new(0, 0.05), _rootX = new(0, 0.05), _rootY = new(0, 0.05);
        readonly Spring[] _creep = { new(0, 0.05), new(0, 0.05), new(0, 0.05), new(0, 0.05) };
        readonly List<Fall> _falls = new();
        readonly List<Wave> _waves = new();
        readonly Spring[] _all;
        double _time = 11, _pace, _stir, _lastX0, _lastLow, _beat, _hold;
        double _grabbed;                           // since it took hold of the pointer
        double _tired, _strain, _speed;            // how long it has held on, how near it is to breaking, how fast the pointer goes
        Point? _lastPointer;
        Point _brokeAt;
        double _lastFar;
        bool _wasOpen, _held, _started, _grab, _flat, _spent;

        /// <summary>The ropes have the pointer: the island waits for what happens.</summary>
        public bool Holding => _grab && _s.Open;

        /// <summary>0 while it holds easily, 1 when the last rope breaks.</summary>
        public double Strain => _grab ? _strain : 0;

        /// <summary>Set when the last rope broke; whoever reads it clears it.</summary>
        public bool Snapped;
        Rect _cover;
        Scene _s;

        public Ink()
        {
            var all = new List<Spring> { _open, _there, _swell, _handX, _handY, _rootX, _rootY };
            all.AddRange(_creep);
            foreach (var d in _drips) { all.Add(d.Len); all.Add(d.Sway); }
            foreach (var f in _fingers) all.Add(f.Grown);
            foreach (var a in _arms) { all.Add(a.Grown); all.Add(a.Back); }
            _all = all.ToArray();
        }

        /// <summary>Something touched it here: a ring runs through it, and what hangs jumps.</summary>
        public void Touch(Point p)
        {
            if (_s.Still) return;
            if (_waves.Count > 3) _waves.RemoveAt(0);
            _waves.Add(new Wave { X = p.X, Y = p.Y });
            foreach (var d in _drips) d.Len.Velocity += 90 * d.Thick;
        }

        /// <summary>Forget everything: the next step starts from a dry island.</summary>
        public void Reset() { _started = false; _falls.Clear(); _waves.Clear(); Renew(); }

        void Start(Scene s)
        {
            _started = true;
            (_lastX0, _lastLow, _wasOpen, _held) = (s.X0, s.Low, s.Open, false);
            foreach (var spring in _all) spring.Snap(0);
            _open.Snap(s.Open ? 1 : 0);
            foreach (var d in _drips) { d.Len.Configure(0.6, 0.40); d.Sway.Configure(0.8, 0.30); }
            foreach (var c in _creep) c.Configure(0.55, 0.62);
            foreach (var f in _fingers) f.Grown.Configure(0.62, 0.62);
            _open.Configure(0.42, 1); _there.Configure(0.40, 1); _swell.Configure(0.34, 0.62);
            _handX.Configure(0.15, 0.74); _handY.Configure(0.15, 0.74); _rootX.Configure(0.34, 0.85); _rootY.Configure(0.34, 0.85);
            foreach (var a in _arms) { a.Grown.Configure(0.26, 0.8); a.Back.Configure(0.34, 0.42); a.Torn = 9; }
            _grab = _spent = Snapped = false;
            _lastPointer = null;
        }

        /// <summary>Moves everything on. Returns false once there is nothing left to move.</summary>
        public bool Step(double dt, Scene s)
        {
            _s = s;
            if (!_started) Start(s);
            if (!s.Cover.IsEmpty) _cover = s.Cover;
            bool alive = s.Alive && !s.Still;
            _pace += ((alive ? 1 : 0) - _pace) * (1 - Math.Exp(-dt * 3));
            if (s.Still || (!alive && _pace < 0.02)) _pace = 0;
            _time += dt * _pace;
            _beat += ((alive ? s.Beat : 0) - _beat) * (1 - Math.Exp(-dt * 14));
            if (!alive && _beat < 0.01) _beat = 0;

            // How fast the island itself moves: what hangs on it stays behind for a moment, and the surface gets restless.
            double vx = dt > 0 ? (s.X0 - _lastX0) / dt : 0, vy = dt > 0 ? (s.Low - _lastLow) / dt : 0;
            if (_flat && Math.Abs(_rootY.Target - _lastLow) < 2) { _rootY.Value += s.Low - _lastLow; _rootY.Target = s.Low; }
            else if (!_flat) { double by = (s.X0 - _lastX0) * (_rootX.Target < (s.X0 + s.X1) / 2 ? 1 : -1); _rootX.Value += by; _rootX.Target += by; }
            (_lastX0, _lastLow) = (s.X0, s.Low);
            _stir = Math.Max(s.Still ? 0 : Math.Min(1, (Math.Abs(vx) + Math.Abs(vy)) / 900), _stir * Math.Exp(-dt * 3.2));
            if (_stir < 0.01) _stir = 0;

            _open.Target = s.Open ? 1 : 0;
            _there.Target = s.Line ? 0 : 1;
            bool changed = s.Open != _wasOpen;
            if (changed && _grab) Release(); // the edge moves away by itself: that is no reason to break
            _wasOpen = s.Open;

            Hang(dt, alive, vx, vy);

            // Along the top of the screen. They draw back a little before they go out.
            double room = Math.Max(0, Math.Min(s.X0, 880 - s.X1) - 6);
            for (int i = 0; i < 4; i++)
            {
                bool lower = i % 2 == 1;
                double want = s.Floating || s.Line ? 0 : Math.Min(room, (s.Open ? lower ? 52 : 98 : lower ? 26 : 52) * (i < 2 ? 1 : 1.08));
                if (changed && !s.Still) _creep[i].Velocity = s.Open ? -260 - 70 * i : 160;
                _creep[i].Target = want * (1 + 0.07 * Math.Sin(_time * 0.6 + i * 1.7));
            }

            // Fingers on the cover. They let go of it while the pointer is there.
            bool holds = !s.Cover.IsEmpty && s.Open;
            if (holds != _held) { _held = holds; _hold = 0; }
            _hold += dt;
            bool near = holds && !s.Still && s.Pointer is { } q && new Rect(s.Cover.X - 6, s.Cover.Y - 6, s.Cover.Width + 12, s.Cover.Height + 12).Contains(q);
            for (int i = 0; i < _fingers.Length; i++)
            {
                var f = _fingers[i];
                double want = !holds ? 0 : near ? 0.30 : 1 + 0.035 * Math.Sin(_time * 1.1 + i * 1.9);
                if (want > 0 && f.Grown.Target == 0 && !s.Still)
                {
                    if (_hold < 0.18 + f.Wait) continue;
                    f.Grown.Velocity = -1.4;
                }
                f.Grown.Target = want;
            }

            Reach(dt);

            for (int i = _falls.Count - 1; i >= 0; i--)
            {
                var f = _falls[i];
                f.V += 760 * dt; f.Y += f.V * dt; f.R -= dt * 5.5;
                if (f.R < 0.5 || s.Still) _falls.RemoveAt(i);
            }
            for (int i = _waves.Count - 1; i >= 0; i--) { _waves[i].Age += dt; if (_waves[i].Age > 1.3) _waves.RemoveAt(i); }

            bool moving = false;
            foreach (var a in _arms) { a.Torn = Math.Min(9, a.Torn + dt); moving |= a.Torn < 0.4; }
            foreach (var spring in _all)
                if (s.Still) spring.Snap(spring.Target);
                else moving |= spring.Step(dt);
            return moving || _pace > 0 || _stir > 0 || _beat > 0 || _falls.Count > 0 || _waves.Count > 0 || (holds && _hold < 0.5 && !s.Still);
        }

        /// <summary>The drips: they fill slowly until the neck gives way, lag behind the island, and lean towards the pointer.</summary>
        void Hang(double dt, bool alive, double vx, double vy)
        {
            var s = _s;
            double open = Math.Clamp(_open.Value, 0, 1);
            for (int i = 0; i < _drips.Length; i++)
            {
                var d = _drips[i];
                double length = s.Line ? 0 : s.Open ? d.Length : s.Message.IsEmpty ? d.SmallLength : d.SmallLength * 0.4;
                double x = DripX(d, open), tip = s.Low + d.Len.Value, aim = 0.9 * Math.Sin(_time * 0.9 + i * 2.1) * _pace;
                if (alive && length > 20)
                {
                    d.Phase += dt / d.Period;
                    double full = Math.Clamp((d.Phase - 0.35) / 0.65, 0, 1);
                    length *= 1 + 0.55 * full * full;
                    if (d.Phase >= 1)
                    {
                        _falls.Add(new Fall { X = x + d.Sway.Value, Y = tip, R = 3.5 * d.Thick, V = 30 });
                        d.Phase = 0;
                        d.Len.Value *= 0.72;
                        d.Len.Velocity = -260;
                    }
                }
                if (!s.Still)
                {
                    d.Len.Value = Math.Clamp(d.Len.Value - vy * dt * 0.30, 0, 90);
                    d.Sway.Value = Math.Clamp(d.Sway.Value - vx * dt * 0.30 * (d.At > 0 ? 1 : -1), -18, 18);
                    if (_flat && length < 20) length *= 1 - Math.Clamp(_swell.Value, 0, 1) * Smooth(64, 40, Math.Abs(x - _rootX.Value)); // out of the way of the ropes
                    if (s.Pointer is { } p && length > 4)
                    {
                        double pull = Smooth(100, 18, Dist(p.X - x, p.Y - tip));
                        aim += Math.Clamp((p.X - x) * 0.55, -15, 15) * pull;
                        length += Math.Clamp(p.Y - tip, -6, 20) * pull * (s.Open ? 1 : 0.4);
                    }
                }
                d.Len.Target = length;
                d.Sway.Target = aim;
            }
        }

        /// <summary>
        /// Near the pointer the edge swells. Once the pointer is beyond it, ropes from along the edge take hold of it and stretch, until it has
        /// gone too far: then they break one after the other, one half springs back and the other dries up on the pointer. They also tire
        /// of a pointer that only rests there. Whoever just hurries away is left alone.
        /// </summary>
        void Reach(double dt)
        {
            var s = _s;
            if (s.Pointer is not { } p || s.Still || s.Line)
            {
                _swell.Target = 0;
                _lastPointer = null;
                if (_grab) Tear();
                return;
            }
            double moved = _lastPointer is { } was ? Dist(p.X - was.X, p.Y - was.Y) : 0;
            _lastPointer = p;
            if (dt > 0) _speed = Math.Max(moved / dt, _speed * Math.Exp(-dt * 12)); // at once when it starts, a moment later when it stops
            double x = Math.Clamp(p.X, s.X0, s.X1), y = Math.Clamp(p.Y, s.Top, s.Low), size = s.Open ? 1 : 0.5;
            bool outside = x != p.X || y != p.Y;
            double left = x - s.X0, right = s.X1 - x, low = s.Low - y, up = s.Floating ? y - s.Top : 1e3;
            double d = outside ? Dist(p.X - x, p.Y - y) : Math.Min(Math.Min(left, right), Math.Min(low, up));
            if (outside) _flat = Math.Abs(p.Y - y) >= Math.Abs(p.X - x);
            else
            {
                _flat = d == low || d == up;
                if (d == low) y = s.Low; else if (d == up) y = s.Top; else x = d == left ? s.X0 : s.X1;
            }
            // Not out of the round corners, where there is nothing to hold on to.
            double spread = 40 * size, middle = (s.X0 + s.X1) / 2;
            if (_flat) x = Math.Clamp(x, Math.Min(s.X0 + spread * 0.8, middle), Math.Max(s.X1 - spread * 0.8, middle));
            else y = Math.Clamp(y, Math.Min(s.Top + spread * 0.9, s.Low), Math.Max(s.Top, s.Low - s.Radius * 0.6 - spread * 0.5));

            if (_swell.Value < 0.03 && !_grab) { _rootX.Snap(x); _rootY.Snap(y); }
            _rootX.Target = x; _rootY.Target = y;
            double far = Limit;
            if (!outside || d > far * 1.6 || Dist(p.X - _brokeAt.X, p.Y - _brokeAt.Y) > 120) _spent = false;
            if (!_grab && !_spent && outside && d < far * 0.72 && _speed < 800)
            {
                _grab = true;
                _grabbed = _tired = _strain = 0;
                _lastFar = d;
                _handX.Snap(p.X); _handY.Snap(p.Y);
                for (int i = 0; i < _arms.Length; i++) { _arms[i].Grown.Snap(0); _arms[i].Gone = false; }
            }
            else if (_grab && !outside) Release();

            _grabbed += dt;
            if (_grab)
            {
                // Playing with them tires them far less than lying still in front of them.
                _tired = Math.Max(0, _tired + dt * (_speed > 25 ? 0.3 : 1) - Math.Max(0, _lastFar - d) * 0.02); // coming closer gives them strength
                _lastFar = d;
                double worn = _tired / Math.Max(0.5, s.Patience);
                _strain += (Math.Max(d / far, worn < 0.45 ? 0 : 0.6 + 0.4 * (worn - 0.45) / 0.55) - _strain) * (1 - Math.Exp(-dt * 26));
                if (d > far || worn >= 1) Tear();
                else foreach (var a in _arms)
                {
                    if (!a.Gone && _strain > a.Breaks) { a.Gone = true; Tear(a); }
                    else if (a.Gone && _strain < a.Breaks - 0.12) a.Gone = false; // close again: it reaches out once more
                }
            }
            foreach (var a in _arms) a.Grown.Target = !_grab || a.Gone || (!s.Open && a.At is not (-0.56 or -0.17 or 0.62)) ? 0 : _grabbed > a.Wait ? 1 : a.Grown.Target;
            _handX.Target = p.X; _handY.Target = p.Y;
            _swell.Target = outside ? _grab ? 1 : Smooth(far * 1.5, far * 0.7, d) * 0.7 : Smooth(44, 8, d) * 0.75;
        }

        /// <summary>How far a rope stretches.</summary>
        double Limit => _s.Open ? 84 : 36;

        /// <summary>They slide back without breaking.</summary>
        void Release()
        {
            _grab = false;
            foreach (var a in _arms) a.Grown.Target = 0;
        }

        /// <summary>The last of them breaks.</summary>
        void Tear()
        {
            _grab = false;
            _spent = Snapped = true;
            _brokeAt = new Point(_handX.Target, _handY.Target);
            foreach (var a in _arms) Tear(a);
            if (_waves.Count > 3) _waves.RemoveAt(0);
            _waves.Add(new Wave { X = _rootX.Value, Y = _rootY.Value });
        }

        void Tear(Arm a)
        {
            if (a.Grown.Value > 0.4)
            {
                (a.RootX, a.RootY, a.EndX, a.EndY) = Ends(a);
                double at = 0.48 + 0.14 * Math.Sin(a.At * 7);
                a.MidX = a.RootX + (a.EndX - a.RootX) * at - _rootX.Value; a.MidY = a.RootY + (a.EndY - a.RootY) * at - _rootY.Value;
                a.RootX -= _rootX.Value; a.RootY -= _rootY.Value;
                a.Torn = 0;
                a.Back.Snap(1);
                a.Back.Velocity = -9;
                a.Back.Target = 0;
            }
            a.Grown.Snap(0);
        }

        /// <summary>Where a rope starts on the edge, and where it holds the pointer.</summary>
        (double rx, double ry, double ex, double ey) Ends(Arm a)
        {
            double spread = (_s.Open ? 40 : 20) * a.At, rx = _rootX.Value, ry = _rootY.Value;
            if (_flat) rx = Math.Clamp(rx + spread, Math.Min(_s.X0 + 9, rx), Math.Max(_s.X1 - 9, rx)); else ry += spread * 0.8;
            double hold = _s.Open ? 4 : 2; // close enough to be one drop on the pointer
            return (rx, ry, _handX.Value + Math.Cos(a.Round) * hold, _handY.Value + Math.Sin(a.Round) * hold);
        }

        static double Dist(double x, double y) => Math.Sqrt(x * x + y * y);

        double DripX(Drip d, double open)
        {
            double at = d.SmallAt + (d.At - d.SmallAt) * open, half = (_s.X1 - _s.X0) / 2;
            return at > 0 ? _s.X0 + Math.Min(at, half) : _s.X1 + Math.Max(at, -half);
        }

        // ------------------------------------------------------------------ shape

        /// <summary>A row of circles that get thicker and thinner: a drip, a tendril, a neck.</summary>
        sealed class Strand
        {
            public float[] X, Y, R, Short;         // Short: one over the square of each part's length
            public float Blend, Left, Top, Right, Low;
        }

        readonly List<Strand> _under = new(), _over = new(); // part of the island's own surface, and on top of it

        static Strand Curve(double x0, double y0, double x1, double y1, double x2, double y2, double x3, double y3, double[] radii, double blend, double until = 1, double size = 1, int n = 14)
        {
            var s = new Strand { X = new float[n], Y = new float[n], R = new float[n], Short = new float[n], Blend = (float)blend, Left = float.MaxValue, Top = float.MaxValue, Right = float.MinValue, Low = float.MinValue };
            for (int i = 0; i < n; i++)
            {
                double v = i / (n - 1.0), u = v * until, o = 1 - u;
                double a = o * o * o, b = 3 * o * o * u, c = 3 * o * u * u, d = u * u * u;
                s.X[i] = (float)(a * x0 + b * x1 + c * x2 + d * x3);
                s.Y[i] = (float)(a * y0 + b * y1 + c * y2 + d * y3);
                double w = v * (radii.Length - 1);
                int k = Math.Min((int)w, radii.Length - 2);
                w -= k; w = w * w * (3 - 2 * w);
                s.R[i] = (float)((radii[k] + (radii[k + 1] - radii[k]) * w) * size);
                s.Left = Math.Min(s.Left, s.X[i] - s.R[i]); s.Right = Math.Max(s.Right, s.X[i] + s.R[i]);
                s.Top = Math.Min(s.Top, s.Y[i] - s.R[i]); s.Low = Math.Max(s.Low, s.Y[i] + s.R[i]);
                if (i > 0) { float vx = s.X[i] - s.X[i - 1], vy = s.Y[i] - s.Y[i - 1]; s.Short[i - 1] = 1 / Math.Max(vx * vx + vy * vy, 1e-5f); }
            }
            return s;
        }

        /// <summary>A drop that runs along a strand.</summary>
        static void Swelling(Strand s, double at, double much)
        {
            for (int i = 0; i < s.R.Length; i++)
            {
                double off = (i / (s.R.Length - 1.0) - at) / 0.085, ends = Math.Min(1, Math.Min(at - 0.2, 0.86 - at) * 9);
                s.R[i] += (float)(much * Math.Max(0, ends) * Math.Exp(-off * off));
            }
            s.Left -= (float)much; s.Right += (float)much; s.Top -= (float)much; s.Low += (float)much;
        }

        void Shape()
        {
            _under.Clear(); _over.Clear();
            var s = _s;
            double open = Math.Clamp(_open.Value, 0, 1), there = Math.Clamp(_there.Value, 0, 1);
            if (there < 0.02) return;

            foreach (var d in _drips)
            {
                double len = Math.Max(0, d.Len.Value) * there;
                if (len < 0.6) continue;
                double x = DripX(d, open), size = (0.62 + 0.38 * open) * d.Thick, bead = Math.Min(3.7 * size, 0.8 + len * 0.22), neck = Math.Min(bead, Math.Clamp(3.2 - len * 0.032, 1.15, 3) * size);
                double sway = d.Sway.Value * Math.Min(1, len / 24), root = Math.Min(8.5 * size, 1 + len * 0.30);
                _under.Add(Curve(x, s.Low - root * (0.3 + 0.4 * Math.Min(1, len / 26)), x, s.Low + len * 0.3, x + sway * 0.3, s.Low + len * 0.6, x + sway, s.Low + len, new[] { root, neck * 1.25, neck, bead }, 11 * size));
            }
            foreach (var f in _falls)
            {
                double tail = Math.Min(16, f.V * 0.035);
                _under.Add(Curve(f.X, f.Y - tail, f.X, f.Y - tail * 0.6, f.X, f.Y - tail * 0.3, f.X, f.Y, new[] { 0.4, f.R * 0.6, f.R }, 3, n: 7));
            }
            for (int i = 0; i < 4; i++)
            {
                double len = _creep[i].Value, thick = (0.62 + 0.38 * open) * there;
                if (len < 2) continue;
                bool left = i < 2, lower = i % 2 == 1;
                double x = left ? s.X0 : s.X1, way = left ? -1 : 1, sag = Math.Sin(_time * 0.7 + i) * 1.2;
                if (lower) _under.Add(Curve(x - way * 5, 8 * thick, x + way * len * 0.3, 12 * thick, x + way * len * 0.6, 3 + sag, x + way * len, 8 + sag, new[] { 9.0, 4.4, 2.4, 0.9 }, 12, 1, thick));
                else _under.Add(Curve(x - way * 8, 0, x + way * len * 0.3, 3.5 + sag, x + way * len * 0.65, -0.5, x + way * len, 1.5, new[] { 13.0, 6, 3.2, 0.8 }, 14, 1, thick));
            }

            double build = 0.55 + 0.45 * open;
            foreach (var a in _arms)
            {
                double g = Math.Min(1, a.Grown.Value);
                if (g > 0.03)
                {
                    var (rx, ry, ex, ey) = Ends(a);
                    double worn = Smooth(a.Breaks > 1 ? 0.75 : a.Breaks - 0.22, Math.Min(a.Breaks, 1), _strain);
                    double len = Dist(ex - rx, ey - ry), thin = Math.Clamp(1.40 - 0.50 * len / (Limit + 20), 0.7, 1.3) * build;
                    double bow = Math.Sin(_time * 2.1 + a.At * 5) * 2.2 + a.At * len * 0.10 + Math.Sin(_time * 47 + a.At * 9) * 1.5 * worn;
                    // Away from the edge first, then round to the pointer.
                    double nx = _flat ? 0 : Math.Sign(ex - rx), ny = _flat ? Math.Sign(ey - ry) : 0, mid = thin * (1 - 0.48 * worn);
                    var rope = Curve(rx, ry, rx + nx * len * 0.38 + (_flat ? bow : 0), ry + ny * len * 0.38 + (_flat ? 0 : bow), ex + (rx - ex) * 0.34, ey + (ry - ey) * 0.34, ex, ey,
                        new[] { 6.6 * thin * Math.Clamp(len / 44, 0.55, 1), 3.3 * thin * Math.Clamp(len / 44, 0.7, 1), 2.1 * mid, 1.9 * mid, 2.7 * build }, 14 * build, g, n: 18);
                    if (len > 16) Swelling(rope, 0.22 + 0.62 * ((_time * 0.42 + a.Round * 0.37 + 9) % 1), 1.25 * build);
                    _under.Add(rope);
                }
                if (a.Torn < 0.30)
                {
                    // the half on the pointer draws together into a drop, and that is gone at once
                    double left = 1 - a.Torn / 0.30, pull = left * left * left, hx = _handX.Value + Math.Cos(a.Round) * 3 * left, hy = _handY.Value + Math.Sin(a.Round) * 3 * left;
                    double wx = (_rootX.Value + a.MidX - hx) * pull, wy = (_rootY.Value + a.MidY - hy) * pull, cap = Math.Min(1, 30 / Math.Max(1, Dist(wx, wy))), fat = Math.Sqrt(left);
                    _under.Add(Curve(hx + wx * cap, hy + wy * cap, hx + wx * cap * 0.6, hy + wy * cap * 0.6, hx + wx * cap * 0.3, hy + wy * cap * 0.3, hx, hy, new[] { 0.2, 0.9 * fat, 1.6 * fat, 2.6 * fat }, 6, n: 10));
                }
                double back = a.Back.Value;
                if (a.Torn < 9 && back > 0.02)
                {
                    // and the one that springs back
                    double rx = Math.Clamp(_rootX.Value + a.RootX, s.X0 + Math.Min(14, (s.X1 - s.X0) / 2), s.X1 - Math.Min(14, (s.X1 - s.X0) / 2)), ry = Math.Min(_rootY.Value + a.RootY, s.Low), tx = rx + (a.MidX - a.RootX) * back, ty = ry + (a.MidY - a.RootY) * back, curl = (1 - back) * a.At * 9;
                    double size = build * Math.Min(1, back * 2.2);
                    _under.Add(Curve(rx, ry, rx + (tx - rx) * 0.4, ry + (ty - ry) * 0.4, tx - (tx - rx) * 0.25 + curl, ty - (ty - ry) * 0.25, tx, ty, new[] { 4.6 * size, 2 * size, 1.5 * size, 2.6 * size }, 10 * size + 0.5, n: 10));
                }
            }

            if (!s.Message.IsEmpty)
            {
                double cx = (s.X0 + s.X1) / 2, k = Math.Clamp(s.Hang, 0, 1), gap = s.Message.Y - s.Low, pull = Math.Clamp(s.HangSpeed * 1.6, -5, 16);
                if (gap > 0) _under.Add(Curve(cx, s.Low - 2, cx, s.Low + gap * 0.3, cx, s.Low + gap * 0.7, cx, s.Message.Y + 3, new[] { 9 - 2 * k, 10 - 7.4 * k, 10 - 7.4 * k, 9 - k }, 13));
                foreach (var (at, len) in new[] { (0.56, 13.0), (0.24, 5.0), (0.80, 4.0) })
                {
                    double l = (len + pull * len / 13) * k, x = s.Message.X + s.Message.Width * at, y = s.Message.Bottom;
                    if (l > 1) _under.Add(Curve(x, y - 3, x, y + l * 0.4, x, y + l * 0.7, x, y + l, new[] { Math.Min(6.5, 2 + l * 0.4), 2, 1.5, Math.Min(2.7, 1 + l * 0.15) }, 9));
                }
            }

            double hold = 0, left0 = _cover.X, under = _cover.Bottom;
            foreach (var f in _fingers)
            {
                double g = f.Grown.Value;
                hold = Math.Max(hold, g);
                if (g < 0.02) continue;
                var p = f.Path;
                _over.Add(Curve(left0 + p[0], under + p[1], left0 + p[2], under + p[3], left0 + p[4], under + p[5], left0 + p[6], under + p[7], f.Radii, 9, Math.Min(g, 1.12), Math.Min(1, 0.35 + g * 0.65) * (1 + 0.14 * _beat), 18));
            }
            if (hold > 0.02)
            {
                // the pool they come out of, and what runs along under the cover
                double g = Math.Min(1, hold), low = s.Low - 4;
                _over.Add(Curve(s.X0 + 9, under - 14, s.X0 + 11, under + 8, left0 - 4, under + 22, left0 + 18, under + 33, new[] { 0.5, 8, 13, 9 }, 10, 1, g));
                _over.Add(Curve(left0, under + 32, left0 + 40, low - 6, left0 + 80, low - 4, left0 + 136, low + 1, new[] { 11, 7.5, 5, 1 }, 10, 1, g));
            }
        }

        static double Smooth(double a, double b, double x) { double t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    }
}
