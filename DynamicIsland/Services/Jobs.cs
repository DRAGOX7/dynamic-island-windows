using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Threading;

namespace DynamicIsland.Services
{
    /// <summary>Something long that is going on: Windows copying, moving or deleting files, an installer, or a script of yours.</summary>
    public sealed class Job
    {
        public string Id { get; init; }
        public string Kind { get; init; } // files, install, script
        public string Title { get; set; }
        public string Detail { get; set; }
        /// <summary>How far it is, 0 to 1; null when it does not say.</summary>
        public double? Fraction { get; set; }
        public DateTime Started { get; init; } = DateTime.Now;
        public DateTime Seen { get; set; } = DateTime.Now;
        public bool Failed { get; set; }
        /// <summary>Its bar has moved since it was found.</summary>
        public bool Moved { get; set; }
    }

    /// <summary>
    /// Watches for long jobs: Windows' own copy window (read with UI Automation, as a screen reader would), installers and other
    /// windows with a progress bar (read from the bar itself), and anything a script reports on http://127.0.0.1:47823/job.
    /// Looks once a second, on a thread of its own; only the window list is read unless such a window is there.
    /// </summary>
    public sealed class JobWatcher : IDisposable
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc f, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

        readonly Dispatcher _ui;
        readonly Dictionary<string, Job> _jobs = new();
        Thread _thread;
        volatile bool _running;

        /// <summary>A job that ended after running a while; whether it got all the way.</summary>
        public event Action<Job, bool> Finished;
        public event Action Changed;

        /// <summary>Only jobs that have been going a moment: a copy that is over at once is not worth showing.</summary>
        public static TimeSpan ShowAfter = TimeSpan.FromSeconds(1.5);

        public JobWatcher(Dispatcher ui) { _ui = ui; }

        // Another app's dialog with a bar counts once the bar moves: some show one that stands still.
        public IReadOnlyList<Job> Jobs => _jobs.Values.Where(j => DateTime.Now - j.Started >= ShowAfter && (j.Kind != "bar" || j.Moved)).OrderBy(j => j.Started).ToList();
        public Job Current => Jobs.FirstOrDefault();

        public void Start()
        {
            if (_running) return;
            _running = true;
            _thread = new Thread(Loop) { IsBackground = true, Name = "Long jobs" };
            _thread.SetApartmentState(ApartmentState.MTA); // UI Automation wants it
            _thread.Start();
        }

        public void Stop()
        {
            _running = false;
            if (_jobs.Keys.Any(k => !k.StartsWith("script:"))) { foreach (var k in _jobs.Keys.Where(k => !k.StartsWith("script:")).ToList()) _jobs.Remove(k); Changed?.Invoke(); }
        }

        public void Dispose() => Stop();

        void Loop()
        {
            uint me = (uint)Environment.ProcessId;
            while (_running)
            {
                List<Job> seen;
                try { seen = Scan(me); } catch (Exception e) { App.Trace("Jobs: " + e.Message); seen = new(); }
                if (!_running) break;
                _ui.BeginInvoke(() => Merge(seen));
                Thread.Sleep(1000);
            }
        }

        // ------------------------------------------------------------------ windows

        static string Class(IntPtr h) { var s = new StringBuilder(64); GetClassName(h, s, 64); return s.ToString(); }
        static string Text(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
        static bool Shown(IntPtr h) => ((long)GetWindowLong(h, -16) & 0x10000000) != 0; // its own flag: a desktop nobody looks at calls every window unseen

        static readonly string[] Installers = { "MsiDialogCloseClass", "MsiDialogNoCloseClass", "TWizardForm", "#32770" };

        List<Job> Scan(uint me)
        {
            var found = new List<(IntPtr h, string cls)>();
            EnumWindows((h, _) =>
            {
                if (!Shown(h)) return true;
                string c = Class(h);
                if (c == "OperationStatusWindow" || Array.IndexOf(Installers, c) >= 0) found.Add((h, c));
                return true;
            }, IntPtr.Zero);
            var jobs = new List<Job>();
            foreach (var (h, c) in found)
            {
                GetWindowThreadProcessId(h, out uint pid);
                if (pid == me) continue;
                var j = c == "OperationStatusWindow" ? ReadCopy(h) : ReadBar(h, c);
                if (j != null) jobs.Add(j);
            }
            return jobs;
        }

        static readonly Regex Percent = new(@"(\d{1,3})\s*%", RegexOptions.Compiled);
        static readonly Regex Verb = new(@"^(Copying|Moving|Deleting|Recycling|Extracting|Compressing|Discarding|Applying|Preparing|Calculating|Restoring|Emptying)\b", RegexOptions.Compiled);

        /// <summary>Windows' copy window: "Copying 3 items from", "45% complete" and "About 2 minutes", by the names it gives them.</summary>
        static Job ReadCopy(IntPtr h)
        {
            var texts = new List<(string id, string name)>();
            string summary = Text(h);
            // a window of plain controls first (cheap), then UI Automation for Windows' own (it draws its own controls)
            EnumChildWindows(h, (c, _) => { if (Shown(c)) texts.Add(("", Text(c))); return true; }, IntPtr.Zero);
            if (!texts.Any(t => Verb.IsMatch(t.name.Trim())))
                try
                {
                    var el = AutomationElement.FromHandle(h);
                    summary = el.Current.Name;
                    foreach (AutomationElement d in el.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)))
                        texts.Add((d.Current.AutomationId, d.Current.Name));
                }
                catch { }
            string start = texts.FirstOrDefault(t => t.id == "eltStartText").name ?? texts.FirstOrDefault(t => Verb.IsMatch(t.name.Trim())).name;
            if (string.IsNullOrWhiteSpace(start)) return null;
            string title = Regex.Replace(start.Trim(), @"\s+(from|to|in)\s*$", "");
            title = Regex.Replace(title, @"\s+(from|to)\s.*$", "");
            var pm = Percent.Match(texts.FirstOrDefault(t => t.id == "eltSummary").name ?? summary ?? "");
            if (!pm.Success) pm = Percent.Match(summary ?? "");
            string left = texts.FirstOrDefault(t => t.id == "eltTimeRemaining").name ?? texts.FirstOrDefault(t => t.name.StartsWith("About ", StringComparison.OrdinalIgnoreCase)).name;
            double? f = pm.Success ? Math.Clamp(int.Parse(pm.Groups[1].Value) / 100.0, 0, 1) : null;
            return new Job { Id = "win:" + h, Kind = "files", Title = title, Fraction = f, Detail = Detail(f, left) };
        }

        /// <summary>An installer, or any dialog with a progress bar showing: the bar says how far it is.</summary>
        static Job ReadBar(IntPtr h, string cls)
        {
            IntPtr bar = IntPtr.Zero;
            EnumChildWindows(h, (c, _) => { if (bar == IntPtr.Zero && Shown(c) && Class(c).Contains("progress", StringComparison.OrdinalIgnoreCase)) bar = c; return true; }, IntPtr.Zero);
            if (bar == IntPtr.Zero) return null; // a page with no bar: it waits for you, nothing is going on
            string title = Text(h).Trim();
            if (title.Length == 0) return null;
            double? f = null;
            bool marquee = ((long)GetWindowLong(bar, -16) & 0x08) != 0;
            // PBM_GETRANGE: a true wParam asks for the low end, false for the high end
            if (!marquee && SendMessageTimeout(bar, 0x407, (IntPtr)1, IntPtr.Zero, 2, 200, out var lo) != IntPtr.Zero &&
                SendMessageTimeout(bar, 0x407, IntPtr.Zero, IntPtr.Zero, 2, 200, out var hi) != IntPtr.Zero &&
                SendMessageTimeout(bar, 0x408, IntPtr.Zero, IntPtr.Zero, 2, 200, out var pos) != IntPtr.Zero && (long)hi > (long)lo)
                f = Math.Clamp(((long)pos - (long)lo) / (double)((long)hi - (long)lo), 0, 1);
            bool setup = cls != "#32770" || Regex.IsMatch(title, @"setup|install", RegexOptions.IgnoreCase);
            return new Job { Id = "win:" + h, Kind = setup ? "install" : "bar", Title = title, Fraction = f, Detail = Detail(f, null) };
        }

        static string Detail(double? f, string left)
        {
            string time = string.IsNullOrWhiteSpace(left) || left.StartsWith("Calculat", StringComparison.OrdinalIgnoreCase) ? null
                : char.ToLowerInvariant(left.Trim()[0]) + left.Trim()[1..] + " left";
            string pct = f is double v ? $"{Math.Round(v * 100)}%" : null;
            return string.Join(" · ", new[] { pct, time }.Where(s => s != null));
        }

        // ------------------------------------------------------------------ keeping the list

        void Merge(List<Job> seen)
        {
            if (!_running) return;
            bool changed = false;
            foreach (var s in seen)
            {
                if (_jobs.TryGetValue(s.Id, out var j))
                {
                    if (j.Fraction != s.Fraction) j.Moved = true;
                    if (j.Title != s.Title || j.Fraction != s.Fraction || j.Detail != s.Detail) { j.Title = s.Title; j.Fraction = s.Fraction; j.Detail = s.Detail; changed = true; }
                    j.Seen = DateTime.Now;
                }
                else { _jobs[s.Id] = s; changed = true; }
            }
            foreach (var j in _jobs.Values.Where(j => j.Id.StartsWith("win:") && !seen.Any(s => s.Id == j.Id)).ToList())
            {
                _jobs.Remove(j.Id);
                changed = true;
                if (DateTime.Now - j.Started >= ShowAfter && (j.Kind != "bar" || j.Moved)) Finished?.Invoke(j, j.Fraction is null or >= 0.97);
            }
            // a script that stopped reporting is over
            foreach (var j in _jobs.Values.Where(j => j.Id.StartsWith("script:") && DateTime.Now - j.Seen > TimeSpan.FromMinutes(2)).ToList()) { _jobs.Remove(j.Id); changed = true; }
            if (changed || _jobs.Values.Any(j => DateTime.Now - j.Started < ShowAfter + TimeSpan.FromSeconds(1.2))) Changed?.Invoke();
        }

        /// <summary>From a script: {"id": "build", "title": "Building", "progress": 0.4, "detail": "...", "state": "running" | "done" | "failed"}.</summary>
        public void Report(string id, string title, double? progress, string detail, string state)
        {
            id = "script:" + (string.IsNullOrWhiteSpace(id) ? title ?? "job" : id);
            if (state is "done" or "failed")
            {
                if (_jobs.Remove(id, out var j)) { j.Failed = state == "failed"; if (title != null) j.Title = title; Changed?.Invoke(); Finished?.Invoke(j, state == "done"); }
                return;
            }
            if (!_jobs.TryGetValue(id, out var job)) _jobs[id] = job = new Job { Id = id, Kind = "script", Started = DateTime.Now - ShowAfter }; // it asked to be seen
            job.Title = string.IsNullOrWhiteSpace(title) ? job.Title ?? "Working" : title.Trim();
            job.Fraction = progress is double p ? Math.Clamp(p > 1 ? p / 100 : p, 0, 1) : null;
            job.Detail = string.IsNullOrWhiteSpace(detail) ? Detail(job.Fraction, null) : detail.Trim();
            job.Seen = DateTime.Now;
            Changed?.Invoke();
        }
    }
}
