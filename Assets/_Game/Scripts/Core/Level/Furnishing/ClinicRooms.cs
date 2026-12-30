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
        /// <summary>
        /// What a morgue is (pure): by the house's seed alone (a hospital has one morgue; its room's id moves with every
        /// change of the plan), a stream of its own — one in three each.
        /// </summary>
        public static MorgueLayout MorgueLayoutOf(int seed) => (MorgueLayout)new System.Random(LevelRandom.Mix(seed, Salt.Morgue, 0)).Next(3);

        /// <summary>A ward no bigger than this may be a private room, one smaller than <see cref="OpenWardArea"/> is never an open ward, m².</summary>
        public const float PrivateWardArea = 48f, OpenWardArea = 34f;
        /// <summary>An open ward has a bed for every so many m².</summary>
        public const float WardAreaPerBed = 10f;
        /// <summary>A bed bay's length along the wall: the wall unit's (its ends meet the next bay's), metres.</summary>
        public const float WardBay = 2.4f;
        /// <summary>How far a television may hang from the foot of the bed it is before, metres.</summary>
        public const float WardTvNear = 1.2f, WardTvFar = 6f;

        /// <summary>
        /// What a general hospital's ward is (pure): by the house's seed and the room, a stream of its own. Half the smaller
        /// rooms of a hospital that puts its doctors' names on plates are private, one in ten of any other's; a long-stay
        /// hospital's are open wards, elsewhere two bigger rooms in three.
        /// </summary>
        public static WardLayout WardLayoutOf(int seed, int room, float area)
        {
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.WardLayout, room)).Next(30);
            bool big = area >= OpenWardArea;
            if (HospitalProfile.Of(seed).Character == HospitalCharacter.LongStay) return big ? WardLayout.Open : WardLayout.Shared;
            if (area <= PrivateWardArea && roll < (HospitalNames.StyleOf(seed) == NameStyle.Plate ? 15 : 3)) return WardLayout.Private;
            return big && roll % 3 != 0 ? WardLayout.Open : WardLayout.Shared;
        }

        /// <summary>How many beds a ward of a kind should have (pure); its walls may take fewer.</summary>
        public static int WardBeds(WardLayout kind, float area) => kind switch
        {
            WardLayout.Private => 1,
            WardLayout.Shared => area < 22f ? 1 : area < 40f ? 2 : 3,
            _ => Mathf.Clamp(Mathf.FloorToInt(area / WardAreaPerBed), 3, 6),
        };

        /// <summary>What a hospital's lab is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static LabLayout LabLayoutOf(int seed, int room) => (LabLayout)new System.Random(LevelRandom.Mix(seed, Salt.ClinicLab, room)).Next(3);

        /// <summary>
        /// What a pharmacy is (pure): by the house's seed alone (a hospital has one pharmacy; its room's id moves with every
        /// change of the plan), a stream of its own — one in three each.
        /// </summary>
        public static PharmacyLayout PharmacyLayoutOf(int seed) => (PharmacyLayout)new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, 0)).Next(3);

        /// <summary>A dispensary is the wooden one (bowed counter, shelves over a wooden base: half of them), from the same stream.</summary>
        public static bool PharmacyWood(int seed)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, 0));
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
        /// A general hospital's imaging room holds a CT scanner (pure; else the X-ray table and tube stand): by the house's seed
        /// and the room, a stream of its own — plain radiography is most of a department's rooms, the scanner a big room's
        /// now and then.
        /// </summary>
        public static bool ScannerOf(int seed, PlanRoom room) => room.Area >= 40f && new System.Random(LevelRandom.Mix(seed, Salt.Scanner, room.Id)).Next(100) < 40;

        /// <summary>From this area a treatment room may be an infusion room (a row of recliners needs the wall).</summary>
        internal const float InfusionArea = 22f;
        /// <summary>From this area an infusion room has a second row of recliners on another wall.</summary>
        internal const float InfusionSecondRow = 34f;

        /// <summary>
        /// What a general hospital's treatment room is (pure): by the house's seed and the room, a stream of its own — four in
        /// ten examination rooms, three procedure rooms, three infusion rooms; a small room is never the infusion room, the
        /// emergency department's are procedure rooms most of all (a room with a post is what its post needs:
        /// <see cref="HospitalPosts"/>).
        /// </summary>
        public static TreatmentKind TreatmentKindOf(int seed, PlanRoom room)
        {
            if (room.Post != RoomPost.None) return HospitalPosts.KindOf(room.Post);
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Treatment, room.Id)).Next(10);
            if (room.Unit == HospitalUnit.Emergency) return roll < 7 ? TreatmentKind.Procedure : TreatmentKind.Examination;
            if (room.Area < InfusionArea) return roll < 6 ? TreatmentKind.Examination : TreatmentKind.Procedure;
            return roll < 4 ? TreatmentKind.Examination : roll < 7 ? TreatmentKind.Procedure : TreatmentKind.Infusion;
        }

        /// <summary>
        /// What a hospital's lounge is (pure): a ward's is its day room, the services' the staff room; any other by the
        /// house's seed and the room, a stream of its own — half staff rooms, half relatives' rooms.
        /// </summary>
        public static ClinicLounge LoungeOf(int seed, PlanRoom room) => room.Unit switch
        {
            HospitalUnit.Ward => ClinicLounge.DayRoom,
            HospitalUnit.Services => ClinicLounge.StaffRoom,
            _ => new System.Random(LevelRandom.Mix(seed, Salt.ClinicLounge, room.Id)).Next(2) == 0 ? ClinicLounge.StaffRoom : ClinicLounge.Relatives,
        };

        /// <summary>What a records archive is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static ArchiveLayout ArchiveLayoutOf(int seed, int room) => (ArchiveLayout)new System.Random(LevelRandom.Mix(seed, Salt.Archive, room)).Next(3);

        /// <summary>Out of <see cref="SpecialtyRolls"/>: the general hospitals, then the dental clinics; the rest are eye clinics.</summary>
        const int SpecialtyRolls = 4, GeneralRolls = 2, DentalRolls = 1;

        /// <summary>
        /// What a hospital is (pure): by the house's seed, a stream of its own — half of them general hospitals, a quarter
        /// dental clinics, a quarter eye clinics. Only a hospital's rooms read it (<see cref="FurnishWorker.Specialty"/>).
        /// </summary>
        public static HospitalSpecialty SpecialtyOf(int seed)
        {
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Specialty, 0)).Next(SpecialtyRolls);
            return roll < GeneralRolls ? HospitalSpecialty.General : roll < GeneralRolls + DentalRolls ? HospitalSpecialty.Dental : HospitalSpecialty.Eye;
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

        /// <summary>An archive's ranges (<see cref="AnchorOption.ArchiveRows"/>): how many side by side and how many units long, biggest first (six at most: then <see cref="AnchorOption.CompactBank"/>).</summary>
        internal static readonly (int rows, int units)[] ArchiveRowShapes = { (3, 3), (2, 3), (3, 2), (2, 2), (1, 3), (1, 2) };
        /// <summary>Between the middles of two ranges: a double-sided chart range (0.75 m) or two box units back to back (0.9 m), an aisle of 1.1 m.</summary>
        internal const float ChartRowStep = 1.85f, BoxRowStep = 2.0f;
        /// <summary>The compact store's open aisle between two carriages, metres (the bank's carriages otherwise touch).</summary>
        internal const float CompactAisle = 0.9f;
        /// <summary>Heights of the archive pieces' clear tops and shelves (hospital_archive_*.py): where loot lies, metres.</summary>
        internal const float ChartShelfTop = 2.1f, FilmRackTop = 1.5f, MicroficheDeskTop = 0.74f, SortingTableTop = 0.9f;
        internal const float FileTrolleyShelf = 0.218f;
        // where loot lies clear on the archive pieces (hospital_archive_*.py), along the model's x in Unity (a wall piece's
        // x is the wall's u; a range unit's x points out of its back side): the box shelving's top deck (a flat box at its
        // −x end), the chart trolley's bottom shelf (a stack of charts at its +x end), the microfiche desk (the reader at
        // its −x half), the sorting table (piles at its +x end)
        internal const float ArchiveShelfTop = 2.098f;
        internal static readonly Vector2 ArchiveShelfLoot = new(-0.12f, 0.5f), FileTrolleyLoot = new(-0.3f, -0.02f), MicroficheLoot = new(0.06f, 0.27f), SortingLoot = new(-0.38f, 0.12f);

        /// <summary>
        /// Where loot lies clear on the specialists' pieces (hospital_doctors_b/c.py), from the piece's middle (x along the wall,
        /// y toward its front), and the height: the ENT unit's worktop, the changing table's pad, the plaster trolley's top tray.
        /// </summary>
        internal static readonly Vector2 EntUnitLoot = new(-0.23f, 0.04f), BabyScaleLoot = new(0.24f, 0f), PlasterTrolleyLoot = new(-0.17f, 0.07f);
        internal const float EntUnitTop = 0.865f, BabyScaleTop = 0.915f, PlasterTrolleyTop = 0.885f;

        /// <summary>A treatment room this big and up holds two dental chairs (either side of their partition), m².</summary>
        internal const float DentalPairArea = 22f;
        /// <summary>Between a dental chair's headrest and the wall: the dentist's place, at the patient's head, metres.</summary>
        internal const float DentalHeadroom = 0.85f;
        /// <summary>Between the middles of the two chairs of a pair, metres (each chair's assistant works between them).</summary>
        internal const float DentalPairStep = 2.5f;
        /// <summary>Heights of the dental pieces' clear tops (hospital_dental_*.py): where loot lies, metres.</summary>
        internal const float DentalCounterTop = 0.9f, DentalCartTop = 0.79f, DentalReceptionLedge = 1.1f, AquariumTop = 1.4f;

        /// <summary>
        /// The refraction lane: the exam unit's back this far from its wall (the doctor passes behind the chair to the stand);
        /// the patient's eyes this far in front of the unit's middle; the shortest lane to the chart a room needs (a real
        /// lane is 3 m and more, with the chart calibrated for it) and the longest, metres.
        /// </summary>
        internal const float EyeUnitBack = 0.35f, EyeFromMiddle = 0.1f, EyeLaneMin = 2.8f, EyeLaneMax = 7f;
        /// <summary>The exam chair's middle line across the unit (hospital_eye_exam.py: the chair at +x, the stand at −x), metres.</summary>
        internal const float EyeChairX = 0.35f;
        /// <summary>
        /// Heights of the eye clinic pieces' clear tops (hospital_eye_*.py) and where loot lies clear on them, from the piece's
        /// middle (x along its width in Unity, y toward its front), metres.
        /// </summary>
        internal const float EyeTableTop = 0.75f, SlitLampTableTop = 0.8f, TrialLensTop = 0.85f, OpticalDeskTop = 1.05f, FittingTableTop = 0.74f, FrameWallTop = 0.8f;
        internal static readonly Vector2 EyeTableLoot = new(-0.3f, -0.1f), ExamUnitLoot = new(-0.6f, 0.32f), TrialLensLoot = new(-0.245f, 0.08f), OpticalDeskLoot = new(-0.22f, 0.22f), FittingLoot = new(0.06f, 0f);
        internal const float FrameWallLoot = 0f;
        /// <summary>Which side of the unit the doctor's stool stands (the side away from the instrument stand, in the frame's u).</summary>
        internal const float EyeStoolSide = 1f;

        /// <summary>
        /// The clinics' labs (hospital_dental_lab.py, hospital_eye_lab.py): the worktops' heights and a clear spot on each for
        /// loot, from the piece's middle (x along its width in Unity, y toward its front), metres.
        /// </summary>
        internal const float DentalLabBenchTop = 0.9f, PlasterUnitTop = 0.9f, GlazingBenchTop = 0.9f;
        internal static readonly Vector2 DentalLabBenchLoot = new(0f, 0.17f), PlasterUnitLoot = new(0.09f, 0.13f), GlazingBenchLoot = new(0.19f, 0.185f);
        /// <summary>A dental clinic's imaging room this big and up holds the cone-beam CT beside the panoramic X-ray, m².</summary>
        internal const float CbctArea = 25f;
        /// <summary>An instrument table stands this far from its wall: the operator's stool between them, metres.</summary>
        internal const float OperatorGap = 0.8f;
        /// <summary>The eye clinic's diagnostic tables (hospital_eye_diagnostics.py): the tops and a clear spot on each for loot (as above), metres.</summary>
        internal const float DiagnosticTableTop = 0.75f; // (the perimeter's top is taken by its plinth and button: nothing lies on it)
        internal static readonly Vector2 OctLoot = new(-0.32f, 0.1f), FundusLoot = new(-0.32f, 0f);
        /// <summary>The recovery room's recliners (hospital_day_surgery.py): the gap between two, the side tray's top and its spot from the recliner's middle, metres.</summary>
        internal const float ReclinerGap = 0.3f, ReclinerTrayTop = 0.842f; // (the tray's floor inside its lip)
        internal static readonly Vector2 ReclinerTrayLoot = new(-0.31f, 0.04f);
        /// <summary>The ophthalmic microscope beside the theatre table's head: along the table from its head and out from its side (its base's middle), metres.</summary>
        internal const float MicroscopeAlong = 0.3f, MicroscopeOut = -0.06f; // (the base 0.11–0.81 m behind the model's middle clears the table's side by 0.05; the head comes over the table's middle line)

        /// <summary>How often a clinic lab's wall bench has a wall cupboard over it (<see cref="SpecialtyLabFurnishing"/>).</summary>
        internal const float BenchCupboardChance = 0.6f;
        /// <summary>The most tall cupboards a clinic lab's walls take (<see cref="SpecialtyLabFurnishing"/>).</summary>
        internal const int LabCupboards = 2;
        /// <summary>Under this floor area, m², a clinic lab's bench island keeps a small room's way round it (<see cref="IslandPlacer"/>).</summary>
        internal const float BenchIslandSnug = 50f;
        internal const float LabIslandAisle = 1.0f; // (the walkway round the lab island: a robot is 0.8 m wide — the full aisle kept it out of labs under 7 m)
    }
}
