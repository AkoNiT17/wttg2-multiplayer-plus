using System;
using System.Collections.Generic;
using WTTG2MP.Core.Config;
using WTTG2MP.Core.State;
using WTTG2MP.Core.Ui;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    [CollectionDefinition("ThemePalette", DisableParallelization = true)]
    public class ThemePaletteCollection { }

    /// <summary>The colour settings' slots: distinct keys and built-in colours, hex parsing and set/reset through the Palette fields.</summary>
    [Collection("ThemePalette")]
    public class ThemeTests
    {
        [Fact]
        public void Every_slot_has_a_unique_key_and_a_distinct_built_in_colour()
        {
            var keys = new HashSet<string>();
            var rgba = new HashSet<int>();
            var groups = new HashSet<string>
            {
                Palette.GroupAccent, Palette.GroupSurfaces, Palette.GroupButtons, Palette.GroupText,
                Palette.GroupAlerts, Palette.GroupMarkers, Palette.GroupAreas,
            };
            Assert.Equal(40, Palette.Slots.Count);
            foreach (PaletteSlot s in Palette.Slots)
            {
                Assert.True(keys.Add(s.Key), "duplicate key " + s.Key);
                Assert.Contains(s.Group, groups);
                Assert.False(string.IsNullOrEmpty(s.Name));
                Assert.False(string.IsNullOrEmpty(s.Hint));
                Assert.Equal(s.Default.RgbaHex(), s.Value.RgbaHex()); // at load the Palette fields hold their defaults
                Assert.True(rgba.Add(PackRgba(s.Value)), s.Key + " shares its RGBA colour " + s.Value.RgbaHex() + " with another slot");
                Assert.Same(s, Palette.FindSlot(s.Key));
            }
            Assert.Null(Palette.FindSlot("NoSuchColour"));
        }

        [Fact]
        public void Default_colours_are_the_main_palette_before_the_green_theme()
        {
            // R155: only the colours went back to main; the settings window and every other feature stay
            Assert.Equal("#161616EB", Palette.Glass.RgbaHex());
            Assert.Equal("#0E0E0EF2", Palette.GlassDeep.RgbaHex());
            Assert.Equal("#2C2C2C99", Palette.GlassLight.RgbaHex());
            Assert.Equal("#D16A2FB3", Palette.Edge.RgbaHex());
            Assert.Equal("#FFFFFF26", Palette.Hairline.RgbaHex());
            Assert.Equal("#D16A2FFF", Palette.Chrome.RgbaHex());
            Assert.Equal("#F0843CFF", Palette.Accent.RgbaHex());
            Assert.Equal("#8A4A22FF", Palette.AccentDim.RgbaHex());
            Assert.Equal("#140A04FF", Palette.TextOnAccent.RgbaHex());
            Assert.Equal("#000000B3", Palette.Shadow.RgbaHex());
            Assert.Equal("#2A2A2AF2", Palette.ButtonFace.RgbaHex());
            Assert.Equal("#5A1C16F2", Palette.ButtonDanger.RgbaHex());
            Assert.Equal("#2E2E2EB3", Palette.Disabled.RgbaHex());
            Assert.Equal("#1A1A1AFF", Palette.Window.RgbaHex());
            Assert.Equal("#151515FF", Palette.WindowTitle.RgbaHex());
            Assert.Equal("#000000A0", Palette.Backdrop.RgbaHex());
            Assert.Equal("#0D0D0DF5", Palette.Surround.RgbaHex());
            // shared red/green/blue but different alpha: how the game side tells the slots apart
            Assert.True(Palette.Edge.SameRgb(Palette.Chrome));
            Assert.NotEqual(Palette.Edge.RgbaHex(), Palette.Chrome.RgbaHex());
            Assert.True(Palette.Shadow.SameRgb(Palette.Backdrop));
            Assert.NotEqual(Palette.Shadow.RgbaHex(), Palette.Backdrop.RgbaHex());
            // contrast of the restored main palette (the unit tests of UiTests check the same defaults)
            Assert.True(UiColor.Contrast(Palette.TextOnAccent, Palette.Accent) >= 7f);
        }

        [Fact]
        public void Setting_and_resetting_a_slot_changes_the_palette_field_and_keeps_its_alpha()
        {
            PaletteSlot accent = Palette.FindSlot("Accent");
            PaletteSlot glass = Palette.FindSlot("Glass");
            UiColor accentBefore = Palette.Accent, glassBefore = Palette.Glass;
            try
            {
                string error;
                Assert.True(accent.TrySetHex("#123456", out error), error);
                Assert.Equal("#123456", accent.Hex);
                Assert.Equal(0x12 / 255f, Palette.Accent.R, 3);
                Assert.Equal(accentBefore.A, Palette.Accent.A);
                Assert.True(glass.TrySetHex("aabbcc", out error), error);
                Assert.Equal(glassBefore.A, Palette.Glass.A);
                Assert.Equal("#AABBCC", Palette.Glass.RgbHex());
                accent.Reset();
                glass.Reset();
                Assert.Equal(accentBefore.RgbaHex(), Palette.Accent.RgbaHex());
                Assert.Equal(glassBefore.RgbaHex(), Palette.Glass.RgbaHex());
                Assert.False(accent.TrySetHex("#12345", out error));
                Assert.NotNull(error);
                Assert.False(accent.TrySetHex("#GGGGGG", out error));
                Assert.Equal(accentBefore.RgbaHex(), Palette.Accent.RgbaHex());
            }
            finally
            {
                accent.Reset();
                glass.Reset();
            }
        }

        [Fact]
        public void Saved_theme_value_round_trips_through_the_config_and_startup_load()
        {
            PaletteSlot accent = Palette.FindSlot("Accent");
            PaletteSlot text = Palette.FindSlot("Text");
            UiColor accentBefore = Palette.Accent, textBefore = Palette.Text;
            try
            {
                string error;
                Assert.True(accent.TrySetHex("#123456", out error), error);
                string saved = accent.ConfigValue;
                Assert.Equal("#123456", saved); // one '#': what Save writes and startup parses
                UiColor parsed;
                Assert.True(UiColor.TryParseRgb(saved, out parsed));
                Assert.Equal("#123456", parsed.RgbHex());

                // simulate a restart: back to the default, then load the saved config value
                accent.Reset();
                Assert.Equal("", accent.ConfigValue);
                Assert.True(accent.TryLoadConfig(saved));
                Assert.Equal("#123456", accent.Hex);
                Assert.False(accent.TryLoadConfig("##123456"));
                Assert.Equal("#123456", accent.Hex);

                // white and black are ordinary colours: text can share hairlines' white, shadow its black
                Assert.True(text.TrySetHex("#FFFFFF", out error), error);
                Assert.Equal("#FFFFFF", text.ConfigValue);
                Assert.True(UiColor.TryParseRgb(text.ConfigValue, out parsed));
                Assert.Equal("#FFFFFF", parsed.RgbHex());
                Assert.True(accent.TryLoadConfig("#000000"));
                Assert.Equal("#000000", accent.Hex);
            }
            finally
            {
                accent.Reset();
                text.Reset();
            }
            Assert.Equal(accentBefore.RgbaHex(), Palette.Accent.RgbaHex());
            Assert.Equal(textBefore.RgbaHex(), Palette.Text.RgbaHex());
        }

        [Fact]
        public void Rgb_hex_round_trips_and_parses_with_or_without_hash()
        {
            UiColor c;
            Assert.True(UiColor.TryParseRgb("#4dff88", out c));
            Assert.Equal("#4DFF88", c.RgbHex());
            Assert.Equal(1f, c.A);
            Assert.True(UiColor.TryParseRgb(" 010203 ", out c));
            Assert.Equal("#010203", c.RgbHex());
            Assert.False(UiColor.TryParseRgb("#4DFF88AA", out c));
            Assert.False(UiColor.TryParseRgb("", out c));
            Assert.False(UiColor.TryParseRgb(null, out c));
            Assert.False(UiColor.TryParseRgb("#4DFF8", out c));
            Assert.Equal("#161616", Palette.Glass.RgbHex());
            Assert.Equal("#161616EB", Palette.Glass.RgbaHex());
        }

        [Fact]
        public void Markers_and_map_areas_come_from_their_slots()
        {
            PaletteSlot hacker = Palette.FindSlot("MarkerHacker");
            PaletteSlot street = Palette.FindSlot("AreaStreet");
            UiColor before = Palette.Marker(MarkerKind.Hacker);
            try
            {
                string error;
                Assert.True(hacker.TrySetHex("#112233", out error), error);
                Assert.Equal("#112233", Palette.Marker(MarkerKind.Hacker).RgbHex());
                Assert.NotEqual("#112233", Palette.Marker(MarkerKind.Police).RgbHex());
                Assert.True(street.TrySetHex("#223344", out error), error);
                Assert.Equal("#223344", Palette.Area(MapLane.Hall, 0).RgbHex());
                Assert.NotEqual("#223344", Palette.Area(MapLane.Hall, 5).RgbHex());
            }
            finally
            {
                hacker.Reset();
                street.Reset();
            }
            Assert.Equal(before.RgbaHex(), Palette.Marker(MarkerKind.Hacker).RgbaHex());
        }

        static int PackRgba(UiColor c)
        {
            int r = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.R)) * 255f);
            int g = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.G)) * 255f);
            int b = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.B)) * 255f);
            int a = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.A)) * 255f);
            return (r << 24) | (g << 16) | (b << 8) | a;
        }
    }
}
