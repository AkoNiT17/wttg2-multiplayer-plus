using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;
using WTTG2MP.Game.UI.Kit;

namespace WTTG2MP.Game.UI
{
    /// <summary>
    /// The interface colour settings, opened by the F8 menu's "Settings: interface colours" button (R152, R158). At the
    /// top is an interactive colour picker: a hue/saturation/brightness wheel (see <see cref="UColorWheel"/>) that edits
    /// the picked colour live, with a preview, its hex and RGB values and a "Use default" button. Below it every
    /// <see cref="Palette"/> colour is listed in three columns, each with a swatch and an editable "#RRGGBB" field;
    /// clicking a row's swatch or field picks that colour for the wheel. A valid colour (from the wheel or a field) is
    /// applied to every open mod screen at once (see <see cref="ThemeRuntime"/>) and saved to wttg2mp.cfg [Theme]; an
    /// empty field or "Reset all colours" restores the built-in colours. Shown only while the F8 lobby is visible.
    /// </summary>
    internal sealed class ThemeWindow
    {
        const float WinW = 900f, RowH = 24f, RowGap = 2f, HeadH = 24f, ColGap = 12f, FieldW = 88f, IntroH = 34f;
        const float PickerH = 198f, WheelSize = 164f, WheelPad = 14f, PickerGap = 18f;
        const float WinX = 512f, WinY = 16f;

        static readonly string[][] Columns =
        {
            new[] { Palette.GroupAccent, Palette.GroupSurfaces, Palette.GroupButtons },
            new[] { Palette.GroupText, Palette.GroupMarkers },
            new[] { Palette.GroupAlerts, Palette.GroupAreas },
        };

        sealed class Row
        {
            public PaletteSlot Slot;
            public Image Bg;
            public Image Swatch;
            public InputField Field;
        }

        readonly MpConfig cfg;
        readonly List<Row> rows = new List<Row>();
        bool built, open;
        RectTransform layer;
        UWindow win;
        Text status;
        float nextSync;
        string note;
        bool noteError;
        bool syncing;
        UColorWheel wheel;
        PaletteSlot activeSlot;
        Image preview;
        Text picking, pickingHint, previewHex, previewRgb;

        public ThemeWindow(MpConfig cfg) { this.cfg = cfg; }

        public bool Open { get { return open; } }

        public void Toggle()
        {
            open = !open;
            if (open) { note = null; nextSync = 0f; }
            if (layer != null && !open) layer.gameObject.SetActive(false);
        }

        /// <summary>Closes the window (the lobby was closed or the window's close button was clicked).</summary>
        public void Hide()
        {
            open = false;
            if (layer != null && layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
        }

        /// <summary>Shows, builds on first use and keeps the fields in sync; hidden while the lobby is not visible.</summary>
        public void Tick(bool lobbyVisible)
        {
            bool show = open && lobbyVisible;
            if (!show)
            {
                if (layer != null && layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
                return;
            }
            if (!built) Build();
            if (!layer.gameObject.activeSelf)
            {
                layer.gameObject.SetActive(true);
                nextSync = 0f;
            }
            if (Time.unscaledTime < nextSync) return;
            nextSync = Time.unscaledTime + 0.1f;
            Sync(false);
        }

        float ColHeight(string[] groups)
        {
            float h = 0f;
            int n = 0;
            foreach (PaletteSlot slot in Palette.Slots)
                if (System.Array.IndexOf(groups, slot.Group) >= 0) n++;
            foreach (string g in groups) { h += HeadH; }
            return h + n * (RowH + RowGap);
        }

        void Build()
        {
            built = true;
            UiRoot root = UiRoot.Get();
            layer = root.Layer("Settings", 32);
            float w = WinW - 24f;
            float colW = (w - 2f * ColGap) / 3f;
            float maxCol = 0f;
            foreach (string[] col in Columns) maxCol = Mathf.Max(maxCol, ColHeight(col));
            float winH = UWindow.TitleHeight + 8f + IntroH + 6f + PickerH + 10f + maxCol + 8f + 26f + 10f;
            win = new UWindow(layer, "Settings.exe", UiIcon.Gear, WinX, WinY, WinW, winH, Hide);
            RectTransform b = win.Body;

            Text intro = Ui.Text(b, "Intro", "Pick a colour: click its swatch below, drag on the wheel (ring = hue, square = saturation and brightness), or type #RRGGBB and press Enter. Changes apply to every open screen and are saved to wttg2mp.cfg [Theme].", 12, UiTheme.C(Palette.SlotTextDim), TextAnchor.UpperLeft);
            Ui.Place(intro.rectTransform, 0f, 0f, w, IntroH);
            float pickerY = IntroH + 6f;
            BuildPicker(b, w, pickerY);
            float top = pickerY + PickerH + 10f;
            for (int c = 0; c < Columns.Length; c++)
            {
                float x = c * (colW + ColGap);
                float y = top;
                foreach (string group in Columns[c])
                {
                    Text head = Ui.Text(b, "Group_" + group, group, 12, UiTheme.C(Palette.SlotAccent), TextAnchor.MiddleLeft, FontRole.Os);
                    head.fontStyle = FontStyle.Bold;
                    head.horizontalOverflow = HorizontalWrapMode.Overflow;
                    Ui.Place(head.rectTransform, x, y, colW, HeadH - 2f);
                    y += HeadH;
                    foreach (PaletteSlot slot in Palette.Slots)
                    {
                        if (slot.Group != group) continue;
                        BuildRow(b, slot, x, y, colW);
                        y += RowH + RowGap;
                    }
                }
            }
            float footY = top + maxCol + 8f;
            Ui.Button(b, "Reset all colours", ResetAll, UiIcon.Close, null, 12).At(0f, footY, 170f, 26f);
            status = Ui.Text(b, "Status", "", 12, UiTheme.C(Palette.SlotTextDim), TextAnchor.MiddleLeft);
            status.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(status.rectTransform, 182f, footY, w - 182f, 26f);
            RefreshStatus();
            Sync(true);
        }

        void BuildPicker(RectTransform b, float w, float y)
        {
            RectTransform panel = Ui.Glass(b, "Picker", 4, false, UiTheme.C(Palette.SlotGlassDeep));
            Ui.Place(panel, 0f, y, w, PickerH);
            wheel = UColorWheel.Create(panel, "Wheel", WheelPad, (PickerH - WheelSize) * 0.5f, WheelSize, WheelChanged, WheelReleased);
            float rx = WheelPad + WheelSize + PickerGap;
            float rw = w - rx - WheelPad;

            picking = Ui.Text(panel, "Picking", "", 13, UiTheme.C(Palette.SlotAccent), TextAnchor.MiddleLeft, FontRole.Os);
            picking.fontStyle = FontStyle.Bold;
            picking.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(picking.rectTransform, rx, 8f, rw, 20f);

            pickingHint = Ui.Text(panel, "Hint", "", 12, UiTheme.C(Palette.SlotTextDim), TextAnchor.UpperLeft);
            Ui.Place(pickingHint.rectTransform, rx, 30f, rw, 34f);

            preview = Ui.Image(panel, "Preview", UiTheme.Panel(3), UiTheme.C(Palette.SlotAccent), false);
            Ui.Place(preview.rectTransform, rx, 74f, 72f, 28f);
            Image edge = Ui.Image(preview.rectTransform, "Edge", UiTheme.Outline(3, 1f), UiTheme.C(Palette.SlotHairline));
            Ui.Fill(edge.rectTransform);
            previewHex = Ui.Text(panel, "PreviewHex", "", 16, UiTheme.C(Palette.SlotText), TextAnchor.MiddleLeft, FontRole.Mono);
            Ui.Place(previewHex.rectTransform, rx + 82f, 74f, 100f, 28f);
            previewRgb = Ui.Text(panel, "PreviewRgb", "", 12, UiTheme.C(Palette.SlotTextDim), TextAnchor.MiddleLeft, FontRole.Mono);
            previewRgb.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(previewRgb.rectTransform, rx + 186f, 74f, 260f, 28f);
            Ui.Button(panel, "Use default", ResetActive, null, null, 12).At(rx + rw - 140f, 75f, 140f, 26f)
                .Tip("Restore the picked colour to its built-in default.");
            Text help = Ui.Text(panel, "Help", "Ring: drag for hue. Square: drag left/right for saturation, up/down for brightness.\nClick a colour's swatch or field below to pick it; the #RRGGBB fields stay editable.", 12, UiTheme.C(Palette.SlotTextFaint), TextAnchor.UpperLeft);
            Ui.Place(help.rectTransform, rx, 114f, rw, 44f);

            activeSlot = Palette.Slots[0];
            wheel.Load(activeSlot.Value);
        }

        void BuildRow(RectTransform b, PaletteSlot slot, float x, float y, float colW)
        {
            RectTransform rt = Ui.Place(Ui.Rect(b, "Row_" + slot.Key), x, y, colW, RowH);
            Image bg = Ui.Image(rt, "Bg", UiTheme.Panel(3), new Color(0f, 0f, 0f, 0f), true);
            Ui.Fill(bg.rectTransform);
            PaletteSlot s = slot;
            UPointerDown down = rt.gameObject.AddComponent<UPointerDown>();
            down.Down = () => SelectSlot(s);
            UTip.On(bg.gameObject, slot.Hint + " Click to pick this colour on the wheel.");

            Image sw = Ui.Image(rt, "Swatch", UiTheme.Panel(3), UiTheme.C(slot.Value.WithAlpha(1f)), false);
            Ui.Place(sw.rectTransform, 0f, 2f, 22f, RowH - 4f);
            Image edge = Ui.Image(sw.rectTransform, "Edge", UiTheme.Outline(3, 1f), UiTheme.C(Palette.SlotHairline));
            Ui.Fill(edge.rectTransform);
            Text label = Ui.Text(rt, "Name", slot.Name, 12, UiTheme.C(Palette.SlotText), TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(label.rectTransform, 28f, 0f, colW - 28f - FieldW - 4f, RowH);
            InputField f = Ui.Input(rt, "Hex_" + slot.Key, slot.Hex, 7, false, "#RRGGBB");
            Ui.Place((RectTransform)f.transform, colW - FieldW, 1f, FieldW, RowH - 2f);
            // The field handles pointer-down itself, so the row's handler above it is not reached on a click inside the field.
            UPointerDown fieldDown = f.gameObject.AddComponent<UPointerDown>();
            fieldDown.Down = () => SelectSlot(s);
            f.onValueChanged.AddListener(text => Typed(s, text));
            f.onEndEdit.AddListener(text => Finished(s, text));
            rows.Add(new Row { Slot = slot, Bg = bg, Swatch = sw, Field = f });
        }

        /// <summary>Makes a colour the one the wheel edits (without touching the fields or the status).</summary>
        void MakeActive(PaletteSlot slot)
        {
            if (slot == null || slot == activeSlot) return;
            activeSlot = slot;
            if (wheel != null) wheel.Load(slot.Value);
        }

        void SelectSlot(PaletteSlot slot)
        {
            if (slot == null || slot == activeSlot) return;
            MakeActive(slot);
            Sync(true);
        }

        /// <summary>Live preview while a valid colour is typed (the caller saves; nothing happens for a partial value).</summary>
        void Typed(PaletteSlot slot, string text)
        {
            if (syncing || text == null) return;
            string trimmed = text.Trim();
            if (trimmed.Length < 6) return;
            string error;
            if (!ThemeRuntime.ApplyHex(slot, trimmed, out error)) return;
            MakeActive(slot);
            Save(slot);
            note = slot.Name + " set to " + slot.Hex + ".";
            noteError = false;
            Sync(false);
        }

        /// <summary>Enter, a click elsewhere or leaving the field: apply the colour or explain what is wrong and restore the field.</summary>
        void Finished(PaletteSlot slot, string text)
        {
            if (syncing) return;
            MakeActive(slot);
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                ThemeRuntime.Reset(slot);
                cfg.SaveTheme(slot.Key, "");
                note = slot.Name + " restored to " + slot.DefaultHex + ".";
                noteError = false;
                Sync(true);
                return;
            }
            string error;
            if (!ThemeRuntime.ApplyHex(slot, text, out error))
            {
                note = slot.Name + ": " + error;
                noteError = true;
                Sync(true);
                return;
            }
            Save(slot);
            note = slot.Name + " set to " + slot.Hex + ".";
            noteError = false;
            Sync(true);
        }

        /// <summary>Every move of the wheel: apply the picked colour to the active slot at once (saved when the drag ends).</summary>
        void WheelChanged()
        {
            if (syncing || activeSlot == null || wheel == null) return;
            string error;
            if (!ThemeRuntime.ApplyHex(activeSlot, wheel.PickedColor.RgbHex(), out error))
            {
                note = activeSlot.Name + ": " + error;
                noteError = true;
                RefreshStatus();
                return;
            }
            note = activeSlot.Name + " set to " + activeSlot.Hex + ".";
            noteError = false;
            Sync(false);
        }

        /// <summary>The click or drag on the wheel ended: save the colour, or put the wheel back if the last move was refused.</summary>
        void WheelReleased()
        {
            if (syncing || activeSlot == null || wheel == null) return;
            if (wheel.PickedColor.RgbHex() != activeSlot.Hex)
            {
                wheel.Load(activeSlot.Value);
                Sync(false);
                return;
            }
            Save(activeSlot);
            note = activeSlot.Name + " set to " + activeSlot.Hex + ".";
            noteError = false;
            Sync(false);
        }

        void Save(PaletteSlot slot)
        {
            // A colour equal to the built-in default is stored as empty, so future changes of the defaults still reach it.
            cfg.SaveTheme(slot.Key, slot.ConfigValue);
        }

        void ResetActive()
        {
            if (activeSlot == null) return;
            ThemeRuntime.Reset(activeSlot);
            cfg.SaveTheme(activeSlot.Key, "");
            if (wheel != null) wheel.Load(activeSlot.Value);
            note = activeSlot.Name + " restored to " + activeSlot.DefaultHex + ".";
            noteError = false;
            Sync(true);
        }

        void ResetAll()
        {
            foreach (PaletteSlot slot in Palette.Slots)
            {
                ThemeRuntime.Reset(slot);
                cfg.SaveTheme(slot.Key, "");
            }
            if (wheel != null && activeSlot != null) wheel.Load(activeSlot.Value);
            note = "All colours restored to their built-in defaults.";
            noteError = false;
            Sync(true);
        }

        /// <summary>
        /// Updates swatches, the active row, the preview and (unless focused) the hex fields from the current palette.
        /// The wheel follows the active colour when it was changed elsewhere (a field, Reset), but never while a drag is
        /// in progress: a refused colour is put back on release, not in the middle of the drag. When the wheel itself set
        /// the colour its hue and saturation are kept, so dragging down to black and back up returns the same colour.
        /// </summary>
        void Sync(bool force)
        {
            syncing = true;
            foreach (Row r in rows)
            {
                Ui.Tint(r.Swatch, UiTheme.C(r.Slot.Value.WithAlpha(1f)));
                bool on = r.Slot == activeSlot;
                Ui.Tint(r.Bg, on ? UiTheme.C(Palette.SlotAccent, 0.20f) : UiTheme.Custom(new Color(0f, 0f, 0f, 0f)));
                if (force || !r.Field.isFocused)
                {
                    string want = r.Slot.Hex;
                    if (r.Field.text != want) r.Field.text = want;
                }
            }
            if (wheel != null && activeSlot != null)
            {
                if (!wheel.Active && wheel.PickedColor.RgbHex() != activeSlot.Hex) wheel.Load(activeSlot.Value);
                UiColor c = activeSlot.Value;
                Ui.Tint(preview, UiTheme.C(c.WithAlpha(1f)));
                Ui.Set(previewHex, activeSlot.Hex);
                Ui.Set(previewRgb, "RGB  " + Mathf.RoundToInt(Mathf.Clamp01(c.R) * 255f)
                    + "  " + Mathf.RoundToInt(Mathf.Clamp01(c.G) * 255f)
                    + "  " + Mathf.RoundToInt(Mathf.Clamp01(c.B) * 255f));
                Ui.Set(picking, "NOW PICKING: " + activeSlot.Name.ToUpperInvariant());
                Ui.Set(pickingHint, activeSlot.Hint);
            }
            RefreshStatus();
            syncing = false;
        }

        void RefreshStatus()
        {
            if (status == null) return;
            if (note != null)
            {
                Ui.Set(status, note);
                Ui.Tint(status, UiTheme.C(noteError ? Palette.SlotDanger : Palette.SlotOk));
            }
            else
            {
                Ui.Set(status, "Changes are saved automatically to wttg2mp.cfg [Theme].");
                Ui.Tint(status, UiTheme.C(Palette.SlotTextDim));
            }
        }
    }
}
