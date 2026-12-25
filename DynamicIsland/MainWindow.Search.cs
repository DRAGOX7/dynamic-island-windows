using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Controls;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Quick search: one box for your apps, Windows settings, files, what you copied and what the island can do.
    /// It also works out sums. Nothing you type leaves the PC unless you pick the web line.
    /// </summary>
    public partial class MainWindow
    {
        const double SearchWidth = 560, SearchRow = 38;
        const int MostRows = 8, MostOwn = 5; // own: everything but files and the web line

        readonly AppCatalog _appList = new();
        readonly FileNames _fileNames = new();
        readonly List<Found> _found = new();
        DispatcherTimer _searchSoon, _forgetFiles;
        FrameworkElement _tabBeforeSearch;
        int _picked, _searchRound, _filesSeen;
        List<Found> _ownFound = new(), _fileFound = new();
        Point _searchPointer;

        double SearchHeight => 68 + (_found.Count == 0 ? 0 : _found.Count * SearchRow + 8);

        /// <summary>Gives search its shortcut once. If you take it away again, it stays away.</summary>
        void OfferSearchKey()
        {
            if (_settings.SearchKeyGiven) return;
            _settings.SearchKeyGiven = true;
            if (!_settings.Hotkeys.Any(h => h.Action == "search" || (h.Mods == 3 && h.Key == 0x46)))
                _settings.Hotkeys.Add(new HotkeyItem { Action = "search", Mods = 3 /* Ctrl+Alt */, Key = 0x46 /* F */ });
            _settings.Save();
        }

        void InitSearch()
        {
            WireField(SearchInput, SearchBox, SearchHint, () => { if (_picked < _found.Count) Open(_found[_picked]); });
            SearchInput.TextChanged += (_, _) => Search();
            SearchInput.PreviewKeyDown += (_, e) =>
            {
                int by = e.Key switch { Key.Down => 1, Key.Up => -1, Key.Tab => Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1, _ => 0 };
                if (by == 0) return;
                e.Handled = true;
                MovePick(by);
            };
            // Reading thousands of names for every letter would hold up typing, so files wait until you pause for a moment.
            _searchSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) };
            _searchSoon.Tick += (_, _) => { _searchSoon.Stop(); SearchFiles(); };
            _forgetFiles = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) };
            _forgetFiles.Tick += (_, _) =>
            {
                if (_expanded) return; // you're using the island: try again in three minutes
                _forgetFiles.Stop();
                _fileNames.Forget();
                // An island with nothing going on makes no garbage, so .NET would hold on to those megabytes for hours.
                GC.Collect(2, GCCollectionMode.Aggressive, blocking: true, compacting: true);
            };
        }

        bool Searching => _expanded && _tabPanel == SearchTab;

        void OpenSearch()
        {
            if (Searching) { Collapse(); return; }
            if (_transient == Mode.Alert) return; // it is ringing: answer that first
            _forgetFiles.Stop();
            _ = RefreshApps();
            if (_settings.SearchFiles) { _filesSeen = 0; _fileNames.Read(); }
            SearchInput.Text = "";
            Search();
            _openedByShortcut = true;
            if (_hiddenForFullscreen) RevealOverFullscreen();
            Expand(SearchTab);
            EnterTypingMode(SearchInput, SearchBox);
        }

        async Task RefreshApps()
        {
            int before = _appList.Apps.Count;
            await _appList.Refresh();
            if (Searching && _appList.Apps.Count != before) Search(keepPick: true);
        }

        void LeaveSearch()
        {
            _searchSoon.Stop();
            _searchRound++;
            _forgetFiles.Stop();
            _forgetFiles.Start();
        }

        /// <summary>Files come in while the folders are still being read: look again as there are more.</summary>
        void TickSearch()
        {
            if (!Searching || !_settings.SearchFiles || SearchInput.Text.Length == 0 || _tickCount % 3 != 0) return;
            int n = _fileNames.Count;
            if (n == _filesSeen) return;
            _filesSeen = n;
            SearchFiles();
        }

        // ------------------------------------------------------------------ finding

        string Query => Fit.Fold(SearchInput.Text).Trim();

        void Search(bool keepPick = false)
        {
            _ownFound = FindOwn(SearchInput.Text.Trim(), Query);
            if (!keepPick) { _fileFound = new(); _picked = 0; }
            _searchRound++;
            _searchSoon.Stop();
            if (_settings.SearchFiles && Query.Length >= 2) _searchSoon.Start();
            ShowFound(keepPick);
        }

        async void SearchFiles()
        {
            int round = ++_searchRound;
            string q = Query;
            List<Found> files;
            try { files = await Task.Run(() => _fileNames.Find(q, MostRows - 1)); }
            catch (Exception ex) { App.Log(ex); return; }
            if (round != _searchRound || !Searching) return; // you typed on meanwhile
            _fileFound = files;
            ShowFound(keepPick: true);
        }

        double Used(string key) => _settings.SearchUsed.TryGetValue(key, out int n) ? Math.Min(14, 3 + n * 2) : 0;

        List<Found> FindOwn(string typed, string q)
        {
            var all = new List<Found>();
            if (q.Length == 0)
            {
                // Before you type: what you open most from here.
                foreach (var (key, _) in _settings.SearchUsed.OrderByDescending(u => u.Value).Take(4))
                    if (FromKey(key) is { } again) all.Add(again);
                return all;
            }

            foreach (var (name, id) in _appList.Apps)
            {
                double s = Fit.Score(name, q);
                if (s == 0) continue;
                if (id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(name, @"uninstall|read ?me|release notes|documentation|website|\bhelp\b|license|manual", RegexOptions.IgnoreCase)) s -= 35;
                all.Add(new Found(FindKind.App, name, "App", id, s + 4 + Used("app:" + id)));
            }
            all.AddRange(SettingsPages.All
                .Select(p => new Found(FindKind.Setting, p.Name, "Settings", p.Page, Math.Max(Fit.Score(p.Name, q), q.Length < 3 ? 0 : p.Words.Split(' ').Max(word => Fit.Score(word, q) * 0.8) is var also and >= 60 ? also : 0)))
                .Where(f => f.Score > 0).Select(f => f with { Score = f.Score + Used("set:" + f.Target) })
                .OrderByDescending(f => f.Score).Take(3));
            all.AddRange(_actions.Where(a => a.Id is not ("open" or "search"))
                .Select(a => new Found(FindKind.Action, a.Id == "settings" ? "Island settings" : a.Name, a.Id.StartsWith("tab:") ? "Island page" : "Island", a.Id, Fit.Score(a.Id == "settings" ? "Island settings" : a.Name, q) is var s and > 50 ? s - 5 : 0, a.Glyph))
                .Where(f => f.Score > 0).Select(f => f with { Score = f.Score + Used("do:" + f.Target) })
                .OrderByDescending(f => f.Score).Take(2));
            if (_settings.SearchCopied && q.Length >= 2)
                all.AddRange(_clips.Select(c => (Clip: c, Text: ClipName(c))).Select(c => new Found(FindKind.Copied, c.Text, "Copied " + c.Clip.At.ToString("t"), null, Fit.Score(c.Text, q) * 0.75, c.Clip))
                    .Where(f => f.Score > 0).OrderByDescending(f => f.Score).Take(2));

            all = all.OrderByDescending(f => f.Score).ThenBy(f => f.Name.Length).Take(MostOwn).ToList();
            if (Sums.TryWork(typed, out double sum)) all.Insert(0, new Found(FindKind.Sum, Sums.Show(sum), "Enter copies it", Sums.Plain(sum), 100));
            if (LinkIn(typed) is { } link) all.Insert(0, new Found(FindKind.Link, "Open " + typed, "Link", link, 100));
            return all.Take(MostOwn).ToList();
        }

        static readonly Regex Address = new(@"^(?:www\.[\w-]+(?:\.[\w-]+)+|[\w-]+(?:\.[\w-]+)*\.(?:com|org|net|edu|gov|io|dev|app|ai|co|jo|me|tv|uk|de|fr|sa|ae|eg))(?::\d+)?(?:[/?#]\S*)?$", RegexOptions.IgnoreCase);

        static string LinkIn(string s) =>
            Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" && s.Contains("://") ? u.AbsoluteUri : Address.IsMatch(s) ? "https://" + s : null;

        static string ClipName(ClipItem c) =>
            c.Text != null ? (c.Text.Length > 300 ? c.Text[..300] : c.Text).Replace("\r", " ").Replace("\n", " ").Trim()
            : c.Files != null ? (c.Files.Length == 1 ? Path.GetFileName(c.Files[0]) : $"{c.Files.Length} files, {Path.GetFileName(c.Files[0])}")
            : $"Image {c.ImageWidth}×{c.ImageHeight}";

        /// <summary>The name under which a pick is counted. Files, sums and copied things are not: they would leave a trace of what you looked for.</summary>
        static string KeyOf(Found f) => f.Kind switch { FindKind.App => "app:" + f.Target, FindKind.Setting => "set:" + f.Target, FindKind.Action => "do:" + f.Target, _ => null };

        Found FromKey(string key)
        {
            string id = key[(key.IndexOf(':') + 1)..];
            if (key.StartsWith("app:")) return _appList.Apps.FirstOrDefault(a => a.Id == id) is { Id: not null } a ? new(FindKind.App, a.Name, "App", id, 0) : null;
            if (key.StartsWith("set:")) return SettingsPages.All.FirstOrDefault(p => p.Page == id) is { Page: not null } p ? new(FindKind.Setting, p.Name, "Settings", id, 0) : null;
            return _actions.FirstOrDefault(x => x.Id == id) is { } act ? new(FindKind.Action, id == "settings" ? "Island settings" : act.Name, id.StartsWith("tab:") ? "Island page" : "Island", id, 0, act.Glyph) : null;
        }

        // ------------------------------------------------------------------ showing

        void ShowFound(bool keepPick)
        {
            var was = keepPick && _picked > 0 && _picked < _found.Count ? _found[_picked] : null;
            _found.Clear();
            _found.AddRange(_ownFound);
            if (SearchInput.Text.Trim().Length > 0)
            {
                int web = _settings.SearchWeb ? 1 : 0;
                // A file you named exactly comes first. The others follow, so that nothing moves under your finger.
                var sure = _fileFound.Where(f => f.Score >= 98 && (_ownFound.Count == 0 || _ownFound[0].Score < 70)).Take(1).ToList();
                _found.InsertRange(0, sure);
                _found.AddRange(_fileFound.Except(sure).Take(Math.Max(0, MostRows - web - _found.Count)));
                if (web == 1) _found.Add(new Found(FindKind.Web, $"Search the web for “{Shorten(SearchInput.Text.Trim(), 60)}”", "Google", SearchInput.Text.Trim(), 0));
            }
            int at = was == null ? 0 : _found.FindIndex(f => f.Kind == was.Kind && f.Target == was.Target && f.Item == was.Item);
            _picked = Math.Max(0, at);

            SearchList.Children.Clear();
            for (int i = 0; i < _found.Count; i++) SearchList.Children.Add(FoundRow(_found[i], i));
            SearchNothing.Visibility = _found.Count == 0 && SearchInput.Text.Trim().Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            PaintPick();
            if (_tabPanel == SearchTab) ResizeExpanded();
        }

        void MovePick(int by)
        {
            if (_found.Count == 0) return;
            _picked = (_picked + by + _found.Count) % _found.Count;
            PaintPick();
        }

        void PaintPick()
        {
            for (int i = 0; i < SearchList.Children.Count; i++)
                ((Border)SearchList.Children[i]).Background = i == _picked ? Res("Fill1") : Brushes.Transparent;
        }

        FrameworkElement FoundRow(Found f, int index)
        {
            var lead = new Grid { Width = 24, Height = 24, HorizontalAlignment = HorizontalAlignment.Left };
            void Symbol(string glyph, string colour = "Secondary") => lead.Children.Add(new TextBlock
            {
                Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 15, Foreground = Res(colour), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            });
            switch (f.Kind)
            {
                case FindKind.App: PutIcon(lead, @"shell:AppsFolder\" + f.Target, f.Target, "\uE71D"); break;
                case FindKind.Folder: PutIcon(lead, f.Target, "folder", "\uE8B7"); break;
                case FindKind.File:
                    string type = Path.GetExtension(f.Target).ToLowerInvariant();
                    PutIcon(lead, f.Target, type is ".exe" or ".lnk" or ".ico" or ".url" ? f.Target : "type" + type, "\uE7C3");
                    break;
                case FindKind.Copied when f.Item is ClipItem { Thumb: { } thumb }:
                    lead.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = new ImageBrush(thumb) { Stretch = Stretch.UniformToFill } });
                    break;
                default: Symbol(f.Kind switch { FindKind.Setting => "\uE713", FindKind.Action => (string)f.Item, FindKind.Copied => "\uE8C8", FindKind.Sum => "\uE8EF", FindKind.Link => "\uE71B", _ => "\uE774" }); break;
            }
            var detail = new TextBlock { Text = f.Detail, FontSize = 11.5, Foreground = Res("Secondary"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), MaxWidth = 170, TextTrimming = TextTrimming.CharacterEllipsis };
            var name = new TextBlock { Text = f.Name, FontSize = f.Kind == FindKind.Sum ? 15 : 13, FontWeight = f.Kind == FindKind.Sum ? FontWeights.SemiBold : FontWeights.Normal, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var line = new DockPanel();
            DockPanel.SetDock(lead, Dock.Left);
            DockPanel.SetDock(detail, Dock.Right);
            name.Margin = new Thickness(11, 0, 0, 0);
            line.Children.Add(lead); line.Children.Add(detail); line.Children.Add(name);
            var row = new Box { Height = SearchRow, Round = 11, Padding = new Thickness(9, 0, 12, 0), Background = Brushes.Transparent, Child = line, Cursor = Cursors.Hand, Tag = f };
            if (f.Kind is FindKind.File or FindKind.Folder) row.ToolTip = f.Target;
            // Only a pointer that moves picks a row: rows also appear under one that is just lying there.
            row.MouseMove += (_, e) =>
            {
                var p = e.GetPosition(Root);
                bool moved = (p - _searchPointer).Length > 2;
                _searchPointer = p;
                if (moved && _picked != index) { _picked = index; PaintPick(); }
            };
            row.MouseLeftButtonUp += (_, e) => { e.Handled = true; Open(f); };
            return row;
        }

        /// <summary>The icon Windows shows for it, or a plain symbol until that is read.</summary>
        async void PutIcon(Grid at, string item, string key, string glyph)
        {
            if (!AppLookup.Known(key, out var icon))
            {
                var wait = new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 15, Foreground = Res("Secondary"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                at.Children.Add(wait);
                icon = await Task.Run(() => AppLookup.IconOf(item, key));
                if (icon == null) return;
                at.Children.Clear();
            }
            if (icon == null) { at.Children.Add(new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("Icons"), FontSize = 15, Foreground = Res("Secondary"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }); return; }
            var img = new Image { Source = icon, Width = 22, Height = 22 };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            at.Children.Add(img);
        }

        // ------------------------------------------------------------------ opening

        void Open(Found f)
        {
            if (KeyOf(f) is { } key)
            {
                _settings.SearchUsed[key] = Math.Min(1000, _settings.SearchUsed.GetValueOrDefault(key) + 1);
                if (_settings.SearchUsed.Count > 60) _settings.SearchUsed.Remove(_settings.SearchUsed.Where(u => u.Key != key).MinBy(u => u.Value).Key);
                _settings.Save();
            }
            // A page of the island: stay open and turn to it.
            if (f.Kind == FindKind.Action && (f.Target.StartsWith("tab:") || f.Target is "settings" or "todo" or "mirror" or "translateclip"))
            {
                ExitTypingMode();
                RunAction(f.Target);
                return;
            }
            Collapse();
            switch (f.Kind)
            {
                case FindKind.Action: RunAction(f.Target); break;
                case FindKind.App: Start(@"shell:AppsFolder\" + f.Target, f.Name); break;
                case FindKind.Setting: Start("ms-settings:" + f.Target, f.Name); break;
                case FindKind.Link: Start(f.Target, f.Name); break;
                case FindKind.Web: Start("https://www.google.com/search?q=" + Uri.EscapeDataString(f.Target), f.Name); break;
                case FindKind.File or FindKind.Folder:
                    if (File.Exists(f.Target) || Directory.Exists(f.Target)) Start(f.Target, f.Name);
                    else ShowNotice("\uE7BA", "Orange", f.Name, "Not there any more", 3);
                    break;
                case FindKind.Copied: CopyBack((ClipItem)f.Item); ShowNotice("\uE8C8", "Green", "Copied", "Ready to paste", 2); break;
                case FindKind.Sum:
                    try { Clipboard.SetText(f.Target); ShowNotice("\uE8EF", "Green", f.Name, "Copied", 2.5); }
                    catch { ShowNotice("\uE8EF", "Orange", "The clipboard is busy", "Try again", 3); }
                    break;
            }
        }

        async void Start(string target, string name)
        {
            string problem = await Task.Run(() => QuickControls.Launch(target));
            if (problem == null) return;
            App.Trace("Search could not open something: " + problem);
            ShowNotice("\uE7BA", "Orange", "Couldn't open " + Shorten(name, 30), "", 3.5);
        }
    }
}
