using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DynamicIsland.Services
{
    /// <summary>
    /// The five daily prayers, worked out on this PC from the position of the sun. Nothing is sent anywhere, and it works
    /// without internet. The authorities differ in how far below the horizon the sun is at Fajr and Isha; that is the method.
    /// </summary>
    public static class PrayerTimes
    {
        /// <param name="Fajr">Degrees of the sun below the horizon.</param>
        /// <param name="Isha">Degrees, or 0 when Isha is a number of minutes after Maghrib.</param>
        public sealed record Method(string Id, string Name, double Fajr, double Isha, int IshaMinutes = 0, int MaghribMinutes = 0, double MaghribAngle = 0, int DhuhrMinutes = 0);

        public static readonly Method[] Methods =
        {
            new("jordan", "Jordan, Ministry of Awqaf", 18, 18, MaghribMinutes: 5),
            new("makkah", "Umm al-Qura, Makkah", 18.5, 0, 90),
            new("egypt", "Egyptian Survey Authority", 19.5, 17.5),
            new("mwl", "Muslim World League", 18, 17),
            new("karachi", "Karachi", 18, 18),
            new("isna", "North America, ISNA", 15, 15),
            new("kuwait", "Kuwait", 18, 17.5),
            new("qatar", "Qatar", 18, 0, 90),
            new("dubai", "Emirates", 18.2, 18.2, MaghribMinutes: 3, DhuhrMinutes: 3),
            new("turkey", "Turkey, Diyanet", 18, 17, MaghribMinutes: 7, DhuhrMinutes: 5),
            new("asia", "Malaysia, Indonesia, Singapore", 20, 18),
            new("morocco", "Morocco", 19, 17, MaghribMinutes: 5, DhuhrMinutes: 5),
            new("tunisia", "Tunisia", 18, 18),
            new("france", "France, 12 degrees", 12, 12),
            new("russia", "Russia", 16, 15),
            new("tehran", "Tehran", 17.7, 14, MaghribAngle: 4.5),
        };

        /// <summary>What the country's own authority uses, as far as it is known here.</summary>
        public static string ForCountry(string country) => country?.ToUpperInvariant() switch
        {
            "JO" or "PS" => "jordan",
            "SA" or "YE" => "makkah",
            "EG" or "SD" or "LY" or "SY" or "LB" or "IQ" => "egypt",
            "PK" or "IN" or "BD" or "AF" => "karachi",
            "US" or "CA" => "isna",
            "KW" => "kuwait",
            "QA" => "qatar",
            "AE" => "dubai",
            "TR" => "turkey",
            "MY" or "ID" or "SG" or "BN" => "asia",
            "MA" => "morocco",
            "TN" => "tunisia",
            "FR" => "france",
            "RU" => "russia",
            "IR" => "tehran",
            _ => "mwl",
        };

        public static readonly string[] Names = { "Fajr", "Dhuhr", "Asr", "Maghrib", "Isha" };

        public sealed record Prayer(int Index, DateTimeOffset At)
        {
            /// <summary>The noon prayer on a Friday goes by another name.</summary>
            public string Name => Index == 1 && At.ToLocalTime().DayOfWeek == DayOfWeek.Friday ? "Jumu'ah" : Names[Index];
        }

        public sealed record Day(Prayer[] Prayers, DateTimeOffset Sunrise);

        /// <param name="adjust">Minutes to add to each prayer, to match your mosque.</param>
        /// <returns>Null where the sun doesn't rise or set that day.</returns>
        public static Day For(DateTime date, double lat, double lon, string method, bool hanafi, IReadOnlyList<int> adjust = null)
        {
            date = DateTime.SpecifyKind(date.Date, DateTimeKind.Unspecified); // a date on the calendar, not a moment
            var m = Methods.FirstOrDefault(x => x.Id == method) ?? Methods.First(x => x.Id == "mwl");
            double jd = date.ToOADate() + 2415018.5 - lon / 360; // Julian date at local midnight, by the sun

            // First guesses in hours of solar time, then corrected with where the sun is at that very moment.
            double fajr = 5, rise = 6, noon = 12, asr = 13, set = 18, maghrib = 18, isha = 18;
            for (int i = 0; i < 3; i++)
            {
                fajr = SunAt(jd, lat, m.Fajr, fajr, true);
                rise = SunAt(jd, lat, 0.833, rise, true);
                noon = Noon(jd, noon);
                asr = Shadow(jd, lat, hanafi ? 2 : 1, asr);
                set = SunAt(jd, lat, 0.833, set, false);
                maghrib = m.MaghribAngle > 0 ? SunAt(jd, lat, m.MaghribAngle, maghrib, false) : set;
                isha = m.Isha > 0 ? SunAt(jd, lat, m.Isha, isha, false) : set;
                if (double.IsNaN(rise) || double.IsNaN(set) || double.IsNaN(asr)) return null;
                if (double.IsNaN(fajr)) fajr = 5; // sorted out below
                if (double.IsNaN(isha)) isha = 18;
                if (double.IsNaN(maghrib)) maghrib = set;
            }

            // Far north and south the sky may never get dark in summer. Then Fajr and Isha take a share of the night instead.
            double night = rise + 24 - set;
            double f = SunAt(jd, lat, m.Fajr, fajr, true), s = m.Isha > 0 ? SunAt(jd, lat, m.Isha, isha, false) : 0;
            double earliest = rise - m.Fajr / 60 * night;
            fajr = double.IsNaN(f) || f < earliest ? earliest : f;
            maghrib += m.MaghribMinutes / 60.0;
            if (m.Isha > 0)
            {
                double latest = set + m.Isha / 60 * night;
                isha = double.IsNaN(s) || s > latest ? latest : s;
            }
            else isha = maghrib + (m.Id == "makkah" && Ramadan(date) ? 120 : m.IshaMinutes) / 60.0;

            noon += m.DhuhrMinutes / 60.0;
            if (m.Id == "turkey") { rise -= 7 / 60.0; asr += 4 / 60.0; } // the margins Diyanet adds

            DateTimeOffset At(double hours, int extra = 0)
            {
                var t = new DateTimeOffset(date, TimeSpan.Zero).AddHours(hours - lon / 15);
                return new DateTimeOffset((t.Ticks + TimeSpan.TicksPerMinute / 2) / TimeSpan.TicksPerMinute * TimeSpan.TicksPerMinute, TimeSpan.Zero).AddMinutes(extra);
            }
            var times = new[] { fajr, noon, asr, maghrib, isha };
            return new Day(times.Select((h, i) => new Prayer(i, At(h, adjust != null && i < adjust.Count ? adjust[i] : 0))).ToArray(), At(rise));
        }

        static bool Ramadan(DateTime d)
        {
            try { return new UmAlQuraCalendar().GetMonth(d) == 9; } catch (ArgumentOutOfRangeException) { return false; }
        }

        // ------------------------------------------------------------------ the sun

        const double Deg = Math.PI / 180;
        static double Sin(double d) => Math.Sin(d * Deg);
        static double Cos(double d) => Math.Cos(d * Deg);
        static double Wrap(double v, double full) { v %= full; return v < 0 ? v + full : v; }

        /// <summary>How far the sun stands north or south, and how far a sundial is off.</summary>
        static (double declination, double equation) Sun(double jd)
        {
            double d = jd - 2451545.0;
            double g = Wrap(357.529 + 0.98560028 * d, 360), q = Wrap(280.459 + 0.98564736 * d, 360);
            double l = Wrap(q + 1.915 * Sin(g) + 0.020 * Sin(2 * g), 360), e = 23.439 - 0.00000036 * d;
            double ra = Math.Atan2(Cos(e) * Sin(l), Cos(l)) / Deg / 15;
            return (Math.Asin(Sin(e) * Sin(l)) / Deg, q / 15 - Wrap(ra, 24));
        }

        static double Noon(double jd, double guess) => Wrap(12 - Sun(jd + guess / 24).equation, 24);

        /// <summary>When the sun is this far below the horizon (above, when negative).</summary>
        static double SunAt(double jd, double lat, double angle, double guess, bool morning)
        {
            double dec = Sun(jd + guess / 24).declination;
            double t = Math.Acos((-Sin(angle) - Sin(dec) * Sin(lat)) / (Cos(dec) * Cos(lat))) / Deg / 15;
            return Noon(jd, guess) + (morning ? -t : t);
        }

        /// <summary>When a shadow is as long as the thing itself (or twice), on top of its length at noon.</summary>
        static double Shadow(double jd, double lat, int factor, double guess)
        {
            double dec = Sun(jd + guess / 24).declination;
            return SunAt(jd, lat, -Math.Atan(1 / (factor + Math.Tan(Math.Abs(lat - dec) * Deg))) / Deg, guess, false);
        }
    }
}
