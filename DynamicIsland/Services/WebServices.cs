using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Devices.Geolocation;

namespace DynamicIsland.Services
{
    static class Web
    {
        public static readonly HttpClient Http = CreateClient(TimeSpan.FromSeconds(10));
        public static HttpClient CreateClient(TimeSpan patience)
        {
            var c = new HttpClient { Timeout = patience };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("DynamicIslandForWindows/1.0");
            return c;
        }
    }

    public sealed record LyricLine(TimeSpan Time, string Text);

    /// <summary>Time-synced lyrics from LRCLIB (free, no key). Only the track title, artist, album
    /// and length are sent.</summary>
    public sealed class LyricsService
    {
        readonly Dictionary<string, List<LyricLine>> _cache = new();

        public async Task<List<LyricLine>> GetAsync(string title, string artist, string album, TimeSpan duration)
        {
            if (string.IsNullOrWhiteSpace(title)) return null;
            string key = $"{artist}|{title}".ToLowerInvariant();
            if (_cache.TryGetValue(key, out var cached)) return cached;

            var attempts = new List<(string t, string a)> { (Clean(title), CleanArtist(artist)) };
            int dash = title.IndexOf(" - ", StringComparison.Ordinal);
            if (dash > 0) attempts.Add((Clean(title[(dash + 3)..]), title[..dash].Trim()));

            List<LyricLine> result = null;
            bool failed = false;
            foreach (var (t, a) in attempts)
            {
                try { result = await TryGet(t, a, album, duration) ?? await TrySearch(t, a); }
                catch { failed = true; break; }
                if (result != null) break;
            }
            // "No lyrics" is worth remembering; "no connection" is not.
            if (!failed) _cache[key] = result;
            return result;
        }

        static string Clean(string s)
        {
            s = Regex.Replace(s, @"\s*[\(\[][^\)\]]*(official|video|audio|lyric|visuali[sz]er|remaster|hd|4k|mv|live)[^\)\]]*[\)\]]", "", RegexOptions.IgnoreCase);
            return s.Trim();
        }

        static string CleanArtist(string s) =>
            Regex.Replace(s ?? "", @"(VEVO|\s*-\s*Topic|Official)$", "", RegexOptions.IgnoreCase).Trim();

        static async Task<List<LyricLine>> TryGet(string t, string a, string album, TimeSpan d)
        {
            try
            {
                var url = $"https://lrclib.net/api/get?track_name={Uri.EscapeDataString(t)}&artist_name={Uri.EscapeDataString(a)}";
                if (!string.IsNullOrWhiteSpace(album)) url += $"&album_name={Uri.EscapeDataString(album)}";
                if (d.TotalSeconds > 1) url += $"&duration={(int)Math.Round(d.TotalSeconds)}";
                using var r = await Web.Http.GetAsync(url);
                if (!r.IsSuccessStatusCode) return null;
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
                return doc.RootElement.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String
                    ? Parse(s.GetString()) : null;
            }
            catch (JsonException) { return null; }
        }

        static async Task<List<LyricLine>> TrySearch(string t, string a)
        {
            try
            {
                var url = $"https://lrclib.net/api/search?track_name={Uri.EscapeDataString(t)}&artist_name={Uri.EscapeDataString(a)}";
                using var r = await Web.Http.GetAsync(url);
                if (!r.IsSuccessStatusCode) return null;
                using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
                foreach (var item in doc.RootElement.EnumerateArray())
                    if (item.TryGetProperty("syncedLyrics", out var s) && s.ValueKind == JsonValueKind.String)
                        return Parse(s.GetString());
            }
            catch (JsonException) { }
            return null;
        }

        static readonly Regex Tag = new(@"\[(\d+):(\d+(?:\.\d+)?)\]");

        static List<LyricLine> Parse(string lrc)
        {
            var lines = new List<LyricLine>();
            foreach (var raw in lrc.Split('\n'))
            {
                var ms = Tag.Matches(raw);
                if (ms.Count == 0) continue;
                string text = Tag.Replace(raw, "").Trim();
                foreach (Match m in ms)
                {
                    var t = TimeSpan.FromMinutes(int.Parse(m.Groups[1].Value)) +
                            TimeSpan.FromSeconds(double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture));
                    lines.Add(new LyricLine(t, text));
                }
            }
            lines.Sort((x, y) => x.Time.CompareTo(y.Time));
            return lines.Count > 0 ? lines : null;
        }

        public static string LineAt(List<LyricLine> lines, TimeSpan pos)
        {
            if (lines == null) return null;
            string cur = null;
            foreach (var l in lines)
            {
                if (l.Time > pos + TimeSpan.FromMilliseconds(250)) break;
                cur = l.Text;
            }
            return cur;
        }
    }

    public sealed record DayForecast(DateTime Date, int Code, double High, double Low);

    public sealed class WeatherInfo
    {
        /// <summary>The coming days, not including today.</summary>
        public readonly List<DayForecast> Days = new();
        public double Temp, High, Low;
        public int Code;
        public bool IsDay = true;
        public string Error;
    }

    /// <summary>Weather from Open-Meteo (free, no key). Position comes from Windows location
    /// and is rounded to about 1 km before it leaves the PC.</summary>
    public sealed class WeatherService
    {
        public sealed record City(string Name, double Lat, double Lon, string Country = null);

        /// <summary>Roughly where Windows says you are, to about 1 km.</summary>
        public static async Task<(double lat, double lon, string error)> HereAsync()
        {
            try
            {
                if (await Geolocator.RequestAccessAsync() != GeolocationAccessStatus.Allowed) return (0, 0, "Turn on location for desktop apps in Windows Settings");
                var pos = await new Geolocator { DesiredAccuracy = PositionAccuracy.Default }.GetGeopositionAsync(TimeSpan.FromMinutes(30), TimeSpan.FromSeconds(10));
                var p = pos.Coordinate.Point.Position;
                return (Math.Round(p.Latitude, 2), Math.Round(p.Longitude, 2), null);
            }
            catch { return (0, 0, "Location unavailable"); }
        }

        /// <summary>Looks a typed city up with Open-Meteo. Only the name you typed is sent.</summary>
        public static async Task<(City found, string error)> FindCityAsync(string name)
        {
            try
            {
                using var doc = JsonDocument.Parse(await Web.Http.GetStringAsync("https://geocoding-api.open-meteo.com/v1/search?count=1&name=" + Uri.EscapeDataString(name)));
                if (!doc.RootElement.TryGetProperty("results", out var all) || all.GetArrayLength() == 0) return (null, "No city with that name");
                var r = all[0];
                string country = r.TryGetProperty("country", out var c) ? c.GetString() : null;
                return (new City(r.GetProperty("name").GetString() + (country == null ? "" : ", " + country), r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble(),
                    r.TryGetProperty("country_code", out var cc) ? cc.GetString() : null), null);
            }
            catch { return (null, "Couldn't look that up. Are you online?"); }
        }

        /// <summary>Weather for a city you picked, or for where Windows says you are.</summary>
        public async Task<WeatherInfo> GetAsync(bool fahrenheit, (double lat, double lon)? at = null)
        {
            double lat, lon;
            if (at is { } p) (lat, lon) = (Math.Round(p.lat, 2), Math.Round(p.lon, 2));
            else
            {
                (lat, lon, string error) = await HereAsync();
                if (error != null) return new WeatherInfo { Error = error };
            }

            try
            {
                var inv = CultureInfo.InvariantCulture;
                string url = string.Format(inv,
                    "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=6{2}",
                    lat, lon, fahrenheit ? "&temperature_unit=fahrenheit" : "");
                using var doc = JsonDocument.Parse(await Web.Http.GetStringAsync(url));
                var cur = doc.RootElement.GetProperty("current");
                var daily = doc.RootElement.GetProperty("daily");
                var info = new WeatherInfo
                {
                    Temp = cur.GetProperty("temperature_2m").GetDouble(),
                    Code = cur.GetProperty("weather_code").GetInt32(),
                    IsDay = cur.GetProperty("is_day").GetInt32() == 1,
                    High = daily.GetProperty("temperature_2m_max")[0].GetDouble(),
                    Low = daily.GetProperty("temperature_2m_min")[0].GetDouble(),
                };
                var dates = daily.GetProperty("time");
                for (int i = 1; i < dates.GetArrayLength(); i++)
                {
                    var (code, hi, lo) = (daily.GetProperty("weather_code")[i], daily.GetProperty("temperature_2m_max")[i], daily.GetProperty("temperature_2m_min")[i]);
                    if (code.ValueKind != JsonValueKind.Number || hi.ValueKind != JsonValueKind.Number || lo.ValueKind != JsonValueKind.Number) continue;
                    info.Days.Add(new DayForecast(DateTime.Parse(dates[i].GetString(), inv), code.GetInt32(), hi.GetDouble(), lo.GetDouble()));
                }
                return info;
            }
            catch { return new WeatherInfo { Error = "Weather unavailable" }; }
        }

        public static (string symbol, string text) Describe(int code, bool day) => code switch
        {
            0 => (day ? "☀" : "☾", "Clear"),
            1 or 2 => (day ? "⛅" : "☾", code == 1 ? "Mostly clear" : "Partly cloudy"),
            3 => ("☁", "Cloudy"),
            45 or 48 => ("≋", "Fog"),
            51 or 53 or 55 or 56 or 57 => ("☂", "Drizzle"),
            61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => ("☂", "Rain"),
            71 or 73 or 75 or 77 or 85 or 86 => ("❄", "Snow"),
            95 or 96 or 99 => ("ϟ", "Thunderstorm"),
            _ => ("☁", "—"),
        };
    }
}
