using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;
using WTTG2MP.Game.Avatar;

namespace WTTG2MP.Game.UI.Kit
{
    /// <summary>The Palette slot a graphic was last coloured from (-1: a colour of its own).</summary>
    internal sealed class ThemeTag : MonoBehaviour
    {
        public int Slot = -1;
    }

    /// <summary>
    /// The user's interface colours: reads and writes the [Theme] entries of wttg2mp.cfg, applies them to <see cref="Palette"/>
    /// at startup and recolours every open mod screen when a colour is changed in the F8 menu's colour window.
    /// A graphic is recoloured by the slot it was made from (<see cref="ThemeTag"/>, set by <c>Ui.Track</c> whenever a
    /// graphic gets its colour), so screens that were already built change at once and everything built later reads the
    /// current Palette. Shadows and text carets are matched by their colour. A colour is matched exactly first (red, green,
    /// blue and alpha: Edge and Chrome share their RGB but not their alpha, and so do Shadow and Backdrop); only a colour
    /// with another alpha falls back to red, green and blue, and pure white and pure black never do (they are the colour
    /// of untinted icons, feeds, rings and overlays, while Hairline and Shadow are translucent). <see cref="ApplyHex"/>
    /// refuses a colour another slot uses, except that a slot may always return to its own default.
    /// </summary>
    internal static class ThemeRuntime
    {
        static bool inited;
        static readonly Dictionary<string, UiColor> shown = new Dictionary<string, UiColor>();
        static readonly Dictionary<int, int> byRgba = new Dictionary<int, int>();
        static readonly Dictionary<int, int> byRgb = new Dictionary<int, int>();

        /// <summary>Applies the saved [Theme] overrides to Palette and builds the colour index. Call once at startup, before any UI is built.</summary>
        public static void Init(MpConfig cfg)
        {
            if (inited) return;
            inited = true;
            int applied = 0;
            foreach (PaletteSlot slot in Palette.Slots)
            {
                string text = cfg.ThemeEntry(slot.Key);
                if (!string.IsNullOrEmpty(text))
                {
                    UiColor rgb;
                    if (UiColor.TryParseRgb(text, out rgb))
                    {
                        slot.SetRgb(rgb);
                        applied++;
                    }
                    else
                    {
                        MpLog.Warn("config [Theme] " + slot.Key + ": bad colour '" + text + "' (use #RRGGBB); the built-in default is used");
                    }
                }
                shown[slot.Key] = slot.Value;
            }
            RebuildIndex();
            if (applied > 0) MpLog.Info("theme: " + applied + " colour override" + (applied == 1 ? "" : "s") + " from wttg2mp.cfg [Theme]");
        }

        static void RebuildIndex()
        {
            byRgba.Clear();
            byRgb.Clear();
            for (int i = 0; i < Palette.Slots.Count; i++)
            {
                UiColor c = Palette.Slots[i].Value;
                Color cc = new Color(c.R, c.G, c.B, c.A);
                int rgb = Pack(cc);
                int rgba = (rgb << 8) | Mathf.Clamp(Mathf.RoundToInt(c.A * 255f), 0, 255);
                if (!byRgba.ContainsKey(rgba)) byRgba[rgba] = i;
                // pure white and pure black belong to untinted icons, feeds, rings and overlays: no fallback for them
                if (rgb != 0xFFFFFF && rgb != 0x000000 && !byRgb.ContainsKey(rgb)) byRgb[rgb] = i;
            }
        }

        static int Pack(Color c)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(c.r * 255f), 0, 255);
            int g = Mathf.Clamp(Mathf.RoundToInt(c.g * 255f), 0, 255);
            int b = Mathf.Clamp(Mathf.RoundToInt(c.b * 255f), 0, 255);
            return (r << 16) | (g << 8) | b;
        }

        static int PackRgba(Color c)
        {
            return (Pack(c) << 8) | Mathf.Clamp(Mathf.RoundToInt(c.a * 255f), 0, 255);
        }

        /// <summary>
        /// The slot a colour belongs to: an exact red/green/blue/alpha match first, then (for another alpha of a palette
        /// colour) red, green and blue alone; -1 for none and always for pure white or pure black.
        /// </summary>
        public static int IndexOf(Color c)
        {
            int i;
            if (byRgba.TryGetValue(PackRgba(c), out i)) return i;
            return byRgb.TryGetValue(Pack(c), out i) ? i : -1;
        }

        /// <summary>Remembers which slot a graphic's colour came from, so a later colour change can recolour it.</summary>
        public static void Track(Graphic g, Color c)
        {
            if (g == null) return;
            int idx = IndexOf(c);
            ThemeTag tag = g.GetComponent<ThemeTag>();
            if (idx < 0)
            {
                if (tag != null) tag.Slot = idx;
                return;
            }
            if (tag == null) tag = g.gameObject.AddComponent<ThemeTag>();
            tag.Slot = idx;
        }

        /// <summary>
        /// Changes a slot to "#RRGGBB" (or "RRGGBB") and recolours every open screen. False and an error text for a bad colour,
        /// or one another slot already uses (colours stay distinct, so every graphic keeps one owner).
        /// </summary>
        public static bool ApplyHex(PaletteSlot slot, string text, out string error)
        {
            UiColor rgb;
            if (!UiColor.TryParseRgb(text, out rgb))
            {
                error = "Use #RRGGBB, for example " + slot.DefaultHex + ".";
                return false;
            }
            int idx = Palette.Slots.IndexOf(slot);
            bool ownDefault = rgb.SameRgb(slot.Default); // a slot may always go back to its own default, even if another default shares it
            for (int i = 0; i < Palette.Slots.Count && !ownDefault; i++)
            {
                if (i == idx) continue;
                PaletteSlot other = Palette.Slots[i];
                UiColor used = shown.ContainsKey(other.Key) ? shown[other.Key] : other.Value;
                if (used.SameRgb(rgb))
                {
                    error = "That colour is already used by " + other.Name + ".";
                    return false;
                }
            }
            UiColor old = shown.ContainsKey(slot.Key) ? shown[slot.Key] : slot.Value;
            slot.SetRgb(rgb);
            if (!old.SameRgb(slot.Value)) Recolor(idx, slot.Value);
            shown[slot.Key] = slot.Value;
            RebuildIndex();
            error = null;
            return true;
        }

        /// <summary>Restores a slot's built-in colour on every open screen.</summary>
        public static void Reset(PaletteSlot slot)
        {
            int idx = Palette.Slots.IndexOf(slot);
            UiColor old = shown.ContainsKey(slot.Key) ? shown[slot.Key] : slot.Value;
            slot.Reset();
            if (!old.SameRgb(slot.Value)) Recolor(idx, slot.Value);
            shown[slot.Key] = slot.Value;
            RebuildIndex();
        }

        static void Recolor(int slotIndex, UiColor newC)
        {
            GameObject root = UiRoot.Existing;
            if (root != null) RecolorIn(root.transform, slotIndex, newC);
            foreach (GhostLabel l in Resources.FindObjectsOfTypeAll<GhostLabel>())
                if (l != null) RecolorIn(l.transform, slotIndex, newC);
        }

        static void RecolorIn(Transform t, int slotIndex, UiColor newC)
        {
            foreach (Graphic g in t.GetComponentsInChildren<Graphic>(true))
            {
                if (g == null) continue;
                ThemeTag tag = g.GetComponent<ThemeTag>();
                if (tag == null || tag.Slot != slotIndex) continue;
                Color c = g.color;
                g.color = new Color(newC.R, newC.G, newC.B, c.a);
            }
            foreach (Shadow s in t.GetComponentsInChildren<Shadow>(true))
            {
                if (s == null) continue;
                Color c = s.effectColor;
                if (IndexOf(c) != slotIndex) continue;
                s.effectColor = new Color(newC.R, newC.G, newC.B, c.a);
            }
            foreach (InputField f in t.GetComponentsInChildren<InputField>(true))
            {
                if (f == null) continue;
                Color c = f.caretColor;
                if (IndexOf(c) == slotIndex) f.caretColor = new Color(newC.R, newC.G, newC.B, c.a);
                c = f.selectionColor;
                if (IndexOf(c) == slotIndex) f.selectionColor = new Color(newC.R, newC.G, newC.B, c.a);
            }
        }
    }
}
