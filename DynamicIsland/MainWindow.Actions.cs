using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Everything the island can do, by name. Keyboard shortcuts, the mouse on the closed island and the tiles
    /// on the Controls tab all pick from this one list.
    /// </summary>
    public partial class MainWindow
    {
        sealed record IslandAction(string Id, string Name, string Glyph, string Group, Action Run);

        readonly List<IslandAction> _actions = new();

        void InitActions()
        {
            void Add(string group, string id, string name, string glyph, Action run) => _actions.Add(new(id, name, glyph, group, run));

            Add("Island", "open", "Open or close the island", "", ToggleFromShortcut);
            Add("Island", "search", "Quick search", "", OpenSearch);
            Add("Island", "swap", "Swap the island and the small bubble", "\uE8AB", () => { if (!SwapBubble()) Flash("Nothing to swap right now"); });
            Add("Island", "settings", "Open settings", "", () => OpenSettings());
            foreach (var tab in TabButtons)
                Add("Open a tab", "tab:" + tab.Name, (string)tab.ToolTip, (string)tab.Content, () => OpenTab(tab));

            Add("Music and sound", "playpause", "Play or pause", "", () => _media.TogglePlayPause());
            Add("Music and sound", "next", "Next song", "", () => _media.Next());
            Add("Music and sound", "previous", "Previous song", "", () => _media.Previous());
            Add("Music and sound", "volup", "Volume up", "", () => NudgeVolume(0.04));
            Add("Music and sound", "voldown", "Volume down", "", () => NudgeVolume(-0.04));
            Add("Music and sound", "mute", "Mute the sound", "", () => _audio.ToggleMute());
            Add("Music and sound", "micmute", "Mute the microphone", "", ToggleMicrophone);
            Add("Music and sound", "output", "Next speaker or headphones", "", NextOutput);

            Add("Tools", "ocr", "Copy text from the screen", "", CopyTextFromScreen);
            Add("Tools", "colour", "Pick a colour from the screen", "", PickColour);
            Add("Tools", "shot", "Screenshot", "", TakeScreenshot);
            Add("Tools", "translateclip", "Translate what you copied", "", TranslateClipboard);
            Add("Tools", "todo", "Write a to-do", "", () => OpenTab(TabNotes, closeIfOpen: false));
            Add("Tools", "phone", "Send files to or from your phone", "\uE8EA", () => OpenPhone());
            Add("Tools", "prompter", "Teleprompter", "", TogglePrompter);
            Add("Tools", "mirror", "Large mirror", "", OpenMirror);
            Add("Tools", "awake", "Keep the PC awake", "", ToggleAwake);
            Add("Tools", "dark", "Dark mode", "", () => { _controls.DarkMode = !_controls.DarkMode; RefreshTiles(); });
            Add("Tools", "captions", "Live captions", "", () => { _controls.SetLiveCaptions(!_controls.LiveCaptions); Later(700, RefreshTiles); });

            Add("Timers", "timer", "Start or pause your timers", "", () => ToggleClock(SegTimer, TimerService.Kind.Timer));
            Add("Timers", "focus", "Start or pause a focus session", "", () => ToggleClock(SegFocus, TimerService.Kind.Focus));
            Add("Timers", "stopwatch", "Start or pause the stopwatch", "", () => ToggleClock(SegStopwatch, TimerService.Kind.Stopwatch));

            InitMouse();
            OfferSearchKey();
            RegisterHotkeys(true);
        }

        /// <summary>Includes the apps and links you added on the Controls tab, as "run:target".</summary>
        IslandAction FindAction(string id)
        {
            if (id != null && id.StartsWith("run:"))
                return _settings.Shortcuts.Where(s => "run:" + s.Target == id)
                    .Select(s => new IslandAction(id, "Open " + s.Name, "", "Your apps and links", () => QuickControls.Launch(s.Target))).FirstOrDefault();
            return _actions.FirstOrDefault(a => a.Id == id);
        }

        void RunAction(string id)
        {
            App.Trace("Action " + id);
            try { FindAction(id)?.Run(); } catch (Exception ex) { App.Log(ex); }
        }

        // ------------------------------------------------------------------ keyboard

        const int ActionHotkeys = 100;
        readonly List<string> _registered = new();
        /// <summary>Shortcuts Windows refused because another app has them.</summary>
        readonly HashSet<string> _hotkeyTaken = new();

        void RegisterHotkeys(bool on)
        {
            if (_hwnd == IntPtr.Zero) return;
            for (int i = 0; i < _registered.Count; i++) Native.UnregisterHotKey(_hwnd, ActionHotkeys + i);
            _registered.Clear();
            if (!on) return;
            _hotkeyTaken.Clear();
            foreach (var h in _settings.Hotkeys)
            {
                // Holding the key only makes sense for volume.
                uint repeat = h.Action is "volup" or "voldown" ? 0 : Native.MOD_NOREPEAT;
                int id = ActionHotkeys + _registered.Count;
                _registered.Add(h.Action);
                if (Native.RegisterHotKey(_hwnd, id, h.Mods | repeat, h.Key)) continue;
                _hotkeyTaken.Add(h.Action);
                App.Trace("Hotkey taken: " + h.Action);
            }
            string open = KeyText(_settings.Hotkeys.FirstOrDefault(h => h.Action == "open"));
            _tray?.SetText(1, open == null ? "Open island" : "Open island\t" + open);
        }

        void RunHotkey(int id)
        {
            int i = id - ActionHotkeys;
            if (i >= 0 && i < _registered.Count) RunAction(_registered[i]);
        }

        static string KeyText(HotkeyItem h) => h == null ? null : KeyText(h.Mods, KeyInterop.KeyFromVirtualKey((int)h.Key));

        static string KeyText(uint mods, Key key)
        {
            string k = key switch
            {
                Key.None => "",
                >= Key.D0 and <= Key.D9 => ((int)key - (int)Key.D0).ToString(),
                >= Key.NumPad0 and <= Key.NumPad9 => "Num " + ((int)key - (int)Key.NumPad0),
                Key.OemPlus => "=", Key.OemMinus => "-", Key.OemComma => ",", Key.OemPeriod => ".", Key.OemQuestion => "/", Key.Oem3 => "`",
                Key.OemSemicolon => ";", Key.OemQuotes => "'", Key.OemOpenBrackets => "[", Key.Oem6 => "]", Key.Oem5 => "\\",
                Key.Prior => "Page Up", Key.Next => "Page Down", Key.Return => "Enter", Key.Back => "Backspace", Key.Snapshot => "Print Screen",
                Key.Left => "←", Key.Right => "→", Key.Up => "↑", Key.Down => "↓",
                _ => key.ToString(),
            };
            return ((mods & 2) != 0 ? "Ctrl+" : "") + ((mods & 1) != 0 ? "Alt+" : "") + ((mods & 4) != 0 ? "Shift+" : "") + ((mods & 8) != 0 ? "Win+" : "") + k;
        }

        /// <summary>Why a combination cannot be used, or null when it can.</summary>
        string HotkeyProblem(string action, uint mods, Key key)
        {
            bool function = key is >= Key.F1 and <= Key.F24;
            if ((mods & ~4u) == 0 && !function) return "Add Ctrl, Alt or Win";
            if (mods == 3 && key is >= Key.D1 and <= Key.D9) return "Used to pick tabs";
            if (mods == 1 && key is Key.F4 or Key.Tab or Key.Escape or Key.Space) return "Windows needs that";
            uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
            var other = _settings.Hotkeys.FirstOrDefault(h => h.Mods == mods && h.Key == vk && h.Action != action);
            if (other != null) return "Already used here";
            // Ask Windows: this is the only way to learn that another app has it.
            if (_hwnd == IntPtr.Zero) return null;
            if (!Native.RegisterHotKey(_hwnd, ActionHotkeys - 1, mods | Native.MOD_NOREPEAT, vk)) return "Another app has it";
            Native.UnregisterHotKey(_hwnd, ActionHotkeys - 1);
            return null;
        }

        void SetHotkey(string action, uint mods, uint vk)
        {
            _settings.Hotkeys.RemoveAll(h => h.Action == action);
            if (vk != 0) _settings.Hotkeys.Add(new HotkeyItem { Action = action, Mods = mods, Key = vk });
            _settings.Save();
        }

        // ------------------------------------------------------------------ mouse on the closed island

        double _wheel;
        DateTime _lastSkip;

        void InitMouse()
        {
            Root.PreviewMouseWheel += (_, e) =>
            {
                // Over the open island only the strip with the tabs counts: the pages below scroll by themselves.
                bool header = _mode == Mode.Expanded && _tabPanel != SearchTab && e.GetPosition(Root).Y < IslandTop + 40;
                if ((_expanded && !header) || Asking || _settings.WheelDoes == "none") return;
                e.Handled = true;
                _hoverOpen.Stop(); // you came to scroll, not to open it
                Wheel(e.Delta);
            };
            Root.PreviewMouseUp += (_, e) =>
            {
                if (_expanded || Asking) return;
                // On the second bubble a right click trades places with the island. Another one in the same spot
                // trades back, though the bubble has moved.
                if (e.ChangedButton == MouseButton.Right && (StillAtSwap || e.Source is Visual on && Bubble.IsAncestorOf(on)) && SwapBubble())
                {
                    e.Handled = true;
                    _hoverOpen.Stop();
                    return;
                }
                string id = e.ChangedButton == MouseButton.Middle ? _settings.MiddleClick : e.ChangedButton == MouseButton.Right ? _settings.RightClick : null;
                if (id is null or "none") return;
                e.Handled = true;
                _hoverOpen.Stop();
                RunAction(id);
            };
        }

        void Wheel(int delta)
        {
            _wheel += delta; // touchpads send many small steps
            if (Math.Abs(_wheel) < 40) return;
            double steps = _wheel / 120;
            _wheel = 0;
            switch (_settings.WheelDoes)
            {
                case "volume": NudgeVolume(0.04 * steps); break;
                case "brightness":
                    if (!_brightness.Supported) { Flash("This display has no brightness control"); break; }
                    _brightness.Set(_brightness.Level + (int)Math.Round(5 * steps));
                    Flash($"Brightness {_brightness.Level}%");
                    break;
                case "tracks":
                    if ((DateTime.Now - _lastSkip).TotalMilliseconds < 600) break; // one flick, one song
                    _lastSkip = DateTime.Now;
                    if (steps < 0) _media.Next(); else _media.Previous();
                    Flash(steps < 0 ? "Next song" : "Previous song");
                    break;
            }
        }

        void NudgeVolume(double by)
        {
            float v = (float)Math.Clamp(_audio.Volume + by, 0, 1);
            _audio.SetVolume(v);
            Flash($"Volume {Math.Round(v * 100)}%");
        }

        /// <summary>A word in the header of the open island, where the closed island would show its bar.</summary>
        int _flashTurn;

        void Flash(string text)
        {
            if (!_expanded) return;
            HdrFlash.Text = text;
            BtnEdit.Visibility = Visibility.Collapsed; // they share the space, so the pencil steps aside
            int turn = ++_flashTurn;
            var show = new DoubleAnimationUsingKeyFrames
            {
                KeyFrames =
                {
                    new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)),
                    new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.3))),
                    new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.6))),
                },
            };
            show.Completed += (_, _) => { if (turn == _flashTurn) { HdrFlash.Text = ""; ShowEditButton(); } };
            HdrFlash.BeginAnimation(OpacityProperty, show);
        }

        // ------------------------------------------------------------------ what the actions do

        void OpenTab(RadioButton tab, bool closeIfOpen = true)
        {
            var panel = PanelOfTab(tab);
            if (_expanded && _tabPanel == panel && closeIfOpen) { Collapse(); return; }
            _openedByShortcut = true;
            if (_hiddenForFullscreen) RevealOverFullscreen();
            Expand(panel);
            TypeRightAway();
        }

        FrameworkElement PanelOfTab(RadioButton b) =>
            b == TabTray ? TrayTab : b == TabNotes ? NotesTab : b == TabTimer ? TimerTab : b == TabMixer ? MixerTab : b == TabWidgets ? WidgetsTab
            : b == TabControls ? ControlsTab : b == TabAgents ? AgentsTab : b == TabTranslate ? TranslateTab : b == TabMessages ? MessagesTab : HomeTab;

        /// <summary>Opened from the keyboard onto a page with a text box: you probably want to type.</summary>
        void TypeRightAway()
        {
            if (!_expanded) return;
            if (_tabPanel == TranslateTab) EnterTypingMode(TrInput, TrInputBox);
            else if (_tabPanel == NotesTab) EnterTypingMode(TodoInput, TodoBox);
        }

        void OpenMirror()
        {
            if (_expanded && _tabPanel == WidgetsTab && _mirrorLarge) { Collapse(); return; }
            _openedByShortcut = true;
            Expand(WidgetsTab);
            SetMirrorLarge(true);
        }

        void ToggleMicrophone()
        {
            if (_controls.Microphone is not bool on) { ShowNotice("", "Secondary", "No microphone", "", 2.5); return; }
            _controls.SetMicrophone(!on);
            RefreshTiles();
            ShowNotice("", on ? "Red" : "Green", on ? "Microphone muted" : "Microphone on", "", 1.8);
        }

        void ToggleAwake()
        {
            KeepAwake.Set(!KeepAwake.On);
            RefreshTiles();
            ShowNotice("", KeepAwake.On ? "Orange" : "Secondary", KeepAwake.On ? "Your PC will stay awake" : "Your PC can sleep again", "", 2.4);
            UpdateBubble();
        }

        void ToggleClock(RadioButton segment, TimerService.Kind kind)
        {
            segment.IsChecked = true;
            SwitchTimerMode(kind);
            if (_timer.Running) _timer.Pause(); else _timer.Start();
            TimersChanged();
        }

        async void NextOutput()
        {
            try
            {
                var all = await Task.Run(SoundOutputs.List);
                if (all.Count == 0) return;
                if (all.Count == 1) { ShowNotice("", "Secondary", all[0].Name, "The only one", 2.5); return; }
                var next = all[(all.FindIndex(o => o.Current) + 1) % all.Count];
                bool ok = await Task.Run(() => SoundOutputs.Use(next.Id));
                ShowNotice("", ok ? "Blue" : "Orange", next.Name, ok ? "" : "Couldn't switch", 2.5);
            }
            catch (Exception ex) { App.Log(ex); }
        }

        void TranslateClipboard()
        {
            string text = null;
            try { if (Clipboard.ContainsText()) text = Clipboard.GetText().Trim(); } catch { }
            if (string.IsNullOrEmpty(text)) { ShowNotice("", "Secondary", "Copy some text first", "", 2.5); return; }
            TranslateText(text);
        }

        void TranslateText(string text)
        {
            _openedByShortcut = true;
            Expand(TranslateTab);
            TrInput.Text = text;
            Translate();
        }

        bool _picking;

        async void CopyTextFromScreen()
        {
            if (_picking) return;
            _picking = true;
            try
            {
                Collapse();
                await Task.Delay(450); // let the island fold away first, or it would be in the picture
                var picture = await ScreenPicker.PickAreaAsync();
                if (picture != null) await ShowRecognised(picture);
            }
            catch (Exception ex) { App.Log(ex); }
            finally { _picking = false; }
        }

        async Task ShowRecognised(System.Windows.Media.Imaging.BitmapSource picture)
        {
            string text = await ScreenText.ReadAsync(picture);
            if (text == null) { ShowNotice("", "Orange", "Windows has no text recognition installed", "", 5); return; }
            if (text.Length == 0) { ShowNotice("", "Secondary", "No text found there", "", 3); return; }
            try { Clipboard.SetText(text); } catch { ShowNotice("", "Orange", "The clipboard is busy", "Try again", 3); return; }
            string first = text.Split('\n')[0].Trim();
            ShowNotice("", "Green", first, "Copied", 6, ("", "Translate it", () => TranslateText(text)));
        }

        async void PickColour()
        {
            if (_picking) return;
            _picking = true;
            try
            {
                Collapse();
                await Task.Delay(450);
                if (await ScreenPicker.PickColourAsync() is { } c) ShowColour(c);
            }
            catch (Exception ex) { App.Log(ex); }
            finally { _picking = false; }
        }

        void ShowColour(Color c)
        {
            string hex = ScreenPicker.Hex(c);
            try { Clipboard.SetText(hex); } catch { return; }
            ShowNotice("", "Secondary", hex, "Copied", 4);
            if (_mode == Mode.Notice) NoticeIcon.Foreground = new SolidColorBrush(c);
        }
    }
}
