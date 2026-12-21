using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.State;

namespace WTTG2MP.Game.Modes.Director
{
    /// <summary>
    /// The hacker's PC screen for the director (mode B, protocol 1.14, host side): while he watches, the game's computer camera is
    /// tapped a few times a second (<see cref="ScreenTap"/>; it draws to the monitor's texture or, while the hacker sits at the PC,
    /// straight to the screen), the picture is shrunk on the GPU, read back without stalling the frame and only its changed tiles
    /// are sent (<see cref="ScreenTiler"/>). Only the game's PC is captured, never the real desktop. Nothing runs while nobody watches.
    /// </summary>
    internal sealed class PcScreenHost
    {
        const int MaxWidth = 1280;
        const double Interval = 0.2;
        /// <summary>The most the pictures may take of the link, bytes per second (the game's own messages share it).</summary>
        const double MaxRate = 150 * 1024;
        const int JpegQuality = 75;
        const double TapTimeout = 2;

        readonly Func<IMessage, bool> send;
        readonly ScreenTiler tiler = new ScreenTiler();
        double watchUntil = -1, nextAt, tappedAt;
        ScreenTap tap;
        RenderTexture small;
        Texture2D atlas, syncRead;
        int[] frame;
        int screenW, screenH, readErrors;
        bool tapping, reading;
        AsyncGPUReadbackRequest request;
        PcScreenStatus lastStatus;
        ushort lastX = PcScreenMsg.NoCursor, lastY = PcScreenMsg.NoCursor;

        public PcScreenHost(Func<IMessage, bool> send)
        {
            this.send = send;
        }

        public bool Watched { get { return watchUntil >= 0; } }
        public int PicturesSent { get; private set; }

        public void Handle(PcScreenWatchMsg m)
        {
            if (!m.On)
            {
                Stop();
                return;
            }
            if (!Watched)
            {
                Restart();
                nextAt = 0;
                MpLog.Info("director: he watches the hacker's PC screen (" + (SystemInfo.supportsAsyncGPUReadback ? "async" : "direct") + " read)");
            }
            watchUntil = MpSession.Now + PcScreenWatchMsg.TimeoutSeconds;
        }

        /// <summary>A new or resumed director: he has no picture yet.</summary>
        public void Restart()
        {
            tiler.Reset();
            lastStatus = PcScreenStatus.Ok;
        }

        public void Update(bool live)
        {
            if (!Watched) return;
            double now = MpSession.Now;
            if (!live || now > watchUntil)
            {
                Stop();
                return;
            }
            PcScreenStatus st = !Plugin.Instance.Cfg.DirectorShareScreen.Value ? PcScreenStatus.NotShared
                : ComputerPowerHook.Ins == null || !ComputerPowerHook.Ins.PowerOn || EnvironmentManager.PowerState != POWER_STATE.ON ? PcScreenStatus.PcOff
                : PcScreenStatus.Ok;
            if (st != PcScreenStatus.Ok)
            {
                Tell(st);
                return;
            }
            try
            {
                Step(now);
            }
            catch (Exception e)
            {
                MpLog.Warn("director: the PC screen could not be read: " + e.Message);
                Release();
                Tell(PcScreenStatus.Failed);
                nextAt = now + 5;
            }
        }

        /// <summary>A reason instead of a picture, once; the picture starts anew after it.</summary>
        void Tell(PcScreenStatus st)
        {
            if (lastStatus == st) return;
            if (!send(new PcScreenMsg { Status = st })) return;
            tiler.Reset();
            lastStatus = st;
        }

        void Step(double now)
        {
            if (reading)
            {
                if (!request.done) return;
                reading = false;
                if (request.hasError)
                {
                    readErrors++;
                    return;
                }
                readErrors = 0;
                request.GetData<int>().CopyTo(frame);
                SendFrame(now);
                return;
            }
            if (tapping)
            {
                if (tap != null && tap.Taken)
                {
                    tapping = false;
                    if (SystemInfo.supportsAsyncGPUReadback && readErrors < 5)
                    {
                        request = AsyncGPUReadback.Request(small, 0, TextureFormat.RGBA32);
                        reading = true;
                    }
                    else
                    {
                        ReadNow();
                        SendFrame(now);
                    }
                }
                else if (now - tappedAt > TapTimeout) throw new InvalidOperationException("the computer camera draws nothing");
                return;
            }
            if (now < nextAt) return;
            Tap(now);
        }

        void Tap(double now)
        {
            ComputerCameraManager cm = ComputerCameraManager.Ins;
            if (cm == null) return;
            int w, h;
            screenW = Screen.width;
            screenH = Screen.height;
            ScreenTiler.FrameSize(screenW, screenH, MaxWidth, out w, out h);
            if (small == null || small.width != w || small.height != h)
            {
                if (small != null) UnityEngine.Object.Destroy(small);
                small = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32);
                frame = new int[w * h];
                tiler.Reset(); // the hacker changed his resolution: a new picture
            }
            if (tap == null) tap = cm.gameObject.AddComponent<ScreenTap>();
            tap.Take(small);
            tapping = true;
            tappedAt = now;
        }

        /// <summary>The direct read for a graphics driver without the async one (it waits for the GPU).</summary>
        void ReadNow()
        {
            if (syncRead == null || syncRead.width != small.width || syncRead.height != small.height)
            {
                if (syncRead != null) UnityEngine.Object.Destroy(syncRead);
                syncRead = new Texture2D(small.width, small.height, TextureFormat.RGBA32, false);
            }
            RenderTexture was = RenderTexture.active;
            RenderTexture.active = small;
            syncRead.ReadPixels(new Rect(0f, 0f, small.width, small.height), 0, 0, false);
            RenderTexture.active = was;
            syncRead.GetRawTextureData<int>().CopyTo(frame);
        }

        void SendFrame(double now)
        {
            bool fresh = tiler.Fresh;
            List<ushort> tiles = tiler.Take(frame, small.width, small.height);
            var m = new PcScreenMsg
            {
                Fresh = fresh,
                Width = (ushort)small.width,
                Height = (ushort)small.height,
                ScreenW = (ushort)screenW,
                ScreenH = (ushort)screenH,
                Tiles = tiles,
            };
            Vector3 p = Input.mousePosition;
            if (StateManager.PlayerState == PLAYER_STATE.COMPUTER && p.x >= 0f && p.y >= 0f && p.x < screenW && p.y < screenH)
            {
                m.CursorX = (ushort)(p.x / screenW * 65534f);
                m.CursorY = (ushort)(p.y / screenH * 65534f);
            }
            nextAt = now + Interval;
            if (tiles.Count == 0 && m.CursorX == lastX && m.CursorY == lastY && lastStatus == PcScreenStatus.Ok) return;
            if (tiles.Count > 0)
            {
                int aw, ah;
                ScreenTiler.AtlasSize(tiles.Count, out aw, out ah);
                if (atlas == null) atlas = new Texture2D(aw, ah, TextureFormat.RGBA32, false);
                else if (atlas.width != aw || atlas.height != ah) atlas.Resize(aw, ah);
                atlas.GetRawTextureData<int>().CopyFrom(ScreenTiler.Pack(frame, small.width, tiles));
                m.Jpeg = atlas.EncodeToJPG(JpegQuality);
                // a full message means more is waiting: only the link's share holds the next one back
                nextAt = now + Math.Max(tiles.Count == ScreenTiler.MaxTiles ? 0 : Interval, m.Jpeg.Length / MaxRate);
            }
            if (!send(m))
            {
                tiler.Reset();
                return;
            }
            PicturesSent++;
            lastX = m.CursorX;
            lastY = m.CursorY;
            lastStatus = PcScreenStatus.Ok;
        }

        void Stop()
        {
            if (!Watched) return;
            watchUntil = -1;
            Release();
            MpLog.Info("director: the PC screen is no longer watched (" + PicturesSent + " pictures sent so far)");
        }

        void Release()
        {
            tapping = reading = false;
            if (tap != null) UnityEngine.Object.Destroy(tap);
            if (small != null) UnityEngine.Object.Destroy(small);
            if (atlas != null) UnityEngine.Object.Destroy(atlas);
            if (syncRead != null) UnityEngine.Object.Destroy(syncRead);
            tap = null;
            small = null;
            atlas = syncRead = null;
            tiler.Reset();
        }
    }

    /// <summary>
    /// On the game's computer camera, after its own effects: copies one finished frame into a small texture, then switches itself
    /// off (an enabled image effect costs a full-screen copy per frame).
    /// </summary>
    internal sealed class ScreenTap : MonoBehaviour
    {
        RenderTexture target;

        public bool Taken { get; private set; }

        public void Take(RenderTexture to)
        {
            target = to;
            Taken = false;
            enabled = true;
        }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (target != null && !Taken)
            {
                // halved first where it shrinks a lot (4K), or thin text would lose lines
                RenderTexture from = source;
                while (from.width >= target.width * 2 && from.height >= target.height * 2)
                {
                    RenderTexture half = RenderTexture.GetTemporary(from.width / 2, from.height / 2, 0, RenderTextureFormat.ARGB32);
                    Graphics.Blit(from, half);
                    if (from != source) RenderTexture.ReleaseTemporary(from);
                    from = half;
                }
                Graphics.Blit(from, target);
                if (from != source) RenderTexture.ReleaseTemporary(from);
                Taken = true;
                enabled = false;
            }
            Graphics.Blit(source, destination);
        }
    }
}
