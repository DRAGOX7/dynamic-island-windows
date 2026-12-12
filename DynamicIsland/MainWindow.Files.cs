using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;

namespace DynamicIsland
{
    /// <summary>What you can do with a file on the shelf: open, share and convert it.</summary>
    public partial class MainWindow
    {
        string _fileShown;
        CancellationTokenSource _convert;

        void InitFileActions()
        {
            BtnFileBack.Click += (_, _) => CloseFileActions();
            InitPhone();
        }

        Button Pill(string text, Action click, string tip = null)
        {
            var b = new Button { Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(0, 0, 6, 6), Content = text, ToolTip = tip };
            b.Click += (_, _) => click();
            return b;
        }

        void ShowFileActions(string path)
        {
            _fileShown = path;
            FileActionsName.Text = System.IO.Path.GetFileName(path.TrimEnd('\\'));
            FileVerbs.Children.Clear();
            FileVerbs.Children.Add(Pill("Open", () => OpenAndClose(path)));
            FileVerbs.Children.Add(Pill("Share", () => ShareFiles(new[] { path }), "Send it with Windows Share"));
            if (!Directory.Exists(path)) FileVerbs.Children.Add(Pill("To phone", () => { CloseFileActions(); OpenPhone(path); }, "Scan a code with your phone to get it"));
            FileVerbs.Children.Add(Pill("Show in folder", () => { QuickControls.Launch("explorer.exe", $"/select,\"{path}\""); Collapse(); }));
            var targets = Directory.Exists(path) ? Array.Empty<string>() : FileConverter.TargetsFor(path);
            ConvertRow.Visibility = targets.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            ConvertTargets.Children.Clear();
            foreach (var t in targets) ConvertTargets.Children.Add(Pill(t, () => ConvertFile(path, t), t == FileConverter.SmallJpg ? "Easier to send: at most 1600 pixels wide or tall" : null));
            SetConvertLabel("CONVERT TO", "Secondary");
            FileActions.Visibility = Visibility.Visible;
        }

        void CloseFileActions()
        {
            _convert?.Cancel();
            _fileShown = null;
            FileActions.Visibility = Visibility.Collapsed;
        }

        void SetConvertLabel(string text, string color)
        {
            ConvertLabel.Text = text;
            ConvertLabel.Foreground = (Brush)FindResource(color);
        }

        async void ConvertFile(string path, string target)
        {
            if (_convert != null) return;
            var cts = _convert = new CancellationTokenSource();
            ConvertTargets.IsEnabled = false;
            ConvertTargets.Opacity = 0.4;
            SetConvertLabel("CONVERTING…", "Secondary");
            try
            {
                var progress = new Progress<double>(p => { if (_convert == cts && _fileShown == path) SetConvertLabel($"CONVERTING… {Math.Round(p)}%", "Secondary"); });
                string made = await FileConverter.ConvertAsync(path, target, progress, cts.Token);
                _convert = null;
                AddFiles(new[] { made });
                if (_fileShown == path) SetConvertLabel("SAVED  " + System.IO.Path.GetFileName(made), "Green");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                App.Trace("Convert failed: " + ex);
                if (_fileShown == path) SetConvertLabel(ex is InvalidOperationException or FileNotFoundException ? ex.Message : "That didn't work. The original is untouched.", "Orange");
            }
            finally
            {
                _convert = null;
                cts.Dispose();
                ConvertTargets.IsEnabled = true;
                ConvertTargets.Opacity = 1;
            }
        }

        // ------------------------------------------------------------------ Windows Share

        DataTransferManager _share;
        List<string> _sharePaths = new();

        void ShareFiles(IEnumerable<string> paths)
        {
            _sharePaths = paths.Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (_sharePaths.Count == 0) { PruneShelf(); return; }
            try
            {
                if (_share == null)
                {
                    _share = DataTransferManagerInterop.GetForWindow(_hwnd);
                    _share.DataRequested += OnShareRequested;
                }
                DataTransferManagerInterop.ShowShareUIForWindow(_hwnd);
            }
            catch (Exception ex)
            {
                App.Trace("Share failed: " + ex);
                ShowAlert("SHARE", "Windows couldn't open Share", "", "Orange", "OrangeDim", autoClose: 4);
            }
        }

        async void OnShareRequested(DataTransferManager sender, DataRequestedEventArgs args)
        {
            var request = args.Request;
            var paths = _sharePaths;
            var wait = request.GetDeferral();
            try
            {
                request.Data.Properties.Title = paths.Count == 1 ? System.IO.Path.GetFileName(paths[0].TrimEnd('\\')) : $"{paths.Count} files";
                var items = new List<IStorageItem>();
                foreach (var p in paths)
                    items.Add(Directory.Exists(p) ? await StorageFolder.GetFolderFromPathAsync(p) : await StorageFile.GetFileFromPathAsync(p));
                request.Data.SetStorageItems(items);
            }
            catch { request.FailWithDisplayText("The file could not be read."); }
            finally { wait.Complete(); }
        }
    }
}
