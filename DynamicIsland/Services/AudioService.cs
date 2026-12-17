using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace DynamicIsland.Services
{
    /// <summary>One app in the mixer. An app can hold many audio sessions, so changes go to all of them.</summary>
    public sealed class AppSession
    {
        public string Name;
        public BitmapSource Icon;
        public readonly List<AudioSessionControl> Controls = new();

        public float Volume { get => Shown.SimpleAudioVolume.Volume; set => Each(c => c.SimpleAudioVolume.Volume = value); }
        public bool Muted { get => Shown.SimpleAudioVolume.Mute; set => Each(c => c.SimpleAudioVolume.Mute = value); }

        /// <summary>The session whose level the row shows: the one making sound, if any.</summary>
        AudioSessionControl Shown => Controls.Find(c => c.State == AudioSessionState.AudioSessionStateActive) ?? Controls[0];

        void Each(Action<AudioSessionControl> change)
        {
            // A session can end while the tab is open; that must not stop the others from changing.
            foreach (var c in Controls) try { change(c); } catch { }
        }
    }

    /// <summary>Master volume (with change notifications), per-app mixer and a live audio spectrum
    /// from WASAPI loopback capture.</summary>
    public sealed class AudioService : IMMNotificationClient, IDisposable
    {
        public const int BandCount = 5;

        readonly Dispatcher _ui;
        readonly MMDeviceEnumerator _enum = new();
        MMDevice _device;
        WasapiLoopbackCapture _capture;
        readonly float[] _ring = new float[FftSize];
        int _ringPos;
        int _channels = 2, _rate = 48000, _bits = 32;
        bool _isFloat = true;

        const int FftSize = 1024;
        readonly float[] _bands = new float[BandCount];
        readonly double[] _window = new double[FftSize];

        public event Action<float, bool> VolumeChanged;

        public AudioService(Dispatcher ui)
        {
            _ui = ui;
            for (int i = 0; i < FftSize; i++) _window[i] = 0.5 * (1 - Math.Cos(2 * Math.PI * i / (FftSize - 1)));
        }

        public void Init()
        {
            try { _enum.RegisterEndpointNotificationCallback(this); } catch { }
            Hook();
        }

        void Hook()
        {
            try
            {
                if (_device != null)
                {
                    _device.AudioEndpointVolume.OnVolumeNotification -= OnVolume;
                    _device.Dispose();
                }
                _device = _enum.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                _device.AudioEndpointVolume.OnVolumeNotification += OnVolume;
                _deviceName = _device.FriendlyName; // takes ~200 ms, so read it once per device, not per tab open
                App.Trace($"Audio hooked: {_deviceName} vol={_device.AudioEndpointVolume.MasterVolumeLevelScalar:F2}");
            }
            catch (Exception ex) { App.Trace("Audio hook failed: " + ex.Message); _device = null; }
        }

        void OnVolume(AudioVolumeNotificationData d)
        {
            App.Trace($"OnVolume {d.MasterVolume:F2} muted={d.Muted}");
            _ui.BeginInvoke(() => VolumeChanged?.Invoke(d.MasterVolume, d.Muted));
        }

        string _deviceName;
        public string DeviceName => _device == null ? "No output" : _deviceName ?? "Speakers";
        static readonly bool Dry = Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1"; // tests leave your volume alone
        public float Volume { get { try { return _device?.AudioEndpointVolume.MasterVolumeLevelScalar ?? 0; } catch { return 0; } } }
        public bool Muted { get { try { return _device?.AudioEndpointVolume.Mute ?? false; } catch { return false; } } }

        public void SetVolume(float v)
        {
            if (Dry) { QuickControls.Log.Add($"volume {v:0.00}"); return; }
            try
            {
                if (_device == null) return;
                _device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(v, 0f, 1f);
                if (v > 0 && _device.AudioEndpointVolume.Mute) _device.AudioEndpointVolume.Mute = false;
            }
            catch { }
        }

        public void ToggleMute() { if (Dry) { QuickControls.Log.Add("mute"); return; } try { if (_device != null) _device.AudioEndpointVolume.Mute = !_device.AudioEndpointVolume.Mute; } catch { } }

        readonly Dictionary<string, (string Name, BitmapSource Icon)> _appInfo = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>Display name and icon for an exe. Reading them hits the disk, so they are remembered.</summary>
        (string Name, BitmapSource Icon) AppInfo(string path, string fallbackName)
        {
            if (_appInfo.TryGetValue(path, out var info)) return info;
            var desc = FileVersionInfo.GetVersionInfo(path).FileDescription;
            info = (string.IsNullOrWhiteSpace(desc) ? fallbackName : desc, Interop.Native.GetShellIcon(path));
            return _appInfo[path] = info;
        }

        public List<AppSession> GetSessions()
        {
            var list = new List<AppSession>();
            try
            {
                var mgr = _device.AudioSessionManager;
                mgr.RefreshSessions();
                var sessions = mgr.Sessions;
                var byName = new Dictionary<string, AppSession>();
                // Some apps hold hundreds of sessions in one process (Grammarly: 411), so look each process
                // up once. Null means it could not be read. Pid 0 is shared, not one app.
                var byPid = new Dictionary<uint, AppSession>();
                for (int i = 0; i < sessions.Count; i++)
                {
                    var s = sessions[i];
                    if (s.State == AudioSessionState.AudioSessionStateExpired) continue;
                    uint pid = s.GetProcessID;
                    if (pid != 0 && byPid.TryGetValue(pid, out var known)) { known?.Controls.Add(s); continue; }
                    string name; BitmapSource icon = null;
                    if (s.IsSystemSoundsSession) name = "System sounds";
                    else
                    {
                        try
                        {
                            using var p = Process.GetProcessById((int)pid);
                            name = p.ProcessName;
                            try
                            {
                                var path = p.MainModule?.FileName;
                                if (path != null) (name, icon) = AppInfo(path, name);
                            }
                            catch { }
                        }
                        catch { byPid[pid] = null; continue; }
                    }
                    if (!byName.TryGetValue(name, out var app))
                    {
                        byName[name] = app = new AppSession { Name = name, Icon = icon };
                        list.Add(app);
                    }
                    app.Controls.Add(s);
                    byPid[pid] = app;
                }
            }
            catch { }
            return list;
        }

        // ---------- Spectrum ----------

        /// <summary>Copy of the latest normalised band levels (0..1). Thread-safe enough for a visualiser.</summary>
        public const int SpectrumCount = 24;
        readonly float[] _spectrum = new float[SpectrumCount];

        /// <summary>Copy of the latest fine spectrum: 24 bands from the low notes to the highest, each 0..1.</summary>
        public void ReadSpectrum(float[] dst)
        {
            lock (_bands) Array.Copy(_spectrum, dst, Math.Min(dst.Length, SpectrumCount));
        }

        public void ReadBands(float[] dst)
        {
            lock (_bands) Array.Copy(_bands, dst, Math.Min(dst.Length, BandCount));
        }

        public bool Capturing => _capture != null;

        public void StartCapture()
        {
            if (_capture != null) return;
            try
            {
                _capture = new WasapiLoopbackCapture();
                var f = _capture.WaveFormat;
                _channels = Math.Max(1, f.Channels);
                _rate = f.SampleRate;
                _bits = f.BitsPerSample;
                _isFloat = f.Encoding == WaveFormatEncoding.IeeeFloat || (f.Encoding == WaveFormatEncoding.Extensible && _bits == 32);
                _capture.DataAvailable += OnData;
                _capture.StartRecording();
            }
            catch
            {
                _capture?.Dispose();
                _capture = null;
            }
        }

        public void StopCapture()
        {
            var c = _capture;
            _capture = null;
            if (c == null) return;
            try { c.DataAvailable -= OnData; c.StopRecording(); c.Dispose(); } catch { }
            lock (_bands) { Array.Clear(_bands); Array.Clear(_spectrum); }
        }

        void OnData(object sender, WaveInEventArgs e)
        {
            int bytesPerSample = _bits / 8;
            int frame = bytesPerSample * _channels;
            int frames = e.BytesRecorded / frame;
            for (int i = 0; i < frames; i++)
            {
                float sum = 0;
                for (int ch = 0; ch < _channels; ch++)
                {
                    int o = i * frame + ch * bytesPerSample;
                    sum += _isFloat ? BitConverter.ToSingle(e.Buffer, o)
                         : _bits == 16 ? BitConverter.ToInt16(e.Buffer, o) / 32768f
                         : _bits == 24 ? ((e.Buffer[o] << 8 | e.Buffer[o + 1] << 16 | e.Buffer[o + 2] << 24) >> 8) / 8388608f
                         : BitConverter.ToInt32(e.Buffer, o) / 2147483648f;
                }
                _ring[_ringPos] = sum / _channels;
                _ringPos = (_ringPos + 1) % FftSize;
            }
            Analyse();
        }

        readonly double[] _re = new double[FftSize], _im = new double[FftSize];
        static readonly double[] Edges = { 45, 160, 450, 1300, 3800, 11000 };

        void Analyse()
        {
            for (int i = 0; i < FftSize; i++)
            {
                _re[i] = _ring[(_ringPos + i) % FftSize] * _window[i];
                _im[i] = 0;
            }
            Fft(_re, _im);
            double binHz = (double)_rate / FftSize;
            var levels = new float[BandCount];
            for (int b = 0; b < BandCount; b++)
            {
                int lo = Math.Max(1, (int)(Edges[b] / binHz));
                int hi = Math.Min(FftSize / 2 - 1, Math.Max(lo + 1, (int)(Edges[b + 1] / binHz)));
                double peak = 0;
                for (int k = lo; k < hi; k++)
                {
                    double m = Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / (FftSize / 4.0);
                    if (m > peak) peak = m;
                }
                double db = 20 * Math.Log10(peak + 1e-9);
                // Higher bands carry less energy in music: tilt so all bars stay lively.
                db += b * 4.5;
                levels[b] = (float)Math.Clamp((db + 52) / 46, 0, 1);
            }
            // The fine spectrum, spaced as the ear hears: 60 Hz to 14 kHz.
            var fine = new float[SpectrumCount];
            for (int b = 0; b < SpectrumCount; b++)
            {
                double f0 = 60 * Math.Pow(14000 / 60.0, (double)b / SpectrumCount), f1 = 60 * Math.Pow(14000 / 60.0, (b + 1.0) / SpectrumCount);
                int lo = Math.Max(1, (int)(f0 / binHz));
                int hi = Math.Min(FftSize / 2 - 1, Math.Max(lo + 1, (int)Math.Ceiling(f1 / binHz)));
                double peak = 0;
                for (int k = lo; k < hi; k++) peak = Math.Max(peak, Math.Sqrt(_re[k] * _re[k] + _im[k] * _im[k]) / (FftSize / 4.0));
                double db = 20 * Math.Log10(peak + 1e-9) + 20.0 * b / (SpectrumCount - 1);
                fine[b] = (float)Math.Clamp((db + 52) / 46, 0, 1);
            }
            lock (_bands) { Array.Copy(levels, _bands, BandCount); Array.Copy(fine, _spectrum, SpectrumCount); }
        }

        static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len;
                double wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int a = i + k, b = a + len / 2;
                        double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                        re[b] = re[a] - tr; im[b] = im[a] - ti;
                        re[a] += tr; im[a] += ti;
                        double ncr = cr * wr - ci * wi;
                        ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }

        // ---------- Default device changes ----------

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
            if (flow != DataFlow.Render || role != Role.Multimedia) return;
            _ui.BeginInvoke(() =>
            {
                bool wasCapturing = Capturing;
                StopCapture();
                Hook();
                if (wasCapturing) StartCapture();
                VolumeChanged?.Invoke(Volume, Muted);
            });
        }
        public void OnDeviceStateChanged(string deviceId, DeviceState newState) { }
        public void OnDeviceAdded(string pwstrDeviceId) { }
        public void OnDeviceRemoved(string deviceId) { }
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

        public void Dispose()
        {
            StopCapture();
            try { _enum.UnregisterEndpointNotificationCallback(this); } catch { }
            try { _device?.Dispose(); } catch { }
        }
    }
}
