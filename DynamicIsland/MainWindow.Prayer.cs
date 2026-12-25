using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>The next prayer: a widget, a line on the closed island, and a quiet word when it comes near. Off until you choose a city.</summary>
    public partial class MainWindow
    {
        /// <summary>A prayer still counts as "now" for this long.</summary>
        static readonly TimeSpan PrayerNow = TimeSpan.FromMinutes(5);
        readonly HashSet<(long, bool)> _prayersTold = new();
        string _prayerDrawn;

        /// <summary>The clock. Tests put their own here.</summary>
        internal Func<DateTimeOffset> PrayerClock = () => DateTimeOffset.Now;

        bool PrayersOn => _settings.PrayerCity != null;
        string PrayerMethod => _settings.PrayerMethod ?? PrayerTimes.ForCountry(_settings.PrayerCountry);

        PrayerTimes.Day PrayerDay(DateTime date) =>
            PrayerTimes.For(date, _settings.PrayerLat, _settings.PrayerLon, PrayerMethod, _settings.PrayerHanafi, _settings.PrayerAdjust);

        (DateTime asked, string with, List<(DateTime date, PrayerTimes.Day day)> days) _prayerDays;

        /// <summary>The prayer that is now or comes next, and the day it belongs to. Null without a city or where the sun doesn't set.</summary>
        (PrayerTimes.Prayer next, PrayerTimes.Day day)? NextPrayer()
        {
            if (!PrayersOn) return null;
            var now = PrayerClock();
            var today = now.LocalDateTime.Date;
            string with = $"{_settings.PrayerLat}|{_settings.PrayerLon}|{PrayerMethod}|{_settings.PrayerHanafi}|{string.Join(",", _settings.PrayerAdjust)}";
            if (_prayerDays.asked != today || _prayerDays.with != with)
                _prayerDays = (today, with, new[] { -1, 0, 1, 2 }.Select(d => (today.AddDays(d), PrayerDay(today.AddDays(d)))).ToList());
            foreach (var (_, day) in _prayerDays.days)
                if (day?.Prayers.FirstOrDefault(p => p.At > now - PrayerNow) is { } p) return (p, day);
            return null;
        }

        static string ClockText(DateTimeOffset t) => t.LocalDateTime.ToString("t");

        /// <summary>"now", "in 12 min", "in 2 h 5 min"</summary>
        string Until(DateTimeOffset t)
        {
            int m = (int)Math.Ceiling((t - PrayerClock()).TotalMinutes);
            return m <= 0 ? "now" : m < 60 ? $"in {m} min" : m % 60 == 0 ? $"in {m / 60} h" : $"in {m / 60} h {m % 60} min";
        }

        string PrayerLine() => NextPrayer() is { } n ? $"{n.next.Name} {Until(n.next.At)}" : "";

        static string PrayerGlyph(PrayerTimes.Prayer p) => p.Index is 1 or 2 ? "" : ""; // sun, moon

        void TickPrayers()
        {
            if (!PrayersOn) return;
            if ((_expanded && _tabPanel == WidgetsTab) || SideOpen("prayer")) RenderPrayers();
            if (NextPrayer() is not { } n) return;
            var left = n.next.At - PrayerClock();
            bool here = left <= TimeSpan.Zero;
            int before = _settings.PrayerBefore;
            // Only close to the moment it is about. Waking the PC an hour later is no time for it.
            if (here ? !_settings.PrayerAtTime || left < -TimeSpan.FromMinutes(3)
                     : before == 0 || left > TimeSpan.FromMinutes(before) || left < TimeSpan.FromMinutes(Math.Max(0, before - 3))) return;
            var key = (n.next.At.UtcTicks, here);
            if (_prayersTold.Contains(key)) return;
            // Not over something that waits for your answer. It is tried again every second for three minutes.
            if (Asking || _prompting || _askShown != null || _questionShown != null || _transient == Mode.Alert || _hiddenForFullscreen) return;
            _prayersTold.Add(key);
            string when = here ? "Now" : Until(n.next.At);
            if (_expanded) Flash($"{n.next.Name} {when.ToLowerInvariant()}");
            else ShowNotice(PrayerGlyph(n.next), "Accent", n.next.Name, $"{when}, {ClockText(n.next.At)}", 8);
            if (_settings.PrayerSound) Chime();
        }

        void RenderPrayers()
        {
            var n = NextPrayer();
            string now = n is { } x ? $"{x.next.At.Ticks} {Until(x.next.At)} {string.Join(",", x.day.Prayers.Select(p => p.At.Ticks))}" : "none " + PrayersOn;
            if (now == _prayerDrawn) return;
            _prayerDrawn = now;
            PrList.Children.Clear();
            if (n is not { } next)
            {
                PrName.Text = PrayersOn ? "—" : "";
                PrTime.Text = "";
                PrLeft.Text = PrayersOn ? "The sun doesn't rise or set there today" : "Click to choose your city";
                PrLeft.Foreground = Res("Secondary");
                PrayerCard.ToolTip = null;
                return;
            }
            PrName.Text = next.next.Name;
            PrTime.Text = ClockText(next.next.At);
            PrLeft.Text = Until(next.next.At) is "now" ? "Now" : Until(next.next.At);
            PrLeft.Foreground = Res("Accent");
            PrayerCard.ToolTip = $"{_settings.PrayerCity}. Sunrise {ClockText(next.day.Sunrise)}";
            foreach (var p in next.day.Prayers)
            {
                bool on = p == next.next, past = p.At < next.next.At;
                var line = new DockPanel { Height = 23 };
                var t = new TextBlock { Text = ClockText(p.At), FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
                t.SetValue(System.Windows.Documents.Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);
                var name = new TextBlock { Text = p.Name, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
                t.Foreground = on ? Res("Accent") : past ? Res("Tertiary") : Tones.Of("Text");
                name.Foreground = on ? Res("Accent") : past ? Res("Tertiary") : Res("Secondary");
                if (on) t.FontWeight = name.FontWeight = FontWeights.SemiBold;
                DockPanel.SetDock(t, Dock.Right);
                line.Children.Add(t);
                line.Children.Add(name);
                PrList.Children.Add(line);
            }
        }

        // ------------------------------------------------------------------ settings

        void BuildPrayer()
        {
            void Changed() { _settings.Save(); _prayerDrawn = null; UpdateIdleText(); }
            void Again() { Changed(); if (_setShown == "prayer") { if (_typing) ExitTypingMode(); RebuildSettingsPage(); } }

            var problem = ProblemLine();
            problem.Margin = new Thickness(12, -4, 12, 10);
            void Choose(string name, double lat, double lon, string country)
            {
                bool first = !PrayersOn;
                _settings.PrayerCity = name; _settings.PrayerLat = lat; _settings.PrayerLon = lon; _settings.PrayerCountry = country;
                if (first && !_settings.Widgets.Contains("prayer")) { _settings.Widgets.Insert(0, "prayer"); LayoutWidgets(); }
                Again();
            }

            if (!PrayersOn)
            {
                var stack = new StackPanel();
                stack.Children.Add(Row("Where are you?", "Type your city, or let Windows say roughly where you are", SetPill("Use my location", async () =>
                {
                    problem.Text = "Looking…";
                    var (lat, lon, error) = await WeatherService.HereAsync();
                    if (error != null) { problem.Text = error; return; }
                    string region = null;
                    try { region = Windows.System.UserProfile.GlobalizationPreferences.HomeGeographicRegion; } catch { }
                    Choose("Where you are", lat, lon, region);
                })));
                var (view, _) = Field("praycity", "City", "Use", async typed =>
                {
                    if (string.IsNullOrWhiteSpace(typed)) return;
                    problem.Text = "Looking…";
                    var (found, error) = await WeatherService.FindCityAsync(typed.Trim());
                    if (found == null) { problem.Text = error; return; }
                    Choose(found.Name, found.Lat, found.Lon, found.Country);
                });
                view.Margin = new Thickness(12, 0, 12, 10);
                stack.Children.Add(view);
                stack.Children.Add(problem);
                Card("Prayer times", stack);
                Note("The times are worked out on this PC, without internet. Only the name of a city you type is looked up, with Open-Meteo.");
                return;
            }

            Card(null,
                Row(_settings.PrayerCity, NextPrayer() is { } n ? PrayerLine() : "The sun doesn't rise or set there today", SetPill("Change or turn off", () =>
                {
                    _settings.PrayerCity = null;
                    Again();
                })),
                PickRow("praymethod", "Calculated the way of", null, () => _settings.PrayerMethod ?? "", v => { _settings.PrayerMethod = v == "" ? null : v; Again(); },
                    new[] { ("", "Automatic: " + PrayerTimes.Methods.First(m => m.Id == PrayerTimes.ForCountry(_settings.PrayerCountry)).Name) }.Concat(PrayerTimes.Methods.Select(m => (m.Id, m.Name))).ToArray()),
                Choice("prayasr", "Asr", "Hanafi is later", _settings.PrayerHanafi, v => { _settings.PrayerHanafi = v; Again(); }, ("Standard", false), ("Hanafi", true)));

            Card("Tell me",
                Choice("praybefore", "Before a prayer", "A short, quiet notice", _settings.PrayerBefore, v => _settings.PrayerBefore = v, ("Never", 0), ("5 min", 5), ("10 min", 10), ("15 min", 15), ("30 min", 30)),
                Toggle("praynow", "When it begins", null, _settings.PrayerAtTime, v => _settings.PrayerAtTime = v),
                Toggle("praysound", "Chime", "A short sound with the notice", _settings.PrayerSound, v => _settings.PrayerSound = v));

            var today = PrayerDay(PrayerClock().LocalDateTime.Date);
            if (today != null)
                Card("Today, and minutes to match your mosque", today.Prayers.Select(p =>
                {
                    int i = p.Index, now = _settings.PrayerAdjust[i];
                    Button Step(string text, int by)
                    {
                        var b = SetPill(text, () => { _settings.PrayerAdjust[i] = Math.Clamp(now + by, -60, 60); Again(); });
                        b.Width = 30; b.Padding = new Thickness(0); b.Tag = $"pray{i}{(by > 0 ? "+" : "-")}"; b.ToolTip = by > 0 ? "A minute later" : "A minute earlier";
                        return b;
                    }
                    var text = Words(now == 0 ? "0" : now.ToString("+0;−0"), 12, now == 0 ? "Secondary" : null);
                    text.Width = 34; text.TextAlignment = TextAlignment.Center;
                    var strip = new StackPanel { Orientation = Orientation.Horizontal };
                    strip.Children.Add(Step("−", -1)); strip.Children.Add(text); strip.Children.Add(Step("+", 1));
                    return Row(p.Name, ClockText(p.At), strip);
                }).ToArray());
            // The sun and this PC's clock can disagree about where you are.
            double offset = TimeZoneInfo.Local.GetUtcOffset(DateTime.Now).TotalHours, away = Math.Abs(_settings.PrayerLon / 15 - offset);
            Note((Math.Min(away, 24 - away) > 2.6 ? "That city is in another time zone. The times are shown in this PC's time. " : "")
                + "Mosques can differ by a few minutes. Compare with yours once and set the difference here. The next prayer can also be a widget, or stand on the closed island: Look, “With nothing going on, show”.");
        }

        /// <summary>A row whose answers unfold under it, for when there are too many to stand side by side.</summary>
        FrameworkElement PickRow(string id, string name, string detail, Func<string> get, Action<string> set, (string value, string label)[] options)
        {
            var stack = new StackPanel();
            var list = new WrapPanel { Margin = new Thickness(12, 0, 8, 8), Visibility = Visibility.Collapsed };
            string LabelOf(string v) => options.FirstOrDefault(o => o.value == v).label ?? options[0].label;
            var current = SetPill(LabelOf(get()), () => list.Visibility = list.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible);
            current.Tag = id;
            foreach (var (value, label) in options)
            {
                bool on = value == get();
                var b = SetPill(label, () => set(value));
                b.Tag = id + "=" + value; b.Height = 24; b.FontSize = 11.5; b.Margin = new Thickness(0, 0, 5, 5);
                b.Background = on ? Tones.Of("Text") : Res("Fill1");
                b.Foreground = on ? Tones.Of("OnText") : Tones.Of("Text");
                list.Children.Add(b);
            }
            stack.Children.Add(Row(name, detail, current));
            stack.Children.Add(list);
            return stack;
        }
    }
}
