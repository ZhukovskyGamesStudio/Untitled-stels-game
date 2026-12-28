using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A lamp's white from its colour temperature (<see cref="LampColour"/>) and each house's tubes (<see cref="HouseLight"/>).</summary>
    public class LampColourTests
    {
        [Test]
        public void ATubeOfTheAdaptedTemperatureDrawsWhiteAndA4000KTubeTheOldLampWhite()
        {
            var white = LampColour.White(4500f, 0f, 4500f);
            Assert.AreEqual(1f, white.r, 0.01f); Assert.AreEqual(1f, white.g, 0.01f); Assert.AreEqual(1f, white.b, 0.01f);
            var tube = LampColour.White(4000f, 0f, 4500f);
            Assert.AreEqual(1f, tube.r, 0.01f);
            Assert.AreEqual(0.96f, tube.g, 0.03f, "the old LampWhite (1, 0.96, 0.9)");
            Assert.AreEqual(0.9f, tube.b, 0.04f);
        }

        [Test]
        public void WarmerTubesAreRedderColderBluerAndATintMovesGreenOrMagenta()
        {
            var warm = LampColour.White(2700f, 0f, 4500f);
            var cold = LampColour.White(6000f, 0f, 4500f);
            Assert.Greater(warm.r / warm.b, 1.5f);
            Assert.Less(cold.r / cold.b, 1f);
            var plain = LampColour.Linear(4000f, 0f);
            var green = LampColour.Linear(4000f, 0.005f);
            var magenta = LampColour.Linear(4000f, -0.005f);
            Assert.Greater(green.g / (green.r + green.b), plain.g / (plain.r + plain.b), "+ Duv: greener");
            Assert.Less(magenta.g / (magenta.r + magenta.b), plain.g / (plain.r + plain.b), "− Duv: magenta");
        }

        [Test]
        public void AHouseNamesItsRoomsLampsOrGivesItsOwn()
        {
            var light = new HouseLight { Kelvin = 5000f, Tint = 2f, Rooms = new[] { new RoomLamp { Room = RoomType.Ward, Kelvin = 4000f, Tint = 0f } } };
            Assert.AreEqual((4000f, 0f), light.Of(RoomType.Ward));
            Assert.AreEqual((5000f, 2f), light.Of(RoomType.Corridor));
            Assert.AreEqual((0f, 0f), new HouseLight().Of(RoomType.Ward), "no say: the game's one white");
        }

        [Test]
        public void EveryRealHouseNamesItsTubesAndTheHospitalIsColderThanTheFlats() // (by 1000 K since its tubes went warm white, 2026-12-22)
        {
            foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
            {
                if (kind == HouseKind.TestRooms) continue;
                var look = UnityEditor.AssetDatabase.LoadAssetAtPath<HouseLook>($"Assets/_Game/Data/Styles/Houses/{kind}.asset");
                Assert.IsNotNull(look, kind.ToString());
                Assert.Greater(look.Light.Kelvin, 1667f, $"{kind} names its tubes");
            }
            var hospital = UnityEditor.AssetDatabase.LoadAssetAtPath<HouseLook>("Assets/_Game/Data/Styles/Houses/Hospital.asset");
            var flats = UnityEditor.AssetDatabase.LoadAssetAtPath<HouseLook>("Assets/_Game/Data/Styles/Houses/Apartments.asset");
            Assert.Greater(hospital.Light.Of(RoomType.Corridor).kelvin, flats.Light.Of(RoomType.Living).kelvin + 1000f);
        }

        /// <summary>
        /// The eye adapts to the house it is in (HouseLight.Adapted, the hospital's 5000 K): its tubes are a warm white
        /// against that, 4000 K with no green in them, wards and corridors alike, and its theatres cold. They were 5000 K
        /// with a green tint, white to that eye, and the house read grey-green; the same lab path traced under warmer
        /// tubes was the picture chosen (2026-12-22: the trace's 3500 K under its 4300 K camera is this white to this eye; its
        /// 3000 K, about 3300 K here, was too yellow).
        /// </summary>
        [Test]
        public void TheHospitalsTubesAreAWarmWhiteAndItsTheatresCold()
        {
            var hospital = UnityEditor.AssetDatabase.LoadAssetAtPath<HouseLook>("Assets/_Game/Data/Styles/Houses/Hospital.asset");
            float eye = hospital.Light.AdaptedOr(new Stealth.Enemies.IlluminationSettings().LampAdapted);
            Color Of(RoomType room) { var (k, t) = hospital.Light.Of(room); return LampColour.White(k, t * 0.001f, eye).linear; }
            foreach (var room in new[] { RoomType.Corridor, RoomType.Lab, RoomType.Ward })
            {
                var own = Of(room);
                Assert.That(own.r / own.b, Is.InRange(1.4f, 1.9f), $"{room}: a warm white, not yellow: {own}");
                Assert.Greater(own.r, own.g, $"{room}: no green in it");
                Assert.Greater(own.g, own.b, $"{room}");
            }
            var theatre = Of(RoomType.Operating);
            Assert.Less(theatre.r / theatre.b, 0.9f, "a theatre is cold against it");
            Assert.AreEqual(4500f, new HouseLight().AdaptedOr(4500f), "a house that names none: the game's");
        }
    }
}
