using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using ZenFulcrum.EmbeddedBrowser;

namespace WTTG2MP.Game.Patches
{
    /// <summary>
    /// Fixes for two bugs of the game's own in-game browser (ZenFulcrum Embedded Browser, Chromium), present without the mod
    /// too. They apply in every mode, single player included.
    ///
    /// 1. Pages with nothing clickable, wikis with no links or with every link twice. AnnBehaviour.pageLoaded (the browser's
    ///    load-finished event) defines the page's click functions and builds the wiki links through Browser.EvalJS. EvalJS runs
    ///    a script only when Browser.IsLoaded, which also asks Chromium whether it is still loading; when Chromium still says
    ///    yes at that moment, the scripts wait for the next load-finished event: this page stays dead, and the next page gets
    ///    them on top of its own (BuildWiki twice). While pageLoaded runs, a loaded page counts as loaded.
    ///
    /// 2. Ctrl+C that stops copying until Alt is pressed again. The browser gets only raw key down/up events, and only while it
    ///    has keyboard focus; Chromium keeps the modifier state itself. A lost key-up (Alt+Tab, a desktop shortcut that grabs
    ///    the keys, focus leaving the browser with a key down) leaves the modifier held in Chromium, so Ctrl+C arrives as
    ///    Ctrl+Alt+C. The modifiers sent down are tracked; one Unity says is up for a few frames, or any when the browser has
    ///    lost keyboard focus, gets its key-up sent.
    /// </summary>
    internal static class BrowserFixes
    {
        static readonly AccessTools.FieldRef<Browser, bool> LoadPending = AccessTools.FieldRefAccess<Browser, bool>("loadPending");
        static readonly AccessTools.FieldRef<Browser, int> BrowserId = AccessTools.FieldRefAccess<Browser, int>("browserId");

        // ---- 1. page setup on load ----

        /// <summary>The frame AnnBehaviour.pageLoaded runs in (-1: not running). A frame, not a bool, so a throw cannot leave it set.</summary>
        static int pageLoadedFrame = -1;
        static int lastLoggedFrame = -1;

        /// <summary>Page setups that would have waited for the next page (smoke, log).</summary>
        public static int PagesRescued { get; private set; }

        // AnnBehaviour.pageLoaded(JSONNode) (private; Browser.onLoad)
        public static void PageLoadedPrefix() { pageLoadedFrame = Time.frameCount; }
        public static void PageLoadedPostfix() { pageLoadedFrame = -1; }

        // Browser.IsLoaded (getter)
        public static void IsLoadedPostfix(Browser __instance, ref bool __result)
        {
            if (__result || pageLoadedFrame != Time.frameCount || __instance == null) return;
            // as IsLoaded, without the "Chromium still loading" part: a browser, no new navigation since the event, a real page
            if (!__instance.IsReady || LoadPending(__instance)) return;
            string url = __instance.Url;
            if (string.IsNullOrEmpty(url) || url == "about:blank") return;
            __result = true;
            if (lastLoggedFrame != Time.frameCount)
            {
                lastLoggedFrame = Time.frameCount;
                PagesRescued++;
                MpLog.Info("browser fix: page set up while Chromium still reported loading (" + PagesRescued + " so far): " + url);
            }
        }

        // ---- 2. stuck modifiers ----

        sealed class Mod
        {
            public readonly string Name;
            public readonly int Code;
            public readonly KeyCode[] Keys;
            public Mod(string name, int code, params KeyCode[] keys) { Name = name; Code = code; Keys = keys; }
        }

        // Windows key codes as ZenFulcrum's KeyMappings sends them
        static readonly Mod[] Mods =
        {
            new Mod("Shift", 16, KeyCode.LeftShift, KeyCode.RightShift),
            new Mod("Ctrl", 17, KeyCode.LeftControl, KeyCode.RightControl),
            new Mod("Alt", 18, KeyCode.LeftAlt, KeyCode.RightAlt),
            new Mod("LeftWin", 91, KeyCode.LeftWindows, KeyCode.LeftCommand),
            new Mod("RightWin", 92, KeyCode.RightWindows, KeyCode.RightCommand),
        };

        /// <summary>A key-up reaches the browser a frame after Unity sees the key up (it comes through OnGUI); wait longer.</summary>
        const int UpFrames = 3;

        sealed class Held
        {
            public readonly bool[] Down = new bool[Mods.Length];
            public readonly int[] UpFor = new int[Mods.Length];
        }

        static readonly Dictionary<int, Held> held = new Dictionary<int, Held>();

        /// <summary>Key-ups sent for a stuck modifier (smoke, log).</summary>
        public static int Released { get; private set; }

        static int ModIndex(KeyCode k)
        {
            for (int i = 0; i < Mods.Length; i++)
                foreach (KeyCode c in Mods[i].Keys)
                    if (c == k) return i;
            return -1;
        }

        static bool UnityHolds(Mod m)
        {
            foreach (KeyCode c in m.Keys) if (Input.GetKey(c)) return true;
            return false;
        }

        // Browser.HandleInput() (protected; Browser.Update, after the key events of the frame went to Chromium)
        public static void HandleInputPostfix(Browser __instance)
        {
            if (__instance == null) return;
            IBrowserUI ui = __instance.UIHandler;
            int id = BrowserId(__instance);
            if (ui == null || id == 0) return;
            int key = __instance.GetInstanceID();
            Held h;
            held.TryGetValue(key, out h);
            bool focused = ui.KeyboardHasFocus;

            // what Chromium was sent this frame (BrowserInput sends the UI's key events only while it has keyboard focus)
            if (focused && __instance.EnableInput && ui.KeyEvents != null)
            {
                foreach (Event e in ui.KeyEvents)
                {
                    if (e == null || (e.type != EventType.KeyDown && e.type != EventType.KeyUp)) continue;
                    int i = ModIndex(e.keyCode);
                    if (i < 0) continue;
                    if (h == null) held[key] = h = new Held();
                    h.Down[i] = e.type == EventType.KeyDown;
                    h.UpFor[i] = 0;
                }
            }
            if (h == null) return;

            for (int i = 0; i < Mods.Length; i++)
            {
                if (!h.Down[i]) continue;
                string why = null;
                if (!focused) why = "the browser lost keyboard focus";
                else if (UnityHolds(Mods[i])) h.UpFor[i] = 0;
                else if (++h.UpFor[i] >= UpFrames) why = "its key-up never reached the browser";
                if (why == null) continue;
                BrowserNative.zfb_keyEvent(id, false, Mods[i].Code);
                h.Down[i] = false;
                h.UpFor[i] = 0;
                Released++;
                MpLog.Info("browser fix: released a stuck " + Mods[i].Name + " (" + why + "; " + Released + " so far)");
            }
        }
    }
}
