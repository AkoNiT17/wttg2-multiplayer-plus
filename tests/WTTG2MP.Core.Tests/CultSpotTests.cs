using System.Collections.Generic;
using System.IO;
using WTTG2MP.Core.Config;
using WTTG2MP.Core.Director;
using WTTG2MP.Core.Protocol;
using WTTG2MP.Core.Rules;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    /// <summary>
    /// The director's cult spawn spot (protocol 1.14, owner answer 20 Dec 2026): sent now only a spot in the hacker's room, a trap
    /// any spot (its trigger says when, the spot where); the spot reaches the game call; the wire carries it both ways.
    /// </summary>
    public class CultSpotTests
    {
        // spots 0 and 1 in the main room, 2 in the bathroom
        static readonly byte[] Rooms = { BuildingModel.LocMainRoom, BuildingModel.LocMainRoom, BuildingModel.LocBathRoom };

        static DirectorWorld World(byte location = BuildingModel.LocMainRoom)
        {
            return new DirectorWorld
            {
                Live = true,
                MutexIdle = true,
                ThreatsBegun = true,
                PowerOn = true,
                CultSpawnHere = true,
                Place = location == BuildingModel.LocBathRoom ? GuardPlace.Bathroom : GuardPlace.MainRoom,
                PlaceName = location == BuildingModel.LocBathRoom ? "Bathroom" : "Main room",
                Location = location,
                CultSpotRooms = Rooms,
                DirectorHere = true,
            };
        }

        sealed class Runner
        {
            public DirectorRun Run;
            public readonly List<byte> Spots = new List<byte>();

            public bool Go(DirectorCard c, DirectorTrigger t, string text, out string detail)
            {
                Spots.Add(Run.FiringSpot);
                detail = null;
                return true;
            }
        }

        static DirectorRun Rich(out double now, out Runner r)
        {
            var run = new DirectorRun(new DirectorSettings { StartPoints = 20, Cap = 20, Cue = HackerCue.None });
            r = new Runner { Run = run };
            var ev = new List<DirectorEvent>();
            run.Tick(0, World(), r.Go, ev);
            now = 200;
            run.Tick(now, World(), r.Go, ev);
            return run;
        }

        static DirectorVerdict Play(DirectorRun run, DirectorTrigger t, DirectorWorld w, double now, byte spot, DirectorCard card = DirectorCard.Cult)
        {
            byte id;
            return run.Play(card, t, null, w, now, new List<DirectorEvent>(), out id, false, spot);
        }

        [Fact]
        public void Sent_now_a_spot_in_the_hackers_room_reaches_the_game_call()
        {
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            Assert.True(Play(run, DirectorTrigger.Now, World(), now, 1).Accepted);
            run.Tick(now + 0.1, World(), r.Go, new List<DirectorEvent>());
            Assert.Equal(new byte[] { 1 }, r.Spots.ToArray());
            Assert.Equal(CultSpot.None, run.FiringSpot); // only while the call runs
        }

        [Fact]
        public void Sent_now_a_spot_in_another_room_is_refused_without_cost()
        {
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            DirectorVerdict v = Play(run, DirectorTrigger.Now, World(), now, 2);
            Assert.Equal(DirectorReason.SpotElsewhere, v.Reason);
            Assert.Equal(20, run.Whole);
            Assert.Contains("trap", DirectorText.Status(v.Reason, v.Detail));
        }

        [Fact]
        public void A_spot_that_moved_out_of_the_hackers_room_during_the_cue_is_refunded()
        {
            var run = new DirectorRun(new DirectorSettings { StartPoints = 20, Cap = 20, Cue = HackerCue.Vague });
            var r = new Runner { Run = run };
            var ev = new List<DirectorEvent>();
            run.Tick(0, World(), r.Go, ev);
            run.Tick(200, World(), r.Go, ev);
            Assert.True(Play(run, DirectorTrigger.Now, World(), 200, 0).Accepted);
            run.Tick(200 + DirectorDeck.CueSeconds + 0.1, World(BuildingModel.LocBathRoom), r.Go, ev);
            Assert.Empty(r.Spots);
            Assert.Equal(20, run.Whole);
            Assert.Contains(ev, e => e.Phase == DirectorPhase.Refused);
        }

        [Fact]
        public void A_trap_may_use_any_spot_and_fires_there_on_its_trigger()
        {
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            // armed while the hacker is in the main room, for the bathroom's spot, sprung when he is at the PC
            Assert.True(Play(run, DirectorTrigger.AtPc, World(), now, 2).Accepted);
            Assert.Equal((byte)2, run.Traps[0].Spot);
            DirectorWorld atPc = World();
            atPc.AtPc = true;
            atPc.CultSpawnHere = false; // the hacker's room needs no spawn of its own: the spot is chosen
            var ev = new List<DirectorEvent>();
            run.Tick(now + 1, atPc, r.Go, ev);
            run.Tick(now + 1 + DirectorDeck.TriggerHold + 0.1, atPc, r.Go, ev);
            Assert.Equal(new byte[] { 2 }, r.Spots.ToArray());
        }

        [Fact]
        public void Without_a_spot_the_card_keeps_the_games_own_gate()
        {
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            DirectorWorld none = World();
            none.CultSpawnHere = false;
            Assert.Equal(DirectorReason.NoCultSpawn, Play(run, DirectorTrigger.Now, none, now, CultSpot.None).Reason);
            Assert.True(Play(run, DirectorTrigger.Now, World(), now, CultSpot.None).Accepted);
            run.Tick(now + 0.1, World(), r.Go, new List<DirectorEvent>());
            Assert.Equal(new[] { CultSpot.None }, r.Spots.ToArray());
        }

        [Fact]
        public void A_spot_the_host_does_not_have_or_on_another_card_is_refused()
        {
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Now, World(), now, 3).Reason);
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Bathroom, World(), now, 7).Reason);
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Now, World(), now, 0, DirectorCard.Knock).Reason);
            DirectorWorld noList = World();
            noList.CultSpotRooms = null;
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Now, noList, now, 0).Reason);
            DirectorWorld gap = World();
            gap.CultSpotRooms = new byte[] { CultSpot.None, BuildingModel.LocMainRoom };
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Now, gap, now, 0).Reason);
            Assert.True(Play(run, DirectorTrigger.Now, gap, now, 1).Accepted);
        }

        // ---------------------------------------------------------------- the board

        static List<CultSpot> Spots()
        {
            return new List<CultSpot>
            {
                new CultSpot { Index = 0, Location = BuildingModel.LocMainRoom, Room = "Main room" },
                new CultSpot { Index = 2, Location = BuildingModel.LocBathRoom, Room = "Bathroom", CheckDistance = true, DistanceThreshold = 2.5f, SeePlayer = true },
            };
        }

        [Fact]
        public void The_board_carries_the_spot_for_the_cult_card_only()
        {
            var b = new DirectorBoard();
            b.OnSpots(Spots());
            b.Select(DirectorCard.Cult);
            Assert.Equal(CultSpot.None, b.AimedSpot);
            b.SetSpot(2);
            Assert.Equal((byte)2, b.AimedSpot);
            Assert.Contains("#3 BATHROOM", b.SendText(0));
            b.Select(DirectorCard.Knock);
            Assert.Equal(CultSpot.None, b.AimedSpot); // kept for the cult card, not sent with another
            b.Select(DirectorCard.Cult);
            Assert.Equal((byte)2, b.AimedSpot);
            b.SetSpot(2); // the same pin again: the game picks
            Assert.Equal(CultSpot.None, b.Spot);
            b.SetSpot(1); // not one of the host's
            Assert.Equal(CultSpot.None, b.Spot);
            b.SetSpot(0);
            b.OnSpots(new List<CultSpot> { Spots()[1] }); // a new world without spot #1
            Assert.Equal(CultSpot.None, b.Spot);
            b.SetSpot(2);
            b.Reset();
            Assert.Equal(CultSpot.None, b.Spot);
            Assert.Empty(b.Spots);
        }

        [Fact]
        public void A_spot_describes_how_the_figure_behaves()
        {
            string d = Spots()[1].Describe();
            Assert.StartsWith("#3 Bathroom", d);
            Assert.Contains("within 2.5 m once it sees the hacker", d);
            Assert.Contains("leaves when he looks away", d);
            var t = new TrapInfo { Card = DirectorCard.Cult, Trigger = DirectorTrigger.AtPc, Left = 60f, Spot = 2 };
            Assert.Contains("@ #3 Bathroom", DirectorBoard.TrapText(t, Spots()));
            Assert.Contains("@ #3 Bathroom", DirectorBoard.MapTrapNote(new[] { t }, Spots()));
            t.Spot = CultSpot.None;
            Assert.DoesNotContain("@", DirectorBoard.TrapText(t, Spots()));
        }

        [Fact]
        public void A_dark_spot_has_its_own_numbers_and_plays_by_the_same_rules()
        {
            const byte dark = CultSpot.DarkBase + 1;
            var c = new CultSpot { Index = dark, Location = BuildingModel.LocMainRoom, Room = "Main room" };
            Assert.True(c.Dark);
            Assert.Equal("D2 Main room", c.Name);
            Assert.False(CultSpot.IsDark(CultSpot.None));
            Assert.Equal("#64", CultSpot.Label(CultSpot.DarkBase - 1));

            var rooms = new byte[dark + 1];
            for (int i = 0; i < rooms.Length; i++) rooms[i] = CultSpot.None;
            rooms[dark] = BuildingModel.LocMainRoom;
            double now;
            Runner r;
            DirectorRun run = Rich(out now, out r);
            DirectorWorld bath = World(BuildingModel.LocBathRoom);
            bath.CultSpotRooms = rooms;
            Assert.Equal(DirectorReason.SpotElsewhere, Play(run, DirectorTrigger.Now, bath, now, dark).Reason);
            DirectorWorld main = World();
            main.CultSpotRooms = rooms;
            Assert.Equal(DirectorReason.BadSpot, Play(run, DirectorTrigger.Now, main, now, CultSpot.DarkBase).Reason); // a gap
            Assert.True(Play(run, DirectorTrigger.Now, main, now, dark).Accepted);
            run.Tick(now + 30, main, r.Go, new List<DirectorEvent>());
            Assert.Equal(new[] { dark }, r.Spots.ToArray());
        }

        // ---------------------------------------------------------------- the wire

        static T RoundTrip<T>(T msg) where T : class, IMessage
        {
            MsgType type;
            IMessage back = Codec.Decode(Codec.Encode(msg), out type);
            Assert.Equal(msg.Type, type);
            return (T)back;
        }

        [Fact]
        public void The_spot_travels_with_the_play_the_state_and_the_spot_list()
        {
            Assert.Equal((byte)2, RoundTrip(new DirectorPlayMsg { Id = 1, Card = DirectorCard.Cult, Trigger = DirectorTrigger.Now, Spot = 2 }).Spot);
            Assert.Equal(CultSpot.None, RoundTrip(new DirectorPlayMsg { Id = 1, Card = DirectorCard.Cult, Trigger = DirectorTrigger.Now }).Spot);

            var st = new DirectorStateMsg();
            st.Traps.Add(new TrapInfo { Id = 1, Card = DirectorCard.Cult, Trigger = DirectorTrigger.AtPc, Spot = 2 });
            st.Traps.Add(new TrapInfo { Id = 2, Card = DirectorCard.Blackout, Trigger = DirectorTrigger.Outside, Spot = CultSpot.None });
            DirectorStateMsg sb = RoundTrip(st);
            Assert.Equal((byte)2, sb.Traps[0].Spot);
            Assert.Equal(CultSpot.None, sb.Traps[1].Spot);
            Assert.Equal(CultSpot.None, new TrapInfo().Spot); // built without one: none
            var plain = new DirectorStateMsg();
            plain.Traps.Add(new TrapInfo { Id = 1, Card = DirectorCard.Lucas, Trigger = DirectorTrigger.Outside });
            var withNone = new DirectorStateMsg();
            withNone.Traps.Add(new TrapInfo { Id = 1, Card = DirectorCard.Lucas, Trigger = DirectorTrigger.Outside, Spot = CultSpot.None });
            Assert.Equal(Codec.Encode(plain), Codec.Encode(withNone)); // no spot: the 1.13 layout

            var sm = new DirectorSpotsMsg();
            sm.Spots.AddRange(Spots());
            DirectorSpotsMsg mb = RoundTrip(sm);
            Assert.Equal(2, mb.Spots.Count);
            Assert.Equal((byte)2, mb.Spots[1].Index);
            Assert.Equal(BuildingModel.LocBathRoom, mb.Spots[1].Location);
            Assert.Equal("Bathroom", mb.Spots[1].Room);
            Assert.True(mb.Spots[1].CheckDistance && mb.Spots[1].SeePlayer && !mb.Spots[1].LookAtPlayer);
            Assert.Equal(2.5f, mb.Spots[1].DistanceThreshold);
        }

        [Fact]
        public void Payloads_from_before_1_14_read_as_no_spot()
        {
            // a 1.13 director's play: no spot byte at the end
            byte[] play = Codec.Encode(new DirectorPlayMsg { Id = 3, Card = DirectorCard.Cult, Trigger = DirectorTrigger.Now, Spot = 0 });
            byte[] old = new byte[play.Length - 1];
            System.Array.Copy(play, old, old.Length);
            MsgType t;
            Assert.Equal(CultSpot.None, ((DirectorPlayMsg)Codec.Decode(old, out t)).Spot);

            // a 1.13 host's state: no trap spots after the auto flag
            var st = new DirectorStateMsg();
            st.Traps.Add(new TrapInfo { Id = 1, Card = DirectorCard.Cult, Trigger = DirectorTrigger.AtPc, Spot = 0 });
            byte[] full = Codec.Encode(st);
            byte[] cut = new byte[full.Length - 2]; // the count and one spot (written only when a trap has a spot)
            System.Array.Copy(full, cut, cut.Length);
            Assert.Equal(CultSpot.None, ((DirectorStateMsg)Codec.Decode(cut, out t)).Traps[0].Spot);
        }

        [Fact]
        public void A_bad_spot_list_is_a_protocol_error()
        {
            var sm = new DirectorSpotsMsg();
            sm.Spots.Add(new CultSpot { Index = CultSpot.None, Room = "x" });
            Assert.Throws<ProtocolException>(() => RoundTrip(sm));
            byte[] tooMany = { (byte)MsgType.DirectorSpots, 1, CultSpot.MaxSpots + 1 };
            MsgType t;
            Assert.Throws<ProtocolException>(() => Codec.Decode(tooMany, out t));
        }
    }
}
