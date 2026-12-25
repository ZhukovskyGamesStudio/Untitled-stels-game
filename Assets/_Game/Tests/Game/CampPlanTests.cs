using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The camp of survivors in the run's first sewer (<see cref="CampPlan"/>, <see cref="SewerHall.MakeCamp"/>): the same
    /// hall every run — a room of 3 × 3 cells and the car's bay beyond it, the three tunnels leaving the bay — a cordon the
    /// car does not pass, a plot and a stand for every building, the campfire's seats, and the camp's pieces of every stage
    /// inside the room, clear of the bay, the columns, the plots, the stands, the seats and each other.
    /// </summary>
    public class CampPlanTests
    {
        static readonly int[] Seeds = { 1, 7, 42, 1234 };

        static SewerPlan Start(int seed) => SewerPlan.Make(seed, RunMap.StartDepth);

        /// <summary>Hall-local ground of a point (x → x, z → y).</summary>
        static Vector2 Local(SewerPlan p, Vector3 at) => new(at.x - p.HubX, at.z);

        static float DistanceToRect(Vector2 c, Rect r)
        {
            float dx = Mathf.Max(r.xMin - c.x, 0f, c.x - r.xMax), dy = Mathf.Max(r.yMin - c.y, 0f, c.y - r.yMax);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        static Rect PlotRect(SewerPlan p, Vector3 at)
        {
            var c = Local(p, at);
            return new Rect(c.x - CampPlan.PlotHalf, c.y - CampPlan.PlotHalf, 2f * CampPlan.PlotHalf, 2f * CampPlan.PlotHalf);
        }

        const float StandRadius = 0.7f, PoleRadius = 0.15f;

        [Test]
        public void TheCampsHallIsARoomWithTheCarsBayBeyondItAndTheTunnelsLeaveTheBay()
        {
            var first = Start(Seeds[0]).Hall;
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var h = p.Hall;
                Assert.AreEqual(HallForm.Camp, h.Form);
                Assert.AreEqual(SewerHall.CampLength * SewerHall.CampWidth + SewerHall.CampBay, h.Cells.Count, "a full room and the bay");
                Assert.AreEqual(SewerHall.Heights - 1, h.Height, "the high vaults");
                CollectionAssert.AreEquivalent(first.Cells, h.Cells, "the same shape every run");
                Assert.IsFalse(h.Edges.Any(e => e.Kind == HallSide.Entry), "no tunnel comes in");
                Assert.AreEqual(0, p.Segments.Count, "no tunnel behind the camp");
                Assert.AreEqual(SewerHall.TunnelCount, h.Mouths.Length, "no mouth bricked up");
                for (int i = 0; i < h.Mouths.Length; i++)
                {
                    Assert.AreEqual(SewerHall.CampBayLast, h.MouthSide(i).cell, "they leave the bay's far cell");
                    var r = SewerHall.TunnelRect(h.MouthSide(i).cell, h.MouthSide(i).side);
                    foreach (var c in h.Cells) Assert.IsFalse(SewerHall.Overlap(r, SewerHall.CellRect(c)), $"tunnel {i} clear of the hall");
                    for (int j = 0; j < i; j++) Assert.IsFalse(SewerHall.Overlap(r, SewerHall.TunnelRect(h.MouthSide(j).cell, h.MouthSide(j).side)), "the tunnels apart");
                }
                Assert.Greater(h.Mouths[h.Tunnels[0]].position.z, h.Mouths[h.Tunnels[1]].position.z, "left, ahead, right as the car faces them");
                Assert.Greater(h.Mouths[h.Tunnels[1]].position.z, h.Mouths[h.Tunnels[2]].position.z);
                // four columns stand free round the middle cell (the reactor's)
                var free = h.Columns.Where(v => h.Cells.Contains(v) && h.Cells.Contains(v - Vector2Int.right) && h.Cells.Contains(v - Vector2Int.up) && h.Cells.Contains(v - Vector2Int.one)).ToList();
                CollectionAssert.AreEquivalent(new[] { new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(1, 1), new Vector2Int(2, 1) }, free);
                // the car in its bay, facing the tunnels; the cordon between it and the room
                var car = new Vector2(p.CarX - p.HubX, 0f);
                Assert.IsTrue(CampPlan.CarWays[0].Contains(car), "the car in its bay");
                Assert.Greater(car.x - CampPlan.CordonX, 4.6f, "its tail and its open rear doors clear of the cordon");
                Assert.IsNotNull(p.Camp);
            }
            Assert.AreNotEqual(HallForm.Camp, SewerPlan.Make(7, 0).Hall.Form, "the halls under the houses roll their shapes");
        }

        /// <summary>
        /// The car stands in the bay's first cell facing the middle tunnel; for a side one it drives on and turns on full lock
        /// (Vehicles.CarSettings: wheelbase, steering): the quarter circle starts ahead of where it stands, and where it
        /// crosses the bay's side wall it is in the tunnel's mouth with room for the car's width.
        /// </summary>
        [Test]
        public void TheCarTurnsFromItsBayIntoEachTunnel()
        {
            var car = new Stealth.Vehicles.CarSettings();
            float radius = car.Wheelbase / Mathf.Tan(car.MaxSteer * Mathf.Deg2Rad);
            var p = Start(7);
            var h = p.Hall;
            float x = p.CarX - p.HubX;
            for (int i = 0; i < h.Mouths.Length; i++)
            {
                var (cell, side) = h.MouthSide(i);
                var mouth = h.Mouths[i].position;
                if (side.x > 0) { Assert.AreEqual(0f, mouth.z, 1e-3f, "the middle one straight ahead"); continue; }
                float turnFrom = mouth.x - radius;
                Assert.Greater(turnFrom, x, $"mouth {i}: the turn starts ahead of the car");
                float wall = SewerHall.Cell / 2f;
                float crossing = turnFrom + Mathf.Sqrt(radius * radius - (radius - wall) * (radius - wall));
                Assert.Less(Mathf.Abs(crossing - mouth.x), SewerLocation.BranchHalf - 1.0f, $"mouth {i}: the car's width in the tunnel where it leaves the bay");
            }
        }

        /// <summary>
        /// The whole van, driven as the game drives it (<see cref="Stealth.Vehicles.CarPhysics"/>) from its bay: forward, then on full
        /// lock into a side tunnel, straight again once it faces it — from two metres of turning points not a corner of
        /// its hull touches a wall or a column.
        /// </summary>
        [Test]
        public void TheWholeVanTurnsIntoASideTunnelWithoutBacking()
        {
            var hull = AssetDatabase.LoadAssetAtPath<Stealth.Vehicles.Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab").Hull;
            var mid = hull.transform.localPosition + hull.center;
            var p = Start(7);
            var h = p.Hall;
            int side = Enumerable.Range(0, h.Mouths.Length).First(i => h.MouthSide(i).side.x == 0);
            float mouth = h.Mouths[side].position.x, turnsTo = Mathf.Sign(h.Mouths[side].position.z);
            var bay = CampPlan.CarWays[0];
            const float Dt = 1f / 60f, Clear = 0.05f;
            // (a point of the hull is free in the bay off its walls and corner columns, or in the tunnel off its walls)
            bool Free(Vector2 at) =>
                Mathf.Abs(at.x - mouth) < SewerLocation.BranchHalf - SewerLocation.BranchRibs - Clear && at.y * turnsTo > 0f && at.y * turnsTo < 40f
                || at.x > bay.xMin - 1f && at.x < bay.xMax - Clear && Mathf.Abs(at.y) < SewerHall.Cell / 2f - Clear
                && !h.Columns.Any(c => Mathf.Abs(at.x - (SewerHall.Wall + c.x * SewerHall.Cell)) < SewerHall.ColumnHalf + Clear
                                       && Mathf.Abs(at.y - (c.y - 0.5f) * SewerHall.Cell) < SewerHall.ColumnHalf + Clear);
            int good = 0;
            for (float from = p.CarX - p.HubX + 0.5f; from < mouth; from += 0.1f)
            {
                var car = new Stealth.Vehicles.CarPhysics(new Stealth.Vehicles.CarSettings());
                var at = new Vector2(p.CarX - p.HubX, 0f);
                float heading = 0f; // (from the bay's axis towards the tunnel, degrees)
                bool free = true;
                for (int i = 0; i < 1800 && free && Mathf.Abs(at.y) < 12f; i++)
                {
                    float steer = at.x < from ? 0f : Mathf.Clamp((90f - heading) / 12f, -1f, 1f);
                    var (forward, yaw) = car.Step(new Stealth.Vehicles.CarInput { Throttle = car.Speed < 2f ? 1f : 0f, Steer = steer }, Dt);
                    float way = (heading + yaw / 2f) * Mathf.Deg2Rad;
                    at += new Vector2(Mathf.Cos(way), Mathf.Sin(way) * turnsTo) * forward;
                    heading += yaw;
                    var ahead = new Vector2(Mathf.Cos(heading * Mathf.Deg2Rad), Mathf.Sin(heading * Mathf.Deg2Rad) * turnsTo);
                    var aside = new Vector2(-ahead.y, ahead.x);
                    for (float a = -hull.size.z / 2f; a <= hull.size.z / 2f + 0.01f && free; a += hull.size.z / 20f)
                        foreach (float s in new[] { -1f, 1f })
                            free &= Free(at + ahead * (mid.z + a) + aside * (s * hull.size.x / 2f));
                }
                if (free && Mathf.Abs(at.y) >= 12f) good++;
            }
            Assert.GreaterOrEqual(good, 20, "two metres of places to begin the turn from, at least");
        }

        [Test]
        public void ThePersonPassesTheCordonAndTheCarDoesNot()
        {
            var camp = Start(7).Camp;
            var cordon = camp.Pieces.Single(x => x.Kind == CampPieceKind.Cordon);
            Assert.AreEqual(CampPlan.CordonX, cordon.At.x, 1e-3f);
            Assert.AreEqual(0f, cordon.At.z, 1e-3f, "across the middle of the opening");
            Assert.AreEqual(0, cordon.From);
            Assert.AreEqual(CampPlan.Stages, cordon.Until, "always");
            Assert.That(2f * CampPlan.CordonGap, Is.InRange(1.0f, 1.6f), "a person passes the gap, the car (2.4 m) does not");
            Assert.Less(SewerHall.Cell / 2f - SewerHall.ColumnHalf - CampPlan.CordonHalf, 0.5f, "no car's way round its ends");
            Assert.Less(CampPlan.Inside.xMax - CampPlan.CordonX, 1.2f, "at the opening");
        }

        [Test]
        public void EveryBuildingHasAPlotAndAStandFacingIntoTheRoom()
        {
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var camp = p.Camp;
                Assert.AreEqual(MetaProgress.BuildingCount, camp.Buildings.Count);
                CollectionAssert.AreEquivalent(Enumerable.Range(0, MetaProgress.BuildingCount).Select(i => (CampBuilding)i), camp.Buildings.Select(b => b.building));
                for (int i = 0; i < camp.Buildings.Count; i++)
                {
                    var (building, at, yaw) = camp.Buildings[i];
                    var plot = PlotRect(p, at);
                    Assert.IsTrue(CampPlan.Inside.Contains(plot.min) && CampPlan.Inside.Contains(plot.max), $"{building}: its plot in the hall");
                    foreach (var way in CampPlan.CarWays) Assert.IsFalse(plot.Overlaps(way), $"{building}: off the car's ways");
                    var front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var ahead = Local(p, at + front * (CampPlan.StandAhead + 2.5f));
                    Assert.IsTrue(CampPlan.Inside.Contains(ahead), $"{building}: faces into the room, not a wall");
                    var stand = camp.Stands.Single(s => s.building == building);
                    Assert.AreEqual(yaw, stand.yaw, 1e-3f, $"{building}: its stand faces the same way");
                    var s2 = Local(p, stand.at);
                    Assert.GreaterOrEqual(DistanceToRect(s2, plot), StandRadius, $"{building}: its stand outside the plot");
                    Assert.Less(Vector2.Distance(s2, Local(p, at)), CampPlan.PlotHalf + 1.5f, $"{building}: its stand right in front");
                    foreach (var way in CampPlan.CarWays) Assert.GreaterOrEqual(DistanceToRect(s2, way), StandRadius - 0.01f, $"{building}: its stand off the car's ways");
                    for (int j = 0; j < i; j++)
                        Assert.IsFalse(plot.Overlaps(PlotRect(p, camp.Buildings[j].at)), $"{building}: its own plot");
                }
            }
        }

        [Test]
        public void ThePiecesOfEveryStageStandInTheRoomClearOfTheBayTheColumnsThePlotsTheSeatsAndEachOther()
        {
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var camp = p.Camp;
                var columns = p.Hall.Columns.Select(v => new Vector2(SewerHall.Corner(v).x, SewerHall.Corner(v).z)).ToList();
                var plots = camp.Buildings.Select(b => PlotRect(p, b.at)).ToList();
                var stands = camp.Stands.Select(s => Local(p, s.at)).ToList();
                for (int stage = 0; stage < CampPlan.Stages; stage++)
                {
                    // (the buildings' own things at the same level as the camp's stage)
                    var shown = camp.Pieces.Where(x => x.Shown(stage, _ => stage)).ToList();
                    Assert.Greater(shown.Count(x => !x.OfBuilding), 3 + stage, $"stage {stage}: more of the camp each stage");
                    // the ground each thing takes: its circle, and a garland's two poles
                    var things = new List<(string name, Vector2 at, float r)>();
                    foreach (var x in shown)
                    {
                        if (x.Radius > 0f) things.Add(($"{x.Kind}@{Local(p, x.At)}", Local(p, x.At), x.Radius));
                        if (x.Kind == CampPieceKind.Garland)
                        {
                            var (a, b) = CampPlan.GarlandPoles(x);
                            things.Add(($"garland pole@{Local(p, a)}", Local(p, a), PoleRadius));
                            things.Add(($"garland pole@{Local(p, b)}", Local(p, b), PoleRadius));
                        }
                    }
                    // the board (2.1 m wide, against the far wall): the ground before its face
                    var board = Local(p, camp.Board.position + camp.Board.rotation * Vector3.forward * 0.55f);
                    things.Add(("the board", board, 1.05f));
                    for (int seat = 0; seat < CampPlan.Seats; seat++)
                    {
                        things.Add(($"seat {seat}", Local(p, camp.Seat(seat).at), 0.35f));
                        things.Add(($"standing by seat {seat}", Local(p, camp.StandBy(seat).at), 0.3f));
                    }
                    var cordon = Rect.MinMaxRect(CampPlan.CordonX - 0.7f, -CampPlan.CordonHalf, CampPlan.CordonX + 0.4f, CampPlan.CordonHalf);
                    for (int i = 0; i < things.Count; i++)
                    {
                        var (name, at, r) = things[i];
                        string where = $"stage {stage}, {name}";
                        Assert.GreaterOrEqual(at.x - r, CampPlan.Inside.xMin - 1e-3f, where + ": inside the hall");
                        Assert.LessOrEqual(at.x + r, CampPlan.Inside.xMax + 1e-3f, where + ": inside the hall");
                        Assert.LessOrEqual(Mathf.Abs(at.y) + r, CampPlan.Inside.yMax + 1e-3f, where + ": inside the hall");
                        foreach (var way in CampPlan.CarWays) Assert.GreaterOrEqual(DistanceToRect(at, way), r - 1e-3f, where + ": off the car's ways");
                        foreach (var c in columns) Assert.GreaterOrEqual(Vector2.Distance(at, c), r + SewerHall.ColumnHalf, where + ": clear of a column");
                        foreach (var plot in plots) Assert.GreaterOrEqual(DistanceToRect(at, plot), Mathf.Min(r, 0.5f), where + ": off a building's plot");
                        foreach (var s in stands) Assert.GreaterOrEqual(Vector2.Distance(at, s), r + StandRadius, where + ": clear of a stand");
                        Assert.GreaterOrEqual(DistanceToRect(at, cordon), r - 1e-3f, where + ": off the cordon");
                        for (int j = 0; j < i; j++)
                        {
                            if (name.StartsWith("standing") && things[j].name.StartsWith("seat")) continue; // (behind its seat, out of the way)
                            Assert.GreaterOrEqual(Vector2.Distance(at, things[j].at), r + things[j].r, $"{where}: clear of {things[j].name}");
                        }
                    }
                }
            }
        }

        [Test]
        public void TheBoardStandsAgainstTheFarWallFacingTheCampfire()
        {
            var p = Start(7);
            var board = p.Camp.Board;
            var face = board.rotation * Vector3.forward;
            Assert.Greater(Vector3.Dot(face, (p.Camp.Fire - board.position).normalized), 0.9f, "its face to the campfire and the room");
            Assert.Less(CampPlan.Inside.xMax - Local(p, board.position).x, 1f, "against the far wall");
            Assert.Greater(Local(p, board.position).y, 0f, "on the left, by the bay");
        }

        [Test]
        public void TheZonesLieWhereTheSketchPutThem()
        {
            var camp = Start(7).Camp;
            Vector2 B(CampBuilding b) { var at = camp.Buildings.Single(x => x.building == b).at; return new Vector2(at.x, at.z); }
            float mid = (CampPlan.Inside.xMin + CampPlan.Inside.xMax) / 2f;
            Assert.Less(B(CampBuilding.Hr).x, mid - 4f, "the research post at the back…");
            Assert.Greater(B(CampBuilding.Hr).y, 4f, "…on the left");
            Assert.Less(B(CampBuilding.Storehouse).x, mid - 4f, "the storehouse at the back…");
            Assert.Less(B(CampBuilding.Storehouse).y, -4f, "…on the right");
            Assert.Greater(B(CampBuilding.Barracks).x, mid + 4f, "the sleeping quarters by the bay…");
            Assert.Less(B(CampBuilding.Barracks).y, -4f, "…on the right");
            Assert.Less(Vector2.Distance(B(CampBuilding.Reactor), new Vector2(mid, 0f)), 0.1f, "the reactor in the middle");
            Assert.Greater(camp.Fire.z, 4f, "the campfire on the left…");
            Assert.Less(Mathf.Abs(camp.Fire.x - mid), 2f, "…in the middle");
            var fire = camp.Pieces.Single(x => x.Kind == CampPieceKind.Campfire);
            Assert.AreEqual(camp.Fire, fire.At, "the campfire stands where the seats are round");
            for (int level = 1; level <= 3; level++)
                Assert.Greater(camp.Pieces.Count(x => x.OfBuilding && x.Building == CampBuilding.Storehouse && x.Shown(0, _ => level)),
                    camp.Pieces.Count(x => x.OfBuilding && x.Building == CampBuilding.Storehouse && x.Shown(0, _ => level - 1)), $"level {level}: more tables and racks by the storehouse");
        }

        [Test]
        public void TheCampsPiecesAndResidentsComeEveryRunTheSameButForTheTentsTurn()
        {
            var a = Start(3).Camp;
            var b = Start(3).Camp;
            Assert.AreEqual(a.Pieces.Count, b.Pieces.Count);
            for (int i = 0; i < a.Pieces.Count; i++)
            {
                Assert.AreEqual(a.Pieces[i].At, b.Pieces[i].At, "the same on every peer");
                Assert.AreEqual(a.Pieces[i].Yaw, b.Pieces[i].Yaw);
            }
            var other = Start(4).Camp;
            Assert.IsTrue(a.Pieces.Where((x, i) => x.Yaw != other.Pieces[i].Yaw).Any(), "another run turns the tents a little");
            for (int stage = 0; stage < CampPlan.Stages; stage++)
                Assert.GreaterOrEqual(a.Residents.Count(r => r.Keeper < 0 && r.From <= stage), 2 + stage, $"stage {stage}: more people each stage");
        }

        /// <summary>
        /// The way up to each stand: a strip 1.6 m wide and 2.5 m long straight in front of it — no tent, crate, pole, board,
        /// seat or resident in it at any stage (a big tent once stood right in front of the HR stand, and the stand could
        /// only be reached from the side).
        /// </summary>
        [Test]
        public void TheWayUpToEveryStandStaysFreeAtEveryStage()
        {
            const float half = 0.8f;
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var camp = p.Camp;
                foreach (var (building, sAt, yaw) in camp.Stands)
                {
                    var s = Local(p, sAt);
                    var front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    var dir = new Vector2(front.x, front.z);
                    const float length = 2.5f;
                    var side = new Vector2(dir.y, -dir.x) * half;
                    var end = s + dir * length;
                    var strip = Rect.MinMaxRect(Mathf.Min(s.x, end.x) - Mathf.Abs(side.x), Mathf.Min(s.y, end.y) - Mathf.Abs(side.y),
                        Mathf.Max(s.x, end.x) + Mathf.Abs(side.x), Mathf.Max(s.y, end.y) + Mathf.Abs(side.y));
                    for (int seat = 0; seat < CampPlan.Seats; seat++)
                        Assert.Greater(DistanceToRect(Local(p, camp.Seat(seat).at), strip), 0.35f, $"seat {seat} in the way to the {building} stand");
                    for (int stage = 0; stage < CampPlan.Stages; stage++)
                    {
                        foreach (var x in camp.Pieces.Where(x => x.Shown(stage, _ => stage)))
                        {
                            if (x.Radius > 0f) Assert.GreaterOrEqual(DistanceToRect(Local(p, x.At), strip), x.Radius - 1e-3f, $"seed {seed}, stage {stage}: {x.Kind}@{Local(p, x.At)} in the way to the {building} stand");
                            if (x.Kind != CampPieceKind.Garland) continue;
                            var (g0, g1) = CampPlan.GarlandPoles(x);
                            foreach (var g in new[] { g0, g1 })
                                Assert.Greater(DistanceToRect(Local(p, g), strip), PoleRadius, $"seed {seed}, stage {stage}: a garland pole in the way to the {building} stand");
                        }
                        foreach (var r in camp.Residents.Where(r => r.Keeper < 0 && r.From <= stage))
                            Assert.Greater(DistanceToRect(Local(p, r.Pose.position), strip), 0.3f, $"seed {seed}, stage {stage}: a resident@{Local(p, r.Pose.position)} in the way to the {building} stand");
                        var board = Local(p, camp.Board.position);
                        Assert.Greater(DistanceToRect(board, strip), 1.0f, $"the board in the way to the {building} stand");
                    }
                }
            }
        }

        [Test]
        public void EveryBuildingHasAKeeperBesideItsStandShownOnceItIsBuilt()
        {
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var camp = p.Camp;
                var keepers = camp.Residents.Where(r => r.Keeper >= 0).ToList();
                CollectionAssert.AreEquivalent(Enumerable.Range(0, MetaProgress.BuildingCount), keepers.Select(k => k.Keeper), "one keeper a building");
                foreach (var k in keepers)
                {
                    var stand = camp.Stands.Single(s => (int)s.building == k.Keeper);
                    Assert.AreEqual(CampPlan.KeeperAside, Vector3.Distance(stand.at, k.Pose.position), 0.05f, "beside its stand");
                    Assert.AreEqual(Mathf.Repeat(stand.yaw, 360f), k.Pose.rotation.eulerAngles.y, 0.5f, "facing the room with it");
                    Assert.IsFalse(k.Shown(3, _ => 0), "not before its building is built");
                    Assert.IsTrue(k.Shown(0, b => (int)b == k.Keeper ? 1 : 0), "there once it is");
                    // clear of whatever the camp puts round it, at every stage
                    var at = Local(p, k.Pose.position);
                    foreach (var x in camp.Pieces)
                    {
                        if (x.Radius > 0f) Assert.GreaterOrEqual(Vector2.Distance(at, Local(p, x.At)), x.Radius + 0.3f, $"keeper {k.Keeper}: clear of {x.Kind}");
                        if (x.Kind != CampPieceKind.Garland) continue;
                        var (g0, g1) = CampPlan.GarlandPoles(x);
                        Assert.GreaterOrEqual(Mathf.Min(Vector2.Distance(at, Local(p, g0)), Vector2.Distance(at, Local(p, g1))), 0.6f, $"keeper {k.Keeper}: clear of a garland's pole");
                    }
                    foreach (var way in CampPlan.CarWays) Assert.GreaterOrEqual(DistanceToRect(at, way), 0.4f, $"keeper {k.Keeper}: off the car's ways");
                }
                var resident = camp.Residents.First(r => r.Keeper < 0);
                Assert.AreEqual(resident.From <= 1, resident.Shown(1, _ => 0), "a resident comes with its stage");
            }
        }

        [Test]
        public void TheCampsPeopleAreTheSameEveryRunAndNotAllAlike()
        {
            var a = CampResidentRules.LookOf(3);
            var b = CampResidentRules.LookOf(3);
            Assert.AreEqual(HumanLookRules.Save(a), HumanLookRules.Save(b), "the same person every run and on every peer");
            var all = Enumerable.Range(0, 12).Select(i => HumanLookRules.Save(CampResidentRules.LookOf(i))).ToList();
            Assert.AreEqual(all.Count, all.Distinct().Count(), "everyone their own face");
        }

        [Test]
        public void MostOfTheCampsPeopleWearABeanieOrACapAndSomeCarryARucksack()
        {
            int head = System.Array.IndexOf(HumanLookRules.WearSlots, "head");
            const int n = 200;
            var hats = Enumerable.Range(0, n).Select(i => HumanLookRules.WearItems[head][CampResidentRules.LookOf(i).Wear[head] - 1]).ToList();
            int beanies = hats.Count(h => h == "beanie"), caps = hats.Count(h => h == "cap");
            Assert.Greater(beanies, n * 0.3f, "beanies");
            Assert.Greater(caps, n * 0.15f, "caps");
            int packs = Enumerable.Range(0, n).Count(CampResidentRules.CarriesPack);
            Assert.That(packs, Is.InRange(n / 4, n * 3 / 5), "some carry a rucksack");
            Assert.AreEqual(CampResidentRules.CarriesPack(5), CampResidentRules.CarriesPack(5), "the same every run");
        }

        [Test]
        public void TheTablesPeopleSitOnItsBenchesFacingIt()
        {
            var p = Start(7);
            var camp = p.Camp;
            var table = camp.Pieces.Where(x => x.Kind == CampPieceKind.Table && !x.OfBuilding).Single(); // (the common one; the storehouse's are its own)
            var sitters = camp.Residents.Where(r => r.Seated).ToList();
            Assert.GreaterOrEqual(sitters.Count, 2, "people at the table");
            foreach (var r in sitters)
            {
                var at = r.Pose.position - table.At;
                Assert.AreEqual(CampPlan.BenchTop, r.Pose.position.y, 1e-3f, "on the bench's top");
                Assert.AreEqual(CampPlan.BenchOff, Mathf.Abs(at.z), 1e-3f, "on a bench");
                Assert.Less(Mathf.Abs(at.x), 1.0f, "along it, not off its end");
                var face = r.Pose.rotation * Vector3.forward;
                Assert.Greater(Vector3.Dot(face, -new Vector3(0f, 0f, at.z).normalized), 0.99f, "facing the table");
                Assert.IsFalse(r.Crouch, "sitting, not squatting");
                Assert.Greater(camp.Residents.Where(o => o.Seated && !o.Equals(r)).Min(o => Vector3.Distance(o.Pose.position, r.Pose.position)), 0.55f, "room for each");
            }
        }

        [Test]
        public void AResidentLooksAtAPlayerWhoComesNearButNotBehindItOrFarAway()
        {
            var eyes = new Vector3(0f, 1.6f, 0f);
            var body = Quaternion.identity; // facing +Z
            var right = CampResidentRules.HeadTurn(eyes, body, new Vector3(2f, 1.6f, 2f));
            Assert.AreEqual(45f, right.x, 0.5f, "to the right");
            Assert.AreEqual(0f, right.y, 0.5f, "level");
            Assert.Less(CampResidentRules.HeadTurn(eyes, body, new Vector3(-1f, 1.6f, 1f)).x, 0f, "to the left");
            Assert.Greater(CampResidentRules.HeadTurn(eyes, body, new Vector3(0f, 0.6f, 2f)).y, 0f, "down at a squatting player");
            Assert.AreEqual(CampResidentRules.MaxYaw, CampResidentRules.HeadTurn(eyes, body, new Vector3(3f, 1.6f, -0.5f)).x, 0.01f, "at most so far round");
            Assert.AreEqual(Vector2.zero, CampResidentRules.HeadTurn(eyes, body, new Vector3(0.2f, 1.6f, -3f)), "not behind it");
            Assert.AreEqual(Vector2.zero, CampResidentRules.HeadTurn(eyes, body, new Vector3(0f, 1.6f, 9f)), "not from far away");
            var turned = CampResidentRules.HeadTurn(eyes, Quaternion.Euler(0f, 90f, 0f), new Vector3(2f, 1.6f, -2f));
            Assert.AreEqual(45f, turned.x, 0.5f, "in its own turn");
        }
    }
}
