using System;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DynamicIsland.Services
{
    /// <summary>Battery level and charger state. Raises PluggedIn / LowBattery for the island's sneak peeks.</summary>
    public sealed class BatteryService
    {
        readonly DispatcherTimer _poll;
        public bool HasBattery { get; private set; }
        public double Level { get; private set; } = 1;
        public bool PluggedIn { get; private set; } = true;
        /// <summary>Really charging, as Windows reports it. Plugged in at a charge limit is not charging.</summary>
        public bool Charging { get; private set; }
        public TimeSpan? Remaining { get; private set; }

        public event Action Changed;
        public event Action ChargerConnected;
        public event Action<int> LowBattery;

        int _lastWarned = 101;
        bool _first = true;

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public uint BatteryLifeTime, BatteryFullLifeTime;
        }
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);

        public BatteryService()
        {
            // Charger plug/unplug arrives instantly through WM_POWERBROADCAST (see MainWindow); this poll tracks the level.
            _poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _poll.Tick += (_, _) => Poll();
        }

        public void Start() { Poll(); _poll.Start(); }

        public void Poll()
        {
            if (!GetSystemPowerStatus(out var ps)) return;
            bool has = ps.BatteryFlag != 128 && ps.BatteryFlag != 255;
            double lvl = ps.BatteryLifePercent == 255 ? 1 : Math.Clamp(ps.BatteryLifePercent / 100.0, 0, 1);
            bool plugged = ps.ACLineStatus == 1;
            bool charging = has && plugged && (ps.BatteryFlag & 8) != 0;
            bool pluggedNow = plugged && !PluggedIn && !_first;
            bool changed = has != HasBattery || Math.Abs(lvl - Level) > 0.001 || plugged != PluggedIn || charging != Charging || _first;
            HasBattery = has; Level = lvl; PluggedIn = plugged; Charging = charging;
            Remaining = ps.BatteryLifeTime != uint.MaxValue && ps.BatteryLifeTime > 0 ? TimeSpan.FromSeconds(ps.BatteryLifeTime) : null;
            _first = false;
            if (changed) Changed?.Invoke();
            if (pluggedNow && HasBattery) ChargerConnected?.Invoke();

            int pct = (int)Math.Round(lvl * 100);
            if (HasBattery && !plugged)
            {
                foreach (int t in new[] { 20, 10, 5 })
                    if (pct <= t && _lastWarned > t) { _lastWarned = t; LowBattery?.Invoke(pct); break; }
            }
            else _lastWarned = 101;
        }
    }

    /// <summary>Laptop panel brightness via WMI (external monitors generally do not support this).</summary>
    public sealed class BrightnessService : IDisposable
    {
        readonly Dispatcher _ui;
        ManagementEventWatcher _watcher;
        public bool Supported { get; private set; }
        public int Level { get; private set; } = -1;
        public event Action<int> Changed;

        public BrightnessService(Dispatcher ui) { _ui = ui; }

        public async void Start()
        {
            int b = await Task.Run(Read);
            if (b < 0) return;
            Supported = true;
            Level = b;
            try
            {
                _watcher = new ManagementEventWatcher(new ManagementScope(@"root\WMI"),
                    new EventQuery("SELECT * FROM WmiMonitorBrightnessEvent"));
                _watcher.EventArrived += (_, e) =>
                {
                    int v = Convert.ToInt32(e.NewEvent["Brightness"]);
                    _ui.BeginInvoke(() => { Level = v; Changed?.Invoke(v); });
                };
                _watcher.Start();
            }
            catch { }
        }

        static int Read()
        {
            try
            {
                using var s = new ManagementObjectSearcher(@"root\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness");
                foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        public void Set(int v)
        {
            v = Math.Clamp(v, 0, 100);
            Level = v;
            if (Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1") { QuickControls.Log.Add("brightness " + v); return; }
            Task.Run(() =>
            {
                try
                {
                    using var c = new ManagementClass(@"root\WMI", "WmiMonitorBrightnessMethods", null);
                    foreach (ManagementObject o in c.GetInstances())
                    {
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)v });
                        break;
                    }
                }
                catch { }
            });
        }

        public void Dispose() { try { _watcher?.Stop(); _watcher?.Dispose(); } catch { } }
    }

    /// <summary>Countdown timer, focus sessions (Pomodoro), stopwatch and a daily alarm.</summary>
    public sealed class TimerService
    {
        public enum Kind { Timer, Stopwatch, Alarm, Focus }
        public Kind Mode = Kind.Timer;
        public TimeSpan Duration = TimeSpan.FromMinutes(5);

        /// <summary>The countdown and the stopwatch each keep their own time, so looking at one never resets the other.</summary>
        sealed class Clock
        {
            public bool Running;
            DateTime _startedAt;
            TimeSpan _accum;
            public TimeSpan Elapsed => _accum + (Running ? DateTime.UtcNow - _startedAt : TimeSpan.Zero);
            public bool Active => Running || _accum > TimeSpan.Zero;
            public void Start() { if (Running) return; _startedAt = DateTime.UtcNow; Running = true; }
            public void Pause() { if (!Running) return; _accum += DateTime.UtcNow - _startedAt; Running = false; }
            public void Reset() { Running = false; _accum = TimeSpan.Zero; }
        }
        readonly Clock _countdown = new(), _stopwatch = new(), _focus = new();
        Clock Current => Mode == Kind.Stopwatch ? _stopwatch : Mode == Kind.Focus ? _focus : _countdown;

        public DateTime? AlarmAt { get; private set; }
        public TimeSpan AlarmTime = new TimeSpan(7, 0, 0);

        // The clock picked in the tab (Timer or Stopwatch).
        public bool Running => Current.Running;
        public bool Active => Current.Active;
        public void Start() => Current.Start();
        public void Pause() => Current.Pause();
        public void Reset() => Current.Reset();

        public TimeSpan StopwatchElapsed => _stopwatch.Elapsed;
        public TimeSpan Remaining { get { var r = Duration - _countdown.Elapsed; return r < TimeSpan.Zero ? TimeSpan.Zero : r; } }
        public double Progress => Duration.TotalSeconds > 0 ? Math.Clamp(_countdown.Elapsed.TotalSeconds / Duration.TotalSeconds, 0, 1) : 0;

        /// <summary>Any clock is running or paused part way: the compact island keeps showing it.</summary>
        public bool AnyActive => _countdown.Active || _focus.Active || _stopwatch.Active;
        /// <summary>What the compact island shows: something moving before something paused, and countdowns first.</summary>
        public Kind Compact =>
            _countdown.Running ? Kind.Timer : _focus.Running ? Kind.Focus : _stopwatch.Running ? Kind.Stopwatch
            : _countdown.Active ? Kind.Timer : _focus.Active ? Kind.Focus : Kind.Stopwatch;

        // ---------- focus sessions ----------

        public int FocusMinutes = 25, BreakMinutes = 5;
        /// <summary>The next or current phase is a break.</summary>
        public bool OnBreak { get; private set; }
        /// <summary>Focus sessions finished since the last long break.</summary>
        public int Round { get; private set; }
        public const int RoundsBeforeLongBreak = 4;
        public bool LongBreak => OnBreak && Round >= RoundsBeforeLongBreak;

        public TimeSpan PhaseLength => TimeSpan.FromMinutes(OnBreak ? BreakMinutes * (LongBreak ? 3 : 1) : FocusMinutes);
        public TimeSpan FocusRemaining { get { var r = PhaseLength - _focus.Elapsed; return r < TimeSpan.Zero ? TimeSpan.Zero : r; } }
        public double FocusProgress => Math.Clamp(_focus.Elapsed.TotalSeconds / PhaseLength.TotalSeconds, 0, 1);
        public bool FocusActive => _focus.Active;

        public void StartPhase() { _focus.Reset(); _focus.Start(); }

        /// <summary>Back to the start of a focus session. A second press also forgets the rounds.</summary>
        public void ResetFocus()
        {
            if (!_focus.Active && !OnBreak) Round = 0;
            else if (OnBreak && LongBreak) Round = 0;
            _focus.Reset();
            OnBreak = false;
        }

        /// <summary>True exactly once when a phase ends. OnBreak then says what comes next.</summary>
        public bool CheckFocusFinished()
        {
            if (!_focus.Running || FocusRemaining > TimeSpan.Zero) return false;
            _focus.Reset();
            if (OnBreak) { if (LongBreak) Round = 0; OnBreak = false; }
            else { Round++; OnBreak = true; }
            return true;
        }

        public void StartCountdown(TimeSpan duration) { _countdown.Reset(); Duration = duration; _countdown.Start(); }

        /// <summary>True exactly once when a countdown reaches zero.</summary>
        public bool CheckFinished()
        {
            if (!_countdown.Running || Remaining > TimeSpan.Zero) return false;
            _countdown.Reset();
            return true;
        }

        public void SetAlarm()
        {
            var now = DateTime.Now;
            var at = now.Date + AlarmTime;
            if (at <= now) at = at.AddDays(1);
            AlarmAt = at;
        }
        public void CancelAlarm() => AlarmAt = null;

        /// <summary>Puts back an alarm saved before the island last closed.</summary>
        public void RestoreAlarm(DateTime? at, TimeSpan time) { AlarmAt = at; AlarmTime = time; }

        public bool CheckAlarm()
        {
            if (AlarmAt is not DateTime at || DateTime.Now < at) return false;
            AlarmAt = null;
            return true;
        }
    }
}
