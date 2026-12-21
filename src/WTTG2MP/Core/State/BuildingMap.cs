using System;
using System.Collections.Generic;
using WTTG2MP.Core.Config;

namespace WTTG2MP.Core.State
{
    /// <summary>An axis-aligned rectangle on the map canvas (origin top left, y down).</summary>
    public struct MapRect
    {
        public float X, Y, W, H;

        public MapRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        public float CenterX { get { return X + W * 0.5f; } }
        public float CenterY { get { return Y + H * 0.5f; } }
        public float Bottom { get { return Y + H; } }
        public float Right { get { return X + W; } }

        public bool Contains(float u, float v) { return u >= X && u <= X + W && v >= Y && v <= Y + H; }
    }

    /// <summary>One row of the side-section map: a floor of the building, or the street.</summary>
    public sealed class MapRow
    {
        /// <summary>Floor number, 0 = the street.</summary>
        public int Floor;
        public bool Built;
        public string Label;
        public MapRect Rect;
        /// <summary>The lanes of this row, top to bottom, with their bands.</summary>
        public readonly List<KeyValuePair<MapLane, MapRect>> Lanes = new List<KeyValuePair<MapLane, MapRect>>();

        public bool TryLane(MapLane lane, out MapRect band)
        {
            foreach (KeyValuePair<MapLane, MapRect> kv in Lanes)
                if (kv.Key == lane)
                {
                    band = kv.Value;
                    return true;
                }
            band = Rect;
            return false;
        }
    }

    /// <summary>An area drawn on the map.</summary>
    public struct MapAreaBox
    {
        public BuildingArea Area;
        public MapRect Rect;
    }

    /// <summary>A camera's icon on the map.</summary>
    public struct MapCameraIcon
    {
        public int Camera;
        public float U, V;
        /// <summary>The camera looks towards the west (left on the map).</summary>
        public bool FacesLeft;
    }

    public enum MarkerKind : byte
    {
        Hacker = 0,
        Sensor = 1,
        Hitman = 2,
        Police = 3,
        Cult = 4,
        DollMaker = 5,
        Breather = 6,
    }

    /// <summary>Something on the map: the hacker, a threat or a placed motion sensor.</summary>
    public struct MapMarker
    {
        public MarkerKind Kind;
        public string Label;
        public float U, V;
        /// <summary>How many of this kind were merged into this marker (the SWAT team).</summary>
        public int Count;
        public bool IsThreat { get { return Kind >= MarkerKind.Hitman; } }
    }

    /// <summary>
    /// The building map's layout (a view-model, no drawing): a side section of the building, one row per floor from 10 at
    /// the top down to 1 (floors the game never built are thin rows), the street (dead drop) in a row of its own below, the
    /// stairwell as a column at the east end. Each built row has a corridor band at the bottom and a rooms band above it
    /// (the apartment, the lobby, the maintenance room) and floor 8 an outdoor band (the balcony) on top. World x runs left
    /// to right. <see cref="Project"/> places any world point; areas, cameras and markers all go through it.
    /// </summary>
    public sealed class BuildingMapLayout
    {
        public const float LabelWidth = 30f;
        public const float StreetGap = 8f;
        const float UnbuiltWeight = 0.3f, StreetWeight = 1.15f, LaneWeight = 0.4f;

        public readonly float Width, Height;
        public readonly List<MapRow> Rows = new List<MapRow>();
        public readonly List<MapAreaBox> Boxes = new List<MapAreaBox>();
        MapRow street;
        MapRect stairs;

        public BuildingMapLayout(float width, float height)
        {
            Width = width;
            Height = height;
            Build();
        }

        public MapRow Street { get { return street; } }
        public MapRect Stairwell { get { return stairs; } }

        public MapRow RowOf(int floor)
        {
            foreach (MapRow r in Rows) if (r.Floor == floor) return r;
            return null;
        }

        void Build()
        {
            float total = StreetWeight;
            for (int f = BuildingModel.TopFloor; f >= 1; f--) total += Weight(f);
            float unit = (Height - StreetGap) / total;
            float y = 0f;
            for (int f = BuildingModel.TopFloor; f >= 1; f--)
            {
                bool built = BuildingModel.IsBuilt(f);
                float h = unit * Weight(f);
                var row = new MapRow { Floor = f, Built = built, Label = f.ToString(), Rect = new MapRect(LabelWidth, y, Width - LabelWidth, h) };
                if (built) SplitLanes(row, LanesOn(f));
                Rows.Add(row);
                y += h;
            }
            y += StreetGap;
            street = new MapRow { Floor = 0, Built = true, Label = "St", Rect = new MapRect(LabelWidth, y, Width - LabelWidth, Height - y) };
            SplitLanes(street, LanesOn(0));
            Rows.Add(street);

            MapRow top = RowOf(BuildingModel.TopFloor), bottom = RowOf(1);
            foreach (BuildingArea a in BuildingModel.Areas)
            {
                MapRect r;
                if (a.Lane == MapLane.Full)
                {
                    float x0 = MapX(a.MinX, false), x1 = MapX(a.MaxX, false);
                    r = new MapRect(x0, top.Rect.Y, x1 - x0, bottom.Rect.Bottom - top.Rect.Y);
                    stairs = r;
                }
                else
                {
                    MapRow row = a.Floor == 0 ? street : RowOf(a.Floor);
                    if (row == null) continue;
                    MapRect band;
                    row.TryLane(a.Lane, out band);
                    bool st = a.Floor == 0;
                    float x0 = MapX(a.MinX, st), x1 = MapX(a.MaxX, st);
                    r = new MapRect(x0, band.Y, x1 - x0, band.H);
                }
                Boxes.Add(new MapAreaBox { Area = a, Rect = r });
            }
            // Rooms first, the stairwell column last (drawn over the corridor ends).
            Boxes.Sort((p, q) => Order(p.Area).CompareTo(Order(q.Area)));
        }

        /// <summary>A row's share of the height: a corridor 1, each band of rooms above it 0.4 more, an unbuilt floor 0.3.</summary>
        static float Weight(int floor)
        {
            return BuildingModel.IsBuilt(floor) ? 1f + LaneWeight * (LanesOn(floor).Count - 1) : UnbuiltWeight;
        }

        static int Order(BuildingArea a)
        {
            return a.Lane == MapLane.Hall ? 0 : a.Lane == MapLane.Full ? 2 : 1;
        }

        static List<MapLane> LanesOn(int floor)
        {
            var lanes = new List<MapLane>();
            foreach (BuildingArea a in BuildingModel.Areas)
                if (a.Lane != MapLane.Full && a.Floor == floor && !lanes.Contains(a.Lane)) lanes.Add(a.Lane);
            if (!lanes.Contains(MapLane.Hall)) lanes.Add(MapLane.Hall);
            lanes.Sort((p, q) => -((int)p).CompareTo((int)q)); // Outside, Rooms, Hall from the top
            return lanes;
        }

        static void SplitLanes(MapRow row, List<MapLane> lanes)
        {
            float[] share;
            if (lanes.Count == 1) share = new[] { 1f };
            else if (lanes.Count == 2) share = new[] { 0.45f, 0.55f };
            else share = new[] { 0.25f, 0.35f, 0.4f };
            float y = row.Rect.Y;
            for (int i = 0; i < lanes.Count; i++)
            {
                float h = row.Rect.H * share[Math.Min(i, share.Length - 1)];
                row.Lanes.Add(new KeyValuePair<MapLane, MapRect>(lanes[i], new MapRect(row.Rect.X, y, row.Rect.W, h)));
                y += h;
            }
        }

        /// <summary>The map's u for a world x (building or street range), clamped into the row.</summary>
        public float MapX(float x, bool streetRow)
        {
            float min = streetRow ? BuildingModel.StreetMinX : BuildingModel.BuildingMinX;
            float max = streetRow ? BuildingModel.StreetMaxX : BuildingModel.BuildingMaxX;
            float t = (x - min) / (max - min);
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return LabelWidth + t * (Width - LabelWidth);
        }

        /// <summary>The map's v for a height inside the stairwell column (continuous over the floor rows).</summary>
        public float MapYInStairwell(float y)
        {
            int f = BuildingModel.FloorOf(y);
            MapRow row = RowOf(f);
            float frac = (y - BuildingModel.FloorY(f)) / BuildingModel.StoreyHeight;
            if (frac < 0f) frac = 0f;
            if (frac > 1f) frac = 1f;
            return row.Rect.Y + row.Rect.H * (1f - frac);
        }

        /// <summary>
        /// Places a world point on the map. <paramref name="location"/> is the game's PLAYER_LOCATION value when known
        /// (255 when not); it decides when the point is in no area box (a ghost between rooms, a sensor on a wall).
        /// </summary>
        public bool Project(float x, float y, float z, byte location, out float u, out float v)
        {
            BuildingArea a = BuildingModel.AreaAt(x, y, z);
            if (a == null && location != BuildingModel.LocNone && location != BuildingModel.LocUnknown) a = BuildingModel.AreaOfLocation(location, y);
            bool onStreet = z > BuildingModel.StreetZ || (a != null && a.Floor == 0);
            if (onStreet)
            {
                MapRect band;
                street.TryLane(a != null ? a.Lane : MapLane.Hall, out band);
                u = MapX(x, true);
                v = band.CenterY;
                return true;
            }
            if (a != null && a.Lane == MapLane.Full)
            {
                u = Math.Max(stairs.X + 3f, Math.Min(stairs.Right - 3f, MapX(x, false)));
                v = MapYInStairwell(y);
                return true;
            }
            int floor = a != null ? a.Floor : BuildingModel.FloorOf(y);
            MapRow row = RowOf(floor);
            if (row == null)
            {
                u = v = 0f;
                return false;
            }
            MapRect lane;
            if (!row.TryLane(a != null ? a.Lane : MapLane.Hall, out lane)) row.TryLane(MapLane.Hall, out lane);
            u = MapX(x, false);
            v = lane.CenterY;
            return true;
        }

        /// <summary>The space a camera icon takes on the map (16 units drawn plus a 2-unit gap): neighbours stay this far apart.</summary>
        public const float IconFootprint = 18f;

        public List<MapCameraIcon> CameraIcons(IList<AnchorSpec> cams)
        {
            var list = new List<MapCameraIcon>();
            for (int i = 0; cams != null && i < cams.Count; i++)
            {
                float u, v;
                if (!Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out u, out v)) continue;
                list.Add(new MapCameraIcon { Camera = i, U = u, V = v, FacesLeft = Math.Sin(cams[i].Yaw * Math.PI / 180.0) < 0 });
            }
            SpreadCameraIcons(list);
            return list;
        }

        /// <summary>
        /// Keeps camera icons from covering each other. Several cameras of one floor share a lane (the apartment's rooms,
        /// the lobby) or a corridor camera meets a stairwell one, so their icons would land on the same spot. Icons whose
        /// footprints overlap vertically (a run of neighbours, top to bottom) are spread sideways in their left-to-right
        /// order around their true spots, <see cref="IconFootprint"/> apart and inside the map width. A lone icon keeps its
        /// exact projected spot; a run that fits keeps its icons as close to theirs as the spacing allows.
        /// </summary>
        void SpreadCameraIcons(List<MapCameraIcon> icons)
        {
            int n = icons.Count;
            if (n < 2) return;
            var byV = new List<int>(n);
            for (int i = 0; i < n; i++) byV.Add(i);
            byV.Sort((a, b) =>
            {
                int c = icons[a].V.CompareTo(icons[b].V);
                return c != 0 ? c : icons[a].U.CompareTo(icons[b].U);
            });
            int start = 0;
            while (start < n)
            {
                int end = start + 1;
                while (end < n && icons[byV[end]].V - icons[byV[end - 1]].V < IconFootprint) end++;
                SpreadRun(icons, byV, start, end - start);
                start = end;
            }
        }

        /// <summary>
        /// One row of icons: sorts them by U and gives each the nearest position to its raw U with at least
        /// <see cref="IconFootprint"/> between neighbours (pool-adjacent-violators on the anchors U - k * step), then shifts
        /// the whole run inside [half, Width - half].
        /// </summary>
        void SpreadRun(List<MapCameraIcon> icons, List<int> byV, int first, int count)
        {
            var run = byV.GetRange(first, count);
            run.Sort((a, b) => icons[a].U.CompareTo(icons[b].U));
            var from = new List<int>();
            var to = new List<int>();
            var anchor = new List<float>();
            for (int k = 0; k < count; k++)
            {
                from.Add(k);
                to.Add(k);
                anchor.Add(icons[run[k]].U - k * IconFootprint);
                while (anchor.Count > 1 && anchor[anchor.Count - 2] > anchor[anchor.Count - 1])
                {
                    int b = anchor.Count - 1;
                    float n1 = to[b - 1] - from[b - 1] + 1, n2 = to[b] - from[b] + 1;
                    anchor[b - 1] = (anchor[b - 1] * n1 + anchor[b] * n2) / (n1 + n2);
                    to[b - 1] = to[b];
                    anchor.RemoveAt(b);
                    from.RemoveAt(b);
                    to.RemoveAt(b);
                }
            }
            var pos = new float[count];
            for (int b = 0; b < anchor.Count; b++)
                for (int k = from[b]; k <= to[b]; k++) pos[k] = anchor[b] + k * IconFootprint;
            float half = IconFootprint * 0.5f, shift = 0f;
            if (pos[0] < half) shift = half - pos[0];
            if (pos[count - 1] + shift > Width - half) shift -= pos[count - 1] + shift - (Width - half);
            for (int k = 0; k < count; k++)
            {
                MapCameraIcon ic = icons[run[k]];
                ic.U = pos[k] + shift;
                icons[run[k]] = ic;
            }
        }

        /// <summary>The camera icon under a click (nearest within <paramref name="radius"/>), -1 when none.</summary>
        public static int CameraAt(IList<MapCameraIcon> icons, float u, float v, float radius)
        {
            int best = -1;
            float bestD = radius * radius;
            foreach (MapCameraIcon c in icons)
            {
                float d = (c.U - u) * (c.U - u) + (c.V - v) * (c.V - v);
                if (d <= bestD)
                {
                    bestD = d;
                    best = c.Camera;
                }
            }
            return best;
        }
    }

    /// <summary>Builds the map's markers: actor ids to threat kinds, projection, merging of close ones of one kind.</summary>
    public static class MapMarkers
    {
        /// <summary>Markers of one kind closer than this (map units) become one marker with a count.</summary>
        public const float MergeDistance = 12f;

        /// <summary>
        /// The threat an M4 actor belongs to, from its id's type tag (<c>Hitman:EnemyPool/Hitman</c>). The dead drop door and
        /// the doll maker's door light are actors too but no threat.
        /// </summary>
        public static bool KindOfActor(string id, out MarkerKind kind)
        {
            kind = MarkerKind.Hacker;
            if (string.IsNullOrEmpty(id)) return false;
            int colon = id.IndexOf(':');
            string tag = colon >= 0 ? id.Substring(0, colon) : id;
            switch (tag)
            {
                case "Hitman":
                case "HitmanProxy":
                    kind = MarkerKind.Hitman;
                    return true;
                case "Swat":
                    kind = MarkerKind.Police;
                    return true;
                case "CultMale":
                case "CultFemale":
                case "Cult":
                    kind = MarkerKind.Cult;
                    return true;
                case "DollMaker":
                case "DollMakerMarker":
                    kind = MarkerKind.DollMaker;
                    return true;
                case "Breather":
                case "BreatherPatrol":
                    kind = MarkerKind.Breather;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>The M4 threat a marker kind belongs to (None for the hacker and sensors).</summary>
        public static ThreatKind ThreatOf(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.Hitman: return ThreatKind.Hitman;
                case MarkerKind.Police: return ThreatKind.Police;
                case MarkerKind.Cult: return ThreatKind.Cult;
                case MarkerKind.DollMaker: return ThreatKind.DollMaker;
                case MarkerKind.Breather: return ThreatKind.Breather;
                default: return ThreatKind.None;
            }
        }

        /// <summary>
        /// Whether a threat's actors go on the map: its threat runs (the M4 tracker) or holds the host's enemy mutex. An idle
        /// actor waits in the game's pool with its renderers on (the hitman stands at the end of corridor 1), so being
        /// visible is not enough.
        /// </summary>
        public static bool ThreatLive(MarkerKind k, byte enemyState, bool trackerActive)
        {
            ThreatKind t = ThreatOf(k);
            if (t == ThreatKind.None) return true;
            return trackerActive || enemyState == ThreatBoard.EnemyStateOf(t);
        }

        public static string KindName(MarkerKind k)
        {
            switch (k)
            {
                case MarkerKind.Hacker: return "Hacker";
                case MarkerKind.Sensor: return "Sensor";
                case MarkerKind.Hitman: return "Hitman";
                case MarkerKind.Police: return "Police";
                case MarkerKind.Cult: return "Cult";
                case MarkerKind.DollMaker: return "Doll maker";
                case MarkerKind.Breather: return "Breather";
                default: return k.ToString();
            }
        }

        /// <summary>Adds a marker for a world point (nothing when the point is off the map).</summary>
        public static void Add(List<MapMarker> into, BuildingMapLayout layout, MarkerKind kind, string label, float x, float y, float z, byte location)
        {
            float u, v;
            if (!layout.Project(x, y, z, location, out u, out v)) return;
            into.Add(new MapMarker { Kind = kind, Label = label ?? KindName(kind), U = u, V = v, Count = 1 });
        }

        /// <summary>Merges threat markers of one kind that sit within <see cref="MergeDistance"/> of each other.</summary>
        public static List<MapMarker> Merge(List<MapMarker> markers)
        {
            var output = new List<MapMarker>();
            foreach (MapMarker m in markers)
            {
                int at = -1;
                if (m.IsThreat)
                    for (int i = 0; i < output.Count; i++)
                    {
                        MapMarker o = output[i];
                        if (o.Kind == m.Kind && Math.Abs(o.U - m.U) <= MergeDistance && Math.Abs(o.V - m.V) <= MergeDistance)
                        {
                            at = i;
                            break;
                        }
                    }
                if (at < 0)
                {
                    output.Add(m);
                    continue;
                }
                MapMarker g = output[at];
                g.U = (g.U * g.Count + m.U) / (g.Count + 1);
                g.V = (g.V * g.Count + m.V) / (g.Count + 1);
                g.Count++;
                g.Label = KindName(g.Kind) + " x" + g.Count;
                output[at] = g;
            }
            return output;
        }
    }
}
