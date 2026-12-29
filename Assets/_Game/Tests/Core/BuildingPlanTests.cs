using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A hospital's building laid out from its brief (Docs/ProgramFirstGenerator.md, stage 3): street wings with the same
    /// footprint on every floor, every room of the brief at its size off a corridor, the departments in the brief's order from
    /// the lobby, stacked stairs and lifts, the doors to the street, little left over below the top floor.
    /// </summary>
    public class BuildingPlanTests
    {
        const int Seeds = 150;
        const float Cell = HousePlan.Res * HousePlan.Res;

        static IEnumerable<(HouseBrief brief, BuildingPlan plan)> Buildings()
        {
            for (int seed = 1; seed <= Seeds; seed++)
            {
                var b = HospitalBrief.Of(seed);
                yield return (b, HospitalBuilding.Plan(b));
            }
        }

        static IEnumerable<Vector2Int> CellsOf(RectInt r)
        {
            for (int x = r.xMin; x < r.xMax; x++)
                for (int z = r.yMin; z < r.yMax; z++) yield return new Vector2Int(x, z);
        }

        static readonly Vector2Int[] Steps = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };

        [Test]
        public void TheSameBriefGivesTheSameBuilding()
        {
            static string Dump(BuildingPlan p) => p.Mass + string.Join("\n", p.Floors.SelectMany(f => f).Select(s =>
                $"{s.Kind} {s.Rect} {s.Wing} {s.Side} {s.Room?.Type} {s.Room?.Area} {s.Department?.Unit} {s.Department?.Order}"))
                + string.Join(";", p.Doors.Select(d => $"{d.Kind} {d.Cell} {d.Out}"));
            for (int seed = 1; seed <= 10; seed++)
                Assert.AreEqual(Dump(HospitalBuilding.Plan(HospitalBrief.Of(seed))), Dump(HospitalBuilding.Plan(HospitalBrief.Of(seed))), $"hospital {seed}");
        }

        [Test]
        public void EveryFloorFillsTheSameWingsWithoutOverlapOrHole()
        {
            foreach (var (b, p) in Buildings())
            {
                Assert.AreEqual(b.Floors, p.Floors.Count, $"hospital {b.Seed}: floors");
                for (int f = 0; f < b.Floors; f++)
                {
                    var taken = new Dictionary<Vector2Int, WingSpace>();
                    foreach (var s in p.Floor(f))
                    {
                        if (s.Kind == WingSpaceKind.Court) continue;
                        Assert.IsTrue(s.Rect.width > 0 && s.Rect.height > 0, $"hospital {b.Seed} floor {f}: {s} empty");
                        if (s.Wing < 0) Assert.AreEqual((WingSpaceKind.Corridor, p.Bridge), (s.Kind, s.Rect), $"hospital {b.Seed} floor {f}: {s} in no wing");
                        else Assert.IsTrue(p.Wings[s.Wing].Bounds.Contains(s.Rect.min) && p.Wings[s.Wing].Bounds.Contains(s.Rect.max - Vector2Int.one), $"hospital {b.Seed} floor {f}: {s} outside its wing");
                        foreach (var c in CellsOf(s.Rect))
                        {
                            Assert.IsFalse(taken.TryGetValue(c, out var other), $"hospital {b.Seed} floor {f}: {s} overlaps {other}");
                            taken[c] = s;
                        }
                    }
                    foreach (var w in p.Wings)
                        foreach (var c in CellsOf(w.Bounds))
                            Assert.IsTrue(taken.ContainsKey(c), $"hospital {b.Seed} floor {f}: a hole at {c} in wing {w.Index}");
                }
            }
        }

        [Test]
        public void EveryRoomOfTheBriefHasItsPlaceAtItsSizeOnItsFloor()
        {
            foreach (var (b, p) in Buildings())
                for (int f = 0; f < b.Floors; f++)
                {
                    var placed = p.Floor(f).Where(s => s.Kind == WingSpaceKind.Room || s.Kind == WingSpaceKind.Court).ToList();
                    CollectionAssert.AreEquivalent(b.Departments.Where(d => d.Floor == f).SelectMany(d => d.Rooms), placed.Select(s => s.Room), $"hospital {b.Seed} floor {f}: the rooms");
                    foreach (var s in placed)
                    {
                        CollectionAssert.Contains(s.Department.Rooms, s.Room, $"hospital {b.Seed} floor {f}: {s} in the wrong department");
                        if (s.Kind == WingSpaceKind.Court)
                        {
                            Assert.GreaterOrEqual(s.Area, s.Room.MinArea, $"hospital {b.Seed}: the court too small");
                            continue;
                        }
                        float column = p.Wings[s.Wing].SideDepth(s.Side) * Cell; // (a room's width is rounded up to whole cells; 6 cells the narrowest; past its biggest by StreetWingSettings.Overgrow into spare length)
                        Assert.GreaterOrEqual(s.Area, s.Room.Area - 0.01f, $"hospital {b.Seed} floor {f}: {s} smaller than the brief's {s.Room.Area}");
                        Assert.LessOrEqual(s.Area, Mathf.Max(s.Room.MaxArea * 1.35f, s.Room.Area + column, 6 * column) + 0.01f, $"hospital {b.Seed} floor {f}: {s} bigger than {s.Room.MaxArea}");
                        if (s.Room.Depth == DepthClass.Deep) Assert.AreEqual(1, s.Side, $"hospital {b.Seed} floor {f}: {s} deep on the shallow side");
                    }
                }
        }

        [Test]
        public void EverySpaceOpensOntoACorridorOrATerrace()
        {
            foreach (var (b, p) in Buildings())
                for (int f = 0; f < b.Floors; f++)
                {
                    var corridor = new HashSet<Vector2Int>(p.Floor(f).Where(s => s.Kind is WingSpaceKind.Corridor or WingSpaceKind.Terrace).SelectMany(s => CellsOf(s.Rect)));
                    var indoors = new HashSet<Vector2Int>(p.Floor(f).Where(s => s.Kind == WingSpaceKind.Corridor).SelectMany(s => CellsOf(s.Rect)));
                    foreach (var s in p.Floor(f))
                    {
                        if (s.Kind is WingSpaceKind.Corridor or WingSpaceKind.Terrace or WingSpaceKind.Court or WingSpaceKind.Spare) continue;
                        // a room, a filler, a lift or the lobby opens onto a corridor; only the far stairs may rise onto a terrace
                        var way = s.Kind == WingSpaceKind.Stairs ? corridor : indoors;
                        bool touches = CellsOf(s.Rect).Any(c => Steps.Any(d => way.Contains(c + d)));
                        Assert.IsTrue(touches, $"hospital {b.Seed} floor {f}: {s} off every corridor{(s.Kind == WingSpaceKind.Stairs ? " and terrace" : "")}");
                    }
                    // the corridors and the terraces are one network
                    var seen = new HashSet<Vector2Int>();
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(corridor.First());
                    seen.Add(corridor.First());
                    while (queue.Count > 0)
                    {
                        var c = queue.Dequeue();
                        foreach (var d in Steps)
                            if (corridor.Contains(c + d) && seen.Add(c + d)) queue.Enqueue(c + d);
                    }
                    Assert.AreEqual(corridor.Count, seen.Count, $"hospital {b.Seed} floor {f}: the corridors are not joined");
                }
        }

        [Test]
        public void TheTopFloorIsSmallerItsTerracesAtTheWingsFarEnds()
        {
            var withTerrace = new Dictionary<HospitalSize, int>();
            var smaller = new Dictionary<HospitalSize, List<float>>();
            int narrowest = Mathf.CeilToInt(new StreetWingSettings().MinRoomWidth / HousePlan.Res - 0.001f);
            foreach (var (b, p) in Buildings())
            {
                int top = b.Floors - 1;
                foreach (var w in p.Wings)
                {
                    int full = w.Length - w.EndStairs;
                    Assert.That(w.TopLength, Is.InRange(0, full), $"hospital {b.Seed}: wing {w.Index} top");
                    var terrace = p.Floor(top).Where(s => s.Kind == WingSpaceKind.Terrace && s.Wing == w.Index).ToList();
                    if (w.TopLength == full) { Assert.IsEmpty(terrace, $"hospital {b.Seed}: wing {w.Index} a terrace with no room for it"); continue; }
                    Assert.AreEqual(1, terrace.Count, $"hospital {b.Seed}: wing {w.Index} terraces");
                    Assert.AreEqual(w.Terrace, terrace[0].Rect, $"hospital {b.Seed}: wing {w.Index} terrace not at its far end");
                    Assert.GreaterOrEqual(full - w.TopLength, narrowest, $"hospital {b.Seed}: wing {w.Index} terrace narrower than a room");
                }
                foreach (var s in p.Floor(b.Floors - 1).Where(s => s.Kind != WingSpaceKind.Terrace && s.Wing >= 0))
                {
                    var w = p.Wings[s.Wing];
                    var far = w.Rect(w.Length - w.EndStairs, 0, w.EndStairs, w.Width);
                    if (s.Rect == far) continue; // (the far stairs rise onto the terrace)
                    Assert.IsFalse(s.Rect.Overlaps(w.Terrace), $"hospital {b.Seed}: {s} on the top floor past its end");
                }
                if (p.Wings.Count < 2) continue; // (a block's street wing is whole on the top floor)
                if (p.Floor(top).Any(s => s.Kind == WingSpaceKind.Terrace)) withTerrace[b.Size] = (withTerrace.TryGetValue(b.Size, out int had) ? had : 0) + 1;
                for (int f = 0; f < top; f++)
                    Assert.IsFalse(p.Floor(f).Any(s => s.Kind == WingSpaceKind.Terrace), $"hospital {b.Seed} floor {f}: a terrace below the top");
                if (b.Floors < 2) continue;
                Assert.Greater(p.Wings[1].TopLength, 0, $"hospital {b.Seed}: the beds' lift under the roof");
                Assert.AreEqual(p.Wings[0].Length - p.Wings[0].EndStairs, p.Wings[0].TopLength, $"hospital {b.Seed}: the street wing's top floor not whole");
                float share = p.FloorArea(top) / p.FloorArea(top - 1);
                Assert.That(share, Is.InRange(0.45f, 1f), $"hospital {b.Seed}: the top floor's size");
                if (!smaller.ContainsKey(b.Size)) smaller[b.Size] = new List<float>();
                smaller[b.Size].Add(share);
            }
            foreach (var (size, shares) in smaller)
            {
                if (size == HospitalSize.Small) continue; // (the brief keeps a house of two floors' top floor whole: the ground floor has the lobby besides)
                Assert.GreaterOrEqual(withTerrace.TryGetValue(size, out int with) ? with : 0, shares.Count * 0.8f, $"{size}: houses with a terrace");
                Assert.LessOrEqual(shares.Average(), 0.85f, $"{size}: the top floor's size on average");
            }
        }

        [Test]
        public void TheDepartmentsRunFromTheLobbyInTheBriefsOrderAndTheDeadEndThem()
        {
            foreach (var (b, p) in Buildings())
                for (int f = 0; f < b.Floors; f++)
                {
                    var rooms = p.Floor(f).Where(s => s.Kind == WingSpaceKind.Room).ToList();
                    // wing by wing, and along each side of a wing, the order never falls
                    for (int w = 0; w + 1 < p.Wings.Count; w++)
                    {
                        var here = rooms.Where(s => s.Wing == w).Select(s => s.Department.Order).DefaultIfEmpty(int.MinValue).Max();
                        var next = rooms.Where(s => s.Wing > w).Select(s => s.Department.Order).DefaultIfEmpty(int.MaxValue).Min();
                        Assert.LessOrEqual(here, next, $"hospital {b.Seed} floor {f}: wing {w} after a later wing");
                    }
                    foreach (var run in rooms.GroupBy(s => (s.Wing, s.Side)))
                    {
                        var wing = p.Wings[run.Key.Wing];
                        var along = run.OrderBy(s => s.Rect.x * wing.Along.x + s.Rect.y * wing.Along.y).ToList();
                        for (int i = 1; i < along.Count; i++)
                            Assert.LessOrEqual(along[i - 1].Department.Order, along[i].Department.Order, $"hospital {b.Seed} floor {f}: wing {run.Key.Wing} side {run.Key.Side} out of order");
                        foreach (var d in along.GroupBy(s => s.Department))
                            Assert.IsTrue(d.Select(s => s.Room.Dead).SkipWhile(x => !x).All(x => x), $"hospital {b.Seed} floor {f}: {d.Key.Unit} has a dead room before a living one");
                    }
                    if (f == 0)
                    {
                        var lobby = p.Floor(0).Single(s => s.Kind == WingSpaceKind.Lobby);
                        var street = p.Wings[0];
                        int front = street.Along.x * lobby.Rect.width; // (along the street, mirrored or not)
                        Assert.AreEqual((0, street.Rect(p.LobbyAt, 0, Mathf.Abs(front), street.FrontDepth)), (lobby.Wing, lobby.Rect), $"hospital {b.Seed}: the lobby not on the street wing's front");
                        Assert.AreEqual(p.Entrance == HospitalEntrance.Middle, p.LobbyAt > 0, $"hospital {b.Seed}: the lobby's place");
                        Assert.AreEqual(p.Mirrored ? -1 : 1, street.Along.x, $"hospital {b.Seed}: mirrored");
                        Assert.GreaterOrEqual(lobby.Area + 0.01f, b.Profile.LobbyFront * b.Profile.LobbyDepth, $"hospital {b.Seed}: the lobby too small");
                    }
                    else Assert.IsFalse(p.Floor(f).Any(s => s.Kind == WingSpaceKind.Lobby), $"hospital {b.Seed} floor {f}: a lobby upstairs");
                }
        }

        [Test]
        public void TheStairsAndLiftsStackAndTheStairsStandFarApart()
        {
            foreach (var (b, p) in Buildings())
            {
                string Cores(int f, WingSpaceKind kind) => string.Join(";", p.Floor(f).Where(s => s.Kind == kind).Select(s => s.Rect).OrderBy(r => r.x).ThenBy(r => r.y));
                for (int f = 1; f < b.Floors; f++)
                {
                    Assert.AreEqual(Cores(0, WingSpaceKind.Stairs), Cores(f, WingSpaceKind.Stairs), $"hospital {b.Seed} floor {f}: stairs do not stack");
                    Assert.AreEqual(Cores(0, WingSpaceKind.Lift), Cores(f, WingSpaceKind.Lift), $"hospital {b.Seed} floor {f}: lifts do not stack");
                }
                var stairs = p.Floor(0).Where(s => s.Kind == WingSpaceKind.Stairs).ToList();
                Assert.GreaterOrEqual(stairs.Count, 2, $"hospital {b.Seed}: stairs");
                float far = 0f;
                foreach (var a in stairs)
                    foreach (var c in stairs) far = Mathf.Max(far, (a.Rect.center - c.Rect.center).magnitude * HousePlan.Res);
                Assert.GreaterOrEqual(far, 30f, $"hospital {b.Seed}: the stairs too close together");
                Assert.AreEqual(p.Wings.Count > 1 ? 2 : 1, p.Floor(0).Count(s => s.Kind == WingSpaceKind.Lift), $"hospital {b.Seed}: lifts");
            }
        }

        /// <summary>Its corridors, stair halls and lobby go round something on every floor below the top: a loop wing's core or the court between two wings.</summary>
        static int Rounds(BuildingPlan p, int f)
        {
            var ways = new HashSet<Vector2Int>(p.Floor(f).Where(s => s.Kind is WingSpaceKind.Corridor or WingSpaceKind.Stairs or WingSpaceKind.Lobby).SelectMany(s => CellsOf(s.Rect)));
            int parts = 0; // (a stair house past a terrace is one of its own)
            var seen = new HashSet<Vector2Int>();
            foreach (var from in ways)
            {
                if (!seen.Add(from)) continue;
                parts++;
                var queue = new Queue<Vector2Int>();
                queue.Enqueue(from);
                while (queue.Count > 0)
                {
                    var c = queue.Dequeue();
                    foreach (var d in Steps)
                        if (ways.Contains(c + d) && seen.Add(c + d)) queue.Enqueue(c + d);
                }
            }
            // (by Euler: rounds = parts - corners + sides - squares)
            int sides = ways.Sum(c => (ways.Contains(c + Vector2Int.right) ? 1 : 0) + (ways.Contains(c + Vector2Int.up) ? 1 : 0));
            int squares = ways.Count(c => ways.Contains(c + Vector2Int.right) && ways.Contains(c + Vector2Int.up) && ways.Contains(c + Vector2Int.one));
            return parts - ways.Count + sides - squares;
        }

        [Test]
        public void TheCorridorsGoRoundInNearlyEveryHospital()
        {
            int round = 0, all = 0;
            foreach (var (b, p) in Buildings())
            {
                all++;
                bool should = p.Court != null || p.Wings.Any(w => w.Loop);
                if (should) round++;
                for (int f = 0; f < Mathf.Max(1, b.Floors - 1); f++)
                    Assert.AreEqual(should, Rounds(p, f) > 0, $"hospital {b.Seed} ({p.Mass}) floor {f}: {Rounds(p, f)} rounds");
                // on the top floor a loop wing it is built over goes round too, before the terrace
                if (p.Wings.Any(w => w.Loop && w.TopLength > w.CorridorWidth * 2)) Assert.Greater(Rounds(p, b.Floors - 1), 0, $"hospital {b.Seed} ({p.Mass}): the top floor");
            }
            Assert.GreaterOrEqual(round, all * 0.9f, "hospitals whose corridors go round");
        }

        [Test]
        public void ALoopsInnerRoomsDoWithoutAWindow()
        {
            int inner = 0;
            foreach (var (b, p) in Buildings())
                foreach (var s in p.Floors.SelectMany(f => f).Where(s => s.Kind == WingSpaceKind.Room && s.Side >= 2))
                {
                    inner++;
                    Assert.IsTrue(p.Wings[s.Wing].Loop, $"hospital {b.Seed}: {s} in the core of a wing without one");
                    Assert.IsTrue((s.Room.Needs & RoomNeeds.Window) == 0 || s.Room.Type is RoomType.Infirmary or RoomType.Office, $"hospital {b.Seed}: {s} needs its window");
                    Assert.That(s.Room.Claim, Is.EqualTo(BriefClaim.None).Or.EqualTo(BriefClaim.ControlRoom).Or.EqualTo(BriefClaim.Charging).Or.EqualTo(BriefClaim.Prison), $"hospital {b.Seed}: {s} named for a place on a facade");
                }
            Assert.Greater(inner, 0, "some rooms in the cores");
        }

        [Test]
        public void TheBuildingsTakeManyShapes()
        {
            var plans = Buildings().Select(x => x.plan).ToList();
            var shapes = plans.GroupBy(p => p.Mass).ToDictionary(g => g.Key, g => g.Count());
            string list = string.Join(", ", shapes.OrderByDescending(x => x.Value).Select(x => $"{x.Key} {x.Value}"));
            Assert.GreaterOrEqual(shapes.Count, 10, $"shapes: {list}");
            Assert.LessOrEqual(shapes.Values.Max(), plans.Count * 0.28f, $"one shape too often: {list}");
            Assert.That(plans.Count(p => p.Mirrored), Is.InRange(plans.Count * 0.35f, plans.Count * 0.65f), "mirrored");
            foreach (var p in plans.Where(p => p.Court != null))
            {
                // the court closed on all four sides: the street wing, two wings back and the corridor between them
                foreach (var c in CellsOf(p.Court.Rect))
                    foreach (var d in Steps)
                        if (!p.Court.Rect.Contains(c + d)) Assert.IsTrue(p.Inside(c + d), $"{p.Mass}: the court open at {c + d}");
            }
        }

        [Test]
        public void TheLobbyStandsAtACornerInTheMiddleOrAtTheNarrowEnd()
        {
            var entrances = new Dictionary<HospitalEntrance, int>();
            foreach (var (b, p) in Buildings())
            {
                entrances[p.Entrance] = (entrances.TryGetValue(p.Entrance, out int had) ? had : 0) + 1;
                var street = p.Wings[0];
                var main = p.Doors.Single(d => d.Kind == StreetDoor.Main);
                Assert.AreEqual(p.Entrance == HospitalEntrance.Gable ? -street.Along : -street.Across, main.Out, $"hospital {b.Seed} ({p.Mass}, {p.Entrance}): the main door's side");
                if (p.Entrance != HospitalEntrance.Middle) continue;
                var lobby = main.Space.Rect;
                var lift = p.Floor(0).Single(s => s.Kind == WingSpaceKind.Lift && s.Wing == 0).Rect;
                Assert.IsTrue(lift.xMin < lobby.xMax && lift.xMax > lobby.xMin, $"hospital {b.Seed} ({p.Mass}): the lift not across from the lobby");
                // rooms, or a wing's corridor, on both sides of it
                foreach (var s in new[] { new Vector2Int(lobby.xMin - 1, lobby.yMin), new Vector2Int(lobby.xMax, lobby.yMin) })
                    Assert.IsTrue(street.Bounds.Contains(s) && p.Floor(0).Any(x => x.Rect.Contains(s) && x.Kind != WingSpaceKind.Stairs), $"hospital {b.Seed} ({p.Mass}): the lobby at the front's end");
            }
            foreach (HospitalEntrance e in System.Enum.GetValues(typeof(HospitalEntrance)))
                Assert.GreaterOrEqual(entrances.TryGetValue(e, out int n) ? n : 0, Seeds * 0.12f, $"{e}: {string.Join(", ", entrances)}");
        }

        [Test]
        public void ClinicsAreCompactHospitalsAreNot()
        {
            var clinics = new HashSet<string>();
            var hospitals = new HashSet<string>();
            foreach (var (b, p) in Buildings()) (b.Profile.Character == HospitalCharacter.Clinic ? clinics : hospitals).Add(p.Mass);
            CollectionAssert.IsSubsetOf(clinics, new[] { "block", "ell", "tee", "jay", "u", "quad" }, "clinics");
            CollectionAssert.DoesNotContain(hospitals, "block", "hospitals");
            Assert.GreaterOrEqual(clinics.Count, 5, string.Join(", ", clinics));
            Assert.GreaterOrEqual(hospitals.Count, 9, string.Join(", ", hospitals));
        }

        [Test]
        public void HardlyAnyWingIsJustACorridor()
        {
            int bare = 0, all = 0;
            foreach (var (b, p) in Buildings())
            {
                all++;
                for (int f = 0; f < Mathf.Max(1, b.Floors - 1); f++)
                    foreach (var w in p.Wings)
                        if (!p.Floor(f).Any(s => s.Wing == w.Index && s.Kind is WingSpaceKind.Room or WingSpaceKind.Filler or WingSpaceKind.Lobby)) Assert.Fail($"hospital {b.Seed} floor {f}: nothing off wing {w.Index}'s corridor");
                        else if (!p.Floor(f).Any(s => s.Wing == w.Index && s.Kind is WingSpaceKind.Room or WingSpaceKind.Lobby)) { bare++; break; }
            }
            Assert.LessOrEqual(bare, all * 0.03f, "wings with fillers only");
        }

        [Test]
        public void TheDoorsGiveOntoTheStreet()
        {
            int elsewhere = 0, all = 0;
            foreach (var (b, p) in Buildings())
            {
                all++;
                Assert.AreEqual(1, p.Doors.Count(d => d.Kind == StreetDoor.Main), $"hospital {b.Seed}: main door");
                Assert.AreEqual(WingSpaceKind.Lobby, p.Doors.Single(d => d.Kind == StreetDoor.Main).Space.Kind, $"hospital {b.Seed}: the main door not the lobby's");
                if (b.Departments.Any(d => d.Unit == HospitalUnit.Emergency))
                    Assert.AreEqual(HospitalUnit.Emergency, p.Doors.Single(d => d.Kind == StreetDoor.Emergency).Space.Department.Unit, $"hospital {b.Seed}: emergency door");
                var back = p.Doors.Where(d => d.Kind == StreetDoor.Plain).ToList();
                Assert.AreEqual(1, back.Count, $"hospital {b.Seed}: back door");
                // (another department's, never the emergency's, where no room of the services has enough wall on the street)
                if (back[0].Space.Department.Unit != HospitalUnit.Services) elsewhere++;
                Assert.AreNotEqual(HospitalUnit.Emergency, back[0].Space.Department.Unit, $"hospital {b.Seed}: the back door the emergency department's");
                foreach (var d in p.Doors)
                {
                    Assert.IsTrue(d.Space.Rect.Contains(d.Cell), $"hospital {b.Seed}: {d.Kind} door not in its space");
                    Assert.IsFalse(p.Inside(d.Cell + d.Out), $"hospital {b.Seed}: {d.Kind} door opens inside");
                    Assert.IsFalse(p.Court != null && p.Court.Rect.Contains(d.Cell + d.Out), $"hospital {b.Seed}: {d.Kind} door opens into the court");
                    Assert.IsFalse(d.Space.Room != null && d.Space.Room.Dead, $"hospital {b.Seed}: {d.Kind} door in a dead room");
                }
            }
            Assert.LessOrEqual(elsewhere, all * 0.03f, "back doors that are not the services'");
        }

        [Test]
        public void TheBuildingIsAsBigAsItsSizeAndLittleIsLeftOver()
        {
            var fill = new List<float>();
            foreach (var (b, p) in Buildings())
            {
                var spec = new HospitalBriefSettings().SpecOf(b.Size);
                float gross = Enumerable.Range(0, b.Floors).Sum(p.FloorArea);
                Assert.That(gross, Is.InRange(spec.Area.x * 0.85f, spec.Area.y * 1.5f), $"hospital {b.Seed}: {gross:0} m² for a {b.Size}");
                foreach (var w in p.Wings) Assert.LessOrEqual(w.Length * HousePlan.Res, 80f, $"hospital {b.Seed}: wing {w.Index} {w.Length * HousePlan.Res} m long");
                for (int f = 0; f < b.Floors; f++)
                {
                    Assert.LessOrEqual(p.FillShare(f), 0.36f, $"hospital {b.Seed} floor {f}: fillers");
                    fill.Add(p.FillShare(f));
                }
                if (p.Court != null)
                    foreach (var c in CellsOf(p.Court.Rect)) Assert.IsFalse(p.Inside(c), $"hospital {b.Seed}: the court inside a wing");
            }
            Assert.LessOrEqual(fill.Average(), 0.17f, "fillers on average"); // (streets alone: 0.14; loops and the rarer shapes leave a little more)
        }
    }
}
