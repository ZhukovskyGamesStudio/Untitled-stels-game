using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A dental or eye clinic's imaging room (<see cref="HospitalSpecialty"/>): no CT or X-ray table but the clinic's own —
    /// the dental clinic's panoramic X-ray against a wall and, in a bigger room, the seated cone-beam CT; the eye clinic's
    /// diagnostics, each machine on its instrument table out from a wall with the operator's stool behind it and the
    /// patient's before it (the OCT, the fundus camera, the perimeter). The middle stays open.
    /// </summary>
    internal sealed class SpecialtyImagingFurnishing : RoomFurnishing
    {
        public SpecialtyImagingFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            // the operator's computer, a cupboard, a chair for the one waiting, a wheelchair, the hand gel
            if (roll < 20) return roll < 12 ? ClinicRooms.AdvancedDesk(s, Rng) : s.Single(PropKind.MedWorkstation, 0.85f);
            if (Eye && roll < 34 && !Inside.Has(room, PropKind.EyeInstrumentTable)) return InstrumentTable(s, PropKind.EyeInstrumentTable);
            if (roll < 50) { s.Single(PropKind.Cabinet, 0.95f); s.Item(s.P(0, PropFootprints.BackOf(PropKind.Cabinet), CabinetTop)); return 0.95f; }
            if (roll < 66 && !Inside.Has(room, PropKind.GuestChair)) return s.Row(PropKind.GuestChair, 2, 0.65f); // (two for whoever waits: the waiting room is outside)
            if (roll < 66) return s.Single(PropKind.Plant, 0.75f);
            if (roll < 78) return s.Single(PropKind.Wheelchair, 0.75f);
            if (roll < 88) return s.Hung(PropKind.HandSanitizer, 0.3f);
            return s.Single(PropKind.Plant, 0.75f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            if (Eye) // (the eye options share their numbers with the dental ones)
                return option switch
                {
                    AnchorOption.EyeOct => InstrumentTable(s, PropKind.OctTable),
                    AnchorOption.EyeFundus => InstrumentTable(s, PropKind.FundusTable),
                    AnchorOption.EyePerimeter => InstrumentTable(s, PropKind.VisualFieldAnalyzer),
                    _ => 0f,
                };
            switch (option)
            {
                case AnchorOption.DentalPanoramic: return s.Single(PropKind.PanoramicXray, PropFootprints.FootprintOf(PropKind.PanoramicXray).width + 0.3f); // (room to step in beside it)
                case AnchorOption.DentalCbct: return s.Single(PropKind.CbctScanner, PropFootprints.FootprintOf(PropKind.CbctScanner).width + 0.2f);
            }
            return 0f;
        }

        /// <summary>
        /// A machine on its instrument table out from the wall: the operator's stool between it and the wall, the patient's
        /// stool before it (none for the auto-refractor's table: its own stool is part of it), something on the table's free end (not the perimeter's).
        /// </summary>
        float InstrumentTable(GroupSpot s, PropKind kind)
        {
            var f = PropFootprints.FootprintOf(kind);
            float n = WallGap + ClinicRooms.OperatorGap - f.yMin;
            s.Add(kind, s.P(0, n), s.Face);
            s.Add(PropKind.OperatorStool, s.P(R(-0.15f, 0.15f), WallGap + ClinicRooms.OperatorGap * 0.5f), s.Face + R(-30f, 30f));
            if (kind != PropKind.EyeInstrumentTable) s.Add(PropKind.OperatorStool, s.P(R(-0.1f, 0.1f), n + f.yMax + 0.3f), s.Back + R(-30f, 30f));
            if (kind != PropKind.VisualFieldAnalyzer && Chance(0.5)) // (the perimeter's top is all plinth)
            {
                var loot = kind switch { PropKind.EyeInstrumentTable => ClinicRooms.EyeTableLoot, PropKind.OctTable => ClinicRooms.OctLoot, _ => ClinicRooms.FundusLoot };
                s.Item(s.P(loot.x, n + loot.y, kind == PropKind.EyeInstrumentTable ? ClinicRooms.EyeTableTop : ClinicRooms.DiagnosticTableTop));
            }
            return f.width + 0.2f;
        }
    }
}
