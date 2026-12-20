namespace Stealth.Level
{
    /// <summary>
    /// A hospital's department (Docs/HospitalWayfinding.md, B): a stretch of the spine and the rooms either side of it on one
    /// floor, typed together, so a part of a floor has one identity — what its colour and its signs name (<see cref="PlanRoom.Unit"/>).
    /// </summary>
    public enum HospitalUnit : byte
    {
        None,
        /// <summary>The clinics by the entrance: examination rooms, the outpatients' pharmacy, their utilities.</summary>
        Outpatients,
        /// <summary>X-ray and CT, the laboratory.</summary>
        Diagnostics,
        /// <summary>The back of the house: the morgue, the records archive, stores, the staff's lockers, lounge and kitchen.</summary>
        Services,
        /// <summary>The ambulances' entrance and its treatment rooms.</summary>
        Emergency,
        /// <summary>A ward: patient rooms round the nurse station, its utilities, pantry, day room and treatment rooms.</summary>
        Ward,
        IntensiveCare,
        /// <summary>The theatre suite: the theatres, their changing, sterile store, dirty utility and imaging.</summary>
        Theatres,
        /// <summary>A teaching hospital's laboratories.</summary>
        Labs,
        /// <summary>Offices: what no department took.</summary>
        Admin,
    }
}
