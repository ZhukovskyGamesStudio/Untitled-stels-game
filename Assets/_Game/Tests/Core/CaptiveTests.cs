using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>Knocked out, carried and held (<see cref="CaptiveRules"/>, <see cref="HaulRules"/>, <see cref="Prison"/>) and the ailments (<see cref="AilmentRules"/>, <see cref="Hazards"/>).</summary>
    public class CaptiveTests
    {
        [Test]
        public void ATeammateFreesFromAPlaceButNotOffARobotsBack()
        {
            Assert.IsTrue(CaptiveRules.CanFree(CaptiveKind.None), "lying on the floor");
            Assert.IsTrue(CaptiveRules.CanFree(CaptiveKind.Prison));
            Assert.IsTrue(CaptiveRules.CanFree(CaptiveKind.Cocoon));
            Assert.IsTrue(CaptiveRules.CanFree(CaptiveKind.Lair));
            Assert.IsFalse(CaptiveRules.CanFree(CaptiveKind.Carried), "stop the robot first");
            Assert.IsFalse(CaptiveRules.CanFree(CaptiveKind.Ward), "the sleeper wakes by themself");
        }

        [Test]
        public void FreeingFromAPlaceTakesLonger()
        {
            var s = new CaptiveSettings { FreeTime = 4f };
            Assert.AreEqual(2f, CaptiveRules.FreeTime(CaptiveKind.None, 2f, s));
            Assert.AreEqual(4f, CaptiveRules.FreeTime(CaptiveKind.Prison, 2f, s));
            Assert.AreEqual(4f, CaptiveRules.FreeTime(CaptiveKind.Cocoon, 2f, s));
        }

        [Test]
        public void ALonePlayerComesRoundAFewTimes()
        {
            var s = new CaptiveSettings { SoloRescues = 2, SoloGetUpDelay = 10f, SoloEscapeDelay = 25f };
            Assert.AreEqual(10f, CaptiveRules.SoloRescueAfter(CaptiveKind.None, 1, 0, s));
            Assert.AreEqual(25f, CaptiveRules.SoloRescueAfter(CaptiveKind.Prison, 1, 1, s));
            Assert.Less(CaptiveRules.SoloRescueAfter(CaptiveKind.None, 1, 2, s), 0f, "the rescues are used up");
            Assert.Less(CaptiveRules.SoloRescueAfter(CaptiveKind.None, 2, 0, s), 0f, "in a team a teammate must come");
            Assert.Less(CaptiveRules.SoloRescueAfter(CaptiveKind.Carried, 1, 0, s), 0f, "not off a robot's back");
        }

        [Test]
        public void TheRunIsLostWhenNobodyComesBack()
        {
            Assert.IsFalse(CaptiveRules.Wiped(2, 1, 0, false), "one is still up");
            Assert.IsTrue(CaptiveRules.Wiped(2, 2, 0, true), "a team gets no rescue of its own");
            Assert.IsFalse(CaptiveRules.Wiped(2, 2, 1, false), "the sleeper in the ward wakes");
            Assert.IsFalse(CaptiveRules.Wiped(1, 1, 0, true), "a lone player with a rescue left comes round");
            Assert.IsTrue(CaptiveRules.Wiped(1, 1, 0, false));
            Assert.IsFalse(CaptiveRules.Wiped(0, 0, 0, false), "nobody in the session");
        }

        [Test]
        public void OnlyTheServantsCarryTheirVictimsAway()
        {
            Assert.IsTrue(CaptiveRules.Carried(DownCause.Servant));
            Assert.IsFalse(CaptiveRules.Carried(DownCause.Renegade));
            Assert.IsFalse(CaptiveRules.Carried(DownCause.Self), "a fall, the gas");
            Assert.AreEqual(CaptiveKind.Prison, HaulRules.PlaceOf(RobotKind.Guard));
        }

        [Test]
        public void ACarrierWalksLiftsCarriesAndPutsDown()
        {
            var step = HaulStep.Fetch;
            step = HaulRules.Next(step, liftable: true, held: false, near: false, timeUp: false);
            Assert.AreEqual(HaulStep.Fetch, step, "still walking to the body");
            step = HaulRules.Next(step, true, false, near: true, false);
            Assert.AreEqual(HaulStep.Lift, step);
            Assert.AreEqual(HaulStep.Lift, HaulRules.Next(step, true, false, true, timeUp: false), "lifting takes its time");
            step = HaulRules.Next(step, true, false, true, timeUp: true);
            Assert.AreEqual(HaulStep.Carry, step);
            Assert.AreEqual(HaulStep.Carry, HaulRules.Next(step, false, held: true, near: false, false));
            step = HaulRules.Next(step, false, true, near: true, false);
            Assert.AreEqual(HaulStep.Put, step);
            Assert.AreEqual(HaulStep.None, HaulRules.Next(step, false, true, true, timeUp: true), "put down: done");
        }

        [Test]
        public void ACarrierGivesUpWhenTheBodyIsGone()
        {
            Assert.AreEqual(HaulStep.None, HaulRules.Next(HaulStep.Fetch, liftable: false, false, false, false), "revived before it came");
            Assert.AreEqual(HaulStep.None, HaulRules.Next(HaulStep.Lift, liftable: false, false, true, false));
            Assert.AreEqual(HaulStep.None, HaulRules.Next(HaulStep.Carry, false, held: false, false, false), "the body was dropped");
        }

        [Test]
        public void ACarrierStalledOnItsWayLetsTheBodyGo()
        {
            // 2026-12-18 co-op: a guard stood for good half way with a player on its back, deaf to everything else
            Assert.AreEqual(HaulStep.None, HaulRules.Next(HaulStep.Carry, false, held: true, near: false, false, stalled: true), "it lets go");
            Assert.AreEqual(HaulStep.None, HaulRules.Next(HaulStep.Fetch, liftable: true, false, near: false, false, stalled: true), "it cannot reach the body");
            Assert.AreEqual(HaulStep.Lift, HaulRules.Next(HaulStep.Lift, true, false, true, timeUp: false, stalled: true), "lifting is no walk");
        }

        [Test]
        public void AHaulIsStalledOnlyAfterGettingNoNearerForTheGiveUpTime()
        {
            var progress = new HaulProgress();
            progress.Restart(0f);
            Assert.IsFalse(progress.Stalled(20f, 0f, 10f));
            Assert.IsFalse(progress.Stalled(15f, 6f, 10f), "it came nearer");
            Assert.IsFalse(progress.Stalled(15.2f, 15f, 10f), "nine seconds of standing");
            Assert.IsFalse(progress.Stalled(14.8f, 15.5f, 10f), "a step of less than the gain is no progress, but the time is not up");
            Assert.IsTrue(progress.Stalled(15.1f, 16f, 10f), "ten seconds no nearer than at 6 s");
            Assert.IsFalse(progress.Stalled(15.1f, 1000f, 0f), "0: it never gives up");
            progress.Restart(20f);
            Assert.IsFalse(progress.Stalled(15.1f, 21f, 10f), "a new leg counts anew");
        }

        [Test]
        public void ALongWayThatFirstLeadsAwayFromThePrisonIsProgressAllTheSame()
        {
            // down one corridor and back along the next: for half of it the prison only gets further off in a straight line
            var route = new HaulRoute();
            Assert.IsFalse(route.Follow(Vector3.zero, out _), "no way yet");
            route.Take(new[] { Vector3.zero, new Vector3(30f, 0f, 0f), new Vector3(30f, 0f, 2f), new Vector3(0f, 0f, 2f) });
            var progress = new HaulProgress();
            progress.Restart(0f);
            float now = 0f, last = float.MaxValue;
            for (float x = 0f; x <= 29.5f; x += 0.5f, now += 0.5f)
            {
                Assert.IsTrue(route.Follow(new Vector3(x, 0f, 0.3f), out float left), $"on its way at {x}");
                Assert.LessOrEqual(left, last + 1e-3f, "never further than it was");
                Assert.IsFalse(progress.Stalled(left, now, 10f), $"walking its way at {x}");
                last = left;
            }
            for (float x = 29.5f; x >= 0f; x -= 0.5f, now += 0.5f)
            {
                Assert.IsTrue(route.Follow(new Vector3(x, 0f, 2f), out float left));
                Assert.IsFalse(progress.Stalled(left, now, 10f), $"on the way back at {x}");
                last = left;
            }
            Assert.Less(last, 1f, "it is there");
            Assert.IsTrue(progress.Stalled(last, now + 10f, 10f), "standing it gives up after all");
        }

        [Test]
        public void ACarrierOffItsWayTakesAnotherAndItsStandingGoesOn()
        {
            var route = new HaulRoute();
            route.Take(new[] { Vector3.zero, new Vector3(20f, 0f, 0f) });
            Assert.IsTrue(route.Follow(new Vector3(3f, 0f, 1f), out float left));
            Assert.AreEqual(17f, left, 1e-3f);
            Assert.IsFalse(route.Follow(new Vector3(3f, 0f, HaulRoute.Off + 1f), out _), "off its way");
            var progress = new HaulProgress();
            progress.Restart(0f);
            progress.Stalled(17f, 0f, 10f);
            progress.Reroute(40f);
            Assert.IsFalse(progress.Stalled(40f, 9f, 10f));
            Assert.IsTrue(progress.Stalled(40f, 10f, 10f), "another way is no progress by itself");
            progress.Restart(0f);
            progress.Stalled(17f, 0f, 10f);
            progress.Reroute(40f);
            Assert.IsFalse(progress.Stalled(38f, 9f, 10f));
            Assert.IsFalse(progress.Stalled(38f, 12f, 10f), "walking the longer one is");
        }

        [Test]
        public void EveryHouseHasAPrisonOffTheWayOut()
        {
            foreach (var l in TestHouses.Corpus(12))
            {
                Assert.GreaterOrEqual(l.PrisonRoom, 0, $"seed {l.Seed}: a room for the prisoners");
                Assert.Greater(l.PrisonSpots.Count, 0, $"seed {l.Seed}");
                Assert.AreNotEqual(l.EntryRoom, l.PrisonRoom, $"seed {l.Seed}: not where the team arrives");
                Assert.AreNotEqual(l.VaultRoom, l.PrisonRoom, $"seed {l.Seed}: not in the vault (shut to the robots)");
                foreach (var p in l.PrisonSpots)
                    Assert.AreEqual(l.PrisonRoom, l.RoomAt(p + Vector3.up * 0.3f)?.Id ?? -1, $"seed {l.Seed}: the spot {p} is in the prison's room");
            }
        }

        /// <summary>The prison is a room of its own in every house of every kind: one, a shut cell with a door of its own nobody locks and a bunk (but in the odd room whose doors leave no wall for it), never behind a key door.</summary>
        [Test]
        public void EveryHousesPrisonIsACell()
        {
            int houses = 0;
            var bunkless = new List<string>();
            // (the conspiracy theorist's houses: the prison was once their boarded-up room)
            var theorists = new[] { (509418115, 3), (750635458, 2), (1122989332, 2) }.Select(k => LevelGenerator.Generate(k.Item1, k.Item2, conspiracy: true));
            foreach (var l in TestHouses.Corpus(12).Concat(TestHouses.Kinds(1, 4).Select(k => k.layout)).Concat(theorists))
            {
                if (l.Kind == HouseKind.TestRooms) continue;
                string at = $"{l.Kind} {l.Seed}";
                Assert.AreEqual(1, l.Rooms.Count(r => r.Type == RoomType.Prison), $"{at}: prisons");
                Assert.AreEqual(RoomType.Prison, l.Rooms[l.PrisonRoom].Type, at);
                Assert.AreNotEqual(l.SealedRoom, l.PrisonRoom, $"{at}: the boarded-up room");
                Assert.AreNotEqual(DangerZone.Dead, l.ZoneOf(l.PrisonRoom), $"{at}: the renegades'");
                foreach (int i in l.LockedDoors)
                {
                    var d = l.DoorwayOf(i);
                    Assert.IsFalse(d.RoomA == l.PrisonRoom || d.RoomB == l.PrisonRoom, $"{at}: a lock on the prison");
                }
                houses++;
                if (!l.Props.Any(p => p.Kind == PropKind.BunkBed && l.RoomAt(p.Position + Vector3.up * 0.3f)?.Id == l.PrisonRoom)) bunkless.Add($"{at}: {l.Rooms[l.PrisonRoom].Bounds}");
                Assert.IsFalse(l.Plan.Openings.Any(o => o.Kind == EdgeType.Open && l.Plan.Walls[o.Wall] is var w && (w.RoomA == l.PrisonRoom || w.RoomB == l.PrisonRoom)), $"{at}: an open front");
                Assert.IsFalse(l.KeyDoors.Any(k => k.Rooms.Contains(l.PrisonRoom)), $"{at}: a key door before the prison");
            }
            Assert.LessOrEqual(bunkless.Count, houses * 0.1f, "prisons without a bunk:\n" + string.Join("\n", bunkless));
        }

        [Test]
        public void TheColourMadEyesComeOnAfterWakingAndGoSoftlyAtTheEnd()
        {
            var s = new AilmentSettings();
            double until = 1000.0, from = until - s.ColoursTime;
            Assert.AreEqual(0f, AilmentRules.Colours(until, until, s), "over");
            Assert.AreEqual(0f, AilmentRules.Colours(until + 5, until, s));
            Assert.AreEqual(0f, AilmentRules.Colours(5, 0, s), "never: nothing");
            Assert.AreEqual(0f, AilmentRules.Colours(from, until, s), 1e-4f, "nothing yet at the waking");
            Assert.AreEqual(0.5f, AilmentRules.Colours(from + s.ColoursFade / 2f, until, s), 1e-4f, "coming on");
            Assert.AreEqual(1f, AilmentRules.Colours(from + s.ColoursTime / 2f, until, s), "all of it in the middle");
            Assert.AreEqual(0.5f, AilmentRules.Colours(until - s.ColoursFade, until, s), 1e-4f, "going over twice as long");
            float last = 1f;
            for (double t = until - 2f * s.ColoursFade; t < until; t += 0.1)
            {
                float k = AilmentRules.Colours(t, until, s);
                Assert.LessOrEqual(k, last + 1e-5f, $"never back up while it goes ({t})");
                last = k;
            }
        }

        [Test]
        public void TheRoomSwimsRoundOneWayInWavesAndDiesAway()
        {
            var s = new AilmentSettings();
            double until = 1000.0;
            Assert.AreEqual(0f, AilmentRules.Dizziness(until, until, s), "over");
            Assert.AreEqual(0f, AilmentRules.Dizziness(until + 5, until, s));
            Assert.AreEqual(1f, AilmentRules.Dizziness(until - s.DizzyFade - 1f, until, s), "all of it until the last seconds");
            Assert.AreEqual(0.5f, AilmentRules.Dizziness(until - s.DizzyFade / 2f, until, s), 1e-4f, "dying away");
            Assert.AreEqual(0f, AilmentRules.Dizziness(5, 0, s), "never dizzy: nothing");

            float first = AilmentRules.Spin(900, until, s), slowest = float.MaxValue, fastest = 0f, left = 0f, right = 0f;
            for (double t = 900; t < 900 + s.DizzyWave * 2f; t += 0.02)
            {
                float spin = AilmentRules.Spin(t, until, s);
                Assert.Greater(spin * first, 0f, "one way for the whole spell");
                slowest = Mathf.Min(slowest, Mathf.Abs(spin));
                fastest = Mathf.Max(fastest, Mathf.Abs(spin));
                float tilt = AilmentRules.Tilt(t, s);
                Assert.LessOrEqual(Mathf.Abs(tilt), s.DizzyTilt + 1e-3f);
                left = Mathf.Min(left, tilt);
                right = Mathf.Max(right, tilt);
            }
            Assert.AreEqual(s.DizzySpin, fastest, 0.5f, "the height of a wave");
            Assert.AreEqual(s.DizzySpin * s.DizzyLull, slowest, 0.5f, "between two waves it nearly stops");
            Assert.Less(left, -s.DizzyTilt * 0.8f, "the view leans to one side…");
            Assert.Greater(right, s.DizzyTilt * 0.8f, "…and to the other");
            Assert.Less(AilmentRules.Spin(900, until, s) * AilmentRules.Spin(900, until + 1, s), 0f, "another time — the other way");
        }

        [Test]
        public void AMuddledHeadTurnsTheKeysRound()
        {
            var move = new Vector2(1f, 1f);
            Assert.AreEqual(move, AilmentRules.Move(move, Muddle.None));
            Assert.AreEqual(-move, AilmentRules.Move(move, Muddle.Inverted));
            Assert.AreEqual(new Vector2(-1f, 1f), AilmentRules.Move(move, Muddle.Mirrored));
            Assert.AreNotEqual(Muddle.None, AilmentRules.Pick(4));
            Assert.AreNotEqual(AilmentRules.Pick(4), AilmentRules.Pick(5), "both muddles come up");
        }

        [Test]
        public void ASleeperWakesWithOneAfterEffectAndAFewNapsShowThemAll()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                var last = (Sedation)255;
                for (int round = 0; round < 4; round++)
                {
                    var seen = new HashSet<Sedation>();
                    for (int i = 0; i < AilmentRules.Sedations; i++)
                    {
                        var s = AilmentRules.WakeWith(seed, round * AilmentRules.Sedations + i);
                        Assert.AreNotEqual(last, s, $"seed {seed}: two wakings in a row alike");
                        seen.Add(s);
                        last = s;
                    }
                    Assert.AreEqual(AilmentRules.Sedations, seen.Count, $"seed {seed}, round {round}: each after-effect once");
                }
            }
            var firsts = new HashSet<Sedation>();
            for (int seed = 0; seed < 40; seed++) firsts.Add(AilmentRules.WakeWith(seed, 0));
            Assert.AreEqual(AilmentRules.Sedations, firsts.Count, "any of them can come first");
        }

        [Test]
        public void GooSlowsAndNetsHold()
        {
            var s = new AilmentSettings { GooSpeed = 0.5f };
            Assert.AreEqual(1f, AilmentRules.Speed(false, false, s));
            Assert.AreEqual(0.5f, AilmentRules.Speed(true, false, s));
            Assert.AreEqual(0f, AilmentRules.Speed(true, true, s));
        }

        [Test]
        public void AShriekDeafensForItsTimeThenHearingComesBackBitByBit()
        {
            var s = new AilmentSettings { DeafTime = 5f, DeafReturn = 6f, DeafMuffle = 300f };
            double until = 105.0; // deafened at 100
            Assert.AreEqual(1f, AilmentRules.Hearing(99.0, 0.0, s), "never deafened");
            Assert.AreEqual(1f, AilmentRules.Hearing(0.5, 0.0, s), "never deafened, the session just hosted (its time near 0)");
            Assert.AreEqual(0f, AilmentRules.Hearing(100.0, until, s));
            Assert.AreEqual(0f, AilmentRules.Hearing(104.9, until, s), "nothing at all for the five seconds");
            float early = AilmentRules.Hearing(106.0, until, s), mid = AilmentRules.Hearing(108.0, until, s);
            Assert.Less(early, 0.15f, "slowly at first");
            Assert.Less(early, mid);
            Assert.AreEqual(1f, AilmentRules.Hearing(111.0, until, s));
            Assert.AreEqual(300f, AilmentRules.HearingCutoff(0f, s), 1f, "dull as it starts to come back");
            Assert.Less(AilmentRules.HearingCutoff(0.5f, s), AilmentRules.HearingCutoff(0.9f, s));
            Assert.AreEqual(Stealth.Audio.HauntRules.Clear, AilmentRules.HearingCutoff(1f, s), 1f);
        }

        [Test]
        public void APatchIsFeltInsideItOnItsFloorUntilItIsGone()
        {
            Hazards.Clear();
            Hazards.Add(HazardKind.Goo, new Vector3(5f, 0f, 5f), 2f, 100.0);
            Assert.IsTrue(Hazards.At(HazardKind.Goo, new Vector3(6f, 0.1f, 5f), 10.0));
            Assert.IsFalse(Hazards.At(HazardKind.Smoke, new Vector3(6f, 0.1f, 5f), 10.0), "another kind");
            Assert.IsFalse(Hazards.At(HazardKind.Goo, new Vector3(8f, 0f, 5f), 10.0), "outside it");
            Assert.IsFalse(Hazards.At(HazardKind.Goo, new Vector3(6f, 4f, 5f), 10.0), "the floor above");
            Assert.IsFalse(Hazards.At(HazardKind.Goo, new Vector3(6f, 0f, 5f), 100.0), "gone");
            Hazards.Expire(100.0);
            Assert.AreEqual(0, Hazards.All.Count);
        }

        [Test]
        public void AHeldPlayerReadsWhereTheyAre()
        {
            Assert.AreEqual("hud.out_cold", DownedRules.Key(CaptiveKind.None));
            foreach (CaptiveKind k in System.Enum.GetValues(typeof(CaptiveKind)))
            {
                Assert.IsTrue(Loc.Has(DownedRules.Key(k)), $"{k}: {DownedRules.Key(k)} has its text");
                Assert.IsTrue(Loc.Has(DownedRules.Key(k, true)), $"{k} alone: {DownedRules.Key(k, true)} has its text");
            }
            // alone, nobody comes: a prison does not say to wait for the team (2026-12-04 play)
            Assert.AreEqual("hud.prison.solo", DownedRules.Key(CaptiveKind.Prison, true));
            Assert.AreEqual("hud.prison", DownedRules.Key(CaptiveKind.Prison, false));
            Assert.AreEqual("hud.carried", DownedRules.Key(CaptiveKind.Carried, true));
        }
    }
}
