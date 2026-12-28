using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;

namespace Stealth.Level
{
    /// <summary>Tuning of the building (LevelConfig): size by kind, rooms, light, doors and vents.</summary>
    [System.Serializable]
    public class BuildingSettings : System.ICloneable
    {
        [Header("Size (by the kind of building and its seed only: not by the house's number, not by the team)")]
        [Tooltip("Floor area of all floors together, m², and floors, each drawn between its two ends. A kind not listed is as the first one.")]
        [SerializeField] internal HouseSize[] Sizes = HouseSize.Defaults();

        [Header("Rooms")]
        [SerializeField] internal RoomWeight[] RoomWeights =
        {
            new(RoomType.OpenSpace, 28), new(RoomType.Office, 16), new(RoomType.Meeting, 12), new(RoomType.Kitchen, 10),
            new(RoomType.Server, 12), new(RoomType.Storage, 10), new(RoomType.Restroom, 6), new(RoomType.Lounge, 6),
            // the themed rooms: a few per house, each furnished as what it is
            new(RoomType.Gym, 4), new(RoomType.Library, 4), new(RoomType.CopyRoom, 4), new(RoomType.ControlRoom, 3), new(RoomType.Lab, 4),
            new(RoomType.NapRoom, 3), new(RoomType.Studio, 3), new(RoomType.LockerRoom, 3), new(RoomType.Infirmary, 3), new(RoomType.GameRoom, 4),
        };
        [Tooltip("What a room type allows: size, proportions, an outside wall (windows), loot. The storage room is never drawn " +
                 "by weight: a house has one only by FeatureSettings.StorageChance (StorageRoom).")]
        [SerializeField] internal RoomRule[] RoomTypeRules = Stealth.Level.RoomRules.Defaults();
        [Tooltip("Which room types belong next door to which, which should be kept apart (Zoning swaps the types of rooms on a floor by it).")]
        [SerializeField] internal RoomAdjacency[] RoomAdjacency = Stealth.Level.RoomRules.AdjacencyDefaults();

        [Header("Light")]
        [Tooltip("Chance of a dark room in the first house.")]
        [SerializeField] internal float DarkChance = 0.15f;
        [Tooltip("Added per house, up to MaxDarkHouses houses.")]
        [SerializeField] internal float DarkChancePerHouse = 0.03f;
        [SerializeField] internal int MaxDarkHouses = 5;
        [Tooltip("Chance of a flickering lamp in a lit room.")]
        [SerializeField] internal float FlickerChance = 0.12f;
        [Tooltip("Dark rooms get dim lamps instead of none: every room has a light (the kinds are normal, dim, flickering).")]
        public bool DarkRoomsDim;
        [Tooltip("How bright a dim lamp is, share of a normal one.")]
        public float DimShare = 0.3f;
        [Tooltip("How bright the apartment block's basement lamps are, share of a room's usual lamps (bare bulbs under concrete).")]
        public float BasementLight = 0.45f;
        [Tooltip("The soft warm light of the houses people work and live in (not the hospital, not the abandoned station).")]
        [SerializeField] internal LightMood Mood = new();
        [Tooltip("The suspended ceiling's grid of small panels and what of it burns at night (offices, the hospital).")]
        public CeilingGridSettings Ceiling = new();
        [Tooltip("A hospital's brief: its sizes, its rooms' real sizes and the scale the game draws them at (Docs/ProgramFirstGenerator.md).")]
        [SerializeField] internal HospitalBriefSettings HospitalBrief = new();
        [Tooltip("A hospital is laid out program first: its brief from the seed, the building round it (BuildingLevel; Docs/ProgramFirstGenerator.md, stage 4 — off until it is played).")]
        [SerializeField] internal bool ProgramFirstHospitals;

        [Header("Passages")]
        [Tooltip("Share of the main passages that are open arches instead of doors.")]
        [SerializeField] internal float OpenPassageChance = 0.3f;
        [Tooltip("Loops: extra ways round a floor gets, per room on it (0.16 = about one per 6 rooms). Every room first gets " +
                 "its way in — off a corridor, a hall or the lobby when it touches one — so the rest are dead ends; these are " +
                 "placed where they make the longest way round, and made of doors or ruins by the weights below.")]
        [SerializeField] internal float LoopsPerRoom = 0.16f;
        [Tooltip("What the loops are made of (weights): a door…")]
        [SerializeField] internal float LoopDoorWeight = 2f;
        [Tooltip("…a breach: a stretch of wall knocked out (everyone walks through)…")]
        [SerializeField] internal float LoopBreachWeight = 3f;
        [Tooltip("…a hole at the floor (players crawl through, robots do not)…")]
        [SerializeField] internal float LoopHoleWeight = 2f;
        [Tooltip("…a window between the rooms without glass (players climb through, robots only see and hear through).")]
        [SerializeField] internal float LoopWindowWeight = 3f;
        [Tooltip("Crawl vents a floor gets, per room on it: the hidden ways round, placed where they cut the longest walk short.")]
        [SerializeField] internal float VentsPerRoom = 0.25f;
        [Tooltip("Share of the vents that sit up under the ceiling, climbed to by crates stacked under them on both sides.")]
        [SerializeField] internal float HighVentChance = 0.4f;
        [Tooltip("Narrow slots (players squeeze through, robots do not) a floor gets, per room on it.")]
        [SerializeField] internal float SqueezesPerRoom = 0.1f;
        [Tooltip("Share of a storey's rooms (big enough for a grate) the crawl ducts in its ceiling void reach (VentPlan); the exit room always.")]
        [Range(0f, 1f)] [SerializeField] internal float VentCoverage = 0.75f;
        [Tooltip("Chance of a grate's lid being screwed shut (a screwdriver in hand takes it off); the arrival room's grate is always open.")]
        [Range(0f, 1f)] [SerializeField] internal float ClosedGrateChance = 0.55f;
        [Tooltip("Chance of a room's grate having a way up to it: a crate stack under it and a desk beside (never in the team's first room).")]
        [Range(0f, 1f)] [SerializeField] internal float ClimbChance = 0.65f;
        [Tooltip("A crawl way (vent, slot, hole, window without glass) prefers a room with one way in so far: added to its score per such room (the score is the walk it saves, metres-ish). A loot room with a second way in is a room to sneak into.")]
        [SerializeField] internal float DeadEndSneakBonus = 4f;
        [Header("Shapes")]
        [Tooltip("Chance per big room (lobby, open space, lounge, storage, meeting) to rise through two or three storeys: an atrium with galleries above.")]
        [SerializeField] internal float AtriumChance = 0.35f;
        [Tooltip("Chance of a near-square room becoming a rotunda or an octagon (doubled for meeting rooms, lobbies, lounges, halls).")]
        [SerializeField] internal float RotundaChance = 0.07f;
        [Tooltip("Chance of a room getting some of its corners cut or rounded.")]
        [SerializeField] internal float CornerCutChance = 0.3f;
        [Tooltip("Chance of a wing getting a corridor spine (otherwise its rooms open into each other).")]
        [SerializeField] internal float CorridorChance = 0.82f;
        [Tooltip("Chance of a wing getting a corridor across it, between the rooms on its two sides (a short passage joining two rooms).")]
        [SerializeField] internal float CrossCorridorChance;
        [Tooltip("Chance of a house of separate blocks joined by corridors (decided first: which blocks link and how long each corridor is, then the blocks are placed to fit, then the corridors laid). Otherwise one mass cut into rooms.")]
        [SerializeField] internal float LinkedChance;
        [Tooltip("In a linked house: share of the links that are corridors (the rest join wall to wall).")]
        [SerializeField] internal float LinkedCorridorShare = 0.6f;
        [Tooltip("In a linked house: corridor length, metres (min, max).")]
        [SerializeField] internal Vector2Int LinkCorridorLength = new(3, 9);
        [Tooltip("Share of the office houses laid out blocks first (PlanGenerator.Blocks): corridors that turn and cross between blocks of rooms, open plans with closed pods, departments off a private hall, rows of offices. The rest keep the wings with a spine down each (and a linked house is always its own kind).")]
        [Range(0f, 1f)] [SerializeField] internal float BlocksChance = 1f;
        [Tooltip("How an office of blocks is laid out. The kind of house sets it (HouseKinds.Apply): every kind has a plan of its own, not one plan with other numbers. Racetrack — a ring corridor a room's depth from the facade, a core inside it (the office). Court — an atrium in the middle, a gallery round it, suites behind (the business centre). Grid — halls as islands in a grid of aisles (the data centre). Sheds — a strip of rooms along the front, one corridor behind it, big halls that open into each other (the warehouse). Axis — a straight gallery on the lobby's axis, the plan mirrored either side of it (the headquarters).")]
        public OfficeLayout Layout;
        [Tooltip("Every room type at least once in every house (the rooms test).")]
        [SerializeField] internal bool EveryRoomType;
        [Tooltip("Floor area the corridors take on top of the rooms (0.2 = a fifth more): corridors are never rooms, " +
                 "they do not count towards the room program or the room limits.")]
        [SerializeField] internal float CorridorShare = 0.2f;
        [Tooltip("Room sizes: 1 = the usual mix of closets, offices and halls; more = bigger rooms.")]
        [SerializeField] internal float RoomSizeScale = 1f;
        [Tooltip("Weights of the building shapes: bar, L, T, U, courtyard, H (6 numbers; empty = by floor area, the usual mix).")]
        [SerializeField] internal int[] MassWeights = new int[0];
        [Tooltip("Chance of an annex: a smaller block sticking out of a wing.")]
        [SerializeField] internal float AnnexChance = 0.45f;
        [Tooltip("Fewest rooms in a house, all floors (corridors and stair halls not counted; 0 = any): a plan with fewer is redrawn.")]
        [SerializeField] internal int RoomCountMin;
        [Tooltip("Most rooms in a house, all floors (corridors and stair halls not counted; 0 = any): a plan with more is redrawn.")]
        [SerializeField] internal int RoomCountMax;

        /// <summary>The rooms the count limits look at: everything but corridors and stair halls (the lobby counts).</summary>
        public static int CountRooms(LevelLayout l)
        {
            int n = 0;
            foreach (var r in l.Rooms) if (r.Type != RoomType.Corridor && r.Type != RoomType.Hall) n++;
            return n;
        }

        /// <summary>The house has a room count inside the limits (pure).</summary>
        public bool RoomCountOk(int rooms) => (RoomCountMin <= 0 || rooms >= RoomCountMin) && (RoomCountMax <= 0 || rooms <= RoomCountMax);

        [Tooltip("Smallest room, m² (corridors and stair halls not counted; 0 = any): the splitter aims above it, a plan with a smaller room is redrawn.")]
        [SerializeField] internal float RoomAreaMin;
        [Tooltip("Biggest room, m² (corridors and stair halls not counted; 0 = any): the splitter aims below it, a plan with a bigger room is redrawn.")]
        [SerializeField] internal float RoomAreaMax;

        /// <summary>
        /// With <see cref="EveryRoomType"/> (the test rooms): every type of the room program is in the plan (pure). The plan
        /// may not fit a programmed room (rarely: the server room in one test rooms house of about 180) — it is redrawn.
        /// </summary>
        public bool TypesOk(LevelLayout l)
        {
            if (!EveryRoomType) return true;
            foreach (var t in RoomRules.Programmed)
                if (!l.Plan.Rooms.Exists(r => r.Type == t)) return false;
            return true;
        }

        /// <summary>Every room (not the corridors and stair halls) is inside the area limits (pure).</summary>
        public bool RoomAreasOk(LevelLayout l)
        {
            if (RoomAreaMin <= 0f && RoomAreaMax <= 0f) return true;
            foreach (var r in l.Rooms)
            {
                if (r.Type == RoomType.Corridor || r.Type == RoomType.Hall) continue;
                if (RoomAreaMin > 0f && r.Area < RoomAreaMin - 0.01f) return false;
                if (RoomAreaMax > 0f && r.Area > RoomAreaMax + 0.01f) return false;
            }
            return true;
        }

        [Tooltip("Fewest corridors in a house (0 = any): a plan with fewer is redrawn.")]
        [SerializeField] internal int MinCorridors;

        /// <summary>The house has enough corridors that join rooms: doors from at least two rooms into each (pure).</summary>
        public bool CorridorsOk(LevelLayout l)
        {
            if (MinCorridors <= 0) return true;
            return CountJoiningCorridors(l) >= MinCorridors;
        }

        /// <summary>Corridors with doorways into two or more rooms (a corridor between rooms, not a dead-end alcove).</summary>
        public static int CountJoiningCorridors(LevelLayout l)
        {
            int n = 0;
            foreach (var r in l.Rooms)
            {
                if (r.Type != RoomType.Corridor) continue;
                var rooms = new HashSet<int>(l.Neighbours(r.Id));
                rooms.Remove(r.Id);
                if (rooms.Count >= 2) n++;
            }
            return n;
        }

        /// <summary>Limits that make the generator redraw plans (more attempts are allowed then).</summary>
        public bool HasRoomLimits => RoomCountMin > 0 || RoomCountMax > 0 || RoomAreaMin > 0f || RoomAreaMax > 0f || MinCorridors > 0;

        [Tooltip("Fewest windows on the facade of a house (with WindowsMax ≥ 0).")]
        [SerializeField] internal int WindowsMin;
        [Tooltip("Most windows on the facade of a house (−1 = a window wherever one fits, every ~5 m of outer wall).")]
        [SerializeField] internal int WindowsMax = -1;

        /// <summary>How many windows a house may have (−1 = no limit), from its own stream (pure).</summary>
        public int WindowLimit(int seed)
        {
            if (WindowsMax < 0) return -1;
            int lo = Mathf.Clamp(WindowsMin, 0, WindowsMax);
            return new System.Random(LevelRandom.Mix(seed, (int)RandomChannel.Windows, 0)).Next(lo, WindowsMax + 1);
        }

        [Tooltip("Chance of a door in a doorway without a laser (DoorRules.Chance: more in flats and the hospital; some doorways always have one).")]
        [SerializeField] internal float AutoDoorChance = 0.45f;
        [Tooltip("Chance that a sliding door is locked: players must hack it (robots have the key).")]
        [SerializeField] internal float LockedDoorChance = 0.35f;
        [Tooltip("House (0-based) from which doors can be locked.")]
        [SerializeField] internal int LockedDoorsFromHouse = 1;

        [Tooltip("Which share of the containers is broken or a look-alike with nothing to open, by the kind of house.")]
        [SerializeField] internal ContainerLookSettings Containers = new();

        public object Clone() => MemberwiseClone();

        /// <summary>
        /// The auto repair shop's plan (set by <see cref="HouseKinds.Apply"/> for <see cref="HouseKind.Garage"/>, never saved):
        /// a double-height workshop hall with bays along the street, a two-storey block with the reception, rooms behind
        /// the hall and a gallery over it (<see cref="PlanGenerator"/>, PlanGenerator.Garage.cs).
        /// </summary>
        [System.NonSerialized] public bool Garage;

        /// <summary>
        /// The hospital's plan (set by <see cref="HouseKinds.Apply"/> for <see cref="HouseKind.Hospital"/>, never saved): a building
        /// of blocks with corridors that turn between them, admissions below, wards above, theatres on top (PlanGenerator.Blocks.cs).
        /// </summary>
        [System.NonSerialized] public bool Hospital;
        /// <summary>What this hospital is for (set by <see cref="LevelGenerator"/> from the house's seed; null: <see cref="HospitalProfile.Plain"/>).</summary>
        [System.NonSerialized] internal HospitalProfile Profile;
        internal HospitalProfile HospitalOf => Profile ?? HospitalProfile.Plain;

        /// <summary>
        /// The apartment block's plan (set by <see cref="HouseKinds.Apply"/> for <see cref="HouseKind.Apartments"/>, never
        /// saved): one entrance, the landing and the stairwell, a few flats a floor (<see cref="PlanGenerator"/>.Apartments).
        /// </summary>
        [System.NonSerialized] public bool Apartments;
        /// <summary>
        /// The abandoned research station's plan (set by <see cref="HouseKinds.Apply"/> for <see cref="HouseKind.Abandoned"/>,
        /// never saved): a building of blocks like the hospital's, labs, servers and control below, quarters above
        /// (PlanGenerator.Blocks.cs).
        /// </summary>
        [System.NonSerialized] internal bool Station;

        [Tooltip("The hospital: staircases between every two floors (1 = the main one only; fewer where the building has no room for them).")]
        [Range(1, 3)] [SerializeField] internal int HospitalStairs = 2;
        [Tooltip("The hospital: a further staircase stands at least this far from the others between the same floors, as a share of the building's diagonal (fire codes: a third with sprinklers, a half without).")]
        [Range(0f, 0.7f)] [SerializeField] internal float HospitalStairsApart = 0.33f;
        [Tooltip("The hospital: the visitors' lifts by the entrance hall and, by its character, a bed lift by the theatres.")]
        [SerializeField] internal bool HospitalLifts = true;
        [Tooltip("The apartment block: chance of a lift when it has fewer storeys than LiftAlwaysFrom.")]
        [SerializeField] internal float LiftChance = 0.5f;
        [Tooltip("The apartment block: from this many storeys it always has a lift.")]
        [SerializeField] internal int LiftAlwaysFrom = 6;
        [Tooltip("The lift: seconds the cab takes per floor.")]
        public float LiftFloorTime = 1.8f;
        [Tooltip("The lift: seconds its doors take to close or to open.")]
        public float LiftDoorTime = 0.9f;

        /// <summary>The size of a house (pure): drawn from its kind's range by its own stream of the seed.</summary>
        public (float area, int floors) SizeOf(HouseKind kind, int seed)
        {
            var size = HouseSize.Of(Sizes, kind);
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.HouseSize, 0));
            float area = Mathf.Lerp(size.MinArea, size.MaxArea, (float)rng.NextDouble());
            int floors = rng.Next(Mathf.Max(1, size.MinFloors), Mathf.Max(size.MinFloors, size.MaxFloors) + 1);
            return (Mathf.Max(100f, area), floors);
        }

        public RoomType PickRoom(System.Random rng)
        {
            int total = 0;
            foreach (var w in RoomWeights) total += Mathf.Max(0, w.Weight);
            int roll = rng.Next(Mathf.Max(1, total));
            foreach (var w in RoomWeights)
            {
                roll -= Mathf.Max(0, w.Weight);
                if (roll < 0) return w.Room;
            }
            return RoomType.OpenSpace;
        }
    }

    /// <summary>Relative chance of a room type (LevelConfig).</summary>
    [System.Serializable]
    public struct RoomWeight
    {
        public RoomType Room;
        [SerializeField] internal int Weight;
        public RoomWeight(RoomType room, int weight) { Room = room; Weight = weight; }
    }

    /// <summary>How big a kind of building is: its floor area (all floors together) and its floors.</summary>
    [System.Serializable]
    public struct HouseSize
    {
        public HouseKind Kind;
        [Tooltip("Floor area of all floors together, m².")]
        [SerializeField] internal float MinArea, MaxArea;
        [SerializeField] internal int MinFloors, MaxFloors;

        public HouseSize(HouseKind kind, float minArea, float maxArea, int minFloors, int maxFloors)
        {
            Kind = kind;
            MinArea = minArea;
            MaxArea = maxArea;
            MinFloors = minFloors;
            MaxFloors = maxFloors;
        }

        /// <summary>
        /// Big facilities from the first house on. The apartment block and the repair shop are as big as their one layout
        /// goes (the area of the block is its flats': only its floors count).
        /// </summary>
        public static HouseSize[] Defaults() => new HouseSize[]
        {
            new(HouseKind.Office, 5000f, 9000f, 2, 4),
            new(HouseKind.Business, 5000f, 9000f, 2, 4),
            new(HouseKind.DataCenter, 5000f, 9000f, 2, 4),
            new(HouseKind.Warehouse, 5000f, 9000f, 2, 3),
            new(HouseKind.Headquarters, 5000f, 9000f, 2, 4),
            new(HouseKind.Hospital, 4500f, 6400f, 3, 4),
            new(HouseKind.Abandoned, 4500f, 6400f, 3, 4),
            new(HouseKind.Garage, 1800f, 2400f, 2, 2),
            new(HouseKind.Apartments, 1500f, 2700f, 5, 8),
            new(HouseKind.TestRooms, 320f, 320f, 1, 1),
        };

        /// <summary>One size for every kind (tests).</summary>
        public static HouseSize[] Every(float area, int floors) => new HouseSize[] { new(HouseKind.Office, area, area, floors, floors) };

        public static HouseSize Of(HouseSize[] sizes, HouseKind kind)
        {
            if (sizes == null || sizes.Length == 0) sizes = Defaults();
            foreach (var s in sizes) if (s.Kind == kind) return s;
            return sizes[0];
        }
    }
}
