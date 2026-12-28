using NUnit.Framework;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The washing machine: how its goo comes out of it, and how it lives.</summary>
    public class GooPourTests
    {
        const float Lasts = 4.5f;

        [Test]
        public void NothingIsOnTheMachineBeforeAPourAndNothingAfterIt()
        {
            Assert.IsFalse(new GooPour(-1f, Lasts).Shows);
            var begin = new GooPour(0f, Lasts);
            Assert.AreEqual(0f, begin.FilmHead);
            Assert.AreEqual(0f, begin.StreamHead);
            Assert.AreEqual(0f, begin.Landed);
            float end = 0f;
            while (new GooPour(end, Lasts).Shows) end += 0.05f;
            var over = new GooPour(end, Lasts);
            Assert.Greater(over.FilmTail * 0.75f, GooPour.FilmLength, "the slowest streak (GooInput.hlsl) has run off");
            Assert.Greater(over.StreamTail, GooPour.StreamLength);
            Assert.AreEqual(1f, over.Landed, "all of it is on the floor");
            Assert.AreEqual(0f, over.Strength);
            Assert.AreEqual(0f, over.Level, 1e-4f);
        }

        [Test]
        public void ItLandsWhenTheStreamReachesTheFloorAndAllTheWhileItPours()
        {
            float was = 0f;
            for (float t = 0f; t < Lasts + 2f; t += 0.02f)
            {
                var pour = new GooPour(t, Lasts);
                Assert.GreaterOrEqual(pour.Landed, was);
                Assert.Less(pour.Landed - was, 0.02f, "bit by bit");
                if (pour.StreamHead < GooPour.StreamLength) Assert.AreEqual(0f, pour.Landed, 1e-4f, "not before the stream is down");
                was = pour.Landed;
            }
            Assert.AreEqual(1f, was);
        }

        static WasherSpin Run(WasherMotion motion, float seconds, float fps, System.Action<WasherSpin> look = null, float seed = 3f)
        {
            var spin = new WasherSpin(seed);
            for (int i = 0; i < seconds * fps; i++)
            {
                spin.Step(motion, 1f / fps);
                look?.Invoke(spin);
            }
            return spin;
        }

        [Test]
        public void NothingOfItLeavesTheLimitsItsModelWasCheckedIn()
        {
            foreach (float fps in new[] { 20f, 60f, 160f })
            {
                var spin = new WasherSpin(1f);
                for (int i = 0; i < 40 * fps; i++)
                {
                    float t = i / fps;
                    spin.Step(new WasherMotion { Speed = Mathf.Repeat(t, 2f) < 1f ? 1.3f : 0f, Pour = t % 9f < 4.5f ? 1f : 0f, Stomp = t % 5f < 0.5f ? 1f : 0f }, 1f / fps);
                    Assert.LessOrEqual(spin.Shift.magnitude, WasherSpin.MaxShift + 1e-5f);
                    Assert.LessOrEqual(Mathf.Abs(spin.Roll), WasherSpin.MaxTip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(spin.Pitch), WasherSpin.MaxTip + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(spin.Door), WasherSpin.MaxDoor + 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(spin.Lid), WasherSpin.MaxLid + 1e-3f);
                    Assert.LessOrEqual(spin.Gaze.magnitude, WasherSpin.MaxGaze + 1e-3f);
                }
            }
        }

        [Test]
        public void PouringItShakesFarMoreThanWashing()
        {
            float Shake(float pour)
            {
                float most = 0f;
                Run(new WasherMotion { Pour = pour }, 6f, 60f, s => most = Mathf.Max(most, Mathf.Abs(s.Roll)));
                return most;
            }
            Assert.Greater(Shake(0f), 0.02f, "it lives");
            Assert.Greater(Shake(1f), Shake(0f) * 3f);
        }

        [Test]
        public void ItsWheelsRollAsFarAsItGoesAndTurnAgainstEachOtherOnTheSpot()
        {
            float round = 2f * Mathf.PI * WasherSpin.WheelRadius;
            var ahead = Run(new WasherMotion { Speed = round * 0.25f }, 1f, 60f);
            Assert.AreEqual(90f, ahead.RolledLeft, 0.5f);
            Assert.AreEqual(90f, ahead.RolledRight, 0.5f);
            var turned = Run(new WasherMotion { TurnRate = 30f }, 1f, 60f);
            Assert.AreEqual(360f, turned.RolledLeft + turned.RolledRight, 0.5f);
            Assert.Greater(turned.RolledLeft, 0.5f, "to the right the left wheels go ahead");
            Assert.Less(turned.RolledLeft, 180f);
        }

        [Test]
        public void SwitchedOffItRunsDownAndStands()
        {
            var spin = Run(default, 3f, 60f);
            for (int i = 0; i < 180; i++) spin.Step(new WasherMotion { Off = 1f }, 1f / 60f);
            Assert.AreEqual(0f, spin.Power);
            float drum = spin.Drum, crank = spin.Crank;
            var gaze = spin.Gaze;
            for (int i = 0; i < 60; i++) spin.Step(new WasherMotion { Off = 1f }, 1f / 60f);
            Assert.AreEqual(drum, spin.Drum);
            Assert.AreEqual(crank, spin.Crank);
            Assert.AreEqual(0f, (gaze - spin.Gaze).magnitude, 0.01f);
            Assert.Greater(spin.Gaze.x, 5f, "its eye hangs");
            Assert.AreEqual(0f, spin.Shift.magnitude, 1e-6f);
        }
    }
}
