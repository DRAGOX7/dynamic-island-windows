using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>Files to and from your phone: a code to scan, and what is going on while it is connected.</summary>
    public partial class MainWindow
    {
        PhoneLink _phone;
        List<string> _phoneOnly; // one file from its own menu, instead of the whole shelf
        string _phoneLast;
        readonly List<string> _phoneGot = new();

        void InitPhone()
        {
            BtnPhone.Click += (_, _) => OpenPhone();
            BtnPhoneEnd.Click += (_, _) => ClosePhone();
            BtnPhoneNew.Click += (_, _) => StartPhone();
            BtnPhoneWall.Click += (_, _) => { QuickControls.Launch("control.exe", "/name Microsoft.WindowsFirewall /page pageConfigureApps"); Collapse(); };
        }

        /// <summary>What the phone can have. Not what it has just sent itself.</summary>
        List<string> PhoneFiles() => (_phoneOnly ?? _settings.Shelf).Where(f => !_phoneGot.Contains(f) && File.Exists(f)).ToList();

        void OpenPhone(string only = null)
        {
            _phoneOnly = only == null ? null : new() { only };
            if (_phone == null) StartPhone(); else ShowPhone();
            if (_tabPanel != TrayTab || !_expanded) Expand(TrayTab);
            _openedByShortcut = true; // you reach for your phone now, so it must not close when the pointer leaves
        }

        void StartPhone()
        {
            _phone?.Dispose();
            _phone = null;
            _phoneLast = null;
            _phoneGot.Clear();
            string problem = null;
            if (!PhoneLink.Supported) problem = "This needs Windows 11.";
            else if (PhoneLink.LocalAddress() is not { } address) problem = "This PC isn't on a network. Join the same Wi-Fi as your phone.";
            else
                try
                {
                    var link = _phone = new PhoneLink(Dispatcher, address, PhoneFiles);
                    link.Changed += () => { if (_phone == link) ShowPhone(); };
                    link.Arrived += path => { if (_phone == link) OnFromPhone(path); };
                    PhoneCode.Source = CodeImage(link.Address);
                    CheckFirewall(link);
                }
                catch (Exception ex) { App.Trace("Phone: " + ex); problem = "That didn't work. Try again."; }
            PhoneCodeBox.Visibility = problem == null ? Visibility.Visible : Visibility.Collapsed;
            PhoneWall.Visibility = Visibility.Collapsed;
            PhonePanel.Visibility = Visibility.Visible;
            if (problem == null) { ShowPhone(); return; }
            PhoneOnline.Visibility = Visibility.Collapsed;
            PhoneTitle.Text = "Can't connect a phone";
            PhoneText.Text = problem;
            PhoneNow.Text = "";
            PhoneBar.Visibility = Visibility.Collapsed;
            BtnPhoneNew.Visibility = Visibility.Visible;
            BtnPhoneNew.Content = "Try again";
        }

        /// <summary>One dot per module, as big as fits in whole screen pixels, so that the edges stay sharp.</summary>
        BitmapSource CodeImage(string text)
        {
            var code = QrCode.Make(text);
            int n = code.GetLength(0), edge = 3, side = n + 2 * edge; // the white box around it adds the rest of the edge
            var pixels = new byte[side * side];
            Array.Fill(pixels, (byte)255);
            for (int r = 0; r < n; r++)
                for (int c = 0; c < n; c++) if (code[r, c]) pixels[(r + edge) * side + c + edge] = 0;
            var image = BitmapSource.Create(side, side, 96, 96, PixelFormats.Gray8, null, pixels, side);
            image.Freeze();
            double dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            PhoneCode.Width = PhoneCode.Height = Math.Floor(150 * dpi / side) * side / dpi;
            return image;
        }

        void ShowPhone()
        {
            if (_phone == null) return;
            PhonePanel.Visibility = Visibility.Visible;
            bool on = _phone.Phone != null;
            PhoneCodeBox.Visibility = on ? Visibility.Collapsed : Visibility.Visible;
            PhoneOnline.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) PhoneWall.Visibility = Visibility.Collapsed;
            BtnPhoneNew.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            BtnPhoneNew.Content = "New code";

            var files = PhoneFiles();
            long size = 0;
            foreach (var f in files) try { size += new FileInfo(f).Length; } catch { }
            string offer = files.Count == 0 ? "The shelf has no files" : files.Count == 1 ? Path.GetFileName(files[0]) : $"{files.Count} files from the shelf, {SystemPulse.Size(size)}";
            PhoneTitle.Text = on ? _phone.Phone + " is connected" : "Scan with your phone's camera";
            PhoneText.Text = on ? $"On offer: {offer}. Drop more files here at any time." : $"Your phone must be on the same Wi-Fi. {(files.Count == 0 ? "It can send files here." : $"On offer: {offer}.")}";

            if (_phone.Now is { } now)
            {
                PhoneNow.Text = $"{(now.Coming ? "Getting" : "Sending")} {now.Name}";
                PhoneBar.Value = now.Part;
                PhoneBar.Visibility = Visibility.Visible;
                _phoneLast = now.Coming ? null : now.Name;
                return;
            }
            PhoneBar.Visibility = Visibility.Collapsed;
            PhoneNow.Text = _phoneGot.Count > 1 ? $"{_phoneGot.Count} files are in Downloads" : _phoneGot.Count == 1 ? $"{Path.GetFileName(_phoneGot[0])} is in Downloads" : _phoneLast != null && _phone.Sent > 0 ? "Sent " + _phoneLast : "";
        }

        void OnFromPhone(string path)
        {
            _phoneGot.Add(path);
            AddFiles(new[] { path });
            string from = "From your " + (_phone.Phone == "Phone" ? "phone" : _phone.Phone);
            if (_expanded) Flash("Got " + Path.GetFileName(path));
            else ShowNotice("", "Green", _phoneGot.Count > 1 ? $"{_phoneGot.Count} files" : Path.GetFileName(path), from, 6,
                ("", "Show in folder", () => QuickControls.Launch("explorer.exe", $"/select,\"{path}\"")));
        }

        void ClosePhone()
        {
            _phone?.Dispose();
            _phone = null;
            _phoneOnly = null;
            PhoneCode.Source = null;
            PhonePanel.Visibility = Visibility.Collapsed;
            _openedByShortcut = false;
        }

        void TickPhone()
        {
            if (_phone?.Expired == true) ClosePhone();
        }

        // ------------------------------------------------------------------ the firewall

        /// <summary>
        /// The first time, Windows asks whether phones may reach the island. After "Cancel" it blocks them for good without
        /// saying so, and the code would just not open. Reads the rules only; changing them is up to you.
        /// </summary>
        async void CheckFirewall(PhoneLink link)
        {
            if (Environment.GetEnvironmentVariable("DI_TEST_PHONE") is { Length: > 0 }) return;
            string exe = Environment.ProcessPath;
            await Task.Delay(1500); // Windows asks, and you answer, while the code is already up
            for (int i = 0; i < 40 && _phone == link && link.Phone == null; i++)
            {
                bool? allowed = await Task.Run(() => AllowedIn(exe));
                if (_phone != link || link.Phone != null) return;
                PhoneWall.Visibility = allowed == true ? Visibility.Collapsed : Visibility.Visible;
                PhoneWallText.Text = allowed == false ? "Windows Firewall is blocking phones. Allow Dynamic Island there." : "If Windows asks, choose Allow.";
                BtnPhoneWall.Visibility = allowed == false ? Visibility.Visible : Visibility.Collapsed;
                if (allowed == true) return;
                await Task.Delay(4000);
            }
        }

        /// <summary>True: let in on this kind of network. False: blocked. Null: not decided yet.</summary>
        static bool? AllowedIn(string exe)
        {
            try
            {
                dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));
                int here = policy.CurrentProfileTypes;
                bool? answer = null;
                foreach (dynamic rule in policy.Rules)
                {
                    if (!string.Equals(Environment.ExpandEnvironmentVariables((string)rule.ApplicationName ?? ""), exe, StringComparison.OrdinalIgnoreCase)) continue;
                    if ((int)rule.Direction != 1 || !(bool)rule.Enabled || ((int)rule.Profiles & here) == 0) continue;
                    if ((int)rule.Action == 0) return false; // a block wins over any allow
                    answer = true;
                }
                return answer;
            }
            catch { return true; } // can't tell, so don't send you looking
        }
    }
}
