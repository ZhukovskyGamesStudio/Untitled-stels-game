using NUnit.Framework;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The house's awareness (<see cref="Awareness"/>) and the factions (<see cref="RobotRoster.FactionOf"/>).</summary>
    public class AwarenessTests
    {
        [Test]
        public void ABiggerHouseTakesLongerAndLaterHousesLessToBecomeAware()
        {
            var s = new AwarenessSettings { BaseSeconds = 180f, SecondsPer100M2 = 16f, ShrinkPerDepth = 0.05f, ShrinkFloor = 0.6f, MinSeconds = 1f, MaxSeconds = 10000f };
            Assert.AreEqual(180f + 16f * 25f, Awareness.HouseTime(2500f, 0, s), 1e-3f, "base plus the floor area");
            Assert.Greater(Awareness.HouseTime(4000f, 0, s), Awareness.HouseTime(2000f, 0, s), "bigger: longer");
            Assert.Less(Awareness.HouseTime(2500f, 3, s), Awareness.HouseTime(2500f, 0, s), "deeper into the run: shorter");
            Assert.AreEqual(Awareness.HouseTime(2500f, 0, s) * 0.6f, Awareness.HouseTime(2500f, 50, s), 1e-3f, "never below the floor share");
            s.MinSeconds = 240f; s.MaxSeconds = 900f;
            Assert.AreEqual(240f, Awareness.HouseTime(0f, 9, s), 1e-3f);
            Assert.AreEqual(900f, Awareness.HouseTime(99999f, 0, s), 1e-3f);
        }

        [Test]
        public void TheMeterFillsByItselfOverTheHousesTime()
        {
            Assert.AreEqual(0f, Awareness.Percent(0f, 600f));
            Assert.AreEqual(1f, Awareness.Percent(6f, 600f), 1e-4f, "a hundredth of the time: one percent");
            Assert.AreEqual(50f, Awareness.Percent(300f, 600f), 1e-4f);
            Assert.AreEqual(100f, Awareness.Percent(5000f, 600f), "never past full");
        }

        [Test]
        public void WhatTheTeamDoesRaisesTheMeterByItsShare()
        {
            var s = new AwarenessSettings();
            Assert.Greater(Awareness.PercentOf(DangerEvent.Alarm, s), Awareness.PercentOf(DangerEvent.Hack, s), "an alarm costs more than a quiet hack");
            foreach (DangerEvent e in System.Enum.GetValues(typeof(DangerEvent)))
                Assert.Greater(Awareness.PercentOf(e, s), 0f, e.ToString());
            s.AlarmPercent = 10f;
            Assert.AreEqual(60f, Awareness.Seconds(DangerEvent.Alarm, 600f, s), 1e-3f, "10 % of a 600 s house: the clock jumps 60 s");
        }

        [Test]
        public void TheStagesFollowTheMeter()
        {
            var s = new AwarenessSettings { PatrolAt = 30f, SearchAt = 70f };
            Assert.AreEqual(AwarenessStage.Calm, Awareness.Stage(29.9f, s));
            Assert.AreEqual(AwarenessStage.Patrol, Awareness.Stage(30f, s));
            Assert.AreEqual(AwarenessStage.Search, Awareness.Stage(70f, s));
            Assert.AreEqual(AwarenessStage.Full, Awareness.Stage(100f, s));
        }

        [Test]
        public void GuardsGetUpAtPatrolTheRedZoneOnlyWhenFull()
        {
            Assert.AreEqual(AwarenessStage.Patrol, Awareness.WakesAt(DangerZone.Yellow));
            Assert.AreEqual(AwarenessStage.Full, Awareness.WakesAt(DangerZone.Red));
            Assert.IsFalse(Awareness.Searches(DangerZone.Yellow, AwarenessStage.Patrol));
            Assert.IsTrue(Awareness.Searches(DangerZone.Yellow, AwarenessStage.Search));
            Assert.IsFalse(Awareness.Searches(DangerZone.Red, AwarenessStage.Search), "the red zone keeps to its rooms until full");
            Assert.IsTrue(Awareness.Searches(DangerZone.Red, AwarenessStage.Full));
        }

        [Test]
        public void ArmedGuardsComeOneAfterAnotherOnceFull()
        {
            var s = new AwarenessSettings { ArmedGuards = 3, ArmedEvery = 4f };
            Assert.AreEqual(0, Awareness.ArmedDue(-1f, s), "not full: none");
            Assert.AreEqual(1, Awareness.ArmedDue(0f, s));
            Assert.AreEqual(2, Awareness.ArmedDue(4f, s));
            Assert.AreEqual(3, Awareness.ArmedDue(500f, s), "never more than the number");
            s.ArmedGuards = 0;
            Assert.AreEqual(0, Awareness.ArmedDue(500f, s));
        }

        [Test]
        public void TheSameComputerCountsAgainOnlyAfterItsCooldown()
        {
            var s = new AwarenessSettings { ComputerCooldown = 20f };
            Assert.IsTrue(Awareness.ComputerCounts(float.NegativeInfinity, 5f, s));
            Assert.IsFalse(Awareness.ComputerCounts(5f, 24f, s));
            Assert.IsTrue(Awareness.ComputerCounts(5f, 25f, s));
        }

        [Test]
        public void EveryFloorHasAlarmSpeakersAndEveryCorridorOne()
        {
            var s = new AlarmSoundSettings();
            foreach (var l in TestHouses.Sample)
            {
                var speakers = AlarmSpeakers.Plan(l.Plan, l.Seed, s);
                foreach (var r in l.Plan.Rooms)
                {
                    Assert.IsTrue(speakers.Exists(k => k.Floor == r.Floor), $"seed {l.Seed}: floor {r.Floor} has a speaker");
                    if (r.Type is RoomType.Corridor or RoomType.Hall or RoomType.Lobby)
                        Assert.IsTrue(speakers.Exists(k => k.Floor == r.Floor && Mathf.Abs(k.Position.x - r.Center.x) < 0.01f && Mathf.Abs(k.Position.z - r.Center.z) < 0.01f),
                            $"seed {l.Seed}: the {r.Type} {r.Id} has one");
                }
                foreach (var k in speakers)
                    Assert.AreEqual(LevelLayout.FloorY(k.Floor) + LevelMetrics.WallHeight - AlarmSpeakers.BelowCeiling, k.Position.y, 1e-3f, "under its floor's ceiling");
                Assert.AreEqual(speakers.Count, AlarmSpeakers.Plan(l.Plan, l.Seed, s).Count, "the same on every peer");
            }
        }

        [Test]
        public void TheHousesClockRunsOnWhenAnAlarmMovesItsStartBeforeTheSessionsBeginning()
        {
            // 2026-12-24: the first alarm of a young session put the start below 0, which read as "nobody has come up yet"
            Assert.IsFalse(Awareness.Runs(0));
            Assert.AreEqual(0f, Awareness.Clock(0, 50.0));
            double start = Awareness.Jump(40.0, 90f);
            Assert.IsTrue(Awareness.Runs(start));
            Assert.AreEqual(100f, Awareness.Clock(start, 50.0), 1e-3f, "10 s it ran and the 90 s it jumped");
            Assert.IsTrue(Awareness.Runs(Awareness.Jump(90.0, 90f)), "a jump to exactly 0 is still a clock that runs");
        }

        [Test]
        public void AnAlarmSoundsOnOneFloorTheStairsPickOne()
        {
            float h = LevelMetrics.FloorHeight;
            Assert.AreEqual(0, AlarmSpeakers.FloorOf(new Vector3(0f, 0.1f, 0f), 3));
            Assert.AreEqual(1, AlarmSpeakers.FloorOf(new Vector3(0f, h + 0.1f, 0f), 3));
            Assert.AreEqual(0, AlarmSpeakers.FloorOf(new Vector3(0f, h * 0.3f, 0f), 3), "most of the stairs: the floor below");
            Assert.AreEqual(1, AlarmSpeakers.FloorOf(new Vector3(0f, h * 0.9f, 0f), 3), "near the top: the floor above");
            Assert.AreEqual(2, AlarmSpeakers.FloorOf(new Vector3(0f, h * 9f, 0f), 3), "within the house's floors");
            Assert.AreEqual(0, AlarmSpeakers.FloorOf(new Vector3(0f, -6f, 0f), 3));
        }

        [Test]
        public void OnlyTheHousesOwnRobotsTellItTheyHaveSpottedSomeone()
        {
            var s = new AwarenessSettings { SpottedPercent = 2f, SpottedCooldown = 20f };
            Assert.Less(Awareness.PercentOf(DangerEvent.Spotted, s), Awareness.PercentOf(DangerEvent.Alarm, s), "a little, much less than an alarm");
            Assert.IsTrue(Awareness.TellsTheHouse(Faction.Servant));
            Assert.IsFalse(Awareness.TellsTheHouse(Faction.Renegade), "a renegade is not part of the house");
            Assert.IsTrue(Awareness.SpottingCounts(float.NegativeInfinity, 0f, s));
            Assert.IsFalse(Awareness.SpottingCounts(0f, 19f, s), "one chase: once");
            Assert.IsTrue(Awareness.SpottingCounts(0f, 20f, s));
        }

        [Test]
        public void ReinforcementsAreServantsOfTheZoneTheClockAllows()
        {
            var table = RobotRoster.DefaultRobots();
            for (int i = 0; i < 300; i++)
            {
                var early = RobotRoster.PickReinforcement(table, 9, new System.Random(i), DangerZone.Yellow);
                Assert.AreEqual(DangerZone.Yellow, RobotRoster.ZoneOf(early), $"{early}: early ones are of the yellow zone");
                Assert.AreEqual(Faction.Servant, RobotRoster.FactionOf(early), $"{early}: a renegade does not come when called");
                var late = RobotRoster.PickReinforcement(table, 9, new System.Random(i), DangerZone.Red);
                Assert.AreNotEqual(DangerZone.Green, RobotRoster.ZoneOf(late));
                Assert.AreEqual(Faction.Servant, RobotRoster.FactionOf(late));
            }
        }

        [Test]
        public void TheSpiderIsARenegade()
        {
            Assert.AreEqual(Faction.Renegade, RobotRoster.FactionOf(RobotKind.Spider));
            Assert.AreEqual(Faction.Servant, RobotRoster.FactionOf(RobotKind.Guard));
            Assert.AreEqual(Faction.Servant, RobotRoster.FactionOf(RobotKind.Worker));
        }
    }
}
