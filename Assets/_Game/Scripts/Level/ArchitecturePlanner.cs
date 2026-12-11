using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>Pieces of the style architecture kit (Art/Models/StyleKit, prefabs in <see cref="StyleKit"/>). Append only.</summary>
    public enum DecorKind
    {
        Baseboard, Crown, Rail, Wainscot, Pipes, PipeClamp, Strip, Pilaster, Casing, Arch, Beam, IBeam, Coffer, Tray, TrayHanger,
        FloorFinish, WallFinish, CeilingFinish,
        /// <summary>Decals: a quad with one of the style's decay / poster materials (<see cref="DecorPiece.Variant"/>).</summary>
        FloorDecal, WallDecal, Poster,
        /// <summary>Where the pipes along a wall turn up into the ceiling (before a lamp or a panel over a door).</summary>
        PipeBend,
        /// <summary>Something hung on a wall for the look of it: <see cref="DecorPiece.Variant"/> is its <see cref="WallThing"/> (<see cref="StyleKit.Things"/>).</summary>
        WallThing,
    }

    /// <summary>One piece to place: a kit prefab (or a finish quad) and its transform; finishes carry their size in metres.</summary>
    public struct DecorPiece
    {
        public DecorKind Kind;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
        /// <summary>Finish quads: size (x, y) and the world offset of their corner (z, w) in metres, for texture tiling.</summary>
        public Vector4 Surface;
        /// <summary>Decals: which material of the style's list.</summary>
        public int Variant;
        /// <summary>A finish of the bank vault: its steel cladding and floor plate (<see cref="StyleKit.VaultWall"/>), whatever the style.</summary>
        public bool Vault;
        /// <summary>A floor finish that is a door's threshold strip (<see cref="StyleKit.Threshold"/>).</summary>
        public bool Threshold;
        /// <summary>A decal of a dead room's ruin (<see cref="StyleKit.RuinFloor"/>, <see cref="StyleKit.RuinWall"/>), whatever the style.</summary>
        public bool Ruin;
        /// <summary>A floor finish that is standing water over a flooded dead room (<see cref="StyleKit.Flood"/>).</summary>
        public bool Flood;
        // (Variant of a wall finish: 0 the style's wall, 1 + 2k the k-th room look's wall, 2 + 2k its lower band; of a ceiling
        // finish: 0 the style's, k + 1 the k-th room look's ceiling)

        public bool IsQuad => Kind is DecorKind.FloorFinish or DecorKind.WallFinish or DecorKind.CeilingFinish or
                              DecorKind.FloorDecal or DecorKind.WallDecal or DecorKind.Poster;
    }

    /// <summary>
    /// Lays the architecture of a visual style onto the house (pure, unit tested): trims along every wall face, panels,
    /// pipes and light strips around windows and openings, frames at doorways, beams under the ceilings that avoid the
    /// lamps and the stair holes, finish quads on floors and walls with windows cut out.
    /// </summary>
    public static class ArchitecturePlanner
    {
        const float T = LevelMetrics.WallThickness;
        /// <summary>Window holes in the finishes and the strips (the frame overhangs the opening by 6 cm).</summary>
        const float WindowHalfWidth = LevelMetrics.WindowWidth / 2f + 0.08f;
        const float WindowBottom = LevelMetrics.WindowCenterY - LevelMetrics.WindowHeight / 2f - 0.08f;
        const float WindowTop = LevelMetrics.WindowCenterY + LevelMetrics.WindowHeight / 2f + 0.08f;
        /// <summary>Ceiling lamps hang at ±2.5 m along x of a cell centre (see <see cref="RoomLighting.LampOffset"/>).</summary>

        public static List<DecorPiece> Plan(LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            var list = new List<DecorPiece>();
            if (shell == null || g == null) return list;
            var switches = layout != null ? UtilityPlan.SwitchSpots(layout, shell) : null;
            foreach (var face in shell.Walls)
                if (InVault(face, layout)) PlanVaultFace(list, face);
                else PlanFace(list, face, shell, g, LookOf(face, layout, g), switches);
            PlanPosts(list, shell, g, layout);
            foreach (var o in shell.Openings) PlanOpening(list, o, g, layout);
            if (g.Wall != null || (g.RoomLooks != null && g.RoomLooks.Length > 0))
                foreach (var o in shell.Openings) PlanReveals(list, o, g, layout);
            if (g.Ceiling != CeilingKind.None && layout != null) PlanCeilings(list, layout, g.Ceiling, g);
            if (g.CeilingFinish != null && layout != null) PlanCeilingFinish(list, shell, layout);
            if (layout != null) PlanRoomCeilings(list, shell, layout, g);
            if (layout != null) PlanThresholds(list, shell, layout, g);
            if (layout != null && g.ThingChance > 0f) PlanThings(list, shell, layout, g);
            // (rooms with a floor of their own get it even where the style keeps the bare slab: the shop's epoxy, Data/Styles/Houses/Garage)
            if (layout != null && (layout.VaultRoom >= 0 || g.RoomFloors != null && g.RoomFloors.Length > 0)) PlanFloors(list, shell, layout, g);
            else if (g.Floor != null)
                foreach (var r in shell.Floors)
                {
                    var size = r.Max - r.Min;
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.FloorFinish,
                        Position = new Vector3((r.Min.x + r.Max.x) / 2f, r.Y + 0.008f, (r.Min.y + r.Max.y) / 2f),
                        Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                        Scale = new Vector3(size.x, size.y, 1f),
                        Surface = new Vector4(size.x, size.y, r.Min.x, r.Min.y),
                    });
                }
            if (layout != null) PlanDecay(list, shell, layout, g);
            if (layout != null) PlanDead(list, shell, layout);
            return list;
        }

        /// <summary>
        /// The floor finish with rooms of their own (<see cref="StyleGeometry.RoomFloors"/>): every cell of the slabs
        /// takes the floor of the room on it (pockets and stair landings that of the style), merged into rectangles per
        /// floor material; <see cref="DecorPiece.Variant"/> = 0 the style's floor, k + 1 its k-th room floor.
        /// </summary>
        static void PlanFloors(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            const int vaultCell = -2;
            var plan = layout.Plan;
            for (int f = 0; f < layout.Floors; f++)
            {
                var slabs = new List<FloorRect>();
                foreach (var r in shell.Floors) if (r.Floor == f) slabs.Add(r);
                if (slabs.Count == 0) continue;
                float y = slabs[0].Y;
                var kind = new int[plan.NX, plan.NZ];
                var used = new HashSet<int>();
                for (int x = 0; x < plan.NX; x++)
                    for (int z = 0; z < plan.NZ; z++)
                    {
                        var c = HousePlan.CellCenter(x, z);
                        bool slab = false;
                        foreach (var r in slabs)
                            if (c.x > r.Min.x && c.x < r.Max.x && c.y > r.Min.y && c.y < r.Max.y) { slab = true; break; }
                        if (!slab) { kind[x, z] = -1; continue; }
                        // a pocket behind a slanted or round wall belongs to its room: the wall cuts its cells at an angle, and
                        // the half on the room's side must have the room's floor (the style's floor showed there as a saw edge)
                        int id = plan.KindAt(f, x, z) is CellKind.Room or CellKind.Pocket ? plan.IdAt(f, x, z) : -1;
                        int k = id >= 0 && id == layout.VaultRoom ? vaultCell
                            : id >= 0 && id < plan.Rooms.Count ? g.RoomFloorOf(plan.Rooms[id].Type, LookPick(plan.Rooms[id], layout)) + 1 : 0;
                        kind[x, z] = k;
                        used.Add(k);
                    }
                foreach (int k in used)
                {
                    if (k == 0 && g.Floor == null) continue; // the style keeps the bare slab
                    foreach (var cells in LevelBuilder.Rectangles(plan.NX, plan.NZ, (x, z) => kind[x, z] == k))
                    {
                        float x0 = cells.xMin * HousePlan.Res, x1 = cells.xMax * HousePlan.Res, z0 = cells.yMin * HousePlan.Res, z1 = cells.yMax * HousePlan.Res;
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorFinish, Variant = k == vaultCell ? 0 : k, Vault = k == vaultCell,
                            Position = new Vector3((x0 + x1) / 2f, y + 0.008f, (z0 + z1) / 2f),
                            Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(x1 - x0, z1 - z0, 1f),
                            Surface = new Vector4(x1 - x0, z1 - z0, x0, z0),
                        });
                    }
                }
            }
        }

        /// <summary>Which floor finish a room has in this style (−1 none, −2 the vault's plate, 0 the style's, k + 1 its k-th room floor).</summary>
        static int FloorKindOf(PlanRoom room, LevelLayout layout, StyleGeometry g)
        {
            if (room == null) return -1;
            if (room.Id == layout.VaultRoom) return -2;
            int k = g.RoomFloorOf(room.Type, LookPick(room, layout)) + 1;
            return k == 0 && g.Floor == null ? -1 : k;
        }

        /// <summary>Thickness of a threshold strip over the floor finish, metres (nearly flat, like a real one).</summary>
        public const float ThresholdLift = 0.014f;

        /// <summary>
        /// Threshold strips: where a doorway joins two rooms with different floors (carpet to tiles, parquet to rubber), a
        /// flat metal strip over the joint, the opening's width, across the wall and a few centimetres into each room.
        /// </summary>
        static void PlanThresholds(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            if (layout.Plan == null) return;
            foreach (var o in shell.Openings)
            {
                if (o.Vent || o.Squeeze || o.Exterior || o.Vault) continue;
                var n = new Vector3(-o.Along.z, 0f, o.Along.x);
                var a = layout.Plan.RoomAt(o.Center + n * 0.6f + Vector3.up * 0.5f);
                var b = layout.Plan.RoomAt(o.Center - n * 0.6f + Vector3.up * 0.5f);
                if (a == null || b == null || a == b || (FloorKindOf(a, layout, g) == FloorKindOf(b, layout, g) && !ZoneEdge(layout, a.Id, b.Id))) continue;
                float w = o.Width, d = T + 0.1f;
                var c = o.Center + Vector3.up * ThresholdLift;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.FloorFinish, Threshold = true,
                    Position = c, Rotation = Quaternion.LookRotation(Vector3.down, o.Along),
                    Scale = new Vector3(d, w, 1f), Surface = new Vector4(d, w, 0f, 0f),
                });
            }
        }

        /// <summary>
        /// The room a face looks into, or null: probed in front of its middle, then of its quarters, ever deeper (behind a
        /// slanted wall the cells next to it are the sealed pocket, not the room).
        /// </summary>
        static PlanRoom RoomOf(WallFace f, LevelLayout layout)
        {
            if (layout == null || layout.Plan == null) return null;
            if (f.Room >= 0 && f.Room < layout.Plan.Rooms.Count) return layout.Plan.Rooms[f.Room]; // (the builder knew it)
            foreach (float depth in new[] { 0.3f, 0.7f, 1.2f })
                foreach (float t in new[] { 0.5f, 0.25f, 0.75f })
                {
                    var room = layout.Plan.RoomAt(f.At(f.Length * t) + f.Normal * depth + Vector3.up * 0.5f);
                    if (room != null) return room;
                }
            return null;
        }

        /// <summary>The style's own look (<see cref="StyleGeometry.RoomLooks"/>) for the room a face looks into, or −1.</summary>
        static int LookOf(WallFace f, LevelLayout layout, StyleGeometry g)
        {
            if (g.RoomLooks == null || g.RoomLooks.Length == 0) return -1;
            var room = RoomOf(f, layout);
            return room != null ? g.RoomLookOf(room.Type, LookPick(room, layout)) : -1;
        }

        /// <summary>
        /// Which of a room type's several looks this very room wears (<see cref="StyleGeometry.RoomLookOf"/>): from the house seed —
        /// a hospital's pharmacy, intensive care and archive by what they are (<see cref="Furnisher.PharmacyLayoutOf"/>, <see cref="Furnisher.IcuLayoutOf"/>, <see cref="Furnisher.ArchiveLayoutOf"/>: their looks are listed in that order),
        /// its treatment rooms and reception by what the hospital is (<see cref="Furnisher.SpecialtyOf"/>: the general look, then the dental clinic's).
        /// </summary>
        public static int LookPick(PlanRoom room, LevelLayout layout)
        {
            if (layout == null || room == null) return 0;
            if (room.Type == RoomType.Pharmacy) return (int)Furnisher.PharmacyLayoutOf(layout.Seed, room.Id);
            if (room.Type == RoomType.IntensiveCare) return (int)Furnisher.IcuLayoutOf(layout.Seed, room);
            if (room.Type == RoomType.Archive) return (int)Furnisher.ArchiveLayoutOf(layout.Seed, room.Id);
            // (a hospital's treatment rooms and reception: the general look, or the dental clinic's — the eye clinic has none yet)
            if (room.Type is RoomType.Infirmary or RoomType.Lobby && layout.PlanKind == HouseKind.Hospital)
                return Furnisher.SpecialtyOf(layout.Seed) == HospitalSpecialty.Dental ? 1 : 0;
            return LevelRandom.Mix(layout.Seed, Salt.RoomLooks, room.Id) & 0x7FFFFFFF;
        }

        /// <summary>The look of a room type with a ceiling of its own, or −1.</summary>
        static int CeilingLookOf(PlanRoom room, StyleGeometry g, LevelLayout layout)
        {
            int k = g != null ? g.RoomLookOf(room.Type, LookPick(room, layout)) : -1;
            return k >= 0 && g.RoomLooks[k].Ceiling != null && room.Levels == 1 ? k : -1;
        }

        /// <summary>Ceilings of their own (<see cref="RoomLook.Ceiling"/>): a finish just under the style's, over the whole room.</summary>
        static void PlanRoomCeilings(List<DecorPiece> list, LevelShell shell, LevelLayout l, StyleGeometry g)
        {
            if (g.RoomLooks == null || g.RoomLooks.Length == 0) return;
            foreach (var room in l.Rooms)
            {
                int k = CeilingLookOf(room, g, l);
                if (k < 0) continue;
                float y = LevelLayout.FloorY(room.Floor + room.Levels - 1) + LevelMetrics.WallHeight - 0.014f; // (a hall's: on its top storey)
                // (round the duct grates' holes: a grate under a ceiling of tiles was a lid hanging from a ceiling with no way up)
                var holes = shell.HolesOver(room.Floor);
                foreach (var s in l.Stairs) if (s.Floor == room.Floor) holes.Add(PlanGenerator.HoleOf(s));
                // (and round the hammer's holes in the floor above it)
                foreach (var (hole, floor) in shell.FloorHoles) if (floor == room.Floor + room.Levels) holes.Add(hole);
                foreach (var whole in CeilingAreas(l, room))
                    foreach (var (a, b) in CutHoles(whole.min, whole.max, holes))
                    {
                        var r = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.CeilingFinish, Variant = k + 1,
                            Position = new Vector3(r.center.x, y, r.center.y),
                            Rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                            Scale = new Vector3(r.width, r.height, 1f),
                            Surface = new Vector4(r.width, r.height, r.xMin, r.yMin),
                        });
                    }
            }
        }

        /// <summary>
        /// The whole ceiling of a room as rectangles (pure): its cells and those of its pockets behind slanted and round
        /// walls — the wall cuts them at an angle, and the half on the room's side is its ceiling too. (The trays' rectangles,
        /// <see cref="CeilingRects"/>, leave the narrow parts and the pockets out: the style's plaster showed there.)
        /// </summary>
        public static List<Rect> CeilingAreas(LevelLayout l, PlanRoom room)
        {
            var plan = l.Plan;
            const int margin = 2;
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res) - margin, z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res) - margin;
            int nx = Mathf.RoundToInt(room.Bounds.width / HousePlan.Res) + 2 * margin, nz = Mathf.RoundToInt(room.Bounds.height / HousePlan.Res) + 2 * margin;
            bool Ours(int x, int z) => plan.KindAt(room.Floor, x0 + x, z0 + z) is CellKind.Room or CellKind.Pocket && plan.IdAt(room.Floor, x0 + x, z0 + z) == room.Id;
            var list = new List<Rect>();
            foreach (var r in LevelBuilder.Rectangles(nx, nz, Ours))
                list.Add(new Rect((x0 + r.x) * HousePlan.Res, (z0 + r.y) * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res));
            return list;
        }

        /// <summary>
        /// The walls' posts where no wall's finish covers them: the room's finish, its tiles, the skirting on the rest of each
        /// face (a pale bare strip stood at both ends of every angled wall).
        /// </summary>
        static void PlanPosts(List<DecorPiece> list, LevelShell shell, StyleGeometry g, LevelLayout layout)
        {
            if (layout == null || layout.Plan == null) return;
            var none = new List<(float, float)>();
            foreach (var post in shell.Posts)
            {
                var room = RoomOf(post, layout);
                if (room == null) continue;
                bool vault = room.Id == layout.VaultRoom;
                int k = vault ? -1 : g.RoomLooks != null && g.RoomLooks.Length > 0 ? g.RoomLookOf(room.Type, LookPick(room, layout)) : -1;
                foreach (var (a, b) in Around(0f, post.Length, Covered(post, shell)))
                {
                    if (vault) { PlanWallFinish(list, post, a, b, none, true); continue; }
                    var look = k >= 0 ? g.RoomLooks[k] : default;
                    bool tiled = k >= 0 && look.Lower != null;
                    if (g.Baseboard && !tiled)
                        list.Add(new DecorPiece { Kind = DecorKind.Baseboard, Position = post.At((a + b) / 2f), Rotation = Quaternion.LookRotation(post.Normal), Scale = new Vector3(b - a, 1f, 1f) });
                    int upper = k >= 0 && look.Wall != null ? 1 + 2 * k : g.Wall != null ? 0 : -1;
                    float split = tiled ? look.LowerHeight : 0f;
                    if (tiled) PlanWallFinish(list, post, a, b, none, false, 0f, Mathf.Min(post.Y1, split), 2 + 2 * k);
                    if (upper >= 0 && post.Y1 > split) PlanWallFinish(list, post, a, b, none, false, split, post.Y1, upper);
                }
            }
        }

        /// <summary>The stretches of a post's face that the walls in the same plane dress already (metres from its A).</summary>
        static List<(float, float)> Covered(WallFace post, LevelShell shell)
        {
            var spans = new List<(float, float)>();
            var dir = post.Along;
            foreach (var f in shell.Walls)
            {
                if (f.Floor != post.Floor || f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f) continue;
                if (Vector3.Dot(f.Normal, post.Normal) < 0.999f) continue;
                var d = new Vector3(f.A.x - post.A.x, 0f, f.A.z - post.A.z);
                if (Mathf.Abs(Vector3.Dot(d, post.Normal)) > 0.02f) continue; // another plane
                var (u0, u1) = Reach(f);
                var a = f.A + f.Along * u0 - post.A;
                var b = f.A + f.Along * u1 - post.A;
                float p = Vector3.Dot(a, dir), q = Vector3.Dot(b, dir);
                if (p > q) (p, q) = (q, p);
                if (q > -0.01f && p < post.Length + 0.01f) spans.Add((p, q));
            }
            return spans;
        }

        /// <summary>The face looks into the bank vault (<see cref="LevelLayout.VaultRoom"/>).</summary>
        static bool InVault(WallFace f, LevelLayout layout)
        {
            if (layout == null || layout.VaultRoom < 0 || layout.Plan == null) return false;
            return RoomOf(f, layout)?.Id == layout.VaultRoom;
        }

        /// <summary>
        /// A wall of the bank vault: steel cladding from floor to ceiling instead of the style's panels, trims and finish
        /// (real vaults are steel-lined boxes; the deposit boxes stand along them). No windows there.
        /// </summary>
        static void PlanVaultFace(List<DecorPiece> list, WallFace f)
        {
            float u0 = f.CornerA ? (f.StraightA ? -T / 2f : -T) : f.JointA ? -T / 2f : 0f;
            float u1 = f.Length + (f.CornerB ? (f.StraightB ? T / 2f : T) : f.JointB ? T / 2f : 0f);
            if (u1 - u0 < 0.05f) return;
            PlanWallFinish(list, f, u0, u1, new List<(float a, float b)>(), true);
        }

        // ------------------------------------------------------------------ decay and posters

        /// <summary>
        /// Big decals over the finishes so the tiled surfaces never read as a pattern: chunks on the floors, stains and
        /// leaks on the walls, posters at eye height; all from the house seed (every peer sees the same), never over windows.
        /// </summary>
        /// <summary>A doorway between two zones: a strip across it marks the threshold (Docs/HouseZones.md: noticed, not shouted).</summary>
        public static bool ZoneEdge(LevelLayout l, int a, int b) => l.Zones != null && l.ZoneOf(a) != l.ZoneOf(b);

        /// <summary>Ruin decals per m² of a dead room's floor, per m of its walls.</summary>
        const float RuinFloorDensity = 0.3f, RuinWallDensity = 0.45f;

        /// <summary>
        /// The dead rooms (<see cref="DangerZone.Dead"/>), whatever the style: a ruined one's floor strewn with rubble and
        /// scorch, its walls mouldy and peeling; a flooded one under a film of standing water (strips over its cells, no
        /// overlaps), its walls stained by leaks. From the house seed, on its own stream.
        /// </summary>
        static void PlanDead(List<DecorPiece> list, LevelShell shell, LevelLayout layout)
        {
            if (layout.Zones == null || layout.Plan == null) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.DeadZones, 1));
            int layer = 0;
            foreach (var room in layout.Plan.Rooms)
            {
                if (layout.ZoneOf(room.Id) != DangerZone.Dead) continue;
                float y = LevelLayout.FloorY(room.Floor);
                bool flooded = layout.IsFlooded(room.Id);
                var cells = new HashSet<Vector2Int>();
                foreach (var rect in room.Rects)
                    for (int x = rect.xMin; x < rect.xMax; x++)
                        for (int z = rect.yMin; z < rect.yMax; z++)
                        {
                            var c = HousePlan.CellCenter(x, z);
                            if (layout.Plan.RoomAt(new Vector3(c.x, y + 0.3f, c.y)) == room) cells.Add(new Vector2Int(x, z));
                        }
                if (flooded)
                {
                    // the water: one strip per run of cells along x, row by row
                    var rows = new SortedDictionary<int, List<int>>();
                    foreach (var c in cells) { if (!rows.TryGetValue(c.y, out var xs)) rows[c.y] = xs = new List<int>(); xs.Add(c.x); }
                    foreach (var (z, xs) in rows)
                    {
                        xs.Sort();
                        for (int i = 0; i < xs.Count;)
                        {
                            int j = i;
                            while (j + 1 < xs.Count && xs[j + 1] == xs[j] + 1) j++;
                            float x0 = xs[i] * HousePlan.Res, x1 = (xs[j] + 1) * HousePlan.Res, z0 = z * HousePlan.Res, z1 = z0 + HousePlan.Res;
                            list.Add(new DecorPiece
                            {
                                Kind = DecorKind.FloorFinish, Flood = true,
                                Position = new Vector3((x0 + x1) / 2f, y + 0.035f, (z0 + z1) / 2f),
                                Rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward),
                                Scale = new Vector3(x1 - x0, z1 - z0, 1f),
                                Surface = new Vector4(x1 - x0, z1 - z0, x0, z0),
                            });
                            i = j + 1;
                        }
                    }
                }
                else
                {
                    var cellList = new List<Vector2Int>(cells);
                    cellList.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                    int n = cellList.Count == 0 ? 0 : Count(rng, room.Area * RuinFloorDensity);
                    for (int i = 0; i < n; i++)
                    {
                        var cell = cellList[rng.Next(cellList.Count)];
                        var c = HousePlan.CellCenter(cell.x, cell.y) + new Vector2(rng.Range(-0.25f, 0.25f), rng.Range(-0.25f, 0.25f));
                        if (layout.Plan.RoomAt(new Vector3(c.x, y + 0.3f, c.y)) != room) continue;
                        float s = rng.Range(1.2f, 3f);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorDecal, Ruin = true, Variant = rng.Next(16),
                            Position = new Vector3(c.x, y + 0.016f + 0.002f * (layer++ % 5), c.y),
                            Rotation = Quaternion.AngleAxis(rng.Range(0f, 360f), Vector3.up) * Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(s, s, 1f),
                        });
                    }
                }
                foreach (var f in shell.Walls)
                {
                    if (f.Room != room.Id || f.Y0 > 0.001f || f.Length < 1.2f) continue;
                    var rot = Quaternion.LookRotation(-f.Normal);
                    int n = Count(rng, f.Length * RuinWallDensity);
                    for (int i = 0; i < n; i++)
                    {
                        float s = Mathf.Min(rng.Range(0.9f, 2.2f), f.Length - 0.3f);
                        float h = Mathf.Min(s * (flooded ? 1.6f : 1f), LevelMetrics.WallHeight - 0.1f);
                        float u = rng.Range(s / 2f + 0.1f, f.Length - s / 2f - 0.1f);
                        // the leaks of a flooded room run down from the ceiling, the rest sit low where the damp climbs
                        float yc = flooded ? LevelMetrics.WallHeight - 0.05f - h / 2f : rng.Range(h / 2f, Mathf.Max(h / 2f, 1.4f));
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallDecal, Ruin = true, Variant = flooded ? -1 : rng.Next(16), Rotation = rot,
                            Position = f.At(u) + f.Normal * (0.016f + 0.002f * (layer++ % 5)) + Vector3.up * yc, Scale = new Vector3(s, h, 1f),
                        });
                    }
                }
            }
        }

        static void PlanDecay(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            int nf = g.FloorDecay?.Length ?? 0, nw = g.WallDecay?.Length ?? 0, np = g.Posters?.Length ?? 0;
            if ((g.DecayDensity <= 0f || nf + nw == 0) && (g.PosterChance <= 0f || np == 0)) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.Decor, 0));
            int layer = 0;
            List<(int floor, Rect area)> mounted = null;
            float Lift() => 0.002f * (layer++ % 6);              // overlapping decals never fight for the same depth

            if (nf > 0 && g.DecayDensity > 0f)
                foreach (var r in shell.Floors)
                {
                    var size = r.Max - r.Min;
                    int n = Count(rng, size.x * size.y * g.DecayDensity);
                    for (int i = 0; i < n; i++)
                    {
                        float s = Mathf.Min(rng.Range(1.6f, 4f), Mathf.Min(size.x, size.y) * 0.9f);
                        if (s < 0.5f) continue;
                        float x = rng.Range(r.Min.x + s * 0.5f, r.Max.x - s * 0.5f), z = rng.Range(r.Min.y + s * 0.5f, r.Max.y - s * 0.5f);
                        if (layout.VaultRoom >= 0 && layout.Plan.RoomAt(new Vector3(x, r.Y + 0.3f, z))?.Id == layout.VaultRoom) continue;
                        if (OverPlate(layout, new Vector3(x, r.Y, z), s * 0.5f)) continue; // a stain over a pressure plate hid what it is
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.FloorDecal, Variant = rng.Next(nf),
                            Position = new Vector3(x, r.Y + 0.014f + Lift(), z),
                            Rotation = Quaternion.AngleAxis(rng.Range(0f, 360f), Vector3.up) * Quaternion.LookRotation(Vector3.down, Vector3.forward),
                            Scale = new Vector3(s, s, 1f),
                        });
                    }
                }

            foreach (var f in shell.Walls)
            {
                // full-height faces only (the wall under an inner window or a crawl way stands on the floor too: a poster hung in
                // the opening over it); the vault is clean steel
                if (f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 1.2f || InVault(f, layout)) continue;
                var holes = WindowHoles(f, shell);
                var rot = Quaternion.LookRotation(-f.Normal);
                if (nw > 0 && g.DecayDensity > 0f)
                {
                    int n = Count(rng, f.Length * g.DecayDensity * 0.6f);
                    for (int i = 0; i < n; i++)
                    {
                        int v = rng.Next(nw);
                        float aspect = Aspect(g.WallDecay[v]);
                        float s = Mathf.Min(rng.Range(0.9f, 2.2f), f.Length - 0.3f);
                        float h = Mathf.Min(s * aspect, LevelMetrics.WallHeight - 0.1f);
                        float u = rng.Range(s / 2f + 0.1f, f.Length - s / 2f - 0.1f);
                        if (Inside(holes, u, s / 2f)) continue;
                        // tall decals (leaks) run down from the ceiling, the rest sit low where dirt gathers
                        float yc = aspect > 1.4f ? LevelMetrics.WallHeight - 0.05f - h / 2f : rng.Range(h / 2f, Mathf.Max(h / 2f, 1.6f));
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallDecal, Variant = v, Rotation = rot,
                            Position = f.At(u) + f.Normal * (0.014f + Lift()) + Vector3.up * yc, Scale = new Vector3(s, h, 1f),
                        });
                    }
                }
                if (np > 0 && g.PosterChance > 0f && rng.Value() < g.PosterChance * Mathf.Min(1.5f, f.Length / 4f) && f.Length > 1.2f)
                {
                    float u = rng.Range(0.6f, f.Length - 0.6f);
                    if (Inside(holes, u, 0.4f)) continue;
                    var poster = new DecorPiece
                    {
                        Kind = DecorKind.Poster, Variant = rng.Next(np),
                        Rotation = rot * Quaternion.Euler(0f, 0f, rng.Range(-4f, 4f)),
                        Position = f.At(u) + f.Normal * 0.03f + Vector3.up * rng.Range(1.5f, 1.65f), Scale = new Vector3(0.75f, 1.06f, 1f),
                    };
                    mounted ??= Mounted(shell, layout);
                    if (!CoversMounted(poster, f, mounted)) list.Add(poster);
                }
            }
        }

        // ------------------------------------------------------------------ things hung on the walls

        /// <summary>
        /// What people hang on their walls (<see cref="WallThings"/>: prints, certificates, calendars, signs, a thermostat, a
        /// grille by the floor), by whose house it is and what the room is for; from the house seed. Only on walls from the
        /// floor to the ceiling, clear of windows, of the ends of the wall (door frames, corners), of what is mounted or
        /// stands tall there, of posters and of each other, and above a tiled or panelled band.
        /// </summary>
        static void PlanThings(List<DecorPiece> list, LevelShell shell, LevelLayout layout, StyleGeometry g)
        {
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.WallThings, 0));
            var mounted = Mounted(shell, layout);
            var low = new List<(int, Rect)>();                 // anything standing there hides a grille by the floor
            foreach (var p in shell.Props) low.Add((p.Floor, p.Area));
            var posters = new List<DecorPiece>();
            foreach (var p in list) if (p.Kind == DecorKind.Poster) posters.Add(p);
            foreach (var f in shell.Walls)
            {
                if (f.Y0 > 0.001f || f.Y1 < LevelMetrics.WallHeight - 0.05f || f.Length < 1.4f || InVault(f, layout)) continue;
                var room = RoomOf(f, layout);
                if (room == null) continue;
                var choice = WallThings.For(layout.PlanKind, room.Type);
                int n = choice.Length == 0 ? 0 : Count(rng, g.ThingChance * f.Length / 4f);
                if (n == 0) continue;
                int k = g.RoomLooks != null && g.RoomLooks.Length > 0 ? g.RoomLookOf(room.Type, LookPick(room, layout)) : -1;
                float band = k >= 0 && g.RoomLooks[k].Lower != null ? g.RoomLooks[k].LowerHeight : 0f;
                var holes = WindowHoles(f, shell);
                var taken = new List<(float a, float b)>();
                for (int i = 0; i < n; i++)
                {
                    var thing = choice[rng.Next(choice.Length)];
                    var size = WallThings.Size(thing);
                    float half = size.x / 2f, yc = WallThings.Height(thing);
                    float margin = half + 0.4f;
                    if (f.Length < 2f * margin + 0.05f) continue;
                    float u = rng.Range(margin, f.Length - margin);
                    bool floorLevel = yc < 1f;
                    // on the band or above it, never across its top edge (a rail runs there)
                    if (band > 0f && yc - size.y / 2f < band + 0.08f && yc + size.y / 2f > band - 0.08f) continue;
                    if (Inside(holes, u, half + 0.1f) || Inside(taken, u, half + 0.25f)) continue;
                    var piece = new DecorPiece
                    {
                        Kind = DecorKind.WallThing, Variant = (int)thing, Rotation = Quaternion.LookRotation(f.Normal),
                        Position = f.At(u) + f.Normal * 0.008f + Vector3.up * yc, Scale = new Vector3(size.x, size.y, 1f),
                    };
                    if (CoversMounted(piece, f, floorLevel ? low : mounted)) continue;
                    bool onPoster = false;
                    foreach (var p in posters)
                        if (Mathf.Abs(p.Position.y - piece.Position.y) < 1.2f && Vector3.Dot(p.Rotation * Vector3.forward, f.Normal) < -0.9f &&
                            (new Vector2(p.Position.x, p.Position.z) - new Vector2(piece.Position.x, piece.Position.z)).magnitude < half + 0.6f) onPoster = true;
                    if (onPoster) continue;
                    taken.Add((u - half, u + half));
                    piece.Scale = Vector3.one;                 // (the size above was for the checks: the model has its own)
                    list.Add(piece);
                }
            }
        }

        /// <summary>A floor decal of this half size here would lie over a pressure plate.</summary>
        static bool OverPlate(LevelLayout layout, Vector3 at, float half)
        {
            foreach (var spawn in layout.RobotSpawns)
                if (spawn.Kind == RobotKind.PressurePlate && Mathf.Abs(spawn.Position.y - at.y) < 1f &&
                    Mathf.Abs(spawn.Position.x - at.x) < half + 0.7f && Mathf.Abs(spawn.Position.z - at.z) < half + 0.7f) return true;
            return false;
        }

        /// <summary>What hangs on the walls or stands tall against them, as floor plan rectangles: no poster under or behind it.</summary>
        static List<(int floor, Rect area)> Mounted(LevelShell shell, LevelLayout layout)
        {
            var list = new List<(int, Rect)>();
            foreach (var p in shell.Props)
                if (Furnisher.OnWall.Contains(p.Kind) || Furnisher.Tall.Contains(p.Kind)) list.Add((p.Floor, p.Area));
            void Spot(Vector3 at, float half) => list.Add((LevelLayout.FloorOf(at.y), new Rect(at.x - half, at.z - half, 2f * half, 2f * half)));
            foreach (var s in UtilityPlan.SwitchSpots(layout, shell)) Spot(s.Position, 0.08f);
            foreach (var (at, _) in UtilityPlan.PanelSpots(layout, shell)) Spot(at, 0.36f);
            // what the house puts on its walls besides (the vault's consoles with their levers and lock display), and the
            // flights of stairs that run along a wall (a poster there was half behind the steps)
            foreach (var c in layout.VaultConsoles) Spot(c.position, 0.6f);
            foreach (var s in layout.Stairs) list.Add((s.Floor, PlanGenerator.StairArea(s, 0.2f)));
            return list;
        }

        static bool CoversMounted(DecorPiece p, WallFace f, List<(int floor, Rect area)> mounted)
        {
            // the strip of floor in front of the poster, half a metre out of the wall
            float half = p.Scale.x / 2f;
            var a = p.Position - f.Along * half - f.Normal * 0.05f;
            var b = p.Position + f.Along * half + f.Normal * 0.45f;
            var strip = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z));
            foreach (var (floor, area) in mounted)
                if (floor == f.Floor && area.Overlaps(strip)) return true;
            return false;
        }

        /// <summary>Whole decals for an expected count (the fraction is a chance of one more).</summary>
        static int Count(System.Random rng, float expected)
        {
            int n = Mathf.FloorToInt(expected);
            return n + (rng.Value() < expected - n ? 1 : 0);
        }

        /// <summary>Height / width of a decal's texture (1 without one).</summary>
        static float Aspect(Material m)
        {
            var t = m != null ? m.mainTexture : null;
            return t != null && t.width > 0 ? (float)t.height / t.width : 1f;
        }

        // ------------------------------------------------------------------ walls

        /// <summary>
        /// From where to where a face's decoration runs along it: into the room's corners, past the corner post on that side;
        /// at the joint of a bent wall exactly to the joint. A post in the middle of a straight wall is shared with the face
        /// that runs on behind it: half each.
        /// </summary>
        static (float, float) Reach(WallFace f) =>
            (f.CornerA ? (f.StraightA ? -T / 2f : -T) : f.JointA ? -T / 2f : 0f,
             f.Length + (f.CornerB ? (f.StraightB ? T / 2f : T) : f.JointB ? T / 2f : 0f));

        /// <summary>A chair rail's half height and how far a light switch's plate reaches up and down and to each side (kit_rail, the LightSwitch prefab).</summary>
        public const float RailHalf = 0.035f, SwitchHalfHeight = 0.0625f, SwitchHalfWidth = 0.0425f;
        /// <summary>The rail ends this far short of a switch's plate, and no shorter stub of it is left by a doorway.</summary>
        public const float SwitchClear = 0.03f, RailStub = 0.2f;

        /// <summary>
        /// Along-wall spans of this face where a light switch's plate sits across a rail at <paramref name="y"/> above the
        /// floor: the rail stops short of the plate (it ran over it — only the plate's top edge showed above the rail).
        /// </summary>
        static List<(float, float)> SwitchSpans(WallFace f, List<SwitchSpot> switches, float y)
        {
            var spans = new List<(float, float)>();
            if (switches == null) return spans;
            foreach (var s in switches)
            {
                if (Vector3.Dot(s.Facing, f.Normal) < 0.9f || Mathf.Abs(s.Position.y - f.A.y - y) > SwitchHalfHeight + RailHalf + 0.01f) continue;
                var d = new Vector3(s.Position.x - f.A.x, 0f, s.Position.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal) - T / 2f) > 0.05f) continue; // another wall (the plate is on the face, A on the wall's axis)
                float u = Vector3.Dot(d, f.Along), half = SwitchHalfWidth + SwitchClear;
                if (u + half > -T && u - half < f.Length + T) spans.Add((u - half, u + half));
            }
            return spans;
        }

        static void PlanFace(List<DecorPiece> list, WallFace f, LevelShell shell, StyleGeometry g, int lookIndex = -1, List<SwitchSpot> switches = null)
        {
            var look = lookIndex >= 0 ? g.RoomLooks[lookIndex] : default;
            bool plain = lookIndex >= 0 && look.Plain, tiled = lookIndex >= 0 && look.Lower != null;
            var (u0, u1) = Reach(f);
            float len = u1 - u0;
            if (len < 0.05f) return;
            var rot = Quaternion.LookRotation(f.Normal);
            Vector3 At(float u, float y) => f.At(u) + Vector3.up * y;
            bool fullHeight = f.Y0 <= 0.001f;
            // the piece under a vent is only knee-high: what does not fit under the hole stays off it
            bool toTop = f.Y1 >= LevelMetrics.WallHeight - 0.05f;
            var holes = fullHeight ? WindowHoles(f, shell) : new List<(float, float)>();
            // the low runs (baseboard, panels, chair rail) stop where a doorway's trim starts instead of poking through it
            var low = Around(u0, u1, TrimSpans(f, shell, g));

            void Run(DecorKind kind, float y, float a, float b)
            {
                list.Add(new DecorPiece { Kind = kind, Position = At((a + b) / 2f, y), Rotation = rot, Scale = new Vector3(b - a, 1f, 1f) });
            }

            // a rail stops short of a light switch whose plate sits at its height (and leaves no stub between it and the door)
            void Rail(float y)
            {
                var across = SwitchSpans(f, switches, y);
                foreach (var (a, b) in low)
                {
                    if (across.Count == 0) { Run(DecorKind.Rail, y, a, b); continue; }
                    foreach (var (c, d) in Around(a, b, across))
                        if (d - c >= RailStub || (c <= a + 0.001f && d >= b - 0.001f)) Run(DecorKind.Rail, y, c, d);
                }
            }

            // under a vent the panels must clear its bottom flange too
            bool wainscot = !plain && fullHeight && g.WainscotHeight > 0f && f.Y1 >= g.WainscotHeight + (toTop ? 0.02f : FrameReach);
            if (fullHeight && g.Baseboard && !wainscot && !tiled && f.Y1 >= 0.2f) foreach (var (a, b) in low) Run(DecorKind.Baseboard, 0f, a, b);
            if (g.Crown && toTop) Run(DecorKind.Crown, LevelMetrics.WallHeight, u0, u1);
            if (!plain && fullHeight && g.RailHeight > 0f && f.Y1 >= g.RailHeight + 0.1f) Rail(g.RailHeight);
            // tiles (padding) up to some height: a cap rail along their top edge
            if (tiled && fullHeight && f.Y1 >= look.LowerHeight + 0.1f) Rail(look.LowerHeight);
            if (wainscot)
                foreach (var (a, b) in low)
                {
                    int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 1.1f));
                    float w = (b - a) / n;
                    for (int i = 0; i < n; i++)
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.Wainscot, Position = At(a + w * (i + 0.5f), 0f), Rotation = rot,
                            Scale = new Vector3(w, g.WainscotHeight, 1f),
                        });
                }
            if (g.Pipes && f.Y0 < 2.5f && toTop)
            {
                // before a lamp or a panel over a doorway they turn up into the ceiling, and come down past it
                foreach (var (a, b) in Around(u0, u1, SignSpans(f, shell)))
                {
                    bool bendA = a > u0 + 0.01f, bendB = b < u1 - 0.01f;
                    Run(DecorKind.Pipes, 0f, a, b);
                    for (float u = a + (bendA ? 0.3f : 0.6f); u < b - 0.2f; u += 1.5f)
                        list.Add(new DecorPiece { Kind = DecorKind.PipeClamp, Position = At(u, 0f), Rotation = rot, Scale = Vector3.one });
                    // (the kit's bend ends a run towards +X; turned to the other end it is mirrored. The face's own +X may run against A → B.)
                    float way = Vector3.Dot(rot * Vector3.right, f.Along) > 0f ? 1f : -1f;
                    if (bendB) list.Add(new DecorPiece { Kind = DecorKind.PipeBend, Position = At(b, 0f), Rotation = rot, Scale = new Vector3(way, 1f, 1f) });
                    if (bendA) list.Add(new DecorPiece { Kind = DecorKind.PipeBend, Position = At(a, 0f), Rotation = rot, Scale = new Vector3(-way, 1f, 1f) });
                }
            }
            if (fullHeight && toTop && g.StripSpacing > 0f)
            {
                int n = Mathf.FloorToInt((len - 0.8f) / g.StripSpacing);
                for (int i = 0; i <= n; i++)
                {
                    float u = (u0 + u1) / 2f + (i - n / 2f) * g.StripSpacing;
                    // clear of the face ends; an end at a doorway keeps the strip (half a metre each way) off the opening
                    if (u < u0 + (f.CornerA ? 0.4f : 0.6f) || u > u1 - (f.CornerB ? 0.4f : 0.6f) || Inside(holes, u, 0.1f)) continue;
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.Strip, Position = At(u, 0.1f), Rotation = rot,
                        Scale = new Vector3(1f, LevelMetrics.WallHeight - 0.2f, 1f),
                    });
                }
            }
            if (lookIndex < 0)
            {
                if (g.Wall != null) PlanWallFinish(list, f, u0, u1, holes);
                return;
            }
            // the room's own walls: the lower band, then the wall above it (the room's finish, or the style's)
            int upper = look.Wall != null ? 1 + 2 * lookIndex : g.Wall != null ? 0 : -1;
            float split = tiled ? look.LowerHeight : f.Y0;
            if (tiled && f.Y0 < split) PlanWallFinish(list, f, u0, u1, holes, false, f.Y0, Mathf.Min(f.Y1, split), 2 + 2 * lookIndex);
            if (upper >= 0 && f.Y1 > split) PlanWallFinish(list, f, u0, u1, holes, false, Mathf.Max(f.Y0, split), f.Y1, upper);
        }

        /// <summary>How far a doorway's trim reaches onto the wall past the opening's edge (the kit's casing, the pilasters).</summary>
        public static float TrimReach(DoorTrim t) => t switch
        {
            DoorTrim.Casing => 0.17f,                         // jamb 12 cm + the head's cornice
            DoorTrim.Arch or DoorTrim.Pilasters => PilasterOffset + PilasterHalfWidth + 0.01f,
            _ => 0f,
        };

        /// <summary>How far the frame of a vent (its flanges) or of a squeeze slot reaches onto the wall past the opening's edge.</summary>
        public const float FrameReach = 0.08f;

        /// <summary>How far the wall finish quads stand off the wall (no z-fighting with it).</summary>
        public const float FinishLift = 0.006f;

        /// <summary>A pilaster's centre from the opening's edge, and half its base's width (kit_pilaster).</summary>
        const float PilasterOffset = 0.3f, PilasterHalfWidth = 0.23f;
        /// <summary>The height kit_pilaster is modelled at (style_kit.py), metres.</summary>
        const float PilasterHeight = 3f;
        /// <summary>The cornice hangs this far under the ceiling (kit_crown): pilasters stop under it.</summary>
        public const float CrownDrop = 0.23f;

        /// <summary>How far whatever frames an opening reaches onto its wall: a vent's flanges, a slot's frame, the style's door trim.</summary>
        public static float ReachOf(WallOpening o, StyleGeometry g) => o.Vent || o.Squeeze || o.Vault ? FrameReach : TrimReach(g.Doors);

        /// <summary>Along-wall spans of this face covered by the frames and trims of openings in the same wall (and its other face).</summary>
        static List<(float, float)> TrimSpans(WallFace f, LevelShell shell, StyleGeometry g)
        {
            var spans = new List<(float, float)>();
            var dir = f.Along;
            foreach (var o in shell.Openings)
            {
                float reach = ReachOf(o, g);
                if (reach <= 0f || o.Exterior || o.Floor != f.Floor || Mathf.Abs(Vector3.Dot(o.Along, dir)) < 0.99f) continue;
                var d = new Vector3(o.Center.x - f.A.x, 0f, o.Center.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.05f) continue; // another wall
                float u = Vector3.Dot(d, dir), half = o.Width / 2f + reach;
                if (u + half < -T || u - half > f.Length + T) continue;
                spans.Add((u - half, u + half));
            }
            return spans;
        }

        /// <summary>How far the pipes keep off what is mounted over a doorway (their bends' radius and a hand's width).</summary>
        public const float SignClear = 0.2f;

        /// <summary>Along-wall spans of this face under what is mounted over its doorways (<see cref="LevelShell.Signs"/>).</summary>
        static List<(float, float)> SignSpans(WallFace f, LevelShell shell)
        {
            var spans = new List<(float, float)>();
            foreach (var s in shell.Signs)
            {
                if (s.Floor != f.Floor || Mathf.Abs(Vector3.Dot(s.Along, f.Along)) < 0.99f) continue;
                var d = new Vector3(s.Center.x - f.A.x, 0f, s.Center.z - f.A.z);
                if (Mathf.Abs(Vector3.Dot(d, f.Normal)) > 0.05f) continue; // another wall
                float u = Vector3.Dot(d, f.Along), half = s.HalfWidth + SignClear;
                if (u + half > -T && u - half < f.Length + T) spans.Add((u - half, u + half));
            }
            return spans;
        }

        /// <summary>The parts of [<paramref name="u0"/>, <paramref name="u1"/>] outside <paramref name="spans"/> (pieces under 5 cm dropped).</summary>
        public static List<(float a, float b)> Around(float u0, float u1, List<(float a, float b)> spans)
        {
            var parts = new List<(float, float)>();
            spans.Sort((x, y) => x.a.CompareTo(y.a));
            float cur = u0;
            foreach (var (a, b) in spans)
            {
                if (b <= cur) continue;
                if (a >= u1) break;
                if (a - cur >= 0.05f) parts.Add((cur, a));
                cur = Mathf.Max(cur, b);
            }
            if (u1 - cur >= 0.05f) parts.Add((cur, u1));
            return parts;
        }

        /// <summary>Along-wall spans of the windows on this face (only outer walls have windows).</summary>
        static List<(float, float)> WindowHoles(WallFace f, LevelShell shell)
        {
            var holes = new List<(float, float)>();
            if (!f.Exterior) return holes;
            var dir = f.Along;
            foreach (var (pos, _) in shell.Windows)
            {
                if (LevelLayout.FloorOf(pos.y - LevelMetrics.WindowCenterY) != f.Floor) continue;
                var d = new Vector3(pos.x - f.A.x, 0f, pos.z - f.A.z);
                float across = Vector3.Dot(d, f.Normal);
                if (Mathf.Abs(across) > 0.2f) continue;
                float u = Vector3.Dot(d, dir);
                if (u < -WindowHalfWidth || u > f.Length + WindowHalfWidth) continue;
                holes.Add((u - WindowHalfWidth, u + WindowHalfWidth));
            }
            holes.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            return holes;
        }

        static bool Inside(List<(float a, float b)> holes, float u, float margin)
        {
            foreach (var (a, b) in holes) if (u > a - margin && u < b + margin) return true;
            return false;
        }

        static void PlanWallFinish(List<DecorPiece> list, WallFace f, float u0, float u1, List<(float a, float b)> holes, bool vault = false,
            float yLo = float.NaN, float yHi = float.NaN, int variant = 0)
        {
            if (float.IsNaN(yLo)) yLo = f.Y0;
            if (float.IsNaN(yHi)) yHi = f.Y1;
            void Rect(float a, float b, float y0, float y1)
            {
                if (b - a < 0.02f || y1 - y0 < 0.02f) return;
                // at the face's ends the quad runs on by its lift: at an outer corner (a pillar, a doorway's edge) the two
                // finishes, each 6 mm off its face, left the block's bare edge between them — a thin white line down a pillar
                // (2026-12-04 play); at an inner corner the extra goes into the other finish, unseen
                if (a <= 0.001f) a -= FinishLift;
                if (b >= f.Length - 0.001f) b += FinishLift;
                var c = f.At((a + b) / 2f) + f.Normal * FinishLift + Vector3.up * ((y0 + y1) / 2f);
                // the texture follows the world along the quad's own x axis, so neighbouring pieces line up
                var right = Vector3.Cross(Vector3.up, -f.Normal);
                float worldU = Vector3.Dot(c, right) - (b - a) / 2f;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.WallFinish, Position = c, Rotation = Quaternion.LookRotation(-f.Normal), Vault = vault, Variant = variant,
                    Scale = new Vector3(b - a, y1 - y0, 1f), Surface = new Vector4(b - a, y1 - y0, worldU, y0),
                });
            }
            float cur = u0;
            foreach (var (a, b) in holes)
            {
                float ha = Mathf.Max(a, u0), hb = Mathf.Min(b, u1);
                if (hb <= ha) continue;
                Rect(cur, ha, yLo, yHi);
                Rect(ha, hb, yLo, Mathf.Min(yHi, WindowBottom));
                Rect(ha, hb, Mathf.Max(yLo, WindowTop), yHi);
                cur = hb;
            }
            Rect(cur, u1, yLo, yHi);
        }

        // ------------------------------------------------------------------ doorways

        /// <summary>
        /// The wall finish of the room on one side of a doorway (probed <paramref name="into"/> it): the variant of its wall
        /// (<see cref="DecorPiece.Variant"/>: 0 the style's, 1 + 2k a room look's, −1 none), of its lower band (−1 none) and
        /// the band's top.
        /// </summary>
        static (int upper, int lower, float split) SideFinish(WallOpening o, Vector3 into, StyleGeometry g, LevelLayout layout) =>
            FinishInto(o.Center, into, g, layout);

        /// <summary>The same for any spot of a wall (on the floor, in the wall's middle).</summary>
        public static (int upper, int lower, float split) FinishInto(Vector3 at, Vector3 into, StyleGeometry g, LevelLayout layout)
        {
            int k = -1;
            if (layout != null && layout.Plan != null && g.RoomLooks != null && g.RoomLooks.Length > 0)
            {
                var room = layout.Plan.RoomAt(at + into * 0.5f + Vector3.up * 0.5f);
                if (room != null) k = g.RoomLookOf(room.Type, LookPick(room, layout));
            }
            if (k < 0) return (g.Wall != null ? 0 : -1, -1, 0f);
            var look = g.RoomLooks[k];
            int upper = look.Wall != null ? 1 + 2 * k : g.Wall != null ? 0 : -1;
            return look.Lower != null ? (upper, 2 + 2 * k, look.LowerHeight) : (upper, -1, 0f);
        }

        static void PlanOpening(List<DecorPiece> list, WallOpening o, StyleGeometry g, LevelLayout layout = null)
        {
            // a vent and a squeeze slot carry their own frames (Level/VentFrame, Level/SqueezeFrame): a door trim would clash with them
            if (o.Vent || o.Squeeze || o.Vault || o.Exterior || g.Doors == DoorTrim.None) return; // the vault: its ring
            var n = new Vector3(-o.Along.z, 0f, o.Along.x);
            foreach (var side in new[] { n, -n })
            {
                var at = o.Center + side * (T / 2f);
                var rot = Quaternion.LookRotation(side);
                var scale = new Vector3(o.Width / 1.6f, 1f, 1f); // the kit is modelled for a 1.6 m doorway
                switch (g.Doors)
                {
                    case DoorTrim.Casing:
                        list.Add(new DecorPiece { Kind = DecorKind.Casing, Position = at, Rotation = rot, Scale = scale });
                        break;
                    case DoorTrim.Arch:
                        // its spandrels are wall: the finish of the room on this side (two rooms, two papers, each its own half)
                        list.Add(new DecorPiece { Kind = DecorKind.Arch, Position = at, Rotation = rot, Scale = scale, Variant = Mathf.Max(0, SideFinish(o, side, g, layout).upper) });
                        goto case DoorTrim.Pilasters;
                    case DoorTrim.Pilasters:
                        foreach (float s in new[] { -1f, 1f })
                            list.Add(new DecorPiece
                            {
                                // full height, or up to the cornice that then runs over its capital
                                Kind = DecorKind.Pilaster, Position = at + o.Along * (s * (o.Width / 2f + PilasterOffset)), Rotation = rot,
                                Scale = new Vector3(1f, (g.Crown ? LevelMetrics.WallHeight - CrownDrop : LevelMetrics.WallHeight) / PilasterHeight, 1f),
                            });
                        break;
                }
            }
        }

        /// <summary>The horizontal normal of a wall running along <paramref name="along"/>, the same whichever face it is seen from.</summary>
        public static Vector3 Across(Vector3 along)
        {
            var n = new Vector3(-along.z, 0f, along.x).normalized;
            return n.x < -1e-4f || (Mathf.Abs(n.x) <= 1e-4f && n.z < 0f) ? -n : n;
        }

        /// <summary>
        /// The wall's finish carried into a doorway: both reveals and the head, across the wall's thickness, so the opening
        /// reads as cut into the same wall instead of a bare block between two papered faces. Each half of the thickness
        /// takes the finish of the room on its side (with its band of tiles), so a doorway between a tiled restroom and a
        /// papered corridor meets in the middle of the wall like a real one. Vents have their lining.
        /// </summary>
        static void PlanReveals(List<DecorPiece> list, WallOpening o, StyleGeometry g, LevelLayout layout = null)
        {
            if (o.Vent || o.Exterior || o.Vault) return; // the vault's steel sleeve lines its bore
            float w = o.Width, h = o.Height;
            const float lift = FinishLift, half = T / 2f;
            var n = new Vector3(-o.Along.z, 0f, o.Along.x);
            // the texture runs across the wall by the world (Across), like an arch's soffit over it (MeshBatcher.Project)
            var across = Across(o.Along);
            foreach (var side in new[] { n, -n })
            {
                var (upper, lower, split) = SideFinish(o, side, g, layout);
                foreach (float s in new[] { -1f, 1f })
                {
                    // the reveal at the +s end faces back into the opening (−s along the wall); this side's half of it
                    var c = o.Center + o.Along * (s * (w / 2f - lift)) + side * (half / 2f);
                    float sign = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, o.Along * s), across));
                    void Band(int variant, float y0, float y1)
                    {
                        if (variant < 0 || y1 - y0 < 0.02f) return;
                        var at = c + Vector3.up * ((y0 + y1) / 2f);
                        list.Add(new DecorPiece
                        {
                            Kind = DecorKind.WallFinish, Position = at, Rotation = Quaternion.LookRotation(o.Along * s), Variant = variant,
                            Scale = new Vector3(half, y1 - y0, 1f), Surface = new Vector4(half * sign, y1 - y0, Vector3.Dot(at, across) - sign * half / 2f, y0),
                        });
                    }
                    if (lower >= 0) { Band(lower, 0f, Mathf.Min(split, h)); Band(upper, Mathf.Min(split, h), h); }
                    else Band(upper, 0f, h);
                }
                if (upper >= 0)
                    list.Add(new DecorPiece
                    {
                        Kind = DecorKind.WallFinish, Position = o.Center + side * (half / 2f) + Vector3.up * (h - lift), Variant = upper,
                        Rotation = Quaternion.LookRotation(Vector3.up, o.Along), Scale = new Vector3(half, w, 1f), Surface = new Vector4(half, w, 0f, h),
                    });
            }
        }

        // ------------------------------------------------------------------ ceilings

        static void PlanCeilings(List<DecorPiece> list, LevelLayout l, CeilingKind kind, StyleGeometry g = null)
        {
            var alongZ = Quaternion.LookRotation(Vector3.right);   // local X → world Z
            var alongX = Quaternion.LookRotation(Vector3.forward); // local X → world X
            foreach (var room in l.Rooms)
            {
                if (CeilingLookOf(room, g, l) >= 0) continue; // a ceiling of its own: nothing hangs under it
                var lamps = LevelBuilder.LightSpots(l, room);
                lamps.AddRange(GratesOf(l, room)); // and of the duct grates (a tray over a grate shut the way up)
                // a beam along z at x (or along x at z) keeps clear of the lamps it passes; shifted aside or left out
                float? Dodge(float at, bool alongZ, Rect r)
                {
                    foreach (float shift in new[] { 0f, 1.25f, -1.25f })
                    {
                        float v = at + shift;
                        bool hit = false;
                        foreach (var p in lamps)
                        {
                            float across = alongZ ? p.x : p.y, along = alongZ ? p.y : p.x;
                            float lo = alongZ ? r.yMin : r.xMin, hi = alongZ ? r.yMax : r.xMax;
                            if (Mathf.Abs(across - v) < 1.0f && along > lo - 0.7f && along < hi + 0.7f) hit = true;
                        }
                        if (!hit && v > (alongZ ? r.xMin : r.yMin) + 0.5f && v < (alongZ ? r.xMax : r.yMax) - 0.5f) return v;
                    }
                    return null;
                }
                float ceilingY = LevelLayout.FloorY(room.Floor + room.Levels - 1) + LevelMetrics.WallHeight;
                foreach (var r in CeilingRects(l, room))
                {
                    float y = ceilingY;
                    var c = new Vector3(r.center.x, y, r.center.y);
                    float spanX = r.width - T;
                    switch (kind)
                    {
                        case CeilingKind.Trays:
                            if (r.height < 4f || Dodge(c.z + Mathf.Min(1.6f, r.height / 2f - 0.6f), false, r) is not float tz) break;
                            var at = new Vector3(c.x, y, tz);
                            list.Add(new DecorPiece { Kind = DecorKind.Tray, Position = at, Rotation = alongX, Scale = new Vector3(spanX, 1f, 1f) });
                            for (float u = -spanX / 2f + 1f; u < spanX / 2f; u += 2f)
                                list.Add(new DecorPiece { Kind = DecorKind.TrayHanger, Position = at + Vector3.right * u, Rotation = alongX, Scale = Vector3.one });
                            break;
                    }
                }
            }
        }

        /// <summary>The middles of the duct grates in a room's ceiling (on its top storey).</summary>
        public static List<Vector2> GratesOf(LevelLayout l, PlanRoom room)
        {
            var list = new List<Vector2>();
            int f = room.Floor + room.Levels - 1;
            if (l.Vents == null) return list;
            foreach (var net in l.Vents)
                if (net.Floor == f)
                    foreach (var g in net.Grates)
                        if (g.Room == room.Id) list.Add(new Vector2(g.Position.x, g.Position.z));
            return list;
        }

        /// <summary>
        /// The ceiling of a room as rectangles (pure): its floor's cells minus pockets and the holes of stairs on any of its
        /// storeys, merged; only rectangles big enough to carry beams (3 × 3 m).
        /// </summary>
        public static List<Rect> CeilingRects(LevelLayout l, PlanRoom room)
        {
            var plan = l.Plan;
            var list = new List<Rect>();
            int x0 = Mathf.FloorToInt(room.Bounds.xMin / HousePlan.Res), z0 = Mathf.FloorToInt(room.Bounds.yMin / HousePlan.Res);
            int nx = Mathf.RoundToInt(room.Bounds.width / HousePlan.Res), nz = Mathf.RoundToInt(room.Bounds.height / HousePlan.Res);
            bool Solid(int x, int z)
            {
                int cx = x0 + x, cz = z0 + z;
                if (plan.KindAt(room.Floor, cx, cz) != CellKind.Room || plan.IdAt(room.Floor, cx, cz) != room.Id) return false;
                var p = HousePlan.CellCenter(cx, cz);
                var p3 = new Vector3(p.x, 0f, p.y);
                for (int f = room.Floor; f < room.Floor + room.Levels; f++)
                    foreach (var s in l.Stairs)
                        if (s.Floor == f && PlanGenerator.StairArea(s, 0.3f).Contains(p)) return false;
                return true;
            }
            foreach (var r in LevelBuilder.Rectangles(nx, nz, Solid))
            {
                var rect = new Rect((x0 + r.x) * HousePlan.Res, (z0 + r.y) * HousePlan.Res, r.width * HousePlan.Res, r.height * HousePlan.Res);
                if (rect.width >= 3f && rect.height >= 3f) list.Add(rect);
            }
            return list;
        }

        /// <summary>
        /// Ceiling finish: the underside of every slab above a floor (so the stair holes stay open) and, on the top floor,
        /// the whole roof.
        /// </summary>
        static void PlanCeilingFinish(List<DecorPiece> list, LevelShell shell, LevelLayout l)
        {
            void Quad(Vector2 min, Vector2 max, float y)
            {
                var size = max - min;
                list.Add(new DecorPiece
                {
                    Kind = DecorKind.CeilingFinish,
                    Position = new Vector3((min.x + max.x) / 2f, y - 0.008f, (min.y + max.y) / 2f),
                    Rotation = Quaternion.LookRotation(Vector3.up, Vector3.forward),
                    Scale = new Vector3(size.x, size.y, 1f),
                    Surface = new Vector4(size.x, size.y, min.x, min.y),
                });
            }
            // (the ceilings have holes where the duct grates are: the finish goes round them)
            void Holed(Vector2 min, Vector2 max, float y, int floor)
            {
                foreach (var (a, b) in CutHoles(min, max, shell.HolesOver(floor))) Quad(a, b, y);
            }
            foreach (var r in shell.Floors)
                if (r.Floor >= 1) Holed(r.Min, r.Max, r.Y - LevelMetrics.SlabThickness, r.Floor - 1);
            // under the roof: the top floor's rooms, pockets and atrium tops
            var plan = l.Plan;
            int top = l.Floors - 1;
            foreach (var r in LevelBuilder.Rectangles(plan.NX, plan.NZ, (x, z) => plan.KindAt(top, x, z) != CellKind.Outside))
                Holed(new Vector2(r.xMin, r.yMin) * HousePlan.Res, new Vector2(r.xMax, r.yMax) * HousePlan.Res, LevelLayout.FloorY(top) + LevelMetrics.WallHeight, top);
        }

        /// <summary>A rectangle minus holes (pure): the pieces left, at most four round each hole.</summary>
        public static List<(Vector2 min, Vector2 max)> CutHoles(Vector2 min, Vector2 max, List<Rect> holes)
        {
            var pieces = new List<(Vector2, Vector2)> { (min, max) };
            if (holes == null) return pieces;
            foreach (var h in holes)
            {
                var next = new List<(Vector2, Vector2)>();
                foreach (var (a, b) in pieces)
                {
                    float hx0 = Mathf.Max(a.x, h.xMin), hx1 = Mathf.Min(b.x, h.xMax), hz0 = Mathf.Max(a.y, h.yMin), hz1 = Mathf.Min(b.y, h.yMax);
                    if (hx0 >= hx1 - 1e-4f || hz0 >= hz1 - 1e-4f) { next.Add((a, b)); continue; }
                    if (hz0 > a.y + 1e-4f) next.Add((a, new Vector2(b.x, hz0)));                              // below the hole
                    if (hz1 < b.y - 1e-4f) next.Add((new Vector2(a.x, hz1), b));                              // above it
                    if (hx0 > a.x + 1e-4f) next.Add((new Vector2(a.x, hz0), new Vector2(hx0, hz1)));          // left of it
                    if (hx1 < b.x - 1e-4f) next.Add((new Vector2(hx1, hz0), new Vector2(b.x, hz1)));          // right of it
                }
                pieces = next;
            }
            return pieces;
        }
    }
}
