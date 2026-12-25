using UnityEngine;
using UnityEngine.UI;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.Ui;
using WTTG2MP.Game.Modes.Director;
using WTTG2MP.Game.UI.Kit;

namespace WTTG2MP.Game.UI
{
    /// <summary>Mode B: the hacker's PC screen over the camera picture (key V or the button in the PC tab), live while it is open.</summary>
    internal sealed partial class OperatorConsole
    {
        RectTransform screenRt, screenArea, screenCursor;
        RawImage screenImage;
        Text screenNote;

        PcScreenView PcScreen { get { return Dir.Screen; } }

        void ToggleScreen()
        {
            PcScreen.Open = !PcScreen.Open;
        }

        void BuildScreen()
        {
            UiRect p = layout.Picture;
            screenRt = Ui.Glass(mainLayer, "PcScreen", 6, true, UiTheme.C(Palette.SlotGlassDeep));
            Ui.Place(screenRt, p);
            Ui.Header(screenRt, "The hacker's screen", 10f, 6f, p.W - 120f, UiIcon.Monitor);
            Ui.Button(screenRt, "CLOSE [V]", ToggleScreen, null, null, 12).At(p.W - 100f, 5f, 90f, 22f);
            screenArea = Ui.Place(Ui.Rect(screenRt, "Area"), 8f, 32f, p.W - 16f, p.H - 40f);
            screenImage = Ui.Raw(screenArea, "Picture", null, Color.white);
            Image ring = Ui.Image(screenImage.rectTransform, "Cursor", UiTheme.Circle, Color.black);
            screenCursor = ring.rectTransform;
            screenCursor.pivot = new Vector2(0.5f, 0.5f);
            screenCursor.sizeDelta = new Vector2(12f, 12f);
            Ui.Fill(Ui.Image(screenCursor, "Dot", UiTheme.Circle, UiTheme.C(Palette.SlotCaution)).rectTransform, 2f, 2f, 2f, 2f);
            screenNote = Ui.Text(screenArea, "Note", "", 16, UiTheme.C(Palette.SlotTextDim), TextAnchor.MiddleCenter);
            Ui.Fill(screenNote.rectTransform);
            Ui.SetActive(screenRt, false);
        }

        void TickScreen()
        {
            if (screenRt == null) return;
            PcScreenView v = PcScreen;
            Ui.SetActive(screenRt, v.Open);
            if (!v.Open) return;
            bool has = v.Picture != null;
            Ui.SetActive(screenImage, has);
            Ui.SetActive(screenNote, !has);
            if (!has)
            {
                Ui.Set(screenNote, v.Status == PcScreenStatus.NotShared ? "The hacker does not share his screen"
                    : v.Status == PcScreenStatus.PcOff ? "The PC is off"
                    : v.Status == PcScreenStatus.Failed ? "The hacker's game gave no picture; trying again"
                    : "Waiting for the hacker's screen...");
                return;
            }
            if (screenImage.texture != v.Picture) screenImage.texture = v.Picture;
            Rect a = screenArea.rect;
            float w = Mathf.Min(a.width, a.height * v.Aspect), h = w / v.Aspect;
            Ui.Place(screenImage.rectTransform, (a.width - w) * 0.5f, (a.height - h) * 0.5f, w, h);
            Ui.SetActive(screenCursor, v.Cursor.HasValue);
            if (!v.Cursor.HasValue) return;
            screenCursor.anchorMin = screenCursor.anchorMax = v.Cursor.Value;
            screenCursor.anchoredPosition = Vector2.zero;
        }
    }
}
