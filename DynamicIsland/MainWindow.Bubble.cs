using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The small second bubble beside the closed island. It says when an app is using your camera or microphone,
    /// and otherwise holds the second thing going on, such as a timer or a download while the island shows your music.
    /// </summary>
    public partial class MainWindow
    {
        string _bubble;                 // what it shows, or null
        FrameworkElement _bubbleTab;    // the page a click opens; null while there is no bubble
        string _cameraUser, _micUser;
        bool _privacyKnown, _privacyBusy;
        string _downloaded;             // the file that just came in, for as long as its tick shows
        DateTime _downloadedUntil;
        DateTime _workingSince = DateTime.Now;

        double BubbleGap => Thin(_mode) ? 5 : Floating ? 7 : 14;

        void InitBubble()
        {
            StyleBubble();
            BubbleLoad.Calm = NoticeLoad.Calm = () => ReducedMotion;
            Bubble.MouseLeftButtonUp += (_, e) =>
            {
                if (_bubble == null) return;
                e.Handled = true;
                // A download has no page of its own: its place is the folder it lands in.
                if (_bubble == "downloaded") QuickControls.Launch("explorer.exe", $"/select,\"{_downloaded}\"");
                else if (_bubble == "download") QuickControls.Launch("explorer.exe", $"\"{DownloadWatcher.Folder}\"");
                else Expand(_bubbleTab);
            };
        }

        /// <summary>A circle beside the pill, or a smaller notch beside the notch.</summary>
        void StyleBubble()
        {
            bool dot = Thin(_mode);
            BubbleInside.Visibility = dot ? Visibility.Collapsed : Visibility.Visible;
            Bubble.BorderThickness = new Thickness(dot ? 1 : 0);
            if (dot)
            {
                Bubble.Width = Bubble.Height = LineHeight;
                Bubble.CornerRadius = new CornerRadius(LineHeight / 2);
                PlaceBubble();
                return;
            }
            // A piece of the same fabric: the dark one, because of the icon on it.
            Bubble.Background = SuitOn && ClothWords.Source is { } cloth ? new ImageBrush(cloth) { Viewbox = new Rect(0.53, 0, 0.055, 0.5), Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Top } : Brushes.Black;
            double h = FullSize(Mode.Timer).h;
            Bubble.Height = h;
            Bubble.Width = Floating ? h : h + 4;
            Bubble.CornerRadius = Floating ? new CornerRadius(h / 2) : new CornerRadius(0, 0, h / 2 - 1, h / 2 - 1);
            PlaceBubble();
        }

        void PlaceBubble()
        {
            BubbleShift.X = WinW / 2 + Math.Max(0, _w.Value) / 2 + BubbleGap;
            BubbleShift.Y = _top.Value;
        }

        string BubbleWanted()
        {
            if (_mode is Mode.Expanded or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter) return null;
            if (_settings.ShowPrivacy && _cameraUser != null) return "camera";
            if (_settings.ShowPrivacy && _micUser != null) return "mic";
            if (BatteryLow) return "battery";
            if (DateTime.Now < _downloadedUntil) return "downloaded";
            bool loading = _settings.TwoAtOnce && _mode != Mode.Download && _downloads?.Current != null;
            if (_transient != null) return _bubble is "camera" or "mic" or "downloaded" || _bubble == "download" && !loading ? null : _bubble; // a peek at the volume should not shuffle things around
            if (_unseen.Count > 0) return "todo";
            if (_settings.TwoAtOnce)
            {
                if (_timer.AnyActive && _mode != Mode.Timer) return "timer";
                if (_agents?.ActiveCount > 0 && _mode != Mode.Agent) return "agent";
                if (_mode != Mode.Job && JobOn) return "job";
                if (loading) return "download";
                if (_media is { HasSession: true, IsPlaying: true } && _mode != Mode.Music) return "music";
            }
            if (_settings.NotifyBubble && _missed.Count > 0) return "messages";
            return KeepAwake.On ? "awake" : null;
        }

        void UpdateBubble()
        {
            string now = BubbleWanted();
            if (now == _bubble) { if (now != null) DrawBubble(); return; }
            bool was = _bubble != null;
            _bubble = now;
            _bubbleTab = now switch { null => null, "timer" => TimerTab, "agent" => AgentsTab, "music" => HomeTab, "todo" => NotesTab, "messages" => MessagesTab, "download" or "downloaded" or "job" => null, _ => ControlsTab };
            if (now != null)
            {
                Bubble.Visibility = Visibility.Visible;
                DrawBubble();
                if (!was) Bubble.BeginAnimation(OpacityProperty, new DoubleAnimation(_ghosted ? GhostOpacity : 1, TimeSpan.FromMilliseconds(260)));
                return;
            }
            var fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(120));
            fade.Completed += (_, _) => { if (_bubble == null) Bubble.Visibility = Visibility.Collapsed; };
            Bubble.BeginAnimation(OpacityProperty, fade);
        }

        /// <summary>Beside the thin line the bubble is only a dot in the colour of what it stands for.</summary>
        Brush DotColour() => _bubble switch
        {
            "camera" or "downloaded" => Res("Green"),
            "messages" or "download" or "job" => Res("Accent"),
            "battery" => Res("Red"),
            "music" => _accent,
            _ => Res("Orange"),
        };

        void DrawBubble()
        {
            if (Thin(_mode)) Bubble.Background = DotColour();
            void Icon(string glyph, string colour, string tip)
            {
                BubbleIcon.Text = glyph;
                BubbleIcon.Foreground = (Brush)FindResource(colour);
                Bubble.ToolTip = tip;
            }
            BubbleArt.Visibility = _bubble == "music" ? Visibility.Visible : Visibility.Collapsed;
            BubbleTimer.Visibility = _bubble == "timer" ? Visibility.Visible : Visibility.Collapsed;
            BubbleLoad.Done = _bubble == "downloaded";
            BubbleLoad.Arrow = _bubble != "job";
            BubbleLoad.Fraction = _bubble == "job" ? _jobs?.Current?.Fraction : null;
            BubbleLoad.Visibility = _bubble is "download" or "downloaded" or "job" ? Visibility.Visible : Visibility.Collapsed;
            BubbleIcon.Visibility = _bubble is "music" or "timer" or "download" or "downloaded" or "job" ? Visibility.Collapsed : Visibility.Visible;
            bool waiting = _agents?.Primary?.State == AgentState.Waiting;
            switch (_bubble)
            {
                case "music": BubbleArt.Background = CArt.Background; Bubble.ToolTip = _media.Title; break;
                case "timer": BubbleRing.Data = Arc(10, 10, 8.75, RingFraction); Bubble.ToolTip = null; break;
                case "download": if (_downloads.Current is { } d) Bubble.ToolTip = $"{d.Name}, {SystemPulse.Size(d.Bytes)} so far"; break;
                case "job": if (_jobs?.Current is { } jb) Bubble.ToolTip = jb.Title + (jb.Detail.Length > 0 ? ", " + jb.Detail : ""); break;
                case "downloaded": Bubble.ToolTip = System.IO.Path.GetFileName(_downloaded) + " is here"; break;
                case "agent": Icon(waiting ? "" : "", "Orange", waiting ? "A coding agent needs you" : "A coding agent is working"); break;
                case "camera": Icon("", "Green", _cameraUser + " is using your camera"); break;
                case "mic": Icon("", "Orange", _micUser + " is using your microphone"); break;
                case "todo": Icon("\uEA8F", "Orange", _unseen.Count == 1 ? "Still to do: " + System.Linq.Enumerable.First(_unseen).Text : $"{_unseen.Count} reminders are waiting"); break;
                case "messages": Icon("\uE8BD", "Accent", _missed.Count == 1 ? "1 notification you haven't seen" : $"{_missed.Count} notifications you haven't seen"); break;
                case "battery": Icon("\ueba0", "Red", $"{System.Math.Round(_battery.Level * 100)}% battery left. Plug in soon"); break;
                case "awake": Icon("", "Orange", "Your PC is being kept awake"); break;
            }
        }

        // ------------------------------------------------------------------ once a second

        void TickExtras()
        {
            if (_tickCount % 5 != 0) return;
            if (_bubble == "timer") DrawBubble();
            if (Thin(_mode)) DrawLine();
            if (_tickCount % 10 == 0) CheckPrivacy();
            UpdateIdleText();
            TickMeetings();
            TickReminders();
            TickPrayers();
            TickDeadlines();
            TickPhone();
            TickBreak();
            TickUsage();
            if (_expanded && _tabPanel == HomeTab) UpdateSourceButton();
        }

        async void CheckPrivacy()
        {
            if (!_settings.ShowPrivacy && !(_settings.Notify && _settings.NotifyCallPrivate)) { _cameraUser = _micUser = null; _privacyKnown = false; return; }
            if (_privacyBusy) return;
            _privacyBusy = true;
            try
            {
                var (camera, mic) = await Task.Run(() => (PrivacyWatch.UserOf("webcam"), PrivacyWatch.UserOf("microphone")));
                SetPrivacy(camera, mic);
            }
            finally { _privacyBusy = false; }
        }

        void SetPrivacy(string camera, string mic)
        {
            bool newCamera = camera != null && _cameraUser == null, newMic = mic != null && _micUser == null;
            _cameraUser = camera; _micUser = mic;
            // Something already running when the island starts only gets the bubble, not an announcement.
            if (_settings.ShowPrivacy && _privacyKnown && (newCamera || newMic))
                ShowNotice(newCamera ? "" : "", newCamera ? "Green" : "Orange", newCamera ? camera : mic,
                    newCamera && mic != null ? "Camera and microphone on" : newCamera ? "Camera on" : "Microphone on", 2.8);
            _privacyKnown = true;
            UpdateBubble();
        }

        void TickBreak()
        {
            // Away for three minutes: you already had a break.
            if (_settings.BreakEvery == 0 || Activity.Idle > TimeSpan.FromMinutes(3)) { _workingSince = DateTime.Now; return; }
            if ((DateTime.Now - _workingSince).TotalMinutes < _settings.BreakEvery || _expanded || Asking || _hiddenForFullscreen) return;
            _workingSince = DateTime.Now;
            ShowNotice("", "Green", "Look at something far away", "20 seconds", 20);
        }

        // ------------------------------------------------------------------ the island with nothing to show

        void UpdateIdleText()
        {
            string text = _settings.IdleShows switch
            {
                "clock" => DateTime.Now.ToString("t"),
                "battery" => _battery.HasBattery ? $"{Math.Round(_battery.Level * 100)}%" : "",
                "event" => NextEventLine(TimeSpan.FromHours(12), out _) ?? "",
                "prayer" => PrayerLine(),
                _ => "",
            };
            StyleIdleClock();
            if (text == IdleText.Text) return;
            bool resize = (text.Length == 0) != (IdleText.Text.Length == 0);
            IdleText.Text = text;
            if (resize && _mode == Mode.Idle) ApplyMode(Mode.Idle, force: true);
        }
    }
}
