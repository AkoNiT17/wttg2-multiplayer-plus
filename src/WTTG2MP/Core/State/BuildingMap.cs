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

        static bool IsFinite(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v);
        }

        /// <summary>
        /// Places a world point on the map. <paramref name="location"/> is the game's PLAYER_LOCATION value when known
        /// (255 when not); it decides when the point is in no area box (a ghost between rooms, a sensor on a wall).
        /// </summary>
        public bool Project(float x, float y, float z, byte location, out float u, out float v)
        {
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z))
            {
                u = v = 0f;
                return false;
            }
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

        /// <summary>The space a camera icon takes on the map (16 units drawn plus a 2-unit gap): neighbours stay at least this far apart (R149).</summary>
        public const float IconFootprint = 18f;

        public List<MapCameraIcon> CameraIcons(IList<AnchorSpec> cams)
        {
            var list = new List<MapCameraIcon>();
            for (int i = 0; cams != null && i < cams.Count; i++)
            {
                if (cams[i] == null) continue;
                float u, v;
                if (!Project(cams[i].X, cams[i].Y, cams[i].Z, BuildingModel.LocNone, out u, out v)) continue;
                if (!IsFinite(u) || !IsFinite(v)) continue;
                list.Add(new MapCameraIcon { Camera = i, U = u, V = v, FacesLeft = Math.Sin(cams[i].Yaw * Math.PI / 180.0) < 0 });
            }
            SpreadCameraIcons(list, cams);
            return list;
        }

        /// <summary>
        /// Keeps camera icons from covering each other (R149). Several cameras of one floor share a lane (the
        /// apartment's rooms, the lobby) or a corridor camera meets a stairwell one, so their icons would land on the
        /// same spot. Icons whose footprints overlap are spread sideways around their true spots, at least
        /// <see cref="IconFootprint"/> apart and inside the map width outside the floor-label column. Spacing
        /// constraints apply to every pair that overlaps vertically, so a spread can also nudge an icon that did not
        /// overlap before. A crowded vertical chain shrinks its step by its longest constraint path so every icon stays
        /// on the map (one step is shared across a vertical component). Icons whose footprints overlap and icons that a
        /// spread pushes into moving stay inside their area when the area is wide enough for the footprint, otherwise
        /// the area limit falls back to the map bounds. An icon that is not moved keeps its exact projected spot
        /// (clamped only to the map width).
        /// </summary>
        void SpreadCameraIcons(List<MapCameraIcon> icons, IList<AnchorSpec> cams)
        {
            int n = icons.Count;
            if (n == 0) return;
            var rawU = new float[n];
            var rawV = new float[n];
            var byV = new List<int>(n);
            for (int i = 0; i < n; i++)
            {
                rawU[i] = icons[i].U;
                rawV[i] = icons[i].V;
                byV.Add(i);
            }
            byV.Sort((a, b) =>
            {
                int c = rawV[a].CompareTo(rawV[b]);
                return c != 0 ? c : CompareByU(icons, rawU, a, b);
            });
            int start = 0;
            while (start < n)
            {
                int end = start + 1;
                while (end < n && rawV[byV[end]] - rawV[byV[end - 1]] < IconFootprint) end++;
                SpreadRun(icons, byV, start, end - start, cams, rawU, rawV);
                start = end;
            }
        }

        /// <summary>Adjacent icons within this gap in sorted U (map units) form a tie group for the area-centre order.</summary>
        const float TieTolerance = 0.5f;

        static int CompareByU(List<MapCameraIcon> icons, float[] rawU, int a, int b)
        {
            int c = rawU[a].CompareTo(rawU[b]);
            if (c != 0) return c;
            c = icons[a].Camera.CompareTo(icons[b].Camera);
            return c != 0 ? c : a.CompareTo(b);
        }

        sealed class AreaTieComparer : IComparer<int>
        {
            readonly List<MapCameraIcon> icons;
            readonly List<int> run;
            readonly float[] rawU;
            readonly float[] areaCenter;
            readonly float[] areaLo;
            readonly float[] areaHi;

            public AreaTieComparer(List<MapCameraIcon> icons, List<int> run, float[] rawU,
                float[] areaCenter, float[] areaLo, float[] areaHi)
            {
                this.icons = icons;
                this.run = run;
                this.rawU = rawU;
                this.areaCenter = areaCenter;
                this.areaLo = areaLo;
                this.areaHi = areaHi;
            }

            public int Compare(int a, int b)
            {
                int c = areaCenter[a].CompareTo(areaCenter[b]);
                if (c != 0) return c;
                c = areaLo[a].CompareTo(areaLo[b]);
                if (c != 0) return c;
                c = areaHi[a].CompareTo(areaHi[b]);
                if (c != 0) return c;
                return CompareByU(icons, rawU, run[a], run[b]);
            }
        }

        /// <summary>
        /// Solves one vertical component of icons (R149): sorts it by exact U and fits it near its raw U with a minimum
        /// spacing of min(<see cref="IconFootprint"/>, available / longest constraint path), inside the map's usable
        /// width and inside each icon's area where that area is wide enough. Icons that overlap and icons that a
        /// spread pushes into moving keep to their area; an icon alone in its vertical direction keeps its raw U
        /// (clamped only to the map width). Area limits that cannot all be met are relaxed to the map bounds.
        /// </summary>
        void SpreadRun(List<MapCameraIcon> icons, List<int> byV, int first, int count, IList<AnchorSpec> cams,
            float[] rawU, float[] rawV)
        {
            float half = IconFootprint * 0.5f;
            float left = LabelWidth + half, right = Width - half;
            if (right < left)
            {
                float mid = Math.Max(LabelWidth, (LabelWidth + Width) * 0.5f);
                left = right = mid;
            }
            if (count == 1)
            {
                int solo = byV[first];
                MapCameraIcon only = icons[solo];
                only.U = Math.Max(left, Math.Min(right, only.U));
                icons[solo] = only;
                return;
            }
            var run = byV.GetRange(first, count);
            var localU = new float[count];
            var localV = new float[count];
            var areaLo = new float[count];
            var areaHi = new float[count];
            var areaCenter = new float[count];
            var areaFits = new bool[count];
            var active = new bool[count];
            for (int k = 0; k < count; k++)
            {
                int id = run[k];
                localU[k] = rawU[id];
                localV[k] = rawV[id];
            }
            for (int k = 0; k < count; k++)
            {
                int id = run[k];
                bool neighbour = false;
                for (int j = 0; j < count; j++)
                    if (j != k && Math.Abs(localU[j] - localU[k]) < IconFootprint
                        && Math.Abs(localV[j] - localV[k]) < IconFootprint)
                    {
                        neighbour = true;
                        break;
                    }
                float alo, ahi, center;
                bool fits;
                IconBounds(icons[id].Camera, cams, left, right, half, out alo, out ahi, out fits, out center);
                areaLo[k] = alo;
                areaHi[k] = ahi;
                areaCenter[k] = center;
                areaFits[k] = fits;
                active[k] = neighbour && fits;
            }
            var order = new List<int>(count);
            for (int k = 0; k < count; k++) order.Add(k);
            order.Sort((a, b) => CompareByU(icons, rawU, run[a], run[b]));
            float[] best;
            double bestCost;
            int bestRelaxed;
            SolveWithPushedAreas(order, localU, localV, areaLo, areaHi, areaFits, active, left, right,
                out best, out bestCost, out bestRelaxed);
            // Adjacent icons within TieTolerance in sorted U form single-link tie groups; try ordering each group by
            // its real area centre (exact U and camera order on ties). Only these two candidate orders are tried; the
            // order that relaxes fewer area limits wins, then the smaller squared movement.
            var areaOrder = new List<int>(order);
            var tieComparer = new AreaTieComparer(icons, run, rawU, areaCenter, areaLo, areaHi);
            int gStart = 0;
            while (gStart < count)
            {
                int gEnd = gStart + 1;
                while (gEnd < count && localU[areaOrder[gEnd]] - localU[areaOrder[gEnd - 1]] <= TieTolerance)
                    gEnd++;
                if (gEnd - gStart > 1) areaOrder.Sort(gStart, gEnd - gStart, tieComparer);
                gStart = gEnd;
            }
            bool differs = false;
            for (int k = 0; k < count; k++)
                if (areaOrder[k] != order[k]) { differs = true; break; }
            if (differs)
            {
                float[] alternative;
                double alternativeCost;
                int alternativeRelaxed;
                SolveWithPushedAreas(areaOrder, localU, localV, areaLo, areaHi, areaFits, active, left, right,
                    out alternative, out alternativeCost, out alternativeRelaxed);
                if (alternativeRelaxed < bestRelaxed
                    || (alternativeRelaxed == bestRelaxed && alternativeCost < bestCost - 0.0001))
                {
                    best = alternative;
                    bestCost = alternativeCost;
                    bestRelaxed = alternativeRelaxed;
                }
            }
            for (int k = 0; k < count; k++)
            {
                MapCameraIcon ic = icons[run[k]];
                ic.U = best[k];
                icons[run[k]] = ic;
            }
        }

        /// <summary>
        /// Solves one order, then adds the area box of any previously free icon that the spread pushed into moving,
        /// and solves again until no new icon is pushed. A spread can nudge an icon that did not overlap before, so
        /// such an icon must keep to its area too; an icon that was only clamped to the map edge does not count as
        /// pushed.
        /// </summary>
        void SolveWithPushedAreas(List<int> order, float[] localU, float[] localV, float[] areaLo, float[] areaHi,
            bool[] areaFits, bool[] baseActive, float left, float right, out float[] result, out double cost,
            out int relaxed)
        {
            var active = (bool[])baseActive.Clone();
            result = null;
            cost = 0.0;
            relaxed = 0;
            for (int pass = 0; pass <= order.Count; pass++)
            {
                SolveRun(order, localU, localV, areaLo, areaHi, active, left, right,
                    out result, out cost, out relaxed);
                bool added = false;
                for (int local = 0; local < order.Count; local++)
                {
                    float clamped = Math.Max(left, Math.Min(right, localU[local]));
                    if (!active[local] && areaFits[local] && Math.Abs(result[local] - clamped) > 0.01f)
                    {
                        active[local] = true;
                        added = true;
                    }
                }
                if (!added) break;
            }
        }

        /// <summary>
        /// Fits one ordered run: spacing constraints between icons that overlap vertically, map/area bounds, a Dykstra
        /// projection back towards the raw U in double precision, and a final forward/backward feasibility pass so
        /// bounds and spacing are always guaranteed. One step (capped by the longest path in the constraint graph) is
        /// shared across the vertical component, so icons that only chain vertically do not shrink unrelated rows
        /// unless a crowded row is linked into the same component. Area limits that make the constraints infeasible
        /// are relaxed one at a time at the binding chain's endpoints. Returns the positions by local icon index, the
        /// squared movement and how many area limits were relaxed.
        /// </summary>
        void SolveRun(List<int> order, float[] localU, float[] localV, float[] areaLo, float[] areaHi,
            bool[] active, float left, float right, out float[] result, out double cost, out int relaxed)
        {
            int n = order.Count;
            var target = new double[n];
            var lo = new double[n];
            var hi = new double[n];
            var limited = new bool[n];
            for (int k = 0; k < n; k++)
            {
                int local = order[k];
                target[k] = localU[local];
                if (active[local])
                {
                    lo[k] = areaLo[local];
                    hi[k] = areaHi[local];
                    limited[k] = true;
                }
                else
                {
                    lo[k] = left;
                    hi[k] = right;
                    limited[k] = false;
                }
            }
            // Only icons whose footprints overlap vertically need horizontal spacing; a chain A-B-C must not also
            // separate A from C when B is not between them horizontally.
            var direct = new bool[n, n];
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                    if (Math.Abs(localV[order[a]] - localV[order[b]]) < IconFootprint)
                        direct[a, b] = true;
            var reach = (bool[,])direct.Clone();
            for (int m = 0; m < n; m++)
                for (int a = 0; a < n; a++)
                    if (reach[a, m])
                        for (int b = 0; b < n; b++)
                            if (reach[m, b]) reach[a, b] = true;
            // An edge already implied by a two-or-more-edge path is unnecessary: every edge adds at least one step.
            // Edges are emitted in ascending edgeA order (a < b), which is topological for forward and reverse passes.
            var edgeA = new List<int>();
            var edgeB = new List<int>();
            for (int a = 0; a < n; a++)
                for (int b = a + 1; b < n; b++)
                {
                    if (!direct[a, b]) continue;
                    bool implied = false;
                    for (int m = a + 1; m < b && !implied; m++)
                        if (direct[a, m] && reach[m, b]) implied = true;
                    if (!implied) { edgeA.Add(a); edgeB.Add(b); }
                }
            // Nodes are in constraint order, so the longest path is a single forward pass over the edges.
            var depth = new int[n];
            int longest = 1;
            for (int k = 0; k < n; k++) depth[k] = 1;
            for (int e = 0; e < edgeA.Count; e++)
            {
                int d = depth[edgeA[e]] + 1;
                if (d > depth[edgeB[e]])
                {
                    depth[edgeB[e]] = d;
                    if (d > longest) longest = d;
                }
            }
            int spans = longest - 1;
            double available = Math.Max(0.0, (double)right - left);
            double step = spans > 0 ? Math.Min((double)IconFootprint, available / spans) : (double)IconFootprint;
            double tol = 1e-9 * Math.Max(1, n);
            var earliest = new double[n];
            var pred = new int[n];
            relaxed = 0;
            for (int guard = 0; guard <= n; guard++)
            {
                for (int k = 0; k < n; k++)
                {
                    earliest[k] = lo[k];
                    pred[k] = -1;
                }
                for (int e = 0; e < edgeA.Count; e++)
                {
                    int a = edgeA[e], b = edgeB[e];
                    double need = earliest[a] + step;
                    if (need > earliest[b])
                    {
                        earliest[b] = need;
                        pred[b] = a;
                    }
                }
                int bad = -1;
                for (int k = 0; k < n; k++)
                    if (earliest[k] > hi[k] + tol) { bad = k; break; }
                if (bad < 0) break;
                // Only the root's lower bound and bad's upper bound participate in the violated chain; intermediate
                // nodes do not bind it. Relaxing root only drops its earliest position to rootFloor (left or its
                // incoming edges). Prefer relaxing the root when that resolves the chain (or bad when only bad does)
                // so a narrow area relaxes the fewest icons.
                int root = bad;
                int chainLen = 0;
                while (pred[root] >= 0)
                {
                    root = pred[root];
                    chainLen++;
                }
                double rootFloor = left;
                for (int e = 0; e < edgeA.Count; e++)
                    if (edgeB[e] == root)
                    {
                        double need = earliest[edgeA[e]] + step;
                        if (need > rootFloor) rootFloor = need;
                    }
                bool canRelaxRoot = limited[root] && lo[root] > left;
                bool canRelaxBad = limited[bad] && hi[bad] < right;
                bool rootFixes = canRelaxRoot && rootFloor + chainLen * step <= hi[bad] + tol;
                bool badFixes = canRelaxBad && lo[root] + chainLen * step <= right + tol;
                int relax = -1;
                if (rootFixes) relax = root;
                else if (badFixes) relax = bad;
                else if (canRelaxRoot) relax = root;
                else if (canRelaxBad) relax = bad;
                if (relax < 0) break;
                lo[relax] = left;
                hi[relax] = right;
                limited[relax] = false;
                relaxed++;
            }
            // Dykstra's alternating projections between the bounds and the pairwise spacing constraints.
            var x = (double[])target.Clone();
            var correction = new double[n];
            var qa = new double[edgeA.Count];
            var qb = new double[edgeB.Count];
            var start = new double[n];
            for (int iter = 0; iter < 20000; iter++)
            {
                double change = 0.0;
                for (int k = 0; k < n; k++) start[k] = x[k];
                for (int k = 0; k < n; k++)
                {
                    double old = correction[k];
                    double y = x[k] + correction[k];
                    double b = Math.Max(lo[k], Math.Min(hi[k], y));
                    correction[k] = y - b;
                    x[k] = b;
                    double d = Math.Abs(correction[k] - old);
                    if (d > change) change = d;
                }
                for (int e = 0; e < edgeA.Count; e++)
                {
                    int a = edgeA[e], b = edgeB[e];
                    double oldQa = qa[e], oldQb = qb[e];
                    double ya = x[a] + qa[e];
                    double yb = x[b] + qb[e];
                    double za = ya, zb = yb;
                    if (zb - za < step)
                    {
                        double delta = (step - (zb - za)) * 0.5;
                        za -= delta;
                        zb += delta;
                    }
                    qa[e] = ya - za;
                    qb[e] = yb - zb;
                    x[a] = za;
                    x[b] = zb;
                    double d = Math.Max(Math.Abs(qa[e] - oldQa), Math.Abs(qb[e] - oldQb));
                    if (d > change) change = d;
                }
                for (int k = 0; k < n; k++)
                {
                    double d = Math.Abs(x[k] - start[k]);
                    if (d > change) change = d;
                }
                // Corrections count too: Dykstra's x can stall for several steps while the corrections still move.
                if (change < 1e-4) break;
            }
            // Backward latest bounds and a forward clamp pass guarantee bounds and spacing even if Dykstra stopped
            // early on a large run, without moving an already feasible solution.
            var latest = new double[n];
            for (int k = 0; k < n; k++) latest[k] = hi[k];
            for (int e = edgeA.Count - 1; e >= 0; e--)
            {
                int a = edgeA[e], b = edgeB[e];
                double limit = latest[b] - step;
                if (limit < latest[a]) latest[a] = limit;
            }
            var minU = (double[])earliest.Clone();
            int edgeIdx = 0;
            for (int k = 0; k < n; k++)
            {
                double v = x[k];
                if (v > latest[k]) v = latest[k];
                if (v < minU[k]) v = minU[k];
                if (v > hi[k]) v = hi[k];
                x[k] = v;
                while (edgeIdx < edgeA.Count && edgeA[edgeIdx] == k)
                {
                    int b = edgeB[edgeIdx++];
                    double need = x[k] + step;
                    if (need > minU[b]) minU[b] = need;
                }
            }
            result = new float[n];
            cost = 0.0;
            for (int k = 0; k < n; k++)
            {
                int local = order[k];
                result[local] = (float)x[k];
                double diff = x[k] - target[k];
                cost += diff * diff;
            }
        }

        /// <summary>
        /// Horizontal limits of one icon: map bounds, tightened to its area box when that box fits a footprint.
        /// <paramref name="areaCenter"/> is always the area's own centre when the camera sits in an area, even if the
        /// area is narrower than a footprint and falls back to map bounds.
        /// </summary>
        void IconBounds(int camera, IList<AnchorSpec> cams, float left, float right, float half, out float lo, out float hi,
            out bool limited, out float areaCenter)
        {
            lo = left;
            hi = right;
            limited = false;
            MapRect box;
            if (!CameraAreaRect(cams, camera, out box))
            {
                areaCenter = (left + right) * 0.5f;
                return;
            }
            areaCenter = box.CenterX;
            if (box.W < IconFootprint) return;
            double alo = Math.Max((double)left, (double)box.X + half);
            double ahi = Math.Min((double)right, (double)box.X + box.W - half);
            if (ahi < alo) return;
            lo = (float)alo;
            hi = (float)ahi;
            if (hi < lo) hi = lo;
            limited = true;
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
