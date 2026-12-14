using NUnit.Framework;
using Stealth.Vehicles;

namespace Stealth.Tests
{
    /// <summary>The van's doors: one sits down through an open door, the cab door shuts behind, getting out opens the way out.</summary>
    public class CarDoorsTests
    {
        [Test]
        public void ASeatIsTakenThroughItsOpenDoorAndTheCabDoorShutsBehind()
        {
            byte doors = 0;
            for (int seat = 0; seat < 4; seat++) Assert.IsFalse(CarDoors.CanSit(doors, seat), $"seat {seat}: all doors shut");
            doors = CarDoors.Toggle(doors, CarDoors.Driver);
            Assert.IsTrue(CarDoors.CanSit(doors, 0), "the driver's door open: the driver's seat");
            Assert.IsFalse(CarDoors.CanSit(doors, 1), "…not the passenger's");
            doors = CarDoors.AfterSitting(doors, 0);
            Assert.IsFalse(CarDoors.IsOpen(doors, CarDoors.Driver), "the door shut behind the driver");
            doors = CarDoors.AfterLeaving(doors, 0);
            Assert.IsTrue(CarDoors.IsOpen(doors, CarDoors.Driver), "getting out opens it");

            doors = CarDoors.Toggle(0, CarDoors.Slide);
            Assert.IsTrue(CarDoors.CanSit(doors, 2) && CarDoors.CanSit(doors, 3), "the sliding door lets into both rear seats");
            Assert.AreEqual(doors, CarDoors.AfterSitting(doors, 2), "the sliding door stays as it was");
            doors = CarDoors.Toggle(doors, CarDoors.Slide);
            Assert.IsFalse(CarDoors.IsOpen(doors, CarDoors.Slide), "E again shuts it");
            Assert.IsTrue(CarDoors.IsOpen(CarDoors.AfterLeaving(doors, 3), CarDoors.Slide), "getting out of the back opens it");

            doors = CarDoors.Toggle(0, CarDoors.Rear);
            Assert.IsTrue(CarDoors.IsOpen(doors, CarDoors.Rear));
            for (int seat = 0; seat < 4; seat++) Assert.IsFalse(CarDoors.CanSit(doors, seat), "the rear doors lead to no seat");
            Assert.AreEqual(doors, CarDoors.Toggle(doors, 7), "no such door: nothing changes");
        }
    }
}
