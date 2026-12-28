using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// What of the house's shell and the world round it is drawn (RoomSight.Under, the yard a look sees, ViewZones): a
    /// piece draws while a room it stands in or against is drawn, or a square of the yard it touches was seen. It may draw
    /// too much, never too little — a wall shows from both its rooms, a slab from the storey under it and over it, a
    /// facade from a window that looks at it.
    /// </summary>
    public class ViewCullingTests
    {
        static List<LevelLayout> Houses() =>
            TestHouses.First(HouseKind.Hospital, 2, seed => 1 + seed % 4).Concat(TestHouses.Offices(2)).ToList();

        static Vector3 EyeIn(PlanRoom r) => r.Center + Vector3.up * 1.6f;

        [Test]
        public void AWallStandsInBothItsRoomsAndASlabInBothItsStoreys()
        {
            var rooms = new List<int>();
            var yard = new List<int>();
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var sight = new RoomSight(l);
                foreach (var d in l.Doorways.Where(d => d.RoomA >= 0 && d.RoomB >= 0).Take(30))
                {
                    var wall = new Bounds(d.Position + Vector3.up * (LevelMetrics.WallHeight / 2f), new Vector3(0.3f, LevelMetrics.WallHeight, 0.3f));
                    Assert.IsTrue(sight.Under(wall, rooms, yard), $"{name}: a wall in the house");
                    Assert.Contains(d.RoomA, rooms, $"{name}: the wall of a doorway stands in its room A");
                    Assert.Contains(d.RoomB, rooms, $"{name}: the wall of a doorway stands in its room B");
                }
                foreach (var r in l.Plan.Rooms.Where(r => r.Floor + 1 < l.Floors && r.Levels <= 1).Take(30))
                {
                    var c = HousePlan.CellOf(new Vector2(r.Center.x, r.Center.z));
                    int above = l.Plan.KindAt(r.Floor + 1, c.x, c.y) == CellKind.Room ? l.Plan.IdAt(r.Floor + 1, c.x, c.y) : -1;
                    if (above < 0 || l.Plan.IdAt(r.Floor, c.x, c.y) != r.Id) continue;
                    // the slab over the room: its ceiling, and the floor of the room over it
                    float top = LevelLayout.FloorY(r.Floor + 1);
                    var slab = new Bounds(new Vector3(r.Center.x, top - LevelMetrics.SlabThickness / 2f, r.Center.z), new Vector3(1f, LevelMetrics.SlabThickness, 1f));
                    Assert.IsTrue(sight.Under(slab, rooms, yard), $"{name}: a slab in the house");
                    Assert.Contains(r.Id, rooms, $"{name}: the slab over room {r.Id} is its ceiling");
                    Assert.Contains(above, rooms, $"{name}: the slab over room {r.Id} is the floor of room {above}");
                    // the walls of the storey over it are not the room's
                    var upper = new Bounds(new Vector3(r.Center.x, top + LevelMetrics.WallHeight / 2f, r.Center.z), new Vector3(1f, LevelMetrics.WallHeight, 1f));
                    Assert.IsTrue(sight.Under(upper, rooms, yard));
                    Assert.IsFalse(rooms.Contains(r.Id), $"{name}: a wall of the storey over room {r.Id} does not stand in it");
                }
            }
        }

        [Test]
        public void APieceReachingFarOutOfTheHouseIsAlwaysDrawn()
        {
            var l = Houses()[0];
            var sight = new RoomSight(l);
            var ground = new Bounds(new Vector3(l.Plan.SizeX / 2f, -0.1f, l.Plan.SizeZ / 2f), new Vector3(l.Plan.SizeX + 80f, 0.2f, l.Plan.SizeZ + 80f));
            Assert.IsFalse(sight.Under(ground, new List<int>(), new List<int>()), "the ground round the house reaches past the yard told apart");
        }

        /// <summary>From a room by the facade the yard is seen — the facade out of its window and the city draw.</summary>
        [Test]
        public void AWindowShowsTheFacadeItLooksOut()
        {
            var rooms = new List<int>();
            var yard = new List<int>();
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                var seenYard = new bool[sight.YardCells];
                int looked = 0;
                foreach (var r in plan.Rooms.Where(r => r.Area >= 9f && r.Levels <= 1))
                {
                    var eye = EyeIn(r);
                    var from = new Vector2(eye.x, eye.z);
                    var c = HousePlan.CellOf(from);
                    if (plan.IdAt(r.Floor, c.x, c.y) != r.Id || !OuterCell(plan, r, from, out var outside)) continue;
                    Assert.IsTrue(sight.See(eye, seen, null, seenYard), $"{name}: the eye in room {r.Id} is inside");
                    Assert.IsTrue(sight.YardSeen, $"{name}: room {r.Id} by the facade sees out");
                    // a piece of the facade two metres long where the eye looks at it
                    var at = new Vector3((outside.x + 0.5f) * HousePlan.Res, LevelLayout.FloorY(r.Floor) + 1.4f, (outside.y + 0.5f) * HousePlan.Res);
                    Assert.IsTrue(sight.Under(new Bounds(at, new Vector3(2f, 2.75f, 2f)), rooms, yard));
                    Assert.IsTrue(yard.Any(i => seenYard[i]), $"{name}: the yard by the facade of room {r.Id} is seen from it");
                    if (++looked >= 12) break;
                }
                Assert.Greater(looked, 0, $"{name}: rooms by the facade were looked from");
            }
        }

        /// <summary>
        /// A room inside the house with every door and passage shut sees nothing of the yard, mostly: the city is not drawn.
        /// (RoomSight errs towards seeing — a ray slips through where two walls meet — so a few such rooms see out.)
        /// </summary>
        [Test]
        public void AClosedInnerRoomDoesNotSeeOut()
        {
            int looks = 0, out_ = 0;
            var leaks = new List<string>();
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                var doors = Enumerable.Repeat(RoomSight.Shut, sight.Openings).ToArray();
                // (a stair or an atrium shows the storeys it opens: a room on one, or next door to one, may see out up there)
                var open = new HashSet<int>(l.Stairs.SelectMany(s => new[] { s.Room, s.RoomAbove }));
                open.UnionWith(plan.Rooms.Where(r => r.Levels > 1).Select(r => r.Id));
                int looked = 0;
                foreach (var r in plan.Rooms.Where(r => r.Area >= 9f && !open.Contains(r.Id)))
                {
                    if (NearOutside(plan, r)) continue;
                    var eye = EyeIn(r);
                    // (the rooms behind the doorways right by the eye are seen whatever stands in them: RoomSight.NearDoor)
                    var flat = new Vector2(eye.x, eye.z);
                    if (l.Doorways.Any(d => d.Floor == r.Floor && (open.Contains(d.RoomA) || open.Contains(d.RoomB))
                        && (new Vector2(d.Position.x, d.Position.z) - flat).magnitude <= RoomSight.NearDoor + 0.5f)) continue;
                    var c = HousePlan.CellOf(new Vector2(eye.x, eye.z));
                    if (plan.IdAt(r.Floor, c.x, c.y) != r.Id) continue;
                    Assert.IsTrue(sight.See(eye, seen, doors, new bool[sight.YardCells]));
                    looks++;
                    if (sight.YardSeen) { out_++; leaks.Add($"{name} room {r.Id} ({r.Type})"); }
                    if (++looked >= 10) break;
                }
            }
            Assert.Greater(looks, 10, "closed inner rooms were looked from");
            Assert.LessOrEqual(out_, looks / 5, $"closed inner rooms that see out: {out_} of {looks} ({string.Join("; ", leaks)})");
        }

        [Test]
        public void TheCityAndTheUndergroundShowOnlyWhereTheyCanBeSeen()
        {
            var shafts = new List<Rect> { new(10f, 10f, 1.5f, 1.5f), new(30f, 4f, 1.5f, 1.5f) };
            // in the house, far from the shafts
            var v = ViewZones.Of(new Vector3(20f, 1.6f, 20f), true, false, shafts, false);
            Assert.IsFalse(v.City, "an inner room: no city");
            Assert.IsFalse(v.Below, "far from the shafts: no underground");
            Assert.IsFalse(v.Underground);
            Assert.IsTrue(ViewZones.Of(new Vector3(20f, 1.6f, 20f), true, true, shafts, false).City, "a window: the city");
            Assert.IsTrue(ViewZones.Of(new Vector3(-6f, 1.6f, -6f), false, false, shafts, false).City, "on the street: the city");
            // down a shaft: by its lid, not by how far the eye is
            Assert.IsFalse(ViewZones.Of(new Vector3(12f, 1.6f, 13f), true, false, shafts, false).Below, "by a shut shaft: nothing under it");
            Assert.IsTrue(ViewZones.Of(new Vector3(20f, 1.6f, 13f), true, false, shafts, true).Below, "an open shaft in sight, metres away: the basement under it");
            Assert.IsTrue(ViewZones.Of(new Vector3(10.5f, -0.5f, 10.5f), true, false, shafts, false).Below, "in the shaft under its shut lid");
            // underground: the shaft it stands at, never the city
            var down = ViewZones.Of(new Vector3(31f, -6f, 5f), false, false, shafts, false);
            Assert.IsTrue(down.Underground && down.Below);
            Assert.IsFalse(down.City, "underground: no city");
            Assert.AreEqual(1, down.Shaft, "the shaft the eye stands at");
            Assert.AreEqual(-1, ViewZones.Of(new Vector3(60f, -6f, 40f), false, false, shafts, false).Shaft, "deep in the sewer: no shaft, no house");
        }

        /// <summary>A cell of the room right by the outside that the eye sees in a straight line, and that outside cell.</summary>
        static bool OuterCell(HousePlan plan, PlanRoom r, Vector2 eye, out Vector2Int outside)
        {
            outside = default;
            for (int z = 0; z < plan.NZ; z++)
                for (int x = 0; x < plan.NX; x++)
                {
                    if (plan.IdAt(r.Floor, x, z) != r.Id || plan.KindAt(r.Floor, x, z) != CellKind.Room) continue;
                    foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                    {
                        if (plan.KindAt(r.Floor, x + d.x, z + d.y) != CellKind.Outside) continue;
                        if (!plan.CanSee(r.Floor, eye, new Vector2((x + 0.5f) * HousePlan.Res, (z + 0.5f) * HousePlan.Res))) continue;
                        outside = new Vector2Int(x + d.x, z + d.y);
                        return true;
                    }
                }
            return false;
        }

        /// <summary>The room is within two metres of the outside or an atrium (a pocket, a thin wall, a gallery's railing between).</summary>
        static bool NearOutside(HousePlan plan, PlanRoom r)
        {
            for (int z = 0; z < plan.NZ; z++)
                for (int x = 0; x < plan.NX; x++)
                {
                    if (plan.IdAt(r.Floor, x, z) != r.Id) continue;
                    for (int dz = -4; dz <= 4; dz++)
                        for (int dx = -4; dx <= 4; dx++)
                        {
                            var k = plan.KindAt(r.Floor, x + dx, z + dz);
                            if (k == CellKind.Outside || k == CellKind.Void) return true;
                        }
                }
            return false;
        }
    }
}
