using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.FurnishGeometry;

namespace Stealth.Level
{
    /// <summary>
    /// The models' footprints and what they are on the floor: tall, hung on the wall, in a walker's way; a footprint at a pose.
    /// </summary>
    public static class PropFootprints
    {
        /// <summary>Footprints of the models in their own frame: x = local X, y = local Z (front = +Z), metres.</summary>
        internal static readonly Dictionary<PropKind, Rect> Foot = new()
        {
            [PropKind.Desk] = Rect.MinMaxRect(-0.8f, -0.4f, 0.8f, 0.4f),
            [PropKind.Terminal] = Rect.MinMaxRect(-0.8f, -0.4f, 0.8f, 0.4f),
            [PropKind.Chair] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.ServerRack] = Rect.MinMaxRect(-0.35f, -0.5f, 0.35f, 0.52f),
            [PropKind.Cabinet] = Rect.MinMaxRect(-0.45f, -0.25f, 0.45f, 0.28f),
            [PropKind.MeetingTable] = Rect.MinMaxRect(-1.6f, -0.65f, 1.6f, 0.65f),
            [PropKind.Plant] = Rect.MinMaxRect(-0.39f, -0.36f, 0.39f, 0.36f),
            [PropKind.KitchenCounter] = Rect.MinMaxRect(-1.22f, -0.35f, 1.22f, 0.35f),
            [PropKind.Shelf] = Rect.MinMaxRect(-1.0f, -0.3f, 1.0f, 0.3f),
            [PropKind.StorageRack] = Rect.MinMaxRect(-1.0f, -0.3f, 1.0f, 0.3f),
            [PropKind.ChargingDock] = Rect.MinMaxRect(-0.5f, -0.36f, 0.5f, 0.32f),
            [PropKind.BatteryStack] = Rect.MinMaxRect(-0.45f, -0.3f, 0.54f, 0.3f),
            [PropKind.Generator] = Rect.MinMaxRect(-0.8f, -0.6f, 0.8f, 0.6f),
            [PropKind.ScrapShrine] = Rect.MinMaxRect(-0.7f, -0.25f, 0.7f, 0.25f),
            [PropKind.ConduitGrowth] = Rect.MinMaxRect(-0.6f, -0.12f, 0.6f, 0.12f),
            [PropKind.CableMass] = Rect.MinMaxRect(-1.0f, -0.6f, 1.0f, 0.6f),
            [PropKind.Boxes] = Rect.MinMaxRect(-0.78f, -0.33f, 0.3f, 0.3f), // Unity mirrors X on import: the stack leans to −X
            [PropKind.WaterCooler] = Rect.MinMaxRect(-0.18f, -0.18f, 0.18f, 0.22f),
            [PropKind.Whiteboard] = Rect.MinMaxRect(-0.95f, -0.08f, 0.95f, 0.08f),
            [PropKind.Sofa] = Rect.MinMaxRect(-1.1f, -0.43f, 1.1f, 0.43f),
            [PropKind.ToiletStall] = Rect.MinMaxRect(-0.53f, -0.78f, 0.53f, 0.75f),
            [PropKind.Partition] = Rect.MinMaxRect(-0.81f, -0.03f, 0.81f, 0.03f),
            [PropKind.Bookshelf] = Rect.MinMaxRect(-0.5f, -0.18f, 0.5f, 0.18f),
            [PropKind.Printer] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.5f),
            [PropKind.Fridge] = Rect.MinMaxRect(-0.35f, -0.35f, 0.35f, 0.4f),
            [PropKind.CoffeeMachine] = Rect.MinMaxRect(-0.17f, -0.2f, 0.17f, 0.24f),
            [PropKind.RoundTable] = Rect.MinMaxRect(-0.5f, -0.5f, 0.5f, 0.5f),
            [PropKind.Armchair] = Rect.MinMaxRect(-0.44f, -0.38f, 0.44f, 0.38f),
            [PropKind.CoffeeTable] = Rect.MinMaxRect(-0.5f, -0.28f, 0.5f, 0.28f),
            [PropKind.TvStand] = Rect.MinMaxRect(-0.7f, -0.2f, 0.7f, 0.2f),
            [PropKind.ReceptionDesk] = Rect.MinMaxRect(-1.25f, -0.4f, 1.25f, 0.48f),
            [PropKind.TrashBin] = Rect.MinMaxRect(-0.19f, -0.2f, 0.19f, 0.2f),
            [PropKind.CoatRack] = Rect.MinMaxRect(-0.42f, -0.43f, 0.47f, 0.43f), // with its coats on (PropVariants)
            [PropKind.Lockers] = Rect.MinMaxRect(-0.5f, -0.25f, 0.5f, 0.28f),
            [PropKind.Pallet] = Rect.MinMaxRect(-0.6f, -0.5f, 0.6f, 0.5f),
            [PropKind.WashBasin] = Rect.MinMaxRect(-0.8f, -0.26f, 0.8f, 0.25f),
            [PropKind.VendingMachine] = Rect.MinMaxRect(-0.45f, -0.4f, 0.45f, 0.42f),
            [PropKind.FloorLamp] = Rect.MinMaxRect(-0.2f, -0.2f, 0.2f, 0.2f),
            [PropKind.PingPongTable] = Rect.MinMaxRect(-1.37f, -0.87f, 1.37f, 0.87f),
            [PropKind.BeanBag] = Rect.MinMaxRect(-0.45f, -0.45f, 0.45f, 0.45f),
            [PropKind.ArcadeMachine] = Rect.MinMaxRect(-0.36f, -0.4f, 0.36f, 0.55f),
            [PropKind.Safe] = Rect.MinMaxRect(-0.4f, -0.35f, 0.4f, 0.41f),
            [PropKind.Hatch] = Rect.MinMaxRect(-0.9f, -0.9f, 0.9f, 0.9f),
            [PropKind.ShaftHatch] = Rect.MinMaxRect(-0.9f, -0.9f, 0.9f, 0.9f),
            [PropKind.Crate] = Rect.MinMaxRect(-0.4f, -0.3f, 0.4f, 0.3f),
            [PropKind.MedTable] = Rect.MinMaxRect(-0.97f, -0.53f, 0.97f, 0.53f),
            [PropKind.Workbench] = Rect.MinMaxRect(-2.45f, -0.76f, 2.45f, 0.76f), // the car upgrade station (poi.py model_workbench: 4.8 x 1.5, a gantry over a bench)
            [PropKind.Programmer] = Rect.MinMaxRect(-0.99f, -0.5f, 0.99f, 0.42f),
            [PropKind.Cage] = Rect.MinMaxRect(-1.0f, -1.0f, 1.0f, 1.0f),
            // the themed rooms (Tools/Blender/rooms_*.py)
            [PropKind.KitchenSink] = Rect.MinMaxRect(-0.6f, -0.31f, 0.6f, 0.31f),
            [PropKind.Stove] = Rect.MinMaxRect(-0.3f, -0.31f, 0.3f, 0.31f),
            [PropKind.Microwave] = Rect.MinMaxRect(-0.25f, -0.18f, 0.25f, 0.18f),
            [PropKind.WallCabinet] = Rect.MinMaxRect(-0.6f, -0.175f, 0.6f, 0.175f),
            [PropKind.Urinal] = Rect.MinMaxRect(-0.2f, -0.175f, 0.2f, 0.175f),
            [PropKind.MirrorSink] = Rect.MinMaxRect(-0.35f, -0.25f, 0.35f, 0.25f),
            [PropKind.HandDryer] = Rect.MinMaxRect(-0.15f, -0.1f, 0.15f, 0.1f),
            [PropKind.Bench] = Rect.MinMaxRect(-0.8f, -0.2f, 0.8f, 0.2f),
            [PropKind.ShowerStall] = Rect.MinMaxRect(-0.48f, -0.48f, 0.48f, 0.48f),
            [PropKind.Treadmill] = Rect.MinMaxRect(-0.42f, -0.95f, 0.42f, 0.95f),
            [PropKind.ExerciseBike] = Rect.MinMaxRect(-0.28f, -0.55f, 0.28f, 0.55f),
            [PropKind.WeightBench] = Rect.MinMaxRect(-0.8f, -0.65f, 0.8f, 0.65f),
            [PropKind.DumbbellRack] = Rect.MinMaxRect(-0.7f, -0.25f, 0.7f, 0.25f),
            [PropKind.PunchingBag] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.HospitalBed] = Rect.MinMaxRect(-0.48f, -1.05f, 0.48f, 1.05f),
            [PropKind.MedicineCabinet] = Rect.MinMaxRect(-0.45f, -0.2f, 0.45f, 0.2f),
            [PropKind.PrivacyScreen] = Rect.MinMaxRect(-0.8f, -0.15f, 0.8f, 0.15f),
            [PropKind.SleepPod] = Rect.MinMaxRect(-0.55f, -1f, 0.55f, 1f),
            [PropKind.Hammock] = Rect.MinMaxRect(-1.3f, -0.45f, 1.3f, 0.45f),
            [PropKind.TallBookcase] = Rect.MinMaxRect(-0.5f, -0.175f, 0.5f, 0.175f),
            [PropKind.ReadingTable] = Rect.MinMaxRect(-1f, -0.45f, 1f, 0.45f),
            [PropKind.Globe] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.Copier] = Rect.MinMaxRect(-0.48f, -0.33f, 0.48f, 0.33f),
            [PropKind.PaperStack] = Rect.MinMaxRect(-0.4f, -0.3f, 0.4f, 0.3f),
            [PropKind.MailShelf] = Rect.MinMaxRect(-0.6f, -0.2f, 0.6f, 0.2f),
            [PropKind.Shredder] = Rect.MinMaxRect(-0.23f, -0.18f, 0.23f, 0.18f),
            [PropKind.MonitorWall] = Rect.MinMaxRect(-1.2f, -0.15f, 1.2f, 0.15f),
            [PropKind.ConsoleDesk] = Rect.MinMaxRect(-1.2f, -0.45f, 1.2f, 0.45f),
            [PropKind.MixingDesk] = Rect.MinMaxRect(-0.8f, -0.4f, 0.8f, 0.4f),
            [PropKind.MicStand] = Rect.MinMaxRect(-0.25f, -0.25f, 0.25f, 0.25f),
            [PropKind.AcousticPanel] = Rect.MinMaxRect(-0.6f, -0.04f, 0.6f, 0.04f),
            [PropKind.DrumKit] = Rect.MinMaxRect(-0.8f, -0.65f, 0.8f, 0.65f),
            [PropKind.PoolTable] = Rect.MinMaxRect(-1.25f, -0.7f, 1.25f, 0.7f),
            [PropKind.Foosball] = Rect.MinMaxRect(-0.7f, -0.375f, 0.7f, 0.375f),
            [PropKind.DartBoard] = Rect.MinMaxRect(-0.3f, -0.04f, 0.3f, 0.04f),
            [PropKind.BarCounter] = Rect.MinMaxRect(-1f, -0.3f, 1f, 0.3f),
            [PropKind.BarStool] = Rect.MinMaxRect(-0.2f, -0.2f, 0.2f, 0.2f),
            [PropKind.LabBench] = Rect.MinMaxRect(-0.9f, -0.375f, 0.9f, 0.375f),
            [PropKind.PartsCabinet] = Rect.MinMaxRect(-0.45f, -0.225f, 0.45f, 0.225f),
            [PropKind.RobotArm] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.45f),
            // round 2: five more pieces for every room type, and the vault (Tools/Blender/rooms2_*.py)
            [PropKind.StandingDesk] = Rect.MinMaxRect(-0.7f, -0.35f, 0.7f, 0.37f),
            [PropKind.PlanterDivider] = Rect.MinMaxRect(-0.85f, -0.18f, 0.88f, 0.18f),
            [PropKind.MobileWhiteboard] = Rect.MinMaxRect(-0.71f, -0.28f, 0.71f, 0.28f),
            [PropKind.FilePedestal] = Rect.MinMaxRect(-0.2f, -0.28f, 0.2f, 0.29f),
            [PropKind.SofaPod] = Rect.MinMaxRect(-0.9f, -0.45f, 0.9f, 0.45f),
            [PropKind.ExecutiveDesk] = Rect.MinMaxRect(-0.9f, -0.45f, 0.9f, 0.45f),
            [PropKind.FilingCabinet] = Rect.MinMaxRect(-0.23f, -0.3f, 0.23f, 0.3f),
            [PropKind.Credenza] = Rect.MinMaxRect(-0.8f, -0.23f, 0.8f, 0.25f),
            [PropKind.GuestChair] = Rect.MinMaxRect(-0.3f, -0.29f, 0.3f, 0.26f),
            [PropKind.WallClock] = Rect.MinMaxRect(-0.175f, -0.03f, 0.175f, 0.027f),
            [PropKind.ConferenceTable] = Rect.MinMaxRect(-1.8f, -0.6f, 1.8f, 0.6f),
            [PropKind.ProjectorScreen] = Rect.MinMaxRect(-1f, -0.08f, 1f, 0.06f),
            [PropKind.Flipchart] = Rect.MinMaxRect(-0.35f, -0.3f, 0.35f, 0.28f),
            [PropKind.AvCredenza] = Rect.MinMaxRect(-0.8f, -0.25f, 0.8f, 0.27f),
            [PropKind.MeetingChair] = Rect.MinMaxRect(-0.28f, -0.29f, 0.28f, 0.27f),
            [PropKind.InfoKiosk] = Rect.MinMaxRect(-0.3f, -0.25f, 0.3f, 0.25f),
            [PropKind.SecurityTurnstile] = Rect.MinMaxRect(-0.6f, -0.3f, 0.6f, 0.3f),
            [PropKind.RoundBenchPlanter] = Rect.MinMaxRect(-0.9f, -0.9f, 0.9f, 0.9f),
            [PropKind.LogoTotem] = Rect.MinMaxRect(-0.4f, -0.2f, 0.4f, 0.2f),
            [PropKind.QueueBarrier] = Rect.MinMaxRect(-0.8f, -0.15f, 0.8f, 0.15f),
            [PropKind.DiningTable] = Rect.MinMaxRect(-0.8f, -0.45f, 0.8f, 0.45f),
            [PropKind.KitchenIsland] = Rect.MinMaxRect(-1f, -0.455f, 1f, 0.455f),
            [PropKind.Dishwasher] = Rect.MinMaxRect(-0.3f, -0.31f, 0.3f, 0.31f),
            [PropKind.RecyclingBins] = Rect.MinMaxRect(-0.603f, -0.2f, 0.603f, 0.2f),
            [PropKind.PantryCabinet] = Rect.MinMaxRect(-0.45f, -0.305f, 0.45f, 0.305f),
            [PropKind.DoubleSink] = Rect.MinMaxRect(-0.7f, -0.28f, 0.7f, 0.28f),
            [PropKind.JanitorCart] = Rect.MinMaxRect(-0.45f, -0.23f, 0.45f, 0.23f),
            [PropKind.ChangingTable] = Rect.MinMaxRect(-0.45f, -0.25f, 0.45f, 0.25f),
            [PropKind.TowelDispenser] = Rect.MinMaxRect(-0.15f, -0.06f, 0.15f, 0.06f),
            [PropKind.SanitaryBin] = Rect.MinMaxRect(-0.15f, -0.128f, 0.15f, 0.128f),
            [PropKind.SectionalSofa] = Rect.MinMaxRect(-1.2f, -0.8f, 1.2f, 0.8f),
            [PropKind.EggChair] = Rect.MinMaxRect(-0.4f, -0.39f, 0.4f, 0.39f),
            [PropKind.SideTable] = Rect.MinMaxRect(-0.25f, -0.25f, 0.25f, 0.25f),
            [PropKind.MagazineRack] = Rect.MinMaxRect(-0.3f, -0.17f, 0.3f, 0.17f),
            [PropKind.AreaRug] = Rect.MinMaxRect(-1f, -0.7f, 1f, 0.7f),
            [PropKind.CorridorBench] = Rect.MinMaxRect(-0.7f, -0.22f, 0.7f, 0.22f),
            [PropKind.FireCabinet] = Rect.MinMaxRect(-0.2f, -0.126f, 0.2f, 0.126f),
            [PropKind.NoticeBoard] = Rect.MinMaxRect(-0.6f, -0.024f, 0.6f, 0.024f),
            [PropKind.BinPair] = Rect.MinMaxRect(-0.35f, -0.179f, 0.35f, 0.179f),
            [PropKind.UmbrellaStand] = Rect.MinMaxRect(-0.155f, -0.155f, 0.155f, 0.155f),
            [PropKind.NetworkCabinet] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.31f),
            [PropKind.UpsUnit] = Rect.MinMaxRect(-0.25f, -0.4f, 0.25f, 0.4f),
            [PropKind.CrashCart] = Rect.MinMaxRect(-0.3f, -0.25f, 0.3f, 0.24f),
            [PropKind.CracUnit] = Rect.MinMaxRect(-0.5f, -0.4f, 0.5f, 0.4f),
            [PropKind.TapeLibrary] = Rect.MinMaxRect(-0.62f, -0.44f, 0.62f, 0.42f), // (its lift-off panels and handles: server_room.py)
            [PropKind.MetalShelving] = Rect.MinMaxRect(-0.9f, -0.25f, 0.9f, 0.25f),
            [PropKind.DrumPair] = Rect.MinMaxRect(-0.45f, -0.3f, 0.45f, 0.3f),
            [PropKind.HandTruck] = Rect.MinMaxRect(-0.24f, -0.26f, 0.24f, 0.25f),
            [PropKind.LowShelf] = Rect.MinMaxRect(-0.45f, -0.23f, 0.45f, 0.23f),
            [PropKind.CrateStack] = Rect.MinMaxRect(-0.6f, -0.39f, 0.6f, 0.39f),
            [PropKind.RollingCage] = Rect.MinMaxRect(-0.44f, -0.34f, 0.44f, 0.34f),
            [PropKind.Plotter] = Rect.MinMaxRect(-0.75f, -0.3f, 0.75f, 0.3f),
            [PropKind.WorkTable] = Rect.MinMaxRect(-0.8f, -0.4f, 0.8f, 0.4f),
            [PropKind.SupplyShelf] = Rect.MinMaxRect(-0.5f, -0.2f, 0.5f, 0.2f),
            [PropKind.MailCart] = Rect.MinMaxRect(-0.47f, -0.24f, 0.43f, 0.24f),
            [PropKind.PaperBin] = Rect.MinMaxRect(-0.3f, -0.2f, 0.3f, 0.2f),
            [PropKind.MapBoard] = Rect.MinMaxRect(-1f, -0.05f, 1f, 0.04f),
            [PropKind.RadioRack] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.OperatorChair] = Rect.MinMaxRect(-0.34f, -0.35f, 0.34f, 0.32f),
            [PropKind.SupervisorDesk] = Rect.MinMaxRect(-0.9f, -0.4f, 0.9f, 0.4f),
            [PropKind.AlarmPanel] = Rect.MinMaxRect(-0.4f, -0.06f, 0.4f, 0.08f),
            [PropKind.DisplayCase] = Rect.MinMaxRect(-0.5f, -0.25f, 0.5f, 0.25f),
            [PropKind.PlanterLarge] = Rect.MinMaxRect(-0.53f, -0.55f, 0.57f, 0.55f),
            [PropKind.HallBench] = Rect.MinMaxRect(-0.9f, -0.24f, 0.9f, 0.24f),
            [PropKind.Sculpture] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.DirectoryBoard] = Rect.MinMaxRect(-0.4f, -0.15f, 0.4f, 0.15f),
            [PropKind.RowingMachine] = Rect.MinMaxRect(-0.3f, -1.03f, 0.3f, 1.03f),
            [PropKind.PowerCage] = Rect.MinMaxRect(-0.705f, -0.7f, 0.705f, 0.7f),
            [PropKind.KettlebellRack] = Rect.MinMaxRect(-0.505f, -0.2f, 0.505f, 0.2f),
            [PropKind.MatRack] = Rect.MinMaxRect(-0.4f, -0.25f, 0.4f, 0.25f),
            [PropKind.CableMachine] = Rect.MinMaxRect(-0.6f, -0.5f, 0.6f, 0.5f),
            [PropKind.TowelShelf] = Rect.MinMaxRect(-0.45f, -0.2f, 0.45f, 0.2f),
            [PropKind.LaundryCart] = Rect.MinMaxRect(-0.4f, -0.3f, 0.4f, 0.3f),
            [PropKind.BenchIsland] = Rect.MinMaxRect(-0.9f, -0.4f, 0.9f, 0.4f),
            [PropKind.WeighingScale] = Rect.MinMaxRect(-0.2f, -0.21f, 0.2f, 0.2f),
            [PropKind.ShoeRack] = Rect.MinMaxRect(-0.5f, -0.18f, 0.5f, 0.18f),
            [PropKind.ExamTable] = Rect.MinMaxRect(-0.35f, -0.9f, 0.35f, 0.9f),
            [PropKind.Wheelchair] = Rect.MinMaxRect(-0.325f, -0.5f, 0.325f, 0.5f),
            [PropKind.IvStand] = Rect.MinMaxRect(-0.235f, -0.25f, 0.235f, 0.25f),
            [PropKind.DoctorDesk] = Rect.MinMaxRect(-0.7f, -0.35f, 0.7f, 0.35f),
            [PropKind.DefibCabinet] = Rect.MinMaxRect(-0.2f, -0.08f, 0.2f, 0.096f),
            [PropKind.BunkBed] = Rect.MinMaxRect(-0.5f, -1f, 0.5f, 1f),
            [PropKind.Daybed] = Rect.MinMaxRect(-1f, -0.45f, 1f, 0.44f),
            [PropKind.CurtainDivider] = Rect.MinMaxRect(-0.795f, -0.1f, 0.795f, 0.1f),
            [PropKind.FloorCushions] = Rect.MinMaxRect(-0.575f, -0.58f, 0.575f, 0.6f),
            [PropKind.NightTable] = Rect.MinMaxRect(-0.25f, -0.22f, 0.25f, 0.22f),
            [PropKind.CardCatalog] = Rect.MinMaxRect(-0.4f, -0.23f, 0.4f, 0.23f),
            [PropKind.StudyCarrel] = Rect.MinMaxRect(-0.5f, -0.35f, 0.5f, 0.35f),
            [PropKind.Lectern] = Rect.MinMaxRect(-0.25f, -0.25f, 0.25f, 0.25f),
            [PropKind.WingbackChair] = Rect.MinMaxRect(-0.395f, -0.4f, 0.395f, 0.4f),
            [PropKind.BookCart] = Rect.MinMaxRect(-0.385f, -0.2f, 0.385f, 0.2f),
            [PropKind.FumeHood] = Rect.MinMaxRect(-0.75f, -0.4f, 0.75f, 0.41f),
            [PropKind.Printer3d] = Rect.MinMaxRect(-0.36f, -0.36f, 0.36f, 0.35f),
            [PropKind.ComponentShelf] = Rect.MinMaxRect(-0.6f, -0.22f, 0.6f, 0.22f),
            [PropKind.RobotTable] = Rect.MinMaxRect(-0.9f, -0.45f, 0.9f, 0.45f),
            [PropKind.ScopeCart] = Rect.MinMaxRect(-0.3f, -0.25f, 0.3f, 0.25f),
            [PropKind.GuitarStand] = Rect.MinMaxRect(-0.22f, -0.19f, 0.22f, 0.18f),
            [PropKind.SynthStand] = Rect.MinMaxRect(-0.65f, -0.25f, 0.65f, 0.25f),
            [PropKind.VocalBooth] = Rect.MinMaxRect(-0.6f, -0.6f, 0.6f, 0.63f),
            [PropKind.AmpCabinet] = Rect.MinMaxRect(-0.355f, -0.2f, 0.355f, 0.2f),
            [PropKind.StudioCouch] = Rect.MinMaxRect(-1f, -0.45f, 1f, 0.45f),
            [PropKind.AirHockey] = Rect.MinMaxRect(-1f, -0.55f, 1f, 0.55f),
            [PropKind.PokerTable] = Rect.MinMaxRect(-0.65f, -0.65f, 0.65f, 0.65f),
            [PropKind.Jukebox] = Rect.MinMaxRect(-0.4f, -0.3f, 0.4f, 0.3f),
            [PropKind.Pinball] = Rect.MinMaxRect(-0.375f, -0.7f, 0.375f, 0.73f),
            [PropKind.GamingCorner] = Rect.MinMaxRect(-0.8f, -0.3f, 0.8f, 0.3f),
            [PropKind.DepositWall] = Rect.MinMaxRect(-1.005f, -0.175f, 1.005f, 0.177f),
            [PropKind.GoldPallet] = Rect.MinMaxRect(-0.5f, -0.4f, 0.5f, 0.4f),
            [PropKind.MoneyCart] = Rect.MinMaxRect(-0.456f, -0.282f, 0.44f, 0.282f),
            [PropKind.CashShelf] = Rect.MinMaxRect(-0.8f, -0.25f, 0.8f, 0.25f),
            // the auto repair shop (Tools/Blender/garage.py)
            [PropKind.CarParked] = Rect.MinMaxRect(-1.01f, -2.3f, 1.01f, 2.3f),
            [PropKind.CarHoodOpen] = Rect.MinMaxRect(-1.01f, -2.3f, 1.01f, 2.3f),
            [PropKind.LiftCar] = Rect.MinMaxRect(-1.7f, -2.27f, 1.7f, 2.27f),
            [PropKind.LiftEmpty] = Rect.MinMaxRect(-1.7f, -1.25f, 1.7f, 1.25f),
            [PropKind.CarOnStands] = Rect.MinMaxRect(-1.25f, -2.27f, 1.6f, 2.27f), // (Blender x is mirrored: the loose wheels lie on +x)
            [PropKind.ToolChest] = Rect.MinMaxRect(-0.57f, -0.25f, 0.57f, 0.25f),
            [PropKind.TireChanger] = Rect.MinMaxRect(-0.7f, -0.52f, 0.42f, 0.61f),
            [PropKind.WheelBalancer] = Rect.MinMaxRect(-0.53f, -0.42f, 0.6f, 0.42f),
            [PropKind.TireRack] = Rect.MinMaxRect(-1.0f, -0.31f, 1.0f, 0.31f),
            [PropKind.TireStack] = Rect.MinMaxRect(-0.38f, -0.38f, 0.38f, 0.38f),
            [PropKind.EngineStand] = Rect.MinMaxRect(-0.34f, -0.46f, 0.44f, 0.46f),
            [PropKind.EngineHoist] = Rect.MinMaxRect(-0.45f, -0.66f, 0.45f, 1.1f),
            [PropKind.AirCompressor] = Rect.MinMaxRect(-0.61f, -0.26f, 0.61f, 0.26f),
            [PropKind.OilDrain] = Rect.MinMaxRect(-0.32f, -0.42f, 0.3f, 0.3f),
            [PropKind.HoseReel] = Rect.MinMaxRect(-0.19f, -0.1f, 0.19f, 0.27f),
            [PropKind.FloorJack] = Rect.MinMaxRect(-0.16f, -0.87f, 0.16f, 0.59f),
            [PropKind.OilDrums] = Rect.MinMaxRect(-0.6f, -0.55f, 0.6f, 0.55f),
            [PropKind.WeldingCart] = Rect.MinMaxRect(-0.33f, -0.61f, 0.28f, 0.35f),
            [PropKind.BayLines] = Rect.MinMaxRect(-1.7f, -2.9f, 1.7f, 2.9f), // (paint: a hand's breadth inside the bay's ends)
            [PropKind.GarageDoor] = Rect.MinMaxRect(-1.7f, 0f, 1.7f, 0.1f),
            [PropKind.PaintRack] = Rect.MinMaxRect(-0.8f, -0.25f, 0.66f, 0.31f),
            // the hospital (Tools/Blender/hospital.py; Blender x mirrored)
            [PropKind.BedHeadwall] = Rect.MinMaxRect(-0.73f, -0.21f, 0.73f, 0.21f),
            [PropKind.BedCurtain] = Rect.MinMaxRect(-0.65f, -1.18f, 0.42f, 1.2f),
            [PropKind.NurseStationDesk] = Rect.MinMaxRect(-1.53f, -0.54f, 1.53f, 0.54f),
            [PropKind.Gurney] = Rect.MinMaxRect(-0.43f, -1.03f, 0.43f, 1.03f),
            [PropKind.MedicationCart] = Rect.MinMaxRect(-0.48f, -0.29f, 0.48f, 0.29f),
            [PropKind.LinenCart] = Rect.MinMaxRect(-0.34f, -0.32f, 0.34f, 0.32f),
            [PropKind.SurgicalTable] = Rect.MinMaxRect(-0.89f, -1.0f, 0.89f, 1.0f),
            [PropKind.SurgicalLights] = Rect.MinMaxRect(-1.03f, -0.58f, 1.01f, 0.64f),
            [PropKind.AnesthesiaMachine] = Rect.MinMaxRect(-0.54f, -0.49f, 0.54f, 0.49f),
            [PropKind.InstrumentTable] = Rect.MinMaxRect(-0.94f, -0.32f, 0.94f, 0.32f),
            [PropKind.ScrubSink] = Rect.MinMaxRect(-0.76f, -0.28f, 0.76f, 0.28f),
            [PropKind.XrayMachine] = Rect.MinMaxRect(-0.71f, -1.52f, 0.71f, 1.52f),
            [PropKind.CtScanner] = Rect.MinMaxRect(-0.95f, -1.4f, 0.95f, 1.4f),
            [PropKind.WaitingSeats] = Rect.MinMaxRect(-1.23f, -0.31f, 1.23f, 0.31f),
            [PropKind.VitalsMonitor] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f),
            [PropKind.HandSanitizer] = Rect.MinMaxRect(-0.06f, -0.06f, 0.06f, 0.06f),
            [PropKind.ClinicBench] = Rect.MinMaxRect(-0.9f, -0.375f, 0.9f, 0.375f),
            [PropKind.MedFridge] = Rect.MinMaxRect(-0.35f, -0.36f, 0.35f, 0.36f),
            [PropKind.MedWorkstation] = Rect.MinMaxRect(-0.33f, -0.33f, 0.33f, 0.39f), // (its keyboard's tray out in front)
            // the morgue (Tools/Blender/hospital_morgue.py)
            [PropKind.MorgueCooler] = Rect.MinMaxRect(-1.05f, -0.55f, 1.05f, 0.562f), // (its latch levers out in front)
            [PropKind.MorgueCoolerSmall] = Rect.MinMaxRect(-0.72f, -0.55f, 0.72f, 0.562f),
            [PropKind.AutopsyTable] = Rect.MinMaxRect(-0.401f, -1.288f, 0.401f, 1.275f),
            [PropKind.BodyTrolley] = Rect.MinMaxRect(-0.31f, -1.017f, 0.31f, 1.017f),
            [PropKind.MorgueCounter] = Rect.MinMaxRect(-1.2f, -0.35f, 1.2f, 0.35f),
            [PropKind.AutopsyTableCovered] = Rect.MinMaxRect(-0.402f, -1.288f, 0.406f, 1.301f), // (the sheet's hem over the head end)
            [PropKind.BodyTrolleySheet] = Rect.MinMaxRect(-0.332f, -1.017f, 0.332f, 1.017f),
            [PropKind.BodyTrolleyEmpty] = Rect.MinMaxRect(-0.31f, -1.017f, 0.31f, 1.017f),
            [PropKind.XrayViewer] = Rect.MinMaxRect(-0.475f, -0.04f, 0.475f, 0.043f),
            // the clinical lab (hospital_lab.py)
            [PropKind.BloodAnalyser] = Rect.MinMaxRect(-0.71f, -0.4f, 0.7f, 0.4f),
            [PropKind.ReagentShelf] = Rect.MinMaxRect(-0.61f, -0.21f, 0.61f, 0.24f),
            [PropKind.LabIsland] = Rect.MinMaxRect(-0.9f, -0.75f, 0.9f, 0.75f), // (a bench module: rows of them end to end)
            [PropKind.BiosafetyCabinet] = Rect.MinMaxRect(-0.65f, -0.4f, 0.65f, 0.43f),
            [PropKind.LabFreezer] = Rect.MinMaxRect(-0.44f, -0.43f, 0.47f, 0.53f), // (its latch out in front, the hinges and the port at its sides)
            // the pharmacy (hospital_pharmacy.py, drug_dispenser.py)
            [PropKind.PharmacyCounter] = Rect.MinMaxRect(-1.2f, -0.375f, 1.2f, 0.375f),
            [PropKind.PharmacyCounterBow] = Rect.MinMaxRect(-1.2f, -0.5f, 1.2f, 0.5f), // (its bowed front reaches 0.5 m, the back too)
            [PropKind.PharmacyShelf] = Rect.MinMaxRect(-0.6f, -0.21f, 0.6f, 0.21f),
            [PropKind.PharmacyShelfWood] = Rect.MinMaxRect(-0.6f, -0.25f, 0.6f, 0.25f),
            [PropKind.PharmacyGondola] = Rect.MinMaxRect(-0.9f, -0.45f, 0.9f, 0.45f),
            [PropKind.PharmacySteelShelf] = Rect.MinMaxRect(-0.5f, -0.25f, 0.5f, 0.25f),
            [PropKind.PharmacyTable] = Rect.MinMaxRect(-1.2f, -0.6f, 1.2f, 0.6f),
            // the intensive care (hospital_icu.py, hospital_icu_fit.py)
            [PropKind.IcuBed] = Rect.MinMaxRect(-0.498f, -1.099f, 0.498f, 1.119f),
            [PropKind.IcuBoom] = Rect.MinMaxRect(-0.416f, -0.22f, 0.416f, 1.216f),
            [PropKind.Ventilator] = Rect.MinMaxRect(-0.266f, -0.269f, 0.258f, 0.265f),
            [PropKind.InfusionPole] = Rect.MinMaxRect(-0.272f, -0.28f, 0.272f, 0.238f),
            [PropKind.PatientRecliner] = Rect.MinMaxRect(-0.406f, -0.46f, 0.406f, 0.46f),
            [PropKind.IcuWallCounter] = Rect.MinMaxRect(-1.2f, -0.31f, 1.2f, 0.31f),
            [PropKind.GlassPartition] = Rect.MinMaxRect(-1.5f, -0.03f, 1.5f, 0.03f),
            [PropKind.LouvredCupboard] = Rect.MinMaxRect(-0.6f, -0.303f, 0.6f, 0.303f),
            [PropKind.AdvancedPc] = Rect.MinMaxRect(-0.75f, -0.35f, 0.75f, 0.35f),
            [PropKind.TallStool] = Rect.MinMaxRect(-0.283f, -0.291f, 0.283f, 0.291f),
            // (hospital_icu_bedside.py: the table's column at -x, its open side under the tray to +x)
            [PropKind.OverbedTable] = Rect.MinMaxRect(-0.406f, -0.219f, 0.406f, 0.219f),
            [PropKind.CrrtMachine] = Rect.MinMaxRect(-0.268f, -0.266f, 0.268f, 0.268f),
            [PropKind.ChartingCart] = Rect.MinMaxRect(-0.365f, -0.355f, 0.358f, 0.35f),
            // (hospital_icu_carts.py: the crash cart's drawers to +y, its oxygen bottle at -x, push handle and pole at +x)
            [PropKind.IcuCrashCart] = Rect.MinMaxRect(-0.406f, -0.281f, 0.406f, 0.278f),
            [PropKind.SupplyCart] = Rect.MinMaxRect(-0.463f, -0.262f, 0.463f, 0.262f),
            // the records archive (hospital_archive_*.py)
            [PropKind.ChartShelf] = Rect.MinMaxRect(-0.504f, -0.204f, 0.504f, 0.204f),
            [PropKind.ChartShelfDouble] = Rect.MinMaxRect(-0.504f, -0.379f, 0.504f, 0.379f),
            [PropKind.FileTrolley] = Rect.MinMaxRect(-0.45f, -0.235f, 0.45f, 0.235f),
            [PropKind.CompactShelving] = Rect.MinMaxRect(-1.049f, -0.34f, 1.049f, 0.34f), // (with its handwheel; the rails run its full depth: carriages side by side touch rail to rail)
            [PropKind.ArchiveShelf] = Rect.MinMaxRect(-0.602f, -0.227f, 0.602f, 0.227f),
            [PropKind.KickStool] = Rect.MinMaxRect(-0.213f, -0.213f, 0.213f, 0.213f),
            [PropKind.FilmRack] = Rect.MinMaxRect(-0.605f, -0.23f, 0.605f, 0.23f),
            [PropKind.MicroficheDesk] = Rect.MinMaxRect(-0.6f, -0.35f, 0.6f, 0.35f),
            [PropKind.SortingTable] = Rect.MinMaxRect(-0.9f, -0.45f, 0.9f, 0.45f),
            // a dental clinic (hospital_dental_*.py)
            [PropKind.DentalChair] = Rect.MinMaxRect(-0.528f, -0.929f, 0.528f, 0.929f), // (the headrest at its back, −z; the cuspidor at −x)
            [PropKind.OperatorStool] = Rect.MinMaxRect(-0.278f, -0.294f, 0.278f, 0.243f),
            [PropKind.XrayArm] = Rect.MinMaxRect(-0.282f, -0.287f, 0.282f, 0.287f), // (hung 1.11–1.87 m)
            [PropKind.DentalCounter] = Rect.MinMaxRect(-0.903f, -0.303f, 0.901f, 0.303f), // (wall cupboards 1.5–2.1 m)
            [PropKind.DentalCart] = Rect.MinMaxRect(-0.248f, -0.26f, 0.248f, 0.26f),
            [PropKind.DentalPartition] = Rect.MinMaxRect(-0.9f, -0.052f, 0.901f, 0.052f),
            [PropKind.DentalReception] = Rect.MinMaxRect(-1.0f, -0.405f, 1.0f, 0.406f),
            [PropKind.KidsCorner] = Rect.MinMaxRect(-0.605f, -0.614f, 0.605f, 0.614f),
            [PropKind.OralCareDisplay] = Rect.MinMaxRect(-0.303f, -0.184f, 0.303f, 0.184f),
            [PropKind.Aquarium] = Rect.MinMaxRect(-0.602f, -0.227f, 0.602f, 0.227f),
            [PropKind.EyeExamUnit] = Rect.MinMaxRect(-0.749f, -0.563f, 0.749f, 0.563f), // (the chair at +x, facing +z; the stand and the slit lamp's table at −x; the lamp's goose-neck 1.8 m)
            [PropKind.EyeInstrumentTable] = Rect.MinMaxRect(-0.5f, -0.394f, 0.5f, 0.394f), // (the patient's stool at the front, the auto-refractor at +x)
            [PropKind.FrameDisplayWall] = Rect.MinMaxRect(-0.9f, -0.176f, 0.9f, 0.176f), // (2.1 m: rails of glasses over a base cabinet)
            [PropKind.FrameDisplayTower] = Rect.MinMaxRect(-0.275f, -0.275f, 0.275f, 0.275f), // (1.8 m)
            [PropKind.OpticalReception] = Rect.MinMaxRect(-1.0f, -0.375f, 1.0f, 0.375f), // (its high top 1.05 m to the visitors at +z, the mirror to 1.42)
            [PropKind.FittingTable] = Rect.MinMaxRect(-0.55f, -0.719f, 0.55f, 0.719f), // (a chair each side, front and back)
            [PropKind.VisionChart] = Rect.MinMaxRect(-0.275f, -0.043f, 0.275f, 0.043f), // (hung 1.03–1.9 m: the chart 1.1–1.9, the remote's shelf under it)
            [PropKind.TrialLensCabinet] = Rect.MinMaxRect(-0.45f, -0.254f, 0.45f, 0.254f), // (the open lens case's lid up to 1.23 m)
            // the clinics' labs, imaging, theatres and recovery (placeholders until the models report their measures)
            [PropKind.DentalLabBench] = Rect.MinMaxRect(-0.9f, -0.375f, 0.9f, 0.375f), // (two places at x ±0.43 under their dust shields; the back panel 1.35 m)
            [PropKind.PlasterUnit] = Rect.MinMaxRect(-0.6f, -0.3f, 0.6f, 0.3f), // (the trimmer at +x, the sink and its swan-neck tap, 1.32 m, at −x)
            [PropKind.MillingUnit] = Rect.MinMaxRect(-0.3f, -0.37f, 0.3f, 0.37f), // (1.65 m; its touchscreen out front)
            [PropKind.PanoramicXray] = Rect.MinMaxRect(-0.479f, -0.56f, 0.479f, 0.56f), // (2.2 m; its arm reaches over the front)
            [PropKind.CbctScanner] = Rect.MinMaxRect(-0.675f, -0.725f, 0.675f, 0.725f), // (2.0 m)
            [PropKind.GlazingBench] = Rect.MinMaxRect(-0.9f, -0.35f, 0.9f, 0.35f), // (the tracer, blocker, lensmeter and heater on its top; 1.35 m)
            [PropKind.LensEdger] = Rect.MinMaxRect(-0.345f, -0.312f, 0.344f, 0.312f), // (its hoses at −x; 1.31 m)
            [PropKind.LensTrayRack] = Rect.MinMaxRect(-0.602f, -0.177f, 0.602f, 0.177f), // (1.9 m)
            [PropKind.OctTable] = Rect.MinMaxRect(-0.5f, -0.385f, 0.5f, 0.385f), // (the scanner at +x, the patient at +z, its monitor over the operator's side; 1.28 m)
            [PropKind.FundusTable] = Rect.MinMaxRect(-0.5f, -0.292f, 0.5f, 0.292f), // (the camera at +x; 1.27 m)
            [PropKind.VisualFieldAnalyzer] = Rect.MinMaxRect(-0.458f, -0.33f, 0.458f, 0.33f), // (the bowl's mouth to the patient at +z; 1.48 m)
            [PropKind.OphthalmicMicroscope] = Rect.MinMaxRect(-0.357f, -0.812f, 0.357f, 0.812f), // (the base at the back, −z; the arm at 1.85 m and the head, 1.37–1.78 m, over the front)
            [PropKind.PhacoMachine] = Rect.MinMaxRect(-0.421f, -0.315f, 0.421f, 0.32f), // (the tower at +x, its foot pedal on the floor at −x; the drip pole 1.92 m)
            [PropKind.RecoveryRecliner] = Rect.MinMaxRect(-0.482f, -0.794f, 0.48f, 0.794f), // (the push bar at the back, −z; the leg rest out front; the swing tray past the −x armrest)
            [PropKind.DrugDispenser] = Rect.MinMaxRect(-0.5f, -0.38f, 0.5f, 0.41f), // (the keypad on its door out in front)
            // a general hospital's specialists (Tools/Blender/hospital_doctors_a/b/c.py)
            [PropKind.EcgCart] = Rect.MinMaxRect(-0.246f, -0.245f, 0.246f, 0.245f),
            [PropKind.UltrasoundMachine] = Rect.MinMaxRect(-0.264f, -0.38f, 0.264f, 0.38f),
            [PropKind.MagnifierLamp] = Rect.MinMaxRect(-0.268f, -0.325f, 0.268f, 0.325f),
            [PropKind.EntChair] = Rect.MinMaxRect(-0.323f, -0.401f, 0.323f, 0.409f), // (its footrest ring out front)
            [PropKind.EntUnit] = Rect.MinMaxRect(-0.5f, -0.276f, 0.5f, 0.276f),
            [PropKind.BabyScale] = Rect.MinMaxRect(-0.5f, -0.321f, 0.5f, 0.321f),
            [PropKind.AnatomySkeleton] = Rect.MinMaxRect(-0.281f, -0.282f, 0.281f, 0.282f),
            [PropKind.PlasterTrolley] = Rect.MinMaxRect(-0.407f, -0.244f, 0.407f, 0.244f),
            [PropKind.WallBars] = Rect.MinMaxRect(-0.8f, -0.092f, 0.8f, 0.09f),
            // a general hospital's wards (Tools/Blender/hospital_ward_bed.py, hospital_ward_bay.py)
            [PropKind.WardHeadwall] = Rect.MinMaxRect(-1.2f, -0.18f, 1.2f, 0.171f), // (its ends meet the next bay's)
            [PropKind.BedsideLocker] = Rect.MinMaxRect(-0.24f, -0.234f, 0.24f, 0.234f),
            [PropKind.BedCurtainOpen] = Rect.MinMaxRect(-0.65f, -1.18f, 0.42f, 1.2f), // (the track is the drawn one's)
            [PropKind.WardSofa] = Rect.MinMaxRect(-0.875f, -0.4f, 0.875f, 0.4f),
            [PropKind.WardTv] = Rect.MinMaxRect(-0.36f, -0.15f, 0.36f, 0.102f),
            [PropKind.WardWardrobe] = Rect.MinMaxRect(-0.45f, -0.275f, 0.45f, 0.275f),
            // the apartment block (Tools/Blender/apartments.py)
            [PropKind.DoubleBed] = Rect.MinMaxRect(-0.8f, -1.025f, 0.8f, 1.025f),
            [PropKind.Wardrobe] = Rect.MinMaxRect(-0.6f, -0.3f, 0.6f, 0.31f),
            [PropKind.Dresser] = Rect.MinMaxRect(-0.5f, -0.25f, 0.5f, 0.27f),
            [PropKind.Bathtub] = Rect.MinMaxRect(-0.85f, -0.375f, 0.85f, 0.375f),
            [PropKind.HomeToilet] = Rect.MinMaxRect(-0.19f, -0.34f, 0.19f, 0.34f),
            [PropKind.BathVanity] = Rect.MinMaxRect(-0.3f, -0.237f, 0.3f, 0.23f),
            [PropKind.WashingMachine] = Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.31f),
            [PropKind.ShoeCabinet] = Rect.MinMaxRect(-0.451f, -0.162f, 0.451f, 0.183f),
            [PropKind.HallHooks] = Rect.MinMaxRect(-0.65f, -0.175f, 0.65f, 0.125f), // (the coats on its end hooks hang out past the rail)
            [PropKind.Mailboxes] = Rect.MinMaxRect(-0.6f, -0.125f, 0.6f, 0.129f),
            [PropKind.ElevatorDoors] = Rect.MinMaxRect(-0.65f, -0.06f, 0.65f, 0.077f),
        };

        /// <summary>Round-2 pieces hung on a wall (a clock, a board, a cabinet): no footprint on the floor to walk into.</summary>
        internal static readonly HashSet<PropKind> Hung = new() { PropKind.WallClock, PropKind.ProjectorScreen, PropKind.ChangingTable, PropKind.TowelDispenser, PropKind.FireCabinet, PropKind.NoticeBoard, PropKind.MapBoard, PropKind.AlarmPanel, PropKind.DefibCabinet,
            PropKind.HoseReel, PropKind.BedHeadwall, PropKind.WardHeadwall, PropKind.WardTv, PropKind.BedCurtain, PropKind.BedCurtainOpen, PropKind.SurgicalLights, PropKind.HandSanitizer,
            PropKind.HallHooks, PropKind.Mailboxes, PropKind.XrayViewer, PropKind.IcuBoom, PropKind.XrayArm, PropKind.VisionChart };

        /// <summary>
        /// Big pieces that stand higher than a window's sill by more than a monitor does (shelving, lockers, fridges,
        /// boards on legs, stalls): never in front of a window. Slim things (a floor lamp, a coat rack) and whatever stays
        /// under ~1.6 m (desks, sofas, counters, a water cooler) may stand there. Checked against the models by a test.
        /// </summary>
        public static readonly HashSet<PropKind> Tall = new()
        {
            PropKind.ServerRack, PropKind.Shelf, PropKind.Whiteboard, PropKind.ToiletStall, PropKind.Bookshelf, PropKind.Fridge, PropKind.Lockers,
            PropKind.VendingMachine, PropKind.ArcadeMachine, PropKind.Cage, PropKind.Urinal, PropKind.MirrorSink, PropKind.ShowerStall,
            PropKind.MedicineCabinet, PropKind.TallBookcase, PropKind.MailShelf, PropKind.MonitorWall, PropKind.MobileWhiteboard,
            PropKind.Flipchart, PropKind.LogoTotem, PropKind.RoundBenchPlanter, PropKind.PantryCabinet, PropKind.DirectoryBoard,
            PropKind.DisplayCase, PropKind.PlanterLarge, PropKind.CracUnit, PropKind.TapeLibrary, PropKind.MetalShelving, PropKind.RadioRack,
            PropKind.SupplyShelf, PropKind.PowerCage, PropKind.CableMachine, PropKind.FumeHood, PropKind.ComponentShelf, PropKind.VocalBooth,
            PropKind.DepositWall, PropKind.CashShelf, PropKind.Programmer, PropKind.WashBasin, PropKind.DoubleSink, PropKind.BunkBed,
            PropKind.Pinball, PropKind.MedTable, PropKind.Workbench, PropKind.StorageRack,
            PropKind.ChargingDock, PropKind.BatteryStack, PropKind.Generator, PropKind.ScrapShrine,
            PropKind.LiftCar, PropKind.LiftEmpty, PropKind.TireChanger, PropKind.ToolChest, PropKind.TireRack, PropKind.EngineHoist, PropKind.PaintRack, PropKind.GarageDoor,
            PropKind.BedCurtain, PropKind.BedCurtainOpen, PropKind.WardWardrobe, PropKind.Gurney, PropKind.AnesthesiaMachine, PropKind.XrayMachine, PropKind.CtScanner,
            PropKind.Wardrobe, PropKind.ElevatorDoors, PropKind.HallHooks, PropKind.BathVanity, PropKind.MedFridge,
            PropKind.MorgueCooler, PropKind.MorgueCoolerSmall,
            PropKind.ReagentShelf, PropKind.BiosafetyCabinet, PropKind.LabFreezer, PropKind.LabIsland,
            PropKind.PharmacyShelf, PropKind.PharmacyShelfWood, PropKind.PharmacySteelShelf, PropKind.DrugDispenser,
            PropKind.IcuWallCounter, PropKind.LouvredCupboard, PropKind.AdvancedPc, // (not the ICU's glass partition: it hides no window)
            PropKind.ChartShelf, PropKind.ChartShelfDouble, PropKind.CompactShelving, PropKind.ArchiveShelf, PropKind.FilmRack,
            PropKind.FrameDisplayWall, PropKind.FrameDisplayTower, // (the optician's displays of frames)
            PropKind.PanoramicXray, PropKind.CbctScanner, PropKind.MillingUnit, PropKind.LensTrayRack, PropKind.OphthalmicMicroscope, PropKind.PhacoMachine, // (the clinics' machines; the phaco's drip pole)
            PropKind.AnatomySkeleton, PropKind.WallBars,
            PropKind.DentalCounter, PropKind.DentalPartition, PropKind.OralCareDisplay, // (the counter's wall cupboards, the partition's glass, the stand's header: not the dental chair — only its slim lamp arm is high, and a chair faces a window)
        };

        /// <summary>Pieces that hang on the wall itself: never on a window's glass or its frame.</summary>
        public static readonly HashSet<PropKind> OnWall = new()
        {
            PropKind.WallCabinet, PropKind.WallClock, PropKind.HandDryer, PropKind.TowelDispenser, PropKind.ChangingTable, PropKind.FireCabinet,
            PropKind.NoticeBoard, PropKind.MapBoard, PropKind.AlarmPanel, PropKind.DefibCabinet, PropKind.ProjectorScreen, PropKind.AcousticPanel,
            PropKind.DartBoard, PropKind.HoseReel, PropKind.BedHeadwall, PropKind.WardHeadwall, PropKind.WardTv, PropKind.SurgicalLights, PropKind.HandSanitizer,
            PropKind.HallHooks, PropKind.Mailboxes, PropKind.XrayViewer, PropKind.IcuBoom, PropKind.XrayArm, PropKind.VisionChart,
            PropKind.DartBoard, PropKind.HoseReel, PropKind.ConduitGrowth,
        };

        /// <summary>A model's footprint in its own frame (x = local X, y = local Z), metres.</summary>
        public static Rect FootprintOf(PropKind kind) => Foot.TryGetValue(kind, out var r) ? r : new Rect(-0.5f, -0.5f, 1f, 1f);

        /// <summary>The footprint of a model at a pose, as a world rect (yaws are multiples of 90°, near enough).</summary>
        /// <summary>A placed prop's footprint in the world (x/z, its rotation's bounding box).</summary>
        public static Rect FootAt(PropKind k, Vector3 p, float yaw) =>
            RectAt(Foot.TryGetValue(k, out var f) ? f : Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f), p, yaw);

        /// <summary>
        /// A thing hung on a wall without the strip it hangs by (its back 0.3 m): what must stay off the room's other walls —
        /// coat hooks by a doorway ran into the short wall beside it (hung things were only kept off other furniture).
        /// </summary>
        internal static Rect HungSpan(PropKind k, Vector3 p, float yaw)
        {
            var r = Foot.TryGetValue(k, out var f) ? f : Rect.MinMaxRect(-0.3f, -0.3f, 0.3f, 0.3f);
            return RectAt(Rect.MinMaxRect(r.xMin, Mathf.Min(r.yMin + 0.3f, r.yMax - 0.02f), r.xMax, r.yMax), p, yaw);
        }

        public static Rect RectAt(Rect r, Vector3 p, float yaw)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            // the four corners turned (no array of them: this runs some hundred thousand times a house)
            Corner(new Vector3(r.xMin, 0, r.yMin));
            Corner(new Vector3(r.xMax, 0, r.yMin));
            Corner(new Vector3(r.xMin, 0, r.yMax));
            Corner(new Vector3(r.xMax, 0, r.yMax));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);

            void Corner(Vector3 c)
            {
                var w = p + q * c;
                min = Vector2.Min(min, new Vector2(w.x, w.z));
                max = Vector2.Max(max, new Vector2(w.x, w.z));
            }
        }

        /// <summary>The rect lies on the floor of <paramref name="room"/> with a margin from its walls.</summary>
        /// <summary>A standing piece keeps this far from a wall's axis: the wall's face (half its thickness) and 2 cm.</summary>
        internal static readonly float WallClear = Mathf.Max(0.12f, LevelMetrics.WallThickness / 2f + 0.02f);

        /// <summary>
        /// The part of a piece that reaches the ceiling, in its own frame (x right, y forward; our models are mirrored in X
        /// at import): the X-ray's tube column with its ceiling rail, beside the table. The room's lamps hang clear of it
        /// (<see cref="LevelGeometry.LightSpots"/>: the column ran up into one).
        /// </summary>
        public static readonly Dictionary<PropKind, Rect> ToCeiling = new()
        {
            [PropKind.XrayMachine] = Rect.MinMaxRect(-0.72f, -1.55f, -0.36f, 1.55f),
        };

        /// <summary>A walker has to go around this piece (it is not on a top, up on a wall or flat on the floor).</summary>
        internal static bool InTheWay(PropKind k) =>
            k is not (PropKind.Partition or PropKind.DeskLamp or PropKind.CoffeeMachine or PropKind.Hatch or PropKind.ShaftHatch or PropKind.Microwave
                or PropKind.WallCabinet or PropKind.HandDryer or PropKind.AcousticPanel or PropKind.DartBoard or PropKind.AreaRug
                or PropKind.BayLines or PropKind.BedCurtain or PropKind.BedCurtainOpen or PropKind.SurgicalLights or PropKind.IcuBoom) && !Hung.Contains(k);

        /// <summary>
        /// How far from the wall's face a piece's origin goes so its back touches the wall: standing furniture keeps
        /// <see cref="WallGap"/> (skirting, panels), what hangs on the wall itself sits flat against it (<see cref="HungGap"/>), the wall bars screwed to it nearly (<see cref="ScrewedGap"/>).
        /// </summary>
        internal static float BackOf(PropKind k) => -(Foot.TryGetValue(k, out var f) ? f.yMin : -0.3f) + (OnWall.Contains(k) ? HungGap : k == PropKind.WallBars ? ScrewedGap : WallGap);
    }
}
