using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>The soft light on the music page, in the colours of the cover.</summary>
    public partial class MainWindow
    {
        Color _glowNear, _glowFar;
        bool _hasGlow, _glowShown;
        (Color, Color, double) _glowPainted;
        (bool, Color, string, bool) _glowWriting;
        int _glowTurn;
        readonly SolidColorBrush _songColour = new(Colors.White), _songTimes = new(Color.FromRgb(0x8E, 0x8E, 0x93)), _songArtist = new(Color.FromRgb(0x8E, 0x8E, 0x93));

        bool GlowOn => _settings.MusicGlow && !SuitOn && !SketchOn && !ColonyOn && !GlassOn && !PixelOn && !NeonOn && !PaperOn && _hasGlow && _media is { HasSession: true };

        void InitGlow()
        {
            EProgress.Fill = _songColour;
            EElapsed.Foreground = ERemain.Foreground = _songTimes;
            EArtist.Foreground = _songArtist;
        }

        /// <summary>A new cover, or another colour chosen in Settings.</summary>
        void SetGlowColours(Color near, Color far, bool any)
        {
            (_glowNear, _glowFar, _hasGlow) = (near, far, any);
            UpdateGlow();
        }

        /// <summary>Shows the light on the music page and nowhere else. Nothing is painted until that page is open.</summary>
        async void UpdateGlow()
        {
            if (_media == null) return;
            bool on = GlowOn;
            ArtGlow.Visibility = on || SuitOn || SketchOn || ColonyOn || GlassOn || PixelOn || NeonOn || PaperOn ? Visibility.Collapsed : Visibility.Visible; // the small one it replaces
            var slow = TimeSpan.FromMilliseconds(ReducedMotion ? 0 : 900);
            if (_glowWriting != (on, _glowNear, _settings.Look, LiveGlass))
            {
                _glowWriting = (on, _glowNear, _settings.Look, LiveGlass);
                void To(SolidColorBrush b, Color c)
                {
                    var fade = new ColorAnimation(c, slow);
                    if (b == _songColour) fade.Completed += (_, _) => EProgress.InvalidateVisual(); // some looks draw a pattern in place of the plain colour
                    b.BeginAnimation(SolidColorBrush.ColorProperty, fade);
                }
                var song = Glow.Readable(_glowNear);
                var grey = PaperOn ? Tones.Now("Secondary") : SuitOn ? Suit.Secondary : NeonOn ? Neon.Secondary : LiveGlass ? Color.FromRgb(0xE2, 0xE5, 0xEB) : GlassOn || PixelOn ? Color.FromRgb(0xC9, 0xCD, 0xD6) : ColonyOn ? Color.FromRgb(0xB0, 0xAE, 0xAC) : Color.FromRgb(0x8E, 0x8E, 0x93);
                To(_songColour, on ? song : PaperOn ? Tones.Now(WindowOn ? "Blue" : StickerOn ? "Accent" : "Text") : NeonOn ? Neon.Mix(Neon.Pink, Colors.White, 0.18) : ColonyOn ? Color.FromRgb(0xE0, 0x9A, 0x5C) : Colors.White); // amber on the armour
                To(_songTimes, on ? song : ColonyOn ? Color.FromRgb(0xE0, 0x9A, 0x5C) : grey);
                To(_songArtist, on ? Color.FromRgb(0xC7, 0xC7, 0xCC) : grey);
            }

            bool show = on && _expanded && _tabPanel == HomeTab;
            bool opening = show && !_glowShown;
            if (show != _glowShown)
            {
                _glowShown = show;
                GlowLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(show ? 1 : 0, TimeSpan.FromMilliseconds(ReducedMotion ? 0 : 220)));
            }
            if (!show) return;

            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            var want = (_glowNear, _glowFar, scale);
            if (want == _glowPainted) return;
            if (opening) GlowOld.Source = GlowNew.Source = null; // the last song's light must not show first
            _glowPainted = want;
            int turn = ++_glowTurn;
            var pic = await Task.Run(() => Glow.Paint(want.Item1, want.Item2, PageWidth, PageHeight, scale));
            if (turn != _glowTurn) return; // another song since
            bool first = GlowNew.Source == null;
            GlowOld.Source = GlowNew.Source;
            GlowNew.Source = pic;
            if (first || slow == TimeSpan.Zero) { GlowOld.Source = null; GlowNew.BeginAnimation(OpacityProperty, null); return; }
            var fadeOut = new DoubleAnimation(1, 0, slow);
            fadeOut.Completed += (_, _) => { if (turn == _glowTurn) GlowOld.Source = null; };
            GlowNew.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, slow));
            GlowOld.BeginAnimation(OpacityProperty, fadeOut);
        }
    }
}
