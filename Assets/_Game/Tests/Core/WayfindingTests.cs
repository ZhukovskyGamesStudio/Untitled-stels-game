using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital shows the way (user, 2026-12-20: players get lost in hospitals): the corridors take the colour of the department
    /// they run past, signs at the forks point to the departments, the stairs and the way out, a stairwell shows its floor number,
    /// and the corridors meet the lobby (<c>Docs/HospitalWayfinding.md</c>, step C).
    /// </summary>
    public class WayfindingTests
    {
        static List<LevelLayout> Houses() => TestHouses.First(HouseKind.Hospital, 12, seed => 1 + seed % 4);

        static string Name(LevelLayout l) => $"{l.Seed}/{l.LevelIndex}";

        static bool InRoom(LevelLayout l, int f, int x, int z, out PlanRoom room)
        {
            room = null;
            var plan = l.Plan;
            if (!plan.InRange(f, x, z) || plan.KindAt(f, x, z) != CellKind.Room) return false;
            int id = plan.IdAt(f, x, z);
            if (id < 0 || id >= plan.Rooms.Count) return false;
            room = plan.Rooms[id];
            return true;
        }

        [Test]
        public void ACorridorTakesTheColourOfTheDepartmentItRunsPast()
        {
            int beside = 0, own = 0;
            foreach (var l in Houses())
            {
                var w = Wayfinding.Of(l);
                Assert.IsNotNull(w, $"{Name(l)}: a hospital shows the way");
                var plan = l.Plan;
                if (!plan.Rooms.Any(r => r.Unit != HospitalUnit.None))
                {
                    // a clinic has no departments: no colours and no signs, but its floors are numbered
                    Assert.AreEqual(0, w.Posts.Count, $"{Name(l)}: a clinic's signs");
                    Assert.AreEqual(HospitalUnit.None, w.UnitAt(plan.Ground, HousePlan.CellCenter(plan.NX / 2, plan.NZ / 2)), Name(l));
                    continue;
                }
                for (int f = plan.Ground; f < plan.Floors; f++)
                    for (int x = 0; x < plan.NX; x++)
                        for (int z = 0; z < plan.NZ; z++)
                        {
                            if (!InRoom(l, f, x, z, out var room) || room.Type != RoomType.Corridor) continue;
                            var unit = w.UnitAt(f, HousePlan.CellCenter(x, z));
                            Assert.AreNotEqual(HospitalUnit.None, unit, $"{Name(l)} floor {f} ({x}, {z}): every corridor has a colour");
                            // a corridor cell beside one department's rooms only
                            var seen = new HashSet<HospitalUnit>();
                            foreach (var d in new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down })
                                if (InRoom(l, f, x + d.x, z + d.y, out var n) && n.Unit != HospitalUnit.None && n.Type is not (RoomType.Corridor or RoomType.Lobby or RoomType.Hall))
                                    seen.Add(n.Unit);
                            if (seen.Count != 1) continue;
                            beside++;
                            if (seen.Contains(unit)) own++;
                        }
            }
            Assert.Greater(beside, 1000, "corridor cells beside a department");
            Assert.GreaterOrEqual(own, beside * 0.9f, $"beside a department, its colour: {own} of {beside}");
        }

        [Test]
        public void AColourBandIsNeverShorterThanAMetre()
        {
            // a stripe of another colour too short to read joins its neighbour
            HospitalUnit At(float u) => u < 3f ? HospitalUnit.Ward : u < 3.4f ? HospitalUnit.Labs : u < 6f ? HospitalUnit.Ward : u < 6.2f ? HospitalUnit.None : HospitalUnit.Admin;
            var runs = Wayfinding.Runs(At, 0f, 9f);
            Assert.AreEqual(2, runs.Count, string.Join(" ", runs));
            Assert.AreEqual(HospitalUnit.Ward, runs[0].unit);
            Assert.AreEqual(HospitalUnit.Admin, runs[1].unit);
            Assert.AreEqual(0f, runs[0].a, 1e-4f);
            Assert.AreEqual(9f, runs[1].b, 1e-4f);
            Assert.AreEqual(runs[0].b, runs[1].a, 1e-4f, "the bands meet");
            Assert.IsTrue(runs.All(r => r.b - r.a >= 1f), string.Join(" ", runs));
        }

        [Test]
        public void FollowingTheSignsLeadsToTheDepartment()
        {
            int rows = 0, reached = 0, posts = 0, stairs = 0, exits = 0, floors = 0;
            var lost = new List<string>();
            foreach (var l in Houses())
            {
                var w = Wayfinding.Of(l);
                floors += l.Plan.Floors - l.Plan.Ground;
                for (int p = 0; p < w.Posts.Count; p++)
                {
                    var post = w.Posts[p];
                    posts++;
                    Assert.That(post.Rows.Count, Is.InRange(1, Wayfinding.MaxRows), $"{Name(l)}: a sign's rows");
                    Assert.AreEqual(post.Rows.Count, post.Rows.Select(r => (r.Target, r.Unit)).Distinct().Count(), $"{Name(l)}: a way once on a sign");
                    foreach (var row in post.Rows)
                    {
                        if (row.Target == WayTarget.Stairs) stairs++;
                        if (row.Target == WayTarget.Exit) { exits++; Assert.AreEqual(l.Plan.Ground, post.Floor, $"{Name(l)}: the way out is on the ground floor"); }
                        if (row.Target != WayTarget.Unit) continue;
                        rows++;
                        var why = Wayfinding.Follow(w, l, p, row);
                        if (why == null) reached++;
                        else if (lost.Count < 8) lost.Add($"{Name(l)} floor {post.Floor} at {post.Position.x:0.0},{post.Position.z:0.0} to {row.Unit}: {why}");
                    }
                }
            }
            Assert.GreaterOrEqual(posts, floors * 3, $"signs: {posts} on {floors} floors");
            Assert.Greater(stairs, posts / 3, "signs to the stairs");
            Assert.Greater(exits, 0, "signs to the way out");
            Assert.GreaterOrEqual(reached, rows * 0.9f, $"reached {reached} of {rows}:\n{string.Join("\n", lost)}");
        }

        [Test]
        public void AStairwellShowsItsFloorNumber()
        {
            int halls = 0, plates = 0;
            foreach (var l in Houses())
            {
                var w = Wayfinding.Of(l);
                var plan = l.Plan;
                var wanted = new HashSet<(int hall, int floor)>();
                foreach (var d in l.Doorways)
                {
                    if (d.Floor < plan.Ground || d.Exterior || d.Kind is not (EdgeType.Door or EdgeType.Open) || d.RoomA < 0 || d.RoomB < 0) continue;
                    var a = plan.Rooms[d.RoomA].Type;
                    var b = plan.Rooms[d.RoomB].Type;
                    if (a == RoomType.Hall && b is RoomType.Corridor or RoomType.Lobby) wanted.Add((d.RoomA, d.Floor));
                    else if (b == RoomType.Hall && a is RoomType.Corridor or RoomType.Lobby) wanted.Add((d.RoomB, d.Floor));
                }
                halls += wanted.Count;
                plates += w.Plates.Count;
                foreach (var p in w.Plates)
                {
                    Assert.AreEqual(p.Floor - plan.Ground + 1, p.Number, $"{Name(l)}: the ground floor is the first");
                    Assert.AreEqual(LevelLayout.FloorY(p.Floor) + Wayfinding.PlateY, p.Position.y, 1e-3f, $"{Name(l)}: at eye height");
                }
                Assert.LessOrEqual(w.Plates.Count, wanted.Count, $"{Name(l)}: one number a stairwell a floor");
            }
            // (a stairwell whose opening takes its whole short wall has no wall to hang one on)
            Assert.GreaterOrEqual(plates, halls * 0.75f, $"floor numbers: {plates} of {halls} stairwell floors");
        }

        [Test]
        public void TheLobbyMeetsTheMainCorridor()
        {
            int lobbies = 0, joined = 0;
            foreach (var l in Houses())
            {
                var plan = l.Plan;
                int f = plan.Ground;
                bool Walked(int id) => id >= 0 && plan.Rooms[id].Type is RoomType.Corridor or RoomType.Lobby or RoomType.Hall;
                var rooms = l.Rooms.Where(r => r.Floor <= f && r.Floor + r.Levels > f && Walked(r.Id)).Select(r => r.Id).ToList();
                var lobby = rooms.Where(id => plan.Rooms[id].Type == RoomType.Lobby).DefaultIfEmpty(-1).First();
                var corridors = rooms.Where(id => plan.Rooms[id].Type == RoomType.Corridor).ToList();
                if (lobby < 0 || corridors.Count == 0) continue;
                lobbies++;
                var up = rooms.ToDictionary(id => id, id => id);
                int Root(int x) { while (up[x] != x) x = up[x] = up[up[x]]; return x; }
                foreach (var d in l.Doorways)
                    if (d.Floor == f && d.Kind is EdgeType.Door or EdgeType.Open && up.ContainsKey(d.RoomA) && up.ContainsKey(d.RoomB))
                        up[Root(d.RoomA)] = Root(d.RoomB);
                var main = corridors.OrderByDescending(id => plan.Rooms[id].Area).First();
                if (Root(main) == Root(lobby)) joined++;
            }
            Assert.Greater(lobbies, 8, "hospitals with a lobby");
            Assert.GreaterOrEqual(joined, lobbies * 0.7f, $"the lobby straight onto the main corridor: {joined} of {lobbies}");
        }

        [Test]
        public void EveryFloorHasALandmarkOpenToItsMainCorridor()
        {
            int floors = 0, with = 0, open = 0, furnished = 0, cafes = 0;
            foreach (var l in Houses())
            {
                var plan = l.Plan;
                if (!plan.Rooms.Any(r => r.Unit != HospitalUnit.None)) continue; // (a clinic: no departments, no landmarks)
                for (int f = plan.Ground; f < plan.Floors; f++)
                {
                    floors++;
                    var marks = l.Rooms.Where(r => r.Floor == f && r.Landmark != Landmark.None).ToList();
                    Assert.LessOrEqual(marks.Count, 1, $"{Name(l)} floor {f}: one landmark a floor");
                    if (marks.Count == 0) continue;
                    var room = marks[0];
                    with++;
                    if (room.Landmark == Landmark.Cafe) cafes++;
                    Assert.AreEqual(RoomType.Lounge, room.Type, $"{Name(l)} floor {f}: a landmark is a lounge by type");
                    if (l.Doorways.Any(d => d.Kind == EdgeType.Open && (d.RoomA == room.Id || d.RoomB == room.Id)
                        && plan.Rooms[d.RoomA == room.Id ? d.RoomB : d.RoomA].Type == RoomType.Corridor)) open++;
                    var kinds = l.Props.Where(p => plan.RoomAt(p.Position + Vector3.up * 0.3f) == room).Select(p => p.Kind).ToList();
                    // (its main piece: a narrow café may have no room for a table)
                    if (room.Landmark switch
                    {
                        Landmark.Cafe => kinds.Contains(PropKind.CoffeeMachine),
                        Landmark.Court => kinds.Contains(PropKind.PlanterLarge) || kinds.Contains(PropKind.RoundBenchPlanter) || kinds.Contains(PropKind.PlanterDivider),
                        _ => kinds.Contains(PropKind.WaitingSeats),
                    }) furnished++;
                }
            }
            Assert.GreaterOrEqual(with, floors * 0.85f, $"floors with a landmark: {with} of {floors}");
            Assert.GreaterOrEqual(open, with * 0.9f, $"landmarks open to a corridor: {open} of {with}");
            Assert.GreaterOrEqual(furnished, with * 0.85f, $"landmarks furnished as what they are: {furnished} of {with}");
            Assert.That(cafes, Is.InRange(1, with - 1), "cafés and waiting halls both");
        }

        [Test]
        public void ALightCourtRisesToTheRoofBesideTheMainCorridor()
        {
            int courts = 0;
            foreach (var l in Houses())
            {
                var plan = l.Plan;
                var court = l.Rooms.FirstOrDefault(r => r.Landmark == Landmark.Court);
                if (court == null) continue;
                courts++;
                Assert.AreEqual(plan.Ground, court.Floor, $"{Name(l)}: the court's garden is on the ground floor");
                Assert.AreEqual(plan.Floors - court.Floor, court.Levels, $"{Name(l)}: the court open up to the roof");
                Assert.IsTrue(l.Doorways.Any(d => d.Kind == EdgeType.Open && (d.RoomA == court.Id || d.RoomB == court.Id)), $"{Name(l)}: the garden open to its corridor");
                // every floor above looks down into it from a corridor (a gallery of 4 m at least)
                for (int f = court.Floor + 1; f < plan.Floors; f++)
                {
                    int gallery = 0;
                    for (int x = 0; x < plan.NX; x++)
                        for (int z = 0; z < plan.NZ; z++)
                        {
                            if (plan.KindAt(f, x, z) != CellKind.Void || plan.IdAt(f, x, z) != court.Id) continue;
                            bool by = false;
                            foreach (var (dx, dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                            {
                                int X = x + dx, Z = z + dz;
                                by |= X >= 0 && Z >= 0 && X < plan.NX && Z < plan.NZ && plan.KindAt(f, X, Z) == CellKind.Room && plan.Rooms[plan.IdAt(f, X, Z)].Type == RoomType.Corridor;
                            }
                            if (by) gallery++;
                        }
                    Assert.GreaterOrEqual(gallery, 8, $"{Name(l)} floor {f}: a gallery over the court");
                }
            }
            Assert.Greater(courts, 0, "some hospitals have a light court");
        }

        [Test]
        public void OnlyAHospitalShowsTheWay()
        {
            foreach (var (kind, _, l) in TestHouses.Kinds(1))
                if (kind != HouseKind.Hospital) Assert.IsNull(Wayfinding.Of(l), $"{kind}: no signs");
        }

        [Test]
        public void EverySignWordHasItsTextInBothLanguages()
        {
            var keys = new List<string> { "way.stairs", "way.exit", "way.floor", "way.floor_n" };
            foreach (HospitalUnit u in System.Enum.GetValues(typeof(HospitalUnit)))
                if (u != HospitalUnit.None) keys.Add("way." + u.ToString().ToLowerInvariant());
            foreach (var key in keys)
            {
                Assert.IsTrue(Loc.Has(key), $"{key} has its text");
                Assert.AreNotEqual(Loc.T(key, Language.Ru), Loc.T(key, Language.En), $"{key}: Russian and English");
            }
            StringAssert.Contains("3", Loc.F("way.floor_n", 3));
        }
    }
}
