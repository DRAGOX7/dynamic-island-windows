using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Several countdowns at once: adding one by typing or tapping, a tile for each, the rings on the closed island,
    /// and the notice when one ends. A single timer keeps the big clock in MainWindow.Timer.cs.
    /// </summary>
    public partial class MainWindow
    {
        const int RingsShown = 3;

        readonly List<Countdown> _ended = new();    // they ended and you have not dismissed them yet
        bool _endedShown;                           // the notice on the island is about these
        readonly List<TimerTile> _timerTiles = new();
        readonly List<(Grid box, Path ring)> _moreRings = new();

        void InitTimers()
        {
            _timer.Timers = _settings.Timers;
            WireField(TimerInput, TimerBox, TimerHint, onEnter: AddTypedTimer);
            TimerInput.TextChanged += (_, _) => UpdateTimerUi();
            BtnTimerAdd.Click += (_, _) => AddTypedTimer();

            for (int i = 1; i < RingsShown; i++)
            {
                var ring = new Path { Stroke = (Brush)FindResource("Orange"), StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
                var box = new Grid { Width = 20, Height = 20, Margin = new Thickness(5, 0, 0, 0), Visibility = Visibility.Collapsed };
                box.Children.Add(new Ellipse { Stroke = (Brush)FindResource("OrangeDim"), StrokeThickness = 2.5 });
                box.Children.Add(ring);
                TimerRings.Children.Insert(i, box);
                _moreRings.Add((box, ring));
            }
        }

        // ------------------------------------------------------------------ adding and changing

        bool TimersFull => _timer.Timers.Count >= TimerService.MostTimers;

        /// <summary>Enter, the plus or Start. A name alone takes the length on the big clock, when that is what it shows.</summary>
        void AddTypedTimer()
        {
            var (name, length) = LengthReader.Read(TimerInput.Text);
            if (length == null && _timer.Timers.Count == 0) length = _timer.Duration;
            if (length == null) Flash(name == null ? "Type a length, like 5 min" : $"How long? Try “{Short(name)} 5 min”");
            else AddTimer(length.Value, name);
        }

        void AddTimer(TimeSpan length, string name)
        {
            if (length > LengthReader.Longest) { Flash("A timer can be up to 24 hours"); return; }
            if (TimersFull) { Flash($"{TimerService.MostTimers} timers is the most"); return; }
            _timer.StartCountdown(length, name);
            TimerInput.Text = "";
            TimersChanged();
        }

        void RemoveTimer(Countdown c)
        {
            _timer.Timers.Remove(c);
            TimersChanged();
        }

        /// <summary>Saved at once, so a crash or a restart does not lose one.</summary>
        void TimersChanged()
        {
            _settings.Save();
            UpdateTimerUi();
            UpdateMode();
        }

        static string Short(string name, int most = 18) => name.Length <= most ? name : name[..(most - 1)].TrimEnd() + "…";

        // ------------------------------------------------------------------ when one ends

        void TickTimers()
        {
            var done = _timer.TakeFinished();
            if (done.Count > 0)
            {
                _ended.AddRange(done);
                TimersChanged();
            }
            if (_ended.Count == 0) return;

            bool fresh = _ended.Any(c => DateTime.UtcNow - c.EndsAt < OnTime);
            if (_transient == Mode.Alert)
            {
                if (_endedShown) { if (done.Count == 0) return; }
                // An alarm that is ringing goes first. So does any notice when these ended long ago, while the PC was off.
                else if (_alarmSound != null || !fresh) return;
            }
            ShowEnded(fresh);
        }

        void ShowEnded(bool ring)
        {
            var one = _ended.Count == 1 ? _ended[0] : null;
            var now = DateTime.UtcNow;
            bool late = _ended.All(c => now - c.EndsAt > TimeSpan.FromMinutes(1));
            string caption, title;
            if (one != null)
            {
                var at = one.EndsAt.Value.ToLocalTime();
                string when = (at.Date == DateTime.Today ? "" : at.ToString("ddd ").ToUpper()) + at.ToString("t");
                string length = one.Name == null ? LengthReader.Text(one.Length).ToUpperInvariant() + " TIMER" : null;
                caption = late ? (length ?? "TIMER") + " ENDED AT " + when : length ?? "TIME'S UP";
                title = one.Name ?? "Time's up";
            }
            else
            {
                caption = late ? "THESE TIMERS HAVE ENDED" : "TIME'S UP";
                title = _ended.Count == 2 ? Short(_ended[0].Label, 15) + ", " + Short(_ended[1].Label, 15) : $"{Short(_ended[0].Label)} and {_ended.Count - 1} more";
            }
            ShowAlert(caption, title, "", "Orange", "OrangeDim", sound: ring,
                secondary: one == null ? null : () => AddTimer(one.Length, one.Name), secondaryGlyph: "");
            AlertTitle.ToolTip = string.Join(", ", _ended.Select(c => c.Label));
            _endedShown = true;
        }

        // ------------------------------------------------------------------ the page

        void UpdateTimers()
        {
            bool here = _timer.Mode == TimerService.Kind.Timer;
            int n = _timer.Timers.Count;
            bool several = here && n > 1;
            var one = here && n == 1 ? _timer.Timers[0] : null;

            TimerBox.Visibility = here ? Visibility.Visible : Visibility.Collapsed;
            // Not IsEnabled: Windows paints a switched-off text box grey.
            TimerBox.IsHitTestVisible = Chips.IsEnabled = !TimersFull;
            if (TimersFull && _typing && _typingBox == TimerInput) ExitTypingMode();
            TimerBox.Opacity = Chips.Opacity = TimersFull ? 0.45 : 1;
            TimerHint.Text = TimersFull ? $"{TimerService.MostTimers} timers is the most" : n > 0 ? "Add another, like “Tea 5 min”" : "Add a timer, like “Tea 5 min”";
            TimerName.Text = one?.Name ?? "";
            TimerName.Visibility = one?.Name != null ? Visibility.Visible : Visibility.Collapsed;
            BigClock.Visibility = BigButtons.Visibility = several ? Visibility.Hidden : Visibility.Visible;
            TimerTiles.Visibility = several ? Visibility.Visible : Visibility.Collapsed;

            if (!several)
            {
                if (_timerTiles.Count > 0) { _timerTiles.Clear(); TimerTiles.Children.Clear(); }
                return;
            }
            if (!_timerTiles.Select(t => t.Of).SequenceEqual(_timer.Timers))
            {
                // Keep the ones that stay: a rebuilt tile would lose the click you are in the middle of.
                var old = _timerTiles.ToDictionary(t => t.Of);
                _timerTiles.Clear();
                _timerTiles.AddRange(_timer.Timers.Select(c => old.TryGetValue(c, out var t) ? t : new TimerTile(this, c)));
                TimerTiles.Children.Clear();
                foreach (var t in _timerTiles) TimerTiles.Children.Add(t.View);
            }
            foreach (var t in _timerTiles) t.Update(tall: n <= 3);
        }

        /// <summary>One ring per timer on the closed island, the next one to end first.</summary>
        void UpdateRings(bool countdowns)
        {
            var next = countdowns ? _timer.Upcoming.ToList() : new List<Countdown>();
            for (int i = 0; i < _moreRings.Count; i++)
            {
                var (box, ring) = _moreRings[i];
                var c = i + 1 < next.Count ? next[i + 1] : null;
                box.Visibility = c != null ? Visibility.Visible : Visibility.Collapsed;
                if (c == null) continue;
                ring.Data = Arc(10, 10, 8.75, 1 - c.Progress);
                box.Opacity = c.Running ? 1 : 0.45;
            }
            int more = next.Count - RingsShown, rings = Math.Max(1, Math.Min(next.Count, RingsShown));
            TimerMore.Text = more > 0 ? "+" + more : "";
            TimerMore.Visibility = more > 0 ? Visibility.Visible : Visibility.Collapsed;

            // Which one the time belongs to, in whatever room is left.
            string name = next.Count > 0 ? (next.Count > 1 ? next[0].Label : next[0].Name) : null;
            double room = FullSize(Mode.Timer).w - 12 - rings * 25 - (more > 0 ? 22 : 0) - 14 - (TCText.Text.Length > 5 ? 58 : 40) - 16;
            TCName.Text = name ?? "";
            TCName.FlowDirection = IsRtl(TCName.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            TCName.MaxWidth = Math.Max(0, room);
            TCName.Visibility = name != null && room >= 30 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>A timer among others: its ring pauses it, the cross removes it.</summary>
        sealed class TimerTile
        {
            public readonly Countdown Of;
            public readonly Border View;
            readonly MainWindow _w;
            readonly Path _ring;
            readonly Button _pause;
            readonly TextBlock _time;
            bool? _running;

            public TimerTile(MainWindow w, Countdown c)
            {
                _w = w;
                Of = c;
                _ring = new Path { Stroke = Res("Orange"), StrokeThickness = 2.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, IsHitTestVisible = false };
                _pause = new Button { Style = (Style)w.FindResource("IconButton"), Width = 24, Height = 24, FontSize = 9, Foreground = Res("Orange") };
                _pause.Click += (_, _) => { if (c.Running) c.Pause(); else c.Start(); w.TimersChanged(); };
                var dial = new Grid { Width = 30, Height = 30, Margin = new Thickness(9, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center };
                dial.Children.Add(new Ellipse { Stroke = Res("OrangeDim"), StrokeThickness = 2.5 });
                dial.Children.Add(_pause);
                dial.Children.Add(_ring);

                var remove = new Button
                {
                    Style = (Style)w.FindResource("IconButton"), Width = 22, Height = 22, FontSize = 8, Content = "", Foreground = Res("Secondary"),
                    Margin = new Thickness(2, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Remove",
                };
                AutomationProperties.SetName(remove, "Remove " + c.Label);
                remove.Click += (_, _) => w.RemoveTimer(c);

                _time = new TextBlock { FontFamily = (FontFamily)w.FindResource("Display"), FontWeight = FontWeights.SemiBold };
                System.Windows.Documents.Typography.SetNumeralAlignment(_time, FontNumeralAlignment.Tabular);
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(new TextBlock
                {
                    Text = c.Label, FontSize = 11, Foreground = Res("Secondary"), TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = c.Name == null ? null : $"{c.Name}, {LengthReader.Text(c.Length)}",
                    FlowDirection = IsRtl(c.Label) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left,
                });
                words.Children.Add(_time);

                var dock = new DockPanel();
                DockPanel.SetDock(dial, Dock.Left);
                DockPanel.SetDock(remove, Dock.Right);
                dock.Children.Add(dial);
                dock.Children.Add(remove);
                dock.Children.Add(words);
                View = new Border { Background = Res("Fill2"), CornerRadius = new CornerRadius(14), Margin = new Thickness(3), Child = dock };
            }

            Brush Res(string key) => (Brush)_w.FindResource(key);

            public void Update(bool tall)
            {
                _time.Text = FmtClock(Of.Remaining);
                _time.FontSize = tall ? 22 : 16;
                View.Height = tall ? 64 : 45;
                _ring.Data = Arc(15, 15, 13.75, 1 - Of.Progress);
                if (_running == Of.Running) return;
                _running = Of.Running;
                _time.Foreground = Of.Running ? Brushes.White : Res("Secondary");
                _pause.Content = Of.Running ? "" : "";
                _pause.ToolTip = Of.Running ? "Pause" : "Resume";
                AutomationProperties.SetName(_pause, _pause.ToolTip + " " + Of.Label);
            }
        }
    }
}
