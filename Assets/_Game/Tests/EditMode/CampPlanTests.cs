using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The camp of survivors in the run's first sewer (<see cref="CampPlan"/>, <see cref="SewerHall.MakeCamp"/>): the same
    /// hall every run with the tunnels in its far wall, a plot and a stand for every building, and the camp's pieces of every
    /// stage inside the hall, clear of the car's ways, the columns, the plots, the stands and each other.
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
        public void TheCampsHallIsTheSameEveryRunWithItsTunnelsInTheFarWall()
        {
            var first = Start(Seeds[0]).Hall;
            foreach (int seed in Seeds)
            {
                var p = Start(seed);
                var h = p.Hall;
                Assert.AreEqual(HallForm.Camp, h.Form);
                Assert.AreEqual(SewerHall.CampLength * SewerHall.CampWidth, h.Cells.Count, "a full box");
                Assert.AreEqual(SewerHall.Heights - 1, h.Height, "the high vaults");
                CollectionAssert.AreEquivalent(first.Cells, h.Cells, "the same shape every run");
                Assert.AreEqual(SewerHall.TunnelCount, h.Mouths.Length, "no mouth bricked up");
                for (int i = 0; i < h.Mouths.Length; i++)
                {
                    Assert.AreEqual(h.MaxX, h.Mouths[i].position.x, 1e-3f, "in the far wall");
                    Assert.LessOrEqual(Mathf.Abs(h.Mouths[i].position.z), SewerHall.Cell * 1.01f, "from the middle rows");
                }
                Assert.Greater(h.Mouths[h.Tunnels[0]].position.z, h.Mouths[h.Tunnels[1]].position.z, "left to right as the car comes in");
                Assert.Greater(h.Mouths[h.Tunnels[1]].position.z, h.Mouths[h.Tunnels[2]].position.z);
                Assert.IsNotNull(p.Camp);
            }
            Assert.AreNotEqual(HallForm.Camp, SewerPlan.Make(7, 0).Hall.Form, "the halls under the houses roll their shapes");
        }

        [Test]
        public void EveryBuildingHasAPlotAndAStandFacingTheHallsMiddle()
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
                    Assert.Less(Mathf.Abs(at.z + front.z * 3f), Mathf.Abs(at.z), $"{building}: faces the hall's middle");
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
        public void ThePiecesOfEveryStageStandInTheHallClearOfTheCarTheColumnsThePlotsAndEachOther()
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
                    var shown = camp.Pieces.Where(x => x.Shown(stage)).ToList();
                    Assert.Greater(shown.Count, 3 + stage, $"stage {stage}: more of the camp each stage");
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
                    var board = new Vector2(p.Camp.Board.position.x - p.HubX, p.Camp.Board.position.z);
                    things.Add(("the board", board, 1.1f)); // (2.1 m wide)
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
                        for (int j = 0; j < i; j++)
                            Assert.GreaterOrEqual(Vector2.Distance(at, things[j].at), r + things[j].r, $"{where}: clear of {things[j].name}");
                    }
                }
            }
        }

        [Test]
        public void TheBoardFacesTheTeamComingIn()
        {
            var p = Start(7);
            var board = p.Camp.Board;
            var face = board.rotation * Vector3.forward;
            var entry = new Vector3(p.HubX, 0f, 0f);
            var toEntry = (entry - board.position).normalized;
            Assert.Greater(Vector3.Dot(face, toEntry), 0.9f, "its face to the way in");
            Assert.Greater(board.position.x, p.HubX, "in the hall");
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
        /// The way to each stand from the hall's middle: a strip 1.6 m wide straight in front of the stand, out to the car's
        /// open ground — no tent, crate, pole, board or resident in it at any stage (a big tent once stood right in front
        /// of the HR stand, and the stand could only be reached from the side).
        /// </summary>
        [Test]
        public void TheWayFromTheHallsMiddleToEveryStandStaysFreeAtEveryStage()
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
                    // out from the stand until the car's open ground
                    float length = 0f;
                    while (length < 12f && !CampPlan.CarWays.Any(w => w.Contains(s + dir * length))) length += 0.1f;
                    var strip = Rect.MinMaxRect(Mathf.Min(s.x - half, s.x + dir.x * length - half), Mathf.Min(s.y, s.y + dir.y * length),
                        Mathf.Max(s.x + half, s.x + dir.x * length + half), Mathf.Max(s.y, s.y + dir.y * length));
                    for (int stage = 0; stage < CampPlan.Stages; stage++)
                    {
                        foreach (var x in camp.Pieces.Where(x => x.Shown(stage)))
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
                    Assert.AreEqual(stand.yaw, k.Pose.rotation.eulerAngles.y, 0.5f, "facing the hall's middle with it");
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
            var table = camp.Pieces.Single(x => x.Kind == CampPieceKind.Table);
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
