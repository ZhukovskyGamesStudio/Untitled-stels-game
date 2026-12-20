namespace Stealth.Level
{
    /// <summary>
    /// One room a hospital's brief asks for (<see cref="HouseBrief"/>): what it is, how big (the game's size, m²: the real one
    /// times the scale, never under what its furniture needs), how deep from its corridor, what its place must give it and what
    /// the level names it for.
    /// </summary>
    public sealed class BriefRoom
    {
        public RoomType Type { get; internal set; }
        /// <summary>Floor area, m²: the smallest the plan may give it, the one it should have, the biggest.</summary>
        public float MinArea { get; internal set; }
        public float Area { get; internal set; }
        public float MaxArea { get; internal set; }
        public DepthClass Depth { get; internal set; }
        public RoomNeeds Needs { get; internal set; }
        public BriefClaim Claim { get; internal set; }
        /// <summary>The floor's landmark this room is (<see cref="BriefClaim.Landmark"/>), else none.</summary>
        public Landmark Landmark { get; internal set; }

        /// <summary>A dead room: the renegades' (<see cref="DangerZone.Dead"/>), at its department's far end.</summary>
        public bool Dead { get; internal set; }

        public bool Optional => (Needs & RoomNeeds.Optional) != 0;

        public override string ToString() => $"{Type} {Area:0} m²{(Claim != BriefClaim.None ? " [" + Claim + "]" : "")}{(Optional ? " (optional)" : "")}{(Dead ? " (dead)" : "")}";
    }
}
