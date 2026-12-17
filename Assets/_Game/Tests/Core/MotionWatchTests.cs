using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The ceiling motion sensor's sequence (<see cref="MotionWatch"/>) and its spoken lines (<see cref="MotionSensorVoice"/>).</summary>
    public class MotionWatchTests
    {
        const float Dt = 0.1f, Forget = 1f;
        static readonly Vector3 Here = new(1f, 1f, 1f);

        static MotionSighting Player(float rate = 1f) => new() { Id = 3, Player = true, At = Here, Rate = rate };
        static MotionSighting Robot(float rate = 1f) => new() { Id = 77, Player = false, At = Here, Rate = rate };

        static MotionWatch Watch() => new(new MotionWatchSettings { HoldTime = 3f, ScanTime = 1.5f, IntruderTime = 6f, ClearTime = 1.5f, TrustTime = 30f });

        /// <summary>Ticks with the same sighting until <paramref name="until"/>; the acts it saw.</summary>
        static System.Collections.Generic.List<MotionAct> Run(MotionWatch w, ref float now, float until, MotionSighting? seen, bool visible = true)
        {
            var acts = new System.Collections.Generic.List<MotionAct>();
            while (now < until - 1e-4f)
            {
                now += Dt;
                var a = w.Tick(now, Dt, seen, visible, Here, Forget);
                if (a != MotionAct.None) acts.Add(a);
            }
            return acts;
        }

        [Test]
        public void MotionTurnsItToTheSourceAndAStopHoldsThereAWhile()
        {
            var w = Watch();
            float now = 0f;
            Run(w, ref now, 0.3f, Player(0.5f));
            Assert.AreEqual(MotionPhase.Tracking, w.Phase, "looks at what moves");
            Assert.AreEqual(Here, w.SourceAt);
            Run(w, ref now, 1f, null);
            Assert.AreEqual(MotionPhase.Holding, w.Phase, "the motion stopped: it holds on the spot");
            Run(w, ref now, 3.5f, null);
            Assert.AreEqual(MotionPhase.Idle, w.Phase, "after the hold time its heads go back");
            Assert.AreEqual(0f, w.Value, 1e-4f, "and it forgot");
        }

        [Test]
        public void AFullMeterAnnouncesAScanAndAPlayerStillInSightRaisesTheAlarm()
        {
            var w = Watch();
            float now = 0f;
            var acts = Run(w, ref now, 1.05f, Player());
            CollectionAssert.AreEqual(new[] { MotionAct.Announce }, acts, "«Motion detected, scanning» when the meter fills");
            Assert.AreEqual(MotionPhase.Scanning, w.Phase);
            Assert.AreEqual(1, w.AlertLevel, "a scan is not yet an alarm");
            acts = Run(w, ref now, now + 1.6f, null, visible: true);
            CollectionAssert.AreEqual(new[] { MotionAct.Alarm }, acts, "«Intruders detected!» after the scan time");
            Assert.AreEqual(MotionPhase.Intruder, w.Phase);
            Assert.AreEqual(2, w.AlertLevel);
            Run(w, ref now, now + 6.1f, null);
            Assert.AreEqual(MotionPhase.Idle, w.Phase, "it watches again after its alarm time");
        }

        [Test]
        public void ARobotIsAllClearAndNotScannedAgainForAWhile()
        {
            var w = Watch();
            float now = 0f;
            Run(w, ref now, 1.05f, Robot());
            Assert.AreEqual(MotionPhase.Scanning, w.Phase, "a robot's motion fills the meter too");
            var acts = Run(w, ref now, now + 1.6f, null);
            CollectionAssert.AreEqual(new[] { MotionAct.AllClear }, acts, "a robot: all is well, no alarm");
            Assert.AreEqual(MotionPhase.Verified, w.Phase, "a robot is verified, not just all clear");
            Assert.IsTrue(w.Trusts(77, now), "the robot it cleared");
            Assert.IsFalse(w.Trusts(78, now), "another robot");
            Assert.IsFalse(w.Trusts(77, now + 31f), "trusted only for a while");
        }

        [Test]
        public void APlayerWhoGetsOutOfSightDuringTheScanIsNotFound()
        {
            var w = Watch();
            float now = 0f;
            Run(w, ref now, 1.05f, Player());
            var acts = Run(w, ref now, now + 1.6f, null, visible: false);
            CollectionAssert.AreEqual(new[] { MotionAct.AllClear }, acts, "nobody there when the scan ends");
            Assert.AreEqual(MotionPhase.Clear, w.Phase, "nothing found: all clear, not a robot verified");
            Assert.IsFalse(w.Trusts(3, now), "a player is never trusted");
        }

        [Test]
        public void APlayersMotionTakesOverFromARobotsAndItIgnoresMotionWhileScanning()
        {
            var w = Watch();
            float now = 0f;
            Run(w, ref now, 0.3f, Robot(0.5f));
            Run(w, ref now, 0.6f, Player(0.5f));
            Assert.IsTrue(w.SourceIsPlayer, "it looks at the player now");
            Run(w, ref now, 2f, Player());
            Assert.AreEqual(MotionPhase.Scanning, w.Phase);
            ulong scanned = w.Source;
            Run(w, ref now, now + 0.5f, Robot());
            Assert.AreEqual(scanned, w.Source, "a robot moving while it scans does not change what it scans");
        }

        [Test]
        public void HackedItForgetsEverything()
        {
            var w = Watch();
            float now = 0f;
            Run(w, ref now, 1.05f, Robot());
            Run(w, ref now, now + 1.6f, null);
            w.Clear();
            Assert.AreEqual(MotionPhase.Idle, w.Phase);
            Assert.IsFalse(w.Trusts(77, now));
        }

        [Test]
        public void ANeckRunsFromTheHubToItsHeadLeavingAndArrivingAlongTheirDirections()
        {
            var p0 = new Vector3(0f, -0.1f, 0f);
            var p3 = new Vector3(0.25f, -0.3f, 0f);
            var t0 = new Vector3(1f, -0.3f, 0f);
            var t3 = Vector3.right;
            Assert.Less(Vector3.Distance(p0, NeckCurve.Point(p0, t0, p3, t3, 0f)), 1e-5f, "starts at the hub");
            Assert.Less(Vector3.Distance(p3, NeckCurve.Point(p0, t0, p3, t3, 1f)), 1e-5f, "ends at the head");
            Assert.Greater(Vector3.Dot(NeckCurve.Tangent(p0, t0, p3, t3, 0f), t0.normalized), 0.999f, "leaves the hub along its socket");
            Assert.Greater(Vector3.Dot(NeckCurve.Tangent(p0, t0, p3, t3, 1f), t3), 0.999f, "arrives along the head's look");
            // the head turned to look down: the end of the neck bends with it
            Assert.Greater(Vector3.Dot(NeckCurve.Tangent(p0, t0, p3, Vector3.down, 1f), Vector3.down), 0.999f);
            Assert.AreEqual(1f, NeckCurve.Tangent(p0, t0, p3, t3, 0.5f).magnitude, 1e-4f);
        }

        [Test]
        public void AHeadOnTheFarSideTurnsOnlyPartWay()
        {
            var rest = Vector3.forward;
            var near = new Vector3(0.5f, -0.5f, 1f);
            Assert.AreEqual(near, MotionHeads.WithinReach(rest, near, 110f), "in reach: as asked");
            var behind = new Vector3(0f, -1f, -2f); // straight behind it and down
            var got = MotionHeads.WithinReach(rest, behind, 110f);
            float yaw = Vector3.Angle(rest, new Vector3(got.x, 0f, got.z));
            Assert.AreEqual(110f, yaw, 0.1f, "held to its reach");
            float down = Mathf.Atan2(-got.y, new Vector2(got.x, got.z).magnitude) * Mathf.Rad2Deg;
            Assert.AreEqual(Mathf.Atan2(1f, 2f) * Mathf.Rad2Deg, down, 0.1f, "still looking as far down");
        }

        [Test]
        public void ItsEyesShowWhereItIsInItsSequence()
        {
            Assert.AreEqual(SecurityPalette.Motion, SecurityPalette.ForMotion(MotionPhase.Idle), "calm");
            Assert.AreEqual(SecurityPalette.Suspicious, SecurityPalette.ForMotion(MotionPhase.Tracking), "motion seen");
            Assert.AreEqual(SecurityPalette.Suspicious, SecurityPalette.ForMotion(MotionPhase.Holding));
            Assert.AreEqual(SecurityPalette.Scanning, SecurityPalette.ForMotion(MotionPhase.Scanning), "scanning");
            Assert.AreEqual(SecurityPalette.Alarm, SecurityPalette.ForMotion(MotionPhase.Intruder), "alarm");
            Assert.AreEqual(SecurityPalette.Motion, SecurityPalette.ForMotion(MotionPhase.Clear), "all clear: calm again");
            Assert.AreEqual(SecurityPalette.Motion, SecurityPalette.ForMotion(MotionPhase.Verified), "a robot verified: calm again");
            var four = new[] { SecurityPalette.Motion, SecurityPalette.Suspicious, SecurityPalette.Scanning, SecurityPalette.Alarm };
            CollectionAssert.AllItemsAreUnique(four, "four states, four colours");
        }

        [Test]
        public void ItSaysItsLinesInTheGamesLanguage()
        {
            Assert.AreEqual(MotionSensorVoice.Scan, MotionSensorVoice.LineOf(MotionPhase.Tracking, MotionPhase.Scanning));
            Assert.AreEqual(MotionSensorVoice.Intruders, MotionSensorVoice.LineOf(MotionPhase.Scanning, MotionPhase.Intruder));
            Assert.AreEqual(MotionSensorVoice.Verified, MotionSensorVoice.LineOf(MotionPhase.Scanning, MotionPhase.Verified), "a robot found: said aloud");
            Assert.AreEqual(MotionSensorVoice.Clear, MotionSensorVoice.LineOf(MotionPhase.Scanning, MotionPhase.Clear), "nothing found: said aloud");
            Assert.IsNull(MotionSensorVoice.LineOf(MotionPhase.Verified, MotionPhase.Idle), "back to watching: silent");
            Assert.IsNull(MotionSensorVoice.LineOf(MotionPhase.Scanning, MotionPhase.Scanning));
            Assert.AreEqual("sensor_motion_scan_ru", MotionSensorVoice.ClipName(MotionSensorVoice.Scan, Language.Ru));
            Assert.AreEqual("sensor_motion_intruders_en", MotionSensorVoice.ClipName(MotionSensorVoice.Intruders, Language.En));
            Assert.AreNotEqual(MotionSensorVoice.Scan, Loc.T(MotionSensorVoice.Scan), "the line is in the string table");
        }
    }
}
