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
    /// The bunker's hall in the run's first sewer (<see cref="SewerHall.MakeCamp"/>): the same every run — a room of 3 × 3
    /// cells and the car's bay beyond it, the three tunnels leaving the bay — the cordon the car does not pass, and the
    /// rescued people's looks. The rooms and what stands in them: BunkerLayoutTests.
    /// </summary>
    public class CampPlanTests
    {
        static readonly int[] Seeds = { 1, 7, 42, 1234 };

        static SewerPlan Start(int seed) => SewerPlan.Make(seed, RunMap.StartDepth);

        /// <summary>Hall-local ground of a point (x → x, z → y).</summary>
        static Vector2 Local(SewerPlan p, Vector3 at) => new(at.x - p.HubX, at.z);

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

        /// <summary>The van waits clear of the bunker's blast gates: behind its tail there is room for its open rear doors and for who walks out into the bay.</summary>
        [Test]
        public void TheVanWaitsClearOfTheBunkersGates()
        {
            var hull = AssetDatabase.LoadAssetAtPath<Stealth.Vehicles.Car>("Assets/_Game/Prefabs/Vehicles/Van.prefab").Hull;
            var p = Start(7);
            float tail = p.CarX - p.HubX + hull.transform.localPosition.z + hull.center.z - hull.size.z / 2f;
            Assert.Greater(tail - (CampPlan.GateX + CampPlan.GateFrame), 1.1f, "from the gates' frame to the van's tail");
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
