using DG.Tweening;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using WTTG2MP.Game.UI.Kit;

namespace WTTG2MP.Game
{
    /// <summary>
    /// Esc skips the game's intro up to the title camera's move down to the two masked figures: on the splash scene
    /// the Reflect Studios logo (the title loads at once), on the title scene the "Help me" video and the wait before
    /// the title is presented (<c>TitleManager.presentTitle</c> runs at once, which starts the camera move).
    /// With WTTG2+ only the logo is skipped: that mod presents the title itself once its assets are loaded, and never clears the
    /// game's "still waiting" flag, so a skip would show the title too early or twice.
    /// </summary>
    internal static class IntroSkip
    {
        static readonly AccessTools.FieldRef<SplashManager, bool> SplashStartActive = AccessTools.FieldRefAccess<SplashManager, bool>("startActive");
        static readonly AccessTools.FieldRef<TitleManager, bool> StageActive = AccessTools.FieldRefAccess<TitleManager, bool>("stageTimeActive");
        static readonly AccessTools.FieldRef<TitleHelpMeHook, bool> VideoReady = AccessTools.FieldRefAccess<TitleHelpMeHook, bool>("videoReadyToPlay");
        static readonly AccessTools.FieldRef<TitleHelpMeHook, RawImage> VideoImage = AccessTools.FieldRefAccess<TitleHelpMeHook, RawImage>("helpMeRawImage");
        static readonly System.Reflection.MethodInfo PresentTitle = AccessTools.Method(typeof(TitleManager), "presentTitle");

        static bool splashSkipped;

        public static void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape) || UiRoot.Typing) return;
            int scene = SceneManager.GetActiveScene().buildIndex;
            if (scene == GameBridge.SceneSplash) SkipSplash();
            else if (scene == GameBridge.SceneTitle && !GameCompat.Plus) SkipTitleIntro();
        }

        static void SkipSplash()
        {
            if (splashSkipped) return; // the title is already loading
            SplashManager splash = Object.FindObjectOfType<SplashManager>();
            if (splash == null) return;
            // The logo is one DOTween sequence (the only tweens on the splash) whose end loads the title: killed, so the
            // title is not loaded a second time. Nothing killed and the logo started: it has already loaded the title.
            int killed = DOTween.KillAll();
            if (killed == 0 && !SplashStartActive(splash)) return;
            SplashStartActive(splash) = false;
            splashSkipped = true;
            MpLog.Info("intro: Esc skipped the splash logo");
            SceneManager.LoadScene(GameBridge.SceneTitle);
        }

        static void SkipTitleIntro()
        {
            TitleManager title = TitleManager.Ins;
            if (title == null) return;
            bool skipped = false;
            TitleHelpMeHook help = Object.FindObjectOfType<TitleHelpMeHook>();
            if (help != null && help.enabled)
            {
                VideoPlayer video = help.GetComponent<VideoPlayer>();
                if (video != null && video.enabled) // the hook disables its player when the video has ended
                {
                    // The hook's Update starts the video once it is prepared: switched off, it never does.
                    help.enabled = false;
                    VideoReady(help) = false;
                    video.Stop();
                    video.enabled = false;
                    RawImage image = VideoImage(help);
                    if (image != null) image.enabled = false;
                    skipped = true;
                }
            }
            if (StageActive(title))
            {
                StageActive(title) = false;
                PresentTitle.Invoke(title, null);
                skipped = true;
            }
            if (skipped) MpLog.Info("intro: Esc skipped to the title camera");
        }
    }
}
