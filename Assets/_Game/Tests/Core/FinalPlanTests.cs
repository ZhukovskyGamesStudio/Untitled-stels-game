using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The final house's plan (Docs/FinalHouse.md): five storeys down round one freight shaft, the dock on top, the hub at the bottom.</summary>
    public class FinalPlanTests
    {
        const int Seeds = 40;
        static readonly Dictionary<int, PlanGenerator.Output> s_Made = new();

        internal static PlanGenerator.Output Make(int seed)
        {
            if (!s_Made.TryGetValue(seed, out var o))
                s_Made[seed] = o = PlanGenerator.Generate(seed, FinalPlanner.Storeys, new RoomProgram(FinalPlanner.Storeys), new BuildingSettings { Final = true });
            return o;
        }

        static IEnumerable<(int seed, PlanGenerator.Output o)> All() => Enumerable.Range(1, Seeds).Select(s => (s, Make(s)));

        [Test]
        public void EveryRoomIsReachedFromTheDock()
        {
            foreach (var (seed, o) in All())
            {
                Assert.AreEqual(0, o.Unreached, $"{seed}: rooms nobody gets to");
                Assert.AreEqual(FinalRole.Dock, o.Plan.Rooms[o.Lobby].Role, $"{seed}: one arrives at the dock");
                Assert.AreEqual(o.Plan.Floors - 1, o.Plan.Rooms[o.Lobby].Floor, $"{seed}: on the top storey");
                Assert.AreEqual(o.Plan.Floors - 1, o.Plan.Ground, $"{seed}: everything else is under it");
                foreach (var r in o.Plan.Rooms) Assert.AreEqual(r.Id, o.Plan.RoomAt(r.Center + Vector3.up * 0.3f)?.Id, $"{seed}: room {r.Id}'s middle is in it");
            }
        }

        [Test]
        public void TheShaftRunsThroughEveryStoreyAndEachStoreyIsCrossed()
        {
            foreach (var (seed, o) in All())
            {
                var p = o.Plan;
                var shaft = new List<Vector2Int>();
                for (int x = 0; x < p.NX; x++) for (int z = 0; z < p.NZ; z++) if (Shaft(p, 0, x, z)) shaft.Add(new Vector2Int(x, z));
                Assert.AreEqual(64f, shaft.Count * HousePlan.Res * HousePlan.Res, 0.01f, $"{seed}: 8 x 8 m");
                for (int f = 1; f < p.Floors; f++) Assert.IsTrue(shaft.All(c => Shaft(p, f, c.x, c.y)), $"{seed}: the same place on storey {f}");
                Assert.AreEqual(p.Floors - 1, o.Stairs.Count, $"{seed}: a staircase between every two storeys");
                float across = Mathf.Min(p.NX, p.NZ) * HousePlan.Res * 0.6f;
                for (int f = 1; f < p.Floors - 1; f++)
                {
                    var down = o.Stairs.Single(s => s.Floor + 1 == f);
                    var up = o.Stairs.Single(s => s.Floor == f);
                    Assert.Greater((down.Origin - up.Origin).magnitude, across, $"{seed}: storey {f} is crossed from one stair to the next");
                }
            }
        }

        static bool Shaft(HousePlan p, int f, int x, int z) => p.KindAt(f, x, z) == CellKind.Pocket && p.IdAt(f, x, z) < 0
            && x > 20 && z > 20 && x < p.NX - 20 && z < p.NZ - 20; // (the slopes' strips are at the walls)

        [Test]
        public void TheHubIsTwoStoreysHighWithAGalleryRoundIt()
        {
            foreach (var (seed, o) in All())
            {
                var hub = o.Plan.Rooms.Single(r => r.Role == FinalRole.Hub);
                Assert.AreEqual(0, hub.Floor, $"{seed}: at the bottom");
                Assert.AreEqual(2, hub.Levels, $"{seed}");
                Assert.Greater(hub.Area, 500f, $"{seed}: a hall, not a room");
                Assert.GreaterOrEqual(Doors(o.Plan, hub), 2, $"{seed}: a way in and a way out");
                Assert.Greater(o.Plan.Walls.Where(w => w.Floor == 1 && w.Railing).Sum(w => w.Length), 60f, $"{seed}: the storey over it looks down over a railing");
            }
        }

        static int Doors(HousePlan p, PlanRoom r) => p.Openings.Count(op => op.Kind is EdgeType.Door or EdgeType.Open or EdgeType.Breach && (p.Walls[op.Wall].RoomA == r.Id || p.Walls[op.Wall].RoomB == r.Id));

        [Test]
        public void EveryStoreyHasWhatItsGoalNeeds()
        {
            foreach (var (seed, o) in All())
            {
                int On(int floor, FinalRole role) => o.Plan.Rooms.Count(r => r.Floor == floor && r.Role == role);
                Assert.GreaterOrEqual(On(3, FinalRole.Cameras), 1, $"{seed}: the cameras' and turrets' control room");
                Assert.AreEqual(3, On(2, FinalRole.Console), $"{seed}: the laser gates' three consoles");
                Assert.GreaterOrEqual(On(2, FinalRole.Servers), 3, $"{seed}: server halls");
                Assert.AreEqual(1, On(1, FinalRole.Power), $"{seed}: the power dials");
                Assert.GreaterOrEqual(On(4, FinalRole.Bench) + On(3, FinalRole.Bench), 1, $"{seed}: a bench for who arrives with nothing");
                Assert.GreaterOrEqual(On(0, FinalRole.Rebuilt), 3, $"{seed}: the AI's own rooms round the hub");
            }
        }

        [Test]
        public void ItIsAsBigAsTheBiggestHouseAndNoRoomIsASliver()
        {
            foreach (var (seed, o) in All())
            {
                float area = o.Plan.Rooms.Sum(r => r.Area);
                Assert.That(area, Is.InRange(8000f, 13000f), $"{seed}: m²");
                foreach (var r in o.Plan.Rooms)
                    if (r.Type != RoomType.Corridor) Assert.GreaterOrEqual(Mathf.Min(r.Bounds.width, r.Bounds.height), 3.5f, $"{seed}: {r.Role} {r.Type} on {r.Floor}");
            }
        }

        [Test]
        public void TwoSeedsAreTwoBuildings()
        {
            var sizes = All().Select(h => (h.o.Plan.NX, h.o.Plan.NZ)).Distinct().Count();
            Assert.Greater(sizes, Seeds / 2, "the shaft stands elsewhere, the halls are of other depths");
        }
    }
}
