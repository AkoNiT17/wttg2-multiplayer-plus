using System;

namespace WTTG2MP.Core.Ui
{
    /// <summary>
    /// The maths and textures behind the interface colour picker (R158): an HSV colour wheel with a hue ring (hue 0,
    /// red, at the right; the hue rises counter-clockwise) and a saturation/brightness square inside it. Positions and
    /// radii are fractions of the wheel's size measured from its centre, x to the right and y down (the screen).
    /// Nothing here needs Unity; the game side turns the RGBA buffers into textures and the points into pointer
    /// handling, so the conversion and hit testing are unit-tested.
    /// </summary>
    public static class ColorWheel
    {
        /// <summary>The outer edge of the hue ring.</summary>
        public const float OuterRadius = 0.49f;
        /// <summary>The inner edge of the hue ring (outside the corners of the square).</summary>
        public const float InnerRadius = 0.375f;
        /// <summary>Half the side of the saturation/brightness square, centred in the wheel.</summary>
        public const float SquareHalf = 0.25f;
        /// <summary>The middle of the hue ring, where its marker sits.</summary>
        public const float RingRadius = (OuterRadius + InnerRadius) * 0.5f;

        public enum Zone
        {
            None,
            Ring,
            Square,
        }

        /// <summary>Hue to [0, 1): negative and greater than one values wrap round.</summary>
        public static float WrapHue(float h)
        {
            h = h - (float)Math.Floor(h);
            return h >= 1f ? 0f : h;
        }

        static float Clamp01(float v)
        {
            return v < 0f ? 0f : v > 1f ? 1f : v;
        }

        /// <summary>HSV (hue 0..1 wrapping, saturation and value 0..1) to an opaque colour.</summary>
        public static UiColor FromHsv(float h, float s, float v)
        {
            h = WrapHue(h);
            s = Clamp01(s);
            v = Clamp01(v);
            float h6 = h * 6f;
            int i = (int)Math.Floor(h6) % 6;
            float f = h6 - (float)Math.Floor(h6);
            float p = v * (1f - s);
            float q = v * (1f - f * s);
            float t = v * (1f - (1f - f) * s);
            switch (i)
            {
                case 0: return new UiColor(v, t, p, 1f);
                case 1: return new UiColor(q, v, p, 1f);
                case 2: return new UiColor(p, v, t, 1f);
                case 3: return new UiColor(p, q, v, 1f);
                case 4: return new UiColor(t, p, v, 1f);
                default: return new UiColor(v, p, q, 1f);
            }
        }

        /// <summary>Red, green and blue of <paramref name="c"/> as hue (0..1), saturation and value (0..1).</summary>
        public static void ToHsv(UiColor c, out float h, out float s, out float v)
        {
            float r = Clamp01(c.R), g = Clamp01(c.G), b = Clamp01(c.B);
            float max = Math.Max(r, Math.Max(g, b));
            float min = Math.Min(r, Math.Min(g, b));
            float delta = max - min;
            v = max;
            s = max <= 0f ? 0f : delta / max;
            if (delta <= 0f)
            {
                h = 0f;
                return;
            }
            if (max == r) h = ((g - b) / delta) / 6f;
            else if (max == g) h = (2f + (b - r) / delta) / 6f;
            else h = (4f + (r - g) / delta) / 6f;
            h = WrapHue(h);
        }

        /// <summary>What a point of the wheel is over: the square inside, the hue ring, or nothing.</summary>
        public static Zone ZoneAt(float nx, float ny)
        {
            if (Math.Abs(nx) <= SquareHalf && Math.Abs(ny) <= SquareHalf) return Zone.Square;
            float r = (float)Math.Sqrt(nx * nx + ny * ny);
            return r >= InnerRadius - 0.02f && r <= OuterRadius + 0.02f ? Zone.Ring : Zone.None;
        }

        /// <summary>The hue of a point on the wheel (the angle about the centre, counter-clockwise from the right).</summary>
        public static float HueAt(float nx, float ny)
        {
            double a = Math.Atan2(-ny, nx);
            if (a < 0.0) a += 2.0 * Math.PI;
            return WrapHue((float)(a / (2.0 * Math.PI)));
        }

        /// <summary>The point at <paramref name="hue"/> on a circle of <paramref name="radius"/> about the centre.</summary>
        public static void HuePoint(float hue, float radius, out float nx, out float ny)
        {
            double a = WrapHue(hue) * 2.0 * Math.PI;
            nx = (float)(Math.Cos(a) * radius);
            ny = -(float)(Math.Sin(a) * radius);
        }

        /// <summary>The point in the square for saturation (left 0 to right 1) and brightness (bottom 0 to top 1).</summary>
        public static void SquarePoint(float s, float v, out float nx, out float ny)
        {
            nx = (Clamp01(s) - 0.5f) * 2f * SquareHalf;
            ny = (0.5f - Clamp01(v)) * 2f * SquareHalf;
        }

        /// <summary>Saturation and brightness at a point of the square, clamped to its edges.</summary>
        public static void SquareAt(float nx, float ny, out float s, out float v)
        {
            s = Clamp01((nx + SquareHalf) / (2f * SquareHalf));
            v = Clamp01((SquareHalf - ny) / (2f * SquareHalf));
        }

        static byte Byte(float c)
        {
            int v = (int)Math.Round(Clamp01(c) * 255f);
            return (byte)v;
        }

        /// <summary>
        /// The hue ring as RGBA pixels, row 0 at the top: opaque on the ring (its hue follows the angle), transparent
        /// elsewhere, with a one-pixel anti-aliased edge.
        /// </summary>
        public static byte[] RingRgba(int size)
        {
            if (size <= 0) throw new ArgumentException("wheel size must be positive");
            var px = new byte[size * size * 4];
            float aa = 1f / size;
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size - 0.5f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size - 0.5f;
                    float r = (float)Math.Sqrt(nx * nx + ny * ny);
                    float cov = Clamp01((r - InnerRadius) / aa + 0.5f) * Clamp01((OuterRadius - r) / aa + 0.5f);
                    if (cov <= 0f) continue;
                    UiColor c = FromHsv(HueAt(nx, ny), 1f, 1f);
                    int i = (y * size + x) * 4;
                    px[i] = Byte(c.R);
                    px[i + 1] = Byte(c.G);
                    px[i + 2] = Byte(c.B);
                    px[i + 3] = Byte(cov);
                }
            }
            return px;
        }

        /// <summary>
        /// The saturation/brightness square for one hue as opaque RGBA pixels, row 0 at the top: white at the top left
        /// (no saturation), the pure hue at the top right, black along the bottom.
        /// </summary>
        public static byte[] SquareRgba(float hue, int size)
        {
            if (size <= 0) throw new ArgumentException("square size must be positive");
            var px = new byte[size * size * 4];
            SquareRgba(hue, size, px);
            return px;
        }

        /// <summary>Fills an existing RGBA buffer with the saturation/brightness square (no allocation per hue change).</summary>
        public static void SquareRgba(float hue, int size, byte[] px)
        {
            if (size <= 0) throw new ArgumentException("square size must be positive");
            if (px == null || px.Length < size * size * 4) throw new ArgumentException("the buffer is too small for the square", "px");
            hue = WrapHue(hue);
            for (int y = 0; y < size; y++)
            {
                float v = 1f - (y + 0.5f) / size;
                for (int x = 0; x < size; x++)
                {
                    float s = (x + 0.5f) / size;
                    UiColor c = FromHsv(hue, s, v);
                    int i = (y * size + x) * 4;
                    px[i] = Byte(c.R);
                    px[i + 1] = Byte(c.G);
                    px[i + 2] = Byte(c.B);
                    px[i + 3] = 255;
                }
            }
        }
    }
}
