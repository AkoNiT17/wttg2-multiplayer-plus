using System;
using System.Collections;
using System.Collections.Generic;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.Session;
using WTTG2MP.Core.State;
using WTTG2MP.Game.Mirror;
using WTTG2MP.Game.Patches;

namespace WTTG2MP.Game.Smoke
{
    /// <summary>
    /// Smoke "plus" (plus-plan P0, two instances on WTTG2+, mode E): the host sets every enemy of WTTG2+ active, one by one and two at
    /// once, and the guest must stay connected, hold the same enemies, name them in the banner and start none of its own. Only the
    /// enemy states are set, not the visits: a real one ends the hacker's night. The steps are the mirror smoke's.
    /// </summary>
    internal sealed partial class SmokeRunner
    {
        IEnumerator PlusHostSmoke()
        {
            CommonFacts();
            HookInbox();
            MpSession s = plugin.Session;
            HostWorldSync sync = plugin.HostSync;
            report.Add("runs_on_wttg2plus", GameCompat.Plus, GameCompat.Capabilities().ToString());
            if (!GameCompat.Plus) yield break;
            bool ok = false;
            IEnumerator w = Wait(() => GameBridge.Phase == GamePhase.Title && s.IsHosting, 180f, r => ok = r);
            while (w.MoveNext()) yield return null;
            report.Add("hosting", ok, s.StatusText);
            if (!ok) yield break;
            w = Wait(() => s.PeerConnected && GameBridge.TitleReady, 180f, r => ok = r);
            while (w.MoveNext()) yield return null;
            report.Add("guest_joined", ok, s.PeerName);
            if (!ok) yield break;
            report.Add("host_new_game_started", GameBridge.StartIsolatedNewGame(GameDifficulty.Casual, "smoke plus host"), null);
            w = Wait(() => sync.Sending && sync.Sender.SnapshotsSent >= 1, 360f, r => ok = r);
            while (w.MoveNext()) yield return null;
            report.Add("snapshot_sent_after_guest_ready", ok, null);
            if (!ok) yield break;

            uint all = GameCompat.Capabilities().Enemies & ~EnemySet.Original;
            byte last = 0;
            for (byte e = EnemySet.FirstPlus; e <= WorldState.MaxEnemyState; e++)
            {
                if (!EnemySet.Has(all, e)) continue;
                IEnumerator one = EnemyStep("enemy_" + e, EnemySet.Of(e), 5f);
                while (one.MoveNext()) yield return null;
                if (last != 0)
                {
                    IEnumerator two = EnemyStep("enemies_" + last + "_" + e, EnemySet.Of(last) | EnemySet.Of(e), 1f);
                    while (two.MoveNext()) yield return null;
                }
                last = e;
            }
            IEnumerator none = EnemyStep("no_enemy", 0, 1f);
            while (none.MoveNext()) yield return null;
            IEnumerator d = Delay(60f);
            while (d.MoveNext()) yield return null;
            report.Add("guest_stayed_connected", s.PeerConnected && s.Host.GuestReady, s.StatusText);
            report.Add("host_kill_switch_inert", GuestSchedulers.TotalBlocked == 0, GuestSchedulers.TotalBlocked + " calls skipped on the host (must be 0)");
            report.Fact("exceptions_in_host", Dev.LogWatch.Exceptions);
            s.SendChat("smoke:done");
            w = Wait(() => s.Host == null || s.Host.State == HostState.Listening, 60f, r => ok = r);
            while (w.MoveNext()) yield return null;
        }

        IEnumerator EnemyStep(string name, uint set, float settle)
        {
            return Step(name, () => GameCompat.SetEnemies(ENEMY_STATE.IDLE, set), () => plugin.HostSync.Current.AllEnemies == set, settle);
        }

        IEnumerator PlusGuestSmoke()
        {
            CommonFacts();
            HookInbox();
            MpSession s = plugin.Session;
            GuestMirror gm = plugin.GuestMirror;
            bool ok = false;
            IEnumerator w = Wait(() => s.PeerConnected, 240f, r => ok = r);
            while (w.MoveNext()) yield return null;
            report.Add("joined", ok, s.StatusText);
            if (!ok) yield break;
            GameCapabilities caps = s.Guest.Welcome.Game;
            report.Add("host_capabilities_received", caps != null && caps.Plus, caps != null ? caps.ToString() : "none");
            w = Wait(() => GameBridge.Phase == GamePhase.Live && gm.Mirror.HasSnapshot, 420f, r => ok = r);
            while (w.MoveNext()) yield return null;
            report.Add("guest_live_with_snapshot", ok, null);
            if (!ok) yield break;
            report.Add("same_difficulty", s.Guest.HostDifficulty == GameDifficulty.Casual && GameCompat.Difficulty == GameDifficulty.Casual,
                "host " + s.Guest.HostDifficulty + ", guest " + GameCompat.Difficulty);
            report.Add("same_date_events", s.Guest.HostEvents == GameCompat.Events, "host " + s.Guest.HostEvents + ", guest " + GameCompat.Events);

            bool done = false;
            w = Wait(() => inbox.Count > 0 || !s.IsGuestActive, 180f, r => ok = r);
            while (!done)
            {
                if (w.MoveNext())
                {
                    yield return null;
                    continue;
                }
                if (inbox.Count == 0) break; // the host is gone
                string line = inbox.Dequeue();
                if (line.StartsWith("smoke:step:", StringComparison.Ordinal))
                {
                    string name = line.Split(':')[2];
                    IEnumerator c = CompareStep(line);
                    while (c.MoveNext()) yield return null;
                    string wanted = EnemySet.PlusBanner(gm.Mirror.Target.AllEnemies), banner = plugin.OperatorGuest.Banner;
                    report.Add("banner_" + name, wanted == null || (banner != null && banner.Contains(wanted)), banner ?? "no banner");
                }
                else if (line == "smoke:done") done = true;
                w = Wait(() => inbox.Count > 0 || !s.IsGuestActive, 180f, r => ok = r);
            }
            report.Add("connected_to_the_end", done && s.PeerConnected, s.StatusText);
            report.Add("enemies_never_changed_locally", gm.EnemyCorrections == 0, gm.EnemyCorrections + " corrections");
            foreach (string id in new[] { "BombMakerManager.Update", "KidnapperManager.Update", "EXEManager.Update", "TannerManager.Update", "DelfalcoBehaviour.Update" })
                report.Fact("held_back." + id, GuestSchedulers.BlockedCount(id));
            report.Add("own_killers_held_back", GuestSchedulers.BlockedCount("KidnapperManager.Update") > 0, null);
            report.Add("mirror_actions_without_errors", gm.ActionErrors == 0, gm.ActionsDone + " actions, " + gm.ActionErrors + " errors");
            report.Add("no_exceptions_in_guest", Dev.LogWatch.Exceptions == 0, Dev.LogWatch.Exceptions + " exceptions logged");
            for (int i = 0; i < Dev.LogWatch.First.Count; i++) report.Fact("guest_exception_" + i, Dev.LogWatch.First[i]);
            foreach (KeyValuePair<string, int> kv in GuestSchedulers.Blocked) report.Fact("skipped." + kv.Key, kv.Value);
            if (s.Active) s.Stop("smoke done");
        }
    }
}
