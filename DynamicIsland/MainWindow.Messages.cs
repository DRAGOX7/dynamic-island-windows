using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DynamicIsland.Interop;
using DynamicIsland.Controls;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Windows notifications on the island: a new one shows for a few seconds, a bubble keeps count of those you missed,
    /// and the Notifications tab lists what is in Windows' own list.
    /// </summary>
    public partial class MainWindow
    {
        NotificationFeed _feed;
        readonly HashSet<uint> _missed = new();
        AppMessage _message;
        int _messageMore;
        bool _messageTall, _feedStale;
        DateTime _messageArmedAt;

        const double MessageWidth = 420;

        void InitMessages()
        {
            _feed = new NotificationFeed(Dispatcher, Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") == "1" ? new PretendNotifications() : new WindowsNotifications());
            _feed.Arrived += OnMessages;
            _feed.Changed += OnFeedChanged;
            MessagePanel.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                // It can appear under a pointer that is already clicking.
                if (_message != null && DateTime.Now >= _messageArmedAt) OpenMessage(_message);
            };
            MessagePanel.MouseRightButtonUp += (_, e) => { e.Handled = true; OpenSettings("notify"); };
            BarClose.Click += (_, _) => BtnMessageClose.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            BtnMessageClose.Click += (_, _) => { if (_message != null) _missed.Remove(_message.Id); EndMessage(); };
            BtnMessageCode.Click += (_, _) => { CopyCode((string)BtnMessageCode.Tag); EndMessage(); };
            BtnFeedClear.Click += (_, _) => { foreach (var m in Listed()) _feed.Remove(m); };
            FeedEmpty.MouseLeftButtonUp += (_, e) => { if (_settings.Notify) return; e.Handled = true; OpenSettings("notify"); };
            ApplyMessageSettings();
        }

        void ApplyMessageSettings()
        {
            WindowsPopups.Apply(_settings);
            if (_settings.Notify) _feed.Start();
            else { _feed.Stop(); _missed.Clear(); if (_mode == Mode.Message) EndMessage(); }
            if (_expanded && _tabPanel == MessagesTab) RenderFeed();
            UpdateBubble();
        }

        bool Muted(AppMessage m) => _settings.NotifyMuted.Contains(m.AppId);
        IEnumerable<AppMessage> Listed() => _feed.Current.Where(m => !Muted(m)).ToList();

        /// <summary>Someone may be looking at your screen, or hearing you read it.</summary>
        bool InCall => _settings.NotifyCallPrivate && (_cameraUser != null || _micUser != null);

        // ------------------------------------------------------------------ a new one

        void OnMessages(List<AppMessage> fresh)
        {
            if (WindowsPopups.TurnedOffByYou(_settings) && _setShown == "notify") RebuildSettingsPage();
            bool learned = false;
            foreach (var m in fresh.Where(m => m.AppId.Length > 0 && !_settings.NotifyApps.ContainsKey(m.AppId))) { _settings.NotifyApps[m.AppId] = m.App; learned = true; }
            if (learned) { _settings.Save(); if (_setShown == "notify") RebuildSettingsPage(); }

            var show = fresh.Where(m => !Muted(m)).ToList();
            if (show.Count == 0) return;
            if (_expanded)
            {
                if (_tabPanel == MessagesTab) return; // you are looking at the list
                foreach (var m in show) _missed.Add(m.Id);
                var last = show[^1];
                if (!QuietNow) Flash(InCall || _settings.NotifyShows == "app" ? last.App : $"{last.App}: {Shorten(last.Title, 24)}");
                return;
            }
            foreach (var m in show) _missed.Add(m.Id);
            bool busy = _prompting || _transient == Mode.Alert || _askShown != null || _questionShown != null || _hiddenForFullscreen || _typing;
            if (busy || QuietNow) { UpdateBubble(); return; }
            _messageMore = _mode == Mode.Message ? _messageMore + show.Count : show.Count - 1;
            ShowMessage(show[^1]);
        }

        bool QuietNow => _settings.NotifyFocusQuiet && _timer.FocusActive && !_timer.OnBreak;

        static string Shorten(string s, int most) => s.Length <= most ? s : s[..(char.IsHighSurrogate(s[most - 1]) ? most - 1 : most)] + "…";

        void ShowMessage(AppMessage m)
        {
            _message = m;
            string shows = InCall && _settings.NotifyShows == "all" ? "sender" : _settings.NotifyShows;
            bool app = shows == "app";
            MessageTitle.Text = app ? m.App : m.Title;
            // The app's name only where the icon might not say it.
            MessageApp.Text = app || m.Title.Equals(m.App, StringComparison.OrdinalIgnoreCase) ? "" : m.App;
            MessageBody.Text = shows == "all" ? m.Body : "New notification";
            MessageBody.Visibility = MessageBody.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            // Arabic starts at the right, and the app's name moves to the other side.
            MessageTop.FlowDirection = IsRtl(MessageBody.Text.Length > 0 && shows == "all" ? MessageBody.Text : MessageTitle.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            MessageBody.FlowDirection = IsRtl(MessageBody.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            MessageMore.Visibility = _messageMore > 0 ? Visibility.Visible : Visibility.Collapsed;
            MessageMoreText.Text = "+" + _messageMore;
            string code = shows == "all" ? NotificationFeed.CodeIn(m.Title, m.Body) : null;
            BtnMessageCode.Tag = code;
            BtnMessageCode.Content = "Copy " + code;
            BtnMessageCode.Visibility = code == null ? Visibility.Collapsed : Visibility.Visible;
            SetAppIcon(MessageIcon, MessageGlyph, m.AppId, () => _message == m);

            // Two lines of text make the island a little taller.
            MessageText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            MessageSide.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double room = MessageWidth - 14 - 34 - 11 - MessageSide.DesiredSize.Width;
            MessageBody.Measure(new Size(room, double.PositiveInfinity));
            bool tall = MessageBody.Visibility == Visibility.Visible && MessageBody.DesiredSize.Height > 22;
            bool resize = tall != _messageTall;
            _messageTall = tall;

            bool already = _mode == Mode.Message;
            _messageArmedAt = DateTime.Now.AddMilliseconds(600);
            ShowTransient(Mode.Message, _settings.NotifySeconds);
            if (already && resize) ApplyMode(Mode.Message, force: true);
        }

        void EndMessage()
        {
            if (_transient == Mode.Message) _transient = null;
            UpdateMode();
        }

        /// <summary>Reading it is enough: a message under your pointer stays, and counts as seen.</summary>
        void TickMessages()
        {
            if (_mode != Mode.Message || _message == null || !MessagePanel.IsMouseOver) return;
            _missed.Remove(_message.Id);
            var stay = DateTime.Now.AddSeconds(1.5);
            if (_transientUntil < stay) _transientUntil = stay;
        }

        async void SetAppIcon(Image image, FrameworkElement glyph, string appId, Func<bool> still)
        {
            image.Source = null;
            glyph.Visibility = Visibility.Visible;
            var icon = await Task.Run(() => AppLookup.Icon(appId));
            if (icon == null || !still()) return;
            image.Source = icon;
            glyph.Visibility = Visibility.Collapsed;
        }

        void OpenMessage(AppMessage m)
        {
            _missed.Remove(m.Id);
            if (_transient == Mode.Message) _transient = null;
            if (_expanded) Collapse(); else UpdateMode();
            if (m.AppId.Length > 0 && (QuickControls.Dry || !AppLookup.BringForward(m.AppId)))
                QuickControls.Launch("explorer.exe", @"shell:AppsFolder\" + m.AppId);
            _feed.Remove(m);
        }

        /// <summary>Copies a one-time code and keeps it out of clipboard histories, this one's included.</summary>
        void CopyCode(string code)
        {
            if (code == null) return;
            var data = new DataObject();
            data.SetText(code);
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new System.IO.MemoryStream(new byte[4]));
            data.SetData("CanIncludeInClipboardHistory", new System.IO.MemoryStream(new byte[4]));
            data.SetData("CanUploadToCloudClipboard", new System.IO.MemoryStream(new byte[4]));
            if (QuickControls.Dry) { QuickControls.Log.Add("copy " + code); return; }
            try { Clipboard.SetDataObject(data, true); if (_message != null) _missed.Remove(_message.Id); } catch { }
        }

        // ------------------------------------------------------------------ the list

        void OnFeedChanged()
        {
            if (_shuttingDown) return;
            // Read in the app itself: the app takes its notification out of the list, so it is no longer missed.
            var there = _feed.Current.Select(m => m.Id).ToHashSet();
            _missed.RemoveWhere(id => !there.Contains(id));
            if (_expanded && _tabPanel == MessagesTab) RenderFeed();
            UpdateBubble();
        }

        void ShowMessages()
        {
            _missed.Clear();
            _feed.Check();
            RenderFeed();
        }

        /// <summary>As tall as its messages, up to four and a hint of the next.</summary>
        double FeedHeight => FeedList.Children.Count switch { <= 2 => 228, 3 => 254 + FeedLines, 4 => 308 + FeedLines, _ => 330 };
        /// <summary>On paper every row has an outline, which takes room too.</summary>
        double FeedLines => Tones.Paper ? 4 * FeedList.Children.Count : 0;

        void RenderFeed()
        {
            // Rebuilding a row in the middle of a click would swallow the click, so wait for the release.
            _feedStale = FeedList.IsMouseOver && Mouse.LeftButton == MouseButtonState.Pressed;
            if (_feedStale) { Later(150, () => { if (_feedStale && _expanded && _tabPanel == MessagesTab) RenderFeed(); }); return; }
            _missed.Clear();
            var list = Listed().Take(50).ToList();
            FeedList.Children.Clear();
            foreach (var m in list) FeedList.Children.Add(FeedRow(m));
            BtnFeedClear.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            FeedEmpty.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ResizeExpanded();
            FeedEmpty.Cursor = _settings.Notify ? null : Cursors.Hand;
            FeedEmptyTitle.Text = !_settings.Notify ? "Notifications are off here" : "Nothing new";
            FeedEmptyText.Text = !_settings.Notify ? "Click to turn them on"
                : !NotificationFeed.WindowsShowsThem ? "Notifications are turned off in Windows Settings"
                : !_feed.Allowed ? "Windows doesn't let the island read them. See Settings > Privacy & security > Notifications"
                : "What your apps tell you shows up here";
        }

        FrameworkElement FeedRow(AppMessage m)
        {
            var image = new Image { Width = 26, Height = 26 };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var glyph = new TextBlock { Text = "\uEA8F", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 16, Foreground = Res("Secondary"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var icon = new Grid { Width = 26, Height = 26, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 11, 0), ToolTip = m.App };
            icon.Children.Add(glyph); icon.Children.Add(image);
            SetAppIcon(image, glyph, m.AppId, () => true);

            var title = new TextBlock { Text = m.Title, FontSize = 12.5, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = IsRtl(m.Title) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left };
            string body = InCall ? "Hidden while your camera or microphone is on" : m.Body;
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(title);
            if (body.Length > 0)
                text.Children.Add(new TextBlock { Text = body, FontSize = 11.5, Foreground = Res("Secondary"), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(0, 1, 0, 0), FlowDirection = IsRtl(body) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left });

            var time = new TextBlock { Text = m.At.Date == DateTime.Today ? m.At.ToString("t") : m.At.ToString("ddd"), FontSize = 11, Foreground = Res("Secondary"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 4, 0) };
            Button Act(string g, string tip, Action run)
            {
                var b = new Button { Style = (Style)FindResource("IconButton"), Width = 26, Height = 26, FontSize = 11, Content = g, ToolTip = tip };
                System.Windows.Automation.AutomationProperties.SetName(b, tip);
                b.Click += (_, _) => run();
                return b;
            }
            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 0, 0, 0) };
            string code = InCall ? null : NotificationFeed.CodeIn(m.Title, m.Body);
            if (code != null) acts.Children.Add(Act("\uE8C8", "Copy " + code, () => { CopyCode(code); Flash("Copied " + code); }));
            if (m.AppId.Length > 0) acts.Children.Add(Act("\uE7ED", "Stop showing " + m.App, () => { _settings.NotifyMuted.Add(m.AppId); _settings.NotifyApps[m.AppId] = m.App; _settings.Save(); RenderFeed(); UpdateBubble(); }));
            acts.Children.Add(Act("\uE711", "Remove", () => _feed.Remove(m)));

            var dock = new DockPanel();
            DockPanel.SetDock(icon, Dock.Left); DockPanel.SetDock(acts, Dock.Right); DockPanel.SetDock(time, Dock.Right);
            dock.Children.Add(icon); dock.Children.Add(acts); dock.Children.Add(time); dock.Children.Add(text);
            var row = new Box { Background = Res("Card"), Round = 14, Padding = new Thickness(11, 7, 8, 8), Margin = new Thickness(0, 0, 0, 6), MinHeight = 46, Cursor = Cursors.Hand, Child = dock, Tag = m }; Tones.Rim(row);
            row.MouseEnter += (_, _) => { acts.Visibility = Visibility.Visible; time.Visibility = Visibility.Collapsed; };
            row.MouseLeave += (_, _) => { acts.Visibility = Visibility.Collapsed; time.Visibility = Visibility.Visible; };
            row.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenMessage(m); };
            return row;
        }

        // ------------------------------------------------------------------ settings

        void BuildNotify()
        {
            Card(null, Toggle("notify", "Show Windows notifications", "Messages, mail and whatever else your apps tell you", _settings.Notify, v =>
            {
                _settings.Notify = v;
                ApplyMessageSettings();
                Later(400, () => { if (_setShown == "notify") RebuildSettingsPage(); });
            }));
            if (!_settings.Notify) return;
            if (!NotificationFeed.WindowsShowsThem)
                Card(null, Row("Notifications are turned off in Windows", "Until you turn them on, there is nothing to show", SetPill("Open Windows Settings", () => QuickControls.Launch("ms-settings:notifications"), true)));
            else if (!_feed.Allowed)
                Card(null, Row("Windows doesn't let the island read them", "Allow desktop apps to see your notifications", SetPill("Open Windows Settings", () => QuickControls.Launch("ms-settings:privacy-notifications"), true)));

            WindowsPopups.TurnedOffByYou(_settings);
            Card("When one comes in",
                Toggle("notifyonly", "Only on the island", "Turns on Do not disturb in Windows while the island runs, so its own pop-ups stay away", _settings.NotifyOnlyHere, v =>
                {
                    _settings.NotifyOnlyHere = v;
                    if (WindowsPopups.Apply(_settings) || !v) return;
                    _settings.NotifyOnlyHere = false;
                    Later(50, () => { Flash("Windows doesn't allow it"); if (_setShown == "notify") RebuildSettingsPage(); });
                }),
                Choice("notifyshows", "Show", null, _settings.NotifyShows, v => _settings.NotifyShows = v, ("Everything", "all"), ("Who it's from", "sender"), ("Only the app", "app")),
                Choice("notifyseconds", "For", "It stays while you point at it", _settings.NotifySeconds, v => _settings.NotifySeconds = v, ("4 s", 4), ("6 s", 6), ("10 s", 10)),
                Toggle("notifybubble", "Keep a bubble for missed ones", "Until you open the list, or read them in the app", _settings.NotifyBubble, v => { _settings.NotifyBubble = v; UpdateBubble(); }));
            Card("Staying private and quiet",
                Toggle("notifycall", "Hide the text in calls", "While an app uses your camera or microphone", _settings.NotifyCallPrivate, v => { _settings.NotifyCallPrivate = v; CheckPrivacy(); }),
                Toggle("notifyfocus", "Wait during a focus round", "They go to the bubble and the list", _settings.NotifyFocusQuiet, v => _settings.NotifyFocusQuiet = v));

            var apps = _settings.NotifyApps.OrderBy(a => a.Value, StringComparer.CurrentCultureIgnoreCase).ToList();
            Card("Apps", apps.Count == 0
                ? new[] { Row("None yet", "Each app is added here the first time it tells you something", null) }
                : apps.Select(a => Toggle("app:" + a.Key, a.Value, null, !_settings.NotifyMuted.Contains(a.Key), v =>
                {
                    if (v) _settings.NotifyMuted.RemoveAll(x => x == a.Key); else if (!_settings.NotifyMuted.Contains(a.Key)) _settings.NotifyMuted.Add(a.Key);
                    UpdateBubble();
                })).ToArray());
            Note("With “Only on the island”, calls from your apps show here as well: click one to open the app and answer. Alarms still pop up. Windows' notification sounds are quiet.");
        }
    }
}
