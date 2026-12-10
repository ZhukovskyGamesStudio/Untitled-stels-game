using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// A hospital's intensive care by its layout (<see cref="IcuLayout"/>): its beds a bay at a time with their kit, the
    /// counter with its sink, the nurse's computer on wheels or her station among the beds, linen cupboards — and round the
    /// beds only the unit's own pieces (user, 2026-12-10: office desks, armchairs and a night table made it a generic room).
    /// </summary>
    internal sealed class IntensiveCareFurnishing : RoomFurnishing
    {
        public IntensiveCareFurnishing(FurnishSite site) : base(site) { }

        internal override float Wall(PlanRoom room, GroupSpot s, int roll)
        {
            // round the beds, only the unit's own (user, 2026-12-10: a server-room cart, a tool-chest-like drawer cart and
            // a red-cross cabinet read as a generic room): the red resuscitation cart, the wire supply cart, linen
            // cupboards, the medicine fridge, the computer on wheels, a spare pump pole; the hand gel by the door
            if (roll < 22) return s.Single(PropKind.IcuCrashCart, PropFootprints.FootprintOf(PropKind.IcuCrashCart).width + 0.1f);
            if (roll < 42)
            {
                float w = s.Single(PropKind.SupplyCart, PropFootprints.FootprintOf(PropKind.SupplyCart).width + 0.05f);
                s.Item(s.P(R(-0.12f, 0.12f), PropFootprints.BackOf(PropKind.SupplyCart), ClinicRooms.SupplyCartShelf));
                return w;
            }
            if (roll < 56) return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.02f);
            if (roll < 68) return s.Single(PropKind.MedFridge, 0.75f);
            if (roll < 80) return ChartingCart(s);
            if (roll < 90) return s.Single(PropKind.InfusionPole, 0.7f);
            return s.Hung(PropKind.HandSanitizer, 0.3f);
        }

        internal override float Anchor(PlanRoom room, GroupSpot s, int option)
        {
            float bedN = PropFootprints.BackOf(PropKind.IcuBed) + ClinicRooms.IcuBedOut;
            switch (option)
            {
                // the beds one bay at a time (as many as the walls take: a row of them needed one long clear wall, and the
                // door and the windows broke most): the single room's bed with its kit; an open bay's bed in its curtain,
                // with a ventilator or a dialysis machine; a glass cubicle — the bed between two partitions out from the wall
                case AnchorOption.IcuBay:
                    BedKit(s, 0f, bedN, true);
                    return ClinicRooms.IcuBayWidth;
                case AnchorOption.IcuBayVent:
                case AnchorOption.IcuBayPlain:
                    BedKit(s, 0f, bedN, option == AnchorOption.IcuBayVent);
                    s.Add(PropKind.BedCurtain, s.P(-0.05f, bedN + 0.05f), s.Face, solid: false);
                    return ClinicRooms.IcuBayWidth + ClinicRooms.IcuBayGap;
                case AnchorOption.IcuCubicle:
                {
                    float half = PropFootprints.FootprintOf(PropKind.GlassPartition).width / 2f;
                    foreach (float side in new[] { -1f, 1f })
                        s.Add(PropKind.GlassPartition, s.P(side * ClinicRooms.IcuCubicleWidth / 2f, WallGap + half), s.Face + 90f);
                    BedKit(s, 0f, bedN, true);
                    return ClinicRooms.IcuCubicleWidth + PropFootprints.FootprintOf(PropKind.GlassPartition).height + 0.05f;
                }
                case AnchorOption.IcuCounter:
                    // (loot on the top beside the sink: hospital_icu_fit.py, its left half seen from the room)
                    s.Single(PropKind.IcuWallCounter, 0f);
                    s.Item(s.P(R(0.15f, 1.0f), PropFootprints.BackOf(PropKind.IcuWallCounter) + 0.05f, ClinicRooms.IcuCounterTop));
                    return PropFootprints.FootprintOf(PropKind.IcuWallCounter).width + 0.05f;
                // the nurse's computer on wheels parked at the wall, something on its worksurface (an office-like desk read as a
                // generic room — user, 2026-12-10; the bays' nurse station keeps the advanced PCs)
                case AnchorOption.IcuDesk:
                    return ChartingCart(s);
                case AnchorOption.IcuCupboards:
                    return s.Single(PropKind.LouvredCupboard, PropFootprints.FootprintOf(PropKind.LouvredCupboard).width + 0.05f);
            }
            return 0f;
        }

        internal override void Island(PlanRoom room, GroupSpot s, double roll)
        {
            if (IcuStation)
            {
                // the nurse station among the beds: two workstations back to back, a tall stool before each, the
                // crash cart at one end (their screens look over the bays)
                var pc = PropFootprints.FootprintOf(PropKind.AdvancedPc);
                float d = pc.height / 2f + 0.01f, seat = d + pc.height / 2f + 0.8f;
                s.Add(PropKind.AdvancedPc, s.P(0, -d), s.Back);
                s.Add(PropKind.AdvancedPc, s.P(0, d), s.Face);
                s.Add(PropKind.TallStool, s.P(R(-0.2f, 0.2f), -seat), s.Face + R(-30f, 30f));
                s.Add(PropKind.TallStool, s.P(R(-0.2f, 0.2f), seat), s.Back + R(-30f, 30f));
                if (!BareIsland && Chance(0.6)) // (the unit's red resuscitation cart parked at the station's end)
                    s.Add(PropKind.IcuCrashCart, s.P(pc.xMax + PropFootprints.FootprintOf(PropKind.IcuCrashCart).height / 2f + 0.15f, 0), s.AlongU);
                if (Chance(0.6)) s.Item(s.P(ClinicRooms.AdvancedPcLoot.x, d + ClinicRooms.AdvancedPcLoot.y, ClinicRooms.AdvancedPcTop));
                return;
            }
            // (no wall took the bed: it stands free, its pole and ventilator beside it — the headwall and the boom need a wall)
            s.Add(PropKind.IcuBed, s.P(0, 0), s.Face);
            float side = PropFootprints.FootprintOf(PropKind.IcuBed).xMax + 0.08f;
            s.Add(PropKind.InfusionPole, s.P(-side - PropFootprints.FootprintOf(PropKind.InfusionPole).xMax, -0.35f), s.Face);
            if (!BareIsland) s.Add(PropKind.Ventilator, s.P(side + PropFootprints.FootprintOf(PropKind.Ventilator).xMax, -0.45f), s.AgainstU);
        }

        /// <summary>The nurse's computer on wheels against a wall, something on its worksurface now and then; its width.</summary>
        float ChartingCart(GroupSpot s)
        {
            s.Add(PropKind.ChartingCart, s.P(0, PropFootprints.BackOf(PropKind.ChartingCart)), s.Face);
            if (Chance(0.7)) s.Item(s.P(R(-0.15f, 0.15f), PropFootprints.BackOf(PropKind.ChartingCart) + 0.02f, ClinicRooms.ChartingCartTop));
            return PropFootprints.FootprintOf(PropKind.ChartingCart).width + 0.1f;
        }

        /// <summary>
        /// An intensive care bed at (u, n) of a group, head to the wall, with its kit: the headwall over it, the ceiling boom
        /// with its monitors at its head, the pump pole on one side and the ventilator (or the dialysis machine) on the other,
        /// the over-bed table by its foot half.
        /// </summary>
        void BedKit(GroupSpot s, float u, float n, bool ventilator)
        {
            s.Add(PropKind.IcuBed, s.P(u, n), s.Face);
            s.Add(PropKind.BedHeadwall, s.P(u, PropFootprints.BackOf(PropKind.BedHeadwall)), s.Face, solid: false);
            s.Add(PropKind.IcuBoom, s.P(u + ClinicRooms.IcuBoomSide, PropFootprints.BackOf(PropKind.IcuBoom)), s.Face, solid: false); // (its mount on the wall, the arm out over the bed's head)
            float side = PropFootprints.FootprintOf(PropKind.IcuBed).xMax + 0.08f;
            s.Add(PropKind.InfusionPole, s.P(u - side - PropFootprints.FootprintOf(PropKind.InfusionPole).xMax, n - 0.35f), s.Face + R(-20f, 20f));
            if (ventilator) s.Add(PropKind.Ventilator, s.P(u + side + PropFootprints.FootprintOf(PropKind.Ventilator).xMax, n - 0.45f), s.AgainstU + R(-15f, 15f)); // (its screen to the bed)
            else s.Add(PropKind.CrrtMachine, s.P(u + side + PropFootprints.FootprintOf(PropKind.CrrtMachine).yMax, n - 0.45f), s.AgainstU + R(-15f, 15f)); // (the dialysis machine, its pumps to the bed: a night table read as a bedroom)
            // the over-bed table parked by the foot half on the machine's side, its long side along the bed
            if (Chance(0.7)) s.Add(PropKind.OverbedTable, s.P(u + side + PropFootprints.FootprintOf(PropKind.OverbedTable).yMax + 0.02f, n + 0.6f), s.AgainstU + R(-8f, 8f));
            if (Chance(0.4)) s.Item(s.P(u + R(-0.25f, 0.25f), n + 0.25f, ClinicRooms.IcuMattressTop)); // (on the sheet, below the raised backrest)
        }
    }
}
