using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The listener — a tape recorder on a tripod with a microphone over it: its walk (plant a foot, fold onto it, turn about it, spread again), its
    /// pose from two points, "it moves and strikes only while it hears"; and the guard's battery.
    /// </summary>
    public class TripodAndBatteryTests
    {
        static readonly TripodSettings S = new();

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        [Test]
        public void TheFeetStandRoundTheCentreAndTheHeadRisesAsTheyClose()
        {
            var feet = new Vector3[3];
            var centre = new Vector3(3f, 0f, -2f);
            TripodGait.Feet(centre, centre + new Vector3(0f, 0f, S.Spread), Vector3.forward, feet);
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(S.Spread, Flat(feet[i], centre), 1e-4f, "on the circle");
                Assert.AreEqual(S.Spread * Mathf.Sqrt(3f), Flat(feet[i], feet[(i + 1) % 3]), 1e-3f, "an equal-sided triangle");
            }
            Assert.That(Flat(feet[0], centre + new Vector3(0f, 0f, S.Spread)), Is.LessThan(1e-4f), "the planted foot where it is planted");
            // legs drawn together: all three on the planted foot, and the head higher
            TripodGait.Feet(centre, centre, Vector3.right, feet);
            foreach (var f in feet) Assert.That(Flat(f, centre), Is.LessThan(1e-4f));
            Assert.Greater(TripodGait.CrownHeight(S.Fold), TripodGait.CrownHeight(S.Spread) + 0.1f, "folded, it stands taller");
            Assert.AreEqual(TripodGait.LegLength, TripodGait.CrownHeight(0f), 1e-4f, "legs straight down: a leg's length");
            float h = TripodGait.CrownHeight(S.Spread), reach = S.Spread - TripodGait.HingeRadius;
            Assert.AreEqual(TripodGait.LegLength, Mathf.Sqrt(h * h + reach * reach), 1e-4f, "the legs keep their length");
        }

        [Test]
        public void ItPlantsTheFootNearestToWhereItGoes()
        {
            var feet = new[] { new Vector3(0f, 0f, 1f), new Vector3(1f, 0f, -1f), new Vector3(-1f, 0f, -1f) };
            Assert.AreEqual(1, TripodGait.NearestFoot(feet, new Vector3(5f, 0f, -1f)));
            Assert.AreEqual(0, TripodGait.NearestFoot(feet, new Vector3(0f, 0f, 9f)));
            Assert.AreEqual(2, TripodGait.NearestFoot(feet, new Vector3(5f, 0f, -1f), f => f.x < -0.5f), "the nearest it may plant");
            Assert.AreEqual(-1, TripodGait.NearestFoot(feet, Vector3.zero, _ => false));
        }

        [Test]
        public void AStepFoldsOntoThePlantedFootTurnsAndSpreadsBeyondIt()
        {
            var walk = new TripodWalk(Vector3.zero, 0f, S.Spread);
            var goal = new Vector3(0f, 0f, 20f);
            Assert.AreEqual(TripodPhase.Standing, walk.Phase);
            const float dt = 0.02f;
            walk.Tick(true, goal, 1.5f, dt, S, null);
            Assert.AreEqual(TripodPhase.Folding, walk.Phase);
            var planted = walk.Pivot;
            Assert.That(Flat(planted, new Vector3(0f, 0f, S.Spread)), Is.LessThan(1e-3f), "the foot towards the goal");
            float highest = 0f;
            bool folded = false, turned = false;
            for (int i = 0; i < 2000 && !(walk.Phase == TripodPhase.Standing && turned); i++)
            {
                var before = walk.Centre;
                walk.Tick(true, goal, 1.5f, dt, S, null);
                Assert.That(Flat(walk.Pivot, planted), Is.LessThan(1e-4f), "the planted foot stays where it is through the step");
                Assert.That(Flat(walk.Centre, planted), Is.LessThanOrEqualTo(S.Spread + 1e-3f), "never farther from it than a spread");
                Assert.That(Flat(before, walk.Centre), Is.LessThan(0.2f), "no jumps");
                highest = Mathf.Max(highest, TripodGait.CrownHeight(Flat(walk.Centre, planted)));
                folded |= walk.Phase == TripodPhase.Turning;
                turned |= walk.Phase == TripodPhase.Spreading;
            }
            Assert.IsTrue(folded && turned, "folded, turned, spread");
            Assert.AreEqual(TripodPhase.Standing, walk.Phase);
            Assert.AreEqual(TripodGait.CrownHeight(S.Fold), highest, 1e-3f, "tallest with its legs together");
            Assert.That(Flat(walk.Centre, new Vector3(0f, 0f, 2f * S.Spread)), Is.LessThan(1e-2f), "a spread beyond the planted foot, towards the goal");
        }

        [Test]
        public void ItGetsThereStepByStepAndStandsStillWhenToldNotToMove()
        {
            var walk = new TripodWalk(Vector3.zero, 90f, S.Spread);
            var goal = new Vector3(-6f, 0f, 4f);
            float start = Flat(walk.Centre, goal);
            for (int i = 0; i < 4000 && Flat(walk.Centre, goal) > S.Spread; i++) walk.Tick(true, goal, 2f, 0.02f, S, null);
            Assert.That(Flat(walk.Centre, goal), Is.LessThanOrEqualTo(S.Spread), $"from {start:0.0} m away it arrives");
            // told not to move in the middle of a step: it freezes exactly as it is
            var far = new Vector3(30f, 0f, 0f);
            for (int i = 0; i < 12; i++) walk.Tick(true, far, 2f, 0.02f, S, null);
            Assert.AreNotEqual(TripodPhase.Standing, walk.Phase, "in the middle of a step");
            var at = walk.Centre;
            var foot = walk.Pivot;
            var phase = walk.Phase;
            for (int i = 0; i < 100; i++) Assert.IsFalse(walk.Tick(false, far, 2f, 0.02f, S, null));
            Assert.AreEqual(at, walk.Centre);
            Assert.AreEqual(foot, walk.Pivot);
            Assert.AreEqual(phase, walk.Phase);
        }

        [Test]
        public void AWallInTheWayItSpreadsAnotherWayAndNeverPlantsAFootItCannotFoldOnto()
        {
            // a wall along x = 1: nothing passes to x > 1
            bool Clear(Vector3 a, Vector3 b) => a.x <= 1f && b.x <= 1f;
            var walk = new TripodWalk(new Vector3(0.4f, 0f, 0f), 90f, S.Spread); // its front foot is at x = 0.95
            var goal = new Vector3(8f, 0f, 0f);
            for (int i = 0; i < 3000; i++)
            {
                walk.Tick(true, goal, 2f, 0.02f, S, Clear);
                Assert.That(walk.Centre.x, Is.LessThanOrEqualTo(1f + 1e-3f), "its centre never goes through the wall");
            }
        }

        [Test]
        public void TheLegsKeepTheirFeetWhenThePlantedFootChanges()
        {
            var legs = new[] { new Vector3(0f, 0f, 1f), new Vector3(0.87f, 0f, -0.5f), new Vector3(-0.87f, 0f, -0.5f) };
            // the same triangle, named from another foot
            var feet = new[] { legs[1], legs[2], legs[0] };
            var order = new int[3];
            TripodGait.Assign(legs, feet, order);
            for (int i = 0; i < 3; i++) Assert.AreEqual(legs[i], feet[order[i]], $"leg {i} stays on its foot");
        }

        [Test]
        public void TheStrikeWindsBackWhipsDownAndComesBack()
        {
            Assert.AreEqual(0f, TripodGait.StrikePitch(0f), 1e-4f);
            Assert.AreEqual(-TripodGait.StrikeBack, TripodGait.StrikePitch(TripodGait.WindUp), 1e-3f, "wound back");
            Assert.AreEqual(TripodGait.StrikeDown, TripodGait.StrikePitch(TripodGait.StrikeHit), 1e-3f, "down on the player");
            Assert.AreEqual(0f, TripodGait.StrikePitch(1f), 1e-3f, "back up");
            Assert.AreEqual(360f, TripodGait.StrikeSpin(TripodGait.StrikeHit), 1e-3f, "the holder has spun a whole turn by the hit");
            Assert.AreEqual(360f, TripodGait.StrikeSpin(1f), 1e-3f, "and ends as it began");
        }

        [Test]
        public void TheCrownTurnsSoThatEveryLegHangsStraightOut()
        {
            var feet = new Vector3[3];
            var hinges = new[] { 0f, 120f, 240f };
            TripodGait.Feet(Vector3.zero, TripodGait.Dir(35f) * S.Spread, Vector3.forward, feet);
            Assert.AreEqual(35f, TripodGait.CrownYaw(Vector3.zero, feet, hinges, 0f), 0.01f);
            for (int i = 0; i < 3; i++) feet[i] = Vector3.zero;
            Assert.AreEqual(77f, TripodGait.CrownYaw(Vector3.zero, feet, hinges, 77f), "the feet together say nothing: it stays");
        }

        [Test]
        public void SwitchedOffTheBoomFallsOntoItsStopEvenOutOfABlow()
        {
            foreach (float blow in new[] { 0f, -TripodGait.StrikeBack, TripodGait.StrikeDown })
            {
                const float dt = 1f / 60f;
                var boom = new TripodBoom();
                boom.Step(false, 0f, blow, dt);
                Assert.AreEqual(blow, boom.Pitch, 0.01f);
                float was = boom.Pitch, t = 0f;
                for (; t < 5f && !boom.Lies; t += dt)
                {
                    boom.Step(true, 0f, 0f, dt);
                    Assert.Less(Mathf.Abs(boom.Pitch - was), 6f, "no jumps");
                    Assert.That(boom.Pitch, Is.InRange(-TripodGait.StrikeBack, TripodGait.StrikeDown));
                    was = boom.Pitch;
                }
                Assert.IsTrue(boom.Lies);
                Assert.AreEqual(TripodGait.Droop, boom.Pitch, 0.01f);
                Assert.That(t, Is.LessThan(2.5f));
                for (int i = 0; i < 240; i++) boom.Step(false, 0f, 0f, dt);
                Assert.AreEqual(0f, boom.Pitch, 0.05f, "switched on it is lifted again");
            }
        }

        // ------------------------------------------------------------------ ears only

        static (RobotBrain brain, FakeBody body, FakeIntruder player) Listener()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var player = new FakeIntruder { ClientId = 1, Position = new Vector3(0f, 0f, 6f), FallsWhenHit = true };
            var senses = new RobotSenses { HasEyes = false, HearingMultiplier = 1.5f, HearingSpeed = 1f };
            var traits = new RobotTraits { HeardOnly = 1.2f, LoseTargetAfter = 3f, InvestigateLookTime = 3f, WarningTime = 0.5f, AttackRange = 1.7f, AttackCooldown = 1f };
            return (new RobotBrain(senses, traits, body, new System.Random(1)), body, player);
        }

        [Test]
        public void HearingNobodyItStandsWhereItIs()
        {
            var (brain, body, _) = Listener();
            for (float t = 0f; t < 30f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(0, body.PatrolRequests, "no rounds");
            Assert.IsNull(body.Destination, "nowhere to go");
            Assert.IsTrue(body.Stopped);
            // an alarm or a radio call elsewhere is not something it heard
            brain.Investigate(new Vector3(9f, 0f, 9f), true, 30f);
            brain.Alarm(new Vector3(9f, 0f, 9f), 30f);
            brain.Tick(30.1f, 0.1f);
            Assert.AreEqual(RobotState.Patrol, brain.State);
            Assert.IsNull(body.Destination);
        }

        [Test]
        public void ItMovesOnlyWhileItHears()
        {
            var (brain, body, player) = Listener();
            float now = 1f;
            brain.OnNoise(player.Position, 0.5f, player, now);
            brain.Tick(now, 0.1f);
            Assert.AreEqual(RobotState.Investigate, brain.State, "it goes to what it heard");
            Assert.AreEqual(player.Position, body.Destination);
            Assert.IsFalse(body.Stopped);
            Assert.IsTrue(brain.Hears(now + 1f));
            // silence: after its moment it freezes on the way
            body.Arrived = false;
            now += 1.5f;
            Assert.IsFalse(brain.Hears(now));
            brain.Tick(now, 0.1f);
            Assert.IsTrue(body.Stopped, "it stands as it is");
            // a new noise: on it goes
            brain.OnNoise(player.Position, 0.2f, player, now + 0.1f);
            body.Stopped = false;
            brain.Tick(now + 0.1f, 0.1f);
            Assert.IsFalse(body.Stopped);
            // a long silence: it forgets and is calm again, still where it stopped
            for (float t = now + 0.2f; t < now + 12f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.AreEqual(RobotState.Patrol, brain.State);
            Assert.IsTrue(body.Stopped);
            Assert.AreEqual(0, body.PatrolRequests);
        }

        [Test]
        public void ANoiseRingsOnForItsLingerAndTheRobotFollowsItsSource()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var player = new FakeIntruder { ClientId = 1, Position = new Vector3(0f, 0f, 6f) };
            var senses = new RobotSenses { HasEyes = false, HearingMultiplier = 3.3f, HearingSpeed = 0.25f, HearingLinger = 0.5f };
            var traits = new RobotTraits { HeardOnly = 1.2f, LoseTargetAfter = 3f, InvestigateLookTime = 3f, WarningTime = 0.5f, SuspiciousAt = 0.25f, SuspicionDecay = 0.35f };
            var brain = new RobotBrain(senses, traits, body, new System.Random(1));
            float now = 1f;
            brain.OnNoise(player.Position, 0.4f, player, now);
            float once = brain.Suspicion;
            // the player runs on: the robot still hears him for half a second, where he is now, and grows surer
            for (int i = 1; i <= 4; i++)
            {
                player.Position = new Vector3(i * 0.5f, 0f, 6f);
                brain.Tick(now + i * 0.1f, 0.1f);
            }
            Assert.Greater(brain.Suspicion, once, "the noise's suspicion goes on adding up");
            Assert.AreEqual(2f, brain.LookPoint.x, 0.01f, "it turns to where the source is now, not where the noise was");
            // past the linger nothing more comes from that noise
            for (int i = 6; i <= 9; i++) brain.Tick(now + i * 0.1f, 0.1f);
            float after = brain.Suspicion;
            player.Position = new Vector3(4f, 0f, 6f);
            brain.Tick(now + 1.0f, 0.1f);
            Assert.LessOrEqual(brain.Suspicion, after + 1e-4f);
            Assert.AreEqual(2f, brain.LookPoint.x, 0.6f, "nor follows it any more");
        }

        [Test]
        public void ItStrikesOnlyWhileItHears()
        {
            var (brain, body, player) = Listener();
            player.Position = new Vector3(0f, 0f, 1.2f); // in reach
            float now = 1f;
            for (int i = 0; i < 4; i++) brain.OnNoise(player.Position, 0.3f, player, now);
            Assert.AreEqual(RobotState.Alerted, brain.State);
            // it keeps hearing them through the warning and into the chase: it strikes while it goes for them
            for (; now < 2.2f; now += 0.1f)
            {
                brain.OnNoise(player.Position, 0.1f, player, now);
                brain.Tick(now, 0.1f);
            }
            Assert.AreEqual(RobotState.Chase, brain.State);
            Assert.AreEqual(1, body.Attacks.Count, "a strike");
            Assert.IsFalse(body.Stopped, "moving and striking at once");
            // the player holds their breath: no step, no strike, however near
            int struck = body.Attacks.Count;
            for (now += 1.3f; now < 6f; now += 0.1f) brain.Tick(now, 0.1f);
            Assert.AreEqual(struck, body.Attacks.Count, "silence: no strike");
            Assert.IsTrue(body.Stopped);
        }

        [Test]
        public void ARobotWithEyesIsNotHeldByItsEars()
        {
            var body = new FakeBody { Arrived = true };
            var brain = new RobotBrain(new RobotSenses(), new RobotTraits(), body, new System.Random(1));
            Assert.IsTrue(brain.Hears(100f), "no ears-only rule: it always may move");
            for (float t = 0f; t < 20f; t += 0.1f) brain.Tick(t, 0.1f);
            Assert.Greater(body.PatrolRequests, 0, "it walks its rounds");
        }

        // ------------------------------------------------------------------ the battery

        [Test]
        public void TheBatteryRunsDownWhileItHuntsAndFillsOnItsDock()
        {
            Assert.AreEqual(1f, BatteryRules.Charge(GuardShift.Hunting, 60f, 60f, 0f, 10f), 1e-4f, "just woken: full");
            Assert.AreEqual(0.5f, BatteryRules.Charge(GuardShift.Hunting, 30f, 60f, 0f, 10f), 1e-4f);
            Assert.AreEqual(0f, BatteryRules.Charge(GuardShift.Hunting, -5f, 60f, 0f, 10f), 1e-4f, "spent: it turns home");
            Assert.AreEqual(0f, BatteryRules.Charge(GuardShift.Returning, 0f, 60f, 3f, 10f), 1e-4f, "walking to its dock: empty");
            Assert.AreEqual(0.3f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 3f, 10f), 1e-4f, "filling");
            Assert.AreEqual(1f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 30f, 10f), 1e-4f, "full");
            Assert.AreEqual(0.7f, BatteryRules.Charge(GuardShift.Resting, 0f, 60f, 3f, 10f, 0.4f), 1e-4f, "from what it came home with");
        }

        [Test]
        public void ABatteryRunsDownOffADockAndFillsOnOne()
        {
            Assert.AreEqual(0.5f, BatteryRules.Step(1f, onDock: false, dt: 60f, life: 120f, fillTime: 10f), 1e-4f, "a minute of a two-minute battery");
            Assert.AreEqual(0f, BatteryRules.Step(0.1f, false, 60f, 120f, 10f), "never below empty");
            Assert.AreEqual(1f, BatteryRules.Step(1f, false, 60f, 0f, 10f), "life 0: it never runs down");
            Assert.AreEqual(0.5f, BatteryRules.Step(0f, onDock: true, dt: 5f, life: 120f, fillTime: 10f), 1e-4f, "fills on a dock");
            Assert.AreEqual(0.25f, BatteryRules.Step(0f, true, 5f, 120f, 10f, rate: 0.5f), 1e-4f, "at the power dial's rate");
            Assert.AreEqual(0.2f, BatteryRules.Step(0.2f, true, 5f, 120f, 10f, rate: 0f), "a dead dock fills nothing");
            Assert.AreEqual(1f, BatteryRules.Step(0.9f, true, 5f, 120f, 10f), "never above full");
        }

        [Test]
        public void TheBarIsGreenThenAmberThenRedAndTravelsInCoarseSteps()
        {
            Assert.AreEqual(BatteryRules.Full, BatteryRules.Colour(0.9f));
            Assert.AreEqual(BatteryRules.Middle, BatteryRules.Colour(0.4f));
            Assert.AreEqual(BatteryRules.Empty, BatteryRules.Colour(0.1f));
            Assert.AreEqual(255, BatteryRules.Pack(1f));
            Assert.AreEqual(0, BatteryRules.Pack(0f));
            Assert.AreEqual(BatteryRules.Pack(0.501f), BatteryRules.Pack(0.505f), "small changes are not sent");
            Assert.AreEqual(0.5f, BatteryRules.Unpack(BatteryRules.Pack(0.5f)), 0.01f);
        }

        [Test]
        public void ADockedGuardsBatteryFollowsItsShift()
        {
            var body = new FakeBody { Position = Vector3.zero, Arrived = true };
            var traits = new RobotTraits { AlarmHuntTime = 60f, RechargeTime = 10f };
            var brain = new RobotBrain(new RobotSenses(), traits, body, new System.Random(1));
            Assert.AreEqual(1f, brain.Charge(5f), "no dock: it never goes to charge");
            brain.SetDock(Vector3.zero, Vector3.forward, 0f);
            Assert.AreEqual(1f, brain.Charge(1f), 1e-4f, "put into the house charged");
            brain.Alarm(new Vector3(8f, 0f, 0f), 10f);
            Assert.AreEqual(1f, brain.Charge(10f), 1e-4f);
            Assert.AreEqual(0.5f, brain.Charge(40f), 1e-4f, "half its hunt gone");
            Assert.AreEqual(0f, brain.Charge(75f), 1e-4f, "time to go home");
        }
    }
}
