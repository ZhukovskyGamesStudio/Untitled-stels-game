using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Partly lit rooms (the trial of 2026-12-24): the panels that burn hang over what the room is for, the strongest of
    /// them lights with shadows of their own; a room with nothing that draws the light burns its middle panel, as before.
    /// </summary>
    public class CeilingFocusTests
    {
        static List<Vector2> Grid(Rect room, float pitch)
        {
            var spots = new List<Vector2>();
            CeilingGrid.Points(room, pitch, spots);
            return spots;
        }

        static int Nearest(IReadOnlyList<Vector2> spots, Vector2 to)
        {
            int best = 0;
            for (int i = 1; i < spots.Count; i++)
                if ((spots[i] - to).sqrMagnitude < (spots[best] - to).sqrMagnitude) best = i;
            return best;
        }

        [Test]
        public void TheLightBurnsOverWhatTheRoomIsFor()
        {
            var spots = Grid(new Rect(0f, 0f, 9f, 6f), 3f); // three by two
            Assert.AreEqual(6, spots.Count);
            var bench = new Vector2(7.4f, 1.6f);
            var picks = CeilingFocus.Pick(spots, new[] { new CeilingFocus.Subject(bench, 3f) }, 1);
            Assert.AreEqual(new[] { Nearest(spots, bench) }, picks, "the panel over the bench, not the middle one");
            // what the room is for outweighs a seat by the door
            var seat = new Vector2(1.4f, 4.6f);
            var two = new[] { new CeilingFocus.Subject(seat, 1f), new CeilingFocus.Subject(bench, 3f) };
            Assert.AreEqual(Nearest(spots, bench), CeilingFocus.Pick(spots, two, 1)[0], "the heavier piece takes the one panel");
            // a second panel goes to what the first left in the dark, and no third burns over nothing
            var both = CeilingFocus.Pick(spots, two, 3);
            CollectionAssert.AreEqual(new[] { Nearest(spots, bench), Nearest(spots, seat) }, both);
            // two pieces under one panel take one
            var pair = new[] { new CeilingFocus.Subject(bench, 3f), new CeilingFocus.Subject(bench + new Vector2(0.6f, 0.3f), 2f) };
            Assert.AreEqual(1, CeilingFocus.Pick(spots, pair, 3).Length, "one panel lights both");
            // a room in use burns a second panel by the same bench, not one over the empty floor
            var inUse = CeilingFocus.Pick(spots, new[] { new CeilingFocus.Subject(bench, 3f) }, 2, 2);
            Assert.AreEqual(2, inUse.Length);
            Assert.AreEqual(Nearest(spots, bench), inUse[0]);
            var others = Enumerable.Range(0, spots.Count).Where(i => i != inUse[0]).OrderBy(i => (spots[i] - bench).magnitude).ToArray();
            Assert.AreEqual(others[0], inUse[1], "the next nearest to the bench");
            Assert.AreEqual(1, CeilingFocus.Pick(spots, pair, 1, 2).Length, "never more than the most");
            // with nothing to light: the middle panel and its nearest neighbour
            var bare = CeilingFocus.Pick(spots, null, 2, 2);
            Assert.AreEqual(2, bare.Length);
            Assert.That((spots[bare[0]] - spots[bare[1]]).magnitude, Is.EqualTo(3f).Within(0.01f), "the second hangs next to the first");
        }

        [Test]
        public void ARoomWithNothingToLightBurnsItsMiddlePanelAsBefore()
        {
            foreach (var room in new[] { new Rect(0f, 0f, 9f, 6f), new Rect(2f, 3f, 12f, 3f), new Rect(0f, 0f, 3f, 3f), new Rect(0f, 0f, 9f, 9f) })
            {
                var spots = Grid(room, 3f);
                CeilingGrid.Keys(spots, 6.5f, out int first);
                CollectionAssert.AreEqual(new[] { first }, CeilingFocus.Pick(spots, new CeilingFocus.Subject[0], 2), $"{room}: the middle panel");
                CollectionAssert.AreEqual(new[] { first }, CeilingFocus.Pick(spots, null, 1));
            }
            Assert.IsEmpty(CeilingFocus.Pick(new List<Vector2>(), null, 1));
            Assert.IsEmpty(CeilingFocus.Pick(Grid(new Rect(0f, 0f, 9f, 6f), 3f), null, 0));
        }

        [Test]
        public void ThePanelsNamedAsBurningAreTheFirstWithShadowsOfTheirOwn()
        {
            var settings = new CeilingGridSettings();
            var spots = Grid(new Rect(0f, 0f, 24f, 14f), settings.WorkPitch);
            var burning = new[] { spots.Count - 1, 3 };
            var keys = CeilingGrid.Keys(spots, settings.KeyReach, out int first, burning);
            Assert.AreEqual(burning[0], first, "the first of them is the one left on");
            foreach (int b in burning) Assert.IsTrue(keys[b], $"panel {b} burns: a light of its own");
            for (int i = 0; i < spots.Count; i++)
                Assert.IsTrue(Enumerable.Range(0, spots.Count).Any(k => keys[k] && (spots[k] - spots[i]).magnitude <= settings.KeyReach + 1e-3f), $"panel {i} hangs near one with shadows");
            CollectionAssert.AreEqual(CeilingGrid.Keys(spots, settings.KeyReach, out int plain), CeilingGrid.Keys(spots, settings.KeyReach, out int same, new int[0]), "none burning: as before");
            Assert.AreEqual(plain, same);
        }

        [Test]
        public void ARoomFoundLitBurnsAShareOfItsGrid()
        {
            var s = new CeilingGridSettings();
            Assert.AreEqual(0, CeilingGrid.TaskCount(0, s));
            Assert.AreEqual(1, CeilingGrid.TaskCount(1, s));
            Assert.AreEqual(2, CeilingGrid.TaskCount(2, s), "a small office in use: both of its two");
            Assert.AreEqual(2, CeilingGrid.TaskCount(3, s), "more than the one panel of a room left dark");
            Assert.AreEqual(2, CeilingGrid.TaskCount(6, s));
            Assert.AreEqual(1, CeilingGrid.TaskCount(6, new CeilingGridSettings { TaskLeast = 1, TaskShare = 0.1f }));
            Assert.AreEqual(5, CeilingGrid.TaskCount(12, s));
            Assert.AreEqual(12, CeilingGrid.TaskCount(12, new CeilingGridSettings { TaskShare = 3f }), "never more than hang");
            // corridors and rooms that never sleep keep their own states
            var before = new CeilingGridSettings { Focus = false };
            for (int room = 0; room < 400; room++)
            {
                Assert.AreNotEqual(CeilingState.Task, CeilingGrid.StateOf(RoomType.Corridor, DangerZone.Red, 9, room, s), "a corridor has nothing to light");
                Assert.AreEqual(CeilingState.Full, CeilingGrid.StateOf(RoomType.Server, DangerZone.Red, 9, room, s));
                Assert.AreEqual(CeilingGrid.StateOf(RoomType.Corridor, DangerZone.Red, 9, room, before), CeilingGrid.StateOf(RoomType.Corridor, DangerZone.Red, 9, room, s));
                Assert.AreNotEqual(CeilingState.Task, CeilingGrid.StateOf(RoomType.Lab, DangerZone.Red, 9, room, before), "without the trial: as before");
            }
        }

        [Test]
        public void ARoomsGridIsLaidAmongThePanelsThatWork()
        {
            var s = new CeilingGridSettings();
            var spots = Grid(new Rect(0f, 0f, 9f, 6f), 3f);
            var bench = new[] { new CeilingFocus.Subject(new Vector2(7.2f, 1.6f), 3f) };
            int over = Nearest(spots, bench[0].At);
            bool[] all = Enumerable.Repeat(true, spots.Count).ToArray(), keys = new bool[spots.Count], picked = new bool[spots.Count];
            CeilingGrid.Lay(spots, all, RoomType.Lab, CeilingState.Single, bench, s, keys, picked, out int first);
            Assert.AreEqual(over, first, "the panel left on hangs over the bench");
            Assert.IsTrue(keys[first], "and is a light of its own");
            Assert.IsTrue(picked.Count(p => p) == 1 && picked[first], "one chosen: the one left on");
            // its tube is dead: the nearest one that works (2.7 m off, out of a panel's reach), and the dead one is nothing
            var works = (bool[])all.Clone();
            works[over] = false;
            CeilingGrid.Lay(spots, works, RoomType.Lab, CeilingState.Single, bench, s, keys, picked, out int next);
            Assert.AreNotEqual(over, next);
            Assert.AreEqual(Enumerable.Range(0, spots.Count).Where(i => i != over).OrderBy(i => (spots[i] - bench[0].At).magnitude).First(), next);
            Assert.IsFalse(keys[over] || picked[over], "a dead panel neither burns nor casts shadows");
            // found lit: two by the bench, both lights of their own
            CeilingGrid.Lay(spots, all, RoomType.Lab, CeilingState.Task, bench, s, keys, picked, out first);
            Assert.AreEqual(2, picked.Count(p => p));
            Assert.IsTrue(picked[over] && first == over);
            for (int k = 0; k < spots.Count; k++)
                if (picked[k]) Assert.IsTrue(keys[k], "two burn: both lights of their own");
            // a hall of desks found lit: many burn, but only the two strongest are made lights of their own for it
            var hall = Grid(new Rect(0f, 0f, 24f, 14f), s.WorkPitch);
            var desks = new List<CeilingFocus.Subject>();
            for (float x = 2f; x < 23f; x += 3f)
                for (float z = 2f; z < 13f; z += 3.5f) desks.Add(new CeilingFocus.Subject(new Vector2(x, z), 3f));
            bool[] hallAll = Enumerable.Repeat(true, hall.Count).ToArray(), hallKeys = new bool[hall.Count], hallPicked = new bool[hall.Count];
            CeilingGrid.Lay(hall, hallAll, RoomType.OpenSpace, CeilingState.Task, desks, s, hallKeys, hallPicked, out first);
            Assert.That(hallPicked.Count(p => p), Is.InRange(8, CeilingGrid.TaskCount(hall.Count, s)), "lit over its desks, not its whole grid");
            int plainKeys = CeilingGrid.Keys(hall, s.KeyReach, out _).Count(k => k);
            Assert.LessOrEqual(hallKeys.Count(k => k), plainKeys + CeilingGrid.FocusKeys, "no more shadow maps than a lit hall took, but for the two it burns first");
            Assert.IsTrue(hallPicked[first] && hallKeys[first]);
            // without the trial, in a corridor and in a fully lit room: nothing chosen, the keys from the middle
            var plain = CeilingGrid.Keys(spots, s.KeyReach, out int middle);
            foreach (var (type, state, settings) in new[] { (RoomType.Lab, CeilingState.Single, new CeilingGridSettings { Focus = false }),
                         (RoomType.Corridor, CeilingState.Night, s), (RoomType.Server, CeilingState.Full, s) })
            {
                CeilingGrid.Lay(spots, all, type, state, bench, settings, keys, picked, out first);
                Assert.AreEqual(middle, first, $"{type} {state}");
                CollectionAssert.AreEqual(plain, keys);
                Assert.IsFalse(picked.Any(p => p));
            }
            CeilingGrid.Lay(spots, new bool[spots.Count], RoomType.Lab, CeilingState.Task, bench, s, keys, picked, out first);
            Assert.AreEqual(-1, first, "nothing works: nothing burns");
            Assert.IsFalse(keys.Any(k => k) || picked.Any(p => p));
        }

        /// <summary>What a hospital and an office really hold: most rooms have something to light, and the panel left on hangs by it.</summary>
        [Test]
        public void InAHousesRoomsThePanelLeftOnHangsByWhatStandsThere()
        {
            foreach (var kind in new[] { HouseKind.Hospital, HouseKind.Office })
            {
                var l = TestHouses.OfKind(kind, 1);
                int rooms = 0, lit = 0, moved = 0;
                foreach (var r in l.Plan.Rooms)
                {
                    if (!CeilingGrid.Hangs(l, r) || CeilingGrid.Circulation(r.Type)) continue;
                    var spots = LevelGeometry.LightSpots(l, r);
                    var subjects = CeilingFocus.Subjects(l, r);
                    foreach (var s in subjects)
                    {
                        Assert.Greater(s.Weight, 0f);
                        Assert.AreSame(r, l.Plan.RoomAt(new Vector3(s.At.x, LevelLayout.FloorY(r.Floor) + 0.3f, s.At.y)), $"room {r.Id} ({r.Type}): a piece of another room draws its light");
                    }
                    int most = CeilingGrid.TaskCount(spots.Count, l.Ceiling), least = CeilingGrid.TaskLeast(spots.Count, l.Ceiling);
                    var picks = CeilingFocus.Pick(spots, subjects, most, least, l.Ceiling);
                    Assert.That(picks.Length, Is.InRange(least, most), $"room {r.Id} ({r.Type})");
                    Assert.AreEqual(picks.Length, picks.Distinct().Count(), "no panel twice");
                    rooms++;
                    CeilingGrid.Keys(spots, l.Ceiling.KeyReach, out int middle);
                    float reach = l.Ceiling.FocusReach;
                    bool near = subjects.Any(s => (s.At - spots[picks[0]]).magnitude <= reach);
                    if (near) lit++;
                    else if (subjects.Count == 0) Assert.AreEqual(middle, picks[0], $"room {r.Id} ({r.Type}): nothing draws the light — the middle one");
                    if (picks[0] != middle) moved++;
                    // every piece that draws the light and has a panel within reach is lit by one that burns, while panels are left
                    if (picks.Length < most)
                        foreach (var s in subjects)
                            if (spots.Any(p => (p - s.At).magnitude < reach * 0.9f))
                                Assert.IsTrue(picks.Any(k => (spots[k] - s.At).magnitude <= reach), $"room {r.Id} ({r.Type}): a piece at {s.At} left in the dark with panels to spare");
                }
                Assert.Greater(rooms, 10, $"{kind}: rooms with grids");
                Assert.Greater(lit, rooms * 0.6f, $"{kind}: most rooms have something the light belongs over ({lit} of {rooms})");
                TestContext.WriteLine($"{kind}: {rooms} rooms with grids, {lit} with a piece under the panel left on, in {moved} it is not the middle panel");
            }
        }
    }
}
