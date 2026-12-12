namespace Stealth.Level
{
    /// <summary>
    /// What the rooms of one kind hold, one method a room type and a variant: a group along a wall (a pick by a roll of
    /// 0–99, <see cref="WallFurnisher"/>), an anchor group (by an <see cref="AnchorOption"/>, <see cref="AnchorPlacer"/>) and
    /// an island (a roll of 0–1, <see cref="IslandPlacer"/>). The placers find the spot and keep the walkways; these only lay
    /// the pieces out. A type a set does not know takes nothing (0 wide).
    /// </summary>
    internal abstract class RoomFurnishing : FurnishWorker
    {
        protected RoomFurnishing(FurnishSite site) : base(site) { }

        /// <summary>One group along a wall, from the wall's face; the width it takes along the wall, 0 = none.</summary>
        internal virtual float Wall(PlanRoom room, GroupSpot s, int roll) => 0f;

        /// <summary>The anchor group for <paramref name="option"/>, centred on the spot; its width, 0 = no such option.</summary>
        internal virtual float Anchor(PlanRoom room, GroupSpot s, int option) => 0f;

        /// <summary>One island group round the spot's origin.</summary>
        internal virtual void Island(PlanRoom room, GroupSpot s, double roll) { }
    }
}
