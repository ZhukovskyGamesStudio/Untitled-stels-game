namespace Stealth.Level
{
    /// <summary>
    /// A hospital floor's landmark (Docs/HospitalWayfinding.md, D): the one memorable place on its main corridor, open to it,
    /// so a player knows the floor and where on it they are (<see cref="PlanRoom.Landmark"/>; a lounge by type).
    /// </summary>
    public enum Landmark : byte
    {
        None,
        /// <summary>A waiting hall: rows of seats back to back, big plants, a television.</summary>
        WaitingHall,
        /// <summary>A café: its counter with the coffee machine, round tables and chairs.</summary>
        Cafe,
        /// <summary>The light court's garden (<see cref="HospitalCourt"/>): planters and benches, open to the sky over the galleries of the floors above.</summary>
        Court,
    }
}
