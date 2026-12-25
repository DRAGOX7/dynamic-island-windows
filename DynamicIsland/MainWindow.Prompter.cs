using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// Teleprompter: rolls your note past at the top of the screen, right under the camera, so you read while looking
    /// at people. It can be left out of screen sharing and recordings.
    /// </summary>
    public partial class MainWindow
    {
        bool _prompting, _rolling;
        double _rollY;
        DispatcherTimer _rollTimer;
        readonly Stopwatch _rollClock = new();

        void InitPrompter()
        {
            _rollTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
            _rollTimer.Tick += (_, _) => Roll();
            BtnPrompter.Click += (_, _) => StartPrompter();
            NotesText.TextChanged += (_, _) => ShowPrompterButton();
            ShowPrompterButton();

            BtnPrPlay.Click += (_, _) => SetRolling(!_rolling);
            BtnPrStart.Click += (_, _) => { RollTo(0); SetRolling(true); };
            BtnPrSlower.Click += (_, _) => SetPace(_settings.PrompterSpeed - 6);
            BtnPrFaster.Click += (_, _) => SetPace(_settings.PrompterSpeed + 6);
            BtnPrSmaller.Click += (_, _) => SetLetters(_settings.PrompterSize - 2);
            BtnPrLarger.Click += (_, _) => SetLetters(_settings.PrompterSize + 2);
            BtnPrClose.Click += (_, _) => StopPrompter();
            BtnPrHide.Click += (_, _) => { SetHideFromCapture(!_settings.HideFromCapture); ShowHideButton(); };
            PrompterView.MouseLeftButtonUp += (_, e) => { e.Handled = true; SetRolling(!_rolling); };
            PrompterPanel.PreviewMouseWheel += (_, e) => { e.Handled = true; RollTo(_rollY + e.Delta * 0.25); };
        }

        void ShowPrompterButton()
        {
            bool on = !string.IsNullOrWhiteSpace(NotesText.Text);
            BtnPrompter.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            NotesText.Margin = new Thickness(0, 0, 0, on ? 28 : 0); // so it never covers what you write
        }

        void TogglePrompter() { if (_prompting) StopPrompter(); else StartPrompter(); }

        void StartPrompter()
        {
            if (string.IsNullOrWhiteSpace(_settings.Notes))
            {
                // Nothing to read yet: go where the text is written.
                _openedByShortcut = true;
                Expand(NotesTab);
                EnterTypingMode(NotesText, NotesBox);
                return;
            }
            PrompterText.Text = _settings.Notes.Trim();
            PrompterText.FlowDirection = IsRtl(PrompterText.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            PrompterText.Width = NormalSize(Mode.Prompter).w - 52;
            ShowHideButton();
            _prompting = true;
            if (_hiddenForFullscreen) RevealOverFullscreen();
            if (_expanded) Collapse(); else UpdateMode();
            SetLetters(_settings.PrompterSize);
            RollTo(0);
            SetRolling(false);
            Later(1500, () => { if (_prompting && _rollY == 0) SetRolling(true); }); // a moment to look up
        }

        void StopPrompter()
        {
            if (!_prompting) return;
            _prompting = false;
            SetRolling(false);
            UpdateMode();
        }

        void SetRolling(bool on)
        {
            _rolling = on && _prompting;
            BtnPrPlay.Content = _rolling ? "" : "";
            _rollClock.Restart();
            if (_rolling) _rollTimer.Start(); else _rollTimer.Stop();
        }

        void Roll()
        {
            double dt = Math.Min(_rollClock.Elapsed.TotalSeconds, 0.1);
            _rollClock.Restart();
            RollTo(_rollY - _settings.PrompterSpeed * dt);
            if (_rollY <= RollEnd) SetRolling(false);
        }

        double RollEnd => Math.Min(0, -(PrompterText.ActualHeight - _settings.PrompterSize * 1.4)); // the last line stays readable

        void RollTo(double y)
        {
            _rollY = Math.Clamp(y, RollEnd, 0);
            PrompterShift.Y = _rollY + 18; // the first line starts just under the camera, inside the clear part
        }

        void SetPace(int v) { _settings.PrompterSpeed = Math.Clamp(v, 10, 150); _settings.Save(); }

        void SetLetters(int v)
        {
            // Keep your place in the text when the letters change size.
            double at = PrompterText.ActualHeight > 0 ? _rollY / PrompterText.ActualHeight : 0;
            _settings.PrompterSize = Math.Clamp(v, 16, 44);
            PrompterText.FontSize = _settings.PrompterSize;
            PrompterText.LineHeight = Math.Round(_settings.PrompterSize * 1.35);
            PrompterText.UpdateLayout();
            RollTo(at * PrompterText.ActualHeight);
            _settings.Save();
        }

        void SetHideFromCapture(bool on)
        {
            if (_hwnd != IntPtr.Zero && !Native.HideFromCapture(_hwnd, on)) on = false; // Windows is too old for it
            if (_pane != null) Native.HideFromCapture(_pane.Handle, on);
            _settings.HideFromCapture = on;
            _settings.Save();
        }

        void ShowHideButton()
        {
            bool on = _settings.HideFromCapture;
            BtnPrHide.Content = on ? "Hidden when sharing" : "Seen when sharing";
            BtnPrHide.Foreground = on ? Tones.Of("Green") : Tones.Of("Text");
        }
    }
}
