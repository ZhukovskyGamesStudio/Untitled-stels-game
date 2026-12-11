using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What a hospital's office is: a doctor's consulting room (the desk, a chair for the patient, the couch behind its
    /// screen), the records office (the clerk's desk, files, the copier) or the staff's on-call room (a bed, lockers,
    /// armchairs).
    /// </summary>
    public enum Practice { Consulting, Records, OnCall }

    /// <summary>
    /// What a hospital's morgue is: the autopsy suite (a row of steel tables under their lamps, the counter with its sink),
    /// the cold room (two banks of fridges, a row of trolleys with bodies), or the old mixed morgue (one table, a sheeted
    /// trolley, the X-ray light box on the wall).
    /// </summary>
    public enum MorgueLayout { Suite, Cold, Mixed }

    /// <summary>
    /// What a hospital's lab is: the analysis lab (floor analysers with their racks of tubes, rows of benches), the
    /// chemistry lab (a row of fume hoods, walls of reagent bottles and vials, rows of benches under glassware), or the culture
    /// lab (the biosafety cabinet, sample freezers, microscope benches back to back).
    /// </summary>
    public enum LabLayout { Analysis, Chemistry, Culture }

    /// <summary>
    /// What a hospital's pharmacy is (the user's references, 2026-12-08): the dispensary (a wall of shelving behind a
    /// dispensing counter that faces the room — white and glossy, or a bowed wood-faced counter before shelves over a wooden
    /// base: <see cref="Furnisher.PharmacyWood"/>), the stock room (grey steel shelving on the walls and in rows, a work table
    /// piled with packs), or the automated pharmacy (dispensing machines in a white shelf wall, double-sided shelf islands
    /// in the middle, a service counter). Every one has a dispensing machine whose cabinet opens with a code.
    /// </summary>
    public enum PharmacyLayout { Dispensary, Stock, Automated }

    /// <summary>
    /// What a hospital's intensive care is (the user's references, 2026-12-09): a single room round one powered bed (the
    /// ceiling boom with its monitors over the bed's head, the ventilator and the pump pole beside it, cabinets over a
    /// counter and sink, the patient's recliner), an open bay (powered beds in a row along a wall, each in its curtain with
    /// its pump pole, a ventilator by every other one, the nurse's workstation facing them), or glass cubicles (bays along a
    /// wall between floor-to-ceiling glass partitions, an aisle before them, the nurse's workstation and linen cupboards on
    /// its far side). Which by the room's size and the seed: <see cref="Furnisher.IcuLayoutOf"/>.
    /// </summary>
    public enum IcuLayout { Single, OpenBay, Cubicles }

    /// <summary>
    /// What a hospital's records archive is: the chart room (open steel shelving of colour-coded patient charts on the walls
    /// and in double-sided ranges out from a wall, a chart trolley, the sorting table), the compact store (a bank of mobile
    /// shelving carriages on floor rails, their handwheels to the room, box shelving on the other walls, the microfiche
    /// reader), or the box store (the old basement archive: steel shelving packed with archive boxes on the walls and in
    /// rows, X-ray film racks, kick stools). By the seed: <see cref="Furnisher.ArchiveLayoutOf"/>.
    /// </summary>
    public enum ArchiveLayout { Charts, Compact, Boxes }

    /// <summary>
    /// What a hospital is as a whole (user, 2026-12-11: one specialty a house, so its rooms agree): a general hospital, a
    /// dental clinic (its treatment rooms are dental surgeries, its reception a practice's front desk with a fish tank and a
    /// children's corner), or an eye clinic (not built yet: furnished as a general hospital). By the seed:
    /// <see cref="Furnisher.SpecialtyOf"/>.
    /// </summary>
    public enum HospitalSpecialty { General, Dental, Eye }

    /// <summary>
    /// The hospital's own rooms under the office's room types. A hospital shares the types (an office, a lab) with the
    /// other houses, but not their furniture: its lab is a clinical one (benches with a microscope and a centrifuge, the
    /// sample fridge, a steel sink), its offices are the doctors' and the staff's (<see cref="Practice"/>). The groups
    /// themselves stand in the furnisher's tables, as cases <c>when Clinic</c> before the office's. No office desk with its
    /// PC stands in a hospital: a room's computer is the workstation on wheels (<see cref="PropKind.MedWorkstation"/>),
    /// one a room, as the doctor's desk is.
    /// </summary>
    public sealed partial class Furnisher
    {
        /// <summary>The house is a hospital: its labs and offices take the clinic's furniture.</summary>
        bool Clinic => m_L.PlanKind == HouseKind.Hospital;

        /// <summary>The house is a dental clinic (<see cref="SpecialtyOf"/>): its treatment rooms are dental surgeries, its reception a practice's.</summary>
        bool Dental => Clinic && SpecialtyOf(m_L.Seed) == HospitalSpecialty.Dental;

        /// <summary>Out of <see cref="SpecialtyRolls"/>: the general hospitals, then the dental clinics; the rest are eye clinics.</summary>
        const int SpecialtyRolls = 4, GeneralRolls = 2, DentalRolls = 1;

        /// <summary>
        /// What a hospital is (pure): by the house's seed, a stream of its own — half of them general hospitals, a quarter
        /// dental clinics, a quarter eye clinics. Only a hospital's rooms read it (<see cref="Dental"/>).
        /// </summary>
        public static HospitalSpecialty SpecialtyOf(int seed)
        {
            int roll = new System.Random(LevelRandom.Mix(seed, Salt.Specialty, 0)).Next(SpecialtyRolls);
            return roll < GeneralRolls ? HospitalSpecialty.General : roll < GeneralRolls + DentalRolls ? HospitalSpecialty.Dental : HospitalSpecialty.Eye;
        }

        /// <summary>What the morgue being furnished is (<see cref="MorgueLayoutOf"/>).</summary>
        MorgueLayout m_Morgue;

        /// <summary>How many autopsy tables (the suite) or trolleys (the cold room) the row is being tried with: three, two, one.</summary>
        int m_MorgueTables = 1;

        /// <summary>What a morgue is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static MorgueLayout MorgueLayoutOf(int seed, int room) => (MorgueLayout)new System.Random(LevelRandom.Mix(seed, Salt.Morgue, room)).Next(3);

        /// <summary>What the lab being furnished is (a hospital's; <see cref="LabLayoutOf"/>).</summary>
        LabLayout m_Lab;

        /// <summary>What a hospital's lab is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static LabLayout LabLayoutOf(int seed, int room) => (LabLayout)new System.Random(LevelRandom.Mix(seed, Salt.ClinicLab, room)).Next(3);

        /// <summary>What the pharmacy being furnished is (<see cref="PharmacyLayoutOf"/>), and whether a dispensary is the wooden one.</summary>
        PharmacyLayout m_Pharmacy;
        bool m_PharmacyWood;

        /// <summary>How many shelf islands (the automated pharmacy) or rows of steel shelving (the stock room) are being tried: three, two, one.</summary>
        int m_PharmacyRows = 1;

        /// <summary>What a pharmacy is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static PharmacyLayout PharmacyLayoutOf(int seed, int room) => (PharmacyLayout)new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, room)).Next(3);

        /// <summary>A dispensary is the wooden one (bowed counter, shelves over a wooden base: half of them), from the same stream.</summary>
        public static bool PharmacyWood(int seed, int room)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.Pharmacy, room));
            rng.Next(3);
            return rng.Next(2) == 0;
        }

        /// <summary>What the intensive care being furnished is (<see cref="IcuLayoutOf"/>).</summary>
        IcuLayout m_Icu;

        /// <summary>The intensive care being furnished has its bays: its island is the nurse station (not a free bed).</summary>
        bool m_IcuStation;

        /// <summary>
        /// What an intensive care is (pure): a room under 36 m² or under 4.4 m across holds one bed (the single room); a
        /// bigger one is an open bay or, 5 m across and 7 m long at least (3 m bays and the aisle before them), the glass
        /// cubicles — half and half by the house's seed and the room, a stream of its own. Which of them a hospital has is the
        /// planner's choice of room (PlanGenerator.Blocks: one in three a small room for the single).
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

        /// <summary>What the archive being furnished is (<see cref="ArchiveLayoutOf"/>).</summary>
        ArchiveLayout m_Archive;

        /// <summary>What a records archive is (pure): by the house's seed and the room, a stream of its own — one in three each.</summary>
        public static ArchiveLayout ArchiveLayoutOf(int seed, int room) => (ArchiveLayout)new System.Random(LevelRandom.Mix(seed, Salt.Archive, room)).Next(3);

        /// <summary>A treatment room this big and up holds two dental chairs (either side of their partition), m².</summary>
        const float DentalPairArea = 22f;
        /// <summary>Between a dental chair's headrest and the wall: the dentist's place, at the patient's head, metres.</summary>
        const float DentalHeadroom = 0.85f;
        /// <summary>Between the middles of the two chairs of a pair, metres (each chair's assistant works between them).</summary>
        const float DentalPairStep = 2.5f;
        /// <summary>Heights of the dental pieces' clear tops (hospital_dental_*.py): where loot lies, metres.</summary>
        const float DentalCounterTop = 0.9f, DentalCartTop = 0.79f, DentalReceptionLedge = 1.1f, AquariumTop = 1.4f;

        /// <summary>
        /// A dental clinic's treatment room (<see cref="Dental"/>): its chair first, head to a wall with the dentist's stool
        /// behind and the X-ray arm on the wall beside it — two of them either side of a half-glazed partition in a big room —,
        /// else free in the room, else lying along a wall; then the cabinet run with its sink and sterilizer (the mobile
        /// cabinet by it). The walls take the rest (<see cref="WallGroup"/>).
        /// </summary>
        void DentalSurgery(PlanRoom room)
        {
            bool chair = room.Area >= DentalPairArea && Anchor(room, Option.DentalPair, 1, false, 0.8f);
            chair = chair || Anchor(room, Option.DentalChair, 1, false, 0.8f) || AnchorFree(room) || Anchor(room, Option.DentalAlong, 1, false, 0.7f);
            if (!chair) Anchor(room, Option.DentalBare, 1, false, 0.6f); // (a short wall between doors: the chair without its X-ray arm)
            Anchor(room, Option.DentalCounter, 1, false, 0.8f);
        }

        /// <summary>
        /// One dental chair at <paramref name="u"/> along the wall, head to it (the model's back): the dentist's stool in the
        /// headroom behind, the X-ray arm on the wall to the <paramref name="side"/> (±1; 0: none). Its width along the wall.
        /// </summary>
        float DentalBay(Batch b, Frame f, float u, float side)
        {
            var c = FootprintOf(PropKind.DentalChair);
            b.Add(PropKind.DentalChair, f.P(u, WallGap + DentalHeadroom - c.yMin), f.Face);
            b.Add(PropKind.OperatorStool, f.P(u + R(-0.15f, 0.15f), WallGap + DentalHeadroom * 0.5f), f.Face + R(-40f, 40f));
            if (side == 0f) return c.width;
            var x = FootprintOf(PropKind.XrayArm);
            b.Add(PropKind.XrayArm, f.P(u + side * (c.width / 2f + x.width / 2f), BackOf(PropKind.XrayArm)), f.Face, solid: false);
            return c.width + x.width;
        }

        /// <summary>What the office being furnished is (a hospital's; <see cref="PracticeOf"/>).</summary>
        Practice m_Practice;

        /// <summary>The pieces a consulting room and an on-call room are known by (instead of the office's desks).</summary>
        static readonly PropKind[] ConsultingSignatures = { PropKind.DoctorDesk }, OnCallSignatures = { PropKind.Daybed },
            RecordsSignatures = { PropKind.MedWorkstation, PropKind.FilingCabinet }, DentalSignatures = { PropKind.DentalChair };

        /// <summary>
        /// The pieces that make this room what it is (pure; null: its type has none): <see cref="Signatures"/> by its type,
        /// in a hospital's office by its practice.
        /// </summary>
        public static PropKind[] SignaturesOf(LevelLayout l, PlanRoom room)
        {
            if (!Signatures.TryGetValue(room.Type, out var kinds)) return null;
            if (l.PlanKind == HouseKind.Hospital && room.Type == RoomType.Infirmary && SpecialtyOf(l.Seed) == HospitalSpecialty.Dental) return DentalSignatures;
            if (l.PlanKind != HouseKind.Hospital || room.Type != RoomType.Office) return kinds;
            return PracticeOf(l.Seed, room.Id) switch { Practice.Consulting => ConsultingSignatures, Practice.OnCall => OnCallSignatures, _ => RecordsSignatures };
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
    }
}
