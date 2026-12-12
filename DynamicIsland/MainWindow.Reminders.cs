using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Reminders on to-dos: the time you type or pick, the notice with Done and Later, and what happens when you were not there.
    /// A reminder is only let go once you answered it, so nothing is lost when the PC sleeps, crashes or rings an alarm over it.
    /// </summary>
    public partial class MainWindow
    {
        const int RemindFor = 45;               // seconds at the PC before the notice makes way for the bell beside the island
        static readonly TimeSpan OnTime = TimeSpan.FromMinutes(10);

        TodoItem _reminding;                    // what the notice is about now, or null
        int _remindLeft;
        DateTime _alertArmedAt;
        readonly HashSet<TodoItem> _unseen = new(); // notices that closed without an answer, until you open your to-dos
        bool _keepWords;                        // you said the time in the to-do is not meant as a reminder

        void InitReminders()
        {
            TodoInput.TextChanged += (_, _) => ShowTyped();
            BtnWhenOff.Click += (_, _) => { _keepWords = true; ShowTyped(); };

            AlertDone.Click += (_, _) => Answer(FinishTodo);
            AlertLater.Click += (_, _) => Answer(SnoozeTodo);

            void Quick(string text, Func<DateTime, DateTime> at)
            {
                var b = new Button { Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 0), Content = text };
                b.Click += (_, _) => { Postpone(_editing, at(DateTime.Now)); CloseReminderEditor(); };
                b.ToolTipOpening += (_, _) => b.ToolTip = WhenText(at(DateTime.Now), null);
                b.ToolTip = text;
                RemQuick.Children.Add(b);
            }
            Quick("10 min", n => n.AddMinutes(10));
            Quick("1 hour", n => n.AddHours(1));
            Quick("3 hours", n => n.AddHours(3));
            Quick("Tomorrow", n => n.Date.AddDays(1).AddHours(9));

            Stepper(RemDay, "Day", d => _edit = _edit.AddDays(d).Date < DateTime.Today ? _edit : _edit.AddDays(d));
            Stepper(RemHour, "Hour", d => _edit = _edit.Date + new TimeSpan((_edit.Hour + d + 24) % 24, _edit.Minute, 0));
            Stepper(RemMinute, "Minutes", d =>
            {
                // To the next five minutes, staying inside the hour.
                int m = d > 0 ? _edit.Minute / 5 * 5 + 5 : (_edit.Minute + 4) / 5 * 5 - 5;
                _edit = _edit.Date + new TimeSpan(_edit.Hour, (m + 60) % 60, 0);
            });
            foreach (var (text, tip, value) in new[] { ("Once", "Only this time", null), ("Daily", "Every day", Reminders.Daily),
                ("Weekdays", Reminders.SundayToThursday ? "Sunday to Thursday" : "Monday to Friday", Reminders.Weekdays), ("Weekly", "The same day every week", Reminders.Weekly) })
            {
                var b = new RadioButton { Style = (Style)FindResource("Segment"), GroupName = "Repeat", Content = text, ToolTip = tip, Tag = value ?? "", Padding = new Thickness(0) };
                b.Checked += (_, _) => { _editRepeat = value; ShowEdit(); };
                RemRepeat.Children.Add(b);
            }
            BtnRemBack.Click += (_, _) => CloseReminderEditor();
            BtnRemOff.Click += (_, _) => { SetReminder(_editing, null, null); CloseReminderEditor(); };
            BtnRemSet.Click += (_, _) => { if (EditedTime() is not DateTime at) return; SetReminder(_editing, at, _editRepeat); CloseReminderEditor(); };
        }

        // ------------------------------------------------------------------ typing a time

        Timed Typed() => _keepWords ? null : WhenReader.Read(TodoInput.Text, DateTime.Now);

        /// <summary>Says what the island understood before you add it.</summary>
        void ShowTyped()
        {
            if (TodoInput.Text.Length == 0) _keepWords = false;
            var w = Typed();
            TodoWhen.Visibility = w == null ? Visibility.Collapsed : Visibility.Visible;
            if (w == null) return;
            TodoWhenText.Text = w.Past ? WhenText(w.At, null) + " has passed" : WhenText(w.At, w.Repeat);
            TodoWhenIcon.Foreground = TodoWhenText.Foreground = (Brush)FindResource(w.Past ? "Secondary" : "Orange");
        }

        // ------------------------------------------------------------------ words for a time

        static string DayText(DateTime d)
        {
            int days = (d.Date - DateTime.Today).Days;
            return days switch { 0 => "Today", 1 => "Tomorrow", -1 => "Yesterday", > 1 and < 7 => d.ToString("dddd"), _ => d.ToString("ddd, MMM d") };
        }

        static string EveryText(string repeat) => repeat switch { Reminders.Daily => "every day", Reminders.Weekdays => "every weekday", Reminders.Weekly => "every week", _ => null };

        static string WhenText(DateTime at, string repeat) => DayText(at) + " " + at.ToString("t") + (repeat == null ? "" : ", " + EveryText(repeat));

        /// <summary>The short form at the end of a row.</summary>
        static string RowTime(TodoItem t)
        {
            var at = t.Due.Value;
            if (t.Told || at <= DateTime.Now) return "Late";
            int days = (at.Date - DateTime.Today).Days;
            return days == 0 ? at.ToString("t") : days == 1 ? "Tomorrow " + at.ToString("t") : days < 7 ? at.ToString("ddd ") + at.ToString("t") : at.ToString("MMM d");
        }

        // ------------------------------------------------------------------ changing one

        void SetReminder(TodoItem t, DateTime? at, string repeat)
        {
            if (t == null) return;
            if (at is DateTime first && repeat != null && (first <= DateTime.Now || repeat == Reminders.Weekdays))
                at = Reminders.Next(first, repeat, first <= DateTime.Now ? DateTime.Now : first.AddMinutes(-1));
            t.Remind(at, repeat);
            TodosChanged(t);
        }

        /// <summary>Ticks it off. A repeating one stays, and waits for its next time.</summary>
        void FinishTodo(TodoItem t)
        {
            if (t.RemindAt is DateTime at && t.Repeat != null && !t.Done)
            {
                var now = DateTime.Now;
                // Ticked before its time: skip that one. Postponed past its time: the next one still counts.
                t.Remind(Reminders.Next(at, t.Repeat, at > now && t.SnoozedTo == null ? at : now), t.Repeat);
                Flash("Next: " + WhenText(t.RemindAt.Value, null));
            }
            else
            {
                t.Done = !t.Done;
                if (!t.Done && t.Due <= DateTime.Now) t.Told = true; // back on the list, but its moment has gone
                t.SnoozedTo = null;
                // Finished ones sink to the bottom. A stable sort keeps your own order otherwise.
                var sorted = _settings.Todos.OrderBy(x => x.Done).ToList();
                _settings.Todos.Clear();
                _settings.Todos.AddRange(sorted);
            }
            TodosChanged(t);
        }

        void SnoozeTodo(TodoItem t) => Postpone(t, DateTime.Now.AddMinutes(_settings.SnoozeMinutes));

        /// <summary>Tells you at this time instead. A repeating one keeps its own hour for the next round.</summary>
        void Postpone(TodoItem t, DateTime at)
        {
            if (t == null) return;
            at = at.AddSeconds(-at.Second);
            if (t.Repeat == null) t.RemindAt ??= at;
            t.SnoozedTo = at;
            t.Told = false;
            TodosChanged(t);
        }

        /// <summary>Closed with the cross: it stays on the list, and a repeating one moves on.</summary>
        void LeaveTodo(TodoItem t)
        {
            if (t.Repeat != null) t.Remind(Reminders.Next(t.RemindAt.Value, t.Repeat, DateTime.Now), t.Repeat);
            else t.Told = true;
            TodosChanged(t);
        }

        void TodosChanged(TodoItem t = null)
        {
            if (t != null) _unseen.Remove(t);
            _settings.Save();
            RenderTodos();
            RenderNextLine();
            UpdateBubble();
        }

        // ------------------------------------------------------------------ once a second

        void TickReminders()
        {
            var now = DateTime.Now;
            foreach (var t in _settings.Todos)
            {
                // Only the latest round of a repeating one matters: a week away does not give seven notices.
                if (t.Repeat == null || t.Done || t == _reminding || t.RemindAt > now) continue;
                var latest = Reminders.Latest(t.RemindAt.Value, t.Repeat, now);
                if (latest == t.RemindAt) continue;
                t.Remind(latest, t.Repeat);
                _unseen.Remove(t);
            }
            RenderNextLine();

            if (_reminding != null)
            {
                // Waits for you while you are away or reading it.
                if (Root.IsMouseOver || Activity.Idle > TimeSpan.FromMinutes(1) || --_remindLeft > 0) return;
                var left = _reminding;
                left.Told = true;
                DismissAlert();
                TodosChanged();
                if (!(_expanded && _tabPanel == NotesTab)) _unseen.Add(left);
                UpdateBubble();
                return;
            }
            if (_transient == Mode.Alert || _prompting) return;
            var due = _settings.Todos.Where(t => !t.Done && !t.Told && t.Due <= now).OrderBy(t => t.Due).ToList();
            if (due.Count == 0) return;
            // Not over the word you are typing or a question you are answering, unless that takes long.
            if ((_typing || _askShown != null) && now - due[0].Due < TimeSpan.FromMinutes(2)) return;

            var missed = due.Where(t => now - t.Due > OnTime).ToList();
            if (missed.Count > 1) ShowMissed(missed);
            else ShowReminder(due[0], due.Count - 1);
        }

        void ShowReminder(TodoItem t, int more)
        {
            bool late = DateTime.Now - t.Due > OnTime;
            string caption = late ? "REMINDER FROM " + (t.Due.Value.Date == DateTime.Today ? "" : DayText(t.Due.Value).ToUpper() + " ") + t.Due.Value.ToString("t") : "REMINDER";
            if (more > 0) caption += $", {more} MORE AFTER THIS";
            _remindLeft = RemindFor;
            AlertLater.Content = _settings.SnoozeMinutes < 60 ? $"In {_settings.SnoozeMinutes} min" : "In 1 hour";
            AlertLater.ToolTip = _settings.SnoozeMinutes < 60 ? $"Remind me again in {_settings.SnoozeMinutes} minutes" : "Remind me again in an hour";
            AlertDone.ToolTip = t.Repeat == null ? "Done" : "Done for now. It comes back " + EveryText(t.Repeat);
            ShowAlert(caption, t.Text, "", "Orange", "OrangeDim", todo: t);
            if (!late && _settings.ReminderSound) Chime();
            if (_expanded && _tabPanel == NotesTab) RenderTodos();
        }

        /// <summary>Several came up while the PC was off or asleep: one notice, not one after the other.</summary>
        void ShowMissed(List<TodoItem> missed)
        {
            foreach (var t in missed) { t.Told = true; _unseen.Add(t); }
            _settings.Save();
            RenderTodos();
            ShowAlert("WHILE YOU WERE AWAY", $"{missed.Count} reminders came up", "", "Orange", "OrangeDim",
                secondary: () => { _openedByShortcut = true; Expand(NotesTab); }, secondaryGlyph: "");
            AlertSecondary.ToolTip = "Show them";
        }

        void Answer(Action<TodoItem> how)
        {
            // The notice can appear under a pointer that is already clicking. Wait a moment before a click counts.
            if (_reminding is not { } t || DateTime.Now < _alertArmedAt) return;
            DismissAlert();
            how(t);
        }

        SoundPlayer _chime;

        void Chime()
        {
            try
            {
                string media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
                string file = new[] { "Windows Notify Calendar.wav", "Windows Notify.wav", "notify.wav" }.Select(f => Path.Combine(media, f)).FirstOrDefault(File.Exists);
                if (file == null) { SystemSounds.Asterisk.Play(); return; }
                _chime?.Dispose();
                _chime = new SoundPlayer(file);
                _chime.Play();
            }
            catch { }
        }

        // ------------------------------------------------------------------ picking a time

        TodoItem _editing;
        DateTime _edit;
        string _editRepeat;

        void OpenReminderEditor(TodoItem t)
        {
            ExitTypingMode();
            _editing = t;
            var now = DateTime.Now;
            var start = t.Repeat != null ? Reminders.Next(t.RemindAt.Value, t.Repeat, now) : t.Due is DateTime due && due > now ? due : now.Date.AddHours(now.Hour + 1);
            _edit = start.Date + new TimeSpan(start.Hour, start.Minute, 0);
            _editRepeat = t.Repeat;
            RemTitle.Text = t.Text;
            RemTitle.FlowDirection = IsRtl(t.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            BtnRemOff.Visibility = t.RemindAt == null ? Visibility.Collapsed : Visibility.Visible;
            foreach (RadioButton b in RemRepeat.Children) b.IsChecked = (string)b.Tag == (_editRepeat ?? "");
            TodoMain.Visibility = Visibility.Collapsed;
            TodoEdit.Visibility = Visibility.Visible;
            ShowEdit();
        }

        void CloseReminderEditor()
        {
            _editing = null;
            TodoEdit.Visibility = Visibility.Collapsed;
            TodoMain.Visibility = Visibility.Visible;
        }

        /// <summary>The time in the editor, or null when it has passed. A repeating one just starts with the next round.</summary>
        DateTime? EditedTime() => _edit > DateTime.Now || _editRepeat != null ? _edit : null;

        void ShowEdit()
        {
            if (_editing == null) return;
            bool twelve = System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('h');
            StepText(RemDay, DayText(_edit));
            StepText(RemHour, _edit.ToString(twelve ? "h tt" : "HH"));
            StepText(RemMinute, _edit.ToString("':'mm"));
            bool ok = EditedTime() != null;
            BtnRemSet.IsEnabled = ok;
            RemProblem.Text = ok ? "" : "That time has passed";
        }

        static void StepText(Border stepper, string text) => ((DockPanel)stepper.Child).Children.OfType<TextBlock>().Single().Text = text;

        /// <summary>A value with an arrow on each side. Click, hold, or turn the wheel over it.</summary>
        void Stepper(Border box, string name, Action<int> step)
        {
            var dock = new DockPanel { Background = Brushes.Transparent };
            void Go(int d) { step(d); ShowEdit(); }
            void Arrow(string glyph, Dock side, int d, string tip)
            {
                var b = new Button { Style = (Style)FindResource("IconButton"), Width = 20, Height = 24, FontSize = 9, Content = glyph, Margin = new Thickness(1, 2, 1, 2), ToolTip = tip };
                int held = 0;
                var hold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) };
                hold.Tick += (_, _) => { if (!b.IsPressed) hold.Stop(); else if (++held > 4) Go(d); };
                b.PreviewMouseLeftButtonDown += (_, _) => { held = 0; hold.Start(); };
                b.Click += (_, _) => { hold.Stop(); if (held <= 4) Go(d); held = 0; };
                DockPanel.SetDock(b, side);
                dock.Children.Add(b);
            }
            Arrow("", Dock.Left, -1, name + " earlier");
            Arrow("", Dock.Right, 1, name + " later");
            dock.Children.Add(new TextBlock
            {
                FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis,
            });
            dock.MouseWheel += (_, e) => { e.Handled = true; Go(e.Delta > 0 ? 1 : -1); };
            box.Child = dock;
        }
    }
}
