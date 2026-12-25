using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        // ------------------------------------------------------------------ the music visualizer

        readonly List<Path> _waves = new();
        readonly float[] _specBuf = new float[AudioService.SpectrumCount];
        readonly double[] _specLevels = new double[AudioService.SpectrumCount];

        string VisStyle => _settings.VisualizerStyle is "spectrum" or "wave" ? _settings.VisualizerStyle : "bars";

        /// <summary>The little visualizer beside the song, in its chosen style, in all three places it shows.</summary>
        void BuildBars()
        {
            CoverSpectrum.Fill = WindowOn ? Desktop.Meter : _accent;
            _compactBars.Clear(); _npBars.Clear(); _expandedBars.Clear(); _waves.Clear();
            foreach (var (host, list) in new[] { (CBars, _compactBars), (NPBars, _npBars), (EBars, _expandedBars) })
            {
                host.Children.Clear();
                if (VisStyle == "wave")
                {
                    var p = new Path { Width = 20, Height = 16, Fill = _accent, VerticalAlignment = VerticalAlignment.Center };
                    host.Children.Add(p);
                    _waves.Add(p);
                }
                else if (VisStyle == "spectrum") MakeBars(host, list, 1.8, 1.3, 7);
                else MakeBars(host, list, 3, 2.2, 4);
            }
        }

        /// <summary>The share of the fine spectrum that one of n bars stands for.</summary>
        double Group(int i, int n)
        {
            int a = i * _specLevels.Length / n, b = Math.Max(a + 1, (i + 1) * _specLevels.Length / n);
            double sum = 0;
            for (int k = a; k < b; k++) sum += _specLevels[k];
            return sum / (b - a);
        }

        /// <summary>Moves the fine spectrum one step and draws every visualizer from it. Returns true once nothing moves.</summary>
        bool StepVisualizer(double step, bool playing)
        {
            if (playing && _audio.Capturing) _audio.ReadSpectrum(_specBuf);
            bool settled = true;
            for (int i = 0; i < _specLevels.Length; i++)
            {
                double target = !playing ? 0 : _audio.Capturing ? _specBuf[i] : 0.4 + 0.3 * Math.Sin(_barClock * (4.3 + i * 0.37) + i * 0.9);
                double cur = _specLevels[i];
                double k = target > cur ? 1 - Math.Exp(-step * 30) : 1 - Math.Exp(-step * 8);
                cur += (target - cur) * k;
                _specLevels[i] = cur;
                if (Math.Abs(target - cur) > 0.01) settled = false;
            }

            if (VisStyle == "bars")
                for (int i = 0; i < 4; i++) { double h = 3 + _barLevels[i] * 13; _compactBars[i].Height = h; _npBars[i].Height = h; _expandedBars[i].Height = h; }
            else if (VisStyle == "spectrum")
                for (int i = 0; i < 7; i++) { double h = 2 + Group(i, 7) * 14; _compactBars[i].Height = h; _npBars[i].Height = h; _expandedBars[i].Height = h; }
            else
            {
                var amps = Enumerable.Range(0, 11).Select(i => 0.35 + Math.Pow(Group(i, 11), 1.8) * 7.6 * (i % 2 == 0 ? 1 : 0.55)).ToArray(); // alternate highs and lows: it reads as a wave
                var g = Wave(amps, 20, 16);
                foreach (var p in _waves) p.Data = g;
            }

            // The spectrum under the cover on the music page
            bool big = _settings.VisualizerUnderCover && _mode == Mode.Expanded && _tabPanel == HomeTab && _motion != 2;
            CoverSpectrum.Visibility = big ? Visibility.Visible : Visibility.Collapsed;
            if (big) CoverSpectrum.Data = Spectrum(16, 104, 22);

            // The cover breathes with the low notes
            double beat = _settings.CoverPulse && playing && _mode == Mode.Expanded ? Math.Clamp((_barLevels[0] * 0.7 + _barLevels[1] * 0.3 - 0.35) / 0.65, 0, 1) : 0;
            CoverScale.ScaleX = CoverScale.ScaleY = 1 + 0.045 * beat;
            Nod(playing);
            return settled;
        }

        /// <summary>n rounded bars across w, rising from the bottom of h.</summary>
        Geometry Spectrum(int n, double w, double h)
        {
            var g = new GeometryGroup();
            double gap = 2.6, bw = (w - gap * (n - 1)) / n, round = Tones.IsWindow ? 0 : bw / 2;
            for (int i = 0; i < n; i++)
            {
                double bh = 2 + Group(i, n) * (h - 2);
                g.Children.Add(new RectangleGeometry(new Rect(i * (bw + gap), h - bh, bw, bh), round, round));
            }
            g.Freeze();
            return g;
        }

        /// <summary>A smooth wave, as tall at each point as amps says, mirrored about the middle and tapering at both ends.</summary>
        static Geometry Wave(double[] amps, double w, double h)
        {
            int n = amps.Length + 2;
            var pts = new Point[n];
            for (int i = 0; i < n; i++) pts[i] = new Point(w * i / (n - 1), i == 0 || i == n - 1 ? 0.5 : amps[i - 1]);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                double mid = h / 2;
                c.BeginFigure(new Point(0, mid), true, true);
                void Curve(Func<int, Point> at, int from, int to, int dir)
                {
                    for (int i = from; i != to; i += dir)
                    {
                        Point p0 = at(Math.Clamp(i - dir, 0, n - 1)), p1 = at(i), p2 = at(i + dir), p3 = at(Math.Clamp(i + 2 * dir, 0, n - 1));
                        c.BezierTo(new Point(p1.X + (p2.X - p0.X) / 6, p1.Y + (p2.Y - p0.Y) / 6), new Point(p2.X - (p3.X - p1.X) / 6, p2.Y - (p3.Y - p1.Y) / 6), p2, true, true);
                    }
                }
                Curve(i => new Point(pts[i].X, mid - pts[i].Y), 0, n - 1, 1);
                Curve(i => new Point(pts[i].X, mid + pts[i].Y), n - 1, 0, -1);
            }
            g.Freeze();
            return g;
        }

        /// <summary>The Music visualizer card on the Look page.</summary>
        void VisualizerCard()
        {
            Card("Music visualizer",
                Choice("visstyle", "Beside the song", "On the closed island and the music page", VisStyle, v => { _settings.VisualizerStyle = v; BuildBars(); StartRendering(); }, ("Bars", "bars"), ("Spectrum", "spectrum"), ("Wave", "wave")),
                Toggle("viscover", "Spectrum under the cover", "On the open music page", _settings.VisualizerUnderCover, v => { _settings.VisualizerUnderCover = v; StartRendering(); }),
                Toggle("vispulse", "The cover moves with the beat", null, _settings.CoverPulse, v => { _settings.CoverPulse = v; StartRendering(); }));
        }
    }
}
