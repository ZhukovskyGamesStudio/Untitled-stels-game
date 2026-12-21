using System.Collections.Generic;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Level
{
    /// <summary>
    /// The numbers of the house's own grounds (<see cref="YardPlan"/>): how thick the trees and shrubs, how far apart the
    /// lamps and benches, how full the car parks. The house's kind scales them (<see cref="YardPlan.LookOf"/>).
    /// </summary>
    [System.Serializable]
    public class YardSettings
    {
        [Tooltip("A tree on the lawns for every so many square metres of lawn (times the house kind's own: more round the flats, fewer at the garage).")]
        [SerializeField] internal float LawnPerTree = 45f;
        [Tooltip("Trees stand at least this far apart, metres.")]
        [SerializeField] internal float TreeSpacing = 5f;
        [Tooltip("Trees keep this far from the house's walls and the neighbours' (their crowns off the windows and balconies), metres.")]
        [SerializeField] internal float TreeClearance = 3f;
        [Tooltip("A shrub on the lawns for every so many square metres of lawn (times the house kind's own: the abandoned yard is overgrown).")]
        [SerializeField] internal float LawnPerBush = 16f;
        [Tooltip("A lamp beside the footpaths every so many metres of path.")]
        [SerializeField] internal float LampSpacing = 11f;
        [Tooltip("At most this many of the yard's lamps cast real light (the rest only glow): lights cost in Forward+.")]
        [SerializeField] internal int MaxLitLamps = 6;
        [Tooltip("A bench beside the footpaths every so many metres of path (where a lawn or the paving leaves room).")]
        [SerializeField] internal float BenchSpacing = 14f;
        [Tooltip("Share of a car park's bays with a car in them (times the house kind's own: the garage's is full, the abandoned one nearly empty).")]
        [Range(0f, 1f)] [SerializeField] internal float ParkingFill = 0.6f;
        [Tooltip("A car park has at most this many bays.")]
        [SerializeField] internal int MaxBays = 12;
        [Tooltip("At most this many car parks on a plot.")]
        [SerializeField] internal int MaxCarParks = 2;
        [Tooltip("Chance that a piece of the plot that is neither path nor car park becomes a lawn (times the house kind's own); else it stays paved.")]
        [Range(0f, 1f)] [SerializeField] internal float LawnChance = 0.85f;
    }

    /// <summary>An exterior door of the ground floor as the yard sees it: its middle on the wall, the way out (along x or z), its width.</summary>
    public struct YardDoor
    {
        public Vector2 At { get; init; }
        public Vector2 Out { get; init; }
        public float Width { get; init; }
        /// <summary>A hospital's main entrance or its ambulances': they have a canopy (<see cref="EntrancePorch"/>).</summary>
        public StreetDoor Street { get; init; }
    }

    /// <summary>
    /// What the yard is laid out on: the house's rectangle and which side is its front (the street), the plot round it
    /// (<see cref="City.Lot"/>), which cells of the house's 0.5 m raster are built on (any floor), the ground floor's
    /// exterior doors and the spots to keep clear (the shafts), the house's kind and seed.
    /// </summary>
    public sealed class YardSite
    {
        public Rect House, Lot;
        public int Front { get; init; }
        /// <summary>[x, z] cells of <see cref="HousePlan.Res"/> from the house's corner: true where any floor is built.</summary>
        public bool[,] Built { get; init; }
        public readonly List<YardDoor> Doors = new();
        public readonly List<Rect> Keep = new();
        public HouseKind Kind { get; init; }
        public int Seed { get; init; }

        /// <summary>The site of a generated house on its plot.</summary>
        public static YardSite Of(LevelLayout l, int front, Rect lot)
        {
            var plan = l.Plan;
            var site = new YardSite
            {
                House = new Rect(0f, 0f, plan.SizeX, plan.SizeZ), Lot = lot, Front = front, Kind = l.Kind, Seed = l.Seed,
                Built = new bool[plan.NX, plan.NZ],
            };
            for (int x = 0; x < plan.NX; x++)
                for (int z = 0; z < plan.NZ; z++)
                    for (int f = 0; f < plan.Floors && !site.Built[x, z]; f++)
                        site.Built[x, z] = plan.KindAt(f, x, z) != CellKind.Outside;
            foreach (var d in l.Doorways)
            {
                if (!d.Exterior || d.Floor != l.Ground || d.High || d.Kind is not (EdgeType.Door or EdgeType.Open or EdgeType.Breach or EdgeType.Hole)) continue;
                var fwd = d.Rotation * Vector3.forward;
                var n = Mathf.Abs(fwd.x) > Mathf.Abs(fwd.z) ? new Vector2(Mathf.Sign(fwd.x), 0f) : new Vector2(0f, Mathf.Sign(fwd.z));
                var at = new Vector2(d.Position.x, d.Position.z);
                var probe = at + n * (HousePlan.Res / 2f);
                int px = Mathf.FloorToInt(probe.x / HousePlan.Res), pz = Mathf.FloorToInt(probe.y / HousePlan.Res);
                if (px >= 0 && pz >= 0 && px < plan.NX && pz < plan.NZ && site.Built[px, pz]) n = -n; // that side is the house
                site.Doors.Add(new YardDoor { At = at, Out = n, Width = d.Width, Street = d.Street });
            }
            site.Keep.AddRange(l.ShaftHoles);
            foreach (var f in plan.FireLadders) // (the foot of a fire ladder up to a roof terrace: nothing stands in front of it)
            {
                var a = f.At - f.Along * (PlanFireLadder.Gap / 2f);
                var b = f.At + f.Along * (PlanFireLadder.Gap / 2f) + (Vector2)f.Out * 2f;
                site.Keep.Add(Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y)));
            }
            return site;
        }
    }

    /// <summary>What a 0.5 m cell of the plot became.</summary>
    public enum YardCell : byte { Out, House, Paving, Apron, Path, Park, Lawn, Drive }

    /// <summary>A car park of the yard: its cells, the plot's edge it opens onto, how many bays and whether an aisle runs in front of them.</summary>
    public struct YardCarPark
    {
        public Rect Area { get; init; }
        public bool Alley { get; init; }
        public bool Aisle { get; init; }
        public int Bays { get; init; }
    }

    /// <summary>
    /// The house's laid-out plot (<see cref="YardPlan.Make"/>): a raster of <see cref="HousePlan.Res"/> cells over
    /// <see cref="Lot"/> saying what each became, the doors' aprons and the paths from them, the car parks and lawns. The
    /// boxes and models it adds go into the city's lists.
    /// </summary>
    public sealed class Yard
    {
        public const float Res = HousePlan.Res;
        public readonly Rect Lot;
        public readonly int Front;
        /// <summary>The raster's first cell in world cells (x0 * Res, z0 * Res) and its size.</summary>
        public readonly int X0, Z0, NX, NZ;
        public readonly YardCell[] Cells;
        /// <summary>Chebyshev cells to the nearest wall: the house's, a kept spot or the neighbours' (the plot's sides).</summary>
        public readonly int[] Wall;
        /// <summary>The first cell outside every door that opens onto the plot (the path starts there).</summary>
        public readonly List<Vector2Int> DoorCells = new();
        /// <summary>The middle line of every footpath, from its door to the street (or the alley).</summary>
        public readonly List<List<Vector2Int>> Paths = new();
        public readonly List<Rect> Aprons = new();
        public readonly List<YardCarPark> CarParks = new();
        public readonly List<Rect> Lawns = new();
        /// <summary>The footprints of everything that stands in the yard (trees, cars, lamps, benches, hedges…), world x/z.</summary>
        public readonly List<Rect> Things = new();

        public Yard(YardSite site)
        {
            Lot = site.Lot;
            Front = site.Front;
            X0 = Mathf.CeilToInt(Lot.xMin / Res - 1e-3f);
            Z0 = Mathf.CeilToInt(Lot.yMin / Res - 1e-3f);
            NX = Mathf.Max(0, Mathf.FloorToInt(Lot.xMax / Res + 1e-3f) - X0);
            NZ = Mathf.Max(0, Mathf.FloorToInt(Lot.yMax / Res + 1e-3f) - Z0);
            Cells = new YardCell[NX * NZ];
            Wall = new int[NX * NZ];
            int hx = Mathf.RoundToInt(site.House.xMin / Res), hz = Mathf.RoundToInt(site.House.yMin / Res);
            int bw = site.Built?.GetLength(0) ?? 0, bh = site.Built?.GetLength(1) ?? 0;
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    int x = X0 + i - hx, z = Z0 + j - hz;
                    bool built = x >= 0 && z >= 0 && x < bw && z < bh && site.Built[x, z];
                    var r = CellRect(i, j);
                    foreach (var k in site.Keep)
                        if (k.Overlaps(r)) built = true;
                    Cells[j * NX + i] = built ? YardCell.House : YardCell.Paving;
                }
            // the distance to the walls: from the house's cells, and the plot's sides are the neighbours' walls
            var queue = new Queue<int>();
            for (int c = 0; c < Cells.Length; c++)
            {
                Wall[c] = int.MaxValue;
                if (Cells[c] == YardCell.House) { Wall[c] = 0; queue.Enqueue(c); }
            }
            bool alongX = Front % 2 == 0; // the street runs along x: the plot's sides are its first and last columns
            for (int j = 0; j < NZ; j++)
                for (int i = 0; i < NX; i++)
                {
                    bool side = alongX ? i == 0 || i == NX - 1 : j == 0 || j == NZ - 1;
                    int c = j * NX + i;
                    if (side && Wall[c] > 1) { Wall[c] = 1; queue.Enqueue(c); }
                }
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), ci = c % NX, cj = c / NX;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int i = ci + di, j = cj + dj;
                        if (!In(i, j)) continue;
                        int n = j * NX + i;
                        if (Wall[n] <= Wall[c] + 1) continue;
                        Wall[n] = Wall[c] + 1;
                        queue.Enqueue(n);
                    }
            }
        }

        public bool In(int i, int j) => i >= 0 && j >= 0 && i < NX && j < NZ;
        public YardCell At(int i, int j) => In(i, j) ? Cells[j * NX + i] : YardCell.Out;
        public void Set(int i, int j, YardCell c) { if (In(i, j)) Cells[j * NX + i] = c; }
        public int WallAt(int i, int j) => In(i, j) ? Wall[j * NX + i] : 0;
        public Vector2Int CellOf(Vector2 p) => new(Mathf.FloorToInt(p.x / Res) - X0, Mathf.FloorToInt(p.y / Res) - Z0);
        public YardCell At(Vector2 p) { var c = CellOf(p); return At(c.x, c.y); }
        public Vector2 Centre(int i, int j) => new((X0 + i + 0.5f) * Res, (Z0 + j + 0.5f) * Res);
        public Rect CellRect(int i, int j) => new((X0 + i) * Res, (Z0 + j) * Res, Res, Res);

        /// <summary>The way out of the front (the street) as a unit step of the raster.</summary>
        public Vector2Int Out => Front switch { 0 => new Vector2Int(0, -1), 1 => new Vector2Int(1, 0), 2 => new Vector2Int(0, 1), _ => new Vector2Int(-1, 0) };

        /// <summary>A cell of the row along the street (or the alley at the back): one step further out leaves the plot onto the pavement.</summary>
        public bool OnStreet(int i, int j) => In(i, j) && !In(i + Out.x, j + Out.y);
        public bool OnAlley(int i, int j) => In(i, j) && !In(i - Out.x, j - Out.y);

        /// <summary>
        /// A cell counted from an edge of the plot: <paramref name="u"/> along it, <paramref name="d"/> inwards (the
        /// street's edge, or the alley's).
        /// </summary>
        public Vector2Int EdgeCell(bool alley, int u, int d)
        {
            var o = alley ? -Out : Out; // out of the plot over this edge
            if (o.y != 0) return new Vector2Int(u, o.y < 0 ? d : NZ - 1 - d);
            return new Vector2Int(o.x < 0 ? d : NX - 1 - d, u);
        }

        public int EdgeLength => Front % 2 == 0 ? NX : NZ;
        public int EdgeDepth => Front % 2 == 0 ? NZ : NX;

        /// <summary>Whether a footprint (world x/z) is free of the house, the doors' aprons, the paths, the car parks and other things.</summary>
        public bool Free(Rect r, bool onPaths = false)
        {
            foreach (var t in Things)
                if (t.Overlaps(r)) return false;
            var a = CellOf(r.min);
            var b = CellOf(r.max - Vector2.one * 1e-4f);
            for (int j = a.y; j <= b.y; j++)
                for (int i = a.x; i <= b.x; i++)
                {
                    var c = At(i, j);
                    if (c is YardCell.Out or YardCell.House or YardCell.Apron or YardCell.Park or YardCell.Drive) return false;
                    if (c == YardCell.Path && !onPaths) return false;
                }
            return true;
        }
    }

    /// <summary>
    /// The house's own grounds (pure, from the house's seed): the plot between the house, its neighbours, the street
    /// and the alley was one paved field; now each exterior door has an apron and a footpath to the street (round the
    /// house if it must), a car park opens onto the street or the alley where there is room (bays, lines, wheel stops,
    /// parked cars), what is left becomes kerbed lawns (or stays paved) with trees off the windows and shrubs, a hedge
    /// or a low fence along the street, lamps and benches beside the paths, a bin by a door, a bike rack. Seen mostly
    /// from the windows, but players can walk out: what stands has a solid, the doors and paths stay clear.
    /// Everything goes into the city's lists (boxes, models, lamps' lights, solids, ground): the level builder merges it.
    /// </summary>
    public static class YardPlan
    {
        const float Res = HousePlan.Res;
        /// <summary>Tops of a footpath's slabs, of a car park's asphalt and its paint, of a lawn (a kerb's height), metres.</summary>
        public const float PathTop = 0.02f, ParkTop = 0.015f, PaintTop = 0.025f, LawnTop = 0.1f;
        /// <summary>A bay of a car park (across, deep) and the aisle in front of a row of bays, metres.</summary>
        public const float BayWidth = 2.5f, BayDepth = 5f, Aisle = 6f;
        /// <summary>The path lamp's light hangs under its lantern (street.py path_lamp), metres; its 70° cone (Level/CityLamp).</summary>
        public const float LampLight = 3.5f, LampCone = 70f;
        /// <summary>How far out of a door its apron reaches (a wide one: a gate, more), metres.</summary>
        const float Apron = 1.5f, WideApron = 4f;

        static readonly CitySlot[] CarPaints = { CitySlot.CarRed, CitySlot.CarBlue, CitySlot.CarSilver, CitySlot.CarWhite, CitySlot.CarBlack, CitySlot.CarGreen, CitySlot.CarSilver, CitySlot.CarWhite };

        /// <summary>How a kind of house keeps its yard: multipliers of the settings and its own choices.</summary>
        public readonly struct YardLook
        {
            public readonly float Parking, Fill, Lawn, Trees, Bushes, Benches, BikeRack;
            public readonly bool Fence, Lamps;

            public YardLook(float parking, float fill, float lawn, float trees, float bushes, float benches, float bikeRack, bool fence, bool lamps)
            {
                Parking = parking; Fill = fill; Lawn = lawn; Trees = trees; Bushes = bushes; Benches = benches; BikeRack = bikeRack; Fence = fence; Lamps = lamps;
            }
        }

        /// <summary>
        /// The garage's and the warehouse's yards are asphalt and cars behind a steel fence, the hospital's a car park and
        /// benches among hedges, the flats' lawns, trees and a bike rack, the abandoned station's overgrown and dark;
        /// offices — a bit of everything behind a hedge.
        /// </summary>
        public static YardLook LookOf(HouseKind kind) => kind switch
        {
            HouseKind.Garage => new YardLook(1f, 1.5f, 0.45f, 0.6f, 0.5f, 0f, 0f, true, true),
            HouseKind.Warehouse => new YardLook(1f, 1f, 0.5f, 0.6f, 0.5f, 0.3f, 0.3f, true, true),
            HouseKind.Hospital => new YardLook(1f, 1.3f, 1f, 1f, 1f, 1.5f, 0.5f, false, true),
            HouseKind.Apartments => new YardLook(0.8f, 1.15f, 1f, 1.4f, 1.3f, 1.3f, 0.9f, true, true),
            HouseKind.Abandoned => new YardLook(0.5f, 0.25f, 1.2f, 1.3f, 2.5f, 0.4f, 0f, true, false),
            HouseKind.DataCenter => new YardLook(0.9f, 0.7f, 0.8f, 0.8f, 0.8f, 0.5f, 0.3f, true, true),
            _ => new YardLook(0.85f, 1f, 0.9f, 1f, 1f, 1f, 0.6f, false, true),
        };

        /// <summary>The yard of a site; its boxes, models, lamps, solids and ground go into <paramref name="into"/>.</summary>
        public static Yard Make(YardSite site, City into, YardSettings settings = null)
        {
            settings ??= new YardSettings();
            var y = new Yard(site);
            if (y.NX < 2 || y.NZ < 2) return y;
            var look = LookOf(site.Kind);
            System.Random Rng(int step) => new(LevelRandom.Mix(site.Seed, Salt.Yard, step));
            Aprons(y, site);
            Paths(y);
            int lit = EntrancePorch.Build(y, site, into); // (a hospital's: nothing elsewhere)
            CarParks(y, into, settings, look, Rng(0));
            Lawns(y, settings, look, Rng(1));
            Ground(y, into);
            Edges(y, into, look, Rng(3));
            Plants(y, into, settings, look, Rng(2));
            Furnish(y, site, into, settings, look, Rng(4), lit);
            return y;
        }

        static float Range(System.Random rng, float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static Vector3 At3(Vector2 p, float y) => new(p.x, y, p.y);
        static Vector2 V(Vector2Int d) => new(d.x, d.y);

        /// <summary>A rectangle (world x/z) round a centre, <paramref name="along"/> metres along <paramref name="dir"/> (an axis) and <paramref name="across"/> across it.</summary>
        static Rect Footprint(Vector2 centre, Vector2 dir, float along, float across)
        {
            bool x = Mathf.Abs(dir.x) > Mathf.Abs(dir.y);
            var size = x ? new Vector2(along, across) : new Vector2(across, along);
            return new Rect(centre - size / 2f, size);
        }

        static Bounds Solid(Rect r, float y0, float height) => new(new Vector3(r.center.x, y0 + height / 2f, r.center.y), new Vector3(r.width, height, r.height));

        /// <summary>The top of the ground at a spot: a lawn, a path's slabs, a car park's asphalt or the plain paving.</summary>
        static float Top(Yard y, Vector2 p) => y.At(p) switch { YardCell.Lawn => LawnTop, YardCell.Path or YardCell.Apron => PathTop, YardCell.Park or YardCell.Drive => ParkTop, _ => CityPlan.WalkTop };

        internal static void Thing(Yard y, City c, Rect r, float y0, float height)
        {
            y.Things.Add(r);
            c.Solids.Add(Solid(r, y0, height));
        }

        // ------------------------------------------------------------------ doors and paths

        /// <summary>A paved apron outside every door that opens onto the plot (wider and deeper for a wide one): nothing stands on it.</summary>
        static void Aprons(Yard y, YardSite site)
        {
            foreach (var d in site.Doors)
            {
                var start = y.CellOf(d.At + d.Out * (Res / 2f));
                if (!y.In(start.x, start.y) || y.At(start.x, start.y) == YardCell.House) continue; // onto the pavement, or nowhere
                float depth = d.Width >= 2.5f ? WideApron : Apron;
                var r = Footprint(d.At + d.Out * (depth / 2f), new Vector2(-d.Out.y, d.Out.x), d.Width + 1f, depth);
                y.Aprons.Add(r);
                y.DoorCells.Add(start);
                for (int j = 0; j < y.NZ; j++)
                    for (int i = 0; i < y.NX; i++)
                        if (y.At(i, j) == YardCell.Paving && r.Contains(y.Centre(i, j))) y.Set(i, j, YardCell.Apron);
                y.Set(start.x, start.y, YardCell.Apron);
            }
        }

        /// <summary>
        /// A footpath 1.5 m wide from every door to the street (or to the alley behind the block when that is much
        /// nearer): the cheapest way over the plot, turning seldom, a metre off the walls where it can, joining the paths
        /// already laid.
        /// </summary>
        static void Paths(Yard y)
        {
            int n = y.NX * y.NZ;
            var steps = new[] { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };
            foreach (var door in y.DoorCells)
            {
                var cost = new float[n * 4];
                var from = new int[n * 4];
                for (int s = 0; s < cost.Length; s++) { cost[s] = float.MaxValue; from[s] = -1; }
                var heap = new Heap();
                int d0 = door.y * y.NX + door.x;
                for (int k = 0; k < 4; k++) { cost[d0 * 4 + k] = 0f; heap.Push(0f, d0 * 4 + k); }
                while (heap.Count > 0)
                {
                    var (cs, s) = heap.Pop();
                    if (cs > cost[s]) continue;
                    int c = s / 4, dir = s % 4, ci = c % y.NX, cj = c / y.NX;
                    for (int k = 0; k < 4; k++)
                    {
                        int i = ci + steps[k].x, j = cj + steps[k].y;
                        var cell = y.At(i, j);
                        if (cell is YardCell.Out or YardCell.House) continue;
                        int wall = y.WallAt(i, j);
                        float step = cell == YardCell.Path ? 0.3f : 1f;
                        if (wall < 2) step += 1.5f;
                        else if (wall < 3) step += 0.5f;
                        if (k != dir) step += 3f;
                        int ns = (j * y.NX + i) * 4 + k;
                        if (cs + step >= cost[ns]) continue;
                        cost[ns] = cs + step;
                        from[ns] = s;
                        heap.Push(cost[ns], ns);
                    }
                }
                // the end: the cheapest cell on the street's edge, or on the alley's well behind it
                int best = -1;
                float bestCost = float.MaxValue;
                for (int j = 0; j < y.NZ; j++)
                    for (int i = 0; i < y.NX; i++)
                    {
                        bool street = y.OnStreet(i, j), alley = y.OnAlley(i, j);
                        if (!street && !alley) continue;
                        for (int k = 0; k < 4; k++)
                        {
                            int s = (j * y.NX + i) * 4 + k;
                            if (cost[s] == float.MaxValue) continue;
                            float total = cost[s] + (street ? 0f : 8f);
                            if (total < bestCost) { bestCost = total; best = s; }
                        }
                    }
                if (best < 0) continue; // a door into a closed courtyard: its apron only
                var line = new List<Vector2Int>();
                for (int s = best; s >= 0; s = from[s])
                {
                    var cell = new Vector2Int(s / 4 % y.NX, s / 4 / y.NX);
                    if (line.Count == 0 || line[^1] != cell) line.Add(cell);
                }
                line.Reverse(); // from the door to the street
                y.Paths.Add(line);
                foreach (var c in line)
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                            if (y.At(c.x + di, c.y + dj) == YardCell.Paving) y.Set(c.x + di, c.y + dj, YardCell.Path);
            }
        }

        /// <summary>A small binary heap of (cost, state) for the paths' search.</summary>
        sealed class Heap
        {
            readonly List<(float cost, int state)> m_Items = new();
            public int Count => m_Items.Count;

            public void Push(float cost, int state)
            {
                m_Items.Add((cost, state));
                for (int i = m_Items.Count - 1; i > 0;)
                {
                    int p = (i - 1) / 2;
                    if (m_Items[p].cost <= m_Items[i].cost) break;
                    (m_Items[p], m_Items[i]) = (m_Items[i], m_Items[p]);
                    i = p;
                }
            }

            public (float cost, int state) Pop()
            {
                var top = m_Items[0];
                m_Items[0] = m_Items[^1];
                m_Items.RemoveAt(m_Items.Count - 1);
                for (int i = 0; ;)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < m_Items.Count && m_Items[l].cost < m_Items[m].cost) m = l;
                    if (r < m_Items.Count && m_Items[r].cost < m_Items[m].cost) m = r;
                    if (m == i) break;
                    (m_Items[m], m_Items[i]) = (m_Items[i], m_Items[m]);
                    i = m;
                }
                return top;
            }
        }

        // ------------------------------------------------------------------ car parks

        /// <summary>
        /// Car parks where a free stretch of the plot opens onto the street or the alley (a metre off the walls, clear of
        /// the paths): bays straight off the edge (a driveway between the house and a neighbour is one bay), or with an
        /// aisle in front of them where the plot is deep. Asphalt, lines, wheel stops, cars in some bays facing in or out.
        /// </summary>
        static void CarParks(Yard y, City c, YardSettings settings, YardLook look, System.Random rng)
        {
            int cellsPerBay = Mathf.RoundToInt(BayWidth / Res), bayDeep = Mathf.RoundToInt(BayDepth / Res), aisle = Mathf.RoundToInt(Aisle / Res);
            for (int lot = 0; lot < settings.MaxCarParks; lot++)
            {
                if (rng.NextDouble() >= look.Parking * (lot == 0 ? 1f : 0.6f)) break;
                (bool alley, int u0, int depth, int bays, bool withAisle) best = default;
                foreach (bool alley in new[] { false, true })
                {
                    int len = y.EdgeLength, max = y.EdgeDepth;
                    var height = new int[len];
                    for (int u = 0; u < len; u++)
                    {
                        int d = 0;
                        while (d < max)
                        {
                            var e = y.EdgeCell(alley, u, d);
                            if (y.At(e.x, e.y) != YardCell.Paving || y.WallAt(e.x, e.y) < 2) break;
                            d++;
                        }
                        height[u] = d;
                    }
                    for (int a = 0; a < len; a++)
                    {
                        int low = int.MaxValue;
                        for (int b = a; b < len; b++)
                        {
                            low = Mathf.Min(low, height[b]);
                            if (low < bayDeep + 1) break;
                            int width = b - a + 1;
                            bool withAisle = low >= aisle + bayDeep && width >= 3 * cellsPerBay;
                            int bays = Mathf.Min(settings.MaxBays, width / cellsPerBay);
                            if (bays < 1) continue;
                            if (bays > best.bays || (bays == best.bays && withAisle && !best.withAisle))
                            {
                                int used = bays * cellsPerBay;
                                best = (alley, a + (width - used) / 2, withAisle ? aisle + bayDeep : bayDeep, bays, withAisle);
                            }
                        }
                    }
                }
                if (best.bays < 1) break;
                Park(y, c, best.alley, best.u0, best.depth, best.bays, best.withAisle, Mathf.Clamp01(settings.ParkingFill * look.Fill), rng);
            }
        }

        static void Park(Yard y, City c, bool alley, int u0, int depth, int bays, bool withAisle, float fill, System.Random rng)
        {
            int cellsPerBay = Mathf.RoundToInt(BayWidth / Res);
            var a = y.EdgeCell(alley, u0, 0);
            var b = y.EdgeCell(alley, u0 + bays * cellsPerBay - 1, depth - 1);
            var area = Rect.MinMaxRect(Mathf.Min(y.CellRect(a.x, a.y).xMin, y.CellRect(b.x, b.y).xMin), Mathf.Min(y.CellRect(a.x, a.y).yMin, y.CellRect(b.x, b.y).yMin),
                Mathf.Max(y.CellRect(a.x, a.y).xMax, y.CellRect(b.x, b.y).xMax), Mathf.Max(y.CellRect(a.x, a.y).yMax, y.CellRect(b.x, b.y).yMax));
            for (int d = 0; d < depth; d++)
                for (int u = u0; u < u0 + bays * cellsPerBay; u++)
                {
                    var e = y.EdgeCell(alley, u, d);
                    y.Set(e.x, e.y, YardCell.Park);
                }
            y.CarParks.Add(new YardCarPark { Area = area, Alley = alley, Aisle = withAisle, Bays = bays });
            c.Boxes.Add(new CityBox(new Vector3(area.xMin, CityPlan.WalkTop, area.yMin), new Vector3(area.xMax, ParkTop, area.yMax), CitySlot.Road, CitySlot.Road));
            // the frame of the bays: along the edge, and inwards from it
            var inward = V(alley ? y.Out : -y.Out);
            var along = new Vector2(Mathf.Abs(inward.y), Mathf.Abs(inward.x));
            var edge0 = y.Centre(a.x, a.y) - inward * (Res / 2f) - along * (Res / 2f); // the corner on the plot's edge
            float bay0 = withAisle ? Aisle : 0f;
            Vector2 P(float u, float d) => edge0 + along * u + inward * d;
            void Paint(Vector2 p0, Vector2 p1, float width)
            {
                var lo = Vector2.Min(p0, p1) - Vector2.one * (width / 2f);
                var hi = Vector2.Max(p0, p1) + Vector2.one * (width / 2f);
                c.Boxes.Add(new CityBox(new Vector3(lo.x, ParkTop, lo.y), new Vector3(hi.x, PaintTop, hi.y), CitySlot.Paint, CitySlot.Paint));
            }
            for (int k = 0; k <= bays; k++) Paint(P(k * BayWidth, bay0 + 0.3f), P(k * BayWidth, bay0 + BayDepth - 0.1f), 0.1f);
            if (withAisle) Paint(P(0.05f, bay0 + 0.05f), P(bays * BayWidth - 0.05f, bay0 + 0.05f), 0.1f);
            for (int k = 0; k < bays; k++)
            {
                float u = (k + 0.5f) * BayWidth;
                // a wheel stop at the bay's far end (low: no solid)
                var stop = P(u, bay0 + BayDepth - 0.55f);
                var s0 = stop - along * 0.8f - inward * 0.08f;
                var s1 = stop + along * 0.8f + inward * 0.08f;
                c.Boxes.Add(new CityBox(new Vector3(Mathf.Min(s0.x, s1.x), ParkTop, Mathf.Min(s0.y, s1.y)), new Vector3(Mathf.Max(s0.x, s1.x), ParkTop + 0.1f, Mathf.Max(s0.y, s1.y)), CitySlot.Concrete, CitySlot.Concrete));
                if (rng.NextDouble() >= fill) continue;
                int r = rng.Next(10);
                var kind = r < 5 ? CityPropKind.Sedan : r < 8 ? CityPropKind.Hatchback : CityPropKind.Van;
                var paint = CarPaints[rng.Next(CarPaints.Length)];
                float len = CityPlan.CarLength(kind);
                // (its near end inside the bay: a van, longer, stood out over the plot's edge)
                var at = P(u, Mathf.Max(bay0 + 0.1f + len / 2f, bay0 + BayDepth - 0.4f - len / 2f));
                var forward = rng.NextDouble() < 0.7 ? inward : -inward; // most drove in nose first
                c.Props.Add(new CityProp(kind, At3(at, ParkTop), FlatMath.Yaw(forward), Vector3.one, paint));
                Thing(y, c, Footprint(at, inward, len, 1.9f), ParkTop, kind == CityPropKind.Van ? 1.95f : 1.45f);
            }
        }

        // ------------------------------------------------------------------ lawns and plants

        /// <summary>
        /// What is left of the plot a metre off the walls: each piece becomes a lawn (by chance and the kind) or stays paved.
        /// A half-metre strip of paving stays along the house's walls and the neighbours'.
        /// </summary>
        static void Lawns(Yard y, YardSettings settings, YardLook look, System.Random rng)
        {
            var seen = new bool[y.NX * y.NZ];
            var piece = new List<int>();
            var queue = new Queue<int>();
            float chance = Mathf.Clamp01(settings.LawnChance * look.Lawn);
            bool Fits(int i, int j) => y.At(i, j) == YardCell.Paving && y.WallAt(i, j) >= 2;
            for (int c0 = 0; c0 < seen.Length; c0++)
            {
                if (seen[c0] || !Fits(c0 % y.NX, c0 / y.NX)) continue;
                piece.Clear();
                seen[c0] = true;
                queue.Enqueue(c0);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    piece.Add(c);
                    int ci = c % y.NX, cj = c / y.NX;
                    foreach (var (di, dj) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int i = ci + di, j = cj + dj;
                        if (!y.In(i, j) || seen[j * y.NX + i] || !Fits(i, j)) continue;
                        seen[j * y.NX + i] = true;
                        queue.Enqueue(j * y.NX + i);
                    }
                }
                bool lawn = rng.NextDouble() < chance;
                if (!lawn || piece.Count < 6) continue;
                foreach (int c in piece) y.Cells[c] = YardCell.Lawn;
            }
            foreach (var r in Rects(y, YardCell.Lawn)) y.Lawns.Add(r);
        }

        /// <summary>The cells of a kind as few rectangles (world x/z): rows grown greedily.</summary>
        static List<Rect> Rects(Yard y, params YardCell[] kinds)
        {
            var list = new List<Rect>();
            var used = new bool[y.NX * y.NZ];
            bool Is(int i, int j) => y.In(i, j) && !used[j * y.NX + i] && System.Array.IndexOf(kinds, y.At(i, j)) >= 0;
            for (int j = 0; j < y.NZ; j++)
                for (int i = 0; i < y.NX; i++)
                {
                    if (!Is(i, j)) continue;
                    int w = 1;
                    while (Is(i + w, j)) w++;
                    int h = 1;
                    for (; j + h < y.NZ; h++)
                    {
                        bool row = true;
                        for (int k = 0; k < w && row; k++) row = Is(i + k, j + h);
                        if (!row) break;
                    }
                    for (int dj = 0; dj < h; dj++)
                        for (int k = 0; k < w; k++) used[(j + dj) * y.NX + i + k] = true;
                    list.Add(new Rect(y.CellRect(i, j).min, new Vector2(w * Res, h * Res)));
                }
            return list;
        }

        /// <summary>The ground's cover: the paths' and aprons' slabs a little over the paving, the lawns a kerb up (walked on: solid).</summary>
        static void Ground(Yard y, City c)
        {
            foreach (var r in Rects(y, YardCell.Path, YardCell.Apron))
                c.Boxes.Add(new CityBox(new Vector3(r.xMin, CityPlan.WalkTop, r.yMin), new Vector3(r.xMax, PathTop, r.yMax), CitySlot.Stone, CitySlot.Stone));
            foreach (var r in Rects(y, YardCell.Drive))
                c.Boxes.Add(new CityBox(new Vector3(r.xMin, CityPlan.WalkTop, r.yMin), new Vector3(r.xMax, ParkTop, r.yMax), CitySlot.Road, CitySlot.Road));
            foreach (var r in y.Lawns)
            {
                var box = new CityBox(new Vector3(r.xMin, CityPlan.WalkTop, r.yMin), new Vector3(r.xMax, LawnTop, r.yMax), CitySlot.Concrete, CitySlot.Grass);
                c.Boxes.Add(box);
                c.Ground.Add(box.Bounds);
            }
        }

        /// <summary>Lawn cells with lawn all round (a tree's pit or a shrub's foot is hidden under it), in the stream's order.</summary>
        static List<Vector2Int> Inner(Yard y, int wall, System.Random rng)
        {
            var list = new List<Vector2Int>();
            for (int j = 0; j < y.NZ; j++)
                for (int i = 0; i < y.NX; i++)
                {
                    if (y.WallAt(i, j) < wall) continue;
                    bool all = true;
                    for (int dj = -1; dj <= 1 && all; dj++)
                        for (int di = -1; di <= 1 && all; di++) all = y.At(i + di, j + dj) == YardCell.Lawn;
                    if (all) list.Add(new Vector2Int(i, j));
                }
            for (int k = list.Count - 1; k > 0; k--)
            {
                int r = rng.Next(k + 1);
                (list[k], list[r]) = (list[r], list[k]);
            }
            return list;
        }

        /// <summary>Trees on the lawns, far enough from the walls that their crowns stay off the windows; shrubs between them.</summary>
        static void Plants(Yard y, City c, YardSettings settings, YardLook look, System.Random rng)
        {
            float lawn = 0f;
            foreach (var r in y.Lawns) lawn += r.width * r.height;
            if (lawn <= 0f) return;
            int Count(float per, float scale) => per <= 0f ? 0 : Mathf.FloorToInt(lawn / per * scale + (float)rng.NextDouble());
            var trees = new List<Vector2>();
            int want = Count(settings.LawnPerTree, look.Trees);
            foreach (var cell in Inner(y, Mathf.CeilToInt(settings.TreeClearance / Res), rng))
            {
                if (trees.Count >= want) break;
                var p = y.Centre(cell.x, cell.y);
                bool far = true;
                foreach (var t in trees) far &= (t - p).sqrMagnitude >= settings.TreeSpacing * settings.TreeSpacing;
                var trunk = new Rect(p - Vector2.one * 0.16f, Vector2.one * 0.32f);
                if (!far || !y.Free(trunk)) continue;
                trees.Add(p);
                c.Props.Add(new CityProp((CityPropKind)((int)CityPropKind.TreeA + rng.Next(3)), At3(p, CityPlan.WalkTop), Range(rng, 0f, 360f), Vector3.one));
                Thing(y, c, trunk, CityPlan.WalkTop, 2.8f);
            }
            int bushes = 0;
            want = Count(settings.LawnPerBush, look.Bushes);
            foreach (var cell in Inner(y, 2, rng))
            {
                if (bushes >= want) break;
                var p = y.Centre(cell.x, cell.y);
                bool far = true;
                foreach (var t in trees) far &= (t - p).sqrMagnitude >= 1.4f * 1.4f;
                float s = Range(rng, 0.75f, 1.2f), h = Range(rng, 0.8f, 1.15f);
                var foot = new Rect(p - Vector2.one * (0.5f * s), Vector2.one * s);
                if (!far || !y.Free(foot)) continue;
                bushes++;
                c.Props.Add(new CityProp(CityPropKind.Bush, At3(p, LawnTop), Range(rng, 0f, 360f), new Vector3(s, h, s)));
                Thing(y, c, foot, LawnTop, 0.9f * h);
            }
        }

        /// <summary>A clipped hedge (or a low steel fence) where a lawn meets the street or the alley; the paths and car parks pass through.</summary>
        static void Edges(Yard y, City c, YardLook look, System.Random rng)
        {
            bool fence = look.Fence != rng.NextDouble() < 0.2;
            foreach (bool alley in new[] { false, true })
            {
                var o = V(alley ? -y.Out : y.Out);         // out of the plot over this edge
                var right = new Vector2(o.y, -o.x);           // a model's +x when its front looks out (Cross(up, front))
                int len = y.EdgeLength;
                // a fence stands on the edge's row of cells, a hedge on two: all of it lawn (an apron, a path, a car park break it)
                bool Fits(int u)
                {
                    var e0 = y.EdgeCell(alley, u, 0);
                    var e1 = y.EdgeCell(alley, u, 1);
                    if (y.At(e0.x, e0.y) != YardCell.Lawn || !fence && y.At(e1.x, e1.y) != YardCell.Lawn) return false;
                    // (an apron's edge may lie inside a cell of lawn: no hedge over it)
                    Rect r0 = y.CellRect(e0.x, e0.y), r1 = y.CellRect(e1.x, e1.y);
                    return !y.Aprons.Exists(q => q.Overlaps(r0) || !fence && q.Overlaps(r1));
                }
                for (int u = 0; u < len;)
                {
                    if (!Fits(u)) { u++; continue; }
                    int u1 = u;
                    while (u1 + 1 < len && Fits(u1 + 1)) u1++;
                    var a = y.EdgeCell(alley, u, 0);
                    var b = y.EdgeCell(alley, u1, 0);
                    var pa = y.Centre(a.x, a.y);
                    var pb = y.Centre(b.x, b.y);
                    if (Vector2.Dot(pb - pa, right) < 0f) (pa, pb) = (pb, pa);
                    var start = pa - right * (Res / 2f);
                    var end = pb + right * (Res / 2f);
                    float length = Vector2.Distance(start, end);
                    u = u1 + 1;
                    if (length < 0.99f) continue;
                    if (fence)
                    {
                        var line = o * (Res / 2f - 0.15f);
                        int panels = Mathf.Max(1, Mathf.RoundToInt(length / 2f));
                        float panel = length / panels;
                        for (int k = 0; k < panels; k++)
                            c.Props.Add(new CityProp(CityPropKind.Fence, At3(start + line + right * ((k + 0.5f) * panel), LawnTop), FlatMath.Yaw(o), new Vector3(panel / 2f, 1f, 1f)));
                        var post = end + line;
                        c.Boxes.Add(new CityBox(new Vector3(post.x - 0.035f, LawnTop, post.y - 0.035f), new Vector3(post.x + 0.035f, LawnTop + 1f, post.y + 0.035f), CitySlot.Metal, CitySlot.Metal));
                        Thing(y, c, Footprint((start + end) / 2f + line, right, length, 0.15f), LawnTop, 1f);
                    }
                    else
                    {
                        var line = o * (Res / 2f - 0.35f);
                        int pieces = Mathf.Max(1, Mathf.RoundToInt(length));
                        float piece = length / pieces;
                        for (int k = 0; k < pieces; k++)
                            c.Props.Add(new CityProp(CityPropKind.Hedge, At3(start + line + right * ((k + 0.5f) * piece), LawnTop), FlatMath.Yaw(o), new Vector3(piece, 1f, 1f)));
                        Thing(y, c, Footprint((start + end) / 2f + line, right, length, 0.6f), LawnTop, 0.95f);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ lamps, benches, bins, the bike rack

        /// <summary>
        /// Lamps beside the paths (some lit: their pools keep off the walls, the light has no shadows), benches facing the
        /// paths with a bin beside some, a bin by some doors, a bike rack beside a door; a lamp at the back of a car park.
        /// </summary>
        static void Furnish(Yard y, YardSite site, City c, YardSettings settings, YardLook look, System.Random rng, int lit)
        {
            float pool = LampLight * Mathf.Tan(LampCone / 2f * Mathf.Deg2Rad);
            int clear = Mathf.CeilToInt((pool + 0.3f) / Res) + 1;
            bool Lamp(Vector2 p)
            {
                var foot = new Rect(p - Vector2.one * 0.15f, Vector2.one * 0.3f);
                var cell = y.CellOf(p);
                if (y.WallAt(cell.x, cell.y) < 2 || !y.Free(foot)) return false;
                c.Props.Add(new CityProp(CityPropKind.PathLamp, At3(p, Top(y, p)), Range(rng, 0f, 360f), Vector3.one));
                Thing(y, c, foot, CityPlan.WalkTop, 4f);
                if (look.Lamps && lit < settings.MaxLitLamps && y.WallAt(cell.x, cell.y) >= clear)
                {
                    lit++;
                    c.Lamps.Add(At3(p, Top(y, p) + LampLight));
                }
                return true;
            }
            bool Bench(Vector2 p, Vector2 along, Vector2 facing)
            {
                var foot = Footprint(p, along, 1.9f, 0.7f);
                if (!y.Free(foot)) return false;
                var cell = y.CellOf(p);
                if (y.WallAt(cell.x, cell.y) < 2) return false;
                c.Props.Add(new CityProp(CityPropKind.Bench, At3(p, Top(y, p)), FlatMath.Yaw(facing), Vector3.one));
                Thing(y, c, foot, CityPlan.WalkTop, 0.9f);
                return true;
            }
            bool Bin(Vector2 p)
            {
                var foot = new Rect(p - Vector2.one * 0.26f, Vector2.one * 0.52f);
                if (!y.Free(foot)) return false;
                c.Props.Add(new CityProp(CityPropKind.Bin, At3(p, Top(y, p)), Range(rng, 0f, 360f), Vector3.one));
                Thing(y, c, foot, CityPlan.WalkTop, 1.05f);
                return true;
            }

            // along every path, from the street in: a lamp every LampSpacing, a bench every BenchSpacing between them
            foreach (var line in y.Paths)
            {
                float walked = 0f, nextLamp = 2f, nextBench = 4f;
                bool benches = look.Benches > 0f;
                float benchSpacing = benches ? settings.BenchSpacing / look.Benches : float.MaxValue;
                for (int k = line.Count - 1; k >= 0; k--)
                {
                    if (k < line.Count - 1) walked += Res;
                    var cell = line[k];
                    var next = k > 0 ? line[k - 1] : k + 1 < line.Count ? line[k + 1] : cell;
                    var dir = V(next - cell);
                    if (dir == Vector2.zero) dir = V(-y.Out);
                    var side = new Vector2(-dir.y, dir.x);
                    var mid = y.Centre(cell.x, cell.y);
                    if (look.Lamps && walked >= nextLamp)
                    {
                        float s = rng.NextDouble() < 0.5 ? 1f : -1f;
                        if (Lamp(mid + side * s * 1.2f) || Lamp(mid - side * s * 1.2f)) nextLamp = walked + settings.LampSpacing;
                    }
                    if (benches && walked >= nextBench)
                    {
                        float s = rng.NextDouble() < 0.5 ? 1f : -1f;
                        bool put = false;
                        foreach (float sign in new[] { s, -s })
                        {
                            var at = mid + side * sign * 1.25f;
                            if (!Bench(at, dir, -side * sign)) continue;
                            put = true;
                            if (rng.NextDouble() < 0.6) Bin(at + dir * 1.35f);
                            break;
                        }
                        if (put) nextBench = walked + benchSpacing;
                    }
                }
            }
            // a lamp at the back of each car park, a bin by some doors, a bike rack beside one
            foreach (var p in y.CarParks)
            {
                if (!look.Lamps) break;
                var inward = V(p.Alley ? y.Out : -y.Out);
                float depth = Mathf.Abs(Vector2.Dot(p.Area.size, inward));
                Lamp(p.Area.center + inward * (depth / 2f + 0.5f));
            }
            for (int k = 0; k < site.Doors.Count; k++)
            {
                var d = site.Doors[k];
                var start = y.CellOf(d.At + d.Out * (Res / 2f));
                if (!y.DoorCells.Contains(start) || rng.NextDouble() >= 0.5) continue;
                var along = new Vector2(-d.Out.y, d.Out.x) * (rng.NextDouble() < 0.5 ? 1f : -1f);
                foreach (float s in new[] { 1f, -1f })
                    if (Bin(d.At + d.Out * 0.45f + along * s * (d.Width / 2f + 0.5f + 0.35f))) break;
            }
            if (rng.NextDouble() < look.BikeRack && y.DoorCells.Count > 0)
            {
                var doors = site.Doors.FindAll(d => y.DoorCells.Contains(y.CellOf(d.At + d.Out * (Res / 2f))));
                var d = doors.Count > 0 ? doors[rng.Next(doors.Count)] : default;
                var along = new Vector2(-d.Out.y, d.Out.x);
                foreach (float s in doors.Count > 0 ? new[] { 1f, -1f } : new float[0])
                {
                    var at = d.At + d.Out * 0.9f + along * s * (d.Width / 2f + 0.5f + 0.25f + 1.25f);
                    var foot = Footprint(at, along, 2.5f, 0.8f);
                    if (!y.Free(foot)) continue;
                    c.Props.Add(new CityProp(CityPropKind.BikeRack, At3(at, Top(y, at)), FlatMath.Yaw(d.Out), Vector3.one));
                    Thing(y, c, foot, CityPlan.WalkTop, 0.8f);
                    break;
                }
            }
        }
    }
}
