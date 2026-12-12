using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace DynamicIsland.Services
{
    /// <summary>When a repeating reminder comes round again. Times are plain clock times, so 9:00 stays 9:00 when the clocks change.</summary>
    public static class Reminders
    {
        public const string Daily = "day", Weekdays = "weekdays", Weekly = "week";
        public static bool Known(string repeat) => repeat is Daily or Weekdays or Weekly;

        // Windows does not say which days are the weekend. Where the clock is tells it best: many people keep a region
        // setting from somewhere else for its date format. These are the places where it is Friday and Saturday.
        static readonly HashSet<string> Zones = new()
        {
            "Jordan Standard Time", "Arab Standard Time", "Arabic Standard Time", "Egypt Standard Time", "Syria Standard Time", "West Bank Standard Time",
            "Israel Standard Time", "Libya Standard Time", "Sudan Standard Time", "Bangladesh Standard Time",
        };
        static readonly HashSet<string> Regions = new() { "DZ", "OM", "MV" }; // these share a zone with places that rest on Sunday
        static bool? _friday;

        /// <summary>True where the working week is Sunday to Thursday.</summary>
        public static bool SundayToThursday
        {
            get
            {
                if (_friday is bool known) return known;
                string region = "";
                try { region = Windows.System.UserProfile.GlobalizationPreferences.HomeGeographicRegion; } catch { }
                return (_friday = Zones.Contains(TimeZoneInfo.Local.Id) || Regions.Contains(region ?? "")).Value;
            }
        }

        static bool WorkDay(DateTime d) => d.DayOfWeek != DayOfWeek.Saturday && d.DayOfWeek != (SundayToThursday ? DayOfWeek.Friday : DayOfWeek.Sunday);

        /// <summary>The first time after <paramref name="after"/> that a reminder first set for <paramref name="at"/> comes round.</summary>
        public static DateTime Next(DateTime at, string repeat, DateTime after)
        {
            int step = repeat == Weekly ? 7 : 1;
            if (at <= after) at = at.AddDays(step * Math.Floor((after - at).TotalDays / step));
            while (at <= after || (repeat == Weekdays && !WorkDay(at))) at = at.AddDays(step);
            return at;
        }

        /// <summary>The last time it came round, up to now.</summary>
        public static DateTime Latest(DateTime at, string repeat, DateTime now)
        {
            int step = repeat == Weekly ? 7 : 1;
            var last = at.AddDays(step * Math.Max(0, Math.Floor((now - at).TotalDays / step)));
            while (repeat == Weekdays && !WorkDay(last) && last > at) last = last.AddDays(-1);
            return last;
        }
    }

    /// <summary>What <see cref="WhenReader"/> found. Rest is the to-do without the words about time.</summary>
    public sealed record Timed(DateTime At, string Repeat, string Rest, bool Past);

    /// <summary>
    /// Finds a time in what you type: "call Sam tomorrow at 5", "pay rent in 2 hours", "water the plants every Friday",
    /// "اتصل بأحمد بكرا الساعة 5". Careful on purpose: a to-do that merely has a number in it is left alone.
    /// </summary>
    public static class WhenReader
    {
        const string L = @"(?<!\w)", R = @"(?![\w'])";
        const string Days = "monday|tuesday|wednesday|thursday|friday|saturday|sunday";
        const string ShortDays = "mon|tues?|wed|thu(?:rs?)?|fri|sat|sun";
        const string Months = "jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|june?|july?|aug(?:ust)?|sept?(?:ember)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?";
        // Arabic is matched after Plain(), which turns أ إ آ into ا, ة into ه and ى into ي.
        const string ArDays = "الاحد|الاثنين|التنين|الثلاثاء|الثلاثا|التلاتا|الاربعاء|الاربعا|الخميس|الجمعه|السبت";
        const string ArHours = "واحده|وحده|ثنتين|تنتين|ثلاثه|تلاته|اربعه|خمسه|سته|سبعه|ثمانيه|تمانيه|تسعه|عشره|احدعش|اثنعش|اطنعش";
        const string ArMorning = "صباحً?ا?ً?|الصبح|ص", ArEvening = "مساءً?ا?|المساء|المسا|العصر|المغرب|العشاء|العشا|بالليل|م", ArNoon = "الظهر|ظهرً?ا?ً?";

        // "slides for tomorrow" and "rest after Friday" say what it is about, not when to remind you.
        const string Not = @"(?<!(?:for|after|before|until|till|since|from)\s)";

        static Regex Rx(string p) => new(p, RegexOptions.CultureInvariant);

        static readonly Regex
            In = Rx(L + @"in\s+(?:(?<half>half\s+an\s+hour)|(?<quarter>a\s+quarter\s+of\s+an\s+hour)|(?<n>an?|one|two|three|four|five|six|seven|eight|nine|ten|fifteen|twenty|thirty|\d+(?:\.\d+)?)\s*(?<u>minutes?|mins?|hours?|hrs?|days?|weeks?|(?<=\d)[mh])(?:(?<andhalf>\s+and\s+a\s+half)|\s+(?:and\s+)?(?<n2>\d+)\s*(?:minutes?|mins?|m))?)" + R),
            ArIn = Rx(L + @"بعد\s+(?:(?<half>نصف?)\s+ساعه|(?<quarter>ربع)\s+ساعه|(?:(?<n>\d+|خمسه?|عشره?|ثلاثه?|تلات|اربعه?)\s*)?(?<u>دقيقتين|دقيقه|دقائق|دقايق|ساعتين|ساعه|ساعات|يومين|يوم|ايام|اسبوعين|اسبوع|اسابيع)(?<andhalf>\s+ونصف?)?)(?!\w)(?!\s+ال)"),

            EveryWord = Rx(L + $@"every\s+(?:(?<wd>weekday|work\s*day)|(?<day>day)|(?<week>week)|(?<d>{Days}|{ShortDays}))" + R + @"|" + L + $@"every\s+(?=(?:morning|afternoon|evening|night){R})"),
            EveryTail = Rx(L + @"(?:(?<wd>(?:on\s+)?weekdays)|(?<day>daily|everyday)|(?<week>weekly))(?=\s*$|\s+(?:at|@)\s|\s+\d)"),
            ArEvery = Rx(L + $@"(?:كل\s+(?:يوم\s+)?(?<d>{ArDays})|(?<day>كل\s+يوم|يوميً?اً?)|(?<week>كل\s+اسبوع|اسبوعيً?اً?))(?!\w)"),

            Tomorrow = Rx(@"(?<!\w)" + Not + @"(?:tomorrow|tomorow|tommorow|tmrw|tmr)" + R + @"|(?<!\w)(?<!(?:بعد|قبل)\s)(?:بكرا|بكره|باكر|غدً?ا?ً?)(?!\w)"),
            After = Rx(L + @"(?:the\s+)?day\s+after\s+tomorrow" + R + @"|(?<!\w)بعد\s+(?:بكرا|بكره|غدً?ا?ً?)(?!\w)"),
            Today = Rx(L + @"today" + R + @"|(?<!\w)اليوم(?!\w)"),
            Tonight = Rx(L + @"tonight" + R + @"|(?<!\w)الليله(?!\w)"),
            NextWeek = Rx(L + @"next\s+week" + R + @"|(?<!\w)الاسبوع\s+(?:الجاي|القادم)(?!\w)"),
            Weekday = Rx(L + Not + $@"(?:(?<sure>on|by|this|next)\s+(?<d>{Days}|{ShortDays})|(?<d>{Days}))" + R + $@"|(?<!\w)(?<!(?:بعد|قبل)\s(?:يوم\s)?)(?:(?<sure>يوم)\s+)?(?<d>{ArDays})(?!\w)"),
            Date = Rx(L + $@"(?:on\s+|by\s+)?(?:(?<n>\d{{1,2}})(?:st|nd|rd|th)?\s+(?:of\s+)?(?<mon>{Months})|(?<mon>{Months})\s+(?<n>\d{{1,2}})(?:st|nd|rd|th)?)" + R),

            ClockAp = Rx(@"(?<![\w:.])(?:(?:at|by)\s+|@\s*)?(?<h>\d{1,2})(?:[:.](?<m>[0-5]\d))?\s*(?:(?<am>a\.?m)|(?<pm>p\.?m))(?!\w)\.?"),
            ClockAt = Rx(L + @"(?:at\s+|@\s*)(?<h>\d{1,2}):(?<m>[0-5]\d)(?![\w:])"),
            HourAt = Rx(@"(?<!\w)(?:at\s+|@\s*)(?<h>\d{1,2})(?=\s*$|\s*[,;!?]|\.(?!\d)|\s+(?:o'?clock|on|today|tonight|tomorrow|tmrw|tmr|every|daily|weekly|in\s+the|about|with|for|and|to|next|this|" + Days + @")(?!\w))(?:\s+o'?clock)?"),
            Clock = Rx(@"(?<![\w:./])(?<h>\d{1,2}):(?<m>[0-5]\d)(?![\w:])"),
            ArClock = Rx(@"(?<!\w)(?:(?:ع|على)\s*)?(?:ال|عال)ساعه\s*(?<h>\d{1,2}|" + ArHours + @")(?::(?<m>[0-5]\d))?(?:\s+(?<q>ونصف?|وربع|وثلث|وتلت|الا\s+ربع|الا\s+ثلث|الا\s+تلت))?(?:\s*(?:(?<am>" + ArMorning + ")|(?<pm>" + ArEvening + ")|(?<noon>" + ArNoon + @")))?(?!\w)"),
            ArClockAp = Rx(@"(?<![\w:./])(?<h>\d{1,2})(?::(?<m>[0-5]\d))?\s*(?:(?<am>" + ArMorning + ")|(?<pm>" + ArEvening + ")|(?<noon>" + ArNoon + @"))(?!\w)"),
            Named = Rx(L + @"(?:at\s+)?(?:(?<noon>noon|midday)|(?<mid>midnight))" + R),
            Part = Rx(@"(?:(?<!\w)(?:in\s+the|this|at)\s+|(?<=(?:tomorrow|tmrw|day|every)\s+))(?<part>morning|afternoon|evening|night)" + R),
            ArPart = Rx(@"(?<!\w)(?<part>الصبح|الظهر|العصر|المغرب|المساء|المسا|بالليل)(?!\w)"),
            Lead = new(@"^\s*(?:(?:please\s+)?remind\s+me\s+(?:to\s+|about\s+)?|ذكرني\s+(?:ان\s+|أن\s+|إن\s+|ب)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Same length as the original, so positions still fit: lower case, 0-9 digits, one spelling per Arabic letter.</summary>
        internal static string Plain(string s) => string.Concat(s.Select(c => c switch
        {
            >= '٠' and <= '٩' => (char)('0' + (c - '٠')),
            'أ' or 'إ' or 'آ' => 'ا',
            'ى' => 'ي',
            'ة' => 'ه',
            '’' => '\'',
            _ => char.ToLowerInvariant(c),
        }));

        static double Number(string s) => s switch
        {
            "a" or "an" or "one" or "واحده" or "وحده" or "" => 1, "two" or "ثنتين" or "تنتين" => 2,
            "three" or "ثلاث" or "ثلاثه" or "تلات" or "تلاته" => 3, "four" or "اربع" or "اربعه" => 4, "five" or "خمس" or "خمسه" => 5,
            "six" or "سته" => 6, "seven" or "سبعه" => 7, "eight" or "ثمانيه" or "تمانيه" => 8, "nine" or "تسعه" => 9, "ten" or "عشر" or "عشره" => 10,
            "احدعش" => 11, "اثنعش" or "اطنعش" => 12, "fifteen" => 15, "twenty" => 20, "thirty" => 30,
            _ => double.Parse(s, CultureInfo.InvariantCulture),
        };

        static DayOfWeek DayOf(string s) => s[0] switch
        {
            'm' => DayOfWeek.Monday, 'w' => DayOfWeek.Wednesday, 'f' => DayOfWeek.Friday,
            't' => s[1] == 'u' ? DayOfWeek.Tuesday : DayOfWeek.Thursday,
            's' => s[1] == 'a' ? DayOfWeek.Saturday : DayOfWeek.Sunday,
            _ => s switch
            {
                "الاحد" => DayOfWeek.Sunday, "الاثنين" or "التنين" => DayOfWeek.Monday, "الخميس" => DayOfWeek.Thursday, "الجمعه" => DayOfWeek.Friday, "السبت" => DayOfWeek.Saturday,
                _ => s.StartsWith("الارب") ? DayOfWeek.Wednesday : DayOfWeek.Tuesday,
            },
        };

        /// <summary>Null when there is no time in it.</summary>
        public static Timed Read(string text, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 300) return null;
            try { return Find(text, now); }
            catch (Exception e) when (e is FormatException or OverflowException or ArgumentOutOfRangeException) { return null; } // "in 99999999 weeks"
        }

        static Timed Find(string text, DateTime now)
        {
            string s = Plain(text);
            var cuts = new List<(int at, int length)>();
            // A word is used once: "every Friday" is not also a Friday.
            Match Take(params Regex[] options)
            {
                foreach (var rx in options)
                    for (var m = rx.Match(s); m.Success; m = m.NextMatch())
                        if (!cuts.Any(c => m.Index < c.at + c.length && c.at < m.Index + m.Length)) { cuts.Add((m.Index, m.Length)); return m; }
                return null;
            }
            bool AtEdge(Match m) => s[..m.Index].Trim().Length == 0 || s[(m.Index + m.Length)..].Trim(' ', '.', '!', '،', ',').Length == 0;

            // ---- "in two hours"
            if (Take(In, ArIn) is { } gap)
            {
                string u = gap.Groups["u"].Value;
                double n = gap.Groups["half"].Success ? 0.5 : gap.Groups["quarter"].Success ? 0.25 : Number(gap.Groups["n"].Value) * (u.EndsWith("ين") ? 2 : 1);
                if (gap.Groups["andhalf"].Success) n += 0.5;
                bool minutes = u.StartsWith('m') || u.StartsWith("دق"), days = u.StartsWith('d') || u is "يوم" or "يومين" or "ايام", weeks = u.StartsWith('w') || u.StartsWith("اس");
                if (!days && !weeks)
                {
                    var at = now.AddMinutes(n * (minutes ? 1 : 60) + (gap.Groups["n2"].Success ? Number(gap.Groups["n2"].Value) : 0));
                    return Done(at.AddSeconds(-at.Second), null); // on the minute, so the list and the notice say the same time
                }
                var date = now.Date.AddDays(Math.Round(n * (weeks ? 7 : 1)));
                var hour = TakeTime(true);
                return Done(date + (hour == null ? TimeSpan.FromHours(9) : Later(hour.Value, null)), null);
            }

            // ---- how often, which day, what time
            string repeat = null;
            DayOfWeek? weekday = null;
            DateTime? day = null;
            bool isToday = false, tonight = false, sureDay = true;
            if (Take(EveryWord, EveryTail, ArEvery) is { } ev)
            {
                if (ev.Groups["d"].Success) { weekday = DayOf(ev.Groups["d"].Value); repeat = Reminders.Weekly; }
                else repeat = ev.Groups["wd"].Success ? Reminders.Weekdays : ev.Groups["week"].Success ? Reminders.Weekly : Reminders.Daily;
            }
            if (weekday == null)
            {
                if (Take(After) != null) day = now.Date.AddDays(2);
                else if (Take(Tomorrow) != null) day = now.Date.AddDays(1);
                else if (Take(Tonight) != null) { day = now.Date; isToday = tonight = true; }
                else if (Take(Today) != null) { day = now.Date; isToday = true; }
                else if (Take(NextWeek) != null) day = now.Date.AddDays(7);
                else if (Take(Date) is { } dm)
                {
                    int month = "janfebmaraprmayjunjulaugsepoctnovdec".IndexOf(dm.Groups["mon"].Value[..3], StringComparison.Ordinal) / 3 + 1, n = int.Parse(dm.Groups["n"].Value);
                    if (n < 1 || n > DateTime.DaysInMonth(now.Year, month)) return null;
                    day = new DateTime(now.Year, month, n);
                    if (day < now.Date) day = day.Value.AddYears(1);
                }
                else if (Take(Weekday) is { } wd) { weekday = DayOf(wd.Groups["d"].Value); sureDay = wd.Groups["sure"].Success || AtEdge(wd); }
            }

            bool hasDay = day != null || weekday != null || repeat != null;
            var time = TakeTime(hasDay);
            string part = (Take(Part) ?? (hasDay ? Take(ArPart) : null))?.Groups["part"].Value;
            if (tonight) part ??= "night";
            if (time == null && part == null && (!hasDay || isToday || !sureDay)) return null; // "Finish this today" has no time to remind you at

            DateTime result;
            if (day != null || weekday != null)
            {
                bool notToday = day != null && !isToday;
                TimeSpan? t = time == null ? PartHour(part) ?? TimeSpan.FromHours(9) : notToday || weekday != null ? Later(time.Value, part) : null;
                if (weekday != null)
                {
                    result = now.Date.AddDays(((int)weekday.Value - (int)now.DayOfWeek + 7) % 7) + t.Value;
                    if (result <= now) result = result.AddDays(7);
                }
                else if (t != null) result = day.Value + t.Value;
                else result = Soonest(time.Value, part, day.Value) ?? day.Value + Later(time.Value, part);
                if (repeat != null) result = Reminders.Next(result.AddDays(-1), repeat == Reminders.Weekly ? Reminders.Daily : repeat, result.AddMinutes(-1));
            }
            else if (repeat != null)
            {
                // The first one is the next time that hour comes round.
                var t = time == null ? PartHour(part) ?? TimeSpan.FromHours(9) : Later(time.Value, part);
                result = now.Date + t;
                if (result <= now || repeat == Reminders.Weekdays) result = Reminders.Next(result.AddDays(-1), repeat == Reminders.Weekly ? Reminders.Daily : repeat, now);
            }
            else if (time != null) result = Soonest(time.Value, part, now.Date) ?? now.Date.AddDays(1) + Later(time.Value, part);
            else
            {
                result = now.Date + PartHour(part).Value;
                if (result <= now) result = result.AddDays(1);
            }
            return Done(result, repeat);

            // ---- helpers

            (double h, double m, bool? pm, bool exact)? TakeTime(bool anyClock)
            {
                if (Take(Named) is { } nm) return nm.Groups["mid"].Success ? (24, 0, null, true) : (12, 0, null, true);
                var m = Take(ClockAp, ArClock, ArClockAp, ClockAt, HourAt);
                if (m == null)
                {
                    m = Clock.Match(s);
                    if (!m.Success) return null;
                    string hh = m.Groups["h"].Value;
                    // "John 3:16" is not a time. "15:30" is, and so is "tomorrow 3:30".
                    if (!anyClock && hh[0] != '0' && int.Parse(hh) < 13) return null;
                    cuts.Add((m.Index, m.Length));
                }
                string raw = m.Groups["h"].Value;
                double h = Number(raw), min = m.Groups["m"].Success ? Number(m.Groups["m"].Value) : 0;
                string q = m.Groups["q"].Value;
                if (q.Length > 0) min = q.StartsWith("الا") ? (q.Contains("ربع") ? -15 : -20) : q.Contains("ربع") ? 15 : q.Contains("نص") ? 30 : 20;
                if (h > 23) throw new FormatException();
                bool? pm = m.Groups["am"].Success ? false : m.Groups["pm"].Success ? true : m.Groups["noon"].Success ? h is 12 or < 6 : null;
                if (pm != null && h > 12) pm = null;
                return (h, min, pm, h > 12 || h == 0 || (raw.Length == 2 && raw[0] == '0' && pm == null));
            }

            static TimeSpan Hm(double h, double m) => TimeSpan.FromMinutes(h * 60 + m);

            // Which 5 is meant on a day that is not today: 5 in the afternoon, but 9 in the morning.
            static TimeSpan Later((double h, double m, bool? pm, bool exact) t, string part)
            {
                if (t.exact) return Hm(t.h, t.m);
                double h = t.h % 12;
                if (t.pm is bool pm) return Hm(pm ? h + 12 : h, t.m);
                return part switch
                {
                    "morning" or "الصبح" => Hm(h, t.m),
                    null => Hm(h < 7 ? h + 12 : h, t.m),
                    "night" or "بالليل" => Hm(h < 5 ? h + 24 : h + 12, t.m), // 1 at night is after midnight
                    _ => Hm(h + 12, t.m),
                };
            }

            // Today: the next time the clock says that, but nobody means 4 in the morning without saying so.
            DateTime? Soonest((double h, double m, bool? pm, bool exact) t, string p, DateTime date)
            {
                if (t.exact || t.pm != null || p != null) { var one = date + Later(t, p); return one > now ? one : null; }
                foreach (double h in new[] { t.h % 12, t.h % 12 + 12 })
                    if (h >= 7 && date + Hm(h, t.m) > now) return date + Hm(h, t.m);
                return null;
            }

            static TimeSpan? PartHour(string p) => p switch
            {
                "morning" or "الصبح" => TimeSpan.FromHours(9),
                "الظهر" => TimeSpan.FromHours(12),
                "afternoon" => TimeSpan.FromHours(14),
                "العصر" => TimeSpan.FromHours(16),
                "evening" or "المغرب" or "المساء" or "المسا" => TimeSpan.FromHours(18),
                "night" or "بالليل" => TimeSpan.FromHours(20),
                _ => null,
            };

            Timed Done(DateTime at, string every)
            {
                var rest = new System.Text.StringBuilder(text);
                foreach (var (i, n) in cuts.OrderByDescending(c => c.at)) rest.Remove(i, n).Insert(i, " ");
                string left = Regex.Replace(Lead.Replace(rest.ToString(), ""), @"\s+", " ").Replace(" ,", ",").Trim(' ', ',', '،', '-', '–', ':', ';');
                return left.Length == 0 ? null : new Timed(at, every, left, at <= now);
            }
        }
    }
}
