using System;
using System.Collections.Generic;
using System.Reflection;
using WTTG2MP.Game.Mirror;

namespace WTTG2MP.Game.Patches
{
    /// <summary>
    /// The guest's kill-switch (plan 1.7): every threat scheduler, the threat-activation handlers, the clock and the
    /// blackout timer are skipped while this process is a guest, so the guest's world runs no threats of its own and
    /// its clock and power follow the host only. The host and single player are untouched (the prefixes return true).
    /// </summary>
    internal static class GuestSchedulers
    {
        /// <summary>True while the local world is a guest's mirror world (set by the plugin).</summary>
        public static Func<bool> Active = () => false;

        /// <summary>
        /// Mode A (M6): a threat the host sent at the guard runs in the guard's own world, so its methods are let through for that
        /// sequence (Modes/Guard/CoopGuest).
        /// </summary>
        public static Func<MethodBase, bool> Lifted = m => false;

        /// <summary>Some skipped methods run every frame: no new id string per call.</summary>
        static readonly Dictionary<MethodBase, string> ids = new Dictionary<MethodBase, string>();
        static readonly Dictionary<string, int> blocked = new Dictionary<string, int>();

        public static int TotalBlocked { get; private set; }

        /// <summary>How often each skipped method was called (method id -> count), for the smoke audit and overlay.</summary>
        public static Dictionary<string, int> Blocked { get { return blocked; } }

        public static int BlockedCount(string id)
        {
            int n;
            return blocked.TryGetValue(id, out n) ? n : 0;
        }

        /// <summary>Prefix for every kill-switch target: skip the original while the guest mirror is active.</summary>
        public static bool SkipPrefix(MethodBase __originalMethod)
        {
            if (!Active() || Lifted(__originalMethod)) return true;
            Count(__originalMethod);
            return false;
        }

        /// <summary>Counts one skipped call (also used by the custom guest guards of M4).</summary>
        public static void Count(MethodBase m)
        {
            string id;
            if (!ids.TryGetValue(m, out id)) ids[m] = id = m.DeclaringType.Name + "." + m.Name;
            int n;
            blocked.TryGetValue(id, out n);
            blocked[id] = n + 1;
            TotalBlocked++;
            if (n == 0) MpLog.Info("guest kill-switch: skipped " + id + " (first call; further calls are counted)");
        }

        /// <summary>
        /// Prefix on SteamSlinger.UnlockSteamAchievement: replayed host events never unlock achievements, and on WTTG2+ nothing in a
        /// mirrored night does.
        /// </summary>
        public static bool AchievementPrefix()
        {
            return !Replay.Active && !(GameCompat.Plus && Active());
        }

        /// <summary>
        /// Prefix on WTTG2+'s Hacker Mode button: that separate game has no multiplayer, so it does not start while a session is on.
        /// </summary>
        public static bool HackerModePrefix()
        {
            MpSession s = Plugin.Instance.Session;
            if (!s.Active) return true;
            s.Refuse(Core.Protocol.Difficulties.HackerModeRefused);
            if (!Plugin.Instance.Lobby.Visible) Plugin.Instance.Lobby.Toggle(); // it shows the reason
            return false;
        }

        public static void ResetCounters()
        {
            blocked.Clear();
            TotalBlocked = 0;
        }
    }
}
