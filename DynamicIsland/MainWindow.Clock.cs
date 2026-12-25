using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using DynamicIsland.Controls;
using DynamicIsland.Services;

namespace DynamicIsland
{
    public partial class MainWindow
    {
        // ------------------------------------------------------------------ the clock, made your own

        /// <summary>The clock's typefaces, as on a phone's lock screen. All come with Windows 11.</summary>
        static readonly (string id, string name, string family, bool weights)[] ClockFonts =
        {
            ("classic", "Classic", "Segoe UI Variable Display", true),
            ("tall", "Tall", "Bahnschrift Condensed", true),
            ("wide", "Wide", "Bahnschrift", true),
            ("serif", "Serif", "Georgia", false),
            ("mono", "Mono", "Consolas", false),
            ("stencil", "Heavy", "Impact", false),
            ("hand", "Hand", "Ink Free", false),
        };

        static readonly (string name, FontWeight weight)[] ClockWeights =
        {
            ("Light", FontWeights.Light), ("Regular", FontWeights.Normal), ("Semibold", FontWeights.SemiBold), ("Bold", FontWeights.Bold),
        };

        (string id, string name, string family, bool weights) ClockFont => ClockFonts.FirstOrDefault(f => f.id == _settings.ClockFont) is { id: not null } f ? f : ClockFonts[0];

        /// <summary>The typeface's name. The usual one gives way to round, even strokes like bent glass on the Neon look, to handwriting on Doodle and to heavy letters on Retro, and to an old system typeface on Window.</summary>
        string ClockFamily => FamilyOf(ClockFont.id, ClockFont.family);
        /// <summary>The classic face is written the way the look writes.</summary>
        string FamilyOf(string id, string family) => id != "classic" ? family : NeonOn ? "Bahnschrift" : DoodleOn ? "Ink Free" : RetroOn ? "Segoe UI Black" : WindowOn ? "Tahoma" : StickerOn ? "Comic Sans MS" : family;

        FontWeight ClockWeight => ClockFont.weights ? ClockWeights[Math.Clamp(_settings.ClockWeight, 0, ClockWeights.Length - 1)].weight : FontWeights.Normal;

        Brush ClockBrush()
        {
            try { if (_settings.ClockColor != null) { var b = new SolidColorBrush(Tones.Fit((Color)ColorConverter.ConvertFromString(_settings.ClockColor))); b.Freeze(); return b; } }
            catch { }
            return null;
        }

        /// <summary>Puts the chosen font, thickness and colour on the big clocks: beside the music and in the calendar.</summary>
        void ApplyClock()
        {
            var family = new FontFamily(ClockFamily + ", Segoe UI Variable Display, Segoe UI");
            var brush = ClockBrush();
            foreach (var t in new[] { CalTime, SideClockTime })
            {
                t.FontFamily = family;
                t.FontWeight = ClockWeight;
                t.Effect = NeonGlow(brush, small: false);
                if (brush != null) t.Foreground = brush; else if (NeonOn) t.Foreground = _neonPink.Ink; else if (WindowOn) t.Foreground = Tones.Of("Blue"); else if (StickerOn) t.Foreground = Tones.Of("Accent"); else t.ClearValue(TextBlock.ForegroundProperty);
            }
            StyleIdleClock();
        }

        /// <summary>The closed island wears the clock's style while it shows the time, and its own otherwise.</summary>
        void StyleIdleClock()
        {
            if (_settings.IdleShows == "clock")
            {
                IdleText.FontFamily = new FontFamily(ClockFamily + ", Segoe UI Variable Display, Segoe UI");
                IdleText.FontWeight = ClockFont.weights ? ClockWeight : FontWeights.Normal;
                var brush = ClockBrush();
                IdleText.Effect = NeonGlow(brush, small: true);
                if (brush != null) IdleText.Foreground = brush; else if (NeonOn) IdleText.Foreground = _neonPink.Ink; else IdleText.ClearValue(TextBlock.ForegroundProperty);
            }
            else
            {
                IdleText.Effect = null;
                if (PaperOn) IdleText.FontFamily = DoodleOn ? Hand : RetroOn ? Heavy : StickerOn ? Rounded : System90; else IdleText.ClearValue(TextBlock.FontFamilyProperty);
                IdleText.FontWeight = FontWeights.SemiBold;
                IdleText.ClearValue(TextBlock.ForegroundProperty);
            }
        }

        /// <summary>The Clock card: a preview, then the fonts as tiles, how thick, and its colour.</summary>
        void ClockCard()
        {
            void Changed() { _settings.Save(); ApplyClock(); RebuildSettingsPage(); }
            var preview = new TextBlock
            {
                Text = DateTime.Now.ToString("t"), FontSize = 46, FontFamily = new FontFamily(ClockFamily + ", Segoe UI"), FontWeight = ClockWeight,
                Foreground = ClockBrush() ?? Tones.Of("Text"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 2),
                Typography = { NumeralAlignment = FontNumeralAlignment.Tabular }, Tag = "clockpreview",
            };

            var fonts = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 6, 0, 2) };
            var bare = new ControlTemplate(typeof(RadioButton)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) };
            foreach (var f in ClockFonts)
            {
                var tile = new Box
                {
                    Height = 44, Round = 10, Background = Tones.Of("Raised"),
                    BorderThickness = new Thickness(2), BorderBrush = f.id == ClockFont.id ? Tones.Of("Text") : Brushes.Transparent,
                    Child = new TextBlock { Text = "12", FontSize = 20, FontFamily = new FontFamily(FamilyOf(f.id, f.family) + ", Segoe UI"), Foreground = Tones.Of("Text"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                };
                var b = new RadioButton { Template = bare, Cursor = System.Windows.Input.Cursors.Hand, Focusable = false, GroupName = "Set_clockfont", Content = tile, Tag = "clockfont=" + f.id, ToolTip = f.name, IsChecked = f.id == ClockFont.id, Margin = new Thickness(0, 0, 6, 0) };
                System.Windows.Automation.AutomationProperties.SetName(b, f.name);
                var id = f.id;
                b.Checked += (_, _) => { _settings.ClockFont = id; Changed(); };
                fonts.Children.Add(b);
            }

            var dots = new StackPanel { Orientation = Orientation.Horizontal };
            void Dot(string name, string hex)
            {
                bool on = _settings.ClockColor == hex;
                var fill = new System.Windows.Shapes.Ellipse { Fill = hex == null ? Tones.Of("Text") : new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)), Margin = new Thickness(3) };
                var ring = new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), BorderThickness = new Thickness(1.5), BorderBrush = on ? Tones.Of("Text") : Brushes.Transparent, Background = Brushes.Transparent, Child = fill, Cursor = System.Windows.Input.Cursors.Hand, ToolTip = name, Tag = "clockcolor=" + (hex ?? "white") };
                ring.MouseLeftButtonUp += (_, e) => { e.Handled = true; _settings.ClockColor = hex; Changed(); };
                dots.Children.Add(ring);
            }
            Dot(Tones.Paper ? "Black" : "White", null);
            foreach (var (name, hex) in Accents.Concat(new[] { ("Amber", "#E09A5C"), ("Red", "#FF453A"), ("Yellow", "#FFD60A") })) Dot(name, hex);

            var top = new StackPanel { Margin = new Thickness(12, 8, 12, 6) };
            top.Children.Add(Words(ClockFont.name + (ClockFont.weights ? ", " + ClockWeights[Math.Clamp(_settings.ClockWeight, 0, 3)].name.ToLower() : "") + ". Beside the music, in the calendar and on the closed island"));
            top.Children.Add(preview);
            top.Children.Add(fonts);

            var rows = new System.Collections.Generic.List<FrameworkElement> { new Border { Child = top } };
            if (ClockFont.weights)
                rows.Add(Choice("clockweight", "Thickness", null, Math.Clamp(_settings.ClockWeight, 0, 3), v => { _settings.ClockWeight = v; ApplyClock(); RebuildSettingsPage(); },
                    ClockWeights.Select((w, i) => (w.name, i)).ToArray()));
            var colour = _settings.ClockColor == null ? Tones.Paper ? "Black" : "White" : Accents.Concat(new[] { ("Amber", "#E09A5C"), ("Red", "#FF453A"), ("Yellow", "#FFD60A") }).FirstOrDefault(a => a.Item2 == _settings.ClockColor).Item1 ?? "Your own";
            rows.Add(Row("Colour", colour, dots));
            Card("Clock", rows.ToArray());
        }
    }
}
