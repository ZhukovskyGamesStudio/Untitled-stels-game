using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a hospital's signs are made of (one design a house, in the order of its finishes, <see cref="HospitalProfile.FinishOf"/>, and in the colour of its handrails): blue in an aluminium frame, a satin grey sheet between black ends, a sage panel with a bar under it, claret in a frame, an old building's teal enamel.</summary>
    public enum SignDesign { Blue, Steel, Sage, Claret, Teal }

    /// <summary>What a hospital is for: its departments' sizes, its entrances, how many theatres (<see cref="HospitalProfile"/>).</summary>
    public enum HospitalCharacter { General, Acute, Surgical, Teaching, LongStay, Clinic }

    /// <summary>
    /// A hospital's character (pure, by the house's seed: streams of its own), so that two hospitals of a run are two different
    /// hospitals and not one building twice: an acute one lives from its emergency entrance and its scanners, a surgical one
    /// has a theatre floor, a teaching one laboratories, a long-stay one day rooms, a dental or eye clinic
    /// (<see cref="ClinicRooms.SpecialtyOf"/>) consulting rooms and no ambulances. The planner reads it
    /// (<see cref="BlockRoomTypes.TypeHospital"/>, <see cref="LobbyPlanner"/>, <see cref="OuterDoors"/>).
    /// </summary>
    public sealed class HospitalProfile
    {
        public HospitalCharacter Character { get; init; }
        /// <summary>An ambulance entrance of its own, into an emergency treatment room (where the building has a wall for it).</summary>
        public bool Emergency { get; init; }
        /// <summary>The consulting rooms of the ground floor's clinic, its X-ray rooms, its laboratories, the theatres upstairs, the day rooms of a ward floor.</summary>
        public int Exams { get; init; }
        public int Imaging { get; init; }
        public int Labs { get; init; }
        public int Theatres { get; init; }
        public int DayRooms { get; init; }
        /// <summary>The lobby's front on the street, metres, and whether it has two pairs of doors (in and out).</summary>
        public int LobbyFront { get; init; }
        public int LobbyDepth { get; init; }
        public bool TwoDoors { get; init; }
        /// <summary>The visitors' lifts side by side by the lobby, and whether beds have a lift of their own (<see cref="LiftPlanner"/>).</summary>
        public int VisitorLifts { get; init; }
        public bool BedLift { get; init; }

        /// <summary>How many finishes a hospital may wear (paint, the band along its corridors, the floor: the hospital's house look lists them in this order).</summary>
        public const int Finishes = 5;

        /// <summary>Which finish the hospital of a house seed wears throughout (<see cref="WearsFinish"/>).</summary>
        public static int FinishOf(int seed) => new System.Random(LevelRandom.Mix(seed, Salt.HospitalFinish, 0)).Next(Finishes);

        /// <summary>Which design all the signs of a house's hospital are of: its room plates, its hanging signs, its floor numbers. The building's own: it goes with the finish (user, 2026-12-30: the signs looked like something from outside the game).</summary>
        public static SignDesign SignsOf(int seed) => (SignDesign)FinishOf(seed);

        public const int SignDesigns = (int)SignDesign.Teal + 1;

        /// <summary>The rooms painted in the house's finish; a general hospital's treatment rooms and reception are too (<see cref="DecorLooks.LookPick"/>).</summary>
        public static bool WearsFinish(RoomType type) =>
            type is RoomType.Corridor or RoomType.Ward or RoomType.Office or RoomType.NurseStation or RoomType.Lounge or RoomType.CleanUtility;

        /// <summary>A hospital nobody asked the character of (the settings' own tests): a middling general one.</summary>
        internal static readonly HospitalProfile Plain = new()
        {
            Character = HospitalCharacter.General, Exams = 5, Imaging = 2, Labs = 1, Theatres = 2, DayRooms = 1, LobbyFront = 13, LobbyDepth = 9, VisitorLifts = 1, BedLift = true,
        };

        /// <summary>Out of ten general hospitals: the share of each character (general 3, acute 3, surgical 2, teaching 1, long-stay 1).</summary>
        static readonly HospitalCharacter[] Characters =
        {
            HospitalCharacter.General, HospitalCharacter.General, HospitalCharacter.General, HospitalCharacter.Acute, HospitalCharacter.Acute, HospitalCharacter.Acute,
            HospitalCharacter.Surgical, HospitalCharacter.Surgical, HospitalCharacter.Teaching, HospitalCharacter.LongStay,
        };

        /// <summary>The character of the hospital of a house seed.</summary>
        public static HospitalProfile Of(int seed)
        {
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.HospitalProfile, 0));
            var kind = Characters[rng.Next(Characters.Length)];
            if (ClinicRooms.SpecialtyOf(seed) != HospitalSpecialty.General) kind = HospitalCharacter.Clinic;
            double ambulance = rng.NextDouble();
            int front = rng.Next(12, 17), depth = rng.Next(8, 11);
            bool two = rng.Next(5) < 2;
            int lifts = kind == HospitalCharacter.Clinic ? 1 : 1 + rng.Next(2);
            bool beds = kind is not (HospitalCharacter.Clinic or HospitalCharacter.LongStay);
            int Roll(int lo, int hi) => rng.Next(lo, hi + 1);
            HospitalProfile Make(double emergency, (int lo, int hi) exams, (int lo, int hi) imaging, (int lo, int hi) labs, (int lo, int hi) theatres, (int lo, int hi) dayRooms) => new()
            {
                Character = kind, Emergency = ambulance < emergency, Exams = Roll(exams.lo, exams.hi), Imaging = Roll(imaging.lo, imaging.hi), Labs = Roll(labs.lo, labs.hi),
                Theatres = Roll(theatres.lo, theatres.hi), DayRooms = Roll(dayRooms.lo, dayRooms.hi), LobbyFront = front, LobbyDepth = depth, TwoDoors = two, VisitorLifts = lifts, BedLift = beds,
            };
            return kind switch
            {
                HospitalCharacter.Acute => Make(1.0, (5, 8), (3, 4), (1, 1), (2, 3), (1, 1)),
                HospitalCharacter.Surgical => Make(0.35, (3, 5), (2, 3), (1, 1), (3, 4), (1, 1)),
                HospitalCharacter.Teaching => Make(0.5, (4, 6), (2, 3), (2, 3), (2, 2), (1, 1)),
                HospitalCharacter.LongStay => Make(0.2, (3, 5), (2, 2), (1, 1), (1, 2), (2, 2)),
                HospitalCharacter.Clinic => Make(0.0, (8, 12), (2, 3), (1, 2), (1, 2), (1, 1)),
                _ => Make(0.7, (4, 6), (2, 3), (1, 1), (2, 2), (1, 1)),
            };
        }
    }
}
