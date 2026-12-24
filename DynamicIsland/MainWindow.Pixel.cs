using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>
    /// The Pixel look: a city in pixels under everything, that follows the clock. While music plays its windows are the visualizer, about
    /// twelve pictures a second. Otherwise it is a still picture, drawn again every five minutes as the light changes.
    /// </summary>
    public partial class MainWindow
    {
        Dictionary<Suit.Cut, PixelPane> _pixels;
        PixelPane _pixelBubble;
        PixelShot _pixelShot;
        Suit.Cut? _pixelCut;
        double _pixelDue, _pixelWave = -1, _pixelBlinkAt = 6;
        bool _pixelMoving, _pixelBlink;
        double? _pixelHour;                           // the tests choose the hour
        int _pixelDrawn;                              // and count the pictures

        bool PixelOn => _settings.Look == "pixel";

        bool PixelFree => PixelOn && !ReducedMotion && !_hiddenForFullscreen && !_ghosted && !Thin(_mode) && _h.Value > 8;

        /// <summary>The hour in steps of five minutes.</summary>
        double PixelHour => _pixelHour ?? Math.Floor(DateTime.Now.TimeOfDay.TotalMinutes / 5) / 12;

        /// <summary>The pieces for this display, or none of them with another look.</summary>
        void MakePixels()
        {
            _pixels = null;
            _pixelBubble = null;
            _pixelCut = null;
            _pixelMoving = false;
            _pixelWave = -1;
            foreach (var image in _cloth.Values)
                if (PixelOn) RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.NearestNeighbor);
                else image.ClearValue(RenderOptions.BitmapScalingModeProperty);
            if (!PixelOn) { Bubble.ClearValue(RenderOptions.BitmapScalingModeProperty); return; }
            _pixels = new();
            foreach (var (cut, image) in _cloth)
            {
                var pane = _pixels[cut] = new PixelPane(cut, Dpi);
                pane.Draw(new PixelShot(cut == Suit.Cut.Home ? 640 : cut == Suit.Cut.Page ? 640 : 420, cut == Suit.Cut.Home ? 228 : cut == Suit.Cut.Page ? 300 : 60, PixelHour, false));
                image.Source = pane.Picture;
                (image.Width, image.Height) = (pane.Picture.Width, pane.Picture.Height);
            }
            StyleBubble();
        }

        /// <summary>Draws the piece that shows, if the island's size, the hour or the piece itself is another one since.</summary>
        void CheckPixel()
        {
            if (_pixels == null || ClothWanted() is not { } cut) return;
            var shot = new PixelShot(_w.Target, _h.Target, PixelHour, _mode == Mode.Music);
            if (_pixelCut == cut && (_pixelShot.Width, _pixelShot.Height, _pixelShot.Hour, _pixelShot.BarsBeside) == (shot.Width, shot.Height, shot.Hour, shot.BarsBeside)) return;
            bool later = _pixelShot.Hour != shot.Hour;
            (_pixelCut, _pixelShot) = (cut, shot);
            DrawPixel();
            if (later) StyleBubble();
        }

        void DrawPixel()
        {
            if (_pixels == null || _pixelCut is not { } cut) return;
            _pixels[cut].Draw(_pixelShot with { Playing = _pixelMoving && _media is { IsPlaying: true }, Levels = _barLevels, Time = _pixelMoving ? _clock.Elapsed.TotalSeconds : 0, Wave = _pixelWave, Blink = _pixelBlink });
            _pixelDrawn++;
        }

        /// <summary>The small bubble: a corner of the same city, dark because of the icon on it.</summary>
        Brush PixelBubble(double width, double height)
        {
            RenderOptions.SetBitmapScalingMode(Bubble, BitmapScalingMode.NearestNeighbor);
            _pixelBubble = new PixelPane(Suit.Cut.Words, Dpi, new Size(width, height));
            _pixelBubble.Draw(new PixelShot(width, height, PixelHour, false));
            return new ImageBrush(_pixelBubble.Picture) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top };
        }

        /// <summary>When the island opens and when a message comes, lights run out over the city from the middle.</summary>
        void PixelModeChange(Mode from, Mode to)
        {
            if (to == from || !PixelFree) return;
            if (to is Mode.Expanded or Mode.Message or Mode.Alert or Mode.Approve or Mode.Question) { _pixelWave = 0; StartRendering(); }
        }

        /// <summary>Every 200 ms: the light of the day, and now and then the cat blinks while the island is open.</summary>
        void TickPixel()
        {
            if (!PixelOn) return;
            CheckPixel();
            double now = _clock.Elapsed.TotalSeconds;
            if (_pixelBlink) { _pixelBlink = false; DrawPixel(); }
            else if (now > _pixelBlinkAt)
            {
                _pixelBlinkAt = now + 4 + Random.Shared.NextDouble() * 5;
                if (PixelFree && _pixelCut == Suit.Cut.Home && _expanded) { _pixelBlink = true; DrawPixel(); }
            }
        }

        /// <summary>Once per frame. Returns false when nothing of it moves by itself.</summary>
        bool StepPixel(double dt)
        {
            if (!PixelOn) return false;
            CheckPixel();
            bool free = PixelFree, music = free && _media is { IsPlaying: true } && BarsVisible;
            if (_pixelWave >= 0 && ((_pixelWave += dt / 0.9) >= 1 || !free)) _pixelWave = -1;
            bool wave = _pixelWave >= 0;
            if (!music && !wave)
            {
                if (_pixelMoving) { _pixelMoving = false; DrawPixel(); } // the city as it is at rest
                return false;
            }
            _pixelMoving = true;
            _pixelDue += dt;
            if (_pixelDue >= 1 / 12.0) { _pixelDue = 0; DrawPixel(); }
            return wave; // the bars keep the frames coming while music plays
        }
    }
}
