using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The places the light in the sky cannot fall into (<see cref="SkyRooms"/>) by the built houses' own walls and slabs:
    /// the shader takes a named place's surfaces for shaded without looking, so none may have a way out to the sky.
    /// </summary>
    public class SkyRoomsTests
    {
        [TearDown]
        public void Cleanup() => ActiveLevel.Clear();

        /// <summary>
        /// The names of what a house is shut with, exactly: windows, doors, stairs, railings and furniture shut nothing here
        /// (as in the rule itself), so whatever is only shut by them counts as open to the sky.
        /// </summary>
        static readonly HashSet<string> s_Shell = new() { "Wall", "WallPost", "Slab", "Deck", "Terrace", "CeilingBoard", "Floor", "Roof" };

        static bool IsShell(Collider c) => s_Shell.Contains(c.name) && !c.isTrigger && c.transform.parent == ActiveLevel.Root.transform;

        [TestCase(7, 3)]
        [TestCase(42, 5)]
        [TestCase(99991, 4)]
        public void NoLightReachesAPlaceTheSkyIsSaidNotToReach(int seed, int house) => Check(TestHouses.Get(seed, house));

        [Test]
        public void NorInAHospital() => Check(TestHouses.First(HouseKind.Hospital, 1, _ => 2).First());

        [Test]
        public void NorUnderATerrace()
        {
            var settings = new BuildingSettings { ProgramFirstHospitals = true };
            Check(TestHouses.FirstKeys(HouseKind.Hospital, 12, seed => 2 + seed % 4).Select(k => LevelGenerator.Generate(k.Seed, k.Level, settings))
                .First(l => l.Plan.Terraces.Count > 0));
        }

        [Test]
        public void NorByASlantedWall() => Check(TestHouses.Corpus(TestHouses.CorpusSize).First(l => l.Plan.Walls.Any(w => w.Shaped && !w.Railing)));

        [Test]
        public void NorByTheHatchOfASealedRoom() => Check(new[] { 11, 23, 37, 41, 58, 73, 97, 131 }.Select(seed => LevelGenerator.Generate(seed, 4, conspiracy: true)).First(l => l.SealedRoom >= 0));

        /// <summary>A thing stands in the dark only whole: not across a doorway into a room the sky's light reaches, nor half outside.</summary>
        [Test]
        public void AThingAcrossTwoRoomsIsAskedOfBoth()
        {
            var plan = TestHouses.Get(7, 3).Plan;
            var room = plan.Rooms.First(r => r.Floor == 0 && plan.RoomAt(r.Center + Vector3.up) == r);
            var all = Enumerable.Repeat(true, plan.Rooms.Count).ToArray();
            var other = all.ToArray();
            other[room.Id] = false;
            var small = new Bounds(room.Center + Vector3.up, Vector3.one * 0.4f);
            Assert.IsTrue(SkyRooms.AllDark(plan, all, small));
            Assert.IsFalse(SkyRooms.AllDark(plan, other, small));
            var wide = small;
            wide.Encapsulate(new Vector3(-50f, 1f, -50f));
            Assert.IsFalse(SkyRooms.AllDark(plan, all, wide), "partly outside the house");
        }

        /// <summary>
        /// Walls and floors broken in a house as the driller and the hammer break them: the rule asked again with them still
        /// names no place the light now reaches, keeps every place it reached before, and does not give the house up.
        /// </summary>
        [Test]
        public void NorOnceWallsAndFloorsAreBroken()
        {
            var layout = LevelGenerator.Generate(42, 5); // (its own: the breaches change it)
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            var plan = layout.Plan;
            var grid = new LightGrid(plan, RoomGIField.Holes(layout));
            var rng = new System.Random(11);
            var broken = new List<(int wall, float at)>();
            for (int n = 0; n < 20000 && broken.Count < 24; n++)
            {
                int wall = rng.Next(plan.Walls.Count);
                float at = WallBreaks.Snap((float)rng.NextDouble() * plan.Walls[wall].Length);
                if (WallBreaks.CanBreak(layout, wall, at, broken)) broken.Add((wall, at));
            }
            const int Ways = 8;
            Vector3 Shines(int k) => Quaternion.Euler(k % 2 == 0 ? 15f : 28f, 10f + 360f * k / Ways, 0f) * Vector3.forward;
            var before = Enumerable.Range(0, Ways).Select(k => SkyRooms.Lit(layout, grid, Shines(k), plan.Openings)).ToList();
            // holes of the game's size in floors the light falls on: first over a duct with a wall close by under it, then anywhere
            var knocked = new List<(int floor, RectInt cells)>();
            int overDucts = 0;
            for (int n = 0; n < 60000 && knocked.Count < 16; n++)
            {
                int floor = 1 + rng.Next(plan.Floors - 1);
                var cells = new RectInt(rng.Next(plan.NX), rng.Next(plan.NZ), 2, 2);
                if (!before.Any(l => l[(floor * grid.NZ + cells.y) * grid.NX + cells.x]) || !FloorHoles.CanBreak(layout, floor, cells, knocked)) continue;
                var ducts = layout.Vents[floor - 1].Hollow;
                bool overDuct = false;
                foreach (var c in cells.allPositionsWithin)
                    for (int d = 0; d < 4; d++)
                    {
                        var to = c + new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down }[d] * 4;
                        overDuct |= ducts.Contains(c) && ducts.Contains(to) && grid.RoomAt(floor - 1, to.x, to.y) != grid.RoomAt(floor - 1, c.x, c.y);
                    }
                if (!overDuct && n < 50000) continue;
                if (overDuct) overDucts++;
                knocked.Add((floor, cells));
            }
            Assert.Greater(overDucts, 3, "holes over a duct that goes on over the next room");
            Assert.Greater(broken.Count, 10, "walls to break");
            Assert.Greater(knocked.Count, 5, "floors to break");
            var root = ActiveLevel.Root.transform;
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true; // (the cuts take the old pieces away with Destroy, which outside the game only complains)
            foreach (var (wall, at) in broken) WallBreaks.Cut(layout, wall, at, 1);
            foreach (var (floor, cells) in knocked)
            {
                FloorHoles.Cut(floor, cells);
                var hole = FloorHoles.Metres(cells);
                foreach (var old in root.Cast<Transform>().Where(c => s_Shell.Contains(c.name) && c.TryGetComponent<Collider>(out var col) // (the pieces it could not take away)
                    && Mathf.Abs(c.position.x - hole.center.x) < (c.localScale.x + hole.width) / 2f - 0.02f && Mathf.Abs(c.position.z - hole.center.y) < (c.localScale.z + hole.height) / 2f - 0.02f
                    && c.position.y < LevelLayout.FloorY(floor) + 0.05f && c.position.y > LevelLayout.FloorY(floor) - LevelMetrics.SlabThickness - 0.1f).ToList())
                    Object.DestroyImmediate(old.gameObject);
            }
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = false;
            var knockedMetres = ActiveLevel.Shell.FloorHoles;
            Assert.AreEqual(knocked.Count, knockedMetres.Count);
            int byWalls = 0, byHoles = 0, byDucts = 0;
            var clock = new System.Diagnostics.Stopwatch();
            for (int k = 0; k < Ways; k++)
            {
                var walls = SkyRooms.Lit(layout, grid, Shines(k), plan.Openings);
                clock.Start();
                var after = SkyRooms.Lit(layout, grid, Shines(k), plan.Openings, knockedMetres);
                clock.Stop();
                // (the same house as if it had no ducts: what they add)
                var hollow = layout.Vents.Select(v => v.Hollow.ToList()).ToList();
                foreach (var v in layout.Vents) v.Hollow.Clear();
                var solid = SkyRooms.Lit(layout, grid, Shines(k), plan.Openings, knockedMetres);
                for (int v = 0; v < hollow.Count; v++) layout.Vents[v].Hollow.UnionWith(hollow[v]);
                for (int i = 0; i < after.Length; i++)
                {
                    Assert.IsTrue((walls[i] || !before[k][i]) && (after[i] || !walls[i]), "a break lets light in, never keeps it out");
                    if (walls[i] && !before[k][i]) byWalls++;
                    if (after[i] && !walls[i]) byHoles++;
                    if (after[i] && !solid[i]) byDucts++;
                }
            }
            Debug.Log($"SkyRooms: {broken.Count} walls and {knocked.Count} floors ({overDucts} over ducts) broken: {byWalls} places more have the sky's light by the walls, {byHoles} by the floors, {byDucts} of them only along the ducts; {clock.ElapsedMilliseconds / Ways} ms to ask the house again");
            Assert.Greater(byWalls, 0, "some of the breaches let it in further");
            Assert.Greater(byHoles, 0, "and some of the holes");
            Assert.Greater(byDucts, 0, "over a wall too, along a duct");
            Look(layout);
        }

        /// <summary>Inside a wall or a slab: nobody sees such a point, and a ray that starts there misses what it starts in.</summary>
        static bool Buried(Vector3 at) => Physics.OverlapSphere(at, 0.002f, ~0, QueryTriggerInteraction.Ignore).Any(IsShell);

        /// <summary>The house itself stands between a point and the sky.</summary>
        static bool Shut(Vector3 from, Vector3 way) => Physics.RaycastAll(from, way, 200f, ~0, QueryTriggerInteraction.Ignore).Any(h => IsShell(h.collider));

        /// <summary>What stands in a room said to have no light at all: every part of it is in the house's shadow, so leaving it out of the light's shadow map changes nothing.</summary>
        static int CheckFurniture(LevelLayout layout, bool[] dark, Vector3 shines, System.Action<string> miss)
        {
            int n = 0;
            foreach (var prop in ActiveLevel.Props)
            {
                if (prop == null) continue;
                var room = layout.Plan.RoomAt(prop.transform.position + Vector3.up * 0.3f); // (as PropBatches takes it)
                if (room == null || !dark[room.Id]) continue;
                n++;
                foreach (var r in prop.GetComponentsInChildren<MeshRenderer>())
                {
                    var b = r.bounds;
                    for (int c = 0; c < 9; c++)
                    {
                        var p = c == 8 ? b.center : b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                        if (!Buried(p) && !Shut(p, -shines)) { miss($"{prop.name}/{r.name} in {room.Type} on floor {room.Floor}: its corner {p:F2} has the sky's light along {shines:F2}"); break; }
                    }
                }
            }
            return n;
        }

        /// <summary>What a ray towards the light passes: the storeys' rooms by the plan (the slabs and walls it slips between are where a miss comes from).</summary>
        static string Way(LevelLayout layout, LightGrid grid, Vector3 from, Vector3 to)
        {
            var parts = new List<string>();
            string last = null;
            for (float d = 0f; d < 40f; d += 0.02f)
            {
                var p = from + to * d;
                int f = Mathf.FloorToInt(p.y / LevelMetrics.FloorHeight), x = Mathf.FloorToInt(p.x / HousePlan.Res), z = Mathf.FloorToInt(p.z / HousePlan.Res);
                if (f >= grid.Floors) { parts.Add($"over the roof at {p:F2}"); break; }
                bool slanted = x >= 0 && z >= 0 && x < grid.NX && z < grid.NZ && (grid.CellAt(f, x, z) & LightGrid.Slanted) != 0u;
                string where = $"{(grid.Outside(f, x, z) ? "outside" : $"room {grid.RoomAt(f, x, z)}")} floor {f}{(slanted ? " by a slanted wall" : "")}";
                if (where != last) parts.Add($"{where} from {p:F2}");
                last = where;
            }
            return string.Join(", ", parts);
        }

        static void Check(LevelLayout layout)
        {
            ActiveLevel.Load(layout, TestAssets.LevelArt);
            Look(layout);
        }

        /// <summary>The house as it stands, looked over with rays.</summary>
        static void Look(LevelLayout layout)
        {
            Physics.SyncTransforms();
            var plan = layout.Plan;
            var grid = new LightGrid(plan, RoomGIField.Holes(layout));
            var rng = new System.Random(5);
            float Roll() => (float)rng.NextDouble();
            Vector3 Within(int f, int x, int z) => // (anywhere in the storey: the ducts over the ceiling too)
                new((x + Roll()) * HousePlan.Res, LevelLayout.FloorY(f) + 0.02f + (LevelMetrics.FloorHeight - 0.04f) * Roll(), (z + Roll()) * HousePlan.Res);
            // (over a third of a storey is slab: a point in it is drawn again)
            bool Open(int f, int x, int z, out Vector3 at)
            {
                at = default;
                for (int n = 0; n < 10; n++)
                    if (!Buried(at = Within(f, x, z))) return true;
                return false;
            }
            const int Ways = 8;
            int dark = 0, tried = 0, asked = 0, edge = 0, misses = 0, furniture = 0;
            string first = null;
            void Miss(string what) { misses++; first ??= what; }
            for (int k = 0; k < Ways; k++)
            {
                var shines = Quaternion.Euler(Mathf.Lerp(15f, 28f, Roll()), (k + Roll()) * 360f / Ways, 0f) * Vector3.forward;
                var lit = SkyRooms.Lit(layout, grid, shines, plan.Openings, ActiveLevel.Shell.FloorHoles);
                furniture += CheckFurniture(layout, SkyRooms.Dark(grid, lit, plan.Rooms.Count), shines, Miss);
                Assert.IsTrue(lit.Any(l => l), "some places have the sky's light");
                bool Dark(int f, int x, int z) => grid.RoomAt(f, x, z) >= 0 && !lit[(f * grid.NZ + z) * grid.NX + x];
                bool Meets(int f, int x, int z)
                {
                    bool here = Dark(f, x, z);
                    for (int dz = -2; dz <= 2; dz++)
                        for (int dx = -2; dx <= 2; dx++)
                            if (grid.RoomAt(f, x + dx, z + dz) >= 0 && Dark(f, x + dx, z + dz) != here) return true;
                    return false;
                }
                for (int f = 0; f < grid.Floors; f++)
                    for (int z = 0; z < grid.NZ; z++)
                        for (int x = 0; x < grid.NX; x++)
                        {
                            if (grid.RoomAt(f, x, z) < 0) continue;
                            asked++;
                            bool isDark = Dark(f, x, z);
                            // every place said to have none: from a point in it the sky is not seen
                            if (isDark)
                            {
                                dark++;
                                if (Open(f, x, z, out var p))
                                {
                                    tried++;
                                    if (!Shut(p, -shines)) Miss($"{plan.Rooms[grid.RoomAt(f, x, z)].Type} on floor {f}: from {p:F2} the sky is seen against {shines:F2}");
                                }
                            }
                            // and a surface looked at from the open, as the shader asks for it, where the two kinds of place meet
                            if (!Meets(f, x, z) || !Open(f, x, z, out var eye)) continue;
                            for (int n = 0; n < 12; n++)
                            {
                                var way = new Vector3(Roll() - 0.5f, Roll() - 0.6f, Roll() - 0.5f).normalized;
                                // (a window's box fills its hole: looked through, so its sill and jambs are asked too)
                                var hits = Physics.RaycastAll(eye, way, 20f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.name.StartsWith("Window")).ToArray();
                                if (hits.Length == 0) continue;
                                var at = hits[0];
                                foreach (var h in hits) if (h.distance < at.distance) at = h;
                                if (Vector3.Dot(at.normal, -shines) < 0.05f || Buried(at.point + at.normal * 0.01f) || Shut(at.point + at.normal * 0.01f, -shines)) continue; // (a thing hung a centimetre off a wall)
                                int place = SkyRooms.Asked(grid, at.point, at.normal);
                                if (place < 0) continue;
                                var (pf, px, pz) = (place / (grid.NX * grid.NZ), place % grid.NX, place / grid.NX % grid.NZ);
                                if (grid.RoomAt(pf, px, pz) >= 0 && Meets(pf, px, pz)) edge++;
                                if (Dark(pf, px, pz))
                                    Miss($"{at.collider.name} at {at.point:F2}, normal {at.normal:F2}, seen from {eye:F2}, has the sky's light along {shines:F2} and is said to have none; on its way out: {Way(layout, grid, at.point, -shines)}");
                            }
                        }
            }
            Debug.Log($"SkyRooms: seed {layout.Seed}: {dark} of {asked} places have no light from the sky, {tried} tried, {edge} sunlit surfaces asked by their edge, {furniture} pieces of furniture in rooms with none, {misses} misses");
            Assert.AreEqual(0, misses, $"seed {layout.Seed}, the first: {first}");
            Assert.Greater(tried, dark * 9 / 10, "nearly every place said to have none was tried");
            Assert.Greater(edge, 100, "sunlit surfaces near a place said to have none were asked");
            Assert.Greater(dark, asked / 4, "places inside a house are said to have none");
        }
    }
}
