using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Notices browser downloads by watching file names in the Downloads folder: browsers write to a
    /// .crdownload / .part file and rename it when done. No file is opened or read.
    /// </summary>
    public sealed class DownloadWatcher : IDisposable
    {
        static readonly string[] Partial = { ".crdownload", ".part", ".partial", ".opdownload", ".download" };

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern string SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token = default);

        readonly Dispatcher _ui;
        readonly Dictionary<string, DateTime> _active = new(StringComparer.OrdinalIgnoreCase);
        FileSystemWatcher _watcher;

        public event Action Changed;
        public event Action<string> Finished;
        public DownloadWatcher(Dispatcher ui) { _ui = ui; }

        public static string Folder
        {
            get
            {
                if (Environment.GetEnvironmentVariable("DI_TEST_DOWNLOADS") is { Length: > 0 } t) return t;
                try { return SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0); } catch { return null; }
            }
        }

        static bool IsPartial(string path) => Partial.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

        public void Start()
        {
            if (_watcher != null) return;
            try
            {
                if (Folder is not { } dir || !Directory.Exists(dir)) return;
                _watcher = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.FileName };
                _watcher.Created += (_, e) => _ui.BeginInvoke(() => { if (IsPartial(e.FullPath)) Add(e.FullPath); });
                _watcher.Deleted += (_, e) => _ui.BeginInvoke(() => Remove(e.FullPath)); // cancelled
                _watcher.Renamed += (_, e) => _ui.BeginInvoke(() => OnRenamed(e.OldFullPath, e.FullPath));
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) { App.Trace("Downloads: " + ex.Message); Stop(); }
        }

        void Add(string path) { _active[path] = DateTime.Now; Changed?.Invoke(); }
        void Remove(string path) { if (_active.Remove(path)) Changed?.Invoke(); }

        void OnRenamed(string from, string to)
        {
            bool was = _active.Remove(from) || IsPartial(from);
            if (IsPartial(to)) { Add(to); return; } // Chrome: random name first, then the .crdownload one
            if (!was) return;
            Finished?.Invoke(to); // first, so the bubble can turn into a tick instead of leaving
            Changed?.Invoke();
        }

        /// <summary>The newest download still running, once it has lasted long enough to be worth showing.</summary>
        public (string Name, long Bytes)? Current
        {
            get
            {
                var p = _active.Where(a => (DateTime.Now - a.Value).TotalSeconds > 1).OrderByDescending(a => a.Value).Select(a => a.Key).FirstOrDefault();
                if (p == null) return null;
                long size = 0;
                try { var f = new FileInfo(p); if (f.Exists) size = f.Length; else { _active.Remove(p); return null; } } catch { }
                string name = Path.GetFileNameWithoutExtension(p);
                // Chrome hides the real name until it trusts the file; Firefox adds a random part before ".part".
                return (name.StartsWith("Unconfirmed ", StringComparison.OrdinalIgnoreCase) ? "Downloading" : name, size);
            }
        }

        public int Count => _active.Count;

        public void Stop()
        {
            try { _watcher?.Dispose(); } catch { }
            _watcher = null;
            _active.Clear();
        }
        public void Dispose() => Stop();
    }

    /// <summary>Says when a paired Bluetooth device connects or disconnects.</summary>
    public sealed class DeviceConnections : IDisposable
    {
        readonly Dispatcher _ui;
        readonly List<Windows.Devices.Enumeration.DeviceWatcher> _watchers = new();
        readonly Dictionary<string, string> _names = new();
        readonly Dictionary<string, DateTime> _told = new();
        int _enumerating;

        public event Action<string, bool> Changed;
        public DeviceConnections(Dispatcher ui) { _ui = ui; }

        public void Start()
        {
            if (_watchers.Count > 0) return;
            try
            {
                Watch(Windows.Devices.Bluetooth.BluetoothDevice.GetDeviceSelectorFromConnectionStatus(Windows.Devices.Bluetooth.BluetoothConnectionStatus.Connected));
                Watch(Windows.Devices.Bluetooth.BluetoothLEDevice.GetDeviceSelectorFromConnectionStatus(Windows.Devices.Bluetooth.BluetoothConnectionStatus.Connected));
            }
            catch (Exception ex) { App.Trace("Bluetooth: " + ex.Message); }
        }

        void Watch(string selector)
        {
            var w = Windows.Devices.Enumeration.DeviceInformation.CreateWatcher(selector);
            bool ready = false;
            _enumerating++;
            w.Added += (_, d) => { bool tell = ready; _ui.BeginInvoke(() => OnAdded(d.Id, d.Name, tell)); };
            w.Removed += (_, d) => _ui.BeginInvoke(() => OnRemoved(d.Id));
            w.Updated += (_, _) => { }; // Windows only keeps the list current if this is handled
            w.EnumerationCompleted += (_, _) => { ready = true; _enumerating--; };
            w.Start();
            _watchers.Add(w);
        }

        internal void OnAdded(string id, string name, bool tell)
        {
            _names[id] = name;
            if (tell) Tell(name, true);
        }

        internal void OnRemoved(string id)
        {
            if (_names.Remove(id, out var name)) Tell(name, false);
        }

        void Tell(string name, bool connected)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            // Headphones show up twice (classic and low energy): say it once.
            string key = name + connected;
            if (_told.TryGetValue(key, out var at) && (DateTime.Now - at).TotalSeconds < 10) return;
            _told[key] = DateTime.Now;
            Changed?.Invoke(name, connected);
        }

        public void Stop()
        {
            foreach (var w in _watchers) try { w.Stop(); } catch { }
            _watchers.Clear();
            _names.Clear();
        }
        public void Dispose() => Stop();
    }
}
