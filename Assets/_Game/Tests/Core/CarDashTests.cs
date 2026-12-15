using NUnit.Framework;
using Stealth.Game;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What the car's dash and the driver's feet show (CarEngine, CarGauges, HumanMath.PedalFoot), and Linus's leap waiting for the rear doors.</summary>
    public class CarDashTests
    {
        const float Dt = 1f / 30f, Top = 15f;

        static CarEngine After(float seconds, float speed, CarInput? input, bool running = true)
        {
            var e = new CarEngine();
            for (float t = 0f; t < seconds; t += Dt) e.Step(speed, Top, running, input, Dt);
            return e;
        }

        [Test]
        public void TheEngineIdlesStopsAndRevsWithTheSpeed()
        {
            Assert.AreEqual(CarEngine.IdleRevs, After(3f, 0f, null).Revs, 0.05f, "idling");
            Assert.AreEqual(0f, After(3f, 0f, null, running: false).Revs, 0.01f, "stopped");
            Assert.Greater(After(3f, Top, null).Revs, CarEngine.ShiftRevs - 0.2f, "flat out in the top gear");
            Assert.AreEqual(2, After(3f, Top, null).Gear);
            Assert.AreEqual(0, After(3f, 1f, null).Gear);
        }

        [Test]
        public void TheGearsDoNotHuntAtTheirBorder()
        {
            int up = CarEngine.GearFor(0.29f, 0);
            Assert.AreEqual(1, up);
            Assert.AreEqual(1, CarEngine.GearFor(0.27f, up), "a little slower: the gear stays");
            Assert.AreEqual(0, CarEngine.GearFor(0.2f, up));
            Assert.Less(CarEngine.RevsAt(0.3f, 1, 0f), CarEngine.RevsAt(0.28f, 0, 0f), "changing up drops the revs");
        }

        [Test]
        public void ChangingUpTheClutchGoesDownAndTheGasIsLetGo()
        {
            var e = After(2f, 2f, new CarInput { Throttle = 1f });
            Assert.AreEqual(1f, e.Gas, 0.01f);
            Assert.AreEqual(0f, e.Clutch, 0.01f);
            for (int i = 0; i < 7; i++) e.Step(0.4f * Top, Top, true, new CarInput { Throttle = 1f }, Dt);
            Assert.Greater(e.Clutch, 0.9f);
            Assert.Less(e.Gas, 0.1f);
            for (int i = 0; i < 30; i++) e.Step(0.4f * Top, Top, true, new CarInput { Throttle = 1f }, Dt);
            Assert.AreEqual(0f, e.Clutch, 0.01f, "in gear again");
            Assert.AreEqual(1f, e.Gas, 0.01f);
        }

        [Test]
        public void TheFeetFollowTheKeysOrTheSpeed()
        {
            Assert.AreEqual((1f, 0f), CarEngine.Pressed(new CarInput { Throttle = 1f }, 5f));
            Assert.AreEqual((0f, 1f), CarEngine.Pressed(new CarInput { Throttle = -1f }, 5f), "back while rolling ahead: the brake");
            Assert.AreEqual((1f, 0f), CarEngine.Pressed(new CarInput { Throttle = -1f }, -2f), "backing");
            Assert.AreEqual((0f, 1f), CarEngine.Pressed(new CarInput { Brake = true }, 5f));
            Assert.AreEqual((1f, 0f), CarEngine.Read(5f, 2f));
            Assert.AreEqual((0f, 1f), CarEngine.Read(5f, -8f));
            Assert.AreEqual((0f, 0f), CarEngine.Read(0f, 0f), "standing");
            Assert.Greater(CarEngine.Read(10f, 0f).gas, 0f, "held at a steady speed");
        }

        [Test]
        public void TheNeedlesSweepTheirDials()
        {
            Assert.AreEqual(-135f, CarGauges.Speed(0f), 0.01f);
            Assert.AreEqual(0f, CarGauges.Speed(40f / 3.6f), 0.01f, "40 km/h straight up");
            Assert.AreEqual(135f, CarGauges.Speed(200f), 0.01f, "never past the last figure");
            Assert.AreEqual(CarGauges.Speed(5f), CarGauges.Speed(-5f), 0.01f);
            Assert.AreEqual(-50f, CarGauges.Small(0f), 0.01f);
            Assert.AreEqual(50f, CarGauges.Small(1f), 0.01f);
            Assert.AreEqual(0.5f, CarGauges.FuelShare(100, 100, 2f), 0.001f, "half a tank: the next drive paid for");
            Assert.AreEqual(1f, CarGauges.FuelShare(900, 100, 2f));
            Assert.AreEqual(0f, CarGauges.FuelShare(0, 0, 2f), "nothing needed, nothing there: no division by nothing");
        }

        [Test]
        public void TheFootGoesOverFromPedalToPedalBackOffTheirPads()
        {
            Vector3 gas = new(0.2f, 0.1f, 0.7f), brake = new(0.05f, 0.15f, 0.68f);
            HumanMath.PedalFoot(gas, brake, 0f, HumanMath.PedalPitch, Vector3.forward, Vector3.up, 0.02f, out var on, out float pitch);
            Assert.AreEqual(0.02f, Vector3.Distance(on, gas), 0.001f, "the sole on the gas");
            Assert.AreEqual(HumanMath.PedalPitch, pitch);
            HumanMath.PedalFoot(gas, brake, 1f, HumanMath.PedalPitch, Vector3.forward, Vector3.up, 0.02f, out var over, out _);
            Assert.AreEqual(0.02f, Vector3.Distance(over, brake), 0.001f, "…on the brake");
            HumanMath.PedalFoot(gas, brake, 0.5f, HumanMath.PedalPitch, Vector3.forward, Vector3.up, 0.02f, out var between, out _);
            Assert.Less(between.z, Mathf.Min(on.z, over.z) - 0.02f, "between them: drawn back");
        }

        [Test]
        public void LinusLeapsOnlyThroughDoorsSwungOpen()
        {
            Assert.IsFalse(StorageBotRules.MayHop(false, 1f), "just told to shut");
            Assert.IsFalse(StorageBotRules.MayHop(true, 0.2f), "still swinging");
            Assert.IsTrue(StorageBotRules.MayHop(true, 1f));
        }
    }
}
