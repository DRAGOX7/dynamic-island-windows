using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>The Controls tab: Windows switches, a screenshot button and your own shortcuts.</summary>
    public partial class MainWindow
    {
        /// <summary>A tile you can put on the Controls tab. About is the small text beside its name in Settings.</summary>
        sealed record TileDef(string Id, string Glyph, string Name, string About, Func<FrameworkElement> Build);
        readonly System.Collections.Generic.List<TileDef> _tiles = new();

        QuickControls _controls;
        readonly System.Collections.Generic.List<Action> _tileRefresh = new();

        void InitControls()
        {
            _controls = new QuickControls(Dispatcher);
            _controls.Changed += RefreshTiles;

            AddTile("wifi", "", "Wi-Fi", "Accent", () => _controls.Wifi, async on => await _controls.SetWifi(on), "ms-settings:network-wifi");
            AddTile("bluetooth", "", "Bluetooth", "Accent", () => _controls.Bluetooth, async on => await _controls.SetBluetooth(on), "ms-settings:bluetooth");
            AddTile("mic", "", "Microphone", "SwitchOn", () => _controls.Microphone, on => _controls.SetMicrophone(on), "ms-settings:sound", offGlyph: "", offText: "Muted");
            AddTile("dark", "", "Dark mode", "Accent", () => _controls.DarkMode, on => _controls.DarkMode = on, "ms-settings:colors");
            AddTile("captions", "", "Live captions", "SwitchOn", () => _controls.LiveCaptions, on => _controls.SetLiveCaptions(on), "ms-settings:easeofaccess-closedcaptioning");
            AddTile("shot", "", "Screenshot", null, null, null, null, "Pick an area", TakeScreenshot);
            AddTile("airplane", "", "Airplane mode", null, null, null, "ms-settings:network-airplanemode", "Open settings");
            AddTile("energy", "", "Energy saver", null, null, null, "ms-settings:batterysaver", "Open settings");

            AddTile("awake", "\uEC32", "Keep awake", "Accent", () => KeepAwake.On, on => { if (on != KeepAwake.On) ToggleAwake(); }, "ms-settings:powersleep", about: "no sleep, screen stays on");
            AddTile("ocr", "\uE8E9", "Copy text", null, null, null, null, "From the screen", CopyTextFromScreen);
            AddTile("colour", "\uEF3C", "Pick a colour", null, null, null, null, "From the screen", PickColour);
            AddTile("mute", "\uE767", "Sound", "SwitchOn", () => !_audio.Muted, _ => _audio.ToggleMute(), "ms-settings:sound", offGlyph: "\uE74F", offText: "Muted");
            AddTile("output", "\uE7F6", "Switch output", null, null, null, null, "Next speaker", NextOutput, about: "next speaker or headphones");
            AddTile("mirror", "\uE722", "Mirror", null, null, null, null, "Check your look", OpenMirror);
            AddTile("prompter", "\uE7BC", "Teleprompter", null, null, null, null, "Reads your note", TogglePrompter, about: "rolls your note past");
            AddTile("translateclip", "\uE8C1", "Translate", null, null, null, null, "What you copied", TranslateClipboard);
            AddTile("todo", "\uE73A", "New to-do", null, null, null, null, "Write it down", () => OpenTab(TabNotes));
            AddTile("focus", "\uE823", "Focus", "Accent", () => _timer.FocusActive, _ => ToggleClock(SegFocus, TimerService.Kind.Focus), null, offText: "Start a session");
            AddTile("hidden", "\uE7B3", "Private island", "Accent", () => _settings.HideFromCapture, SetHideFromCapture, null, about: "left out of screen sharing");
            AddTile("bluelight", "\uF08C", "Night light", null, null, null, "ms-settings:nightlight", "Open settings");
            RenderTiles();

            ShortcutScroll.PreviewMouseWheel += (_, e) => { ShortcutScroll.ScrollToHorizontalOffset(ShortcutScroll.HorizontalOffset - e.Delta * 0.8); e.Handled = true; };
            BtnShortcutAdd.Click += (_, _) => ShowShortcutEditor(true);
            BtnShortcutCancel.Click += (_, _) => ShowShortcutEditor(false);
            BtnShortcutSave.Click += (_, _) => SaveShortcut();
            BtnShortcutBrowse.Click += (_, _) => BrowseShortcut();
            WireField(ShortcutInput, ShortcutBox, ShortcutHint, onEnter: SaveShortcut);
            RenderShortcuts();
        }

        async void RefreshControls()
        {
            RefreshTiles();
            await _controls.StartAsync();
        }

        void RefreshTiles() { foreach (var r in _tileRefresh) r(); }

        /// <summary>One tile. With a state it is a switch (right-click opens its settings page); without one it is a button.</summary>
        void AddTile(string id, string glyph, string name, string onColor, Func<bool?> state, Action<bool> set, string settingsPage,
                     string subtitle = null, Action action = null, string offGlyph = null, string offText = "Off", string about = null) =>
            _tiles.Add(new TileDef(id, glyph, name, about ?? subtitle?.ToLowerInvariant(), () => MakeTile(glyph, name, onColor, state, set, settingsPage, subtitle, action, offGlyph, offText)));

        int TileRows => Math.Max(1, (ControlTiles.Children.Count + 3) / 4);

        void RenderTiles()
        {
            _tileRefresh.Clear();
            ControlTiles.Children.Clear();
            foreach (var t in _settings.Tiles.Select(id => _tiles.FirstOrDefault(d => d.Id == id)).Where(d => d != null).Distinct().Take(MaxTiles)) ControlTiles.Children.Add(t.Build());
        }

        FrameworkElement MakeTile(string glyph, string name, string onColor, Func<bool?> state, Action<bool> set, string settingsPage,
                                  string subtitle, Action action, string offGlyph, string offText)
        {
            var icon = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var circle = new Border { Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Background = (Brush)FindResource("Fill1"), Child = icon };
            var sub = new TextBlock { FontSize = 11, Foreground = (Brush)FindResource("Secondary"), Text = subtitle ?? "", TextTrimming = TextTrimming.CharacterEllipsis };
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 0, 0) };
            text.Children.Add(new TextBlock { Text = name, FontSize = 12, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
            text.Children.Add(sub);
            var dock = new DockPanel();
            DockPanel.SetDock(circle, Dock.Left);
            dock.Children.Add(circle);
            dock.Children.Add(text);
            var card = (Brush)FindResource("Card");
            var tile = new Border { Background = card, CornerRadius = new CornerRadius(15), Margin = new Thickness(3), Padding = new Thickness(9, 0, 8, 0), Height = 46, Cursor = Cursors.Hand, Child = dock, Tag = name };
            tile.MouseEnter += (_, _) => tile.Background = (Brush)FindResource("Fill1");
            tile.MouseLeave += (_, _) => tile.Background = card;

            void Refresh()
            {
                if (state == null) return;
                bool? on = state();
                circle.Background = on == true ? (Brush)FindResource(onColor) : (Brush)FindResource("Fill1");
                icon.Text = on == false && offGlyph != null ? offGlyph : glyph;
                sub.Text = on switch { true => "On", false => offText, _ => "Not available" };
                tile.Opacity = on == null ? 0.5 : 1;
            }
            if (state != null) _tileRefresh.Add(Refresh);
            Refresh();

            tile.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                if (action != null) { action(); return; }
                if (state == null) { OpenAndClose(settingsPage); return; }
                if (state() is not bool now) return;
                set(!now);
                Refresh();
                RefreshTiles();
                // Some of these take a moment to really change.
                Later(700, Refresh);
            };
            if (settingsPage != null)
            {
                tile.ToolTip = state == null ? "Windows only lets you switch this in Settings" : "Right-click for its settings";
                tile.MouseRightButtonUp += (_, e) => { e.Handled = true; OpenAndClose(settingsPage); };
            }
            return tile;
        }

        static void Later(int ms, Action a)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (_, _) => { t.Stop(); a(); };
            t.Start();
        }

        /// <summary>Opens something and gets the island out of its way.</summary>
        void OpenAndClose(string target)
        {
            string err = QuickControls.Launch(target);
            if (err == null) Collapse();
            else ShowAlert("COULDN'T OPEN", err, "", "Orange", "OrangeDim", autoClose: 5);
        }

        void TakeScreenshot()
        {
            Collapse();
            // Let the island fold away first, or it would be in the picture. The result lands in the clipboard history.
            Later(450, () => QuickControls.Launch("ms-screenclip:"));
        }

        // ------------------------------------------------------------------ shortcuts

        void ShowShortcutEditor(bool on)
        {
            ShortcutRow.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            ShortcutEditor.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            ShortcutInput.Text = "";
            ShortcutHint.Text = "Paste a link or a path";
            if (on) EnterTypingMode(ShortcutInput, ShortcutBox); else ExitTypingMode();
        }

        /// <summary>Turns what was typed into something Windows can open, or null.</summary>
        internal static string NormalizeTarget(string typed)
        {
            string s = (typed ?? "").Trim().Trim('"').Trim();
            if (s.Length == 0) return null;
            s = Environment.ExpandEnvironmentVariables(s);
            if (File.Exists(s) || Directory.Exists(s)) return s;
            if (Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "mailto" or "ms-settings") return s;
            // "youtube.com/feed": a web address without its https://
            if (!s.Contains(' ') && !s.Contains('\\') && !s.Contains(':') && s.IndexOf('.') is > 0 and var dot && dot < s.Length - 1
                && Uri.TryCreate("https://" + s, UriKind.Absolute, out var w) && Uri.CheckHostName(w.Host) == UriHostNameType.Dns) return "https://" + s;
            return null;
        }

        internal static string ShortcutName(string target)
        {
            if (target.StartsWith("http", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(target, UriKind.Absolute, out var u))
            {
                string host = u.Host.StartsWith("www.") ? u.Host[4..] : u.Host;
                return host;
            }
            string trimmed = target.TrimEnd('\\', '/');
            string ext = System.IO.Path.GetExtension(trimmed).ToLowerInvariant();
            string name = ext is ".lnk" or ".exe" or ".url" ? System.IO.Path.GetFileNameWithoutExtension(trimmed) : System.IO.Path.GetFileName(trimmed);
            return name.Length > 0 ? name : target;
        }

        void SaveShortcut() => AddShortcut(ShortcutInput.Text);

        void AddShortcut(string typed)
        {
            var target = NormalizeTarget(typed);
            if (target == null)
            {
                ShortcutInput.Text = "";
                ShortcutHint.Text = "That isn't a link or a path that exists";
                return;
            }
            if (!_settings.Shortcuts.Any(s => string.Equals(s.Target, target, StringComparison.OrdinalIgnoreCase)))
                _settings.Shortcuts.Add(new ShortcutItem { Name = ShortcutName(target), Target = target });
            _settings.Save();
            ShowShortcutEditor(false);
            RenderShortcuts();
            ShortcutScroll.ScrollToRightEnd();
        }

        void BrowseShortcut()
        {
            _dialogOpen = true; // the pointer is about to leave the island; stay open behind the dialog
            try
            {
                var dlg = new Microsoft.Win32.OpenFileDialog
                {
                    Title = "Choose an app or file", DereferenceLinks = false, CheckFileExists = true,
                    InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                };
                if (dlg.ShowDialog(this) == true) AddShortcut(dlg.FileName);
            }
            finally
            {
                _dialogOpen = false;
                if (!Root.IsMouseOver) _hoverClose.Start();
            }
        }
        bool _dialogOpen;

        void RenderShortcuts()
        {
            ShortcutList.Children.Clear();
            foreach (var s in _settings.Shortcuts) ShortcutList.Children.Add(MakeShortcut(s));
            ShortcutEmpty.Visibility = _settings.Shortcuts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        FrameworkElement MakeShortcut(ShortcutItem item)
        {
            bool web = item.Target.StartsWith("http", StringComparison.OrdinalIgnoreCase);
            var src = web ? null : Native.GetShellIcon(item.Target);
            FrameworkElement icon = src != null ? new Image { Source = src, Width = 22, Height = 22 } : Glyph(web ? "" : "");
            if (icon is TextBlock g) { g.FontSize = 17; g.HorizontalAlignment = HorizontalAlignment.Center; }
            var label = new TextBlock { Text = item.Name, FontSize = 10.5, Foreground = (Brush)FindResource("Secondary"), TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(icon);
            stack.Children.Add(label);
            var remove = new Button
            {
                Style = (Style)FindResource("IconButton"), Width = 16, Height = 16, FontSize = 7, Content = "", Background = new SolidColorBrush(Color.FromRgb(0x48, 0x48, 0x4A)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Hidden, ToolTip = "Remove",
            };
            remove.Click += (_, _) => { _settings.Shortcuts.Remove(item); _settings.Save(); RenderShortcuts(); };
            var grid = new Grid();
            grid.Children.Add(stack);
            grid.Children.Add(remove);
            var tile = new Border { Width = 74, Height = 48, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(4, 0, 4, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = grid, ToolTip = item.Target };
            tile.MouseEnter += (_, _) => { tile.Background = (Brush)FindResource("Fill2"); remove.Visibility = Visibility.Visible; };
            tile.MouseLeave += (_, _) => { tile.Background = Brushes.Transparent; remove.Visibility = Visibility.Hidden; };
            tile.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenAndClose(item.Target); };
            return tile;
        }
    }
}
