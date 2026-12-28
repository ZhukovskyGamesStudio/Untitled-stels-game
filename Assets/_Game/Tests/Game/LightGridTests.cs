using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The house as light sees it (<see cref="LightGrid"/>): a wall and a door shut the cells beside them, an open passage does not.</summary>
    public class LightGridTests
    {
        /// <summary>Two rooms 4 x 4 m side by side along x (cells 0..7 and 8..15), a wall between them.</summary>
        static HousePlan TwoRooms(bool passage)
        {
            var plan = new HousePlan(1, 16, 8);
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 16; x++) plan.Set(0, x, z, CellKind.Room, x < 8 ? 0 : 1);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 16f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Area = 16f });
            plan.DeriveWalls();
            if (passage)
            {
                int wall = plan.Walls.FindIndex(w => w.Separates(0, 1));
                Assert.GreaterOrEqual(wall, 0);
                plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Open, At = plan.Walls[wall].Length / 2f, Width = 2f });
            }
            return plan;
        }

        const int Wall = 7; // (the last column of the first room)

        /// <summary>A cell says whose it is, and the open air is told from a sealed shaft (nobody's either: no sky in it).</summary>
        [Test]
        public void ACellTellsItsRoomAndTheOpenAir()
        {
            int open = 0;
            foreach (var l in new[] { LevelGenerator.Generate(7, 2), LevelGenerator.Generate(42, 5) })
            {
                var grid = new LightGrid(l.Plan);
                for (int f = 0; f < grid.Floors; f++)
                    for (int z = 0; z < grid.NZ; z++)
                        for (int x = 0; x < grid.NX; x++)
                        {
                            uint cell = grid.Cells[(f * grid.NZ + z) * grid.NX + x];
                            Assert.AreEqual(grid.RoomAt(f, x, z) + 1, (int)(cell & LightGrid.RoomBits), $"{f}: {x}, {z}");
                            bool outside = l.Plan.KindAt(f, x, z) == CellKind.Outside;
                            Assert.AreEqual(outside, (cell & LightGrid.Outdoor) != 0u, $"{f}: {x}, {z}");
                            if (outside) open++;
                        }
            }
            Assert.Greater(open, 0);
        }

        [Test]
        public void AWallShutsTheCellsBesideItAndInsideARoomNothingDoes()
        {
            var grid = new LightGrid(TwoRooms(false));
            for (int z = 0; z < 8; z++)
                for (int x = 0; x < 15; x++)
                {
                    Assert.AreEqual(x != Wall, grid.Opens(0, x, z, 1, 0), $"the side between {x} and {x + 1}, row {z}");
                    Assert.AreEqual(x != Wall, grid.Opens(0, x + 1, z, -1, 0), "the same from the other side");
                    if (z < 7) Assert.IsTrue(grid.Opens(0, x, z, 0, 1), "along the room");
                }
            Assert.IsFalse(grid.Opens(0, 0, 0, -1, 0), "the house's edge");
            Assert.AreEqual(-1, grid.RoomAt(0, -1, 0), "outside");
            Assert.AreEqual((0, 1), (grid.RoomAt(0, Wall, 3), grid.RoomAt(0, Wall + 1, 3)));
        }

        [Test]
        public void AShortLampByAWallDoesNotLightTheRoomBehindIt()
        {
            var grid = new LightGrid(TwoRooms(true)); // (a passage 2 m wide in the middle of the wall at x = 4 m: z from 1 to 3)
            var lamp = new Vector3(3.8f, 1.2f, 0.4f); // (in the first room, a hand from the wall, by the corner)
            Vector3 up = Vector3.up, left = Vector3.left, right = Vector3.right;
            Assert.IsFalse(grid.WallBetween(new Vector3(2f, 0f, 0.6f), up, lamp), "its own room's floor");
            Assert.IsFalse(grid.WallBetween(new Vector3(3.9f, 1f, 0.3f), left, lamp), "its own side of the wall");
            Assert.IsTrue(grid.WallBetween(new Vector3(4.6f, 0f, 0.4f), up, lamp), "the floor behind the wall");
            Assert.IsTrue(grid.WallBetween(new Vector3(4.1f, 1.5f, 0.4f), right, lamp), "the wall's far face");
            Assert.IsTrue(grid.WallBetween(new Vector3(5f, 1.5f, 0.05f), Vector3.forward, lamp), "the side wall of the room behind, by the corner");
            // through the open passage light goes; and the line that misses it does not
            var byPassage = new Vector3(3.5f, 1.2f, 2f);
            Assert.IsFalse(grid.WallBetween(new Vector3(5f, 0f, 2f), up, byPassage), "straight through the passage");
            Assert.IsTrue(grid.WallBetween(new Vector3(4.3f, 0f, 3.9f), up, byPassage), "round the passage's jamb");
            // a door is shut for these lamps
            var shut = new LightGrid(TwoRooms(false));
            Assert.IsTrue(shut.WallBetween(new Vector3(5f, 0f, 2f), up, byPassage));
            // off the plan nothing is said: the yard's lamps are not ours to shut
            Assert.IsFalse(grid.WallBetween(new Vector3(-1f, 0f, 2f), up, byPassage));
            Assert.IsFalse(grid.WallBetween(new Vector3(5f, 0f, 2f), up, new Vector3(9f, 1f, 2f)));
            // the storey below (a plan of one floor: off it) and the bits the shader reads
            Assert.IsFalse(grid.WallBetween(new Vector3(2f, -1f, 2f), up, byPassage));
            Assert.AreNotEqual(0u, grid.Cells[0] & LightGrid.Inside);
            Assert.AreEqual(0u, grid.Cells[0] & LightGrid.Slanted);
            // a lamp on the cells' lines or their corner: the walk ends at the lamp, not past it
            foreach (var node in new[] { new Vector3(3f, 1.2f, 2f), new Vector3(3f, 1.2f, 2.2f), new Vector3(2.8f, 1.2f, 2f) })
                foreach (var at in new[] { new Vector3(2.25f, 0f, 2.75f), new Vector3(3.6f, 0f, 1.3f), new Vector3(1.2f, 0f, 0.3f), new Vector3(3.9f, 0f, 3.9f) })
                    Assert.IsFalse(grid.WallBetween(at, up, node), $"a lamp at {node} and its own room's floor at {at}");
            // a lamp in the wall itself (the exit sign over a door) lights both rooms
            var sign = new Vector3(4f, 2.2f, 0.6f);
            Assert.IsFalse(grid.WallBetween(new Vector3(3f, 0f, 0.6f), up, sign));
            Assert.IsFalse(grid.WallBetween(new Vector3(5f, 0f, 0.6f), up, sign));
            Assert.IsFalse(grid.WallBetween(new Vector3(5f, 0f, 0.6f), up, new Vector3(4.04f, 2.2f, 0.6f)));
            Assert.IsTrue(grid.WallBetween(new Vector3(5f, 0f, 0.6f), up, new Vector3(3.9f, 1.2f, 0.6f)), "a lamp on the wall's face is in its room");
        }

        /// <summary>A slab is a wall too: a short lamp a storey up does not light the room under it, and lights its own.</summary>
        [Test]
        public void AShortLampAStoreyUpIsShutByTheSlab()
        {
            var plan = new HousePlan(2, 16, 8);
            for (int f = 0; f < 2; f++)
                for (int z = 0; z < 8; z++)
                    for (int x = 0; x < 16; x++) plan.Set(f, x, z, CellKind.Room, f);
            plan.Rooms.Add(new PlanRoom { Id = 0, Area = 32f });
            plan.Rooms.Add(new PlanRoom { Id = 1, Floor = 1, Area = 32f });
            plan.DeriveWalls();
            var grid = new LightGrid(plan);
            float storey = LevelMetrics.FloorHeight;
            Assert.IsTrue(grid.WallBetween(new Vector3(2f, 0f, 2f), Vector3.up, new Vector3(2f, storey + 1.2f, 2f)), "the slab between");
            Assert.IsTrue(grid.WallBetween(new Vector3(2f, 1.2f, 2f), Vector3.right, new Vector3(3f, storey + 1.2f, 2.6f)));
            Assert.IsFalse(grid.WallBetween(new Vector3(2f, storey, 2f), Vector3.up, new Vector3(3f, storey + 1.2f, 2.6f)), "its own storey");
        }

        /// <summary>The shader's copy of the walk (RoomGI.hlsl) has the grid's numbers.</summary>
        [Test]
        public void TheShadersWalkHasTheGridsNumbers()
        {
            string hlsl = System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/RoomGI.hlsl").Replace("\r", "");
            StringAssert.Contains($"#define GI_INSIDE 0x{LightGrid.Inside:X8}u", hlsl);
            StringAssert.Contains($"#define GI_OUTDOOR 0x{LightGrid.Outdoor:X8}u", hlsl);
            StringAssert.Contains($"#define GI_ROOM 0x{LightGrid.RoomBits:X}u", hlsl);
            StringAssert.Contains($"_EyeHoldRooms[{VisualStyles.HeldRooms / 4}]", hlsl);
            StringAssert.Contains($"where <= {VisualStyles.HeldRooms})", hlsl);
            StringAssert.Contains($"#define GI_SLANTED 0x{LightGrid.Slanted:X8}u", hlsl);
            StringAssert.Contains($"#define GI_OPEN_UP 0x{LightGrid.OpenUp:X8}u", hlsl);
            StringAssert.Contains($"#define GI_BLOCK_X 0x{LightGrid.BlockX:X8}u", hlsl);
            StringAssert.Contains($"#define GI_BLOCK_Z 0x{LightGrid.BlockZ:X8}u", hlsl);
            StringAssert.Contains($"#define GI_HEAD_X_AT {LightGrid.HeadXAt}\n", hlsl);
            StringAssert.Contains($"#define GI_HEAD_Z_AT {LightGrid.HeadZAt}\n#define GI_HEAD_BITS {LightGrid.HeadBits}u", hlsl);
            StringAssert.Contains($"#define GI_WALK_STEPS {LightGrid.WalkSteps}", hlsl);
            StringAssert.Contains(System.FormattableString.Invariant($"#define GI_IN_WALL {LightGrid.InWall}"), hlsl);
        }

        [Test]
        public void InAHouseAShortLampIsShutByEveryWallOnItsRowAndByNothingElse()
        {
            foreach (var (seed, level) in new[] { (7, 3), (42, 5), (99991, 4) })
            {
                var plan = TestHouses.Get(seed, level).Plan;
                var grid = new LightGrid(plan);
                var rng = new System.Random(5);
                int asked = 0, shut = 0;
                for (int n = 0; n < 6000; n++)
                {
                    // a lamp in the middle of a room's cell and a point of the floor on its row or its column, up to 3 m off
                    int f = rng.Next(plan.Floors), x = rng.Next(plan.NX), z = rng.Next(plan.NZ), reach = rng.Next(1, 7);
                    bool alongX = rng.Next(2) == 0;
                    int ax = alongX ? x + (rng.Next(2) == 0 ? reach : -reach) : x, az = alongX ? z : z + (rng.Next(2) == 0 ? reach : -reach);
                    if (ax < 0 || az < 0 || ax >= plan.NX || az >= plan.NZ) continue;
                    if (grid.RoomAt(f, x, z) < 0 || grid.RoomAt(f, ax, az) < 0) continue;
                    bool open = true, slanted = false;
                    for (int k = Mathf.Min(ax, x); k <= Mathf.Max(ax, x); k++) slanted |= (grid.Cells[(f * plan.NZ + z) * plan.NX + k] & LightGrid.Slanted) != 0u;
                    for (int k = Mathf.Min(az, z); k <= Mathf.Max(az, z); k++) slanted |= (grid.Cells[(f * plan.NZ + k) * plan.NX + x] & LightGrid.Slanted) != 0u;
                    if (slanted) continue;
                    for (int k = Mathf.Min(ax, x); k < Mathf.Max(ax, x) && open; k++) open = grid.Opens(f, k, z, 1, 0);
                    for (int k = Mathf.Min(az, z); k < Mathf.Max(az, z) && open; k++) open = grid.Opens(f, x, k, 0, 1);
                    float y = f * LevelMetrics.FloorHeight;
                    var lamp = new Vector3((x + 0.5f) * HousePlan.Res, y + 1.2f, (z + 0.5f) * HousePlan.Res);
                    var at = new Vector3((ax + 0.2f + 0.6f * (float)rng.NextDouble()) * HousePlan.Res, y, (az + 0.2f + 0.6f * (float)rng.NextDouble()) * HousePlan.Res);
                    asked++;
                    if (!open) shut++;
                    Assert.AreEqual(!open, grid.WallBetween(at, Vector3.up, lamp), $"seed {seed}: a lamp at cell {x},{z} of floor {f} and the floor at cell {ax},{az}");
                }
                Assert.Greater(asked, 500, $"seed {seed}");
                Assert.Greater(shut, 20, $"seed {seed}");
            }
        }

        /// <summary>RoomGI.hlsl reads the bits themselves: they say what <see cref="LightGrid.Opens"/> does.</summary>
        [Test]
        public void TheShadersBitsSayTheSame()
        {
            var grid = new LightGrid(TwoRooms(true));
            Assert.AreEqual(grid.Count, grid.Cells.Length);
            for (int z = 0; z < 7; z++)
                for (int x = 0; x < 15; x++)
                {
                    uint cell = grid.Cells[z * grid.NX + x];
                    Assert.AreEqual(grid.Opens(0, x, z, 1, 0), (cell & 0x80000000u) == 0u, $"+x of {x}, {z}");
                    Assert.AreEqual(grid.Opens(0, x, z, 0, 1), (cell & 0x40000000u) == 0u, $"+z of {x}, {z}");
                    Assert.AreEqual(0u, cell & 0x20000000u, "a slab lies over a house of one storey");
                }
        }

        [Test]
        public void AnOpenPassageOpensTheWallWhereItStandsAndADoorDoesNot()
        {
            var grid = new LightGrid(TwoRooms(true));
            Assert.IsTrue(grid.Opens(0, Wall, 3, 1, 0) && grid.Opens(0, Wall, 4, 1, 0), "the middle of a passage 2 m wide");
            Assert.IsFalse(grid.Opens(0, Wall, 0, 1, 0) || grid.Opens(0, Wall, 7, 1, 0), "beside the passage the wall still stands");
            var plan = TwoRooms(false);
            plan.Openings.Add(new PlanOpening { Wall = plan.Walls.FindIndex(w => w.Separates(0, 1)), Kind = EdgeType.Door, At = 2f, Width = LevelMetrics.DoorWidth });
            grid = new LightGrid(plan);
            for (int z = 0; z < 8; z++) Assert.IsFalse(grid.Opens(0, Wall, z, 1, 0), $"a door keeps the light in, row {z}");
        }

        [Test]
        public void InAHouseOnlyWhatStandsOpenLetsOneRoomsLightIntoAnother()
        {
            foreach (var (seed, house) in new[] { (7, 3), (42, 5), (99991, 4) })
            {
                var plan = TestHouses.Get(seed, house).Plan;
                var grid = new LightGrid(plan, RoomGIField.Holes(TestHouses.Get(seed, house)));
                var open = new System.Collections.Generic.HashSet<(int, int)>();
                void Passes(PlanWall w) { open.Add((w.RoomA, w.RoomB)); open.Add((w.RoomB, w.RoomA)); }
                foreach (var o in plan.Openings)
                    if (o.Kind is EdgeType.Open or EdgeType.Breach) Passes(plan.Walls[o.Wall]);
                foreach (var w in plan.Walls) if (w.Railing) Passes(w);
                int shut = 0, through = 0;
                for (int f = 0; f < grid.Floors; f++)
                    for (int z = 0; z < grid.NZ; z++)
                        for (int x = 0; x < grid.NX; x++)
                            foreach (var (dx, dz) in new[] { (1, 0), (0, 1) })
                            {
                                int a = grid.RoomAt(f, x, z), b = grid.RoomAt(f, x + dx, z + dz);
                                if (a < 0 || b < 0 || a == b) continue;
                                if (!grid.Opens(f, x, z, dx, dz)) { shut++; continue; }
                                through++;
                                // (a railing's wall names no room on its void's side)
                                Assert.IsTrue(open.Contains((a, b)) || open.Contains((a, -1)) || open.Contains((b, -1)), $"seed {seed}: light passes between rooms {a} and {b} at {x}, {z} on floor {f}");
                            }
                Assert.Greater(shut, 100, $"seed {seed}: walls stand between its rooms");
                Assert.Greater(through, 0, $"seed {seed}: some passage is open");
            }
        }
    }
}
