using System.Collections.Generic;
using System.IO;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.State;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    /// <summary>Two players on WTTG2+ (protocol 1.15, plus-plan P0): several enemies, the difficulty, the date events, the capabilities.</summary>
    public class PlusSessionTests
    {
        const byte Tanner = 8, Delfalco = 11;

        static T RoundTrip<T>(T m) where T : IMessage
        {
            MsgType t;
            return (T)Codec.Decode(Codec.Encode(m), out t);
        }

        /// <summary>The message as an older build sent it: without its last <paramref name="tail"/> bytes.</summary>
        static T FromOlder<T>(T m, int tail) where T : IMessage
        {
            byte[] b = Codec.Encode(m);
            System.Array.Resize(ref b, b.Length - tail);
            MsgType t;
            return (T)Codec.Decode(b, out t);
        }

        [Fact]
        public void Enemy_sets_never_hold_idle_or_locked()
        {
            Assert.Equal(0u, EnemySet.Of(ThreatBoard.EnemyIdle));
            Assert.Equal(0u, EnemySet.Of(ThreatBoard.EnemyLocked));
            Assert.Equal(0u, EnemySet.Of(255));
            Assert.Equal(5, EnemySet.Count(EnemySet.Original));
            Assert.True(EnemySet.Has(EnemySet.Of(Tanner), Tanner));
        }

        [Fact]
        public void Every_active_enemy_travels_in_the_delta_and_the_snapshot()
        {
            var w = new WorldState { EnemyState = ThreatBoard.EnemyCult, MoreEnemies = EnemySet.Of(Tanner) | EnemySet.Of(Delfalco) };
            WorldState s = RoundTrip(new FullSnapshotMsg { World = w }).World;
            Assert.Equal(w.AllEnemies, s.AllEnemies);
            Assert.Equal(w.Fingerprint(true), s.Fingerprint(true));

            var got = new WorldState();
            var diff = new List<IMessage>();
            WorldDiff.Diff(new WorldState(), w, false, diff);
            foreach (IMessage m in diff) WorldDiff.Apply(got, RoundTrip(m), new HashSet<string>());
            Assert.Equal(w.AllEnemies, got.AllEnemies);

            // only the second enemy leaves: the first value stays the same
            WorldState next = w.Clone();
            next.MoreEnemies = EnemySet.Of(Tanner);
            diff.Clear();
            WorldDiff.Diff(w, next, false, diff);
            Assert.Single(diff);
            WorldDiff.Apply(got, RoundTrip(diff[0]), new HashSet<string>());
            Assert.Equal(next.AllEnemies, got.AllEnemies);
        }

        [Fact]
        public void An_older_host_has_no_second_enemy_and_only_the_1337_switch()
        {
            Assert.Equal(0u, FromOlder(new EnemyMutexMsg { State = 5, More = 0x100 }, 4).More);
            Assert.Equal(0u, FromOlder(new FullSnapshotMsg { World = new WorldState { EnemyState = 5, MoreEnemies = 0x100 } }, 4).World.MoreEnemies);
            PhaseChangedMsg p = FromOlder(new PhaseChangedMsg { Phase = GamePhase.Live, LeetMode = true, Difficulty = GameDifficulty.Leet }, 2);
            Assert.Equal(GameDifficulty.Leet, p.Difficulty);
            Assert.Null(p.Events);
        }

        [Fact]
        public void The_threat_tracker_follows_an_enemy_behind_another()
        {
            var tracker = new ThreatTracker();
            var events = new List<ThreatEvent>();
            for (double t = 0; t < 30; t++) tracker.Reconcile(ThreatBoard.EnemyHitman, EnemySet.Of(ThreatBoard.EnemyCult), t, events);
            Assert.Contains(events, e => e.Kind == ThreatKind.Hitman);
            Assert.Contains(events, e => e.Kind == ThreatKind.Cult);
        }

        [Fact]
        public void Difficulty_and_events_travel_and_an_unknown_difficulty_is_a_protocol_error()
        {
            PhaseChangedMsg p = RoundTrip(new PhaseChangedMsg { Phase = GamePhase.Loading, Difficulty = GameDifficulty.Nightmare, Events = DateEvents.Christmas | DateEvents.NewYear });
            Assert.Equal(GameDifficulty.Nightmare, p.Difficulty);
            Assert.Equal(DateEvents.Christmas | DateEvents.NewYear, p.Events);
            MsgType t;
            Assert.Throws<ProtocolException>(() => Codec.Decode(Codec.Encode(new PhaseChangedMsg { Difficulty = (GameDifficulty)5 }), out t));
        }

        [Fact]
        public void Capabilities_round_trip()
        {
            var ms = new MemoryStream();
            new GameCapabilities { Plus = true, Enemies = 0x1FBE, Features = GameFeatures.Keypad | GameFeatures.Phone }.Write(new BinaryWriter(ms));
            ms.Position = 0;
            GameCapabilities c = GameCapabilities.Read(new BinaryReader(ms));
            Assert.True(c.Plus);
            Assert.Equal(11, EnemySet.Count(c.Enemies));
            Assert.Equal(GameFeatures.Keypad | GameFeatures.Phone, c.Features);
        }

        [Fact]
        public void Only_a_wttg2plus_host_needs_a_newer_guest()
        {
            Assert.Equal(15, ProtocolInfo.RequiredGuestMinor(ModeId.Operator, false, true));
            Assert.Equal(ProtocolInfo.RequiredGuestMinor(ModeId.Operator, false), ProtocolInfo.RequiredGuestMinor(ModeId.Operator, false, false));
        }

        [Fact]
        public void The_banner_names_wttg2plus_enemies()
        {
            Assert.Equal("Tanner is here", ThreatBoard.PlusBanner(null, Tanner, EnemySet.Of(Tanner), false));
            Assert.Equal("Someone is in the apartment - Tanner and Delfalco are here",
                ThreatBoard.PlusBanner("Someone is in the apartment", ThreatBoard.EnemyCult, EnemySet.Of(ThreatBoard.EnemyCult) | EnemySet.Of(Tanner) | EnemySet.Of(Delfalco), false));
            Assert.Null(ThreatBoard.PlusBanner(null, 0, 0, false));
            Assert.Equal("The Breather is after the hacker", ThreatBoard.PlusBanner("Something is waiting at the dead drop", ThreatBoard.EnemyBreather, EnemySet.Of(ThreatBoard.EnemyBreather), false));
        }
    }
}
