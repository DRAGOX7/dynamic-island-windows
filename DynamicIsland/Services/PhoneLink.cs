using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Passes files between this PC and one phone, straight over the Wi-Fi they share. It only listens while you have it open.
    ///
    /// The address in the code has two parts. The first, a long random path, goes over the network. The second, after the #,
    /// is the key: a browser never sends that part, so only who scanned the code has it. Names, file contents and answers are
    /// all encrypted with it (ChaCha20-Poly1305), because a plain http page on a home network can't have a certificate.
    /// The first device that proves it has the key is the only one that is served.
    /// </summary>
    public sealed class PhoneLink : IDisposable
    {
        public const int Piece = 256 * 1024;
        const int Tag = 16, MaxMessage = 64 * 1024, MaxConnections = 16;
        static readonly TimeSpan WaitForPhone = TimeSpan.FromMinutes(5), QuietFor = TimeSpan.FromMinutes(10), Longest = TimeSpan.FromHours(2);

        readonly Dispatcher _ui;
        readonly Func<List<string>> _files;
        readonly TcpListener _listener;
        readonly CancellationTokenSource _stop = new();
        readonly string _path;
        readonly byte[] _messageKey, _downKey, _upKey;
        readonly object _lock = new();
        readonly Dictionary<string, int> _ids = new(StringComparer.OrdinalIgnoreCase); // a file keeps its number while the link is open
        readonly Dictionary<uint, string> _toSend = new();
        readonly Dictionary<uint, Incoming> _coming = new();
        readonly Dictionary<uint, int> _complete = new(); // and the number of its last piece
        readonly DateTime _opened = DateTime.UtcNow;
        long _lastSeen = DateTime.UtcNow.Ticks;
        uint _stream;
        int _connections;
        string _device;

        sealed class Incoming { public string Name, Temp; public long Size, Got; public int Next; public FileStream File; public readonly SemaphoreSlim Turn = new(1, 1); }

        /// <summary>What the code says.</summary>
        public string Address { get; }
        /// <summary>What kind of phone is connected, or null.</summary>
        public string Phone { get; private set; }
        /// <summary>The file on its way, how far it is (0 to 1), and whether it comes from the phone.</summary>
        public (string Name, double Part, bool Coming)? Now { get; private set; }
        public int Sent { get; private set; }
        public int Received { get; private set; }

        /// <summary>All raised on the UI thread.</summary>
        public event Action Changed;
        public event Action<string> Arrived;

        public static bool Supported => ChaCha20Poly1305.IsSupported;

        /// <param name="files">The files on offer, asked on the UI thread each time.</param>
        public PhoneLink(Dispatcher ui, IPAddress address, Func<List<string>> files)
        {
            _ui = ui;
            _files = files;
            _path = "/" + Letters(RandomNumberGenerator.GetBytes(9));
            var secret = RandomNumberGenerator.GetBytes(16);
            // Three keys out of one secret, so that no two kinds of traffic share one.
            var keys = new byte[96];
            using (var c = new ChaCha20Poly1305(secret.Concat(secret).ToArray())) c.Encrypt(new byte[12], new byte[96], keys, new byte[Tag]);
            (_messageKey, _downKey, _upKey) = (keys[..32], keys[32..64], keys[64..]);
            _listener = new TcpListener(address, 0);
            _listener.Start();
            Address = $"http://{address}:{((IPEndPoint)_listener.LocalEndpoint).Port}{_path}#{Letters(secret)}";
            _ = Accept();
        }

        static string Letters(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        /// <summary>True once nobody is using it any more.</summary>
        public bool Expired
        {
            get
            {
                var now = DateTime.UtcNow;
                return now - _opened > Longest || now - new DateTime(Interlocked.Read(ref _lastSeen), DateTimeKind.Utc) > (Phone == null ? WaitForPhone : QuietFor);
            }
        }

        // ------------------------------------------------------------------ this PC's address

        /// <summary>The address phones on the same Wi-Fi can reach, or null. Skips what only exists inside this PC, such as WSL and VPNs.</summary>
        public static IPAddress LocalAddress()
        {
            if (Environment.GetEnvironmentVariable("DI_TEST_PHONE") is { Length: > 0 } t) return IPAddress.Parse(t);
            try
            {
                return NetworkInterface.GetAllNetworkInterfaces()
                    .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet)
                    .Where(n => !new[] { "virtual", "hyper-v", "vpn", "tap-", "wintun", "wireguard" }.Any(w => (n.Description + n.Name).Contains(w, StringComparison.OrdinalIgnoreCase)))
                    .Select(n => (n, p: n.GetIPProperties()))
                    .Where(x => x.p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
                    .OrderBy(x => x.n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? 0 : 1)
                    .SelectMany(x => x.p.UnicastAddresses).Select(a => a.Address)
                    .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.ToString().StartsWith("169.254."));
            }
            catch (NetworkInformationException) { return null; }
        }

        // ------------------------------------------------------------------ the little web server

        async Task Accept()
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_stop.Token); } catch { return; }
                if (Interlocked.Increment(ref _connections) > MaxConnections) { Interlocked.Decrement(ref _connections); client.Dispose(); continue; }
                _ = Task.Run(async () =>
                {
                    try { using (client) await Serve(client); }
                    catch (Exception ex) { if (!_stop.IsCancellationRequested) App.Trace("Phone: " + ex.Message); }
                    finally { Interlocked.Decrement(ref _connections); }
                });
            }
        }

        async Task Serve(TcpClient client)
        {
            client.NoDelay = true;
            using var stop = _stop.Token.Register(client.Dispose);
            var s = client.GetStream();
            var buf = new byte[16 * 1024];
            int have = 0;
            while (true)
            {
                int end;
                using (var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
                    while ((end = buf.AsSpan(0, have).IndexOf("\r\n\r\n"u8)) < 0)
                    {
                        if (have == buf.Length) return;
                        int n = await s.ReadAsync(buf.AsMemory(have), patience.Token);
                        if (n == 0) return;
                        have += n;
                    }
                var lines = Encoding.ASCII.GetString(buf, 0, end).Split("\r\n");
                var first = lines[0].Split(' ');
                if (first.Length < 2) return;
                int length = 0;
                foreach (var l in lines.Skip(1))
                    if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(l[15..], NumberStyles.AllowLeadingWhite, CultureInfo.InvariantCulture, out length);
                string path = first[1].Split('?')[0];

                // Anything that doesn't know the path gets nothing, and isn't told why.
                if (path.Length < _path.Length || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(path[.._path.Length]), Encoding.ASCII.GetBytes(_path))
                    || length < 0 || length > Math.Max(MaxMessage, Piece + Tag)) { await Reply(s, 404, null); return; }

                var body = new byte[length];
                int rest = have - end - 4, taken = Math.Min(rest, length);
                buf.AsSpan(end + 4, taken).CopyTo(body);
                using (var patience = new CancellationTokenSource(TimeSpan.FromSeconds(60))) await s.ReadExactlyAsync(body.AsMemory(taken), patience.Token);
                buf.AsSpan(end + 4 + taken, rest - taken).CopyTo(buf);
                have = rest - taken;

                var part = path[_path.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries);
                switch (first[0], part.Length, part.Length > 0 ? part[0] : "")
                {
                    case ("GET", 0, _): await SendPage(s); break;
                    case ("POST", 1, "m"): await Message(s, body); break;
                    case ("GET", 2, "d") when uint.TryParse(part[1], out uint id): await SendFile(s, id); break;
                    case ("POST", 3, "u") when uint.TryParse(part[1], out uint id) && int.TryParse(part[2], out int n): await Receive(s, id, n, body); break;
                    default: await Reply(s, 404, null); return;
                }
            }
        }

        static async Task Reply(NetworkStream s, int code, byte[] body, string type = "application/octet-stream", string more = "")
        {
            body ??= Array.Empty<byte>();
            string head = $"HTTP/1.1 {code} {(code == 200 ? "OK" : "No")}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\n{more}\r\n";
            await s.WriteAsync(Encoding.ASCII.GetBytes(head).Concat(body).ToArray());
        }

        static string _page;

        static async Task SendPage(NetworkStream s)
        {
            if (_page == null)
            {
                using var r = new StreamReader(typeof(PhoneLink).Assembly.GetManifestResourceStream("DynamicIsland.phone.html"));
                _page = await r.ReadToEndAsync();
            }
            string nonce = Letters(RandomNumberGenerator.GetBytes(12));
            await Reply(s, 200, Encoding.UTF8.GetBytes(_page.Replace("%NONCE%", nonce)), "text/html; charset=utf-8",
                $"Content-Security-Policy: default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self'; img-src data: blob:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n");
        }

        // ------------------------------------------------------------------ messages: everything that isn't a file

        async Task Message(NetworkStream s, byte[] body)
        {
            if (body.Length < 12 + Tag) { await Reply(s, 400, null); return; }
            var plain = new byte[body.Length - 12 - Tag];
            try { using var c = new ChaCha20Poly1305(_messageKey); c.Decrypt(body.AsSpan(0, 12), body.AsSpan(12, plain.Length), body.AsSpan(12 + plain.Length), plain, new byte[] { 1 }); }
            catch (CryptographicException) { await Reply(s, 400, null); return; } // without the key, or changed on the way

            object answer;
            using (var doc = JsonDocument.Parse(plain)) answer = await Answer(doc.RootElement);
            var text = JsonSerializer.SerializeToUtf8Bytes(answer);
            var reply = new byte[12 + text.Length + Tag];
            RandomNumberGenerator.Fill(reply.AsSpan(0, 12));
            using (var c = new ChaCha20Poly1305(_messageKey)) c.Encrypt(reply.AsSpan(0, 12), text, reply.AsSpan(12, text.Length), reply.AsSpan(12 + text.Length), new byte[] { 2 });
            await Reply(s, 200, reply);
        }

        async Task<object> Answer(JsonElement e)
        {
            string Str(string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
            long Num(string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long x) ? x : -1;
            string op = Str("op");
            if (op == "hi")
            {
                lock (_lock)
                {
                    if (_device != null) return new { error = "used" };
                    _device = Letters(RandomNumberGenerator.GetBytes(16));
                }
                Seen();
                string name = Str("name") switch { "iPhone" => "iPhone", "iPad" => "iPad", "Android" => "Android phone", _ => "Phone" };
                Tell(() => { Phone = name; });
                return new { d = _device };
            }
            if (_device == null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Str("d")), Encoding.UTF8.GetBytes(_device))) return new { error = "used" };
            Seen();
            switch (op)
            {
                case "list":
                    var paths = await _ui.InvokeAsync(_files);
                    return new
                    {
                        files = paths.Select(p => { try { var f = new FileInfo(p); return f.Exists ? new { i = IdOf(p), name = f.Name, size = f.Length } : null; } catch { return null; } }).Where(f => f != null).ToList(),
                    };
                case "get":
                {
                    long i = Num("i");
                    string path;
                    lock (_lock) path = _ids.FirstOrDefault(x => x.Value == i).Key;
                    // It may have left the shelf since the phone saw it.
                    if (path == null || !(await _ui.InvokeAsync(_files)).Contains(path, StringComparer.OrdinalIgnoreCase) || !File.Exists(path)) return new { error = "gone" };
                    uint id;
                    lock (_lock) { id = ++_stream; _toSend[id] = path; }
                    return new { id };
                }
                case "up":
                {
                    long size = Num("size");
                    string folder = DownloadWatcher.Folder;
                    if (size < 0 || folder == null || !Directory.Exists(folder)) return new { error = "folder" };
                    try { if (new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace < size + 200L * 1024 * 1024) return new { error = "full" }; } catch { }
                    var f = new Incoming { Name = SafeName(Str("name")), Size = size };
                    uint id;
                    lock (_lock)
                    {
                        if (_coming.Count >= 4) return new { error = "busy" };
                        id = ++_stream;
                        f.Temp = Path.Combine(folder, $"{f.Name}.{id}.fromphone");
                        f.File = new FileStream(f.Temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16, useAsync: true);
                        _coming[id] = f;
                    }
                    return new { id };
                }
                case "cancel":
                    Incoming gone;
                    lock (_lock) _coming.Remove((uint)Math.Max(0, Num("id")), out gone);
                    if (gone != null) { Drop(gone); Tell(() => Now = null); }
                    return new { ok = true };
                default: return new { error = "unknown" };
            }
        }

        int IdOf(string path) { lock (_lock) { if (!_ids.TryGetValue(path, out int i)) _ids[path] = i = _ids.Count + 1; return i; } }

        // ------------------------------------------------------------------ files

        /// <summary>Which file, which piece of it. Never the same twice under one key.</summary>
        static byte[] Nonce(uint stream, int piece)
        {
            var n = new byte[12];
            BitConverter.TryWriteBytes(n, stream);
            BitConverter.TryWriteBytes(n.AsSpan(4), piece);
            return n;
        }

        async Task SendFile(NetworkStream s, uint id)
        {
            string path;
            lock (_lock) if (!_toSend.Remove(id, out path)) path = null; // each is good for one go
            FileStream f = null;
            try { if (path != null) f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16, useAsync: true); } catch { }
            if (f == null) { await Reply(s, 404, null); return; }
            string name = Path.GetFileName(path);
            try
            {
                using (f)
                {
                    long size = f.Length, sent = 0;
                    long pieces = Math.Max(1, (size + Piece - 1) / Piece);
                    await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: {size + pieces * Tag}\r\nCache-Control: no-store\r\n\r\n"));
                    using var c = new ChaCha20Poly1305(_downKey);
                    byte[] plain = new byte[Piece], sealedPiece = new byte[Piece + Tag];
                    for (int n = 0; n < pieces; n++)
                    {
                        int want = (int)Math.Min(Piece, size - sent);
                        await f.ReadExactlyAsync(plain.AsMemory(0, want), _stop.Token);
                        c.Encrypt(Nonce(id, n), plain.AsSpan(0, want), sealedPiece.AsSpan(0, want), sealedPiece.AsSpan(want, Tag), new[] { (byte)(n == pieces - 1 ? 1 : 0) });
                        await s.WriteAsync(sealedPiece.AsMemory(0, want + Tag), _stop.Token);
                        sent += want;
                        Seen();
                        Progress(name, size == 0 ? 1 : (double)sent / size, false);
                    }
                }
                Tell(() => { Now = null; Sent++; });
            }
            catch { Tell(() => Now = null); throw; }
        }

        async Task Receive(NetworkStream s, uint id, int n, byte[] body)
        {
            Incoming f;
            bool had;
            lock (_lock) { _coming.TryGetValue(id, out f); had = _complete.TryGetValue(id, out int end) && end == n; }
            if (had) { await Reply(s, 200, null); return; } // it arrived, only our answer got lost
            if (f == null || body.Length < Tag) { await Reply(s, 404, null); return; }
            await f.Turn.WaitAsync(_stop.Token);
            try
            {
                if (n == f.Next - 1) { await Reply(s, 200, null); return; }
                int size = body.Length - Tag;
                bool last = f.Got + size == f.Size;
                var plain = new byte[size];
                bool fine = n == f.Next && f.Got + size <= f.Size && (last || size == Piece);
                if (fine)
                    try { using var c = new ChaCha20Poly1305(_upKey); c.Decrypt(Nonce(id, n), body.AsSpan(0, size), body.AsSpan(size), plain, new[] { (byte)(last ? 1 : 0) }); }
                    catch (CryptographicException) { fine = false; }
                if (!fine) { await Reply(s, 400, null); return; }
                await f.File.WriteAsync(plain, _stop.Token);
                f.Got += size;
                f.Next++;
                Seen();
                Progress(f.Name, f.Size == 0 ? 1 : (double)f.Got / f.Size, true);
                if (last)
                {
                    f.File.Dispose();
                    string made = Free(Path.Combine(Path.GetDirectoryName(f.Temp), f.Name));
                    File.Move(f.Temp, made);
                    lock (_lock) { _coming.Remove(id); _complete[id] = n; }
                    // It came from outside: let Windows treat it like any other download.
                    try { File.WriteAllText(made + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n"); } catch { }
                    Tell(() => { Now = null; Received++; Arrived?.Invoke(made); });
                }
                await Reply(s, 200, null);
            }
            catch (IOException ex) when (f.Got < f.Size)
            {
                App.Trace("Phone: " + ex.Message);
                lock (_lock) _coming.Remove(id);
                Drop(f);
                Tell(() => Now = null);
                await Reply(s, 500, null);
            }
            finally { f.Turn.Release(); }
        }

        static void Drop(Incoming f) { try { f.File.Dispose(); File.Delete(f.Temp); } catch { } }

        static readonly string[] Reserved = { "CON", "PRN", "AUX", "NUL" };

        /// <summary>Only a name, never a place, and nothing in it that hides what it is.</summary>
        internal static string SafeName(string name)
        {
            name = (name ?? "").Split('/', '\\').Last();
            var bad = Path.GetInvalidFileNameChars();
            name = new string(name.Where(c => !bad.Contains(c) && char.GetUnicodeCategory(c) is not (UnicodeCategory.Control or UnicodeCategory.Format)).ToArray()).Trim(' ', '.');
            string ext = Path.GetExtension(name), stem = Path.GetFileNameWithoutExtension(name);
            if (ext.Length > 20) { stem = name; ext = ""; }
            if (stem.Length > 120) stem = stem[..120];
            stem = stem.TrimEnd(' ', '.');
            string root = stem.Split('.')[0].ToUpperInvariant();
            if (stem.Length == 0 || Reserved.Contains(root) || (root.Length == 4 && (root.StartsWith("COM") || root.StartsWith("LPT")))) stem = "file " + stem;
            return stem.Trim() + ext;
        }

        static string Free(string path)
        {
            string dir = Path.GetDirectoryName(path), stem = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path), p = path;
            for (int i = 2; File.Exists(p) || Directory.Exists(p); i++) p = Path.Combine(dir, $"{stem} ({i}){ext}");
            return p;
        }

        // ------------------------------------------------------------------ telling the island

        void Seen() => Interlocked.Exchange(ref _lastSeen, DateTime.UtcNow.Ticks);

        long _told;
        void Progress(string name, double part, bool coming)
        {
            long now = Environment.TickCount64;
            if (now - Interlocked.Read(ref _told) < 150) return;
            Interlocked.Exchange(ref _told, now);
            Tell(() => Now = (name, part, coming));
        }

        void Tell(Action change) => _ui.BeginInvoke(() => { if (_stop.IsCancellationRequested) return; change(); Changed?.Invoke(); });

        public void Dispose()
        {
            if (_stop.IsCancellationRequested) return;
            _stop.Cancel();
            try { _listener.Stop(); } catch { }
            List<Incoming> left;
            lock (_lock) { left = _coming.Values.ToList(); _coming.Clear(); }
            foreach (var f in left) Drop(f);
        }
    }
}
