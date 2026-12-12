using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using Windows.Devices.Radios;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Wi-Fi, Bluetooth, microphone, dark mode and live captions, switched through Windows' own APIs.
    /// What Windows does not let other apps switch (airplane mode, energy saver) opens its settings page instead.
    /// </summary>
    public sealed class QuickControls
    {
        /// <summary>Tests set DI_TEST_CONTROLS=1: nothing on the PC changes, actions are only written down.</summary>
        internal static readonly bool Dry = Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1";
        public static readonly List<string> Log = new();

        readonly Dispatcher _ui;
        readonly Dictionary<string, bool> _dry = new();
        Radio _wifi, _bluetooth;
        bool _started;

        public event Action Changed;
        public QuickControls(Dispatcher ui) { _ui = ui; }

        /// <summary>Looks the radios up the first time the tab opens, not at startup.</summary>
        public async Task StartAsync()
        {
            if (_started) return;
            _started = true;
            try
            {
                if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed) return;
                foreach (var r in await Radio.GetRadiosAsync())
                {
                    if (r.Kind == RadioKind.WiFi) _wifi ??= r;
                    else if (r.Kind == RadioKind.Bluetooth) _bluetooth ??= r;
                    else continue;
                    r.StateChanged += (_, _) => _ui.BeginInvoke(() => Changed?.Invoke());
                }
            }
            catch (Exception ex) { App.Trace("Radios: " + ex.Message); }
            Changed?.Invoke();
        }

        /// <summary>Null: this PC does not have one, or Windows will not let us switch it.</summary>
        public bool? Wifi => State("wifi", _wifi);
        public bool? Bluetooth => State("bluetooth", _bluetooth);

        bool? State(string key, Radio r)
        {
            if (_dry.TryGetValue(key, out bool v)) return v;
            return r == null || r.State is RadioState.Disabled or RadioState.Unknown ? null : r.State == RadioState.On;
        }

        public Task<bool> SetWifi(bool on) => SetRadio("wifi", _wifi, on);
        public Task<bool> SetBluetooth(bool on) => SetRadio("bluetooth", _bluetooth, on);

        async Task<bool> SetRadio(string key, Radio r, bool on)
        {
            if (Dry) { _dry[key] = on; Log.Add($"{key}={on}"); Changed?.Invoke(); return true; }
            if (r == null) return false;
            try { return await r.SetStateAsync(on ? RadioState.On : RadioState.Off) == RadioAccessStatus.Allowed; }
            catch { return false; }
            finally { Changed?.Invoke(); }
        }

        // ---------- microphone ----------

        static T WithMic<T>(Func<MMDevice, T> use, T none)
        {
            try
            {
                using var e = new MMDeviceEnumerator();
                using var mic = e.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications);
                return use(mic);
            }
            catch { return none; } // no microphone
        }

        /// <summary>True when the microphone can hear you. Null without a microphone.</summary>
        public bool? Microphone => _dry.TryGetValue("mic", out bool v) ? v : WithMic<bool?>(m => !m.AudioEndpointVolume.Mute, null);

        public void SetMicrophone(bool on)
        {
            if (Dry) { _dry["mic"] = on; Log.Add($"mic={on}"); return; }
            WithMic(m => m.AudioEndpointVolume.Mute = !on, false);
        }

        // ---------- dark mode ----------

        const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, string l, uint flags, uint ms, out IntPtr result);

        public bool DarkMode
        {
            get
            {
                if (_dry.TryGetValue("dark", out bool v)) return v;
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ThemeKey);
                return k?.GetValue("AppsUseLightTheme") is int i && i == 0;
            }
            set
            {
                if (Dry) { _dry["dark"] = value; Log.Add($"dark={value}"); return; }
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ThemeKey, true))
                {
                    if (k == null) return;
                    k.SetValue("AppsUseLightTheme", value ? 0 : 1);
                    k.SetValue("SystemUsesLightTheme", value ? 0 : 1);
                }
                // Tell running apps, off the UI thread: a hung window would otherwise stall the island.
                Task.Run(() => SendMessageTimeout(new IntPtr(0xFFFF), 0x1A /* WM_SETTINGCHANGE */, IntPtr.Zero, "ImmersiveColorSet", 2, 200, out _));
            }
        }

        // ---------- live captions ----------

        public bool LiveCaptions => _dry.TryGetValue("captions", out bool v) ? v : CaptionProcesses(p => { }) > 0;

        static int CaptionProcesses(Action<Process> each)
        {
            var all = Process.GetProcessesByName("LiveCaptions");
            foreach (var p in all) using (p) try { each(p); } catch { }
            return all.Length;
        }

        public void SetLiveCaptions(bool on)
        {
            if (Dry) { _dry["captions"] = on; Log.Add($"captions={on}"); return; }
            if (on) Launch(System.IO.Path.Combine(Environment.SystemDirectory, "LiveCaptions.exe"));
            else CaptionProcesses(p => p.CloseMainWindow());
        }

        /// <summary>Opens an app, file, folder, link or ms-settings: page. Null on success, or what went wrong.</summary>
        public static string Launch(string target, string arguments = null)
        {
            if (Dry) { Log.Add("open " + target + (arguments == null ? "" : " " + arguments)); return null; }
            try
            {
                var info = new ProcessStartInfo(target) { UseShellExecute = true };
                if (arguments != null) info.Arguments = arguments;
                Process.Start(info)?.Dispose();
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
