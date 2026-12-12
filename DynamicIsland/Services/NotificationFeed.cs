using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace DynamicIsland.Services
{
    /// <summary>One entry of Windows' notification list.</summary>
    public sealed record AppMessage(uint Id, string AppId, string App, string Title, string Body, DateTime At);

    /// <summary>Where notifications come from: Windows, or a made-up list in tests.</summary>
    public interface INotificationSource
    {
        Task<bool> AskAsync();
        bool Allowed { get; }
        Task<List<AppMessage>> ReadAsync();
        void Remove(uint id);
    }

    /// <summary>
    /// Follows Windows' own notification list. Windows only sends its "something changed" event to installed (packaged) apps,
    /// so this watches the list's file for a change and then asks Windows for the list. The file itself is never opened.
    /// Nothing is saved: a message lives here for as long as it is in Windows' list.
    /// </summary>
    public sealed class NotificationFeed : IDisposable
    {
        /// <summary>Older ones were there before: they are listed, but not announced.</summary>
        static readonly TimeSpan Fresh = TimeSpan.FromSeconds(90);

        readonly Dispatcher _ui;
        readonly INotificationSource _source;
        readonly HashSet<uint> _known = new();
        readonly DispatcherTimer _soon, _slow;
        FileSystemWatcher _watcher;
        bool _running, _reading, _again, _first;

        public IReadOnlyList<AppMessage> Current { get; private set; } = Array.Empty<AppMessage>();
        /// <summary>New ones, oldest first.</summary>
        public event Action<List<AppMessage>> Arrived;
        public event Action Changed;

        public NotificationFeed(Dispatcher ui, INotificationSource source)
        {
            _ui = ui;
            _source = source;
            _soon = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromMilliseconds(120) };
            _soon.Tick += (_, _) => { _soon.Stop(); Check(); };
            // In case a change to the file goes unseen.
            _slow = new DispatcherTimer(DispatcherPriority.Background, ui) { Interval = TimeSpan.FromSeconds(15) };
            _slow.Tick += (_, _) => Check();
        }

        public bool Allowed => _source.Allowed;

        /// <summary>Off in Windows Settings means no app's messages exist at all.</summary>
        public static bool WindowsShowsThem
        {
            get
            {
                try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\PushNotifications"); return k?.GetValue("ToastEnabled") is not int v || v != 0; }
                catch { return true; }
            }
        }

        public async void Start()
        {
            if (_running) return;
            _running = _first = true;
            try { await _source.AskAsync(); } catch (Exception ex) { App.Trace("Notifications: " + ex.Message); }
            if (!_running) return;
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications");
                if (Directory.Exists(dir))
                {
                    _watcher = new FileSystemWatcher(dir, "wpndatabase.db*") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size };
                    _watcher.Changed += (_, _) => _ui.BeginInvoke(Soon);
                    _watcher.EnableRaisingEvents = true;
                }
            }
            catch (Exception ex) { App.Trace("Notifications: " + ex.Message); }
            _slow.Start();
            Check();
        }

        void Soon() { if (_running && !_soon.IsEnabled) _soon.Start(); }

        public async void Check()
        {
            if (!_running) return;
            if (_reading) { _again = true; return; }
            _reading = true;
            try
            {
                do
                {
                    _again = false;
                    var list = await _source.ReadAsync();
                    if (!_running) return;
                    Take(list);
                } while (_again);
            }
            catch (Exception ex) { App.Trace("Notifications: " + ex.Message); }
            finally { _reading = false; }
        }

        void Take(List<AppMessage> list)
        {
            var fresh = list.Where(m => !_known.Contains(m.Id) && DateTime.Now - m.At < Fresh).OrderBy(m => m.At).ToList();
            bool same = list.Count == Current.Count && list.All(m => _known.Contains(m.Id));
            _known.Clear();
            foreach (var m in list) _known.Add(m.Id);
            Current = list.OrderByDescending(m => m.At).ToList();
            bool first = _first;
            _first = false;
            if (!same) Changed?.Invoke();
            if (!first && fresh.Count > 0) Arrived?.Invoke(fresh);
        }

        public void Remove(AppMessage m)
        {
            try { _source.Remove(m.Id); } catch (Exception ex) { App.Trace("Notifications: " + ex.Message); }
            Current = Current.Where(x => x.Id != m.Id).ToList();
            Changed?.Invoke();
        }

        public void Stop()
        {
            _running = false;
            _soon.Stop(); _slow.Stop();
            try { _watcher?.Dispose(); } catch { }
            _watcher = null;
            _known.Clear();
            Current = Array.Empty<AppMessage>();
            Changed?.Invoke();
        }
        public void Dispose() => Stop();

        // ------------------------------------------------------------------ reading what it says

        /// <summary>Takes out characters that can't be seen but can reorder or hide text, and the line breaks.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c is '\n' or '\r' or '\t') { b.Append(' '); continue; }
                if (char.IsControl(c) || c is '​' or '‎' or '‏' or '⁠' or '﻿' or (>= '‪' and <= '‮') or (>= '⁦' and <= '⁩')) continue;
                b.Append(c);
            }
            string t = Regex.Replace(b.ToString(), " {2,}", " ").Trim();
            if (t.Length <= 400) return t;
            return t[..(char.IsHighSurrogate(t[399]) ? 399 : 400)] + "…";
        }

        static readonly Regex CodeWords = new(@"\b(code|otp|passcode|password|pin|verif\w*|security|log ?in|sign ?in|2fa|auth\w*)\b|رمز|كود|تحقق|التحقق|كلمة المرور|تأكيد", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Digits = new(@"(?<![\p{Nd}.,:/+\-$€£#*])(?:[A-Z]-)?(\p{Nd}{3}[ \-]\p{Nd}{3}|\p{Nd}{4,8})(?![\p{Nd}:/%]|[.,\-]\p{Nd})");

        /// <summary>The one-time code in a message such as "482 913 is your verification code", or null.</summary>
        public static string CodeIn(string title, string body)
        {
            string all = title + "\n" + body;
            if (!CodeWords.IsMatch(all)) return null;
            foreach (Match m in Digits.Matches(body))
            {
                string code = string.Concat(m.Groups[1].Value.Where(char.IsDigit).Select(c => (char)('0' + (int)char.GetNumericValue(c))));
                if (code.Length == 4 && code[0] is '1' or '2' && int.Parse(code) is >= 1990 and <= 2099) continue; // a year
                return code;
            }
            return null;
        }
    }

    sealed class WindowsNotifications : INotificationSource
    {
        readonly Dictionary<(uint, long), AppMessage> _seen = new();

        public bool Allowed
        {
            get { try { return UserNotificationListener.Current.GetAccessStatus() == UserNotificationListenerAccessStatus.Allowed; } catch { return false; } }
        }

        public async Task<bool> AskAsync() => Allowed || await UserNotificationListener.Current.RequestAccessAsync() == UserNotificationListenerAccessStatus.Allowed;

        public Task<List<AppMessage>> ReadAsync() => Task.Run(async () =>
        {
            var all = await UserNotificationListener.Current.GetNotificationsAsync(NotificationKinds.Toast);
            var now = new Dictionary<(uint, long), AppMessage>();
            foreach (var n in all)
            {
                try
                {
                    var key = (n.Id, n.CreationTime.Ticks);
                    if (_seen.TryGetValue(key, out var known)) { now[key] = known; continue; }
                    var text = n.Notification.Visual.GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements().Select(t => NotificationFeed.Clean(t.Text)).Where(t => t.Length > 0).ToList();
                    if (text == null || text.Count == 0) continue;
                    string id = "", app = "";
                    try { id = n.AppInfo.AppUserModelId; app = NotificationFeed.Clean(n.AppInfo.DisplayInfo.DisplayName); } catch { }
                    if (app.Length == 0) app = "Windows";
                    now[key] = new AppMessage(n.Id, id, app, text[0], string.Join(" ", text.Skip(1)), n.CreationTime.LocalDateTime);
                }
                catch { } // one that cannot be read must not hide the others
            }
            _seen.Clear();
            foreach (var (k, v) in now) _seen[k] = v;
            return now.Values.ToList();
        });

        public void Remove(uint id) => UserNotificationListener.Current.RemoveNotification(id);
    }

    /// <summary>Stands in for Windows in tests, so they never read or remove your real notifications.</summary>
    sealed class PretendNotifications : INotificationSource
    {
        public readonly List<AppMessage> List = new();
        public bool Allowed { get; set; } = true;
        public Task<bool> AskAsync() => Task.FromResult(Allowed);
        public Task<List<AppMessage>> ReadAsync() => Task.FromResult(List.ToList());
        public void Remove(uint id) => List.RemoveAll(m => m.Id == id);
    }
}
