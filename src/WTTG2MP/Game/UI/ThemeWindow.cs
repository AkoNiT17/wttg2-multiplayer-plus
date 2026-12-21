using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;
using WTTG2MP.Game.UI.Kit;

namespace WTTG2MP.Game.UI
{
    /// <summary>
    /// The interface colour settings, opened by the F8 menu's "Settings: interface colours" button: every
    /// <see cref="Palette"/> colour in three columns, each with a swatch and a "#RRGGBB" field. A valid colour is applied
    /// to every open mod screen at once (see <see cref="ThemeRuntime"/>) and saved to wttg2mp.cfg [Theme]; an empty field
    /// or "Reset all colours" restores the built-in colours. Shown only while the F8 lobby is visible.
    /// </summary>
    internal sealed class ThemeWindow
    {
        const float WinW = 900f, RowH = 24f, RowGap = 2f, HeadH = 24f, ColGap = 12f, FieldW = 88f, IntroH = 30f;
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
            float winH = UWindow.TitleHeight + 8f + IntroH + 6f + maxCol + 8f + 26f + 10f;
            win = new UWindow(layer, "Settings.exe", UiIcon.Gear, WinX, WinY, WinW, winH, Hide);
            RectTransform b = win.Body;

            Text intro = Ui.Text(b, "Intro", "Interface colours: click a field, type #RRGGBB and press Enter. A valid colour applies to every open screen at once and is saved to wttg2mp.cfg [Theme].", 12, UiTheme.C(Palette.TextDim), TextAnchor.UpperLeft);
            Ui.Place(intro.rectTransform, 0f, 0f, w, IntroH);
            float top = IntroH + 6f;
            for (int c = 0; c < Columns.Length; c++)
            {
                float x = c * (colW + ColGap);
                float y = top;
                foreach (string group in Columns[c])
                {
                    Text head = Ui.Text(b, "Group_" + group, group, 12, UiTheme.C(Palette.Accent), TextAnchor.MiddleLeft, FontRole.Os);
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
            status = Ui.Text(b, "Status", "", 12, UiTheme.C(Palette.TextDim), TextAnchor.MiddleLeft);
            status.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(status.rectTransform, 182f, footY, w - 182f, 26f);
            RefreshStatus();
            Sync(true);
        }

        void BuildRow(RectTransform b, PaletteSlot slot, float x, float y, float colW)
        {
            RectTransform rt = Ui.Place(Ui.Rect(b, "Row_" + slot.Key), x, y, colW, RowH);
            Image sw = Ui.Image(rt, "Swatch", UiTheme.Panel(3), UiTheme.C(slot.Value.WithAlpha(1f)), true);
            Ui.Place(sw.rectTransform, 0f, 2f, 22f, RowH - 4f);
            Image edge = Ui.Image(sw.rectTransform, "Edge", UiTheme.Outline(3, 1f), UiTheme.C(Palette.Hairline));
            Ui.Fill(edge.rectTransform);
            UTip.On(sw.gameObject, slot.Hint + " Default " + slot.DefaultHex + ".");
            Text label = Ui.Text(rt, "Name", slot.Name, 12, UiTheme.C(Palette.Text), TextAnchor.MiddleLeft);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Place(label.rectTransform, 28f, 0f, colW - 28f - FieldW - 4f, RowH);
            InputField f = Ui.Input(rt, "Hex_" + slot.Key, "#" + slot.Hex, 7, false, "#RRGGBB");
            Ui.Place((RectTransform)f.transform, colW - FieldW, 1f, FieldW, RowH - 2f);
            PaletteSlot s = slot;
            f.onValueChanged.AddListener(text => Typed(s, text));
            f.onEndEdit.AddListener(text => Finished(s, text));
            rows.Add(new Row { Slot = slot, Swatch = sw, Field = f });
        }

        /// <summary>Live preview while a valid colour is typed (the caller saves; nothing happens for a partial value).</summary>
        void Typed(PaletteSlot slot, string text)
        {
            if (syncing || text == null) return;
            string trimmed = text.Trim();
            if (trimmed.Length < 6) return;
            string error;
            if (!ThemeRuntime.ApplyHex(slot, trimmed, out error)) return;
            Save(slot);
            note = slot.Name + " set to " + slot.Hex + ".";
            noteError = false;
            Sync(false);
        }

        /// <summary>Enter, a click elsewhere or leaving the field: apply the colour or explain what is wrong and restore the field.</summary>
        void Finished(PaletteSlot slot, string text)
        {
            if (syncing) return;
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

        void Save(PaletteSlot slot)
        {
            // A colour equal to the built-in default is stored as empty, so future changes of the defaults still reach it.
            cfg.SaveTheme(slot.Key, slot.Hex == slot.DefaultHex ? "" : "#" + slot.Hex);
        }

        void ResetAll()
        {
            foreach (PaletteSlot slot in Palette.Slots)
            {
                ThemeRuntime.Reset(slot);
                cfg.SaveTheme(slot.Key, "");
            }
            note = "All colours restored to their built-in defaults.";
            noteError = false;
            Sync(true);
        }

        /// <summary>Updates swatches and (unless focused) the hex fields from the current palette; with force also the focused field.</summary>
        void Sync(bool force)
        {
            syncing = true;
            foreach (Row r in rows)
            {
                Ui.Tint(r.Swatch, UiTheme.C(r.Slot.Value.WithAlpha(1f)));
                if (force || !r.Field.isFocused)
                {
                    string want = "#" + r.Slot.Hex;
                    if (r.Field.text != want) r.Field.text = want;
                }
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
                Ui.Tint(status, UiTheme.C(noteError ? Palette.Danger : Palette.Ok));
            }
            else
            {
                Ui.Set(status, "Changes are saved automatically to wttg2mp.cfg [Theme].");
                Ui.Tint(status, UiTheme.C(Palette.TextDim));
            }
        }
    }
}
