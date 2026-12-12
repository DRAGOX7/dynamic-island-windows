using System;
using System.Globalization;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DynamicIsland.Services
{
    /// <summary>One countdown. It is saved with the settings by the moment it ends, so it keeps counting while the island is closed.</summary>
    public sealed class Countdown
    {
        /// <summary>Null when you did not name it.</summary>
        public string Name { get; set; }
        public TimeSpan Length { get; set; }
        /// <summary>When it ends, in UTC. Null while it is paused.</summary>
        public DateTime? EndsAt { get; set; }
        /// <summary>What was left when it was paused.</summary>
        public TimeSpan Left { get; set; }

        [JsonIgnore] public bool Running => EndsAt != null;
        [JsonIgnore] public TimeSpan Remaining { get { var r = EndsAt is DateTime at ? at - DateTime.UtcNow : Left; return r < TimeSpan.Zero ? TimeSpan.Zero : r; } }
        [JsonIgnore] public double Progress => Length > TimeSpan.Zero ? Math.Clamp(1 - Remaining / Length, 0, 1) : 0;
        /// <summary>Its name, or its length.</summary>
        [JsonIgnore] public string Label => Name ?? LengthReader.Text(Length);

        public void Start() { if (!Running) EndsAt = DateTime.UtcNow + Left; }
        public void Pause() { if (!Running) return; Left = Remaining; EndsAt = null; }
    }

    /// <summary>Reads a name and a length from "Tea 5 min", "1h 20m laundry", "Eggs 4:30" or "الشاي 5 دقائق".</summary>
    public static class LengthReader
    {
        public static readonly TimeSpan Longest = TimeSpan.FromHours(24);

        // Matched after WhenReader.Plain(), which writes ة as ه and Arabic digits as 0-9.
        const string Unit = @"(?<n>\d{1,6}(?:[.,]\d{1,3})?)\s*(?<u>hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s|ساعات|ساعه|دقائق|دقايق|دقيقه|ثواني|ثانيه)(?!\p{L})";
        const string TightUnit = @"(?<n>\d{1,6}(?:[.,]\d{1,3})?)\s*(?<u>hours?|hrs?|h|minutes?|mins?|m|seconds?|secs?|s)(?=\d)";
        const string Half = @"(?<half>\s+and\s+a\s+half|\s+ونصف?(?!\w))?";
        const string Lead = @"(?:(?:for|in)\s+|(?:لمده|بعد)\s+)?";
        static readonly Regex
            Units = new(@"(?<![\w.,:])" + Lead + "(?:" + TightUnit + ")*" + Unit + @"(?:\s*(?:,|and\s|و)?\s*" + Unit + ")*" + Half, RegexOptions.CultureInvariant),
            Clock = new(@"(?<![\w:./])" + Lead + @"(?:(?<h>\d{1,2}):(?<m>[0-5]?\d)|(?<m>\d{1,3})):(?<s>[0-5]\d)(?![\w:])", RegexOptions.CultureInvariant),
            Words = new(@"(?<!\w)" + Lead + @"(?:(?<m30>half\s+an\s+hour|نصف?\s+ساعه)|(?<m15>(?:a\s+)?quarter\s+of\s+an\s+hour|ربع\s+ساعه)|(?<m120>ساعتين)|(?<m2>دقيقتين)|(?<m60>an\s+hour|ساعه)|(?<m1>a\s+minute|دقيقه))(?!\w)" + Half, RegexOptions.CultureInvariant),
            Bare = new(@"^\s*\d{1,3}\s*$", RegexOptions.CultureInvariant),
            Chatter = new(@"^(?:(?:set|start)\s+)?(?:an?\s+)?timer\b(?:\s+for\b)?|\btimer$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Name is null when there is none, Length is null when no length was found.</summary>
        public static (string Name, TimeSpan? Length) Read(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return (null, null);
            string s = WhenReader.Plain(text);
            if (Bare.IsMatch(s)) return (null, Positive(double.Parse(s, CultureInfo.InvariantCulture) * 60));

            // The last one wins: "7 min workout 20 min" is a twenty minute timer.
            if (Units.Matches(s).LastOrDefault() is { } m)
            {
                double seconds = 0, unit = 0;
                for (int i = 0; i < m.Groups["n"].Captures.Count; i++)
                {
                    string u = m.Groups["u"].Captures[i].Value;
                    unit = u[0] switch { 'h' or 'س' => 3600, 'm' or 'د' => 60, _ => 1 };
                    seconds += double.Parse(m.Groups["n"].Captures[i].Value.Replace(',', '.'), CultureInfo.InvariantCulture) * unit;
                }
                return (Without(text, m), Positive(seconds + (m.Groups["half"].Success ? unit / 2 : 0)));
            }
            if (Clock.Matches(s).LastOrDefault(x => AtEdge(s, x)) is { } c)
            {
                int N(string g) => c.Groups[g].Success ? int.Parse(c.Groups[g].Value, CultureInfo.InvariantCulture) : 0;
                return (Without(text, c), Positive(N("h") * 3600 + N("m") * 60 + N("s")));
            }
            if (Words.Matches(s).LastOrDefault(x => AtEdge(s, x)) is { } w)
            {
                int minutes = new[] { 1, 2, 15, 30, 60, 120 }.First(n => w.Groups["m" + n].Success);
                return (Without(text, w), Positive(minutes * 60 + (w.Groups["half"].Success ? minutes >= 60 ? 1800 : 30 : 0)));
            }
            return (Tidy(text), null);
        }

        static TimeSpan? Positive(double seconds) => seconds >= 1 ? TimeSpan.FromSeconds(Math.Round(seconds)) : null;

        static bool AtEdge(string s, Match m) => s[..m.Index].Trim().Length == 0 || s[(m.Index + m.Length)..].Trim().Length == 0;

        static string Without(string text, Match m) => Tidy(text[..m.Index].TrimEnd() + " " + text[(m.Index + m.Length)..].TrimStart());

        static string Tidy(string name)
        {
            name = Chatter.Replace(name.Trim(), "").Trim(' ', ',', '،', ':', '-', '.');
            return name.Length == 0 ? null : name;
        }

        /// <summary>"5 min", "1 h 20 min", "30 sec".</summary>
        public static string Text(TimeSpan t)
        {
            var parts = new[] { ((int)t.TotalHours, "h"), (t.Minutes, "min"), (t.Seconds, "sec") }.Where(p => p.Item1 > 0).Select(p => p.Item1 + " " + p.Item2);
            return string.Join(" ", parts);
        }
    }
}
