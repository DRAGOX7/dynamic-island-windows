using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        readonly TranslateService _translator = new();
        DispatcherTimer _translateDebounce;
        CancellationTokenSource _translateCts;
        Language _target;
        string _detected, _translateCaption = "";
        bool _translated; // the output box holds a translation, not an error or nothing
        bool _typing;
        TextBox _typingBox;
        Border _typingFrame;

        void InitTranslate()
        {
            _target = TranslateService.Find(_settings.TranslateTarget) ?? DefaultTarget();
            BuildLanguageChips();
            // There are more languages than fit: the wheel scrolls the row sideways.
            LangScroll.PreviewMouseWheel += (_, e) => { LangScroll.ScrollToHorizontalOffset(LangScroll.HorizontalOffset - e.Delta * 0.8); e.Handled = true; };

            _translateDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _translateDebounce.Tick += (_, _) => { _translateDebounce.Stop(); Translate(); };

            TrInput.TextChanged += (_, _) =>
            {
                TrPlaceholder.Visibility = TrInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                TrInput.FlowDirection = IsRtl(TrInput.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
                _translateDebounce.Stop();
                _translateDebounce.Start();
            };
            // The island never takes focus, so it can't steal your keyboard. Clicking the text box is
            // the one exception: the island becomes a normal focusable window until you leave it.
            WireTyping(TrInput, TrInputBox);
            Deactivated += (_, _) =>
            {
                if (!_typing) return;
                ExitTypingMode();
                if ((!Root.IsMouseOver || _tabPanel == SearchTab) && !_dialogOpen) Collapse();
            };

            BtnTrPaste.Click += (_, _) =>
            {
                try
                {
                    if (!Clipboard.ContainsText()) return;
                    TrInput.Text = Clipboard.GetText().Trim();
                    Translate();
                }
                catch { }
            };
            BtnTrCopy.Click += (_, _) =>
            {
                if (string.IsNullOrEmpty(TrOutput.Text)) return;
                if (!_translated) return; // an error message is on show
                try { Clipboard.SetText(TrOutput.Text); _ownClipboardSeq = Native.GetClipboardSequenceNumber(); } catch { return; }
                TrDetected.Text = "COPIED";
                var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
                t.Tick += (_, _) => { t.Stop(); if (TrDetected.Text == "COPIED") TrDetected.Text = _translateCaption; };
                t.Start();
            };
            BtnTrSwap.Click += (_, _) =>
            {
                var from = TranslateService.Find(_detected);
                if (from == null || !_translated || string.IsNullOrEmpty(TrOutput.Text)) return;
                string output = TrOutput.Text;
                SetTarget(from);
                TrInput.Text = output;
                Translate();
            };
        }

        /// <summary>Your second keyboard language if you have one (that's usually what you translate into), else English or Spanish.</summary>
        static Language DefaultTarget()
        {
            try
            {
                foreach (var obj in InputLanguageManager.Current.AvailableInputLanguages ?? Array.Empty<object>())
                    if (obj is System.Globalization.CultureInfo ci && ci.TwoLetterISOLanguageName != "en" && TranslateService.Find(ci.Name) is Language l)
                        return l;
            }
            catch { }
            return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en"
                ? TranslateService.Find("es") : TranslateService.Find("en");
        }

        void BuildLanguageChips()
        {
            LangScroll.ScrollToLeftEnd();
            LangChips.Children.Clear();
            var ordered = TranslateService.Languages.OrderBy(l => l == _target ? 0 : 1).Take(1)
                .Concat(TranslateService.Languages.Where(l => l != _target));
            foreach (var lang in ordered)
            {
                var chip = new Button
                {
                    Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Padding = new Thickness(10, 0, 10, 0),
                    Margin = new Thickness(0, 0, 6, 0), Content = lang.Native, ToolTip = lang.Name,
                };
                bool selected = lang == _target;
                chip.Background = selected ? Brushes.White : (Brush)FindResource("Fill1");
                chip.Foreground = selected ? Brushes.Black : Brushes.White;
                var l = lang;
                chip.Click += (_, _) => { SetTarget(l); Translate(); };
                LangChips.Children.Add(chip);
            }
        }

        void SetTarget(Language l)
        {
            _target = l;
            _settings.TranslateTarget = l.Code;
            _settings.Save();
            BuildLanguageChips();
        }

        async void Translate()
        {
            _translateDebounce.Stop(); // paste and swap call this directly: do not send the same text twice
            _translateCts?.Cancel();
            _translated = false;
            string text = TrInput.Text;
            if (string.IsNullOrWhiteSpace(text)) { TrOutput.Text = ""; TrDetected.Text = ""; return; }
            var cts = _translateCts = new CancellationTokenSource();
            TrDetected.Text = "TRANSLATING…";
            try
            {
                var target = _target;
                var r = await _translator.TranslateAsync(text, target.Code, cts.Token);
                // Typed in the target language already? Translate the other way instead.
                if (TranslateService.Find(r.DetectedCode) == target)
                {
                    var other = target.Code == "en" ? DefaultTarget() : TranslateService.Find("en");
                    if (other != null && other != target)
                    {
                        target = other;
                        r = await _translator.TranslateAsync(text, target.Code, cts.Token);
                    }
                }
                if (cts.IsCancellationRequested) return;
                if (r.Error != null) { TrDetected.Text = "ERROR"; TrOutput.Text = r.Error; TrOutput.Foreground = (Brush)FindResource("Secondary"); return; }
                _detected = r.DetectedCode;
                var from = TranslateService.Find(r.DetectedCode);
                _translateCaption = ((from?.Name ?? "Detected") + "  →  " + target.Name).ToUpperInvariant();
                if (text.Trim().Length > TranslateService.MaxChars) _translateCaption += $"  ·  FIRST {TranslateService.MaxChars} CHARACTERS";
                TrDetected.Text = _translateCaption;
                _translated = true;
                TrOutput.Foreground = Brushes.White;
                TrOutput.Text = r.Text;
                TrOutputScroll.ScrollToTop();
                TrOutput.FlowDirection = target.Rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }
            catch (OperationCanceledException) { }
        }

        static bool IsRtl(string s)
        {
            foreach (char c in s)
            {
                if (c is >= '֐' and <= 'ࣿ' or >= 'יִ' and <= 'ﻼ') return true;
                if (char.IsLetter(c)) return false;
            }
            return false;
        }

        void WireTyping(TextBox box, Border frame, Action onEnter = null)
        {
            frame.PreviewMouseLeftButtonDown += (_, e) =>
            {
                // A button inside the frame is a click, not a wish to type.
                for (var d = e.OriginalSource as DependencyObject; d != null && d != frame; d = d is Visual ? VisualTreeHelper.GetParent(d) : null)
                    if (d is Button) return;
                EnterTypingMode(box, frame);
            };
            box.PreviewKeyDown += (_, e) =>
            {
                if (e.Key == Key.Escape) { e.Handled = true; ExitTypingMode(); Collapse(); }
                else if (e.Key == Key.Enter && onEnter != null) { e.Handled = true; onEnter(); }
            };
        }

        /// <summary>A text box with a hint that hides while there is text, and that turns around for Arabic or Hebrew.</summary>
        void WireField(TextBox box, Border frame, TextBlock hint, Action onEnter = null)
        {
            void Update()
            {
                hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                box.FlowDirection = IsRtl(box.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            }
            box.TextChanged += (_, _) => Update();
            Update();
            WireTyping(box, frame, onEnter);
        }

        void EnterTypingMode(TextBox box, Border frame)
        {
            if (_typing && _typingBox == box) return;
            if (_typingFrame != null) _typingFrame.BorderBrush = Brushes.Transparent;
            _typingBox = box;
            _typingFrame = frame;
            frame.BorderBrush = (Brush)FindResource("Blue");
            if (!_typing)
            {
                _typing = true;
                _hoverClose.Stop();
                SetTabHotkeys(false); // on many keyboards Ctrl+Alt is AltGr, which types characters
                Native.SetActivatable(_hwnd, true);
                Activate();
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (_typingBox != box || box.IsKeyboardFocused) return; // a click already put the caret where it belongs
                box.Focus();
                Keyboard.Focus(box);
                box.CaretIndex = box.Text.Length;
            }));
        }

        void ExitTypingMode()
        {
            if (!_typing) return;
            _typing = false;
            _typingFrame.BorderBrush = Brushes.Transparent;
            _typingBox = null;
            _typingFrame = null;
            FlushNotes();
            Keyboard.ClearFocus();
            Native.SetActivatable(_hwnd, false);
            if (_expanded && _openedByShortcut) SetTabHotkeys(true);
        }
    }
}