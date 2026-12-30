using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The options of <see cref="RoomFurnishing.Anchor"/> by name: the one contract between the callers of <see cref="Anchor(PlanRoom, int, int, bool, float)"/>
    /// and its cases. Per room type, a run of options from the biggest to ever smaller ones; a room with several groups
    /// (a restroom's stalls, basins, urinals; a charging room's docks and generator) has a run for each.
    /// </summary>
    internal static class AnchorOption
    {
        /// <summary>Any themed room's own piece: the biggest, then smaller ones (<see cref="Count"/> of them).</summary>
        public const int Biggest = 0, Smaller = 1, Smallest = 2, Count = 3;
        /// <summary>A restroom: three runs of three — the stalls, the basins under their mirrors, the urinals.</summary>
        public const int Stalls = 0, Basins = 3, Urinals = 6;
        /// <summary>The robots' charging room: a pair of docks, one dock, the generator, the remnant the humans left.</summary>
        public const int DockPair = 0, Dock = 1, Generator = 2, Remnant = 3;
        /// <summary>The control room: two terminals side by side, one, the video wall.</summary>
        public const int TwoTerminals = 0, OneTerminal = 1, VideoWall = 2;
        /// <summary>A lobby: the waiting seats (two rows, one), the mailboxes on the wall.</summary>
        public const int Seats = 0, Mailboxes = 2;
        /// <summary>A dental practice's reception (<see cref="DentalFurnishing"/>): the front desk with the staff's chair behind it, the fish tank.</summary>
        public const int DentalDesk = 3, FishTank = 4;
        /// <summary>
        /// A dental surgery (<see cref="AnchorPlacer"/>, DentalSurgery): two chairs either side of a half-glazed partition, one chair (each
        /// head to the wall, the dentist's stool behind it, the X-ray arm on the wall beside it), the chair lying along a
        /// wall; the cabinet run with its sink and sterilizer; last, the chair and stool alone (no arm: a short wall between doors).
        /// </summary>
        public const int DentalPair = 0, DentalChair = 1, DentalAlong = 2, DentalCounter = 3, DentalBare = 4;
        /// <summary>
        /// An eye examination room (<see cref="AnchorPlacer"/>, EyeRoom): the refraction unit back to a wall with a lane before it, the
        /// unit back to any wall; the acuity chart on a wall of its own; the instrument table, the trial lens cabinet.
        /// </summary>
        public const int EyeLane = 0, EyeUnit = 1, EyeChart = 2, EyeTable = 3, TrialLens = 4;
        /// <summary>An optician's (<see cref="EyeFurnishing"/>): the front desk with the staff's chair behind it, the wall of frames (two units, one).</summary>
        public const int OpticalDesk = 5, FrameWall = 6;
        /// <summary>A general hospital's lobby: the reception counter facing the main doors (two desks long, one), the directory board and the wheelchair by the way in.</summary>
        public const int AdmissionsDesk = 7, AdmissionsBoard = 9, AdmissionsChair = 10;
        /// <summary>
        /// A dental or eye clinic's lab (<see cref="SpecialtyLabFurnishing"/>): two benches side by side, one; the dental lab's
        /// plaster corner or the optician's lens edgers; the milling machine or the rack of job trays.
        /// </summary>
        public const int SpecialtyBenches = 0, SpecialtyBench = 1, SpecialtyMachine = 2, SpecialtyStore = 3;
        /// <summary>
        /// A dental or eye clinic's imaging (<see cref="SpecialtyImagingFurnishing"/>): the panoramic X-ray, the cone-beam CT; the
        /// OCT, the fundus camera, the perimeter, each on its instrument table.
        /// </summary>
        public const int DentalPanoramic = 0, DentalCbct = 1, EyeOct = 0, EyeFundus = 1, EyePerimeter = 2;
        /// <summary>A dental or eye clinic's recovery room (<see cref="DaySurgeryFurnishing"/>): three recliners side by side, two, one.</summary>
        public const int Recliners = 0;
        /// <summary>
        /// A general hospital's treatment room (<see cref="TreatmentFurnishing"/>; <see cref="AnchorPlacer"/>, TreatmentRoom): the couch
        /// bay (an examination room's: the couch along a wall behind its screen, the stool, the monitor; a procedure room's: the couch
        /// head to the wall, the instrument table, the stool, the drip, the monitor); the doctor's desk with a chair for the patient,
        /// then without; the counter with its sink and the glazed cupboard, then alone; the basin; the infusion room's recliners
        /// (three side by side, two, one); the nurse's computer on wheels.
        /// </summary>
        public const int TreatCouch = 0, TreatDesk = 1, TreatDeskBare = 2, TreatCounter = 3, TreatCounterBare = 4, TreatBasin = 5, TreatRecliners = 6, TreatCart = 9;
        /// <summary>
        /// A procedure room whose bay fitted nowhere (its couch then stands along a wall, <see cref="Signature"/>): the instrument
        /// table at a wall with the drip beside it, or alone; and the glazed cupboard alone where no counter fits. (Past
        /// <see cref="Signature"/> and the two options after it, which the signature pass asks for.)
        /// </summary>
        public const int TreatInstruments = 13, TreatInstrumentsBare = 14, TreatCupboard = 15;
        /// <summary>
        /// A doctor's own pieces (<see cref="HospitalPosts"/>): the ENT doctor's chair with the unit beside it, then without the
        /// stool; the speciality's pieces one by one (<see cref="HospitalPosts.OwnOf"/>, three at most), in an office too.
        /// </summary>
        public const int TreatEnt = 16, TreatEntBare = 17, PostOwn = 18, PostOwnMost = 3;
        /// <summary>
        /// A hospital's lounge (<see cref="ClinicLoungeFurnishing"/>; <see cref="AnchorPlacer"/>, ClinicLoungeRoom; after <see cref="StaffDesk"/>): the
        /// television with armchairs before it, then alone; the kitchenette, then its short half; a sofa; waiting seats (two rows end
        /// to end, one); the staff's lockers.
        /// </summary>
        public const int LoungeTv = 1, LoungeTvBare = 2, LoungeKitchen = 3, LoungeKitchenSmall = 4, LoungeSofa = 5, LoungeSeats = 6, LoungeSeatsOne = 7, LoungeLockers = 8;
        /// <summary>
        /// A general hospital's ward (<see cref="WardLayout"/>; <see cref="AnchorPlacer"/>, Ward): three bed bays end to end, two, one
        /// (each the bed under its length of wall unit, its curtain, the bedside locker, a chair); the bed and a short headwall
        /// where no bay fits; the visitor's sofa, the patient's wardrobe.
        /// </summary>
        public const int WardThree = 0, WardTwo = 1, WardOne = 2, WardBare = 3, WardSofa = 4, WardWardrobe = 5;
        /// <summary>A hospital's dirty utility (<see cref="UtilityRoomFurnishing"/>): the sluice's steel sink.</summary>
        public const int Sluice = 0;
        /// <summary>A flat's bathroom: the bath, then the toilet with the basin.</summary>
        public const int Bath = 0, ToiletBasin = 1;
        /// <summary>A hospital floor's landmark (<see cref="LandmarkFurnishing"/>): the café's counter with its fridge, then without (also standing free); the waiting hall's television and seats, then the seats alone.</summary>
        public const int LandmarkMain = 0;
        /// <summary>A hospital's staff lounge in the workshop zone: the plain desk a camera terminal needs (TerminalPlan.Place).</summary>
        public const int StaffDesk = 0;
        /// <summary>A morgue: the steel counter with its sink (after the fridges' three options).</summary>
        public const int MorgueCounter = 3;
        /// <summary>A hospital's lab (<see cref="LabLayout"/>): its own pair of pieces against a wall, then the one (after the three generic options).</summary>
        public const int LabPair = 3, LabOne = 4;
        /// <summary>A hospital's lab: its rows of bench modules out from a wall (<see cref="LabRowShapes"/>, biggest first).</summary>
        public const int LabRows = 5;
        /// <summary>
        /// A pharmacy (<see cref="PharmacyLayout"/>): the locked dispensing machine; the back wall — shelving units side by
        /// side with the dispensing counter before them (three, two, one unit); the stock room's rows of steel shelving
        /// out from a wall (<see cref="ClinicRooms.StockRowShapes"/>, biggest first).
        /// </summary>
        public const int Dispenser = 0, PharmacyBack = 1, StockRows = 4;
        /// <summary>
        /// The intensive care (<see cref="IcuLayout"/>), a bed at a time: the single room's bed with its kit; an open bay's bed
        /// in its curtain with a ventilator, or with a dialysis machine; a glass cubicle; the counter with its sink, the nurse's
        /// computer on wheels, a linen cupboard.
        /// </summary>
        public const int IcuBay = 0, IcuBayVent = 1, IcuBayPlain = 2, IcuCubicle = 3, IcuCounter = 7, IcuDesk = 8, IcuCupboards = 9;
        /// <summary>
        /// A records archive (<see cref="ArchiveLayout"/>): ranges of shelving out from a wall (<see cref="ClinicRooms.ArchiveRowShapes"/>,
        /// biggest first: double-sided chart shelving, or steel box shelving back to back), then the bank of compact mobile
        /// shelving along a wall (six, five, four, three carriages with one aisle open; nine at most: 10 is <see cref="Signature"/>).
        /// </summary>
        public const int ArchiveRows = 0, CompactBank = 6;
        /// <summary>The first of the signature pieces (<see cref="Signature"/>; after every themed room's own runs).</summary>
        public const int Signature = 10;
    }
}
