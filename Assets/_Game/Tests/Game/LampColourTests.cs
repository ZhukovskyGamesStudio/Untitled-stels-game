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
        public void EveryRealHouseNamesItsTubesAndTheHospitalIsColderThanTheFlats()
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
            Assert.Greater(hospital.Light.Of(RoomType.Corridor).kelvin, flats.Light.Of(RoomType.Living).kelvin + 1500f);
        }
    }
}
