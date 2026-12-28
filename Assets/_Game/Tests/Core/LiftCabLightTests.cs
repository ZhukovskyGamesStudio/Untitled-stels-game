using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The light a lift's cab gives itself (<see cref="LiftCabLight"/>).</summary>
    public class LiftCabLightTests
    {
        static readonly Vector3 Half = new(1.3f, 1.2f, 1.05f);
        static LiftCabLight.Lamp Lamp(float range) => new() { At = new Vector3(0f, 1.12f, 0f), Range = range, Outer = 160f, Inner = 110f };

        [Test]
        public void NoFaceOfTheCabStaysBlack()
        {
            var (light, seen) = LiftCabLight.Solve(Half, Lamp(2.5f));
            for (int way = 0; way < 6; way++) Assert.That(light[way], Is.InRange(0.03f, 1.5f), LiftCabLight.Way(way).ToString());
            for (int way = 0; way < 6; way++) Assert.Greater(seen[way], 0.005f, "the steel has something to mirror");
            Assert.AreEqual(light[0], light[1], 1e-4f, "the sides are alike");
            Assert.AreEqual(light[4], light[5], 1e-4f);
        }

        [Test]
        public void WhatTheLampsRangeTakesIsGivenBackOnTheFloor()
        {
            float near = LiftCabLight.Solve(Half, Lamp(2.5f)).light[2], far = LiftCabLight.Solve(Half, Lamp(50f)).light[2];
            // (straight under the lamp the floor would get 1 / 2.32² = 0.19, less towards the corners)
            Assert.Greater(near, far + 0.12f, "drawn whole, the lamp lights the floor itself");
        }

        [Test]
        public void TheBoxNeverMakesLight()
        {
            // (all that goes round is less than what the lamp sent times the series of the brightest face)
            var light = LiftCabLight.Solve(Half, Lamp(50f)).light;
            float flux = 0f;
            for (int way = 0; way < 6; way++)
            {
                int axis = way >> 1;
                flux += light[way] * 4f * Half[(axis + 1) % 3] * Half[(axis + 2) % 3];
            }
            Assert.Less(flux, 2f * Mathf.PI * LiftCabLight.Steel / (1f - LiftCabLight.Steel) * 1.15f);
        }

        [Test]
        public void TheShaderHasRoomForEveryCab()
        {
            string gi = System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/RoomGI.hlsl");
            StringAssert.Contains($"#define LIFT_CABS {LiftRules.Most}", gi);
        }
    }
}
