namespace Stealth.Vehicles
{
    /// <summary>
    /// The van's doors (pure, unit tested): which stand open, as the bits of one byte the server keeps and replicates
    /// (<c>Car.DoorsOpen</c>). From outside each seat is reached through a door of its own (<c>CarSeat.Door</c>: the driver's
    /// and the passenger's through theirs, the couch through the sliding door); the rear doors and the bonnet (over the
    /// shredder: it takes things only open, and finishes what it holds the moment it shuts) lead to no seat. From outside
    /// one sits down only through an open door — whoever is inside sits where they like; a cab door shuts behind the one
    /// who sat down (the sliding door and the rear doors stay as they are: E opens, E shuts); getting out by a cab door
    /// opens it. A car with no doors (the pickup) keeps none of this.
    /// </summary>
    public static class CarDoors
    {
        /// <summary>The doors: the cab's (by their seats), the sliding door, the two rear doors (one door: they open together), the bonnet.</summary>
        public const int Driver = 0, Passenger = 1, Slide = 2, Rear = 3, Bonnet = 4, Count = 5;

        public static bool IsOpen(byte open, int door) => door >= 0 && door < Count && (open & (1 << door)) != 0;

        public static byte Set(byte open, int door, bool on)
        {
            if (door < 0 || door >= Count) return open;
            return (byte)(on ? open | (1 << door) : open & ~(1 << door));
        }

        public static byte Toggle(byte open, int door) => Set(open, door, !IsOpen(open, door));

        /// <summary>A cab door (the driver's, the passenger's): it shuts behind the one who sat down.</summary>
        public static bool IsCab(int door) => door == Driver || door == Passenger;

        /// <summary>Whether one can sit down on a seat behind this door now: the door is open (a seat with no door: always).</summary>
        public static bool CanSit(byte open, int door) => door < 0 || IsOpen(open, door);

        /// <summary>The doors after someone sat down on a seat behind this door: a cab door shuts behind them.</summary>
        public static byte AfterSitting(byte open, int door) => IsCab(door) ? Set(open, door, false) : open;

        /// <summary>The doors after someone got out of a seat behind this door: their way out stands open.</summary>
        public static byte AfterLeaving(byte open, int door) => door < 0 ? open : Set(open, door, true);
    }
}
