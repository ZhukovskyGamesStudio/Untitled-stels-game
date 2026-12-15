using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital unit's support rooms beside its nurse station or its theatres (HBN 04-01, FGI: a clean and a dirty utility,
    /// never one room): the clean utility is steel shelving of supplies, the linen trolleys, the louvred cupboards, a fridge
    /// and a supply cart — the sterile store of a theatre suite; the dirty utility is the sluice — the steel sink, the soiled
    /// linen trolleys, the bins, the cleaner's cart. Only their own pieces: no desk, no chair, no sofa.
    /// </summary>
    internal sealed class UtilityRoomFurnishing : RoomFurnishing
    {
        public UtilityRoomFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll) => room.Type == RoomType.CleanUtility ? CleanWall(s, roll) : DirtyWall(s, roll);

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            // a trolley parked in the middle: linen in the clean room, the soiled linen in the sluice
            s.Add(PropKind.LinenCart, s.P(0, 0), roll < 0.5 ? s.Face : s.AlongU);
        }

        float CleanWall(GroupSpot s, int roll)
        {
            if (roll < 34)
            {
                // steel shelving of boxed supplies: now and then a thing on a shelf from the start
                float w = s.Single(PropKind.PharmacySteelShelf, PropFootprints.FootprintOf(PropKind.PharmacySteelShelf).width + 0.05f);
                if (Chance(0.5)) s.Item(s.P(R(-0.3f, 0.3f), PropFootprints.BackOf(PropKind.PharmacySteelShelf), 1.1f));
                return w;
            }
            if (roll < 50) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            if (roll < 64) return s.Single(PropKind.LinenCart, 0.75f);
            if (roll < 76)
            {
                float w = s.Single(PropKind.SupplyCart, PropFootprints.FootprintOf(PropKind.SupplyCart).width + 0.05f);
                s.Item(s.P(R(-0.12f, 0.12f), PropFootprints.BackOf(PropKind.SupplyCart), ClinicRooms.SupplyCartShelf));
                return w;
            }
            if (roll < 86) { s.Single(PropKind.MedicineCabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.MedicineCabinet), 1.65f)); return 0.95f; }
            if (roll < 94) return s.Single(PropKind.MedFridge, 0.75f);
            return s.Single(PropKind.Wheelchair, 0.75f);
        }

        float DirtyWall(GroupSpot s, int roll)
        {
            if (roll < 30) return s.Single(PropKind.ScrubSink, 1.6f);
            if (roll < 50) return s.Single(PropKind.LinenCart, 0.75f);
            if (roll < 64) return s.Single(PropKind.RecyclingBins, PropFootprints.FootprintOf(PropKind.RecyclingBins).width + 0.05f);
            if (roll < 74) return s.Single(PropKind.JanitorCart, 1.0f);
            if (roll < 84) return s.Single(PropKind.SanitaryBin, 0.5f);
            if (roll < 92) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            return s.Single(PropKind.Wheelchair, 0.75f);
        }
    }
}
