using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>Arranging the pages on the pages themselves: your widgets, and what sits beside the music.</summary>
    public partial class MainWindow
    {
        /// <summary>The island stays open while you arrange it, even when the pointer leaves.</summary>
        bool Editing => _arranging || _editingSide;

        void InitCustomise()
        {
            BtnEdit.Click += (_, _) => { if (_tabPanel == WidgetsTab) StartWidgetEdit(); else if (_tabPanel == HomeTab) StartSideEdit(); };

            BtnEditDone.Click += (_, _) => FinishWidgetEdit(true);
            BtnEditCancel.Click += (_, _) => FinishWidgetEdit(false);
            EditView.MouseMove += (_, e) => { if (_grab != null) EditMove(e.GetPosition(EditRow)); };
            EditView.MouseLeftButtonUp += (_, e) =>
            {
                if (_grab == null) return;
                e.Handled = true;
                EditUp();
                EditView.ReleaseMouseCapture();
            };
            EditView.LostMouseCapture += (_, _) => EditLost();

            BtnSideDone.Click += (_, _) => FinishSideEdit(true);
            BtnSideCancel.Click += (_, _) => FinishSideEdit(false);
            SideEdit.MouseMove += (_, e) => { if (_sideGrab != null) SideMove(e.GetPosition(HomeTab)); };
            SideEdit.MouseLeftButtonUp += (_, e) =>
            {
                if (_sideGrab == null) return;
                e.Handled = true;
                SideUp();
                SideEdit.ReleaseMouseCapture();
            };
            SideEdit.LostMouseCapture += (_, _) => SideLost();
            SideHost.MouseRightButtonUp += (_, e) => { e.Handled = true; if (!_editingSide) OpenSettings("widgets"); };
            SideWeather.MouseLeftButtonUp += (_, e) => { e.Handled = true; _weatherAt = DateTime.MinValue; RefreshWeather(); };
            SidePrayer.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenSettings("prayer"); };
            SideDue.MouseLeftButtonUp += (_, e) => { e.Handled = true; if (DeadlinesOn) ShowDeadlines(); else OpenSettings("calendar"); };
            ShowSide();
        }

        /// <summary>The pencil is only there on a page that can be arranged.</summary>
        void ShowEditButton()
        {
            bool can = !Editing && HdrFlash.Text.Length == 0 && (_tabPanel == WidgetsTab || _tabPanel == HomeTab);
            BtnEdit.Visibility = can ? Visibility.Visible : Visibility.Collapsed;
            string what = _tabPanel == HomeTab ? "Choose what sits beside your music" : "Edit widgets";
            BtnEdit.ToolTip = what;
            AutomationProperties.SetName(BtnEdit, what);
        }

        static void Glide(IAnimatable on, DependencyProperty what, double to, bool glide)
        {
            if (glide && !ReducedMotion)
            {
                on.BeginAnimation(what, new DoubleAnimation(to, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                return;
            }
            on.BeginAnimation(what, null);
            ((DependencyObject)on).SetValue(what, to);
        }

        // ------------------------------------------------------------------ the widgets page

        const double EditCardHeight = 164, EditMostScale = 0.8, EditRowHeight = 134;

        /// <summary>One line of unused widgets below, or two.</summary>
        double EditHeight => _editTrayLines > 1 ? 308 : 272;
        int _editTrayLines = 1;

        sealed class EditTile
        {
            public string Id;
            public Border Card;
            public double Width;
            public Grid Box;
            public Rectangle Edge;
            public Button Remove;
            public readonly ScaleTransform Scale = new(), RemoveScale = new();
            public readonly TranslateTransform Place = new();
        }

        /// <summary>What the pointer holds: a widget on the page, or one from the row of unused ones.</summary>
        sealed class EditGrab
        {
            public string Id;
            public bool FromTray, Moved;
            public Point Start;
            public double PartX, PartY; // where on the card it is held, from 0 to 1
            public int Slot = -1;       // where it would land, or -1 when it is not over the page
        }

        bool _arranging;
        EditGrab _grab;
        List<string> _editOrder = new();
        readonly Dictionary<string, EditTile> _editTiles = new();

        double EditRoom => WidgetsWidth - TabHost.Margin.Left - TabHost.Margin.Right;

        /// <summary>Whether a widget is on the page, also while the page is being arranged.</summary>
        bool WidgetShown(string id) => (_arranging ? _editOrder : _settings.Widgets).Contains(id);

        void StartWidgetEdit()
        {
            if (_arranging || _tabPanel != WidgetsTab) return;
            StopMirror(); // nothing in the row works while it is being moved
            var cards = WidgetCards();
            _editOrder = _settings.Widgets.Where(cards.ContainsKey).Distinct().ToList();
            double x = -WidgetScroll.HorizontalOffset;
            var from = new Dictionary<string, double>();
            foreach (FrameworkElement card in WidgetRow.Children)
            {
                x += card.Margin.Left;
                from[cards.First(c => c.Value.card == card).Key] = x;
                x += card.Width;
            }
            WidgetRow.Children.Clear();
            _arranging = true;
            BtnMirrorSize.Visibility = Visibility.Collapsed;
            WidgetScroll.Visibility = WidgetsEmpty.Visibility = BtnWidgetsLeft.Visibility = BtnWidgetsRight.Visibility = Visibility.Collapsed;
            EditView.Visibility = Visibility.Visible;
            foreach (var id in _editOrder) AddEditTile(id).Place.X = from.GetValueOrDefault(id);
            PlaceEditTiles(true);
            ShowEditTray();
            ShowEditButton();
            ResizeExpanded();
        }

        /// <summary>Done keeps the new arrangement, Cancel goes back to the one before. Leaving the page counts as Done.</summary>
        void FinishWidgetEdit(bool keep)
        {
            if (!_arranging) return;
            EditLost();
            foreach (var id in _editTiles.Keys.ToList()) RemoveEditTile(id);
            _arranging = false;
            BtnMirrorSize.Visibility = Visibility.Visible;
            if (keep && !_editOrder.SequenceEqual(_settings.Widgets))
            {
                _settings.Widgets = _editOrder.ToList();
                _settings.Save();
            }
            EditView.Visibility = Visibility.Collapsed;
            WidgetScroll.Visibility = Visibility.Visible;
            _hints = default;
            LayoutWidgets();
            if (_tabPanel != WidgetsTab || !_expanded) return;
            ShowEditButton();
            RefreshWidgets();
            ResizeExpanded();
        }

        EditTile AddEditTile(string id)
        {
            var (card, width) = WidgetCards()[id];
            card.Width = width;
            card.Margin = new Thickness();
            card.IsHitTestVisible = false; // the tile is what you take hold of
            var t = new EditTile { Id = id, Card = card, Width = width };
            string name = AllWidgets.First(w => w.id == id).name;
            t.Edge = new Rectangle { RadiusX = WindowOn ? 0 : 18, RadiusY = WindowOn ? 0 : 18, Stroke = Res("Tertiary"), StrokeThickness = 1.5, StrokeDashArray = new DoubleCollection { 4, 3 }, IsHitTestVisible = false };
            t.Remove = new Button
            {
                Style = (Style)FindResource("IconButton"), Width = 24, Height = 24, FontSize = 10, Content = "", Background = Tones.Of("Button"), ToolTip = "Take it off the page", Tag = "remove:" + id,
            };
            AutomationProperties.SetName(t.Remove, "Remove " + name);
            t.Remove.Click += (_, _) => RemoveWidget(id);
            // In a holder of its own: the button's own transform is what shows a press.
            var corner = new Border { Child = t.Remove, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -9, -9, 0), RenderTransform = t.RemoveScale, RenderTransformOrigin = new Point(1, 0) };
            t.Box = new Grid { Width = width, Height = EditCardHeight, Background = Brushes.Transparent, Cursor = Cursors.SizeAll, Tag = "tile:" + id, RenderTransform = new TransformGroup { Children = { t.Scale, t.Place } } };
            t.Box.Children.Add(card); t.Box.Children.Add(t.Edge); t.Box.Children.Add(corner);
            t.Box.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                EditDown(id, false, e.GetPosition(EditRow));
                EditView.CaptureMouse();
            };
            _editTiles[id] = t;
            EditRow.Children.Add(t.Box);
            return t;
        }

        void RemoveEditTile(string id)
        {
            if (!_editTiles.Remove(id, out var t)) return;
            t.Box.Children.Clear();
            t.Card.IsHitTestVisible = true;
            EditRow.Children.Remove(t.Box);
        }

        /// <summary>The row as it would be if you let go now.</summary>
        List<string> EditRowNow(int slot)
        {
            var row = _editOrder.ToList();
            if (_grab is not { Moved: true }) return row;
            row.Remove(_grab.Id);
            if (slot >= 0) row.Insert(Math.Min(slot, row.Count), _grab.Id);
            return row;
        }

        /// <summary>All of them are in view while you arrange them: a little smaller than usual, and smaller still when there are many.</summary>
        (double scale, double left) FitEdit(List<string> row)
        {
            var cards = WidgetCards();
            double gaps = WidgetGap * Math.Max(0, row.Count - 1), need = row.Sum(id => cards[id].width);
            double scale = need == 0 ? EditMostScale : Math.Min(EditMostScale, (EditRoom - gaps) / need);
            return (scale, (EditRoom - need * scale - gaps) / 2);
        }

        void PlaceEditTiles(bool glide)
        {
            var row = EditRowNow(_grab?.Slot ?? -1);
            var (scale, x) = FitEdit(row);
            double y = (EditRowHeight - EditCardHeight * scale) / 2;
            string held = _grab is { Moved: true } ? _grab.Id : null;
            EditSlot.Visibility = Visibility.Collapsed;
            foreach (var id in row)
            {
                var t = _editTiles[id];
                if (id == held)
                {
                    EditSlot.Visibility = Visibility.Visible;
                    EditSlot.Width = t.Width * scale; EditSlot.Height = EditCardHeight * scale;
                    EditSlot.RadiusX = EditSlot.RadiusY = WindowOn ? 0 : 18 * scale;
                    Canvas.SetLeft(EditSlot, x); Canvas.SetTop(EditSlot, y);
                }
                else
                {
                    Glide(t.Place, TranslateTransform.XProperty, x, glide);
                    Glide(t.Place, TranslateTransform.YProperty, y, glide);
                    Glide(t.Scale, ScaleTransform.ScaleXProperty, scale, glide);
                    Glide(t.Scale, ScaleTransform.ScaleYProperty, scale, glide);
                }
                t.RemoveScale.ScaleX = t.RemoveScale.ScaleY = 1 / scale; // the button stays big enough to hit
                x += t.Width * scale + WidgetGap;
            }
            EditNothing.Visibility = row.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        void EditDown(string id, bool fromTray, Point at)
        {
            _grab = new EditGrab { Id = id, FromTray = fromTray, Start = at, PartX = 0.5, PartY = 0.5 };
            if (fromTray) return;
            var t = _editTiles[id];
            _grab.PartX = (at.X - t.Place.X) / (t.Width * t.Scale.ScaleX);
            _grab.PartY = (at.Y - t.Place.Y) / (EditCardHeight * t.Scale.ScaleY);
        }

        void EditMove(Point at)
        {
            if (_grab == null) return;
            if (!_grab.Moved)
            {
                if ((at - _grab.Start).Length < 4) return; // a click isn't a drag
                _grab.Moved = true;
                var lifted = _grab.FromTray ? AddEditTile(_grab.Id) : _editTiles[_grab.Id];
                Panel.SetZIndex(lifted.Box, 10);
                lifted.Edge.Stroke = Res("Accent");
                lifted.Remove.Visibility = Visibility.Collapsed;
                if (_grab.FromTray) ShowEditTray();
                _grab.Slot = -2; // not decided yet, so it is placed below
            }
            var t = _editTiles[_grab.Id];
            at.X = Math.Clamp(at.X, 0, EditRoom);
            at.Y = Math.Max(at.Y, 0);
            bool over = at.Y < EditRowHeight + 10;
            double scale = FitEdit(EditRowNow(0)).scale;
            int slot = over ? SlotAt(at.X + (0.5 - _grab.PartX) * t.Width * scale) : -1;
            if (slot != _grab.Slot)
            {
                _grab.Slot = slot;
                PlaceEditTiles(true);
                ShowEditHint();
            }
            // Exactly under the pointer, held where you took it.
            Glide(t.Scale, ScaleTransform.ScaleXProperty, scale, false);
            Glide(t.Scale, ScaleTransform.ScaleYProperty, scale, false);
            Glide(t.Place, TranslateTransform.XProperty, at.X - _grab.PartX * t.Width * scale, false);
            Glide(t.Place, TranslateTransform.YProperty, at.Y - _grab.PartY * EditCardHeight * scale, false);
        }

        /// <summary>The place in the row whose middle is nearest to the middle of what you hold.</summary>
        int SlotAt(double middle)
        {
            int best = 0;
            double nearest = double.MaxValue;
            for (int i = 0; i <= _editOrder.Count(id => id != _grab.Id); i++)
            {
                var row = EditRowNow(i);
                var (scale, x) = FitEdit(row);
                for (int k = 0; k < i; k++) x += _editTiles[row[k]].Width * scale + WidgetGap;
                double off = Math.Abs(x + _editTiles[_grab.Id].Width * scale / 2 - middle);
                if (off < nearest) { nearest = off; best = i; }
            }
            return best;
        }

        void EditUp()
        {
            var g = _grab;
            if (g == null) return;
            if (!g.Moved)
            {
                _grab = null;
                if (g.FromTray) AddWidget(g.Id);
                return;
            }
            _editOrder = EditRowNow(g.Slot);
            LetGo(g);
        }

        /// <summary>The drag ended without letting go, because another window came up for example. It goes back to where it was.</summary>
        void EditLost()
        {
            if (_grab is { } g) LetGo(g);
        }

        void LetGo(EditGrab g)
        {
            _grab = null;
            if (_editTiles.TryGetValue(g.Id, out var t))
            {
                Panel.SetZIndex(t.Box, 0);
                t.Edge.Stroke = Res("Tertiary");
                t.Remove.Visibility = Visibility.Visible;
                if (!_editOrder.Contains(g.Id)) RemoveEditTile(g.Id);
            }
            PlaceEditTiles(true);
            ShowEditTray();
            if (g.FromTray && _editOrder.Contains(g.Id)) RefreshWidgets();
        }

        void AddWidget(string id)
        {
            if (!_arranging || _editOrder.Contains(id)) return;
            _editOrder.Add(id);
            var t = AddEditTile(id);
            var (scale, left) = FitEdit(_editOrder);
            t.Scale.ScaleX = t.Scale.ScaleY = scale;
            t.Place.X = left + _editOrder.Take(_editOrder.Count - 1).Sum(i => _editTiles[i].Width * scale + WidgetGap);
            t.Place.Y = (EditRowHeight - EditCardHeight * scale) / 2;
            if (!ReducedMotion) t.Box.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));
            PlaceEditTiles(true);
            ShowEditTray();
            RefreshWidgets(); // it may never have been filled in
        }

        void RemoveWidget(string id)
        {
            if (!_arranging || !_editOrder.Remove(id)) return;
            RemoveEditTile(id);
            PlaceEditTiles(true);
            ShowEditTray();
        }

        void ShowEditTray()
        {
            EditTray.Children.Clear();
            foreach (var w in AllWidgets.Where(w => !_editOrder.Contains(w.id)))
            {
                var chip = EditChip(w.glyph, w.name, "add:" + w.id, "Add " + w.name);
                if (_grab is { Moved: true } && _grab.Id == w.id) chip.Opacity = 0.35;
                chip.Margin = new Thickness(0, 0, 6, 6);
                chip.Click += (_, _) => AddWidget(w.id); // from a screen reader; the pointer is handled below
                chip.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    EditDown(w.id, true, e.GetPosition(EditRow));
                    EditView.CaptureMouse();
                };
                EditTray.Children.Add(chip);
            }
            ShowEditHint();
            EditTray.Measure(new Size(EditRoom - EditButtons.ActualWidth - EditButtons.Margin.Left, double.PositiveInfinity));
            int lines = EditTray.DesiredSize.Height > 40 ? 2 : 1;
            if (lines == _editTrayLines) return;
            _editTrayLines = lines;
            if (_arranging && _tabPanel == WidgetsTab) ResizeExpanded();
        }

        void ShowEditHint()
        {
            bool leaving = _grab is { Moved: true, FromTray: false, Slot: < 0 };
            EditHint.Foreground = Res(leaving ? "Orange" : "Secondary");
            EditHint.Text = leaving ? "Let go to take it off the page"
                : EditTray.Children.Count == 0 ? "Drag to move. Everything is on the page."
                : "Drag to move. Drag one up to add it, or click it.";
        }

        Button EditChip(string glyph, string name, string tag, string says)
        {
            var text = new StackPanel { Orientation = Orientation.Horizontal };
            text.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
            text.Children.Add(new TextBlock { Text = name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
            var chip = new Button { Style = (Style)FindResource("PillButton"), Height = 30, Content = text, Tag = tag };
            AutomationProperties.SetName(chip, says);
            return chip;
        }

        // ------------------------------------------------------------------ beside the music

        static readonly (string id, string glyph, string name)[] AllSides =
        {
            ("calendar", "", "Calendar"), ("clock", "", "Clock"), ("weather", "", "Weather"), ("due", "", "Deadlines"), ("prayer", "", "Prayer times"),
        };

        sealed class SideGrab { public string Id; public Point Start; public bool Moved, Over; public TranslateTransform Shift; public FrameworkElement Holder; }

        bool _editingSide;
        string _sidePick;
        SideGrab _sideGrab;

        /// <summary>What is beside the music now, also while you are choosing.</summary>
        string Side
        {
            get
            {
                string s = _editingSide ? _sidePick : _settings.HomeSide;
                return AllSides.Any(a => a.id == s) ? s : "calendar";
            }
        }

        bool SideOpen(string id) => _expanded && _tabPanel == HomeTab && Side == id;

        void ShowSide()
        {
            foreach (var (id, view) in new (string, FrameworkElement)[] { ("calendar", SideCalendar), ("clock", SideClock), ("weather", SideWeather), ("due", SideDue), ("prayer", SidePrayer) })
                view.Visibility = id == Side ? Visibility.Visible : Visibility.Collapsed;
            if (SideOpen("weather")) RefreshWeather();
            if (SideOpen("due")) RenderDeadlines();
            if (SideOpen("prayer")) RenderPrayers();
        }

        void StartSideEdit()
        {
            if (_editingSide || _tabPanel != HomeTab) return;
            _sidePick = Side;
            _editingSide = true;
            MusicView.Opacity = NoMusicView.Opacity = 0;
            MusicView.IsHitTestVisible = NoMusicView.IsHitTestVisible = SideHost.IsHitTestVisible = false;
            SideEdit.Visibility = SideEdge.Visibility = Visibility.Visible;
            ShowSideChips();
            ShowEditButton();
        }

        void FinishSideEdit(bool keep)
        {
            if (!_editingSide) return;
            SideLost();
            string picked = Side;
            _editingSide = false;
            if (keep && picked != Side) { _settings.HomeSide = picked; _settings.Save(); }
            MusicView.Opacity = NoMusicView.Opacity = 1;
            MusicView.IsHitTestVisible = NoMusicView.IsHitTestVisible = SideHost.IsHitTestVisible = true;
            SideEdit.Visibility = SideEdge.Visibility = Visibility.Collapsed;
            ShowSide();
            ShowEditButton();
        }

        void PickSide(string id)
        {
            if (!_editingSide) return;
            _sidePick = id;
            ShowSide();
            ShowSideChips();
        }

        void ShowSideChips()
        {
            SideChips.Children.Clear();
            foreach (var s in AllSides)
            {
                var chip = EditChip(s.glyph, s.name, "side:" + s.id, s.name);
                if (s.id == Side) { chip.Background = Res("Accent"); chip.Foreground = Res("OnColour"); }
                var shift = new TranslateTransform();
                var holder = new Border { Child = chip, Margin = new Thickness(0, 0, 6, 6), RenderTransform = shift };
                chip.Click += (_, _) => PickSide(s.id);
                chip.PreviewMouseLeftButtonDown += (_, e) =>
                {
                    e.Handled = true;
                    SideDown(s.id, holder, shift, e.GetPosition(HomeTab));
                    SideEdit.CaptureMouse();
                };
                SideChips.Children.Add(holder);
            }
        }

        void SideDown(string id, FrameworkElement holder, TranslateTransform shift, Point at) => _sideGrab = new SideGrab { Id = id, Holder = holder, Shift = shift, Start = at };

        void SideMove(Point at)
        {
            var g = _sideGrab;
            if (g == null || (!g.Moved && (at - g.Start).Length < 4)) return;
            g.Moved = true;
            Panel.SetZIndex(g.Holder, 10);
            g.Shift.X = at.X - g.Start.X; g.Shift.Y = at.Y - g.Start.Y;
            g.Over = at.X > HomeTab.ActualWidth - SideHost.ActualWidth - 18;
            SideEdge.Stroke = Res(g.Over ? "Accent" : "Tertiary");
        }

        void SideUp()
        {
            var g = _sideGrab;
            if (g == null) return;
            SideLost();
            if (!g.Moved || g.Over) PickSide(g.Id);
        }

        void SideLost()
        {
            if (_sideGrab is not { } g) return;
            _sideGrab = null;
            Panel.SetZIndex(g.Holder, 0);
            SideEdge.Stroke = Res("Tertiary");
            Glide(g.Shift, TranslateTransform.XProperty, 0, true);
            Glide(g.Shift, TranslateTransform.YProperty, 0, true);
        }

        /// <summary>The next three, in the narrow space beside the music.</summary>
        void RenderSideDeadlines(List<Deadline> rows, DateTime now)
        {
            SideDueList.Children.Clear();
            // Colours by name, so that they follow when another look is chosen while this is on screen.
            void Line(string s, double size, string colour, bool bold, double top)
            {
                var t = new TextBlock
                {
                    Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = rows.Count == 0 ? TextWrapping.Wrap : TextWrapping.NoWrap, Margin = new Thickness(0, top, 0, 0),
                };
                if (colour == null) t.Foreground = Tones.Of("Text"); else t.SetResourceReference(TextBlock.ForegroundProperty, colour);
                SideDueList.Children.Add(t);
            }
            if (rows.Count == 0)
            {
                Line(!DeadlinesOn ? "Click to connect your university's Moodle" : _moodle.Error ?? (_moodle.Loaded ? "Nothing to hand in" : "Loading…"), 12, "Secondary", false, 0);
                return;
            }
            foreach (var d in rows.Take(3))
            {
                Line(d.Title, 12.5, null, true, SideDueList.Children.Count == 0 ? 0 : 7);
                Line(DueText(d, now), 11, d.Due <= now ? "Secondary" : DueColour(d, now), false, 0);
            }
        }
    }
}
