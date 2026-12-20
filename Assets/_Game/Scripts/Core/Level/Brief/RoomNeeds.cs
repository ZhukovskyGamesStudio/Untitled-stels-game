namespace Stealth.Level
{
    /// <summary>What a room of a brief asks of its place (<see cref="BriefRoom"/>): one bit each.</summary>
    [System.Flags]
    public enum RoomNeeds : byte
    {
        None = 0,
        /// <summary>On the facade: a window of its own (bedrooms, offices, consulting rooms).</summary>
        Window = 1,
        /// <summary>Never on the facade (imaging, the theatres, the pharmacy, stores).</summary>
        NoWindow = 2,
        /// <summary>A second door: the morgue's to the outside, a theatre's to its scrub room.</summary>
        SecondDoor = 4,
        /// <summary>Opens onto the main corridor: the public walk in (the café, the waiting hall, the nurse station).</summary>
        Public = 8,
        /// <summary>Behind the department, off the public walk (lockers, the staff room).</summary>
        Staff = 16,
        /// <summary>What gives when a floor is full: an extra store or office the plan may leave out.</summary>
        Optional = 32,
    }
}
