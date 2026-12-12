using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class App : Application
    {
        Mutex _single;
        MainWindow _island;

        protected override void OnStartup(StartupEventArgs e)
        {
            // Scriptable: DynamicIsland.exe --connect-claude | --disconnect-claude (exit code 0 = ok)
            if (e.Args.Length > 0 && e.Args[0] is "--connect-claude" or "--disconnect-claude")
            {
                string err = e.Args[0] == "--connect-claude" ? ClaudeHooks.Install() : ClaudeHooks.Uninstall();
                if (err != null) Log(new Exception(err));
                Shutdown(err == null ? 0 : 1);
                return;
            }

            // The uninstaller calls this: nothing of ours stays behind in Claude Code's, Codex' or Windows' own settings.
            if (e.Args.Length > 0 && e.Args[0] == "--disconnect-all")
            {
                string err = (ClaudeHooks.IsInstalled() ? ClaudeHooks.Uninstall() : null) ?? (CodexHooks.IsInstalled() ? CodexHooks.Uninstall() : null);
                if (err != null) Log(new Exception(err));
                WindowsPopups.Apply(Settings.Load(), running: false);
                Shutdown(err == null ? 0 : 1);
                return;
            }

            _single = new Mutex(true, "DynamicIslandForWindows.SingleInstance", out bool first);
            // Clicked in the Start menu while it already runs: open the one that is there.
            if (!first) { Signal("Open"); Shutdown(); return; }
            base.OnStartup(e);

            DispatcherUnhandledException += (_, a) => { Log(a.Exception); a.Handled = true; };
            AppDomain.CurrentDomain.UnhandledException += (_, a) => Log(a.ExceptionObject as Exception);

            var settings = Settings.Load();

            // A Direct3D device costs ~140 MB of driver memory on many GPUs. The island is small,
            // so software rendering is just as smooth at a fraction of the memory.
            bool gpu = settings.GpuRendering || Environment.GetEnvironmentVariable("DI_GPU") == "1";
            if (!gpu) RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            _island = new MainWindow(settings);
            _island.Show();
            Listen("Open", _island.OpenFromOutside);
            Listen("Quit", Quit); // the installer asks for this before it replaces or removes the files

            if (Environment.GetEnvironmentVariable("DI_MEMDIAG") == "1")
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
                t.Tick += (_, _) => { t.Stop(); DumpMemory(); };
                t.Start();
            }
        }

        protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
        {
            base.OnSessionEnding(e);
            _island?.LetPopupsBack();
        }

        static EventWaitHandle Event(string name) => new(false, EventResetMode.AutoReset, "DynamicIslandForWindows." + name);

        static void Signal(string name) { try { using var e = Event(name); e.Set(); } catch { } }

        void Listen(string name, Action act)
        {
            try { ThreadPool.RegisterWaitForSingleObject(Event(name), (_, _) => Dispatcher.BeginInvoke(act), null, Timeout.Infinite, false); }
            catch (Exception ex) { Log(ex); }
        }

        public void Quit()
        {
            _island?.Shutdown();
            Shutdown();
        }

        static void DumpMemory()
        {
            var p = System.Diagnostics.Process.GetCurrentProcess();
            var gc = GC.GetGCMemoryInfo();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"private={p.PrivateMemorySize64 >> 20}MB ws={p.WorkingSet64 >> 20}MB");
            sb.AppendLine($"gcHeap={gc.HeapSizeBytes >> 20}MB gcCommitted={gc.TotalCommittedBytes >> 20}MB");
            sb.AppendLine($"assemblies={AppDomain.CurrentDomain.GetAssemblies().Length} threads={p.Threads.Count}");
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name is string n && (n.Contains("Forms") || n.Contains("Drawing")))
                    sb.AppendLine("  still loaded: " + n);
            File.WriteAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland", "mem.txt"), sb.ToString());
        }

        static readonly bool Tracing = Environment.GetEnvironmentVariable("DI_TRACE") == "1";

        internal static void Trace(string msg)
        {
            if (!Tracing) return;
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "trace.log"), $"{DateTime.Now:HH:mm:ss.fff} {msg}\n");
            }
            catch { }
        }

        internal static void Log(Exception ex)
        {
            if (ex == null) return;
            try
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "error.log"), $"[{DateTime.Now:u}] {ex}\n\n");
            }
            catch { }
        }
    }
}
