using System;
using System.Windows.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        AgentService _agents;
        AgentSession _agentDone;
        int _agentListTick;

        void InitAgents()
        {
            _agents = new AgentService(Dispatcher);
            _agents.Changed += OnAgentsChanged;
            _agents.TurnFinished += s =>
            {
                // A quick one-line answer doesn't need a ping; a real task does.
                if (_expanded || (s.TurnEnd - s.TurnStart) < TimeSpan.FromSeconds(4)) return;
                _agentDone = s;
                ShowTransient(Mode.AgentDone, 4.5);
            };
            _agents.Start();
            BtnConnectClaude.Click += (_, _) => ToggleClaudeConnection();
            UpdateConnectUi(null);
        }

        void OnAgentsChanged()
        {
            NoticeAgentWaiting();
            UpdateMode();
            if (_mode == Mode.Agent)
            {
                ApplyMode(Mode.Agent, force: true); // width follows the state (working vs needs you): a little pop
                UpdateAgentCompact();
            }
            if (_expanded && _tabPanel == AgentsTab) RenderAgents();
        }

        void TickAgents()
        {
            if (_tickCount % 25 == 0) _agents.Prune();
            if (_mode is Mode.Agent or Mode.AgentDone) UpdateAgentCompact();
            if (_expanded && _tabPanel == AgentsTab && ++_agentListTick % 5 == 0)
            {
                if (_agentsStale) RenderAgents();
                foreach (var (s, time) in _agentTimes) time.Text = AgentTimeText(s);
            }
        }

        double AgentWidth(bool floating)
        {
            if (_mode == Mode.AgentDone || _transient == Mode.AgentDone) return floating ? 360 : 380;
            bool waiting = _agents?.Primary?.State == AgentState.Waiting;
            return (floating ? 400 : 420) + (waiting ? 24 : 0);
        }

        void UpdateAgentCompact()
        {
            bool done = _mode == Mode.AgentDone;
            var s = done ? _agentDone : _agents.Primary;
            if (s == null) return;
            bool waiting = !done && s.State == AgentState.Waiting;

            AgentCheck.Visibility = done ? Visibility.Visible : Visibility.Collapsed;
            AgentDot.Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
            AgentSpark.Visibility = !done && !waiting ? Visibility.Visible : Visibility.Collapsed;

            string name = string.IsNullOrEmpty(s.Project) ? s.Agent : s.Project;
            AgentProj.Text = name;
            AgentAct.Text = done ? "  Done" : "  " + (string.IsNullOrEmpty(s.Activity) ? "Working…" : s.Activity);
            AgentTime.Text = waiting ? "Needs you" : Fmt(s.Elapsed);
            AgentTime.Foreground = (Brush)FindResource(done ? "Green" : "Orange");

            int n = _agents.ActiveCount;
            AgentCountBadge.Visibility = !done && n > 1 ? Visibility.Visible : Visibility.Collapsed;
            AgentCount.Text = n.ToString();

            SetAgentMotion(spin: !done && !waiting, pulse: waiting);
        }

        bool _spinning, _pulsing;
        DispatcherTimer _agentMotion;

        /// <summary>
        /// Ten small steps a second from a plain timer. An endless WPF animation keeps the whole drawing clock running
        /// between its frames, which cost three times as much for something that can go on for an hour.
        /// </summary>
        void SetAgentMotion(bool spin, bool pulse)
        {
            bool rest = ReducedMotion || Thin(_mode);
            spin &= !rest; pulse &= !rest;
            if (spin == _spinning && pulse == _pulsing) return;
            _spinning = spin; _pulsing = pulse;
            if (!spin) AgentSpin.Angle = 0;
            if (!pulse) AgentDot.Opacity = 1;
            if (_agentMotion == null)
            {
                _agentMotion = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(100) };
                _agentMotion.Tick += (_, _) =>
                {
                    if (_spinning) AgentSpin.Angle = (AgentSpin.Angle + 15) % 360;
                    if (_pulsing) AgentDot.Opacity = 0.675 + 0.325 * Math.Cos(_clock.Elapsed.TotalSeconds * Math.PI / 0.8);
                };
            }
            if (spin || pulse) _agentMotion.Start(); else _agentMotion.Stop();
        }

        void StopAgentMotion() => SetAgentMotion(false, false);

        // ------------------------------------------------------------------ expanded list

        readonly System.Collections.Generic.List<(AgentSession, TextBlock)> _agentTimes = new();
        bool _agentsStale;

        static string AgentTimeText(AgentSession s) => s.State == AgentState.Idle ? "" : Fmt(s.Elapsed);

        void RenderAgents()
        {
            // Rebuilding a row in the middle of a click would swallow the click, so wait for the release.
            _agentsStale = AgentsList.IsMouseOver && System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed;
            if (_agentsStale) return;
            _agentTimes.Clear();
            AgentsList.Children.Clear();
            var sessions = _agents.Sessions;
            AgentsEmpty.Visibility = sessions.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            foreach (var s in sessions) AgentsList.Children.Add(MakeAgentRow(s));
        }

        FrameworkElement MakeAgentRow(AgentSession s)
        {
            FrameworkElement status = s.State switch
            {
                AgentState.Working => new TextBlock { Text = "✳", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 15, Foreground = (Brush)FindResource("Orange") },
                AgentState.Waiting => new Ellipse { Width = 10, Height = 10, Fill = (Brush)FindResource("Orange") },
                AgentState.Done => new Border
                {
                    Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = (Brush)FindResource("Green"),
                    Child = new TextBlock { Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 9, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                },
                _ => new Ellipse { Width = 8, Height = 8, Fill = (Brush)FindResource("Tertiary") },
            };
            status.HorizontalAlignment = HorizontalAlignment.Left;
            status.VerticalAlignment = VerticalAlignment.Top;
            status.Margin = new Thickness(2, 3, 0, 0);

            var title = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis };
            title.Inlines.Add(new System.Windows.Documents.Run(string.IsNullOrEmpty(s.Project) ? "Session" : s.Project) { FontWeight = FontWeights.SemiBold });
            title.Inlines.Add(new System.Windows.Documents.Run("  " + s.Agent) { Foreground = (Brush)FindResource("Secondary"), FontSize = 11.5 });

            string stateText = s.State switch
            {
                AgentState.Waiting => "Needs you · " + s.Activity,
                AgentState.Idle => s.Activity,
                _ => s.Activity,
            };
            var activity = new TextBlock
            {
                Text = stateText, FontSize = 11.5, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0),
                Foreground = s.State == AgentState.Waiting ? (Brush)FindResource("Orange") : (Brush)FindResource("Secondary"),
            };
            var body = new StackPanel();
            body.Children.Add(title);
            body.Children.Add(activity);
            if (!string.IsNullOrEmpty(s.Prompt))
                body.Children.Add(new TextBlock
                {
                    Text = "“" + s.Prompt + "”", FontSize = 11, FontStyle = FontStyles.Italic, Margin = new Thickness(0, 2, 0, 0),
                    Foreground = (Brush)FindResource("Tertiary"), TextTrimming = TextTrimming.CharacterEllipsis,
                });

            var time = new TextBlock
            {
                Text = AgentTimeText(s), FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = s.State == AgentState.Done ? (Brush)FindResource("Green") : s.State == AgentState.Idle ? (Brush)FindResource("Secondary") : (Brush)FindResource("Orange"),
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 1, 0, 0),
            };
            _agentTimes.Add((s, time));
            time.SetValue(System.Windows.Documents.Typography.NumeralAlignmentProperty, FontNumeralAlignment.Tabular);

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.Children.Add(status);
            Grid.SetColumn(body, 1); grid.Children.Add(body);
            Grid.SetColumn(time, 2); grid.Children.Add(time);
            if (s.State != AgentState.Working) // also "Needs you": its terminal may be long gone
            {
                var clear = new Button
                {
                    Style = (Style)FindResource("IconButton"), Width = 22, Height = 22, FontSize = 9, Content = "",
                    Foreground = (Brush)FindResource("Secondary"), VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(6, -2, -4, 0), ToolTip = "Clear",
                };
                var session = s;
                clear.Click += (_, _) => _agents.Clear(session);
                Grid.SetColumn(clear, 3); grid.Children.Add(clear);
            }

            if (HasAsk(s))
            {
                var review = new Button { Style = (Style)FindResource("PillButton"), Height = 24, FontSize = 11.5, Background = (Brush)FindResource("Orange"), Foreground = Brushes.Black, Content = "Review", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(10, 0, 0, 0), ToolTip = "See what it wants to do, then allow or deny it" };
                review.Click += (_, _) => Collapse(); // the closed island shows the question
                time.Visibility = Visibility.Collapsed;
                Grid.SetColumn(review, 2); grid.Children.Add(review);
            }

            return new Border
            {
                Background = s.State == AgentState.Waiting ? new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0x9F, 0x0A)) : (Brush)new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x16)),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6), Child = grid,
            };
        }

        // ------------------------------------------------------------------ Claude Code connection

        void ToggleClaudeConnection()
        {
            string err = ClaudeHooks.IsInstalled() ? ClaudeHooks.Uninstall() : ClaudeHooks.Install();
            UpdateConnectUi(err);
        }

        void UpdateConnectUi(string error)
        {
            bool on = ClaudeHooks.IsInstalled();
            BtnConnectClaude.Content = on ? "Disconnect Claude Code" : "Connect Claude Code";
            bool ask = on && ClaudeHooks.ApprovalsInstalled();
            BtnApprovals.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            BtnApprovals.Content = ask ? "Allow / Deny here: On" : "Allow / Deny here: Off";
            BtnApprovals.Foreground = (Brush)FindResource(ask ? "Green" : "Secondary");
            BtnConnectClaude.Foreground = on ? (Brush)FindResource("Secondary") : (Brush)FindResource("Orange");
            if (error != null) AgentsHint.Text = "Couldn't update Claude Code settings: " + error;
            else if (!_agents.Listening) AgentsHint.Text = $"Port {AgentService.Port} is in use by another program, so agents can't report here.";
            else if (on) AgentsHint.Text = "Connected. Start a new Claude Code session and it will show up here and on the island.";
            else AgentsHint.Text = "Connect Claude Code to see what your agents are doing, when they finish, and when they need you. " +
                                   $"Other tools can POST JSON to {AgentService.Endpoint("<name>")}.";
        }
    }
}
