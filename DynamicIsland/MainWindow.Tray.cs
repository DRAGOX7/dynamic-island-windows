using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DynamicIsland.Interop;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        sealed class ClipItem
        {
            public string Text;
            public string[] Files;
            // Screenshots are ~8 MB each uncompressed, so keep a PNG to copy back and a small thumbnail to show.
            public byte[] Png;
            public BitmapSource Thumb;
            public int ImageWidth, ImageHeight;
            public DateTime At = DateTime.Now;
        }

        readonly List<ClipItem> _clips = new();
        uint _ownClipboardSeq;
        bool _dragInside;
        DispatcherTimer _dragLeaveTimer;
        static readonly Brush DropIdle = Frozen(Color.FromRgb(0x3A, 0x3A, 0x3C));
        static readonly Brush DropActive = Frozen(Color.FromRgb(0x0A, 0x84, 0xFF));

        static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        void InitTray()
        {
            _settings.Shelf = _settings.Shelf.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            RenderFiles();
            PruneShelf();
            RenderClips();

            BtnClearFiles.Click += (_, _) => { _settings.Shelf.Clear(); _settings.Save(); RenderFiles(); };
            BtnClearClip.Click += (_, _) => { _clips.Clear(); RenderClips(); };
            WireField(ClipSearch, ClipSearchBox, ClipSearchHint);
            ClipSearch.TextChanged += (_, _) => RenderClips();
            foreach (var (kind, glyph, tip) in new[] { (ClipKind.Text, "\uE8D2", "Text only"), (ClipKind.Link, "\uE71B", "Links only"), (ClipKind.Image, "\uEB9F", "Images only"), (ClipKind.File, "\uE8A5", "Files only") })
            {
                var b = new Button { Style = (Style)FindResource("IconButton"), Width = 22, Height = 22, FontSize = 11, Content = glyph, ToolTip = tip, Foreground = (Brush)FindResource("Secondary"), Tag = kind };
                b.Click += (_, _) => { _clipFilter = _clipFilter == kind ? null : kind; RenderClips(); };
                ClipFilters.Children.Add(b);
            }

            _dragLeaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _dragLeaveTimer.Tick += (_, _) =>
            {
                _dragLeaveTimer.Stop();
                DropZone.Stroke = DropIdle;
                if (!_dragInside && !Root.IsMouseOver) Collapse();
            };

            Root.DragEnter += (_, e) =>
            {
                if (_dragOut) return;
                _dragInside = true;
                _dragLeaveTimer.Stop();
                e.Effects = Accepts(e) ? DragDropEffects.Copy : DragDropEffects.None;
                if (Accepts(e))
                {
                    _openedByShortcut = true;
                    Expand(TrayTab);
                    DropZone.Stroke = DropActive;
                }
                e.Handled = true;
            };
            Root.DragOver += (_, e) =>
            {
                e.Effects = !_dragOut && Accepts(e) ? DragDropEffects.Copy : DragDropEffects.None;
                e.Handled = true;
            };
            Root.DragLeave += (_, e) =>
            {
                if (_dragOut) return;
                _dragInside = false;
                _dragLeaveTimer.Start();
            };
            Root.Drop += (_, e) =>
            {
                _dragInside = false;
                DropZone.Stroke = DropIdle;
                if (_dragOut) return;
                if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
                {
                    if (_phoneOnly != null) _phoneOnly.AddRange(files); // the phone is looking at one file: show it these too
                    AddFiles(files);
                }
                else if (e.Data.GetDataPresent(DataFormats.UnicodeText)) AddClip(new ClipItem { Text = (string)e.Data.GetData(DataFormats.UnicodeText) });
                e.Handled = true;
                _openedByShortcut = false;
                _hoverClose.Start();
            };
        }

        static bool Accepts(DragEventArgs e) =>
            e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText);

        void AddFiles(IEnumerable<string> paths)
        {
            foreach (var p in paths)
                if (!_settings.Shelf.Contains(p, StringComparer.OrdinalIgnoreCase)) _settings.Shelf.Add(p);
            _settings.Save();
            RenderFiles();
        }

        /// <summary>
        /// Drops files that were deleted, moved or renamed. Checked off the UI thread because network paths
        /// can take seconds. Files on a drive that is not connected right now are kept.
        /// </summary>
        async void PruneShelf()
        {
            var paths = _settings.Shelf.ToList();
            if (paths.Count == 0) return;
            var gone = await System.Threading.Tasks.Task.Run(() => paths.Where(p =>
                !File.Exists(p) && !Directory.Exists(p) && Directory.Exists(System.IO.Path.GetPathRoot(p))).ToList());
            if (gone.Count == 0) return;
            _settings.Shelf.RemoveAll(gone.Contains);
            _settings.Save();
            RenderFiles();
        }

        void RenderFiles()
        {
            FilesList.Children.Clear();
            foreach (var path in _settings.Shelf.ToList()) FilesList.Children.Add(MakeFileTile(path));
            int n = _settings.Shelf.Count;
            FilesEmpty.Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            FilesCount.Text = n == 0 ? "" : $"  {n}";
            BtnClearFiles.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible;
            ShowPhone();
        }

        FrameworkElement MakeFileTile(string path)
        {
            var icon = new Image { Width = 34, Height = 34, Source = Native.GetShellIcon(path), Margin = new Thickness(0, 4, 0, 3) };
            var name = new TextBlock
            {
                Text = System.IO.Path.GetFileName(path.TrimEnd('\\')),
                FontSize = 10.5, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 28, Foreground = Brushes.White,
            };
            var remove = new Button
            {
                Style = (Style)FindResource("IconButton"), Width = 18, Height = 18, FontSize = 8,
                Content = "", Background = new SolidColorBrush(Color.FromRgb(0x48, 0x48, 0x4A)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -2, -2, 0), Visibility = Visibility.Hidden, ToolTip = "Remove from shelf",
            };
            var stack = new StackPanel();
            stack.Children.Add(icon);
            stack.Children.Add(name);
            var grid = new Grid();
            grid.Children.Add(stack);
            grid.Children.Add(remove);
            var tile = new Border
            {
                Width = 70, Height = 76, Margin = new Thickness(2), CornerRadius = new CornerRadius(12),
                Background = Brushes.Transparent, Child = grid, Cursor = Cursors.Hand,
                ToolTip = path + "\nDrag out to use · double-click to open",
            };
            tile.MouseEnter += (_, _) => { tile.Background = (Brush)FindResource("Fill2"); remove.Visibility = Visibility.Visible; };
            tile.MouseLeave += (_, _) => { tile.Background = Brushes.Transparent; remove.Visibility = Visibility.Hidden; };
            var more = new Button
            {
                Style = (Style)FindResource("IconButton"), Width = 18, Height = 18, FontSize = 9, Content = "\uE712", Background = remove.Background,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(-2, -2, 0, 0), Visibility = Visibility.Hidden,
                ToolTip = "Share, convert and more",
            };
            grid.Children.Add(more);
            more.Click += (_, _) => ShowFileActions(path);
            tile.MouseRightButtonUp += (_, e) => { e.Handled = true; ShowFileActions(path); };
            tile.MouseEnter += (_, _) => more.Visibility = Visibility.Visible;
            tile.MouseLeave += (_, _) => more.Visibility = Visibility.Hidden;
            remove.Click += (_, _) =>
            {
                _settings.Shelf.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
                _settings.Save();
                RenderFiles();
            };

            Point down = default;
            bool pressed = false;
            tile.PreviewMouseLeftButtonDown += (_, e) =>
            {
                if (more.IsMouseOver || remove.IsMouseOver) return;
                if (e.ClickCount == 2)
                {
                    try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { }
                    e.Handled = true;
                    return;
                }
                down = e.GetPosition(tile);
                pressed = true;
            };
            tile.PreviewMouseLeftButtonUp += (_, _) => pressed = false;
            tile.MouseMove += (_, e) =>
            {
                if (!pressed || e.LeftButton != MouseButtonState.Pressed) return;
                var p = e.GetPosition(tile);
                if (Math.Abs(p.X - down.X) < 5 && Math.Abs(p.Y - down.Y) < 5) return;
                pressed = false;
                if (!File.Exists(path) && !Directory.Exists(path)) { RenderFiles(); return; }
                _dragOut = true;
                try
                {
                    var data = new DataObject(DataFormats.FileDrop, new[] { path });
                    DragDrop.DoDragDrop(tile, data, DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
                    // Explorer moves the file itself, after this returns, and does not report it as a move.
                    var check = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                    check.Tick += (_, _) => { check.Stop(); PruneShelf(); };
                    check.Start();
                }
                catch { }
                finally
                {
                    _dragOut = false;
                    if (!Root.IsMouseOver) _hoverClose.Start();
                }
            };
            return tile;
        }

        // ------------------------------------------------------------------ clipboard history

        void OnClipboardChanged()
        {
            if (Native.GetClipboardSequenceNumber() == _ownClipboardSeq) return; // our own copy
            // Let the source app finish writing every format before reading.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ReadClipboard));
        }

        void ReadClipboard()
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                try
                {
                    // Password managers mark what they copy so that clipboard tools leave it alone.
                    if (Clipboard.ContainsData("ExcludeClipboardContentFromMonitorProcessing")) return;
                    ClipItem item = null;
                    if (Clipboard.ContainsFileDropList())
                    {
                        var list = Clipboard.GetFileDropList();
                        item = new ClipItem { Files = list.Cast<string>().ToArray() };
                    }
                    else if (Clipboard.ContainsText())
                    {
                        var t = Clipboard.GetText();
                        if (!string.IsNullOrWhiteSpace(t)) item = new ClipItem { Text = t };
                    }
                    else if (Clipboard.ContainsImage())
                    {
                        var img = Clipboard.GetImage();
                        if (img != null) { img.Freeze(); AddImageClip(img); }
                    }
                    if (item != null) AddClip(item);
                    return;
                }
                catch { Thread.Sleep(40); }
            }
        }

        async void AddImageClip(BitmapSource img)
        {
            var at = DateTime.Now;
            try
            {
                var item = await System.Threading.Tasks.Task.Run(() =>
                {
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(img));
                    using var ms = new MemoryStream();
                    enc.Save(ms);
                    var png = ms.ToArray();
                    return new ClipItem { Png = png, Thumb = DecodePng(png, 66), ImageWidth = img.PixelWidth, ImageHeight = img.PixelHeight, At = at };
                });
                AddClip(item);
            }
            catch (Exception ex) { App.Trace("Clipboard image skipped: " + ex.Message); }
        }

        static BitmapSource DecodePng(byte[] png, int width = 0)
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            if (width > 0) bi.DecodePixelWidth = width;
            bi.StreamSource = new MemoryStream(png);
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        void AddClip(ClipItem item)
        {
            if (item.Text != null) _clips.RemoveAll(c => c.Text == item.Text);
            if (item.Files != null) _clips.RemoveAll(c => c.Files != null && c.Files.SequenceEqual(item.Files));
            if (item.Png != null) _clips.RemoveAll(c => c.Png != null && c.Png.AsSpan().SequenceEqual(item.Png));
            // Images finish compressing a moment later, so slot by copy time rather than arrival.
            int at = _clips.FindIndex(c => c.At <= item.At);
            _clips.Insert(at < 0 ? _clips.Count : at, item);
            if (_clips.Count > 30) _clips.RemoveRange(30, _clips.Count - 30);
            RenderClips();
        }

        static readonly Regex HexColor = new(@"^\s*#?([0-9a-fA-F]{6}|[0-9a-fA-F]{3})\s*$");

        void RenderClips()
        {
            ClipList.Children.Clear();
            string find = ClipSearch.Text.Trim();
            foreach (var c in _clips.Where(c => (_clipFilter == null || KindOf(c) == _clipFilter) && Matches(c, find))) ClipList.Children.Add(MakeClipRow(c));
            ClipEmpty.Visibility = ClipList.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ClipEmpty.Text = _clips.Count == 0 ? "Copy something.\nIt will stay here." : "Nothing matches";
            foreach (Button b in ClipFilters.Children)
                b.Foreground = (ClipKind)b.Tag == _clipFilter ? (Brush)FindResource("Blue") : (Brush)FindResource("Secondary");
            BtnClearClip.Visibility = _clips.Count == 0 ? Visibility.Hidden : Visibility.Visible;
        }

        enum ClipKind { Text, Link, Image, File }
        ClipKind? _clipFilter;

        static ClipKind KindOf(ClipItem c)
        {
            if (c.Png != null) return ClipKind.Image;
            if (c.Files != null) return ClipKind.File;
            return c.Text.Length < 2100 && Uri.TryCreate(c.Text.Trim(), UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "mailto" or "ftp" ? ClipKind.Link : ClipKind.Text;
        }

        static bool Matches(ClipItem c, string find) => find.Length == 0
            || (c.Text?.Contains(find, StringComparison.CurrentCultureIgnoreCase) ?? false)
            || (c.Files?.Any(f => System.IO.Path.GetFileName(f).Contains(find, StringComparison.CurrentCultureIgnoreCase)) ?? false)
            || (c.Png != null && "image".StartsWith(find, StringComparison.OrdinalIgnoreCase));

        FrameworkElement MakeClipRow(ClipItem c)
        {
            FrameworkElement lead;
            string text;
            if (c.Png != null)
            {
                lead = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(5),
                    Background = new ImageBrush(c.Thumb) { Stretch = Stretch.UniformToFill },
                };
                text = $"Image  {c.ImageWidth}×{c.ImageHeight}";
            }
            else if (c.Files != null)
            {
                lead = Glyph("");
                text = c.Files.Length == 1 ? System.IO.Path.GetFileName(c.Files[0]) : $"{c.Files.Length} files";
            }
            else
            {
                // A row shows about 40 characters, so never lay out a whole log file.
                string head = c.Text.Length > 300 ? c.Text[..300] : c.Text;
                var m = HexColor.Match(head);
                if (m.Success && TryColor(m.Groups[1].Value, out var col))
                    lead = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(col),
                                        BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 255, 255, 255)), BorderThickness = new Thickness(1) };
                else lead = Glyph(Uri.IsWellFormedUriString(head.Trim(), UriKind.Absolute) ? "" : "");
                text = head.Replace("\r", " ").Replace("\n", " ").Trim();
            }

            var label = new TextBlock { Text = text, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            lead.HorizontalAlignment = HorizontalAlignment.Left;
            lead.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(lead);
            Grid.SetColumn(label, 1);
            grid.Children.Add(label);

            var fill2 = (Brush)FindResource("Fill2");
            var row = new Border
            {
                Height = 30, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, 0, 5),
                Padding = new Thickness(8, 0, 8, 0), Background = fill2, Child = grid, Cursor = Cursors.Hand,
                ToolTip = c.Text != null && c.Text.Length > 60 ? c.Text[..Math.Min(400, c.Text.Length)] : "Click to copy",
            };
            row.MouseEnter += (_, _) => row.Background = (Brush)FindResource("Hover");
            row.MouseLeave += (_, _) => row.Background = fill2;
            row.MouseLeftButtonUp += (_, e) =>
            {
                CopyBack(c);
                label.Text = "Copied";
                label.Foreground = (Brush)FindResource("Green");
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(0.9) };
                t.Tick += (_, _) => { t.Stop(); RenderClips(); };
                t.Start();
                e.Handled = true;
            };
            return row;
        }

        static TextBlock Glyph(string g) => new()
        {
            Text = g, FontFamily = (FontFamily)Application.Current.FindResource("Icons"), FontSize = 12,
            Foreground = (Brush)Application.Current.FindResource("Secondary"),
        };

        static bool TryColor(string hex, out Color c)
        {
            try
            {
                if (hex.Length == 3) hex = string.Concat(hex.Select(ch => $"{ch}{ch}"));
                c = (Color)ColorConverter.ConvertFromString("#" + hex);
                return true;
            }
            catch { c = default; return false; }
        }

        void CopyBack(ClipItem c)
        {
            try
            {
                if (c.Png != null) Clipboard.SetImage(DecodePng(c.Png));
                else if (c.Files != null)
                {
                    var sc = new StringCollection();
                    sc.AddRange(c.Files);
                    Clipboard.SetFileDropList(sc);
                }
                else Clipboard.SetText(c.Text);
                _ownClipboardSeq = Native.GetClipboardSequenceNumber();
                c.At = DateTime.Now;
                _clips.Remove(c);
                _clips.Insert(0, c);
            }
            catch { }
        }
    }
}
