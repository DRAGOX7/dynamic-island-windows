using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Windows.Media.Control;
using Windows.Storage.Streams;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;

namespace DynamicIsland.Services
{
    /// <summary>
    /// Now-playing info from any app that publishes to Windows' System Media Transport Controls
    /// (Spotify, browsers, Apple Music, VLC, ...). All events are raised on the UI thread.
    /// </summary>
    public sealed class MediaService
    {
        readonly Dispatcher _ui;
        GlobalSystemMediaTransportControlsSessionManager _mgr;
        Session _session;
        int _gen;
        DateTimeOffset _posAt = DateTimeOffset.Now;
        readonly DispatcherTimer _repick;

        public string Title { get; private set; } = "";
        public string Artist { get; private set; } = "";
        public string Album { get; private set; } = "";
        public string AppId { get; private set; } = "";
        public bool IsPlaying { get; private set; }
        public bool HasSession => _session != null && (Title.Length > 0 || IsPlaying);
        public TimeSpan Position { get; private set; }
        public TimeSpan Duration { get; private set; }
        public BitmapSource Art { get; private set; }
        public DateTime LastPlayedAt { get; private set; } = DateTime.MinValue;

        /// <summary>Raised when metadata or playback changes. Argument: true when the track itself changed.</summary>
        public event Action<bool> Changed;
        public event Action<BitmapSource> ArtChanged;

        public TimeSpan LivePosition
        {
            get
            {
                if (!IsPlaying) return Position;
                var p = Position + (DateTimeOffset.Now - _posAt);
                if (p < TimeSpan.Zero) p = TimeSpan.Zero;
                if (Duration > TimeSpan.Zero && p > Duration) p = Duration;
                return p;
            }
        }

        public MediaService(Dispatcher ui)
        {
            _ui = ui;
            _repick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _repick.Tick += (_, _) => Attach();
        }

        public async Task InitAsync()
        {
            try
            {
                _mgr = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            }
            catch { return; }
            _mgr.CurrentSessionChanged += (_, _) => _ui.BeginInvoke(Attach);
            _mgr.SessionsChanged += (_, _) => _ui.BeginInvoke(Attach);
            Attach();
            _repick.Start();
        }

        string _chosen; // the app you switched to, until it goes away

        /// <summary>Apps that have something to play right now.</summary>
        public System.Collections.Generic.List<string> Sources()
        {
            try { return _mgr?.GetSessions().Select(s => s.SourceAppUserModelId).Distinct().ToList() ?? new(); }
            catch { return new(); }
        }

        public void UseNextSource()
        {
            var all = Sources();
            if (all.Count < 2) return;
            _chosen = all[(all.IndexOf(AppId) + 1) % all.Count];
            Attach();
        }

        /// <summary>"Spotify.exe" and "Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic" are not names for people.</summary>
        public static string NameOf(string appId)
        {
            string s = appId ?? "";
            if (s.Contains('!')) s = s[..s.IndexOf('!')];
            if (s.Contains('_')) s = s[..s.IndexOf('_')];
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
            s = s.Split('.', '\\', '/')[^1];
            s = s.ToLowerInvariant() switch { "msedge" => "Edge", "308046b0af4a39cb" => "Firefox", "zunemusic" => "Media Player", "spotifymusic" => "Spotify", "vlc" => "VLC", _ => s };
            return s.Length == 0 ? "an app" : char.ToUpperInvariant(s[0]) + s[1..];
        }

        /// <summary>Prefer the app you chose, then one that is actually playing, otherwise the one Windows calls current.</summary>
        Session Pick()
        {
            if (_mgr == null) return null;
            try
            {
                var all = _mgr.GetSessions();
                if (_chosen != null)
                {
                    if (all.FirstOrDefault(s => s.SourceAppUserModelId == _chosen) is { } mine) return mine;
                    _chosen = null;
                }
                var playing = all.FirstOrDefault(s =>
                {
                    try { return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
                    catch { return false; }
                });
                if (playing != null) return playing;
                if (_session != null && all.Any(s => s.SourceAppUserModelId == _session.SourceAppUserModelId)) return _session;
                return _mgr.GetCurrentSession() ?? all.FirstOrDefault();
            }
            catch { return null; }
        }

        void Attach()
        {
            var s = Pick();
            if (ReferenceEquals(s, _session) || (s != null && _session != null && s.SourceAppUserModelId == _session.SourceAppUserModelId))
            {
                if (s != null && !ReferenceEquals(s, _session)) { Detach(); Hook(s); }
                return;
            }
            Detach();
            if (s == null)
            {
                Title = Artist = Album = AppId = "";
                IsPlaying = false;
                Art = null;
                ArtChanged?.Invoke(null);
                Changed?.Invoke(true);
                return;
            }
            Hook(s);
        }

        void Hook(Session s)
        {
            _session = s;
            AppId = s.SourceAppUserModelId ?? "";
            s.MediaPropertiesChanged += OnProps;
            s.PlaybackInfoChanged += OnPlayback;
            s.TimelinePropertiesChanged += OnTimeline;
            RefreshPlayback();
            RefreshTimeline();
            RefreshProps();
        }

        void Detach()
        {
            if (_session == null) return;
            try
            {
                _session.MediaPropertiesChanged -= OnProps;
                _session.PlaybackInfoChanged -= OnPlayback;
                _session.TimelinePropertiesChanged -= OnTimeline;
            }
            catch { }
            _session = null;
            _gen++; // cover art still loading for this session is out of date now
        }

        void OnProps(Session s, MediaPropertiesChangedEventArgs e) => _ui.BeginInvoke(() => { if (s == _session) RefreshProps(); });
        void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) => _ui.BeginInvoke(() => { if (s == _session) { RefreshPlayback(); Changed?.Invoke(false); } });
        void OnTimeline(Session s, TimelinePropertiesChangedEventArgs e) => _ui.BeginInvoke(() => { if (s == _session) { RefreshTimeline(); Changed?.Invoke(false); } });

        void RefreshPlayback()
        {
            try
            {
                var pi = _session?.GetPlaybackInfo();
                bool playing = pi?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                bool wasPlaying = IsPlaying;
                if (playing != IsPlaying)
                {
                    // Freeze the extrapolated position at the flip so the bar never jumps.
                    Position = LivePosition;
                    _posAt = DateTimeOffset.Now;
                    IsPlaying = playing;
                }
                // Counts from the moment it stops, so the compact island lingers after a pause.
                if (playing || wasPlaying) LastPlayedAt = DateTime.Now;
            }
            catch { }
        }

        void RefreshTimeline()
        {
            try
            {
                var t = _session?.GetTimelineProperties();
                if (t == null) return;
                var end = t.EndTime > TimeSpan.Zero ? t.EndTime : t.MaxSeekTime;
                Duration = end - t.StartTime;
                Position = t.Position;
                var at = t.LastUpdatedTime;
                var now = DateTimeOffset.Now;
                _posAt = at > now || at < now - TimeSpan.FromHours(12) ? now : at;
            }
            catch { }
        }

        async void RefreshProps()
        {
            var s = _session;
            if (s == null) return;
            int gen = ++_gen;
            GlobalSystemMediaTransportControlsSessionMediaProperties p;
            try { p = await s.TryGetMediaPropertiesAsync(); }
            catch { return; }
            if (gen != _gen || s != _session || p == null) return;

            bool changed = (p.Title ?? "") != Title || (p.Artist ?? "") != Artist;
            Title = p.Title ?? "";
            Artist = p.Artist ?? "";
            Album = p.AlbumTitle ?? "";
            RefreshTimeline();
            Changed?.Invoke(changed);

            await LoadArt(p.Thumbnail, gen);
            // Players often publish the previous track's cover for a moment after a skip: load again once it settles.
            if (changed)
            {
                await Task.Delay(1200);
                if (gen != _gen || s != _session) return;
                try
                {
                    var again = await s.TryGetMediaPropertiesAsync();
                    if (gen == _gen && again != null) await LoadArt(again.Thumbnail, gen);
                }
                catch { }
            }
        }

        async Task LoadArt(IRandomAccessStreamReference thumb, int gen)
        {
            BitmapSource bmp = null;
            if (thumb != null)
            {
                try
                {
                    using var ras = await thumb.OpenReadAsync();
                    using var stream = ras.AsStreamForRead();
                    var ms = new MemoryStream();
                    await stream.CopyToAsync(ms);
                    ms.Position = 0;
                    var bi = new BitmapImage();
                    bi.BeginInit();
                    bi.CacheOption = BitmapCacheOption.OnLoad;
                    bi.DecodePixelWidth = 300;
                    bi.StreamSource = ms;
                    bi.EndInit();
                    bi.Freeze();
                    bmp = bi;
                }
                catch { bmp = null; }
            }
            if (gen != _gen) return;
            Art = bmp;
            ArtChanged?.Invoke(bmp);
        }

        /// <summary>Tests set DI_TEST_CONTROLS=1: your music is left alone.</summary>
        static bool Dry(string what)
        {
            if (Environment.GetEnvironmentVariable("DI_TEST_CONTROLS") != "1") return false;
            QuickControls.Log.Add("media " + what);
            return true;
        }

        public async void TogglePlayPause() { if (Dry("playpause")) return; try { if (_session != null) await _session.TryTogglePlayPauseAsync(); } catch { } }
        public async void Next() { if (Dry("next")) return; try { if (_session != null) await _session.TrySkipNextAsync(); } catch { } }
        public async void Previous() { if (Dry("previous")) return; try { if (_session != null) await _session.TrySkipPreviousAsync(); } catch { } }

        public async void Seek(TimeSpan to)
        {
            if (_session == null) return;
            Position = to;
            _posAt = DateTimeOffset.Now;
            try { await _session.TryChangePlaybackPositionAsync(to.Ticks); } catch { }
        }
    }
}
