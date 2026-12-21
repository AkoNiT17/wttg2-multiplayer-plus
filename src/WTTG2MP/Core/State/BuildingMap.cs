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
            SpreadCameraIcons(list, cams);
            return list;
        }

        /// <summary>
        /// Keeps camera icons from covering each other. Several cameras of one floor share a lane (the apartment's rooms,
        /// the lobby) or a corridor camera meets a stairwell one, so their icons would land on the same spot. Icons whose
        /// footprints overlap vertically (a run of neighbours, top to bottom) are spread sideways in their left-to-right
        /// order around their true spots, at most <see cref="IconFootprint"/> apart and inside the map width outside the
        /// floor-label column. A crowded row shrinks its step so every icon stays on the map; an icon stays inside its
        /// area when the area is wide enough for the footprint, otherwise it falls back to the map bounds.
        /// </summary>
        void SpreadCameraIcons(List<MapCameraIcon> icons, IList<AnchorSpec> cams)
        {
            int n = icons.Count;
            if (n == 0) return;
            var byV = new List<int>(n);
            for (int i = 0; i < n; i++) byV.Add(i);
            byV.Sort((a, b) =>
            {
                int c = icons[a].V.CompareTo(icons[b].V);
                if (c != 0) return c;
                c = icons[a].U.CompareTo(icons[b].U);
                return c != 0 ? c : icons[a].Camera.CompareTo(icons[b].Camera);
            });
            int start = 0;
            while (start < n)
            {
                int end = start + 1;
                while (end < n && icons[byV[end]].V - icons[byV[end - 1]].V < IconFootprint) end++;
                SpreadRun(icons, byV, start, end - start, cams);
                start = end;
            }
        }

        /// <summary>
        /// One row of icons: sorts them by U (camera number breaks ties) and fits them near their raw U with a minimum
        /// spacing of min(<see cref="IconFootprint"/>, available / (count - 1)), inside the map's usable width and inside
        /// each icon's area where that area is wide enough. Area limits that cannot all be met are relaxed to the map bounds.
        /// </summary>
        void SpreadRun(List<MapCameraIcon> icons, List<int> byV, int first, int count, IList<AnchorSpec> cams)
        {
            var run = byV.GetRange(first, count);
            run.Sort((a, b) =>
            {
                int c = icons[a].U.CompareTo(icons[b].U);
                return c != 0 ? c : icons[a].Camera.CompareTo(icons[b].Camera);
            });
            float half = IconFootprint * 0.5f;
            float left = LabelWidth + half, right = Width - half;
            float available = right - left;
            float step = count > 1 ? Math.Min(IconFootprint, available / (count - 1)) : IconFootprint;
            var lo = new float[count];
            var hi = new float[count];
            var limited = new bool[count];
            var iconLo = new float[icons.Count];
            var iconHi = new float[icons.Count];
            var iconLimited = new bool[icons.Count];
            for (int k = 0; k < count; k++)
            {
                int id = run[k];
                IconBounds(icons[id].Camera, cams, left, right, half, out iconLo[id], out iconHi[id], out iconLimited[id]);
            }
            FillBounds(run, iconLo, iconHi, iconLimited, lo, hi, limited);
            if (FirstInfeasible(lo, hi, step, count) >= 0)
            {
                // The camera number tie-breaker can put a room icon between two icons of areas that meet at the right
                // edge (two stairwell cameras with the maintenance room): ties may be ordered left to right by their
                // areas when the camera order cannot fit them all.
                bool tie = false;
                for (int k = 1; k < count; k++)
                    if (icons[run[k]].U == icons[run[k - 1]].U) { tie = true; break; }
                if (tie)
                {
                    run.Sort((a, b) =>
                    {
                        int c = icons[a].U.CompareTo(icons[b].U);
                        if (c != 0) return c;
                        c = iconLo[a].CompareTo(iconLo[b]);
                        if (c != 0) return c;
                        c = iconHi[a].CompareTo(iconHi[b]);
                        return c != 0 ? c : icons[a].Camera.CompareTo(icons[b].Camera);
                    });
                    FillBounds(run, iconLo, iconHi, iconLimited, lo, hi, limited);
                }
            }
            // If the area limits cannot be satisfied together (a crowded area, or areas touching in the run), relax
            // them one at a time to the map bounds; global bounds and the shrunk step always leave a feasible layout.
            for (int guard = 0; guard <= count * 2; guard++)
            {
                int bad = FirstInfeasible(lo, hi, step, count);
                if (bad < 0) break;
                if (limited[bad])
                {
                    lo[bad] = left;
                    hi[bad] = right;
                    limited[bad] = false;
                    continue;
                }
                int relax = -1;
                float worst = float.NegativeInfinity;
                for (int t = 0; t <= bad; t++)
                    if (limited[t])
                    {
                        float push = lo[t] - t * step;
                        if (relax < 0 || push > worst) { relax = t; worst = push; }
                    }
                if (relax < 0) break;
                lo[relax] = left;
                hi[relax] = right;
                limited[relax] = false;
            }
            var target = new float[count];
            for (int k = 0; k < count; k++) target[k] = icons[run[k]].U;
            float[] pos = FitRun(target, lo, hi, step);
            for (int k = 0; k < count; k++)
            {
                MapCameraIcon ic = icons[run[k]];
                ic.U = pos[k];
                icons[run[k]] = ic;
            }
        }

        /// <summary>Horizontal limits of one icon: map bounds, tightened to its area box when that box fits a footprint.</summary>
        void IconBounds(int camera, IList<AnchorSpec> cams, float left, float right, float half, out float lo, out float hi, out bool limited)
        {
            lo = left;
            hi = right;
            limited = false;
            MapRect box;
            if (!CameraAreaRect(cams, camera, out box) || box.W < IconFootprint) return;
            float alo = Math.Max(left, box.X + half), ahi = Math.Min(right, box.Right - half);
            if (ahi < alo) return;
            lo = alo;
            hi = ahi;
            limited = true;
        }

        static void FillBounds(List<int> run, float[] iconLo, float[] iconHi, bool[] iconLimited,
            float[] lo, float[] hi, bool[] limited)
        {
            for (int k = 0; k < run.Count; k++)
            {
                int id = run[k];
                lo[k] = iconLo[id];
                hi[k] = iconHi[id];
                limited[k] = iconLimited[id];
            }
        }

        /// <summary>The map box of the camera's area, when its world spot lies in one.</summary>
        bool CameraAreaRect(IList<AnchorSpec> cams, int camera, out MapRect rect)
        {
            rect = new MapRect();
            if (cams == null || camera < 0 || camera >= cams.Count) return false;
            AnchorSpec a = cams[camera];
            BuildingArea area = BuildingModel.AreaAt(a.X, a.Y, a.Z);
            if (area == null) return false;
            foreach (MapAreaBox box in Boxes)
                if (box.Area.Id == area.Id) { rect = box.Rect; return true; }
            return false;
        }

        /// <summary>The first icon whose box and minimum spacing cannot be met (greedy earliest placement), or -1.</summary>
        static int FirstInfeasible(float[] lo, float[] hi, float step, int count)
        {
            float prev = 0f;
            for (int k = 0; k < count; k++)
            {
                float x = k == 0 ? lo[0] : Math.Max(lo[k], prev + step);
                if (x > hi[k] + 0.0001f) return k;
                prev = x;
            }
            return -1;
        }

        /// <summary>
        /// Closest positions to <paramref name="target"/> with each icon in [lo, hi] and neighbours at least
        /// <paramref name="step"/> apart: Dykstra's alternating projections between the bounds and the spacing constraints.
        /// </summary>
        static float[] FitRun(float[] target, float[] lo, float[] hi, float step)
        {
            int n = target.Length;
            var x = (float[])target.Clone();
            var p = new float[n];
            var q = new float[n];
            var bounded = new float[n];
            var shifted = new float[n];
            var next = new float[n];
            for (int iter = 0; iter < 5000; iter++)
            {
                for (int k = 0; k < n; k++)
                {
                    float y = x[k] + p[k];
                    float b = Math.Max(lo[k], Math.Min(hi[k], y));
                    p[k] = y - b;
                    bounded[k] = b;
                }
                for (int k = 0; k < n; k++) shifted[k] = bounded[k] + q[k];
                ProjectSpacing(shifted, step, next);
                float diff = 0f;
                for (int k = 0; k < n; k++)
                {
                    q[k] = shifted[k] - next[k];
                    float d = Math.Abs(next[k] - x[k]);
                    if (d > diff) diff = d;
                    x[k] = next[k];
                }
                if (diff < 0.000001f) break;
            }
            for (int k = 0; k < n; k++) x[k] = Math.Max(lo[k], Math.Min(hi[k], x[k]));
            return x;
        }

        /// <summary>Projects positions onto "neighbours at least step apart" (pool-adjacent-violators on U - k * step).</summary>
        static void ProjectSpacing(float[] positions, float step, float[] result)
        {
            int n = positions.Length;
            var val = new float[n];
            var num = new int[n];
            int blocks = 0;
            for (int i = 0; i < n; i++)
            {
                val[blocks] = positions[i] - i * step;
                num[blocks] = 1;
                blocks++;
                while (blocks > 1 && val[blocks - 2] > val[blocks - 1])
                {
                    int b = blocks - 1;
                    int total = num[b - 1] + num[b];
                    val[b - 1] = (val[b - 1] * num[b - 1] + val[b] * num[b]) / total;
                    num[b - 1] = total;
                    blocks--;
                }
            }
            int at = 0;
            for (int b = 0; b < blocks; b++)
                for (int c = 0; c < num[b]; c++, at++) result[at] = val[b] + at * step;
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
