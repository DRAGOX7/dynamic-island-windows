using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DynamicIsland.Animation;
using DynamicIsland.Interop;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The island. One transparent, click-through, always-on-top window at the top of the primary
    /// screen; the black shape inside it morphs between states with interruptible springs.
    /// This file holds the shell: window setup, state machine, springs, shape and transitions.
    /// Feature code lives in the other MainWindow.*.cs partials.
    /// </summary>
    public partial class MainWindow : Window
    {
        // The window only needs its full height while expanded; compact states fit in a short strip,
        // which keeps every repaint (bars run at 30 fps while music plays) about 2.5× cheaper.
        const double WinW = 880, WinH = 320, CompactH = 126;
        TrayIcon _tray;

        enum Mode { Idle, Music, NowPlaying, Timer, Agent, AgentDone, Hud, Charging, Download, Notice, Message, Alert, Approve, Question, Prompter, Expanded, Job }

        /// <summary>States that ask you something. They stay put: hovering or clicking beside a button does not open the island.</summary>
        bool Asking => _mode is Mode.Message or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter || (_mode == Mode.Notice && _noticeHasActions);

        /// <summary>Window height for a state: the island, its shadow and some room to bounce.</summary>
        double HeightFor(Mode m) => m is Mode.Expanded or Mode.Approve or Mode.Question or Mode.Prompter ? Math.Max(WinH, SizeFor(m).h + 92) : Hangs(m) ? HangHeight : Titled && m == Mode.Message ? CompactH + MessageBarHeight : CompactH;

        readonly Settings _settings;
        readonly Spring _w = new(184, 0.05), _h = new(30, 0.05), _r = new(12, 0.02), _ear = new(7, 0.02), _top = new(0, 0.05);
        readonly Stopwatch _clock = Stopwatch.StartNew();
        double _lastFrame = -1;
        TimeSpan _lastRenderTime;
        bool _rendering;

        Mode _mode = (Mode)(-1);
        Mode? _transient;
        DateTime _transientUntil;
        bool _expanded, _openedByShortcut, _hiddenForFullscreen, _dragOut, _shuttingDown;
        FrameworkElement _panel;
        FrameworkElement _tabPanel;

        readonly DispatcherTimer _tick, _hoverOpen, _hoverClose;
        IntPtr _hwnd;
        int _tickCount;

        bool Floating => _settings.Floating;
        /// <summary>0 lively springs, 1 smooth, 2 still. Static because drawing helpers without a window ask for it too.</summary>
        static int _motion;
        static bool ReducedMotion => _motion == 2 || !SystemParameters.ClientAreaAnimation;
        double IslandTop => Floating ? 8 : 0;

        public MainWindow(Settings settings)
        {
            _settings = settings;
            _motion = settings.Motion;
            Tones.Use(_settings.Look); // before anything asks for a colour
            InitializeComponent();
            PlaceWindow();

            _tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) };
            _tick.Tick += OnTick;

            _hoverOpen = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(settings.HoverDelay) };
            _hoverOpen.Tick += (_, _) => { _hoverOpen.Stop(); if (Root.IsMouseOver && !_expanded && !Asking && PointingOpens(Bubble.IsMouseOver)) Expand(Bubble.IsMouseOver ? _bubbleTab : null); };
            _hoverClose = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(settings.CloseDelay) };
            _hoverClose.Tick += (_, _) => { if (!InkHolds) CloseIfLeft(); }; // held by the ink: it asks again a moment later

            Root.MouseEnter += (_, _) =>
            {
                App.Trace($"MouseEnter mode={_mode} expanded={_expanded}");
                _hoverClose.Stop();
                _openedByShortcut = false;
                ForgetSwap();
                if (!_expanded && _settings.HoverToOpen && !Asking) _hoverOpen.Start();
            };
            Root.MouseLeave += (_, _) =>
            {
                _hoverOpen.Stop();
                ForgetSwap();
                if (_expanded && !_openedByShortcut) _hoverClose.Start();
            };
            Root.MouseLeftButtonUp += (_, e) =>
            {
                if (!_expanded && _mode is not (Mode.Message or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter)) { Expand(Bubble.IsMouseOver ? _bubbleTab : null); e.Handled = true; }
            };

            SourceInitialized += OnSourceInitialized;
            Loaded += OnLoaded;
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (_, _) => Dispatcher.BeginInvoke(PlaceWindow);
        }

        double _screenWidth;

        void PlaceWindow()
        {
            Width = WinW;
            Height = HeightFor(_mode);
            var screen = _hwnd == IntPtr.Zero ? null : ChosenScreen();
            _screenWidth = screen == null ? SystemParameters.PrimaryScreenWidth : (screen.Area.Right - screen.Area.Left) / screen.Scale;
            if (IsLoaded) { LayoutWidgets(); ResizeExpanded(); } // a narrower display has room for fewer of them
            if (screen == null || screen.Primary)
            {
                Left = (SystemParameters.PrimaryScreenWidth - WinW) / 2;
                Top = 0;
                return;
            }
            // Other displays can have their own scaling, so place it in real pixels.
            Native.MoveTo(_hwnd, screen.Area.Left + (int)((screen.Area.Right - screen.Area.Left - WinW * screen.Scale) / 2), screen.Area.Top);
        }

        /// <summary>The display picked in Settings, or the main one while that is unplugged.</summary>
        Native.Screen ChosenScreen()
        {
            var all = Native.Screens();
            return all.FirstOrDefault(s => s.Id == _settings.Display) ?? all.FirstOrDefault(s => s.Primary);
        }

        void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.MakeOverlay(_hwnd);
            var src = HwndSource.FromHwnd(_hwnd);
            src.AddHook(WndProc);
            Native.AddClipboardFormatListener(_hwnd);
            if (_settings.HideFromCapture) Native.HideFromCapture(_hwnd, true);
            PlaceWindow();
            if (GlassOn) { _clothPainted = default; ApplyLook(); } // the live glass needs the window first

            _tray = new TrayIcon(_hwnd, "Dynamic Island");
            _tray.AddItem(1, "Open island");
            _tray.AddItem(4, "Search");
            _tray.AddItem(2, "Settings");
            _tray.AddSeparator();
            _tray.AddItem(3, "Quit Dynamic Island");
            _tray.LeftClick += ToggleFromShortcut;
            _tray.Command += id =>
            {
                if (id == 1) ToggleFromShortcut();
                else if (id == 4) OpenSearch();
                else if (id == 2) OpenSettings();
                else if (id == 3) Dispatcher.BeginInvoke(() => ((App)Application.Current).Quit());
            };
        }

        internal void LetPopupsBack() => WindowsPopups.Apply(_settings, running: false);

        internal void OpenFromOutside() { if (!_expanded) ToggleFromShortcut(); }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            InitTabs();
            InitSuit(); // first: the others pick up its greys
            InitActions(); // before the parts that offer them
            InitMusic();
            InitTray();
            InitTimer();
            InitSystem();
            InitWidgets();
            InitSettings();
            InitAgents();
            InitTranslate();
            InitNotes();
            InitReminders();
            InitControls();
            InitFileActions();
            InitLive();
            InitJobs();
            InitBubble();
            InitMessages();
            InitSearch();
            InitMeetings();
            InitDeadlines();
            InitCustomise();
            InitPrompter();
            InitGhost();

            // Dev hooks for screenshot testing without touching the mouse.
            switch (Environment.GetEnvironmentVariable("DI_START_TAB"))
            {
                case "agents": SelectTab(AgentsTab); break;
                case "translate": SelectTab(TranslateTab); break;
                case "notifications": SelectTab(MessagesTab); break;
                case "settings": SelectTab(SettingsTab); break;
            }
            if (Environment.GetEnvironmentVariable("DI_TEST_TRANSLATE") is { Length: > 0 } sample) TrInput.Text = sample;

            var (w, h) = SizeFor(Mode.Idle);
            _w.Snap(w); _h.Snap(h); _r.Snap(RadiusFor(Mode.Idle, h)); _ear.Snap(Floating ? 0 : 7); _top.Snap(IslandTop);
            ApplyLayoutForStyle();
            UpdateMode();
            UpdateShape();
            _tick.Start();
            // Entrance: drop in from above.
            _h.Snap(0); _w.Snap(w * 0.6);
            ApplyMode(Mode.Idle, force: true);
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (_tray != null && _tray.HandleMessage(msg, lParam)) { handled = true; return IntPtr.Zero; }
            if (_appBar != null && _appBar.HandleMessage(msg, wParam)) { handled = true; return IntPtr.Zero; }
            switch (msg)
            {
                case Native.WM_MOUSEACTIVATE:
                    if (_typing) break; // typing in Translate: behave like a normal window
                    handled = true;
                    return new IntPtr(Native.MA_NOACTIVATE);
                case Native.WM_HOTKEY:
                    App.Trace("WM_HOTKEY");
                    if (wParam.ToInt32() is > TabHotkeys and <= TabHotkeys + 10 and var id) SelectTabByNumber(id - TabHotkeys);
                    else RunHotkey(wParam.ToInt32());
                    handled = true;
                    break;
                case Native.WM_CLIPBOARDUPDATE:
                    OnClipboardChanged();
                    break;
                case Native.WM_POWERBROADCAST:
                    Dispatcher.BeginInvoke(_battery.Poll);
                    break;
                case Native.WM_DISPLAYCHANGE:
                case Native.WM_DPICHANGED:
                    Dispatcher.BeginInvoke(PlaceWindow);
                    Dispatcher.BeginInvoke(ApplyReserveSetting);
                    break;
            }
            return IntPtr.Zero;
        }

        public void Shutdown()
        {
            WindowsPopups.Apply(_settings, running: false); // pop-ups come back with nobody else here to show them
            _phone?.Dispose();
            _shuttingDown = true;
            _tick.Stop();
            _ghostPoll?.Stop();
            FlushNotes();
            SetTabHotkeys(false);
            foreach (var a in _asks.ToArray()) a.Release(); // let Claude Code ask by itself
            ReleaseAppBar(); // give the screen strip back to other windows
            RegisterHotkeys(false);
            try { Native.RemoveClipboardFormatListener(_hwnd); } catch { }
            _tray?.Dispose();
            _tray = null;
            _pane?.Dispose();
            _pane = null;
            ShutdownServices();
            Close();
        }

        // ------------------------------------------------------------------ state machine

        (double w, double h) SizeFor(Mode m) => Thin(m) ? (LineWidth, LineHeight) : FullSize(m);

        (double w, double h) FullSize(Mode m)
        {
            if (m == Mode.Expanded) return ExpandedSize;
            var (w, h) = NormalSize(m);
            if (m is Mode.Message or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter) return (w, h);
            return _settings.ClosedSize switch { 0 => (w * 0.9, h - 4), 2 => (w * 1.12, h + 6), _ => (w, h) };
        }

        const double PageWidth = 640, PageHeight = 228;

        /// <summary>Some pages need more room than others.</summary>
        (double w, double h) ExpandedSize =>
            _tabPanel == SettingsTab ? (700, 400)
            : _tabPanel == SearchTab ? (SearchWidth, SearchHeight + (SearchNothing.Visibility == Visibility.Visible ? 26 : 0))
            : _tabPanel == WidgetsTab ? (WidgetsWidth, _mirrorLarge ? 400 : _arranging ? EditHeight : 228)
            : _tabPanel == MessagesTab ? (PageWidth, FeedHeight)
            : _tabPanel == ControlsTab ? (PageWidth, 228 + 52 * Math.Max(0, TileRows - 2))
            : (PageWidth, PageHeight);

        (double w, double h) NormalSize(Mode m) => (m, Floating) switch
        {
            (Mode.Idle, _) when _settings.IdleShows == "event" && IdleText.Text.Length > 0 => (300, Floating ? 36 : 30),
            (Mode.Idle, _) when _settings.IdleShows == "prayer" && IdleText.Text.Length > 0 => (210, Floating ? 36 : 30),
            (Mode.Idle, false) => (184, 30),
            (Mode.Idle, true) => (126, 36),
            (Mode.Music, false) => (ShowsPillLyrics ? 440 : 292, 30),
            (Mode.Music, true) => (ShowsPillLyrics ? 420 : 236, 36),
            (Mode.Notice, _) when _noticeSmall => (SmallNoticeWidth, Floating ? 38 : 32),
            (Mode.Notice or Mode.Download or Mode.Job, false) => (400, 34),
            (Mode.Notice or Mode.Download or Mode.Job, true) => (380, 38),
            (Mode.Message, _) => (MessageWidth, (_messageTall ? 76 : 60) + (Titled ? MessageBarHeight : 0)),
            (Mode.Approve, _) => (460, 178),
            (Mode.Question, _) => (QuestionWidth, _questionHeight),
            (Mode.NowPlaying, false) => (410, 32),
            (Mode.NowPlaying, true) => (380, 38),
            (Mode.Timer, false) => (262, 30),
            (Mode.Timer, true) => (224, 36),
            (Mode.Hud, false) => (350, 32),
            (Mode.Hud, true) => (330, 38),
            (Mode.Charging, false) => (330, 32),
            (Mode.Charging, true) => (312, 38),
            (Mode.Alert, _) => (_reminding != null ? 500 : 400, 84),
            (Mode.Agent or Mode.AgentDone, _) => (AgentWidth(Floating), Floating ? 38 : 32),
            (Mode.Prompter, _) => (620, 176),
            _ => (184, 30),
        };

        double RadiusFor(Mode m, double h)
        {
            if (Thin(m)) return h / 2;
            if (WindowOn) return 0;
            if (StickerOn) return m is Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter ? 18 : 13;
            if (RetroOn) return m is Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter ? 15 : 10;
            if (Floating) return m == Mode.Expanded ? 42 : m == Mode.Message ? 30 : m is Mode.Approve or Mode.Question or Mode.Prompter ? 34 : h / 2;
            return m switch
            {
                Mode.Expanded => 30,
                Mode.Message => 26,
                Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter => 28,
                _ => h / 2 - 1,
            };
        }

        FrameworkElement PanelFor(Mode m) => Thin(m) ? LinePanel : m switch
        {
            Mode.Music => MusicPanel,
            Mode.NowPlaying => NowPlayingPanel,
            Mode.Timer => TimerPanel,
            Mode.Hud => HudPanel,
            Mode.Charging => ChargingPanel,
            Mode.Alert => AlertPanel,
            Mode.Message => MessagePanel,
            Mode.Approve => ApprovePanel,
            Mode.Question => QuestionPanel,
            Mode.Prompter => PrompterPanel,
            Mode.Notice or Mode.Download or Mode.Job => NoticePanel,
            Mode.Agent or Mode.AgentDone => AgentPanel,
            Mode.Expanded => ExpandedPanel,
            _ => IdlePanel,
        };

        /// <summary>Picks what the island should show right now, by priority.</summary>
        void UpdateMode()
        {
            if (_shuttingDown) return;
            Mode m;
            if (_transient == Mode.Alert) m = Mode.Alert;
            else if (_prompting) m = Mode.Prompter;
            else if (_expanded) m = Mode.Expanded;
            else if (_askShown != null) m = Mode.Approve;
            else if (_questionShown != null) m = Mode.Question;
            else if (_transient is Mode t && DateTime.Now < _transientUntil) m = t;
            else
            {
                _transient = null;
                if (InFront() is { } front) m = front;
                else if (_timer.AnyActive) m = Mode.Timer;
                else if (_agents != null && _agents.ActiveCount > 0) m = Mode.Agent;
                else if (ShowMusicCompact()) m = Mode.Music;
                else if (JobOn) m = Mode.Job;
                else if (_downloads?.Current != null) m = Mode.Download;
                else m = Mode.Idle;
            }
            ApplyMode(m);
            UpdateSuit();
            UpdateBubble();
        }

        void ShowTransient(Mode m, double seconds)
        {
            if ((_expanded || _prompting) && m != Mode.Alert) return;
            _transient = m;
            _transientUntil = DateTime.Now.AddSeconds(seconds);
            UpdateMode();
        }

        void ClearAlert()
        {
            if (_transient == Mode.Alert) _transient = null;
            UpdateMode();
        }

        void ApplyMode(Mode m, bool force = false)
        {
            if (m == _mode && !force) return;
            // Spark: opening, closing and a message coming all send a jolt round the edge.
            bool big = m is Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question;
            if (m != _mode && EdgeLives && (big || _mode == Mode.Expanded)) Dispatcher.BeginInvoke(DispatcherPriority.Render, () => Jolt(null, big ? 4 : 2));
            // Colony: a message waits for the thrown blade to strike before it opens.
            if (!ColonyModeChange(_mode, m)) return;
            if (GlassOn) GlassModeChange(_mode, m);
            if (PixelOn) PixelModeChange(_mode, m);
            if (NeonOn) NeonModeChange(_mode, m);
            if (DoodleOn) DoodleModeChange(_mode, m);
            _mode = m;
            var (w, h) = SizeFor(m);
            double r = RadiusFor(m, h);
            double ear = Floating || Thin(m) || Titled ? 0 : m is Mode.Expanded or Mode.Alert or Mode.Approve or Mode.Question or Mode.Prompter ? 14 : m == Mode.Message ? 10 : 7;
            bool hang = Hangs(m);
            if (hang)
            {
                // The closed island stays as it was, and the message comes down from it.
                var (iw, ih) = FullSize(_panel == MusicPanel || _kept == MusicPanel ? Mode.Music : Mode.Idle);
                SpringTo(iw, ih, Floating ? ih / 2 : ih / 2 - 1, Floating ? 0 : 7);
                SetHang(true, w, h, ih);
            }
            else
            {
                SpringTo(w, h, r, ear);
                SetHang(false, 0, 0, 0);
            }
            _top.Target = !Floating ? 0 : Thin(m) ? LineTop : IslandTop;

            var panel = PanelFor(m);
            panel.Width = w; panel.Height = h;
            ShowPanel(panel);
            OnModeEntered(m);
            UpdateSuit();
            OnLineMaybeChanged();
            StartRendering();
        }

        void SpringTo(double w, double h, double r, double ear)
        {
            // Growing gets a little bounce (it "pops" like the iPhone island); shrinking settles without overshoot.
            bool grow = w * h > _w.Target * _h.Target + 1;
            double response = ReducedMotion ? 0.25 : grow ? 0.46 : 0.42;
            double damping = ReducedMotion || _motion == 1 ? 1.0 : grow ? 0.74 : 0.92;
            foreach (var s in new[] { _w, _h, _r, _ear, _top }) s.Configure(response, damping);
            _w.Target = w; _h.Target = h; _r.Target = r; _ear.Target = ear;
            if (Height < HeightFor(_mode)) Height = HeightFor(_mode); // grow the window before the shape needs the room
        }

        /// <summary>The open island changes size when the page it shows needs more or less room.</summary>
        void ResizeExpanded()
        {
            // The tabs stay where they are when a page grows sideways, so the next one you aim for hasn't moved.
            HeaderBar.MaxWidth = _tabPanel == WidgetsTab ? PageWidth - 40 : double.PositiveInfinity;
            if (_mode != Mode.Expanded) return;
            var (w, h) = ExpandedSize;
            if (Math.Abs(_w.Target - w) < 0.5 && Math.Abs(_h.Target - h) < 0.5) return;
            SpringTo(w, h, _r.Target, _ear.Target);
            ExpandedPanel.Width = w; ExpandedPanel.Height = h;
            StartRendering();
        }

        void OnModeEntered(Mode m)
        {
            UpdateCaptureState();
            if (m == Mode.Download) UpdateDownload();
            if (m == Mode.Job) UpdateJob();
            if (m == Mode.Expanded) OnExpandedShown();
            if (m is Mode.Agent or Mode.AgentDone) UpdateAgentCompact();
            else StopAgentMotion();
        }

        // ------------------------------------------------------------------ open / close

        public void Expand(FrameworkElement tab = null)
        {
            if (_shuttingDown) return;
            StopPrompter();
            _hoverOpen.Stop();
            // Settings is a place you go to, not one to come back to: reopen on the page you were using.
            if (tab == null && !_expanded && _tabPanel == SettingsTab) tab = _tabBeforeSettings ?? HomeTab;
            if (tab == null && !_expanded && _tabPanel == SearchTab) tab = _tabBeforeSearch ?? HomeTab;
            if (tab != null) SelectTab(tab);
            if (_expanded) return;
            _expanded = true;
            if (_transient != Mode.Alert) _transient = null;
            SetTabHotkeys(_openedByShortcut);
            UpdateMode();
        }

        void CloseIfLeft()
        {
            _hoverClose.Stop();
            if (!Root.IsMouseOver && !_dragOut && !_typing && !Editing && !_dialogOpen && !AnySliderDragging()) Collapse();
        }

        public void Collapse()
        {
            if (!_expanded) return;
            _expanded = false;
            _openedByShortcut = false;
            SetTabHotkeys(false);
            ExitTypingMode();
            OnExpandedHidden();
            UpdateMode();
        }

        public void ToggleFromShortcut()
        {
            App.Trace($"Shortcut expanded={_expanded} hidden={_hiddenForFullscreen}");
            if (_prompting) { StopPrompter(); return; }
            if (_expanded) { Collapse(); return; }
            _openedByShortcut = true;
            if (_hiddenForFullscreen) RevealOverFullscreen();
            Expand();
            // Opened from the keyboard onto Translate: you probably want to type right away.
            if (_tabPanel == TranslateTab) EnterTypingMode(TrInput, TrInputBox);
            else if (_tabPanel == NotesTab) EnterTypingMode(TodoInput, TodoBox);
        }

        /// <summary>The shortcut can still peek the island over a full-screen app.</summary>
        void RevealOverFullscreen()
        {
            _hiddenForFullscreen = false;
            _fullscreenPeekUntil = DateTime.Now.AddSeconds(30);
            Root.IsHitTestVisible = true;
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
            Native.KeepTopmost(_hwnd);
        }

        DateTime _fullscreenPeekUntil;

        public void OpenSettings() => OpenSettings(null);

        void OpenSettings(string page)
        {
            _openedByShortcut = true;
            if (page != null) _setPage = page;
            if (_hiddenForFullscreen) RevealOverFullscreen();
            Expand(SettingsTab);
        }

        bool AnySliderDragging() => EProgress.IsDragging || MasterSlider.IsDragging || BrightSlider.IsDragging || _mixerDragging;

        // ------------------------------------------------------------------ periodic work

        void OnTick(object sender, EventArgs e)
        {
            _tickCount++;
            TickMusic();
            TickSpark();
            TickColony();
            TickPixel();
            TickTimer();
            TickAgents();
            TickLive();
            TickPulse();
            TickExtras();
            TickMessages();
            TickSearch();
            TickGhost();
            if (_expanded) TickExpanded();

            if (_transient is Mode t && t != Mode.Alert && DateTime.Now >= _transientUntil) UpdateMode();
            else if (_tickCount % 5 == 0) UpdateMode();

            if (_tickCount % 5 == 0) CheckFullscreen();
            if (_tickCount % 10 == 0 && !_hiddenForFullscreen) { Native.KeepTopmost(_hwnd); GlassBelowIsland(); }
        }

        void CheckFullscreen()
        {
            bool peeking = _transient == Mode.Alert || _askShown != null || _questionShown != null || _prompting || (_expanded && DateTime.Now < _fullscreenPeekUntil);
            bool hide = _settings.HideInFullscreen && !peeking && Native.IsFullscreenAppActive(_hwnd);
            if (hide == _hiddenForFullscreen) return;
            _hiddenForFullscreen = hide;
            if (hide) Collapse();
            Root.IsHitTestVisible = !hide;
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(hide ? 0 : 1, TimeSpan.FromMilliseconds(hide ? 150 : 300)));
            FadeGlass(hide ? 0 : 1, hide ? 150 : 300);
            if (hide) Later(160, PlaceGlass); else PlaceGlass();
            UpdateCaptureState(); // no spectrum capture or bar animation while nobody can see it
        }

        // ------------------------------------------------------------------ springs + shape

        void StartRendering()
        {
            if (_rendering) return;
            _rendering = true;
            _lastFrame = -1;
            CompositionTarget.Rendering += OnRendering;
        }

        void OnRendering(object sender, EventArgs e)
        {
            if (e is RenderingEventArgs re)
            {
                if (re.RenderingTime == _lastRenderTime) return; // fires more than once per frame
                _lastRenderTime = re.RenderingTime;
            }
            double now = _clock.Elapsed.TotalSeconds;
            double dt = _lastFrame < 0 ? 1 / 60.0 : Math.Min(now - _lastFrame, 1 / 20.0);
            _lastFrame = now;

            bool moving = _w.Step(dt) | _h.Step(dt) | _r.Step(dt) | _ear.Step(dt) | _top.Step(dt) | _hang.Step(dt) | _swing.Step(dt) | _hangH.Step(dt);
            if (moving) UpdateShape();
            bool bars = AnimateBars(dt);
            bool ink = StepInk(dt) | StepSpark(dt) | StepColony(dt) | StepPixel(dt) | StepNeon(dt) | StepDoodle(dt);

            // Shrink the window back only once the collapse has fully settled, so nothing is cut off mid-spring.
            if (!moving && Height > HeightFor(_mode)) Height = HeightFor(_mode);

            if (!moving && !bars && !ink)
            {
                CompositionTarget.Rendering -= OnRendering;
                _rendering = false;
            }
        }

        void UpdateShape()
        {
            var g = BuildShape(Math.Max(0, _w.Value), Math.Max(0, _h.Value), Math.Max(0, _r.Value), Math.Max(0, _ear.Value));
            g = HangShape(g);
            IslandShape.Data = g;
            ContentHost.Clip = g;
            if (SuitOn)
            {
                SuitEdge.Clip = g;
                foreach (System.Windows.Shapes.Path edge in SuitEdge.Children) edge.Data = g;
            }
            if (NeonOn) ShapeNeon();
            if (DoodleOn) ShapeDoodle();
            if (RetroOn || StickerOn) ShapeRetro();
            if (WindowOn) ShapeWindow();
            PlaceBubble();
            ShapeGlass();
        }

        /// <summary>
        /// Notch mode: a body glued to the top edge with rounded bottom corners and small concave
        /// "ears" that blend into the screen edge (as on MacBook notches).
        /// Floating mode: a free-standing capsule 8 px below the top edge, like the iPhone island.
        /// </summary>
        Geometry BuildShape(double w, double h, double r, double ear)
        {
            double cx = WinW / 2, x0 = cx - w / 2, x1 = cx + w / 2;
            if (Floating)
            {
                double rr = Math.Min(r, Math.Min(w, h) / 2);
                var rect = new RectangleGeometry(new Rect(x0, _top.Value, w, h), rr, rr);
                rect.Freeze();
                return rect;
            }

            r = Math.Min(r, Math.Min(h, w / 2));
            ear = Math.Min(ear, h * 0.5);
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(new Point(x0 - ear, 0), true, true);
                c.QuadraticBezierTo(new Point(x0, 0), new Point(x0, ear), true, true);
                c.LineTo(new Point(x0, Math.Max(ear, h - r)), true, true);
                c.ArcTo(new Point(x0 + r, h), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
                c.LineTo(new Point(x1 - r, h), true, true);
                c.ArcTo(new Point(x1, Math.Max(ear, h - r)), new Size(r, r), 0, false, SweepDirection.Counterclockwise, true, true);
                c.LineTo(new Point(x1, ear), true, true);
                c.QuadraticBezierTo(new Point(x1, 0), new Point(x1 + ear, 0), true, true);
            }
            g.Freeze();
            return g;
        }

        void ApplyLayoutForStyle()
        {
            foreach (FrameworkElement p in ContentHost.Children)
                if (p != MessageHang) p.Margin = new Thickness(0, p == LinePanel ? (Floating ? LineTop : 0) : IslandTop, 0, 0);
            PlaceHang();
            StyleBubble();
        }

        // ------------------------------------------------------------------ content transitions

        /// <summary>
        /// Content cross-fade in the island's own style: the old content blurs and shrinks away,
        /// the new one grows in from the top centre while the shape springs around it.
        /// </summary>
        void ShowPanel(FrameworkElement next)
        {
            if (next == _panel) return;
            var prev = _panel;
            _panel = next;
            if (_kept != null && next == _kept) { _kept = null; FadeOut(prev, 0.9); return; } // it never left
            if (!Hangs(_mode)) DropKept();
            if (prev == MusicPanel && Hangs(_mode)) _kept = prev;
            else if (prev != null) FadeOut(prev, 0.9);
            FadeIn(next, 0.88, 70);
        }

        static ScaleTransform EnsureScale(FrameworkElement el, Point origin)
        {
            el.RenderTransformOrigin = origin;
            if (el.RenderTransform is ScaleTransform st && !st.IsFrozen) return st;
            st = new ScaleTransform(1, 1);
            el.RenderTransform = st;
            return st;
        }

        void FadeOut(FrameworkElement el, double toScale)
        {
            el.IsHitTestVisible = false;
            var dur = TimeSpan.FromMilliseconds(ReducedMotion ? 100 : 150);
            var fade = new DoubleAnimation(0, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            fade.Completed += (_, _) =>
            {
                if (_panel != el && _tabPanel != el && _kept != el) { el.Visibility = Visibility.Collapsed; el.Effect = null; }
            };
            el.BeginAnimation(OpacityProperty, fade);
            if (ReducedMotion) return;
            var st = EnsureScale(el, new Point(0.5, 0));
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(toScale, dur));
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(toScale, dur));
            var blur = el.Effect as BlurEffect ?? new BlurEffect { Radius = 0, RenderingBias = RenderingBias.Performance };
            el.Effect = blur;
            blur.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(10, dur));
        }

        void FadeIn(FrameworkElement el, double fromScale, int delayMs)
        {
            bool wasHidden = el.Visibility != Visibility.Visible;
            el.Visibility = Visibility.Visible;
            el.IsHitTestVisible = true;
            var delay = TimeSpan.FromMilliseconds(ReducedMotion ? 0 : delayMs);
            var dur = TimeSpan.FromMilliseconds(ReducedMotion ? 120 : 340);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            if (wasHidden) { el.BeginAnimation(OpacityProperty, null); el.Opacity = 0; }
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(1, dur) { BeginTime = delay, EasingFunction = ease });
            if (ReducedMotion) { el.Effect = null; return; }

            var st = EnsureScale(el, new Point(0.5, 0));
            if (wasHidden)
            {
                st.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                st.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                st.ScaleX = st.ScaleY = fromScale;
            }
            var spring = new ElasticEase { Oscillations = 1, Springiness = 7, EasingMode = EasingMode.EaseOut };
            st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(520)) { BeginTime = delay, EasingFunction = spring });
            st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(520)) { BeginTime = delay, EasingFunction = spring });

            var blur = el.Effect as BlurEffect ?? new BlurEffect { RenderingBias = RenderingBias.Performance };
            if (wasHidden) { blur.BeginAnimation(BlurEffect.RadiusProperty, null); blur.Radius = 12; }
            el.Effect = blur;
            var unblur = new DoubleAnimation(0, dur) { BeginTime = delay, EasingFunction = ease };
            unblur.Completed += (_, _) => { if (el.Effect == blur && blur.Radius < 0.5) el.Effect = null; };
            blur.BeginAnimation(BlurEffect.RadiusProperty, unblur);
        }

        // ------------------------------------------------------------------ tabs

        void InitTabs()
        {
            void Wire(RadioButton b, FrameworkElement tab) => b.Checked += (_, _) => ShowTab(tab);
            Wire(TabHome, HomeTab);
            Wire(TabTray, TrayTab);
            Wire(TabNotes, NotesTab);
            Wire(TabTimer, TimerTab);
            Wire(TabMixer, MixerTab);
            Wire(TabWidgets, WidgetsTab);
            Wire(TabControls, ControlsTab);
            Wire(TabAgents, AgentsTab);
            Wire(TabTranslate, TranslateTab);
            Wire(TabMessages, MessagesTab);
            Wire(TabSettings, SettingsTab);
            _tabPanel = HomeTab;
            ApplyTabOrder();
            ApplyHiddenTabs();
        }

        // ---------- which tabs show, and their keyboard shortcuts ----------

        FrameworkElement _tabBeforeSettings;

        void ApplyTabOrder()
        {
            var usual = TabButtons.ToList();
            var wanted = _settings.TabOrder.Select(n => usual.FirstOrDefault(b => b.Name == n)).Where(b => b != null).Distinct().ToList();
            wanted.AddRange(usual.Where(b => !wanted.Contains(b)));
            TabBar.Children.Clear();
            foreach (var b in wanted) TabBar.Children.Add(b);
        }

        System.Collections.Generic.IEnumerable<RadioButton> TabButtons => TabBar.Children.OfType<RadioButton>();
        RadioButton[] VisibleTabs => TabButtons.Where(b => b.Visibility == Visibility.Visible).ToArray();

        void ApplyHiddenTabs()
        {
            foreach (var b in TabButtons) b.Visibility = _settings.HiddenTabs.Contains(b.Name) ? Visibility.Collapsed : Visibility.Visible;
            if (VisibleTabs.Length == 0) { _settings.HiddenTabs.Remove(TabHome.Name); TabHome.Visibility = Visibility.Visible; }
            var current = TabButtons.FirstOrDefault(b => b.IsChecked == true);
            if (current != null && current.Visibility != Visibility.Visible) VisibleTabs[0].IsChecked = true;
        }

        const int TabHotkeys = 10;
        bool _tabHotkeysOn;

        /// <summary>
        /// Ctrl+Alt+1 to 9, and 0 for the tenth, only while the island was opened with Ctrl+Alt+I. Held all the time they would take
        /// shortcuts away from other apps (Word uses Ctrl+Alt+1 for headings).
        /// </summary>
        void SetTabHotkeys(bool on)
        {
            if (on == _tabHotkeysOn || _hwnd == IntPtr.Zero) return;
            _tabHotkeysOn = on;
            for (int i = 1; i <= 10; i++)
                if (on) Native.RegisterHotKey(_hwnd, TabHotkeys + i, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)(0x30 + i % 10));
                else Native.UnregisterHotKey(_hwnd, TabHotkeys + i);
        }

        void SelectTabByNumber(int n)
        {
            var tabs = VisibleTabs;
            if (_expanded && n >= 1 && n <= tabs.Length) tabs[n - 1].IsChecked = true;
        }

        void SelectTab(FrameworkElement tab)
        {
            if (tab == SearchTab) { ShowTab(tab); return; } // not one of the tabs
            var btn = tab == TrayTab ? TabTray : tab == TimerTab ? TabTimer : tab == MixerTab ? TabMixer
                    : tab == WidgetsTab ? TabWidgets : tab == AgentsTab ? TabAgents : tab == TranslateTab ? TabTranslate : tab == MessagesTab ? TabMessages
                    : tab == NotesTab ? TabNotes : tab == ControlsTab ? TabControls
                    : tab == SettingsTab ? TabSettings : TabHome;
            if (btn.IsChecked == true) ShowTab(tab);
            else btn.IsChecked = true;
        }

        void ShowTab(FrameworkElement tab)
        {
            App.Trace($"ShowTab {tab.Name}");
            if (tab == _tabPanel && tab.Visibility == Visibility.Visible) { OnTabShown(tab); return; }
            var prev = _tabPanel;
            if (tab == SettingsTab) _tabBeforeSettings = prev == SearchTab ? _tabBeforeSearch : prev;
            if (tab == SearchTab) _tabBeforeSearch = prev == SettingsTab ? _tabBeforeSettings : prev;
            HeaderBar.Visibility = tab == SearchTab ? Visibility.Collapsed : Visibility.Visible;
            _tabPanel = tab;
            if (prev != null && prev != tab)
            {
                prev.BeginAnimation(OpacityProperty, null);
                prev.Visibility = Visibility.Collapsed;
            }
            tab.Visibility = Visibility.Visible;
            tab.Opacity = 0;
            var tt = new TranslateTransform(0, ReducedMotion ? 0 : 6);
            tab.RenderTransform = tt;
            var dur = TimeSpan.FromMilliseconds(220);
            tab.BeginAnimation(OpacityProperty, new DoubleAnimation(1, dur));
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, dur) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            OnTabShown(tab);
        }

        void OnTabShown(FrameworkElement tab)
        {
            if (tab == MixerTab) RefreshMixer(); else ShowOutputs(false);
            if (tab == TrayTab) PruneShelf();
            if (tab == NotesTab) ShowTodos();
            if (tab == WidgetsTab) RefreshWidgets();
            if (tab == MessagesTab) ShowMessages();
            if (tab != WidgetsTab) { StopMirror(); FinishWidgetEdit(true); }
            if (tab == HomeTab) ShowSide(); else FinishSideEdit(true);
            ShowEditButton();
            UpdateSuit();
            UpdateGlow();
            if (tab == SettingsTab) ShowSettingsPage(_setPage); else LeaveSettings();
            if (tab == AgentsTab) { RenderAgents(); UpdateConnectUi(null); }
            if (tab == ControlsTab) RefreshControls();
            else if (ShortcutEditor.Visibility == Visibility.Visible) ShowShortcutEditor(false);
            if (_typing && !tab.IsAncestorOf(_typingBox)) ExitTypingMode();
            ResizeExpanded();
            UpdateCaptureState();
        }

        void OnExpandedShown()
        {
            UpdateCalendar();
            OnTabShown(_tabPanel);
            UpdateBatteryUi();
        }

        void OnExpandedHidden()
        {
            StopMirror();
            FinishWidgetEdit(true);
            FinishSideEdit(true);
            LeaveSettings();
            if (_tabPanel == SearchTab) LeaveSearch();
            FlushNotes();
            if (_convert == null) CloseFileActions();
            if (ShortcutEditor.Visibility == Visibility.Visible) ShowShortcutEditor(false);
            DropZone.Stroke = Tones.Of("Dash");
        }
    }
}
