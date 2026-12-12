using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DynamicIsland.Services
{
    /// <summary>
    /// How much you have used Claude Code, counted from the session logs it keeps on this PC. Only runs while the widget is in use.
    /// Takes the time and the token counts from each reply; messages are not kept, shown or sent anywhere.
    /// Your plan's limits are not in those logs, so this shows use, not what is left.
    /// </summary>
    public sealed class ClaudeUsage
    {
        static string Folder => Environment.GetEnvironmentVariable("DI_TEST_CLAUDE_LOGS") is { Length: > 0 } t ? t
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");

        const int Days = 7;
        readonly Dictionary<string, long> _read = new(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<DateTime, long> _hours = new();
        readonly HashSet<long> _seen = new();
        bool _busy;
        DateTime _at;

        public bool Loaded { get; private set; }
        public bool Found { get; private set; } = true;
        public long Today { get; private set; }
        public long LastFiveHours { get; private set; }
        /// <summary>Tokens per day, oldest first, today last.</summary>
        public long[] PerDay { get; private set; } = new long[Days];

        /// <summary>Reads what was added since the last time. Returns true when there is something new to show.</summary>
        public async Task<bool> RefreshAsync()
        {
            if (_busy || (DateTime.Now - _at).TotalSeconds < 20) return false;
            _busy = true;
            try
            {
                await Task.Factory.StartNew(() =>
                {
                    // The first pass can be hundreds of megabytes: stay out of the way of everything else.
                    Thread.CurrentThread.Priority = ThreadPriority.Lowest;
                    Scan();
                }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                var now = DateTime.Now;
                _at = now;
                PerDay = Enumerable.Range(0, Days).Select(i => now.Date.AddDays(i - Days + 1)).Select(d => _hours.Where(h => h.Key.Date == d).Sum(h => h.Value)).ToArray();
                Today = PerDay[^1];
                LastFiveHours = _hours.Where(h => h.Key > now.AddHours(-5)).Sum(h => h.Value);
                Loaded = true;
                return true;
            }
            catch (Exception ex) { App.Trace("Usage: " + ex.Message); return false; }
            finally { _busy = false; }
        }

        void Scan()
        {
            var since = DateTime.Now.Date.AddDays(1 - Days);
            var dir = new DirectoryInfo(Folder);
            Found = dir.Exists;
            if (!Found) return;
            foreach (var old in _hours.Keys.Where(h => h < since).ToList()) _hours.Remove(old);
            byte[] buf = new byte[1 << 18];
            foreach (var f in dir.EnumerateFiles("*.jsonl", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                if (f.LastWriteTime < since) continue;
                long from = _read.GetValueOrDefault(f.FullName);
                if (f.Length < from) from = 0; // rewritten
                if (f.Length == from) continue;
                try { _read[f.FullName] = ReadFrom(f.FullName, from, since, ref buf); } catch (IOException) { }
            }
        }

        static readonly byte[] Reply = Encoding.ASCII.GetBytes("\"type\":\"assistant\""), Usage = Encoding.ASCII.GetBytes("\"usage\":{");

        /// <summary>Returns how far it got: the end of the last complete line.</summary>
        long ReadFrom(string path, long from, DateTime since, ref byte[] buf)
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
            s.Position = from;
            int have = 0; long done = from;
            while (true)
            {
                if (have == buf.Length) Array.Resize(ref buf, buf.Length * 2); // one line can be several megabytes
                int n = s.Read(buf, have, buf.Length - have);
                if (n <= 0) return done;
                int scanned = have; have += n;
                int line = 0;
                while (true)
                {
                    int at = Array.IndexOf(buf, (byte)'\n', Math.Max(line, scanned), have - Math.Max(line, scanned));
                    if (at < 0) break;
                    Count(buf.AsMemory(line, at - line), since);
                    line = at + 1; scanned = line;
                }
                if (line > 0) { Buffer.BlockCopy(buf, line, buf, 0, have - line); have -= line; done += line; }
            }
        }

        void Count(ReadOnlyMemory<byte> line, DateTime since)
        {
            if (line.Span.IndexOf(Reply) < 0 || line.Span.IndexOf(Usage) < 0) return;
            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.GetProperty("type").GetString() != "assistant") return;
                var msg = root.GetProperty("message");
                var use = msg.GetProperty("usage");
                var at = root.GetProperty("timestamp").GetDateTimeOffset().LocalDateTime;
                if (at < since) return;
                // One reply is logged once per block, and again in copied sessions: count it once.
                if (msg.TryGetProperty("id", out var id) && id.GetString() is { Length: > 0 } key && !_seen.Add(Hash(key))) return;
                long T(string n) => use.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;
                var hour = at.Date.AddHours(at.Hour);
                // Cache reads are left out: they are the same text read again, and would drown everything else.
                _hours[hour] = _hours.GetValueOrDefault(hour) + T("input_tokens") + T("output_tokens") + T("cache_creation_input_tokens");
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { }
        }

        static long Hash(string s) { unchecked { long h = (long)14695981039346656037; foreach (char c in s) h = (h ^ c) * 1099511628211; return h; } }

        public static string Short(long n) => n >= 1_000_000 ? $"{n / 1e6:0.0}M" : n >= 10_000 ? $"{n / 1e3:0}K" : n >= 1000 ? $"{n / 1e3:0.0}K" : n.ToString();
    }
}
