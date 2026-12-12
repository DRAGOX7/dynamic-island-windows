using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace DynamicIsland.Services
{
    public sealed record CalendarEvent(string Title, DateTime Start, DateTime End, bool AllDay, string JoinUrl, string Place)
    {
        public string Key => Start.Ticks + "|" + Title;
        /// <summary>The calendar's own name for it, which stays when the time changes.</summary>
        public string Id { get; init; } = "";
        /// <summary>Its category. In Moodle that is the course.</summary>
        public string Group { get; init; } = "";
    }

    /// <summary>
    /// Upcoming events from a private calendar link (.ics), which Google Calendar, Outlook and Apple Calendar can all give you.
    /// Read only: the link is downloaded, nothing is sent back. The link is a secret, so it is stored encrypted for this Windows user.
    /// </summary>
    public sealed class CalendarService
    {
        const int MaxBytes = 20 * 1024 * 1024;
        readonly TimeSpan _every, _ahead;
        readonly HttpClient _http;

        public CalendarService(int daysAhead = 8, TimeSpan? every = null, TimeSpan? patience = null)
        {
            _ahead = TimeSpan.FromDays(daysAhead);
            _every = every ?? TimeSpan.FromMinutes(10);
            _http = patience is TimeSpan p ? Web.CreateClient(p) : Web.Http;
        }

        DateTime _nextLoad = DateTime.MinValue;
        bool _busy;
        string _url;

        public List<CalendarEvent> Events { get; private set; } = new();
        public string Error { get; private set; }
        public bool Connected => _url != null;
        public bool Loaded { get; private set; }
        public event Action Changed;

        // ---------- the link ----------

        public static string Protect(string url) =>
            Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(url), null, DataProtectionScope.CurrentUser));

        public static string Unprotect(string stored)
        {
            if (string.IsNullOrEmpty(stored)) return null;
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), null, DataProtectionScope.CurrentUser)); }
            catch { return null; } // another Windows user, or a damaged file
        }

        /// <summary>The address to download, or null when this is not a calendar link. Plain http is refused, since the link is a secret.</summary>
        public static string Normalize(string typed)
        {
            string s = (typed ?? "").Trim();
            if (s.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) s = "https://" + s[9..];
            if (!Uri.TryCreate(s, UriKind.Absolute, out var u)) return null;
            return u.Scheme == "https" || (u.Scheme == "http" && u.IsLoopback) ? u.AbsoluteUri : null;
        }

        public void Use(string url)
        {
            _url = url;
            _nextLoad = DateTime.MinValue;
            Loaded = false;
            Error = null;
            Events = new();
            Changed?.Invoke();
        }

        /// <summary>Cheap to call often: it only downloads when the last copy is old.</summary>
        public async Task RefreshAsync()
        {
            if (_url == null || _busy || DateTime.Now < _nextLoad) return;
            _busy = true;
            string url = _url;
            try
            {
                using var r = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
                if (!r.IsSuccessStatusCode) throw new HttpRequestException("status " + (int)r.StatusCode);
                if (r.Content.Headers.ContentLength > MaxBytes) throw new InvalidOperationException("too big");
                string text = Whole(await r.Content.ReadAsByteArrayAsync());
                // What Moodle says about a link that stopped working, and about a calendar with nothing in it.
                if (text.StartsWith("Invalid authentication")) throw new UnauthorizedAccessException();
                if (text.StartsWith("bad serialization")) text = "BEGIN:VCALENDAR\nEND:VCALENDAR";
                if (!text.Contains("BEGIN:VCALENDAR")) throw new FormatException();
                // A download that broke off must not look like a calendar with fewer things in it.
                if (!text.TrimEnd().EndsWith("END:VCALENDAR")) throw new InvalidOperationException("cut off");
                var now = DateTime.Now;
                var found = await Task.Run(() => Parse(text, now.AddHours(-30), now + _ahead));
                if (url != _url) return; // the link was changed meanwhile
                Events = found;
                Error = null;
                Loaded = true;
                _nextLoad = DateTime.Now + _every;
            }
            catch (Exception ex)
            {
                if (url != _url) return;
                Error = ex is FormatException ? "That link isn't a calendar" : ex is UnauthorizedAccessException ? "This link no longer works. Copy a new one" : "Calendar unavailable";
                _nextLoad = DateTime.Now.AddMinutes(ex is UnauthorizedAccessException ? 30 : 1); // keep showing the last good copy, and try again soon
            }
            finally { _busy = false; }
            Changed?.Invoke();
        }

        /// <summary>Events still going or coming up, soonest first. All-day ones only for today.</summary>
        public IEnumerable<CalendarEvent> Upcoming(DateTime now) =>
            Events.Where(e => e.End > now && (!e.AllDay || e.Start.Date <= now.Date)).OrderBy(e => e.AllDay ? 1 : 0).ThenBy(e => e.Start);

        // ---------- reading .ics ----------

        sealed class Raw
        {
            public string Uid = "", Group = "", Title = "", Place = "", Text = "", Url = "", Conference = "", Rule;
            public DateTime Start; public DateTime? End; public TimeSpan? Length; public bool AllDay, Cancelled; public TimeZoneInfo Zone;
            public readonly HashSet<DateTime> Except = new();
            public DateTime? Replaces;
        }

        /// <summary>All events, with repeats worked out, that touch the given local time span.</summary>
        internal static List<CalendarEvent> Parse(string ics, DateTime from, DateTime to)
        {
            var raws = new List<Raw>();
            Raw cur = null; int nested = 0;
            foreach (var line in Unfold(ics))
            {
                if (line == "BEGIN:VEVENT") { cur = new Raw(); nested = 0; continue; }
                if (cur == null) continue;
                if (line == "END:VEVENT") { if (cur.Start != default) raws.Add(cur); cur = null; continue; }
                if (line.StartsWith("BEGIN:")) { nested++; continue; } // alarms inside the event have their own fields
                if (line.StartsWith("END:")) { nested--; continue; }
                if (nested == 0) Read(cur, line);
            }

            var result = new List<CalendarEvent>();
            // Changed instances of a repeating event replace the original one on that day.
            var replaced = raws.Where(r => r.Replaces != null).Select(r => (r.Uid, ToLocal(r.Replaces.Value, r))).ToHashSet();
            foreach (var r in raws)
            {
                if (r.Cancelled) continue;
                var length = r.Length ?? (r.End is DateTime e ? e - r.Start : r.AllDay ? TimeSpan.FromDays(1) : TimeSpan.Zero);
                if (length < TimeSpan.Zero) length = TimeSpan.Zero;
                foreach (var start in Occurrences(r, from - length, to))
                {
                    var local = ToLocal(start, r);
                    if (r.Replaces == null && replaced.Contains((r.Uid, local))) continue;
                    var end = r.AllDay ? local + length : ToLocal(start + length, r);
                    if (end < from || local > to) continue;
                    result.Add(new CalendarEvent(r.Title.Length > 0 ? r.Title : "Busy", local, end, r.AllDay, JoinLink(r), r.Place) { Id = r.Uid, Group = r.Group });
                }
            }
            return result.OrderBy(e => e.Start).ToList();
        }

        /// <summary>Long lines are cut by bytes, also through the middle of an Arabic letter. Join them before reading the letters.</summary>
        internal static string Whole(byte[] b)
        {
            var o = new byte[b.Length];
            int n = 0;
            for (int i = 0; i < b.Length; i++)
            {
                int eol = b[i] == '\n' ? 1 : b[i] == '\r' && i + 1 < b.Length && b[i + 1] == '\n' ? 2 : 0;
                if (eol > 0 && i + eol < b.Length && b[i + eol] is (byte)' ' or (byte)'\t') { i += eol; continue; }
                o[n++] = b[i];
            }
            int bom = n >= 3 && o[0] == 0xEF && o[1] == 0xBB && o[2] == 0xBF ? 3 : 0;
            return Encoding.UTF8.GetString(o, bom, n - bom);
        }

        static IEnumerable<string> Unfold(string ics)
        {
            var sb = new StringBuilder();
            foreach (var raw in ics.Split('\n'))
            {
                var l = raw.TrimEnd('\r');
                if (l.Length > 0 && (l[0] == ' ' || l[0] == '\t')) { sb.Append(l, 1, l.Length - 1); continue; }
                if (sb.Length > 0) yield return sb.ToString();
                sb.Clear().Append(l);
            }
            if (sb.Length > 0) yield return sb.ToString();
        }

        static void Read(Raw r, string line)
        {
            // NAME;PARAM=x;PARAM="a:b":value
            int colon = -1; bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                if (line[i] == '"') quoted = !quoted;
                else if (line[i] == ':' && !quoted) { colon = i; break; }
            }
            if (colon < 0) return;
            string value = line[(colon + 1)..];
            var head = line[..colon].Split(';');
            string Param(string n) => head.Skip(1).FirstOrDefault(p => p.StartsWith(n + "=", StringComparison.OrdinalIgnoreCase))?[(n.Length + 1)..].Trim('"');
            switch (head[0].ToUpperInvariant())
            {
                case "UID": r.Uid = value; break;
                case "CATEGORIES": r.Group = Plain(value); break;
                case "SUMMARY": r.Title = Plain(value); break;
                case "LOCATION": r.Place = Plain(value); break;
                case "DESCRIPTION": r.Text = Plain(value); break;
                case "URL": r.Url = value; break;
                case "X-GOOGLE-CONFERENCE": case "X-MICROSOFT-SKYPETEAMSMEETINGURL": case "X-MICROSOFT-ONLINEMEETINGCONFLINK": r.Conference = value; break;
                case "STATUS": r.Cancelled = value.Equals("CANCELLED", StringComparison.OrdinalIgnoreCase); break;
                case "RRULE": r.Rule = value; break;
                case "DTSTART":
                    if (Time(value, out var s, out bool day)) { r.Start = s; r.AllDay = day; r.Zone = Zone(value, Param("TZID")); }
                    break;
                case "DTEND":
                    // The end can be in another time zone than the start (a flight). Keep it on the start's clock.
                    if (Time(value, out var en, out _)) r.End = OnClockOf(r, en, Zone(value, Param("TZID")));
                    break;
                case "DURATION":
                    try { r.Length = System.Xml.XmlConvert.ToTimeSpan(value.Contains('W') ? Regex.Replace(value, @"P(\d+)W.*", m => $"P{int.Parse(m.Groups[1].Value) * 7}D") : value); } catch { }
                    break;
                case "EXDATE":
                    foreach (var x in value.Split(',')) if (Time(x, out var ex, out _)) r.Except.Add(OnClockOf(r, ex, Zone(x, Param("TZID"))));
                    break;
                case "RECURRENCE-ID":
                    if (Time(value, out var id, out _)) r.Replaces = OnClockOf(r, id, Zone(value, Param("TZID")));
                    break;
            }
        }

        static DateTime OnClockOf(Raw r, DateTime t, TimeZoneInfo zone)
        {
            if (r.Start == default) { r.Zone ??= zone; return t; } // the start has not been read yet: same zone in practice
            if (zone == null || r.Zone == null || zone.Equals(r.Zone)) return t;
            try { return TimeZoneInfo.ConvertTime(t, zone, r.Zone); } catch { return t; }
        }

        static bool Time(string v, out DateTime t, out bool dateOnly)
        {
            v = v.Trim();
            dateOnly = v.Length == 8;
            return DateTime.TryParseExact(v.TrimEnd('Z'), dateOnly ? "yyyyMMdd" : "yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t);
        }

        /// <summary>Null means "whatever clock this PC is on".</summary>
        static TimeZoneInfo Zone(string value, string id)
        {
            if (value.EndsWith('Z')) return TimeZoneInfo.Utc;
            if (string.IsNullOrEmpty(id)) return null;
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { return null; }
        }

        static DateTime ToLocal(DateTime t, Raw r)
        {
            if (r.AllDay || r.Zone == null) return t;
            try
            {
                if (r.Zone.IsInvalidTime(t)) t = t.AddHours(1); // the hour that clocks skip in spring
                return DateTime.SpecifyKind(TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(t, DateTimeKind.Unspecified), r.Zone, TimeZoneInfo.Local), DateTimeKind.Unspecified);
            }
            catch { return t; }
        }

        static string Plain(string s) => s.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\").Trim();

        static readonly Regex Meeting = new(
            @"https://(?:[\w-]+\.)*(?:zoom\.us|zoomgov\.com|meet\.google\.com|teams\.microsoft\.com|teams\.live\.com|webex\.com|whereby\.com|meet\.jit\.si)/[^\s<>""'\\)]+", RegexOptions.IgnoreCase);

        /// <summary>Only links to known meeting services become a Join button, since anyone can put a link in an invitation.</summary>
        static string JoinLink(Raw r)
        {
            foreach (var s in new[] { r.Conference, r.Url, r.Place, r.Text })
                if (Meeting.Match(s) is { Success: true } m) return m.Value.TrimEnd('.', ',', '>');
            return null;
        }

        // ---------- repeats ----------

        static readonly string[] DayCodes = { "SU", "MO", "TU", "WE", "TH", "FR", "SA" };

        static IEnumerable<DateTime> Occurrences(Raw r, DateTime from, DateTime to)
        {
            if (r.Rule == null || r.Replaces != null) { if (!r.Except.Contains(r.Start)) yield return r.Start; yield break; }
            var rule = r.Rule.Split(';').Select(p => p.Split('=', 2)).Where(p => p.Length == 2).GroupBy(p => p[0].ToUpperInvariant()).ToDictionary(g => g.Key, g => g.First()[1].ToUpperInvariant());
            string freq = rule.GetValueOrDefault("FREQ");
            int every = int.TryParse(rule.GetValueOrDefault("INTERVAL"), out int n) && n > 0 ? n : 1;
            int count = int.TryParse(rule.GetValueOrDefault("COUNT"), out int c) ? c : int.MaxValue;
            DateTime until = DateTime.MaxValue;
            if (rule.TryGetValue("UNTIL", out var u) && Time(u, out var ut, out bool ud))
                until = ud ? ut.AddDays(1).AddSeconds(-1) : u.EndsWith('Z') && r.Zone != null ? TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(ut, DateTimeKind.Unspecified), TimeZoneInfo.Utc, r.Zone) : ut;

            // The window is in local time and the rule runs on the event's own clock; a day either side covers any difference.
            var last = to.AddDays(1) < until ? to.AddDays(1) : until;
            int given = 0;
            foreach (var d in Candidates(r.Start, freq, every, rule, last))
            {
                if (d < r.Start) continue;
                if (d > last || ++given > count) yield break;
                if (d >= from.AddDays(-1) && !r.Except.Contains(d)) yield return d;
            }
        }

        static IEnumerable<DateTime> Candidates(DateTime start, string freq, int every, Dictionary<string, string> rule, DateTime last)
        {
            var days = (rule.GetValueOrDefault("BYDAY") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => (day: Array.IndexOf(DayCodes, x[^Math.Min(2, x.Length)..]), nth: int.TryParse(x.Length > 2 ? x[..^2] : "", out int k) ? k : 0)).Where(x => x.day >= 0).ToList();
            var monthDays = (rule.GetValueOrDefault("BYMONTHDAY") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out int k) ? k : 0).Where(k => k != 0).ToList();
            var months = (rule.GetValueOrDefault("BYMONTH") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out int k) ? k : 0).Where(k => k is >= 1 and <= 12).ToList();
            int pos = int.TryParse(rule.GetValueOrDefault("BYSETPOS"), out int p) ? p : 0;
            var clock = start.TimeOfDay;

            switch (freq)
            {
                case "DAILY":
                    for (var d = start; d <= last; d = d.AddDays(every))
                        if ((days.Count == 0 || days.Any(x => x.day == (int)d.DayOfWeek)) && (months.Count == 0 || months.Contains(d.Month))) yield return d;
                    break;
                case "WEEKLY":
                    int weekStart = Array.IndexOf(DayCodes, rule.GetValueOrDefault("WKST") ?? "MO"); if (weekStart < 0) weekStart = 1;
                    var week = start.Date.AddDays(-(((int)start.DayOfWeek - weekStart + 7) % 7));
                    var on = days.Count > 0 ? days.Select(x => (x.day - weekStart + 7) % 7).Distinct().OrderBy(x => x).ToList() : new List<int> { ((int)start.DayOfWeek - weekStart + 7) % 7 };
                    for (; week <= last; week = week.AddDays(7 * every))
                        foreach (int o in on) yield return week.AddDays(o) + clock;
                    break;
                case "MONTHLY":
                    for (var m = new DateTime(start.Year, start.Month, 1); m <= last; m = m.AddMonths(every))
                        if (months.Count == 0 || months.Contains(m.Month))
                            foreach (var d in InMonth(m, days, monthDays, start.Day, pos)) yield return d + clock;
                    break;
                case "YEARLY":
                    for (int y = start.Year; y <= last.Year; y += every)
                        foreach (int mo in months.Count > 0 ? months.OrderBy(x => x).ToList() : new List<int> { start.Month })
                            foreach (var d in InMonth(new DateTime(y, mo, 1), days, monthDays, start.Day, pos)) yield return d + clock;
                    break;
                default:
                    yield return start;
                    break;
            }
        }

        static List<DateTime> InMonth(DateTime first, List<(int day, int nth)> days, List<int> monthDays, int startDay, int pos)
        {
            int len = DateTime.DaysInMonth(first.Year, first.Month);
            var list = new List<DateTime>();
            if (days.Count > 0)
                foreach (var (day, nth) in days)
                {
                    var all = Enumerable.Range(0, len).Select(i => first.AddDays(i)).Where(d => (int)d.DayOfWeek == day).ToList();
                    if (nth == 0) list.AddRange(all);
                    else if (Math.Abs(nth) <= all.Count) list.Add(nth > 0 ? all[nth - 1] : all[^-nth]);
                }
            else
                foreach (int md in monthDays.Count > 0 ? monthDays : new List<int> { startDay })
                {
                    int d = md > 0 ? md : len + 1 + md;
                    if (d >= 1 && d <= len) list.Add(first.AddDays(d - 1)); // the 31st simply does not happen in a short month
                }
            list = list.Distinct().OrderBy(d => d).ToList();
            if (pos != 0 && Math.Abs(pos) <= list.Count) return new List<DateTime> { pos > 0 ? list[pos - 1] : list[^-pos] };
            return list;
        }
    }
}
