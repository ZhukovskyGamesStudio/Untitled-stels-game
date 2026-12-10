using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The hospital's own rooms under the office's room types. A hospital shares the types (an office, a lab) with the
    /// other houses, but not their furniture: its lab is a clinical one (benches with a microscope and a centrifuge, the
    /// sample fridge, a steel sink), its offices are the doctors' and the staff's (<see cref="Practice"/>). The groups
    /// themselves stand in the furnisher's tables, as cases <c>when Clinic</c> before the office's. No office desk with its
    /// PC stands in a hospital: a room's computer is the workstation on wheels (<see cref="PropKind.MedWorkstation"/>),
    /// one a room, as the doctor's desk is. Here: what each morgue, lab and office is, and the measures of their benches.
    /// </summary>
    public static class ClinicRooms
    {
        /// <summary>What a morgue is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static MorgueLayout MorgueLayoutOf(int seed, int room) => (MorgueLayout)new System.Random(LevelRandom.Mix(seed, Salt.Morgue, room)).Next(3);

        /// <summary>What a hospital's lab is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static LabLayout LabLayoutOf(int seed, int room) => (LabLayout)new System.Random(LevelRandom.Mix(seed, Salt.ClinicLab, room)).Next(3);

        /// <summary>What a pharmacy is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static PharmacyLayout PharmacyLayoutOf(int seed, int room) => (PharmacyLayout)new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, room)).Next(3);

        /// <summary>A dispensary is the wooden one (bowed counter, shelves over a wooden base: half of them), from the same stream.</summary>
        public static bool PharmacyWood(int seed, int room)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, room));
            rng.Next(3);
            return rng.Next(2) == 0;
        }

        /// <summary>
        /// What an intensive care is (pure): a room under 36 m² or under 4.4 m across holds one bed (the single room); a
        /// bigger one is an open bay or, 5 m across and 7 m long at least (3 m bays and the aisle before them), the glass
        /// cubicles — half and half by the house's seed and the room, a stream of its own. Which of them a hospital has is the
        /// planner's choice of room (BlockRoomTypes: one in three a small room for the single).
        /// </summary>
        public static IcuLayout IcuLayoutOf(int seed, PlanRoom room)
        {
            var b = room.Bounds;
            float across = Mathf.Min(b.width, b.height), along = Mathf.Max(b.width, b.height);
            if (room.Area < 36f || across < 4.4f) return IcuLayout.Single;
            bool cubicles = across >= 5f && along >= 7f;
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Icu, room.Id)).Next(2);
            return cubicles && roll == 0 ? IcuLayout.Cubicles : IcuLayout.OpenBay;
        }

        /// <summary>
        /// What a hospital's office is (pure): by the house's seed and the room, a stream of its own — six in ten
        /// consulting rooms, two the records, two on call, so a floor of offices is not one room repeated.
        /// </summary>
        public static Practice PracticeOf(int seed, int room)
        {
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Practice, room)).Next(10);
            return roll < 6 ? Practice.Consulting : roll < 8 ? Practice.Records : Practice.OnCall;
        }

        /// <summary>Between the middles of the autopsy suite's tables, side by side: a table's 0.8 m and a walk of 1.3 m (the lamps over them, 2.04 m across, clear each other).</summary>
        internal const float MorgueTableStep = 2.1f;

        /// <summary>The lab island (hospital_lab.py): a stool's middle from the island's, its worktop's height and a free strip on it for loot (each long side), metres.</summary>
        internal const float LabIslandStool = 0.98f, LabIslandTop = 0.925f, LabIslandLoot = 0.45f;

        /// <summary>A lab's rows (<see cref="AnchorOption.LabRows"/>): how many rows side by side and how many bench modules in each, biggest first (five at most: option 10 is <see cref="AnchorOption.Signature"/>). Every lab kind gets them.</summary>
        internal static readonly (int rows, int modules)[] LabRowShapes = { (3, 2), (2, 2), (1, 3), (1, 2), (2, 1) }; // (a longer row before two stubs: the stubs left the middle bare; one module alone is the islands pass)

        /// <summary>Between the middles of two rows of lab benches: a bench's 1.5 m, a stool each side, a walk of 0.85 m between the stools.</summary>
        internal const float LabRowStep = 3.2f;

        /// <summary>The stock room's rows (<see cref="AnchorOption.StockRows"/>): how many rows of steel shelving side by side and how many units long, biggest first (six at most: option 10 is <see cref="AnchorOption.Signature"/>).</summary>
        internal static readonly (int rows, int units)[] StockRowShapes = { (3, 3), (2, 3), (3, 2), (2, 2), (1, 3), (1, 2) };

        /// <summary>Between the middles of two rows of steel shelving: a row is two units back to back (1 m), an aisle of 1.2 m.</summary>
        internal const float StockRowStep = 2.2f;

        /// <summary>The automated pharmacy's shelf islands side by side: an island's 0.9 m and an aisle of 1.3 m.</summary>
        internal const float GondolaStep = 2.2f;

        /// <summary>The staff's aisle between the pharmacy's wall shelving and the back of its counter, metres.</summary>
        internal const float CounterAisle = 1.0f;

        /// <summary>Heights of the pharmacy pieces' clear tops (hospital_pharmacy.py): where loot lies on them, metres.</summary>
        internal const float PharmacyCounterTop = 0.955f, PharmacyTableTop = 0.925f, GondolaTop = 1.505f;
        // the wood shelving unit's waist-high ledge (hospital_pharmacy.py): its free strip is 0.08..0.24 m before the unit's middle
        internal const float WoodShelfTop = 0.925f, WoodShelfLedge = 0.16f;

        /// <summary>
        /// The intensive care's bed (hospital_icu.py): pulled this far from the wall (the nurses reach its head); a bay with
        /// its kit this wide; the open bay's beds this far apart (a bed's metre, the ventilator and the next bed's pump pole
        /// between them); a glass cubicle this wide.
        /// </summary>
        internal const float IcuBedOut = 0.3f, IcuBayWidth = 2.4f, IcuBayGap = 0.2f, IcuCubicleWidth = 3.2f, IcuAreaPerBed = 12f;

        /// <summary>Where the boom's mount is from the bed's middle, across (hospital_icu.py), and the bed's mattress top for loot.</summary>
        internal const float IcuBoomSide = 0.75f, IcuMattressTop = 0.635f;

        /// <summary>The nurse's workstation (hospital_icu_fit.py): its desktop's height and a clear spot on it for loot (u, from its middle toward the front).</summary>
        internal const float AdvancedPcTop = 0.905f;
        internal static readonly Vector2 AdvancedPcLoot = new(0.57f, 0.19f);
        internal const float IcuCounterTop = 0.925f;
        /// <summary>The charting cart's worksurface, for loot (hospital_icu_bedside.py).</summary>
        internal const float ChartingCartTop = 1.0f;
        /// <summary>The supply cart's middle shelf, kept clear for loot (hospital_icu_carts.py).</summary>
        internal const float SupplyCartShelf = 0.96f;

        /// <summary>
        /// The hospital's advanced PC against a wall: the nurse's workstation (screens on a pole), its tall stool before it,
        /// something on the desk (nurse stations, imaging, clinic labs); the width it takes.
        /// </summary>
        internal static float AdvancedDesk(GroupSpot s, System.Random rng)
        {
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            s.Add(PropKind.AdvancedPc, s.P(0, PropFootprints.BackOf(PropKind.AdvancedPc)), s.Face);
            s.Add(PropKind.TallStool, s.P(R(-0.2f, 0.2f), PropFootprints.BackOf(PropKind.AdvancedPc) + PropFootprints.FootprintOf(PropKind.AdvancedPc).height / 2f + 0.8f) /* (pushed back: clear of the drawers' pull) */, s.Back + R(-30f, 30f));
            if (rng.NextDouble() < 0.6) s.Item(s.P(AdvancedPcLoot.x, PropFootprints.BackOf(PropKind.AdvancedPc) + AdvancedPcLoot.y, AdvancedPcTop));
            return PropFootprints.FootprintOf(PropKind.AdvancedPc).width + 0.1f;
        }

        internal const float LabIslandAisle = 1.0f; // (the walkway round the lab island: a robot is 0.8 m wide — the full aisle kept it out of labs under 7 m)
    }
}
