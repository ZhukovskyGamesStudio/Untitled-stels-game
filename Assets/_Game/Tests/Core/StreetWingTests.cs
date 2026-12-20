using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital floor laid out as one street wing from its brief (Docs/ProgramFirstGenerator.md, stage 2): every room of the
    /// brief gets a rectangle of its size off the one corridor, the departments in the brief's order, the stairs at both ends.
    /// </summary>
    public class StreetWingTests
    {
        const int Seeds = 120;
        const float Cell = HousePlan.Res * HousePlan.Res;

        static IEnumerable<(HouseBrief brief, WingPlan wing)> Wings()
        {
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var b = HospitalBrief.Of(seed);
                for (int f = 0; f < b.Floors; f++) yield return (b, StreetWing.Plan(b, f));
            }
        }

        static string Name(HouseBrief b, WingPlan w) => $"hospital {b.Seed} floor {w.Floor}";

        [Test]
        public void TheSameBriefGivesTheSameWing()
        {
            static string Dump(WingPlan w) => string.Join("\n", w.Spaces.Select(s =>
                $"{s.Kind} {s.Rect} {s.Side} {s.Room?.Type} {s.Room?.Area} {s.Department?.Unit} {s.Department?.Order}"));
            for (int seed = 1; seed <= 10; seed++)
            {
                HouseBrief a = HospitalBrief.Of(seed), b = HospitalBrief.Of(seed);
                for (int f = 0; f < a.Floors; f++)
                    Assert.AreEqual(Dump(StreetWing.Plan(a, f)), Dump(StreetWing.Plan(b, f)), $"hospital {seed} floor {f}");
            }
        }

        [Test]
        public void EverySpaceIsInsideTheWingOffTheCorridorAndNoneOverlap()
        {
            foreach (var (b, w) in Wings())
            {
                var taken = new int[w.Length, w.Width];
                var corridor = w.Corridor;
                foreach (var s in w.Spaces)
                {
                    var r = s.Rect;
                    Assert.IsTrue(r.width > 0 && r.height > 0 && r.xMin >= 0 && r.yMin >= 0 && r.xMax <= w.Length && r.yMax <= w.Width, $"{Name(b, w)}: {s} outside");
                    Assert.IsTrue(r.yMax == corridor.yMin || r.yMin == corridor.yMax || r.yMax == w.Width && r.yMin == 0, $"{Name(b, w)}: {s} off the corridor");
                    for (int x = r.xMin; x < r.xMax; x++)
                        for (int z = r.yMin; z < r.yMax; z++)
                        {
                            Assert.IsFalse(corridor.Contains(new Vector2Int(x, z)), $"{Name(b, w)}: {s} in the corridor");
                            Assert.AreEqual(0, taken[x, z]++, $"{Name(b, w)}: {s} overlaps");
                        }
                }
                // both sides filled to the end: rooms, spare, the lobby or a core everywhere off the corridor
                for (int x = 0; x < w.Length; x++)
                    for (int z = 0; z < w.Width; z++)
                        if (!corridor.Contains(new Vector2Int(x, z))) Assert.AreEqual(1, taken[x, z], $"{Name(b, w)}: a hole at {x},{z}");
            }
        }

        [Test]
        public void EveryRoomOfTheFloorHasItsPlaceAtItsSize()
        {
            foreach (var (b, w) in Wings())
            {
                var placed = w.Spaces.Where(s => s.Kind == WingSpaceKind.Room).ToList();
                var wanted = b.Departments.Where(d => d.Floor == w.Floor).SelectMany(d => d.Rooms).ToList();
                CollectionAssert.AreEquivalent(wanted, placed.Select(s => s.Room), $"{Name(b, w)}: the rooms");
                foreach (var s in placed)
                {
                    float column = s.Rect.height * Cell, narrowest = 5 * column; // MinRoomWidth 2.5 m
                    Assert.GreaterOrEqual(s.Area, s.Room.Area - 0.01f, $"{Name(b, w)}: {s} smaller than the brief's {s.Room.Area}");
                    Assert.LessOrEqual(s.Area, Mathf.Max(s.Room.MaxArea, s.Room.Area + column, narrowest) + 0.01f, $"{Name(b, w)}: {s} bigger than {s.Room.MaxArea}");
                    CollectionAssert.Contains(s.Department.Rooms, s.Room, $"{Name(b, w)}: {s} in the wrong department");
                    if (s.Room.Depth == DepthClass.Deep) Assert.AreEqual(1, s.Side, $"{Name(b, w)}: {s} deep on the shallow side");
                }
            }
        }

        [Test]
        public void TheDepartmentsRunInTheBriefsOrderOnBothSides()
        {
            foreach (var (b, w) in Wings())
                for (int side = 0; side < 2; side++)
                {
                    var orders = w.Spaces.Where(s => s.Kind == WingSpaceKind.Room && s.Side == side).OrderBy(s => s.Rect.x).Select(s => s.Department.Order).ToList();
                    for (int i = 1; i < orders.Count; i++) Assert.LessOrEqual(orders[i - 1], orders[i], $"{Name(b, w)}: side {side} out of order");
                    // a department's dead rooms end its run on the side
                    foreach (var run in w.Spaces.Where(s => s.Kind == WingSpaceKind.Room && s.Side == side).OrderBy(s => s.Rect.x).GroupBy(s => s.Department))
                    {
                        var dead = run.Select(s => s.Room.Dead).ToList();
                        Assert.IsTrue(dead.SkipWhile(d => !d).All(d => d), $"{Name(b, w)}: {run.Key.Unit} has a dead room before a living one");
                    }
                }
        }

        [Test]
        public void StairsCloseBothEndsTheLiftBesideTheLobbyAndTheLobbyOnTheGroundFloor()
        {
            foreach (var (b, w) in Wings())
            {
                var stairs = w.Spaces.Where(s => s.Kind == WingSpaceKind.Stairs).ToList();
                Assert.AreEqual(2, stairs.Count, $"{Name(b, w)}: stairs");
                Assert.AreEqual(0, stairs.Min(s => s.Rect.xMin), $"{Name(b, w)}: no stairs at the start");
                Assert.AreEqual(w.Length, stairs.Max(s => s.Rect.xMax), $"{Name(b, w)}: no stairs at the end");
                var start = stairs.First(s => s.Rect.xMin == 0);
                Assert.AreEqual((1, w.FrontDepth + w.CorridorWidth), (start.Side, start.Rect.yMin), $"{Name(b, w)}: the start's stairs not on the back");
                Assert.AreEqual(w.Width, stairs.First(s => s.Rect.xMax == w.Length).Rect.height, $"{Name(b, w)}: the far stairs not across the wing");
                var lift = w.Spaces.Where(s => s.Kind == WingSpaceKind.Lift).ToList();
                Assert.AreEqual(1, lift.Count, $"{Name(b, w)}: lift");
                Assert.AreEqual((start.Rect.xMax, start.Rect.yMin), (lift[0].Rect.xMin, lift[0].Rect.yMin), $"{Name(b, w)}: the lift not beside the start's stairs");
                var lobby = w.Spaces.Where(s => s.Kind == WingSpaceKind.Lobby).ToList();
                Assert.AreEqual(w.Floor == 0 ? 1 : 0, lobby.Count, $"{Name(b, w)}: lobby");
                if (lobby.Count == 1)
                {
                    Assert.AreEqual((0, 0), (lobby[0].Rect.xMin, lobby[0].Side), $"{Name(b, w)}: the lobby not at the start of the front");
                    Assert.GreaterOrEqual(lobby[0].Area + 0.01f, b.Profile.LobbyFront * b.Profile.LobbyDepth, $"{Name(b, w)}: the lobby too small");
                }
            }
        }

        [Test]
        public void TheWingIsHospitalSizedAndLittleIsLeftSpare()
        {
            var spare = new List<float>();
            foreach (var (b, w) in Wings())
            {
                float width = w.Width * HousePlan.Res, length = w.Length * HousePlan.Res;
                Assert.That(width, Is.InRange(14f, 22f), $"{Name(b, w)}: {width} m across");
                Assert.That(length, Is.InRange(30f, 260f), $"{Name(b, w)}: {length} m long");
                Assert.LessOrEqual(w.SpareShare, 0.12f, $"{Name(b, w)}: spare");
                spare.Add(w.SpareShare);
            }
            Assert.LessOrEqual(spare.Average(), 0.03f, "spare on average");
        }
    }
}
