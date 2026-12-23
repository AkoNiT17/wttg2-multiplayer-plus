using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;

namespace WTTG2MP.Game.UI.Kit
{
    /// <summary>
    /// The interactive colour wheel of the Settings window (R158): a hue ring with a saturation/brightness square inside
    /// it, drawn from <see cref="ColorWheel"/>'s buffers and dragged with the mouse. Clicking or dragging the ring sets the
    /// hue, clicking or dragging the square sets saturation (left to right) and brightness (bottom to top). The caller
    /// places <see cref="Rt"/> and listens to <see cref="Changed"/> (every move: apply live) and <see cref="Released"/>
    /// (the click or drag ended: save). The hue and saturation are kept even when brightness reaches zero, so dragging
    /// down to black and back up returns the same colour.
    /// </summary>
    internal sealed class UColorWheel : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        const int SquareTextureSize = 64;
        const float HueMarkerSize = 20f, SvMarkerSize = 16f;

        float size, hue, sat, val, shownHue = float.NaN;
        RawImage square;
        Texture2D ringTex, squareTex;
        byte[] squareBytes;
        Color32[] squarePixels;
        RectTransform hueMarker, svMarker;
        ColorWheel.Zone drag;
        bool active;
        public Action Changed, Released;

        public RectTransform Rt { get { return (RectTransform)transform; } }
        /// <summary>True from pointer-down to pointer-up, including the whole drag.</summary>
        public bool Active { get { return active; } }
        public float Hue { get { return hue; } }
        public float Saturation { get { return sat; } }
        public float Value { get { return val; } }
        /// <summary>The colour under the markers (as RGB, alpha 1).</summary>
        public UiColor PickedColor { get { return ColorWheel.FromHsv(hue, sat, val); } }

        public static UColorWheel Create(Transform parent, string name, float x, float y, float size, Action changed, Action released)
        {
            RectTransform rt = Ui.Place(Ui.Rect(parent, name), x, y, size, size);
            UColorWheel w = rt.gameObject.AddComponent<UColorWheel>();
            w.size = size;
            w.Changed = changed;
            w.Released = released;
            w.Build();
            return w;
        }

        void Build()
        {
            int ringSize = Mathf.Max(32, Mathf.RoundToInt(size));
            ringTex = MakeTexture(ColorWheel.RingRgba(ringSize), ringSize, ringSize, true);
            RawImage ring = Ui.Raw(Rt, "HueRing", ringTex, Color.white);
            Ui.Fill(ring.rectTransform);
            ring.raycastTarget = true;

            int sqSize = Mathf.Max(16, Mathf.RoundToInt(size * 2f * ColorWheel.SquareHalf));
            float inset = size * 0.5f - sqSize * 0.5f;
            squareBytes = new byte[SquareTextureSize * SquareTextureSize * 4];
            squarePixels = new Color32[SquareTextureSize * SquareTextureSize];
            ColorWheel.SquareRgba(0f, SquareTextureSize, squareBytes);
            squareTex = MakeTexture(squareBytes, SquareTextureSize, SquareTextureSize, false);
            square = Ui.Raw(Rt, "SaturationBrightness", squareTex, Color.white);
            Ui.Place(square.rectTransform, inset, inset, sqSize, sqSize);
            square.raycastTarget = true;
            Image edge = Ui.Image(square.rectTransform, "Edge", UiTheme.Outline(0, 1f), UiTheme.C(Palette.SlotHairline));
            Ui.Fill(edge.rectTransform);

            hueMarker = BuildMarker("HueMarker", HueMarkerSize);
            svMarker = BuildMarker("SvMarker", SvMarkerSize);
            shownHue = 0f; // the square texture above is already for hue 0
            SetHsv(0f, 1f, 1f);
        }

        RectTransform BuildMarker(string name, float markerSize)
        {
            RectTransform m = Ui.Place(Ui.Rect(Rt, name), 0f, 0f, markerSize, markerSize);
            Image dark = Ui.Image(m, "Outline", UiTheme.Circle, new Color(0f, 0f, 0f, 0.85f));
            Ui.Fill(dark.rectTransform);
            float t = markerSize >= 18f ? 3f : 2.5f;
            Image light = Ui.Image(m, "Dot", UiTheme.Circle, Color.white);
            Ui.Fill(light.rectTransform, t, t, t, t);
            return m;
        }

        static Texture2D MakeTexture(byte[] rgba, int width, int height, bool noLongerReadable)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Upload(tex, rgba, width, height, noLongerReadable);
            return tex;
        }

        /// <summary>Copies top-down RGBA bytes (ColorWheel's order) into a texture (Unity's row 0 is the bottom).</summary>
        static void Upload(Texture2D tex, byte[] rgba, int width, int height, bool noLongerReadable)
        {
            Upload(tex, rgba, width, height, noLongerReadable, new Color32[width * height]);
        }

        /// <summary>The same copy reusing <paramref name="px"/> (the saturation/brightness square changes on every drag).</summary>
        static void Upload(Texture2D tex, byte[] rgba, int width, int height, bool noLongerReadable, Color32[] px)
        {
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int i = ((height - 1 - y) * width + x) * 4;
                    px[y * width + x] = new Color32(rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]);
                }
            tex.SetPixels32(px);
            tex.Apply(false, noLongerReadable);
        }

        void OnDestroy()
        {
            if (ringTex != null) Destroy(ringTex);
            if (squareTex != null) Destroy(squareTex);
        }

        /// <summary>Shows an RGB colour on the wheel (its hue, saturation and brightness).</summary>
        public void Load(UiColor c)
        {
            float h, s, v;
            ColorWheel.ToHsv(c, out h, out s, out v);
            SetHsv(h, s, v);
        }

        public void SetHsv(float h, float s, float v)
        {
            hue = ColorWheel.WrapHue(h);
            sat = Mathf.Clamp01(s);
            val = Mathf.Clamp01(v);
            Render();
        }

        void Render()
        {
            if (float.IsNaN(shownHue) || Mathf.Abs(shownHue - hue) > 0.0001f)
            {
                ColorWheel.SquareRgba(hue, SquareTextureSize, squareBytes);
                Upload(squareTex, squareBytes, SquareTextureSize, SquareTextureSize, false, squarePixels);
                shownHue = hue;
            }
            float nx, ny;
            ColorWheel.HuePoint(hue, ColorWheel.RingRadius, out nx, out ny);
            PlaceMarker(hueMarker, size * (0.5f + nx), size * (0.5f + ny));
            ColorWheel.SquarePoint(sat, val, out nx, out ny);
            PlaceMarker(svMarker, size * (0.5f + nx), size * (0.5f + ny));
        }

        static void PlaceMarker(RectTransform marker, float cx, float cy)
        {
            float w = marker.sizeDelta.x, h = marker.sizeDelta.y;
            Ui.Place(marker, cx - w * 0.5f, cy - h * 0.5f, w, h);
        }

        bool ToWheel(PointerEventData e, out float nx, out float ny)
        {
            nx = ny = 0f;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Rt, e.position, e.pressEventCamera, out local)) return false;
            Rect r = Rt.rect;
            if (r.width <= 0f || r.height <= 0f) return false;
            // local is relative to the pivot (top-left for Ui.Place); the wheel works from its centre, y down.
            nx = local.x / r.width + Rt.pivot.x - 0.5f;
            ny = 0.5f - Rt.pivot.y - local.y / r.height;
            return true;
        }

        void Apply(float nx, float ny)
        {
            if (drag == ColorWheel.Zone.Ring)
            {
                hue = ColorWheel.HueAt(nx, ny);
            }
            else if (drag == ColorWheel.Zone.Square)
            {
                float s, v;
                ColorWheel.SquareAt(nx, ny, out s, out v);
                sat = s;
                val = v;
            }
            else return;
            Render();
            if (Changed != null) Changed();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            float nx, ny;
            if (!ToWheel(e, out nx, out ny)) return;
            drag = ColorWheel.ZoneAt(nx, ny);
            if (drag == ColorWheel.Zone.None) return;
            active = true;
            UiRoot.Unfocus();
            Apply(nx, ny);
        }

        public void OnDrag(PointerEventData e)
        {
            if (!active || e.button != PointerEventData.InputButton.Left) return;
            float nx, ny;
            if (!ToWheel(e, out nx, out ny)) return;
            Apply(nx, ny);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            if (!active) return;
            active = false;
            drag = ColorWheel.Zone.None;
            if (Released != null) Released();
        }

        void OnDisable()
        {
            bool wasActive = active;
            active = false;
            drag = ColorWheel.Zone.None;
            // Closing the window mid-drag still ends the drag, so the live colour is saved instead of lost on restart.
            if (wasActive && Released != null) Released();
        }
    }
}
