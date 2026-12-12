using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace DynamicIsland.Services
{
    /// <summary>Stops the PC from sleeping and the screen from turning off. Windows forgets it when the island quits.</summary>
    public static class KeepAwake
    {
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        const uint CONTINUOUS = 0x80000000, SYSTEM = 1, DISPLAY = 2;
        public static bool On { get; private set; }

        /// <summary>Call from the UI thread: the request belongs to the thread that made it.</summary>
        public static void Set(bool on)
        {
            if (SetThreadExecutionState(on ? CONTINUOUS | SYSTEM | DISPLAY : CONTINUOUS) != 0) On = on;
        }
    }

    /// <summary>Which app is using the microphone or camera right now. Windows writes this down for its own privacy page.</summary>
    public static class PrivacyWatch
    {
        static readonly string Root = Environment.GetEnvironmentVariable("DI_TEST_CONSENT") is { Length: > 0 } t ? t
            : @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

        /// <summary>The app's name, or null when nothing uses it. <paramref name="what"/> is "microphone" or "webcam".</summary>
        public static string UserOf(string what)
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Root + "\\" + what);
                if (k == null) return null;
                return Find(k, packaged: true) ?? (k.OpenSubKey("NonPackaged") is { } np ? Find(np, packaged: false) : null);
            }
            catch { return null; }
        }

        static string Find(RegistryKey k, bool packaged)
        {
            foreach (var name in k.GetSubKeyNames())
            {
                if (name == "NonPackaged") continue;
                using var app = k.OpenSubKey(name);
                // In use: it has started and not stopped yet.
                if (app?.GetValue("LastUsedTimeStop") is not long stop || stop != 0) continue;
                if (app.GetValue("LastUsedTimeStart") is not long start || start == 0) continue;
                if (packaged) return Friendly(name.Split('_')[0].Split('.')[^1]);
                string path = name.Replace('#', '\\');
                if (string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) continue; // our own mirror
                return Friendly(Path.GetFileNameWithoutExtension(path));
            }
            return null;
        }

        static string Friendly(string s) => s.Length == 0 ? "An app" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    public static class Activity
    {
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO i);

        internal static TimeSpan? Pretend; // for tests

        /// <summary>Time since the last key press or mouse move.</summary>
        public static TimeSpan Idle
        {
            get
            {
                if (Pretend is { } p) return p;
                var i = new LASTINPUTINFO { cbSize = 8 };
                return GetLastInputInfo(ref i) ? TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - i.dwTime)) : TimeSpan.Zero;
            }
        }

    }

    /// <summary>Reads text out of a picture with Windows' own recognition, on this PC.</summary>
    public static class ScreenText
    {
        public static async Task<string> ReadAsync(BitmapSource picture)
        {
            var engines = OcrEngine.AvailableRecognizerLanguages.Select(l => { try { return OcrEngine.TryCreateFromLanguage(l); } catch { return null; } }).Where(e => e != null).ToList();
            if (engines.Count == 0) return null;

            // Screen text is small; the recogniser does clearly better at twice the size.
            double scale = Math.Min(2, OcrEngine.MaxImageDimension / (double)Math.Max(picture.PixelWidth, picture.PixelHeight));
            BitmapSource src = Math.Abs(scale - 1) < 0.01 ? picture : new TransformedBitmap(picture, new ScaleTransform(scale, scale));
            src = new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
            int w = src.PixelWidth, h = src.PixelHeight;
            // It needs some room around the letters, or a tight selection reads as nothing.
            const int pad = 24;
            var px = new byte[(w + 2 * pad) * (h + 2 * pad) * 4];
            var corner = new byte[4];
            src.CopyPixels(new Int32Rect(0, 0, 1, 1), corner, 4, 0);
            for (int i = 0; i < px.Length; i += 4) { px[i] = corner[0]; px[i + 1] = corner[1]; px[i + 2] = corner[2]; px[i + 3] = 255; }
            src.CopyPixels(new Int32Rect(0, 0, w, h), px, (w + 2 * pad) * 4, (pad * (w + 2 * pad) + pad) * 4);
            if (w + 2 * pad > OcrEngine.MaxImageDimension || h + 2 * pad > OcrEngine.MaxImageDimension) return null;
            using var bmp = SoftwareBitmap.CreateCopyFromBuffer(px.AsBuffer(), BitmapPixelFormat.Bgra8, w + 2 * pad, h + 2 * pad, BitmapAlphaMode.Ignore);

            // Windows reads one language at a time and gives no certainty, so let every installed one try.
            string best = ""; double top = -1;
            foreach (var e in engines)
            {
                OcrResult r;
                try { r = await e.RecognizeAsync(bmp); } catch { continue; }
                string text = string.Join(Environment.NewLine, r.Lines.Select(l => LineText(l.Words.Select(x => (x.Text, x.BoundingRect.X)))));
                double score = Score(text, e.RecognizerLanguage.LanguageTag);
                if (score > top) { top = score; best = text; }
            }
            return best.Trim();
        }

        static bool IsArabic(char c) => c is >= '\u0600' and <= '\u06FF';

        /// <summary>
        /// Windows lists the words of a line from left to right, which turns an Arabic sentence back to front.
        /// Such a line is read from the right, while Latin words and numbers inside it keep their own direction.
        /// </summary>
        internal static string LineText(IEnumerable<(string text, double x)> words)
        {
            var left = words.OrderBy(w => w.x).Select(w => w.text).ToList();
            int arabic = left.Count(w => w.Any(IsArabic)), latin = left.Count(w => !w.Any(IsArabic) && w.Any(char.IsLetter));
            if (arabic == 0 || arabic < latin) return string.Join(" ", left);
            left.Reverse();
            for (int i = 0; i < left.Count;)
            {
                int j = i;
                while (j < left.Count && !left[j].Any(IsArabic) && left[j].Any(char.IsLetterOrDigit)) j++;
                if (j - i > 1) left.Reverse(i, j - i);
                i = Math.Max(j, i + 1);
            }
            return string.Join(" ", left);
        }

        /// <summary>
        /// Letters count for a reading, single stray characters and odd symbols against it. An engine only gets full credit
        /// for letters of its own script: that is what tells Arabic from the Latin noise an English engine makes of it.
        /// The Arabic engine reads Latin too, so once it finds a real Arabic word, its reading is the one to have.
        /// </summary>
        internal static double Score(string text, string language)
        {
            bool arabic = language.StartsWith("ar", StringComparison.OrdinalIgnoreCase);
            double s = 0;
            foreach (var word in text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
            {
                int own = word.Count(c => char.IsLetter(c) && (c is >= '؀' and <= 'ۿ') == arabic), other = word.Count(char.IsLetter) - own;
                int odd = word.Count(c => !char.IsLetterOrDigit(c) && !char.IsPunctuation(c));
                s += own * (word.Length > 2 ? 1 : 0.4) + other * 0.3 + word.Count(char.IsDigit) * 0.5 - odd;
            }
            return arabic && text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Any(w => w.Count(IsArabic) > 2) ? s + 100000 : s;
        }
    }

    /// <summary>Battery level of a connected Bluetooth device, where the device reports one to Windows.</summary>
    public static class BluetoothBattery
    {
        const string Level = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2", Container = "System.Devices.ContainerId", Address = "{78C34FC8-104A-4ACA-9EA4-524D52996E57} 256";

        public static async Task<int?> OfAsync(string name)
        {
            try
            {
                var all = await DeviceInformation.FindAllAsync("System.Devices.DeviceInstanceId:~<\"BTH\"", new[] { Level, Container }, DeviceInformationKind.Device);
                // The level sits on one of several entries for the same device, often under another name: match by container.
                var ids = all.Where(d => d.Name == name).Select(d => d.Properties.GetValueOrDefault(Container) as Guid?).Where(g => g != null).ToHashSet();
                foreach (var d in all)
                    if ((d.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) || ids.Contains(d.Properties.GetValueOrDefault(Container) as Guid?))
                        && d.Properties.GetValueOrDefault(Level) is { } v && Convert.ToInt32(v) is >= 0 and <= 100 and var pct) return pct;
            }
            catch (Exception ex) { App.Trace("Bluetooth battery: " + ex.Message); }
            return null;
        }
    }

    public sealed record SoundOutput(string Id, string Name, bool Current);

    /// <summary>Lists the speakers and headphones and makes one the default, the way Windows' own sound settings do.</summary>
    public static class SoundOutputs
    {
        static readonly bool Dry = Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1";

        /// <summary>Names are slow to read (about 0.2 s each), so call this off the UI thread.</summary>
        public static List<SoundOutput> List()
        {
            var list = new List<SoundOutput>();
            try
            {
                using var e = new NAudio.CoreAudioApi.MMDeviceEnumerator();
                string now = null;
                try { using var d = e.GetDefaultAudioEndpoint(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.Role.Multimedia); now = d.ID; } catch { }
                foreach (var d in e.EnumerateAudioEndPoints(NAudio.CoreAudioApi.DataFlow.Render, NAudio.CoreAudioApi.DeviceState.Active))
                    using (d) list.Add(new SoundOutput(d.ID, d.FriendlyName, d.ID == now));
            }
            catch (Exception ex) { App.Trace("Outputs: " + ex.Message); }
            return list;
        }

        public static bool Use(string id)
        {
            if (Dry) { QuickControls.Log.Add("output " + id); return true; }
            try
            {
                var cfg = (IPolicyConfig)new PolicyConfigClient();
                for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(cfg.SetDefaultEndpoint(id, role)); // system, media, calls
                return true;
            }
            catch (Exception ex) { App.Trace("Output not changed: " + ex.Message); return false; }
        }

        // Windows has no public call for this. This interface has been the same since Windows 7, and every sound switcher uses it.
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")] class PolicyConfigClient { }
        [ComImport, Guid("F8679F50-850A-41CF-9C72-430F290290C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IPolicyConfig
        {
            void GetMixFormat(); void GetDeviceFormat(); void ResetDeviceFormat(); void SetDeviceFormat(); void GetProcessingPeriod(); void SetProcessingPeriod();
            void GetShareMode(); void SetShareMode(); void GetPropertyValue(); void SetPropertyValue();
            [PreserveSig] int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
        }
    }
}
