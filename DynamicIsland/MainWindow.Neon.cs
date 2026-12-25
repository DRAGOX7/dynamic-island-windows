using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Neon look: a sign on a dark brick wall. A pink tube runs round the island just inside its edge, and the clock, the song's title
    /// and its buttons are tubes too. They flicker on when the island opens and when a message comes, and the tube round the edge glows
    /// with the low notes. Otherwise nothing moves and nothing is drawn.
    /// </summary>
    public partial class MainWindow
    {
        /// <summary>One colour of the sign: what its words are drawn with, and the light round them. It switches on a little after the last one.</summary>
        sealed class Circuit
        {
            public readonly Color Lit, Off;
            public readonly Color Light;
            public readonly SolidColorBrush Ink;
            public readonly List<DropShadowEffect> Glows = new();
            public double Level = 1;

            public Circuit(Color light)
            {
                Light = light;
                Lit = Neon.Mix(light, Colors.White, 0.42);
                Off = Neon.Mix(light, Color.FromRgb(0x30, 0x26, 0x2C), 0.62);
                Ink = new SolidColorBrush(Lit);
            }

            public DropShadowEffect Glow(double reach)
            {
                var e = new DropShadowEffect { Color = Light, BlurRadius = reach, ShadowDepth = 0, Opacity = 0.9, RenderingBias = RenderingBias.Performance };
                Glows.Add(e);
                return e;
            }

            public void Set(double level)
            {
                if (Math.Abs(level - Level) < 0.004) return;
                Level = level;
                Ink.Color = Neon.Mix(Off, Lit, level);
                foreach (var g in Glows) g.Opacity = 0.9 * level;
            }
        }

        const double NeonRest = 0.86, NeonOnFor = 1.05;  // the tube's light at rest, and how long switching on takes
        readonly Circuit _neonPink = new(Neon.Pink), _neonCyan = new(Neon.Cyan), _neonAmber = new(Neon.Amber);
        DropShadowEffect _neonClockGlow, _neonIdleGlow, _neonTitleGlow, _neonButtonGlow;
        (Color colour, double reach, DropShadowEffect glow)[] _neonOwn = Array.Empty<(Color, double, DropShadowEffect)>(); // the clock in a colour of your own
        double _neonAge = -1, _neonGlow = NeonRest;
        Geometry _neonFor;
        int _neonLit;                                 // how often it switched on: for the tests

        bool NeonOn => _settings.Look == "neon";
        bool NeonFree => NeonOn && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

        void InitNeon()
        {
            _neonClockGlow = _neonPink.Glow(18);
            _neonIdleGlow = _neonPink.Glow(9);
            _neonTitleGlow = _neonAmber.Glow(11);
            _neonButtonGlow = _neonCyan.Glow(12);
            // The light round the tube: thin layers on each other, each wider than the last, so it fades without steps.
            var light = new SolidColorBrush(Color.FromArgb(0x13, Neon.Pink.R, Neon.Pink.G, Neon.Pink.B));
            light.Freeze();
            for (int i = 0; i < 11; i++) TubeHalo.Children.Add(new System.Windows.Shapes.Path { Stroke = light, StrokeLineJoin = PenLineJoin.Round });
        }

        /// <summary>After a look was chosen: the title, the buttons and the clock become tubes, or what they were.</summary>
        void ApplyNeon()
        {
            _neonAge = -1;
            LightNeon(1);
            _neonGlow = NeonRest;
            _neonFor = null;
            if (NeonOn)
            {
                ETitle.Foreground = _neonAmber.Ink;
                ETitle.Effect = _neonTitleGlow;
                foreach (var b in new[] { BtnPrev, BtnPlay, BtnNext }) { b.Foreground = _neonCyan.Ink; b.Effect = _neonButtonGlow; }
            }
            else if (ETitle.Effect != null)
            {
                ETitle.ClearValue(TextBlock.ForegroundProperty);
                ETitle.Effect = null;
                foreach (var b in new[] { BtnPrev, BtnPlay, BtnNext }) { b.ClearValue(Control.ForegroundProperty); b.Effect = null; }
            }
            ApplyClock();
            ShapeNeon();
        }

        /// <summary>The light round a clock: the sign's pink, or the colour you chose for the clock.</summary>
        Effect NeonGlow(Brush chosen, bool small)
        {
            if (!NeonOn) return null;
            if (chosen is not SolidColorBrush own) return small ? _neonIdleGlow : _neonClockGlow;
            double reach = small ? 9 : 18;
            foreach (var o in _neonOwn) if (o.colour == own.Color && o.reach == reach) return o.glow;
            var glow = new DropShadowEffect { Color = own.Color, BlurRadius = reach, ShadowDepth = 0, Opacity = 0.9, RenderingBias = RenderingBias.Performance };
            glow.Freeze();
            _neonOwn = _neonOwn.Length > 3 ? new[] { (own.Color, reach, glow) } : [.. _neonOwn, (own.Color, reach, glow)];
            return glow;
        }

        void LightNeon(double pink, double? cyan = null, double? amber = null)
        {
            _neonPink.Set(pink);
            _neonCyan.Set(cyan ?? pink);
            _neonAmber.Set(amber ?? pink);
        }

        /// <summary>The tube, a little inside the island's outline. Drawn again only when the island changes shape.</summary>
        void ShapeNeon()
        {
            bool show = NeonOn && !Thin(_mode) && _h.Value > 8 && !_hiddenForFullscreen;
            var shape = show ? IslandShape.Data : null;
            if (shape == _neonFor && (show || TubeCore.Data == null)) return;
            _neonFor = shape;
            if (shape == null) { LayTube(null, 0); NeonLayer.Clip = null; return; }

            double w = Math.Max(0, _w.Value), h = Math.Max(0, _h.Value), big = Math.Clamp((h - 40) / 120, 0, 1);
            double inset = 3 + 3.5 * big, cx = WinW / 2, x0 = cx - w / 2 + inset, x1 = cx + w / 2 - inset;
            Geometry line;
            if (Floating)
            {
                double r = Math.Max(0, Math.Min(_r.Value, Math.Min(w, h) / 2) - inset);
                line = new RectangleGeometry(new Rect(x0, _top.Value + inset, Math.Max(0, x1 - x0), Math.Max(0, h - 2 * inset)), r, r);
            }
            else
            {
                // It comes down from behind the top of the screen, and goes back up there.
                double r = Math.Max(1, Math.Min(_r.Value, Math.Min(h, w / 2)) - inset), y = h - inset;
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(x0, -8), false, false);
                    c.LineTo(new Point(x0, y - r), true, true);
                    c.ArcTo(new Point(x0 + r, y), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
                    c.LineTo(new Point(x1 - r, y), true, true);
                    c.ArcTo(new Point(x1, y - r), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
                    c.LineTo(new Point(x1, -8), true, true);
                }
                line = g;
            }
            line.Freeze();
            TubeGlass.StrokeThickness = 1.7 + 1.2 * big;
            TubeCore.StrokeThickness = 0.7 + 0.5 * big;
            LayTube(line, 9 + 13 * big);
            NeonLayer.Clip = shape; // the light stays on the wall
            GlowTube();
        }

        void LayTube(Geometry line, double reach)
        {
            int n = TubeHalo.Children.Count;
            for (int i = 0; i < n; i++)
            {
                var layer = (System.Windows.Shapes.Path)TubeHalo.Children[i];
                layer.StrokeThickness = 2 + reach * Math.Pow((i + 1.0) / n, 1.5);
                layer.Data = line;
            }
            TubeGlass.Data = TubeCore.Data = line;
        }

        /// <summary>The tube as bright as it is now. Its light grows and shrinks more than the glass itself.</summary>
        void GlowTube()
        {
            double on = _neonPink.Level, glow = _neonGlow * on;
            TubeHalo.Opacity = glow;
            TubeGlass.Opacity = 0.3 + 0.7 * on;
            TubeCore.Opacity = on * (0.6 + 0.4 * _neonGlow);
        }

        /// <summary>When the island opens and when a message comes, the sign is switched on.</summary>
        void NeonModeChange(Mode from, Mode to)
        {
            if (to == from || !NeonFree) return;
            if (to is Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question)
            {
                _neonAge = 0;
                _neonLit++;
                LightNeon(0.12);
                GlowTube();
                StartRendering();
            }
        }

        /// <summary>A tube starting: dark, a short flash, dark again, then it catches. One flash and no more, because quick flashing is
        /// hard on some people's eyes.</summary>
        static double Starting(double t) => t < 0.08 ? 0.12 : t < 0.16 ? 0.75 : t < 0.32 ? 0.18 : Math.Min(1, 0.55 + (t - 0.32) * 1.6);

        /// <summary>Once per frame. Returns false when the sign burns steadily.</summary>
        bool StepNeon(double dt)
        {
            if (!NeonOn) { if (TubeCore.Data != null) ShapeNeon(); return false; }
            ShapeNeon();
            bool free = NeonFree, starting = false;
            if (_neonAge >= 0)
            {
                _neonAge += dt;
                starting = free && _neonAge < NeonOnFor;
                if (starting) LightNeon(Starting(_neonAge), Starting(_neonAge - 0.22), Starting(_neonAge - 0.11));
                else { _neonAge = -1; LightNeon(1); }
            }

            double target = NeonRest;
            if (free && _media is { IsPlaying: true } && BarsVisible)
                target = 0.66 + 0.34 * Math.Clamp(((_barLevels[0] + _barLevels[1]) / 2 - 0.25) / 0.6, 0, 1);
            double was = _neonGlow;
            _neonGlow += (target - _neonGlow) * Math.Min(1, dt * (target > _neonGlow ? 22 : 7));
            bool settling = Math.Abs(target - _neonGlow) > 0.01;
            if (!settling) _neonGlow = target;
            if (starting || _neonGlow != was || TubeCore.Opacity < 0.5) GlowTube();
            return starting || settling;
        }
    }
}
