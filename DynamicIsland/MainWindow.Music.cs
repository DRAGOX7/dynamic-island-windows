using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        MediaService _media;
        readonly LyricsService _lyrics = new();
        List<LyricLine> _lines;
        string _lyricsFor = "";
        string _currentLyric;

        readonly SolidColorBrush _accent = new(ArtColor.Fallback);
        readonly List<Rectangle> _compactBars = new(), _npBars = new(), _expandedBars = new();
        readonly float[] _bandBuf = new float[AudioService.BandCount];
        readonly double[] _barLevels = new double[4];
        double _barClock, _barAccum;

        static readonly int[] BarBands = { 0, 1, 2, 3 }; // 4 bars from the 5 analysed bands

        void InitMusic()
        {
            MakeBars(CBars, _compactBars, 3, 2.2);
            MakeBars(NPBars, _npBars, 3, 2.2);
            MakeBars(EBars, _expandedBars, 3, 2.2);

            InitGlow();
            _media = new MediaService(Dispatcher);
            _media.Changed += OnMediaChanged;
            _media.ArtChanged += OnArtChanged;
            _ = _media.InitAsync();

            BtnPlay.Click += (_, _) => _media.TogglePlayPause();
            BtnNext.Click += (_, _) => _media.Next();
            BtnPrev.Click += (_, _) => _media.Previous();
            BtnSource.Click += (_, _) => { _media.UseNextSource(); UpdateSourceButton(); };
            EProgress.ValueChanging += (_, v) => ShowPosition(TimeSpan.FromSeconds(_media.Duration.TotalSeconds * v));
            EProgress.ValueCommitted += (_, v) => _media.Seek(TimeSpan.FromSeconds(_media.Duration.TotalSeconds * v));
            OnMediaChanged(false);
        }

        void MakeBars(Panel host, List<Rectangle> list, double width, double gap)
        {
            for (int i = 0; i < 4; i++)
            {
                var r = new Rectangle
                {
                    Width = width, Height = 3, RadiusX = width / 2, RadiusY = width / 2,
                    Fill = _accent, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(i == 0 ? 0 : gap, 0, 0, 0),
                };
                host.Children.Add(r);
                list.Add(r);
            }
        }

        /// <summary>Only there when more than one app has something to play.</summary>
        void UpdateSourceButton()
        {
            var all = _media.Sources();
            BtnSource.Visibility = all.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            if (all.Count > 1) BtnSource.ToolTip = $"Playing from {MediaService.NameOf(_media.AppId)}. Click for another app";
        }

        bool ShowMusicCompact() =>
            _media != null && _media.HasSession &&
            (_media.IsPlaying || (DateTime.Now - _media.LastPlayedAt).TotalSeconds < 20);

        void OnMediaChanged(bool trackChanged)
        {
            bool has = _media.HasSession;
            MusicView.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            NoMusicView.Visibility = has ? Visibility.Collapsed : Visibility.Visible;

            ETitle.Text = has ? _media.Title : "Not playing";
            EArtist.Text = _media.Artist;
            NPTitle.Text = _media.Title;
            NPArtist.Text = string.IsNullOrEmpty(_media.Artist) ? "" : "  " + _media.Artist;
            BtnPlay.Content = _media.IsPlaying ? "" : "";

            if (trackChanged)
            {
                _lines = null;
                SetLyric(null);
                if (has && _media.IsPlaying && !_expanded && !_timer.AnyActive && _settings.ShowTrackChange)
                    ShowTransient(Mode.NowPlaying, 3.2);
                FetchLyrics();
            }
            TickMusic();
            UpdateGlow();
            UpdateMode();
            UpdateCaptureState();
        }

        async void FetchLyrics()
        {
            string key = _media.Artist + "|" + _media.Title;
            _lyricsFor = key; // set first, so a lookup for the previous track cannot land on this one
            if (!_settings.Lyrics || string.IsNullOrWhiteSpace(_media.Title)) return;
            // Duration is often published a moment after the title: give it a beat.
            await System.Threading.Tasks.Task.Delay(400);
            if (_lyricsFor != key) return;
            var lines = await _lyrics.GetAsync(_media.Title, _media.Artist, _media.Album, _media.Duration);
            if (_lyricsFor != key) return;
            _lines = lines;
            TickMusic();
        }

        void OnArtChanged(BitmapSource art)
        {
            Brush b = art == null ? new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2E))
                                  : new ImageBrush(art) { Stretch = Stretch.UniformToFill };
            if (b.CanFreeze) b.Freeze();
            CArt.Background = b;
            NPArt.Background = b;
            EArt.Background = art == null ? null : b;
            EArtPlaceholder.Visibility = art == null ? Visibility.Visible : Visibility.Collapsed;

            var (c, second) = _settings.Accent == null ? ArtColor.Pair(art) : ArtColor.With(((SolidColorBrush)FindResource("Accent")).Color);
            SetGlowColours(c, second, art != null);
            var dur = TimeSpan.FromMilliseconds(600);
            // On red fabric the cover's own colour can vanish, so the bars are silver there.
            _accent.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation((SuitOn || SketchOn || ColonyOn) && _settings.Accent == null ? ColonyOn ? Color.FromRgb(0xDC, 0xE3, 0xF5) : SketchOn ? Color.FromRgb(0xF2, 0xF2, 0xF2) : SparkOn ? Color.FromRgb(0x7F, 0xE3, 0xFF) : Color.FromRgb(0xEC, 0xEA, 0xEC) : c, dur));
            GlowStop.BeginAnimation(GradientStop.ColorProperty,
                new ColorAnimation(Color.FromArgb(art == null ? (byte)0 : (byte)0xA0, c.R, c.G, c.B), dur));
        }

        /// <summary>Progress bar, times and lyric line. Runs on the 200 ms tick.</summary>
        void TickMusic()
        {
            if (_media == null) return;
            var pos = _media.LivePosition;
            if (_expanded && _tabPanel == HomeTab && !EProgress.IsDragging) ShowPosition(pos);
            if (_settings.Lyrics && _lines != null) SetLyric(LyricsService.LineAt(_lines, pos));
        }

        void ShowPosition(TimeSpan pos)
        {
            var dur = _media.Duration;
            bool known = dur.TotalSeconds > 1;
            EProgress.Visibility = known ? Visibility.Visible : Visibility.Hidden;
            if (!EProgress.IsDragging) EProgress.Value = known ? pos.TotalSeconds / dur.TotalSeconds : 0;
            EElapsed.Text = known ? Fmt(pos) : "";
            ERemain.Text = known ? "-" + Fmt(dur - pos) : "";
        }

        static string Fmt(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : $"{(int)t.TotalMinutes}:{t.Seconds:00}";
        }

        bool ShowsPillLyrics => _settings.LyricsInPill && _settings.Lyrics && _lines != null;
        bool _pillLyricsShown;

        void SetLyric(string line)
        {
            if (ShowsPillLyrics != _pillLyricsShown)
            {
                _pillLyricsShown = ShowsPillLyrics;
                CLyric.Visibility = _pillLyricsShown ? Visibility.Visible : Visibility.Collapsed;
                if (_mode == Mode.Music) ApplyMode(Mode.Music, force: true); // make room, or give it back
            }
            if (line == _currentLyric) return;
            _currentLyric = line;
            CLyric.Text = line ?? "";
            FitLyric(line ?? "");
            if (string.IsNullOrEmpty(line) || ReducedMotion) return;
            // New line slides up into place, like Apple Music's live lyrics.
            var dur = TimeSpan.FromMilliseconds(320);
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            ELyricShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, dur) { EasingFunction = ease });
            ELyric.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
            if (!_pillLyricsShown) return;
            CLyricShift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, 0, dur) { EasingFunction = ease });
            CLyric.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, dur) { EasingFunction = ease });
        }

        /// <summary>A long line goes on below, and gets smaller letters when there is no more room, so that its end is never missing.</summary>
        void FitLyric(string line)
        {
            bool rtl = IsRtl(line);
            // Arabic and Hebrew read the right way round, but begin under the title like everything else here.
            ELyric.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            ELyric.TextAlignment = rtl ? TextAlignment.Right : TextAlignment.Left;

            double wide = ELyric.Parent is FrameworkElement { ActualWidth: > 60 } p ? p.ActualWidth - 4 : 300, size = 17;
            var face = new Typeface(ELyric.FontFamily, ELyric.FontStyle, ELyric.FontWeight, ELyric.FontStretch);
            for (; size > 10; size -= 1)
            {
                var t = new FormattedText(line, System.Globalization.CultureInfo.CurrentUICulture, ELyric.FlowDirection, face, size, Brushes.White, Dpi) { MaxTextWidth = wide, LineHeight = Math.Round(size * 1.28) };
                if (t.Height <= 58) break;
            }
            ELyric.LineHeight = Math.Round(size * 1.28);
            ELyric.FontSize = size;
            ELyric.Text = line;
        }

        bool BarsVisible => !_hiddenForFullscreen && (
            (_mode == Mode.Music && !Thin(_mode)) || _kept != null || _mode == Mode.NowPlaying ||
            (_mode == Mode.Expanded && _tabPanel == HomeTab && _media?.HasSession == true));

        /// <summary>Loopback capture only runs while bars are on screen and music is playing.</summary>
        void UpdateCaptureState()
        {
            if (_audio == null || _media == null) return;
            bool want = BarsVisible && _media.IsPlaying && _motion != 2;
            if (want && !_audio.Capturing) _audio.StartCapture();
            else if (!want && _audio.Capturing) _audio.StopCapture();
            if (want || BarsVisible) StartRendering();
        }

        /// <summary>Visualiser step. Returns true while it needs more frames.</summary>
        bool AnimateBars(double dt)
        {
            if (!BarsVisible) return false;
            _barClock += dt;
            _barAccum += dt;
            if (_barAccum < 1 / 30.0) return true;   // 30 fps is plenty for bars and halves redraws
            double step = _barAccum;
            _barAccum = 0;

            bool playing = _media.IsPlaying && _motion != 2; // "Still": the bars rest
            if (playing && _audio.Capturing) _audio.ReadBands(_bandBuf);

            bool settled = true;
            for (int i = 0; i < 4; i++)
            {
                double target;
                if (!playing) target = 0;
                else if (_audio.Capturing) target = _bandBuf[BarBands[i]];
                else target = 0.45 + 0.35 * Math.Sin(_barClock * (5.1 + i * 1.7) + i * 1.3); // no loopback: gentle synthetic motion
                double cur = _barLevels[i];
                // Fast attack, slower release: reads as "punchy" without flicker.
                double k = target > cur ? 1 - Math.Exp(-step * 28) : 1 - Math.Exp(-step * 9);
                cur += (target - cur) * k;
                _barLevels[i] = cur;
                if (Math.Abs(target - cur) > 0.01) settled = false;
                double h = 3 + cur * 13;
                _compactBars[i].Height = h;
                _npBars[i].Height = h;
                _expandedBars[i].Height = h;
            }
            return playing || !settled;
        }
    }
}
