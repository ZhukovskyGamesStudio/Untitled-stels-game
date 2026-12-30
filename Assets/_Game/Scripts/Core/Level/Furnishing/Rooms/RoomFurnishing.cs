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

        /// <summary>
        /// A piece the room's doctor is known by, at a wall (<see cref="HospitalPosts.OwnOf"/>; past them the machine of the
        /// couch's head, <see cref="HospitalPosts.Bedside"/>); the width it takes, 0: no such piece.
        /// </summary>
        protected float OwnPiece(GroupSpot s, int i)
        {
            var own = HospitalPosts.OwnOf(Post);
            if (i >= own.Length && i != AnchorOption.PostOwnMost) return 0f;
            var kind = i == AnchorOption.PostOwnMost ? HospitalPosts.Bedside(Post) : own[i];
            if (kind == PropKind.ExamTable) return s.Along(kind); // (a consulting room's couch: a treatment room has its bay)
            float w = PropFootprints.FootprintOf(kind).width + 0.1f;
            if (kind is PropKind.BabyScale or PropKind.PlasterTrolley)
            {
                var (at, top) = kind == PropKind.BabyScale ? (ClinicRooms.BabyScaleLoot, ClinicRooms.BabyScaleTop) : (ClinicRooms.PlasterTrolleyLoot, ClinicRooms.PlasterTrolleyTop);
                if (Chance(0.5)) s.Item(s.P(at.x, PropFootprints.BackOf(kind) + at.y, top));
            }
            return PropFootprints.OnWall.Contains(kind) ? s.Hung(kind, w) : s.Single(kind, w);
        }
    }
}
