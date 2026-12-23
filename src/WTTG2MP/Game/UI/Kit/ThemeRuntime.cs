using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;

namespace WTTG2MP.Game.UI.Kit
{
    /// <summary>The Palette slots a graphic, its shadow and (for an InputField) its caret and selection were coloured from.</summary>
    internal sealed class ThemeTag : MonoBehaviour
    {
        public Graphic Graphic;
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
    /// black graphics (icons, feeds, rings, overlays) are never mistaken for a slot. Every tag registers itself once, and
    /// <see cref="Flush"/> recolours the registered tags at most once per frame without a scene traversal or search.
    /// </summary>
    internal static class ThemeRuntime
    {
        static bool inited;
        static readonly List<int> pending = new List<int>();
        static readonly Dictionary<int, UiColor> changed = new Dictionary<int, UiColor>();
        static readonly List<ThemeTag> tags = new List<ThemeTag>();

        /// <summary>Applies the saved [Theme] overrides to Palette. Call once at startup, before any UI is built.</summary>
        public static void Init(MpConfig cfg)
        {
            if (inited) return;
            inited = true;
            int applied = 0;
            foreach (PaletteSlot slot in Palette.Slots)
            {
                string text = cfg.ThemeEntry(slot.Key);
                if (text == null || text.Trim().Length == 0) continue; // empty and blank entries are the default, not an override
                if (slot.TryLoadConfig(text)) applied++;
                else MpLog.Warn("config [Theme] " + slot.Key + ": bad colour '" + text + "' (use #RRGGBB); the built-in default is used");
            }
            if (applied > 0) MpLog.Info("theme: " + applied + " colour override" + (applied == 1 ? "" : "s") + " from wttg2mp.cfg [Theme]");
        }

        static int SlotIndex(PaletteSlot slot)
        {
            return slot == null ? -1 : slot.Index;
        }

        static ThemeTag NewTag(Component owner, Graphic graphic)
        {
            ThemeTag tag = owner.gameObject.AddComponent<ThemeTag>();
            tag.Graphic = graphic != null ? graphic : owner.GetComponent<Graphic>();
            tags.Add(tag);
            return tag;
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
            if (tag == null) tag = NewTag(g, g);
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
            if (tag == null) tag = NewTag(s, s.GetComponent<Graphic>());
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
            if (tag == null) tag = NewTag(f, f.targetGraphic != null ? f.targetGraphic : f.GetComponent<Graphic>());
            tag.CaretSlot = caretIdx;
            tag.SelectionSlot = selectionIdx;
        }

        /// <summary>
        /// Changes a slot to "#RRGGBB" (or "RRGGBB") and schedules the recolour of every open screen. False and an error
        /// text for a bad colour. Any colour is accepted, including one another slot uses.
        /// </summary>
        public static bool ApplyHex(PaletteSlot slot, string text, out string error)
        {
            int idx = SlotIndex(slot);
            UiColor old = slot.Value;
            if (!slot.TrySetHex(text, out error)) return false;
            if (!old.SameRgb(slot.Value)) MarkChanged(idx);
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

        /// <summary>Applies all colour changes made since the last frame to the registered tags (call once per frame).</summary>
        public static void Flush()
        {
            if (pending.Count == 0) return;
            changed.Clear();
            foreach (int idx in pending)
                if (idx >= 0 && idx < Palette.Slots.Count) changed[idx] = Palette.Slots[idx].Value;
            pending.Clear();
            for (int i = tags.Count - 1; i >= 0; i--)
            {
                ThemeTag tag = tags[i];
                if (tag == null) { tags.RemoveAt(i); continue; }
                Recolor(tag);
            }
        }

        static void Recolor(ThemeTag tag)
        {
            Graphic g = tag.Graphic;
            if (g == null) g = tag.GetComponent<Graphic>();
            if (g == null) return;
            UiColor c;
            if (tag.Slot >= 0 && changed.TryGetValue(tag.Slot, out c))
            {
                Color old = g.color;
                Color next = new Color(c.R, c.G, c.B, old.a);
                if (g.color != next) g.color = next;
            }
            if (tag.ShadowSlot >= 0 && changed.TryGetValue(tag.ShadowSlot, out c))
            {
                Shadow s = g.GetComponent<Shadow>();
                if (s != null)
                {
                    Color old = s.effectColor;
                    Color next = new Color(c.R, c.G, c.B, old.a);
                    if (s.effectColor != next) s.effectColor = next;
                }
            }
            if (tag.CaretSlot >= 0 && changed.TryGetValue(tag.CaretSlot, out c))
            {
                InputField f = g.GetComponent<InputField>();
                if (f != null)
                {
                    Color old = f.caretColor;
                    Color next = new Color(c.R, c.G, c.B, old.a);
                    if (f.caretColor != next) f.caretColor = next;
                }
            }
            if (tag.SelectionSlot >= 0 && changed.TryGetValue(tag.SelectionSlot, out c))
            {
                InputField f = g.GetComponent<InputField>();
                if (f != null)
                {
                    Color old = f.selectionColor;
                    Color next = new Color(c.R, c.G, c.B, old.a);
                    if (f.selectionColor != next) f.selectionColor = next;
                }
            }
        }
    }
}
