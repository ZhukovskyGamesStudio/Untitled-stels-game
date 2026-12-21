using System.IO;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Pictures of floor plans for the people (and agents) working on the generator: <c>Tools/dev.sh plans</c> writes
    /// Logs/plans/plan_&lt;seed&gt;_&lt;house&gt;.png — all floors side by side: rooms coloured by type (darker when dark),
    /// pockets grey, atrium voids dark blue, walls black, railings blue, doors green, open passages light, vents orange,
    /// slots violet, stairs yellow, furniture as dots, robots red, the hatch white.
    /// PLANZONES=1 draws the danger zones alone: rooms coloured by zone (<see cref="ZoneColor"/>), corridors paler, walls
    /// with their doorways as gaps, the stairs dark with white treads and an arrow on each floor (green up, red down), the entry and exit hatches labelled IN and OUT, the
    /// terminals labelled by kind (C cameras, H hacking, M map, D the storage room's doors) — no furniture, robots or vents.
    /// </summary>
    [Explicit("writes pictures: Tools/dev.sh plans"), Category("Report")]
    public class PlanPictures
    {
        const int Px = 8; // pixels per metre

        [Test]
        public void WritePlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            // PLANS="seed:house,seed:house" picks the houses (Tools/dev.sh plans passes it through)
            var wanted = System.Environment.GetEnvironmentVariable("PLANS");
            var list = new System.Collections.Generic.List<(int seed, int house)>();
            if (!string.IsNullOrEmpty(wanted))
                foreach (var s in wanted.Split(','))
                {
                    var p = s.Split(':');
                    list.Add((int.Parse(p[0]), p.Length > 1 ? int.Parse(p[1]) : 3));
                }
            else
            {
                int[] seeds = { 1, 7, 42, 1337, 99991, 2024, 555, 31337 };
                for (int i = 0; i < seeds.Length; i++) list.Add((seeds[i], i % 6));
            }
            // PLANCONFIG=RoomsTest draws the houses of that level config (Data/Config/<name>/Level.asset), else the game's
            var config = System.Environment.GetEnvironmentVariable("PLANCONFIG");
            var level = string.IsNullOrEmpty(config) ? null
                : UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Configs.LevelConfig>($"Assets/_Game/Data/Config/{config}/Level.asset");
            foreach (var (seed, house) in list)
                File.WriteAllBytes(Path.Combine(dir, $"plan_{seed}_{house}.png"),
                    Draw(LevelGenerator.Generate(seed, house, level != null ? level.Building : null, level != null ? level.Security : null, 1, null)));
        }

        /// <summary>Logs/plans/garage_&lt;seed&gt;_&lt;house&gt;.png — the first auto repair shops of the seeds.</summary>
        [Test, Explicit("writes pictures")]
        public void WriteGaragePlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            int n = 0;
            for (int seed = 1; n < 4 && seed < 400; seed++)
            {
                int house = 1 + seed % 4;
                if (HouseKinds.Of(seed, house) != HouseKind.Garage) continue;
                File.WriteAllBytes(Path.Combine(dir, $"garage_{seed}_{house}.png"), Draw(LevelGenerator.Generate(seed, house, null, null, 1, null)));
                n++;
            }
        }

        /// <summary>
        /// Logs/plans/hospital_&lt;seed&gt;_&lt;house&gt;.png — the first hospitals of the seeds; and hospital_…_units.png, the rooms
        /// coloured by their department (<see cref="UnitColor"/>), the corridors by their band, the signs (black: a bar and a tick towards the reader), the floor numbers (magenta), each floor's landmark (a café brown, a waiting hall gold, the light court green).
        /// </summary>
        [Test, Explicit("writes pictures")]
        public void WriteHospitalPlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            int n = 0;
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("PLANCOUNT"), out int count)) count = 4; // PLANCOUNT=8: more of them
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("PLANFROM"), out int from)) from = 1; // PLANFROM=100: other seeds
            for (int seed = from; n < count && seed < from + 2000; seed++)
            {
                int house = 1 + seed % 4;
                if (HouseKinds.Of(seed, house) != HouseKind.Hospital) continue;
                var l = LevelGenerator.Generate(seed, house, null, null, 1, null);
                File.WriteAllBytes(Path.Combine(dir, $"hospital_{seed}_{house}.png"), Draw(l));
                File.WriteAllBytes(Path.Combine(dir, $"hospital_{seed}_{house}_units.png"), Draw(l, true));
                n++;
            }
        }

        /// <summary>
        /// Logs/plans/building_&lt;seed&gt;.png — the first hospitals' buildings laid out from their brief (<see cref="HospitalBuilding"/>;
        /// Docs/ProgramFirstGenerator.md, stage 3), the floors side by side from the ground floor, the street at the bottom:
        /// rooms in their department's colour (<see cref="UnitColor"/>) with a strip of their type's (<see cref="TypeColor"/>)
        /// along the corridor, filler rooms paler, a core department's rooms framed red, a dead room struck through, the lobby
        /// pale yellow, stairs and lifts dark, the corridors white, niches grey, the court green; the doors to the street as dots
        /// (the main one green, the emergency one red, the back one blue). PLANCOUNT and PLANFROM as for <see cref="WriteHospitalPlans"/>.
        /// </summary>
        [Test, Explicit("writes pictures")]
        public void WriteHospitalBuildings()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("PLANCOUNT"), out int count)) count = 4;
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("PLANFROM"), out int from)) from = 1;
            for (int seed = from; seed < from + count; seed++)
                File.WriteAllBytes(Path.Combine(dir, $"building_{seed}.png"), Draw(HospitalBuilding.Plan(HospitalBrief.Of(seed))));
        }

        /// <summary>A hospital's building, its floors side by side (<see cref="WriteHospitalBuildings"/>).</summary>
        static byte[] Draw(BuildingPlan plan)
        {
            const int P = Px / 2; // pixels per plan cell (half a metre)
            int fw = (plan.NX + 4) * P, width = fw * plan.Floors.Count, height = (plan.NZ + 4) * P;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var px = new Color[width * height];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            void Box(int x0, int y0, int x1, int y1, Color c)
            {
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(height, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(width, x1); x++) px[y * width + x] = c;
            }
            void Frame(int x0, int y0, int x1, int y1, Color c, int t)
            {
                Box(x0, y0, x1, y0 + t, c);
                Box(x0, y1 - t, x1, y1, c);
                Box(x0, y0, x0 + t, y1, c);
                Box(x1 - t, y0, x1, y1, c);
            }
            for (int f = 0; f < plan.Floors.Count; f++)
            {
                int ox = f * fw + 2 * P, oy = 2 * P;
                foreach (var sp in plan.Floor(f))
                {
                    int x0 = ox + sp.Rect.xMin * P, x1 = ox + sp.Rect.xMax * P, y0 = oy + sp.Rect.yMin * P, y1 = oy + sp.Rect.yMax * P;
                    var c = sp.Kind switch
                    {
                        WingSpaceKind.Room => UnitColor(sp.Department.Unit),
                        WingSpaceKind.Filler => Color.Lerp(UnitColor(sp.Department.Unit), Color.white, 0.55f),
                        WingSpaceKind.Lobby => new Color(0.98f, 0.94f, 0.75f),
                        WingSpaceKind.Stairs => new Color(0.25f, 0.25f, 0.32f),
                        WingSpaceKind.Lift => new Color(0.4f, 0.4f, 0.5f),
                        WingSpaceKind.Corridor => Color.white,
                        WingSpaceKind.Court => new Color(0.45f, 0.75f, 0.4f),
                        WingSpaceKind.Terrace => new Color(0.77f, 0.84f, 0.73f),
                        _ => new Color(0.8f, 0.8f, 0.8f),
                    };
                    Box(x0, y0, x1, y1, c);
                    if (sp.Kind == WingSpaceKind.Room)
                    {
                        // the type's strip along the corridor
                        var wing = plan.Wings[sp.Wing];
                        var toCorridor = sp.Side == 0 ? wing.Across : -wing.Across;
                        if (toCorridor.y > 0) Box(x0, y1 - P, x1, y1, TypeColor(sp.Room.Type));
                        else if (toCorridor.y < 0) Box(x0, y0, x1, y0 + P, TypeColor(sp.Room.Type));
                        else if (toCorridor.x > 0) Box(x1 - P, y0, x1, y1, TypeColor(sp.Room.Type));
                        else Box(x0, y0, x0 + P, y1, TypeColor(sp.Room.Type));
                        if (sp.Department.Core) Frame(x0 + 2, y0 + 2, x1 - 2, y1 - 2, new Color(0.85f, 0.15f, 0.1f), 2);
                        if (sp.Room.Dead)
                            for (int i = 0; i < 200; i++)
                            {
                                float t = i / 199f;
                                int x = Mathf.RoundToInt(Mathf.Lerp(x0, x1, t)), y = Mathf.RoundToInt(Mathf.Lerp(y0, y1, t));
                                Box(x, y, x + 2, y + 2, Color.black);
                            }
                    }
                    if (sp.Kind != WingSpaceKind.Corridor) Frame(x0, y0, x1, y1, Color.black, 1);
                }
                if (f == 0)
                    foreach (var d in plan.Doors)
                    {
                        int cx = ox + d.Cell.x * P + P / 2 + d.Out.x * P, cy = oy + d.Cell.y * P + P / 2 + d.Out.y * P;
                        var c = d.Kind == StreetDoor.Main ? new Color(0.1f, 0.6f, 0.1f) : d.Kind == StreetDoor.Emergency ? new Color(0.9f, 0.1f, 0.1f) : new Color(0.1f, 0.2f, 0.9f);
                        Box(cx - 4, cy - 4, cx + 4, cy + 4, c);
                    }
            }
            tex.SetPixels(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }

        /// <summary>Logs/plans/station_&lt;seed&gt;_&lt;house&gt;.png — the first abandoned stations of the seeds.</summary>
        [Test, Explicit("writes pictures")]
        public void WriteStationPlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            int n = 0;
            for (int seed = 1; n < 4 && seed < 1000; seed++)
            {
                int house = 3 + seed % 3;
                if (HouseKinds.Of(seed, house) != HouseKind.Abandoned) continue;
                File.WriteAllBytes(Path.Combine(dir, $"station_{seed}_{house}.png"), Draw(LevelGenerator.Generate(seed, house, null, null, 1, null)));
                n++;
            }
        }

        /// <summary>Logs/plans/apartments_&lt;seed&gt;_&lt;house&gt;.png — the first apartment blocks of the seeds.</summary>
        [Test, Explicit("writes pictures")]
        public void WriteApartmentPlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            int n = 0;
            for (int seed = 1; n < 4 && seed < 400; seed++)
            {
                int house = seed % 5;
                if (HouseKinds.Of(seed, house) != HouseKind.Apartments) continue;
                File.WriteAllBytes(Path.Combine(dir, $"apartments_{seed}_{house}.png"), Draw(LevelGenerator.Generate(seed, house, null, null, 1, null)));
                n++;
            }
        }

        /// <summary>
        /// Logs/plans/&lt;kind&gt;_&lt;seed&gt;_&lt;house&gt;.png — houses of each kind side by side, to see that the kinds are laid out
        /// differently: PLANKINDS=Office,Business picks the kinds (all of them by default), PLANCOUNT how many of each (3).
        /// The game's own level settings.
        /// </summary>
        [Test, Explicit("writes pictures")]
        public void WriteKindPlans()
        {
            string dir = Path.Combine(Application.dataPath, "..", "Logs", "plans");
            Directory.CreateDirectory(dir);
            var config = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Configs.LevelConfig>("Assets/_Game/Data/Config/Level.asset");
            if (!int.TryParse(System.Environment.GetEnvironmentVariable("PLANCOUNT"), out int count)) count = 3;
            var only = System.Environment.GetEnvironmentVariable("PLANKINDS");
            foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
            {
                if (kind == HouseKind.TestRooms || !string.IsNullOrEmpty(only) && System.Array.IndexOf(only.Split(','), kind.ToString()) < 0) continue;
                for (int n = 0; n < count; n++)
                {
                    int house = 1 + n % 3, seed = HouseKinds.SeedOf(kind, house, 900 + 37 * n);
                    var l = LevelGenerator.Generate(seed, house, config != null ? config.Building : null, config != null ? config.Security : null, 1, null);
                    File.WriteAllBytes(Path.Combine(dir, $"{kind.ToString().ToLowerInvariant()}_{seed}_{house}.png"), Draw(l));
                }
            }
        }

        static Color TypeColor(RoomType t) => t switch
        {
            RoomType.FlatHall => new Color(0.85f, 0.8f, 0.7f),
            RoomType.Living => new Color(0.95f, 0.7f, 0.5f),
            RoomType.Bedroom => new Color(0.75f, 0.6f, 0.9f),
            RoomType.Bathroom => new Color(0.55f, 0.85f, 0.95f),
            RoomType.Lobby => new Color(0.55f, 0.85f, 0.6f),
            RoomType.OpenSpace => new Color(0.6f, 0.75f, 0.95f),
            RoomType.Office => new Color(0.75f, 0.7f, 0.95f),
            RoomType.Meeting => new Color(0.95f, 0.75f, 0.55f),
            RoomType.Kitchen => new Color(0.95f, 0.9f, 0.55f),
            RoomType.Server => new Color(0.5f, 0.8f, 0.85f),
            RoomType.Storage => new Color(0.8f, 0.7f, 0.55f),
            RoomType.Restroom => new Color(0.75f, 0.9f, 0.95f),
            RoomType.Lounge => new Color(0.95f, 0.65f, 0.75f),
            RoomType.Corridor => new Color(0.9f, 0.9f, 0.88f),
            RoomType.Workshop => new Color(0.6f, 0.62f, 0.66f),
            RoomType.PaintBooth => new Color(0.95f, 0.45f, 0.4f),
            RoomType.Utility => new Color(0.4f, 0.45f, 0.5f),
            RoomType.Ward => new Color(0.7f, 0.85f, 0.95f),
            RoomType.NurseStation => new Color(0.95f, 0.85f, 0.3f),
            RoomType.Operating => new Color(0.4f, 0.8f, 0.6f),
            RoomType.Imaging => new Color(0.65f, 0.5f, 0.85f),
            RoomType.Morgue => new Color(0.55f, 0.7f, 0.8f),
            RoomType.Pharmacy => new Color(0.6f, 0.85f, 0.6f),
            RoomType.Archive => new Color(0.75f, 0.65f, 0.5f),
            RoomType.IntensiveCare => new Color(0.95f, 0.55f, 0.55f),
            RoomType.Infirmary => new Color(0.9f, 0.6f, 0.6f),
            RoomType.CleanUtility => new Color(0.45f, 0.75f, 0.45f),
            RoomType.DirtyUtility => new Color(0.6f, 0.45f, 0.3f),
            RoomType.Prison => new Color(0.45f, 0.45f, 0.5f),
            _ => new Color(0.85f, 0.85f, 0.7f),
        };

        /// <summary>A hospital's departments in the unit pictures: the clinics green, diagnostics violet, services brown, emergency red, wards blue, intensive care pink, theatres teal, labs yellow, administration grey.</summary>
        static Color UnitColor(HospitalUnit u) => u switch
        {
            HospitalUnit.Outpatients => new Color(0.55f, 0.85f, 0.5f),
            HospitalUnit.Diagnostics => new Color(0.65f, 0.5f, 0.85f),
            HospitalUnit.Services => new Color(0.7f, 0.55f, 0.4f),
            HospitalUnit.Emergency => new Color(0.9f, 0.3f, 0.28f),
            HospitalUnit.Ward => new Color(0.5f, 0.7f, 0.95f),
            HospitalUnit.IntensiveCare => new Color(0.95f, 0.6f, 0.75f),
            HospitalUnit.Theatres => new Color(0.3f, 0.75f, 0.7f),
            HospitalUnit.Labs => new Color(0.95f, 0.85f, 0.35f),
            HospitalUnit.Admin => new Color(0.6f, 0.6f, 0.6f),
            _ => new Color(0.9f, 0.9f, 0.88f),
        };

        /// <summary>Danger zone colours of the zone pictures: living green, workshop yellow, core red, dead grey (flooded: blue-grey).</summary>
        static Color ZoneColor(LevelLayout l, int room) => l.ZoneOf(room) switch
        {
            DangerZone.Green => new Color(0.55f, 0.85f, 0.5f),
            DangerZone.Yellow => new Color(0.98f, 0.82f, 0.3f),
            DangerZone.Red => new Color(0.9f, 0.3f, 0.28f),
            _ => l.IsFlooded(room) ? new Color(0.45f, 0.6f, 0.78f) : new Color(0.5f, 0.47f, 0.55f),
        };

        /// <summary>The letters of the zone pictures' labels, 3×5, top row first.</summary>
        static string[] Glyph(char ch) => ch switch
        {
            'I' => new[] { "###", ".#.", ".#.", ".#.", "###" },
            'N' => new[] { "#.#", "###", "###", "###", "#.#" },
            'O' => new[] { "###", "#.#", "#.#", "#.#", "###" },
            'U' => new[] { "#.#", "#.#", "#.#", "#.#", "###" },
            'T' => new[] { "###", ".#.", ".#.", ".#.", ".#." },
            'C' => new[] { "###", "#..", "#..", "#..", "###" },
            'H' => new[] { "#.#", "#.#", "###", "#.#", "#.#" },
            'M' => new[] { "#.#", "###", "###", "#.#", "#.#" },
            'D' => new[] { "##.", "#.#", "#.#", "#.#", "##." },
            'G' => new[] { "###", "#..", "#.#", "#.#", "###" },
            'J' => new[] { "..#", "..#", "..#", "#.#", "###" },
            'A' => new[] { "###", "#.#", "###", "#.#", "#.#" },
            'L' => new[] { "#..", "#..", "#..", "#..", "###" },
            'X' => new[] { "#.#", "#.#", ".#.", "#.#", "#.#" },
            '^' => new[] { ".#.", "###", "#.#", ".#.", ".#." },
            'v' => new[] { ".#.", ".#.", "#.#", "###", ".#." },
            _ => new[] { "...", "...", "...", "...", "..." },
        };

        public static byte[] Draw(LevelLayout l) => Draw(l, false);

        /// <summary>The plan picture; <c>units</c>: a hospital's rooms coloured by their department, not their type.</summary>
        public static byte[] Draw(LevelLayout l, bool units)
        {
            var plan = l.Plan;
            bool zones = System.Environment.GetEnvironmentVariable("PLANZONES") == "1";
            int fw = Mathf.CeilToInt(plan.SizeX * Px) + 2 * Px, fh = Mathf.CeilToInt(plan.SizeZ * Px) + 2 * Px;
            var tex = new Texture2D(fw * plan.Floors, fh, TextureFormat.RGB24, false);
            var px = new Color[tex.width * tex.height];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            void Put(int f, float x, float z, Color c)
            {
                int ix = f * fw + Px + Mathf.FloorToInt(x * Px), iy = Px + Mathf.FloorToInt(z * Px);
                if (ix < f * fw || ix >= (f + 1) * fw || iy < 0 || iy >= fh) return;
                px[iy * tex.width + ix] = c;
            }
            void Line(int f, Vector2 a, Vector2 b, Color c, float width)
            {
                float len = (b - a).magnitude;
                int steps = Mathf.Max(1, Mathf.CeilToInt(len * Px * 2));
                var n = len > 0 ? new Vector2(-(b - a).y, (b - a).x) / len : Vector2.zero;
                for (int s = 0; s <= steps; s++)
                {
                    var p = Vector2.Lerp(a, b, s / (float)steps);
                    for (float k = -width / 2f; k <= width / 2f; k += 0.5f / Px) Put(f, p.x + n.x * k, p.y + n.y * k, c);
                }
            }
            var ways = units ? Wayfinding.Of(l) : null;
            for (int f = 0; f < plan.Floors; f++)
                for (int x = 0; x < plan.NX; x++)
                    for (int z = 0; z < plan.NZ; z++)
                    {
                        var k = plan.KindAt(f, x, z);
                        Color c;
                        if (k == CellKind.Room)
                        {
                            var r = plan.Rooms[plan.IdAt(f, x, z)];
                            c = TypeColor(r.Type) * (r.Dark ? 0.6f : 1f);
                            if (units) c = r.Unit == HospitalUnit.None ? TypeColor(r.Type) : UnitColor(r.Unit);
                            // a floor's landmark: the café warm brown, the waiting hall gold, the light court's garden green
                            if (units && r.Landmark != Landmark.None)
                                c = r.Landmark switch { Landmark.Cafe => new Color(0.75f, 0.45f, 0.2f), Landmark.Court => new Color(0.3f, 0.75f, 0.3f), _ => new Color(1f, 0.78f, 0.2f) };
                            // a corridor: the colour of its band (paler than the department's rooms)
                            var band = ways != null && r.Type == RoomType.Corridor ? ways.UnitAt(f, HousePlan.CellCenter(x, z)) : HospitalUnit.None;
                            if (band != HospitalUnit.None) c = Color.Lerp(UnitColor(band), Color.white, 0.55f);
                            if (zones)
                            {
                                c = ZoneColor(l, r.Id);
                                if (r.Type == RoomType.Corridor) c = Color.Lerp(c, Color.white, 0.45f);
                            }
                        }
                        else if (k == CellKind.Pocket) c = new Color(0.55f, 0.55f, 0.55f);
                        else if (k == CellKind.Void) c = ((x + z) % 4 < 2) ? new Color(0.15f, 0.2f, 0.4f) : new Color(0.25f, 0.3f, 0.55f);
                        else continue;
                        for (int i = 0; i < Px / 2; i++)
                            for (int j = 0; j < Px / 2; j++) Put(f, x * HousePlan.Res + (i + 0.5f) / Px, z * HousePlan.Res + (j + 0.5f) / Px, c);
                    }
            for (int i = 0; i < plan.Walls.Count; i++)
            {
                var w = plan.Walls[i];
                Line(w.Floor, w.A, w.B, w.Railing ? new Color(0.2f, 0.4f, 1f) : Color.black, w.Exterior ? 0.4f : 0.22f);
                foreach (var o in plan.OpeningsOf(i))
                {
                    var color = o.Kind switch
                    {
                        EdgeType.Door => new Color(0.1f, 0.75f, 0.2f),
                        EdgeType.Open => new Color(0.95f, 0.95f, 0.8f),
                        EdgeType.Vent => new Color(1f, 0.55f, 0.1f),
                        _ => new Color(0.6f, 0.2f, 0.9f),
                    };
                    if (zones)
                    {
                        // (the zone picture: a way through is a gap — an open passage the whole wall; a vent or an inner window is not a way)
                        if (o.Kind is EdgeType.Vent or EdgeType.InnerWindow) continue;
                        color = new Color(0.97f, 0.97f, 0.97f);
                    }
                    float half = o.Kind == EdgeType.Open ? w.Length / 2f : LevelMetrics.ClearWidth(o.Width) / 2f;
                    Line(w.Floor, w.At(Mathf.Max(0f, o.At - half)), w.At(Mathf.Min(w.Length, o.At + half)), color, 0.5f);
                }
            }
            if (ways != null)
            {
                // a hanging sign: a black bar across its lane, a tick towards whoever reads it; a floor number: a magenta square
                foreach (var p in ways.Posts)
                {
                    var at = new Vector2(p.Position.x, p.Position.z);
                    var face = new Vector2(p.Facing.x, p.Facing.z);
                    var across = new Vector2(-face.y, face.x) * Wayfinding.PostHalfWidth;
                    Line(p.Floor, at - across, at + across, Color.black, 0.3f);
                    Line(p.Floor, at, at + face * 0.7f, Color.black, 0.2f);
                }
                foreach (var q in ways.Plates)
                {
                    var at = new Vector2(q.Position.x, q.Position.z);
                    Line(q.Floor, at - new Vector2(0.35f, 0f), at + new Vector2(0.35f, 0f), new Color(0.9f, 0.1f, 0.8f), 0.7f);
                }
            }
            foreach (var s in l.Stairs)
            {
                if (zones) break;
                var a = StairHoles.StairArea(s, 0f);
                foreach (int f in new[] { s.Floor, s.Floor + 1 })
                {
                    var c = f == s.Floor ? new Color(0.95f, 0.75f, 0.1f) : new Color(0.85f, 0.55f, 0.1f);
                    Line(f, new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMin), c, 0.25f);
                    Line(f, new Vector2(a.xMax, a.yMin), new Vector2(a.xMax, a.yMax), c, 0.25f);
                    Line(f, new Vector2(a.xMax, a.yMax), new Vector2(a.xMin, a.yMax), c, 0.25f);
                    Line(f, new Vector2(a.xMin, a.yMax), new Vector2(a.xMin, a.yMin), c, 0.25f);
                    Line(f, new Vector2(a.xMin, a.yMin), new Vector2(a.xMax, a.yMax), c, 0.15f);
                }
            }
            if (zones)
            {
                // the stairs: dark, with white treads across their long side, on both floors they join
                foreach (var s in l.Stairs)
                {
                    var a = StairHoles.StairArea(s, 0f);
                    bool alongX = a.width >= a.height;
                    foreach (int f in new[] { s.Floor, s.Floor + 1 })
                    {
                        for (float x = a.xMin; x <= a.xMax; x += 0.5f / Px)
                            for (float z = a.yMin; z <= a.yMax; z += 0.5f / Px) Put(f, x, z, new Color(0.18f, 0.18f, 0.3f));
                        for (float t = 0.5f; t < (alongX ? a.width : a.height); t += 0.6f)
                            if (alongX) Line(f, new Vector2(a.xMin + t, a.yMin + 0.15f), new Vector2(a.xMin + t, a.yMax - 0.15f), Color.white, 0.12f);
                            else Line(f, new Vector2(a.xMin + 0.15f, a.yMin + t), new Vector2(a.xMax - 0.15f, a.yMin + t), Color.white, 0.12f);
                    }
                }
                // which way each flight goes from this floor; two flights over one another share their place side by side
                foreach (var s in l.Stairs)
                {
                    var c = StairHoles.StairArea(s, 0f).center;
                    bool Shared(int other) => l.Stairs.Exists(o => o.Floor == other && StairHoles.StairArea(o, 0f).Contains(c));
                    Label(new Vector3(c.x - (Shared(s.Floor - 1) ? 1f : 0f), LevelLayout.FloorY(s.Floor), c.y), "^", new Color(0.1f, 0.6f, 0.15f));
                    Label(new Vector3(c.x + (Shared(s.Floor + 1) ? 1f : 0f), LevelLayout.FloorY(s.Floor + 1), c.y), "v", new Color(0.8f, 0.1f, 0.1f));
                }
                // the charging rooms (CHG) and the prison (JAIL) at their middles; an overload terminal (X) with a line to the room it burns
                var charge = new Color(0.75f, 0.35f, 0.05f);
                foreach (int room in l.ChargingRooms) Label(l.Plan.Rooms[room].Center, "CHG", charge);
                if (l.PrisonRoom >= 0) Label(l.Plan.Rooms[l.PrisonRoom].Center, "JAIL", new Color(0.2f, 0.2f, 0.2f));
                foreach (var (prop, room) in l.OverloadRooms)
                {
                    var a = l.Props[prop].Position;
                    var b = l.Plan.Rooms[room].Center;
                    if (LevelLayout.FloorOf(a.y) == LevelLayout.FloorOf(b.y))
                        Line(LevelLayout.FloorOf(a.y), new Vector2(a.x, a.z), new Vector2(b.x, b.z), charge, 0.12f);
                }
                foreach (var (prop, kind) in l.Terminals)
                    Label(l.Props[prop].Position, kind switch
                    {
                        TerminalKind.Cameras => "C", TerminalKind.Hacking => "H", TerminalKind.Map => "M", TerminalKind.Overload => "X", _ => "D",
                    }, kind == TerminalKind.Overload ? charge : new Color(0.45f, 0.1f, 0.55f));
                Label(l.HatchPosition, "IN", new Color(0.1f, 0.55f, 0.15f));
                Label(l.ExitHatchPosition, "OUT", new Color(0.1f, 0.25f, 0.7f));
            }
            // a word on a white plate with a coloured frame, at a point of the house (3×5 letters, 0.3 m a dot)
            void Label(Vector3 at, string word, Color c)
            {
                const float dot = 0.3f;
                int f = LevelLayout.FloorOf(at.y);
                float w = word.Length * 4 * dot + dot, h = 7 * dot;
                var o = new Vector2(at.x - w / 2f, at.z - h / 2f);
                for (float x = -0.25f; x <= w + 0.25f; x += 0.5f / Px)
                    for (float z = -0.25f; z <= h + 0.25f; z += 0.5f / Px)
                        Put(f, o.x + x, o.y + z, x < 0f || z < 0f || x > w || z > h ? c : Color.white);
                for (int k = 0; k < word.Length; k++)
                {
                    var g = Glyph(word[k]);
                    for (int row = 0; row < 5; row++)
                        for (int col = 0; col < 3; col++)
                            if (g[row][col] == '#')
                                for (float x = 0f; x < dot; x += 0.5f / Px)
                                    for (float z = 0f; z < dot; z += 0.5f / Px)
                                        Put(f, o.x + dot + (k * 4 + col) * dot + x, o.y + (5 - row) * dot + z, c);
                }
            }
            foreach (var p in l.Props)
            {
                if (zones) break;
                int f = LevelLayout.FloorOf(p.Position.y);
                var c = p.Kind == PropKind.Hatch ? Color.white : new Color(0.25f, 0.25f, 0.3f);
                for (float dx = -0.25f; dx <= 0.25f; dx += 0.12f)
                    for (float dz = -0.25f; dz <= 0.25f; dz += 0.12f) Put(f, p.Position.x + dx, p.Position.z + dz, c);
            }
            if (!zones)
                foreach (var r in l.RobotSpawns)
                    for (float dx = -0.4f; dx <= 0.4f; dx += 0.12f)
                        for (float dz = -0.4f; dz <= 0.4f; dz += 0.12f) Put(r.Floor, r.Position.x + dx, r.Position.z + dz, new Color(0.9f, 0.1f, 0.1f));
            tex.SetPixels(px);
            tex.Apply();
            var png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            return png;
        }
    }
}
