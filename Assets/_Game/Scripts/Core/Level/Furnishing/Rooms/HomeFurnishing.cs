using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A flat's rooms (the apartment block): the bedroom, the living room, the hallway, the bathroom.
    /// </summary>
    internal sealed class HomeFurnishing : RoomFurnishing
    {
        public HomeFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            switch (room.Type)
            {
                case RoomType.Bedroom: return BedroomWall(s, roll);
                case RoomType.Living: return LivingWall(s, roll);
                case RoomType.FlatHall: return FlatHallWall(s, roll);
                case RoomType.Bathroom: return BathroomWall(s, roll);
            }
            return 0f;
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (room.Type)
            {
                case RoomType.Bedroom: return BedroomAnchor(room, s, option);
                case RoomType.Living: return LivingAnchor(s, option);
                case RoomType.Bathroom: return BathroomAnchor(s, option);
                case RoomType.FlatHall: return FlatHallAnchor(s, option);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (room.Type)
            {
                case RoomType.Living: LivingIsland(s, roll); return;
            }
        }

        float BedroomWall(GroupSpot s, int roll)
        {
            if (roll < 40) { s.Single(PropKind.Wardrobe, 1.25f); return 1.25f; }
            if (roll < 65) { s.Single(PropKind.Dresser, 1.05f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.Dresser), 0.86f)); return 1.05f; }
            if (roll < 78) return s.Single(PropKind.Armchair, 0.9f);
            if (roll < 90) return s.Single(PropKind.FloorLamp, 0.5f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float BedroomAnchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                case AnchorOption.Smaller:
                {
                    // the double bed head to the wall, a night table each side (a small room: the bed alone)
                    s.Add(PropKind.DoubleBed, s.P(0, PropFootprints.BackOf(PropKind.DoubleBed)), s.Face);
                    if (option == AnchorOption.Smaller) return 1.7f;
                    foreach (float side in new[] { -1.1f, 1.1f }) s.Add(PropKind.NightTable, s.P(side, PropFootprints.BackOf(PropKind.NightTable)), s.Face);
                    if (Chance(0.5)) s.Item(s.P(Chance(0.5) ? -1.1f : 1.1f, PropFootprints.BackOf(PropKind.NightTable), 0.56f));
                    return 2.75f;
                }
            }
            return 0f;
        }

        float LivingWall(GroupSpot s, int roll)
        {
            if (roll < 28) { s.Single(PropKind.TvStand, 1.45f); return 1.45f; }
            if (roll < 50) { s.Single(PropKind.Bookshelf, 1.25f); return 1.25f; }
            if (roll < 64) return s.Single(PropKind.Armchair, 0.9f);
            if (roll < 76) { s.Single(PropKind.Dresser, 1.05f); s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.Dresser), 0.86f)); return 1.05f; }
            if (roll < 88) return s.Single(PropKind.FloorLamp, 0.5f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        float LivingAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                case AnchorOption.Smaller:
                    // the sofa against the wall (and its coffee table in front of it)
                    s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face);
                    if (option == AnchorOption.Biggest) s.Add(PropKind.CoffeeTable, s.P(0, PropFootprints.BackOf(PropKind.Sofa) * 2f + 0.62f), s.Face);
                    return 2.3f;
            }
            return 0f;
        }

        void LivingIsland(GroupSpot s, double roll)
        {
            // the rug and the coffee table on it, a magazine or a cup
            s.Add(PropKind.AreaRug, s.P(0, 0), s.Face, solid: false);
            s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
            if (roll < 0.6) s.Item(s.P(R(-0.3f, 0.3f), 0, 0.45f));
        }

        float FlatHallWall(GroupSpot s, int roll)
        {
            if (roll < 45) return s.Single(PropKind.Wardrobe, 1.25f);
            if (roll < 70) return s.Single(PropKind.UmbrellaStand, 0.35f);
            return s.Single(PropKind.CoatRack, 0.9f);
        }

        float FlatHallAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Biggest:
                    // the shoe cabinet under the coat hooks, a mirror's worth of wall beside
                    s.Add(PropKind.ShoeCabinet, s.P(-0.55f, PropFootprints.BackOf(PropKind.ShoeCabinet)), s.Face);
                    s.Add(PropKind.HallHooks, s.P(0.55f, PropFootprints.BackOf(PropKind.HallHooks)), s.Face, solid: false);
                    return 2.1f;
                case AnchorOption.Smaller:
                    return s.Single(PropKind.ShoeCabinet, 0.95f); // a hallway of doors: the shoe cabinet alone
            }
            return 0f;
        }

        float BathroomWall(GroupSpot s, int roll)
        {
            if (roll < 60) return s.Single(PropKind.WashingMachine, 0.65f);
            return s.Single(PropKind.SanitaryBin, 0.35f);
        }

        float BathroomAnchor(GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.Bath:
                    return s.Single(PropKind.Bathtub, 1.75f);
                case AnchorOption.ToiletBasin:
                    s.Add(PropKind.HomeToilet, s.P(-0.42f, PropFootprints.BackOf(PropKind.HomeToilet)), s.Face);
                    s.Add(PropKind.BathVanity, s.P(0.36f, PropFootprints.BackOf(PropKind.BathVanity)), s.Face);
                    return 1.35f;
            }
            return 0f;
        }
    }
}
