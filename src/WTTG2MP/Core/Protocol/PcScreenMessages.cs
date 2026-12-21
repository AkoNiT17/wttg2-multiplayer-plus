using System.Collections.Generic;
using System.IO;
using WTTG2MP.Core.State;

namespace WTTG2MP.Core.Protocol
{
    public enum PcScreenStatus : byte
    {
        Ok = 0,
        /// <summary>The host does not share the screen (his config).</summary>
        NotShared = 1,
        PcOff = 2,
        /// <summary>The host's game gave no picture.</summary>
        Failed = 3,
    }

    /// <summary>
    /// Director -> host (protocol 1.14, mode B): he watches the hacker's PC screen. Repeated every <see cref="RepeatSeconds"/> while he
    /// does; the host stops after <see cref="TimeoutSeconds"/> without one, so nothing is captured or sent for nobody.
    /// </summary>
    public sealed class PcScreenWatchMsg : IMessage
    {
        public const double RepeatSeconds = 2, TimeoutSeconds = 7;

        public bool On;

        public MsgType Type { get { return MsgType.PcScreenWatch; } }

        public void Write(BinaryWriter w) { w.Write(On); }

        public void Read(BinaryReader r) { On = r.ReadBoolean(); }
    }

    /// <summary>
    /// Host -> director (protocol 1.14, mode B): the parts of the hacker's PC screen that changed (<see cref="ScreenTiler"/>), as one JPEG
    /// atlas, and his mouse cursor (it is not part of the game's picture). The order of the messages matters; the link keeps it.
    /// </summary>
    public sealed class PcScreenMsg : IMessage
    {
        public const byte FormatVersion = 1;
        public const ushort NoCursor = 65535;
        const int MaxJpeg = 512 * 1024;

        public PcScreenStatus Status;
        /// <summary>A new picture starts: forget the old one.</summary>
        public bool Fresh;
        /// <summary>The picture's size in pixels, whole tiles.</summary>
        public ushort Width, Height;
        /// <summary>The real screen's size (its shape: the picture is rounded to whole tiles).</summary>
        public ushort ScreenW, ScreenH;
        /// <summary>The cursor from the bottom left, 0-65534 over the screen; <see cref="NoCursor"/> while he is not at the PC.</summary>
        public ushort CursorX = NoCursor, CursorY = NoCursor;
        public List<ushort> Tiles = new List<ushort>();
        public byte[] Jpeg = new byte[0];

        public MsgType Type { get { return MsgType.PcScreen; } }

        public void Write(BinaryWriter w)
        {
            w.Write(FormatVersion);
            w.Write((byte)Status);
            if (Status != PcScreenStatus.Ok) return;
            w.Write(Fresh);
            w.Write(Width);
            w.Write(Height);
            w.Write(ScreenW);
            w.Write(ScreenH);
            w.Write(CursorX);
            w.Write(CursorY);
            w.Write((ushort)Tiles.Count);
            foreach (ushort t in Tiles) w.Write(t);
            w.Write(Jpeg.Length);
            w.Write(Jpeg);
        }

        public void Read(BinaryReader r)
        {
            byte v = r.ReadByte();
            if (v < 1) throw new IOException("bad pc screen version " + v);
            Status = (PcScreenStatus)r.ReadByte();
            if (Status != PcScreenStatus.Ok) return;
            Fresh = r.ReadBoolean();
            Width = r.ReadUInt16();
            Height = r.ReadUInt16();
            if (!ScreenTiler.ValidSize(Width, Height)) throw new IOException("bad pc screen size " + Width + "x" + Height);
            ScreenW = r.ReadUInt16();
            ScreenH = r.ReadUInt16();
            if (ScreenW == 0 || ScreenH == 0) throw new IOException("bad pc screen shape");
            CursorX = r.ReadUInt16();
            CursorY = r.ReadUInt16();
            int n = r.ReadUInt16();
            if (n > ScreenTiler.MaxTiles) throw new IOException("too many screen tiles " + n);
            int all = Width / ScreenTiler.Tile * (Height / ScreenTiler.Tile);
            Tiles.Clear();
            for (int i = 0; i < n; i++)
            {
                ushort t = r.ReadUInt16();
                if (t >= all) throw new IOException("bad screen tile " + t);
                Tiles.Add(t);
            }
            int len = r.ReadInt32();
            if (len < 0 || len > MaxJpeg || (len == 0) != (n == 0)) throw new IOException("bad screen picture length " + len);
            Jpeg = r.ReadBytes(len);
            if (Jpeg.Length != len) throw new EndOfStreamException();
            if (n == 0) return;
            int w, h, aw, ah;
            ScreenTiler.AtlasSize(n, out aw, out ah);
            if (!ScreenTiler.JpegSize(Jpeg, out w, out h) || w != aw || h != ah) throw new IOException("bad screen picture");
        }
    }
}
