using System;
using UnityEngine;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.State;

namespace WTTG2MP.Game.Modes.Director
{
    /// <summary>
    /// The director's side of the hacker's PC screen (protocol 1.14): asks for it while the view is open (repeated, so a resumed
    /// link goes on by itself) and puts the received tiles into one texture.
    /// </summary>
    internal sealed class PcScreenView
    {
        readonly Func<IMessage, bool> send;
        Texture2D picture, atlas;
        bool asked;
        double askedAt = -10;

        public PcScreenView(Func<IMessage, bool> send)
        {
            this.send = send;
        }

        /// <summary>The director opened the view.</summary>
        public bool Open;
        /// <summary>The picture; null before the first tiles.</summary>
        public Texture2D Picture { get { return picture; } }
        /// <summary>The hacker's screen, width over height.</summary>
        public float Aspect { get; private set; } = 16f / 9f;
        public PcScreenStatus Status { get; private set; }
        /// <summary>His cursor, 0-1 from the bottom left; null while he is not at the PC.</summary>
        public Vector2? Cursor { get; private set; }
        public int Received { get; private set; }

        public void Update(bool watching)
        {
            double now = MpSession.Now;
            if (!watching)
            {
                if (asked) send(new PcScreenWatchMsg { On = false });
                asked = false;
                Clear();
                return;
            }
            if (asked && now - askedAt < PcScreenWatchMsg.RepeatSeconds) return;
            asked = send(new PcScreenWatchMsg { On = true });
            askedAt = now;
        }

        public void Handle(PcScreenMsg m)
        {
            if (!asked) return; // still on its way when the view closed
            Status = m.Status;
            if (m.Status != PcScreenStatus.Ok)
            {
                Clear();
                Status = m.Status;
                return;
            }
            if (m.Fresh || picture == null || picture.width != m.Width || picture.height != m.Height)
            {
                if (!m.Fresh) return; // tiles of a picture this side never got
                Clear();
                picture = new Texture2D(m.Width, m.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                picture.SetPixels32(new Color32[m.Width * m.Height]);
            }
            Aspect = (float)m.ScreenW / m.ScreenH;
            Cursor = m.CursorX == PcScreenMsg.NoCursor ? (Vector2?)null : new Vector2(m.CursorX / 65534f, m.CursorY / 65534f);
            Received++;
            if (m.Tiles.Count == 0) return;
            if (atlas == null) atlas = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (!atlas.LoadImage(m.Jpeg)) return;
            Color32[] px = atlas.GetPixels32();
            var tile = new Color32[ScreenTiler.Tile * ScreenTiler.Tile];
            int cols = m.Width / ScreenTiler.Tile;
            for (int k = 0; k < m.Tiles.Count; k++)
            {
                ScreenTiler.CopyTile(px, k, atlas.width, tile, 0, ScreenTiler.Tile);
                int t = m.Tiles[k];
                picture.SetPixels32(t % cols * ScreenTiler.Tile, t / cols * ScreenTiler.Tile, ScreenTiler.Tile, ScreenTiler.Tile, tile);
            }
            picture.Apply(false);
        }

        void Clear()
        {
            if (picture != null) UnityEngine.Object.Destroy(picture);
            if (atlas != null) UnityEngine.Object.Destroy(atlas);
            picture = atlas = null;
            Cursor = null;
            Status = PcScreenStatus.Ok;
        }
    }
}
