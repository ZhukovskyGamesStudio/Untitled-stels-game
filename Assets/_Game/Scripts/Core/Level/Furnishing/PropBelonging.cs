using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// Where a piece belongs: in a house of this kind, in a room of this type, and how many of it one room takes.
    /// </summary>
    public static class PropBelonging
    {
        /// <summary>
        /// How many of a kind one room takes (twice that in a hall of a room, over 70 m²): one water cooler, one clock, one
        /// safe… — three coolers along one wall read as a mistake, not as an office.
        /// </summary>
        /// <summary>
        /// Whether a piece belongs in a house of this kind at all (pure). The rooms' tables are the office's; a hospital
        /// shares its room types (a staff lounge, a lab, offices) but not their toys and workshop: no arcade machines,
        /// egg chairs or bean bags in its lounges, no robot arms, 3D printers or electronics in its labs.
        /// </summary>
        public static bool Belongs(HouseKind house, PropKind k) => house != HouseKind.Hospital || k is not (
            PropKind.ArcadeMachine or PropKind.Pinball or PropKind.Jukebox or PropKind.DartBoard or PropKind.BeanBag or PropKind.EggChair or
            PropKind.Hammock or PropKind.FloorCushions or PropKind.FloorLamp or PropKind.RobotArm or PropKind.RobotTable or PropKind.Printer3d or
            PropKind.ComponentShelf or PropKind.PartsCabinet or PropKind.ScopeCart);

        /// <summary>
        /// What a technical basement may have (<see cref="LevelLayout.InBasement"/>): not the finished interior's dressing —
        /// plants, the fire hose cabinet, boards, seats, coolers, clocks, sculptures (the user, 2026-12-18: «the basement must
        /// feel like a basement»).
        /// </summary>
        public static bool InBasement(PropKind k) => k is not (PropKind.Plant or PropKind.PlanterLarge or PropKind.FireCabinet
            or PropKind.NoticeBoard or PropKind.WaterCooler or PropKind.CoatRack or PropKind.Armchair or PropKind.DisplayCase
            or PropKind.WallClock or PropKind.HallBench or PropKind.DirectoryBoard or PropKind.Sculpture or PropKind.RoundBenchPlanter
            or PropKind.CoffeeTable or PropKind.FloorLamp or PropKind.UmbrellaStand or PropKind.CorridorBench or PropKind.Mailboxes);

        /// <summary>
        /// Whether a piece belongs in a room of this type in a house of this kind (pure): no office desk with its PC in a
        /// hospital's medical rooms, whatever table the room's furniture came from — their computer is the workstation on
        /// wheels, their desk the doctor's.
        /// </summary>
        public static bool BelongsIn(HouseKind house, RoomType room, PropKind k) =>
            house != HouseKind.Hospital
            || k is not (PropKind.Desk or PropKind.StandingDesk or PropKind.ExecutiveDesk or PropKind.SupervisorDesk)
            || room is not (RoomType.Imaging or RoomType.Infirmary or RoomType.Ward or RoomType.Operating or RoomType.NurseStation or RoomType.Lab or RoomType.Office or RoomType.Morgue or RoomType.Pharmacy or RoomType.IntensiveCare or RoomType.Archive
                or RoomType.CleanUtility or RoomType.DirtyUtility or RoomType.Prison);

        public static int CapOf(PropKind k) => k switch
        {
            PropKind.DoubleBed or PropKind.Wardrobe or PropKind.Dresser or PropKind.Bathtub or PropKind.HomeToilet or PropKind.BathVanity or
                PropKind.WashingMachine or PropKind.ShoeCabinet or PropKind.HallHooks or PropKind.Mailboxes or PropKind.ElevatorDoors => 1,
            PropKind.WaterCooler or PropKind.WallClock or PropKind.Safe or PropKind.Printer or PropKind.JanitorCart or PropKind.Jukebox or
                PropKind.DefibCabinet or PropKind.CoatRack or PropKind.Globe or PropKind.Lectern or PropKind.WeighingScale or PropKind.ChangingTable or
                PropKind.Shredder or PropKind.Sculpture or PropKind.UmbrellaStand or PropKind.Wheelchair or PropKind.VendingMachine or
                PropKind.HandDryer or PropKind.TowelDispenser or PropKind.Stove or PropKind.Dishwasher or PropKind.MonitorWall or PropKind.ProjectorScreen or
                PropKind.TvStand or PropKind.Flipchart or PropKind.MapBoard or PropKind.AlarmPanel or PropKind.DirectoryBoard or PropKind.LogoTotem or
                PropKind.MagazineRack or PropKind.DartBoard or PropKind.Fridge or PropKind.CoffeeMachine or PropKind.Copier or PropKind.Plotter or
                PropKind.RecyclingBins or PropKind.PantryCabinet or PropKind.MedicineCabinet or PropKind.CardCatalog or PropKind.BookCart or
                PropKind.MailCart or PropKind.LaundryCart or PropKind.HandTruck or PropKind.CrashCart or PropKind.ScopeCart or PropKind.Printer3d or
                PropKind.FumeHood or PropKind.VocalBooth or PropKind.DrumKit or PropKind.PowerCage or PropKind.CableMachine or PropKind.MatRack or
                PropKind.GamingCorner or PropKind.BarCounter or PropKind.KitchenSink or PropKind.MobileWhiteboard or PropKind.SofaPod or
                PropKind.DisplayCase or PropKind.CracUnit or PropKind.TapeLibrary or PropKind.TireChanger or PropKind.WheelBalancer or
                PropKind.AirCompressor or PropKind.WeldingCart or PropKind.EngineHoist or PropKind.CtScanner or PropKind.XrayMachine or
                PropKind.SurgicalTable or PropKind.AnesthesiaMachine or PropKind.NurseStationDesk or PropKind.ScrubSink or PropKind.MedFridge or
                PropKind.DoctorDesk or PropKind.MedWorkstation or PropKind.MorgueCooler or PropKind.MorgueCoolerSmall or PropKind.XrayViewer or PropKind.BiosafetyCabinet or
                PropKind.AdvancedPc or PropKind.IcuWallCounter or PropKind.IcuCrashCart or PropKind.ChartingCart or PropKind.SupplyCart or
                PropKind.FileTrolley or PropKind.MicroficheDesk or PropKind.SortingTable or PropKind.KickStool or
                PropKind.DentalReception or PropKind.KidsCorner or PropKind.OralCareDisplay or PropKind.Aquarium => 1,
                PropKind.EyeExamUnit or PropKind.VisionChart or PropKind.EyeInstrumentTable or PropKind.TrialLensCabinet or
                PropKind.OpticalReception or PropKind.FittingTable or PropKind.FrameDisplayTower => 1, // (an eye room is one lane; an optician's, one desk)
                PropKind.PlasterUnit or PropKind.MillingUnit or PropKind.PanoramicXray or PropKind.CbctScanner or PropKind.OctTable or
                PropKind.FundusTable or PropKind.VisualFieldAnalyzer or PropKind.OphthalmicMicroscope or PropKind.PhacoMachine => 1, // (a lab's one plaster corner and mill; one machine of each kind a room)
                PropKind.EcgCart or PropKind.UltrasoundMachine or PropKind.MagnifierLamp or PropKind.EntChair or PropKind.EntUnit or PropKind.BabyScale or
                PropKind.AnatomySkeleton or PropKind.PlasterTrolley or PropKind.WallBars or PropKind.WardSofa or PropKind.WardTv => 1, // (a specialist's own: one of each)
                PropKind.PharmacyCounter or PropKind.PharmacyCounterBow or PropKind.PharmacyTable => 1, // (one desk, one computer a room: a medical room is not an office)
            // (drawers: a wall of them in one room was a chore to open, and most were empty)
            PropKind.Cabinet or PropKind.FilingCabinet or PropKind.FilePedestal or
            PropKind.TrashBin or PropKind.SanitaryBin or PropKind.FireCabinet or PropKind.FloorLamp or PropKind.IvStand or PropKind.PunchingBag or
                PropKind.RobotArm or PropKind.MicStand or PropKind.InfoKiosk or PropKind.Whiteboard or PropKind.NoticeBoard or PropKind.BinPair or
                PropKind.PaperBin or PropKind.PaperStack or PropKind.GuitarStand or PropKind.AmpCabinet or PropKind.NightTable or PropKind.Plant or
                PropKind.PlanterLarge or PropKind.BeanBag or PropKind.StandingDesk or PropKind.PlanterDivider or PropKind.PaintRack or
                PropKind.HoseReel or PropKind.EngineStand or PropKind.OilDrums or PropKind.HandSanitizer or PropKind.Gurney or PropKind.LinenCart or
                PropKind.AutopsyTable or PropKind.BodyTrolley or PropKind.MorgueCounter or PropKind.AutopsyTableCovered or
                PropKind.BodyTrolleySheet or PropKind.BodyTrolleyEmpty or PropKind.BloodAnalyser or PropKind.LabFreezer or PropKind.DrugDispenser or
                PropKind.DentalChair or PropKind.XrayArm or PropKind.DentalCounter or PropKind.DentalCart or
                PropKind.FrameDisplayWall or PropKind.LensEdger or PropKind.LensTrayRack => 2, // (the lab island is a bench module: rows of them)
            _ => int.MaxValue,
        };
    }
}
