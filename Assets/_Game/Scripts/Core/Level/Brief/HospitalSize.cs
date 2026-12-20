namespace Stealth.Level
{
    /// <summary>
    /// How big a hospital is (Docs/ProgramFirstGenerator.md): its floors, how many departments and rooms, and with them the
    /// building's perimeter (<see cref="HospitalBriefSettings"/>). Small, medium and large are there to find in playtests which
    /// plays best.
    /// </summary>
    public enum HospitalSize : byte { Small, Medium, Large }
}
