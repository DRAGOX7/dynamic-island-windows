using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        readonly WeatherService _weather = new();
        CameraService _camera;
        DateTime _weatherAt = DateTime.MinValue;
        bool _weatherBusy;

        void InitWidgets()
        {
            _camera = new CameraService(Dispatcher);
            _camera.FrameReady += bmp =>
            {
                if (MirrorBrush.ImageSource != bmp) MirrorBrush.ImageSource = bmp;
                MirrorHint.Visibility = Visibility.Collapsed;
            };
            _camera.Blocked += () =>
            {
                MirrorBrush.ImageSource = null;
                MirrorHint.Visibility = Visibility.Visible;
                MirrorText.Text = "No live picture. Your camera may be covered or turned off.";
            };
            MirrorCard.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                if (_camera.Running) StopMirror(); else StartMirror();
            };
            BtnMirrorSize.Click += (_, _) => SetMirrorLarge(!_mirrorLarge);
            // More widgets than fit: the wheel or the arrows scroll the row sideways.
            WidgetsTab.PreviewMouseWheel += (_, e) => { e.Handled = true; ScrollWidgets(WidgetScroll.HorizontalOffset - e.Delta * 0.8, false); };
            WidgetScroll.ScrollChanged += (_, _) => ShowWidgetHints();
            BtnWidgetsLeft.Click += (_, _) => ScrollToHiddenWidget(false);
            BtnWidgetsRight.Click += (_, _) => ScrollToHiddenWidget(true);
            WidgetRow.MouseRightButtonUp += (_, e) => { e.Handled = true; OpenSettings("widgets"); };
            WidgetsEmpty.MouseLeftButtonUp += (_, e) => { e.Handled = true; StartWidgetEdit(); };
            LayoutWidgets();
            PrayerCard.MouseLeftButtonUp += (_, e) => { e.Handled = true; OpenSettings("prayer"); };
            WeatherCard.MouseLeftButtonUp += (_, e) => { e.Handled = true; _weatherAt = DateTime.MinValue; RefreshWeather(); };
            UpdateCalendar();
        }

        void RefreshWidgets()
        {
            UpdateBatteryUi();
            StartPulse();
            RefreshWeather();
            RefreshUsage();
            RenderNext();
            RenderPrayers();
        }

        async void RefreshWeather()
        {
            if (!_settings.Weather)
            {
                WxSymbol.Text = ""; WxTemp.Text = "Off"; WxDesc.Text = "Weather is off. Right-click to change it"; WxRange.Text = ""; WxDays.Children.Clear();
                return;
            }
            if (_weatherBusy || (DateTime.Now - _weatherAt).TotalMinutes < 20) return;
            _weatherBusy = true;
            string city = _settings.WeatherCity;
            if (_weatherAt == DateTime.MinValue) { WxTemp.Text = "…"; WxDesc.Text = city ?? "Finding your location"; }
            try
            {
                bool fahrenheit = _settings.Fahrenheit;
                var w = await _weather.GetAsync(fahrenheit, city == null ? null : (_settings.WeatherLat, _settings.WeatherLon));
                if (w.Error != null)
                {
                    WxSymbol.Text = ""; WxTemp.Text = "—"; WxDesc.Text = w.Error; WxRange.Text = ""; WxDays.Children.Clear();
                    return;
                }
                // Unit or city changed while this was loading: show it, but fetch again next time the tab opens.
                _weatherAt = fahrenheit == _settings.Fahrenheit && city == _settings.WeatherCity ? DateTime.Now : DateTime.MinValue;
                WeatherCard.ToolTip = (city ?? "Where you are") + ". Click to refresh";
                var (sym, text) = WeatherService.Describe(w.Code, w.IsDay);
                WxSymbol.Text = sym;
                WxTemp.Text = $"{Math.Round(w.Temp)}°";
                WxDesc.Text = text;
                WxRange.Text = $"H {Math.Round(w.High)}°  L {Math.Round(w.Low)}°";
                ShowForecast(w.Days);
            }
            finally { _weatherBusy = false; }
        }

        void ShowForecast(System.Collections.Generic.List<DayForecast> days)
        {
            WxDays.Children.Clear();
            foreach (var d in days)
            {
                var (sym, text) = WeatherService.Describe(d.Code, true);
                var row = new Grid { Height = 23, ToolTip = text };
                foreach (int width in new[] { 34, 22, 26, 22 }) row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(width) });
                void Cell(int col, string s, Brush b, HorizontalAlignment al, string font = null)
                {
                    var t = new TextBlock { Text = s, FontSize = 11.5, Foreground = b, HorizontalAlignment = al, VerticalAlignment = VerticalAlignment.Center };
                    if (font != null) t.FontFamily = new FontFamily(font);
                    Grid.SetColumn(t, col);
                    row.Children.Add(t);
                }
                var secondary = (Brush)FindResource("Secondary");
                Cell(0, d.Date.ToString("ddd"), secondary, HorizontalAlignment.Left);
                Cell(1, sym, Brushes.White, HorizontalAlignment.Center, "Segoe UI Symbol");
                Cell(2, $"{Math.Round(d.High)}°", Brushes.White, HorizontalAlignment.Right);
                Cell(3, $"{Math.Round(d.Low)}°", secondary, HorizontalAlignment.Right);
                WxDays.Children.Add(row);
            }
        }

        void StopMirror()
        {
            if (_camera == null) return;
            _camera.Stop(); // even if it is still starting
            SetMirrorLarge(false);
            MirrorBrush.ImageSource = null;
            MirrorHint.Visibility = Visibility.Visible;
            MirrorText.Text = "Mirror\nClick to check your look";
        }

        // ------------------------------------------------------------------ calendar strip + clock

        void UpdateCalendar()
        {
            var today = DateTime.Today;
            var culture = CultureInfo.CurrentCulture;
            CalMonth.Text = culture.DateTimeFormat.GetMonthName(today.Month);
            CalDays.Children.Clear();
            var secondary = (Brush)FindResource("Secondary");
            for (int i = -2; i <= 2; i++)
            {
                var d = today.AddDays(i);
                CalDays.Children.Add(new TextBlock
                {
                    Text = culture.DateTimeFormat.GetShortestDayName(d.DayOfWeek).ToUpperInvariant(),
                    FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = i == 0 ? Brushes.White : secondary,
                    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3),
                });
            }
            for (int i = -2; i <= 2; i++)
            {
                var d = today.AddDays(i);
                var num = new TextBlock
                {
                    Text = d.Day.ToString(), FontSize = 13, FontWeight = i == 0 ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = i < 0 ? (Brush)FindResource("Tertiary") : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                };
                CalDays.Children.Add(i == 0
                    ? new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = (Brush)FindResource("Red"), Child = num }
                    : new Border { Width = 26, Height = 26, Child = num });
            }
            TickExpanded();
        }

        DateTime _calDay = DateTime.Today;

        void TickExpanded()
        {
            var now = DateTime.Now;
            if (now.Date != _calDay) { _calDay = now.Date; UpdateCalendar(); return; }
            CalTime.Text = now.ToString("t");
            CalDate.Text = now.ToString("dddd, MMM d");
        }

        // ------------------------------------------------------------------ the widget row

        bool _mirrorLarge;

        /// <summary>The page grows until any four widgets fit. Past that it would cover too much of what is under it, so the row scrolls.</summary>
        const double WidgetsMaxWidth = 804, WidgetGap = 8, WidgetFade = 56;
        double _widgetsNeed;

        double WidgetsWidth => _mirrorLarge ? PageWidth
            : _arranging ? Math.Max(PageWidth, Math.Min(WidgetsMaxWidth, _screenWidth - 40)) // it keeps its size while widgets come and go
            : Math.Clamp(_widgetsNeed + TabHost.Margin.Left + TabHost.Margin.Right, PageWidth, Math.Max(PageWidth, Math.Min(WidgetsMaxWidth, _screenWidth - 40)));

        /// <summary>Every widget there is, with the width it needs.</summary>
        System.Collections.Generic.Dictionary<string, (Border card, double width)> WidgetCards() => new()
        {
            ["weather"] = (WeatherCard, 226), ["pc"] = (PcCard, 140), ["mirror"] = (MirrorCard, 150),
            ["next"] = (NextCard, 200), ["usage"] = (UsageCard, 158), ["battery"] = (BatteryCard, 108),
            ["prayer"] = (PrayerCard, 232), ["due"] = (DueCard, 236),
        };

        /// <summary>Puts your widgets side by side. What is left over goes to the mirror, where space does the most good.</summary>
        void LayoutWidgets()
        {
            if (_arranging) { PlaceEditTiles(false); return; }
            const double gap = WidgetGap;
            var known = WidgetCards();
            var show = _mirrorLarge ? new() { "mirror" } : _settings.Widgets.Where(known.ContainsKey).Distinct().ToList();
            _widgetsNeed = show.Sum(w => known[w].width) + gap * (show.Count - 1);
            double room = WidgetsWidth - TabHost.Margin.Left - TabHost.Margin.Right;
            double spare = Math.Max(0, room - _widgetsNeed);
            double pixel = VisualTreeHelper.GetDpi(this).DpiScaleX;
            WidgetRow.Children.Clear();
            ScrollWidgets(0, false); // a different row starts at its beginning
            foreach (var w in show)
            {
                var (card, width) = known[w];
                // Whole screen pixels, rounded down: rounding up would push a row that fits just past the edge.
                card.Width = Math.Floor((width + (show.Contains("mirror") ? (w == "mirror" ? spare : 0) : spare / show.Count)) * pixel) / pixel;
                card.Margin = new Thickness(WidgetRow.Children.Count == 0 ? 0 : gap, 0, 0, 0);
                WidgetRow.Children.Add(card);
            }
            WidgetsEmpty.Visibility = show.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BtnMirrorSize.Content = _mirrorLarge ? "\uE73F" : "\uE740";
            BtnMirrorSize.ToolTip = _mirrorLarge ? "Smaller" : "Larger";
        }

        // ------------------------------------------------------------------ when they don't all fit

        static readonly DependencyProperty WidgetOffsetProperty = DependencyProperty.Register("WidgetOffset", typeof(double), typeof(MainWindow),
            new PropertyMetadata(0.0, (d, e) => ((MainWindow)d).WidgetScroll.ScrollToHorizontalOffset((double)e.NewValue)));

        void ScrollWidgets(double to, bool glide)
        {
            to = Math.Clamp(to, 0, WidgetScroll.ScrollableWidth);
            double from = WidgetScroll.HorizontalOffset;
            BeginAnimation(WidgetOffsetProperty, null); // the wheel takes over from an arrow that is still gliding
            if (!glide || ReducedMotion) { WidgetScroll.ScrollToHorizontalOffset(to); return; }
            BeginAnimation(WidgetOffsetProperty, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        /// <summary>Brings the next widget that is cut off on one side fully into view, clear of the fade.</summary>
        void ScrollToHiddenWidget(bool right)
        {
            double left = 0, offset = WidgetScroll.HorizontalOffset, view = WidgetScroll.ViewportWidth, to = right ? WidgetScroll.ScrollableWidth : 0;
            foreach (FrameworkElement card in WidgetRow.Children)
            {
                left += card.Margin.Left;
                double end = left + card.Width;
                if (right && end > offset + view - WidgetFade + 1) { to = end - view + WidgetFade; break; }
                if (!right && left < offset + WidgetFade - 1) to = left - WidgetFade;
                left = end;
            }
            ScrollWidgets(to, true);
        }

        (bool left, bool right, double view) _hints;

        /// <summary>An edge fades out and shows an arrow while there is more on that side.</summary>
        void ShowWidgetHints()
        {
            bool left = WidgetScroll.HorizontalOffset > 2, right = WidgetScroll.HorizontalOffset < WidgetScroll.ScrollableWidth - 2;
            var now = (left, right, WidgetScroll.ViewportWidth);
            if (now == _hints) return;
            _hints = now;
            BtnWidgetsLeft.Visibility = left ? Visibility.Visible : Visibility.Collapsed;
            BtnWidgetsRight.Visibility = right ? Visibility.Visible : Visibility.Collapsed;
            if (!left && !right) { WidgetScroll.OpacityMask = null; return; }
            double part = WidgetFade / WidgetScroll.ViewportWidth;
            var mask = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            mask.GradientStops.Add(new GradientStop(left ? Colors.Transparent : Colors.Black, 0));
            mask.GradientStops.Add(new GradientStop(Colors.Black, part));
            mask.GradientStops.Add(new GradientStop(Colors.Black, 1 - part));
            mask.GradientStops.Add(new GradientStop(right ? Colors.Transparent : Colors.Black, 1));
            mask.Freeze();
            WidgetScroll.OpacityMask = mask;
        }

        void SetMirrorLarge(bool on)
        {
            if (on == _mirrorLarge) return;
            _mirrorLarge = on;
            LayoutWidgets();
            ResizeExpanded();
            if (on && !_camera.Running) StartMirror();
        }

        async void StartMirror()
        {
            MirrorText.Text = "Starting camera…";
            var err = await _camera.StartAsync();
            if (err != null && _expanded && _tabPanel == WidgetsTab) MirrorText.Text = err;
        }

        // ------------------------------------------------------------------ Claude Code use

        readonly ClaudeUsage _usage = new();

        void TickUsage()
        {
            if (_expanded && _tabPanel == WidgetsTab && _tickCount % 25 == 0) RefreshUsage();
        }

        async void RefreshUsage()
        {
            if (_mirrorLarge || !WidgetShown("usage")) return;
            if (!_usage.Loaded) { UseToday.Text = "…"; UseNote.Text = "Counting your week"; }
            if (await _usage.RefreshAsync()) ShowUsage();
        }

        void ShowUsage()
        {
            UseBars.Children.Clear();
            if (!_usage.Found) { UseToday.Text = "—"; UseNote.Text = "Claude Code isn't used on this PC"; return; }
            UseToday.Text = ClaudeUsage.Short(_usage.Today);
            UseNote.Text = $"tokens today, {ClaudeUsage.Short(_usage.LastFiveHours)} in the last 5 hours";
            double most = Math.Max(1, _usage.PerDay.Max());
            for (int i = 0; i < _usage.PerDay.Length; i++)
            {
                bool today = i == _usage.PerDay.Length - 1;
                var day = DateTime.Today.AddDays(i - _usage.PerDay.Length + 1);
                UseBars.Children.Add(new Border
                {
                    Height = Math.Max(3, 36 * _usage.PerDay[i] / most), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(2, 0, 2, 0), CornerRadius = new CornerRadius(3),
                    Background = today ? (Brush)FindResource("Accent") : (Brush)FindResource("Tertiary"), ToolTip = $"{day:dddd}: {ClaudeUsage.Short(_usage.PerDay[i])} tokens",
                });
            }
        }

        void ShutdownServices()
        {
            try { _audio?.Dispose(); } catch { }
            try { _brightness?.Dispose(); } catch { }
            try { _camera?.Stop(); } catch { }
            try { _agents?.Dispose(); } catch { }
            try { _downloads?.Dispose(); } catch { }
            try { _feed?.Dispose(); } catch { }
            try { _devices?.Dispose(); } catch { }
            try { _jobs?.Dispose(); } catch { }
            StopAlarmSound();
            _settings.Save();
        }
    }
}
