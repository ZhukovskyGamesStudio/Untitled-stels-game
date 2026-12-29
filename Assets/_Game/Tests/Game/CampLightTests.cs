using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The bunker as its light sees it (<see cref="CampLightPlan"/>): its rooms, openings and lintels, and the light its solve gives (<see cref="CampLight"/>).</summary>
    public class CampLightTests
    {
        static readonly CampPlan s_Camp = CampPlan.Make(5f); // (the hall not at the sewer's start: the plan is the same)

        static LightGrid Grid(int stage) => CampLightPlan.Grid(CampLightPlan.Make(s_Camp, stage));

        static Vector3 Middle(CampRoom room, float y)
        {
            var m = CampPlan.CellArea(room).center - CampLightPlan.Corner;
            return new Vector3(m.x, y, m.y);
        }

        static int Open(LightGrid grid, CampRoom a, CampRoom b)
        {
            int open = 0;
            for (int z = 0; z < grid.NZ; z++)
                for (int x = 0; x < grid.NX; x++)
                    foreach (var (dx, dz) in new[] { (1, 0), (0, 1) })
                    {
                        int here = grid.RoomAt(0, x, z), there = grid.RoomAt(0, x + dx, z + dz);
                        if (((here == (int)a && there == (int)b) || (here == (int)b && there == (int)a)) && grid.Opens(0, x, z, dx, dz)) open++;
                    }
            return open;
        }

        [Test]
        public void TheRoomsOpenIntoOneAnotherAsTheirPartitionsDo()
        {
            for (int stage = 0; stage < CampPlan.Stages; stage++)
            {
                var plan = CampLightPlan.Make(s_Camp, stage);
                int passages = s_Camp.Pieces.Count(p => p.Shown(stage) && CampPlan.IsWall(p.Kind) && CampPlan.Passage(p.Kind) > 0f);
                Assert.AreEqual(passages + 1, plan.Openings.Count, "every opening found its wall, and the gates");
                var grid = CampLightPlan.Grid(plan);
                Assert.AreEqual(6, Open(grid, CampRoom.Operations, CampRoom.Common), "3.2 m of opening is six cells");
                Assert.AreEqual(6, Open(grid, CampRoom.Common, CampRoom.Generator));
                Assert.AreEqual(0, Open(grid, CampRoom.Server, CampRoom.Generator), "the wall behind the reactor");
                Assert.AreEqual(0, Open(grid, CampRoom.Washroom, CampRoom.Quarters));
                Assert.AreEqual(stage >= CampPlan.WashroomFrom ? 2 : 0, Open(grid, CampRoom.Generator, CampRoom.Washroom), "the washroom's door");
            }
        }

        [Test]
        public void TheStovesLightStaysBehindTheWallsAndUnderTheLintels()
        {
            var grid = Grid(3);
            var stove = Middle(CampRoom.Common, 0.75f) + new Vector3(0f, 0f, 2.8f);
            Assert.IsFalse(grid.WallBetween(Middle(CampRoom.Common, 3.2f), Vector3.down, stove), "its own ceiling");
            var outfitting = Middle(CampRoom.Outfitting, 3.2f);
            Assert.IsFalse(grid.WallBetween(outfitting, Vector3.down, stove), "the middle of the next room's ceiling is seen from the stove under the lintel");
            Assert.IsTrue(grid.WallBetween(outfitting + new Vector3(-3f, 0f, 0f), Vector3.down, stove), "nearer the partition the lintel hides it");
            Assert.IsTrue(grid.WallBetween(outfitting + new Vector3(-3f, 0f, -3f), Vector3.down, stove), "and beside the opening the partition does");
            // straight through the opening into the generator room: the floor there sees it, the ceiling by the wall is hidden by the lintel
            Assert.IsFalse(grid.WallBetween(Middle(CampRoom.Generator, 0f), Vector3.up, stove));
            Assert.IsTrue(grid.WallBetween(Middle(CampRoom.Generator, 3.2f) + new Vector3(0f, 0f, 2.5f), Vector3.down, stove));
            // a lamp of the bay stays out of the rooms beside the gates, and shines in through them
            var bay = new Vector3(24.9f, 3.7f, 12f); // (the lamp over the gates)
            Assert.IsTrue(grid.WallBetween(Middle(CampRoom.Outfitting, 0f), Vector3.up, bay));
            Assert.IsFalse(grid.WallBetween(new Vector3(23.5f, 0f, 12f), Vector3.up, bay), "the floor just inside the gates");
            Assert.IsTrue(grid.WallBetween(new Vector3(18f, 0f, 12f), Vector3.up, bay), "farther in the concrete over them hides it");
        }

        [Test]
        public void EveryCellIsUnderTheGroundAndNamesNoRoomOfTheHouse()
        {
            foreach (uint cell in Grid(0).Cells)
            {
                Assert.AreEqual(0u, cell & (LightGrid.RoomBits | LightGrid.Outdoor));
                Assert.AreNotEqual(0u, cell & LightGrid.NoSky);
            }
        }

        [Test]
        public void EveryWallOfARoomBelongsToAPiece()
        {
            var grid = Grid(0);
            var missing = new List<string>();
            for (int z = 0; z < 48; z++)
                for (int x = 0; x < 48; x++)
                    foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (grid.RoomAt(0, x + dx, z + dz) == grid.RoomAt(0, x, z)) continue;
                        var face = new Vector3((x + 0.5f + dx * 0.46f) * HousePlan.Res, 1f, (z + 0.5f + dz * 0.46f) * HousePlan.Res);
                        if (CampLightPlan.WallPiece(s_Camp, 0, face) < 0) missing.Add($"{x},{z} {dx},{dz}");
                    }
            Assert.IsEmpty(missing);
        }

        /// <summary>A room's reflection probe looks from inside the room, its box the room's walls and no more than half a wall past them.</summary>
        [Test]
        public void ARoomsProbeStandsInItsRoom()
        {
            for (int r = 0; r < CampLightPlan.Rooms; r++)
            {
                var (eye, centre, size) = CampLightPlan.ProbeOf((CampRoom)r);
                var area = CampPlan.CellArea((CampRoom)r);
                Assert.IsTrue(area.Contains(new Vector2(eye.x, eye.z) + CampLightPlan.Corner), $"{(CampRoom)r}");
                Assert.That(size.x - area.width, Is.InRange(0f, 0.4f));
                Assert.That(size.z - area.height, Is.InRange(0f, 0.4f));
                Assert.AreEqual(0f, centre.y - size.y / 2f, 1e-4f, "from the floor");
                Assert.That(eye.y, Is.InRange(1f, CampPlan.WallHeight - 1f));
            }
        }

        /// <summary>A lamp in one room: its own ceiling is lit by the floor, the open neighbour gets some of it, the shut one none until light has gone round.</summary>
        [Test]
        public void ALampLightsItsRoomAndWhatIsOpenToIt()
        {
            var grid = Grid(0);
            var rooms = RoomRadiosity.Build(grid, CampLightPlan.Rooms);
            var lamps = new List<RoomRadiosity.Lamp>[CampLightPlan.Rooms];
            lamps[(int)CampRoom.Common] = new List<RoomRadiosity.Lamp> { new() { Position = Middle(CampRoom.Common, 2.86f), Color = Vector3.one * 8f, Range = 10.6f, Outer = 150f, Inner = 70f } };
            var probes = CampLight.Light(grid, rooms, lamps);
            float Down(CampRoom room)
            {
                var m = Middle(room, 0f);
                int at = RoomRadiosity.ProbeIndex(grid, 0, 2, (int)(m.x / HousePlan.Res), (int)(m.z / HousePlan.Res)) * RoomRadiosity.Axes;
                Assert.AreEqual(probes[at + 3], probes[probes.Length / 2 + at + 3], "both halves the same");
                return RoomRadiosity.Unpack(probes[at + 3]).x; // (what falls on a ceiling)
            }
            float own = Down(CampRoom.Common);
            Assert.Greater(own, 0.05f);
            Assert.Less(own, 2f);
            Assert.Greater(Down(CampRoom.Generator), 0f);
            Assert.Less(Down(CampRoom.Generator), own * 0.3f);
            Assert.AreEqual(0f, Down(CampRoom.Washroom), "its door is shut");
        }

        [Test]
        public void ASpotLooksWhereItIsAimed()
        {
            var lamp = new RoomRadiosity.Lamp { Color = Vector3.one, Range = 10f, Outer = 60f, Inner = 40f };
            Assert.Greater(RoomRadiosity.DirectAt(lamp, Vector3.down * 2f, Vector3.up).x, 0f, "straight down when nothing is said");
            lamp.Aim = Vector3.right;
            Assert.AreEqual(0f, RoomRadiosity.DirectAt(lamp, Vector3.down * 2f, Vector3.up).x);
            Assert.Greater(RoomRadiosity.DirectAt(lamp, Vector3.right * 2f, Vector3.left).x, 0f);
        }
    }
}
