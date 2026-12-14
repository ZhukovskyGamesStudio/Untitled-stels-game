namespace Stealth.Vehicles
{
    /// <summary>
    /// The van's doors (pure, unit tested): which stand open, as the bits of one byte the server keeps and replicates
    /// (<c>Car.DoorsOpen</c>). A cab door is its own seat's way in (0 the driver's, 1 the passenger's), the sliding
    /// door the rear seats', the rear doors the luggage room's. One sits down only through an open door; the cab door shuts
    /// behind the one who sat down (the sliding door and the rear doors stay as they are: E opens, E shuts); getting out
    /// opens one's way out. A car with no doors (the pickup) keeps none of this.
    /// </summary>
    public static class CarDoors
    {
        /// <summary>The doors: the cab's (by their seats), the sliding door, the two rear doors (one door: they open together).</summary>
        public const int Driver = 0, Passenger = 1, Slide = 2, Rear = 3, Count = 4;

        public static bool IsOpen(byte open, int door) => door >= 0 && door < Count && (open & (1 << door)) != 0;

        public static byte Set(byte open, int door, bool on)
        {
            if (door < 0 || door >= Count) return open;
            return (byte)(on ? open | (1 << door) : open & ~(1 << door));
        }

        public static byte Toggle(byte open, int door) => Set(open, door, !IsOpen(open, door));

        /// <summary>The door a seat is reached through: a cab seat its own, a seat behind the sliding door.</summary>
        public static int Of(int seat) => seat switch { 0 => Driver, 1 => Passenger, _ => Slide };

        /// <summary>Whether one can sit down on this seat now: its door is open.</summary>
        public static bool CanSit(byte open, int seat) => IsOpen(open, Of(seat));

        /// <summary>The doors after someone sat down on this seat: a cab door shuts behind them.</summary>
        public static byte AfterSitting(byte open, int seat) => seat == 0 || seat == 1 ? Set(open, Of(seat), false) : open;

        /// <summary>The doors after someone got out of this seat: their way out stands open.</summary>
        public static byte AfterLeaving(byte open, int seat) => Set(open, Of(seat), true);
    }
}
