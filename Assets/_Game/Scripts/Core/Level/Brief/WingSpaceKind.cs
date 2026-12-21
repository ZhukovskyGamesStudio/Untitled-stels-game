namespace Stealth.Level
{
    /// <summary>What a place of a hospital's building holds (<see cref="WingSpace"/>).</summary>
    public enum WingSpaceKind : byte
    {
        /// <summary>A room of the brief.</summary>
        Room,
        /// <summary>The ground floor's lobby, on the street at the street wing's start.</summary>
        Lobby,
        /// <summary>A stair core: at the street wing's start on the back side (two stairs side by side), across each wing's far end.</summary>
        Stairs,
        /// <summary>A lift core: the visitors' beside the lobby's stairs, the beds' at the start of the first wing back.</summary>
        Lift,
        /// <summary>A corridor: each wing's along it, and the link through the street wing's back side to a wing back from it.</summary>
        Corridor,
        /// <summary>A room the brief did not ask for, where a floor has length to spare (a store, an office, a day room of its department).</summary>
        Filler,
        /// <summary>Length too short for a room (a niche).</summary>
        Spare,
        /// <summary>The light court: the yard between two wings on the ground floor, open to the sky.</summary>
        Court,
        /// <summary>A roof terrace: the top floor's open roof over a wing's far part, past its rooms (the far stairs rise onto it).</summary>
        Terrace,
    }
}
