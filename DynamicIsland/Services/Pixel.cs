using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DynamicIsland.Services
{
    /// <summary>What a piece of the Pixel look shows: how wide and tall the island is (in its own units), the hour, and what moves.</summary>
    public readonly record struct PixelShot(double Width, double Height, double Hour, bool BarsBeside)
    {
        public bool Playing { get; init; }
        public double[] Levels { get; init; }      // the four bars of the visualizer, 0 to 1
        public double Time { get; init; }          // seconds, for the cat's tail and the stars
        public double Wave { get; init; }          // 0 to 1 while lights run out over the city, otherwise below 0
        public bool Blink { get; init; }
    }

    /// <summary>
    /// The Pixel look: a small city under a dithered sky that follows the clock, with a cat on the roof. The windows are the visualizer.
    /// One spot of the drawing is two units of the screen, so a whole frame is only a few ten thousand spots. What stands still (sky and
    /// houses) is kept, and only the lights, the stars and the cat are drawn again. Behind words every colour is darkened.
    /// </summary>
    public sealed class PixelPane
    {
        const int Sky = 0, Glow = 1, Far = 2, House = 3, Roof = 4, Light = 5, Cloud = 6, Cat = 7, CatDark = 8, Colours = 9;

        // ------------------------------------------------------------------ the colours of the day

        static readonly (double hour, uint[] c)[] Day =
        {
            //          sky         horizon     far houses  houses      roof        light       cloud
            (0,    new uint[] { 0x070D22, 0x1C3F6B, 0x0E2344, 0x12294A, 0x050914, 0xFFE9A8, 0x1A3358 }),
            (4.8,  new uint[] { 0x070D22, 0x1C3F6B, 0x0E2344, 0x12294A, 0x050914, 0xFFE9A8, 0x1A3358 }),
            (6.5,  new uint[] { 0x33305F, 0xE08A6C, 0x7C5478, 0x4F3C62, 0x1A1530, 0xFFE2A0, 0xF0B49A }),
            (8.5,  new uint[] { 0x1F5C94, 0x7FB9D6, 0x5A97B8, 0x32698F, 0x12324A, 0xFFF6D8, 0xD8ECF2 }),
            (16,   new uint[] { 0x1F5C94, 0x7FB9D6, 0x5A97B8, 0x32698F, 0x12324A, 0xFFF6D8, 0xD8ECF2 }),
            (18.3, new uint[] { 0x2A1E4E, 0xE2703F, 0x84405A, 0x4E2C52, 0x150E26, 0xFFD27A, 0xF09A6A }),
            (20.2, new uint[] { 0x070D22, 0x1C3F6B, 0x0E2344, 0x12294A, 0x050914, 0xFFE9A8, 0x1A3358 }),
            (24,   new uint[] { 0x070D22, 0x1C3F6B, 0x0E2344, 0x12294A, 0x050914, 0xFFE9A8, 0x1A3358 }),
        };

        static bool Dark(double hour) => hour < 6 || hour > 19;

        static Color Of(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

        static Color[] Palette(double hour)
        {
            int i = 0;
            while (i < Day.Length - 2 && Day[i + 1].hour <= hour) i++;
            double t = Math.Clamp((hour - Day[i].hour) / (Day[i + 1].hour - Day[i].hour), 0, 1);
            var c = new Color[Colours];
            for (int k = 0; k < 7; k++)
            {
                Color a = Of(Day[i].c[k]), b = Of(Day[i + 1].c[k]);
                byte Mix(byte x, byte y) => (byte)Math.Round(x + (y - x) * t);
                c[k] = Color.FromRgb(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
            }
            c[Cat] = Of(0xE0904C);
            c[CatDark] = Of(0x9A5428);
            return c;
        }

        /// <summary>The same colour, but no brighter than this.</summary>
        static Color Under(Color c, double most)
        {
            double l = Services.Glow.Luminance(c);
            if (l <= most) return c;
            double lo = 0, hi = 1;
            Color At(double k) => Color.FromRgb((byte)(c.R * k), (byte)(c.G * k), (byte)(c.B * k));
            for (int i = 0; i < 12; i++) { double m = (lo + hi) / 2; if (Services.Glow.Luminance(At(m)) > most) hi = m; else lo = m; }
            return At(lo);
        }

        /// <summary>How much of the light behind words each colour may take: the near houses stay darker than the far ones, as in the open.</summary>
        static readonly double[] Share = { 0.7, 1, 0.65, 0.42, 1, 1, 0.8, 1, 0.5 };

        /// <summary>Behind words the sun, the moon, the clouds and the houses take on the colour of the sky; only darkened they would look like mud.</summary>
        static Color Veiled(Color[] c, int k, double most)
        {
            var own = c[k];
            if (k is Cloud or Far or House)
            {
                var air = c[k == Cloud ? Glow : Sky];
                own = Color.FromRgb((byte)((own.R + air.R) / 2), (byte)((own.G + air.G) / 2), (byte)((own.B + air.B) / 2));
            }
            return Under(own, most * Share[k]);
        }

        static int Bgra(Color c) => unchecked((int)0xFF000000) | c.R << 16 | c.G << 8 | c.B;

        // ------------------------------------------------------------------ the drawing

        static readonly double[] Bayer = Array.ConvertAll(new[] { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 }, v => (v + 0.5) / 16);
        static double Dither(int x, int y) => Bayer[(y & 3) * 4 + (x & 3)];
        static double Chance(double n) { double s = Math.Sin(n * 127.1 + 3.7) * 43758.5453; return s - Math.Floor(s); }

        static readonly string[] CatArt = { "X...X.....", "XXXXX.....", "XoXoX.....", "XXXXXXXX..", ".XXXXXXXX.", ".XXdXXdXX.", ".XX.XX.XX." };
        static readonly string[] SmallCat = { "X.X...", "XXX...", "XXXXX.", ".X..X." };
        static readonly string[] Puff = { "....XXXX......", "..XXXXXXXX.XX.", "XXXXXXXXXXXXXX" };

        readonly record struct Window(int X, int Y, int Size, int House, double Up, double Luck);

        readonly Suit.Cut _cut;
        readonly int _w, _h;
        readonly double _cell;
        readonly int[] _still, _front;
        readonly byte[] _quiet;                      // 0 in the open, 1 behind words, 2 behind large buttons
        readonly List<Window> _windows = new();
        readonly List<(int x, int y, double luck)> _stars = new();
        readonly int[] _bright = new int[Colours], _dim = new int[Colours], _soft = new int[Colours];
        (double, double, double, bool)? _kept;
        int _left, _wide, _ground, _catX, _catY;
        bool _large;

        public WriteableBitmap Picture { get; }

        /// <summary>One spot of the drawing in the page's units: about two, and always a whole number of pixels on the screen.</summary>
        public static double Cell(double scale) => Math.Max(1, Math.Round(2 * scale)) / scale;

        public PixelPane(Suit.Cut cut, double scale) : this(cut, scale, cut switch
        {
            Suit.Cut.Home => new Size(676, 228),       // wide enough for the curves beside the notch
            Suit.Cut.Page => new Size(916, 420),
            Suit.Cut.Message => new Size(420, 80),
            _ => new Size(676, 88),
        }) { }

        public PixelPane(Suit.Cut cut, double scale, Size size)
        {
            _cut = cut;
            _cell = Cell(scale);
            _w = (int)Math.Ceiling(size.Width / _cell);
            _w += _w & 1;
            _h = (int)Math.Ceiling(size.Height / _cell);
            _still = new int[_w * _h];
            _front = new int[_w * _h];
            _quiet = new byte[_w * _h];
            Picture = new WriteableBitmap(_w, _h, 96 / _cell, 96 / _cell, PixelFormats.Bgr32, null);
        }

        public void Draw(PixelShot s)
        {
            var key = (s.Width, s.Height, s.Hour, s.BarsBeside);
            if (_kept != key) { _kept = key; Build(s); }
            Array.Copy(_still, _front, _still.Length);

            foreach (var (x, y, luck) in _stars)
                if (Chance(luck * 97 + Math.Floor(s.Time * 1.5 + luck * 9)) > 0.12) Spot(_front, x, y, luck > 0.8 ? Light : Cloud);
            bool dark = Dark(s.Hour) || s.Hour is > 17 or < 7;
            double half = _wide / 2.0;
            foreach (var w in _windows)
            {
                bool on;
                double out_ = Math.Abs(w.X - _left - half) / half;
                if (s.Wave >= 0 && out_ < s.Wave * 1.5 && out_ > s.Wave * 1.5 - 0.5) on = w.Luck > 0.1;
                else if (s.Playing && s.Levels is { Length: >= 4 } lv)
                {
                    // Each house follows one of the bars, and no two quite alike.
                    double level = Math.Clamp(lv[w.House % 4] * (0.75 + 0.5 * Chance(w.House + 71)), 0.12, 1);
                    on = w.Up <= level && w.Luck > 0.18;
                }
                else on = w.Luck > (dark ? 0.62 : 0.93);
                if (on) Box(_front, w.X, w.Y, w.Size, w.Size, Light);
            }
            if (_catX > 0) DrawCat(s);
            Picture.WritePixels(new Int32Rect(0, 0, _w, _h), _front, _w * 4, 0);
        }

        void Spot(int[] to, int x, int y, int colour)
        {
            if (x < 0 || y < 0 || x >= _w || y >= _h) return;
            int at = y * _w + x;
            to[at] = _quiet[at] switch { 0 => _bright[colour], 1 => _dim[colour], _ => _soft[colour] };
        }

        /// <summary>A spot of the cat, which is never dimmed: it sits where there are no words.</summary>
        void Own(int x, int y, int colour) { if (x >= 0 && y >= 0 && x < _w && y < _h) _front[y * _w + x] = _bright[colour]; }

        void Box(int[] to, int x, int y, int w, int h, int colour)
        {
            for (int j = 0; j < h; j++) for (int i = 0; i < w; i++) Spot(to, x + i, y + j, colour);
        }

        /// <summary>What stands still: which spots lie behind words, then the sky, the sun or moon, clouds, houses and the roof in front.</summary>
        void Build(PixelShot s)
        {
            var colours = Palette(s.Hour);
            double most = _cut switch { Suit.Cut.Home => Suit.MostWords, Suit.Cut.Small => Suit.MostButtons, _ => Suit.MostPage };
            for (int i = 0; i < Colours; i++) { _bright[i] = Bgra(colours[i]); _dim[i] = Bgra(Veiled(colours, i, most)); _soft[i] = Bgra(Veiled(colours, i, Suit.MostButtons)); }
            _wide = Math.Min(_w, (int)Math.Round(s.Width / _cell));
            _left = (_w - _wide) / 2;
            _ground = Math.Clamp((int)Math.Round(s.Height / _cell), 4, _h);
            _large = _ground > 44;
            Quieten(s);

            // The sky: two colours, with more and more of the lower one towards the horizon.
            int horizon = _ground - (_large ? 14 : 2);
            for (int y = 0; y < _h; y++)
            {
                double more = Math.Pow(Math.Min(1, y / (double)horizon), 1.6) * 0.95;
                for (int x = 0; x < _w; x++) Spot(_still, x, y, Dither(x, y) < more ? Glow : Sky);
            }

            _stars.Clear();
            if (Dark(s.Hour))
                for (int i = 0; i < (_large ? _wide / 5 : _wide / 12); i++)
                    _stars.Add((_left + (int)(Chance(i) * _wide), (int)(Chance(i + 500) * horizon * 0.7), Chance(i + 900)));

            SunOrMoon(s.Hour, horizon);
            if (!Dark(s.Hour) && _ground > 24)
                for (int i = 0; i < 3; i++)
                {
                    // They drift: across the sky in about four hours.
                    double u = (s.Hour / 4 + i * 0.37) % 1;
                    Art(_still, Puff, _left + (int)(u * (_wide + 28)) - 14, (int)(horizon * (0.12 + 0.13 * Chance(i + 40))), Cloud);
                }

            if (_large) Row(Far, 0.30, 0.34, 300, horizon, false);
            _windows.Clear();
            Row(House, _large ? 0.17 : 0.22, _large ? 0.30 : 0.50, 0, horizon, true);

            // The roof in front, with a water tank and an aerial.
            Box(_still, 0, horizon, _w, _h - horizon, Roof);
            _catX = 0;
            if (_large)
            {
                int tank = _left + (int)(_wide * 0.245);
                Box(_still, tank, horizon - 9, 11, 7, Roof); Box(_still, tank + 2, horizon - 11, 7, 2, Roof);
                Box(_still, tank + 1, horizon - 2, 1, 2, Roof); Box(_still, tank + 9, horizon - 2, 1, 2, Roof);
                int aerial = _left + (int)(_wide * 0.955);
                Box(_still, aerial, horizon - 13, 1, 13, Roof); Box(_still, aerial - 4, horizon - 13, 9, 1, Roof); Box(_still, aerial - 2, horizon - 10, 5, 1, Roof);
                if (_cut == Suit.Cut.Home) (_catX, _catY) = (_w / 2 + (int)(102 / _cell), horizon - CatArt.Length);
            }
            else if (_cut == Suit.Cut.Small) (_catX, _catY) = (_left + (int)(_wide * 0.64), horizon - SmallCat.Length);
        }

        /// <summary>Where words and buttons are, everything is darker. Around them bright and dark spots mix, as the sky does.</summary>
        void Quieten(PixelShot s)
        {
            bool all = _cut is not (Suit.Cut.Home or Suit.Cut.Small);
            Array.Fill(_quiet, (byte)(all ? 1 : 0));
            if (all) return;
            var rects = new List<(Rect at, byte kind)>();
            double middle = _w * _cell / 2;
            if (_cut == Suit.Cut.Home)
                foreach (var (r, kind) in new[] { (new Rect(16, 8, 608, 30), 1), (new Rect(138, 46, 322, 125), 1), (new Rect(464, 44, 162, 176), 1), (new Rect(222, 172, 176, 38), 2) })
                    rects.Add((new Rect(r.X + middle - 320, r.Y, r.Width, r.Height), (byte)kind));
            else if (s.BarsBeside) rects.Add((new Rect(middle + s.Width / 2 - 44, 0, 44, s.Height), 1));
            const double fade = 5;
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    double near = 99, px = (x + 0.5) * _cell, py = (y + 0.5) * _cell;
                    byte kind = 0;
                    foreach (var (r, its) in rects)
                    {
                        double dx = Math.Max(0, Math.Max(r.Left - px, px - r.Right)), dy = Math.Max(0, Math.Max(r.Top - py, py - r.Bottom));
                        double far = Math.Sqrt(dx * dx + dy * dy) / _cell;
                        if (far < near) (near, kind) = (far, its);
                    }
                    _quiet[y * _w + x] = near == 0 || near / fade < Dither(x, y) ? kind : (byte)0;
                }
        }

        void SunOrMoon(double hour, int horizon)
        {
            bool sun = hour is >= 6 and < 18.8;
            double u = sun ? (hour - 6) / 12.8 : (hour + 24 - 18.8) % 24 / 11.2;
            int r = _cut == Suit.Cut.Home ? 6 : _large ? 9 : _ground > 24 ? 5 : 3;
            int cx = _left + (int)(_wide * (0.36 + u * 0.22)), cy = (int)(horizon * (0.80 - 0.56 * Math.Sin(Math.PI * u)));
            // With the music page open the free sky is above the cover.
            if (_cut == Suit.Cut.Home) (cx, cy) = (_w / 2 + (int)((-288 + u * 76) / _cell), (int)((62 - 6 * Math.Sin(Math.PI * u)) / _cell));
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                    if (cy + y >= 0 && cy + y < _h && x * x + y * y <= r * r + 1)
                        Spot(_still, cx + x, cy + y, _quiet[(cy + y) * _w + cx + x] == 1 ? Cloud : !sun && r > 4 && ((x + 3) * (x + 3) + (y + 2) * (y + 2) < 7 || (x - 3) * (x - 3) + (y - 3) * (y - 3) < 5) ? Cloud : Light);
        }

        /// <summary>A row of houses from one side to the other, from low to low + more of the island's height.</summary>
        void Row(int colour, double low, double more, int seed, int horizon, bool windows)
        {
            // Counted from the middle, so that the houses stay where they are when the island grows.
            int step = _large ? 4 : 2, high = _large ? 5 : 2, size = _large ? 2 : 1;
            for (int side = -1; side <= 1; side += 2)
                for (int x = 0, i = seed + (side < 0 ? 100 : 0); x < _w / 2 + 40; i++)
                {
                    int w = (int)((14 + Chance(i + 20) * 16) * (_large ? 1 : 0.5)), h = (int)(_ground * (low + Chance(i + 40) * more));
                    int left = _w / 2 + (side < 0 ? -x - w : x), top = horizon - h;
                    Box(_still, left, top, w - 1, h, colour);
                    if (windows)
                        for (int row = 0; row * high < h - size - 1; row++)
                            for (int k = 0; k * step < w - step; k++)
                                _windows.Add(new Window(left + (_large ? 2 : 1) + k * step, horizon - size - 1 - row * high, size, i, (row + 1) * high / (double)Math.Max(1, h), Chance(i * 31 + row * 7.3 + k * 1.7)));
                    x += w;
                }
        }

        void Art(int[] to, string[] art, int x, int y, int colour)
        {
            for (int j = 0; j < art.Length; j++)
                for (int i = 0; i < art[j].Length; i++)
                    if (art[j][i] != '.') Spot(to, x + i, y + j, colour);
        }

        void DrawCat(PixelShot s)
        {
            var art = _large ? CatArt : SmallCat;
            for (int j = 0; j < art.Length; j++)
                for (int i = 0; i < art[j].Length; i++)
                {
                    char c = art[j][i];
                    if (c == '.') continue;
                    Own(_catX + i, _catY + j, c == 'd' ? CatDark : c == 'o' ? s.Blink ? CatDark : Roof : Cat);
                }
            // The tail stands up behind it and sways with the music.
            int length = _large ? 6 : 2;
            for (int k = 0; k < length; k++)
            {
                double sway = s.Playing ? Math.Sin(s.Time * 4 + k * 0.5) * k * 0.45 : k * 0.3;
                Own(_catX + (_large ? 9 : 5) + (int)Math.Round(sway), _catY + (_large ? 4 : 2) - k, k == length - 1 ? CatDark : Cat);
            }
        }
    }
}
