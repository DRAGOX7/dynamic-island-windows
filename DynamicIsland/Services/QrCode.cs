using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DynamicIsland.Services
{
    /// <summary>Makes the square code a phone's camera reads. Enough of the standard for a web address of up to 106 letters.</summary>
    public static class QrCode
    {
        // Versions 1 to 6 at error correction M: bytes of data, bytes of correction per block, blocks.
        static readonly (int data, int ec, int blocks)[] Sizes = { (16, 10, 1), (28, 16, 1), (44, 26, 1), (64, 18, 2), (86, 24, 2), (108, 16, 4) };

        /// <summary>True is dark. Row first. Without the white edge that has to go around it.</summary>
        public static bool[,] Make(string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            int version = Array.FindIndex(Sizes, s => s.data - 2 >= bytes.Length) + 1;
            if (version == 0) throw new ArgumentException("Too long for this code");
            var all = Codewords(bytes, Sizes[version - 1]);

            int size = 17 + 4 * version;
            var dark = new bool[size, size];
            var taken = new bool[size, size]; // the parts every code has
            void Set(int r, int c, bool on) { if (r >= 0 && c >= 0 && r < size && c < size) { dark[r, c] = on; taken[r, c] = true; } }

            for (int i = 0; i < size; i++) { Set(6, i, i % 2 == 0); Set(i, 6, i % 2 == 0); }
            foreach (var (r, c) in new[] { (3, 3), (3, size - 4), (size - 4, 3) })
                for (int y = -4; y <= 4; y++)
                    for (int x = -4; x <= 4; x++)
                    {
                        int ring = Math.Max(Math.Abs(x), Math.Abs(y));
                        Set(r + y, c + x, ring is not (2 or 4));
                    }
            if (version > 1)
                for (int y = -2; y <= 2; y++)
                    for (int x = -2; x <= 2; x++) Set(size - 7 + y, size - 7 + x, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
            Format(0);

            // The data goes up and down in pairs of columns, from the right.
            int bit = 0;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int step = 0; step < size; step++)
                {
                    int r = ((right + 1) & 2) == 0 ? size - 1 - step : step;
                    for (int c = right; c > right - 2; c--)
                    {
                        if (taken[r, c]) continue;
                        if (bit < all.Length * 8) dark[r, c] = (all[bit / 8] >> (7 - bit % 8) & 1) != 0;
                        bit++;
                    }
                }
            }

            // One of eight patterns is laid over it. The one that looks least like the fixed parts reads best.
            int best = 0, least = int.MaxValue;
            for (int m = 0; m < 8; m++)
            {
                Mask(m); Format(m);
                int p = Penalty(dark, size);
                if (p < least) (least, best) = (p, m);
                Mask(m);
            }
            Mask(best); Format(best);
            return dark;

            void Mask(int m)
            {
                for (int r = 0; r < size; r++)
                    for (int c = 0; c < size; c++)
                        if (!taken[r, c] && m switch
                        {
                            0 => (r + c) % 2 == 0, 1 => r % 2 == 0, 2 => c % 3 == 0, 3 => (r + c) % 3 == 0, 4 => (r / 2 + c / 3) % 2 == 0,
                            5 => r * c % 2 + r * c % 3 == 0, 6 => (r * c % 2 + r * c % 3) % 2 == 0, _ => ((r + c) % 2 + r * c % 3) % 2 == 0,
                        }) dark[r, c] ^= true;
            }

            void Format(int m)
            {
                int rem = m; // correction M is 00 in front of the mask
                for (int i = 0; i < 10; i++) rem = rem << 1 ^ (rem >> 9) * 0x537;
                int bits = (m << 10 | rem) ^ 0x5412;
                bool B(int i) => (bits >> i & 1) != 0;
                for (int i = 0; i < 6; i++) Set(i, 8, B(i));
                Set(7, 8, B(6)); Set(8, 8, B(7)); Set(8, 7, B(8));
                for (int i = 9; i < 15; i++) Set(8, 14 - i, B(i));
                for (int i = 0; i < 8; i++) Set(8, size - 1 - i, B(i));
                for (int i = 8; i < 15; i++) Set(size - 15 + i, 8, B(i));
                Set(size - 8, 8, true);
            }
        }

        static byte[] Codewords(byte[] text, (int data, int ec, int blocks) s)
        {
            var bits = new List<bool>();
            void Add(int value, int n) { for (int i = n - 1; i >= 0; i--) bits.Add((value >> i & 1) != 0); }
            Add(4, 4); Add(text.Length, 8);
            foreach (var b in text) Add(b, 8);
            Add(0, Math.Min(4, s.data * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            for (int pad = 0xEC; bits.Count < s.data * 8; pad ^= 0xEC ^ 0x11) Add(pad, 8);
            var data = Enumerable.Range(0, s.data).Select(i => (byte)Enumerable.Range(0, 8).Aggregate(0, (v, j) => v << 1 | (bits[i * 8 + j] ? 1 : 0))).ToArray();

            // Correction bytes (Reed-Solomon), worked out per block; then the blocks are woven together.
            var divisor = new byte[s.ec];
            divisor[^1] = 1;
            byte root = 1;
            for (int i = 0; i < s.ec; i++, root = Times(root, 2))
                for (int j = 0; j < s.ec; j++) divisor[j] = (byte)(Times(divisor[j], root) ^ (j + 1 < s.ec ? divisor[j + 1] : 0));
            int each = s.data / s.blocks;
            var blocks = Enumerable.Range(0, s.blocks).Select(b => data.Skip(b * each).Take(each).ToArray()).ToList();
            var extra = blocks.Select(b =>
            {
                var rem = new byte[s.ec];
                foreach (var x in b)
                {
                    byte f = (byte)(x ^ rem[0]);
                    Array.Copy(rem, 1, rem, 0, s.ec - 1);
                    rem[^1] = 0;
                    for (int i = 0; i < s.ec; i++) rem[i] ^= Times(divisor[i], f);
                }
                return rem;
            }).ToList();
            return Enumerable.Range(0, each).SelectMany(i => blocks.Select(b => b[i])).Concat(Enumerable.Range(0, s.ec).SelectMany(i => extra.Select(b => b[i]))).ToArray();
        }

        static byte Times(byte x, byte y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--) z = z << 1 ^ (z >> 7) * 0x11D ^ (y >> i & 1) * x;
            return (byte)z;
        }

        static int Penalty(bool[,] d, int n)
        {
            int p = 0, on = 0;
            for (int turn = 0; turn < 2; turn++)
                for (int a = 0; a < n; a++)
                {
                    bool At(int b) => turn == 0 ? d[a, b] : d[b, a];
                    int run = 1;
                    for (int b = 1; b <= n; b++)
                    {
                        if (b < n && At(b) == At(b - 1)) { run++; continue; }
                        if (run >= 5) p += run - 2;
                        run = 1;
                    }
                    // Anything that looks like a corner square.
                    for (int b = 0; b + 11 <= n; b++)
                    {
                        int v = 0;
                        for (int i = 0; i < 11; i++) v = v << 1 | (At(b + i) ? 1 : 0);
                        if (v is 0b10111010000 or 0b00001011101) p += 40;
                    }
                }
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++)
                {
                    if (d[r, c]) on++;
                    if (r + 1 < n && c + 1 < n && d[r, c] == d[r + 1, c] && d[r, c] == d[r, c + 1] && d[r, c] == d[r + 1, c + 1]) p += 3;
                }
            return p + Math.Abs(on * 20 - n * n * 10) / (n * n) * 10;
        }
    }
}
