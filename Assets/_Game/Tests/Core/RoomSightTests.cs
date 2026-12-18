using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Which rooms an eye sees into (RoomSight): what the rooms' furniture is drawn by. It may see too much, never too
    /// little — a room a straight line reaches is always seen — and it must leave most of a big house out.
    /// </summary>
    public class RoomSightTests
    {
        static List<LevelLayout> Houses() =>
            TestHouses.First(HouseKind.Hospital, 2, seed => 1 + seed % 4).Concat(TestHouses.Offices(2)).ToList();

        static Vector3 EyeIn(PlanRoom r) => r.Center + Vector3.up * 1.6f;

        /// <summary>
        /// From outside (2026-12-01): through the windows of the near walls only — the lobby from the street in front of it,
        /// and far from every room (a look from outside drew the whole house).
        /// </summary>
        [Test]
        public void FromOutsideOnlyTheRoomsBehindTheNearWallsShow()
        {
            bool deeper = false;
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                var lobby = plan.Rooms.FirstOrDefault(r => r.Type == RoomType.Lobby && r.Floor == 0);
                Assert.IsNotNull(lobby, name);
                // in front of the lobby, out in the yard: from its middle away from the middle of the house, past the plan's edge
                var mid = new Vector2(plan.SizeX, plan.SizeZ) * 0.5f;
                var at = new Vector2(lobby.Center.x, lobby.Center.z);
                var away = (at - mid).sqrMagnitude > 0.01f ? (at - mid).normalized : Vector2.down;
                var eye2 = at;
                while (plan.IsInside(0, eye2) || plan.KindAt(0, HousePlan.CellOf(eye2).x, HousePlan.CellOf(eye2).y) != CellKind.Outside) eye2 += away;
                eye2 += away * 6f;
                var eye = new Vector3(eye2.x, 1.6f, eye2.y);
                Assert.IsFalse(sight.See(eye, seen), $"{name}: the eye is outside");
                Assert.IsTrue(sight.SeeFromOutside(eye, seen), $"{name}: near enough to look in");
                Assert.IsTrue(seen[lobby.Id], $"{name}: the lobby, right in front");
                int shown = seen.Count(x => x), all = plan.Rooms.Count;
                Assert.Less(shown, all * 0.7f, $"{name}: {shown} of {all} rooms from outside — far from the whole house");
                Assert.Greater(shown, 0);
                // right outside an outer doorway, looking through it: open, the look goes on past the room behind it as far
                // as the open doors inside go; every door shut, only through the windows
                foreach (var d in l.Doorways.Where(d => d.Exterior && d.Floor == 0))
                {
                    var room = plan.Rooms[d.RoomA >= 0 ? d.RoomA : d.RoomB];
                    var toRoom = new Vector3(room.Center.x - d.Position.x, 0f, room.Center.z - d.Position.z).normalized;
                    var outside = d.Position - toRoom * 1.5f + Vector3.up * 1.6f;
                    var open = new bool[sight.Rooms];
                    sight.See(outside, open);
                    if (!sight.SeeFromOutside(outside, open)) continue;
                    var shut = new byte[sight.Openings];
                    for (int i = 0; i < shut.Length; i++) shut[i] = RoomSight.Shut;
                    var closed = new bool[sight.Rooms];
                    sight.See(outside, closed, shut);
                    sight.SeeFromOutside(outside, closed, shut);
                    for (int i = 0; i < closed.Length; i++) Assert.IsTrue(!closed[i] || open[i], $"{name}: room {i} shows with the doors shut but not open");
                    deeper |= open.Count(x => x) > closed.Count(x => x);
                }
            }
            Assert.IsTrue(deeper, "in some house the open front door shows rooms the windows do not");
        }

        /// <summary>
        /// The share of the view each room takes (2026-12-04, the lamps' shadow budget shared out by it): the own room is
        /// whole, with every door open a room has a share only if it is seen, and with the glazed doors shut the share goes
        /// on through their glass past the distance the room is drawn from.
        /// </summary>
        [Test]
        public void TheShareOfTheViewFollowsTheRaysAndGoesThroughGlass()
        {
            bool beyondGlass = false;
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                var share = new float[sight.Rooms];
                var slots = new byte[sight.Openings];
                for (int i = 0; i < slots.Length; i++) slots[i] = RoomSight.ShutSlot;
                foreach (var r in l.Plan.Rooms.Where(r => r.Floor == 0 && r.Type != RoomType.Corridor).Take(6))
                {
                    var eye = EyeIn(r);
                    if (!sight.See(eye, seen, null, null, share)) continue;
                    Assert.GreaterOrEqual(share[r.Id], 1f, $"{name}: room {r.Id} is the eye's own");
                    for (int i = 0; i < share.Length; i++)
                    {
                        Assert.That(share[i], Is.InRange(0f, 1f), $"{name}: room {i}'s share");
                        if (share[i] > 0f) Assert.IsTrue(seen[i], $"{name}: room {i} has a share of the view with every door open, so it is seen");
                    }
                    sight.See(eye, seen, slots, null, share);
                    for (int i = 0; i < share.Length; i++) beyondGlass |= share[i] > 0f && !seen[i];
                }
            }
            Assert.IsTrue(beyondGlass, "somewhere the light of a room comes through a shut glazed door from farther than the room is drawn");
        }

        [Test]
        public void ARoomAStraightLineReachesIsSeenAndMostOfTheHouseIsNot()
        {
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                var rooms = plan.Rooms.Where(r => r.Area >= 6f).ToList();
                var rng = new System.Random(l.Seed);
                float share = 0f;
                int looks = 0;
                for (int k = 0; k < 40; k++)
                {
                    var a = rooms[rng.Next(rooms.Count)];
                    Assert.IsTrue(sight.See(EyeIn(a), seen), $"{name}: an eye in room {a.Id} is inside");
                    Assert.IsTrue(seen[a.Id], $"{name}: the eye's own room {a.Id}");
                    var from = new Vector2(a.Center.x, a.Center.z);
                    foreach (var b in rooms)
                    {
                        if (b.Floor != a.Floor || b == a) continue;
                        if (plan.CanSee(a.Floor, from, new Vector2(b.Center.x, b.Center.z)))
                            Assert.IsTrue(seen[b.Id], $"{name}: room {b.Id} ({b.Type}) is in plain sight of room {a.Id} ({a.Type})");
                    }
                    foreach (var d in l.Doorways)
                        if (d.RoomA == a.Id && d.RoomB >= 0 && d.Floor == a.Floor && (new Vector2(d.Position.x, d.Position.z) - from).magnitude < RoomSight.NearDoor - 0.1f)
                            Assert.IsTrue(seen[d.RoomB], $"{name}: the room behind a doorway by the eye in room {a.Id}");
                    share += seen.Count(s => s) / (float)seen.Length;
                    looks++;
                }
                Assert.Less(share / looks, 0.4f, $"{name}: the share of the house an eye sees into, on average");
            }
        }

        /// <summary>Shut doors hide the rooms behind them — but never the eye's own room, and a door with a slot only from afar.</summary>
        [Test]
        public void ShutDoorsHideTheRoomsBehindThem()
        {
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var sight = new RoomSight(l);
                bool[] open = new bool[sight.Rooms], shut = new bool[sight.Rooms], slot = new bool[sight.Rooms];
                var blind = new byte[sight.Openings];
                var slots = new byte[sight.Openings];
                for (int i = 0; i < blind.Length; i++)
                    if (plan.Openings[i].Kind == EdgeType.Door) { blind[i] = RoomSight.Shut; slots[i] = RoomSight.ShutSlot; }
                var rooms = plan.Rooms.Where(r => r.Area >= 6f).ToList();
                var rng = new System.Random(l.Seed + 1);
                float shareOpen = 0f, shareShut = 0f;
                for (int k = 0; k < 30; k++)
                {
                    var a = rooms[rng.Next(rooms.Count)];
                    sight.See(EyeIn(a), open);
                    sight.See(EyeIn(a), shut, blind);
                    sight.See(EyeIn(a), slot, slots);
                    Assert.IsTrue(shut[a.Id], $"{name}: the eye's own room {a.Id} behind shut doors");
                    for (int i = 0; i < open.Length; i++)
                    {
                        if (shut[i]) Assert.IsTrue(slot[i], $"{name}: room {i} seen past blind doors is seen past doors with a slot");
                        if (slot[i]) Assert.IsTrue(open[i], $"{name}: room {i} seen past shut doors is seen past open ones");
                    }
                    shareOpen += open.Count(s => s);
                    shareShut += shut.Count(s => s);
                }
                // (an office of open plans and open passages has fewer doors to shut than a hospital)
                Assert.Less(shareShut, shareOpen * 0.9f, $"{name}: rooms seen with every door shut ({shareShut}) against every door open ({shareOpen})");
            }
        }

        [Test]
        public void AStairShowsTheStoreyItLeadsTo()
        {
            foreach (var l in Houses())
            {
                var sight = new RoomSight(l);
                var seen = new bool[sight.Rooms];
                foreach (var s in l.Stairs)
                {
                    if (s.Room < 0 || s.RoomAbove < 0) continue;
                    sight.See(EyeIn(l.Plan.Rooms[s.Room]), seen);
                    Assert.IsTrue(seen[s.RoomAbove], $"{l.Seed}/{l.LevelIndex}: from the foot of a stair in room {s.Room}, the room it arrives in");
                    sight.See(EyeIn(l.Plan.Rooms[s.RoomAbove]), seen);
                    Assert.IsTrue(seen[s.Room], $"{l.Seed}/{l.LevelIndex}: from the head of a stair in room {s.RoomAbove}, the room it starts in");
                }
            }
        }

        /// <summary>
        /// A whole slab hides the storeys over and under the eye; a hole knocked in it shows the rooms at its ends — as the eye
        /// stands by it, and from across the room (2026-12-17: every slab counted as open).
        /// </summary>
        [Test]
        public void AStoreyShowsThroughAHoleInItsSlabOnly()
        {
            int whole = 0;
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var plan = l.Plan;
                var seen = new bool[plan.Rooms.Count];
                foreach (var r in plan.Rooms.Where(r => r.Floor + 1 < l.Floors && r.Levels <= 1 && r.Area >= 6f))
                {
                    var at = new Vector2(r.Center.x, r.Center.z);
                    var c = HousePlan.CellOf(at);
                    if (plan.IdAt(r.Floor, c.x, c.y) != r.Id || plan.KindAt(r.Floor + 1, c.x, c.y) != CellKind.Room) continue;
                    int above = plan.IdAt(r.Floor + 1, c.x, c.y);
                    var sight = new RoomSight(l);
                    sight.See(EyeIn(r), seen);
                    if (seen[above]) continue; // (a stair, a lift or an atrium shows it: not this test's)
                    whole++;
                    sight.Cut(r.Floor + 1, new Rect(at.x - 0.5f, at.y - 0.5f, 1f, 1f));
                    sight.See(EyeIn(r), seen);
                    Assert.IsTrue(seen[above], $"{name}: from under a hole in room {r.Id}'s ceiling, room {above} over it");
                    sight.See(new Vector3(at.x, LevelLayout.FloorY(r.Floor + 1) + 1.6f, at.y), seen);
                    Assert.IsTrue(seen[r.Id], $"{name}: from over a hole in room {above}'s floor, room {r.Id} under it");
                }
            }
            Assert.Greater(whole, 20, "rooms with a whole slab over them do not see the storey above");
        }

        /// <summary>
        /// A grate opens into the duct: crawling over it (the eye then stands within the slab, on the storey above by its
        /// height) the room under it shows, and from that room the duct's deck over the grate is drawn (2026-12-17, a review).
        /// </summary>
        [Test]
        public void AGrateShowsTheRoomUnderItAndTheDuctOverIt()
        {
            int grates = 0;
            foreach (var l in Houses())
            {
                string name = $"{l.Seed}/{l.LevelIndex}";
                var sight = new RoomSight(l);
                var seen = new bool[l.Plan.Rooms.Count];
                var rooms = new List<int>();
                var yard = new List<int>();
                for (int f = 0; f < l.Vents.Count && f + 1 < l.Floors; f++)
                    foreach (var g in l.Vents[f].Grates)
                    {
                        if (g.Room < 0) continue;
                        grates++;
                        float duct = LevelLayout.FloorY(f + 1) - LevelMetrics.SlabThickness;
                        foreach (float height in new[] { 0.5f, 0.95f, 1.3f }) // (lying, crouched, the highest there is room for)
                        {
                            if (!sight.See(new Vector3(g.Position.x, duct + height, g.Position.z), seen)) continue; // (no storey over it: the street's look)
                            Assert.IsTrue(seen[g.Room], $"{name}: room {g.Room} under the grate at {g.Position}, the eye {height} m up in the duct");
                        }
                        var deck = new Bounds(new Vector3(g.Position.x, LevelLayout.FloorY(f + 1) - LevelMetrics.DeckThickness / 2f, g.Position.z), new Vector3(2f, LevelMetrics.DeckThickness, 2f));
                        Assert.IsTrue(sight.Under(deck, rooms, yard), name);
                        CollectionAssert.Contains(rooms, g.Room, $"{name}: the deck over room {g.Room}'s grate");
                        if (l.Plan.Rooms[g.Room].Levels > 1) continue;
                        var wall = new Bounds(new Vector3(g.Position.x, LevelLayout.FloorY(f + 1) + LevelMetrics.WallHeight / 2f, g.Position.z), new Vector3(2f, LevelMetrics.WallHeight, 2f));
                        sight.Under(wall, rooms, yard);
                        CollectionAssert.DoesNotContain(rooms, g.Room, $"{name}: a wall of the storey over room {g.Room}'s grate");
                    }
            }
            Assert.Greater(grates, 20, "grates between storeys");
        }

        [Test]
        public void FromTheStreetEverythingShows()
        {
            foreach (var l in Houses())
            {
                var sight = new RoomSight(l);
                Assert.IsFalse(sight.See(new Vector3(-6f, 1.6f, -6f), new bool[sight.Rooms]), $"{l.Seed}/{l.LevelIndex}: an eye on the street");
            }
        }
    }
}
