using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace DynamicIsland.Services
{
    public enum AgentState { Idle, Working, Waiting, Done }

    public sealed class AgentSession
    {
        public string Id;
        public string Agent = "Claude";
        public string Project = "";
        public AgentState State;
        public string Activity = "";
        public string Prompt = "";
        public DateTime TurnStart = DateTime.Now;
        public DateTime TurnEnd;
        public DateTime LastEvent = DateTime.Now;
        public TimeSpan Elapsed => (State == AgentState.Done ? TurnEnd : DateTime.Now) - TurnStart;
    }

    /// <summary>Claude Code is asking whether it may use a tool, and is holding the line for an answer.</summary>
    public sealed class PermissionPrompt
    {
        public AgentSession Session;
        public string Tool = "", Action = "", Detail = "", RawInput = "";
        /// <summary>The request is longer than the island can show in full, so it must not be approved from here.</summary>
        public bool TooLong;
        readonly TaskCompletionSource<string> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Task<string> Answer => _answer.Task;
        public void Allow() => _answer.TrySetResult("allow");
        public void Deny() => _answer.TrySetResult("deny");
        /// <summary>No decision: Claude Code asks in its own window, as if the island was not there.</summary>
        public void Release() => _answer.TrySetResult(null);
    }

    /// <summary>Claude Code asks you to choose between a few answers, and is holding the line for them.</summary>
    public sealed class AgentQuestion
    {
        public sealed record Item(string Text, bool Many, List<(string Label, string Detail)> Options);
        public AgentSession Session;
        public List<Item> Items = new();
        readonly TaskCompletionSource<Dictionary<string, string>> _reply = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal Task<Dictionary<string, string>> Reply => _reply.Task;
        internal DateTime LetGoAt;
        public void Answer(Dictionary<string, string> answers) => _reply.TrySetResult(new(answers));
        /// <summary>No answer from here: Claude Code asks in its own window, as if the island was not there.</summary>
        public void Release() => _reply.TrySetResult(null);
        /// <summary>You are busy with it, so don't let go yet.</summary>
        public void StillReading() { var t = DateTime.Now + AgentService.PermissionPatience; if (t > LetGoAt) LetGoAt = t; }

        /// <summary>Null when it has a shape the island doesn't know.</summary>
        public static AgentQuestion Read(JsonElement input)
        {
            var q = new AgentQuestion();
            if (input.ValueKind != JsonValueKind.Object || !input.TryGetProperty("questions", out var list) || list.ValueKind != JsonValueKind.Array) return null;
            static string Text(JsonElement from, string name) => from.ValueKind == JsonValueKind.Object && from.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
            foreach (var e in list.EnumerateArray())
            {
                string text = Text(e, "question");
                if (text.Length == 0 || !e.TryGetProperty("options", out var options) || options.ValueKind != JsonValueKind.Array) return null;
                var all = options.EnumerateArray().Select(o => (Text(o, "label"), Text(o, "description"))).Where(o => o.Item1.Length > 0).ToList();
                // Answers go by the question's text, so two alike can't be told apart.
                if (all.Count == 0 || q.Items.Any(i => i.Text == text)) return null;
                q.Items.Add(new Item(text, e.TryGetProperty("multiSelect", out var m) && m.ValueKind == JsonValueKind.True, all));
            }
            return q.Items.Count is > 0 and <= 8 ? q : null;
        }
    }

    /// <summary>
    /// Receives coding-agent lifecycle events on http://127.0.0.1:47823/agent/{name}.
    /// Claude Code posts its hook JSON there (type "http" hooks). Any other tool can post
    /// {"session_id","cwd","state":"working|waiting|done|idle","activity"}.
    /// Bound to loopback only; responds immediately with an empty 200 so the agent never waits. The one
    /// exception is a permission request (only sent if the user switched that on), which waits for a click.
    /// </summary>
    public sealed class AgentService : IDisposable
    {
        public const int Port = 47823;
        public static string Endpoint(string agent) => $"http://127.0.0.1:{Port}/agent/{agent}";

        readonly Dispatcher _ui;
        readonly Dictionary<string, AgentSession> _sessions = new();
        TcpListener _listener;
        CancellationTokenSource _cts;

        public bool Listening { get; private set; }
        public event Action Changed;
        /// <summary>Raised when a session finishes a turn.</summary>
        public event Action<AgentSession> TurnFinished;
        /// <summary>Raised when a session starts waiting on the user.</summary>
        public event Action<AgentSession> NeedsYou;
        /// <summary>Raised with a new permission request; PermissionGone when it no longer needs an answer.</summary>
        public event Action<PermissionPrompt> PermissionAsked, PermissionGone;
        /// <summary>Raised with a new question; QuestionGone when it no longer needs an answer.</summary>
        public event Action<AgentQuestion> QuestionAsked, QuestionGone;
        /// <summary>A script reporting a long job on /job: {"id","title","progress","detail","state"}.</summary>
        public event Action<JsonElement> JobReported;
        /// <summary>Claude Code posts its questions here, apart from its permission requests, so that each can be switched alone.</summary>
        public const string QuestionPath = "/questions";

        /// <summary>After this long without a click the island lets go and Claude Code asks by itself.</summary>
        public static TimeSpan PermissionPatience = TimeSpan.FromSeconds(50);
        /// <summary>A question stays longer while you are busy with it, but never longer than this.</summary>
        public static TimeSpan LongestQuestion = TimeSpan.FromSeconds(170);

        public AgentService(Dispatcher ui) { _ui = ui; }

        public IReadOnlyList<AgentSession> Sessions =>
            _sessions.Values.OrderBy(s => s.State switch { AgentState.Waiting => 0, AgentState.Working => 1, AgentState.Done => 2, _ => 3 })
                            .ThenByDescending(s => s.LastEvent).ToList();

        public AgentSession Primary => Sessions.FirstOrDefault(s => s.State is AgentState.Working or AgentState.Waiting);
        public int ActiveCount => _sessions.Values.Count(s => s.State is AgentState.Working or AgentState.Waiting);

        public void Start()
        {
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, Port);
                _listener.Start();
                Listening = true;
                _cts = new CancellationTokenSource();
                _ = AcceptLoop(_cts.Token);
            }
            catch (Exception ex)
            {
                Listening = false;
                App.Trace("Agent listener failed: " + ex.Message);
            }
        }

        async Task AcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(ct); }
                catch { break; }
                _ = Task.Run(() => Handle(client), ct);
            }
        }

        async Task Handle(TcpClient client)
        {
            using (client)
            {
                try
                {
                    client.ReceiveTimeout = 2000;
                    var stream = client.GetStream();
                    var (path, body) = await ReadRequest(stream);
                    var reply = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                    if (path != null && path.StartsWith("/agent", StringComparison.OrdinalIgnoreCase) && await AskPermission(path, body, stream)) return;
                    await stream.WriteAsync(reply);
                    if (TryJob(path, body)) return;
                    if (path == null || !path.StartsWith("/agent", StringComparison.OrdinalIgnoreCase) || body.Length == 0) return;
                    string agent = AgentName(path);
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement.Clone();
                    _ = _ui.BeginInvoke(() => Apply(agent, root));
                }
                catch (Exception ex) { App.Trace("Agent request failed: " + ex.Message); }
            }
        }

        /// <summary>A script's report of a long job, on /job.</summary>
        internal bool TryJob(string path, byte[] body)
        {
            if (path == null || !path.StartsWith("/job", StringComparison.OrdinalIgnoreCase)) return false;
            if (body.Length == 0) return true;
            using var job = JsonDocument.Parse(body);
            var j = job.RootElement.Clone();
            _ = _ui.BeginInvoke(() => JobReported?.Invoke(j));
            return true;
        }

        static string AgentName(string path)
        {
            if (path.EndsWith(QuestionPath, StringComparison.OrdinalIgnoreCase)) path = path[..^QuestionPath.Length];
            return path.Length > 7 ? Uri.UnescapeDataString(path[7..].Trim('/')) : "agent";
        }

        /// <summary>Handles the request if it is a permission question. Returns false for every other event.</summary>
        async Task<bool> AskPermission(string path, byte[] body, NetworkStream stream)
        {
            if (body.AsSpan().IndexOf("\"PermissionRequest\""u8) < 0) return false;
            using var doc = JsonDocument.Parse(body);
            if (Str(doc.RootElement, "hook_event_name") != "PermissionRequest") return false;
            var root = doc.RootElement.Clone();
            if (path.EndsWith(QuestionPath, StringComparison.OrdinalIgnoreCase)) { await AskQuestion(path, root, stream); return true; }

            PermissionPrompt p = null;
            await _ui.InvokeAsync(() =>
            {
                Apply(AgentName(path), root);
                string tool = Str(root, "tool_name") ?? "";
                // These ask you to choose or to read a plan. A plain yes would answer the wrong question.
                if (tool is "" or "AskUserQuestion" or "ExitPlanMode" || PermissionAsked == null) return;
                if (!_sessions.TryGetValue(Str(root, "session_id") ?? "", out var s)) return;
                p = Describe(tool, root.TryGetProperty("tool_input", out var ti) ? ti : default);
                p.Session = s;
                PermissionAsked(p);
            });

            string answer = null;
            if (p != null)
            {
                // Answered in Claude's own window first: it hangs up, which ends the read.
                var hungUp = HungUp(stream);
                var first = await Task.WhenAny(p.Answer, hungUp, Task.Delay(PermissionPatience));
                if (first == p.Answer) answer = p.Answer.Result;
                p.Release(); // too late to answer from here on
                var gone = p;
                _ = _ui.BeginInvoke(() =>
                {
                    if (answer != null && gone.Session.State == AgentState.Waiting) { gone.Session.State = AgentState.Working; gone.Session.Activity = answer == "allow" ? "Allowed. Carrying on…" : "Denied. Carrying on…"; }
                    PermissionGone?.Invoke(gone);
                    Changed?.Invoke();
                });
            }
            string json = answer switch
            {
                "allow" => "{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"allow\"}}}",
                "deny" => "{\"hookSpecificOutput\":{\"hookEventName\":\"PermissionRequest\",\"decision\":{\"behavior\":\"deny\",\"message\":\"The user denied this from the Dynamic Island.\"}}}",
                _ => "",
            };
            await Send(stream, json);
            return true;
        }

        static async Task Send(NetworkStream stream, string json)
        {
            var body = Encoding.UTF8.GetBytes(json);
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\n{(json == "" ? "" : "Content-Type: application/json\r\n")}Content-Length: {body.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(head.Concat(body).ToArray());
        }

        async Task AskQuestion(string path, JsonElement root, NetworkStream stream)
        {
            var input = root.TryGetProperty("tool_input", out var ti) ? ti : default;
            AgentQuestion q = null;
            await _ui.InvokeAsync(() =>
            {
                if (Str(root, "tool_name") != "AskUserQuestion" || QuestionAsked == null) return;
                Apply(AgentName(path), root);
                if (!_sessions.TryGetValue(Str(root, "session_id") ?? "", out var s) || AgentQuestion.Read(input) is not { } read) return;
                q = read;
                q.Session = s;
                s.Activity = OneLine(q.Items[0].Text, 90);
                q.LetGoAt = DateTime.Now + PermissionPatience;
                QuestionAsked(q);
            });
            if (q == null) { await Send(stream, ""); return; }

            Dictionary<string, string> answers = null;
            var hungUp = HungUp(stream); // answered in Claude's own window first
            var limit = DateTime.Now + LongestQuestion;
            while (true)
            {
                var left = (q.LetGoAt < limit ? q.LetGoAt : limit) - DateTime.Now;
                if (left <= TimeSpan.Zero) break;
                var first = await Task.WhenAny(q.Reply, hungUp, Task.Delay(left));
                if (first == q.Reply) { answers = q.Reply.Result; break; }
                if (first == hungUp) break;
            }
            q.Release(); // too late to answer from here on
            _ = _ui.BeginInvoke(() =>
            {
                if (answers != null && q.Session.State == AgentState.Waiting) { q.Session.State = AgentState.Working; q.Session.Activity = "Got your answer. Carrying on…"; }
                QuestionGone?.Invoke(q);
                Changed?.Invoke();
            });
            await Send(stream, answers == null ? "" : AnswerJson(input, answers));
        }

        /// <summary>Claude Code wants everything it sent back, with the answers added.</summary>
        static string AnswerJson(JsonElement input, Dictionary<string, string> answers)
        {
            var all = JsonNode.Parse(input.GetRawText()).AsObject();
            var given = new JsonObject();
            foreach (var (question, answer) in answers) given[question] = answer;
            all["answers"] = given;
            return new JsonObject
            {
                ["hookSpecificOutput"] = new JsonObject
                {
                    ["hookEventName"] = "PermissionRequest",
                    ["decision"] = new JsonObject { ["behavior"] = "allow", ["updatedInput"] = all },
                },
            }.ToJsonString();
        }

        static async Task HungUp(NetworkStream s)
        {
            var b = new byte[256];
            try { while (await s.ReadAsync(b) > 0) { } } catch { }
        }

        const int MaxDetail = 6000;

        static PermissionPrompt Describe(string tool, JsonElement input)
        {
            var p = new PermissionPrompt { Tool = tool, RawInput = input.ValueKind == JsonValueKind.Undefined ? "" : input.GetRawText() };
            string file = Str(input, "file_path") ?? Str(input, "notebook_path") ?? "";
            (p.Action, p.Detail) = tool switch
            {
                "apply_patch" => ("edit files", Str(input, "command") ?? p.RawInput),
                "Bash" or "PowerShell" => ("run a command", Str(input, "command") ?? p.RawInput),
                "Write" => ("write a file", file + "\n\n" + Str(input, "content")),
                "Edit" => ("edit a file", $"{file}\n\nReplace:\n{Str(input, "old_string")}\n\nWith:\n{Str(input, "new_string")}"),
                "Read" => ("read a file", file),
                "WebFetch" => ("open a web page", Str(input, "url") ?? p.RawInput),
                "WebSearch" => ("search the web", Str(input, "query") ?? p.RawInput),
                _ => ("use " + (tool.StartsWith("mcp__") ? string.Join(" · ", tool[5..].Split("__")) : tool), Pretty(input)),
            };
            p.Detail = Reveal(p.Detail.Trim());
            if (p.Detail.Length > MaxDetail) { p.TooLong = true; p.Detail = p.Detail[..MaxDetail] + "\n…"; }
            return p;

            static string Pretty(JsonElement e) => e.ValueKind == JsonValueKind.Undefined ? "" : JsonSerializer.Serialize(e, new JsonSerializerOptions { WriteIndented = true });
        }

        /// <summary>
        /// Spells out characters you could not see, such as the ones that reverse text, so that what you read
        /// is what would run.
        /// </summary>
        internal static string Reveal(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (var r in s.Replace("\r\n", "\n").EnumerateRunes())
            {
                var c = Rune.GetUnicodeCategory(r);
                bool hidden = r.Value is not ('\n' or '\t') && c is System.Globalization.UnicodeCategory.Control or System.Globalization.UnicodeCategory.Format
                    or System.Globalization.UnicodeCategory.LineSeparator or System.Globalization.UnicodeCategory.ParagraphSeparator or System.Globalization.UnicodeCategory.PrivateUse;
                if (hidden && r.Value is not ('\n' or '\t')) sb.Append($"[U+{r.Value:X4}]"); else sb.Append(r.ToString());
            }
            return sb.ToString();
        }

        const int MaxBody = 32 * 1024 * 1024;

        static async Task<(string path, byte[] body)> ReadRequest(NetworkStream s)
        {
            var buf = new byte[64 * 1024];
            int len = 0, headerEnd = -1;
            using var timeout = new CancellationTokenSource(2000);
            while (headerEnd < 0)
            {
                int n = await s.ReadAsync(buf.AsMemory(len, buf.Length - len), timeout.Token);
                if (n == 0) return (null, Array.Empty<byte>());
                len += n;
                headerEnd = IndexOf(buf, len, "\r\n\r\n"u8);
                if (len == buf.Length && headerEnd < 0) return (null, Array.Empty<byte>());
            }
            var head = Encoding.ASCII.GetString(buf, 0, headerEnd);
            var lines = head.Split("\r\n");
            var parts = lines[0].Split(' ');
            string path = parts.Length > 1 ? parts[1] : "/";
            int contentLength = 0;
            // Agents are programs. A browser adds Origin, so this is a web page poking at the port: ignore it.
            if (lines.Skip(1).Any(l => l.StartsWith("Origin:", StringComparison.OrdinalIgnoreCase))) return (null, Array.Empty<byte>());
            foreach (var l in lines.Skip(1))
                if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(l[15..].Trim(), out contentLength);
            if (contentLength < 0 || contentLength > MaxBody) return (null, Array.Empty<byte>());
            int bodyStart = headerEnd + 4;
            // Tool events carry whole file contents, so they can be far bigger than the first buffer.
            if (bodyStart + contentLength > buf.Length) Array.Resize(ref buf, bodyStart + contentLength);
            while (len - bodyStart < contentLength)
            {
                int n = await s.ReadAsync(buf.AsMemory(len, buf.Length - len), timeout.Token);
                if (n == 0) break;
                len += n;
            }
            var body = new byte[Math.Min(contentLength, len - bodyStart)];
            Array.Copy(buf, bodyStart, body, 0, body.Length);
            return (path, body);
        }

        static int IndexOf(byte[] buf, int len, ReadOnlySpan<byte> pat)
        {
            int i = buf.AsSpan(0, len).IndexOf(pat);
            return i;
        }

        static string Str(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        void Apply(string agent, JsonElement e)
        {
            string id = Str(e, "session_id") ?? Str(e, "session") ?? agent;
            string cwd = Str(e, "cwd") ?? Str(e, "project") ?? "";
            if (!_sessions.TryGetValue(id, out var s))
            {
                s = new AgentSession { Id = id, Agent = Pretty(agent) };
                _sessions[id] = s;
            }
            if (cwd.Length > 0) s.Project = Path.GetFileName(cwd.TrimEnd('\\', '/')) is { Length: > 0 } f ? f : cwd;
            s.LastEvent = DateTime.Now;
            var before = s.State;

            string evt = Str(e, "hook_event_name");
            if (evt != null) ApplyClaudeHook(s, evt, e);
            else ApplyGeneric(s, e);

            // The idle reminder comes a minute after the work stopped: update the list, but do not announce it.
            if (s.State == AgentState.Done && before != AgentState.Done && evt != "Notification") TurnFinished?.Invoke(s);
            if (s.State == AgentState.Waiting && before != AgentState.Waiting) NeedsYou?.Invoke(s);
            Changed?.Invoke();
        }

        void ApplyClaudeHook(AgentSession s, string evt, JsonElement e)
        {
            switch (evt)
            {
                case "SessionStart":
                    if (s.State != AgentState.Working) { s.State = AgentState.Idle; s.Activity = "Ready"; }
                    break;
                case "UserPromptSubmit":
                    s.State = AgentState.Working;
                    s.TurnStart = DateTime.Now;
                    s.Prompt = OneLine(Str(e, "prompt"), 120);
                    s.Activity = "Thinking…";
                    break;
                case "PreToolUse":
                    if (s.State != AgentState.Working) { s.State = AgentState.Working; if (s.TurnEnd >= s.TurnStart) s.TurnStart = DateTime.Now; }
                    s.Activity = DescribeTool(Str(e, "tool_name") ?? "tool", e.TryGetProperty("tool_input", out var ti) ? ti : default);
                    break;
                case "PermissionRequest":
                    s.State = AgentState.Waiting;
                    s.Activity = Str(e, "tool_name") == "AskUserQuestion" ? "Has a question for you" : "Wants to use " + (Str(e, "tool_name") ?? "a tool");
                    break;
                case "PostToolUse":
                    if (s.State == AgentState.Waiting) { s.State = AgentState.Working; s.Activity = "Thinking…"; } // permission was granted
                    break;
                case "Notification":
                    string type = Str(e, "notification_type") ?? "";
                    string msg = OneLine(Str(e, "message"), 90);
                    if (type is "permission_prompt" or "elicitation_dialog" or "elicitation_url_dialog" or "agent_needs_input")
                    {
                        s.State = AgentState.Waiting;
                        s.Activity = type == "permission_prompt" ? (msg.Length > 0 ? msg : "Needs your permission") : (msg.Length > 0 ? msg : "Has a question for you");
                    }
                    else if (type == "idle_prompt" && s.State is AgentState.Working or AgentState.Waiting)
                    {
                        // Sitting at the prompt while we think it is busy: it was interrupted (Esc sends no Stop event).
                        s.State = AgentState.Done;
                        s.TurnEnd = DateTime.Now;
                        s.Activity = "Waiting for your next prompt";
                    }
                    break;
                case "Stop":
                    s.State = AgentState.Done;
                    s.TurnEnd = DateTime.Now;
                    var last = OneLine(Str(e, "last_assistant_message"), 120);
                    s.Activity = last.Length > 0 ? last : "Finished";
                    break;
                case "SessionEnd":
                    _sessions.Remove(s.Id);
                    break;
            }
        }

        void ApplyGeneric(AgentSession s, JsonElement e)
        {
            var st = (Str(e, "state") ?? Str(e, "status") ?? "").ToLowerInvariant();
            var prev = s.State;
            s.State = st switch { "working" or "running" or "busy" => AgentState.Working, "waiting" or "input" => AgentState.Waiting, "done" or "finished" or "complete" => AgentState.Done, "idle" or "end" => AgentState.Idle, _ => s.State };
            if (s.State == AgentState.Working && prev != AgentState.Working && prev != AgentState.Waiting) s.TurnStart = DateTime.Now;
            if (s.State == AgentState.Done && prev != AgentState.Done) s.TurnEnd = DateTime.Now;
            s.Activity = OneLine(Str(e, "activity") ?? Str(e, "message") ?? s.Activity, 120);
            if (st == "end") _sessions.Remove(s.Id);
        }

        /// <summary>Drop finished sessions after a while and stale "working" ones that stopped reporting.</summary>
        public void Prune()
        {
            bool changed = false;
            foreach (var s in _sessions.Values.ToList())
            {
                var quiet = DateTime.Now - s.LastEvent;
                if ((s.State is AgentState.Done or AgentState.Idle) && quiet > TimeSpan.FromMinutes(30)) { _sessions.Remove(s.Id); changed = true; }
                else if (s.State == AgentState.Waiting && quiet > TimeSpan.FromHours(2)) { s.State = AgentState.Idle; s.Activity = "No updates"; changed = true; }
                else if (s.State == AgentState.Working && quiet > TimeSpan.FromMinutes(20)) { s.State = AgentState.Idle; s.Activity = "No updates"; changed = true; }
            }
            if (changed) Changed?.Invoke();
        }

        public void Clear(AgentSession s) { _sessions.Remove(s.Id); Changed?.Invoke(); }

        static string Pretty(string agent) => agent.ToLowerInvariant() switch
        {
            "claude" or "claude-code" => "Claude",
            "codex" => "Codex",
            "cursor" => "Cursor",
            "gemini" => "Gemini",
            "" => "Agent",
            _ => char.ToUpperInvariant(agent[0]) + agent[1..],
        };

        static string OneLine(string s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            s = string.Join(' ', s.Split(new[] { '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)).Trim();
            s = s.Replace("**", "").Replace("`", "");
            return s.Length > max ? s[..max].TrimEnd() + "…" : s;
        }

        static string DescribeTool(string tool, JsonElement input)
        {
            string File(string key) => Path.GetFileName(Str(input, key) ?? "") is { Length: > 0 } f ? f : "a file";
            switch (tool)
            {
                case "AskUserQuestion": return "Asking you something";
                case "apply_patch": return "Editing files";
                case "Edit": case "MultiEdit": case "Write": case "NotebookEdit": return "Editing " + File(tool == "NotebookEdit" ? "notebook_path" : "file_path");
                case "Read": return "Reading " + File("file_path");
                case "Bash": case "PowerShell":
                    var desc = Str(input, "description");
                    return desc is { Length: > 0 } ? desc : "Running " + OneLine(Str(input, "command"), 48);
                case "Grep": return "Searching for " + OneLine(Str(input, "pattern"), 40);
                case "Glob": return "Finding " + OneLine(Str(input, "pattern"), 40);
                case "WebFetch": return "Reading a web page";
                case "WebSearch": return "Searching the web";
                case "Task": case "Agent": return "Running a subagent";
                case "TodoWrite": return "Updating the plan";
                default:
                    if (tool.StartsWith("mcp__")) return "Using " + tool.Split("__").ElementAtOrDefault(1)?.Replace('-', ' ');
                    return "Using " + tool;
            }
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); _listener?.Stop(); } catch { }
        }
    }
}
