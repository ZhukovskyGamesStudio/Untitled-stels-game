namespace Stealth.Level
{
    /// <summary>Where a hospital's lobby and main door are on its street wing (<see cref="BuildingPlan.Entrance"/>).</summary>
    public enum HospitalEntrance : byte
    {
        /// <summary>At the front's one end, the door in the front.</summary>
        Corner,
        /// <summary>In the front, rooms on both sides of it (between the two wings forward, where there are two).</summary>
        Middle,
        /// <summary>At the wing's narrow end, the door in it: the street runs along that end and the house goes back from it.</summary>
        Gable,
    }
}
