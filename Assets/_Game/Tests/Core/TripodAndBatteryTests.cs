using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The listener — a tape recorder on a tripod with a microphone over it: its blow, its boom (how it props itself along — <see cref="BraceLegsTests"/>), "it moves and strikes only while it hears"; and the guard's battery.
    /// </summary>
    public class TripodAndBatteryTests
    {
        [Test]
        public void AKneeBendsUpwardsAndTheLegStillEndsAtItsFoot()
        {
            foreach (float lean in new[] { 0f, 15f, 30f, 45f, 60f })
                for (float d = TripodGait.Folded; d <= TripodGait.Longest; d += 0.05f)
                {
                    float a = lean * Mathf.Deg2Rad;
                    var leg = new Vector3(Mathf.Sin(a), -Mathf.Cos(a), 0f) * d;
                    var knee = TripodGait.Knee(leg, Vector3.up, Vector3.right, out float drawn, out _);
                    Assert.AreEqual(TripodGait.Thigh, knee.magnitude, 0.001f, "the thigh keeps its length");
                    Assert.AreEqual(TripodGait.Shin + drawn, (leg - knee).magnitude, 0.002f, $"the shin ends at the foot: {d} m, {lean} degrees");
                    Assert.That(drawn, Is.InRange(-0.001f, TripodGait.ShoeOut + 0.001f));
                    if (d < 1.3f) Assert.Greater(Vector3.Cross(knee, leg).magnitude / d, 0.03f, "bent");
                    if (d > 0.9f) Assert.Less(Vector3.Angle(knee, Vector3.down), TripodGait.MaxLean + 8f, $"the thigh stays under the recorder: {d} m, {lean} degrees");
                }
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
            var hinges = new[] { 0f, 120f, 240f };
            var feet = System.Array.ConvertAll(hinges, h => TripodGait.Dir(35f + h) * 0.5f);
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
