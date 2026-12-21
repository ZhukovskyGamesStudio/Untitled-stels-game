using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Hospitals laid out program first (<see cref="BuildingSettings.ProgramFirstHospitals"/>: the brief, the building,
    /// <see cref="BuildingLevel"/>; Docs/ProgramFirstGenerator.md, stage 4) go through the whole level generator: every room
    /// reached, the floors joined by stairs in their halls, the lifts onto corridors, the street doors, the rooms of the brief.
    /// </summary>
    public class ProgramFirstHospitalTests
    {
        const int Count = 12;

        static BuildingSettings Settings => new() { ProgramFirstHospitals = true };

        static List<(TestHouses.Spec spec, LevelLayout l)> s_Houses;

        static List<(TestHouses.Spec spec, LevelLayout l)> Houses()
        {
            if (s_Houses != null) return s_Houses;
            var specs = TestHouses.FirstKeys(HouseKind.Hospital, Count, seed => 2 + seed % 4)
                .Select(k => new TestHouses.Spec(k.Seed, k.Level, Settings)).ToList();
            var houses = TestHouses.Many(specs);
            s_Houses = specs.Zip(houses, (s, l) => (s, l)).ToList();
            return s_Houses;
        }

        static IEnumerable<int> Neighbours(LevelLayout l, int room) => l.Neighbours(room);

        [Test]
        public void EveryRoomIsReachedFromTheLobby()
        {
            foreach (var (spec, l) in Houses())
            {
                var seen = new HashSet<int> { l.LobbyRoom };
                var queue = new Queue<int>();
                queue.Enqueue(l.LobbyRoom);
                while (queue.Count > 0)
                    foreach (int n in Neighbours(l, queue.Dequeue()))
                        if (seen.Add(n)) queue.Enqueue(n);
                var lost = l.Rooms.Where(r => r.Id != l.HiddenRoom && !seen.Contains(r.Id)).Select(r => $"{r.Type} {r.Area:0} m² floor {r.Floor}").ToList();
                Assert.IsEmpty(lost, $"hospital {spec.Seed}: rooms out of reach");
                Assert.AreEqual(HouseKind.Hospital, l.Kind, $"hospital {spec.Seed}");
                Assert.AreEqual(HospitalBrief.Of(spec.Seed, Settings).Floors, l.Floors, $"hospital {spec.Seed}: the brief's floors");
            }
        }

        [Test]
        public void TheFloorsAreJoinedByStairsInTheirHalls()
        {
            foreach (var (spec, l) in Houses())
            {
                for (int f = 0; f + 1 < l.Floors; f++)
                    Assert.GreaterOrEqual(l.Stairs.Count(s => s.Floor == f), f + 2 < l.Floors ? 2 : 1, $"hospital {spec.Seed}: stairs up from floor {f}");
                foreach (var s in l.Stairs)
                {
                    Assert.AreEqual(RoomType.Hall, l.Plan.Rooms[s.Room].Type, $"hospital {spec.Seed}: a stair in a hall");
                    // its two ends on its halls' free floor (not against a wall, not on a stair), and no stair starting where
                    // the one below comes up through the slab
                    var (bottom, top) = LevelLayout.StairEnds(s);
                    Assert.AreEqual(s.Room, l.Plan.SpaceAt(s.Floor, new Vector2(bottom.x, bottom.z)), $"hospital {spec.Seed}: stair {s.Floor}'s foot off its hall");
                    Assert.AreEqual(s.RoomAbove, l.Plan.SpaceAt(s.Floor + 1, new Vector2(top.x, top.z)), $"hospital {spec.Seed}: stair {s.Floor}'s head off its hall");
                    foreach (var o in l.Stairs)
                    {
                        if (o.Floor == s.Floor + 1)
                            Assert.IsFalse(StairHoles.StairArea(o, -0.05f).Overlaps(StairHoles.HoleOf(s)), $"hospital {spec.Seed}: stair {o.Floor} over the hole of stair {s.Floor}");
                        if (o.Floor == s.Floor && !o.Equals(s))
                        {
                            Assert.IsFalse(StairHoles.StairArea(o, 0f).Contains(new Vector2(bottom.x, bottom.z)), $"hospital {spec.Seed}: stair {s.Floor}'s foot on another stair");
                        }
                        if (o.Floor == s.Floor + 1)
                            Assert.IsFalse(StairHoles.StairArea(o, 0f).Contains(new Vector2(top.x, top.z)), $"hospital {spec.Seed}: stair {s.Floor}'s head on the next stair");
                    }
                    var a = StairHoles.StairArea(s, -0.1f);
                    for (float x = a.xMin; x <= a.xMax; x += 0.5f)
                        for (float z = a.yMin; z <= a.yMax; z += 0.5f)
                        {
                            Assert.AreEqual(s.Room, l.Plan.SpaceAt(s.Floor, new Vector2(x, z)), $"hospital {spec.Seed}: stair {s.Floor} at {x},{z}");
                            Assert.AreEqual(s.RoomAbove, l.Plan.SpaceAt(s.Floor + 1, new Vector2(x, z)), $"hospital {spec.Seed}: arrival {s.Floor + 1} at {x},{z}");
                        }
                }
            }
        }

        [Test]
        public void TheLiftsOpenOntoCorridorsAndTheMainDoorsIntoTheLobby()
        {
            foreach (var (spec, l) in Houses())
            {
                var plan = l.Plan;
                Assert.GreaterOrEqual(plan.Lifts.Count, 1, $"hospital {spec.Seed}: lifts");
                Assert.IsTrue(LiftPlanner.LandingsOpen(plan), $"hospital {spec.Seed}: a lift opens into no corridor");
                for (int f = 0; f < l.Floors; f++)
                    Assert.AreEqual(plan.Lifts.Count, plan.Openings.Count(o => o.Kind == EdgeType.Lift && plan.Walls[o.Wall].Floor == f), $"hospital {spec.Seed} floor {f}: lift doors");
                var main = plan.Openings.Where(o => o.Street == StreetDoor.Main).ToList();
                Assert.IsNotEmpty(main, $"hospital {spec.Seed}: no main door");
                foreach (var o in main) Assert.AreEqual(l.LobbyRoom, Mathf.Max(plan.Walls[o.Wall].RoomA, plan.Walls[o.Wall].RoomB), $"hospital {spec.Seed}: the main door not the lobby's");
            }
        }

        [Test]
        public void TheRoomsAreTheBriefsInTheirDepartments()
        {
            foreach (var (spec, l) in Houses())
            {
                var brief = HospitalBrief.Of(spec.Seed, Settings);
                for (int f = 0; f < l.Floors; f++)
                {
                    var rooms = l.Rooms.Where(r => r.Floor == f && r.Type is not (RoomType.Corridor or RoomType.Hall or RoomType.Lobby)).ToList();
                    foreach (var unit in brief.Departments.Where(d => d.Floor == f).Select(d => d.Unit).Distinct())
                    {
                        int want = brief.Departments.Where(d => d.Floor == f && d.Unit == unit).Sum(d => d.Rooms.Count);
                        Assert.GreaterOrEqual(rooms.Count(r => r.Unit == unit), want, $"hospital {spec.Seed} floor {f}: {unit}'s rooms");
                    }
                    Assert.IsTrue(rooms.All(r => r.Unit != HospitalUnit.None), $"hospital {spec.Seed} floor {f}: a room of no department");
                    Assert.AreEqual(1, l.Rooms.Count(r => r.Floor == f && r.Type == RoomType.Corridor), $"hospital {spec.Seed} floor {f}: one corridor network");
                    foreach (var r in l.Rooms.Where(r => r.Floor == f))
                    {
                        Assert.Greater(r.Area, 5f, $"hospital {spec.Seed} floor {f}: {r.Type} too small");
                        Assert.AreEqual(r, l.Plan.RoomAt(r.Center), $"hospital {spec.Seed} floor {f}: {r.Type}'s centre outside it");
                    }
                }
                foreach (var o in l.Plan.Openings.Where(o => o.Kind != EdgeType.Open))
                {
                    var w = l.Plan.Walls[o.Wall];
                    Assert.IsTrue(o.At - o.Width / 2f >= 0.2f - 1e-3f && o.At + o.Width / 2f <= w.Length - 0.2f + 1e-3f, $"hospital {spec.Seed}: a {o.Kind} off its wall");
                }
            }
        }
    }
}
