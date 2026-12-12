using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Adds or removes the island's hooks in Codex's own file for them (~/.codex/hooks.json). Only runs when the user presses
    /// the button. Codex then asks the user to review and trust them (/hooks) before any of them runs.
    /// </summary>
    public static class CodexHooks
    {
        static readonly string[] Events = { "SessionStart", "UserPromptSubmit", "PreToolUse", "PostToolUse", "Stop" };
        const string ApprovalEvent = "PermissionRequest", Marker = "127.0.0.1:47823";

        static string Dir => Environment.GetEnvironmentVariable("DI_CODEX_HOME") is { Length: > 0 } test ? test
            : Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } custom ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
        static string FilePath => Path.Combine(Dir, "hooks.json");

        /// <summary>Codex has been used on this PC.</summary>
        public static bool Present => Directory.Exists(Dir);

        public static bool IsInstalled()
        {
            try { return File.Exists(FilePath) && File.ReadAllText(FilePath).Contains(Marker); } catch { return false; }
        }

        public static bool ApprovalsInstalled()
        {
            try { return Load()["hooks"] is JsonObject h && h[ApprovalEvent] is JsonArray a && a.ToJsonString().Contains(Marker); } catch { return false; }
        }

        /// <summary>curl comes with Windows and starts faster than the island could. It passes on what Codex says and prints the answer.</summary>
        static string Command(int seconds) => $"curl.exe -s -m {seconds} --data-binary \"@-\" {AgentService.Endpoint("codex")}";

        static JsonObject Load()
        {
            if (!File.Exists(FilePath) || File.ReadAllText(FilePath) is not { } text || string.IsNullOrWhiteSpace(text)) return new JsonObject();
            return JsonNode.Parse(text) as JsonObject ?? throw new InvalidDataException("hooks.json is not a JSON object");
        }

        static void Save(JsonObject root)
        {
            string backup = FilePath + ".dynamicisland.bak", temp = FilePath + ".tmp";
            if (File.Exists(FilePath) && !File.Exists(backup)) File.Copy(FilePath, backup);
            if (root.Count == 0) { File.Delete(FilePath); return; } // it was ours alone
            File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temp, FilePath, overwrite: true);
        }

        /// <summary>Null on success, or what went wrong.</summary>
        public static string Install(bool? approvals = null)
        {
            try
            {
                if (!Present) return "Codex isn't on this PC yet";
                var root = Load();
                bool ask = approvals ?? ApprovalsInstalled();
                RemoveOurs(root);
                var hooks = root["hooks"] as JsonObject ?? new JsonObject();
                root["hooks"] = hooks;
                foreach (var evt in ask ? Events.Append(ApprovalEvent) : Events)
                {
                    var list = hooks[evt] as JsonArray ?? new JsonArray();
                    hooks[evt] = list;
                    bool waits = evt == ApprovalEvent;
                    list.Add(new JsonObject
                    {
                        ["hooks"] = new JsonArray(new JsonObject { ["type"] = "command", ["command"] = Command(waits ? 55 : 2), ["timeout"] = waits ? 60 : 5 }),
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
                if (!File.Exists(FilePath)) return null;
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
                        if ((h["command"]?.ToString() ?? "").Contains(Marker)) hs.Remove(h);
                    if (hs.Count == 0) groups.Remove(g);
                }
                if (groups.Count == 0) hooks.Remove(evt);
            }
            if (hooks.Count == 0) root.Remove("hooks");
        }
    }
}
