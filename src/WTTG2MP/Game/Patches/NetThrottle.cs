using System.Globalization;
using UnityEngine;
using WTTG2MP.Core.Director;

namespace WTTG2MP.Game.Patches
{
    /// <summary>
    /// The director's "Slow internet" card and the matching cheat (protocol 1.15): while active, every browser page load the
    /// game's WifiManager computes is multiplied by <see cref="DirectorDeck.SlowInternetFactor"/> for
    /// <see cref="DirectorDeck.SlowInternetSeconds"/>. The delay is read when a navigation starts, so a page already loading
    /// keeps its own time. Time.time (scaled) is the game's loading clock, so pausing the game holds the remaining time too.
    /// </summary>
    internal static class NetThrottle
    {
        static float until = -1f;

        public static bool Active { get { return Time.time < until; } }
        public static float Factor { get { return DirectorDeck.SlowInternetFactor; } }
        public static float Left { get { float left = until - Time.time; return left > 0f ? left : 0f; } }

        /// <summary>Starts (or restarts) the slowdown; returns its length in seconds.</summary>
        public static double Apply()
        {
            until = Time.time + (float)DirectorDeck.SlowInternetSeconds;
            MpLog.Info("slow internet: page loads x" + DirectorDeck.SlowInternetFactor.ToString("0.0#", CultureInfo.InvariantCulture)
                + " for " + DirectorDeck.SlowInternetSeconds.ToString("0.#", CultureInfo.InvariantCulture) + " s");
            return DirectorDeck.SlowInternetSeconds;
        }

        public static void Reset() { until = -1f; }

        // WifiManager.GenereatePageLoadingTime(): the browser's loading delay after the game's own signal and boost math.
        public static void PageLoadingPostfix(ref float __result)
        {
            if (__result <= 0f || !Active) return;
            __result *= DirectorDeck.SlowInternetFactor;
        }
    }
}
