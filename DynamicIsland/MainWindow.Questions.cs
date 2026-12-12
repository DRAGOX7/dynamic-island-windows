using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>Claude asks you to choose something, and you answer on the island instead of going to its window.</summary>
    public partial class MainWindow
    {
        const double QuestionWidth = 520;
        /// <summary>The title line, the box for your own answer, the buttons and the space around them.</summary>
        const double QuestionFrame = 126;
        readonly List<AgentQuestion> _questions = new();
        AgentQuestion _questionShown;
        readonly Dictionary<string, string> _answers = new();
        readonly HashSet<string> _ticked = new();
        int _questionAt;
        double _questionHeight = 200;
        DateTime _questionArmedAt;

        void InitQuestions()
        {
            _agents.QuestionAsked += q =>
            {
                if (_hiddenForFullscreen || _prompting) { q.Release(); return; } // Claude asks in its own window
                _questions.Add(q);
                ShowNextQuestion();
            };
            _agents.QuestionGone += q => { _questions.Remove(q); ShowNextQuestion(); };
            BtnQLater.Click += (_, _) => _questionShown?.Release();
            BtnQBack.Click += (_, _) => { _questionAt--; ShowQuestion(); };
            BtnQSend.Click += (_, _) => SendOwnOrTicked();
            WireField(QOwn, QOwnBox, QOwnHint, SendOwnOrTicked);
            QOwn.TextChanged += (_, _) => UpdateQuestionButtons();
            QuestionPanel.MouseMove += (_, _) => _questionShown?.StillReading();
            QOwn.PreviewKeyDown += (_, _) => _questionShown?.StillReading();
        }

        AgentQuestion.Item Asked => _questionShown.Items[_questionAt];
        bool QuestionReady => _questionShown != null && DateTime.Now >= _questionArmedAt;

        void ShowNextQuestion()
        {
            var next = _questions.FirstOrDefault();
            if (next == _questionShown) return;
            if (_typing && _typingBox == QOwn) ExitTypingMode();
            _questionShown = next;
            _answers.Clear();
            _questionAt = 0;
            QOwn.Text = "";
            if (next != null) ShowQuestion(fresh: true);
            UpdateMode();
            if (_expanded && _tabPanel == AgentsTab) RenderAgents();
        }

        void ShowQuestion(bool fresh = false)
        {
            var q = Asked;
            QTitle.Text = _questionShown.Session.Agent + " asks";
            QProject.Text = string.IsNullOrEmpty(_questionShown.Session.Project) ? "" : "  " + _questionShown.Session.Project;
            QCount.Text = _questionShown.Items.Count > 1 ? $"{_questionAt + 1} of {_questionShown.Items.Count}" : "";
            QText.Text = AgentService.Reveal(q.Text);
            QText.FlowDirection = Reading(q.Text);
            BtnQLater.Content = "Answer in " + _questionShown.Session.Agent;
            BtnQBack.Visibility = _questionAt > 0 ? Visibility.Visible : Visibility.Collapsed;
            QOwn.Text = "";
            _ticked.Clear();
            QOptions.Children.Clear();
            foreach (var o in q.Options) QOptions.Children.Add(OptionRow(o.Label, o.Detail, q.Many));
            // It can appear under a pointer that is already clicking. Wait a moment before a click counts.
            _questionArmedAt = DateTime.Now.AddMilliseconds(fresh ? 700 : 250);
            UpdateQuestionButtons();
            QScroll.ScrollToTop();

            // Only the question and its choices vary in height. Asking the whole panel could return what it measured last time.
            QContent.InvalidateMeasure();
            QContent.Measure(new Size(QuestionWidth - 40, double.PositiveInfinity));
            _questionHeight = Math.Clamp(Math.Ceiling(QContent.DesiredSize.Height) + QuestionFrame, 140, 430);
            if (_mode == Mode.Question) ApplyMode(Mode.Question, force: true);
        }

        static FlowDirection Reading(string s) => IsRtl(s) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

        FrameworkElement OptionRow(string label, string detail, bool many)
        {
            Brush Res(string key) => (Brush)FindResource(key);
            Brush rest = Frozen("#1C1C1E"), over = Frozen("#2C2C2E"), chosen = Frozen("#26323F");
            static Brush Frozen(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, FlowDirection = Reading(label) };
            text.Children.Add(new TextBlock { Text = AgentService.Reveal(label), FontSize = 13, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            if (detail.Length > 0)
                text.Children.Add(new TextBlock
                {
                    Text = AgentService.Reveal(detail), FontSize = 11.5, Foreground = Res("Secondary"), TextWrapping = TextWrapping.Wrap,
                    LineHeight = 16, MaxHeight = 33, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0),
                });
            var line = new DockPanel();
            TextBlock tick = null;
            if (many)
            {
                tick = new TextBlock { FontFamily = (FontFamily)FindResource("Icons"), FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 11, 0), Text = "", Foreground = Res("Secondary") };
                DockPanel.SetDock(tick, Dock.Left);
                line.Children.Add(tick);
            }
            line.Children.Add(text);
            var row = new Border
            {
                Background = rest, CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 7, 12, 8), Margin = new Thickness(0, 0, 0, 6),
                Child = line, Cursor = Cursors.Hand, Tag = label, ToolTip = detail.Length > 150 ? AgentService.Reveal(detail) : null,
            };
            row.MouseEnter += (_, _) => row.Background = over;
            row.MouseLeave += (_, _) => row.Background = _ticked.Contains(label) ? chosen : rest;
            row.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                if (!QuestionReady) return;
                if (!many) { Answer(label); return; }
                if (!_ticked.Remove(label)) _ticked.Add(label);
                bool on = _ticked.Contains(label);
                tick.Text = on ? "" : "";
                tick.Foreground = Res(on ? "Accent" : "Secondary");
                row.Background = on ? chosen : rest;
                UpdateQuestionButtons();
            };
            return row;
        }

        void UpdateQuestionButtons()
        {
            if (_questionShown == null) return;
            BtnQSend.Content = _questionAt == _questionShown.Items.Count - 1 ? "Send" : "Next";
            BtnQSend.IsEnabled = QOwn.Text.Trim().Length > 0 || _ticked.Count > 0;
            BtnQSend.Visibility = Asked.Many || BtnQSend.IsEnabled ? Visibility.Visible : Visibility.Hidden;
        }

        void SendOwnOrTicked()
        {
            if (!QuestionReady) return;
            var parts = Asked.Options.Select(o => o.Label).Where(_ticked.Contains).ToList(); // in the order Claude listed them
            if (QOwn.Text.Trim() is { Length: > 0 } own) parts.Add(own);
            if (parts.Count > 0) Answer(string.Join(", ", parts));
        }

        void Answer(string answer)
        {
            _answers[Asked.Text] = answer;
            if (_questionAt < _questionShown.Items.Count - 1) { _questionAt++; ShowQuestion(); return; }
            _questionShown.Answer(_answers);
        }
    }
}
