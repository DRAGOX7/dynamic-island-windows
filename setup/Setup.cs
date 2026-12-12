// The installer, and without the island packed inside it, the uninstaller.
// Built with the C# 5 compiler and the .NET Framework 4.8 that are part of every Windows 10 and 11, so it runs anywhere
// without anything being installed first. The island brings its own, newer .NET.
//
//   DynamicIslandSetup.exe            asks, then installs or updates
//   DynamicIslandSetup.exe /quiet     the same without a window    /startup or /nostartup   start with Windows or not
//   Uninstall.exe [/quiet] [/data]    removes it                    /data   also the notes, to-dos and settings
//
// Everything is for the current user only, so Windows doesn't ask for an administrator.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Microsoft.Win32;
using Path = System.IO.Path;

[assembly: AssemblyTitle("Dynamic Island Setup")]
[assembly: AssemblyProduct("Dynamic Island for Windows")]

/// <summary>A problem to show as it is, in words that help.</summary>
class Trouble : Exception { public Trouble(string text) : base(text) { } public Trouble(string text, Exception why) : base(text, why) { } }

static class Place
{
    // Tests put everything in a folder and a registry key of their own.
    static readonly string Test = Environment.GetEnvironmentVariable("DI_SETUP_TEST");
    static string Known(Environment.SpecialFolder f, string name) { return string.IsNullOrEmpty(Test) ? Environment.GetFolderPath(f) : Path.Combine(Test, name); }

    public static bool Testing { get { return !string.IsNullOrEmpty(Test); } }
    public static readonly string Programs = Path.Combine(Known(Environment.SpecialFolder.LocalApplicationData, "Local"), "Programs");
    public static readonly string App = Path.Combine(Programs, "Dynamic Island");
    public static readonly string Exe = Path.Combine(App, "DynamicIsland.exe");
    public static readonly string Data = Path.Combine(Known(Environment.SpecialFolder.ApplicationData, "Roaming"), "DynamicIsland");
    public static readonly string Shortcut = Path.Combine(Known(Environment.SpecialFolder.Programs, "Start"), "Dynamic Island.lnk");
    static readonly string Root = Testing ? @"Software\DynamicIslandSetupTest\" : @"Software\Microsoft\Windows\CurrentVersion\";
    public static readonly string Run = Root + "Run", Approved = Root + @"Explorer\StartupApproved\Run", Entry = Root + @"Uninstall\DynamicIsland";
}

static class Work
{
    public const string Name = "DynamicIsland"; // in the registry, as the app itself writes it

    public static Stream Packed(string name) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(name); }
    public static bool IsInstaller { get { return Packed("island.zip") != null; } }
    public static string Version { get { using (var r = new StreamReader(Packed("version.txt"))) return r.ReadToEnd().Trim(); } }

    public static string InstalledVersion
    {
        get { using (var k = Registry.CurrentUser.OpenSubKey(Place.Entry)) return File.Exists(Place.Exe) && k != null ? k.GetValue("DisplayVersion") as string : null; }
    }

    /// <summary>Null when nothing says it should or shouldn't.</summary>
    public static bool? StartsWithWindows
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Place.Run))
            using (var a = Registry.CurrentUser.OpenSubKey(Place.Approved))
            {
                if (k == null || k.GetValue(Name) == null) return InstalledVersion != null ? false : (bool?)null;
                var b = a == null ? null : a.GetValue(Name) as byte[]; // Task Manager's own switch
                return !(b != null && b.Length > 0 && (b[0] & 1) == 1);
            }
        }
    }

    // ------------------------------------------------------------------ install

    public static void Install(bool startup, Action<double> progress)
    {
        int build; int.TryParse(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", "0") as string, out build);
        if (!Environment.Is64BitOperatingSystem || build < 19041) throw new Trouble("Dynamic Island needs a 64-bit Windows 10, version 2004 or later.");
        CheckWhole();

        string fresh = Place.App + ".new", old = Place.App + ".old";
        long size;
        try
        {
            Directory.CreateDirectory(Place.Programs);
            Remove(fresh);
            using (var zip = new ZipArchive(Packed("island.zip"), ZipArchiveMode.Read))
            {
                size = zip.Entries.Sum(e => e.Length);
                var drive = new DriveInfo(Path.GetPathRoot(Place.Programs));
                if (drive.AvailableFreeSpace < size + 50L * 1024 * 1024) throw new Trouble("There isn't enough space on " + drive.Name + " It needs " + (size * 2 >> 20) + " MB.");
                long done = 0;
                foreach (var e in zip.Entries)
                {
                    string to = Path.GetFullPath(Path.Combine(fresh, e.FullName));
                    if (!to.StartsWith(fresh + "\\", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(e.FullName);
                    if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(to); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    using (var from = e.Open()) using (var f = File.Create(to)) from.CopyTo(f);
                    done += e.Length; progress(.9 * done / size);
                }
            }
        }
        catch (Trouble) { Quietly(() => Remove(fresh)); throw; }
        catch (Exception ex) { Quietly(() => Remove(fresh)); throw new Trouble("The files couldn't be written. Nothing was changed.", ex); }

        // The new one is complete on the disk. Only now the old one stops, and the two change places.
        StopIsland();
        bool had = Directory.Exists(Place.App);
        try
        {
            Quietly(() => Remove(old));
            if (had) Patiently(() => Directory.Move(Place.App, old));
            try { Patiently(() => Directory.Move(fresh, Place.App)); }
            catch { if (had) Patiently(() => Directory.Move(old, Place.App)); throw; }
        }
        catch (Exception ex)
        {
            Quietly(() => Remove(fresh));
            if (File.Exists(Place.Exe)) Quietly(Start); // back to what was there
            throw new Trouble("Another program is using the island's files. Close it or restart the PC, then try again. Nothing was changed.", ex);
        }
        Quietly(() => Remove(old));
        progress(.95);

        Shortcuts.Make(Place.Shortcut, Place.Exe, "Music, files, timers and more at the top of your screen");
        SetStartup(startup);
        using (var k = Registry.CurrentUser.CreateSubKey(Place.Entry))
        {
            string un = Path.Combine(Place.App, "Uninstall.exe");
            k.SetValue("DisplayName", "Dynamic Island"); k.SetValue("DisplayVersion", Version); k.SetValue("DisplayIcon", Place.Exe); k.SetValue("InstallLocation", Place.App);
            k.SetValue("UninstallString", "\"" + un + "\""); k.SetValue("QuietUninstallString", "\"" + un + "\" /quiet"); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            k.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        Start();
        progress(1);
    }

    /// <summary>A download that broke off half way must not become half an island.</summary>
    static void CheckWhole()
    {
        using (var z = Packed("island.zip")) using (var h = new StreamReader(Packed("island.sha256"))) using (var sha = SHA256.Create())
            if (BitConverter.ToString(sha.ComputeHash(z)).Replace("-", "") != h.ReadToEnd().Trim()) throw new Trouble("This installer is damaged. Download it again.");
    }

    static void SetStartup(bool on)
    {
        using (var k = Registry.CurrentUser.CreateSubKey(Place.Run)) if (on) k.SetValue(Name, "\"" + Place.Exe + "\""); else k.DeleteValue(Name, false);
        using (var a = Registry.CurrentUser.OpenSubKey(Place.Approved, true)) if (a != null) a.DeleteValue(Name, false);
    }

    static void Start()
    {
        if (Place.Testing) return; // a test starts it itself
        Process.Start(new ProcessStartInfo(Place.Exe) { UseShellExecute = false, WorkingDirectory = Place.App });
    }

    // ------------------------------------------------------------------ uninstall

    public static void Uninstall(bool data)
    {
        StopIsland();
        // It knows what it wrote into Claude Code's and Codex' settings, so it takes that out itself.
        if (File.Exists(Place.Exe)) Quietly(() => { using (var p = Process.Start(new ProcessStartInfo(Place.Exe, "--disconnect-all") { UseShellExecute = false })) if (!p.WaitForExit(20000)) p.Kill(); });
        try { if (Directory.Exists(Place.App)) Patiently(() => Remove(Place.App)); }
        catch (Exception ex) { throw new Trouble("Some files are in use. Restart the PC, then remove it again.", ex); }
        Quietly(() => File.Delete(Place.Shortcut));
        using (var k = Registry.CurrentUser.OpenSubKey(Place.Run, true)) if (k != null) k.DeleteValue(Name, false);
        using (var a = Registry.CurrentUser.OpenSubKey(Place.Approved, true)) if (a != null) a.DeleteValue(Name, false);
        Registry.CurrentUser.DeleteSubKeyTree(Place.Entry, false);
        if (data) try { Remove(Place.Data); } catch (Exception ex) { throw new Trouble("It is removed, but some of its notes and settings are in use and are still there.", ex); }
    }

    /// <summary>A program can't delete itself, so a copy outside the folder does the work.</summary>
    public static bool HandOver(string[] args)
    {
        string me = Assembly.GetExecutingAssembly().Location;
        if (!me.StartsWith(Place.App + "\\", StringComparison.OrdinalIgnoreCase)) return false;
        string dir = Path.Combine(Path.GetTempPath(), "DynamicIsland-uninstall"); Directory.CreateDirectory(dir);
        foreach (var left in Directory.GetFiles(dir)) Quietly(() => File.Delete(left));
        string copy = Path.Combine(dir, "Uninstall.exe");
        try { File.Copy(me, copy, true); } catch (IOException) { copy = Path.Combine(dir, "Uninstall " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe"); File.Copy(me, copy); }
        using (var p = Process.Start(new ProcessStartInfo(copy, string.Join(" ", args)) { UseShellExecute = false, WorkingDirectory = dir }))
            if (args.Contains("/quiet"))
            {
                // Whoever asked wants the result, so wait for it, but out of the way: Windows lets a running program be moved, not deleted.
                Environment.CurrentDirectory = dir;
                try { File.Move(me, Path.Combine(dir, "Waiting " + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe")); } catch (Exception) { return true; }
                p.WaitForExit(); Environment.ExitCode = p.ExitCode;
            }
        return true;
    }

    // ------------------------------------------------------------------ help

    /// <summary>Asks it to quit, which saves a note that is being typed. Versions from before the installer don't listen, so they are stopped.</summary>
    static void StopIsland()
    {
        int session = Process.GetCurrentProcess().SessionId;
        var running = Process.GetProcessesByName("DynamicIsland").Where(p => p.SessionId == session).ToList();
        if (running.Count == 0) return;
        try { using (var e = EventWaitHandle.OpenExisting("DynamicIslandForWindows.Quit")) e.Set(); Wait(running, 8000); } catch (WaitHandleCannotBeOpenedException) { Thread.Sleep(1200); }
        foreach (var p in running) Quietly(() => { if (!p.HasExited) { p.Kill(); p.WaitForExit(5000); } });
    }

    static void Wait(List<Process> all, int ms) { var t = Stopwatch.StartNew(); foreach (var p in all) p.WaitForExit(Math.Max(1, ms - (int)t.ElapsedMilliseconds)); }
    static void Remove(string dir) { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    static void Quietly(Action a) { try { a(); } catch { } }

    /// <summary>Virus scanners like to hold new files for a moment.</summary>
    static void Patiently(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (Exception ex) { if (i == 12 || !(ex is IOException || ex is UnauthorizedAccessException)) throw; Thread.Sleep(300); } }
}

static class Shortcuts
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath(IntPtr a, int b, IntPtr c, int d); void GetIDList(out IntPtr a); void SetIDList(IntPtr a); void GetDescription(IntPtr a, int b);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string a); void GetWorkingDirectory(IntPtr a, int b); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string a);
        void GetArguments(IntPtr a, int b); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a); void GetHotkey(out short a); void SetHotkey(short a);
        void GetShowCmd(out int a); void SetShowCmd(int a); void GetIconLocation(IntPtr a, int b, out int c); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string a, int b);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string a, int b); void Resolve(IntPtr a, int b); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string a);
    }

    public static void Make(string file, string target, string about)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var l = (IShellLinkW)new ShellLink(); l.SetPath(target); l.SetWorkingDirectory(Path.GetDirectoryName(target)); l.SetDescription(about);
        ((IPersistFile)l).Save(file, true);
    }
}

/// <summary>A black card with the island at its top edge, where it also tells how far it is.</summary>
class Card : Window
{
    readonly Border _island = new Border { Background = Brushes.Black, CornerRadius = new CornerRadius(0, 0, 18, 18), Height = 34, Width = 150, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top };
    readonly Border _bar = new Border { Background = Brushes.White, CornerRadius = new CornerRadius(2), Height = 4, HorizontalAlignment = HorizontalAlignment.Left, Width = 0 };
    readonly Grid _track;
    readonly TextBlock _title = new TextBlock { FontSize = 25, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
    readonly TextBlock _text = new TextBlock { FontSize = 14, Foreground = Grey(0xB4), TextWrapping = TextWrapping.Wrap, LineHeight = 20 };
    readonly CheckBox _check = new CheckBox { Margin = new Thickness(0, 18, 0, 0) };
    readonly Button _go, _no;
    bool _busy, _done;

    static Brush Grey(byte v) { return new SolidColorBrush(Color.FromRgb(v, v, v)); }

    public Card()
    {
        bool install = Work.IsInstaller; string was = install ? Work.InstalledVersion : null;
        Title = install ? "Dynamic Island Setup" : "Remove Dynamic Island";
        Width = 460; Height = 388; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); Foreground = Brushes.White; UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);

        var sky = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, .6) };
        sky.GradientStops.Add(new GradientStop(Color.FromRgb(42, 59, 208), 0)); sky.GradientStops.Add(new GradientStop(Color.FromRgb(210, 58, 140), .55)); sky.GradientStops.Add(new GradientStop(Color.FromRgb(255, 122, 61), 1));
        _track = new Grid { Width = 190, Height = 4, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
        _track.Children.Add(new Border { Background = Grey(0x3A), CornerRadius = new CornerRadius(2) }); _track.Children.Add(_bar); _island.Child = _track;
        var picture = new Grid { Height = 118 }; picture.Children.Add(new Border { Background = sky, CornerRadius = new CornerRadius(22, 22, 0, 0) }); picture.Children.Add(_island);

        _title.FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
        _go = Pill(Brushes.White, Brushes.Black); _no = Pill(Grey(0x2A), Brushes.White); _no.Content = "Cancel"; _no.Margin = new Thickness(0, 0, 8, 0); _no.IsCancel = true; _go.IsDefault = install;
        _check.Template = Switch(); _check.Foreground = Brushes.White; _check.FontSize = 14; _check.Cursor = Cursors.Hand; _check.FocusVisualStyle = null;
        if (install)
        {
            _title.Text = was == null ? "Install Dynamic Island" : was == Work.Version ? "Install it again" : "Update to " + Work.Version;
            _text.Text = was == null ? "Music, files, timers and more at the top of your screen. It's only for you on this PC, and needs no administrator." : "Your notes, to-dos and settings stay as they are.";
            _check.Content = "Start with Windows"; _check.IsChecked = Work.StartsWithWindows ?? true; _go.Content = was == null || was == Work.Version ? "Install" : "Update";
        }
        else
        {
            _title.Text = "Remove Dynamic Island?"; _text.Text = "Its connections to Claude Code and Codex are removed too. Your notes, to-dos and settings stay on this PC, in case you come back.";
            _check.Content = "Delete those as well. This can't be undone"; _go.Content = "Remove";
        }
        _go.Click += delegate { if (_done) Close(); else Begin(); }; _no.Click += delegate { Close(); };

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom }; buttons.Children.Add(_no); buttons.Children.Add(_go);
        var words = new StackPanel(); words.Children.Add(_title); words.Children.Add(_text); words.Children.Add(_check);
        var body = new Grid { Margin = new Thickness(28, 22, 28, 24) }; body.Children.Add(words); body.Children.Add(buttons);
        var all = new DockPanel(); DockPanel.SetDock(picture, Dock.Top); all.Children.Add(picture); all.Children.Add(body);
        Content = new Border { Background = Grey(0x12), CornerRadius = new CornerRadius(22), BorderBrush = Grey(0x33), BorderThickness = new Thickness(1), Child = all, Margin = new Thickness(0) };
        MouseLeftButtonDown += delegate { try { DragMove(); } catch (InvalidOperationException) { } };
        Closing += (s, e) => e.Cancel = _busy;
        Loaded += delegate { (install ? _go : _no).Focus(); };
    }

    void Begin()
    {
        bool install = Work.IsInstaller, tick = _check.IsChecked == true; _busy = true; _go.IsEnabled = _no.IsEnabled = _check.IsEnabled = false;
        _track.Visibility = Visibility.Visible; Grow(250, 40);
        _title.Text = install ? "Installing" : "Removing"; _text.Text = install ? "This takes a few seconds." : "One moment."; _check.Visibility = Visibility.Collapsed;
        var t = new Thread(() =>
        {
            string wrong = null;
            try { if (install) Work.Install(tick, p => Dispatcher.BeginInvoke(new Action(() => _bar.Width = 190 * p))); else Work.Uninstall(tick); }
            catch (Exception ex) { wrong = ex is Trouble ? ex.Message : "Something went wrong: " + ex.Message; }
            Dispatcher.BeginInvoke(new Action(() => End(install, tick, wrong)));
        });
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }

    void End(bool install, bool tick, string wrong)
    {
        _busy = false; _go.IsEnabled = true; _track.Visibility = Visibility.Collapsed; Grow(150, 34);
        if (wrong != null) { _title.Text = "That didn't work"; _text.Text = wrong; _go.Content = "Try again"; _no.IsEnabled = true; _no.Content = "Close"; return; }
        _done = true; _no.Visibility = Visibility.Collapsed; _go.Content = "Done"; _go.Focus();
        _title.Text = install ? "It's at the top of your screen" : "Dynamic Island is removed";
        _text.Text = install ? "Point at it to open it. You'll also find it in the Start menu." : tick ? "Your notes, to-dos and settings are deleted too." : "Your notes, to-dos and settings are still here if you install it again.";
    }

    void Grow(double w, double h)
    {
        if (!SystemParameters.ClientAreaAnimation) { _island.Width = w; _island.Height = h; return; }
        var ease = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = .35 }; var d = new Duration(TimeSpan.FromMilliseconds(420));
        _island.BeginAnimation(WidthProperty, new DoubleAnimation(w, d) { EasingFunction = ease }); _island.BeginAnimation(HeightProperty, new DoubleAnimation(h, d) { EasingFunction = ease });
    }

    static Button Pill(Brush back, Brush fore)
    {
        var b = new FrameworkElementFactory(typeof(Border), "b"); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(18)); b.SetValue(Border.BackgroundProperty, back); b.SetValue(Border.BorderThicknessProperty, new Thickness(2)); b.SetValue(Border.BorderBrushProperty, Brushes.Transparent);
        var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center); c.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); c.SetValue(MarginProperty, new Thickness(20, 0, 20, 1)); b.AppendChild(c);
        var t = new ControlTemplate(typeof(Button)) { VisualTree = b };
        Add(t, IsMouseOverProperty, true, OpacityProperty, .86, "b"); Add(t, System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, true, OpacityProperty, .65, "b"); Add(t, IsEnabledProperty, false, OpacityProperty, .4, "b");
        Add(t, IsKeyboardFocusedProperty, true, Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0x3B, 0x9B, 0xFF)), "b");
        return new Button { Template = t, Foreground = fore, Height = 38, MinWidth = 96, FontSize = 14, FontWeight = FontWeights.SemiBold, Cursor = Cursors.Hand, FocusVisualStyle = null };
    }

    /// <summary>The same switch as in the island's settings.</summary>
    static ControlTemplate Switch()
    {
        var row = new FrameworkElementFactory(typeof(DockPanel)); row.SetValue(Panel.BackgroundProperty, Brushes.Transparent);
        var track = new FrameworkElementFactory(typeof(Border), "track"); track.SetValue(WidthProperty, 42.0); track.SetValue(HeightProperty, 26.0); track.SetValue(Border.CornerRadiusProperty, new CornerRadius(13)); track.SetValue(Border.BackgroundProperty, Grey(0x3A)); track.SetValue(Border.BorderThicknessProperty, new Thickness(2)); track.SetValue(Border.BorderBrushProperty, Brushes.Transparent); track.SetValue(MarginProperty, new Thickness(0, 0, 12, 0));
        var knob = new FrameworkElementFactory(typeof(Ellipse), "knob"); knob.SetValue(WidthProperty, 18.0); knob.SetValue(HeightProperty, 18.0); knob.SetValue(Shape.FillProperty, Brushes.White); knob.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Left); knob.SetValue(MarginProperty, new Thickness(2, 0, 2, 0)); track.AppendChild(knob); row.AppendChild(track);
        var c = new FrameworkElementFactory(typeof(ContentPresenter)); c.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); row.AppendChild(c);
        var t = new ControlTemplate(typeof(CheckBox)) { VisualTree = row };
        Add(t, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true, Border.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58)), "track"); Add(t, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true, HorizontalAlignmentProperty, HorizontalAlignment.Right, "knob");
        Add(t, IsKeyboardFocusedProperty, true, Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(0x3B, 0x9B, 0xFF)), "track");
        return t;
    }

    static void Add(ControlTemplate t, DependencyProperty when, object value, DependencyProperty set, object to, string on) { var g = new Trigger { Property = when, Value = value }; g.Setters.Add(new Setter(set, to, on)); t.Triggers.Add(g); }
}

static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        args = args.Select(a => a.ToLowerInvariant()).ToArray();
        bool quiet = args.Contains("/quiet"), install = Work.IsInstaller;
        if (!install && Work.HandOver(args)) return Environment.ExitCode;
        bool first; using (new Mutex(true, "DynamicIslandForWindows.Setup", out first))
        {
            if (!first) return 2;
            if (quiet)
                try { if (install) Work.Install(args.Contains("/startup") || !args.Contains("/nostartup") && (Work.StartsWithWindows ?? false), p => { }); else Work.Uninstall(args.Contains("/data")); return 0; }
                catch (Exception ex) { Console.Error.WriteLine(ex.Message); if (Place.Testing) File.WriteAllText(Path.Combine(Environment.GetEnvironmentVariable("DI_SETUP_TEST"), "error.txt"), ex.Message); return 1; }
            var app = new Application(); var card = new Card();
            string shot = Place.Testing ? Environment.GetEnvironmentVariable("DI_SETUP_SHOW") : null; if (shot != null) { SetupTest.Run(card, shot); return 0; }
            app.Run(card); return 0;
        }
    }
}

/// <summary>Only with DI_SETUP_TEST: takes pictures of the card without showing it, and presses its button.</summary>
static class SetupTest
{
    public static void Run(Card card, string file)
    {
        card.Left = -3000; card.WindowStartupLocation = WindowStartupLocation.Manual; card.ShowActivated = false; card.ShowInTaskbar = false; card.Show(); Pump(400); Save(card, file + "-1.png");
        ((Button)typeof(Card).GetField("_go", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(card)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Pump(700); Save(card, file + "-2.png");
        var busy = typeof(Card).GetField("_busy", BindingFlags.NonPublic | BindingFlags.Instance); for (int i = 0; i < 600 && (bool)busy.GetValue(card); i++) Pump(100); Pump(700); Save(card, file + "-3.png"); card.Close();
    }
    static void Pump(int ms) { var f = new System.Windows.Threading.DispatcherFrame(); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += delegate { t.Stop(); f.Continue = false; }; t.Start(); System.Windows.Threading.Dispatcher.PushFrame(f); }
    static void Save(Window w, string file)
    {
        var b = new System.Windows.Media.Imaging.RenderTargetBitmap((int)w.ActualWidth * 2, (int)w.ActualHeight * 2, 192, 192, PixelFormats.Pbgra32); b.Render((Visual)w.Content);
        var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (var f = File.Create(file)) e.Save(f);
    }
}
