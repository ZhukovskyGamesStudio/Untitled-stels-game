using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A charging room's power dial (<see cref="ChargePower"/>): 0 % to 200 % in 10 % steps, 100 % by default; it scales how
    /// fast the room's docks charge, 0 % starves them, 200 % overflows (the room burns out). The terminal's screen looks into
    /// the room from a high corner.
    /// </summary>
    public class ChargePowerTests
    {
        static IEnumerable<LevelLayout> Wired() =>
            TestHouses.Corpus(27).Where(l => l.LevelIndex >= 2 && l.OverloadRooms.Count > 0);

        [Test]
        public void TheDialRunsFromNothingToOverflowAroundTheDefault()
        {
            Assert.AreEqual(100, ChargePower.Percent(ChargePower.Default));
            Assert.AreEqual(0, ChargePower.Percent(0));
            Assert.AreEqual(200, ChargePower.Percent(ChargePower.Steps));
            Assert.AreEqual(1f, ChargePower.Rate(ChargePower.Default), 1e-5f);
            Assert.AreEqual(0f, ChargePower.Rate(0), 1e-5f);
            Assert.AreEqual(0.5f, ChargePower.Rate(5), 1e-5f);
            Assert.AreEqual(1.5f, ChargePower.Rate(15), 1e-5f);
            Assert.IsFalse(ChargePower.Overflows(ChargePower.Steps - 1));
            Assert.IsTrue(ChargePower.Overflows(ChargePower.Steps));
            Assert.AreEqual(0f, ChargePower.Angle(ChargePower.Default), 1e-5f, "100 %: straight up");
            Assert.AreEqual(-ChargePower.HalfSweep, ChargePower.Angle(0), 1e-4f);
            Assert.AreEqual(ChargePower.HalfSweep, ChargePower.Angle(ChargePower.Steps), 1e-4f);
            for (int t = 0; t < 40; t += 7)
            for (int lv = 0; lv <= ChargePower.Steps; lv++)
                Assert.AreEqual((t, lv), ChargePower.Unpack(ChargePower.Pack(t, lv)));
            Assert.AreEqual((3, ChargePower.Steps), ChargePower.Unpack(ChargePower.Pack(3, 99)), "clamped");
        }

        /// <summary>The wrist on the knob does not let go for a new hold where the knob stops, at either end of its scale.</summary>
        [Test]
        public void TheHandKeepsItsHoldAtTheDialsStops()
        {
            foreach (int stop in new[] { 0, ChargePower.Steps })
            {
                float Roll(float level) => Player.HumanMath.DialRoll(-ChargePower.Angle(level) / 360f, Player.HumanMath.PowerRollSpan);
                float before = Mathf.Lerp(stop, ChargePower.Default, 0.02f);
                Assert.AreEqual(Mathf.Abs(ChargePower.Angle(stop) - ChargePower.Angle(before)), Mathf.Abs(Roll(stop) - Roll(before)), 0.01f, $"at {stop}");
                Assert.LessOrEqual(Mathf.Abs(Roll(stop)), Player.HumanMath.PowerRollSpan / 2f);
            }
        }

        /// <summary>The knob goes to its setting as a hand turns it: a step in a moment, the whole way round at an even pace, never past it.</summary>
        [Test]
        public void TheKnobTurnsAsAHandTurnsIt()
        {
            float Takes(int from, int to)
            {
                float shown = from, was = from, t = 0f;
                for (; shown != to && t < 10f; t += 0.01f)
                {
                    shown = ChargePower.Turned(shown, to, 0.01f);
                    Assert.That(shown, Is.InRange(Mathf.Min(from, to), Mathf.Max(from, to)));
                    Assert.Less(Mathf.Abs(shown - was) / 0.01f, 15f, "no wrist turns faster");
                    was = shown;
                }
                return t;
            }
            Assert.That(Takes(10, 11), Is.InRange(0.15f, 0.4f), "a step of the wheel");
            Assert.That(Takes(20, 0), Is.InRange(1.2f, 2f), "from one end to the other");
            Assert.AreEqual(7f, ChargePower.Turned(7f, 7, 0.01f), "it stands");
        }

        [Test]
        public void TheSettingIsReadFromTheHousesState()
        {
            var opened = new KeySet();
            Assert.AreEqual(ChargePower.Default, ChargePower.LevelOf(opened, 4), "nothing set: 100 %");
            opened.Add(OpenKeys.Power(4, 3));
            Assert.AreEqual(3, ChargePower.LevelOf(opened, 4));
            Assert.AreEqual(ChargePower.Default, ChargePower.LevelOf(opened, 5), "another terminal's dial");
            opened.Add(OpenKeys.Overload(4));
            Assert.AreEqual(ChargePower.Steps, ChargePower.LevelOf(opened, 4), "overflowed: it stays at the top");
            Assert.AreNotEqual(OpenKeys.Power(1, 0), OpenKeys.Power(0, 1));
        }

        [Test]
        public void TheDocksChargeAtTheirRoomsSetting()
        {
            var l = Wired().First();
            var (terminal, room) = l.OverloadRooms.First();
            Assert.AreEqual(terminal, ChargePower.TerminalOf(l, room));
            Assert.AreEqual(-1, ChargePower.TerminalOf(l, -1));
            var dock = l.ChargingDocks.First(d => l.RoomOfDock(d) == room).position;
            var opened = new KeySet();
            Assert.AreEqual(1f, ChargePower.RateAt(l, dock, opened), 1e-5f);
            opened.Add(OpenKeys.Power(terminal, 0));
            Assert.AreEqual(0f, ChargePower.RateAt(l, dock, opened), 1e-5f, "0 %: the docks are dead");
            opened.Clear();
            opened.Add(OpenKeys.Power(terminal, 15));
            Assert.AreEqual(1.5f, ChargePower.RateAt(l, dock, opened), 1e-5f);
            opened.Add(OpenKeys.Overload(terminal));
            Assert.AreEqual(0f, ChargePower.RateAt(l, dock, opened), 1e-5f, "burnt out");
            Assert.AreEqual(1f, ChargePower.RateAt(null, dock, opened), 1e-5f, "no house");
            var elsewhere = l.ChargingDocks.FirstOrDefault(d => ChargePower.TerminalOf(l, l.RoomOfDock(d)) < 0);
            if (l.ChargingDocks.Any(d => ChargePower.TerminalOf(l, l.RoomOfDock(d)) < 0))
                Assert.AreEqual(1f, ChargePower.RateAt(l, elsewhere.position, opened), 1e-5f, "a room with no dial");
        }

        [Test]
        public void TheScreenLooksIntoItsRoomFromHighUp()
        {
            int rooms = 0;
            foreach (var l in Wired())
            foreach (int room in l.OverloadRooms.Values)
            {
                rooms++;
                var r = l.Rooms[room];
                var view = ChargePower.View(l, room);
                float floor = LevelLayout.FloorY(r.Floor);
                Assert.AreEqual(room, l.RoomAt(new Vector3(view.position.x, floor + 0.3f, view.position.z))?.Id, $"seed {l.Seed}: the eye is in its room");
                Assert.Greater(view.position.y, floor + 1.8f, $"seed {l.Seed}: high");
                Assert.Less(view.position.y, floor + LevelMetrics.WallHeight, $"seed {l.Seed}: under the ceiling");
                Assert.Less((view.rotation * Vector3.forward).y, 0f, $"seed {l.Seed}: looking down into it");
            }
            Assert.Greater(rooms, 0);
        }

        /// <summary>
        /// The terminal works from afar: it never stands in a charging room, its own or another one — a desk or a kiosk
        /// there was the nearest spot of all. Barred from there, nearly every room still has one (this corpus:
        /// 6 of 115 rooms have none; a garage's or an apartment block's core often holds no other spot, nor the cheat menu's small test house's: they are not counted).
        /// </summary>
        [Test]
        public void TheTerminalNeverStandsInAChargingRoom()
        {
            var houses = TestHouses.Corpus(27).Concat(TestHouses.Kinds(1, 3).Select(k => k.layout))
                .Concat(TestHouses.First(HouseKind.Hospital, 30, seed => 1 + seed % 4)).ToList();
            int rooms = 0, without = 0;
            var bare = new System.Text.StringBuilder();
            foreach (var l in houses)
            {
                foreach (var (terminal, room) in l.OverloadRooms)
                {
                    int at = l.Plan.RoomAt(l.Props[terminal].Position + Vector3.up * 0.3f)?.Id ?? -1;
                    Assert.GreaterOrEqual(at, 0, $"seed {l.Seed} house {l.LevelIndex}: the terminal of charging room {room} is in no room");
                    Assert.IsFalse(l.IsChargingRoom(at), $"seed {l.Seed} house {l.LevelIndex}: the terminal of charging room {room} stands in charging room {at}");
                }
                if (l.PlanKind is HouseKind.Garage or HouseKind.Apartments or HouseKind.TestRooms) continue;
                rooms += l.ChargingRooms.Count;
                foreach (int r in l.ChargingRooms.Where(r => ChargePower.TerminalOf(l, r) < 0))
                {
                    without++;
                    bare.Append($" {l.Seed}/{l.LevelIndex} {l.PlanKind} room {r};");
                }
            }
            TestContext.WriteLine($"{without} of {rooms} charging rooms have no terminal");
            Assert.Greater(rooms, 60);
            // (2026-12-22: 6 of 115 — two each in an abandoned complex, a business centre and the dental clinic 122/3, whose core
            // holds surgeries, the intensive care, a utility room and a lounge: no desk and nothing a stand can take the place of
            // once the lounge's rolls gave it no armchair. A core with no spot at all is TerminalPlan's gap, not a furnishing bug.
            // No headroom is left at 6 %: the next miss means giving that core a spot — not another point here.)
            Assert.LessOrEqual(without, rooms * 0.06f, $"{without} of {rooms} charging rooms have no terminal:{bare}");
        }

        [Test]
        public void TheBatteryFillsAtTheDocksSpeed()
        {
            Assert.AreEqual(0.6f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 3f, 10f, 0f, 2f), 1e-4f, "200 %: twice as fast");
            Assert.AreEqual(0.15f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 3f, 10f, 0f, 0.5f), 1e-4f);
            Assert.AreEqual(0.4f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 30f, 10f, 0.4f, 0f), 1e-4f, "0 %: it keeps what it has");
        }

        [Test]
        public void AGuardOnAStarvedDockWakesForAsLongAsItsBatteryLasts()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var traits = new RobotTraits { AlarmHuntTime = 60f, RechargeTime = 10f };
            var brain = new RobotBrain(new RobotSenses(), traits, body, new System.Random(1));
            brain.SetDock(Vector3.zero, Vector3.forward, 0f);
            brain.Alarm(new Vector3(4f, 0f, 0f), 1f);
            float now = 1f;
            for (; now < 400f; now += 0.1f)
            {
                brain.Tick(now, 0.1f);
                if (brain.Resting) break;
            }
            Assert.IsTrue(brain.Resting, "its hunt over, it went home");
            float home = now;
            Assert.AreEqual(0f, brain.Charge(home), 1e-3f, "home empty");
            Assert.AreEqual(0.2f, brain.Charge(home + 2f), 1e-3f);
            brain.SetChargeRate(0.5f, home + 2f);
            Assert.AreEqual(0.2f, brain.Charge(home + 2f), 1e-3f, "keeps what it has");
            Assert.AreEqual(0.4f, brain.Charge(home + 6f), 1e-3f, "fills at half speed");
            brain.SetChargeRate(0f, home + 6f);
            Assert.AreEqual(0.4f, brain.Charge(home + 60f), 1e-3f, "dead dock: no more");
            brain.Alarm(new Vector3(4f, 0f, 0f), home + 60f);
            Assert.AreEqual(GuardShift.Hunting, brain.Shift);
            Assert.AreEqual(0.2f, brain.Charge(home + 72f), 1e-3f, "24 s of hunt (40 % of 60): 12 s left");
            Assert.AreEqual(0f, brain.Charge(home + 85f), 1e-3f);
        }
    }
}
