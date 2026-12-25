using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DynamicIsland.Services
{
    /// <summary>
    /// The island's colours by name, for the dark looks and for the ones on light paper. Layout files ask for them as dynamic resources.
    /// Code asks for them here and gets a living brush: when the look changes it changes colour where it already is, so nothing has to
    /// be built again.
    /// </summary>
    public static class Tones
    {
        // name, on the dark looks, on paper
        static readonly (string key, string dark, string paper)[] All =
        {
            ("Text", "#FFFFFF", "#0A0A0A"),            // words, and the strongest buttons
            ("OnText", "#000000", "#FFFFFF"),          // words on those buttons, and on coloured ones
            ("Secondary", "#8E8E93", "#4A4A4F"), ("Tertiary", "#636366", "#5F5F64"),
            ("Lyric", "#F2FFFFFF", "#0A0A0A"), ("Body", "#D1D1D6", "#2E2E32"), ("NavText", "#C7C7CC", "#2E2E32"),
            ("Fill1", "#24FFFFFF", "#1C000000"), ("Fill2", "#14FFFFFF", "#10000000"), ("Hover", "#2EFFFFFF", "#26000000"),
            ("Track", "#3DFFFFFF", "#33000000"), ("Thumb", "#66FFFFFF", "#80000000"),
            ("Page", "#000000", "#FFFFFF"), ("Card", "#141416", "#FFFFFF"), ("FieldFill", "#1C1C1E", "#F1F1EE"), ("Inset", "#242426", "#EBEBE7"),
            ("Lift", "#2A2A2C", "#E4E4DF"), ("Raised", "#2C2C2E", "#E4E4DF"), ("Button", "#3A3A3C", "#E4E4DF"), ("Knob", "#48484A", "#D6D6D0"),
            ("Chosen", "#26323F", "#D9E6F7"), ("SwitchOff", "#39393D", "#A9A9A6"),
            ("Picked", "#24FFFFFF", "#0A0A0A"), ("PickedPart", "#48484A", "#0A0A0A"), ("OnPicked", "#FFFFFF", "#FFFFFF"),
            ("OnColour", "#FFFFFF", "#FFFFFF"),        // on a coloured button
            ("Dash", "#3A3A3C", "#68686D"), ("Shade", "#8CFFFFFF", "#0A0A0A"),
            ("Edge", "#00000000", "#0A0A0A"),          // the line round cards and buttons: only paper has one
            ("HardShade", "#00000000", "#33322E"),     // the hard shadow behind the island and its keys
            ("Orange", "#FF9F0A", "#944800"), ("OrangeDim", "#3DFF9F0A", "#33FF9F0A"), ("RedDim", "#3DFF453A", "#33FF453A"),
            ("Green", "#30D158", "#176E2F"), ("GreenDim", "#3D30D158", "#3330D158"),
            ("Blue", "#0A84FF", "#0A58C2"), ("BlueDim", "#3D0A84FF", "#260A84FF"), ("Red", "#FF453A", "#BE241A"),
            ("Accent", "#0A84FF", "#0A58C2"), ("SwitchOn", "#30D158", "#0A0A0A"),
        };

        /// <summary>What is different on the Retro look's cream paper with its warm ink. The rest is as on white paper.</summary>
        static readonly Dictionary<string, string> Cream = new()
        {
            ["Text"] = "#33322E", ["OnText"] = "#FBF4E8", ["Secondary"] = "#56544B", ["Tertiary"] = "#625F55", ["Lyric"] = "#33322E", ["Body"] = "#403F3A", ["NavText"] = "#403F3A",
            ["Page"] = "#FBF4E8", ["Card"] = "#FFFCF5", ["FieldFill"] = "#F3EBDC", ["Inset"] = "#EFE6D5", ["Lift"] = "#EADFCB", ["Raised"] = "#EADFCB", ["Button"] = "#EADFCB", ["Knob"] = "#D9CDB6",
            ["Chosen"] = "#E6DBC4", ["SwitchOff"] = "#A8A294", ["Picked"] = "#33322E", ["PickedPart"] = "#33322E", ["OnPicked"] = "#FBF4E8", ["Dash"] = "#68655B", ["Shade"] = "#33322E",
            ["Edge"] = "#33322E", ["SwitchOn"] = "#33322E",
        };

        /// <summary>What is different on the Window look's grey.</summary>
        static readonly Dictionary<string, string> Grey = new()
        {
            ["Text"] = "#10131C", ["Secondary"] = "#3B3D46", ["Tertiary"] = "#484A53", ["Lyric"] = "#10131C", ["Body"] = "#24262E", ["NavText"] = "#24262E", ["Fill1"] = "#D5D3CE", ["Fill2"] = "#18000000",
            ["Page"] = "#D5D3CE", ["Card"] = "#F4F3F0", ["FieldFill"] = "#FFFFFF", ["Inset"] = "#E3E1DD", ["Lift"] = "#D5D3CE", ["Raised"] = "#C9C7C1", ["Button"] = "#D5D3CE", ["Knob"] = "#B9B7B1",
            ["Chosen"] = "#C9D6F2", ["SwitchOff"] = "#8B8983", ["Picked"] = "#1E4DB7", ["PickedPart"] = "#1E4DB7", ["Dash"] = "#55575E", ["Shade"] = "#10131C", ["Edge"] = "#10131C", ["SwitchOn"] = "#1E4DB7",
            ["Orange"] = "#7D3D00", ["Green"] = "#125C26", ["Blue"] = "#1E4DB7", ["Red"] = "#A01B13", ["Accent"] = "#1E4DB7",
        };

        /// <summary>What is different on the Sticker look's white paper with its rose ink.</summary>
        static readonly Dictionary<string, string> Candy = new()
        {
            ["Text"] = "#702A45", ["Secondary"] = "#874360", ["Tertiary"] = "#904D69", ["Lyric"] = "#702A45", ["Body"] = "#7A3450", ["NavText"] = "#7A3450", ["Fill1"] = "#FDDFEA", ["Fill2"] = "#26F396B8", ["Hover"] = "#40F396B8",
            ["Track"] = "#33A8506F", ["Thumb"] = "#D58FA9", ["FieldFill"] = "#FFF7FA", ["Inset"] = "#FEEBF2", ["Lift"] = "#FDDFEA", ["Raised"] = "#FDDFEA", ["Button"] = "#FDDFEA", ["Knob"] = "#F8CADC",
            ["Chosen"] = "#D6E7FC", ["SwitchOff"] = "#CDA6B5", ["Picked"] = "#FBC4D8", ["PickedPart"] = "#FBC4D8", ["OnPicked"] = "#702A45", ["Dash"] = "#A8506F", ["Shade"] = "#702A45", ["Edge"] = "#A8506F",
            ["SwitchOn"] = "#D35C88", ["Accent"] = "#B03468", ["Orange"] = "#8A4200", ["Green"] = "#1B6B33", ["Blue"] = "#2A58A8", ["Red"] = "#B01E32", ["HardShade"] = "#F9C4D9",
        };

        static readonly Dictionary<string, SolidColorBrush> Live = new();

        /// <summary>Whether the look is on light paper.</summary>
        public static bool Paper => _sheet != null;
        /// <summary>Whether it is the Retro look's paper: things on it have dots and hard corners.</summary>
        public static bool IsRetro => _sheet == "retro";
        /// <summary>Whether it is the Window look: raised edges and square corners.</summary>
        public static bool IsWindow => _sheet == "window";
        /// <summary>Whether it is the Sticker look: pastel fills with a rose outline.</summary>
        public static bool IsSticker => _sheet == "sticker";
        static string _sheet; // the look whose paper it is, or null on the dark ones

        static Tones() { foreach (var t in All) Live[t.key] = new SolidColorBrush(Parse(t.dark)); }

        static Color Parse(string hex) => (Color)ColorConverter.ConvertFromString(hex);

        /// <summary>The living brush of that name. Do not freeze it.</summary>
        public static Brush Of(string key) => Live.TryGetValue(key, out var b) ? b : (Brush)Application.Current.FindResource(key);

        public static Color Now(string key) => Live[key].Color;

        static string For((string key, string dark, string paper) t) => !Paper ? t.dark : (IsRetro ? Cream : IsWindow ? Grey : IsSticker ? Candy : null)?.GetValueOrDefault(t.key) ?? t.paper;

        /// <summary>The colours for that look.</summary>
        public static void Use(string look)
        {
            _sheet = look is "doodle" or "retro" or "window" or "sticker" ? look : null;
            bool paper = Paper;
            foreach (var t in All) Set(t.key, Parse(For(t)));
            var all = Application.Current.Resources;
            foreach (int r in new[] { 5, 6, 8, 9, 10, 11, 12, 13, 14, 15, 16, 18, 999 }) all["R" + r] = new CornerRadius(IsWindow ? 0 : r);
            foreach (int r in new[] { 14, 18 }) all["D" + r] = IsWindow ? 0.0 : r;
            all["BevelLight"] = IsWindow ? new Thickness(1.6, 1.6, 0, 0) : default;
            all["BevelDark"] = IsWindow ? new Thickness(0, 0, 1.6, 1.6) : default;
            Corners.Square = IsWindow;
            Application.Current.Resources["CardLine"] = new Thickness(paper ? 1.6 : 0);
            Application.Current.Resources["ButtonLine"] = new Thickness(paper ? 1.4 : 0);
        }

        /// <summary>Back to what the look itself says.</summary>
        public static void Default(string key) { foreach (var t in All) if (t.key == key) Set(key, Parse(For(t))); }

        public static void Set(string key, Color c)
        {
            Live[key].Color = c;
            var still = new SolidColorBrush(c);
            still.Freeze();
            Application.Current.Resources[key] = still;
        }

        /// <summary>For the buttons, whose corners depend on their height.</summary>
        public static Shape Corners { get; } = new();
        public sealed class Shape : System.ComponentModel.INotifyPropertyChanged
        {
            bool _square;
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            public bool Square { get => _square; set { if (_square == value) return; _square = value; PropertyChanged?.Invoke(this, new(nameof(Square))); } }
        }

        /// <summary>The line round a card, which only paper has.</summary>
        public static Border Rim(Border b)
        {
            b.BorderBrush = Of("Edge");
            b.SetResourceReference(Border.BorderThicknessProperty, "CardLine");
            return b;
        }

        /// <summary>A colour you chose, made dark enough on paper to read words in it.</summary>
        public static Color Fit(Color c)
        {
            if (!Paper) return c;
            for (int i = 0; i < 30 && Glow.Contrast(c, Now("Page")) < 4.6; i++) c = Color.FromRgb((byte)(c.R * 0.93), (byte)(c.G * 0.93), (byte)(c.B * 0.93));
            return c;
        }
    }
}
