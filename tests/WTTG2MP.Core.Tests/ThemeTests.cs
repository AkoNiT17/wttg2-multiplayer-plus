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
            var rgb = new HashSet<int>();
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
                int packed = Pack(s.Value);
                Assert.True(rgb.Add(packed), s.Key + " shares its colour " + s.Hex + " with another slot");
                // pure white and pure black are left for untinted icons, feeds, rings and overlays
                Assert.NotEqual(0xFFFFFF, packed);
                Assert.NotEqual(0x000000, packed);
                Assert.Same(s, Palette.FindSlot(s.Key));
            }
            Assert.Null(Palette.FindSlot("NoSuchColour"));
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
            Assert.Equal("#040906", Palette.Glass.RgbHex());
            Assert.Equal("#040906F5", Palette.Glass.RgbaHex());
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

        static int Pack(UiColor c)
        {
            int r = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.R)) * 255f);
            int g = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.G)) * 255f);
            int b = (int)Math.Round(Math.Max(0f, Math.Min(1f, c.B)) * 255f);
            return (r << 16) | (g << 8) | b;
        }
    }
}
