using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>What you have to hand in, from your university's Moodle: a widget, two reminders, and a tick for what is done. Off until you paste the link.</summary>
    public partial class MainWindow
    {
        readonly CalendarService _moodle = new(daysAhead: 400, every: TimeSpan.FromMinutes(30), patience: TimeSpan.FromSeconds(40));
        readonly Dictionary<string, DateTime> _justDone = new(); // a ticked one stays a moment, so a slip can be taken back
        string _moodleLink, _dueDrawn;

        /// <summary>The clock. Tests put their own here.</summary>
        internal Func<DateTime> DueClock = () => DateTime.Now;

        bool DeadlinesOn => _moodle.Connected;

        void InitDeadlines()
        {
            _moodle.Changed += () =>
            {
                if (_moodle.Loaded && _moodle.Error == null)
                {
                    _settings.Deadlines = Deadlines.Merge(_settings.Deadlines, Deadlines.From(_moodle.Events, DueClock()));
                    _settings.Save();
                }
                RenderDeadlines();
                RenderNextLine();
                if (_setShown == "calendar" && !_typing) RebuildSettingsPage();
            };
            _moodleLink = CalendarService.Unprotect(_settings.DeadlineLink);
            if (_moodleLink != null) _moodle.Use(_moodleLink);
            RenderDeadlines();
        }

        /// <summary>Not done yet, soonest first. A missed one stays for a day.</summary>
        IEnumerable<Deadline> OpenDeadlines(DateTime now) =>
            !DeadlinesOn ? Enumerable.Empty<Deadline>() : _settings.Deadlines.Where(d => !d.Done && d.Due > now - Deadlines.KeepLate).OrderBy(d => d.Due);

        /// <summary>"Today 23:59", "Monday 23:59", "Fri, Jan 1 23:59"</summary>
        static string DueText(Deadline d, DateTime now)
        {
            var at = d.Shown;
            int days = (at.Date - now.Date).Days;
            string day = days switch { 0 => "Today", 1 => "Tomorrow", -1 => "Yesterday", > 1 and < 7 => at.ToString("dddd"), _ => at.ToString("ddd, MMM d") };
            return $"{day} {at:t}";
        }

        static string DueLine(Deadline d, DateTime now)
        {
            string at = DueText(d, now);
            if (d.Due <= now) at = "was due " + at.Replace("Today", "today").Replace("Yesterday", "yesterday");
            return d.Course == "" ? char.ToUpper(at[0]) + at[1..] : d.Course + ", " + at;
        }

        static string DueColour(Deadline d, DateTime now) => (d.Due - now).TotalHours switch { <= 24 => "Red", <= 72 => "Orange", _ => "Secondary" };

        static string DueTip(Deadline d)
        {
            string s = d.Title + (d.CourseName == "" ? "" : "\n" + d.CourseName) + $"\n{d.Shown:f}";
            return d.Shown == d.Due ? s : s + $"\nMoodle writes {d.Due:f}, which is the end of {d.Shown:dddd}.";
        }

        // ------------------------------------------------------------------ once a second

        void TickDeadlines()
        {
            if (!DeadlinesOn) return;
            _ = _moodle.RefreshAsync(); // does nothing until the last copy is half an hour old
            if ((_expanded && _tabPanel == WidgetsTab) || SideOpen("due")) RenderDeadlines();

            var now = DueClock();
            var tell = _settings.Deadlines.Where(d => Deadlines.StageFor(d, now, _settings.DeadlineFirst, _settings.DeadlineLast) > 0).OrderBy(d => d.Due).ToList();
            if (tell.Count == 0) return;
            // It waits until you are there and nothing else needs you. It is tried again every second.
            if (_expanded || Asking || _prompting || _askShown != null || _questionShown != null || _transient != null || _hiddenForFullscreen || Activity.Idle > TimeSpan.FromMinutes(1)) return;

            foreach (var d in tell) d.Told = Deadlines.StageFor(d, now, _settings.DeadlineFirst, _settings.DeadlineLast);
            _settings.Save();
            var first = tell[0];
            string colour = DueColour(first, now) == "Secondary" ? "Accent" : DueColour(first, now);
            if (tell.Count > 1)
                ShowNotice("", colour, $"{tell.Count} deadlines", "From " + DueText(first, now), 30, ("", "Show them", ShowDeadlines));
            else
            {
                var actions = new List<(string, string, Action)> { ("", "It's done", () => SetDone(first, true)) };
                if (Deadlines.PageFor(_moodleLink, first) != null) actions.Add(("", "Open in Moodle", () => OpenDeadline(first)));
                ShowNotice("", colour, first.Title, DueLine(first, now), 30, actions.ToArray());
            }
            if (_settings.ReminderSound) Chime();
        }

        void ShowDeadlines()
        {
            if (_settings.Widgets.Contains("due")) Expand(WidgetsTab); else OpenSettings("calendar");
        }

        void OpenDeadline(Deadline d)
        {
            if (Deadlines.PageFor(_moodleLink, d) is not string page) return;
            string err = QuickControls.Launch(page);
            if (err == null) Collapse(); else ShowAlert("COULDN'T OPEN", err, "", "Orange", "OrangeDim", autoClose: 5);
        }

        void SetDone(Deadline d, bool done)
        {
            // The list may have been read again since this row was drawn.
            d = _settings.Deadlines.FirstOrDefault(x => x.Id == d.Id) ?? d;
            d.Done = done;
            if (done) _justDone[d.Id] = DueClock(); else _justDone.Remove(d.Id);
            _settings.Save();
            RenderDeadlines();
            RenderNextLine();
        }

        // ------------------------------------------------------------------ the widget

        void RenderDeadlines()
        {
            var now = DueClock();
            foreach (var old in _justDone.Where(x => (now - x.Value).Duration() > TimeSpan.FromSeconds(6)).Select(x => x.Key).ToList()) _justDone.Remove(old);
            var open = OpenDeadlines(now).ToList();
            var rows = !DeadlinesOn ? new() : _settings.Deadlines.Where(d => open.Contains(d) || (d.Done && _justDone.ContainsKey(d.Id))).OrderBy(d => d.Due).ToList();
            string state = !DeadlinesOn ? "off" : _moodle.Error ?? (_moodle.Loaded ? "ok" : "…");
            string drawn = $"{state}|{now.Date}|" + string.Join("|", rows.Select(d => $"{d.Id} {d.Title} {d.Due.Ticks} {d.Done} {DueColour(d, now)} {d.Due <= now}"));
            if (drawn == _dueDrawn) return;
            _dueDrawn = drawn;
            RenderSideDeadlines(rows.Where(d => !d.Done).ToList(), now);

            DueList.Children.Clear();
            DueMore.Text = "";
            TextBlock Line(string s, double size, Brush b, bool bold = false) => new()
            {
                Text = s, FontSize = size, Foreground = b, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis,
            };
            if (!DeadlinesOn || (rows.Count == 0 && (_moodle.Error != null || !_moodle.Loaded)))
            {
                var t = Line(DeadlinesOn ? _moodle.Error ?? "Loading…" : "What you have to hand in, from your university's Moodle.", 12, Res("Secondary"));
                t.TextWrapping = TextWrapping.Wrap;
                DueList.Children.Add(t);
                if (DeadlinesOn && _moodle.Error == null) return;
                var b = SetPill(DeadlinesOn ? "Settings" : "Connect Moodle", () => OpenSettings("calendar"));
                b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 8, 0, 0);
                DueList.Children.Add(b);
                return;
            }
            if (rows.Count == 0)
            {
                DueList.Children.Add(Line("Nothing to hand in", 14, Tones.Of("Text"), true));
                DueList.Children.Add(Line("in the next 60 days", 11.5, Res("Secondary")));
                return;
            }
            const int most = 3;
            if (rows.Count > most)
            {
                DueMore.Text = $"{rows.Count - most} more";
                DueMore.ToolTip = string.Join("\n", rows.Skip(most).Take(12).Select(d => $"{DueText(d, now)}  {d.Title}{(d.Course == "" ? "" : ", " + d.Course)}"));
            }
            foreach (var d in rows.Take(most))
            {
                bool late = d.Due <= now;
                var tick = new Button
                {
                    Style = (Style)FindResource("IconButton"), Width = 24, Height = 24, FontSize = 15, Margin = new Thickness(-4, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
                    Content = d.Done ? "" : "", Foreground = Res(d.Done ? "Green" : "Tertiary"), ToolTip = d.Done ? "Not done after all" : "Done", Tag = "due:" + d.Id,
                };
                tick.Click += (_, _) => SetDone(d, !d.Done);
                DockPanel.SetDock(tick, Dock.Left);
                var name = Line(d.Title, 12.5, d.Done ? Res("Tertiary") : Tones.Of("Text"), true);
                if (d.Done) name.TextDecorations = TextDecorations.Strikethrough;
                var when = Line(DueLine(d, now), 11, d.Done || late ? Res("Secondary") : Res(DueColour(d, now)));
                var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, ToolTip = DueTip(d) };
                text.Children.Add(name); text.Children.Add(when);
                if (Deadlines.PageFor(_moodleLink, d) != null)
                {
                    text.Cursor = System.Windows.Input.Cursors.Hand;
                    text.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenDeadline(d); };
                }
                var row = new DockPanel { Height = 37 };
                row.Children.Add(tick); row.Children.Add(text);
                DueList.Children.Add(row);
            }
        }

        // ------------------------------------------------------------------ connecting

        /// <summary>Returns what is wrong with the link, or null when it is in use now.</summary>
        string ConnectMoodle(string typed)
        {
            string url = CalendarService.Normalize(typed);
            if (url == null)
                return typed?.Trim().StartsWith("http:", StringComparison.OrdinalIgnoreCase) == true
                    ? "Use a link that starts with https, so nobody can read it on the way" : "That isn't a calendar link";
            if (Deadlines.IsExportPage(url)) return "That is the page itself. Press “Get calendar URL” on it and copy the link it shows";
            url = Deadlines.Widen(url);
            bool first = !DeadlinesOn;
            // A new link for the same Moodle, after a changed password: what you ticked stays.
            if (_moodleLink == null || new Uri(url).GetLeftPart(UriPartial.Path) != new Uri(_moodleLink).GetLeftPart(UriPartial.Path)) _settings.Deadlines = new();
            _moodleLink = url;
            _settings.DeadlineLink = CalendarService.Protect(url);
            if (first && !_settings.Widgets.Contains("due")) { _settings.Widgets.Insert(0, "due"); LayoutWidgets(); }
            _settings.Save();
            _moodle.Use(url);
            _ = _moodle.RefreshAsync();
            return null;
        }

        void DisconnectMoodle()
        {
            _settings.DeadlineLink = null;
            _settings.Deadlines = new();
            _settings.Widgets.Remove("due");
            _settings.Save();
            _moodleLink = null;
            _moodle.Use(null);
            LayoutWidgets();
        }

        // ------------------------------------------------------------------ settings

        void BuildDeadlines()
        {
            void Ask(string title, string hint)
            {
                var problem = ProblemLine();
                var (view, _) = Field("moodle", hint, "Connect", typed =>
                {
                    string no = ConnectMoodle(typed);
                    if (no != null) { problem.Text = no; return; }
                    if (_typing) ExitTypingMode();
                    RebuildSettingsPage();
                });
                Card(title, view);
                SetBody.Children.Add(problem);
            }
            if (!DeadlinesOn) { Ask("University deadlines", "Paste your Moodle calendar link"); return; }
            var now = DueClock();
            int n = OpenDeadlines(now).Count(d => d.Due > now);
            Card("University deadlines",
                Row(_moodle.Error ?? (_moodle.Loaded ? "Connected" : "Connecting…"),
                    _moodle.Error != null ? (n > 0 ? "This is the last copy. " : "") + "The island keeps trying" : _moodle.Loaded ? (n == 0 ? "Nothing to hand in" : $"{n} coming up") : null,
                    SetPill("Disconnect", () => { DisconnectMoodle(); RebuildSettingsPage(); })),
                Choice("due1", "Remind me", null, _settings.DeadlineFirst, v => _settings.DeadlineFirst = v, ("Never", 0), ("1 day", 24), ("2 days", 48), ("3 days", 72), ("1 week", 168)),
                Choice("due2", "And once more", "Before it is due", _settings.DeadlineLast, v => _settings.DeadlineLast = v, ("Never", 0), ("1 h", 1), ("3 h", 3), ("6 h", 6), ("12 h", 12)));
            if (_moodle.Error != null) Ask(null, "Paste a new link. What you ticked stays");
            var list = _settings.Deadlines.Where(d => d.Due > now - Deadlines.KeepLate).OrderBy(d => d.Due).ToList();
            if (list.Count > 0)
                Card("Tick what is done", list.Select(d => Toggle("done:" + d.Id, d.Title, DueLine(d, now), d.Done, v => SetDone(d, v))).ToArray());
            Note("Moodle's link doesn't say what you have handed in, so tick it here or on the widget.");
        }
    }
}
