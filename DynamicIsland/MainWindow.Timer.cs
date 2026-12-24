using System;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        readonly TimerService _timer = new();
        SoundPlayer _alarmSound;
        DispatcherTimer _alertAutoClose;
        Action _alertSecondary;

        static readonly int[] PresetSeconds = { 30, 60, 180, 300, 600, 900, 1500, 2700, 3600 };
        static readonly TimeSpan ShortestSet = TimeSpan.FromSeconds(5), LongestSet = TimeSpan.FromHours(3); // with plus and minus
        bool _setSeconds;                           // plus and minus change the seconds: you clicked them on the big clock
        Run _bigMinutes, _bigSeconds;
        static readonly (int focus, int rest)[] FocusPresets = { (15, 3), (25, 5), (45, 10), (50, 10) };

        void InitTimer()
        {
            InitTimers();
            foreach (int seconds in PresetSeconds)
            {
                var chip = new Button
                {
                    Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 6, 0), Content = seconds < 60 ? $"{seconds}s" : seconds < 3600 ? $"{seconds / 60}m" : "1h",
                };
                // Each tap adds a timer. A name you typed goes with it.
                chip.Click += (_, _) => AddTimer(TimeSpan.FromSeconds(seconds), LengthReader.Read(TimerInput.Text).Name);
                Chips.Children.Add(chip);
            }
            foreach (var (focus, rest) in FocusPresets)
            {
                var chip = new Button
                {
                    Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 6, 0), Content = $"{focus} / {rest}", ToolTip = $"{focus} minutes of focus, {rest} minute break",
                };
                chip.Click += (_, _) => { SetFocusLength(focus, rest); UpdateTimerUi(); };
                FocusChips.Children.Add(chip);
            }
            _timer.FocusMinutes = _settings.FocusMinutes;
            _timer.BreakMinutes = _settings.BreakMinutes;

            SegTimer.Checked += (_, _) => SwitchTimerMode(TimerService.Kind.Timer);
            SegFocus.Checked += (_, _) => SwitchTimerMode(TimerService.Kind.Focus);
            SegStopwatch.Checked += (_, _) => SwitchTimerMode(TimerService.Kind.Stopwatch);
            SegAlarm.Checked += (_, _) => SwitchTimerMode(TimerService.Kind.Alarm);

            BtnStart.Click += (_, _) =>
            {
                if (_timer.Mode == TimerService.Kind.Alarm)
                {
                    if (_timer.AlarmAt != null) _timer.CancelAlarm(); else _timer.SetAlarm();
                    SaveAlarm();
                }
                else if (_timer.Mode == TimerService.Kind.Timer && !_timer.Active) { AddTypedTimer(); return; }
                else if (_timer.Running) _timer.Pause();
                else _timer.Start();
                TimersChanged();
            };
            BtnReset.Click += (_, _) =>
            {
                if (_timer.Mode == TimerService.Kind.Alarm) { _timer.CancelAlarm(); SaveAlarm(); }
                else if (_timer.Mode == TimerService.Kind.Focus) _timer.ResetFocus();
                else _timer.Reset();
                TimersChanged();
            };
            BtnMinus.Click += (_, _) => Adjust(-1);
            BtnPlus.Click += (_, _) => Adjust(+1);
            TimeBig.MouseLeftButtonDown += (_, e) =>
            {
                if (!SettingLength) return;
                e.Handled = true;
                // The nearer side counts, so the colon and the space around the digits work too.
                PickTimePart(e.GetPosition(TimeBig).X >= _bigSeconds.ContentStart.GetCharacterRect(LogicalDirection.Forward).X);
            };

            RestoreAlarm();

            // A second timer can join the notice just as you click it away. That click was not about the new one.
            bool TooSoon() => _endedShown && _ended.Count > 1 && DateTime.Now < _alertArmedAt;
            AlertPrimary.Click += (_, _) => { if (_reminding != null) Answer(LeaveTodo); else if (!TooSoon()) DismissAlert(); };
            AlertSecondary.Click += (_, _) => { var a = _alertSecondary; DismissAlert(); a?.Invoke(); };

            UpdateTimerUi();
        }

        void SaveAlarm()
        {
            // Unspecified kind = plain clock time: 7:00 stays 7:00 even if the time zone changes.
            _settings.AlarmAt = _timer.AlarmAt is DateTime at ? DateTime.SpecifyKind(at, DateTimeKind.Unspecified) : null;
            _settings.AlarmTime = _timer.AlarmTime;
            _settings.Save();
        }

        void RestoreAlarm()
        {
            var at = _settings.AlarmAt;
            if (at is DateTime due && DateTime.Now - due > TimeSpan.FromMinutes(10))
            {
                // It came and went while the island was closed. Say so quietly instead of ringing hours late.
                _timer.RestoreAlarm(null, _settings.AlarmTime);
                SaveAlarm();
                string when = due.Date == DateTime.Today ? due.ToString("t") : due.ToString("ddd ") + due.ToString("t");
                Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
                    ShowAlert("MISSED ALARM", when, "", "Orange", "OrangeDim")));
                return;
            }
            _timer.RestoreAlarm(at, _settings.AlarmTime); // just missed: the next tick rings it
        }

        void SwitchTimerMode(TimerService.Kind kind)
        {
            if (_timer.Mode == kind) { UpdateTimerUi(); return; }
            _timer.Mode = kind;
            UpdateTimerUi();
            UpdateMode();
        }

        void Adjust(int dir)
        {
            if (_timer.Mode == TimerService.Kind.Alarm)
            {
                if (_timer.AlarmAt != null) return;
                var t = _timer.AlarmTime + TimeSpan.FromMinutes(5 * dir);
                if (t < TimeSpan.Zero) t += TimeSpan.FromDays(1);
                _timer.AlarmTime = TimeSpan.FromTicks(t.Ticks % TimeSpan.TicksPerDay);
            }
            else if (_timer.Mode == TimerService.Kind.Focus && !_timer.Active && !_timer.OnBreak)
                SetFocusLength(Math.Clamp(_timer.FocusMinutes + 5 * dir, 5, 120), _timer.BreakMinutes);
            else if (_timer.Mode == TimerService.Kind.Timer && !_timer.Active)
            {
                var d = _timer.Duration + (_setSeconds ? TimeSpan.FromSeconds(5 * dir) : TimeSpan.FromMinutes(dir));
                if (d >= ShortestSet) _timer.Duration = d > LongestSet ? LongestSet : d;
            }
            UpdateTimerUi();
        }

        /// <summary>The big clock shows the length for plus and minus: nothing is counting and you typed no length.</summary>
        bool SettingLength => _timer.Mode == TimerService.Kind.Timer && !_timer.Active && LengthReader.Read(TimerInput.Text).Length == null;

        void PickTimePart(bool seconds)
        {
            _setSeconds = seconds;
            UpdateTimerUi();
        }

        /// <summary>While you set a length, the part that plus and minus change is bright and the other one is dim.</summary>
        void ShowBigTime(string text)
        {
            bool setting = SettingLength;
            TimeBig.Cursor = setting ? Cursors.Hand : null;
            TimeBig.ToolTip = setting ? "Click the minutes or the seconds to change them" : null;
            BtnMinus.ToolTip = !setting ? null : _setSeconds ? "5 seconds less" : "1 minute less";
            BtnPlus.ToolTip = !setting ? null : _setSeconds ? "5 seconds more" : "1 minute more";
            if (!setting)
            {
                _bigMinutes = _bigSeconds = null;
                TimeBig.Text = text;
                return;
            }
            if (_bigSeconds == null)
            {
                TimeBig.Inlines.Clear();
                TimeBig.Inlines.Add(_bigMinutes = new Run());
                TimeBig.Inlines.Add(_bigSeconds = new Run());
            }
            int colon = text.LastIndexOf(':');
            _bigMinutes.Text = text[..(colon + 1)];
            _bigSeconds.Text = text[(colon + 1)..];
            var dim = (Brush)FindResource("Secondary");
            _bigMinutes.Foreground = _setSeconds ? dim : Brushes.White;
            _bigSeconds.Foreground = _setSeconds ? Brushes.White : dim;
        }

        void TickTimer()
        {
            if (_timer.CheckFocusFinished()) OnFocusPhaseEnded();
            if (_timer.CheckAlarm())
            {
                SaveAlarm(); // it has rung, so a restart must not ring it again
                ShowAlert("ALARM", DateTime.Now.ToString("t"), "", "Orange", "OrangeDim", sound: true);
            }

            TickTimers();

            if (_mode == Mode.Timer || (_expanded && _tabPanel == TimerTab)) UpdateTimerUi();
        }

        void SetFocusLength(int focus, int rest)
        {
            if (_timer.FocusActive) return;
            _timer.FocusMinutes = _settings.FocusMinutes = focus;
            _timer.BreakMinutes = _settings.BreakMinutes = rest;
            _settings.Save();
        }

        int FocusToday => _settings.FocusDay.Date == DateTime.Today ? _settings.FocusCount : 0;

        void OnFocusPhaseEnded()
        {
            bool restNext = _timer.OnBreak;
            if (restNext)
            {
                _settings.FocusCount = FocusToday + 1;
                _settings.FocusDay = DateTime.Today;
                _settings.Save();
            }
            int mins = (int)_timer.PhaseLength.TotalMinutes;
            ShowAlert(restNext ? "FOCUS DONE" : "BREAK OVER",
                restNext ? (_timer.LongBreak ? $"Take a long break, {mins} min" : $"Take {mins} minutes") : "Ready to focus?",
                restNext ? "" : "", restNext ? "Green" : "Orange", restNext ? "GreenDim" : "OrangeDim", sound: true,
                secondary: () => { _timer.StartPhase(); UpdateTimerUi(); UpdateMode(); }, secondaryGlyph: "");
            AlertSecondary.ToolTip = restNext ? "Start the break" : "Start focusing";
            UpdateTimerUi();
        }

        void UpdateTimerUi()
        {
            var kind = _timer.Mode;
            bool alarm = kind == TimerService.Kind.Alarm;
            bool stopwatch = kind == TimerService.Kind.Stopwatch;
            bool focus = kind == TimerService.Kind.Focus;

            ShowBigTime(alarm ? DateTime.Today.Add(_timer.AlarmTime).ToString("t")
                         : stopwatch ? FmtStopwatch(_timer.StopwatchElapsed)
                         : focus ? FmtClock(_timer.FocusRemaining)
                         : FmtClock(_timer.Active ? _timer.Remaining : LengthReader.Read(TimerInput.Text).Length ?? _timer.Duration));
            var compact = _timer.Compact;
            TCText.Text = compact == TimerService.Kind.Stopwatch ? FmtStopwatch(_timer.StopwatchElapsed)
                        : FmtClock(compact == TimerService.Kind.Focus ? _timer.FocusRemaining : _timer.Remaining);
            bool resting = compact == TimerService.Kind.Focus && _timer.OnBreak; // a break is green, work is orange
            TCText.Foreground = TimerRing.Stroke = (Brush)FindResource(resting ? "Green" : "Orange");
            TimerTrack.Stroke = (Brush)FindResource(resting ? "GreenDim" : "OrangeDim");

            Chips.Visibility = kind == TimerService.Kind.Timer ? Visibility.Visible : Visibility.Hidden;
            BtnMinus.Visibility = BtnPlus.Visibility = stopwatch ? Visibility.Hidden : Visibility.Visible;
            FocusChips.Visibility = focus && !_timer.Active && !_timer.OnBreak ? Visibility.Visible : Visibility.Collapsed;
            FocusInfo.Visibility = focus ? Visibility.Visible : Visibility.Collapsed;
            if (focus)
            {
                int n = FocusToday;
                string phase = _timer.LongBreak ? "Long break" : _timer.OnBreak ? "Break" : $"Round {_timer.Round % TimerService.RoundsBeforeLongBreak + 1} of {TimerService.RoundsBeforeLongBreak}";
                FocusInfo.Text = phase + (n > 0 ? $"  ·  {n} done today" : "");
                FocusInfo.Foreground = (Brush)FindResource(_timer.OnBreak ? "Green" : "Secondary");
            }
            BtnMinus.IsEnabled = BtnPlus.IsEnabled = focus ? !_timer.Active && !_timer.OnBreak : alarm ? _timer.AlarmAt == null : !_timer.Active;

            if (alarm)
            {
                bool set = _timer.AlarmAt != null;
                SetStartButton(set ? "Cancel" : "Set", !set);
                BtnReset.IsEnabled = set;
                TimeBig.Foreground = set ? (Brush)FindResource("Orange") : Brushes.White;
            }
            else
            {
                SetStartButton(_timer.Running ? "Pause" : _timer.Active ? "Resume" : "Start", !_timer.Running);
                BtnReset.IsEnabled = _timer.Active || (focus && (_timer.OnBreak || _timer.Round > 0));
                TimeBig.Foreground = focus && _timer.OnBreak ? (Brush)FindResource("Green") : Brushes.White;
            }

            // Progress ring in the compact island: remaining time for a countdown, the second hand for the stopwatch.
            TimerRing.Data = Arc(10, 10, 8.75, RingFraction);
            UpdateTimers();
            UpdateRings(compact == TimerService.Kind.Timer);
        }

        double RingFraction => _timer.Compact == TimerService.Kind.Stopwatch ? _timer.StopwatchElapsed.TotalSeconds % 60 / 60
                             : 1 - (_timer.Compact == TimerService.Kind.Focus ? _timer.FocusProgress : _timer.Progress);

        void SetStartButton(string text, bool primaryGo)
        {
            BtnStart.Content = text;
            BtnStart.Background = (Brush)FindResource(primaryGo ? "OrangeDim" : "Fill1");
            BtnStart.Foreground = primaryGo ? (Brush)FindResource("Orange") : Brushes.White;
        }

        /// <summary>Counting up shows whole seconds passed; counting down (FmtClock) rounds up, so it ends on 0:00.</summary>
        static string FmtStopwatch(TimeSpan t) => FmtClock(TimeSpan.FromSeconds(Math.Floor(t.TotalSeconds)));

        static string FmtClock(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            int secs = (int)Math.Ceiling(t.TotalSeconds - 0.001);
            var c = TimeSpan.FromSeconds(secs);
            return c.TotalHours >= 1 ? $"{(int)c.TotalHours}:{c.Minutes:00}:{c.Seconds:00}" : $"{c.Minutes}:{c.Seconds:00}";
        }

        static Geometry Arc(double cx, double cy, double r, double frac)
        {
            frac = Math.Clamp(frac, 0, 0.9999);
            if (frac <= 0.001) return Geometry.Empty;
            double a = frac * 2 * Math.PI;
            var start = new Point(cx, cy - r);
            var end = new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a));
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(start, false, false);
                c.ArcTo(end, new Size(r, r), 0, frac > 0.5, SweepDirection.Clockwise, true, true);
            }
            g.Freeze();
            return g;
        }

        // ------------------------------------------------------------------ alerts

        void ShowAlert(string caption, string title, string glyph, string colorKey, string dimKey,
                       bool sound = false, Action secondary = null, string secondaryGlyph = null, double autoClose = 0, TodoItem todo = null, string secondaryTip = "Repeat")
        {
            // Anything else that takes the alert's place leaves a reminder unanswered, so it comes back afterwards.
            _reminding = todo;
            _endedShown = false;
            _alertArmedAt = DateTime.Now.AddMilliseconds(500);
            AlertTodo.Visibility = todo != null ? Visibility.Visible : Visibility.Collapsed;
            AlertPrimary.ToolTip = todo != null ? "Leave it on the list" : "Dismiss";
            AlertTitle.FontSize = todo != null ? 14.5 : 17;
            AlertTitle.TextWrapping = todo != null ? TextWrapping.Wrap : TextWrapping.NoWrap;
            AlertTitle.MaxHeight = todo != null ? 42 : double.PositiveInfinity;
            AlertTitle.FlowDirection = IsRtl(title) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            AlertTitle.ToolTip = todo != null ? title : null;
            AlertSub.Text = caption;
            AlertTitle.Text = title;
            AlertIcon.Text = glyph;
            AlertIcon.Foreground = (Brush)FindResource(colorKey);
            AlertIconBg.Background = (Brush)FindResource(dimKey);
            _alertSecondary = secondary;
            AlertSecondary.Visibility = secondary != null ? Visibility.Visible : Visibility.Collapsed;
            if (secondaryGlyph != null) AlertSecondary.Content = secondaryGlyph;
            AlertSecondary.ToolTip = secondaryTip;
            AlertBattery.Visibility = Visibility.Collapsed; // only the low battery alert draws one
            AlertIcon.Visibility = Visibility.Visible;
            AlertSecondary.Background = (Brush)FindResource(dimKey);
            AlertSecondary.Foreground = (Brush)FindResource(colorKey);

            if (sound) PlayAlarmSound();
            _alertAutoClose?.Stop();
            if (autoClose > 0)
            {
                _alertAutoClose = new DispatcherTimer { Interval = TimeSpan.FromSeconds(autoClose) };
                _alertAutoClose.Tick += (_, _) => DismissAlert();
                _alertAutoClose.Start();
            }
            _transient = Mode.Alert;
            _transientUntil = DateTime.MaxValue;
            // An alarm you can hear but not see or stop is worse than covering a full-screen app.
            if (_hiddenForFullscreen) RevealOverFullscreen();
            if (_mode == Mode.Alert) ApplyMode(Mode.Alert, force: true); // a reminder is wider than the others
            UpdateMode();
        }

        void DismissAlert()
        {
            _alertAutoClose?.Stop();
            StopAlarmSound();
            _reminding = null;
            if (_endedShown) { _ended.Clear(); _endedShown = false; } // timers an alarm rang over are still waiting
            ClearAlert();
        }

        void PlayAlarmSound()
        {
            StopAlarmSound();
            try
            {
                var media = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media");
                foreach (var f in new[] { "Alarm01.wav", "Alarm02.wav", "Ring01.wav" })
                {
                    var p = Path.Combine(media, f);
                    if (!File.Exists(p)) continue;
                    _alarmSound = new SoundPlayer(p);
                    _alarmSound.PlayLooping();
                    return;
                }
                SystemSounds.Exclamation.Play();
            }
            catch { }
        }

        void StopAlarmSound()
        {
            try { _alarmSound?.Stop(); _alarmSound?.Dispose(); } catch { }
            _alarmSound = null;
        }
    }
}
