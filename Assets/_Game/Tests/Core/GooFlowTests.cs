using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The goo runs as a liquid: over the floor, through doorways, down the stairs, not through walls.</summary>
    public class GooFlowTests
    {
        const float Radius = 1.4f, Lasts = 35f, PourTime = 4.5f;

        static LevelLayout House => TestHouses.Get(42, 2);

        /// <summary>Pours for <see cref="PourTime"/> at a point, then lets it run.</summary>
        static GooFlow Poured(LevelLayout house, Vector3 at, float seconds, System.Func<int, bool> open = null, float volumes = 1f)
        {
            var flow = new GooFlow(new GooGround(house));
            int steps = Mathf.RoundToInt(seconds / GooFlow.Step), pouring = Mathf.RoundToInt(PourTime / GooFlow.Step);
            for (int i = 0; i < steps; i++)
            {
                if (i < pouring) flow.Pour(at, at, GooFlow.Volume(Radius) * volumes / pouring, Lasts);
                flow.Advance(open ?? (_ => true));
            }
            return flow;
        }

        static float Area(GooFlow flow) => flow.Wet.Where(s => flow.Depth(s) >= GooFlow.Film).Sum(s => flow.Ground[s].Size);

        [Test]
        public void OnABareFloorItSpreadsIntoARoundPuddleOfTheRobotsRadius()
        {
            var early = Poured(null, Vector3.zero, 1.5f);
            var flow = Poured(null, Vector3.zero, 16f);
            float area = Area(flow), circle = Mathf.PI * Radius * Radius;
            Assert.Less(Area(early), circle * 0.4f, "it spreads, it does not appear");
            Assert.That(area, Is.InRange(circle * 0.7f, circle * 1.35f), "as big as the puddle its config asks for");
            float right = flow.Wet.Where(s => flow.Depth(s) >= GooFlow.Film).Max(s => flow.Ground[s].Area.xMax), up = flow.Wet.Where(s => flow.Depth(s) >= GooFlow.Film).Max(s => flow.Ground[s].Area.yMax);
            Assert.That(right, Is.InRange(1f, 2f));
            Assert.That(up, Is.InRange(1f, 2f));
            Assert.IsTrue(flow.At(new Vector3(0.5f, 0.02f, 0f)));
            Assert.IsFalse(flow.At(new Vector3(3f, 0f, 0f)), "beside it");
            Assert.IsFalse(flow.At(new Vector3(0.5f, 4.4f, 0f)), "the floor above");
        }

        [Test]
        public void ItDriesAndTheListIsEmptyAgain()
        {
            Assert.Greater(Area(Poured(null, Vector3.zero, Lasts * 0.7f)), 1f, "still there");
            var flow = Poured(null, Vector3.zero, Lasts * 1.9f);
            Assert.AreEqual(0, flow.Wet.Count);
            Assert.AreEqual(0f, flow.Total);
        }

        [Test]
        public void RunningItNeitherGrowsNorVanishes()
        {
            var flow = new GooFlow(new GooGround(House));
            var at = House.PlayerSpawns[0];
            flow.Pour(at, at, 0.03f, 1e9f);
            for (int i = 0; i < 100; i++) flow.Advance(_ => true);
            Assert.AreEqual(0.03f, flow.Total, 0.0005f);
        }

        /// <summary>A doorway with a door, its two rooms and a point a step from it in the first.</summary>
        static IEnumerable<(LevelLayout house, int door, Doorway way, Vector3 before, Vector3 behind)> Doors()
        {
            foreach (var house in TestHouses.Sample)
                for (int d = 0; d < house.AutoDoors.Count; d++)
                {
                    var way = house.DoorwayOf(d);
                    if (way.Wall < 0 || house.Plan.Walls[way.Wall].Shaped) continue;
                    var across = way.Rotation * Vector3.forward * 0.5f;
                    var ground = new GooGround(house);
                    Vector3 a = way.Position - across, b = way.Position + across;
                    if (ground.At(a) >= 0 && ground.At(b) >= 0 && !ground.SameRoom(a, b)) yield return (house, d, way, a, b);
                }
        }

        [Test]
        public void ItRunsThroughAnOpenDoorAndHardlyUnderAShutOne()
        {
            int n = 0;
            foreach (var (house, door, _, before, behind) in Doors().Take(12))
            {
                float Behind(GooFlow f) => f.Wet.Where(s => f.Ground.SameRoom(new Vector3(f.Ground[s].Area.center.x, f.Ground[s].Y, f.Ground[s].Area.center.y), behind)).Sum(s => f.Depth(s) * f.Ground[s].Size);
                float open = Behind(Poured(house, before, 9f)), shut = Behind(Poured(house, before, 9f, d => d != door));
                Assert.Greater(open, 0.002f, $"nothing came through door {door}");
                Assert.Less(shut, open * 0.6f, $"door {door} shut");
                n++;
            }
            Assert.Greater(n, 5);
        }

        [Test]
        public void NoWayLeadsThroughAWall()
        {
            foreach (var house in TestHouses.Sample.Take(4))
            {
                var ground = new GooGround(house);
                foreach (var r in house.Plan.Rooms.Take(12))
                {
                    var c = r.Bounds.center;
                    ground.At(new Vector3(c.x, LevelLayout.FloorY(r.Floor), c.y));
                }
                for (int s = 0; s < ground.Count && s < 6000; s++)
                    foreach (var way in ground.Ways(s))
                    {
                        if (Mathf.Abs(ground[s].Y - ground[way.To].Y) > 0.01f) continue;
                        Vector2 a = ground[s].Area.center, b = ground[way.To].Area.center;
                        int f = LevelLayout.FloorOf(ground[s].Y);
                        if (Mathf.Abs(LevelLayout.FloorY(f) - ground[s].Y) > 0.01f) continue; // (a step)
                        int ra = house.Plan.SpaceAt(f, a), rb = house.Plan.SpaceAt(f, b);
                        if (ra == rb) continue;
                        bool opening = house.Plan.Openings.Any(o => house.Plan.Walls[o.Wall].Floor == f && Vector2.Distance(house.Plan.Walls[o.Wall].At(o.At), (a + b) / 2f) <= Mathf.Max(o.Width, o.Kind == EdgeType.Open ? house.Plan.Walls[o.Wall].Length : 0f) / 2f + 0.2f);
                        bool walled = house.Plan.Walls.Any(w => w.Floor == f && !w.Railing && Between(w, a, b));
                        Assert.IsTrue(opening || !walled, $"from room {ra} to {rb} at {a} on floor {f}");
                    }
            }
        }

        static bool Between(PlanWall w, Vector2 a, Vector2 b)
        {
            var m = (a + b) / 2f - w.A;
            float along = Vector2.Dot(m, w.Dir), off = Mathf.Abs(w.Dir.x * m.y - w.Dir.y * m.x);
            return off < 0.05f && along > 0.05f && along < w.Length - 0.05f && Mathf.Abs(Vector2.Dot((b - a).normalized, w.Dir)) < 0.1f;
        }

        [Test]
        public void AWallBrokenThroughWhileGooLiesByItLetsItIn()
        {
            var house = LevelGenerator.Generate(42, 2); // (its own: the test breaks it)
            var plan = house.Plan;
            int wall = -1;
            for (int i = 0; i < plan.Walls.Count && wall < 0; i++)
            {
                var w = plan.Walls[i];
                if (w.RoomA >= 0 && w.RoomB >= 0 && !w.Shaped && !w.Railing && w.Length >= 5f && plan.Openings.In(i).Count == 0) wall = i;
            }
            Assert.GreaterOrEqual(wall, 0, "a bare wall between two rooms");
            var across = plan.Walls[wall];
            var middle = across.At(across.Length / 2f);
            var side = new Vector2(-across.Dir.y, across.Dir.x) * 0.4f;
            float y = LevelLayout.FloorY(across.Floor);
            Vector3 here = new(middle.x + side.x, y, middle.y + side.y), there = new(middle.x - side.x, y, middle.y - side.y);
            var flow = new GooFlow(new GooGround(house));
            void Go(float seconds)
            {
                for (float t = 0f; t < seconds; t += GooFlow.Step)
                {
                    flow.Pour(here, here, GooFlow.Volume(Radius) / 45f, Lasts);
                    flow.Follow(null);
                    flow.Advance(_ => false);
                }
            }
            Go(4f);
            Assert.IsTrue(flow.At(here));
            Assert.IsFalse(flow.At(there), "the wall holds it");
            plan.Openings.Add(new PlanOpening { Wall = wall, Kind = EdgeType.Breach, At = across.Length / 2f, Width = LevelMetrics.BreachWidth });
            Go(4f);
            Assert.IsTrue(flow.At(there), "through the breach");
        }

        [Test]
        public void ThroughAHoleKnockedInTheFloorItDropsToTheFloorBelow()
        {
            var house = TestHouses.Sample.First(h => h.Plan.Rooms.Any(r => r.Floor > 0));
            var plan = house.Plan;
            var ground = new GooGround(house);
            var flow = new GooFlow(ground);
            Vector3 at = default;
            Rect hole = default;
            int floor = 0;
            foreach (var room in plan.Rooms.Where(r => r.Floor > 0))
            {
                var p = new Vector2(room.Center.x, room.Center.z);
                at = new Vector3(p.x, LevelLayout.FloorY(room.Floor), p.y);
                floor = room.Floor;
                hole = new Rect(p.x - 0.5f, p.y - 0.5f, 1f, 1f);
                if (ground.At(at) >= 0 && ground.At(at + Vector3.down * LevelMetrics.FloorHeight) >= 0) break;
            }
            var below = at + Vector3.down * LevelMetrics.FloorHeight;
            for (int i = 0; i < 30; i++)
            {
                flow.Pour(at, at, GooFlow.Volume(Radius) / 30f, Lasts);
                flow.Advance(_ => false);
            }
            Assert.IsTrue(flow.At(at));
            Assert.IsFalse(flow.At(below));
            float was = flow.Total;
            flow.Follow(new List<(Rect, int)> { (hole, floor) });
            Assert.AreEqual(was, flow.Total, was * 0.01f, "none is lost on the way");
            for (int i = 0; i < 10; i++) flow.Advance(_ => false);
            Assert.IsFalse(flow.At(at), "nothing hangs over the hole");
            Assert.IsTrue(flow.At(below));
        }

        [Test]
        public void PouredAtTheTopOfTheStairsItRunsDownThemToTheFloorBelow()
        {
            int n = 0;
            foreach (var house in TestHouses.Sample)
                foreach (var stair in house.Stairs)
                {
                    float end = stair.Stacked ? LevelMetrics.FlightStart : LevelMetrics.StairSize;
                    var top = StairGeometry.ToWorld(stair, new Vector3(end + 0.12f, 0f, (StairGeometry.LaneB0 + StairGeometry.LaneB1) / 2f));
                    top.y = LevelLayout.FloorY(stair.Floor + 1);
                    if (new GooGround(house).At(top) < 0) continue;
                    var flow = Poured(house, top, 18f, volumes: 2f);
                    float floor = LevelLayout.FloorY(stair.Floor), half = floor + LevelMetrics.FloorHeight / 2f;
                    var wet = flow.Wet.Where(s => flow.Depth(s) >= GooFlow.Film).Select(s => flow.Ground[s].Y).ToList();
                    string at = $"stair at {stair.Origin} on floor {stair.Floor}: {wet.Count} spots";
                    Assert.IsTrue(wet.Any(y => y > half + 0.1f && y < floor + LevelMetrics.FloorHeight - 0.1f), at + ", none on the upper flight");
                    Assert.IsTrue(wet.Any(y => Mathf.Abs(y - half) < 0.05f), at + ", none on the landing");
                    Assert.IsTrue(wet.Any(y => y > floor + 0.1f && y < half - 0.1f), at + ", none on the lower flight");
                    n++;
                }
            Assert.Greater(n, 3);
        }

        [Test]
        public void EveryStaircaseIsJoinedToBothItsFloors()
        {
            foreach (var house in TestHouses.Sample)
                foreach (var stair in house.Stairs)
                {
                    var ground = new GooGround(house);
                    float up = LevelMetrics.FloorHeight / 2f;
                    int spot = ground.At(StairGeometry.ToWorld(stair, new Vector3(0.6f, 0f, 1f)) + Vector3.up * (LevelLayout.FloorY(stair.Floor) + up - StairGeometry.ToWorld(stair, new Vector3(0.6f, 0f, 1f)).y));
                    Assert.GreaterOrEqual(spot, 0, "a landing");
                    var seen = new HashSet<int> { spot };
                    var next = new Queue<int>(seen);
                    bool below = false, above = false;
                    while (next.Count > 0 && seen.Count < 400 && !(below && above))
                        foreach (var way in ground.Ways(next.Dequeue()))
                        {
                            float y = ground[way.To].Y - LevelLayout.FloorY(stair.Floor);
                            below |= y < 0.01f;
                            above |= y > LevelMetrics.FloorHeight - 0.01f;
                            if (seen.Add(way.To)) next.Enqueue(way.To);
                        }
                    Assert.IsTrue(below && above, $"stair at {stair.Origin} on floor {stair.Floor}: below {below}, above {above}");
                }
        }

        [Test]
        public void TheSheetIsWholeAndTheSameFromBothSidesOfACell()
        {
            var flow = Poured(null, Vector3.zero, 6f);
            var mesh = new GooMesh();
            mesh.Build(flow);
            Assert.AreEqual(mesh.Places.Count, mesh.Now.Count);
            Assert.AreEqual(mesh.Places.Count, mesh.Before.Count);
            Assert.AreEqual(mesh.Places.Count, mesh.Sheet.Count);
            Assert.AreEqual(mesh.Places.Count, mesh.Tangents.Count);
            Assert.Less(mesh.Triangles.Max(), mesh.Places.Count);
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Vector3 a = mesh.Places[mesh.Triangles[t]], b = mesh.Places[mesh.Triangles[t + 1]], c = mesh.Places[mesh.Triangles[t + 2]];
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), mesh.Normals[mesh.Triangles[t]]), 0f, "it looks up");
            }
            foreach (var same in Enumerable.Range(0, mesh.Places.Count).GroupBy(i => Vector3Int.RoundToInt(mesh.Places[i] * 1000f)))
                foreach (int i in same)
                    Assert.Less(Vector4.Distance(mesh.Now[i], mesh.Now[same.First()]), 1e-4f, $"a seam at {mesh.Places[i]}");
        }

        [Test]
        public void TheSheetsThatHangFromTheStepsLookOutOfThem()
        {
            var house = TestHouses.Sample.First(h => h.Stairs.Count > 0);
            var stair = house.Stairs[0];
            var at = StairGeometry.ToWorld(stair, new Vector3(0.9f, 0f, 1f));
            at.y = LevelLayout.FloorY(stair.Floor) + LevelMetrics.FloorHeight / 2f;
            var mesh = new GooMesh();
            mesh.Build(Poured(house, at, 12f));
            // the steps are bare: the goo lies close on them, not as high as over a floor's finish
            Assert.IsTrue(Enumerable.Range(0, mesh.Places.Count).Any(i => mesh.Normals[i].y > 0.5f && Mathf.Abs(mesh.Places[i].y - at.y) < 0.005f), "on the landing itself");
            int hung = 0;
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                int i = mesh.Triangles[t];
                if (mesh.Normals[i].y > 0.5f) continue;
                Vector3 a = mesh.Places[i], b = mesh.Places[mesh.Triangles[t + 1]], c = mesh.Places[mesh.Triangles[t + 2]];
                Assert.Greater(Vector3.Dot(Vector3.Cross(b - a, c - a), mesh.Normals[i]), 0f, "it looks out");
                hung++;
            }
            Assert.Greater(hung, 10);
        }
    }
}
