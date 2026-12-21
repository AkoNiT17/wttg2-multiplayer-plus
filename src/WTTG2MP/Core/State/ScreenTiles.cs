using System;
using System.Collections.Generic;

namespace WTTG2MP.Core.State
{
    /// <summary>
    /// The hacker's PC screen as the director sees it (mode B): the picture is cut into square tiles and only the tiles that
    /// changed since they were last sent go out, packed into one small atlas (one JPEG header, not one per tile). Pixels are
    /// RGBA32 as ints, rows bottom-up as Unity keeps them, on both sides.
    /// </summary>
    public sealed class ScreenTiler
    {
        /// <summary>A multiple of the JPEG block (16 with subsampled colour), so tiles do not bleed into their atlas neighbours.</summary>
        public const int Tile = 32;
        /// <summary>The most tiles of one message: bounds its size and the host's encoding time; the rest follow in the next ones.</summary>
        public const int MaxTiles = 192;
        const int AtlasColumns = 16;
        public const int MaxSide = 2048;

        int[] sent;
        bool[] known;
        int width, height, next;

        /// <summary>Forgets what was sent: the next pass sends every tile again.</summary>
        public void Reset()
        {
            known = null;
        }

        /// <summary>The next <see cref="Take"/> starts a new picture.</summary>
        public bool Fresh { get { return known == null; } }

        /// <summary>
        /// The changed tiles of a frame, at most <see cref="MaxTiles"/>, remembered as sent. The scan goes on where the last one
        /// stopped, so a part that always changes cannot starve the others.
        /// </summary>
        public List<ushort> Take(int[] frame, int w, int h)
        {
            if (!ValidSize(w, h) || frame.Length != w * h) throw new ArgumentException("bad screen frame " + w + "x" + h);
            int count = w / Tile * (h / Tile);
            if (known == null || w != width || h != height)
            {
                width = w;
                height = h;
                sent = new int[w * h];
                known = new bool[count];
                next = 0;
            }
            var l = new List<ushort>();
            int start = next;
            for (int k = 0; k < count && l.Count < MaxTiles; k++)
            {
                int i = (start + k) % count;
                if (known[i] && Same(frame, i)) continue;
                CopyTile(frame, i, w, sent, i, w);
                known[i] = true;
                l.Add((ushort)i);
                next = (i + 1) % count;
            }
            return l;
        }

        bool Same(int[] frame, int tile)
        {
            int at = Origin(tile, width);
            for (int y = 0; y < Tile; y++, at += width)
                for (int x = at; x < at + Tile; x++)
                    if (frame[x] != sent[x]) return false;
            return true;
        }

        public static bool ValidSize(int w, int h)
        {
            return w >= Tile && h >= Tile && w <= MaxSide && h <= MaxSide && w % Tile == 0 && h % Tile == 0;
        }

        /// <summary>The picture sent for a screen: at most <paramref name="maxWidth"/> wide, both sides whole tiles.</summary>
        public static void FrameSize(int screenW, int screenH, int maxWidth, out int w, out int h)
        {
            w = Snap(Math.Min(screenW, maxWidth));
            h = Snap((double)w * screenH / Math.Max(1, screenW));
        }

        static int Snap(double v)
        {
            return Math.Max(1, Math.Min(MaxSide / Tile, (int)Math.Round(v / Tile))) * Tile;
        }

        public static void AtlasSize(int tiles, out int w, out int h)
        {
            w = Math.Min(tiles, AtlasColumns) * Tile;
            h = (tiles + AtlasColumns - 1) / AtlasColumns * Tile;
        }

        /// <summary>Copies the tiles of <paramref name="frame"/> into an atlas of <see cref="AtlasSize"/> (unused cells are 0).</summary>
        public static int[] Pack(int[] frame, int w, IList<ushort> tiles)
        {
            int aw, ah;
            AtlasSize(tiles.Count, out aw, out ah);
            var atlas = new int[aw * ah];
            for (int k = 0; k < tiles.Count; k++) CopyTile(frame, tiles[k], w, atlas, k, aw);
            return atlas;
        }

        /// <summary>Copies tile <paramref name="from"/> of a picture <paramref name="srcW"/> wide to tile <paramref name="to"/> of another.</summary>
        public static void CopyTile<T>(T[] src, int from, int srcW, T[] dst, int to, int dstW)
        {
            int s = Origin(from, srcW), d = Origin(to, dstW);
            for (int y = 0; y < Tile; y++, s += srcW, d += dstW) Array.Copy(src, s, dst, d, Tile);
        }

        static int Origin(int tile, int w)
        {
            int cols = w / Tile;
            return tile / cols * Tile * w + tile % cols * Tile;
        }

        /// <summary>The size in a JPEG's frame header, read before the picture is decoded; false when there is none.</summary>
        public static bool JpegSize(byte[] b, out int w, out int h)
        {
            w = h = 0;
            if (b == null || b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return false;
            int i = 2;
            while (i + 9 <= b.Length)
            {
                if (b[i] != 0xFF) return false;
                int m = b[i + 1];
                if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
                {
                    h = b[i + 5] << 8 | b[i + 6];
                    w = b[i + 7] << 8 | b[i + 8];
                    return true;
                }
                i += 2 + (b[i + 2] << 8 | b[i + 3]);
            }
            return false;
        }
    }
}
