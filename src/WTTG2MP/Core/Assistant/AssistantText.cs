using WTTG2MP.Core.State;

namespace WTTG2MP.Core.Assistant
{
    /// <summary>What the Wifi section shows about the police trace: a headline, a detail line and the urgency (0..3).</summary>
    public struct TraceView
    {
        public string Head;
        public string Detail;
        /// <summary>0 calm (also no trace), 1..3 as <see cref="PcCountdown.Level"/>; a finished trace is 3.</summary>
        public int Level;
        /// <summary>The countdown is running (or waiting for the threats), so the headline is a time.</summary>
        public bool Counting;
    }

    /// <summary>The wording of the Assistant panel's wifi and sites sections, from the same <see cref="PcState"/> the operator's console shows.</summary>
    public static class AssistantText
    {
        /// <summary>"TP-LINK_1  ·  2 of 3 bars" or "Offline".</summary>
        public static string Network(PcState pc)
        {
            if (pc == null || !pc.Online) return "Offline";
            return (pc.Network.Length > 0 ? pc.Network : "unknown network") + "  ·  " + pc.Bars + " of 3 bars";
        }

        public const string ThreatsNotRunning = "THREATS NOT RUNNING YET";

        /// <summary>"They begin at the first key or in 4:12." (the game's own timer; only the key when it has none).</summary>
        public static string ThreatsStart(double inSeconds)
        {
            return inSeconds > 0 ? "They begin at the first key or in " + PcCountdown.Clock(inSeconds) + "." : "They begin at the first key.";
        }

        public static TraceView Trace(PcState pc)
        {
            var v = new TraceView { Head = "", Detail = "" };
            if (pc == null) return v;
            if (!pc.ThreatsBegun && pc.Trace != TraceStatus.Raid && pc.Trace != TraceStatus.Running)
            {
                // Before the threats the game's trace stands still: say that instead of a frozen clock.
                v.Head = ThreatsNotRunning;
                v.Level = 1;
                string second = pc.Trace == TraceStatus.Waiting
                    ? "The police trace waits at " + PcCountdown.Clock(pc.TraceSecondsLeft) + " until then."
                    : pc.HasHotNetwork ? "Offline; " + HotLine(pc) : "Offline: no trace running.";
                v.Detail = ThreatsStart(pc.ThreatsInSeconds) + "\n" + second;
                return v;
            }
            switch (pc.Trace)
            {
                case TraceStatus.Raid:
                    v.Head = "TRACE COMPLETE: THE POLICE ARE COMING";
                    v.Level = 3;
                    break;
                case TraceStatus.Waiting:
                    v.Head = PcCountdown.Clock(pc.TraceSecondsLeft);
                    v.Detail = "stands still until the night's threats begin; full trace on this network " + PcCountdown.Clock(pc.TraceFullSeconds);
                    v.Counting = true;
                    break;
                case TraceStatus.Running:
                    v.Head = PcCountdown.Clock(pc.TraceSecondsLeft);
                    v.Detail = "until the police roll, " + pc.TraceChance + "% they come; full trace " + PcCountdown.Clock(pc.TraceFullSeconds);
                    v.Level = PcCountdown.Level(pc.TraceSecondsLeft);
                    v.Counting = true;
                    break;
                default:
                    v.Head = "Offline: no trace running";
                    if (pc.HasHotNetwork)
                        v.Detail = HotLine(pc);
                    break;
            }
            return v;
        }

        static string HotLine(PcState pc)
        {
            return pc.HotNetwork + ": back within " + PcCountdown.Clock(pc.HotExpiresIn) + " and the trace resumes at " + PcCountdown.Clock(pc.HotSecondsLeft);
        }

        /// <summary>One cracked network: "NetworkName  ·  password: hunter2".</summary>
        public static string CrackedLine(string network, string password)
        {
            return (string.IsNullOrEmpty(network) ? "(hidden network)" : network) + "  ·  password: " + password;
        }

        /// <summary>"3 sites visited, the key cue lit on 1" for the sites section's header line.</summary>
        public static string SitesSummary(int visited, int cueMarks, bool ownsCue)
        {
            string s = visited + (visited == 1 ? " site visited" : " sites visited");
            return ownsCue ? s + ", the key cue lit on " + cueMarks : s;
        }
    }
}
