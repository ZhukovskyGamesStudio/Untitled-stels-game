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
