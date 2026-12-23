using System;
using WTTG2MP.Core.Ui;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    /// <summary>The colour wheel picker's HSV conversion, hit testing and generated textures (R158).</summary>
    public class ColorWheelTests
    {
        [Fact]
        public void Hsv_converts_to_rgb_and_wraps_the_hue()
        {
            Assert.Equal("#FF0000", ColorWheel.FromHsv(0f, 1f, 1f).RgbHex());
            Assert.Equal("#FFFF00", ColorWheel.FromHsv(1f / 6f, 1f, 1f).RgbHex());
            Assert.Equal("#00FF00", ColorWheel.FromHsv(1f / 3f, 1f, 1f).RgbHex());
            Assert.Equal("#00FFFF", ColorWheel.FromHsv(0.5f, 1f, 1f).RgbHex());
            Assert.Equal("#0000FF", ColorWheel.FromHsv(2f / 3f, 1f, 1f).RgbHex());
            Assert.Equal("#FF00FF", ColorWheel.FromHsv(5f / 6f, 1f, 1f).RgbHex());
            Assert.Equal("#80FF00", ColorWheel.FromHsv(1.25f, 1f, 1f).RgbHex()); // 1.25 wraps to 0.25
            Assert.Equal("#80FF00", ColorWheel.FromHsv(-0.75f, 1f, 1f).RgbHex()); // -0.75 wraps to 0.25
            Assert.Equal("#FF0000", ColorWheel.FromHsv(-1f, 1f, 1f).RgbHex());
            Assert.Equal("#808080", ColorWheel.FromHsv(0.4f, 0f, 128f / 255f).RgbHex());
            Assert.Equal("#000000", ColorWheel.FromHsv(0.4f, 1f, 0f).RgbHex());
            Assert.Equal("#FFFFFF", ColorWheel.FromHsv(0.4f, 0f, 1f).RgbHex());
            // saturation and value are clamped
            Assert.Equal("#FF0000", ColorWheel.FromHsv(0f, 2f, 2f).RgbHex());
            Assert.Equal("#000000", ColorWheel.FromHsv(0f, -1f, -1f).RgbHex());
        }

        [Fact]
        public void Rgb_round_trips_through_hsv()
        {
            foreach (UiColor c in new[]
            {
                new UiColor(1f, 0f, 0f), new UiColor(0f, 1f, 0f), new UiColor(0f, 0f, 1f), new UiColor(1f, 1f, 0f),
                new UiColor(0f, 1f, 1f), new UiColor(1f, 0f, 1f), new UiColor(0.94f, 0.52f, 0.24f),
                new UiColor(0.09f, 0.09f, 0.09f), new UiColor(0.50f, 0.31f, 0.20f), new UiColor(0.16f, 0.91f, 0.96f),
            })
            {
                float h, s, v;
                ColorWheel.ToHsv(c, out h, out s, out v);
                Assert.InRange(h, 0f, 0.99999f);
                Assert.InRange(s, 0f, 1f);
                Assert.InRange(v, 0f, 1f);
                Assert.Equal(c.RgbHex(), ColorWheel.FromHsv(h, s, v).RgbHex());
            }

            float greyH, greyS, greyV;
            ColorWheel.ToHsv(UiColor.Hex("#808080"), out greyH, out greyS, out greyV);
            Assert.Equal(0f, greyH);
            Assert.Equal(0f, greyS);
            Assert.Equal(128f / 255f, greyV, 4);

            float blackH, blackS, blackV;
            ColorWheel.ToHsv(UiColor.Hex("#000000"), out blackH, out blackS, out blackV);
            Assert.Equal(0f, blackH);
            Assert.Equal(0f, blackS);
            Assert.Equal(0f, blackV);

            float redH, redS, redV;
            ColorWheel.ToHsv(UiColor.Hex("#FF0000"), out redH, out redS, out redV);
            Assert.Equal(0f, redH);
            Assert.Equal(1f, redS);
            Assert.Equal(1f, redV);
        }

        [Fact]
        public void Hue_runs_anticlockwise_from_red_at_the_right()
        {
            Assert.Equal(0f, ColorWheel.HueAt(1f, 0f), 4);
            Assert.Equal(0.25f, ColorWheel.HueAt(0f, -1f), 4);
            Assert.Equal(0.5f, ColorWheel.HueAt(-1f, 0f), 4);
            Assert.Equal(0.75f, ColorWheel.HueAt(0f, 1f), 4);
            foreach (float hue in new[] { 0f, 0.08f, 0.1667f, 0.25f, 0.3333f, 0.5f, 0.66f, 0.75f, 0.9f })
            {
                float x, y;
                ColorWheel.HuePoint(hue, ColorWheel.RingRadius, out x, out y);
                Assert.Equal((double)ColorWheel.RingRadius, Math.Sqrt(x * x + y * y), 4);
                float back = ColorWheel.HueAt(x, y);
                float diff = Math.Abs(back - hue);
                Assert.True(Math.Min(diff, 1f - diff) < 0.001f, "hue " + hue + " came back as " + back);
            }
        }

        [Fact]
        public void Wheel_zones_tell_the_ring_the_square_and_nothing_apart()
        {
            Assert.Equal(ColorWheel.Zone.Square, ColorWheel.ZoneAt(0f, 0f));
            Assert.Equal(ColorWheel.Zone.Square, ColorWheel.ZoneAt(ColorWheel.SquareHalf, ColorWheel.SquareHalf));
            Assert.Equal(ColorWheel.Zone.Square, ColorWheel.ZoneAt(-ColorWheel.SquareHalf, -ColorWheel.SquareHalf));
            Assert.Equal(ColorWheel.Zone.Ring, ColorWheel.ZoneAt(ColorWheel.RingRadius, 0f));
            Assert.Equal(ColorWheel.Zone.Ring, ColorWheel.ZoneAt(0f, -ColorWheel.RingRadius));
            Assert.Equal(ColorWheel.Zone.Ring, ColorWheel.ZoneAt(-ColorWheel.RingRadius, 0f));
            Assert.Equal(ColorWheel.Zone.Ring, ColorWheel.ZoneAt(0f, ColorWheel.RingRadius));
            Assert.Equal(ColorWheel.Zone.None, ColorWheel.ZoneAt(0.56f, 0f));
            Assert.Equal(ColorWheel.Zone.None, ColorWheel.ZoneAt(0.42f, 0.42f));
            // the square's corners stay inside the ring's inner edge
            Assert.True(Math.Sqrt(2f * ColorWheel.SquareHalf * ColorWheel.SquareHalf) < ColorWheel.InnerRadius);
        }

        [Fact]
        public void Square_maps_saturation_left_to_right_and_brightness_top_to_bottom()
        {
            foreach (float s in new[] { 0f, 0.25f, 0.5f, 1f })
                foreach (float v in new[] { 0f, 0.3f, 1f })
                {
                    float x, y, s2, v2;
                    ColorWheel.SquarePoint(s, v, out x, out y);
                    ColorWheel.SquareAt(x, y, out s2, out v2);
                    Assert.Equal(s, s2, 4);
                    Assert.Equal(v, v2, 4);
                }
            float nx, ny;
            ColorWheel.SquarePoint(0f, 1f, out nx, out ny);
            Assert.Equal(-ColorWheel.SquareHalf, nx, 4);
            Assert.Equal(-ColorWheel.SquareHalf, ny, 4);
            ColorWheel.SquarePoint(1f, 0f, out nx, out ny);
            Assert.Equal(ColorWheel.SquareHalf, nx, 4);
            Assert.Equal(ColorWheel.SquareHalf, ny, 4);
            float sClamp, vClamp;
            ColorWheel.SquareAt(-10f, -10f, out sClamp, out vClamp);
            Assert.Equal(0f, sClamp);
            Assert.Equal(1f, vClamp);
            ColorWheel.SquareAt(10f, 10f, out sClamp, out vClamp);
            Assert.Equal(1f, sClamp);
            Assert.Equal(0f, vClamp);
            // beyond the square during a drag the value follows the pointer clamped to its edges
            ColorWheel.SquareAt(0.5f, -0.5f, out sClamp, out vClamp);
            Assert.Equal(1f, sClamp);
            Assert.Equal(1f, vClamp);
        }

        [Fact]
        public void Ring_texture_is_opaque_on_the_ring_with_hues_around_it_and_clear_elsewhere()
        {
            const int n = 101; // odd, so the middle row and column pass exactly through the centre
            byte[] px = ColorWheel.RingRgba(n);
            Assert.Equal(n * n * 4, px.Length);
            Assert.Equal(0, Alpha(px, n, 50, 50));   // the square's middle is clear
            Assert.Equal(0, Alpha(px, n, 0, 0));     // corner outside the ring
            Assert.Equal(0, Alpha(px, n, 100, 100));
            Assert.Equal(255, Alpha(px, n, 93, 50)); // right of the ring, hue 0: red
            AssertRange(px, n, 93, 50, 200, 255, 0, 40, 0, 40);
            Assert.Equal(255, Alpha(px, n, 50, 7));  // top of the ring, hue 0.25: half red, full green, no blue
            AssertRange(px, n, 50, 7, 100, 160, 230, 255, 0, 20);
            Assert.Equal(255, Alpha(px, n, 7, 50));  // left: hue 0.5, cyan
            AssertRange(px, n, 7, 50, 0, 30, 230, 255, 230, 255);
            Assert.Equal(255, Alpha(px, n, 50, 93)); // bottom: hue 0.75, violet
            AssertRange(px, n, 50, 93, 100, 160, 0, 30, 230, 255);
            // across the ring's edge the alpha is partial (anti-aliasing)
            Assert.True(Alpha(px, n, 100, 50) < 255 || Alpha(px, n, 99, 50) < 255);
        }

        [Fact]
        public void Square_texture_runs_from_white_through_the_hue_to_black()
        {
            const int n = 40;
            byte[] px = ColorWheel.SquareRgba(0f, n); // red
            Assert.Equal(n * n * 4, px.Length);
            for (int i = 3; i < px.Length; i += 4) Assert.Equal(255, px[i]);
            // top left: almost white (no saturation, full brightness)
            AssertRange(px, n, 0, 0, 240, 255, 240, 255, 240, 255);
            // top right: almost pure red
            AssertRange(px, n, n - 1, 0, 240, 255, 0, 12, 0, 12);
            // bottom: dark whatever the saturation
            AssertRange(px, n, n - 1, n - 1, 0, 12, 0, 12, 0, 12);
            AssertRange(px, n, 0, n - 1, 0, 12, 0, 12, 0, 12);

            byte[] green = ColorWheel.SquareRgba(1f / 3f, n);
            AssertRange(green, n, n - 1, 0, 0, 12, 240, 255, 0, 12);
            byte[] blue = ColorWheel.SquareRgba(2f / 3f, n);
            AssertRange(blue, n, n - 1, 0, 0, 12, 0, 12, 240, 255);
        }

        [Fact]
        public void Square_texture_can_be_filled_into_a_reused_buffer()
        {
            const int n = 40;
            byte[] buffer = new byte[n * n * 4];
            ColorWheel.SquareRgba(2f / 3f, n, buffer);
            Assert.Equal(ColorWheel.SquareRgba(2f / 3f, n), buffer);
            Assert.Throws<System.ArgumentException>(() => ColorWheel.SquareRgba(0f, n, new byte[n * n * 4 - 1]));
        }

        static int Alpha(byte[] px, int size, int x, int y)
        {
            return px[(y * size + x) * 4 + 3];
        }

        static void AssertRange(byte[] px, int size, int x, int y, int r0, int r1, int g0, int g1, int b0, int b1)
        {
            int i = (y * size + x) * 4;
            Assert.InRange(px[i], r0, r1);
            Assert.InRange(px[i + 1], g0, g1);
            Assert.InRange(px[i + 2], b0, b1);
        }
    }
}
