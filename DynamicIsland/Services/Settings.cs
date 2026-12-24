using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DynamicIsland.Services
{
    public sealed class TodoItem
    {
        DateTime? _remindAt, _snoozedTo;

        public string Text { get; set; } = "";
        public bool Done { get; set; }
        /// <summary>When to remind you, in plain clock time. Null: no reminder.</summary>
        public DateTime? RemindAt { get => _remindAt; set => _remindAt = Clock(value); }
        /// <summary>"day", "weekdays", "week", or null for once.</summary>
        public string Repeat { get; set; }
        /// <summary>You asked to be told later. RemindAt keeps the real time, so a repeating one stays on its hour.</summary>
        public DateTime? SnoozedTo { get => _snoozedTo; set => _snoozedTo = Clock(value); }
        /// <summary>The notice for RemindAt has been shown.</summary>
        public bool Told { get; set; }

        [JsonIgnore] public DateTime? Due => SnoozedTo ?? RemindAt;

        public void Remind(DateTime? at, string repeat = null) { RemindAt = at; Repeat = at == null ? null : repeat; SnoozedTo = null; Told = false; }

        // Unspecified kind = plain clock time: 9:00 stays 9:00 even if the time zone changes.
        static DateTime? Clock(DateTime? t) => t is DateTime at ? DateTime.SpecifyKind(at, DateTimeKind.Unspecified) : null;
    }

    /// <summary>An app, file, folder or link on the Controls tab.</summary>
    public sealed class ShortcutItem
    {
        public string Name { get; set; } = "";
        public string Target { get; set; } = "";
    }

    /// <summary>A keyboard shortcut for one of the island's actions. Mods and Key are what RegisterHotKey takes.</summary>
    public sealed class HotkeyItem
    {
        public string Action { get; set; } = "";
        public uint Mods { get; set; }
        public uint Key { get; set; }
    }

    public sealed class Settings
    {
        public bool Floating { get; set; }          // false = notch glued to the top edge, true = iPhone-style floating pill
        public bool Lyrics { get; set; } = true;
        public bool Hud { get; set; } = true;
        public bool HideInFullscreen { get; set; } = true;
        public bool HoverToOpen { get; set; } = true;
        public bool Weather { get; set; } = true;
        public bool Fahrenheit { get; set; }
        /// <summary>Off by default: hardware rendering costs ~140 MB of GPU-driver memory for no visible gain.</summary>
        public bool GpuRendering { get; set; }
        public string TranslateTarget { get; set; }
        /// <summary>Fade and let clicks through when the pointer is over the island and an app is underneath; open from the top edge.</summary>
        public bool GhostOverApps { get; set; } = true;
        /// <summary>Over windows the closed island is only a line. Counts while GhostOverApps is on.</summary>
        public bool ThinLine { get; set; } = true;
        /// <summary>Reserve a strip at the top so maximized windows start below the island.</summary>
        public bool ReserveTop { get; set; }
        public List<string> Shelf { get; set; } = new();
        /// <summary>The alarm that is set, in local clock time, so it survives a restart. Null when none is set.</summary>
        public DateTime? AlarmAt { get; set; }
        /// <summary>The time last picked on the Alarm page, set or not.</summary>
        public TimeSpan AlarmTime { get; set; } = new(7, 0, 0);

        /// <summary>Running and paused countdowns, so they survive a restart too.</summary>
        public List<Countdown> Timers { get; set; } = new();

        public string Notes { get; set; } = "";
        public List<TodoItem> Todos { get; set; } = new();
        public List<ShortcutItem> Shortcuts { get; set; } = new();
        /// <summary>Names of the tab buttons that are switched off.</summary>
        public List<string> HiddenTabs { get; set; } = new();
        /// <summary>Show the current lyric on the closed island. Off by default: it makes the island wider.</summary>
        public bool LyricsInPill { get; set; }
        public bool ShowDownloads { get; set; } = true;
        /// <summary>Copies, installers and your scripts' jobs on the island.</summary>
        public bool ShowJobs { get; set; } = true;
        public bool ShowDevices { get; set; } = true;
        /// <summary>Short notices when the keyboard's language, Caps Lock or the internet connection changes.</summary>
        public bool ShowLanguage { get; set; } = true;
        public bool ShowCapsLock { get; set; } = true;
        public bool ShowInternet { get; set; } = true;
        public int FocusMinutes { get; set; } = 25;
        public int BreakMinutes { get; set; } = 5;
        /// <summary>Focus sessions finished on FocusDay.</summary>
        public int FocusCount { get; set; }
        public DateTime FocusDay { get; set; }

        // ---------- make it yours ----------

        /// <summary>The big clock: its font (classic, tall, wide, serif, mono, stencil, hand), thickness (0 light to 3 bold) and colour (null is white).</summary>
        public string ClockFont { get; set; } = "classic";
        public int ClockWeight { get; set; }
        public string ClockColor { get; set; }

        /// <summary>The music visualizer: bars, spectrum or wave beside the song; a spectrum under the cover; the cover moving with the beat.</summary>
        public string VisualizerStyle { get; set; } = "bars";
        public bool VisualizerUnderCover { get; set; } = true;
        public bool CoverPulse { get; set; } = true;

        /// <summary>What sits beside the music: calendar, clock, weather, due or prayer.</summary>
        public string HomeSide { get; set; } = "calendar";
        /// <summary>Widgets on the Widgets tab, in order.</summary>
        public List<string> Widgets { get; set; } = new() { "weather", "pc", "mirror" };
        /// <summary>Tab button names in the order you dragged them. Ones that are missing keep their usual place at the end.</summary>
        public List<string> TabOrder { get; set; } = new();
        /// <summary>Tiles on the Controls tab, in order.</summary>
        public List<string> Tiles { get; set; } = new() { "wifi", "bluetooth", "mic", "dark", "awake", "ocr", "colour", "shot" };
        public List<HotkeyItem> Hotkeys { get; set; } = new() { new() { Action = "open", Mods = 3 /* Ctrl+Alt */, Key = 0x49 /* I */ } };
        /// <summary>What the mouse wheel does over the closed island: volume, brightness, tracks or none.</summary>
        public string WheelDoes { get; set; } = "volume";
        /// <summary>Action ids for the other two mouse buttons on the closed island.</summary>
        public string MiddleClick { get; set; } = "playpause";
        public string RightClick { get; set; } = "settings";
        public int HoverDelay { get; set; } = 130;
        public int CloseDelay { get; set; } = 320;

        /// <summary>What the island is made of: black, suit or ink.</summary>
        public string Look { get; set; } = "black";
        /// <summary>A soft light behind the song, in the colours of the cover.</summary>
        public bool MusicGlow { get; set; } = true;
        /// <summary>"#RRGGBB", or null to take the music's colour from its cover.</summary>
        public string Accent { get; set; }
        /// <summary>0 slim, 1 normal, 2 large.</summary>
        public int ClosedSize { get; set; } = 1;
        /// <summary>0 lively springs, 1 smooth, 2 still.</summary>
        public int Motion { get; set; }
        /// <summary>What an island with nothing going on shows: nothing, clock, battery or event.</summary>
        public string IdleShows { get; set; } = "nothing";
        /// <summary>Device name of the display to sit on. Empty: the main one.</summary>
        public string Display { get; set; } = "";
        /// <summary>Leave the island out of screenshots, recordings and screen sharing.</summary>
        public bool HideFromCapture { get; set; }

        public bool ShowTrackChange { get; set; } = true;
        public bool ShowCharger { get; set; } = true;
        /// <summary>The first low battery alert, in percent (then 10 and 5); 0 for none.</summary>
        public int LowBatteryAt { get; set; } = 20;
        /// <summary>Say which app is using the microphone or camera.</summary>
        public bool ShowPrivacy { get; set; } = true;
        /// <summary>A second bubble beside the island when two things are going on.</summary>
        public bool TwoAtOnce { get; set; } = true;
        /// <summary>What gets the island when several things are going on: "auto" (timer, agent, music), "agent" or "music".</summary>
        public string InFront { get; set; } = "auto";
        /// <summary>Minutes of work between reminders to look away. 0: off.</summary>
        public int BreakEvery { get; set; }
        /// <summary>A short chime with a to-do reminder.</summary>
        public bool ReminderSound { get; set; } = true;
        /// <summary>How long "later" is on a reminder.</summary>
        public int SnoozeMinutes { get; set; } = 10;

        /// <summary>The private calendar link, encrypted for this Windows user.</summary>
        public string CalendarLink { get; set; }
        /// <summary>Minutes before a meeting to say so. 0: never.</summary>
        public int MeetingNotice { get; set; } = 5;

        /// <summary>The link of your university's Moodle calendar, encrypted for this Windows user. Null: deadlines are off.</summary>
        public string DeadlineLink { get; set; }
        public List<Deadline> Deadlines { get; set; } = new();
        /// <summary>Hours before something is due to say so, early and once more. 0: never.</summary>
        public int DeadlineFirst { get; set; } = 24;
        public int DeadlineLast { get; set; } = 3;

        /// <summary>A city you picked. Null: use Windows' location.</summary>
        public string WeatherCity { get; set; }
        public double WeatherLat { get; set; }
        public double WeatherLon { get; set; }

        /// <summary>Where the prayer times are for. Null: prayer times are off.</summary>
        public string PrayerCity { get; set; }
        public double PrayerLat { get; set; }
        public double PrayerLon { get; set; }
        public string PrayerCountry { get; set; }
        /// <summary>One of PrayerTimes.Methods. Null: the one your country uses.</summary>
        public string PrayerMethod { get; set; }
        public bool PrayerHanafi { get; set; }
        /// <summary>Minutes before a prayer to say so. 0: never.</summary>
        public int PrayerBefore { get; set; } = 10;
        public bool PrayerAtTime { get; set; } = true;
        public bool PrayerSound { get; set; }
        /// <summary>Minutes added to Fajr, Dhuhr, Asr, Maghrib and Isha, to match your mosque.</summary>
        public int[] PrayerAdjust { get; set; } = new int[5];

        public int PrompterSpeed { get; set; } = 34;

        public bool Notify { get; set; } = true;
        /// <summary>Keep Windows' own pop-ups away while the island runs, with Do not disturb.</summary>
        public bool NotifyOnlyHere { get; set; }
        /// <summary>The island turned Do not disturb on, so it is the one to turn it off.</summary>
        public bool QuietByIsland { get; set; }
        /// <summary>How Do not disturb stood before that, in Windows' own words.</summary>
        public string QuietBefore { get; set; }
        /// <summary>"all", "sender" or "app".</summary>
        public string NotifyShows { get; set; } = "all";
        public int NotifySeconds { get; set; } = 6;
        public bool NotifyBubble { get; set; } = true;
        public bool NotifyCallPrivate { get; set; } = true;
        public bool NotifyFocusQuiet { get; set; } = true;
        /// <summary>Apps that have sent something, by the name Windows gives them, and the ones you don't want to hear from.</summary>
        public Dictionary<string, string> NotifyApps { get; set; } = new();
        public List<string> NotifyMuted { get; set; } = new();
        public int PrompterSize { get; set; } = 24;

        public bool SearchFiles { get; set; } = true;
        public bool SearchCopied { get; set; } = true;
        public bool SearchWeb { get; set; } = true;
        /// <summary>How often you opened an app, settings page or action from quick search. Never files or what you typed.</summary>
        public Dictionary<string, int> SearchUsed { get; set; } = new();
        /// <summary>Quick search has had its shortcut once, so taking it away is your choice.</summary>
        public bool SearchKeyGiven { get; set; }

        /// <summary>Where settings live. DI_DATA_DIR lets tests use their own folder.</summary>
        /// <summary>Pictures of the person's own for the look buttons: black.png, suit.png and so on.</summary>
        public static string LooksDir => Path.Combine(Dir, "looks");

        static string Dir => Environment.GetEnvironmentVariable("DI_DATA_DIR") is { Length: > 0 } d ? d
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");
        static string FilePath => Path.Combine(Dir, "settings.json");

        public static Settings Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return (JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings()).Repaired();
            }
            catch
            {
                // Unreadable. Starting fresh would overwrite it, and your notes are in there: keep a copy.
                try { File.Copy(FilePath, FilePath + ".broken", true); } catch { }
            }
            return new Settings();
        }

        /// <summary>Fills in anything a hand-edited or older file left out or set to null.</summary>
        Settings Repaired()
        {
            Notes ??= ""; Shelf ??= new(); Todos ??= new(); Shortcuts ??= new(); HiddenTabs ??= new();
            Todos.RemoveAll(i => string.IsNullOrWhiteSpace(i?.Text));
            foreach (var t in Todos)
            {
                if (t.RemindAt == null) t.Remind(null);
                else if (!Reminders.Known(t.Repeat)) t.Repeat = null;
            }
            Deadlines ??= new();
            Deadlines.RemoveAll(d => string.IsNullOrEmpty(d?.Id) || string.IsNullOrWhiteSpace(d.Title));
            foreach (var d in Deadlines) { d.Course ??= ""; d.CourseName ??= ""; d.Due = DateTime.SpecifyKind(d.Due, DateTimeKind.Unspecified); }
            DeadlineFirst = Math.Clamp(DeadlineFirst, 0, 336); DeadlineLast = Math.Clamp(DeadlineLast, 0, 48);
            Timers ??= new();
            Timers.RemoveAll(t => t == null || t.Length <= TimeSpan.Zero || t.Length > LengthReader.Longest || (t.EndsAt == null && t.Left <= TimeSpan.Zero));
            foreach (var t in Timers)
            {
                if (string.IsNullOrWhiteSpace(t.Name)) t.Name = null;
                t.EndsAt = t.EndsAt?.ToUniversalTime();
            }
            if (Timers.Count > TimerService.MostTimers) Timers.RemoveRange(TimerService.MostTimers, Timers.Count - TimerService.MostTimers);
            NotifyApps ??= new(); NotifyMuted ??= new(); SearchUsed ??= new();
            if (NotifyShows is not ("all" or "sender" or "app")) NotifyShows = "all";
            if (InFront is not ("auto" or "agent" or "music")) InFront = "auto";
            NotifySeconds = Math.Clamp(NotifySeconds, 2, 30);
            SnoozeMinutes = Math.Clamp(SnoozeMinutes, 1, 240);
            if (PrayerAdjust?.Length != 5) PrayerAdjust = new int[5];
            for (int i = 0; i < 5; i++) PrayerAdjust[i] = Math.Clamp(PrayerAdjust[i], -60, 60);
            PrayerBefore = Math.Clamp(PrayerBefore, 0, 60);
            if (!(Math.Abs(PrayerLat) <= 90 && Math.Abs(PrayerLon) <= 180)) PrayerCity = null;
            if (!Array.Exists(PrayerTimes.Methods, m => m.Id == PrayerMethod)) PrayerMethod = null;
            Shortcuts.RemoveAll(i => string.IsNullOrWhiteSpace(i?.Target));
            Widgets ??= new(); TabOrder ??= new(); Tiles ??= new(); Hotkeys ??= new();
            Hotkeys.RemoveAll(h => h == null || string.IsNullOrEmpty(h.Action) || h.Key == 0);
            WheelDoes ??= "none"; MiddleClick ??= "none"; RightClick ??= "none"; IdleShows ??= "nothing"; Display ??= "";
            HoverDelay = Math.Clamp(HoverDelay, 0, 2000);
            CloseDelay = Math.Clamp(CloseDelay, 50, 5000);
            ClosedSize = Math.Clamp(ClosedSize, 0, 2);
            Motion = Math.Clamp(Motion, 0, 2);
            BreakEvery = Math.Clamp(BreakEvery, 0, 240);
            MeetingNotice = Math.Clamp(MeetingNotice, 0, 60);
            PrompterSpeed = Math.Clamp(PrompterSpeed, 10, 150);
            PrompterSize = Math.Clamp(PrompterSize, 16, 44);
            FocusMinutes = Math.Clamp(FocusMinutes, 5, 120);
            BreakMinutes = Math.Clamp(BreakMinutes, 1, 60);
            return this;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                // Write beside it, then swap: a crash or power cut part way cannot leave half a file.
                string temp = FilePath + ".new";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
                File.Move(temp, FilePath, overwrite: true);
            }
            catch (Exception ex) { App.Trace("Settings not saved: " + ex.Message); }
        }
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        // Task Manager > Startup apps keeps its on/off here: first byte odd = disabled.
        const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        static string RunCommand => $"\"{Environment.ProcessPath}\"";

        /// <summary>True only when Windows will really start this copy: the entry points here and is not disabled in Task Manager.</summary>
        public static bool StartWithWindows
        {
            get
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
                if (!string.Equals(k?.GetValue("DynamicIsland") as string, RunCommand, StringComparison.OrdinalIgnoreCase)) return false;
                using var a = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey);
                return !(a?.GetValue("DynamicIsland") is byte[] { Length: > 0 } b && (b[0] & 1) == 1);
            }
            set
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true);
                if (k == null) return;
                if (value) k.SetValue("DynamicIsland", RunCommand);
                else k.DeleteValue("DynamicIsland", false);
                // Clear an old Task Manager "disabled" mark, which would silently win over this switch.
                using var a = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ApprovedKey, true);
                a?.DeleteValue("DynamicIsland", false);
            }
        }
    }
}
