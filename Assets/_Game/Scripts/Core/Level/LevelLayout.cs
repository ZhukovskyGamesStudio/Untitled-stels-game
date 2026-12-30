using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    public enum RoomType { Lobby, OpenSpace, Office, Meeting, Kitchen, Server, Storage, Restroom, Lounge, Corridor, Hall,
        // themed rooms (append only): each furnished as what it is (Furnisher), some with a floor of their own (StyleGeometry.RoomFloors)
        Gym, Library, CopyRoom, ControlRoom, Lab, NapRoom, Studio, LockerRoom, Infirmary, GameRoom,
        // the auto repair shop (HouseKind.Garage, PlanGenerator.Garage): the double-height workshop hall with its bays, the paint booth
        Workshop, PaintBooth,
        // the plant room off the lobby at the outer wall: where the building's drain leaves for the street sewer — the entry hatch (FloorZoner.UtilityCorner)
        Utility,
        // the hospital (HouseKind.Hospital, PlanGenerator.Blocks): patient rooms, the nurse station open to the corridor, theatres, X-ray and CT rooms
        Ward, NurseStation, Operating, Imaging,
        // the apartment block (HouseKind.Apartments, PlanGenerator.Apartments): a flat's hallway, living room, bedroom and bathroom (its kitchen is a Kitchen)
        FlatHall, Living, Bedroom, Bathroom,
        // the robots' charging room: a human tech room they took over (ChargingRooms), never drawn by the program
        ChargingStation,
        // the hospital's morgue (BlockRoomTypes.TypeHospital): the body fridges, the autopsy table, the trolleys
        Morgue,
        // the hospital's pharmacy (BlockRoomTypes.TypeHospital): shelves of medicine, a counter or a work table, the locked dispenser
        Pharmacy,
        // the hospital's intensive care (BlockRoomTypes.TypeHospital, an upper floor): a single room round one bed, an
        // open bay of beds behind curtains, or beds in glass cubicles off an aisle (ClinicRooms.IcuLayoutOf)
        IntensiveCare,
        // the hospital's medical records archive (BlockRoomTypes.TypeHospital, the ground floor): rows of chart shelving,
        // a bank of compact mobile shelving or steel shelving packed with archive boxes (ClinicRooms.ArchiveLayoutOf)
        Archive,
        // a hospital unit's support rooms beside its nurse station or its theatres (BlockRoomTypes.TypeHospital): the clean
        // utility (supplies, linen, the sterile store) and the dirty utility (the sluice: sink, bins, the soiled linen)
        CleanUtility, DirtyUtility,
        // the robots' prison: a room of its own in every house, with bunks and a toilet, where the guards take whoever they knock out (Prison)
        Prison }
    /// <summary>
    /// Vent = a wall with a low crawl hole: crouching players fit, robots (2 m) do not. Squeeze = a narrow slot at full
    /// height: a player squeezes through sideways, robots (navmesh agents 1 m wide) do not fit.
    /// </summary>
    /// Illusion = the entrance of a hidden room: looks like a wall, players walk through, robots and the map do not.
    /// <summary>
    /// What a wall opening is. Breach: a ruined stretch of wall, everyone walks through; Hole: a low hole broken through at
    /// the floor, players crawl through (robots do not fit); InnerWindow: a window between rooms without glass, players
    /// climb through (robots do not), everyone sees and hears through it.
    /// </summary>
    /// Lift = the doorway of the apartment block's lift on a landing (its sliding doors open only where the cab stands).
    public enum EdgeType { Wall, Door, Open, Vent, Squeeze, Illusion, Breach, Hole, InnerWindow, Lift }
    public enum PropKind { Desk, Chair, ServerRack, Cabinet, MeetingTable, Plant, KitchenCounter, Hatch, Shelf, Boxes, WaterCooler, Whiteboard, Sofa, ToiletStall,
        Partition, Bookshelf, Printer, Fridge, CoffeeMachine, RoundTable, Armchair, CoffeeTable, TvStand, ReceptionDesk,
        TrashBin, CoatRack, Lockers, Pallet, WashBasin, VendingMachine, DeskLamp, FloorLamp,
        PingPongTable, BeanBag, ArcadeMachine, Safe, Terminal,
        // searchable crate, and the points of interest of the three locations (HouseFeatures)
        Crate, MedTable, Workbench, Programmer,
        // the house's main job (HouseFeatures.Objective): the hostage's cage
        Cage,
        // the themed rooms' furniture (Tools/Blender/rooms_*.py, AssetBuilder.Rooms): kitchen and restrooms
        KitchenSink, Stove, Microwave, WallCabinet, Urinal, MirrorSink, HandDryer, Bench, ShowerStall,
        // gym, infirmary, nap room
        Treadmill, ExerciseBike, WeightBench, DumbbellRack, PunchingBag, HospitalBed, MedicineCabinet, PrivacyScreen, SleepPod, Hammock,
        // library, copy room, control room
        TallBookcase, ReadingTable, Globe, Copier, PaperStack, MailShelf, Shredder, MonitorWall, ConsoleDesk,
        // studio, game room, lab
        MixingDesk, MicStand, AcousticPanel, DrumKit, PoolTable, Foosball, DartBoard, BarCounter, BarStool, LabBench, PartsCabinet, RobotArm,
        // round 2: open space
        StandingDesk, PlanterDivider, MobileWhiteboard, FilePedestal, SofaPod,
        // round 2: office
        ExecutiveDesk, FilingCabinet, Credenza, GuestChair, WallClock,
        // round 2: meeting
        ConferenceTable, ProjectorScreen, Flipchart, AvCredenza, MeetingChair,
        // round 2: lobby
        InfoKiosk, SecurityTurnstile, RoundBenchPlanter, LogoTotem, QueueBarrier,
        // round 2: kitchen
        DiningTable, KitchenIsland, Dishwasher, RecyclingBins, PantryCabinet,
        // round 2: restroom
        DoubleSink, JanitorCart, ChangingTable, TowelDispenser, SanitaryBin,
        // round 2: lounge
        SectionalSofa, EggChair, SideTable, MagazineRack, AreaRug,
        // round 2: corridor
        CorridorBench, FireCabinet, NoticeBoard, BinPair, UmbrellaStand,
        // round 2: server
        NetworkCabinet, UpsUnit, CrashCart, CracUnit, TapeLibrary,
        // round 2: storage
        MetalShelving, DrumPair, HandTruck, CrateStack, RollingCage,
        // round 2: copy room
        Plotter, WorkTable, SupplyShelf, MailCart, PaperBin,
        // round 2: control room
        MapBoard, RadioRack, OperatorChair, SupervisorDesk, AlarmPanel,
        // round 2: hall
        DisplayCase, PlanterLarge, HallBench, Sculpture, DirectoryBoard,
        // round 2: gym
        RowingMachine, PowerCage, KettlebellRack, MatRack, CableMachine,
        // round 2: locker room
        TowelShelf, LaundryCart, BenchIsland, WeighingScale, ShoeRack,
        // round 2: infirmary
        ExamTable, Wheelchair, IvStand, DoctorDesk, DefibCabinet,
        // round 2: nap room
        BunkBed, Daybed, CurtainDivider, FloorCushions, NightTable,
        // round 2: library
        CardCatalog, StudyCarrel, Lectern, WingbackChair, BookCart,
        // round 2: lab
        FumeHood, Printer3d, ComponentShelf, RobotTable, ScopeCart,
        // round 2: studio
        GuitarStand, SynthStand, VocalBooth, AmpCabinet, StudioCouch,
        // round 2: game room
        AirHockey, PokerTable, Jukebox, Pinball, GamingCorner,
        // round 2: the vault
        DepositWall, GoldPallet, MoneyCart, CashShelf,
        // the auto repair shop (Tools/Blender/garage.py): customers' cars, the lifts, the shop's equipment, the bays' doors and lines
        CarParked, CarHoodOpen, LiftCar, LiftEmpty, CarOnStands, ToolChest, TireChanger, WheelBalancer, TireRack, TireStack,
        EngineStand, EngineHoist, AirCompressor, OilDrain, HoseReel, FloorJack, OilDrums, WeldingCart, BayLines, GarageDoor, PaintRack,
        // the hospital (Tools/Blender/hospital.py): the wards, the nurse station, the theatres, imaging, the corridors
        BedHeadwall, BedCurtain, NurseStationDesk, Gurney, MedicationCart, LinenCart, SurgicalTable, SurgicalLights, AnesthesiaMachine,
        InstrumentTable, ScrubSink, XrayMachine, CtScanner, WaitingSeats, VitalsMonitor, HandSanitizer,
        // the storage room's empty pallet rack (Tools/Blender/storage.py): the workers shelve loot on it
        StorageRack,
        // the apartment block (Tools/Blender/apartments.py): the flats' furniture, the lobby's mailboxes, the landing's lift doors
        DoubleBed, Wardrobe, Dresser, Bathtub, HomeToilet, BathVanity, WashingMachine, ShoeCabinet, HallHooks, Mailboxes, ElevatorDoors,
        // the robots' charging room (Tools/Blender/charging.py): what the robots built themselves
        ChargingDock, BatteryStack, Generator, ScrapShrine, ConduitGrowth, CableMass,
        // the lid over the shaft down to the basement the team arrives in (ShaftHatch), in the lobby's middle
        ShaftHatch,
        // a chest-high cube shelf (Tools/Blender/low_shelf.py): the way up to a ceiling grate where filing cabinets or crates do not belong
        LowShelf,
        // the hospital's clinical lab (Tools/Blender/hospital.py): the bench with its microscope and centrifuge, the sample fridge
        ClinicBench, MedFridge, MedWorkstation,
        // the hospital's morgue (Tools/Blender/hospital_morgue.py): the body fridges (3 and 2 columns), the autopsy table, the trolley with a body bag
        MorgueCooler, MorgueCoolerSmall, AutopsyTable, BodyTrolley,
        // the morgue's variants: the steel wall counter with its sink, the table with a sheeted body, the trolley with a sheeted
        // body and the empty one, the X-ray light box on the wall
        MorgueCounter, AutopsyTableCovered, BodyTrolleySheet, BodyTrolleyEmpty, XrayViewer,
        // the clinical lab's own pieces (Tools/Blender/hospital_lab.py): the floor analyser with its tubes, the reagent shelving with
        // its bottles and vials, the double-sided island, the biosafety cabinet, the -80 sample freezer (its door opens)
        BloodAnalyser, ReagentShelf, LabIsland, BiosafetyCabinet, LabFreezer,
        // the hospital's pharmacy (Tools/Blender/hospital_pharmacy.py, drug_dispenser.py): the dispensing counter (straight, bowed),
        // the wall shelving (white, over a wooden base), the double-sided island, the steel stock shelf, the work table, and the
        // dispensing machine whose cabinet opens with a code (Items.SafeBox, LevelLayout.CodeSafes)
        PharmacyCounter, PharmacyCounterBow, PharmacyShelf, PharmacyShelfWood, PharmacyGondola, PharmacySteelShelf, PharmacyTable, DrugDispenser,
        // the intensive care: the powered bed, the ceiling boom with its monitors, the ventilator, the pole of infusion pumps,
        // the patient recliner, the wall cabinets over a counter and sink, the glass partition between bays (robots see through
        // its glass), the louvred linen cupboard; and the nurse's workstation with its screens on a pole (the hospital's
        // advanced PC — in the ICU, nurse stations, labs, imaging, and the hospital's terminals) with its tall stool
        IcuBed, IcuBoom, Ventilator, InfusionPole, PatientRecliner, IcuWallCounter, GlassPartition, LouvredCupboard, AdvancedPc, TallStool,
        // the intensive care's own kit (the user, 2026-12-10: general pieces made it a generic room): the over-bed table, the
        // dialysis machine by a bed, the nurse's computer on wheels (hospital_icu_bedside.py); the red resuscitation cart and
        // the wire supply cart (hospital_icu_carts.py)
        OverbedTable, CrrtMachine, ChartingCart, IcuCrashCart, SupplyCart,
        // the hospital's records archive (Tools/Blender/hospital_archive_*.py): open shelving of colour-coded charts (wall,
        // double-sided range), the chart trolley; a carriage of compact mobile shelving, steel shelving of archive boxes, the
        // kick stool; the X-ray film rack, the microfiche reader's desk, the sorting table
        ChartShelf, ChartShelfDouble, FileTrolley, CompactShelving, ArchiveShelf, KickStool, FilmRack, MicroficheDesk, SortingTable,
        // a dental clinic's pieces (ClinicRooms.SpecialtyOf; Tools/Blender/hospital_dental_*.py): the dental chair with its light and
        // delivery unit, the dentist's stool, the intra-oral X-ray on the wall; the surgery's cabinet run with its sink and
        // sterilizer, the mobile cabinet, the half-glazed partition between two chairs; the practice's front desk, the children's
        // corner, the oral-care display stand, the waiting room's fish tank
        DentalChair, OperatorStool, XrayArm, DentalCounter, DentalCart, DentalPartition, DentalReception, KidsCorner, OralCareDisplay, Aquarium,
        // an eye clinic's pieces (ClinicRooms.SpecialtyOf; Tools/Blender/hospital_eye_*.py): the refraction unit (the exam chair with
        // its stand, the phoropter and the slit lamp), the acuity chart on the wall, the instrument table with the auto-refractor,
        // the trial lens cabinet; the optician's front desk, the fitting table, the wall of glasses frames, the frame tower
        EyeExamUnit, VisionChart, EyeInstrumentTable, TrialLensCabinet, OpticalReception, FittingTable, FrameDisplayWall, FrameDisplayTower,
        // the two clinics' labs, imaging, theatres and recovery (Tools/Blender/hospital_dental_lab/imaging.py, hospital_eye_lab/
        // diagnostics.py, hospital_day_surgery.py): the dental technician's double bench, the plaster corner, the milling machine;
        // the panoramic X-ray and the seated cone-beam CT; the optician's glazing bench, the lens edger, the rack of job trays; the
        // OCT, the fundus camera and the perimeter on their instrument tables; the ophthalmic microscope and the cataract machine;
        // the recovery recliner
        DentalLabBench, PlasterUnit, MillingUnit, PanoramicXray, CbctScanner, GlazingBench, LensEdger, LensTrayRack,
        OctTable, FundusTable, VisualFieldAnalyzer, OphthalmicMicroscope, PhacoMachine, RecoveryRecliner,
        // a general hospital's specialists (HospitalPosts; Tools/Blender/hospital_doctors_a/b/c.py): the cardiologist's ECG machine on its
        // trolley, the ultrasound scanner, the dermatologist's magnifying lamp; the ENT doctor's chair and treatment unit, the
        // paediatrician's changing table with its scale; the orthopaedist's skeleton and plaster trolley, the physiotherapist's wall bars
        EcgCart, UltrasoundMachine, MagnifierLamp, EntChair, EntUnit, BabyScale, AnatomySkeleton, PlasterTrolley, WallBars,
        // a general hospital's wards (Tools/Blender/hospital_ward_bed.py, hospital_ward_bay.py): a bed bay's length of wall — the
        // panel and the service strip over it, end to end with the next —, the bedside locker, the curtain pushed together at the
        // bed's head; the visitor's sofa, the television on its wall arm, the patient's wardrobe
        WardHeadwall, BedsideLocker, BedCurtainOpen, WardSofa, WardTv, WardWardrobe }

    /// <summary>The house's main job, optional, known from the sewer already: a vault behind three locks, or a hostage in a cage.</summary>
    public enum ObjectiveKind : byte { None, Vault, Hostage, Conspiracy }

    /// <summary>The vault's three locks, one console each (in the order of <see cref="LevelLayout.VaultConsoles"/>).</summary>
    public enum VaultGame : byte { Dial, Switches, Sequence }

    /// <summary>What a security terminal does: show the house's cameras, hack robots and devices from afar, unlock the storage room's door, or show the whole building's map (<see cref="TerminalKind.Map"/>: the only map the players have), or overflow one charging room's docks (<see cref="TerminalKind.Overload"/>: burns the robots resting on them, once).</summary>
    public enum TerminalKind : byte { Cameras, Hacking, Doors, Map, Overload }

    /// <summary>
    /// Where a worker leaves loot in the storage room (<see cref="LevelLayout.StorageDrops"/>): on a shelf's bottom board
    /// (faced square on: <see cref="Facing"/> points from the robot at the shelf) or on the floor of the pile (any side).
    /// </summary>
    public struct StorageDrop
    {
        public Vector3 Spot;
        public Vector3 Facing { get; init; }
        public bool Shelf { get; init; }
    }

    public struct PropPlacement
    {
        public PropKind Kind;
        public Vector3 Position;
        public float RotationY { get; init; }
        /// <summary>Which model of its kind stands here: the one that opens (0), a broken one or a look-alike with nothing to open (<see cref="PropLooks"/>).</summary>
        public byte Look;
    }

    public struct RobotSpawn
    {
        public RobotKind Kind;
        public int Floor;
        public Vector3 Position;
        public Quaternion Rotation;
        /// <summary>Rests at a charging dock (here, facing <see cref="Rotation"/>) until an alarm (new enemy mode guards).</summary>
        public bool Docked;
    }

    /// <summary>Laser gate patterns: one low beam, three blinking beams, one moving beam (from the third house on).</summary>
    public enum LaserPattern : byte { Low, Blinking, Moving }

    public struct LaserSpot
    {
        public LaserPattern Kind;
        /// <summary>The doorway it is in (index in <see cref="LevelLayout.Doorways"/>).</summary>
        public int Doorway { get; init; }
    }

    /// <summary>
    /// A staircase in the corner of a room: it starts on <see cref="Floor"/> and arrives on Floor + 1 in the same corner
    /// (where the slab has a hole). <see cref="Origin"/> is the corner point (world x/z), <see cref="Corner"/> (±1, ±1)
    /// which corner of the room it is: the stair lies towards −Corner from the origin.
    /// </summary>
    public struct Stair
    {
        public int Floor;
        public Vector2 Origin { get; init; }
        public Vector2Int Corner { get; init; }
        /// <summary>The flights run along the other wall of the corner (the mirror image of the usual staircase).</summary>
        public bool Flip { get; init; }
        /// <summary>
        /// One of a stairwell's flights stacked floor over floor (the apartment block): thin flights over a half landing, the
        /// slab above cut only over them (<see cref="StairHoles.HoleOf"/>), its floor landing where the next one starts.
        /// </summary>
        public bool Stacked { get; init; }
        /// <summary>The room it starts in and the room it arrives in (plan ids).</summary>
        public int Room { get; init; }
        public int RoomAbove { get; init; }
    }

    /// <summary>An opening in a wall: a doorway, a vent, a slot, an open passage.</summary>
    public struct Doorway
    {
        public EdgeType Kind { get; init; }
        /// <summary>Bottom centre on the wall's centre line; the rotation's local X runs along the wall, Z across it.</summary>
        public Vector3 Position;
        public Quaternion Rotation;
        public float Width;
        public int Floor { get; init; }
        public int RoomA { get; init; }
        public int RoomB { get; init; }
        public int Wall { get; init; }
        public bool Exterior { get; init; }
        /// <summary>A vent under the ceiling, climbed to by the crates under it (<see cref="PlanOpening.High"/>).</summary>
        public bool High { get; init; }
        /// <summary>A hospital's main entrance or its ambulances' (<see cref="PlanOpening.Street"/>).</summary>
        public StreetDoor Street { get; init; }
    }

    /// <summary>Pure data describing a generated building. Identical on every peer for the same seed.</summary>
    public class LevelLayout
    {
        public int Seed { get; init; }
        public int LevelIndex { get; init; }
        public int Floors { get; init; }
        /// <summary>Team size the house was generated for (a bigger team gets a bigger house).</summary>
        public int Players { get; init; } = 1;
        /// <summary>The floor plan: rooms of any size and shape, walls, openings, atriums.</summary>
        public HousePlan Plan { get; init; }
        /// <summary>What the mass of the building is (bar, L, T, U, courtyard, H): for logs and the route panel.</summary>
        public string Mass = "";
        /// <summary>How the house is laid out, by name (PlanGenerator.Output.Scheme): each kind of house has its own.</summary>
        public string Scheme { get; init; } = "";
        /// <summary>Which variant of the plan was taken (0 = the first; more when earlier ones failed the walk check).</summary>
        public int PlanAttempt { get; init; }
        /// <summary>What kind of building this is (an office of some character, the hospital, the repair shop, the flats): its name, its feature.</summary>
        public HouseKind Kind { get; init; }
        /// <summary>The location's own plan laid the house out (<see cref="HouseKinds.OwnPlan"/>; not under the rooms test's every-type plan).</summary>
        public bool OwnPlan { get; init; }
        /// <summary>
        /// The kind the house is built and dressed as: its <see cref="Kind"/>, or an office where a location's own plan was
        /// not used (the rooms test) — the one source the plan-shaped rules ask (looks, doors, furniture by kind).
        /// </summary>
        public HouseKind PlanKind => OwnPlan || !HouseKinds.OwnPlan(Kind) ? Kind : HouseKind.Office;
        /// <summary>The lobby (plan room id): the hatch is in it.</summary>
        public int LobbyRoom { get; init; }
        public readonly List<Stair> Stairs = new();
        /// <summary>Every opening of the plan as a pose (doors between rooms, exterior doors, vents, slots, open passages).</summary>
        public readonly List<Doorway> Doorways = new();
        /// <summary>The mouth of the shaft up from the basement (the plant room's corner, else the lobby's): the team climbs up here.</summary>
        public Vector3 HatchPosition;
        /// <summary>
        /// The basement the team arrives in (<see cref="Basement"/>): its frame's origin under the lobby, and where the team's
        /// stash is kept down there (<see cref="EntryHatch"/>; no hatch: the whole basement is the way back for the leave
        /// rule). <see cref="HatchPosition"/> is the shaft's mouth in the lobby (the generator keeps things away from it).
        /// </summary>
        public Vector3 EntryHatch;
        internal Vector3 BasementOrigin;
        /// <summary>The basement's turn (a multiple of 90°: its tunnel runs under the house) and the side of the shaft a climber steps off to (flat, unit).</summary>
        internal float BasementYaw;
        public Vector3 ShaftExit = Vector3.forward;
        /// <summary>The basement's frame (<see cref="Basement"/>).</summary>
        public BasementFrame Cellar => new(BasementOrigin, BasementYaw);
        /// <summary>The exit hatch (another room of the ground floor, far from the lobby): the team leaves by it.</summary>
        public Vector3 ExitHatchPosition;

        /// <summary>
        /// The two shafts down from the ground floor (3 x 3 plan cells each): the entry's to the basement and the exit's to the
        /// sewer's passage. Everything under the floor there — the slab, the ground plate, the city's asphalt — is cut open.
        /// </summary>
        public List<Rect> ShaftHoles => new()
        {
            new Rect(HatchPosition.x - Basement.ShaftHalf, HatchPosition.z - Basement.ShaftHalf, 2 * Basement.ShaftHalf, 2 * Basement.ShaftHalf),
            new Rect(ExitHatchPosition.x - Basement.ShaftHalf, ExitHatchPosition.z - Basement.ShaftHalf, 2 * Basement.ShaftHalf, 2 * Basement.ShaftHalf),
        };
        int m_ExitRoom = -1, m_EntryRoom = -1;
        /// <summary>The exit hatch's room (chosen once by the generator; its type is kept: <see cref="PlanRoom.Kept"/>), −1 = none.</summary>
        public int ExitRoom
        {
            get => m_ExitRoom >= 0 ? m_ExitRoom : Plan?.RoomAt(ExitHatchPosition + Vector3.up * 0.3f)?.Id ?? -1;
            set => m_ExitRoom = value;
        }
        /// <summary>The room the shaft down to the basement opens in (the plant room, else the lobby), −1 = none.</summary>
        public int EntryRoom
        {
            get => m_EntryRoom >= 0 ? m_EntryRoom : Plan?.RoomAt(HatchPosition + Vector3.up * 0.3f)?.Id ?? -1;
            set => m_EntryRoom = value;
        }
        public readonly List<Vector3> PlayerSpawns = new();
        public readonly List<Vector3> ItemSpots = new();
        public readonly List<Vector3> PatrolPoints = new();
        public readonly List<Pose> CameraSpots = new();
        public readonly List<LaserSpot> LaserSpots = new();
        /// <summary>The inner doors: each one's doorway (index in <see cref="Doorways"/>); its place, width and rooms are the doorway's (<see cref="DoorwayOf"/>).</summary>
        public readonly List<int> AutoDoors = new();

        /// <summary>The doorway the door <paramref name="door"/> (index in <see cref="AutoDoors"/>) stands in.</summary>
        public Doorway DoorwayOf(int door) => Doorways[AutoDoors[door]];

        /// <summary>
        /// The door in this doorway (one is put there if it has none), never locked for hacking and with no laser in it:
        /// a door of its own (the vault's, the storage room's, a key door). Its index in <see cref="AutoDoors"/>.
        /// </summary>
        public int EnsureDoor(int doorway)
        {
            int door = AutoDoors.IndexOf(doorway);
            if (door < 0)
            {
                AutoDoors.Add(doorway);
                door = AutoDoors.Count - 1;
            }
            LockedDoors.Remove(door);
            LaserSpots.RemoveAll(x => x.Doorway == doorway);
            return door;
        }
        /// <summary>Each door's kind, the way it opens and its hinges (<see cref="DoorRules.Plan"/>; parallel to <see cref="AutoDoors"/>).</summary>
        public readonly List<DoorSpec> DoorLooks = new();
        /// <summary>Indices into <see cref="AutoDoors"/> that are locked: players hack them open, robots pass.</summary>
        public readonly HashSet<int> LockedDoors = new();
        /// <summary>Security terminals: index in <see cref="Props"/> (a desk turned into a console) and what it does.</summary>
        public readonly List<(int prop, TerminalKind kind)> Terminals = new();
        /// <summary>Terminals standing as a kiosk (no desk was left for them: the apartment block's map terminals) — the props of <see cref="Terminals"/>.</summary>
        public readonly HashSet<int> KioskTerminals = new();
        /// <summary>
        /// The storage room (plan id, -1 if none: <see cref="StorageRoom"/>): its only doorway (index in <see cref="Doorways"/>),
        /// its door (in <see cref="AutoDoors"/>; locked for players, robots pass), the door terminal (in <see cref="Props"/>,
        /// -1: the door is open from the start).
        /// </summary>
        public int StorageRoom = -1, StorageDoor = -1;
        internal int StorageDoorway = -1, StorageTerminal = -1;
        /// <summary>The auto repair shop's paint booth doorway (index in <see cref="Doorways"/>, widened for a car) and its big sliding door (in <see cref="AutoDoors"/>).</summary>
        public int BoothDoorway = -1;
        internal int BoothDoor = -1;
        /// <summary>Where the workers leave loot in the storage room: shelves and the pile.</summary>
        public readonly List<StorageDrop> StorageDrops = new();
        /// <summary>What each room type allows (<see cref="BuildingSettings.RoomTypeRules"/>): loot sizes and bonuses read it.</summary>
        internal RoomRule[] RoomRules;
        /// <summary>The hidden room (plan id; its entrances are <see cref="EdgeType.Illusion"/>), -1 if none.</summary>
        public int HiddenRoom = -1;
        /// <summary>
        /// The apartment block: the flat the shelter map is hidden in (−1: no map in this house), the room of it to look in
        /// first and a spot on its floor where the map lies when no cupboard of the flat can hold it (HouseFeatures.PlanShelterMap).
        /// </summary>
        public int MapFlat = -1, MapRoom = -1;
        public Vector3 MapSpot;

        /// <summary>The nominal width of the doorway the auto door <paramref name="i"/> stands in (a flat's bathroom: a narrow one).</summary>
        public float DoorWidthOf(int i)
        {
            float width = i >= 0 && i < AutoDoors.Count ? DoorwayOf(i).Width : 0f;
            return width > 0.5f ? width : LevelMetrics.DoorWidth;
        }
        /// <summary>Steps from the lobby per room id over the building's own ways (<see cref="RoomDepth"/>; −1 not reached).</summary>
        internal int[] RoomSteps;
        int m_DeepestSteps = -1;

        /// <summary>How deep a room lies: 0 the lobby … 1 the deepest room (<see cref="RoomDepth.Share"/>).</summary>
        public float DepthShare(int room)
        {
            if (RoomSteps == null || room < 0 || room >= RoomSteps.Length) return 0f;
            if (m_DeepestSteps < 0) { m_DeepestSteps = 1; foreach (int s in RoomSteps) m_DeepestSteps = Mathf.Max(m_DeepestSteps, s); }
            return RoomSteps[room] < 0 ? 1f : RoomSteps[room] / (float)m_DeepestSteps;
        }
        /// <summary>The danger zone of every room by id (<see cref="DangerZones"/>); null before the zones are assigned.</summary>
        public DangerZone[] Zones;
        /// <summary>The zone of a room (yellow where there are no zones: the rules before them; green outside any room).</summary>
        public DangerZone ZoneOf(int room) => Zones == null ? DangerZone.Yellow : room < 0 || room >= Zones.Length ? DangerZone.Green : Zones[room];
        /// <summary>The zone of the room at a point.</summary>
        public DangerZone ZoneAt(Vector3 p) => ZoneOf(RoomAt(p + Vector3.up * 0.3f)?.Id ?? -1);
        /// <summary>Per room by id: a dead room under water (else a dead room is ruined); null before the zones.</summary>
        public bool[] Flooded;
        /// <summary>The room is dead (<see cref="DangerZone.Dead"/>) and under water.</summary>
        public bool IsFlooded(int room) => Flooded != null && room >= 0 && room < Flooded.Length && Flooded[room];
        /// <summary>Doors locked with a key block, and where each key lies (<see cref="HouseFeatures.KeyDoors"/>).</summary>
        public readonly List<KeyDoor> KeyDoors = new();
        /// <summary>The safes that open with a code typed on their keypad, and their notes (<see cref="SafeCodes"/>).</summary>
        public readonly List<CodeSafe> CodeSafes = new();

        /// <summary>The code safe that is prop <paramref name="prop"/>, or null (a safe with a dial, or not a safe).</summary>
        public CodeSafe? CodeSafeOf(int prop)
        {
            foreach (var c in CodeSafes) if (c.Prop == prop) return c;
            return null;
        }
        /// <summary>Searchable crates: indices in <see cref="Props"/>.</summary>
        public readonly List<int> Crates = new();
        /// <summary>The location's point of interest: index in <see cref="Props"/>, -1 if none.</summary>
        public int PointOfInterest = -1;
        /// <summary>The house's main job (<see cref="HouseFeatures.Objective"/>).</summary>
        public ObjectiveKind Objective;
        /// <summary>Vault: its room (plan id), its only door (index in <see cref="AutoDoors"/>), where its treasure lies.</summary>
        public int VaultRoom = -1, VaultDoor = -1;

        /// <summary>The conspiracy theorist's room (<see cref="ConspiracyRoom"/>), −1 = none: its doors boarded up for good, the way in a hatch in the floor of the room over it.</summary>
        public int SealedRoom = -1;
        /// <summary>The hatch over the sealed room: its middle on the floor upstairs, and its turn (the climber steps off to its +Z).</summary>
        public Vector3 SealedHatch;
        public float SealedHatchYaw;
        /// <summary>The way up and down the ladder under the hatch (as <see cref="Basement.ClimbPath"/>: the foot, the column's bottom and top, off upstairs).</summary>
        public Vector3[] SealedClimb;
        /// <summary>The hatch's two code locks: the code of each (<see cref="ConspiracyRoom.Alphabets"/>: letters, then digits).</summary>
        public readonly int[] SealedCodes = new int[2];
        /// <summary>The notes of the hatch's codes: <see cref="CodeSafe.Prop"/> is the lock (0, 1) the note opens.</summary>
        public readonly List<CodeSafe> SealedNotes = new();
        /// <summary>The sealed room's boarded doors (indices in <see cref="AutoDoors"/>): shut for good, for players and robots alike.</summary>
        public readonly HashSet<int> BoardedDoors = new();
        /// <summary>What lies in the sealed room: the upgraded start item, the blueprint (spots), and where the clothes hang (with its turn in w).</summary>
        public readonly List<Vector3> SealedLoot = new();
        public Vector4 SealedClothes;
        /// <summary>The hole under the hatch (the slab over the sealed room is cut open there).</summary>
        public Rect SealedHole => new(SealedHatch.x - Basement.ShaftHalf, SealedHatch.z - Basement.ShaftHalf, 2 * Basement.ShaftHalf, 2 * Basement.ShaftHalf);
        /// <summary>A point in the vault (robots do not get in before the team opens it).</summary>
        public bool IsVault(Vector3 p) => VaultRoom >= 0 && RoomAt(p + Vector3.up * 0.3f)?.Id == VaultRoom;
        /// <summary>Vault: its doorway (index in <see cref="Doorways"/> and the plan's openings).</summary>
        public int VaultDoorway = -1;
        public readonly List<Vector3> VaultTreasure = new();
        /// <summary>The yaw of each <see cref="VaultTreasure"/> lying on a shelf (its long side along the shelf); none: any.</summary>
        public readonly List<float> VaultTreasureYaw = new();
        /// <summary>
        /// Vault: its lock panels on the walls of the rooms next to it (the face of the wall at hand height, facing into
        /// the room); the n-th is <see cref="VaultGame"/> n.
        /// </summary>
        public readonly List<Pose> VaultConsoles = new();
        /// <summary>Hostage: the cage (index in <see cref="Props"/>) and the guard carrying its key (index in <see cref="RobotSpawns"/>).</summary>
        public int Cage = -1, KeyCarrier = -1;
        /// <summary>Hostage, and no robot to carry the key: where it lies instead.</summary>
        public Vector3 CageKeySpot;
        public Location Location => HouseFeatures.LocationOf(Kind);
        public readonly List<RobotSpawn> RobotSpawns = new();
        /// <summary>
        /// The robots' charging rooms (human rooms they took over, <see cref="Level.ChargingRooms"/>): one in the workshop, one
        /// in the core where the house has room for them; their docks (the guards and the core's robots rest there).
        /// </summary>
        public readonly List<int> ChargingRooms = new();
        /// <summary>What each charging room was before the robots took it (its remnant shows it).</summary>
        public readonly Dictionary<int, RoomType> ChargingFrom = new();
        public readonly List<Pose> ChargingDocks = new();
        /// <summary>The room is one of the charging rooms.</summary>
        public bool IsChargingRoom(int room) => room >= 0 && ChargingRooms.Contains(room);
        /// <summary>The hostage's cage stands in the room (the main job's: never a dead room, always guarded).</summary>
        public bool HoldsCage(int room)
        {
            foreach (var p in Props)
                if (p.Kind == PropKind.Cage && RoomAt(p.Position + Vector3.up * 0.3f)?.Id == room) return true;
            return false;
        }
        /// <summary>The charging room a dock (one of <see cref="ChargingDocks"/>) stands in, −1 none.</summary>
        public int RoomOfDock(Pose dock) => RoomAt(dock.position + Vector3.up * 0.3f)?.Id ?? -1;
        /// <summary>Each overload terminal (its prop in <see cref="Terminals"/>) → the charging room whose docks it burns.</summary>
        public readonly Dictionary<int, int> OverloadRooms = new();
        /// <summary>Where the servants keep knocked-out players (<see cref="Prison"/>): its room (−1 none) and the spots on its floor.</summary>
        internal int PrisonRoom = -1;
        /// <summary>What the prison's room was before the robots took it (<see cref="Prison.Ensure"/>); null: it was built as one, or is still what it was.</summary>
        internal RoomType? PrisonFrom;
        public readonly List<Vector3> PrisonSpots = new();
        /// <summary>Rooms guarded by traps (<see cref="Wards"/>), new enemy mode.</summary>
        public readonly List<int> WardedRooms = new();
        /// <summary>Rooms whose floor is laid with sensors (<see cref="LiveFloorPlan"/>).</summary>
        public readonly List<int> LiveFloors = new();
        /// <summary>The crawl ducts in each storey's ceiling void (index = the storey under it), <see cref="VentPlan"/>.</summary>
        public readonly List<VentNet> Vents = new();
        /// <summary>Where the pieces of the ways up to the grates stand: never turned into a terminal or anything else.</summary>
        public readonly List<Vector3> ClimbPieces = new();
        public bool IsClimbPiece(Vector3 p)
        {
            foreach (var c in ClimbPieces) if ((c - p).sqrMagnitude < 0.01f) return true;
            return false;
        }
        public readonly List<PropPlacement> Props = new();
        public Bounds BuildingBounds;
        /// <summary>The open air round the house and between its wings (the gas is drawn by it), null without a plan; measured at the first call.</summary>
        public OpenAir OpenAir => m_OpenAir ??= Plan != null ? new OpenAir(Plan) : null;
        OpenAir m_OpenAir;
        /// <summary>Most windows on the facade (<see cref="LevelGeometry.WindowSpots"/>), −1 = wherever one fits.</summary>
        internal int WindowLimit = -1;
        /// <summary>Dark rooms have dim lamps (<see cref="DimShare"/> of the usual brightness) instead of none.</summary>
        public bool DarkRoomsDim;
        public float DimShare = 0.3f;
        /// <summary>The basement's lamps (below <see cref="Ground"/>), share of the usual brightness.</summary>
        public float BasementLight = 0.45f;
        /// <summary>The settings of the soft warm light; whether this house has it — <see cref="RoomLighting.MoodOf"/>.</summary>
        internal LightMood Mood = new();
        /// <summary>The ceiling grid's settings; null: the house hangs the old lamps (<see cref="CeilingGrid.Hangs"/>).</summary>
        public CeilingGridSettings Ceiling;

        /// <summary>Size of the building's bounding box, metres (x, z).</summary>
        public float SizeX => Plan != null ? Plan.SizeX : 0f;
        public float SizeZ => Plan != null ? Plan.SizeZ : 0f;

        public IReadOnlyList<PlanRoom> Rooms => Plan.Rooms;
        public PlanRoom Lobby => Plan.Rooms[LobbyRoom];

        /// <summary>Floor area of the whole house in "old rooms" (100 m² each): counts of guards and loot scale with it.</summary>
        public float RoomUnits
        {
            get
            {
                // rooms only: corridors and stair halls never count
                float a = 0f;
                foreach (var r in Plan.Rooms) if (r.Type is not (RoomType.Corridor or RoomType.Hall)) a += r.Area;
                return a / 100f;
            }
        }

        /// <summary>Floor area of the whole house, m² (all floors, corridors too): what the guards, the loot and the reinforcements are counted by.</summary>
        public float FloorArea
        {
            get
            {
                float a = 0f;
                foreach (var r in Plan.Rooms) a += r.Area;
                return a;
            }
        }

        public static float FloorY(int floor) => floor * LevelMetrics.FloorHeight;

        /// <summary>The street's floor (<see cref="HousePlan.Ground"/>): 1 over the apartment block's basement, else 0.</summary>
        public int Ground => Plan != null ? Plan.Ground : 0;

        /// <summary>
        /// A room under the street (the apartment block's technical basement, <see cref="Ground"/>): bare concrete, pipes and
        /// bulbs, crates and drums — none of the finish and furniture of the floors above (the user, 2026-12-18).
        /// </summary>
        public bool InBasement(PlanRoom room) => room != null && room.Floor < Ground;

        /// <summary>The street's height: the yard, the pavements and the city stand on it.</summary>
        public float GroundY => FloorY(Ground);

        /// <summary>A floor's number as a resident says it: the street's floor is 1, the one under it −1.</summary>
        public static int FloorNumber(int floor, int ground) => floor >= ground ? floor - ground + 1 : floor - ground;

        public static int FloorOf(float y) => Mathf.Max(0, Mathf.FloorToInt((y + 0.75f) / LevelMetrics.FloorHeight));

        /// <summary>The house's lifts (<see cref="HousePlan.Lifts"/>): each has its cab and a doorway on every landing.</summary>
        public IReadOnlyList<PlanLift> Lifts => Plan != null ? Plan.Lifts : System.Array.Empty<PlanLift>();

        /// <summary>The room is a hospital's lift lobby (<see cref="LiftPlanner"/>): its lifts are a way between the floors, so no lock shuts it and no hatch takes its floor.</summary>
        public bool IsLiftLobby(int room)
        {
            if (room < 0 || Plan.Rooms[room].Type != RoomType.Hall) return false;
            foreach (var d in Doorways) if (d.Kind == EdgeType.Lift && (d.RoomA == room || d.RoomB == room)) return true;
            return false;
        }

        /// <summary>A lift's well lies under this rectangle (x, z; the same on every floor).</summary>
        public bool OverLiftWell(Rect area)
        {
            foreach (var lift in Lifts) if (lift.Area.Overlaps(area)) return true;
            return false;
        }

        /// <summary>The room at <paramref name="p"/> (its floor from p.y), or null between rooms / outside.</summary>
        public PlanRoom RoomAt(Vector3 p) => Plan?.RoomAt(p);

        /// <summary>Center of the room containing <paramref name="p"/> (at the height of p's floor); p itself outside rooms.</summary>
        public Vector3 RoomCenterAt(Vector3 p)
        {
            var r = RoomAt(p);
            return r != null ? r.Center : new Vector3(p.x, FloorY(FloorOf(p.y)), p.z);
        }

        /// <summary>
        /// The rectangular part of the room at <paramref name="p"/> it stands in (world x/z): what a wall crawler walks
        /// around and a ceiling vacuum sweeps. A 10 × 10 m square around p outside rooms.
        /// </summary>
        public Rect RoomRectAt(Vector3 p)
        {
            // a pen of the cheat's robot zoo is its robot's room, and so is the cheat's ward its nurse's
            if (CheatRoomAt(p, out var own, out _)) return own;
            var r = RoomAt(p);
            if (r == null) return new Rect(p.x - 5f, p.z - 5f, 10f, 10f);
            var q = new Vector2(p.x, p.z);
            foreach (var c in r.Rects)
            {
                var w = new Rect(c.x * HousePlan.Res, c.y * HousePlan.Res, c.width * HousePlan.Res, c.height * HousePlan.Res);
                if (w.Contains(q)) return w;
            }
            return r.Bounds;
        }

        public bool IsDarkAt(Vector3 p)
        {
            var r = RoomAt(p);
            return r != null && r.Dark;
        }

        /// <summary>Below this height a point is underground (the basement and its tunnels, the sewer): never in the street's gas, never on the map.</summary>
        public const float Underground = -1.5f;
        /// <summary>A lamp lower than this hangs under the lowest floor, in a shaft or below it (a shaft's top lamp is over <see cref="Underground"/>).</summary>
        public const float UnderFloors = -0.5f;

        /// <summary>The furniture showroom of the cheat panel, once built here (<see cref="FurnitureShowroom"/>): its platform and its height; no gas on it.</summary>
        [System.NonSerialized] public Rect Showroom;
        [System.NonSerialized] public float ShowroomY;

        /// <summary>The robot zoo of the cheat panel, once built here (<see cref="RobotZoo"/>): its platform, its pens (inside, x/z) and their floor's height.</summary>
        [System.NonSerialized] public Rect Zoo;
        [System.NonSerialized] public readonly List<Rect> Pens = new();
        [System.NonSerialized] public float PensY;

        /// <summary>The nurse's ward of the cheat panel, once built here (<see cref="NurseWard"/>): its platform, its room (inside, x/z) and their floor's height.</summary>
        [System.NonSerialized] public Rect WardArea, Ward;
        [System.NonSerialized] public float WardY;

        /// <summary>
        /// The room of a cheat platform the point is in — a pen of the robot zoo, the nurse's ward — and its floor's height:
        /// the whole world of the robot put there (its rounds, its navmesh).
        /// </summary>
        public bool CheatRoomAt(Vector3 p, out Rect room, out float y)
        {
            if (Pens.Count > 0 && p.y > PensY - 1f && RobotZoo.PenAt(Pens, p) is int pen && pen >= 0)
            {
                room = Pens[pen];
                y = PensY;
                return true;
            }
            if (Ward.width > 0f && p.y > WardY - 1f && Ward.Contains(new Vector2(p.x, p.z)))
            {
                room = Ward;
                y = WardY;
                return true;
            }
            room = default;
            y = 0f;
            return false;
        }

        /// <summary>Inside the building footprint (gas is everywhere else, a courtyard too).</summary>
        public bool IsInside(Vector3 p)
        {
            if (p.y < Underground) return true; // the basement, its tunnels and the sewer under it: no gas down there
            if (Showroom.width > 0f && p.y > ShowroomY - 1f && Showroom.Contains(new Vector2(p.x, p.z))) return true; // the cheat's furniture showroom
            if (Zoo.width > 0f && p.y > PensY - 1f && Zoo.Contains(new Vector2(p.x, p.z))) return true;               // and its robot zoo
            if (WardArea.width > 0f && p.y > WardY - 1f && WardArea.Contains(new Vector2(p.x, p.z))) return true;     // and its nurse's ward
            if (Basement.Contains(Cellar, p)) return true;
            if (Plan == null) return false;
            // (a balcony is outside: the gas is out there too, its clock runs as on the street; so is a roof terrace — a floor
            // smaller than the one below: inside is the point's own floor's, from its height)
            int f = Mathf.Clamp(FloorOf(p.y), 0, Plan.Floors - 1);
            var c = HousePlan.CellOf(new Vector2(p.x, p.z));
            return Plan.KindAt(f, c.x, c.y) is CellKind.Room or CellKind.Pocket or CellKind.Void;
        }

        /// <summary>
        /// Two points see and hear each other across floors only through a void (an atrium): every floor boundary the
        /// straight line crosses has no slab there. On one floor: true.
        /// </summary>
        public bool OpenBetweenFloors(Vector3 a, Vector3 b)
        {
            int fa = FloorOf(a.y), fb = FloorOf(b.y);
            if (fa == fb) return true;
            if (Plan == null) return false;
            int lo = Mathf.Min(fa, fb), hi = Mathf.Max(fa, fb);
            for (int f = lo + 1; f <= hi; f++)
            {
                float y = FloorY(f) - LevelMetrics.SlabThickness / 2f;
                float t = Mathf.Abs(b.y - a.y) < 1e-4f ? 0f : (y - a.y) / (b.y - a.y);
                var p = Vector3.Lerp(a, b, Mathf.Clamp01(t));
                var c = HousePlan.CellOf(new Vector2(p.x, p.z));
                if (Plan.KindAt(f, c.x, c.y) != CellKind.Void) return false;
            }
            return true;
        }

        /// <summary>Rooms reachable from a room in one step (doors, open passages, stairs). Vents are for crouching players only.</summary>
        public IEnumerable<int> Neighbours(int room)
        {
            foreach (var d in Doorways)
            {
                if (d.Kind is not (EdgeType.Door or EdgeType.Open or EdgeType.Breach)) continue;
                if (d.RoomA == room && d.RoomB >= 0) yield return d.RoomB;
                else if (d.RoomB == room && d.RoomA >= 0) yield return d.RoomA;
            }
            foreach (var s in Stairs)
            {
                if (s.Room == room) yield return s.RoomAbove;
                else if (s.RoomAbove == room) yield return s.Room;
            }
        }

        /// <summary>Where to stand to walk up a staircase (in front of its first step) and where it arrives on the floor above.</summary>
        public static (Vector3 bottom, Vector3 top) StairEnds(Stair s) =>
            (StairGeometry.ToWorld(s, new Vector3(LevelMetrics.StairSize + 0.6f, 0.05f, (StairGeometry.LaneA0 + StairGeometry.LaneA1) / 2f)),
             StairGeometry.ToWorld(s, new Vector3(LevelMetrics.StairSize + 0.6f, LevelMetrics.FloorHeight + 0.05f, (StairGeometry.LaneB0 + StairGeometry.LaneB1) / 2f)));

        /// <summary>Is a point within <paramref name="margin"/> of a staircase going up from or arriving on <paramref name="floor"/>?</summary>
        public bool NearStair(int floor, Vector3 p, float margin)
        {
            foreach (var s in Stairs)
            {
                if (s.Floor != floor && s.Floor + 1 != floor) continue;
                if (StairHoles.StairArea(s, margin).Contains(new Vector2(p.x, p.z))) return true;
            }
            return false;
        }
    }
}
