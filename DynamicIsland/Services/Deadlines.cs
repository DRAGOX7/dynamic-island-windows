using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DynamicIsland.Services
{
    /// <summary>Something to hand in, and what you and the island did about it. Kept in the settings, so it is there without internet too.</summary>
    public sealed class Deadline
    {
        public string Id { get; set; }
        public string Title { get; set; }
        /// <summary>The short code when the course has one ("AI445"), else its name.</summary>
        public string Course { get; set; } = "";
        public string CourseName { get; set; } = "";
        /// <summary>Local time, exactly as Moodle has it.</summary>
        public DateTime Due { get; set; }
        public bool Done { get; set; }
        /// <summary>0: not mentioned yet. 1: the early reminder came. 2: the last one came.</summary>
        public int Told { get; set; }

        /// <summary>The time to show. "Friday 0:00" is the end of Thursday, and reading it as Friday costs you the assignment.</summary>
        [JsonIgnore] public DateTime Shown => Due.TimeOfDay == TimeSpan.Zero ? Due.AddMinutes(-1) : Due;
    }

    /// <summary>Makes deadlines out of a Moodle calendar link. Moodle's calendar/export_execute.php is the reference for what is in it.</summary>
    public static class Deadlines
    {
        /// <summary>A missed one stays this long, so you see that it was missed.</summary>
        public static readonly TimeSpan KeepLate = TimeSpan.FromDays(1);

        static readonly Regex Code = new(@"^\s*([A-Za-z]{1,6}[ -]?\d{2,4}[A-Za-z]?)(?![A-Za-z0-9])");
        static readonly Regex Ending = new(@"\s+(is due(?<ext> \(extension\))?|closes|should be completed)$", RegexOptions.IgnoreCase);
        static readonly Regex NotOurs = new(@"\s(opens|is due to be graded)$", RegexOptions.IgnoreCase);

        // ---------- the link ----------

        public static bool IsMoodle(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.AbsolutePath.EndsWith("/calendar/export_execute.php", StringComparison.OrdinalIgnoreCase);

        /// <summary>The page where the link is made, which is easily copied instead of the link.</summary>
        public static bool IsExportPage(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.AbsolutePath.EndsWith("/calendar/export.php", StringComparison.OrdinalIgnoreCase);

        /// <summary>Moodle puts a time span in the link, and "this week" is its first choice. Ask for the next 60 days of everything instead.</summary>
        public static string Widen(string url)
        {
            if (!IsMoodle(url)) return url;
            var u = new Uri(url);
            var parts = u.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).ToList();
            bool custom = parts.Contains("preset_time=custom"); // the university's own span, usually longer
            parts.RemoveAll(p => p.StartsWith("preset_what=") || (!custom && p.StartsWith("preset_time=")));
            parts.Add("preset_what=all");
            if (!custom) parts.Add("preset_time=recentupcoming");
            return u.GetLeftPart(UriPartial.Path) + "?" + string.Join("&", parts);
        }

        /// <summary>The day in Moodle's own calendar, without the secret part of the link. Null for other calendars.</summary>
        public static string PageFor(string url, Deadline d)
        {
            if (!IsMoodle(url)) return null;
            string page = new Uri(url).GetLeftPart(UriPartial.Path);
            return page[..page.LastIndexOf('/')] + "/view.php?view=day&time=" + new DateTimeOffset(DateTime.SpecifyKind(d.Due, DateTimeKind.Local)).ToUnixTimeSeconds();
        }

        // ---------- what is in it ----------

        static string Tidy(string s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();

        public static (string code, string name) CourseOf(string s)
        {
            s = Tidy(s);
            return (Code.Match(s) is { Success: true } m ? m.Groups[1].Value.ToUpperInvariant() : s, s);
        }

        public static List<Deadline> From(IEnumerable<CalendarEvent> events, DateTime now)
        {
            var all = new List<(Deadline d, bool extension)>();
            foreach (var e in events)
            {
                string title = Tidy(e.Title);
                if (NotOurs.IsMatch(title) || e.Start < now - KeepLate) continue;
                var ending = Ending.Match(title);
                if (ending.Success) title = title[..ending.Index];
                var (code, name) = CourseOf(e.Group);
                // An all-day entry is for the whole day, so it ends when the day does.
                all.Add((new Deadline { Id = string.IsNullOrEmpty(e.Id) ? e.Key : e.Id, Title = title, Course = code, CourseName = name, Due = e.AllDay ? e.Start.Date.AddDays(1) : e.Start }, ending.Groups["ext"].Success));
            }
            // More time just for you: your own date counts, and the one for everybody else goes.
            foreach (var (mine, _) in all.Where(x => x.extension).ToList())
            {
                var theirs = all.Where(x => !x.extension && x.d.Title == mine.Title && (mine.CourseName == "" || x.d.CourseName == mine.CourseName)).ToList();
                if (mine.CourseName == "" && theirs.Count == 1) { mine.Course = theirs[0].d.Course; mine.CourseName = theirs[0].d.CourseName; }
                if (theirs.Count == 1 || mine.CourseName != "") all.RemoveAll(theirs.Contains);
            }
            return all.Select(x => x.d).GroupBy(d => (d.Title, d.CourseName, d.Due)).Select(g => g.First()).GroupBy(d => d.Id).Select(g => g.First()).OrderBy(d => d.Due).ToList();
        }

        /// <summary>The new list, with what you ticked off and what was already said. A changed date is said again.</summary>
        public static List<Deadline> Merge(List<Deadline> old, List<Deadline> fresh)
        {
            var was = old.GroupBy(d => d.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var d in fresh)
                if (was.TryGetValue(d.Id, out var o)) { d.Done = o.Done; d.Told = o.Due == d.Due ? o.Told : 0; }
            return fresh;
        }

        /// <summary>1 or 2 when it is time for that reminder, else 0. When both are due, only the last one counts.</summary>
        public static int StageFor(Deadline d, DateTime now, int firstHours, int lastHours)
        {
            var left = d.Due - now;
            if (d.Done || left <= TimeSpan.Zero) return 0;
            if (lastHours > 0 && left <= TimeSpan.FromHours(lastHours)) return d.Told < 2 ? 2 : 0;
            if (firstHours > 0 && left <= TimeSpan.FromHours(firstHours)) return d.Told < 1 ? 1 : 0;
            return 0;
        }
    }
}
