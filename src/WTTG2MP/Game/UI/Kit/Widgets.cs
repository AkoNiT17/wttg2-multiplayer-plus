using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using WTTG2MP.Core.Ui;

namespace WTTG2MP.Game.UI.Kit
{
    /// <summary>A themed button: flat face with a hairline edge, optional icon, label; hover and press tints from uGUI.</summary>
    internal sealed class UButton
    {
        public readonly RectTransform Rt;
        public readonly Button Button;
        public readonly Image Face;
        public readonly Text Label;
        public readonly Image IconImage;
        ThemeColor baseFace;

        public UButton(Transform parent, string label, UnityAction onClick, UiIcon? icon, ThemeColor face, int fontSize)
        {
            baseFace = face;
            Face = Ui.Image(parent, "Button_" + label, UiTheme.Panel(5), face, true);
            Rt = Face.rectTransform;
            Image edge = Ui.Image(Rt, "Edge", UiTheme.Outline(5, 1f), UiTheme.C(Palette.SlotHairline));
            Ui.Fill(edge.rectTransform);
            float left = 8f;
            if (icon.HasValue)
            {
                IconImage = Ui.Icon(Rt, icon.Value, UiTheme.C(Palette.SlotAccent));
                IconImage.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                IconImage.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                IconImage.rectTransform.pivot = new Vector2(0f, 0.5f);
                IconImage.rectTransform.anchoredPosition = new Vector2(7f, 0f);
                IconImage.rectTransform.sizeDelta = new Vector2(16f, 16f);
                left = 27f;
            }
            Label = Ui.Text(Rt, "Label", label, fontSize, UiTheme.C(Palette.SlotText), icon.HasValue ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Fill(Label.rectTransform, icon.HasValue ? left : 6f, 0f, 6f, 0f);
            Button = Rt.gameObject.AddComponent<Button>();
            Button.targetGraphic = Face;
            ColorBlock colors = Ui.Tints();
            colors.disabledColor = Color.white; // the Disabled slot itself is the switched-off face colour
            Button.colors = colors;
            Button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) Button.onClick.AddListener(onClick);
            Button.onClick.AddListener(UiRoot.Unfocus);
        }

        public UButton At(float x, float y, float w, float h)
        {
            Ui.Place(Rt, x, y, w, h);
            return this;
        }

        public bool Interactable
        {
            get { return Button.interactable; }
            set
            {
                if (Button.interactable == value) return;
                Button.interactable = value;
                // Look the slot's colour up again: a live theme edit changed the Palette field since the button was built.
                ThemeColor restore = baseFace.Slot != null ? UiTheme.C(baseFace.Slot, baseFace.Color.a) : baseFace;
                Ui.Tint(Face, value ? restore : UiTheme.C(Palette.SlotDisabled));
                Ui.Tint(Label, UiTheme.C(value ? Palette.SlotText : Palette.SlotTextFaint));
                if (IconImage != null) Ui.Tint(IconImage, UiTheme.C(value ? Palette.SlotAccent : Palette.SlotTextFaint));
            }
        }

        public void SetText(string s) { Ui.Set(Label, s); }

        public void SetFace(ThemeColor c)
        {
            baseFace = c;
            if (Button == null || Button.interactable) Ui.Tint(Face, c);
        }

        public void SetIcon(UiIcon icon)
        {
            if (IconImage != null && IconImage.sprite != UiTheme.Icon(icon)) IconImage.sprite = UiTheme.Icon(icon);
        }

        public void SetActive(bool on) { Ui.SetActive(Rt, on); }

        public void Tip(string text) { UTip.On(Rt.gameObject, text); }
    }

    /// <summary>
    /// A row of tabs in the style of the game's OS: the selected tab is lit with an accent underline, the others dim.
    /// </summary>
    internal sealed class UTabBar
    {
        public readonly RectTransform Rt;
        readonly List<UButton> tabs = new List<UButton>();
        readonly List<Image> lines = new List<Image>();
        readonly Action<int> changed;
        public int Selected { get; private set; }

        public UTabBar(Transform parent, string[] labels, UiIcon?[] icons, Action<int> changed, float x, float y, float w, float h, float tabWidth = 0f)
        {
            this.changed = changed;
            Rt = Ui.Place(Ui.Rect(parent, "Tabs"), x, y, w, h);
            float tw = tabWidth > 0f ? tabWidth : (w - (labels.Length - 1) * 4f) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                int k = i;
                UButton b = new UButton(Rt, labels[i], () => Select(k, true), icons != null ? icons[i] : null, UiTheme.C(Palette.SlotGlassDeep), 12).At(i * (tw + 4f), 0f, tw, h);
                b.Label.fontStyle = FontStyle.Bold;
                Image line = Ui.Image(b.Rt, "Underline", UiTheme.White, UiTheme.C(Palette.SlotAccent));
                line.rectTransform.anchorMin = new Vector2(0f, 0f);
                line.rectTransform.anchorMax = new Vector2(1f, 0f);
                line.rectTransform.pivot = new Vector2(0.5f, 0f);
                line.rectTransform.offsetMin = new Vector2(4f, 1f);
                line.rectTransform.offsetMax = new Vector2(-4f, 3f);
                tabs.Add(b);
                lines.Add(line);
            }
            Select(0, false);
        }

        public UButton Tab(int i) { return tabs[i]; }

        public void Select(int i, bool notify)
        {
            if (i < 0 || i >= tabs.Count) return;
            Selected = i;
            for (int k = 0; k < tabs.Count; k++)
            {
                bool on = k == i;
                tabs[k].SetFace(UiTheme.C(on ? Palette.SlotButtonFace : Palette.SlotGlassDeep));
                if (tabs[k].Button.interactable) Ui.Tint(tabs[k].Label, UiTheme.C(on ? Palette.SlotText : Palette.SlotTextDim));
                Ui.SetActive(lines[k], on);
            }
            if (notify && changed != null) changed(i);
        }

        /// <summary>Shows the selection without calling back (state set from outside, e.g. key M).</summary>
        public void Show(int i)
        {
            if (i != Selected) Select(i, false);
        }

        public void SetLabel(int i, string s) { tabs[i].SetText(s); }

        public void SetInteractable(bool on)
        {
            foreach (UButton b in tabs) b.Interactable = on;
            if (on) Select(Selected, false);
        }
    }

    /// <summary>A switch: a flat track with a sliding square knob (on = accent), and its label.</summary>
    internal sealed class UToggle
    {
        public readonly RectTransform Rt;
        readonly Image track, knob;
        readonly Text label;
        readonly Button button;
        bool on;
        public Action<bool> Changed;

        public UToggle(Transform parent, string text, bool value, float x, float y, float w)
        {
            Rt = Ui.Place(Ui.Rect(parent, "Toggle_" + text), x, y, w, 22f);
            track = Ui.Image(Rt, "Track", UiTheme.Panel(9), UiTheme.C(Palette.SlotGlassDeep), true);
            Ui.Place(track.rectTransform, 0f, 2f, 36f, 18f);
            knob = Ui.Image(track.rectTransform, "Knob", UiTheme.White, UiTheme.C(Palette.SlotTextDim));
            label = Ui.Text(Rt, "Label", text, 13, UiTheme.C(Palette.SlotText));
            Ui.Place(label.rectTransform, 44f, 0f, w - 44f, 22f);
            button = Rt.gameObject.AddComponent<Button>();
            button.targetGraphic = track;
            ColorBlock colors = Ui.Tints();
            colors.disabledColor = Color.white; // the Disabled slot itself is the switched-off face colour (as on UButton)
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() =>
            {
                Set(!on);
                if (Changed != null) Changed(on);
            });
            on = !value;
            Set(value);
        }

        public bool Value { get { return on; } }

        public void Set(bool v)
        {
            if (v == on) return;
            on = v;
            Ui.Place(knob.rectTransform, v ? 20f : 2f, 2f, 14f, 14f);
            Apply();
        }

        void Apply()
        {
            bool enabled = button == null || button.interactable;
            Ui.Tint(knob, UiTheme.C(!enabled ? Palette.SlotTextFaint : on ? Palette.SlotText : Palette.SlotTextDim));
            Ui.Tint(track, UiTheme.C(!enabled ? Palette.SlotDisabled : on ? Palette.SlotAccentDim : Palette.SlotGlassDeep));
            Ui.Tint(label, UiTheme.C(!enabled ? Palette.SlotTextFaint : Palette.SlotText));
        }

        public void SetText(string s) { Ui.Set(label, s); }

        public bool Interactable
        {
            get { return button.interactable; }
            set
            {
                if (button.interactable == value) return;
                button.interactable = value;
                Apply();
            }
        }
    }

    /// <summary>A progress bar: track, fill (colour by state), an optional label on top.</summary>
    internal sealed class UMeter
    {
        public readonly RectTransform Rt;
        readonly Image fill;
        readonly RectTransform fillRt;
        public readonly Text Label;

        public UMeter(Transform parent, float x, float y, float w, float h, bool label)
        {
            Image track = Ui.Image(parent, "Meter", UiTheme.Panel(3), UiTheme.C(Palette.SlotGlassDeep));
            Rt = Ui.Place(track.rectTransform, x, y, w, h);
            Image edge = Ui.Image(Rt, "Edge", UiTheme.Outline(3, 1f), UiTheme.C(Palette.SlotHairline));
            Ui.Fill(edge.rectTransform);
            fill = Ui.Image(Rt, "Fill", UiTheme.Panel(3), UiTheme.C(Palette.SlotAccent));
            fillRt = fill.rectTransform;
            fillRt.anchorMin = new Vector2(0f, 0f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.offsetMin = new Vector2(1.5f, 1.5f);
            fillRt.offsetMax = new Vector2(1.5f, -1.5f);
            if (label)
            {
                Label = Ui.Text(Rt, "Label", "", 11, UiTheme.C(Palette.SlotText), TextAnchor.MiddleCenter, FontRole.Mono, true);
                Ui.Fill(Label.rectTransform);
            }
        }

        float shown = -1f;

        /// <summary>Fill 0..1 (the width animates towards the value).</summary>
        public void Set(float value, ThemeColor color)
        {
            value = Mathf.Clamp01(value);
            shown = shown < 0f ? value : Mathf.Lerp(shown, value, Mathf.Clamp01(Time.unscaledDeltaTime * 10f));
            float w = Mathf.Max(0f, (Rt.rect.width - 3f) * shown);
            if (Mathf.Abs(fillRt.sizeDelta.x - w) > 0.25f) fillRt.sizeDelta = new Vector2(w, fillRt.sizeDelta.y);
            Ui.Tint(fill, color);
        }
    }

    /// <summary>A small pill with a word in it ("IR", "LIVE", "OPEN").</summary>
    internal sealed class UBadge
    {
        public readonly RectTransform Rt;
        readonly Image bg;
        readonly Text text;

        public UBadge(Transform parent, string word, ThemeColor color, float x, float y, float w, float h, int fontSize = 11)
        {
            bg = Ui.Image(parent, "Badge_" + word, UiTheme.Panel(Mathf.Max(2, (int)(h * 0.5f) - 1)), color);
            Rt = Ui.Place(bg.rectTransform, x, y, w, h);
            text = Ui.Text(Rt, "Text", word, fontSize, UiTheme.C(Palette.SlotTextOnAccent), TextAnchor.MiddleCenter, FontRole.Mono);
            text.fontStyle = FontStyle.Bold;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Fill(text.rectTransform);
        }

        public void Set(string word, ThemeColor color)
        {
            Ui.Set(text, word);
            Ui.Tint(bg, color);
        }

        public void SetActive(bool on) { Ui.SetActive(Rt, on); }
    }

    /// <summary>A window in the style of the game's computer OS: a flat black title bar with the program name in the
    /// game's condensed face, square orange minimise/close buttons, a thin orange border. The title bar drags the window.
    /// The icon is kept in the signature but not drawn: the game's windows have none.</summary>
    internal sealed class UWindow
    {
        public readonly RectTransform Rt;
        public readonly RectTransform Body;
        public readonly Text Title;
        public const float TitleHeight = 32f;
        const float ChromeButton = 22f;

        public UWindow(Transform parent, string title, UiIcon icon, float x, float y, float w, float h, UnityAction onClose)
        {
            Rt = Ui.Glass(parent, "Window_" + title, 0, true, UiTheme.C(Palette.SlotWindow));
            Ui.Place(Rt, x, y, w, h);
            Image bar = Ui.Image(Rt, "TitleBar", UiTheme.White, UiTheme.C(Palette.SlotWindowTitle), true);
            RectTransform br = bar.rectTransform;
            br.anchorMin = new Vector2(0f, 1f);
            br.anchorMax = new Vector2(1f, 1f);
            br.pivot = new Vector2(0.5f, 1f);
            br.offsetMin = new Vector2(1f, -TitleHeight);
            br.offsetMax = new Vector2(-1f, -1f);
            bar.transform.SetSiblingIndex(0); // under the border, so the orange edge runs round the title bar too
            Title = Ui.Text(br, "Title", title, 18, UiTheme.C(Palette.SlotText), TextAnchor.MiddleLeft, FontRole.Display);
            Ui.Fill(Title.rectTransform, 11f, 0f, 70f, 0f);
            // Minimise and close buttons like the game's windows (close is live, minimise only decorative).
            Image min = Ui.Image(br, "Minimize", UiTheme.White, UiTheme.C(Palette.SlotChrome));
            Chrome(min.rectTransform, onClose != null ? -(10f + ChromeButton) : -6f);
            Image dash = Ui.Image(min.rectTransform, "Dash", UiTheme.White, UiTheme.C(Palette.SlotText));
            dash.rectTransform.anchorMin = dash.rectTransform.anchorMax = dash.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            dash.rectTransform.sizeDelta = new Vector2(12f, 3f);
            if (onClose != null)
            {
                UButton close = new UButton(br, "", onClose, null, UiTheme.C(Palette.SlotChrome), 12);
                Chrome(close.Rt, -6f);
                Ui.SetActive(close.Rt.Find("Edge"), false);
                Image cross = Ui.Icon(close.Rt, UiIcon.Close, UiTheme.C(Palette.SlotText));
                Ui.Fill(cross.rectTransform, 5f, 5f, 5f, 5f);
            }
            bar.gameObject.AddComponent<UDrag>().Target = Rt;
            Body = Ui.Rect(Rt, "Body");
            Ui.Fill(Body, 12f, TitleHeight + 8f, 12f, 10f);
        }

        static void Chrome(RectTransform rt, float x)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(x, 0f);
            rt.sizeDelta = new Vector2(ChromeButton, ChromeButton);
        }

        public void SetTitle(string s) { Ui.Set(Title, s); }
    }

    /// <summary>Drags a window by its title bar (kept inside the canvas).</summary>
    internal sealed class UDrag : MonoBehaviour, IDragHandler
    {
        public RectTransform Target;

        public void OnDrag(PointerEventData e)
        {
            if (Target == null) return;
            float s = UiRoot.Get().Scale;
            Vector2 p = Target.anchoredPosition + e.delta / Mathf.Max(0.01f, s);
            float w = UiRoot.Get().Width, h = UiRoot.Get().Height;
            p.x = Mathf.Clamp(p.x, -Target.sizeDelta.x + 60f, w - 60f);
            p.y = Mathf.Clamp(p.y, -h + 30f, 0f);
            Target.anchoredPosition = p;
        }
    }

    /// <summary>Calls an action on pointer down (the click still reaches the graphic under the pointer, e.g. an InputField).</summary>
    internal sealed class UPointerDown : MonoBehaviour, IPointerDownHandler
    {
        public Action Down;

        public void OnPointerDown(PointerEventData e)
        {
            if (e != null && e.button != PointerEventData.InputButton.Left) return;
            if (Down != null) Down();
        }
    }

    /// <summary>Hover text of an element (shown by the root's tooltip after a short delay).</summary>
    internal sealed class UTip : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public string Text;

        public static UTip On(GameObject go, string text)
        {
            UTip t = go.GetComponent<UTip>() ?? go.AddComponent<UTip>();
            t.Text = text;
            Graphic g = go.GetComponent<Graphic>();
            if (g != null) g.raycastTarget = true;
            return t;
        }

        public void OnPointerEnter(PointerEventData e) { UiRoot.Get().Tooltip.Show(this); }
        public void OnPointerExit(PointerEventData e) { UiRoot.Get().Tooltip.Hide(this); }
        void OnDisable() { if (UiRoot.Get().Tooltip != null) UiRoot.Get().Tooltip.Hide(this); }
    }

    /// <summary>The one tooltip box: follows the mouse, wraps at 380 units, stays on screen.</summary>
    internal sealed class UTooltip : MonoBehaviour
    {
        RectTransform box;
        Text text;
        UTip current;
        float since;

        public static UTooltip Build(RectTransform layer)
        {
            var t = layer.gameObject.AddComponent<UTooltip>();
            t.box = Ui.Glass(layer, "Tooltip", 6, false, UiTheme.C(Palette.SlotGlassDeep));
            t.text = Ui.Text(t.box, "Text", "", 13, UiTheme.C(Palette.SlotText), TextAnchor.UpperLeft);
            Ui.Fill(t.text.rectTransform, 9f, 7f, 9f, 7f);
            t.box.gameObject.SetActive(false);
            return t;
        }

        public void Show(UTip tip)
        {
            current = tip;
            since = Time.unscaledTime;
        }

        public void Hide(UTip tip)
        {
            if (current == tip) current = null;
        }

        public string Shown { get { return box != null && box.gameObject.activeSelf ? text.text : null; } }

        void LateUpdate()
        {
            bool show = current != null && current.isActiveAndEnabled && !string.IsNullOrEmpty(current.Text) && Time.unscaledTime - since > 0.35f;
            if (box.gameObject.activeSelf != show) box.gameObject.SetActive(show);
            if (!show) return;
            Ui.Set(text, current.Text);
            const float w = 380f;
            if (Mathf.Abs(box.sizeDelta.x - w) > 0.5f) box.sizeDelta = new Vector2(w, box.sizeDelta.y);
            float h = Mathf.Min(320f, text.preferredHeight + 16f);
            UiRoot root = UiRoot.Get();
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root.Rect, Input.mousePosition, null, out local);
            float x = local.x + root.Width * 0.5f + 16f, y = root.Height * 0.5f - local.y + 18f;
            x = Mathf.Min(x, root.Width - w - 4f);
            y = Mathf.Min(y, root.Height - h - 4f);
            Ui.Place(box, x, y, w, h);
        }
    }
}
