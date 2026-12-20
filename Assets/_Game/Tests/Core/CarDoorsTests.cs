using NUnit.Framework;
using Stealth.Vehicles;

namespace Stealth.Tests
{
    /// <summary>The van's doors: one sits down through an open door, a cab door shuts behind, getting out opens the way out.</summary>
    public class CarDoorsTests
    {
        static readonly int[] SeatDoors = { CarDoors.Driver, CarDoors.Passenger, CarDoors.Slide };

        [Test]
        public void OneMovesOverWithinTheCabOrWithinTheSaloon()
        {
            Assert.IsTrue(CarDoors.CanMove(CarDoors.Driver, CarDoors.Passenger) && CarDoors.CanMove(CarDoors.Passenger, CarDoors.Driver), "the cab's three seats");
            Assert.IsTrue(CarDoors.CanMove(CarDoors.Passenger, CarDoors.Passenger) && CarDoors.CanMove(CarDoors.Slide, CarDoors.Slide));
            Assert.IsFalse(CarDoors.CanMove(CarDoors.Driver, CarDoors.Slide) || CarDoors.CanMove(CarDoors.Slide, CarDoors.Passenger), "a wall between the cab and the saloon");
        }

        [Test]
        public void ASeatIsTakenThroughItsOpenDoorAndTheCabDoorShutsBehind()
        {
            byte doors = 0;
            foreach (int door in SeatDoors) Assert.IsFalse(CarDoors.CanSit(doors, door), $"door {door}: all doors shut");
            Assert.IsTrue(CarDoors.CanSit(doors, -1), "a seat with no door (the pickup's) is always free to take");
            doors = CarDoors.Toggle(doors, CarDoors.Driver);
            Assert.IsTrue(CarDoors.CanSit(doors, CarDoors.Driver), "the driver's door open: the driver's seat");
            Assert.IsFalse(CarDoors.CanSit(doors, CarDoors.Passenger), "…not the passengers'");
            doors = CarDoors.AfterSitting(doors, CarDoors.Driver);
            Assert.IsFalse(CarDoors.IsOpen(doors, CarDoors.Driver), "the door shut behind the driver");
            doors = CarDoors.AfterLeaving(doors, CarDoors.Driver);
            Assert.IsTrue(CarDoors.IsOpen(doors, CarDoors.Driver), "getting out opens it");
            Assert.IsFalse(CarDoors.IsOpen(CarDoors.AfterSitting(CarDoors.Toggle(0, CarDoors.Passenger), CarDoors.Passenger), CarDoors.Passenger),
                "the passenger's door shuts behind too");

            doors = CarDoors.Toggle(0, CarDoors.Slide);
            Assert.IsTrue(CarDoors.CanSit(doors, CarDoors.Slide), "the sliding door lets into the saloon");
            Assert.AreEqual(doors, CarDoors.AfterSitting(doors, CarDoors.Slide), "the sliding door stays as it was");
            doors = CarDoors.Toggle(doors, CarDoors.Slide);
            Assert.IsFalse(CarDoors.IsOpen(doors, CarDoors.Slide), "E again shuts it");
            Assert.IsTrue(CarDoors.IsOpen(CarDoors.AfterLeaving(doors, CarDoors.Slide), CarDoors.Slide), "getting out of the saloon opens it");
            Assert.AreEqual(doors, CarDoors.AfterLeaving(doors, -1), "no door: nothing to open");

            doors = CarDoors.Toggle(0, CarDoors.Rear);
            Assert.IsTrue(CarDoors.IsOpen(doors, CarDoors.Rear));
            foreach (int door in SeatDoors) Assert.IsFalse(CarDoors.CanSit(doors, door), "the rear doors lead to no seat");
            Assert.AreEqual(doors, CarDoors.Toggle(doors, 7), "no such door: nothing changes");
        }
    }
}
