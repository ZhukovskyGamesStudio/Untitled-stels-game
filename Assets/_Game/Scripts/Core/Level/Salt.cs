namespace Stealth.Level
{
    /// <summary>
    /// The salts of the seeded streams that are not a <see cref="RandomChannel"/> (<c>LevelRandom.Mix(seed, Salt.X, index)</c>):
    /// one name, one value, one purpose — two streams with the same salt and index would draw the same numbers
    /// (<c>LevelRandomTests.SaltsAreDistinct</c>). A new stream takes a new salt here.
    /// </summary>
    public static class Salt
    {
        // the house and its plan
        public const int HouseKind = 0x4B1D, HouseKindSeed = 0x5EED, HouseTitle = 0x4E41, HouseSize = 0x512E, Program = 0x9206, PlanAttempt = 0xBAD;
        public const int Furniture = 0xF0E, Morgue = 0x3069, ClinicLab = 0x1AB5, Pharmacy = 0x9A4C, Icu = 0x1C0B, IcuRoom = 0x1C0D, Archive = 0xA2C1, Scanner = 0x5CA7, Treatment = 0x7EA7, ClinicLounge = 0x10C6, Specialty = 0x5BEC, StorageRoom = 0x5702, RaisedVents = 0x4856, Terminals = 0x7E41, Locks = 0x10C4;
        public const int ChargingRoom = 0xC4A6, Wards = 0x3A2D, Vents = 0x7E47, VentLids = 0x6A7E, VentClimbs = 0xC1B, Risers = 0x715E, ExtraStairs = 0x57E2, HospitalProfile = 0x4057, HospitalEntrance = 0x4058, Porch = 0x4059, HospitalLifts = 0x405A, HospitalFinish = 0x405B, HospitalPosts = 0x405D, HospitalNames = 0x4061, SignWear = 0x405F, FormerRooms = 0x4060, WardLayout = 0x4062, Landmarks = 0x1A4D, LightCourt = 0x1A4E;
        public const int Utilities = 0x51E7, City = 0xC17E, CityDetail = 0xC1D7, Decor = 0x0DECA7, StreetDoors = 0xD00E;
        // the house's own grounds: paths, car parks, lawns, trees, fences (YardPlan; one stream per step: index = the step)
        public const int Yard = 0x7A2D;
        public const int Railings = 0x57A1, StairLooks = 0x57A3, PropVariants = 0x7A21, SpiderWebs = 0x5E8, SpiderWebLook = 0x5E9, Screens = 0x5C4E, Pictures = 0x91C7, Ruins = 0x2B1C, RoomLooks = 0x100C, WallThings = 0x7B19;
        // the special places and the main job
        public const int ShelterMap = 0x3A9E, HideRoom = 0x41DE, KeyDoors = 0x6E7D, Crates = 0xC7A7, CrateContents = 0xC7A8, TheoristFlat = 0x7E0F;
        public const int PointOfInterest = 0x9017, Reinforcements = 0x4E1F, AlarmSpeakers = 0xA1A5;
        // the hostage: a person made like a player's (looks, outfit) and its voice's pitch
        public const int HostageLook = 0x405E;
        public const int Objective = 0x0B7E, ObjectiveFinish = 0x0B81, VaultTreasure = 0x0B82;
        public const int SafeCode = 0x5AFE, VaultConsoleCode = 0x0C05;
        // code safes: which safes take a keypad and their codes; where their notes lie
        public const int CodeSafes = 0xC0DE, CodeNotes = 0xC0D7, SafeLoot = 0x5AF1, DrugCodes = 0xD2C0;
        // the sewer
        public const int Sewer = 0x5E3E, SewerHall = 0x5E4A, CampPeople = 0xCA3C, Stalls = 0x5A11, StallDeals = 0x5A12, StallTrade = 0x5A13, StallPeople = 0x5A14, CarUnload = 0xCA60, CarLoad = 0xCA61, RouteFuel = 0xF0E1, RouteLate = 0x1A7E, RouteApart = 0x1A7F, Conspiracy = 0xC0A5, ConspiracyNotes = 0xC0A6;
        // crafting: the run's recipes, what breaks at a failed combine, the blueprints and chess pieces of a house, what an unscrewed device drops
        public const int Recipes = 0xC4AF, CraftBreak = 0xC4B0, Blueprints = 0xB1E9, ChessPieces = 0xC4E5, Unscrewed = 0x5C3E;
        // the car upgrade bench: the run's recipe of every upgrade and level
        public const int CarUpgrades = 0xCA67;
        public const int Cassettes = 0xCA55;
        // where a house's reactor part lies (the camp's reactor, M11)
        public const int ReactorPart = 0x7EAC;
        // the danger zones of a house (per room), which traps stay in green rooms, the kind of a robot by its room's zone
        public const int DangerZones = 0xDA26, GreenTraps = 0xDA27;
        // the dead parts of a house (ruined or flooded rooms) and the renegades that live there
        public const int DeadZones = 0xDA28, DeadRenegades = 0xDA29;
        // which room with a hospital bed a nurse keeps as her bay (SecurityPlanner.BayFor)
        public const int NurseBays = 0x4B4E;
        // which of a kind's looks a robot wears (RobotRoster.LookOf: the nurse's two)
        public const int RobotLooks = 0x4C4B;
        // which pieces of a room the robots swapped for their own (Furnisher.ZoneSwap)
        public const int ZoneFurniture = 0xDA2A;
        // which muddle a player wakes with in the nurse's bed
        public const int Muddle = 0x3D1E;
        // the order of the after-effects a player wakes from the nurse's bed with, round by round (AilmentRules.WakeWith)
        public const int Sedation = 0x5ED4;
        // which way a wall a driller broke looks (the ruin frame's variant)
        public const int WallBreaks = 0xB4EA;
        // the furniture's filler (PropFiller): which look a set shows
        public const int FillerLook = 0xF112;
        // which of the vault's shelf places its treasure takes (HouseFeatures.ShelveTreasure)
        public const int VaultShelves = 0x0B83;
        // where each bullet of a gunner's burst goes round its aim (MinigunRules.Offset)
        public const int GunSpread = 0x6A11;
        // when a player with hurt lungs coughs (TraumaRules.Coughs)
        public const int Cough = 0xC0F6;
        // what of a room's ceiling grid burns as the house starts (CeilingGrid.StateOf)
        public const int CeilingStates = 0xCE11;
        // which fixture a room's ceiling grid hangs (CeilingGrid.FixtureOf)
        public const int CeilingFixtures = 0xCE12;
        // an abandoned house: which rooms and circuits have no power, which panels are dead, which one flickers (CeilingGrid)
        public const int CeilingPower = 0xCE13;
        public const int CeilingCircuits = 0xCE14;
        public const int CeilingBroken = 0xCE15;
        public const int CeilingFlicker = 0xCE16;
        // partly lit rooms: which of the rooms found lit burn their whole grid all the same (CeilingGrid.StateOf)
        public const int CeilingLitWhole = 0xCE17;
        // a hospital's brief (HospitalBrief): its size, its departments, which landmark first, the cores, the claimed rooms, the court, the dead parts
        public const int BriefSize = 0xB81A;
        public const int BriefDepartments = 0xB81B;
        public const int BriefLandmarks = 0xB81C;
        public const int BriefDanger = 0xB81D;
        public const int BriefClaims = 0xB81E;
        public const int BriefCourt = 0xB81F;
        public const int BriefDead = 0xB820;
        /// <summary>A hospital building's shape (<see cref="HospitalBuilding"/>).</summary>
        public const int BriefMass = 0xB821;
        /// <summary>Where a hospital is entered (<see cref="HospitalEntrance"/>).</summary>
        public const int BriefEntrance = 0x7172;
        /// <summary>What stands on the roof terraces (<see cref="TerraceDressing"/>), a stream a terrace.</summary>
        public const int TerraceDressing = 0x7E44;
        /// <summary>Which blow of its staff a guard strikes next (<see cref="Stealth.Enemies.BlowRules.Pick"/>).</summary>
        public const int StaffBlows = 0xB10C;
        /// <summary>What a nurse does while she waits, and which blow she shows next (<see cref="Stealth.Enemies.NurseTakes"/>).</summary>
        public const int NurseTakes = 0x4E47;
        /// <summary>When a listener changes between the floor, the walls and the ceiling (<see cref="Stealth.Enemies.BraceWay"/>).</summary>
        public const int ListenerWay = 0x7217;
        /// <summary>Which containers of a house are broken or look-alikes (<see cref="ContainerLooks"/>).</summary>
        public const int ContainerLooks = 0xB20C;
        /// <summary>How what lay in a piece of furniture flies when it is knocked open (<see cref="Stealth.Player.HitRules.Throw"/>).</summary>
        public const int KnockedOut = 0x4B0C;
        /// <summary>Which room of a house a player's echoing radio is heard from as well (<see cref="Stealth.Audio.RadioRules.EchoRoom"/>).</summary>
        public const int RadioEcho = 0x4AD0;
        /// <summary>The marks of use on a house (<see cref="HouseTraces"/>): this and the five after it, a stream a room's state, a wall, a switch, a room, a doorway, a wall's leak.</summary>
        public const int Traces = 0x72AC;
    }
}
