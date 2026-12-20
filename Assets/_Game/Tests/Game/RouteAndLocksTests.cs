using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The route through the sewers, the vote for the next house, safes and locked doors.</summary>
    public class RouteAndLocksTests
    {
        [Test]
        public void LateHousesWaitTheirTurnOnTheRoute()
        {
            var late = new RunSettings().LateHouses;
            Assert.IsTrue(late.Any(l => l.Kind == HouseKind.Abandoned && l.FromHouse > 0), "the abandoned station is a late house");
            bool came = false;
            for (int run = 1; run <= 60; run++)
            {
                var map = new RunMap(run * 7919, late);
                for (int depth = 0; depth < 7; depth++)
                    for (int lane = 0; lane < map.LanesAt(depth); lane++)
                    {
                        var node = map.Node(depth, lane);
                        Assert.IsTrue(LateHouse.Allowed(late, node.Kind, depth), $"run {run}: {node.Kind} at house {depth}");
                        Assert.AreEqual(HouseKinds.Of(node.Seed, depth), node.Kind);
                        Assert.AreEqual(node.Seed, new RunMap(run * 7919, late).Node(depth, lane).Seed, "every peer agrees");
                        came |= node.Kind == HouseKind.Abandoned;
                    }
            }
            Assert.IsTrue(came, "and comes later");
        }

        [Test]
        public void TheHouseBuiltIsTheOneTheTunnelShowed()
        {
            // the run keeps its seed on the way from the sewer to the first house (it used to draw a new one there:
            // the panel said hospital, the car arrived at a garage)
            const int run = 4242;
            int seed = RunMap.SeedFor(run, 0, () => 999);
            Assert.AreEqual(run, seed);
            var shown = new RunMap(run);
            var built = new RunMap(seed);
            for (int lane = 0; lane < shown.LanesAt(0); lane++)
            {
                Assert.AreEqual(shown.Node(0, lane).Seed, built.Node(0, lane).Seed, $"first house, tunnel {lane}");
                Assert.AreEqual(shown.Node(0, lane).Kind, built.Node(0, lane).Kind);
            }
            Assert.AreEqual(999, RunMap.SeedFor(0, 0, () => 999), "a run without a seed draws one");
            Assert.AreEqual(7, RunMap.SeedFor(run, 7, () => 999), "-seed wins");
        }

        [Test]
        public void TheCampsThreeTunnelsLeadToThreeDifferentPlaces()
        {
            for (int run = 1; run <= 60; run++)
            {
                var map = new RunMap(run);
                var kinds = Enumerable.Range(0, map.LanesAt(0)).Select(l => map.Node(0, l).Kind).ToList();
                Assert.AreEqual(3, kinds.Distinct().Count(), $"run {run}: {string.Join(", ", kinds)}");
                Assert.AreEqual(map.Node(0, 2).Seed, new RunMap(run).Node(0, 2).Seed, "the same on every peer");
            }
        }

        [Test]
        public void TheRouteStartsInTheSewerAndAlwaysBranches()
        {
            var map = new RunMap(12345);
            Assert.AreEqual(1, map.LanesAt(RunMap.StartDepth), "one sewer at the start");
            Assert.AreEqual(SewerBranches.Count, map.LanesAt(0), "three first houses: one per tunnel of the camp");
            CollectionAssert.AreEqual(Enumerable.Range(0, map.LanesAt(0)), map.Next(RunMap.StartDepth, 0), "every first house is open");
            bool sawOne = false, sawThree = false;
            for (int d = 0; d < 30; d++)
            {
                int n = map.LanesAt(d + 1);
                Assert.That(n, Is.InRange(RunMap.MinLanes, RunMap.MaxLanes));
                var reached = new HashSet<int>();
                for (int lane = 0; lane < map.LanesAt(d); lane++)
                {
                    var next = map.Next(d, lane);
                    Assert.That(next.Count, Is.InRange(1, 3), $"depth {d} lane {lane}: 1 to 3 ways on");
                    Assert.IsTrue(next.All(j => j >= 0 && j < n));
                    CollectionAssert.AllItemsAreUnique(next);
                    sawOne |= next.Count == 1;
                    sawThree |= next.Count == 3;
                    reached.UnionWith(next);
                }
                Assert.AreEqual(n, reached.Count, $"depth {d + 1}: every house can be reached");
            }
            Assert.IsTrue(sawOne && sawThree, "sometimes one way, sometimes three");
        }

        [Test]
        public void EveryPeerDrawsTheSameRoute()
        {
            var a = new RunMap(77);
            var b = new RunMap(77);
            for (int d = 0; d < 10; d++)
                for (int lane = 0; lane < a.LanesAt(d); lane++)
                {
                    CollectionAssert.AreEqual(a.Next(d, lane), b.Next(d, lane));
                    Assert.AreEqual(a.Node(d, lane).Seed, b.Node(d, lane).Seed);
                }
            Assert.AreEqual(LevelRandom.LevelSeed(77, 3), a.Node(3, 0).Seed, "row 0 keeps the classic house seed");
            Assert.AreNotEqual(a.Node(3, 0).Seed, a.Node(3, 1).Seed, "houses of a column differ");
            Assert.AreNotEqual(new RunMap(78).Node(2, 1).Seed, a.Node(2, 1).Seed);
        }

        [Test]
        public void TunnelsLeadToTheWaysInOrder()
        {
            CollectionAssert.AreEqual(new[] { 1 }, SewerBranches.Slots(1), "one way: the middle tunnel");
            CollectionAssert.AreEqual(new[] { 0, 2 }, SewerBranches.Slots(2), "two: the side ones");
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, SewerBranches.Slots(3));
            Assert.AreEqual(-1, SewerBranches.WayOf(1, 2), "the middle is barred with two ways");
            Assert.AreEqual(1, SewerBranches.WayOf(2, 2));
            Assert.AreEqual(-1, SewerBranches.WayOf(-1, 3), "not in any tunnel");
            for (int ways = 1; ways <= 3; ways++)
                Assert.That(new RunMap(ways).Next(0, 0).Count, Is.LessThanOrEqualTo(SewerBranches.Count), "never more ways than tunnels");
        }

        [Test]
        public void SteppingOutOfATunnelTakesTheVoteBack()
        {
            var votes = new RouteVotes();
            var options = new List<int> { 0, 1 };
            votes.Cast(1, 0);
            votes.Cast(2, 1);
            Assert.IsTrue(votes.Everyone(new ulong[] { 1, 2 }, options));
            int v = votes.Version;
            votes.Remove(2);
            Assert.Greater(votes.Version, v);
            Assert.IsFalse(votes.Everyone(new ulong[] { 1, 2 }, options));
            votes.Remove(2);
            Assert.AreEqual(v + 1, votes.Version, "removing twice changes nothing");
        }

        [Test]
        public void ARunStartsInTheSewerWithNothingToPay()
        {
            var run = new RunState();
            run.BeginRun();
            Assert.AreEqual(RunPhase.Sewer, run.Phase);
            Assert.AreEqual(RunMap.StartDepth, run.LevelIndex);
            Assert.IsTrue(run.QuotaMet, "no quota before the first house");
            Assert.AreEqual(RunState.Exit.NextLevel, run.Advance(run.Quota));
        }

        [Test]
        public void TheMajorityChoosesATieIsDecidedByChance()
        {
            var votes = new RouteVotes();
            var options = new List<int> { 0, 2 };
            ulong[] team = { 1, 2, 3 };
            votes.Cast(1, 0);
            votes.Cast(2, 2);
            Assert.IsFalse(votes.Everyone(team, options));
            votes.Cast(3, 2);
            Assert.IsTrue(votes.Everyone(team, options));
            Assert.AreEqual(2, votes.Winner(options, new System.Random(1)));
            votes.Cast(3, 1);
            Assert.IsFalse(votes.Everyone(team, options), "a vote for a house you cannot reach does not count");

            votes.Cast(3, 0);
            votes.Cast(4, 2);
            var winners = new HashSet<int>();
            for (int seed = 0; seed < 40; seed++) winners.Add(votes.Winner(options, new System.Random(seed)));
            CollectionAssert.AreEquivalent(new[] { 0, 2 }, winners, "2 : 2 — either can win");
        }

        [Test]
        public void TheSafeOpensWithTheRightNumbersAndClanksOnWrongOnes()
        {
            var s = new SafeSettings { DialSize = 40, Digits = 3, HearRange = 6 };
            var lockState = new SafeLock(99, s);
            Assert.AreEqual(3, lockState.Digits);
            for (int i = 1; i < 3; i++)
            {
                int d = Mathf.Abs(lockState.CodeAt(i) - lockState.CodeAt(i - 1));
                Assert.GreaterOrEqual(Mathf.Min(d, 40 - d), 10, "every digit needs a real search");
            }
            int code0 = lockState.CodeAt(0);
            lockState.SetDial(code0 + 20);
            Assert.AreEqual(0f, lockState.Closeness(), "far away: quiet");
            Assert.AreEqual(SafeLock.Result.Wrong, lockState.Try());
            Assert.AreEqual(0, lockState.Found);
            lockState.SetDial(code0 + 2);
            Assert.That(lockState.Closeness(), Is.InRange(0.3f, 0.99f), "close: louder");
            lockState.SetDial(code0);
            Assert.AreEqual(1f, lockState.Closeness(), 1e-4f, "on it");
            Assert.AreEqual(SafeLock.Result.Digit, lockState.Try());
            lockState.SetDial(lockState.CodeAt(1));
            Assert.AreEqual(SafeLock.Result.Digit, lockState.Try());
            lockState.SetDial(lockState.CodeAt(2));
            Assert.AreEqual(SafeLock.Result.Opened, lockState.Try());
            Assert.IsTrue(lockState.Open);
            Assert.AreEqual(SafeLock.Result.Nothing, lockState.Try());
        }

        [Test]
        public void TheDialWrapsAroundAndCountsTicks()
        {
            var lockState = new SafeLock(1, new SafeSettings { DialSize = 40, TurnSpeed = 1f });
            lockState.SetDial(39);
            Assert.AreEqual(2, lockState.Turn(2f), "39 → 1 passes two marks");
            Assert.AreEqual(1, lockState.Number);
            Assert.AreEqual(new SafeLock(5).CodeAt(0), new SafeLock(5).CodeAt(0), "the same safe has the same code on every peer");
        }

        [Test]
        public void SomeDoorsAreLockedButNeverAtTheLobby()
        {
            int locked = 0;
            foreach (var l in TestHouses.Sample)
            {
                if (l.LevelIndex == 0) { Assert.IsEmpty(l.LockedDoors, "the first house has no locks"); continue; }
                foreach (int i in l.LockedDoors)
                {
                    Assert.That(i, Is.InRange(0, l.AutoDoors.Count - 1));
                    Assert.GreaterOrEqual((l.DoorwayOf(i).Position - l.HatchPosition).magnitude, 7.5f);
                    locked++;
                }
            }
            Assert.Greater(locked, 0);
        }

        [Test]
        public void LockedDoorsDoNotChangeTheRestOfTheHouse()
        {
            var a = TestHouses.Get(1337, 3);
            var b = TestHouses.Make(1337, 3, new BuildingSettings { LockedDoorChance = 0f });
            Assert.IsEmpty(b.LockedDoors);
            CollectionAssert.AreEqual(a.Rooms.Select(r => (r.Type, r.Area)), b.Rooms.Select(r => (r.Type, r.Area)));
            Assert.AreEqual(a.AutoDoors.Count, b.AutoDoors.Count);
            Assert.AreEqual(a.RobotSpawns.Count, b.RobotSpawns.Count);
        }

        [Test]
        public void PressurePlatesLieInDoorways()
        {
            int plates = 0;
            foreach (var l in TestHouses.Sample)
            {
                int seed = l.Seed;
                foreach (var r in l.RobotSpawns.Where(r => r.Kind == RobotKind.PressurePlate))
                {
                    plates++;
                    int f = LevelLayout.FloorOf(r.Position.y);
                    bool inDoorway = l.Doorways.Any(d => d.Kind == EdgeType.Door && !d.Exterior && (d.Position - r.Position).sqrMagnitude < 0.01f);
                    bool inRoom = l.RoomAt(r.Position) != null;
                    Assert.IsTrue(inDoorway || inRoom, $"seed {seed}: a plate in a doorway (or a walkway when doorways ran out)");
                    Assert.IsFalse(l.LaserSpots.Any(s => (l.Doorways[s.Doorway].Position - r.Position).sqrMagnitude < 0.01f), "never together with a laser");
                }
            }
            Assert.Greater(plates, 0, "the sample has plates");
        }

        [Test]
        public void TheHatchIsOnlyNearOnItsOwnFloor()
        {
            var hatch = new Vector3(5f, 0f, 5f);
            Assert.IsTrue(Hatch.IsNear(new Vector3(6f, 0.05f, 6f), hatch));
            Assert.IsFalse(Hatch.IsNear(new Vector3(6f, LevelMetrics.FloorHeight + 0.05f, 6f), hatch), "right above it, upstairs");
            Assert.IsFalse(Hatch.IsNear(new Vector3(9.5f, 0.05f, 5f), hatch));
        }
    }
}
