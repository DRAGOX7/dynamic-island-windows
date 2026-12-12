using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DynamicIsland.Services
{
    public enum FindKind { App, Setting, Action, Copied, File, Folder, Sum, Link, Web }

    /// <summary>One line in quick search. Target is what opening it needs: an app's name for Windows, a path, a link or an action.</summary>
    public sealed record Found(FindKind Kind, string Name, string Detail, string Target, double Score, object Item = null);

    /// <summary>How well a name fits what you typed.</summary>
    public static class Fit
    {
        /// <summary>Without accents and Arabic letter variants, so "cafe" finds "Café" and "احمد" finds "أحمد".</summary>
        public static string Fold(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            bool plain = true;
            foreach (char c in s) if (c > 127) { plain = false; break; }
            if (plain) return s;
            try { s = s.Normalize(NormalizationForm.FormD); } catch (ArgumentException) { return s; } // half a character in a file name
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format) continue;
                switch (c)
                {
                    case 'ـ': break; // the stretching line
                    case 'ة': b.Append('ه'); break;
                    case 'ى': b.Append('ي'); break;
                    case >= '٠' and <= '٩': b.Append((char)('0' + (c - '٠'))); break;
                    default: b.Append(c); break;
                }
            }
            return b.ToString();
        }

        static bool WordStart(string s, int i) =>
            i == 0 || !char.IsLetterOrDigit(s[i - 1])
            || (char.IsLower(s[i - 1]) && char.IsUpper(s[i]))
            || (char.IsDigit(s[i]) != char.IsDigit(s[i - 1]));

        /// <summary>0: not there. 1: somewhere inside a word. 2: at the start of a word. 3: a whole word.</summary>
        static int Where(string s, string part)
        {
            int best = 0;
            for (int i = s.IndexOf(part, StringComparison.OrdinalIgnoreCase); i >= 0; i = s.IndexOf(part, i + 1, StringComparison.OrdinalIgnoreCase))
            {
                int end = i + part.Length;
                best = Math.Max(best, !WordStart(s, i) ? 1 : end >= s.Length || !char.IsLetterOrDigit(s[end]) ? 3 : 2);
                if (best == 3) break;
                if (i + 1 >= s.Length) break;
            }
            return best;
        }

        /// <summary>0 for no match, up to 100 for exactly that. The query must be folded already.</summary>
        public static double Score(string name, string query)
        {
            if (query.Length == 0 || string.IsNullOrEmpty(name)) return 0;
            name = Fold(name);
            double shorter = Math.Max(0, 5 - name.Length / 12.0); // of two equal matches the shorter name is the likelier one
            if (name.Equals(query, StringComparison.OrdinalIgnoreCase)) return 100;
            int at = Where(name, query);
            // "exam" is likelier to mean "Past exam" than "example".
            if (name.StartsWith(query, StringComparison.OrdinalIgnoreCase)) return (at == 3 ? 91 : 82) + shorter;
            if (at >= 2) return (at == 3 ? 87 : 77) + shorter;

            var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (words.Length > 1)
            {
                int worst = words.Min(w => Where(name, w));
                return worst >= 2 ? 70 + shorter : worst == 1 ? 40 + shorter : 0;
            }
            if (query.Length >= 2 && Initials(name).StartsWith(query, StringComparison.OrdinalIgnoreCase)) return 62 + shorter;
            return at == 1 && query.Length >= 2 ? 44 + shorter : 0; // one letter inside a word says nothing
        }

        static string Initials(string s)
        {
            var b = new StringBuilder();
            for (int i = 0; i < s.Length; i++) if (char.IsLetterOrDigit(s[i]) && WordStart(s, i)) b.Append(s[i]);
            return b.Length < 2 ? "" : b.ToString();
        }
    }

    /// <summary>Works out a sum you type: + - * / ^ ( ) and per cent, also written × ÷ and "15% of 80".</summary>
    public static class Sums
    {
        public static bool TryWork(string text, out double result)
        {
            result = 0;
            string s = Fit.Fold(text).Replace(" of ", "*", StringComparison.OrdinalIgnoreCase).Replace('×', '*').Replace('÷', '/').Replace('−', '-').Replace(" ", "").TrimEnd('=');
            if (s.Length < 3 || s.Length > 200 || !s.Any(char.IsDigit) || !s.Skip(1).Any(c => "+-*/^%".Contains(c))) return false;
            if (Regex.IsMatch(s, @"^(\d{4}([-/])\d{1,2}\2\d{1,2}|\d{1,2}([-/])\d{1,2}\3\d{4})$")) return false; // a date
            if (Regex.IsMatch(s, @",\d{1,2}(?!\d)|,\d{4}")) return false;          // a comma that doesn't split thousands: not sure what is meant
            s = s.Replace(",", "");
            int i = 0, depth = 0;
            double v = Sum(s, ref i, ref depth);
            if (i != s.Length || double.IsNaN(v) || double.IsInfinity(v)) return false;
            result = v;
            return true;
        }

        static double Sum(string s, ref int i, ref int depth)
        {
            double v = Product(s, ref i, ref depth);
            while (i < s.Length && (s[i] == '+' || s[i] == '-'))
            {
                char op = s[i++];
                double r = Product(s, ref i, ref depth);
                v = op == '+' ? v + r : v - r;
            }
            return v;
        }

        static double Product(string s, ref int i, ref int depth)
        {
            double v = Signed(s, ref i, ref depth);
            while (i < s.Length && (s[i] == '*' || s[i] == '/'))
            {
                char op = s[i++];
                double r = Signed(s, ref i, ref depth);
                v = op == '*' ? v * r : v / r;
            }
            return v;
        }

        static double Signed(string s, ref int i, ref int depth)
        {
            if (++depth > 100) return double.NaN;
            try
            {
                if (i < s.Length && s[i] == '-') { i++; return -Signed(s, ref i, ref depth); }
                double v = Atom(s, ref i, ref depth);
                while (i < s.Length && s[i] == '%') { i++; v /= 100; }
                if (i < s.Length && s[i] == '^') { i++; v = Math.Pow(v, Signed(s, ref i, ref depth)); }
                return v;
            }
            finally { depth--; }
        }

        static double Atom(string s, ref int i, ref int depth)
        {
            if (i < s.Length && s[i] == '(')
            {
                i++;
                double v = Sum(s, ref i, ref depth);
                if (i >= s.Length || s[i] != ')') return double.NaN;
                i++;
                return v;
            }
            int from = i;
            while (i < s.Length && (char.IsAsciiDigit(s[i]) || s[i] == '.')) i++;
            return double.TryParse(s.AsSpan(from, i - from), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double n) ? n : double.NaN;
        }

        public static string Show(double v) => Math.Abs(v) is > 1e15 or (> 0 and < 1e-6) ? v.ToString("G6", CultureInfo.InvariantCulture) : Math.Round(v, 8).ToString("#,0.########", CultureInfo.InvariantCulture);
        /// <summary>Without the thousands commas, for pasting.</summary>
        public static string Plain(double v) => Show(v).Replace(",", "");
    }

    /// <summary>Windows Settings pages, with the other words people use for them.</summary>
    public static class SettingsPages
    {
        public static readonly (string Name, string Page, string Words)[] All =
        {
            ("Wi-Fi", "network-wifi", "wifi wireless internet network"), ("Internet and network", "network-status", "connection ethernet ip"),
            ("VPN", "network-vpn", "private"), ("Mobile hotspot", "network-mobilehotspot", "share internet tethering"), ("Airplane mode", "network-airplanemode", "flight offline"),
            ("Bluetooth and devices", "bluetooth", "headphones pair connect airpods"), ("Printers and scanners", "printers", "print scan"), ("Mouse", "mousetouchpad", "pointer speed cursor"),
            ("Touchpad", "devices-touchpad", "gestures trackpad"), ("Typing", "typing", "autocorrect keyboard spelling"), ("Your phone", "mobile-devices", "phone link android iphone"), ("Cameras", "camera", "webcam"),
            ("Display", "display", "screen monitor resolution scale brightness"), ("Night light", "nightlight", "warm blue light eyes"), ("Sound", "sound", "volume speaker microphone audio output input"),
            ("Volume mixer", "apps-volume", "sound per app"), ("Windows notifications", "notifications", "messages alerts banners"), ("Do not disturb", "quiethours", "focus silent quiet"),
            ("Power and battery", "powersleep", "sleep energy saver"), ("Battery use", "batterysaver-usagedetails", "drain"), ("Storage", "storagesense", "disk space full clean"), ("Multitasking", "multitasking", "snap desktops alt tab"),
            ("Clipboard", "clipboard", "copy paste history"), ("Remote Desktop", "remotedesktop", "rdp"), ("About this PC", "about", "specs memory ram processor name version"), ("Developer settings", "developers", "developer mode terminal"),
            ("Background", "personalization-background", "wallpaper desktop picture"), ("Colours", "personalization-colors", "colors dark mode light accent theme"), ("Themes", "themes", "personalise personalize"),
            ("Lock screen", "lockscreen", "picture"), ("Taskbar", "taskbar", "icons bottom bar"), ("Start menu", "personalization-start", "pinned"), ("Fonts", "fonts", "typeface install"),
            ("Installed apps", "appsfeatures", "uninstall remove programs"), ("Default apps", "defaultapps", "browser open with"), ("Startup apps", "startupapps", "boot slow start with windows"),
            ("Your account", "yourinfo", "user profile picture microsoft"), ("Sign-in options", "signinoptions", "password pin fingerprint face hello"), ("Email and accounts", "emailandaccounts", "mail"), ("Family and other users", "otherusers", "add user"),
            ("Date and time", "dateandtime", "clock timezone"), ("Language and region", "regionlanguage", "keyboard arabic english layout input"), ("Speech", "speech", "voice"),
            ("Game Bar", "gaming-gamebar", "xbox record"), ("Game Mode", "gaming-gamemode", "performance"), ("Text size", "easeofaccess-display", "bigger larger font accessibility"), ("Magnifier", "easeofaccess-magnifier", "zoom"),
            ("Captions", "easeofaccess-closedcaptioning", "subtitles"), ("Narrator", "easeofaccess-narrator", "screen reader"), ("Colour filters", "easeofaccess-colorfilter", "color blind"),
            ("Camera privacy", "privacy-webcam", "permission allow"), ("Microphone privacy", "privacy-microphone", "permission allow"), ("Location", "privacy-location", "gps permission"), ("Windows Security", "windowsdefender", "antivirus virus firewall defender"),
            ("Find my device", "findmydevice", "lost"), ("Windows Update", "windowsupdate", "updates upgrade restart"), ("Troubleshoot", "troubleshoot", "fix problem"), ("Recovery", "recovery", "reset factory"), ("Activation", "activation", "licence license key"),
        };
    }

    /// <summary>Every app Start knows, read once and again now and then.</summary>
    public sealed class AppCatalog
    {
        [ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            [PreserveSig] int BindToHandler(IntPtr ctx, ref Guid handler, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IEnumShellItems items);
            [PreserveSig] int GetParent(out IShellItem parent);
            [PreserveSig] int GetDisplayName(uint form, out IntPtr name);
        }

        [ComImport, Guid("70629033-e363-4a28-a567-0db78006e6d7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumShellItems { [PreserveSig] int Next(uint n, [MarshalAs(UnmanagedType.Interface)] out IShellItem item, out uint got); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        public IReadOnlyList<(string Name, string Id)> Apps { get; private set; } = Array.Empty<(string, string)>();
        DateTime _readAt;
        Task _reading;

        /// <summary>Reads the list if it is missing or ten minutes old. The old one stays in use meanwhile.</summary>
        public Task Refresh()
        {
            if (_reading is { IsCompleted: false }) return _reading;
            if (Apps.Count > 0 && DateTime.Now - _readAt < TimeSpan.FromMinutes(10)) return Task.CompletedTask;
            var done = new TaskCompletionSource();
            var t = new Thread(() =>
            {
                try { var all = Read(); if (all.Count > 0) { Apps = all; _readAt = DateTime.Now; } }
                catch (Exception ex) { App.Log(ex); }
                finally { done.SetResult(); }
            }) { IsBackground = true, Name = "Apps" };
            t.SetApartmentState(ApartmentState.STA); // what the shell expects
            t.Start();
            return _reading = done.Task;
        }

        static List<(string, string)> Read()
        {
            var all = new List<(string, string)>();
            Guid item = typeof(IShellItem).GUID, list = typeof(IEnumShellItems).GUID, handler = new("94f60519-2850-4924-aa5a-d15e84868039");
            if (SHCreateItemFromParsingName("shell:AppsFolder", IntPtr.Zero, ref item, out var folder) != 0) return all;
            if (folder.BindToHandler(IntPtr.Zero, ref handler, ref list, out var items) != 0) return all;
            while (items.Next(1, out var app, out uint got) == 0 && got == 1)
            {
                string name = NameOf(app, 0), id = NameOf(app, 0x80018001);
                Marshal.ReleaseComObject(app);
                if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id)) all.Add((name, id));
            }
            Marshal.ReleaseComObject(items);
            Marshal.ReleaseComObject(folder);
            return all;
        }

        static string NameOf(IShellItem i, uint form)
        {
            if (i.GetDisplayName(form, out var p) != 0) return null;
            string s = Marshal.PtrToStringUni(p);
            Marshal.FreeCoTaskMem(p);
            return s;
        }
    }

    /// <summary>
    /// Names of the files in your own folders. Windows has an index for this, but it only answers while its search service
    /// runs, and many people switch that off. Read when you open search, kept in memory only, and let go a little later.
    /// </summary>
    public sealed class FileNames
    {
        readonly record struct Entry(string Name, int Folder, bool IsFolder, DateTime Changed);

        const int Most = 200_000;
        static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase) { "node_modules", "bin", "obj", "venv", "__pycache__", "site-packages", "$RECYCLE.BIN" };

        readonly object _lock = new();
        List<Entry> _files = new();
        List<string> _folders = new();
        CancellationTokenSource _stop;
        DateTime _readAt;

        public bool Reading { get; private set; }
        public int Count { get { lock (_lock) return _files.Count; } }

        static IEnumerable<string> Places()
        {
            // A folder you name yourself, for tests.
            if (Environment.GetEnvironmentVariable("DI_TEST_FILES") is { Length: > 0 } test) { yield return test; yield break; }
            yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            yield return DownloadWatcher.Folder;
            foreach (var f in new[] { Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyDocuments })
                yield return Environment.GetFolderPath(f);
            yield return Environment.GetEnvironmentVariable("OneDrive");
        }

        /// <summary>Starts reading unless that was done in the last two minutes.</summary>
        public void Read()
        {
            if (Reading || (Count > 0 && DateTime.Now - _readAt < TimeSpan.FromMinutes(2))) return;
            Reading = true;
            _stop = new CancellationTokenSource();
            var stop = _stop.Token;
            Task.Run(() =>
            {
                try { Walk(stop); }
                catch (Exception ex) { App.Log(ex); }
                finally { _readAt = DateTime.Now; Reading = false; }
            });
        }

        public void Forget()
        {
            _stop?.Cancel();
            lock (_lock) { _files = new(); _folders = new(); }
        }

        void Walk(CancellationToken stop)
        {
            List<Entry> files = new();
            List<string> folders = new();
            bool first = Count == 0;
            if (first) lock (_lock) { _files = files; _folders = folders; } // nothing to show yet: let results come in as they are found
            var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // Desktop is often inside OneDrive
            foreach (var place in Places())
            {
                if (string.IsNullOrEmpty(place) || !Directory.Exists(place)) continue;
                var todo = new Queue<string>();
                if (seen.Add(Path.TrimEndingDirectorySeparator(place))) todo.Enqueue(place);
                while (todo.Count > 0 && files.Count < Most && !stop.IsCancellationRequested)
                {
                    string folder = todo.Dequeue();
                    List<Entry> here;
                    int at = folders.Count;
                    try
                    {
                        here = new FileSystemEnumerable<Entry>(folder, (ref FileSystemEntry e) => new Entry(e.FileName.ToString(), at, e.IsDirectory, e.LastWriteTimeUtc.UtcDateTime), options).ToList();
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
                    here.RemoveAll(e => e.Name.StartsWith('.') || e.Name.StartsWith("~$") || (e.IsFolder && Skip.Contains(e.Name)));
                    lock (_lock) { folders.Add(folder); files.AddRange(here); }
                    foreach (var e in here)
                        if (e.IsFolder && seen.Add(Path.Combine(folder, e.Name))) todo.Enqueue(Path.Combine(folder, e.Name));
                }
            }
            if (!first && !stop.IsCancellationRequested) lock (_lock) { _files = files; _folders = folders; }
        }

        /// <summary>The best matches. The query must be folded already.</summary>
        public List<Found> Find(string query, int most)
        {
            if (query.Length < 2) return new();
            var hits = new List<(double Score, Entry File)>();
            var now = DateTime.UtcNow;
            lock (_lock)
            {
                foreach (var f in _files)
                {
                    double s = Fit.Score(f.Name, query);
                    if (s == 0) continue;
                    double days = Math.Max(0, (now - f.Changed).TotalDays);
                    hits.Add((s + 12 / (1 + days / 14), f)); // what you worked on lately is likelier what you want
                }
                return hits.OrderByDescending(h => h.Score).ThenByDescending(h => h.File.Changed).Take(most)
                    .Select(h => new Found(h.File.IsFolder ? FindKind.Folder : FindKind.File, h.File.Name, Path.GetFileName(Path.TrimEndingDirectorySeparator(_folders[h.File.Folder])), Path.Combine(_folders[h.File.Folder], h.File.Name), h.Score)).ToList();
            }
        }
    }
}
