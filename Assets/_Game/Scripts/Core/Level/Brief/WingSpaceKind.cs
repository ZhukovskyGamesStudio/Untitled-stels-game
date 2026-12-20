namespace Stealth.Level
{
    /// <summary>What a place on a wing holds (<see cref="WingSpace"/>).</summary>
    public enum WingSpaceKind : byte
    {
        /// <summary>A room of the brief.</summary>
        Room,
        /// <summary>The ground floor's lobby, on the street side at the wing's start.</summary>
        Lobby,
        /// <summary>A stair core: at the wing's start on the back side, across the whole wing at its far end.</summary>
        Stairs,
        /// <summary>A lift core beside the lobby's stairs.</summary>
        Lift,
        /// <summary>Length the shorter side has left over at the wing's far end (a store, a niche or a wider waiting place later).</summary>
        Spare,
    }
}
