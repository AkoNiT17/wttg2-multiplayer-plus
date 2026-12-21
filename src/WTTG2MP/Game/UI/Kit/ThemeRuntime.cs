using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;
using WTTG2MP.Game.Avatar;

namespace WTTG2MP.Game.UI.Kit
{
    /// <summary>The Palette slots a graphic, its shadow and (for an InputField) its caret and selection were coloured from.</summary>
    internal sealed class ThemeTag : MonoBehaviour
    {
        public int Slot = -1;
        public int ShadowSlot = -1;
        public int CaretSlot = -1;
        public int SelectionSlot = -1;
    }

    /// <summary>
    /// The user's interface colours: reads and writes the [Theme] entries of wttg2mp.cfg, applies them to <see cref="Palette"/>
    /// at startup and recolours every open mod screen when a colour is changed in the F8 menu's colour window.
    /// A graphic is recoloured by the slot it was created from, passed explicitly to <c>Ui.Image</c>, <c>Ui.Raw</c>,
    /// <c>Ui.Text</c>, <c>Ui.Tint</c> and stored in a <see cref="ThemeTag"/>. Colours are never matched to slots, so two
    /// slots may share a colour (plain white text and white hairlines, black shadows and backdrops), and untinted white or
    /// black graphics (icons, feeds, rings, overlays) are never mistaken for a slot. Recolours are collected and applied at
    /// most once per frame in <see cref="Flush"/>.
    /// </summary>
    internal static class ThemeRuntime
    {
        static bool inited;
        static readonly List<int> pending = new List<int>();
        static readonly Dictionary<int, UiColor> changed = new Dictionary<int, UiColor>();

        /// <summary>Applies the saved [Theme] overrides to Palette. Call once at startup, before any UI is built.</summary>
        public static void Init(MpConfig cfg)
        {
            if (inited) return;
            inited = true;
            int applied = 0;
            foreach (PaletteSlot slot in Palette.Slots)
            {
                string text = cfg.ThemeEntry(slot.Key);
                if (string.IsNullOrEmpty(text)) continue;
                if (slot.TryLoadConfig(text)) applied++;
                else MpLog.Warn("config [Theme] " + slot.Key + ": bad colour '" + text + "' (use #RRGGBB); the built-in default is used");
            }
            if (applied > 0) MpLog.Info("theme: " + applied + " colour override" + (applied == 1 ? "" : "s") + " from wttg2mp.cfg [Theme]");
        }

        static int SlotIndex(PaletteSlot slot)
        {
            return slot == null ? -1 : Palette.Slots.IndexOf(slot);
        }

        /// <summary>Remembers which slot a graphic's colour came from, so a later colour change can recolour it.</summary>
        public static void Track(Graphic g, PaletteSlot slot)
        {
            if (g == null) return;
            int idx = SlotIndex(slot);
            ThemeTag tag = g.GetComponent<ThemeTag>();
            if (idx < 0)
            {
                if (tag != null) tag.Slot = idx;
                return;
            }
            if (tag == null) tag = g.gameObject.AddComponent<ThemeTag>();
            tag.Slot = idx;
        }

        /// <summary>Remembers the slot a Shadow's colour came from.</summary>
        public static void TrackShadow(Shadow s, PaletteSlot slot)
        {
            if (s == null) return;
            int idx = SlotIndex(slot);
            ThemeTag tag = s.GetComponent<ThemeTag>();
            if (idx < 0)
            {
                if (tag != null) tag.ShadowSlot = idx;
                return;
            }
            if (tag == null) tag = s.gameObject.AddComponent<ThemeTag>();
            tag.ShadowSlot = idx;
        }

        /// <summary>Remembers the slots an InputField's caret and selection came from.</summary>
        public static void TrackInput(InputField f, PaletteSlot caret, PaletteSlot selection)
        {
            if (f == null) return;
            int caretIdx = SlotIndex(caret), selectionIdx = SlotIndex(selection);
            ThemeTag tag = f.GetComponent<ThemeTag>();
            if (caretIdx < 0 && selectionIdx < 0)
            {
                if (tag != null) { tag.CaretSlot = -1; tag.SelectionSlot = -1; }
                return;
            }
            if (tag == null) tag = f.gameObject.AddComponent<ThemeTag>();
            tag.CaretSlot = caretIdx;
            tag.SelectionSlot = selectionIdx;
        }

        /// <summary>
        /// Changes a slot to "#RRGGBB" (or "RRGGBB") and schedules the recolour of every open screen. False and an error
        /// text for a bad colour. Any colour is accepted, including one another slot uses.
        /// </summary>
        public static bool ApplyHex(PaletteSlot slot, string text, out string error)
        {
            UiColor rgb;
            if (!UiColor.TryParseRgb(text, out rgb))
            {
                error = "Use #RRGGBB, for example " + slot.DefaultHex + ".";
                return false;
            }
            int idx = SlotIndex(slot);
            UiColor old = slot.Value;
            slot.SetRgb(rgb);
            if (!old.SameRgb(slot.Value)) MarkChanged(idx);
            error = null;
            return true;
        }

        /// <summary>Restores a slot's built-in colour on every open screen.</summary>
        public static void Reset(PaletteSlot slot)
        {
            int idx = SlotIndex(slot);
            UiColor old = slot.Value;
            slot.Reset();
            if (!old.SameRgb(slot.Value)) MarkChanged(idx);
        }

        static void MarkChanged(int slotIndex)
        {
            if (slotIndex < 0 || pending.Contains(slotIndex)) return;
            pending.Add(slotIndex);
        }

        /// <summary>Applies all colour changes made since the last frame in one pass over the open screens (call once per frame).</summary>
        public static void Flush()
        {
            if (pending.Count == 0) return;
            changed.Clear();
            foreach (int idx in pending) changed[idx] = Palette.Slots[idx].Value;
            pending.Clear();
            GameObject root = UiRoot.Existing;
            if (root != null) RecolorIn(root.transform);
            foreach (GhostLabel l in Resources.FindObjectsOfTypeAll<GhostLabel>())
                if (l != null) RecolorIn(l.transform);
        }

        static void RecolorIn(Transform t)
        {
            // One traversal covers graphics, text shadows (on the same object as their Text) and input fields (on the
            // same object as their background Image).
            foreach (Graphic g in t.GetComponentsInChildren<Graphic>(true))
            {
                if (g == null) continue;
                ThemeTag tag = g.GetComponent<ThemeTag>();
                if (tag == null) continue;
                UiColor c;
                if (tag.Slot >= 0 && changed.TryGetValue(tag.Slot, out c))
                {
                    Color old = g.color;
                    g.color = new Color(c.R, c.G, c.B, old.a);
                }
                if (tag.ShadowSlot >= 0 && changed.TryGetValue(tag.ShadowSlot, out c))
                {
                    Shadow s = g.GetComponent<Shadow>();
                    if (s != null)
                    {
                        Color old = s.effectColor;
                        s.effectColor = new Color(c.R, c.G, c.B, old.a);
                    }
                }
                if (tag.CaretSlot >= 0 && changed.TryGetValue(tag.CaretSlot, out c))
                {
                    InputField f = g.GetComponent<InputField>();
                    if (f != null)
                    {
                        Color old = f.caretColor;
                        f.caretColor = new Color(c.R, c.G, c.B, old.a);
                    }
                }
                if (tag.SelectionSlot >= 0 && changed.TryGetValue(tag.SelectionSlot, out c))
                {
                    InputField f = g.GetComponent<InputField>();
                    if (f != null)
                    {
                        Color old = f.selectionColor;
                        f.selectionColor = new Color(c.R, c.G, c.B, old.a);
                    }
                }
            }
        }
    }
}
