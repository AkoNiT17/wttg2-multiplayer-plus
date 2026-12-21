using UnityEngine;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Game.Avatar;
using WTTG2MP.Game.Modes.Operator;
using WTTG2MP.Game.UI;

namespace WTTG2MP.Game.Modes.Director
{
    /// <summary>
    /// The solo test of mode B (<see cref="MpSession.StartHostSolo"/>): one player hosts and is also the director. The host's
    /// game runs as always (the engine, the hold, the cues); its in-process director gets what a real one would (the console's
    /// states and events, the deck's state and results, the hacker's pose) and plays through the same requests. The switch key
    /// swaps between playing the hacker and the director's console; while the console is up the hacker's controls are locked
    /// (the night goes on) and the hacker's model stands where the player is, for the cameras. Never sent to the game's world:
    /// the guest mirror's messages (snapshots, deltas, actors) are dropped, the host's world is the real one.
    /// </summary>
    internal sealed class SoloSwitch
    {
        readonly HostToasts toasts;

        public SoloSwitch(HostToasts toasts)
        {
            this.toasts = toasts;
        }

        /// <summary>The player wants the director's console (false: the hacker plays).</summary>
        public bool DirectorView { get; private set; }
        public int Switches { get; private set; }

        /// <summary>Every frame before the console's update: the switch key and the guards around it.</summary>
        public void Update(MpSession s, OperatorHost oh, GhostManager ghosts)
        {
            if (!s.Solo || GameBridge.Phase != GamePhase.Live)
            {
                Set(false, ghosts, null);
                return;
            }
            // the game's own death sequence needs the hacker's camera and controls
            if (DirectorView && oh.Threats.HostDied)
            {
                Set(false, ghosts, "The hacker died: back to the hacker");
                return;
            }
            if (UI.Kit.UiRoot.Typing || UI.Kit.GameLock.Locked || !Input.GetKeyDown(Plugin.Instance.Cfg.SoloSwitchKey.Value)) return;
            if (DirectorView)
            {
                Set(false, ghosts, "Hacker");
                return;
            }
            if (!s.SoloConnected)
            {
                toasts.ShowCue("The solo director is not connected yet");
                return;
            }
            if (oh.Threats.HostDied) return;
            if (GameManager.PauseManager != null && GameManager.PauseManager.Paused)
            {
                toasts.ShowCue("Unpause first");
                return;
            }
            PLAYER_STATE ps = StateManager.PlayerState;
            if (ps == PLAYER_STATE.BUSY || ps == PLAYER_STATE.STAGING)
            {
                toasts.ShowCue("The hacker is busy: try again in a moment");
                return;
            }
            Set(true, ghosts, "Director");
        }

        void Set(bool director, GhostManager ghosts, string toast)
        {
            if (director == DirectorView) return;
            DirectorView = director;
            Switches++;
            // the hacker's model is for the cameras only: it must not stand in the hacker's own view
            if (!director) ghosts.Reset();
            if (toast != null) toasts.ShowCue("Solo test: " + toast + " (" + Plugin.Instance.Cfg.SoloSwitchKey.Value + " switches)");
            MpLog.Info("solo test: " + (director ? "the director's console" : "the hacker"));
        }

        /// <summary>The host's messages to its in-process director: the console's and the deck's, and the hacker's pose.</summary>
        public void Pump(MpSession s, OperatorGuest op, DirectorGuest director, GhostManager ghosts)
        {
            IMessage msg;
            while ((msg = s.SoloTake()) != null)
            {
                var av = msg as AvatarStateMsg;
                if (av != null)
                {
                    op.OnHostAvatar(av);
                    if (DirectorView && op.Engaged) ghosts.OnAvatar(av, MpSession.Now);
                    continue;
                }
                var snap = msg as FullSnapshotMsg;
                if (snap != null)
                {
                    if (snap.HasAvatar && snap.Avatar != null) op.OnHostAvatar(snap.Avatar);
                    continue;
                }
                op.Handle(msg);
                director.Handle(s, op, msg);
            }
        }
    }
}
