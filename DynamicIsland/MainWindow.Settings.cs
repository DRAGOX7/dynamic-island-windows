using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Settings page: a list of pages on the left, the chosen one on the right. A page is built when you open it,
    /// so it always shows what is true now. Switches, choices and lists carry their setting's name in Tag.
    /// </summary>
    public partial class MainWindow
    {
        string _setPage = "general", _setShown;
        readonly Dictionary<string, Action> _setPages = new();

        void InitSettings()
        {
            void Page(string id, string name, string glyph, Action build)
            {
                _setPages[id] = build;
                var b = new RadioButton { Style = (Style)FindResource("NavItem"), Content = name, Tag = glyph, Name = "Nav_" + id };
                b.Checked += (_, _) => ShowSettingsPage(id);
                SetNav.Children.Add(b);
            }
            Page("general", "General", "", BuildGeneral);
            Page("look", "Look", "", BuildLook);
            Page("closed", "Closed island", "", BuildClosed);
            Page("notify", "Notifications", "\uEA8F", BuildNotify);
            Page("tabs", "Tabs", "", BuildTabs);
            Page("widgets", "Widgets", "", BuildWidgets);
            Page("tiles", "Controls", "", BuildTiles);
            Page("keys", "Keys and mouse", "", BuildKeys);
            Page("calendar", "Calendar", "", BuildCalendarPage);
            Page("prayer", "Prayer times", "\uE708", BuildPrayer);
            Page("about", "About", "", BuildAbout);
            // The fade at the bottom says "there is more". At the end there isn't.
            SetScroll.ScrollChanged += (_, _) => SetFade.Color = SetScroll.VerticalOffset >= SetScroll.ScrollableHeight - 2 ? Colors.Black : Color.FromArgb(0x18, 0, 0, 0);
            ApplyAccent();
        }

        void ShowSettingsPage(string id)
        {
            _setPage = id;
            if (_tabPanel != SettingsTab || _setShown == id) return;
            StopRecording();
            if (_typing) ExitTypingMode();
            _setShown = id;
            foreach (RadioButton b in SetNav.Children) if (b.Name == "Nav_" + id) b.IsChecked = true;
            SetBody.Children.Clear();
            _setPages[id]();
            SetScroll.ScrollToTop();
        }

        void RebuildSettingsPage()
        {
            double at = SetScroll.VerticalOffset;
            SetBody.Children.Clear();
            _setPages[_setPage]();
            SetScroll.ScrollToVerticalOffset(at);
        }

        void LeaveSettings()
        {
            StopRecording();
            _setShown = null;
        }

        // ------------------------------------------------------------------ building blocks

        Brush Res(string key) => (Brush)FindResource(key);

        TextBlock Words(string s, double size = 12.5, string colour = null, bool bold = false) => new()
        {
            Text = s, FontSize = size, Foreground = colour == null ? Brushes.White : Res(colour), TextWrapping = TextWrapping.Wrap,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>A titled card with one row per setting.</summary>
        StackPanel Card(string title, params FrameworkElement[] rows)
        {
            if (title != null)
            {
                var t = Words(title, 12, "Secondary", true);
                t.Margin = new Thickness(12, SetBody.Children.Count == 0 ? 0 : 14, 0, 6);
                SetBody.Children.Add(t);
            }
            var stack = new StackPanel();
            foreach (var r in rows)
            {
                if (stack.Children.Count > 0) stack.Children.Add(new Rectangle { Height = 1, Fill = Res("Fill2"), Margin = new Thickness(12, 0, 0, 0) });
                stack.Children.Add(r);
            }
            SetBody.Children.Add(new Border { Background = Res("Card"), CornerRadius = new CornerRadius(14), Child = stack, Margin = new Thickness(0, title == null && SetBody.Children.Count > 0 ? 10 : 0, 0, 0) });
            return stack;
        }

        void Note(string s)
        {
            var t = Words(s, 11.5, "Secondary");
            t.Margin = new Thickness(12, 7, 12, 0);
            SetBody.Children.Add(t);
        }

        FrameworkElement Row(string name, string detail, FrameworkElement control, string glyph = null)
        {
            var dock = new DockPanel { MinHeight = 38, Background = Brushes.Transparent };
            if (control != null)
            {
                control.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(control, Dock.Right);
                dock.Children.Add(control);
            }
            if (glyph != null)
            {
                var g = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14, Width = 26, Foreground = Res("Secondary"), VerticalAlignment = VerticalAlignment.Center };
                dock.Children.Add(g);
            }
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 12, 7) };
            text.Children.Add(Words(name));
            if (detail != null) text.Children.Add(Words(detail, 11, "Secondary"));
            dock.Children.Add(text);
            return new Border { Padding = new Thickness(12, 0, 12, 0), Child = dock };
        }

        CheckBox Switch(string id, bool on, Action<bool> set)
        {
            var box = new CheckBox { Style = (Style)FindResource("Switch"), Margin = new Thickness(0), Tag = id, IsChecked = on };
            box.Checked += (_, _) => { set(true); _settings.Save(); };
            box.Unchecked += (_, _) => { set(false); _settings.Save(); };
            return box;
        }

        /// <summary>A row with a switch. Clicking anywhere on the row flips it.</summary>
        FrameworkElement Toggle(string id, string name, string detail, bool on, Action<bool> set)
        {
            var box = Switch(id, on, set);
            var row = Row(name, detail, box);
            row.Cursor = Cursors.Hand;
            row.MouseLeftButtonUp += (_, e) => { e.Handled = true; box.IsChecked = box.IsChecked != true; };
            return row;
        }

        /// <summary>A row with a few answers side by side.</summary>
        FrameworkElement Choice<T>(string id, string name, string detail, T now, Action<T> set, params (string label, T value)[] options)
        {
            var strip = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (label, value) in options)
            {
                var b = new RadioButton { Style = (Style)FindResource("Segment"), GroupName = "Set_" + id, Content = label, Padding = new Thickness(10, 0, 10, 0), Tag = id + "=" + value, IsChecked = Equals(value, now) };
                b.Checked += (_, _) => { set(value); _settings.Save(); };
                strip.Children.Add(b);
            }
            return Row(name, detail, new Border { Background = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x26)), CornerRadius = new CornerRadius(14), Padding = new Thickness(2), Child = strip });
        }

        Button SetPill(string text, Action run, bool strong = false)
        {
            var b = new Button { Style = (Style)FindResource("PillButton"), Height = 26, Content = text, FontSize = 12 };
            if (strong) { b.Background = Brushes.White; b.Foreground = Brushes.Black; }
            b.Click += (_, _) => run();
            return b;
        }

        /// <summary>A text box with a hint and a button.</summary>
        (FrameworkElement view, TextBox box) Field(string id, string hint, string button, Action<string> done)
        {
            var box = new TextBox { Style = (Style)FindResource("Field"), VerticalAlignment = VerticalAlignment.Center, MaxLength = 2000, Tag = id };
            var ghost = Words(hint, 12.5, "Secondary");
            ghost.IsHitTestVisible = false; ghost.Margin = new Thickness(2, 0, 0, 0); ghost.TextWrapping = TextWrapping.NoWrap;
            var grid = new Grid();
            grid.Children.Add(box); grid.Children.Add(ghost);
            var frame = new Border { Style = (Style)FindResource("FieldBorder"), CornerRadius = new CornerRadius(12), Height = 30, Padding = new Thickness(10, 0, 10, 0), Child = grid, Background = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x26)) };
            var go = SetPill(button, () => done(box.Text), true);
            go.Height = 30; go.Margin = new Thickness(8, 0, 0, 0); go.Tag = id + ":go";
            DockPanel.SetDock(go, Dock.Right);
            var dock = new DockPanel { Margin = new Thickness(12, 10, 12, 10) };
            dock.Children.Add(go); dock.Children.Add(frame);
            WireField(box, frame, ghost, () => done(box.Text));
            return (dock, box);
        }

        // ------------------------------------------------------------------ a list you can drag into order

        const double ListRow = 38;
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<FrameworkElement, RowDrag> _dragTable = new();

        /// <summary>The row follows the pointer, and its neighbours step aside as it passes half way over them.</summary>
        sealed class RowDrag
        {
            readonly Panel _list; readonly FrameworkElement _row; readonly TranslateTransform _shift; readonly Action _done;
            double _start; bool _moved;
            public RowDrag(Panel list, FrameworkElement row, TranslateTransform shift, Action done) { _list = list; _row = row; _shift = shift; _done = done; }

            public void Begin(double y) { _start = y; _moved = false; Panel.SetZIndex(_row, 1); }

            public void Move(double y)
            {
                int at = _list.Children.IndexOf(_row);
                while (y - _start > ListRow / 2 && at < _list.Children.Count - 1) { Swap(at, at + 1); at++; _start += ListRow; }
                while (y - _start < -ListRow / 2 && at > 0) { Swap(at, at - 1); at--; _start -= ListRow; }
                _shift.Y = y - _start;
            }

            void Swap(int from, int to)
            {
                // Move the neighbour, not this row: taking a captured element out of the window would end the drag.
                var other = _list.Children[to];
                _list.Children.RemoveAt(to);
                _list.Children.Insert(from, other);
                _moved = true;
            }

            public void End()
            {
                _shift.Y = 0;
                Panel.SetZIndex(_row, 0);
                if (!_moved) return;
                _moved = false;
                _done();
            }
        }

        /// <summary>
        /// Rows with a handle to drag and a switch. <paramref name="changed"/> gets the new order and what is on,
        /// and returns a reason when it will not have it.
        /// </summary>
        StackPanel OrderList(string id, List<(string id, string glyph, string name, string detail)> items, HashSet<string> on, Func<List<string>, HashSet<string>, string> changed, TextBlock problem)
        {
            var panel = new StackPanel { Tag = id };
            List<string> Order() => panel.Children.Cast<FrameworkElement>().Select(r => (string)r.Tag).ToList();
            foreach (var item in items)
            {
                var handle = new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14, Foreground = Res("Tertiary"), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                var grip = new Border { Width = 30, Background = Brushes.Transparent, Cursor = Cursors.SizeNS, Child = handle, ToolTip = "Drag to move" };
                var box = new CheckBox { Style = (Style)FindResource("Switch"), Margin = new Thickness(0, 0, 12, 0), Tag = item.id, IsChecked = on.Contains(item.id), VerticalAlignment = VerticalAlignment.Center };
                var dock = new DockPanel();
                DockPanel.SetDock(box, Dock.Right);
                dock.Children.Add(grip); dock.Children.Add(box);
                dock.Children.Add(new TextBlock { Text = item.glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 14, Width = 28, VerticalAlignment = VerticalAlignment.Center });
                var text = Words(item.name);
                text.TextWrapping = TextWrapping.NoWrap;
                dock.Children.Add(text);
                if (item.detail != null)
                {
                    var d = Words(item.detail, 11, "Secondary");
                    d.Margin = new Thickness(8, 1, 8, 0); d.TextWrapping = TextWrapping.NoWrap; d.TextTrimming = TextTrimming.CharacterEllipsis;
                    dock.Children.Add(d);
                }
                var shift = new TranslateTransform();
                var row = new Border { Height = ListRow, Tag = item.id, Child = dock, Background = Res("Card"), CornerRadius = new CornerRadius(12), RenderTransform = shift };
                panel.Children.Add(row);

                void Flip(bool v)
                {
                    if (v == on.Contains(item.id)) return;
                    if (v) on.Add(item.id); else on.Remove(item.id);
                    string no = changed(Order(), on);
                    problem.Text = no ?? "";
                    if (no == null) { _settings.Save(); return; }
                    if (v) on.Remove(item.id); else on.Add(item.id);
                    box.IsChecked = !v;
                }
                box.Checked += (_, _) => Flip(true);
                box.Unchecked += (_, _) => Flip(false);

                var drag = new RowDrag(panel, row, shift, () => { changed(Order(), on); _settings.Save(); });
                _dragTable.Add(row, drag);
                grip.MouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    grip.CaptureMouse();
                    drag.Begin(e.GetPosition(panel).Y);
                    row.Background = new SolidColorBrush(Color.FromRgb(0x2A, 0x2A, 0x2C));
                };
                grip.MouseMove += (_, e) =>
                {
                    if (!grip.IsMouseCaptured) return;
                    double y = e.GetPosition(SetScroll).Y;
                    if (y < 16) SetScroll.ScrollToVerticalOffset(SetScroll.VerticalOffset - 8);
                    else if (y > SetScroll.ActualHeight - 16) SetScroll.ScrollToVerticalOffset(SetScroll.VerticalOffset + 8);
                    drag.Move(e.GetPosition(panel).Y);
                };
                grip.MouseLeftButtonUp += (_, e) => { e.Handled = true; grip.ReleaseMouseCapture(); };
                grip.LostMouseCapture += (_, _) => { row.Background = Res("Card"); drag.End(); };
            }
            return panel;
        }

        TextBlock ProblemLine()
        {
            var t = Words("", 11.5, "Orange");
            t.Margin = new Thickness(12, 7, 12, 0);
            var empty = new Trigger { Property = TextBlock.TextProperty, Value = "", Setters = { new Setter(VisibilityProperty, Visibility.Collapsed) } };
            t.Style = new Style(typeof(TextBlock)) { Triggers = { empty } }; // no gap while there is nothing wrong
            return t;
        }

        // ------------------------------------------------------------------ the pages

        void BuildGeneral()
        {
            bool startup = false;
            try { startup = Settings.StartWithWindows; } catch { }
            Card(null,
                Toggle("startup", "Start with Windows", null, startup, v => { try { Settings.StartWithWindows = v; } catch { } }));
            Card("Opening and closing",
                Toggle("hover", "Open when the pointer touches it", "Off: click to open", _settings.HoverToOpen, v => _settings.HoverToOpen = v),
                Choice("hoverdelay", "Opens", null, _settings.HoverDelay, v => { _settings.HoverDelay = v; _hoverOpen.Interval = TimeSpan.FromMilliseconds(v); }, ("At once", 0), ("Normal", 130), ("Later", 350)),
                Choice("closedelay", "Closes after you leave", null, _settings.CloseDelay, v => { _settings.CloseDelay = v; _hoverClose.Interval = TimeSpan.FromMilliseconds(v); }, ("Quickly", 120), ("Normal", 320), ("Slowly", 1200)));
            Card("Staying out of the way",
                Choice("over", "Over your windows", "Point at the top edge of the screen to open it", !_settings.GhostOverApps ? "stay" : _settings.ThinLine ? "line" : "fade", v =>
                {
                    _settings.GhostOverApps = v != "stay";
                    _settings.ThinLine = v == "line";
                    ApplyGhostSetting();
                }, ("Thin line", "line"), ("See-through", "fade"), ("Stay", "stay")),
                Toggle("reserve", "Keep windows below the island", "Maximized windows start under it", _settings.ReserveTop, v => { _settings.ReserveTop = v; ApplyReserveSetting(); }),
                Toggle("fullscreen", "Hide in full-screen apps", null, _settings.HideInFullscreen, v => _settings.HideInFullscreen = v),
                CaptureRow());

            Card("Quick search",
                KeyRow(FindAction("search")),
                Toggle("searchfiles", "Find files", "By name, in your own folders. The list is never saved.", _settings.SearchFiles, v => { _settings.SearchFiles = v; if (!v) _fileNames.Forget(); }),
                Toggle("searchcopied", "Find what you copied", null, _settings.SearchCopied, v => _settings.SearchCopied = v),
                Toggle("searchweb", "Offer to search the web", "Opens Google when you pick that line", _settings.SearchWeb, v => _settings.SearchWeb = v));

            var screens = Native.Screens();
            if (screens.Count > 1)
            {
                var chosen = ChosenScreen();
                Card("Display", screens.Select((s, i) =>
                {
                    var tick = new TextBlock { Text = s == chosen ? "" : "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, Foreground = Res("Accent") };
                    var row = Row($"Display {i + 1}" + (s.Primary ? ", main" : ""), $"{s.Area.Right - s.Area.Left} × {s.Area.Bottom - s.Area.Top}", tick);
                    row.Cursor = Cursors.Hand;
                    row.MouseLeftButtonUp += (_, e) =>
                    {
                        e.Handled = true;
                        _settings.Display = s.Primary ? "" : s.Id;
                        _settings.Save();
                        PlaceWindow();
                        ApplyReserveSetting();
                        RebuildSettingsPage();
                    };
                    return row;
                }).ToArray());
            }
        }

        FrameworkElement CaptureRow() => Toggle("capture", "Leave it out of screen sharing", "You still see it. Recordings and screenshots don't.", _settings.HideFromCapture, v =>
        {
            SetHideFromCapture(v);
            if (_settings.HideFromCapture != v) Later(250, () => { if (_setShown == "general") RebuildSettingsPage(); }); // Windows refused: the switch must not claim otherwise
        });

        static readonly (string name, string hex)[] Accents =
        {
            ("Blue", "#0A84FF"), ("Purple", "#BF5AF2"), ("Pink", "#FF375F"), ("Orange", "#FF9F0A"), ("Green", "#30D158"), ("Teal", "#40C8E0"), ("Grey", "#8E8E93"),
        };

        void BuildLook()
        {
            Card(null,
                Choice("look", "Look", _settings.Look switch { "suit" => "Red and navy fabric with a raised web", "ink" => "Living black ink that drips and grabs your pointer", "spark" => "A black suit with a red web, and sparks that crackle on the beat", "sketch" => "Black, drawn in pencil: strokes fan out on the beat", "colony" => "A moonlit night with a hanging bat; bats fly out when it opens, and a thrown blade brings each message", _ => null }, _settings.Look, v =>
                {
                    _settings.Look = v;
                    ApplyLook();
                    ApplyAccent(); // the greys, the bars and the glow follow
                    ApplyMode(_mode, force: true);
                    RebuildSettingsPage();
                }, ("Black", "black"), ("Suit", "suit"), ("Spark", "spark"), ("Sketch", "sketch"), ("Colony", "colony"), ("Ink", "ink")),
                Choice("style", "Shape", null, _settings.Floating, v => { _settings.Floating = v; Restyle(); }, ("Notch", false), ("Floating pill", true)),
                Choice("size", "Size when closed", null, _settings.ClosedSize, v => { _settings.ClosedSize = v; Restyle(); }, ("Slim", 0), ("Normal", 1), ("Large", 2)),
                Choice("idle", "With nothing going on, show", null, _settings.IdleShows, v => { _settings.IdleShows = v; UpdateIdleText(); }, PrayersOn ? new[] { ("Nothing", "nothing"), ("Clock", "clock"), ("Battery", "battery"), ("What's next", "event"), ("Prayer", "prayer") }
                    : new[] { ("Nothing", "nothing"), ("Clock", "clock"), ("Battery", "battery"), ("What's next", "event") }),
                Choice("motion", "Movement", "Still also uses the least power", _settings.Motion, v => { _settings.Motion = _motion = v; UpdateCaptureState(); }, ("Lively", 0), ("Smooth", 1), ("Still", 2)));

            var dots = new StackPanel { Orientation = Orientation.Horizontal };
            void Dot(string name, string hex)
            {
                bool on = _settings.Accent == hex;
                FrameworkElement fill = hex != null
                    ? new Ellipse { Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) }
                    : new Ellipse { Fill = new LinearGradientBrush(new GradientStopCollection { new(Color.FromRgb(0xFF, 0x37, 0x5F), 0), new(Color.FromRgb(0xFF, 0x9F, 0x0A), 0.35), new(Color.FromRgb(0x30, 0xD1, 0x58), 0.65), new(Color.FromRgb(0x0A, 0x84, 0xFF), 1) }, 45) };
                fill.Margin = new Thickness(3);
                var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(1.5), BorderBrush = on ? Brushes.White : Brushes.Transparent, Background = Brushes.Transparent, Child = fill, Margin = new Thickness(2, 0, 2, 0), Cursor = Cursors.Hand, ToolTip = name, Tag = "accent=" + hex };
                ring.MouseLeftButtonUp += (_, e) =>
                {
                    e.Handled = true;
                    _settings.Accent = hex;
                    _settings.Save();
                    ApplyAccent();
                    RebuildSettingsPage();
                };
                dots.Children.Add(ring);
            }
            Dot("From the music", null);
            foreach (var (name, hex) in Accents) Dot(name, hex);
            Card("Colour", Row(_settings.Accent == null ? "From the music" : Accents.FirstOrDefault(a => a.hex == _settings.Accent).name ?? "Your own",
                _settings.Accent == null ? "Takes the colour of the cover" : "Used everywhere on the island", dots),
                Toggle("glow", "Glow on the music page", SuitOn ? "Rests while the island wears the suit" : SketchOn ? "Rests with the Sketch look, which is black and white" : ColonyOn ? "Rests under the Colony look's night sky" : "A soft light in the colours of the cover", _settings.MusicGlow, v => { _settings.MusicGlow = v; UpdateGlow(); }));
        }

        /// <summary>After the shape or size of the closed island changed.</summary>
        void Restyle()
        {
            ApplyLayoutForStyle();
            ApplyMode(_mode, force: true);
            ApplyReserveSetting(); // the floating pill sits lower, so it needs a taller strip
        }

        void ApplyAccent()
        {
            Color? c = null;
            try { if (_settings.Accent != null) c = (Color)ColorConverter.ConvertFromString(_settings.Accent); } catch { }
            Brush Frozen(Color x) { var b = new SolidColorBrush(x); b.Freeze(); return b; }
            var app = Application.Current.Resources;
            app["Accent"] = Frozen(c ?? Color.FromRgb(0x0A, 0x84, 0xFF));
            app["SwitchOn"] = Frozen(c ?? Color.FromRgb(0x30, 0xD1, 0x58));
            RefreshTiles();
            if (_media != null) OnArtChanged(_media.Art);
        }

        void BuildClosed()
        {
            Card("Music",
                Toggle("track", "Song changes", "Shows the title for a moment", _settings.ShowTrackChange, v => _settings.ShowTrackChange = v),
                Toggle("lyrics", "Live lyrics", "From LRCLIB, by song title and artist", _settings.Lyrics, v =>
                {
                    _settings.Lyrics = v;
                    if (v) FetchLyrics(); else { _lines = null; SetLyric(null); }
                }),
                Toggle("pilllyrics", "Lyrics on the closed island", "Makes it wider while a song has lyrics", _settings.LyricsInPill, v => { _settings.LyricsInPill = v; SetLyric(_currentLyric); }));
            Card("Your PC",
                Toggle("hud", "Volume and brightness", null, _settings.Hud, v => _settings.Hud = v),
                Toggle("charger", "Charger connected", null, _settings.ShowCharger, v => _settings.ShowCharger = v),
                Toggle("devices", "Bluetooth connections", "With the battery level when the device tells it", _settings.ShowDevices, v => { _settings.ShowDevices = v; ApplyLiveSettings(); }),
                Toggle("language", "Keyboard language", "When you switch, such as between English and Arabic", _settings.ShowLanguage, v => _settings.ShowLanguage = v),
                Toggle("capslock", "Caps Lock", null, _settings.ShowCapsLock, v => _settings.ShowCapsLock = v),
                Toggle("internet", "Internet lost and back", null, _settings.ShowInternet, v => _settings.ShowInternet = v),
                Toggle("downloads", "Downloads", null, _settings.ShowDownloads, v => { _settings.ShowDownloads = v; ApplyLiveSettings(); }));
            Card("The second bubble",
                Toggle("two", "Two things at once", "Such as a timer or a download beside your music", _settings.TwoAtOnce, v => { _settings.TwoAtOnce = v; UpdateBubble(); }),
                Toggle("privacy", "Camera and microphone in use", "Says which app is using them", _settings.ShowPrivacy, v => { _settings.ShowPrivacy = v; CheckPrivacy(); UpdateBubble(); }));
            Card("To-do reminders",
                Toggle("remsound", "Chime", "A short sound with the notice", _settings.ReminderSound, v => _settings.ReminderSound = v),
                Choice("snooze", "Later means", "The button on a reminder", _settings.SnoozeMinutes, v => _settings.SnoozeMinutes = v, ("5 min", 5), ("10 min", 10), ("30 min", 30), ("1 hour", 60)));
            Card("Your eyes",
                Choice("break", "Remind me to look away", "Every so many minutes at the screen", _settings.BreakEvery, v => { _settings.BreakEvery = v; _workingSince = DateTime.Now; }, ("Off", 0), ("20", 20), ("40", 40), ("60", 60)));
        }

        void BuildTabs()
        {
            var problem = ProblemLine();
            var items = TabButtons.Select(b => (b.Name, (string)b.Content, (string)b.ToolTip, (string)null)).ToList();
            var on = TabButtons.Where(b => !_settings.HiddenTabs.Contains(b.Name)).Select(b => b.Name).ToHashSet();
            Card("Drag them into your order", OrderList("tabs", items, on, (order, shown) =>
            {
                if (shown.Count == 0) return "Keep at least one tab";
                _settings.TabOrder = order;
                _settings.HiddenTabs = order.Where(n => !shown.Contains(n)).ToList();
                ApplyTabOrder();
                ApplyHiddenTabs();
                return null;
            }, problem));
            SetBody.Children.Add(problem);
            Note("Open the island with its shortcut, then press Ctrl+Alt+1 to 9 for a tab, and Ctrl+Alt+0 for the tenth.");
        }

        static readonly (string id, string glyph, string name, string detail)[] AllWidgets =
        {
            ("weather", "", "Weather", "now and five days ahead"),
            ("pc", "", "This PC", "processor, memory, network"),
            ("mirror", "", "Mirror", "your camera, takes the free space"),
            ("next", "", "Up next", "your calendar"),
            ("due", "\uE7BE", "Deadlines", "what to hand in, from Moodle"),
            ("prayer", "\uE708", "Prayer times", "the next one and today's five"),
            ("usage", "", "Claude Code use", "tokens, read on this PC"),
            ("battery", "", "Battery", null),
        };

        void BuildWidgets()
        {
            var problem = ProblemLine();
            var items = _settings.Widgets.Select(w => AllWidgets.FirstOrDefault(a => a.id == w)).Where(a => a.id != null).Distinct().ToList();
            var on = items.Select(i => i.id).ToHashSet();
            items.AddRange(AllWidgets.Where(a => !on.Contains(a.id)));
            Card("Drag them into your order", OrderList("widgets", items, on, (order, shown) =>
            {
                _settings.Widgets = order.Where(shown.Contains).ToList();
                LayoutWidgets();
                return null;
            }, problem));
            Note("The page grows to fit any four. With more, scroll with the mouse wheel or the arrows.");
            Card("On the page itself",
                Row("Move them where they are", "Or press the pencil at the top of the page", SetPill("Edit the page", () => { Expand(WidgetsTab); StartWidgetEdit(); })));
            Card("Beside your music",
                Choice("side", "Show", null, Side, v => { _settings.HomeSide = v; ShowSide(); }, AllSides.Select(s => (s.name, s.id)).ToArray()));

            Card("Weather",
                Toggle("wx", "Show the weather", "From Open-Meteo", _settings.Weather, v => { _settings.Weather = v; _weatherAt = DateTime.MinValue; }),
                Choice("units", "Temperature", null, _settings.Fahrenheit, v => { _settings.Fahrenheit = v; _weatherAt = DateTime.MinValue; }, ("°C", false), ("°F", true)),
                CityRow());
        }

        FrameworkElement CityRow()
        {
            var stack = new StackPanel();
            if (_settings.WeatherCity != null)
            {
                stack.Children.Add(Row(_settings.WeatherCity, "Your city", SetPill("Use my location", () =>
                {
                    _settings.WeatherCity = null;
                    _settings.Save();
                    _weatherAt = DateTime.MinValue;
                    RebuildSettingsPage();
                })));
                return stack;
            }
            stack.Children.Add(Row("Where", "Windows tells the island roughly where you are. Or type a city:", null));
            var problem = ProblemLine();
            problem.Margin = new Thickness(12, -4, 12, 10);
            void Say(string s) => problem.Text = s;
            var (view, _) = Field("city", "City", "Use", async typed =>
            {
                if (string.IsNullOrWhiteSpace(typed)) return;
                Say("Looking…");
                var (found, error) = await WeatherService.FindCityAsync(typed.Trim());
                if (found == null) { Say(error); return; }
                _settings.WeatherCity = found.Name; _settings.WeatherLat = found.Lat; _settings.WeatherLon = found.Lon;
                _settings.Save();
                _weatherAt = DateTime.MinValue;
                if (_setShown != "widgets") return;
                ExitTypingMode();
                RebuildSettingsPage();
            });
            ((FrameworkElement)view).Margin = new Thickness(12, 0, 12, 10);
            stack.Children.Add(view);
            stack.Children.Add(problem);
            return stack;
        }

        const int MaxTiles = 12;

        void BuildTiles()
        {
            var problem = ProblemLine();
            var items = _settings.Tiles.Select(t => _tiles.FirstOrDefault(d => d.Id == t)).Where(d => d != null).Distinct().ToList();
            var on = items.Select(d => d.Id).ToHashSet();
            items.AddRange(_tiles.Where(d => !on.Contains(d.Id)));
            Card($"Choose up to {MaxTiles} and drag them into your order", OrderList("tiles", items.Select(d => (d.Id, d.Glyph, d.Name, d.About)).ToList(), on, (order, shown) =>
            {
                if (shown.Count > MaxTiles) return $"That's all {MaxTiles}. Switch one off first";
                _settings.Tiles = order.Where(shown.Contains).ToList();
                RenderTiles();
                return null;
            }, problem));
            SetBody.Children.Add(problem);
        }

        // ------------------------------------------------------------------ keys and mouse

        static readonly string[] ForMouse = { "none", "playpause", "next", "mute", "micmute", "output", "focus", "ocr", "colour", "shot", "translateclip", "todo", "prompter", "mirror", "awake", "dark", "settings" };

        void BuildKeys()
        {
            Card("Mouse on the closed island",
                Choice("wheel", "Wheel", "Also over the tabs when it's open", _settings.WheelDoes, v => _settings.WheelDoes = v, ("Volume", "volume"), ("Brightness", "brightness"), ("Songs", "tracks"), ("Nothing", "none")),
                MouseRow("middle", "Middle click", () => _settings.MiddleClick, v => _settings.MiddleClick = v),
                MouseRow("right", "Right click", () => _settings.RightClick, v => _settings.RightClick = v));
            Note("Over a window the closed island lets clicks through, so these work on the desktop, or with “See-through over windows” off.");

            var all = _actions.Concat(_settings.Shortcuts.Select(s => FindAction("run:" + s.Target)).Where(a => a != null));
            foreach (var group in all.GroupBy(a => a.Group))
                Card(group.Key == "Island" ? "Keyboard shortcuts, from any app" : group.Key, group.Select(KeyRow).ToArray());
            Note("Click a box and press the keys. Backspace clears it, Esc leaves it as it was.");
        }

        FrameworkElement MouseRow(string id, string name, Func<string> get, Action<string> set)
        {
            string NameOf(string a) => a == "none" ? "Nothing" : FindAction(a)?.Name ?? "Nothing";
            var stack = new StackPanel();
            var options = new WrapPanel { Margin = new Thickness(12, 0, 8, 8), Visibility = Visibility.Collapsed };
            Button current = null;
            current = SetPill(NameOf(get()), () => options.Visibility = options.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible);
            current.Tag = id;
            foreach (var a in ForMouse)
            {
                var b = SetPill(NameOf(a), () =>
                {
                    set(a);
                    _settings.Save();
                    current.Content = NameOf(a);
                    options.Visibility = Visibility.Collapsed;
                    foreach (Button o in options.Children) Paint(o, (string)o.Tag);
                });
                b.Tag = id + "=" + a;
                b.Height = 24; b.FontSize = 11.5; b.Margin = new Thickness(0, 0, 5, 5);
                Paint(b, b.Tag as string);
                options.Children.Add(b);
            }
            void Paint(Button b, string tag)
            {
                bool on = tag == id + "=" + get();
                b.Background = on ? Brushes.White : Res("Fill1");
                b.Foreground = on ? Brushes.Black : Brushes.White;
            }
            stack.Children.Add(Row(name, null, current));
            stack.Children.Add(options);
            return stack;
        }

        TextBox _recorder;
        string _recorderWas;

        FrameworkElement KeyRow(IslandAction action)
        {
            string Now() => KeyText(_settings.Hotkeys.FirstOrDefault(h => h.Action == action.Id)) ?? "None";
            string Shown() => _hotkeyTaken.Contains(action.Id) ? Now() + " (taken)" : Now();
            var box = new TextBox
            {
                Style = (Style)FindResource("Field"), IsReadOnly = true, IsReadOnlyCaretVisible = false, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12, Text = Shown(), Tag = "key:" + action.Id, Cursor = Cursors.Hand, Focusable = true, ContextMenu = null,
            };
            void Colour() => box.Foreground = box.Text == "None" ? Res("Secondary") : _hotkeyTaken.Contains(action.Id) ? Res("Orange") : Brushes.White;
            Colour();
            var frame = new Border { Style = (Style)FindResource("FieldBorder"), CornerRadius = new CornerRadius(10), Width = 158, Height = 26, Cursor = Cursors.Hand, Child = box, Background = new SolidColorBrush(Color.FromRgb(0x24, 0x24, 0x26)) };
            frame.PreviewMouseLeftButtonDown += (_, _) =>
            {
                if (_recorder == box) return;
                StopRecording();
                _recorder = box; _recorderWas = box.Text;
                box.Text = "Press the keys";
                box.Foreground = Brushes.White;
                RegisterHotkeys(false); // so that pressing one of ours lands here instead of running it
                EnterTypingMode(box, frame);
            };
            box.PreviewKeyDown += (_, e) =>
            {
                e.Handled = true;
                if (_recorder != box) return;
                var key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
                var m = Keyboard.Modifiers;
                uint mods = ((m & ModifierKeys.Alt) != 0 ? 1u : 0) | ((m & ModifierKeys.Control) != 0 ? 2u : 0) | ((m & ModifierKeys.Shift) != 0 ? 4u : 0) | ((m & ModifierKeys.Windows) != 0 ? 8u : 0);
                RecordKey(action.Id, mods, key);
                Colour();
            };
            return Row(action.Name, null, frame, action.Glyph);
        }

        /// <summary>One key press while a shortcut box is waiting for it.</summary>
        void RecordKey(string action, uint mods, Key key)
        {
            if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            {
                _recorder.Text = KeyText(mods, Key.None) is { Length: > 0 } s ? s : "Press the keys";
                return;
            }
            if (key == Key.Escape && mods == 0) { StopRecording(); ExitTypingMode(); return; }
            if (key is Key.Back or Key.Delete && mods == 0) { SetHotkey(action, 0, 0); Finish("None"); return; }
            string no = HotkeyProblem(action, mods, key);
            if (no != null) { _recorder.Text = no; return; } // keeps listening
            SetHotkey(action, mods, (uint)KeyInterop.VirtualKeyFromKey(key));
            Finish(KeyText(mods, key));

            void Finish(string text) { _recorderWas = text; StopRecording(); ExitTypingMode(); }
        }

        void StopRecording()
        {
            if (_recorder == null) return;
            var box = _recorder;
            _recorder = null;
            box.Text = _recorderWas;
            box.Foreground = _recorderWas == "None" ? Res("Secondary") : Brushes.White;
            RegisterHotkeys(true);
        }

        // ------------------------------------------------------------------ calendar, about

        void BuildCalendarPage()
        {
            if (_calendar.Connected)
            {
                string state = _calendar.Error ?? (_calendar.Loaded ? "Connected" : "Connecting…");
                int n = _calendar.Upcoming(DateTime.Now).Count();
                Card(null,
                    Row(state, _calendar.Error != null ? "The island keeps trying" : _calendar.Loaded ? (n == 1 ? "1 event" : $"{n} events") + " in the next week" : null, SetPill("Disconnect", () => { DisconnectCalendar(); RebuildSettingsPage(); })),
                    Choice("meeting", "Tell me before a meeting", "With a button to join the call", _settings.MeetingNotice, v => _settings.MeetingNotice = v, ("Never", 0), ("2 min", 2), ("5 min", 5), ("10 min", 10)));
                if (!_calendar.Loaded && _calendar.Error == null)
                    Later(900, () => { if (_setShown == "calendar" && !_typing) RebuildSettingsPage(); });
                Note("Add the Up next widget under Widgets to see your day.");
                BuildDeadlines();
                if (NeedsMoodleLink) Card("Where to find the link", MoodleHelp());
                return;
            }
            var problem = ProblemLine();
            var (view, _) = Field("calendar", "Paste your private calendar link", "Connect", typed =>
            {
                string no = ConnectCalendar(typed);
                if (no != null) { problem.Text = no; return; }
                ExitTypingMode();
                RebuildSettingsPage();
            });
            Card("Connect your calendar", view);
            SetBody.Children.Add(problem);
            BuildDeadlines();
            var help = new List<FrameworkElement>
            {
                Row("Google Calendar", "On the web: Settings, your calendar, “Secret address in iCal format”", null),
                Row("Outlook", "On the web: Settings, Calendar, Shared calendars, publish it and copy the ICS link", null),
                Row("Apple", "iCloud Calendar: share as a public calendar and copy the link", null),
            };
            if (NeedsMoodleLink) help.Insert(0, MoodleHelp());
            Card("Where to find the links", help.ToArray());
            Note("The island only reads them. The links are stored encrypted on this PC and nothing is sent anywhere else.");
        }

        bool NeedsMoodleLink => !DeadlinesOn || _moodle.Error != null;

        FrameworkElement MoodleHelp() => Row("Moodle", "On its website: Calendar, Import or export calendars, Export calendar. Choose All events and Recent and next 60 days, press “Get calendar URL” and copy the link", null);

        void BuildAbout()
        {
            var v = typeof(MainWindow).Assembly.GetName().Version;
            Card(null, Row("Dynamic Island", $"Version {v.Major}.{v.Minor}", SetPill("Quit", () => ((App)Application.Current).Quit())));
            Card("What leaves this PC",
                Row("Lyrics", "Song title, artist, album and length, to LRCLIB", State(_settings.Lyrics)),
                Row("Weather", _settings.WeatherCity != null ? "Your city's position, to Open-Meteo" : "Your position to about 1 km, to Open-Meteo", State(_settings.Weather)),
                Row("Prayer times", "Worked out on this PC. A city you type is looked up with Open-Meteo", State(PrayersOn)),
                Row("Translate", "Only what you translate, to MyMemory", State(null)),
                Row("Files for your phone", "Only to the phone that scanned the code, over your Wi-Fi, encrypted", State(null)),
                Row("Calendar and deadlines", "Nothing is sent. It downloads the links you paste", State(_calendar.Connected || DeadlinesOn)));
            Card("What stays here",
                Row("Notes, to-dos, shelf and clipboard", "The clipboard is forgotten when the island quits", null),
                Row("Windows notifications", "Read from Windows' own list and never saved", State(_settings.Notify)),
                Row("Text you copy from the screen", "Windows reads it on this PC", null),
                Row("Claude Code use", "Counted from its logs on this PC", null));

            FrameworkElement State(bool? on) => Words(on switch { true => "On", false => "Off", _ => "When you use it" }, 12, "Secondary");
        }
    }
}
