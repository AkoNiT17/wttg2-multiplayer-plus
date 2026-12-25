using System;
using System.Collections.Generic;
using WTTG2MP.Core.Config;
using WTTG2MP.Core.State;
using Xunit;

namespace WTTG2MP.Core.Tests
{
    public class CameraTableTests
    {
        [Fact]
        public void Migrate_moves_untouched_old_defaults_and_keeps_edited_and_picked_lines()
        {
            List<AnchorSpec> file = CameraTable.Defaults();
            foreach (KeyValuePair<AnchorSpec, AnchorSpec> r in CameraTable.Replaced())
            {
                int i = file.FindIndex(a => a.Name == r.Key.Name);
                if (i >= 0) file[i] = r.Key;
                else file.Add(r.Key);
            }
            file[file.FindIndex(a => a.Name == "Balcony")].Yaw = -90f; // moved by hand: kept
            file.Add(new AnchorSpec("Picked 120000", 1f, 2f, 3f, 0f, 0f, 70f));
            Assert.Equal(2, CameraTable.Migrate(file));
            Assert.Equal(-90f, file.Find(a => a.Name == "Balcony").Yaw);
            Assert.True(file.Find(a => a.Name == "Maintenance room").SamePlace(CameraTable.Defaults().Find(a => a.Name == "Maintenance room")));
            Assert.Null(file.Find(a => a.Name == "Street"));
            Assert.NotNull(file.Find(a => a.Name == "Picked 120000"));
            Assert.Equal(0, CameraTable.Migrate(file));
            Assert.Equal(0, CameraTable.Migrate(CameraTable.Defaults()));
        }

        [Fact]
        public void Camera_fit_fails_inside_geometry_behind_walls_and_at_the_near_clip()
        {
            Assert.True(new CameraFit { Rays = 576, BackFirst = 5, Near = 5, Escaped = 300, Outdoor = true }.Fits);
            Assert.Contains("inside geometry", new CameraFit { Rays = 576, Inside = true, InsideOf = "wall" }.Problem);
            Assert.Contains("from behind", new CameraFit { Rays = 576, BackFirst = 65 }.Problem);
            Assert.Contains("closer than", new CameraFit { Rays = 576, Near = 30 }.Problem);
            Assert.False(new CameraFit().Fits);
            List<float[]> grid = CameraFit.GridDirections(90f, 16f / 9f, 32, 18);
            Assert.Equal(576, grid.Count);
            foreach (float[] d in grid)
            {
                Assert.InRange(d[0] * d[0] + d[1] * d[1] + d[2] * d[2], 0.999f, 1.001f);
                Assert.True(d[2] > 0f);
            }
            Assert.True(grid[0][0] < 0f && grid[0][1] < 0f && grid[575][0] > 0f && grid[575][1] > 0f);
        }

        [Fact]
        public void Camera_fit_fails_an_open_indoor_view_and_a_spot_just_outside_a_culled_area()
        {
            // indoors 0-3 % of the rays hit nothing (the audit); a third open is a missing wall, outdoors it is the sky
            Assert.True(new CameraFit { Rays = 576, Escaped = 19 }.Fits);
            Assert.Contains("hits nothing", new CameraFit { Rays = 576, Escaped = 190 }.Problem);
            Assert.True(new CameraFit { Rays = 576, Escaped = 190, Outdoor = true }.Fits);
            // the balcony of 0.9.3: 0.2 m outside the box of a group with a 0.1 m cull distance, not switched on
            Assert.True(CameraFit.NearlyShown(0.2f, 0.1f, false));
            Assert.False(CameraFit.NearlyShown(0.2f, 0.1f, true));
            Assert.False(CameraFit.NearlyShown(0.05f, 0.1f, false)); // within the cull distance: the game shows it
            Assert.False(CameraFit.NearlyShown(CameraFit.LodMargin + 0.1f, 0.1f, false)); // far away: not this camera's area
            var fit = new CameraFit { Rays = 576, Outdoor = true };
            fit.LodGaps.Add("Outside 0.20 m");
            Assert.Contains("culls by distance", fit.Problem);
            fit.Outdoor = false; // indoors the game culls for the hacker in the same room
            Assert.True(fit.Fits);
            // where a camera hangs outdoors: the balcony and the alley, not the dead drop room or the apartment
            Assert.True(CameraFit.OutdoorAt(3.0f, 42.7f, 6.3f));
            Assert.True(CameraFit.OutdoorAt(16f, 4.0f, 200.5f));
            Assert.False(CameraFit.OutdoorAt(22.4f, 3.3f, 195.3f));
            Assert.False(CameraFit.OutdoorAt(26.0f, 41.85f, -4.6f));
        }

        [Fact]
        public void Defaults_keep_the_old_nine_first_and_add_the_building()
        {
            List<AnchorSpec> d = CameraTable.Defaults();
            Assert.Equal(27, d.Count);
            string[] old = { "Main room", "Desk", "Bathroom", "Main door (outside)", "Hallway", "Stairwell", "Lobby", "Dead drop room", "Dead drop alley" };
            for (int i = 0; i < old.Length; i++)
            {
                Assert.Equal(old[i], d[i].Name);
                Assert.Equal(CameraTable.PageMain, d[i].Page);
            }
            var names = new HashSet<string>();
            foreach (AnchorSpec a in d) Assert.True(names.Add(a.Name), "duplicate camera name " + a.Name);
        }

        [Fact]
        public void Every_default_sits_in_a_surveyed_area_with_matching_floor_and_power()
        {
            foreach (AnchorSpec a in CameraTable.Defaults())
            {
                Assert.True(a.Name.Length <= 32);
                Assert.InRange(a.Fov, 10f, 120f);
                Assert.Equal(BuildingModel.FloorAt(a.X, a.Y, a.Z), a.Floor);
                Assert.True(a.Floor == 0 || BuildingModel.IsBuilt(a.Floor), a.Name + " on an unbuilt floor");
                BuildingArea area = BuildingModel.AreaAt(a.X, a.Y, a.Z);
                // The camera over the main door hangs just outside the corridor box's ceiling; it is still on floor 8's breaker.
                if (area != null) Assert.Equal(area.Power, a.Power.Value);
            }
        }

        [Fact]
        public void Defaults_fill_four_pages_of_at_most_nine()
        {
            var board = new CameraBoard(CameraTable.Defaults());
            Assert.Equal(4, board.PageCount);
            Assert.Equal(CameraTable.PageMain, board.PageName(0));
            Assert.Equal(CameraTable.PageFloors, board.PageName(1));
            Assert.Equal(CameraTable.PageGround, board.PageName(2));
            Assert.Equal(CameraTable.PageStairs, board.PageName(3));
            Assert.Equal(9, board.PageCameras(0).Count);
            Assert.Equal(6, board.PageCameras(1).Count);
            Assert.Equal(6, board.PageCameras(2).Count);
            Assert.Equal(6, board.PageCameras(3).Count);
        }

        [Fact]
        public void Every_built_floor_has_a_stairwell_camera_on_the_stairs_page()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            var floors = new HashSet<int>();
            foreach (AnchorSpec a in cams)
            {
                if (a.Page != CameraTable.PageStairs) continue;
                BuildingArea area = BuildingModel.AreaAt(a.X, a.Y, a.Z);
                Assert.NotNull(area);
                Assert.Equal("stairwell", area.Id);
                Assert.True(floors.Add(a.Floor), "two stairwell cameras on floor " + a.Floor);
                Assert.Equal(CameraPower.Building, a.Power.Value);
            }
            foreach (int f in BuildingModel.BuiltFloors) Assert.True(floors.Contains(f), "no stairwell camera on floor " + f);
            Assert.Equal(BuildingModel.BuiltFloors.Length, floors.Count);
            // floor 8 on the Stairs page is a clone of Main's "Stairwell" (same place and view)
            AnchorSpec main = cams.Find(a => a.Name == "Stairwell"), eight = cams.Find(a => a.Name == "Stairs floor 8");
            Assert.Equal(CameraTable.PageMain, main.Page);
            Assert.Equal(CameraTable.PageStairs, eight.Page);
            Assert.Equal(8, eight.Floor);
            Assert.Equal(main.X, eight.X, 3);
            Assert.Equal(main.Y, eight.Y, 3);
            Assert.Equal(main.Z, eight.Z, 3);
            Assert.Equal(main.Pitch, eight.Pitch, 3);
            Assert.Equal(main.Yaw, eight.Yaw, 3);
            Assert.Equal(main.Fov, eight.Fov, 3);
            Assert.Equal(main.Power.Value, eight.Power.Value);
            // the two new ones sit at the same spot on their floor as the old top / middle / bottom cameras sit on theirs
            AnchorSpec mid = cams.Find(a => a.Name == "Stairs middle"), five = cams.Find(a => a.Name == "Stairs floor 5");
            AnchorSpec three = cams.Find(a => a.Name == "Stairs floor 3"), bottom = cams.Find(a => a.Name == "Stairs bottom");
            foreach (AnchorSpec s in new[] { five, three })
            {
                Assert.Equal(mid.X, s.X, 3);
                Assert.Equal(mid.Z, s.Z, 3);
                Assert.Equal(mid.Pitch, s.Pitch, 3);
                Assert.Equal(mid.Yaw, s.Yaw, 3);
                Assert.Equal(mid.Fov, s.Fov, 3);
                Assert.Equal(CameraTable.PageStairs, s.Page);
            }
            Assert.Equal(BuildingModel.FloorY(5) + (bottom.Y - BuildingModel.FloorY(1)), five.Y, 2);
            Assert.Equal(BuildingModel.FloorY(3) + (bottom.Y - BuildingModel.FloorY(1)), three.Y, 2);
        }

        [Fact]
        public void The_24_cameras_before_the_stairs_page_are_kept_for_the_file_upgrade()
        {
            List<AnchorSpec> prev = CameraTable.PreviousDefaults();
            Assert.Equal(24, prev.Count);
            Assert.False(AnchorFile.SameList(prev, CameraTable.Defaults()));
            Assert.True(AnchorFile.SameList(prev.GetRange(0, 9), CameraTable.OldDefaults()));
            Assert.Equal(0, CameraTable.Migrate(prev));
            foreach (AnchorSpec a in CameraTable.Defaults())
                if (!prev.Exists(p => p.Name == a.Name)) Assert.True(a.Name.StartsWith("Stairs "), a.Name);
            // the 26 defaults of R153, before the floor 8 clone of Main's Stairwell: only that one camera holds the difference
            List<AnchorSpec> prev26 = CameraTable.DefaultsBeforeFloor8Clone();
            Assert.Equal(26, prev26.Count);
            Assert.False(AnchorFile.SameList(prev, prev26));
            Assert.False(AnchorFile.SameList(prev26, CameraTable.Defaults()));
            foreach (AnchorSpec a in CameraTable.Defaults())
                if (!prev26.Exists(p => p.Name == a.Name)) Assert.Equal("Stairs floor 8", a.Name);
            // an edited page or power is not the untouched default file: it must stay a user file (and get a .bak if migrated)
            Assert.True(AnchorFile.SameListExact(prev, CameraTable.PreviousDefaults()));
            Assert.True(AnchorFile.SameListExact(prev26, CameraTable.DefaultsBeforeFloor8Clone()));
            prev[0].Page = "My page";
            Assert.True(AnchorFile.SameList(prev, CameraTable.PreviousDefaults()));
            Assert.False(AnchorFile.SameListExact(prev, CameraTable.PreviousDefaults()));
            prev[0].Page = CameraTable.PreviousDefaults()[0].Page;
            prev[0].Power = CameraPower.Building;
            Assert.False(AnchorFile.SameListExact(prev, CameraTable.PreviousDefaults()));
            prev26[0].Page = "My page";
            Assert.False(AnchorFile.SameListExact(prev26, CameraTable.DefaultsBeforeFloor8Clone()));
        }

        [Fact]
        public void Camera_file_upgrade_recognises_formatted_old_default_sets()
        {
            var errors = new List<string>();
            string oldText = AnchorFile.Format(CameraTable.OldDefaults(), "old header");
            Assert.DoesNotContain(CameraTable.FormatMark, oldText);
            List<AnchorSpec> old = AnchorFile.Parse(oldText, errors);
            Assert.Empty(errors);
            Assert.True(CameraTable.IsOldNineFile(oldText, old));
            Assert.False(CameraTable.IsOldNineFile(AnchorFile.Format(CameraTable.Defaults(), CameraTable.FormatMark), CameraTable.Defaults()));
            foreach (List<AnchorSpec> set in new[] { CameraTable.PreviousDefaults(), CameraTable.DefaultsBeforeFloor8Clone() })
            {
                string text = AnchorFile.Format(set, "header with " + CameraTable.FormatMark);
                List<AnchorSpec> parsed = AnchorFile.Parse(text, errors);
                Assert.Empty(errors);
                Assert.True(CameraTable.IsUntouchedOlderDefaults(parsed));
                Assert.False(CameraTable.IsOldNineFile(text, parsed));
                Assert.Contains(" | floor 8 | building | Main", text); // floor, power and page columns survive the round trip
                parsed[0].Page = "My page";
                Assert.False(CameraTable.IsUntouchedOlderDefaults(parsed));
            }
            string editedText = AnchorFile.Format(CameraTable.PreviousDefaults(), CameraTable.FormatMark)
                .Replace("| " + CameraTable.PageMain, "| My page");
            Assert.False(CameraTable.IsUntouchedOlderDefaults(AnchorFile.Parse(editedText, errors)));
            Assert.Empty(errors);
        }

        [Fact]
        public void Camera_file_round_trip_keeps_floor_power_and_page()
        {
            List<AnchorSpec> d = CameraTable.Defaults();
            var errors = new List<string>();
            List<AnchorSpec> back = AnchorFile.Parse(AnchorFile.Format(d, CameraTable.FormatMark), errors);
            Assert.Empty(errors);
            Assert.Equal(d.Count, back.Count);
            for (int i = 0; i < d.Count; i++)
            {
                Assert.True(d[i].SamePlace(back[i]), d[i].Name);
                Assert.Equal(d[i].Floor, back[i].Floor);
                Assert.Equal(d[i].Power, back[i].Power);
                Assert.Equal(d[i].Page, back[i].Page);
            }
        }

        [Fact]
        public void Optional_parts_parse_and_missing_ones_come_from_the_position()
        {
            var errors = new List<string>();
            List<AnchorSpec> l = AnchorFile.Parse(
                "A = 0, 42, 0 | 0,0,0 | 80\n" +
                "B = 10, 1, 199 | 0,0,0 | 80 | street | building | Outside\n" +
                "C = 0, 11.5, -6 | 0,0,0 | 80 | floor 3 | | \n" +
                "D = 0, 41, -6 | 0,0,0 | 80 | 8 | breaker\n", errors);
            Assert.Empty(errors);
            Assert.Equal(4, l.Count);
            Assert.Equal(-1, l[0].Floor);
            Assert.Null(l[0].Power);
            Assert.Equal(0, l[1].Floor);
            Assert.Equal(CameraPower.Building, l[1].Power);
            Assert.Equal("Outside", l[1].Page);
            Assert.Equal(3, l[2].Floor);
            Assert.Null(l[2].Power);
            Assert.Equal(CameraPower.Breaker, l[3].Power);
            AnchorFile.Complete(l);
            Assert.Equal(8, l[0].Floor);
            Assert.Equal(CameraPower.Breaker, l[0].Power); // inside the apartment
            Assert.Equal(AnchorFile.DefaultPage, l[0].Page);
            Assert.Equal(CameraPower.Building, l[2].Power); // corridor 3: not on the breaker
        }

        [Fact]
        public void The_old_nine_defaults_are_recognised_and_an_edited_file_is_not()
        {
            var old = new List<AnchorSpec>
            {
                new AnchorSpec("Main room", -8.6f, 41.8f, 3.0f, 12f, 125f, 80f),
                new AnchorSpec("Desk", 4.0f, 41.9f, -4.8f, 18f, -55f, 80f),
                new AnchorSpec("Bathroom", 6.35f, 41.95f, 3.2f, 23f, -149f, 95f),
                new AnchorSpec("Main door (outside)", -2.5f, 42.0f, -7.1f, 20f, 0f, 90f),
                new AnchorSpec("Hallway", -6.0f, 42.1f, -6.4f, 12f, 80f, 80f),
                new AnchorSpec("Stairwell", 26.0f, 43.0f, -10.5f, 25f, 37f, 85f),
                new AnchorSpec("Lobby", -4.2f, 2.3f, -27.3f, 8f, 40f, 75f),
                new AnchorSpec("Dead drop room", 22.4f, 3.3f, 195.3f, 35f, 28f, 95f),
                new AnchorSpec("Dead drop alley", 16f, 4.0f, 200.5f, 18f, 106f, 75f),
            };
            Assert.True(AnchorFile.SameList(old, CameraTable.OldDefaults()));
            old[4].Yaw = 90f;
            Assert.False(AnchorFile.SameList(old, CameraTable.OldDefaults()));
        }
    }

    public class BuildingModelTests
    {
        [Fact]
        public void Built_floors_and_heights()
        {
            Assert.Equal(new[] { 1, 3, 5, 6, 8, 10 }, BuildingModel.BuiltFloors);
            Assert.False(BuildingModel.IsBuilt(2));
            Assert.False(BuildingModel.IsBuilt(9));
            Assert.Equal(1, BuildingModel.FloorOf(0f));
            Assert.Equal(8, BuildingModel.FloorOf(39.58f));
            Assert.Equal(8, BuildingModel.FloorOf(39.3f)); // a little under the floor still counts to it
            Assert.Equal(10, BuildingModel.FloorOf(58f));
            Assert.Equal(0, BuildingModel.FloorAt(10f, 1f, 199f));
        }

        [Fact]
        public void Smallest_area_wins()
        {
            Assert.Equal("bathroom", BuildingModel.AreaAt(5.5f, 41f, 1f).Id);
            Assert.Equal("apartment", BuildingModel.AreaAt(0f, 41f, 0f).Id);
            Assert.Equal("hall8", BuildingModel.AreaAt(0f, 41f, -6f).Id);
            Assert.Equal("hall3", BuildingModel.AreaAt(0f, 12f, -6f).Id);
            Assert.Equal("stairwell", BuildingModel.AreaAt(30f, 20f, -8f).Id);
            Assert.Equal("lobby", BuildingModel.AreaAt(0f, 1f, -20f).Id);
            Assert.Equal("deaddroproom", BuildingModel.AreaAt(23.5f, 1.5f, 196.5f).Id);
            Assert.Null(BuildingModel.AreaAt(0f, 20f, 100f));
        }

        [Fact]
        public void Power_follows_the_games_breaker()
        {
            Assert.Equal(CameraPower.Breaker, BuildingModel.PowerAt(0f, 41f, 0f));
            Assert.Equal(CameraPower.Breaker, BuildingModel.PowerAt(0f, 41f, -6f)); // corridor 8 is on the apartment's breaker
            Assert.Equal(CameraPower.Building, BuildingModel.PowerAt(0f, 29f, -6f));
            Assert.Equal(CameraPower.Building, BuildingModel.PowerAt(30f, 41f, -8f));
            Assert.Equal(CameraPower.Building, BuildingModel.PowerAt(0f, 20f, 100f)); // nowhere: building
        }

        [Fact]
        public void Locations_map_to_areas()
        {
            Assert.Equal("lobby", BuildingModel.AreaOfLocation(BuildingModel.LocLobbyComputer, 1f).Id);
            Assert.Equal("alley", BuildingModel.AreaOfLocation(BuildingModel.LocDeadDrop, 1f).Id);
            Assert.Equal("hall5", BuildingModel.AreaOfLocation(BuildingModel.LocHall5, 23f).Id);
            Assert.Null(BuildingModel.AreaOfLocation(BuildingModel.LocUnknown, 0f));
        }
    }

    public class BuildingMapTests
    {
        static readonly BuildingMapLayout Map = new BuildingMapLayout(334f, 520f);

        [Fact]
        public void Rows_run_from_floor_ten_down_to_the_street()
        {
            Assert.Equal(11, Map.Rows.Count);
            for (int i = 0; i < 10; i++) Assert.Equal(10 - i, Map.Rows[i].Floor);
            Assert.Equal(0, Map.Rows[10].Floor);
            for (int i = 1; i < Map.Rows.Count; i++) Assert.True(Map.Rows[i].Rect.Y >= Map.Rows[i - 1].Rect.Bottom - 0.01f);
            Assert.True(Map.RowOf(9).Rect.H < Map.RowOf(8).Rect.H * 0.5f, "an unbuilt floor is a thin row");
            Assert.Empty(Map.RowOf(9).Lanes);
            Assert.InRange(Map.Street.Rect.Bottom, 519.9f, 520.1f);
        }

        [Fact]
        public void Floor_eight_has_balcony_rooms_and_hall_from_the_top()
        {
            MapRow r = Map.RowOf(8);
            Assert.Equal(3, r.Lanes.Count);
            Assert.Equal(MapLane.Outside, r.Lanes[0].Key);
            Assert.Equal(MapLane.Rooms, r.Lanes[1].Key);
            Assert.Equal(MapLane.Hall, r.Lanes[2].Key);
            Assert.Single(Map.RowOf(3).Lanes); // a corridor only
        }

        [Fact]
        public void Every_box_is_inside_the_canvas()
        {
            Assert.Equal(BuildingModel.Areas.Count, Map.Boxes.Count);
            foreach (MapAreaBox b in Map.Boxes)
            {
                Assert.True(b.Rect.X >= BuildingMapLayout.LabelWidth - 0.01f && b.Rect.Right <= 334.01f, b.Area.Id);
                Assert.True(b.Rect.Y >= -0.01f && b.Rect.Bottom <= 520.01f, b.Area.Id);
                Assert.True(b.Rect.W > 0 && b.Rect.H > 0, b.Area.Id);
            }
            Assert.Equal(MapLane.Full, Map.Boxes[Map.Boxes.Count - 1].Area.Lane); // the stairwell is drawn last
        }

        [Fact]
        public void Points_land_in_their_floor_and_lane()
        {
            float u, v;
            MapRect band;
            Assert.True(Map.Project(0f, 41f, 0f, BuildingModel.LocNone, out u, out v));
            Map.RowOf(8).TryLane(MapLane.Rooms, out band);
            Assert.True(band.Contains(u, v));
            Assert.True(Map.Project(-20f, 29f, -6f, BuildingModel.LocNone, out u, out v));
            Map.RowOf(6).TryLane(MapLane.Hall, out band);
            Assert.True(band.Contains(u, v));
            Assert.True(Map.Project(16f, 1f, 200f, BuildingModel.LocNone, out u, out v));
            Assert.True(Map.Street.Rect.Contains(u, v));
            // Off every box: the location decides (a sensor on the lobby's wall).
            Assert.True(Map.Project(9.5f, 1f, -20f, BuildingModel.LocLobby, out u, out v));
            Map.RowOf(1).TryLane(MapLane.Rooms, out band);
            Assert.True(band.Contains(u, v));
        }

        [Fact]
        public void The_stairwell_is_continuous_and_west_is_left()
        {
            float u1, v1, u2, v2;
            Map.Project(30f, 5f, -8f, BuildingModel.LocNone, out u1, out v1);
            Map.Project(30f, 50f, -8f, BuildingModel.LocNone, out u2, out v2);
            Assert.True(v2 < v1, "higher is further up the map");
            Assert.True(Map.Stairwell.Contains(u1, v1) && Map.Stairwell.Contains(u2, v2));
            float uw, ue, v;
            Map.Project(-20f, 41f, -6f, BuildingModel.LocNone, out uw, out v);
            Map.Project(20f, 41f, -6f, BuildingModel.LocNone, out ue, out v);
            Assert.True(uw < ue);
        }

        [Fact]
        public void Every_default_camera_has_an_icon_and_clicks_find_it()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.Equal(cams.Count, icons.Count);
            foreach (MapCameraIcon ic in icons)
            {
                Assert.InRange(ic.U, 0f, 334f);
                Assert.InRange(ic.V, 0f, 520f);
                // like the building smoke: a click at every icon's own point picks that camera
                Assert.Equal(ic.Camera, BuildingMapLayout.CameraAt(icons, ic.U, ic.V, 8f));
            }
            // the Stairs floor 8 clone of Main's Stairwell must not cover it on the map
            MapCameraIcon stairwell = icons[cams.FindIndex(a => a.Name == "Stairwell")];
            MapCameraIcon stairs8 = icons[cams.FindIndex(a => a.Name == "Stairs floor 8")];
            Assert.True(System.Math.Abs(stairwell.U - stairs8.U) > 8f || System.Math.Abs(stairwell.V - stairs8.V) > 8f,
                "Stairwell " + stairwell.U + "," + stairwell.V + " and Stairs floor 8 " + stairs8.U + "," + stairs8.V + " overlap");
            MapCameraIcon hall6 = icons[cams.FindIndex(a => a.Name == "Hall 6")];
            Assert.True(hall6.FacesLeft, "Hall 6 looks west, towards the elevator");
            Assert.Equal(hall6.Camera, BuildingMapLayout.CameraAt(icons, hall6.U + 2f, hall6.V - 1f, 8f));
            Assert.Equal(-1, BuildingMapLayout.CameraAt(icons, -50f, -50f, 8f));
        }

        [Fact]
        public void Camera_icons_never_cover_each_other_on_the_map()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.Equal(cams.Count, icons.Count);
            float fp = BuildingMapLayout.IconFootprint, eps = 0.01f;
            foreach (MapCameraIcon ic in icons)
            {
                Assert.InRange(ic.U, BuildingMapLayout.LabelWidth + fp * 0.5f, Map.Width - fp * 0.5f);
                Assert.InRange(ic.V, 0f, Map.Height);
                Assert.Equal(ic.Camera, BuildingMapLayout.CameraAt(icons, ic.U, ic.V, 8f));
            }
            for (int i = 0; i < icons.Count; i++)
                for (int j = i + 1; j < icons.Count; j++)
                {
                    bool apart = Math.Abs(icons[i].U - icons[j].U) >= fp - eps || Math.Abs(icons[i].V - icons[j].V) >= fp - eps;
                    Assert.True(apart, cams[icons[i].Camera].Name + " (" + icons[i].U + "," + icons[i].V + ") covers "
                        + cams[icons[j].Camera].Name + " (" + icons[j].U + "," + icons[j].V + ")");
                }
        }

        [Fact]
        public void Cameras_of_one_room_are_fanned_out_around_their_spots()
        {
            // Desk and Bathroom both sit in the apartment's Rooms band and land almost on the same map point.
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            MapCameraIcon desk = icons[cams.FindIndex(a => a.Name == "Desk")];
            MapCameraIcon bath = icons[cams.FindIndex(a => a.Name == "Bathroom")];
            AnchorSpec deskCam = cams[desk.Camera], bathCam = cams[bath.Camera];
            float deskU, bathU, ignored;
            Map.Project(deskCam.X, deskCam.Y, deskCam.Z, BuildingModel.LocNone, out deskU, out ignored);
            Map.Project(bathCam.X, bathCam.Y, bathCam.Z, BuildingModel.LocNone, out bathU, out ignored);
            Assert.Equal(desk.V, bath.V, 3);
            Assert.True(Math.Abs(desk.U - bath.U) >= BuildingMapLayout.IconFootprint - 0.01f, "desk " + desk.U + " bath " + bath.U);
            Assert.True(Math.Abs(desk.U - deskU) < 6f && Math.Abs(bath.U - bathU) < 6f,
                "each stays near its own spot, not pushed far aside");
        }

        [Theory]
        [InlineData(15)]
        [InlineData(25)]
        public void Crowded_camera_rows_stay_on_the_map(int extra)
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            AnchorSpec main = cams.Find(a => a.Name == "Main room");
            for (int i = 0; i < extra; i++)
                cams.Add(new AnchorSpec("Extra " + i, main.X, main.Y, main.Z, main.Pitch, main.Yaw, main.Fov, main.Floor, main.PowerOrBuilding, main.Page));
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.Equal(cams.Count, icons.Count);
            float fp = BuildingMapLayout.IconFootprint;
            foreach (MapCameraIcon ic in icons)
            {
                Assert.InRange(ic.U, BuildingMapLayout.LabelWidth + fp * 0.5f, Map.Width - fp * 0.5f);
                Assert.InRange(ic.V, 0f, Map.Height);
            }
            // With 25 extras the floor-8 vertical group has 31 icons (Main room, Desk, Bathroom, Maintenance room,
            // Stairwell, Stairs floor 8 and 25 extras) in 286 units, so the step falls to about 9.5: the icons overlap
            // on purpose (16 units drawn) rather than leave the map or pile up on one point.
            if (extra == 25)
            {
                float rowV = icons[cams.FindIndex(a => a.Name == "Main room")].V;
                var row = new List<float>();
                foreach (MapCameraIcon ic in icons)
                    if (Math.Abs(ic.V - rowV) < 0.01f) row.Add(ic.U);
                row.Sort();
                float minGap = float.MaxValue;
                for (int i = 1; i < row.Count; i++) minGap = Math.Min(minGap, row[i] - row[i - 1]);
                Assert.InRange(minGap, 286f / 30f - 0.01f, 286f / 30f + 0.01f);
            }
        }

        [Fact]
        public void Very_crowded_camera_row_keeps_exact_minimum_spacing()
        {
            const CameraPower B = CameraPower.Breaker;
            var cams = new List<AnchorSpec>();
            for (int i = 0; i < 180; i++)
                cams.Add(new AnchorSpec("Crowded " + i, 0f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain));
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.Equal(180, icons.Count);
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            float left = BuildingMapLayout.LabelWidth + half, right = Map.Width - half;
            var us = new List<float>(icons.Count);
            foreach (MapCameraIcon ic in icons)
            {
                Assert.InRange(ic.U, left, right);
                us.Add(ic.U);
            }
            us.Sort();
            float minGap = float.MaxValue;
            for (int i = 1; i < us.Count; i++) minGap = Math.Min(minGap, us[i] - us[i - 1]);
            float expected = (right - left) / 179f;
            Assert.True(minGap >= expected - 0.01f, "min gap collapsed: " + minGap + " expected >= " + expected);
        }

        [Fact]
        public void Camera_icons_stay_inside_their_area_where_it_fits()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            var rawU = new float[icons.Count];
            var rawV = new float[icons.Count];
            for (int i = 0; i < icons.Count; i++)
            {
                AnchorSpec cam = cams[icons[i].Camera];
                Map.Project(cam.X, cam.Y, cam.Z, BuildingModel.LocNone, out rawU[i], out rawV[i]);
            }
            MapCameraIcon stair = icons[cams.FindIndex(a => a.Name == "Stairwell")];
            Assert.InRange(stair.U, Map.Stairwell.X + half, Map.Stairwell.Right - half);
            for (int i = 0; i < icons.Count; i++)
            {
                bool neighbour = false;
                for (int j = 0; j < icons.Count; j++)
                    if (j != i && Math.Abs(rawU[j] - rawU[i]) < fp && Math.Abs(rawV[j] - rawV[i]) < fp)
                    {
                        neighbour = true;
                        break;
                    }
                if (!neighbour) continue;
                AnchorSpec cam = cams[icons[i].Camera];
                BuildingArea area = BuildingModel.AreaAt(cam.X, cam.Y, cam.Z);
                if (area == null) continue;
                MapAreaBox box = Map.Boxes.Find(b => b.Area.Id == area.Id);
                if (box.Rect.W < fp) continue;
                Assert.InRange(icons[i].U, Math.Max(BuildingMapLayout.LabelWidth + half, box.Rect.X + half),
                    Math.Min(Map.Width - half, box.Rect.Right - half));
            }
        }

        [Fact]
        public void A_lone_camera_keeps_its_exact_projected_spot()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            string[] lone = { "Balcony", "Main room", "Hall 8 (elevator end)" };
            foreach (string name in lone)
            {
                int at = cams.FindIndex(a => a.Name == name);
                AnchorSpec cam = cams[at];
                float rawU, rawV;
                Map.Project(cam.X, cam.Y, cam.Z, BuildingModel.LocNone, out rawU, out rawV);
                Assert.True(Math.Abs(icons[at].U - rawU) < 0.001f, name + " moved from " + rawU + " to " + icons[at].U);
                Assert.True(Math.Abs(icons[at].V - rawV) < 0.001f, name + " moved vertically");
            }
        }

        [Fact]
        public void Maintenance_room_is_placed_left_of_the_stairwell()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            int at = cams.FindIndex(a => a.Name == "Maintenance room");
            int stair = cams.FindIndex(a => a.Name == "Stairwell");
            int stairs8 = cams.FindIndex(a => a.Name == "Stairs floor 8");
            AnchorSpec maintenanceCam = cams[at], stairCam = cams[stair], stairs8Cam = cams[stairs8];
            float rawMaintU, rawStairU, rawStairs8U, ignored;
            Map.Project(maintenanceCam.X, maintenanceCam.Y, maintenanceCam.Z, BuildingModel.LocNone, out rawMaintU, out ignored);
            Map.Project(stairCam.X, stairCam.Y, stairCam.Z, BuildingModel.LocNone, out rawStairU, out ignored);
            Map.Project(stairs8Cam.X, stairs8Cam.Y, stairs8Cam.Z, BuildingModel.LocNone, out rawStairs8U, out ignored);
            Assert.Equal(rawMaintU, rawStairU, 3);
            Assert.Equal(rawStairU, rawStairs8U, 3);
            Assert.True(icons[at].U < icons[stair].U, "maintenance " + icons[at].U + " stairwell " + icons[stair].U);
            Assert.True(icons[stair].U < icons[stairs8].U, "stairwell " + icons[stair].U + " stairs8 " + icons[stairs8].U);
            float fp = BuildingMapLayout.IconFootprint;
            Assert.True(icons[stair].U - icons[at].U >= fp - 0.01f,
                "maintenance..stairwell spacing: " + (icons[stair].U - icons[at].U));
            Assert.True(icons[stairs8].U - icons[stair].U >= fp - 0.01f,
                "stairwell..stairs8 spacing: " + (icons[stairs8].U - icons[stair].U));
            // Stairwell is pinned at its inset left bound (289.325), so Maintenance sits one footprint left (271.325)
            // and Stairs floor 8 sits one footprint right (307.325, 20.825 past raw 286.5).
            Assert.Equal(271.325f, icons[at].U, 3);
            Assert.Equal(289.325f, icons[stair].U, 3);
            Assert.Equal(307.325f, icons[stairs8].U, 3);
            Assert.True(Math.Abs(icons[at].U - rawMaintU) < fp,
                "maintenance moved too far: " + icons[at].U);
            Assert.True(Math.Abs(icons[stair].U - rawStairU) < fp,
                "stairwell moved too far: " + icons[stair].U);
        }

        [Fact]
        public void A_slightly_shifted_tie_still_keeps_the_maintenance_room_left_of_the_stairwell()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            int at = cams.FindIndex(a => a.Name == "Maintenance room");
            int stair = cams.FindIndex(a => a.Name == "Stairwell");
            cams[at].X += 0.01f;
            float rawMaintU, rawStairU, ignored;
            Map.Project(cams[at].X, cams[at].Y, cams[at].Z, BuildingModel.LocNone, out rawMaintU, out ignored);
            Map.Project(cams[stair].X, cams[stair].Y, cams[stair].Z, BuildingModel.LocNone, out rawStairU, out ignored);
            Assert.True(rawMaintU != rawStairU && Math.Abs(rawMaintU - rawStairU) < 0.5f);
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.True(icons[at].U < icons[stair].U, "maintenance " + icons[at].U + " stairwell " + icons[stair].U);
        }

        [Fact]
        public void Vertical_chain_spreads_its_ends_when_the_middle_sits_between_them()
        {
            const CameraPower O = CameraPower.Building;
            var cams = new List<AnchorSpec>
            {
                new AnchorSpec("A", 26f, 39.8f, -8f, 0f, 0f, 70f, 8, O, CameraTable.PageMain),
                new AnchorSpec("B", 27f, 40.7f, -8f, 0f, 0f, 70f, 8, O, CameraTable.PageMain),
                new AnchorSpec("C", 28f, 41.6f, -8f, 0f, 0f, 70f, 8, O, CameraTable.PageMain),
            };
            float[] rawU = new float[3], rawV = new float[3];
            for (int i = 0; i < 3; i++)
                Map.Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out rawU[i], out rawV[i]);
            float fp = BuildingMapLayout.IconFootprint;
            Assert.True(rawU[0] < rawU[1] && rawU[1] < rawU[2]);
            Assert.True(Math.Abs(rawV[0] - rawV[1]) < fp && Math.Abs(rawV[1] - rawV[2]) < fp);
            Assert.True(Math.Abs(rawV[0] - rawV[2]) >= fp, "A and C do not overlap vertically");
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            // A-B and B-C each need the step, so with B between A and C the two edges add up.
            Assert.True(icons[2].U - icons[0].U >= 2f * fp - 0.02f,
                "A " + icons[0].U + " C " + icons[2].U);
        }

        [Fact]
        public void Vertical_chain_does_not_shrink_the_step_of_unrelated_rows()
        {
            const CameraPower B = CameraPower.Breaker;
            // Two rows of ten in the stairwell, with one bridge icon vertically between them; the bridge is the
            // last camera, so it sorts after both rows in the U tie.
            var cams = new List<AnchorSpec>();
            for (int i = 0; i < 10; i++)
                cams.Add(new AnchorSpec("Left " + i, 28f, 39.8f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain));
            for (int i = 0; i < 10; i++)
                cams.Add(new AnchorSpec("Right " + i, 28f, 41.6f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain));
            cams.Add(new AnchorSpec("Bridge", 28f, 40.7f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain));
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            float leftV = icons[0].V, rightV = icons[10].V;
            Assert.True(Math.Abs(leftV - rightV) >= BuildingMapLayout.IconFootprint);
            var left = new List<float>();
            var right = new List<float>();
            foreach (MapCameraIcon ic in icons)
            {
                if (Math.Abs(ic.V - leftV) < 0.01f) left.Add(ic.U);
                else if (Math.Abs(ic.V - rightV) < 0.01f) right.Add(ic.U);
            }
            left.Sort();
            right.Sort();
            Assert.Equal(10, left.Count);
            Assert.Equal(10, right.Count);
            float minGap = float.MaxValue;
            for (int i = 1; i < left.Count; i++) minGap = Math.Min(minGap, left[i] - left[i - 1]);
            for (int i = 1; i < right.Count; i++) minGap = Math.Min(minGap, right[i] - right[i - 1]);
            Assert.True(minGap >= BuildingMapLayout.IconFootprint - 0.05f,
                "the bridge must not shrink the rows' step: " + minGap);
        }

        [Fact]
        public void Area_limits_are_relaxed_on_a_row_that_is_not_crowded()
        {
            const CameraPower O = CameraPower.Building;
            var cams = new List<AnchorSpec>();
            for (int i = 0; i < 3; i++)
                cams.Add(new AnchorSpec("Stair " + i, 28f, 43f, -10.5f, 25f, 37f, 85f, 8, O, CameraTable.PageMain));
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            float[] us = new float[3];
            for (int i = 0; i < 3; i++) us[i] = icons[i].U;
            Array.Sort(us);
            Assert.True(us[2] - us[0] >= 2f * fp - 0.05f, "a 3-icon row is not crowded: " + us[0] + ".." + us[2]);
            MapAreaBox box = Map.Boxes.Find(b => b.Area.Id == "stairwell");
            int inside = 0;
            foreach (MapCameraIcon ic in icons)
                if (ic.U >= box.Rect.X + half - 0.01f && ic.U <= box.Rect.Right - half + 0.01f) inside++;
            Assert.Equal(2, inside);
        }

        [Fact]
        public void A_pushed_icon_with_no_overlap_stays_in_its_area()
        {
            const CameraPower B = CameraPower.Breaker;
            var cams = new List<AnchorSpec>
            {
                new AnchorSpec("A", 0f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("B", 0f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("C", 3.9f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain),
            };
            float[] rawU = new float[3], rawV = new float[3];
            for (int i = 0; i < 3; i++)
                Map.Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out rawU[i], out rawV[i]);
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            Assert.True(Math.Abs(rawU[2] - rawU[0]) >= fp && Math.Abs(rawU[2] - rawU[1]) >= fp,
                "C does not overlap anyone to begin with");
            Assert.True(Math.Abs(rawV[2] - rawV[1]) < fp, "C still shares the vertical row");
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.True(icons[2].U > rawU[2] + 0.5f, "C is pushed by the spread: " + rawU[2] + " -> " + icons[2].U);
            MapAreaBox box = Map.Boxes.Find(b => b.Area.Id == "apartment");
            Assert.InRange(icons[2].U, box.Rect.X + half, box.Rect.Right - half);
        }

        [Fact]
        public void Icons_that_only_chain_vertically_do_not_spread()
        {
            const CameraPower B = CameraPower.Building;
            var cams = new List<AnchorSpec>
            {
                new AnchorSpec("A", 27f, 39.8f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain),
                new AnchorSpec("B", 33.8f, 40.7f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain),
                new AnchorSpec("C", 27f, 41.6f, -8f, 0f, 0f, 70f, 8, B, CameraTable.PageMain),
            };
            float[] rawU = new float[3], rawV = new float[3];
            for (int i = 0; i < 3; i++)
                Map.Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out rawU[i], out rawV[i]);
            float fp = BuildingMapLayout.IconFootprint;
            Assert.True(Math.Abs(rawV[0] - rawV[1]) < fp && Math.Abs(rawV[1] - rawV[2]) < fp);
            Assert.True(Math.Abs(rawV[0] - rawV[2]) >= fp, "A and C do not overlap vertically");
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            for (int i = 0; i < 3; i++)
                Assert.True(Math.Abs(icons[i].U - rawU[i]) < 0.001f, cams[i].Name + " moved from " + rawU[i] + " to " + icons[i].U);
        }

        [Fact]
        public void Camera_icons_tied_on_spot_are_ordered_by_camera()
        {
            const CameraPower B = CameraPower.Breaker;
            var cams = new List<AnchorSpec>
            {
                new AnchorSpec("First", -8.6f, 41.8f, 3.0f, 12f, 125f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("Second", -8.6f, 41.8f, 3.0f, 12f, 125f, 80f, 8, B, CameraTable.PageMain),
            };
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.Equal(0, icons[0].Camera);
            Assert.Equal(1, icons[1].Camera);
            Assert.True(icons[0].U < icons[1].U, "camera 0 is placed left of camera 1 when their spots tie");
        }

        [Fact]
        public void Degenerate_narrow_maps_finish_with_finite_positions_outside_labels()
        {
            List<AnchorSpec> cams = CameraTable.Defaults();
            var narrow = new BuildingMapLayout(40f, 520f);
            List<MapCameraIcon> icons = narrow.CameraIcons(cams);
            Assert.Equal(cams.Count, icons.Count);
            foreach (MapCameraIcon ic in icons)
            {
                Assert.False(float.IsNaN(ic.U) || float.IsInfinity(ic.U));
                Assert.False(float.IsNaN(ic.V) || float.IsInfinity(ic.V));
                Assert.Equal(35f, ic.U, 3);
            }
            var narrowerThanLabels = new BuildingMapLayout(20f, 520f);
            List<MapCameraIcon> labelIcons = narrowerThanLabels.CameraIcons(cams);
            Assert.Equal(cams.Count, labelIcons.Count);
            foreach (MapCameraIcon ic in labelIcons)
            {
                Assert.False(float.IsNaN(ic.U) || float.IsInfinity(ic.U));
                Assert.False(float.IsNaN(ic.V) || float.IsInfinity(ic.V));
                Assert.Equal(BuildingMapLayout.LabelWidth, ic.U, 3);
            }
        }

        [Fact]
        public void Edge_clamped_icon_is_not_treated_as_pushed()
        {
            const CameraPower B = CameraPower.Breaker;
            float left = BuildingMapLayout.LabelWidth + BuildingMapLayout.IconFootprint * 0.5f;
            var edgeCam = new AnchorSpec("Hall 8 west", -26.5f, 42.05f, -5.5f, 12f, 94f, 80f, 8, B, CameraTable.PageFloors);
            var farCam = new AnchorSpec("Hall 8 east", 10f, 42.05f, -5.5f, 12f, -86f, 80f, 8, B, CameraTable.PageFloors);
            float rawEdgeU, rawFarU, ignored;
            Map.Project(edgeCam.X, edgeCam.Y, edgeCam.Z, BuildingModel.LocNone, out rawEdgeU, out ignored);
            Map.Project(farCam.X, farCam.Y, farCam.Z, BuildingModel.LocNone, out rawFarU, out ignored);
            Assert.True(rawEdgeU < left, "raw U starts inside the left margin: " + rawEdgeU);
            List<MapCameraIcon> solo = Map.CameraIcons(new List<AnchorSpec> { edgeCam });
            Assert.Equal(left, solo[0].U, 3);
            List<MapCameraIcon> pair = Map.CameraIcons(new List<AnchorSpec> { edgeCam, farCam });
            Assert.Equal(left, pair[0].U, 3);
            Assert.Equal(rawFarU, pair[1].U, 3);
        }

        [Fact]
        public void Near_ties_across_old_bucket_edge_and_same_area_order_keep_exact_U()
        {
            const CameraPower B = CameraPower.Breaker;
            // Maintenance room (x=25.95 -> U=286.2625) and Stairwell (x=25.945 -> U=286.23875) straddle 286.25.
            List<AnchorSpec> cams = CameraTable.Defaults();
            int maint = cams.FindIndex(a => a.Name == "Maintenance room");
            int stair = cams.FindIndex(a => a.Name == "Stairwell");
            cams[maint].X = 25.95f;
            cams[stair].X = 25.945f;
            float rawMaintU, rawStairU, ignored;
            Map.Project(cams[maint].X, cams[maint].Y, cams[maint].Z, BuildingModel.LocNone, out rawMaintU, out ignored);
            Map.Project(cams[stair].X, cams[stair].Y, cams[stair].Z, BuildingModel.LocNone, out rawStairU, out ignored);
            Assert.True(rawStairU < 286.25f && rawMaintU > 286.25f && rawMaintU - rawStairU < 0.5f);
            List<MapCameraIcon> icons = Map.CameraIcons(cams);
            Assert.True(icons[maint].U < icons[stair].U, "maintenance " + icons[maint].U + " stairwell " + icons[stair].U);

            // Two icons in the same area within 0.5 map units keep their exact U order even when camera 0 is further right.
            var sameArea = new List<AnchorSpec>
            {
                new AnchorSpec("Right first", 0.05f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("Left second", -0.05f, 41.9f, -4.8f, 18f, -55f, 80f, 8, B, CameraTable.PageMain),
            };
            float u0, u1;
            Map.Project(sameArea[0].X, sameArea[0].Y, sameArea[0].Z, BuildingModel.LocNone, out u0, out ignored);
            Map.Project(sameArea[1].X, sameArea[1].Y, sameArea[1].Z, BuildingModel.LocNone, out u1, out ignored);
            Assert.True(u1 < u0 && u0 - u1 < 0.5f);
            List<MapCameraIcon> sameIcons = Map.CameraIcons(sameArea);
            Assert.True(sameIcons[1].U < sameIcons[0].U, "left " + sameIcons[1].U + " right " + sameIcons[0].U);
        }

        [Fact]
        public void Narrow_area_overlaps_and_exact_footprint_area()
        {
            const CameraPower B = CameraPower.Breaker, O = CameraPower.Building;
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            float left = BuildingMapLayout.LabelWidth + half, right = Map.Width - half;

            // Bathroom and dead-drop room are narrower than a footprint on the default map: overlaps still spread cleanly.
            Assert.True(Map.Boxes.Find(b => b.Area.Id == "bathroom").Rect.W < fp);
            Assert.True(Map.Boxes.Find(b => b.Area.Id == "deaddroproom").Rect.W < fp);
            var bathCams = new List<AnchorSpec>
            {
                new AnchorSpec("Bath 1", 5.5f, 41.9f, 1.5f, 0f, 0f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("Bath 2", 5.5f, 41.9f, 1.5f, 0f, 0f, 80f, 8, B, CameraTable.PageMain),
            };
            List<MapCameraIcon> bathIcons = Map.CameraIcons(bathCams);
            Assert.True(bathIcons[1].U - bathIcons[0].U >= fp - 0.01f);
            Assert.InRange(bathIcons[0].U, left, right);
            Assert.InRange(bathIcons[1].U, left, right);

            var dropCams = new List<AnchorSpec>
            {
                new AnchorSpec("Drop 1", 23.5f, 2.0f, 196.5f, 0f, 0f, 80f, 0, O, CameraTable.PageMain),
                new AnchorSpec("Drop 2", 23.5f, 2.0f, 196.5f, 0f, 0f, 80f, 0, O, CameraTable.PageMain),
            };
            List<MapCameraIcon> dropIcons = Map.CameraIcons(dropCams);
            Assert.True(dropIcons[1].U - dropIcons[0].U >= fp - 0.01f);
            Assert.InRange(dropIcons[0].U, left, right);
            Assert.InRange(dropIcons[1].U, left, right);

            // Narrow balcony (W = 17 < 18, CenterX ~63.47) tied with wide apartment (W ~21.12, CenterX ~65.39) on a
            // map whose centre (72.5) lies on the opposite side of apartment: using the map centre for the narrow area
            // would keep apartment left of balcony instead of putting balcony left of apartment.
            var narrowBalcMap = new BuildingMapLayout(115f, 150f);
            float narrowMapCenter = (BuildingMapLayout.LabelWidth + half + narrowBalcMap.Width - half) * 0.5f;
            MapAreaBox narrowBalcBox = narrowBalcMap.Boxes.Find(b => b.Area.Id == "balcony");
            MapAreaBox wideAptBox = narrowBalcMap.Boxes.Find(b => b.Area.Id == "apartment");
            Assert.True(narrowBalcBox.Rect.W < fp);
            Assert.True(wideAptBox.Rect.W >= fp);
            Assert.True(narrowBalcBox.Rect.CenterX < wideAptBox.Rect.CenterX
                && wideAptBox.Rect.CenterX < narrowMapCenter);
            var aptVsBalc = new List<AnchorSpec>
            {
                new AnchorSpec("Apt", -8.0f, 41.9f, -4.0f, 0f, 0f, 80f, 8, B, CameraTable.PageMain),
                new AnchorSpec("Balc", -8.0f, 42.7f, 6.3f, 0f, 0f, 80f, 8, O, CameraTable.PageGround),
            };
            List<MapCameraIcon> aptBalcIcons = narrowBalcMap.CameraIcons(aptVsBalc);
            Assert.True(aptBalcIcons[1].U < aptBalcIcons[0].U,
                "narrow balcony uses its own centre (left of apartment): balc " + aptBalcIcons[1].U + " apt " + aptBalcIcons[0].U);
            Assert.InRange(aptBalcIcons[0].U, wideAptBox.Rect.X + half, wideAptBox.Rect.Right - half);

            // At width 120, balcony is exactly 18 map units wide (56.4375..74.4375): its area box still fits an icon.
            // Two overlapping cameras near its right edge (raw U ~73.7) lock one icon to the box centre 65.4375
            // instead of falling back to map bounds and spreading around 73.7.
            var map18 = new BuildingMapLayout(120f, 520f);
            MapAreaBox balconyBox = map18.Boxes.Find(b => b.Area.Id == "balcony");
            Assert.Equal(fp, balconyBox.Rect.W, 3);
            Assert.True(balconyBox.Rect.W >= fp);
            var exactCams = new List<AnchorSpec>
            {
                new AnchorSpec("Balcony 1", 3.0f, 42.7f, 6.3f, 0f, 0f, 80f, 8, O, CameraTable.PageGround),
                new AnchorSpec("Balcony 2", 3.2f, 42.7f, 6.3f, 0f, 0f, 80f, 8, O, CameraTable.PageGround),
            };
            List<MapCameraIcon> exactIcons = map18.CameraIcons(exactCams);
            Assert.Equal(balconyBox.Rect.X + half, exactIcons[1].U, 3);
            Assert.True(exactIcons[1].U - exactIcons[0].U >= fp - 0.01f);
        }

        [Fact]
        public void Relaxation_checks_incoming_edge_floor_before_relaxing_chain_root()
        {
            const CameraPower O = CameraPower.Building;
            float fp = BuildingMapLayout.IconFootprint, half = fp * 0.5f;
            // Three overlapping areas in sorted U order (alley < lobby < balcony) where:
            //   lo[alley] + step < lo[lobby], so lobby is the pred-chain root of the violated edge lobby -> balcony,
            //   left + step <= hi[balcony], so ignoring incoming edge alley -> lobby wrongly thinks relaxing lobby fixes it,
            //   rootFloor + step = lo[alley] + 2*step > hi[balcony], so relaxing lobby still leaves balcony infeasible
            //   and forces relaxing both lobby and alley (2 relaxed) instead of only balcony (1 relaxed).
            var map = new BuildingMapLayout(220f, 30f);
            float left = BuildingMapLayout.LabelWidth + half;
            MapAreaBox alleyBox = map.Boxes.Find(b => b.Area.Id == "alley");
            MapAreaBox lobbyBox = map.Boxes.Find(b => b.Area.Id == "lobby");
            MapAreaBox balconyBox = map.Boxes.Find(b => b.Area.Id == "balcony");
            Assert.True(alleyBox.Rect.W >= fp && lobbyBox.Rect.W >= fp && balconyBox.Rect.W >= fp);
            float lo0 = Math.Max(left, alleyBox.Rect.X + half);
            float lo1 = Math.Max(left, lobbyBox.Rect.X + half);
            float hi2 = Math.Min(map.Width - half, balconyBox.Rect.Right - half);
            Assert.True(lo0 + fp < lo1, "lobby starts above alley + step so lobby is the chain root");
            Assert.True(left + fp <= hi2, "naive left + step check would think relaxing lobby fixes balcony");
            Assert.True(lo0 + 2f * fp > hi2, "incoming edge alley -> lobby floors lobby too high to fix balcony");

            var cams = new List<AnchorSpec>
            {
                new AnchorSpec("Alley", 10.0f, 1.0f, 200.0f, 0f, 0f, 80f, 0, O, CameraTable.PageGround),
                new AnchorSpec("Lobby", 0.0f, 1.0f, -20.0f, 0f, 0f, 80f, 1, O, CameraTable.PageMain),
                new AnchorSpec("Balcony", 2.0f, 42.7f, 6.3f, 0f, 0f, 80f, 8, O, CameraTable.PageGround),
            };
            float[] rawU = new float[3], rawV = new float[3];
            for (int i = 0; i < 3; i++)
                map.Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out rawU[i], out rawV[i]);
            Assert.True(rawU[1] - rawU[0] > 0.5f && rawU[2] - rawU[1] > 0.5f, "no tie group");
            Assert.True(Math.Abs(rawU[1] - rawU[0]) < fp && Math.Abs(rawU[2] - rawU[1]) < fp);
            Assert.True(Math.Abs(rawV[1] - rawV[0]) < fp && Math.Abs(rawV[2] - rawV[1]) < fp);

            List<MapCameraIcon> icons = map.CameraIcons(cams);
            Assert.InRange(icons[0].U, alleyBox.Rect.X + half, Math.Min(map.Width - half, alleyBox.Rect.Right - half));
            Assert.InRange(icons[1].U, lobbyBox.Rect.X + half, lobbyBox.Rect.Right - half);
            Assert.True(icons[2].U > hi2 + 0.01f, "only balcony is relaxed: " + icons[2].U);
            Assert.True(icons[1].U - icons[0].U >= fp - 0.01f);
            Assert.True(icons[2].U - icons[1].U >= fp - 0.01f);
        }

        [Fact]
        public void Null_empty_and_non_finite_inputs_are_handled_safely()
        {
            Assert.Empty(Map.CameraIcons(null));
            Assert.Empty(Map.CameraIcons(new List<AnchorSpec>()));
            float u, v;
            Assert.False(Map.Project(float.NaN, 41f, 0f, BuildingModel.LocNone, out u, out v));
            Assert.False(Map.Project(0f, float.PositiveInfinity, 0f, BuildingModel.LocNone, out u, out v));
            Assert.False(Map.Project(0f, 41f, float.NegativeInfinity, BuildingModel.LocNone, out u, out v));

            List<AnchorSpec> defaults = CameraTable.Defaults();
            AnchorSpec maint = defaults.Find(a => a.Name == "Maintenance room");
            AnchorSpec stair = defaults.Find(a => a.Name == "Stairwell");
            var mixed = new List<AnchorSpec>
            {
                null,
                new AnchorSpec("Bad NaN", float.NaN, 41.9f, -4.6f, 0f, 0f, 80f),
                new AnchorSpec("Bad +Inf", float.PositiveInfinity, 41.9f, -4.6f, 0f, 0f, 80f),
                new AnchorSpec("Bad -Inf", 0f, float.NegativeInfinity, -4.6f, 0f, 0f, 80f),
                stair,
                maint,
            };
            List<MapCameraIcon> icons = Map.CameraIcons(mixed);
            Assert.Equal(2, icons.Count);
            Assert.Equal(4, icons[0].Camera);
            Assert.Equal(5, icons[1].Camera);
            Assert.Equal(295.5f, icons[0].U, 2);
            Assert.Equal(277.5f, icons[1].U, 2);
        }
    }

    public class MapMarkerTests
    {
        [Theory]
        [InlineData("Hitman:EnemyPool/Hitman", MarkerKind.Hitman)]
        [InlineData("HitmanProxy:EnemyPool/HitmanProxy", MarkerKind.Hitman)]
        [InlineData("Swat:EnemyPool/Swat#3", MarkerKind.Police)]
        [InlineData("CultMale:EnemyPool/Cult/Male", MarkerKind.Cult)]
        [InlineData("CultFemale:x", MarkerKind.Cult)]
        [InlineData("Cult:Spawns/Balcony", MarkerKind.Cult)]
        [InlineData("DollMaker:EnemyPool/DollMaker", MarkerKind.DollMaker)]
        [InlineData("DollMakerMarker:x", MarkerKind.DollMaker)]
        [InlineData("Breather:x", MarkerKind.Breather)]
        [InlineData("BreatherPatrol:x", MarkerKind.Breather)]
        public void Actor_ids_map_to_threats(string id, MarkerKind kind)
        {
            MarkerKind k;
            Assert.True(MapMarkers.KindOfActor(id, out k));
            Assert.Equal(kind, k);
        }

        [Theory]
        [InlineData("DeadDropDoor")]
        [InlineData("DollMakerDoorLight")]
        [InlineData("")]
        [InlineData(null)]
        public void Doors_and_lights_are_no_threat(string id)
        {
            MarkerKind k;
            Assert.False(MapMarkers.KindOfActor(id, out k));
        }

        [Fact]
        public void Idle_threat_actors_stay_off_the_map()
        {
            // The pooled hitman has his renderers on while idle: only a running threat or its mutex shows him.
            Assert.False(MapMarkers.ThreatLive(MarkerKind.Hitman, ThreatBoard.EnemyIdle, false));
            Assert.True(MapMarkers.ThreatLive(MarkerKind.Hitman, ThreatBoard.EnemyHitman, false));
            Assert.True(MapMarkers.ThreatLive(MarkerKind.DollMaker, ThreatBoard.EnemyIdle, true));
            Assert.False(MapMarkers.ThreatLive(MarkerKind.Cult, ThreatBoard.EnemyDollMaker, false));
            Assert.True(MapMarkers.ThreatLive(MarkerKind.Police, ThreatBoard.EnemyPolice, false));
            Assert.True(MapMarkers.ThreatLive(MarkerKind.Hacker, ThreatBoard.EnemyIdle, false));
            Assert.True(MapMarkers.ThreatLive(MarkerKind.Sensor, ThreatBoard.EnemyLocked, false));
            Assert.Equal(ThreatKind.Breather, MapMarkers.ThreatOf(MarkerKind.Breather));
        }

        [Fact]
        public void A_swat_team_becomes_one_marker_and_kinds_stay_apart()
        {
            var map = new BuildingMapLayout(334f, 520f);
            var raw = new List<MapMarker>();
            MapMarkers.Add(raw, map, MarkerKind.Hacker, "Hacker", 0f, 41f, -6f, BuildingModel.LocHall8);
            for (int i = 0; i < 4; i++) MapMarkers.Add(raw, map, MarkerKind.Police, null, -2f + i * 0.5f, 41f, -6f, BuildingModel.LocNone);
            MapMarkers.Add(raw, map, MarkerKind.Cult, null, 0f, 41f, -6f, BuildingModel.LocNone);
            MapMarkers.Add(raw, map, MarkerKind.Sensor, "S1", 0f, 41f, -6f, BuildingModel.LocHall8);
            MapMarkers.Add(raw, map, MarkerKind.Sensor, "S2", 0.2f, 41f, -6f, BuildingModel.LocHall8);
            MapMarkers.Add(raw, map, MarkerKind.Police, null, -20f, 1f, -6f, BuildingModel.LocNone); // far away: its own marker
            List<MapMarker> m = MapMarkers.Merge(raw);
            Assert.Equal(6, m.Count);
            MapMarker team = m.Find(x => x.Kind == MarkerKind.Police && x.Count > 1);
            Assert.Equal(4, team.Count);
            Assert.Equal("Police x4", team.Label);
            Assert.Equal(2, m.FindAll(x => x.Kind == MarkerKind.Sensor).Count); // sensors are never merged
            Assert.Equal("Hitman", MapMarkers.KindName(MarkerKind.Hitman));
            Assert.True(team.IsThreat);
            Assert.False(m[0].IsThreat);
        }
    }

    public class CameraBoardTests
    {
        [Fact]
        public void Keys_pick_on_the_visible_page_and_select_follows_the_page()
        {
            var b = new CameraBoard(CameraTable.Defaults());
            b.Select(0);
            Assert.Equal(4, b.CameraForKey(4));
            b.ShowPage(1);
            Assert.Equal(0, b.Selected); // the big view stays
            Assert.Equal(9, b.CameraForKey(0));
            Assert.Equal(-1, b.CameraForKey(9));
            b.ShowPage(-1); // wraps to the last page, Stairs
            Assert.Equal(3, b.Page);
            Assert.Equal(-1, b.CameraForKey(7)); // that page has six
            b.Select(12);
            Assert.Equal(1, b.Page);
            Assert.Equal(3, b.SlotOf(12));
            Assert.False(b.Select(99));
        }

        [Fact]
        public void A_full_page_continues_on_a_numbered_one()
        {
            var cams = new List<AnchorSpec>();
            for (int i = 0; i < 11; i++) cams.Add(new AnchorSpec("C" + i, 0, 0, 0, 0, 0, 70) { Page = "Picked" });
            var b = new CameraBoard(cams);
            Assert.Equal(2, b.PageCount);
            Assert.Equal("Picked 2", b.PageName(1));
            Assert.Equal(2, b.PageCameras(1).Count);
        }

        [Fact]
        public void Thumbnails_round_robin_over_the_visible_page_without_the_big_view()
        {
            var b = new CameraBoard(CameraTable.Defaults());
            b.Select(2);
            var seen = new HashSet<int>();
            for (int k = 0; k < 16; k++)
            {
                int c = b.NextThumbnail(true);
                Assert.InRange(c, 0, 8);
                Assert.NotEqual(2, c);
                seen.Add(c);
            }
            Assert.Equal(8, seen.Count);
        }

        [Fact]
        public void A_blackout_cuts_the_breaker_cameras_only()
        {
            var b = new CameraBoard(CameraTable.Defaults());
            b.Select(0);
            Assert.Equal(FeedSignal.NoSignal, b.SignalOf(0, false));
            Assert.Equal(FeedSignal.Live, b.SignalOf(0, true));
            Assert.Equal(FeedSignal.Live, b.SignalOf(5, false)); // the stairwell is on the building's power
            for (int k = 0; k < 20; k++)
            {
                int c = b.NextThumbnail(false);
                Assert.True(c == -1 || b.Cameras[c].Power == CameraPower.Building);
                int p = b.NextProbe(false);
                Assert.True(p == -1 || b.Cameras[p].Power == CameraPower.Building);
            }
        }

        [Fact]
        public void Probes_alternate_the_big_view_and_the_page()
        {
            var b = new CameraBoard(CameraTable.Defaults());
            b.Select(6);
            int selected = 0, others = 0;
            for (int k = 0; k < 20; k++)
            {
                int c = b.NextProbe(true);
                if (c == 6) selected++;
                else others++;
                Assert.InRange(c, 0, 8);
            }
            Assert.True(selected >= 10, selected + " probes of the big view");
            Assert.True(others >= 8);
        }

        [Fact]
        public void Night_vision_switches_with_hysteresis_and_a_hold()
        {
            var s = new CameraSignal();
            Assert.False(s.Measure(0.30f, 0.0)); // lit room: baseline 0.3
            Assert.Equal(FeedSignal.Live, s.Evaluate(true));
            Assert.True(s.Measure(0.035f, 2.0)); // lights off
            Assert.Equal(FeedSignal.Infrared, s.Evaluate(true));
            Assert.Equal(FeedSignal.NoSignal, s.Evaluate(false));
            Assert.False(s.Measure(0.30f, 2.5)); // too soon after the change
            Assert.True(s.Dark);
            Assert.False(s.Measure(0.14f, 5.0)); // above the absolute mark, but under 55 % of the baseline: still dark
            Assert.True(s.Measure(0.25f, 6.0));
            Assert.False(s.Dark);
            // A room that was never lit: 0.09 (window light) keeps it light, 0.05 is dark.
            var t = new CameraSignal();
            Assert.False(t.Measure(0.09f, 0));
            Assert.True(t.Measure(0.05f, 10));
            Assert.True(CameraSignal.LooksDark(0.088f, 0.38f)); // the bathroom with its own switch off
            Assert.False(CameraSignal.LooksDark(0.11f, 0.11f)); // the street under its lamps
        }

        [Fact]
        public void Rate_gate_keeps_its_rate_and_does_not_burst()
        {
            var g = new RateGate(8f);
            int n = 0;
            for (double t = 0; t < 1.0; t += 0.001) if (g.Due(t)) n++;
            Assert.InRange(n, 7, 9);
            n = 0;
            for (double t = 10.0; t < 10.1; t += 0.001) if (g.Due(t)) n++; // after a 9 s pause: one, not 72
            Assert.InRange(n, 1, 2);
            g.PerSecond = 0f;
            Assert.False(g.Due(20.0));
        }

        [Fact]
        public void Feed_memory_fits_the_cap()
        {
            int w, h;
            FeedBudget.Fit(8L * 1024 * 1024, 9, 256, 144, out w, out h);
            Assert.Equal(256, w);
            Assert.Equal(144, h);
            FeedBudget.Fit(1024L * 1024, 9, 256, 144, out w, out h);
            Assert.True(FeedBudget.Bytes(9, w, h) <= 1024L * 1024);
            Assert.Equal(0, w % 16);
            Assert.InRange(w / (float)h, 1.7f, 1.85f);
            FeedBudget.Fit(1, 9, 256, 144, out w, out h);
            Assert.Equal(FeedBudget.MinWidth, w);
            Assert.Equal(FeedBudget.MinHeight, h);
        }
    }
}
