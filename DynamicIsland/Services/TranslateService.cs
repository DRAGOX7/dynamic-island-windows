using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace DynamicIsland.Services
{
    public sealed record Language(string Code, string Name, string Native, bool Rtl = false);

    public sealed record Translation(string Text, string DetectedCode, string Error);

    /// <summary>Translation through MyMemory (free, no key, ~5,000 characters a day per IP).
    /// Only the text you type is sent.</summary>
    public sealed class TranslateService
    {
        public static readonly Language[] Languages =
        {
            new("en", "English", "English"),
            new("ar", "Arabic", "العربية", true),
            new("es", "Spanish", "Español"),
            new("fr", "French", "Français"),
            new("de", "German", "Deutsch"),
            new("tr", "Turkish", "Türkçe"),
            new("zh-CN", "Chinese", "中文"),
            new("ja", "Japanese", "日本語"),
            new("ko", "Korean", "한국어"),
            new("ru", "Russian", "Русский"),
            new("it", "Italian", "Italiano"),
            new("pt", "Portuguese", "Português"),
            new("hi", "Hindi", "हिन्दी"),
            new("ur", "Urdu", "اردو", true),
            new("fa", "Persian", "فارسی", true),
            new("he", "Hebrew", "עברית", true),
        };

        public static Language Find(string code) =>
            Languages.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase) ||
                                          code != null && code.StartsWith(l.Code.Split('-')[0] + "-", StringComparison.OrdinalIgnoreCase) ||
                                          code != null && string.Equals(l.Code.Split('-')[0], code.Split('-')[0], StringComparison.OrdinalIgnoreCase));

        public const int MaxChars = 480; // MyMemory limit is 500 bytes per request

        public async Task<Translation> TranslateAsync(string text, string target, CancellationToken ct)
        {
            text = text.Trim();
            if (text.Length == 0) return new Translation("", null, null);
            if (text.Length > MaxChars) text = text[..MaxChars];
            try
            {
                string url = $"https://api.mymemory.translated.net/get?q={Uri.EscapeDataString(text)}&langpair=autodetect|{target}";
                using var r = await Web.Http.GetAsync(url, ct);
                var json = await r.Content.ReadAsStringAsync(ct);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                int status = root.TryGetProperty("responseStatus", out var st) && st.ValueKind == JsonValueKind.Number ? st.GetInt32()
                           : st.ValueKind == JsonValueKind.String && int.TryParse(st.GetString(), out var sn) ? sn : 0;
                var data = root.GetProperty("responseData");
                string detected = data.TryGetProperty("detectedLanguage", out var dl) && dl.ValueKind == JsonValueKind.String ? dl.GetString() : null;
                // Same status as the daily limit, but it only means the text is in the target language already.
                if (status == 403 && root.TryGetProperty("responseDetails", out var why) && why.ValueKind == JsonValueKind.String && why.GetString().Contains("DISTINCT", StringComparison.OrdinalIgnoreCase))
                    return new Translation(null, target, $"This is already in {Find(target)?.Name ?? "that language"}. Pick another language above.");
                if (status == 403 || status == 429)
                    return new Translation(null, detected, "The free daily translation limit is used up. It resets tomorrow.");
                if (status != 200)
                    return new Translation(null, detected, data.TryGetProperty("translatedText", out var em) ? em.GetString() : "Translation failed");

                return new Translation(Best(root, data), detected, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; } // newer text replaced this one
            catch (OperationCanceledException) { return new Translation(null, null, "The translation service did not answer. Try again."); }
            catch (HttpRequestException) { return new Translation(null, null, "No connection"); }
            catch { return new Translation(null, null, "Translation failed"); }
        }

        /// <summary>
        /// MyMemory mixes machine translation with crowd translation memory, and the top memory hit
        /// sometimes carries extra words. Prefer the machine translation; otherwise take the shortest
        /// of the near-top matches, which drops appended noise.
        /// </summary>
        static string Best(JsonElement root, JsonElement data)
        {
            string top = data.TryGetProperty("translatedText", out var t) ? t.GetString() ?? "" : "";
            if (!root.TryGetProperty("matches", out var matches) || matches.ValueKind != JsonValueKind.Array) return top;
            var list = new List<(string text, double match, bool mt)>();
            foreach (var m in matches.EnumerateArray())
            {
                string tr = m.TryGetProperty("translation", out var x) ? x.GetString() : null;
                if (string.IsNullOrWhiteSpace(tr)) continue;
                double score = m.TryGetProperty("match", out var ms) && ms.ValueKind == JsonValueKind.Number ? ms.GetDouble() : 0;
                bool mt = m.TryGetProperty("created-by", out var cb) && cb.GetString() == "MT!";
                list.Add((tr.Trim(), score, mt));
            }
            if (list.Count == 0) return top;
            var machine = list.FirstOrDefault(l => l.mt);
            if (machine.text != null) return machine.text;
            double best = list.Max(l => l.match);
            return list.Where(l => l.match >= best - 0.03).OrderBy(l => l.text.Length).First().text;
        }
    }
}
