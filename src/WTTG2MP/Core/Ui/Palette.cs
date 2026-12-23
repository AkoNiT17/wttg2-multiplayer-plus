using System;
using System.Collections.Generic;
using System.Globalization;
using WTTG2MP.Core.Config;
using WTTG2MP.Core.State;

namespace WTTG2MP.Core.Ui
{
    /// <summary>An RGBA colour with components 0..1 (the game side converts it to UnityEngine.Color).</summary>
    public struct UiColor
    {
        public float R, G, B, A;

        public UiColor(float r, float g, float b, float a = 1f)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }

        /// <summary>"#RRGGBB" or "#RRGGBBAA".</summary>
        public static UiColor Hex(string hex)
        {
            string h = hex.TrimStart('#');
            if (h.Length != 6 && h.Length != 8) throw new FormatException("colour must be #RRGGBB or #RRGGBBAA: " + hex);
            Func<int, float> c = i => int.Parse(h.Substring(i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255f;
            return new UiColor(c(0), c(2), c(4), h.Length == 8 ? c(6) : 1f);
        }

        /// <summary>Parses "#RRGGBB" or "RRGGBB" (alpha 1 on the result); false for anything else.</summary>
        public static bool TryParseRgb(string text, out UiColor c)
        {
            c = new UiColor(0f, 0f, 0f, 1f);
            if (text == null) return false;
            string h = text.Trim();
            if (h.StartsWith("#", StringComparison.Ordinal)) h = h.Substring(1);
            if (h.Length != 6) return false;
            int r, g, b;
            if (!int.TryParse(h.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out r)) return false;
            if (!int.TryParse(h.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out g)) return false;
            if (!int.TryParse(h.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out b)) return false;
            c = new UiColor(r / 255f, g / 255f, b / 255f, 1f);
            return true;
        }

        /// <summary>"#RRGGBB" of the colour's red, green and blue (alpha left out).</summary>
        public string RgbHex()
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", Byte(R), Byte(G), Byte(B));
        }

        /// <summary>"#RRGGBBAA" with the alpha included.</summary>
        public string RgbaHex()
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}{3:X2}", Byte(R), Byte(G), Byte(B), Byte(A));
        }

        static int Byte(float c)
        {
            return (int)Math.Round(Math.Max(0f, Math.Min(1f, c)) * 255f);
        }

        /// <summary>Whether two colours have the same red, green and blue (alpha is ignored; one step of 8 bits counts as different).</summary>
        public bool SameRgb(UiColor o)
        {
            return Math.Abs(R - o.R) < 0.002f && Math.Abs(G - o.G) < 0.002f && Math.Abs(B - o.B) < 0.002f;
        }

        public UiColor WithAlpha(float a) { return new UiColor(R, G, B, a); }

        public static UiColor Lerp(UiColor a, UiColor b, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return new UiColor(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t, a.A + (b.A - a.A) * t);
        }

        /// <summary>This colour (with its alpha) composited over an opaque <paramref name="below"/>.</summary>
        public UiColor Over(UiColor below)
        {
            return new UiColor(R * A + below.R * (1f - A), G * A + below.G * (1f - A), B * A + below.B * (1f - A), 1f);
        }

        /// <summary>WCAG relative luminance of the (opaque) colour.</summary>
        public float Luminance()
        {
            Func<float, double> lin = c => c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            return (float)(0.2126 * lin(R) + 0.7152 * lin(G) + 0.0722 * lin(B));
        }

        /// <summary>WCAG contrast ratio of two opaque colours (1..21).</summary>
        public static float Contrast(UiColor a, UiColor b)
        {
            float la = a.Luminance(), lb = b.Luminance();
            return (Math.Max(la, lb) + 0.05f) / (Math.Min(la, lb) + 0.05f);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:0.00},{1:0.00},{2:0.00},{3:0.00})", R, G, B, A);
        }
    }

    /// <summary>
    /// One colour the user may change in the F8 menu's settings: a stable key (the [Theme] config entry), the settings
    /// label and group, a hint, the built-in default and how to read and write the <see cref="Palette"/> field behind it.
    /// A slot keeps its built-in alpha; only red, green and blue are chosen (the user's "#RRGGBB").
    /// </summary>
    public sealed class PaletteSlot
    {
        public readonly string Key, Group, Name, Hint, DefaultHex;
        public readonly UiColor Default;
        /// <summary>Position in <see cref="Palette.Slots"/> (stored once so tracking a graphic needs no lookup).</summary>
        public int Index { get; internal set; }
        readonly Func<UiColor> get;
        readonly Action<UiColor> set;

        public PaletteSlot(string key, string group, string name, string hint, string defaultRgbaHex, Func<UiColor> get, Action<UiColor> set)
        {
            Key = key;
            Group = group;
            Name = name;
            Hint = hint;
            Default = UiColor.Hex(defaultRgbaHex);
            DefaultHex = Default.RgbHex();
            this.get = get;
            this.set = set;
        }

        public UiColor Value { get { return get(); } }
        /// <summary>The current red, green and blue as "#RRGGBB".</summary>
        public string Hex { get { return get().RgbHex(); } }
        /// <summary>The wttg2mp.cfg [Theme] value to store: empty for the built-in default, otherwise "#RRGGBB".</summary>
        public string ConfigValue
        {
            get
            {
                string hex = Hex;
                return hex == DefaultHex ? "" : hex;
            }
        }

        /// <summary>Sets red, green and blue, keeping the slot's built-in alpha.</summary>
        public void SetRgb(UiColor rgb) { set(new UiColor(rgb.R, rgb.G, rgb.B, Default.A)); }
        public void Reset() { set(Default); }

        /// <summary>Loads a saved [Theme] value: empty restores the built-in default, "#RRGGBB" sets it; false for bad text.</summary>
        public bool TryLoadConfig(string text)
        {
            if (text == null || text.Trim().Length == 0)
            {
                Reset();
                return true;
            }
            UiColor rgb;
            if (!UiColor.TryParseRgb(text, out rgb)) return false;
            SetRgb(rgb);
            return true;
        }

        /// <summary>Applies "#RRGGBB" (or "RRGGBB"); false and an error text for anything else.</summary>
        public bool TrySetHex(string text, out string error)
        {
            UiColor rgb;
            if (!UiColor.TryParseRgb(text, out rgb))
            {
                error = "Use #RRGGBB, for example " + DefaultHex + ".";
                return false;
            }
            SetRgb(rgb);
            error = null;
            return true;
        }
    }

    /// <summary>
    /// The mod's colours, after the game's own computer OS: flat near-black surfaces, one orange accent, thin orange
    /// window borders, no gradients; plus CRT/VHS whites and the alert colours. The panels are translucent over the
    /// camera picture, so text colours are chosen (and unit-tested) to stay readable over both a black and a white scene
    /// behind them.
    /// Every colour is a public static field that <see cref="Slots"/> can read and change: the F8 menu's colour settings
    /// override them and save the choices in wttg2mp.cfg [Theme]. The UI remembers the slot a graphic was made from, not
    /// its colour, so two slots may share a colour (for example plain white text and white hairlines).
    /// </summary>
    public static class Palette
    {
        // The default colours are those of main before the green theme (owner request 21 Dec 2026, R155): the game's orange
        // accent on flat near-black surfaces. Only the defaults are restored; the settings window still lets every colour
        // be changed and saved in [Theme].
        public static UiColor Glass = UiColor.Hex("#161616EB");       // panel body
        public static UiColor GlassDeep = UiColor.Hex("#0E0E0EF2");   // headers, inputs, the lobby window
        public static UiColor GlassLight = UiColor.Hex("#2C2C2C99");  // rows, hovered rows
        public static UiColor Edge = UiColor.Hex("#D16A2FB3");        // panel outline (the game's orange window border)
        public static UiColor Hairline = UiColor.Hex("#FFFFFF26");    // button, field and meter outlines, header rules
        public static UiColor Chrome = UiColor.Hex("#D16A2F");        // the game's window buttons (minimise, close)
        public static UiColor Accent = UiColor.Hex("#F0843C");        // orange, a little lighter than Chrome to read as text
        public static UiColor AccentDim = UiColor.Hex("#8A4A22");
        public static UiColor Text = UiColor.Hex("#EDEDED");
        public static UiColor TextDim = UiColor.Hex("#B8B8B8");
        public static UiColor TextFaint = UiColor.Hex("#8E8E8E");
        public static UiColor TextOnAccent = UiColor.Hex("#140A04"); // text on a solid Accent face (the selected deck row)
        public static UiColor Danger = UiColor.Hex("#FF6B63");
        public static UiColor Warn = UiColor.Hex("#FFB547");
        public static UiColor Caution = UiColor.Hex("#FFE45C");
        public static UiColor Ok = UiColor.Hex("#5CFFA3");
        public static UiColor Infrared = UiColor.Hex("#7CFF8A");
        public static UiColor Rec = UiColor.Hex("#FF2E2E");
        public static UiColor Osd = UiColor.Hex("#F4F1E6");           // VHS on-screen text
        public static UiColor Shadow = UiColor.Hex("#000000B3");
        public static UiColor ButtonFace = UiColor.Hex("#2A2A2AF2");
        public static UiColor ButtonDanger = UiColor.Hex("#5A1C16F2");
        public static UiColor Disabled = UiColor.Hex("#2E2E2EB3");
        // An OS window (the lobby) is opaque: the game blends in linear colour space, where even 97 % of a dark colour lets
        // a bright scene show through as about 20 % grey (review ui M-2).
        public static UiColor Window = UiColor.Hex("#1A1A1AFF");      // an OS window body
        public static UiColor WindowTitle = UiColor.Hex("#151515FF"); // the OS window title bar
        public static UiColor Backdrop = UiColor.Hex("#000000A0");    // dims the console behind an open window
        public static UiColor Surround = UiColor.Hex("#0D0D0DF5");    // around the console's camera picture
        public static UiColor Selected = UiColor.Hex("#FFD84A");       // the camera on the big screen

        // The settings groups (headings in the F8 menu's colour window).
        public const string GroupAccent = "ACCENT & LINES";
        public const string GroupSurfaces = "SURFACES";
        public const string GroupButtons = "BUTTONS & OVERLAYS";
        public const string GroupText = "TEXT";
        public const string GroupAlerts = "ALERTS";
        public const string GroupMarkers = "MAP MARKERS";
        public const string GroupAreas = "MAP AREAS";

        static readonly UiColor[] markerColours =
        {
            UiColor.Hex("#36D6F5"), // Hacker
            UiColor.Hex("#F2F2F2"), // Sensor
            UiColor.Hex("#FF3B30"), // Hitman
            UiColor.Hex("#5B86FF"), // Police
            UiColor.Hex("#D45BFF"), // Cult
            UiColor.Hex("#FF9A26"), // DollMaker
            UiColor.Hex("#FFE633"), // Breather
        };

        // stairwell column, street row, balcony band, rooms band, corridor band
        static readonly UiColor[] areaColours =
        {
            UiColor.Hex("#1A2230F2"),
            UiColor.Hex("#2A2119EB"),
            UiColor.Hex("#14291FEB"),
            UiColor.Hex("#2B2A22EB"),
            UiColor.Hex("#17263AEB"),
        };

        /// <summary>Every colour the user can change in the settings window, in the order the groups are listed there.</summary>
        public static readonly List<PaletteSlot> Slots;

        // Named handles for the slots, so UI code can pass the slot a colour comes from instead of matching the colour.
        public static readonly PaletteSlot SlotAccent, SlotAccentDim, SlotEdge, SlotChrome, SlotSelected, SlotHairline,
            SlotWindow, SlotWindowTitle, SlotGlass, SlotGlassDeep, SlotGlassLight,
            SlotButtonFace, SlotButtonDanger, SlotDisabled, SlotSurround, SlotBackdrop,
            SlotText, SlotTextDim, SlotTextFaint, SlotTextOnAccent, SlotOsd, SlotShadow,
            SlotDanger, SlotWarn, SlotCaution, SlotOk, SlotInfrared, SlotRec,
            SlotMarkerHacker, SlotMarkerSensor, SlotMarkerHitman, SlotMarkerPolice, SlotMarkerCult, SlotMarkerDollMaker, SlotMarkerBreather,
            SlotAreaStairwell, SlotAreaStreet, SlotAreaBalcony, SlotAreaRooms, SlotAreaHall;

        static Palette()
        {
            var slots = new List<PaletteSlot>();
            // ACCENT & LINES
            Add(slots, "Accent", GroupAccent, "Accent", "Titles, icons, the selected tab underline and the main highlight.", () => Accent, c => Accent = c);
            Add(slots, "AccentDim", GroupAccent, "Accent dim", "Subtle accent faces: switches on, armed traps, chosen options.", () => AccentDim, c => AccentDim = c);
            Add(slots, "Edge", GroupAccent, "Window border", "The thin outline around panels and OS windows.", () => Edge, c => Edge = c);
            Add(slots, "Chrome", GroupAccent, "Window buttons", "The minimise and close buttons of OS windows.", () => Chrome, c => Chrome = c);
            Add(slots, "Selected", GroupAccent, "Selected camera", "The camera on the big screen: its map icon and thumbnail frame.", () => Selected, c => Selected = c);
            Add(slots, "Hairline", GroupAccent, "Hairlines", "Outlines of buttons, fields and meters, and header rules.", () => Hairline, c => Hairline = c);
            // SURFACES
            Add(slots, "Window", GroupSurfaces, "Window body", "The opaque background of the lobby, Assistant, Cheats and summary windows.", () => Window, c => Window = c);
            Add(slots, "WindowTitle", GroupSurfaces, "Window title bar", "The title bar of those windows.", () => WindowTitle, c => WindowTitle = c);
            Add(slots, "Glass", GroupSurfaces, "Panel body", "Translucent panels over the camera picture and the game.", () => Glass, c => Glass = c);
            Add(slots, "GlassDeep", GroupSurfaces, "Headers & inputs", "Top bar, text fields, tooltips, inactive tabs and deck rows.", () => GlassDeep, c => GlassDeep = c);
            Add(slots, "GlassLight", GroupSurfaces, "Rows & hover", "List rows and hovered rows.", () => GlassLight, c => GlassLight = c);
            // BUTTONS & OVERLAYS
            Add(slots, "ButtonFace", GroupButtons, "Button face", "Ordinary buttons and the selected tab.", () => ButtonFace, c => ButtonFace = c);
            Add(slots, "ButtonDanger", GroupButtons, "Danger button", "Destructive buttons: stop hosting, cut power, remove.", () => ButtonDanger, c => ButtonDanger = c);
            Add(slots, "Disabled", GroupButtons, "Disabled", "Switched-off controls and inactive options.", () => Disabled, c => Disabled = c);
            Add(slots, "Surround", GroupButtons, "Around console", "The dark plate around the console's camera picture.", () => Surround, c => Surround = c);
            Add(slots, "Backdrop", GroupButtons, "Backdrop", "Dims the screen behind an open OS window.", () => Backdrop, c => Backdrop = c);
            // TEXT
            Add(slots, "Text", GroupText, "Text", "Ordinary text.", () => Text, c => Text = c);
            Add(slots, "TextDim", GroupText, "Dim text", "Secondary text: hints, descriptions, inactive labels.", () => TextDim, c => TextDim = c);
            Add(slots, "TextFaint", GroupText, "Faint text", "The faintest text: notes, footers, empty fields.", () => TextFaint, c => TextFaint = c);
            Add(slots, "TextOnAccent", GroupText, "Text on accent", "Text on a solid accent face (the selected deck row).", () => TextOnAccent, c => TextOnAccent = c);
            Add(slots, "Osd", GroupText, "VHS text", "The CCTV overlay: REC, camera tag, time stamp, NO SIGNAL.", () => Osd, c => Osd = c);
            Add(slots, "Shadow", GroupText, "Shadows", "The drop shadow behind text that has one (the VHS overlay, titles and banners).", () => Shadow, c => Shadow = c);
            // ALERTS
            Add(slots, "Danger", GroupAlerts, "Danger", "Deaths, kills, refused actions and the no-signal camera.", () => Danger, c => Danger = c);
            Add(slots, "Warn", GroupAlerts, "Warning", "Warnings: a locked open door, the connection lost, the 30 s trace.", () => Warn, c => Warn = c);
            Add(slots, "Caution", GroupAlerts, "Caution", "Cautions: armed traps, the budget, the 60 s trace, pings.", () => Caution, c => Caution = c);
            Add(slots, "Ok", GroupAlerts, "OK", "Good news: connected, ready, a won night, the calm trace.", () => Ok, c => Ok = c);
            Add(slots, "Infrared", GroupAlerts, "Infrared", "The infrared night-vision camera icon and label.", () => Infrared, c => Infrared = c);
            Add(slots, "Rec", GroupAlerts, "REC", "The blinking REC dot of the CCTV overlay.", () => Rec, c => Rec = c);
            // MAP MARKERS
            Add(slots, "MarkerHacker", GroupMarkers, "Hacker", "The hacker's marker on the building map.", () => markerColours[0], c => markerColours[0] = c);
            Add(slots, "MarkerSensor", GroupMarkers, "Sensor", "A placed motion sensor.", () => markerColours[1], c => markerColours[1] = c);
            Add(slots, "MarkerHitman", GroupMarkers, "Hitman", "Lucas / the hitman on the map.", () => markerColours[2], c => markerColours[2] = c);
            Add(slots, "MarkerPolice", GroupMarkers, "Police", "The police on the map.", () => markerColours[3], c => markerColours[3] = c);
            Add(slots, "MarkerCult", GroupMarkers, "Cult", "The cult on the map (and its spawn pins).", () => markerColours[4], c => markerColours[4] = c);
            Add(slots, "MarkerDollMaker", GroupMarkers, "Doll maker", "The doll maker on the map.", () => markerColours[5], c => markerColours[5] = c);
            Add(slots, "MarkerBreather", GroupMarkers, "Breather", "The breather on the map.", () => markerColours[6], c => markerColours[6] = c);
            // MAP AREAS
            Add(slots, "AreaStairwell", GroupAreas, "Stairwell column", "The stairwell column of the building map.", () => areaColours[0], c => areaColours[0] = c);
            Add(slots, "AreaStreet", GroupAreas, "Street row", "The dead drop / street row of the map.", () => areaColours[1], c => areaColours[1] = c);
            Add(slots, "AreaBalcony", GroupAreas, "Balcony", "The balcony band on floor 8.", () => areaColours[2], c => areaColours[2] = c);
            Add(slots, "AreaRooms", GroupAreas, "Rooms", "The rooms bands: the apartment, the lobby, the maintenance room.", () => areaColours[3], c => areaColours[3] = c);
            Add(slots, "AreaHall", GroupAreas, "Corridor", "The corridors of every built floor.", () => areaColours[4], c => areaColours[4] = c);
            Slots = slots;
            SlotAccent = FindSlot("Accent");
            SlotAccentDim = FindSlot("AccentDim");
            SlotEdge = FindSlot("Edge");
            SlotChrome = FindSlot("Chrome");
            SlotSelected = FindSlot("Selected");
            SlotHairline = FindSlot("Hairline");
            SlotWindow = FindSlot("Window");
            SlotWindowTitle = FindSlot("WindowTitle");
            SlotGlass = FindSlot("Glass");
            SlotGlassDeep = FindSlot("GlassDeep");
            SlotGlassLight = FindSlot("GlassLight");
            SlotButtonFace = FindSlot("ButtonFace");
            SlotButtonDanger = FindSlot("ButtonDanger");
            SlotDisabled = FindSlot("Disabled");
            SlotSurround = FindSlot("Surround");
            SlotBackdrop = FindSlot("Backdrop");
            SlotText = FindSlot("Text");
            SlotTextDim = FindSlot("TextDim");
            SlotTextFaint = FindSlot("TextFaint");
            SlotTextOnAccent = FindSlot("TextOnAccent");
            SlotOsd = FindSlot("Osd");
            SlotShadow = FindSlot("Shadow");
            SlotDanger = FindSlot("Danger");
            SlotWarn = FindSlot("Warn");
            SlotCaution = FindSlot("Caution");
            SlotOk = FindSlot("Ok");
            SlotInfrared = FindSlot("Infrared");
            SlotRec = FindSlot("Rec");
            SlotMarkerHacker = FindSlot("MarkerHacker");
            SlotMarkerSensor = FindSlot("MarkerSensor");
            SlotMarkerHitman = FindSlot("MarkerHitman");
            SlotMarkerPolice = FindSlot("MarkerPolice");
            SlotMarkerCult = FindSlot("MarkerCult");
            SlotMarkerDollMaker = FindSlot("MarkerDollMaker");
            SlotMarkerBreather = FindSlot("MarkerBreather");
            SlotAreaStairwell = FindSlot("AreaStairwell");
            SlotAreaStreet = FindSlot("AreaStreet");
            SlotAreaBalcony = FindSlot("AreaBalcony");
            SlotAreaRooms = FindSlot("AreaRooms");
            SlotAreaHall = FindSlot("AreaHall");
        }

        static void Add(List<PaletteSlot> into, string key, string group, string name, string hint, Func<UiColor> get, Action<UiColor> set)
        {
            UiColor d = get();
            var slot = new PaletteSlot(key, group, name, hint + " Default " + d.RgbHex() + ".", d.RgbaHex(), get, set);
            slot.Index = into.Count;
            into.Add(slot);
        }

        /// <summary>The slot with this key, or null.</summary>
        public static PaletteSlot FindSlot(string key)
        {
            foreach (PaletteSlot s in Slots) if (s.Key == key) return s;
            return null;
        }

        /// <summary>The trace countdown by urgency (PcCountdown.Level): calm, 60 s, 30 s, 10 s.</summary>
        public static UiColor Level(int level)
        {
            switch (level)
            {
                case 0: return Ok;
                case 1: return Caution;
                case 2: return Warn;
                default: return Danger;
            }
        }

        /// <summary>The slot behind <see cref="Level"/>.</summary>
        public static PaletteSlot LevelSlot(int level)
        {
            switch (level)
            {
                case 0: return SlotOk;
                case 1: return SlotCaution;
                case 2: return SlotWarn;
                default: return SlotDanger;
            }
        }

        /// <summary>The map marker colour of each kind (the hacker cyan, so it never reads as a warm threat colour).</summary>
        public static UiColor Marker(MarkerKind k)
        {
            int i = (int)k;
            return i >= 0 && i < markerColours.Length ? markerColours[i] : Text;
        }

        /// <summary>The slot behind <see cref="Marker"/>.</summary>
        public static PaletteSlot MarkerSlot(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.Hacker: return SlotMarkerHacker;
                case MarkerKind.Sensor: return SlotMarkerSensor;
                case MarkerKind.Hitman: return SlotMarkerHitman;
                case MarkerKind.Police: return SlotMarkerPolice;
                case MarkerKind.Cult: return SlotMarkerCult;
                case MarkerKind.DollMaker: return SlotMarkerDollMaker;
                case MarkerKind.Breather: return SlotMarkerBreather;
                default: return SlotText;
            }
        }

        /// <summary>The single letter on a map marker.</summary>
        public static string MarkerLetter(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.Hacker: return "H";
                case MarkerKind.Sensor: return "s";
                case MarkerKind.Hitman: return "!";
                case MarkerKind.Police: return "P";
                case MarkerKind.Cult: return "C";
                case MarkerKind.DollMaker: return "D";
                case MarkerKind.Breather: return "B";
                default: return "?";
            }
        }

        /// <summary>The map's area fills by lane (dark, slightly tinted, translucent).</summary>
        public static UiColor Area(MapLane lane, int floor)
        {
            if (lane == MapLane.Full) return areaColours[0];
            if (floor == 0) return areaColours[1];
            if (lane == MapLane.Outside) return areaColours[2];
            if (lane == MapLane.Rooms) return areaColours[3];
            return areaColours[4];
        }

        /// <summary>The slot behind <see cref="Area"/>.</summary>
        public static PaletteSlot AreaSlot(MapLane lane, int floor)
        {
            if (lane == MapLane.Full) return SlotAreaStairwell;
            if (floor == 0) return SlotAreaStreet;
            if (lane == MapLane.Outside) return SlotAreaBalcony;
            if (lane == MapLane.Rooms) return SlotAreaRooms;
            return SlotAreaHall;
        }
    }
}
