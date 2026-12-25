using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using DynamicIsland.Interop;
using DynamicIsland.Controls;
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
            ApplyClock();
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

        Brush Res(string key) => Tones.Of(key);

        TextBlock Words(string s, double size = 12.5, string colour = null, bool bold = false) => new()
        {
            Text = s, FontSize = size, Foreground = colour == null ? Tones.Of("Text") : Res(colour), TextWrapping = TextWrapping.Wrap,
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
            SetBody.Children.Add(Tones.Rim(new Box { Background = Res("Card"), Round = 14, Child = stack, Margin = new Thickness(0, title == null && SetBody.Children.Count > 0 ? 10 : 0, 0, 0) }));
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
            return Row(name, detail, new Box { Background = Tones.Of("Inset"), Round = 14, Padding = new Thickness(2), Child = strip });
        }

        /// <summary>A picture the person has put there for this look, if there is one that opens.</summary>
        static ImageSource OwnPicture(string look)
        {
            try
            {
                var file = System.IO.Path.Combine(Services.Settings.LooksDir, look + ".png");
                if (!System.IO.File.Exists(file)) return null;
                var pic = new System.Windows.Media.Imaging.BitmapImage();
                pic.BeginInit();
                pic.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; // the file is left free
                pic.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreImageCache; // a changed picture shows
                pic.DecodePixelWidth = 144;
                pic.UriSource = new Uri(file);
                pic.EndInit();
                pic.Freeze();
                return pic;
            }
            catch { return null; } // not a picture: the drawn one does
        }

        /// <summary>The looks as round buttons, each with a small drawing of its own. The name of the one picked is written above.</summary>
        FrameworkElement LookChoice(Action<string> set)
        {
            // id, name, what it is, the circle, the drawing inside it (in a 36 by 36 box), and whether that is filled or drawn in lines
            var looks = new (string id, string name, string detail, string circle, string draw, string ink, bool filled)[]
            {
                ("black", "Black", "Plain black", "#000000", null, null, true),
                ("suit", "Suit", "Red and navy fabric with a raised web", "#A61B29",
                    "M18,3 V33 M3,18 H33 M7.4,7.4 L28.6,28.6 M28.6,7.4 L7.4,28.6 M18,13 Q19.5,15 21.5,14.5 Q21,16.5 23,18 Q21,19.5 21.5,21.5 Q19.5,21 18,23 Q16.5,21 14.5,21.5 Q15,19.5 13,18 Q15,16.5 14.5,14.5 Q16.5,15 18,13 M18,8 Q21,11.5 25,11 Q24.5,15 28,18 Q24.5,21 25,25 Q21,24.5 18,28 Q15,24.5 11,25 Q11.5,21 8,18 Q11.5,15 11,11 Q15,11.5 18,8", "#F4E9EA", false),
                ("spark", "Spark", "A black suit with a red web, and sparks that crackle on the beat", "#0B0B0D", "M21,5 L10,20 H17 L14,31 L26,15 H19 Z", "#E8283F", true),
                ("sketch", "Sketch", "Black, drawn in pencil: strokes fan out on the beat", "#19191B", "M9,27 L11.5,20 L23,8.5 L27.5,13 L16,24.5 Z M11.5,20 L16,24.5 M20,11.5 L24.5,16 M19,28 C22,26 24,29 28,26", "#F2F2F2", false),
                ("colony", "Colony", "Dark armour with a hanging bat; bats fly out when it opens, and a thrown blade brings each message", "#202125",
                    "M18,16.5 L19.2,16.2 L20.3,13 L21.5,16.8 L23.8,16.2 L27,14 L32.5,10.8 L31.2,15 L31.5,19 L28,18.8 L25.8,21.7 L22.9,20.8 L20.3,22.8 L18,26 L15.7,22.8 L13.1,20.8 L10.2,21.7 L8,18.8 L4.5,19 L4.8,15 L3.5,10.8 L9,14 L12.2,16.2 L14.5,16.8 L15.7,13 L16.8,16.2 Z", "#E09A5C", true),
                ("glass", "Glass", "Frosted glass made from your desktop picture; light glints across it when it opens and when a message comes", "#2F4A6E",
                    "M11,8.5 H25 A3.5,3.5 0 0 1 28.5,12 V24 A3.5,3.5 0 0 1 25,27.5 H11 A3.5,3.5 0 0 1 7.5,24 V12 A3.5,3.5 0 0 1 11,8.5 Z M12.5,21 L20,13 M16.5,23.5 L24.5,15", "#F4F7FC", false),
                ("pixel", "Pixel", "A pixel city that follows the time of day; its windows light up with the music", "#1C3F6B",
                    "M8,28 V17 H14 V28 Z M15,28 V11 H21 V28 Z M22,28 V19 H28 V28 Z M24,8 H27 V11 H24 Z", "#FFE1A0", true),
                ("neon", "Neon", "A neon sign on a brick wall: it flickers on when it opens and glows with the beat", "#1D1115",
                    "M11,9 H25 A4,4 0 0 1 29,13 V23 A4,4 0 0 1 25,27 H11 A4,4 0 0 1 7,23 V13 A4,4 0 0 1 11,9 Z M13,22 V18 M18,22 V14 M23,22 V17", "#FF6FAE", false),
                ("doodle", "Doodle", "Ink on white paper: thick, wobbly lines that shake a little with the music", "#FFFFFF",
                    "M9,10 L27,8.5 L28.5,26 L8,27.5 Z M13,22 L16,15 L19,21 L23,13.5", "#0A0A0A", false),
                ("retro", "Retro", "A cream window from an old desktop: bold outlines, a hard shadow and a cover drawn in dots", "#FBF4E8",
                    "M8,10.5 H28 V26 H8 Z M8,15 H28 M10.4,12.8 H11 M13,12.8 H13.6 M23,15 V26 M29.6,12.5 V27.6 H10", "#33322E", false),
                ("window", "Window", "A grey window from the nineties: a blue title bar, raised buttons and a level meter for the music", "#3F8C8C",
                    "M8,10 H28 V13 H8 Z M8,14 H28 V26.5 H8 Z", "#E4E2DD", true),
                ("sticker", "Sticker", "White paper with a pink grid and rose outlines, and a cat on the cover that nods with the music", "#FDD3E2",
                    "M10,24 V11.5 L14.6,15.6 H21.4 L26,11.5 V24 Q18,29.5 10,24 Z M15,20 V21.4 M21,20 V21.4", "#A8506F", false),
                ("ink", "Ink", "Living black ink that drips and grabs your pointer", "#ECECEF", "M18,6 C21,13 26.5,17 26.5,22.5 C26.5,27.2 22.7,30.5 18,30.5 C13.3,30.5 9.5,27.2 9.5,22.5 C9.5,17 15,13 18,6 Z", "#0B0B0D", true),
            };
            static Brush Paint(string hex) => new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            var strip = new WrapPanel { Margin = new Thickness(0, 7, 0, 3) };
            var now = looks[0];
            foreach (var look in looks)
            {
                if (look.id == _settings.Look) now = look;
                var small = new ScaleTransform(0.95, 0.95);
                var art = new Grid { Width = 36, Height = 36 };
                art.Children.Add(new System.Windows.Shapes.Ellipse { Fill = Paint(look.circle), Stroke = Paint("#4A4A4E"), StrokeThickness = 1 });
                var own = OwnPicture(look.id);
                if (own != null) art.Children.Add(new System.Windows.Shapes.Ellipse { Fill = new ImageBrush(own) { Stretch = Stretch.UniformToFill } });
                else if (look.draw != null)
                {
                    var shape = new System.Windows.Shapes.Path { Data = Geometry.Parse(look.draw), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
                    if (look.filled) shape.Fill = Paint(look.ink); else { shape.Stroke = Paint(look.ink); shape.StrokeThickness = 1.1; }
                    art.Children.Add(shape);
                }
                var b = new RadioButton { Style = (Style)FindResource("LookDot"), GroupName = "Set_look", Margin = new Thickness(0, 0, 4, 4), LayoutTransform = small, Content = art, Tag = "look=" + look.id, ToolTip = look.name, IsChecked = look.id == _settings.Look };
                System.Windows.Automation.AutomationProperties.SetName(b, look.name);
                var id = look.id;
                b.Checked += (_, _) => { set(id); _settings.Save(); };
                strip.Children.Add(b);
            }
            var text = new StackPanel { Margin = new Thickness(12, 8, 12, 8) };
            text.Children.Add(Words("Look"));
            text.Children.Add(Words(now.name + ": " + now.detail, 11, "Secondary"));
            text.Children.Add(strip);
            return new Border { Child = text };
        }

        Button SetPill(string text, Action run, bool strong = false)
        {
            var b = new Button { Style = (Style)FindResource("PillButton"), Height = 26, Content = text, FontSize = 12 };
            if (strong) { b.Background = Tones.Of("Text"); b.Foreground = Tones.Of("OnText"); }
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
            var frame = new Box { Style = (Style)FindResource("FieldBorder"), Round = 12, Height = 30, Padding = new Thickness(10, 0, 10, 0), Child = grid, Background = Tones.Of("Inset") };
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
                var row = new Box { Height = ListRow, Tag = item.id, Child = dock, Background = Res("Card"), Round = 12, RenderTransform = shift };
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
                    row.Background = Tones.Of("Lift");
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
                LookChoice(v =>
                {
                    _settings.Look = v;
                    ApplyLook();
                    ApplyAccent(); // the greys, the bars and the glow follow
                    ApplyMode(_mode, force: true);
                    RebuildSettingsPage();
                }),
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
                var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(1.5), BorderBrush = on ? Tones.Of("Text") : Brushes.Transparent, Background = Brushes.Transparent, Child = fill, Margin = new Thickness(2, 0, 2, 0), Cursor = Cursors.Hand, ToolTip = name, Tag = "accent=" + hex };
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
            ClockCard();
            VisualizerCard();
            Dot("From the music", null);
            foreach (var (name, hex) in Accents) Dot(name, hex);
            Card("Colour", Row(_settings.Accent == null ? "From the music" : Accents.FirstOrDefault(a => a.hex == _settings.Accent).name ?? "Your own",
                _settings.Accent == null ? "Takes the colour of the cover" : "Used everywhere on the island", dots),
                Toggle("glow", "Glow on the music page", DoodleOn ? "Rests with the Doodle look, which is ink on paper" : RetroOn ? "Rests with the Retro look, which is ink on cream" : WindowOn ? "Rests with the Window look, which has plain colours" : StickerOn ? "Rests with the Sticker look, which is drawn on white paper" : SuitOn ? "Rests while the island wears the suit" : SketchOn ? "Rests with the Sketch look, which is black and white" : GlassOn ? "Rests on the Glass look" : ColonyOn ? "Rests on the Colony look's armour" : PixelOn ? "Rests with the Pixel look: the city lights up instead" : NeonOn ? "Rests with the Neon look: the tubes glow instead" : "A soft light in the colours of the cover", _settings.MusicGlow, v => { _settings.MusicGlow = v; UpdateGlow(); }));
        }

        /// <summary>After the shape or size of the closed island changed.</summary>
        void Restyle()
        {
            ApplyLayoutForStyle();
            ApplyMode(_mode, force: true);
            ApplyReserveSetting(); // the floating pill sits lower, so it needs a taller strip
        }

        /// <summary>The colour you chose, or the look's own.</summary>
        void UseAccent()
        {
            Color? c = null;
            try { if (_settings.Accent != null) c = Tones.Fit((Color)ColorConverter.ConvertFromString(_settings.Accent)); } catch { }
            Tones.Default("Accent");
            Tones.Default("SwitchOn");
            if (c is not { } own) return;
            Tones.Set("Accent", own);
            Tones.Set("SwitchOn", own);
        }

        void ApplyAccent()
        {
            UseAccent();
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
                Choice("lowbatt", "Low battery", "The first alert; then at 10% and 5%", _settings.LowBatteryAt, v => { _settings.LowBatteryAt = v; _battery.WarnAt = v; UpdateBubble(); },
                    ("Off", 0), ("10%", 10), ("15%", 15), ("20%", 20), ("30%", 30)),
                Toggle("devices", "Bluetooth connections", "With the battery level when the device tells it", _settings.ShowDevices, v => { _settings.ShowDevices = v; ApplyLiveSettings(); }),
                Toggle("language", "Keyboard language", "When you switch, such as between English and Arabic", _settings.ShowLanguage, v => _settings.ShowLanguage = v),
                Toggle("capslock", "Caps Lock", null, _settings.ShowCapsLock, v => _settings.ShowCapsLock = v),
                Toggle("internet", "Internet lost and back", null, _settings.ShowInternet, v => _settings.ShowInternet = v),
                Toggle("downloads", "Downloads", null, _settings.ShowDownloads, v => { _settings.ShowDownloads = v; ApplyLiveSettings(); }),
                Toggle("jobs", "Long jobs", "Copying, moving and deleting files, installers, and your own scripts", _settings.ShowJobs, v => { _settings.ShowJobs = v; ApplyLiveSettings(); }));
            Card("The second bubble",
                Toggle("two", "Two things at once", "Such as a timer or a download beside your music", _settings.TwoAtOnce, v => { _settings.TwoAtOnce = v; UpdateBubble(); }),
                Choice("infront", "In front", "The other one goes to the bubble. Automatic: a timer, then a coding agent, then music", _settings.InFront, v => { _settings.InFront = v; _front = null; UpdateMode(); },
                    ("Automatic", "auto"), ("Coding agent", "agent"), ("Music", "music")),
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

        static readonly string[] ForMouse = { "none", "playpause", "swap", "next", "mute", "micmute", "output", "focus", "ocr", "colour", "shot", "translateclip", "todo", "prompter", "mirror", "awake", "dark", "settings" };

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
                b.Background = on ? Tones.Of("Text") : Res("Fill1");
                b.Foreground = on ? Tones.Of("OnText") : Tones.Of("Text");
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
            void Colour() => box.Foreground = box.Text == "None" ? Res("Secondary") : _hotkeyTaken.Contains(action.Id) ? Res("Orange") : Tones.Of("Text");
            Colour();
            var frame = new Box { Style = (Style)FindResource("FieldBorder"), Round = 10, Width = 158, Height = 26, Cursor = Cursors.Hand, Child = box, Background = Tones.Of("Inset") };
            frame.PreviewMouseLeftButtonDown += (_, _) =>
            {
                if (_recorder == box) return;
                StopRecording();
                _recorder = box; _recorderWas = box.Text;
                box.Text = "Press the keys";
                box.Foreground = Tones.Of("Text");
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
            box.Foreground = _recorderWas == "None" ? Res("Secondary") : Tones.Of("Text");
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
