using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>Things that show up on the closed island by themselves: downloads, Bluetooth devices, and Claude Code asking for permission.</summary>
    public partial class MainWindow
    {
        DownloadWatcher _downloads;
        DeviceConnections _devices;
        readonly List<PermissionPrompt> _asks = new();
        PermissionPrompt _askShown;
        bool _noticeHasActions;

        void InitLive()
        {
            _downloads = new DownloadWatcher(Dispatcher);
            _downloads.Changed += UpdateMode;
            _downloads.Finished += OnDownloadFinished;
            _devices = new DeviceConnections(Dispatcher);
            _devices.Changed += async (name, connected) =>
            {
                ShowDevice(name, connected);
                if (!connected) return;
                // Reading the level takes a moment, so it joins the notice when it is known.
                int? level = await BluetoothBattery.OfAsync(name);
                if (level != null && _mode == Mode.Notice && NoticeTitle.Text == name) NoticeDetail.Text = $"Connected, {level}%";
            };
            void ShowDevice(string name, bool connected) => ShowNotice(connected ? "" : "", connected ? "Blue" : "Secondary", name, connected ? "Connected" : "Disconnected", 3);
            ApplyLiveSettings();
            _small.LanguageChanged += (own, english) => Mention("\uE765", "Accent", own, own == english ? "Keyboard" : english);
            _small.CapsChanged += on => Mention("\uE84A", on ? "Accent" : "Secondary", "Caps Lock", on ? "On" : "Off");
            _small.OnlineChanged += on => Mention(on ? "\uE701" : "\uEB5E", on ? "Green" : "Orange", on ? "Back online" : "No internet", "", on ? 2.5 : 4);

            _agents.PermissionAsked += OnPermissionAsked;
            _agents.PermissionGone += p => { _asks.Remove(p); ShowNextAsk(); };
            BtnAllow.Click += (_, _) => _askShown?.Allow();
            BtnDeny.Click += (_, _) => _askShown?.Deny();
            BtnAskLater.Click += (_, _) => _askShown?.Release();
            InitQuestions();
            BtnApprovals.Click += (_, _) => UpdateConnectUi(ClaudeHooks.SetApprovals(!ClaudeHooks.ApprovalsInstalled()));
        }

        readonly SmallThings _small = new();
        bool _noticeSmall;

        /// <summary>As wide as its few words need, and never narrower than the island at rest.</summary>
        double SmallNoticeWidth
        {
            get
            {
                var any = new Size(double.PositiveInfinity, double.PositiveInfinity);
                double w = 40;
                foreach (var t in new[] { NoticeTitle, NoticeDetail }) { t.Measure(any); w += t.DesiredSize.Width; }
                return Math.Clamp(Math.Ceiling(w) + 6, 190, 340);
            }
        }

        /// <summary>A short word about something small. It never takes the place of something that waits for your answer.</summary>
        void Mention(string glyph, string color, string title, string detail, double seconds = 1.4)
        {
            if (_expanded) { Flash(detail is "On" or "Off" ? $"{title} {detail.ToLowerInvariant()}" : title); return; }
            if (Asking || _hiddenForFullscreen || (_transient is Mode.Notice or Mode.Message or Mode.AgentDone && DateTime.Now < _transientUntil && !_noticeSmall)) return;
            ShowNotice(glyph, color, title, detail, seconds);
            if (_mode != Mode.Notice) return;
            _noticeSmall = true;
            ApplyMode(Mode.Notice, force: true);
        }

        void ApplyLiveSettings()
        {
            if (_settings.ShowDownloads) _downloads.Start(); else _downloads.Stop();
            if (_settings.ShowDevices) _devices.Start(); else _devices.Stop();
            if (_jobs != null) { if (_settings.ShowJobs) _jobs.Start(); else _jobs.Stop(); }
            UpdateMode();
        }

        // ------------------------------------------------------------------ notices

        void FillNotice(string glyph, string color, string title, string detail, params (string glyph, string tip, Action run)[] actions)
        {
            NoticeLoad.Visibility = Visibility.Collapsed;
            NoticeIcon.Visibility = Visibility.Visible;
            NoticeIcon.Text = glyph;
            NoticeIcon.Foreground = (Brush)FindResource(color);
            NoticeTitle.Text = title;
            NoticeDetail.Text = detail;
            NoticeActions.Children.Clear();
            _noticeSmall = false;
            _noticeHasActions = actions.Length > 0;
            foreach (var (g, tip, run) in actions)
            {
                var b = new Button { Style = (Style)FindResource("IconButton"), Width = 24, Height = 24, FontSize = 12, Content = g, ToolTip = tip, Margin = new Thickness(2, 0, 0, 0) };
                b.Click += (_, _) => { _transient = null; UpdateMode(); run(); };
                NoticeActions.Children.Add(b);
            }
        }

        void ShowNotice(string glyph, string color, string title, string detail, double seconds, params (string, string, Action)[] actions)
        {
            if (_expanded || _prompting || _transient == Mode.Alert || _askShown != null || _questionShown != null) return;
            bool wasSmall = _noticeSmall;
            FillNotice(glyph, color, title, detail, actions);
            ShowTransient(Mode.Notice, seconds);
            if (wasSmall && _mode == Mode.Notice) ApplyMode(Mode.Notice, force: true); // it needs its full width back
        }

        void OnDownloadFinished(string path)
        {
            if (_bubble == "download") { _downloaded = path; _downloadedUntil = DateTime.Now.AddSeconds(2.4); }
            ShowNotice("", "Green", System.IO.Path.GetFileName(path), "Downloaded", 6,
                ("", "Keep on the shelf", () => { AddFiles(new[] { path }); }),
                ("", "Show in folder", () => QuickControls.Launch("explorer.exe", $"/select,\"{path}\"")));
        }

        void UpdateDownload()
        {
            if (_downloads.Current is not { } d) { UpdateMode(); return; }
            FillNotice("", "Blue", d.Name, (_downloads.Count > 1 ? $"{_downloads.Count} files · " : "") + SystemPulse.Size(d.Bytes));
            NoticeIcon.Visibility = Visibility.Collapsed;
            NoticeLoad.Arrow = true;
            NoticeLoad.Fraction = null;
            NoticeLoad.Visibility = Visibility.Visible;
        }

        void TickLive()
        {
            _small.Tick(_settings.ShowLanguage, _settings.ShowCapsLock, _settings.ShowInternet);
            if (_mode == Mode.Download && _tickCount % 5 == 0) UpdateDownload();
            if (_bubble == "downloaded" && DateTime.Now >= _downloadedUntil) UpdateBubble();
            if (_askShown != null && !BtnDeny.IsEnabled && DateTime.Now >= _askArmedAt)
            {
                BtnDeny.IsEnabled = true;
                BtnAllow.IsEnabled = !_askShown.TooLong;
            }
        }

        // ------------------------------------------------------------------ Claude Code permission

        DateTime _askArmedAt;

        void OnPermissionAsked(PermissionPrompt p)
        {
            // Covering a game, a presentation or the text you are reading out is not worth it: Claude asks in its own window instead.
            if (_hiddenForFullscreen || _prompting) { p.Release(); return; }
            _asks.Add(p);
            ShowNextAsk();
        }

        void ShowNextAsk()
        {
            var next = _asks.FirstOrDefault();
            AskCount.Text = _asks.Count > 1 ? $"1 of {_asks.Count}" : "";
            if (next == _askShown) return;
            _askShown = next;
            if (next != null)
            {
                BtnAskLater.Content = "Answer in " + next.Session.Agent;
                BtnAskLater.ToolTip = $"Close this and decide in {next.Session.Agent}'s own window";
                AskTitle.Text = $"{next.Session.Agent} wants to {next.Action}";
                AskProject.Text = string.IsNullOrEmpty(next.Session.Project) ? "" : "  " + next.Session.Project;
                AskDetail.Text = next.Detail.Length > 0 ? next.Detail : next.Tool;
                AskScroll.ScrollToTop();
                AskTooLong.Visibility = next.TooLong ? Visibility.Visible : Visibility.Collapsed;
                // It can appear under a pointer that is already clicking. Wait a moment before a click counts.
                BtnAllow.IsEnabled = BtnDeny.IsEnabled = false;
                _askArmedAt = DateTime.Now.AddMilliseconds(700);
            }
            UpdateMode();
            if (_expanded && _tabPanel == AgentsTab) RenderAgents();
        }

        bool HasAsk(AgentSession s) => _asks.Any(a => a.Session == s) || _questions.Any(q => q.Session == s);

        // ------------------------------------------------------------------ system pulse

        readonly SystemPulse _pulse = new();

        void StartPulse() { _pulse.Reset(); ShowPulse(); }

        void TickPulse()
        {
            if (!_expanded || _tabPanel != WidgetsTab || _tickCount % 5 != 0) return;
            _pulse.Sample();
            ShowPulse();
        }

        void ShowPulse()
        {
            CpuText.Text = $"{Math.Round(_pulse.Cpu * 100)}%";
            CpuBar.Value = _pulse.Cpu;
            MemText.Text = $"{_pulse.MemoryUsedGb:0.0} GB";
            MemBar.Value = _pulse.Memory;
            NetDown.Text = _pulse.Online ? $"↓ {SystemPulse.Size(_pulse.DownPerSecond)}/s" : "Offline";
            NetUp.Text = _pulse.Online ? $"↑ {SystemPulse.Size(_pulse.UpPerSecond)}/s" : "";
        }
    }
}
