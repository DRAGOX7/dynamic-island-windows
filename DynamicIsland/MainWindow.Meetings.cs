using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>Your calendar on the island: the Up next widget, a line under the date, and a nudge with a Join button before a meeting.</summary>
    public partial class MainWindow
    {
        readonly CalendarService _calendar = new();
        readonly HashSet<string> _meetingsTold = new();

        void InitMeetings()
        {
            _calendar.Changed += RenderNext;
            CalNext.MouseLeftButtonUp += (_, e) => { e.Handled = true; Expand(_nextIsTodo ? NotesTab : WidgetsTab); };
            string link = CalendarService.Unprotect(_settings.CalendarLink);
            if (link != null) _calendar.Use(link);
            RenderNext();
        }

        void TickMeetings()
        {
            if (!_calendar.Connected) return;
            _ = _calendar.RefreshAsync(); // does nothing until the last copy is ten minutes old
            if (_tickCount % 25 == 0) RenderNext();

            var now = DateTime.Now;
            if (_settings.MeetingNotice == 0 || _expanded || Asking || _askShown != null || _transient == Mode.Alert) return; // tell it later
            var due = _calendar.Upcoming(now).FirstOrDefault(e => !e.AllDay && e.Start > now && (e.Start - now).TotalMinutes <= _settings.MeetingNotice && !_meetingsTold.Contains(e.Key));
            if (due == null) return;
            _meetingsTold.Add(due.Key);
            if (due.JoinUrl != null)
                ShowNotice("", "Red", due.Title, When(due, now), 45, ("", "Join", () => Join(due)), ("", "Dismiss", () => { }));
            else ShowNotice("", "Red", due.Title, When(due, now), 10);
        }

        void Join(CalendarEvent e)
        {
            string err = QuickControls.Launch(e.JoinUrl);
            if (err == null) Collapse(); else ShowAlert("COULDN'T OPEN", err, "", "Orange", "OrangeDim", autoClose: 5);
        }

        static string When(CalendarEvent e, DateTime now)
        {
            if (e.AllDay) return "All day";
            if (e.Start <= now) return "Now, until " + e.End.ToString("t");
            double mins = Math.Ceiling((e.Start - now).TotalMinutes);
            if (mins < 60) return $"in {mins:0} min";
            string day = e.Start.Date == now.Date ? "" : e.Start.Date == now.Date.AddDays(1) ? "Tomorrow " : e.Start.ToString("ddd ");
            return day + e.Start.ToString("t");
        }

        bool _nextIsTodo;

        /// <summary>What comes first: a meeting, one of your reminders or something to hand in.</summary>
        string NextEventLine(TimeSpan within, out bool isTodo)
        {
            var now = DateTime.Now;
            var e = _calendar.Upcoming(now).FirstOrDefault(x => !x.AllDay && x.Start - now < within);
            var t = _settings.Todos.Where(x => !x.Done && !x.Told && x.Due > now && x.Due - now < within).MinBy(x => x.Due);
            var d = OpenDeadlines(DueClock()).FirstOrDefault(x => x.Due > now && x.Due - now < within);
            isTodo = t != null && (e == null || t.Due < e.Start) && (d == null || t.Due < d.Due);
            if (d != null && !isTodo && (e == null || d.Due < e.Start)) return $"{d.Title}, due {(d.Shown.Date == now.Date ? "" : "tomorrow ")}{d.Shown:t}";
            if (isTodo) return $"{t.Text}  {(t.Due.Value.Date == now.Date ? "" : DayText(t.Due.Value) + " ")}{t.Due.Value:t}";
            return e == null ? null : $"{e.Title}  {When(e, now)}";
        }

        void RenderNextLine()
        {
            string line = NextEventLine(TimeSpan.FromHours(18), out _nextIsTodo) ?? "";
            if (line == CalNext.Text) return;
            CalNext.Text = line;
            CalNext.ToolTip = line.Length == 0 ? null : line;
            CalNext.Visibility = line.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        void RenderNext()
        {
            RenderNextLine();
            NextList.Children.Clear();
            var secondary = (Brush)FindResource("Secondary");
            TextBlock Text(string s, double size, Brush b, bool bold = false, double top = 0) => new()
            {
                Text = s, FontSize = size, Foreground = b, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, top, 0, 0), ToolTip = s,
            };
            Button Pill(string s, Brush back, Brush fore, Action run)
            {
                var b = new Button
                {
                    Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Content = s, Background = back, Foreground = fore,
                    HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 7, 0, 0),
                };
                b.Click += (_, _) => run();
                return b;
            }

            if (!_calendar.Connected)
            {
                var t = Text("See your next meeting here, and join it with one click.", 12, secondary);
                t.TextWrapping = TextWrapping.Wrap;
                NextList.Children.Add(t);
                NextList.Children.Add(Pill("Connect a calendar", (Brush)FindResource("Fill1"), Brushes.White, () => OpenSettings("calendar")));
                return;
            }
            var now = DateTime.Now;
            var events = _calendar.Upcoming(now).Where(e => !e.AllDay).Take(3).ToList();
            var today = _calendar.Upcoming(now).FirstOrDefault(e => e.AllDay);
            if (events.Count == 0)
            {
                NextList.Children.Add(Text(_calendar.Error ?? (_calendar.Loaded ? "Nothing coming up" : "Loading…"), 13, Brushes.White, true));
                if (_calendar.Loaded && _calendar.Error == null) NextList.Children.Add(Text(today != null ? "Today: " + today.Title : "in the next week", 11.5, secondary, top: 2));
                return;
            }
            var first = events[0];
            NextList.Children.Add(Text(first.Title, 14, Brushes.White, true));
            bool soon = (first.Start - now).TotalMinutes < 15;
            string place = first.Place.Length > 0 && !first.Place.Contains("://") ? ", " + first.Place.Split('\n')[0] : "";
            NextList.Children.Add(Text(When(first, now) + place, 11.5, soon ? (Brush)FindResource("Red") : secondary, top: 1));
            if (first.JoinUrl != null) NextList.Children.Add(Pill("Join", (Brush)FindResource("Green"), Brushes.Black, () => Join(first)));
            for (int i = 1; i < events.Count; i++)
                NextList.Children.Add(Text($"{When(events[i], now)}  {events[i].Title}", 11.5, secondary, top: i == 1 ? 9 : 3));
        }

        // ------------------------------------------------------------------ connecting

        /// <summary>Returns what is wrong with the link, or null when it is in use now.</summary>
        string ConnectCalendar(string typed)
        {
            string url = CalendarService.Normalize(typed);
            if (url != null && (Deadlines.IsMoodle(url) || Deadlines.IsExportPage(url))) return ConnectMoodle(typed); // the right link in the wrong box
            if (url == null)
                return typed?.Trim().StartsWith("http:", StringComparison.OrdinalIgnoreCase) == true
                    ? "Use a link that starts with https, so nobody can read it on the way" : "That isn't a calendar link";
            _settings.CalendarLink = CalendarService.Protect(url);
            _settings.Save();
            _meetingsTold.Clear();
            _calendar.Use(url);
            _ = _calendar.RefreshAsync();
            return null;
        }

        void DisconnectCalendar()
        {
            _settings.CalendarLink = null;
            _settings.Save();
            _calendar.Use(null);
        }
    }
}
