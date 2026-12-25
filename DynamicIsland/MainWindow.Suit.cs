using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using DynamicIsland.Animation;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Suit look. The fabric is a handful of still pictures under the words, cut to the island's outline like everything else in it,
    /// so it costs nothing while the island rests. Messages hang below the closed island on a thread.
    /// </summary>
    public partial class MainWindow
    {
        const double ThreadLength = 26, HangHeight = 214;

        Dictionary<Suit.Cut, Image> _cloth;
        Suit.Cut? _clothShown;
        (double scale, bool floating, string look) _clothPainted;
        int _clothTurn;

        /// <summary>How far a message has come down: 0 inside the island, 1 at the end of its thread. And its swing, in degrees.</summary>
        readonly Spring _hang = new(0, 0.002), _swing = new(0, 0.04), _hangH = new(60, 0.05);
        double _hangW, _hangFrom;
        FrameworkElement _kept; // the song stays in the closed island while a message hangs under it

        /// <summary>The fabric looks: the Suit, and Spark, which is the same fabric in black with a red web.</summary>
        bool SuitOn => _settings.Look is "suit" or "spark";
        /// <summary>The looks drawn as still pictures under the words: the fabric, the Sketch look's paper grain and Colony's armour.</summary>
        bool Clothed => SuitOn || SketchOn || ColonyOn || PixelOn || NeonOn || PaperOn || GlassOn && !LiveGlass; // live glass needs no picture
        bool Hangs(Mode m) => (SuitOn || InkOn) && m == Mode.Message;

        void InitSuit()
        {
            _cloth = new() { [Suit.Cut.Small] = ClothSmall, [Suit.Cut.Words] = ClothWords, [Suit.Cut.Message] = ClothMessage, [Suit.Cut.Home] = ClothHome, [Suit.Cut.Page] = ClothPage };
            foreach (var (cut, image) in _cloth) { var s = Suit.SizeOf(cut); image.Width = s.Width; image.Height = s.Height; }
            InitInk();
            InitSpark();
            InitColony();
            InitGlass();
            InitNeon();
            InitDoodle();
            ApplyLook();
        }

        /// <summary>At the start, and after another look was chosen.</summary>
        void ApplyLook()
        {
            Tones.Use(_settings.Look);
            UseAccent();
            ApplyLiveGlass(); // first: whether the glass is live decides the greys
            if (!Tones.Paper) Tones.Set("Secondary", SuitOn ? Suit.Secondary : NeonOn ? Neon.Secondary : LiveGlass ? Color.FromRgb(0xE2, 0xE5, 0xEB) : GlassOn || PixelOn ? Color.FromRgb(0xC9, 0xCD, 0xD6) : ColonyOn ? Color.FromRgb(0xB0, 0xAE, 0xAC) : Color.FromRgb(0x8E, 0x8E, 0x93));
            // On the Sketch look's paper grain the dimmest grey is lifted a little, so it stays readable.
            if (!Tones.Paper) Tones.Set("Tertiary", SuitOn ? Suit.Tertiary : NeonOn ? Neon.Tertiary : SketchOn ? Color.FromRgb(0x80, 0x80, 0x85) : LiveGlass ? Color.FromRgb(0xD4, 0xD8, 0xDF) : GlassOn || PixelOn ? Color.FromRgb(0xB4, 0xB9, 0xC3) : ColonyOn ? Color.FromRgb(0x96, 0x96, 0x9C) : Color.FromRgb(0x63, 0x63, 0x66));
            SuitEdge.Visibility = SuitOn ? Visibility.Visible : Visibility.Collapsed;
            // Glass: a fine light line round the island, brighter where light falls from above. Half of it lies outside the island.
            IslandShape.Stroke = GlassOn ? GlassRim : null;
            IslandShape.StrokeThickness = GlassOn ? 2 : 0;
            if (!Clothed || _clothPainted.look != _settings.Look)
            {
                _clothTurn++;
                _clothPainted = default;
                _clothShown = null;
                foreach (var image in _cloth.Values) { image.BeginAnimation(OpacityProperty, null); image.Opacity = 0; image.Source = null; }
                if (!SuitOn)
                {
                    _swing.Snap(0);
                    if (!InkOn) { _hang.Snap(0); DropKept(); }
                }
            }
            ClothMessage.Opacity = 1; // shown and hidden with the thread
            if (_pixels != null && !PixelOn) MakePixels();
            StyleEdge();
            ApplyColony();
            ApplyNeon();
            ApplyDoodle();
            ApplyRetro();
            ApplyWindow();
            ApplySticker();
            UpdateSuit();
            StyleBubble();
            PlaceHang();
        }

        /// <summary>The fabric for what the island shows now: bright where there is nothing to read, dark behind words.</summary>
        Suit.Cut? ClothWanted()
        {
            if (!Clothed || Thin(_mode)) return null;
            // The grey band and the title bar belong behind the tabs: a page without them is plain paper.
            if (PaperOn && (_mode is Mode.Approve or Mode.Question or Mode.Prompter or Mode.Alert || Searching)) return Suit.Cut.Words;
            return _mode switch
            {
                Mode.Expanded => _tabPanel == HomeTab ? Suit.Cut.Home : Suit.Cut.Page,
                Mode.Approve or Mode.Question or Mode.Prompter or Mode.Alert => Suit.Cut.Page,
                Mode.Message => ColonyOn || GlassOn || PixelOn || NeonOn || PaperOn ? Suit.Cut.Words : Suit.Cut.Small, // the armour fills a tall message too
                Mode.Music => ShowsPillLyrics ? Suit.Cut.Words : Suit.Cut.Small,
                Mode.Idle => IdleText.Text.Length > 0 ? Suit.Cut.Words : Suit.Cut.Small,
                _ => Suit.Cut.Words,
            };
        }

        void UpdateSuit()
        {
            if (_cloth == null) return;
            UpdateInk();
            if (Clothed && _clothPainted != (Dpi, Floating, _settings.Look)) PaintCloth();
            CheckPixel();
            if (DoodleOn) ShapeDoodle(); // the dashes in the corners belong to the music page alone
            var now = ClothWanted();
            if (now == _clothShown) return;
            bool first = _clothShown == null;
            _clothShown = now;
            foreach (var (cut, image) in _cloth)
                if (cut != Suit.Cut.Message)
                    image.BeginAnimation(OpacityProperty, new DoubleAnimation(cut == now ? 1 : 0, TimeSpan.FromMilliseconds(ReducedMotion || first ? 0 : cut == now ? 160 : 300)));
        }

        /// <summary>All five pieces, the smallest first. Until one is ready the island is black there, as it usually is.</summary>
        async void PaintCloth()
        {
            _clothPainted = (Dpi, Floating, _settings.Look);
            var (scale, floating, look) = _clothPainted;
            RetroScale();
            int turn = ++_clothTurn;
            if (PixelOn) { MakePixels(); return; }
            foreach (var (cut, image) in _cloth)
            {
                var scene = look == "glass" ? Scene() : null;
                var pic = await Task.Run(() => look == "glass" ? Glass.Paint(cut, scale, floating, scene) : look == "sketch" ? Suit.Grain(cut, scale) : look == "colony" ? Suit.Armor(cut, scale, floating) : look == "doodle" ? Doodle.Paint(cut, scale) : look == "retro" ? Retro.Paint(cut, scale, PageHeight) : look == "window" ? Desktop.Paint(cut, scale, PageHeight) : look == "sticker" ? Sticker.Paint(cut, scale, PageHeight) : look == "neon" ? Neon.Paint(cut, scale) : Suit.Paint(cut, scale, floating, look == "spark"));
                if (turn != _clothTurn) return; // another look or display since
                image.Source = pic;
                (image.Width, image.Height) = (pic.Width, pic.Height); // a look may paint a piece taller than usual
                if (cut == Suit.Cut.Words) StyleBubble();
            }
        }

        // ------------------------------------------------------------------ a message on its thread

        /// <summary>Where the message goes when the state changes: down on its thread, or back up into the island.</summary>
        void SetHang(bool on, double w, double h, double islandHeight)
        {
            if (on)
            {
                bool was = _hang.Target == 1;
                (_hangW, _hangFrom) = (w, islandHeight);
                if (was) { _hangH.Configure(ReducedMotion ? 0.25 : 0.4, 0.9); _hangH.Target = h; } // the next message may be longer
                else _hangH.Snap(h);
                _hang.Configure(ReducedMotion ? 0.25 : 0.55, ReducedMotion || _motion == 1 ? 1 : 0.68);
                _hang.Target = 1;
                if (!was && SuitOn && !ReducedMotion && _motion == 0) // ink does not swing
                {
                    _swing.Configure(1.05, 0.25);
                    _swing.Value = _hang.Value < 0.05 ? -3.2 : _swing.Value;
                    _swing.Target = 0;
                }
            }
            else if (_hang.Target != 0)
            {
                _hang.Configure(ReducedMotion ? 0.2 : 0.3, 1);
                _hang.Target = 0;
                _swing.Configure(0.3, 1);
            }
            PlaceHang();
        }

        /// <summary>The message's outline at this moment, turned around the point where its thread is tied.</summary>
        Geometry HangShape(Geometry island)
        {
            double t = _hang.Value;
            bool there = (SuitOn || InkOn) && t > 0.01;
            var show = there && SuitOn ? Visibility.Visible : Visibility.Collapsed;
            if (ClothMessage.Visibility != show || SuitThread.Visibility != show) ClothMessage.Visibility = SuitThread.Visibility = show;
            if (!there) return island;

            double k = Math.Clamp(t, 0, 1), cx = WinW / 2, tied = _top.Value + Math.Max(0, _h.Value);
            double w = 40 + (_hangW - 40) * k, h = 14 + (_hangH.Value - 14) * k, y = tied - h + (ThreadLength + h) * t;
            HangShift.Y = y - (IslandTop + _hangFrom + ThreadLength);
            HangTurn.CenterX = _hangW / 2;
            HangTurn.CenterY = tied - (IslandTop + _hangFrom + ThreadLength);
            HangTurn.Angle = _swing.Value;

            var turn = new RotateTransform(_swing.Value, cx, tied);
            double r = Math.Min(30, h / 2);
            var body = new RectangleGeometry(new Rect(cx - w / 2, y, w, h), r, r, turn);
            SuitThread.X1 = SuitThread.X2 = cx;
            SuitThread.Y1 = tied - 1;
            SuitThread.Y2 = Math.Max(tied, y + 1);
            SuitThread.RenderTransform = turn;
            var both = new CombinedGeometry(GeometryCombineMode.Union, island, body);
            both.Freeze();
            return both;
        }

        /// <summary>The message's place in the window. Without the Suit look it fills the island itself, as it always has.</summary>
        void PlaceHang()
        {
            bool hung = (SuitOn || InkOn) && (_hang.Target != 0 || _hang.Value > 0.01);
            MessageHang.Margin = new Thickness(0, IslandTop + (hung ? _hangFrom + ThreadLength : 0), 0, 0);
            if (!hung) { HangShift.Y = 0; HangTurn.Angle = 0; }
        }

        void DropKept()
        {
            if (_kept == null) return;
            var k = _kept;
            _kept = null;
            if (_panel != k) FadeOut(k, 0.9);
        }
    }
}
