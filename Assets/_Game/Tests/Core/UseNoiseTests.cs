using NUnit.Framework;
using Stealth.Audio;
using Stealth.Level;
using Stealth.Player;

namespace Stealth.Tests
{
    /// <summary>What a player uses, robots with ears hear (<see cref="UseNoise"/>).</summary>
    public class UseNoiseTests
    {
        static readonly NoiseSettings s_S = new();

        [Test]
        public void EverythingThatOpensShutsOrSwitchesIsHeard()
        {
            foreach (var kind in new[] { UseKind.StoragePart, UseKind.FurnitureHit, UseKind.Door, UseKind.DoorLock, UseKind.KeyDoor, UseKind.Safe, UseKind.Crate, UseKind.VaultConsole, UseKind.VaultDoor,
                         UseKind.Cage, UseKind.LightSwitch, UseKind.Lamp, UseKind.ExitButton, UseKind.LiftCall, UseKind.LiftFloor, UseKind.ShaftHatch, UseKind.VentGrille, UseKind.VentGrate,
                         UseKind.Clothes, UseKind.CarDoor, UseKind.CarOut, UseKind.CarSeat, UseKind.CarHopper, UseKind.CarCargo, UseKind.GateLever, UseKind.Overload })
                Assert.Greater(UseNoise.Radius(kind, s_S), 0f, kind.ToString());
            foreach (GameSound sound in System.Enum.GetValues(typeof(GameSound))) Assert.Greater(UseNoise.Radius(sound, s_S), 0f, sound.ToString());
        }

        [Test]
        public void HeavierIsLouder()
        {
            float switched = UseNoise.Radius(UseKind.LightSwitch, s_S), drawer = UseNoise.Radius(UseKind.StoragePart, s_S), door = UseNoise.Radius(UseKind.Door, s_S);
            Assert.Less(switched, drawer);
            Assert.Less(drawer, door);
            Assert.Greater(UseNoise.Radius(UseKind.FurnitureHit, s_S), 2f * drawer, "one drawer after another is the quiet way");
            Assert.Less(door, UseNoise.Radius(UseKind.VaultDoor, s_S));
            Assert.LessOrEqual(UseNoise.Radius(UseKind.VaultDoor, s_S), s_S.ScrewRadius, "using things is work, not the noise the titles count");
        }

        [Test]
        public void ASetOfKeysCountsEveryChange()
        {
            var keys = new KeySet();
            int before = keys.Version;
            keys.Add(OpenKeys.Door(1));
            Assert.AreNotEqual(before, before = keys.Version, "opened");
            keys.Add(OpenKeys.Door(1));
            Assert.AreEqual(before, keys.Version, "open already: nothing to hear");
            keys.Remove(OpenKeys.Door(1));
            Assert.AreNotEqual(before, keys.Version, "shut");
        }
    }
}
