using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's lounges by what each is (<see cref="ClinicLounge"/>): a ward's day room, the staff room, a relatives' room.
    /// The office's lounge stood here: a third of its pieces (arcade machines, bean bags, egg chairs, floor lamps) do not
    /// belong in a hospital and were dropped, which left the rooms thin; a ping-pong table stood in the patients' day room.
    /// </summary>
    internal sealed class ClinicLoungeFurnishing : RoomFurnishing
    {
        public ClinicLoungeFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll) => Lounge switch
        {
            ClinicLounge.DayRoom => DayRoomWall(s, roll),
            ClinicLounge.StaffRoom => StaffRoomWall(s, roll),
            _ => RelativesWall(s, roll),
        };

        // (as the treatment rooms': a roll whose piece the room has enough of falls through to the next)
        float DayRoomWall(GroupSpot s, int roll)
        {
            if (roll < 14 && Has(PropKind.Bookshelf) < 2) { s.Single(PropKind.Bookshelf, 1.05f); return s.Clock(1.05f); }
            if (roll < 28 && Has(PropKind.Sofa) < 2) return SofaAndTable(s);
            if (roll < 40 && Has(PropKind.Armchair) < 4) return ArmchairAndTable(s);
            if (roll < 48 && Has(PropKind.MagazineRack) == 0) return s.Single(PropKind.MagazineRack, 0.65f);
            if (roll < 56 && Has(PropKind.WaterCooler) == 0) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 66 && Has(PropKind.DiningTable) == 0) return TableAtWall(s);
            if (roll < 74 && Has(PropKind.Cabinet) == 0) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 82 && Has(PropKind.NoticeBoard) == 0) return s.Hung(PropKind.NoticeBoard, 1.3f);
            if (roll < 88 && Has(PropKind.Wheelchair) == 0) return s.Single(PropKind.Wheelchair, 0.75f);
            if (Has(PropKind.Plant) < 2) return s.Single(PropKind.Plant, 0.75f);
            if (Has(PropKind.PlanterLarge) == 0) return s.Single(PropKind.PlanterLarge, 1.05f);
            return 0f;
        }

        float StaffRoomWall(GroupSpot s, int roll)
        {
            if (roll < 14 && Has(PropKind.Lockers) < 4) return s.Row(PropKind.Lockers, 2, 1.05f);
            if (roll < 26 && Has(PropKind.Sofa) < 2) return SofaAndTable(s);
            if (roll < 36 && Has(PropKind.DiningTable) < 2) return TableAtWall(s);
            if (roll < 44 && Has(PropKind.NoticeBoard) == 0) return s.Hung(PropKind.NoticeBoard, 1.3f);
            if (roll < 52 && Has(PropKind.WaterCooler) == 0) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 60 && Has(PropKind.RecyclingBins) == 0) return s.Single(PropKind.RecyclingBins, 1.25f);
            if (roll < 68 && Has(PropKind.CoatRack) == 0) return s.Single(PropKind.CoatRack, 0.9f);
            if (roll < 76 && Has(PropKind.Cabinet) == 0) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 84 && Has(PropKind.Armchair) < 2) return ArmchairAndTable(s);
            if (roll < 92 && Has(PropKind.Bookshelf) == 0) { s.Single(PropKind.Bookshelf, 1.05f); return s.Clock(1.05f); }
            if (Has(PropKind.Plant) < 2) return s.Single(PropKind.Plant, 0.75f);
            return 0f;
        }

        float RelativesWall(GroupSpot s, int roll)
        {
            if (roll < 30) return s.Single(PropKind.WaitingSeats, PropFootprints.FootprintOf(PropKind.WaitingSeats).width + 0.1f);
            if (roll < 40 && Has(PropKind.MagazineRack) == 0) return s.Single(PropKind.MagazineRack, 0.65f);
            if (roll < 48 && Has(PropKind.WaterCooler) == 0) return s.Single(PropKind.WaterCooler, 0.4f);
            if (roll < 60 && Has(PropKind.Armchair) < 2) return ArmchairAndTable(s);
            if (roll < 68 && Has(PropKind.NoticeBoard) == 0) return s.Hung(PropKind.NoticeBoard, 1.3f);
            if (roll < 76 && Has(PropKind.HandSanitizer) == 0) return s.Hung(PropKind.HandSanitizer, 0.3f);
            if (roll < 84 && Has(PropKind.Wheelchair) == 0) return s.Single(PropKind.Wheelchair, 0.75f);
            if (Has(PropKind.Plant) < 2) return s.Single(PropKind.Plant, 0.75f);
            if (Has(PropKind.PlanterLarge) == 0) return s.Single(PropKind.PlanterLarge, 1.05f);
            return s.Single(PropKind.WaitingSeats, PropFootprints.FootprintOf(PropKind.WaitingSeats).width + 0.1f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            switch (option)
            {
                case AnchorOption.StaffDesk:
                    // (the plain desk a camera terminal needs in the workshop zone: TerminalPlan.Place)
                    s.Add(PropKind.Desk, s.P(0, 0.4f + WallGap), s.Face);
                    s.Add(PropKind.Chair, s.P(0, 1.2f), s.Back);
                    return 1.65f;
                case AnchorOption.LoungeTv:
                    // the television at the wall, two armchairs turned to it across a low table
                    s.Add(PropKind.TvStand, s.P(0, PropFootprints.BackOf(PropKind.TvStand)), s.Face);
                    s.Add(PropKind.CoffeeTable, s.P(0, 1.45f), s.Face);
                    s.Add(PropKind.Armchair, s.P(-0.6f, 2.45f), s.Back);
                    s.Add(PropKind.Armchair, s.P(0.6f, 2.45f), s.Back);
                    s.Item(s.P(0, 1.45f, 0.42f));
                    return 2.1f;
                case AnchorOption.LoungeTvBare:
                    return s.Single(PropKind.TvStand, 1.45f);
                case AnchorOption.LoungeKitchen:
                    // the kitchenette: the sink under its cupboard, a worktop with the coffee machine, the fridge at its end
                    return StaffFurnishing.KitchenAnchor(s, AnchorOption.Smaller);
                case AnchorOption.LoungeKitchenSmall:
                    return StaffFurnishing.KitchenAnchor(s, AnchorOption.Smallest);
                case AnchorOption.LoungeSofa:
                    return SofaAndTable(s);
                case AnchorOption.LoungeSeats:
                {
                    // two rows of waiting seats end to end
                    float w = PropFootprints.FootprintOf(PropKind.WaitingSeats).width + 0.05f;
                    foreach (float u in new[] { -w / 2f, w / 2f }) s.Add(PropKind.WaitingSeats, s.P(u, PropFootprints.BackOf(PropKind.WaitingSeats)), s.Face);
                    return 2f * w + 0.05f;
                }
                case AnchorOption.LoungeSeatsOne:
                    return s.Single(PropKind.WaitingSeats, PropFootprints.FootprintOf(PropKind.WaitingSeats).width + 0.1f);
                case AnchorOption.LoungeLockers:
                    return s.Row(PropKind.Lockers, 2, 1.05f);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            switch (Lounge)
            {
                case ClinicLounge.DayRoom when roll < 0.55:
                case ClinicLounge.StaffRoom when roll < 0.3:
                    // a round table, chairs round it: cards, a jigsaw, a meal away from the bed
                    s.Add(PropKind.RoundTable, s.P(0, 0), 0);
                    s.Chairs(3 + Rng.Next(2));
                    s.Item(s.P(R(-0.2f, 0.2f), 0, 0.76f));
                    return;
                case ClinicLounge.StaffRoom:
                    // the staff's dining table, chairs down both sides
                    s.Add(PropKind.DiningTable, s.P(0, 0), s.Face);
                    foreach (float u in new[] { -0.42f, 0.42f })
                    {
                        s.Add(PropKind.Chair, s.P(u, 0.78f), s.Back);
                        s.Add(PropKind.Chair, s.P(u, -0.78f), s.Face);
                    }
                    s.Item(s.P(R(-0.5f, 0.5f), R(-0.2f, 0.2f), 0.755f));
                    return;
                case ClinicLounge.DayRoom:
                    // armchairs round a low table
                    s.Add(PropKind.CoffeeTable, s.P(0, 0), s.Face);
                    s.Add(PropKind.Armchair, s.P(0, 0.9f), s.Back);
                    s.Add(PropKind.Armchair, s.P(0, -0.9f), s.Face);
                    if (Chance(0.6)) s.Add(PropKind.Armchair, s.P(-1.15f, 0), s.Face + 90f);
                    s.Item(s.P(0, 0, 0.42f));
                    return;
                default:
                    // the relatives' room: two rows of waiting seats back to back
                    s.Add(PropKind.WaitingSeats, s.P(0, 0.35f), s.Face);
                    s.Add(PropKind.WaitingSeats, s.P(0, -0.35f), s.Back);
                    return;
            }
        }

        /// <summary>A sofa at the wall, a low table before it; loot on the seat and the table.</summary>
        float SofaAndTable(GroupSpot s)
        {
            s.Add(PropKind.Sofa, s.P(0, PropFootprints.BackOf(PropKind.Sofa)), s.Face);
            s.Add(PropKind.CoffeeTable, s.P(0, 1.35f), s.Face);
            s.Item(s.P(0, PropFootprints.BackOf(PropKind.Sofa), 0.46f));
            s.Item(s.P(0, 1.35f, 0.42f));
            return s.Clock(2.25f);
        }

        /// <summary>An armchair at the wall, a small table beside it.</summary>
        float ArmchairAndTable(GroupSpot s)
        {
            s.Add(PropKind.Armchair, s.P(-0.3f, PropFootprints.BackOf(PropKind.Armchair)), s.Face);
            s.Add(PropKind.SideTable, s.P(0.48f, PropFootprints.BackOf(PropKind.SideTable)), s.Face);
            return 1.5f;
        }

        /// <summary>A table pushed against the wall, two chairs at it.</summary>
        float TableAtWall(GroupSpot s)
        {
            s.Add(PropKind.DiningTable, s.P(0, 0.45f + WallGap), s.Face);
            s.Add(PropKind.Chair, s.P(-0.42f, 1.25f), s.Back);
            s.Add(PropKind.Chair, s.P(0.42f, 1.25f), s.Back);
            s.Item(s.P(R(-0.5f, 0.5f), 0.4f, 0.755f));
            return s.Clock(1.65f);
        }
    }
}
