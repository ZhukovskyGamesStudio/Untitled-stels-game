namespace Stealth.Level
{
    /// <summary>
    /// A room of a brief named for what the level needs of it (Docs/ProgramFirstGenerator.md, "Claims"): the later steps read the
    /// claim instead of each finding its room with its own list of exceptions.
    /// </summary>
    public enum BriefClaim : byte
    {
        None,
        /// <summary>The plant room by the lobby, on its corridor: the entry hatch (<see cref="HatchPlacer.EntryHatch"/>).</summary>
        EntryHatch,
        /// <summary>The wet room on the ground floor, far from the entry, the crawl ducts can reach: the exit hatch.</summary>
        Exit,
        /// <summary>The main job's room: the vault or the hostage's cage, in a core department.</summary>
        MainJob,
        /// <summary>The locked storage room.</summary>
        Storage,
        /// <summary>The robots' control room.</summary>
        ControlRoom,
        /// <summary>A robots' charging room: one in each core department.</summary>
        Charging,
        /// <summary>The room behind illusion walls.</summary>
        HiddenRoom,
        /// <summary>The robots' prison, in a workshop department, upstairs where there is one: where the guards take whoever they knock out (<see cref="Level.Prison"/>).</summary>
        Prison,
        /// <summary>The floor's landmark on its main corridor (<see cref="BriefRoom.Landmark"/> says which).</summary>
        Landmark,
    }
}
