namespace Stealth.Level
{
    /// <summary>
    /// The robots' prison (<see cref="Prison"/>): bunks along the walls, a toilet, a wash basin, a bench — a cell and nothing else;
    /// the middle stays open, where the prisoners lie (<see cref="LevelLayout.PrisonSpots"/>).
    /// </summary>
    internal sealed class PrisonFurnishing : RoomFurnishing
    {
        public PrisonFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            if (roll < 40) return s.Along(PropKind.BunkBed);
            if (roll < 58) return s.Single(PropKind.HomeToilet, 0.7f);
            if (roll < 76) return s.Single(PropKind.WashBasin, 0.9f);
            return s.Single(PropKind.Bench, PropFootprints.FootprintOf(PropKind.Bench).width + 0.05f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option) => option switch
        {
            AnchorOption.Biggest or AnchorOption.Signature => s.Along(PropKind.BunkBed),
            AnchorOption.Smaller or AnchorOption.Signature + 1 => s.Single(PropKind.BunkBed, 1.05f), // (its end to the wall, where doors leave no long stretch)
            _ => 0f,
        };
    }
}
