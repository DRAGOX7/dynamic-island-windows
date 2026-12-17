using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Controls;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        AudioService _audio;
        BrightnessService _brightness;
        readonly BatteryService _battery = new();
        bool _mixerDragging;
        DateTime _lastBrightnessSet;

        void InitSystem()
        {
            _audio = new AudioService(Dispatcher);
            _audio.Init();
            _audio.VolumeChanged += (v, muted) =>
            {
                if (_expanded) { if (_tabPanel == MixerTab && !MasterSlider.IsDragging) ShowMaster(v, muted); return; }
                if (_settings.Hud) ShowHud(VolumeGlyph(v, muted), muted ? 0 : v);
            };

            _brightness = new BrightnessService(Dispatcher);
            _brightness.Changed += b =>
            {
                if (_expanded) { if (!BrightSlider.IsDragging) { BrightSlider.Value = b / 100.0; BrightPct.Text = $"{b}%"; } return; }
                if (_settings.Hud) ShowHud("", b / 100.0);
            };
            _brightness.Start();

            _battery.Changed += UpdateBatteryUi;
            _battery.ChargerConnected += () =>
            {
                if (!_settings.ShowCharger) return;
                ChgPct.Text = $"{Math.Round(_battery.Level * 100)}%";
                ChgBattery.Level = _battery.Level;
                ShowTransient(Mode.Charging, 2.8);
            };
            _battery.ChargerConnected += () => { if (_lowBatteryShown && _transient == Mode.Alert) DismissAlert(); _lowBatteryShown = false; }; // plugged in: done
            _battery.Changed += () => { if (BatteryLow != (_bubble == "battery")) UpdateBubble(); };
            _battery.WarnAt = _settings.LowBatteryAt;
            _battery.LowBattery += ShowLowBattery;
            Resources["RedDim"] = new SolidColorBrush(Color.FromArgb(0x3D, 0xFF, 0x45, 0x3A));
            _battery.Start();

            OutputPick.MouseLeftButtonUp += (_, e) => { e.Handled = true; ShowOutputs(!_outputsOpen); };
            OutputPick.MouseEnter += (_, _) => OutputPick.Background = (Brush)FindResource("Fill2");
            OutputPick.MouseLeave += (_, _) => OutputPick.Background = Brushes.Transparent;
            MasterSlider.ValueChanging += (_, v) => { _audio.SetVolume((float)v); MasterPct.Text = $"{Math.Round(v * 100)}%"; MasterIcon.Content = VolumeGlyph((float)v, false); };
            MasterIcon.Click += (_, _) => { _audio.ToggleMute(); ShowMaster(_audio.Volume, _audio.Muted); };
            BrightSlider.ValueChanging += (_, v) =>
            {
                BrightPct.Text = $"{Math.Round(v * 100)}%";
                if ((DateTime.Now - _lastBrightnessSet).TotalMilliseconds > 90) { _lastBrightnessSet = DateTime.Now; _brightness.Set((int)Math.Round(v * 100)); }
            };
            BrightSlider.ValueCommitted += (_, v) => _brightness.Set((int)Math.Round(v * 100));
        }

        bool _lowBatteryShown;

        /// <summary>Below 10% and not plugged in: a red battery stays beside the island.</summary>
        bool BatteryLow => _settings.LowBatteryAt > 0 && _battery is { HasBattery: true, PluggedIn: false } && _battery.Level <= 0.105;

        /// <summary>At the level you chose, then at 10% and 5%: how much is left and about how long it lasts, and Windows' energy saver
        /// one click away. The last one stays until you close it or plug in.</summary>
        void ShowLowBattery(int pct)
        {
            if (_settings.LowBatteryAt <= 0) return;
            string time = _battery.Remaining is TimeSpan r && r.TotalMinutes >= 1
                ? " · about " + (r.TotalMinutes >= 60 ? $"{(int)r.TotalHours} hr" + (r.Minutes > 0 ? $" {r.Minutes} min" : "") : $"{(int)r.TotalMinutes} min") + " left"
                : " left";
            ShowAlert(pct <= 5 ? "PLUG IN SOON" : "LOW BATTERY", $"{pct}%{time}", "\ueba0", "Red", "RedDim",
                secondary: () => QuickControls.Launch("ms-settings:batterysaver"), secondaryGlyph: "\ue863", secondaryTip: "Energy saver settings",
                autoClose: pct <= 5 ? 0 : 10);
            AlertBattery.Level = pct / 100.0;
            AlertBattery.Visibility = Visibility.Visible;
            AlertIcon.Visibility = Visibility.Collapsed;
            _lowBatteryShown = true;
        }

        static string VolumeGlyph(float v, bool muted) =>
            muted || v <= 0.001 ? "" : v < 0.34 ? "" : v < 0.67 ? "" : "";

        /// <summary>Volume / brightness sneak peek: the island widens and shows a live bar.</summary>
        void ShowHud(string glyph, double value)
        {
            HudIcon.Text = glyph;
            var anim = new DoubleAnimation(value, TimeSpan.FromMilliseconds(ReducedMotion ? 0 : 160))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
            if (_mode != Mode.Hud) { HudBar.BeginAnimation(PillSlider.ValueProperty, null); HudBar.Value = value; }
            else HudBar.BeginAnimation(PillSlider.ValueProperty, anim);
            HudPct.Text = $"{Math.Round(value * 100)}";
            ShowTransient(Mode.Hud, 1.6);
        }

        void ShowMaster(float v, bool muted)
        {
            MasterSlider.Value = v;
            MasterPct.Text = muted ? "Muted" : $"{Math.Round(v * 100)}%";
            MasterIcon.Content = VolumeGlyph(v, muted);
        }

        // ---------- where the sound goes ----------

        bool _outputsOpen;

        /// <summary>Swaps the list of apps for a list of speakers and headphones, and back.</summary>
        async void ShowOutputs(bool on)
        {
            if (on == _outputsOpen) return;
            _outputsOpen = on;
            OutputArrow.Text = on ? "\uE70E" : "\uE70D";
            if (!on) { if (_tabPanel == MixerTab) RefreshMixer(); return; }
            AppsList.Children.Clear();
            var all = await System.Threading.Tasks.Task.Run(SoundOutputs.List);
            if (!_outputsOpen) return;
            foreach (var o in all) AppsList.Children.Add(OutputRow(o));
            if (all.Count == 0) AppsList.Children.Add(new TextBlock { Text = "No speakers or headphones found", Foreground = (Brush)FindResource("Secondary"), FontSize = 11.5, Margin = new Thickness(2, 6, 0, 6) });
        }

        FrameworkElement OutputRow(SoundOutput o)
        {
            var tick = new TextBlock { Text = o.Current ? "\uE73E" : "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0) };
            var dock = new DockPanel();
            DockPanel.SetDock(tick, Dock.Right);
            dock.Children.Add(tick);
            dock.Children.Add(new TextBlock { Text = "\uE7F5", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, Width = 28, VerticalAlignment = VerticalAlignment.Center });
            dock.Children.Add(new TextBlock { Text = o.Name, FontSize = 12.5, FontWeight = o.Current ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var row = new Border { Height = 30, CornerRadius = new CornerRadius(9), Padding = new Thickness(6, 0, 0, 0), Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand, Child = dock, Tag = o.Id };
            row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("Fill2");
            row.MouseLeave += (_, _) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += async (_, e) =>
            {
                e.Handled = true;
                bool ok = o.Current || await System.Threading.Tasks.Task.Run(() => SoundOutputs.Use(o.Id));
                if (!ok) { tick.Text = "\uE7BA"; row.ToolTip = "Windows didn't allow the switch"; return; }
                ShowOutputs(false);
                Later(500, () => { if (_expanded && _tabPanel == MixerTab && !_outputsOpen) RefreshMixer(); }); // Windows announces the new one a moment later
            };
            return row;
        }

        void RefreshMixer()
        {
            if (_outputsOpen) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => App.Trace($" R mixer opened in {sw.ElapsedMilliseconds} ms")));
            DeviceName.Text = _audio.DeviceName;
            ShowMaster(_audio.Volume, _audio.Muted);
            BrightRow.Visibility = _brightness.Supported ? Visibility.Visible : Visibility.Collapsed;
            if (_brightness.Supported) { BrightSlider.Value = _brightness.Level / 100.0; BrightPct.Text = $"{_brightness.Level}%"; }

            AppsList.Children.Clear();
            var sessions = _audio.GetSessions();
            if (sessions.Count == 0)
            {
                AppsList.Children.Add(new TextBlock { Text = "No apps are playing sound", Foreground = (Brush)FindResource("Secondary"), FontSize = 11.5, Margin = new Thickness(2, 6, 0, 6) });
                return;
            }
            foreach (var s in sessions)
            {
                var grid = new Grid { Height = 30 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(34) });

                FrameworkElement icon = s.Icon != null
                    ? new Image { Source = s.Icon, Width = 18, Height = 18 }
                    : Glyph("");
                icon.HorizontalAlignment = HorizontalAlignment.Left;
                icon.VerticalAlignment = VerticalAlignment.Center;
                grid.Children.Add(icon);

                var name = new TextBlock { Text = s.Name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 10, 0) };
                Grid.SetColumn(name, 1);
                grid.Children.Add(name);

                float vol; bool muted;
                try { vol = s.Volume; muted = s.Muted; } catch { continue; }
                var slider = new PillSlider { Height = 16, TrackHeight = 6, Value = vol, VerticalAlignment = VerticalAlignment.Center, Opacity = muted ? 0.4 : 1 };
                var session = s;
                var lastSet = DateTime.MinValue;
                slider.ValueChanging += (_, v) =>
                {
                    _mixerDragging = true;
                    // Hundreds of sessions take ~20 ms to update, so pace it while dragging; the commit sets the final value.
                    if ((DateTime.Now - lastSet).TotalMilliseconds < 50) return;
                    lastSet = DateTime.Now;
                    session.Volume = (float)v;
                };
                slider.ValueCommitted += (_, v) => { _mixerDragging = false; session.Volume = (float)v; };
                Grid.SetColumn(slider, 2);
                grid.Children.Add(slider);

                var mute = new Button { Style = (Style)FindResource("IconButton"), Width = 26, Height = 26, FontSize = 12, Content = muted ? "" : "", HorizontalAlignment = HorizontalAlignment.Right };
                mute.Click += (_, _) =>
                {
                    try
                    {
                        session.Muted = !session.Muted;
                        mute.Content = session.Muted ? "" : "";
                        slider.Opacity = session.Muted ? 0.4 : 1;
                    }
                    catch { }
                };
                Grid.SetColumn(mute, 3);
                grid.Children.Add(mute);
                AppsList.Children.Add(grid);
            }
        }

        void UpdateBatteryUi()
        {
            bool has = _battery.HasBattery;
            int pct = (int)Math.Round(_battery.Level * 100);
            HdrBattery.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            HdrBattPct.Text = $"{pct}%";
            HdrBatt.Level = _battery.Level;
            HdrBatt.Charging = _battery.Charging;

            BattIconBig.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            BattIconBig.Level = _battery.Level;
            BattIconBig.Charging = _battery.Charging;
            if (!has)
            {
                BattBig.Text = "AC";
                BattStatus.Text = "No battery · plugged in";
                return;
            }
            BattBig.Text = $"{pct}%";
            BattStatus.Text = _battery.PluggedIn
                ? (_battery.Charging ? "Charging" : _battery.Level >= 0.99 ? "Fully charged" : "Plugged in, not charging")
                : _battery.Remaining is TimeSpan r ? $"{(int)r.TotalHours}h {r.Minutes}m left" : "On battery";
        }
    }
}
