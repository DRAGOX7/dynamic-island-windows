using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Adds or removes the island's HTTP hooks in the user's Claude Code settings
    /// (~/.claude/settings.json). Only runs when the user presses Connect / Disconnect.
    /// Everything else in the file is kept; a backup is written before the first change.
    /// </summary>
    public static class ClaudeHooks
    {
        static readonly string[] Events = { "SessionStart", "UserPromptSubmit", "PreToolUse", "PostToolUse", "Notification", "Stop", "SessionEnd" };
        static readonly string Url = AgentService.Endpoint("claude");
        const string Marker = "127.0.0.1:47823";
        const string ApprovalEvent = "PermissionRequest";

        public static string SettingsPath =>
            Environment.GetEnvironmentVariable("DI_CLAUDE_SETTINGS") is { Length: > 0 } custom ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "settings.json");

        public static bool IsInstalled()
        {
            try
            {
                return File.Exists(SettingsPath) && File.ReadAllText(SettingsPath).Contains(Marker);
            }
            catch { return false; }
        }

        /// <summary>Whether Claude Code also sends its permission questions here.</summary>
        public static bool ApprovalsInstalled()
        {
            try { return HasApprovals(Load()); } catch { return false; }
        }

        static bool HasApprovals(JsonObject root) => HasHook(root, Url);

        static bool HasHook(JsonObject root, string url) =>
            root["hooks"] is JsonObject hooks && hooks[ApprovalEvent] is JsonArray groups
            && groups.OfType<JsonObject>().Any(g => g["hooks"] is JsonArray hs && hs.OfType<JsonObject>().Any(h => h["url"]?.ToString() == url));

        /// <summary>Separate from Connect, because this lets a click on the island answer for you.</summary>
        public static string SetApprovals(bool on) => Install(approvals: on);

        static readonly string QuestionUrl = Url + AgentService.QuestionPath;
        /// <summary>Whether Claude Code's multiple-choice questions come here too.</summary>
        public static bool QuestionsInstalled()
        {
            try { return HasHook(Load(), QuestionUrl); } catch { return false; }
        }
        public static string SetQuestions(bool on) => Install(questions: on);

        static JsonObject Load()
        {
            if (!File.Exists(SettingsPath)) return new JsonObject();
            var text = File.ReadAllText(SettingsPath);
            if (string.IsNullOrWhiteSpace(text)) return new JsonObject();
            return JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
                   ?? throw new InvalidDataException("settings.json is not a JSON object");
        }

        static void Save(JsonObject root)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            var backup = SettingsPath + ".dynamicisland.bak";
            if (File.Exists(SettingsPath) && !File.Exists(backup)) File.Copy(SettingsPath, backup);
            var tmp = SettingsPath + ".tmp";
            File.WriteAllText(tmp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, SettingsPath, overwrite: true);
        }

        /// <summary>Returns null on success, or an error message.</summary>
        public static string Install(bool? approvals = null, bool? questions = null)
        {
            try
            {
                var root = Load();
                bool ask = approvals ?? HasApprovals(root), choose = questions ?? HasHook(root, QuestionUrl);
                RemoveOurs(root);
                var hooks = root["hooks"] as JsonObject ?? new JsonObject();
                root["hooks"] = hooks;
                foreach (var evt in ask ? Events.Append(ApprovalEvent) : Events)
                {
                    var list = hooks[evt] as JsonArray ?? new JsonArray();
                    hooks[evt] = list;
                    list.Add(new JsonObject
                    {
                        ["hooks"] = new JsonArray(new JsonObject
                        {
                            ["type"] = "http",
                            ["url"] = Url,
                            ["timeout"] = evt == ApprovalEvent ? 60 : 2, // the island lets go after 50 s
                        }),
                    });
                }
                if (choose)
                {
                    var list = hooks[ApprovalEvent] as JsonArray ?? new JsonArray();
                    hooks[ApprovalEvent] = list;
                    list.Add(new JsonObject
                    {
                        ["matcher"] = "AskUserQuestion",
                        ["hooks"] = new JsonArray(new JsonObject { ["type"] = "http", ["url"] = QuestionUrl, ["timeout"] = 180 }), // the island lets go before that
                    });
                }
                Save(root);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static string Uninstall()
        {
            try
            {
                if (!File.Exists(SettingsPath)) return null;
                var root = Load();
                RemoveOurs(root);
                Save(root);
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        static void RemoveOurs(JsonObject root)
        {
            if (root["hooks"] is not JsonObject hooks) return;
            foreach (var evt in hooks.Select(kv => kv.Key).ToList())
            {
                if (hooks[evt] is not JsonArray groups) continue;
                foreach (var g in groups.OfType<JsonObject>().ToList())
                {
                    if (g["hooks"] is not JsonArray hs) continue;
                    foreach (var h in hs.OfType<JsonObject>().ToList())
                        if ((h["url"]?.ToString() ?? "").Contains(Marker)) hs.Remove(h);
                    if (hs.Count == 0) groups.Remove(g);
                }
                if (groups.Count == 0) hooks.Remove(evt);
            }
            if (hooks.Count == 0) root.Remove("hooks");
        }
    }
}
