using System.Collections.Generic;
using System.Linq;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.State;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    /// <summary>The hacker's PC screen for the director (protocol 1.14): only changed tiles go out and the other side gets the same picture.</summary>
    public class ScreenTilesTests
    {
        const int T = ScreenTiler.Tile;

        static int[] Noise(int w, int h, int seed)
        {
            var r = new System.Random(seed);
            var f = new int[w * h];
            for (int i = 0; i < f.Length; i++) f[i] = r.Next();
            return f;
        }

        static void Unpack(int[] atlas, List<ushort> tiles, int[] picture, int w)
        {
            int aw, ah;
            ScreenTiler.AtlasSize(tiles.Count, out aw, out ah);
            Assert.Equal(aw * ah, atlas.Length);
            for (int k = 0; k < tiles.Count; k++) ScreenTiler.CopyTile(atlas, k, aw, picture, tiles[k], w);
        }

        [Fact]
        public void Only_changed_tiles_are_taken_and_rebuild_the_picture()
        {
            const int w = 6 * T, h = 4 * T;
            var t = new ScreenTiler();
            int[] a = Noise(w, h, 1), seen = new int[w * h];
            Assert.True(t.Fresh);
            List<ushort> all = t.Take(a, w, h);
            Assert.False(t.Fresh);
            Assert.Equal(24, all.Count);
            Unpack(ScreenTiler.Pack(a, w, all), all, seen, w);
            Assert.Equal(a, seen);
            Assert.Empty(t.Take(a, w, h));

            var b = (int[])a.Clone();
            b[(2 * T + 5) * w + 3 * T + 7] ^= 1; // column 3, row 2
            List<ushort> one = t.Take(b, w, h);
            Assert.Equal(new ushort[] { 2 * 6 + 3 }, one.ToArray());
            Unpack(ScreenTiler.Pack(b, w, one), one, seen, w);
            Assert.Equal(b, seen);

            t.Reset();
            Assert.Equal(24, t.Take(b, w, h).Count);
        }

        [Fact]
        public void A_big_change_comes_in_bounded_parts_and_starves_no_tile()
        {
            const int w = 40 * T, h = 22 * T;
            var t = new ScreenTiler();
            var got = new HashSet<ushort>();
            // every tile changes in every frame: each is still taken once before any comes again
            for (int k = 0; k < 880 / ScreenTiler.MaxTiles; k++)
            {
                List<ushort> l = t.Take(Noise(w, h, k), w, h);
                Assert.Equal(ScreenTiler.MaxTiles, l.Count);
                Assert.True(l.All(got.Add));
            }
        }

        [Theory]
        [InlineData(1920, 1080, 1280, 704)]
        [InlineData(3440, 1440, 1280, 544)]
        [InlineData(1024, 768, 1024, 768)]
        [InlineData(10, 10, 32, 32)]
        public void The_frame_is_whole_tiles(int sw, int sh, int w, int h)
        {
            int fw, fh;
            ScreenTiler.FrameSize(sw, sh, 1280, out fw, out fh);
            Assert.Equal(w, fw);
            Assert.Equal(h, fh);
            Assert.True(ScreenTiler.ValidSize(fw, fh));
        }

        // a JPEG's start with an APP0 block before the frame header; only the size is read
        static byte[] Jpeg(int w, int h)
        {
            return new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0, 4, 1, 2, 0xFF, 0xC0, 0, 11, 8, (byte)(h >> 8), (byte)h, (byte)(w >> 8), (byte)w, 1, 1, 0x11, 0 };
        }

        static PcScreenMsg Msg()
        {
            return new PcScreenMsg { Fresh = true, Width = 1280, Height = 704, ScreenW = 1920, ScreenH = 1080, CursorX = 5, CursorY = 6, Tiles = new List<ushort> { 0, 879 }, Jpeg = Jpeg(2 * T, T) };
        }

        static IMessage RoundTrip(IMessage m)
        {
            MsgType t;
            return Codec.Decode(Codec.Encode(m), out t);
        }

        [Fact]
        public void The_messages_travel()
        {
            var b = (PcScreenMsg)RoundTrip(Msg());
            Assert.True(b.Fresh);
            Assert.Equal(1280, b.Width);
            Assert.Equal(1080, b.ScreenH);
            Assert.Equal(6, b.CursorY);
            Assert.Equal(new ushort[] { 0, 879 }, b.Tiles.ToArray());
            Assert.Equal(Msg().Jpeg, b.Jpeg);
            Assert.Equal(PcScreenStatus.PcOff, ((PcScreenMsg)RoundTrip(new PcScreenMsg { Status = PcScreenStatus.PcOff })).Status);
            Assert.True(((PcScreenWatchMsg)RoundTrip(new PcScreenWatchMsg { On = true })).On);
        }

        [Fact]
        public void A_bad_picture_is_a_protocol_error()
        {
            PcScreenMsg m = Msg();
            m.Tiles[1] = 880; // outside the picture
            Assert.Throws<ProtocolException>(() => RoundTrip(m));
            m = Msg();
            m.Width = 1281;
            Assert.Throws<ProtocolException>(() => RoundTrip(m));
            m = Msg();
            m.Jpeg = Jpeg(30000, 30000); // would be decoded to gigabytes
            Assert.Throws<ProtocolException>(() => RoundTrip(m));
            m = Msg();
            m.Jpeg = new byte[0];
            Assert.Throws<ProtocolException>(() => RoundTrip(m));
        }
    }
}
