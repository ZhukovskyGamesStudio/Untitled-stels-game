using Stealth.Configs;
using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's rooms (see <see cref="AssetBuilder"/>): BuildRoomProps.
    /// </summary>
    public static class RoomsBuilder
    {
        /// <summary>
        /// The furniture of the themed rooms (Tools/Blender/rooms_*.py → Art/Models/Props): kind, model file and the
        /// materials of its parts by role — Body, Accent, Trim (defaults to Accent), Eye (glows). Placed by the Furnisher.
        /// </summary>
        static readonly (PropKind kind, string file, string body, string accent, string trim, string eye)[] RoomPropTable =
        {
            (PropKind.KitchenSink, "kitchen_sink", "PropBody", "Metal", "Wood", "Metal"),
            (PropKind.Stove, "stove", "Ceiling", "Metal", "Metal", "PropScreen"),
            (PropKind.Microwave, "microwave", "Ceiling", "Metal", "Metal", "PropScreen"),
            (PropKind.WallCabinet, "wall_cabinet", "PropBody", "Metal", "Metal", "Metal"),
            (PropKind.Urinal, "urinal", "Ceiling", "Metal", "Metal", "Metal"),
            (PropKind.MirrorSink, "mirror_sink", "Ceiling", "Metal", "Metal", "Mirror"),
            (PropKind.HandDryer, "hand_dryer", "Ceiling", "Metal", "Metal", "IndicatorOff"),
            (PropKind.Bench, "bench", "Wood", "Metal", "Metal", "Metal"),
            (PropKind.ShowerStall, "shower_stall", "Ceiling", "Metal", "Metal", "StairGlass"),
            (PropKind.Treadmill, "treadmill", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.ExerciseBike, "exercise_bike", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.WeightBench, "weight_bench", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.DumbbellRack, "dumbbell_rack", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.PunchingBag, "punching_bag", "Rubber", "Vending", "Metal", "Metal"),
            (PropKind.HospitalBed, "hospital_bed", "Ceiling", "Fabric", "Metal", "Metal"),
            (PropKind.MedicineCabinet, "medicine_cabinet", "Ceiling", "Metal", "PropAccent", "StairGlass"),
            (PropKind.PrivacyScreen, "privacy_screen", "Metal", "Fabric", "Fabric", "Metal"),
            (PropKind.SleepPod, "sleep_pod", "Ceiling", "Fabric", "Fabric", "LampLit"),
            (PropKind.Hammock, "hammock", "Metal", "Fabric", "Fabric", "Metal"),
            (PropKind.TallBookcase, "tall_bookcase", "Wood", "Folders", "PropAccent", "Folders"),
            (PropKind.ReadingTable, "reading_table", "Wood", "Metal", "Printed", "LampLit"),
            (PropKind.Globe, "globe", "Wood", "Metal", "GlobeMap", "Metal"),
            (PropKind.Copier, "copier", "Ceiling", "Rack", "Rack", "PropScreen"),
            (PropKind.PaperStack, "paper_stack", "Cardboard", "Ceiling", "Wood", "Ceiling"),
            (PropKind.MailShelf, "mail_shelf", "Wood", "Ceiling", "Cardboard", "Ceiling"),
            (PropKind.Shredder, "shredder", "Rack", "Metal", "Metal", "IndicatorOff"),
            (PropKind.MonitorWall, "monitor_wall", "Rack", "Rack", "Rack", "PropScreen"),
            (PropKind.ConsoleDesk, "console_desk", "PropBody", "Rack", "Rack", "PropScreen"),
            (PropKind.MixingDesk, "mixing_desk", "Wood", "Rack", "Metal", "PropScreen"),
            (PropKind.MicStand, "mic_stand", "Rack", "Metal", "Fabric", "Metal"),
            (PropKind.AcousticPanel, "acoustic_panel", "Fabric", "Rack", "Rack", "Rack"),
            (PropKind.DrumKit, "drum_kit", "Ceiling", "Metal", "Metal", "Metal"),
            (PropKind.PoolTable, "pool_table", "Wood", "Felt", "PropAccent", "Felt"),
            (PropKind.Foosball, "foosball", "Wood", "Metal", "PropAccent", "Metal"),
            (PropKind.DartBoard, "dart_board", "Wood", "PropAccent", "Rack", "PropAccent"),
            (PropKind.BarCounter, "bar_counter", "Wood", "Metal", "Rack", "Metal"),
            (PropKind.BarStool, "bar_stool", "Metal", "Fabric", "Fabric", "Metal"),
            (PropKind.LabBench, "lab_bench", "PropBody", "Rack", "Metal", "PropScreen"),
            (PropKind.PartsCabinet, "parts_cabinet", "Metal", "PropAccent", "Rack", "PropAccent"),
            (PropKind.RobotArm, "robot_arm", "BeanBag", "Rack", "Rack", "IndicatorOff"), // the arm in safety orange
            // round 2 (Tools/Blender/rooms2_*.py): five more pieces for every room type, and the vault
            (PropKind.StandingDesk, "standing_desk", "Wood", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.PlanterDivider, "planter_divider", "PlantPot", "Plant", "PropAccent", "PropScreen"),
            (PropKind.MobileWhiteboard, "mobile_whiteboard", "PropAccent", "Metal", "Ceiling", "PropScreen"),
            (PropKind.FilePedestal, "file_pedestal", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.SofaPod, "sofa_pod", "Fabric", "Rubber", "PropAccent", "PropScreen"),
            (PropKind.ExecutiveDesk, "executive_desk", "Wood", "Metal", "Fabric", "LampBulb"),
            (PropKind.FilingCabinet, "filing_cabinet", "PropBody", "Metal", "Metal", "PropScreen"),
            (PropKind.Credenza, "credenza", "PropBody", "Metal", "Wood", "PropScreen"),
            (PropKind.GuestChair, "guest_chair", "Fabric", "Wood", "Wood", "PropScreen"),
            (PropKind.WallClock, "wall_clock", "Ceiling", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.ConferenceTable, "conference_table", "Wood", "Metal", "Metal", "PropScreen"),
            (PropKind.ProjectorScreen, "projector_screen", "PropBody", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.Flipchart, "flipchart", "PropAccent", "Metal", "Ceiling", "PropScreen"),
            (PropKind.AvCredenza, "av_credenza", "PropBody", "Rack", "Wood", "IndicatorOff"), // (its LEDs and the speakerphone's ring: painted, not lit)
            (PropKind.MeetingChair, "meeting_chair", "Fabric", "PropAccent", "Rubber", "PropScreen"),
            (PropKind.InfoKiosk, "info_kiosk", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.SecurityTurnstile, "security_turnstile", "PropBody", "PropAccent", "StairGlass", "PropScreen"),
            (PropKind.RoundBenchPlanter, "round_bench_planter", "Fabric", "Plant", "PropAccent", "PropScreen"),
            (PropKind.LogoTotem, "logo_totem", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.QueueBarrier, "queue_barrier", "Metal", "PropAccent", "Vending", "PropScreen"),
            (PropKind.DiningTable, "dining_table", "Wood", "PropAccent", "Wood", "PropScreen"),
            (PropKind.KitchenIsland, "kitchen_island", "PropBody", "Metal", "PropAccent", "PropScreen"),
            (PropKind.Dishwasher, "dishwasher", "PropBody", "Metal", "Wood", "PropScreen"),
            (PropKind.RecyclingBins, "recycling_bins", "Folders", "Plant", "Vending", "PropScreen"),
            (PropKind.PantryCabinet, "pantry_cabinet", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.DoubleSink, "double_sink", "PropBody", "Metal", "PropAccent", "Mirror"),
            (PropKind.JanitorCart, "janitor_cart", "PropBody", "Rubber", "BeanBag", "PropScreen"),
            (PropKind.ChangingTable, "changing_table", "PropBody", "Metal", "Fabric", "PropScreen"),
            (PropKind.TowelDispenser, "towel_dispenser", "Ceiling", "PropAccent", "Cardboard", "PropScreen"),
            (PropKind.SanitaryBin, "sanitary_bin", "Metal", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.SectionalSofa, "sectional_sofa", "Fabric", "PropAccent", "BeanBag", "PropScreen"),
            (PropKind.EggChair, "egg_chair", "PropBody", "Metal", "Fabric", "PropScreen"),
            (PropKind.SideTable, "side_table", "Wood", "Metal", "Metal", "LampShade"),
            (PropKind.MagazineRack, "magazine_rack", "Wood", "Metal", "Printed", "PropScreen"),
            (PropKind.AreaRug, "area_rug", "Felt", "Fabric", "Fabric", "PropScreen"),
            (PropKind.CorridorBench, "corridor_bench", "Fabric", "Metal", "Wood", "PropScreen"),
            (PropKind.FireCabinet, "fire_cabinet", "PropBody", "Vending", "StairGlass", "PropScreen"),
            (PropKind.NoticeBoard, "notice_board", "Cardboard", "Sheets", "Wood", "PropScreen"),
            (PropKind.BinPair, "bin_pair", "PropBody", "PropAccent", "Folders", "PropScreen"),
            (PropKind.UmbrellaStand, "umbrella_stand", "Metal", "PropAccent", "Fabric", "PropScreen"),
            (PropKind.NetworkCabinet, "network_cabinet", "Rack", "PropAccent", "StairGlass", "PropScreen"),
            (PropKind.UpsUnit, "ups_unit", "PropAccent", "Rack", "PropBody", "PropScreen"),
            (PropKind.CrashCart, "crash_cart", "PropBody", "PropAccent", "Rubber", "PropScreen"),
            (PropKind.CracUnit, "crac_unit", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.TapeLibrary, "tape_library", "Rack", "Folders", "StairGlass", "PropScreen"),
            (PropKind.MetalShelving, "metal_shelving", "Metal", "Folders", "Cardboard", "PropScreen"),
            (PropKind.DrumPair, "drum_pair", "Folders", "PropAccent", "Metal", "PropScreen"),
            (PropKind.HandTruck, "hand_truck", "Vending", "Rubber", "Cardboard", "PropScreen"),
            (PropKind.CrateStack, "crate_stack", "Wood", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.RollingCage, "rolling_cage", "Metal", "PropAccent", "Cardboard", "PropScreen"),
            (PropKind.Plotter, "plotter", "PropBody", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.WorkTable, "work_table", "PropBody", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.SupplyShelf, "supply_shelf", "PropBody", "Folders", "Ceiling", "PropScreen"),
            (PropKind.MailCart, "mail_cart", "Wood", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.PaperBin, "paper_bin", "PropAccent", "Rack", "Metal", "PropScreen"),
            (PropKind.MapBoard, "map_board", "Cardboard", "PropAccent", "Ceiling", "LockLamp"),
            (PropKind.RadioRack, "radio_rack", "Rack", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OperatorChair, "operator_chair", "Fabric", "PropAccent", "Metal", "PropScreen"),
            (PropKind.SupervisorDesk, "supervisor_desk", "PropBody", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.AlarmPanel, "alarm_panel", "PropBody", "Vending", "Metal", "LockLamp"),
            (PropKind.DisplayCase, "display_case", "Wood", "Metal", "Metal", "StairGlass"),
            (PropKind.PlanterLarge, "planter_large", "PlantPot", "Plant", "Wood", "PropScreen"),
            (PropKind.HallBench, "hall_bench", "Wood", "Metal", "Metal", "PropScreen"),
            (PropKind.Sculpture, "sculpture", "Ceiling", "Metal", "Mirror", "PropScreen"),
            (PropKind.DirectoryBoard, "directory_board", "PropBody", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.RowingMachine, "rowing_machine", "PropBody", "PropAccent", "Rubber", "PropScreen"),
            (PropKind.PowerCage, "power_cage", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.KettlebellRack, "kettlebell_rack", "Rack", "PropAccent", "Metal", "PropScreen"),
            (PropKind.MatRack, "mat_rack", "Wood", "Fabric", "Rubber", "PropScreen"),
            (PropKind.CableMachine, "cable_machine", "PropBody", "PropAccent", "Metal", "PropScreen"),
            (PropKind.TowelShelf, "towel_shelf", "Wood", "Ceiling", "Fabric", "PropScreen"),
            (PropKind.LaundryCart, "laundry_cart", "Metal", "Fabric", "Rubber", "PropScreen"),
            (PropKind.BenchIsland, "bench_island", "Metal", "Wood", "Metal", "PropScreen"),
            (PropKind.WeighingScale, "weighing_scale", "PropBody", "Metal", "Rubber", "PropScreen"),
            (PropKind.ShoeRack, "shoe_rack", "Wood", "Fabric", "Rubber", "PropScreen"),
            (PropKind.ExamTable, "exam_table", "PropBody", "PropAccent", "Ceiling", "PropScreen"),
            (PropKind.Wheelchair, "wheelchair", "PropBody", "PropAccent", "Metal", "PropScreen"),
            (PropKind.IvStand, "iv_stand", "Metal", "Rubber", "StairGlass", "PropScreen"),
            (PropKind.DoctorDesk, "doctor_desk", "Wood", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DefibCabinet, "defib_cabinet", "Plant", "Vending", "StairGlass", "IndicatorOff"),
            (PropKind.BunkBed, "bunk_bed", "Metal", "Fabric", "Ceiling", "PropScreen"),
            (PropKind.Daybed, "daybed", "Wood", "Fabric", "BeanBag", "PropScreen"),
            (PropKind.CurtainDivider, "curtain_divider", "Metal", "Fabric", "Rubber", "PropScreen"),
            (PropKind.FloorCushions, "floor_cushions", "Fabric", "BeanBag", "Felt", "PropScreen"),
            (PropKind.NightTable, "night_table", "Wood", "Metal", "Metal", "LampShade"),
            (PropKind.CardCatalog, "card_catalog", "Wood", "Metal", "Metal", "PropScreen"),
            (PropKind.StudyCarrel, "study_carrel", "Fabric", "PropAccent", "Wood", "LampBulb"),
            (PropKind.Lectern, "lectern", "Wood", "Folders", "Ceiling", "PropScreen"),
            (PropKind.WingbackChair, "wingback_chair", "Fabric", "Wood", "Wood", "PropScreen"),
            (PropKind.BookCart, "book_cart", "PropBody", "Rubber", "Folders", "PropScreen"),
            (PropKind.FumeHood, "fume_hood", "PropBody", "Rack", "Metal", "StairGlass"),
            (PropKind.Printer3d, "printer_3d", "PropBody", "Rack", "BeanBag", "PropScreen"),
            (PropKind.ComponentShelf, "component_shelf", "Metal", "Folders", "Vending", "PropScreen"),
            (PropKind.RobotTable, "robot_table", "PropBody", "PropAccent", "BeanBag", "PropScreen"),
            (PropKind.ScopeCart, "scope_cart", "Metal", "PropAccent", "Rubber", "PropScreen"),
            (PropKind.GuitarStand, "guitar_stand", "Vending", "Rack", "Wood", "PropScreen"),
            (PropKind.SynthStand, "synth_stand", "Vending", "Rack", "Ceiling", "PropScreen"),
            (PropKind.VocalBooth, "vocal_booth", "PropBody", "PropAccent", "Fabric", "StairGlass"),
            (PropKind.AmpCabinet, "amp_cabinet", "Rack", "Metal", "Fabric", "IndicatorOff"),
            (PropKind.StudioCouch, "studio_couch", "PropAccent", "Metal", "Metal", "PropScreen"),
            (PropKind.AirHockey, "air_hockey", "Folders", "Rack", "Ceiling", "PropScreen"),
            (PropKind.PokerTable, "poker_table", "Felt", "Rack", "Vending", "PropScreen"),
            (PropKind.Jukebox, "jukebox", "Wood", "Metal", "StairGlass", "LampBulb"),
            (PropKind.Pinball, "pinball", "Vending", "Metal", "Folders", "PropScreen"),
            (PropKind.GamingCorner, "gaming_corner", "Wood", "Rack", "Folders", "PropScreen"),
            (PropKind.DepositWall, "deposit_wall", "Metal", "PropAccent", "PropAccent", "PropScreen"),
            (PropKind.GoldPallet, "gold_pallet", "Gold", "Wood", "Wood", "PropScreen"),
            (PropKind.MoneyCart, "money_cart", "PropBody", "Rubber", "Felt", "PropScreen"),
            (PropKind.CashShelf, "cash_shelf", "Metal", "Felt", "Cardboard", "PropScreen"),
            (PropKind.StorageRack, "storage_rack", "ShopSteel", "ShopYellow", "Metal", "PropScreen"), // Tools/Blender/fittings.py
            // the robots' charging room (Tools/Blender/charging.py): their own make, the same in every style
            (PropKind.ChargingDock, "charging_dock", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            (PropKind.BatteryStack, "battery_stack", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            (PropKind.Generator, "generator", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            (PropKind.ScrapShrine, "scrap_shrine", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            (PropKind.ConduitGrowth, "conduit_growth", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            (PropKind.CableMass, "cable_mass", "RobotShell", "RobotFlesh", "Rubber", "RobotGlow"),
            // the auto repair shop (Tools/Blender/garage.py)
            (PropKind.CarParked, "car_parked", "CarRed", "Rubber", "CarWindow", "CarLens"),
            (PropKind.CarHoodOpen, "car_hood_open", "CarBlue", "Rubber", "CarWindow", "CarLens"),
            (PropKind.LiftCar, "lift_car", "CarSilver", "Rubber", "CarWindow", "CarLens"),
            (PropKind.LiftEmpty, "lift_empty", "ShopYellow", "Rubber", "Metal", "CarLens"),
            (PropKind.CarOnStands, "car_on_stands", "Ceiling", "Rubber", "CarWindow", "CarLens"),
            (PropKind.ToolChest, "tool_chest", "ToolRed", "Rubber", "Metal", "LampBulb"),
            (PropKind.TireChanger, "tire_changer", "ToolRed", "Rubber", "Metal", "PropScreen"),
            (PropKind.WheelBalancer, "wheel_balancer", "ToolRed", "Rubber", "Metal", "PropScreen"),
            (PropKind.TireRack, "tire_rack", "Rack", "Rubber", "Metal", "PropScreen"),
            (PropKind.TireStack, "tire_stack", "Rubber", "Rubber", "Metal", "PropScreen"),
            (PropKind.EngineStand, "engine_stand", "ToolRed", "PropAccent", "Metal", "PropScreen"),
            (PropKind.EngineHoist, "engine_hoist", "ShopYellow", "Rubber", "Metal", "PropScreen"),
            (PropKind.AirCompressor, "air_compressor", "ToolRed", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OilDrain, "oil_drain", "ShopYellow", "Rubber", "Metal", "PropScreen"),
            (PropKind.HoseReel, "hose_reel", "ShopYellow", "Rubber", "Metal", "PropScreen"),
            (PropKind.FloorJack, "floor_jack", "ToolRed", "Rubber", "Metal", "PropScreen"),
            (PropKind.OilDrums, "oil_drums", "Lockers", "Wood", "Metal", "PropScreen"),
            (PropKind.WeldingCart, "welding_cart", "Lockers", "Rubber", "Metal", "PropScreen"),
            (PropKind.BayLines, "bay_lines", "ShopYellow", "ShopYellow", "ShopYellow", "PropScreen"),
            (PropKind.GarageDoor, "garage_door", "Ceiling", "PropAccent", "CarGlass", "PropScreen"),
            (PropKind.PaintRack, "paint_rack", "Vending", "Rack", "Metal", "PropScreen"),
            // the hospital (Tools/Blender/hospital.py)
            (PropKind.BedHeadwall, "bed_headwall", "Metal", "PropAccent", "Metal", "LampBulb"),
            (PropKind.BedCurtain, "bed_curtain", "Curtain", "Metal", "Metal", "PropScreen"),
            (PropKind.NurseStationDesk, "nurse_station", "Ceiling", "MedicalBlue", "Metal", "PropScreen"),
            (PropKind.Gurney, "gurney", "Ceiling", "MedicalBlue", "Metal", "PropScreen"),
            (PropKind.MedicationCart, "medication_cart", "MedicalBlue", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LinenCart, "linen_cart", "MedicalBlue", "Rubber", "Metal", "PropScreen"),
            (PropKind.SurgicalTable, "surgical_table", "Ceiling", "Rubber", "Metal", "PropScreen"),
            (PropKind.SurgicalLights, "surgical_lights", "Ceiling", "Metal", "Metal", "LampBulb"),
            (PropKind.AnesthesiaMachine, "anesthesia_machine", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.InstrumentTable, "instrument_table", "Metal", "SurgicalGreen", "Metal", "PropScreen"),
            (PropKind.ScrubSink, "scrub_sink", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.XrayMachine, "xray_machine", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.CtScanner, "ct_scanner", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.WaitingSeats, "waiting_seats", "MedicalBlue", "Rubber", "Metal", "PropScreen"),
            (PropKind.VitalsMonitor, "vitals_monitor", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.HandSanitizer, "hand_sanitizer", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ClinicBench, "clinic_bench", "Ceiling", "Rack", "Metal", "PropScreen"),
            (PropKind.MedFridge, "med_fridge", "Ceiling", "Rack", "StairGlass", "PropScreen"), // (its Trim is the door's glass)
            (PropKind.MedWorkstation, "med_workstation", "Ceiling", "Rack", "Metal", "PropScreen"), // the hospital's computer: on wheels
            // the morgue (Tools/Blender/hospital_morgue.py)
            (PropKind.MorgueCooler, "morgue_cooler", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.MorgueCoolerSmall, "morgue_cooler_small", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.AutopsyTable, "autopsy_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.BodyTrolley, "body_trolley", "Metal", "Rubber", "Metal", "PropScreen"),
            (PropKind.MorgueCounter, "morgue_counter", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.AutopsyTableCovered, "autopsy_table_covered", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.BodyTrolleySheet, "body_trolley_sheet", "Metal", "Rubber", "Metal", "PropScreen"),
            (PropKind.BodyTrolleyEmpty, "body_trolley_empty", "Metal", "Rubber", "Metal", "PropScreen"),
            (PropKind.XrayViewer, "xray_viewer", "Metal", "PropAccent", "Metal", "ViewerLit"), // (its front glows with its light: not a screen)
            // the clinical lab (Tools/Blender/hospital_lab.py)
            (PropKind.BloodAnalyser, "blood_analyser", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ReagentShelf, "reagent_shelf", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LabIsland, "lab_island", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.BiosafetyCabinet, "biosafety_cabinet", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LabFreezer, "lab_freezer", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            // the pharmacy (Tools/Blender/hospital_pharmacy.py; the dispensing machine: drug_dispenser.py, locked like a code safe)
            (PropKind.PharmacyCounter, "pharmacy_counter", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacyCounterBow, "pharmacy_counter_bow", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacyShelf, "pharmacy_shelf", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacyShelfWood, "pharmacy_shelf_wood", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacyGondola, "pharmacy_gondola", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacySteelShelf, "pharmacy_steel_shelf", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PharmacyTable, "pharmacy_table", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DrugDispenser, "drug_dispenser", "Metal", "PropAccent", "Metal", "Keypad"),
            // the intensive care (hospital_icu.py, hospital_icu_fit.py): its screens glow as the ward's monitors do
            (PropKind.IcuBed, "icu_bed", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.IcuBoom, "icu_boom", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.Ventilator, "ventilator", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.InfusionPole, "infusion_pole", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PatientRecliner, "patient_recliner", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.IcuWallCounter, "icu_wall_counter", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.GlassPartition, "glass_partition", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LouvredCupboard, "louvred_cupboard", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.AdvancedPc, "advanced_pc", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.TallStool, "tall_stool", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OverbedTable, "overbed_table", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.CrrtMachine, "crrt_machine", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ChartingCart, "charting_cart", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.IcuCrashCart, "icu_crash_cart", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.SupplyCart, "supply_cart", "Metal", "PropAccent", "Metal", "PropScreen"),
            // the records archive (hospital_archive_charts/store/desks.py)
            (PropKind.ChartShelf, "chart_shelf", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ChartShelfDouble, "chart_shelf_double", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FileTrolley, "file_trolley", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.CompactShelving, "compact_shelving", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ArchiveShelf, "archive_shelf", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.KickStool, "kick_stool", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FilmRack, "film_rack", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.MicroficheDesk, "microfiche_desk", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.SortingTable, "sorting_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            // the dental clinic (hospital_dental_chair/cabinets/reception.py)
            (PropKind.DentalChair, "dental_chair", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OperatorStool, "operator_stool", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.XrayArm, "xray_arm", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DentalCounter, "dental_counter", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DentalCart, "dental_cart", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DentalPartition, "dental_partition", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.DentalReception, "dental_reception", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.KidsCorner, "kids_corner", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OralCareDisplay, "oral_care_display", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.Aquarium, "aquarium", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.EyeExamUnit, "eye_exam_unit", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.VisionChart, "vision_chart", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.EyeInstrumentTable, "eye_instrument_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.TrialLensCabinet, "trial_lens_cabinet", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OpticalReception, "optical_reception", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FittingTable, "fitting_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FrameDisplayWall, "frame_display_wall", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FrameDisplayTower, "frame_display_tower", "Metal", "PropAccent", "Metal", "PropScreen"),
            // the clinics' labs, imaging, theatres and recovery (hospital_dental_lab/imaging.py, hospital_eye_lab/diagnostics.py, hospital_day_surgery.py)
            (PropKind.DentalLabBench, "dental_lab_bench", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PlasterUnit, "plaster_unit", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.MillingUnit, "milling_unit", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PanoramicXray, "panoramic_xray", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.CbctScanner, "cbct_scanner", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.GlazingBench, "glazing_bench", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LensEdger, "lens_edger", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LensTrayRack, "lens_tray_rack", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OctTable, "oct_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.FundusTable, "fundus_table", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.VisualFieldAnalyzer, "visual_field_analyzer", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.OphthalmicMicroscope, "ophthalmic_microscope", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.PhacoMachine, "phaco_machine", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.RecoveryRecliner, "recovery_recliner", "Metal", "PropAccent", "Metal", "PropScreen"),
            // a general hospital's specialists (hospital_doctors_a/b/c.py)
            (PropKind.EcgCart, "ecg_cart", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.UltrasoundMachine, "ultrasound_machine", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.MagnifierLamp, "magnifier_lamp", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.EntChair, "ent_chair", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.EntUnit, "ent_unit", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.BabyScale, "baby_scale", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.AnatomySkeleton, "anatomy_skeleton", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.PlasterTrolley, "plaster_trolley", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.WallBars, "wall_bars", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            // a general hospital's wards (hospital_ward_bed.py, hospital_ward_bay.py)
            (PropKind.WardHeadwall, "ward_headwall", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.BedsideLocker, "bedside_locker", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.BedCurtainOpen, "bed_curtain_open", "Curtain", "Metal", "Metal", "IndicatorOff"),
            (PropKind.WardSofa, "ward_sofa", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            (PropKind.WardTv, "ward_tv", "Metal", "PropAccent", "Metal", "PropScreen"),
            (PropKind.WardWardrobe, "ward_wardrobe", "Metal", "PropAccent", "Metal", "IndicatorOff"),
            // the apartment block (Tools/Blender/apartments.py)
            (PropKind.DoubleBed, "double_bed", "Wood", "Fabric", "Metal", "PropScreen"),
            (PropKind.Wardrobe, "wardrobe", "Wood", "Metal", "Metal", "PropScreen"),
            (PropKind.Dresser, "dresser", "Wood", "Fabric", "Metal", "PropScreen"),
            (PropKind.Bathtub, "bathtub", "Ceiling", "Ceiling", "Metal", "PropScreen"),
            (PropKind.HomeToilet, "home_toilet", "Ceiling", "Ceiling", "Metal", "PropScreen"),
            (PropKind.BathVanity, "bath_vanity", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.WashingMachine, "washing_machine", "Ceiling", "PropAccent", "Metal", "PropScreen"),
            (PropKind.ShoeCabinet, "shoe_cabinet", "Wood", "Fabric", "Metal", "PropScreen"),
            (PropKind.HallHooks, "hall_hooks", "Wood", "Metal", "Metal", "PropScreen"), // the designed rail (lobby_hall.py): its cradles sit on variants.py hall_hooks_bare's hook points, which the garments are fitted to (PropVariants)
            (PropKind.Mailboxes, "mailboxes", "PropBody", "PropAccent", "Metal", "PropScreen"),
            (PropKind.LowShelf, "low_shelf", "Wood", "Cardboard", "ClothNavy", "PropScreen"),
            (PropKind.ElevatorDoors, "elevator_doors", "Metal", "PropBody", "Metal", "LampBulb"),
        };

        /// <summary>Furniture that opens but whose parts are too shallow for any loot (a workstation's pencil drawers): the house hides nothing there.</summary>
        static readonly HashSet<PropKind> EmptyInside = new() { PropKind.MedWorkstation };

        /// <summary>Kinds hung on a wall or standing on a counter: no collider (nothing walks into them, nothing stands on them).</summary>
        static readonly HashSet<PropKind> NoCollider = new() { PropKind.Microwave, PropKind.HandDryer, PropKind.AcousticPanel, PropKind.DartBoard, PropKind.AreaRug,
            PropKind.BayLines, PropKind.HoseReel, PropKind.BedHeadwall, PropKind.BedCurtain, PropKind.SurgicalLights, PropKind.HandSanitizer,
            PropKind.WardHeadwall, PropKind.BedCurtainOpen, PropKind.WardTv,
            PropKind.HallHooks, PropKind.Mailboxes, PropKind.XrayViewer, PropKind.IcuBoom };

        /// <summary>
        /// The wall clock goes (<see cref="Stealth.Level.ClockHands"/>): its model's hands (AccentClockHour/Minute/Second, made
        /// pointing at twelve) turn about the dial's middle — the middle of the rest of the clock.
        /// </summary>
        static void ClockHands(GameObject go)
        {
            Transform Hand(string name) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(name));
            var c = go.AddComponent<Stealth.Level.ClockHands>();
            c.Hour = Hand("AccentClockHour");
            c.Minute = Hand("AccentClockMinute");
            c.Second = Hand("AccentClockSecond");
            bool any = false;
            var b = new Bounds();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.StartsWith("AccentClock")) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = go.transform.InverseTransformPoint(r.transform.TransformPoint(v));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            c.Pivot = new Vector3(b.center.x, b.center.y, b.max.z);
            if (c.Hour == null && c.Minute == null) Debug.LogWarning("[Builder] the wall clock's model has no hands of its own (AccentClockHour/Minute): it stands still");
        }

        /// <summary>Prefabs of the themed rooms' furniture whose models exist, into <see cref="LevelArt.RoomProps"/>.</summary>
        internal static void BuildRoomProps(LevelArt art)
        {
            string p = LevelPrefabBuilder.PropPrefabs + "/";
            var list = new List<PropPrefab>();
            foreach (var (kind, file, body, accent, trim, eye) in RoomPropTable)
            {
                if (!HasModel(file)) { Debug.LogWarning($"[Builder] no model {file} yet: {kind} is left out"); continue; }
                var prefab = Prefab(p + kind + ".prefab", () =>
                {
                    var go = LevelPrefabBuilder.PropObject(kind.ToString(), file, body, accent, eye, collider: !NoCollider.Contains(kind));
                    PaintTrim(go, trim);
                    if (kind == PropKind.HandDryer) DressDryer(go);
                    if (kind == PropKind.OperatorChair) LevelPrefabBuilder.Rolling(go, 0.475f); // (the foam at 0.505 gives: office_seating2.py)
                    if (PropOpening.Opens.Contains(kind)) LevelPrefabBuilder.Opening(go, kind); // (one list of what opens: the furnisher's — two lists had drifted apart)
                    if (EmptyInside.Contains(kind)) go.GetComponent<Stealth.Items.Storage>().NoLoot = true;
                    if (kind == PropKind.DrugDispenser) LockLikeASafe(go);
                    if (kind == PropKind.GlassPartition) SeeThroughGlass(go);
                    if (kind == PropKind.Aquarium) TankGlass(go);
                    if (kind == PropKind.ChargingDock) go.AddComponent<Stealth.Level.ChargingDock>().FirePrefab = FireBuilder.BuildElectricFire(); // its glow pulses while a robot charges; it burns after an overflow
                    if (kind == PropKind.TallBookcase) FillerBuilder.ShelfFiller(PropSpotsBuilder.BookSpots(PropSpotsBuilder.Strip(PropSpotsBuilder.Strip(go, "Accent"), "Trim"))); // books in muted covers on the boards, a real one standing among them now and then
                    if (kind == PropKind.LowShelf) VariantsBuilder.CubeThings(go);
                    if (kind == PropKind.WallClock) ClockHands(go);
                    if (kind == PropKind.BookCart) VariantsBuilder.CartBooks(go);
                    if (kind == PropKind.MagazineRack) FillerBuilder.SpotStandIns(go, "magazine"); // a muted magazine in every slot the real one is not in
                    if (kind == PropKind.ShoeRack) FillerBuilder.ShoeRackSpots(go);             // the real boots on top (nothing grey on the tiers)
                    // (no garments on the hall's hooks: they looked like things to take)
                    if (kind == PropKind.HospitalBed) VariantsBuilder.Bedding(go);
                    HouseAccents(go);
                    OwnLamp(go, kind);
                    if (kind == PropKind.SideTable) SwitchedLamp(go);
                    if (WorkLights.TryGetValue(kind, out var work)) WorkLightOn(go, work);
                    return go;
                });
                var id = LoadableObjectIdEditorUtility.CreateLoadableObjectId(prefab);
                list.Add(new PropPrefab { Kind = kind, Prefab = new Unity.Loading.Loadable<GameObject>(in id) });
            }
            // (loadable, P27: a house loads only the pieces it places)
            static Object Of(PropPrefab p) => p.Prefab != null ? LoadableObjectIdEditorUtility.LoadableObjectIdToObject(p.Prefab.LoadableObjectId) : null;
            if (art.RoomProps != null && art.RoomProps.Length == list.Count && art.RoomProps.Zip(list, (a, b) => a.Kind == b.Kind && Of(a) == Of(b) && Of(a) != null).All(x => x)) return;
            art.RoomProps = list.ToArray();
            EditorUtility.SetDirty(art);
        }

        /// <summary>
        /// The parts named AccentHouse… in the house's one accent (<see cref="Stealth.Level.AccentParts"/>): cloth where it is a
        /// curtain or a throw, vinyl on a seat, moulded plastic else; painted in the first finish's here.
        /// </summary>
        static void HouseAccents(GameObject go)
        {
            var parts = new List<Stealth.Level.AccentParts.Part>();
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("AccentHouse")) continue;
                string made = r.name.StartsWith("AccentHouseCurtain") || r.name.StartsWith("AccentHouseThrow") ? "WardCloth" : r.name.StartsWith("AccentHouseVinyl") ? "WardVinyl" : "WardPlastic";
                var colours = MaterialsBuilder.HouseAccentNames.Select(n => M(made + n)).ToArray();
                r.sharedMaterial = colours[0];
                parts.Add(new Stealth.Level.AccentParts.Part { Renderer = r, Colours = colours });
            }
            if (parts.Count > 0) go.AddComponent<Stealth.Level.AccentParts>().Parts = parts.ToArray();
        }

        /// <summary>
        /// The pharmacy's dispensing machine (drug_dispenser.py): its cabinet is locked as a safe is (Items.SafeBox), always
        /// with a code (Level.SafeCodes): the lamp and the three digit lamps from the model, the keypad in its dial's place;
        /// it fills itself when opened, as a safe does.
        /// </summary>
        static void LockLikeASafe(GameObject go)
        {
            go.GetComponent<Stealth.Items.Storage>().NoLoot = true;
            var box = go.AddComponent<Stealth.Items.SafeBox>();
            box.Keypad = go.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("EyeLamp"));
            box.Digits = go.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("EyeDigit")).OrderBy(r => r.name).ToArray();
            box.CodePad = CodeSafesBuilder.BuildSafeKeypad(go, box);
            // the window onto its racks of packs: clear glass (no surface of the sets is see-through)
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.name.StartsWith("AccentGlass")) r.sharedMaterial = M("StairGlass");
        }

        /// <summary>
        /// The intensive care's glass partition (hospital_icu_fit.py): its pane clear glass that casts no shadow, on the layer
        /// sight and light pass through (<see cref="LevelMetrics.CeilingLayer"/>: robots see through it, as through a window)
        /// but bodies do not; that layer is left out of the navmesh, so a volume over the whole panel keeps robots off it.
        /// </summary>
        static void SeeThroughGlass(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.StartsWith("AccentGlass")) continue;
                r.sharedMaterial = M("StairGlass");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.gameObject.layer = LevelMetrics.CeilingLayer;
            }
            var foot = PropFootprints.FootprintOf(PropKind.GlassPartition);
            var block = go.AddComponent<Unity.AI.Navigation.NavMeshModifierVolume>();
            block.center = new Vector3(0f, 1.2f, 0f);
            block.size = new Vector3(foot.width + 0.6f, 2.4f, foot.height + 1.0f); // (the glass is out of the bake: the agent's radius each side)
            block.area = 1; // Not Walkable
        }

        /// <summary>A fish tank: its glass and water see-through (the fish, plants and rocks inside show), casting no shadow.</summary>
        static void TankGlass(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool glass = r.name.StartsWith("AccentGlass"), water = r.name.StartsWith("AccentWater");
                if (!glass && !water) continue;
                r.sharedMaterial = M(glass ? "StairGlass" : "AquariumWater");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>A lamp that is part of a piece of furniture: its light (GlowLamp).</summary>
        readonly struct LampLook
        {
            public readonly Color Colour;
            public readonly float Intensity, Range, Angle, Lift;
            public readonly bool Shadows;
            /// <summary>The picture's light sits in the shade itself (the one over it is the game's only).</summary>
            public readonly bool Inside;
            public LampLook(Color colour, float intensity, float range, float angle, float lift, bool shadows, bool inside = false)
            { Colour = colour; Intensity = intensity; Range = range; Angle = angle; Lift = lift; Shadows = shadows; Inside = inside; }
        }

        /// <summary>
        /// Furniture with a lamp of its own, and the light it gives. A table lamp's light is shadowed (it stands by a wall:
        /// without shadows its pool lay on the neighbour's floor too). The eye sees another light, in the shade itself, a
        /// wide cone down (<see cref="GlowLamp.Picture"/>; play of 2026-12-11: hung half a metre over the shade, "the light
        /// source is much above the lamp" — the shade's top and the wall over it were lit from the air), and the one
        /// over the shade stays for the robots, undrawn. The reading table has two lamps: one light over both, as
        /// before. A light strip's is a short shadowless spot.
        /// </summary>
        static readonly Dictionary<PropKind, LampLook> FurnitureLamps = new()
        {
            [PropKind.NightTable] = new LampLook(new Color(1f, 0.82f, 0.55f), 0.9f, 2.6f, 120f, 0.55f, true, true),
            [PropKind.SideTable] = new LampLook(new Color(1f, 0.82f, 0.55f), 0.9f, 2.6f, 120f, 0.55f, true, true),
            [PropKind.ReadingTable] = new LampLook(new Color(1f, 0.86f, 0.6f), 1f, 2.8f, 130f, 0.6f, true),
            [PropKind.SleepPod] = new LampLook(new Color(0.85f, 0.92f, 1f), 0.5f, 1.6f, 130f, 0.3f, false),
        };

        // (the eye's light in the shade: 0.5 until 2026-12-15 put ~8700 lx on the table top under it, 5–10× a bedside lamp's
        // 470–800 lm; at 0.15 the top under it gets ~2600 lx and the wall a metre off ~70 lx, as a real one)
        const float PictureShare = 0.15f, PictureAngle = 150f;

        /// <summary>The light of the lamp that is part of this kind of furniture, if it has one.</summary>
        internal static void OwnLamp(GameObject go, PropKind kind)
        {
            if (FurnitureLamps.TryGetValue(kind, out var lamp)) FurnitureLamp(go, lamp);
        }

        /// <summary>Hangs a small light over the glowing parts (Eye*) of a piece of furniture: a pool under its lamp, seen by robots.</summary>
        static void FurnitureLamp(GameObject go, LampLook look)
        {
            var bulbs = go.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Eye")).ToArray();
            if (bulbs.Length == 0) { Debug.LogWarning($"[Builder] {go.name}: nothing glows — no lamp"); return; }
            var box = bulbs[0].bounds;
            foreach (var b in bulbs) box.Encapsulate(b.bounds);
            var lamp = LevelLightBuilder.Lamp(go.transform, "Light", GlowLamp.Above(box, look.Lift), Quaternion.Euler(90f, 0f, 0f), LightType.Spot, look.Colour, look.Intensity, look.Range,
                look.Shadows ? LightShadows.Soft : LightShadows.None, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow); // small: low maps (LightBudget.Cost)
            lamp.spotAngle = look.Angle;
            lamp.innerSpotAngle = look.Angle * 0.3f;
            if (look.Shadows) lamp.shapeRadius = LevelLightBuilder.TableShade;
            if (look.Shadows)
                foreach (var b in bulbs) b.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // (the shade does not shadow the light that stands for its bulb)
            var glow = go.AddComponent<GlowLamp>();
            glow.Lamp = lamp;
            glow.Bulbs = bulbs;
            glow.Lift = look.Lift;
            if (!look.Inside) return;
            // the light the eye sees: in the shade, half the game's (the table is a hand's width under it), no LightSource
            var picture = AssetBuilder.Child(go.transform, "Glow", box.center).AddComponent<Light>();
            picture.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            picture.type = LightType.Spot;
            picture.color = look.Colour;
            picture.intensity = look.Intensity * PictureShare;
            picture.range = look.Range;
            picture.spotAngle = PictureAngle;
            picture.innerSpotAngle = PictureAngle * 0.3f;
            picture.shapeRadius = LevelLightBuilder.TableShade;
            LevelLightBuilder.ShadowedLight(picture, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
            glow.Picture = picture;
            // what glows here is the shade itself, its bulb in its middle: brightest round it, dimmer to the rims (ShadeGlow)
            var shade = go.AddComponent<ShadeGlow>();
            shade.Shades = bulbs;
            shade.Bulbs = bulbs;
            shade.UpShare = LevelLightBuilder.TableLampUp; // (the lamps with a shade: open at the top)
        }

        /// <summary>
        /// The working light of a piece of equipment (EquipmentLight): a short spot without shadows, either under a shelf
        /// (<see cref="Shelf"/>: the shelf's height in the model, metres — the light hangs under its open edge) or behind
        /// a glass front (<see cref="Glass"/>: how the glass part's name begins — the light hangs inside, by the glass's top).
        /// </summary>
        internal readonly struct WorkLight
        {
            /// <summary>The model's part the light belongs to (a name's start): the glass, or the part the shelf is in.</summary>
            public readonly string Part;
            /// <summary>Over 0: the light hangs under the shelf at this height; 0: behind the glass.</summary>
            public readonly float Shelf;
            /// <summary>How many lights along the shelf.</summary>
            public readonly int Count;
            /// <summary>The light sits in the glowing part itself (a lamp's head, a light box) and leans away from the piece.</summary>
            public readonly bool Lamp;
            public readonly Color Colour;
            /// <summary>Tilt: degrees off straight down, towards the open side (a shelf) or towards the glass (negative: away from it).
            /// Lift: over the glass's top. Depth: behind the glass.</summary>
            public readonly float Intensity, Range, Angle, Tilt, Lift, Depth;
            WorkLight(string part, float shelf, int count, Color colour, float intensity, float range, float angle, float tilt, float lift, float depth, bool lamp = false)
            { Lamp = lamp; Part = part; Shelf = shelf; Count = count; Colour = colour; Intensity = intensity; Range = range; Angle = angle; Tilt = tilt; Lift = lift; Depth = depth; }
            public static WorkLight UnderShelf(string part, float shelf, int count, Color colour, float intensity, float range, float angle, float tilt) =>
                new(part, shelf, count, colour, intensity, range, angle, tilt, 0f, 0f);
            public static WorkLight InLamp(string part, Color colour, float intensity, float range, float angle, float tilt) =>
                new(part, 0f, 1, colour, intensity, range, angle, tilt, 0f, 0f, true);
            public static WorkLight BehindGlass(string glass, Color colour, float intensity, float range, float angle, float tilt, float lift, float depth) =>
                new(glass, 0f, 1, colour, intensity, range, angle, tilt, lift, depth);
        }

        /// <summary>
        /// Equipment with working lights of its own — only where the lamp is plain to see or plainly hidden (play of
        /// 2026-12-11: the bench's strip, the fridge's and the medicine cabinet's lamps lit their shelves from no
        /// source one could see, through glass; they are gone until their models have a lamp). The
        /// fume hood: the lamp under its housing, on the worktop inside. The glass lamps lean to the glass, away from the
        /// wall the piece stands against, and end before the floor: unshadowed, they must not reach the room behind.
        /// </summary>
        // (the intensities: a third of the first set's — play of 2026-12-10: "light in furniture is too obvious", a burnt
        // pool on the cabinet's top shelf with no source to be seen)
        static readonly Dictionary<PropKind, WorkLight> WorkLights = new()
        {
            [PropKind.FumeHood] = WorkLight.BehindGlass("EyeSash", new Color(0.9f, 0.95f, 1f), 0.18f, 1.3f, 100f, 10f, 0.15f, 0.3f),
            // the film viewer's light box on whoever reads it, the show case's lamp on what it shows
            [PropKind.XrayViewer] = WorkLight.InLamp("Eye", new Color(0.85f, 0.93f, 1f), 0.135f, 1.8f, 80f, 45f),
            [PropKind.DisplayCase] = WorkLight.BehindGlass("Eye", new Color(1f, 0.93f, 0.8f), 0.15f, 1.1f, 90f, 0f, -0.03f, 0f),
        };

        /// <summary>Hangs a piece of equipment's working light where its model has the shelf or the glass (found in the mesh: the model may be turned or mirrored on import).</summary>
        internal static void WorkLightOn(GameObject go, WorkLight look)
        {
            // every vertex in the prefab's own space: all of it, and the part the light belongs to
            bool anyAll = false, anyPart = false;
            Bounds all = default, part = default;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                bool named = mf.name.StartsWith(look.Part);
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (anyAll) all.Encapsulate(p); else { all = new Bounds(p, Vector3.zero); anyAll = true; }
                    if (!named || (look.Shelf > 0f && Mathf.Abs(p.y - look.Shelf) > 0.03f)) continue;
                    if (anyPart) part.Encapsulate(p); else { part = new Bounds(p, Vector3.zero); anyPart = true; }
                }
            }
            if (!anyPart) { Debug.LogWarning($"[Builder] {go.name}: no {look.Part}{(look.Shelf > 0f ? $" at {look.Shelf} m" : "")} in its model — no working light"); return; }
            // the thin way: across the shelf, through the glass
            bool alongX = part.size.x >= part.size.z;
            Vector3 thin = alongX ? Vector3.forward : Vector3.right;
            float mid = Vector3.Dot(part.center, thin), half = Vector3.Dot(part.extents, thin), centre = Vector3.Dot(all.center, thin);
            Vector3 at, dir;
            float tilt = look.Tilt * Mathf.Deg2Rad;
            if (look.Lamp)
            {
                // in the glowing part, under its top, leaning the way the part stands off the piece's middle
                var off = part.center - all.center;
                off.y = 0f;
                var outward = off.magnitude < 0.02f ? Vector3.zero : Mathf.Abs(off.x) >= Mathf.Abs(off.z) ? new Vector3(Mathf.Sign(off.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(off.z));
                at = part.center;
                at.y = part.max.y - 0.01f;
                dir = Vector3.down * Mathf.Cos(tilt) + outward * Mathf.Sin(tilt);
            }
            else if (look.Shelf > 0f)
            {
                // under the shelf's open edge (the one nearer the piece's middle), turned a little out over the worktop
                float outward = centre >= mid ? 1f : -1f;
                at = part.center + thin * (outward * (half - 0.04f));
                at.y = part.min.y - 0.02f;
                dir = Vector3.down * Mathf.Cos(tilt) + thin * (outward * Mathf.Sin(tilt));
            }
            else
            {
                float inward = centre >= mid ? 1f : -1f;
                at = part.center + thin * (inward * look.Depth);
                at.y = part.max.y + look.Lift;
                dir = Vector3.down * Mathf.Cos(tilt) - thin * (inward * Mathf.Sin(tilt));
            }
            var lights = new Light[look.Count];
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            float length = Vector3.Dot(part.size, along);
            for (int i = 0; i < look.Count; i++)
            {
                // (spread along the part: each light in the middle of its share of the length)
                var light = AssetBuilder.Child(go.transform, look.Count > 1 ? $"WorkLight{i}" : "WorkLight", at + along * (((i + 0.5f) / look.Count - 0.5f) * length)).AddComponent<Light>();
                light.transform.localRotation = Quaternion.LookRotation(dir, along);
                light.type = LightType.Spot;
                light.color = look.Colour;
                light.intensity = look.Intensity;
                light.range = look.Range;
                light.spotAngle = look.Angle;
                light.innerSpotAngle = look.Angle * 0.4f;
                light.shadows = LightShadows.None; // (short and aimed down: it stays in its piece; not a LightSource — robots do not count it)
                lights[i] = light;
            }
            go.AddComponent<EquipmentLight>().Lights = lights;
        }

        internal static bool HasModel(string file)
        {
            try { return AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file)) != null; }
            catch (System.IO.FileNotFoundException) { return false; }
        }

        /// <summary>Parts named Trim* take their own material (PropObject paints them as the body).</summary>
        static void PaintTrim(GameObject go, string trim)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                if (r.gameObject.name.StartsWith("Trim")) r.sharedMaterial = M(trim);
        }

        /// <summary>The lamp of the piece is switched with E (TableLamp): its light and the glow of its shade.</summary>
        static void SwitchedLamp(GameObject go)
        {
            var lamp = go.AddComponent<TableLamp>();
            lamp.Glow = go.GetComponent<GlowLamp>();
            lamp.Shade = go.GetComponent<ShadeGlow>();
        }

        /// <summary>The dryer: E switches it on (HandDryer), its roar is a 3D sound heard down the corridor, the LED lights.</summary>
        static void DressDryer(GameObject go)
        {
            var dryer = go.AddComponent<HandDryer>();
            var sound = go.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.loop = false;
            sound.spatialBlend = 1f;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 2f;
            sound.maxDistance = 22f;
            sound.volume = 0.9f;
            dryer.Sound = sound;
            dryer.Led = go.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("Eye"));
            if (dryer.Led != null) dryer.Led.enabled = false;
        }

        /// <summary>
        /// Every kind of room in the realistic facility style (S16), as real buildings finish them: the walls (a dado or
        /// tiling to a height under them), the ceiling and the floor of one look together. A type listed several times has
        /// that many looks, each room wearing one by the house seed (StyleGeometry.RoomLookOf / RoomFloorOf: the same count
        /// of looks and floors pairs them — a tiled wall comes with its tiled floor). Toilets tiled to head height in
        /// white, blue or metro tiles over porcelain, mosaic or terrazzo; kitchens with a tiled splash band; clinics in
        /// gloss paint over sheet vinyl; offices under acoustic tiles over carpet tiles; service corridors in painted block
        /// with an oil-painted dado; lounges papered; stores in bare concrete. (Hospitals, garages, flats and the abandoned
        /// station dress their own rooms over these: Data/Styles/Houses.) Sizes are metres a texture covers.
        /// </summary>
        static (RoomLook look, RoomFloor floor)[] RealisticRooms()
        {
            (RoomLook, RoomFloor) R(RoomType room, string wall, float wallTile, string lower, float lowerHeight, float lowerTile, string ceiling, float ceilingTile,
                string floor, float floorTile, bool plain = true) => (new RoomLook
            {
                Room = room, Wall = wall != null ? StyleKitBuilder.K(wall) : null, WallTile = wallTile, Lower = lower != null ? StyleKitBuilder.K(lower) : null, LowerTile = lowerTile,
                LowerHeight = lowerHeight, Plain = plain, Ceiling = ceiling != null ? StyleKitBuilder.K(ceiling) : null, CeilingTile = ceilingTile,
            }, new RoomFloor { Room = room, Material = StyleKitBuilder.K(floor), Tile = floorTile });
            const float Tile = 0.6f, Mosaic = 0.3f, Block = 1.2f, Paper = 0.53f, Porcelain = 1.2f, Vinyl = 1.5f, Carpet = 2f, Acoustic = 1.2f, Plaster = 2.5f;
            return new[]
            {
                // toilets: tiled to head height (white, blue, metro, a green metro dado), porcelain, mosaic or terrazzo underfoot
                R(RoomType.Restroom, "Paint_White", 2.5f, "Fin_TileWhite", 2.0f, Tile, "Fin_Acoustic", Acoustic, "Fin_FloorTileGrey", Porcelain),
                R(RoomType.Restroom, "Paint_White", 2.5f, "Fin_SubwayWhite", 1.5f, Tile, "Fin_PlasterCeiling", Plaster, "Fin_MosaicFloor", Mosaic),
                R(RoomType.Restroom, "Paint_White", 2.5f, "Fin_TileBlue", 2.0f, Tile, "Fin_Acoustic", Acoustic, "Fin_FloorTileDark", Porcelain),
                R(RoomType.Restroom, "Paint_Sage", 2.5f, "Fin_SubwayGreen", 1.3f, Tile, "Fin_PlasterCeiling", Plaster, "Fin_Terrazzo", 2f),
                R(RoomType.LockerRoom, "Real_BeigeWall", 2.5f, "Fin_TileGreen", 1.6f, Tile, "Fin_Acoustic", Acoustic, "Fin_FloorTileGrey", Porcelain),
                R(RoomType.LockerRoom, "Fin_BlockPainted", Block, "Fin_BlockGreen", 1.3f, Block, "Ceiling_Concrete", 3f, "Fin_Vinyl", Vinyl),
                R(RoomType.LockerRoom, "Paint_White", 2.5f, "Fin_MosaicBlue", 1.6f, Mosaic, "Fin_Acoustic", Acoustic, "Fin_MosaicFloor", Mosaic),
                // kitchens: a tiled band behind the counters, checker, porcelain or vinyl
                R(RoomType.Kitchen, "Real_Plaster", 2.5f, "Fin_TileCream", 1.4f, Tile, "Fin_PlasterCeiling", Plaster, "Real_CheckerTiles", 1.5f),
                R(RoomType.Kitchen, "Paint_White", 2.5f, "Fin_SubwayWhite", 1.5f, Tile, "Fin_Acoustic", Acoustic, "Fin_FloorTileBeige", Porcelain),
                R(RoomType.Kitchen, "Paint_Sage", 2.5f, "Fin_SubwayWhite", 1.4f, Tile, "Fin_PlasterCeiling", Plaster, "Fin_VinylBeige", Vinyl),
                R(RoomType.Gym, "Real_ConcreteWall", 3f, "Wall_Padding", 1.2f, 1f, "Ceiling_Concrete", 3f, "Floor_Rubber", 1f),
                R(RoomType.Gym, "Fin_BlockPainted", Block, "Wall_Padding", 1.2f, 1f, "Ceiling_Concrete", 3f, "Floor_Rubber", 1f),
                // clinic rooms: gloss paint, a tiled splash, sheet vinyl
                R(RoomType.Infirmary, "Paint_White", 2.5f, "Fin_TileWhite", 1.2f, Tile, "Fin_Acoustic", Acoustic, "Fin_Vinyl", Vinyl),
                R(RoomType.Infirmary, "Paint_Sage", 2.5f, "Fin_TileWhite", 1.2f, Tile, "Fin_Acoustic", Acoustic, "Fin_VinylBlue", Vinyl),
                R(RoomType.Lab, "Paint_White", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_Vinyl", Vinyl),
                R(RoomType.Lab, "Fin_BlockPainted", Block, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_Terrazzo", 2f),
                R(RoomType.Server, "Wall_Panels", 2f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Real_ConcreteClean", 2f),
                R(RoomType.Server, "Fin_BlockGrey", Block, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_VinylBlue", Vinyl),
                R(RoomType.ControlRoom, "Wall_Panels", 2f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Floor_CarpetCharcoal", 1f),
                R(RoomType.ControlRoom, "Paint_Slate", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileGrey", Carpet),
                // stores and plant rooms: bare concrete, or painted block over a clean slab
                R(RoomType.Storage, "Real_ConcreteWall", 3f, null, 0f, 1f, "Ceiling_Concrete", 3f, "Real_HangarConcrete", 3f),
                R(RoomType.Storage, "Fin_BlockGrey", Block, null, 0f, 1f, "Ceiling_Concrete", 3f, "Real_ConcreteClean", 2f),
                R(RoomType.Utility, "Real_ConcreteWall", 3f, null, 0f, 1f, "Ceiling_Concrete", 3f, "Real_HangarConcrete", 3f),
                R(RoomType.Utility, "Fin_BlockGrey", Block, null, 0f, 1f, "Ceiling_Concrete", 3f, "Real_ConcreteClean", 2f),
                R(RoomType.CopyRoom, "Real_BeigeWall", 2.5f, null, 0f, 1f, "Real_CeilingTiles", 1.2f, "Fin_CarpetTileGrey", Carpet),
                R(RoomType.CopyRoom, "Paint_Sage", 2.5f, null, 0f, 1f, "Real_CeilingTiles", 1.2f, "Fin_Vinyl", Vinyl),
                R(RoomType.Studio, "Real_RawPlanks", 2f, null, 0f, 1f, null, 0f, "Real_PlankFloor", 2f),
                R(RoomType.GameRoom, "Real_Brick", 2f, null, 0f, 1f, null, 0f, "Real_Carpet", 2f),
                R(RoomType.GameRoom, "Fin_PaperDiamond", Paper, null, 0f, 1f, null, 0f, "Fin_CarpetTileBrown", Carpet),
                R(RoomType.Library, "Real_PaneledWood", 2f, null, 0f, 1f, null, 0f, "Real_Herringbone", 2f, plain: false),
                R(RoomType.Library, "Fin_PaperStripeGreen", Paper, "Real_PaneledWood", 1.0f, 1f, null, 0f, "Real_Herringbone", 2f, plain: false),
                R(RoomType.Meeting, "Real_Plaster", 2.5f, null, 0f, 1f, "Real_CeilingTiles", 1.2f, "Real_Carpet", 2f, plain: false),
                R(RoomType.Meeting, "Real_Plaster", 2.5f, "Real_PaneledWood", 1.0f, 1f, "Real_CeilingTiles", 1.2f, "Fin_CarpetTileBrown", Carpet, plain: false),
                R(RoomType.Meeting, "Paint_Slate", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileGrey", Carpet, plain: false),
                R(RoomType.Meeting, "Fin_PaperStripe", Paper, null, 0f, 1f, "Fin_PlasterCeiling", Plaster, "Fin_CarpetTileBlue", Carpet, plain: false),
                // rooms to sit in: plaster or paper over laminate, parquet or carpet
                R(RoomType.Lounge, "Real_Plaster2", 2.5f, null, 0f, 1f, null, 0f, "Real_Laminate", 2f, plain: false),
                R(RoomType.Lounge, "Fin_PaperDiamond", Paper, null, 0f, 1f, null, 0f, "Real_Herringbone", 2f, plain: false),
                R(RoomType.Lounge, "Fin_PaperFloral", Paper, null, 0f, 1f, null, 0f, "Real_Laminate", 2f, plain: false),
                R(RoomType.NapRoom, "Real_Plaster2", 2.5f, null, 0f, 1f, null, 0f, "Floor_CarpetBlue", 1f),
                R(RoomType.NapRoom, "Fin_PaperStripeGreen", Paper, null, 0f, 1f, null, 0f, "Fin_CarpetTileBlue", Carpet),
                // the facility's own spaces: a lobby with a wood dado over marble or terrazzo, corridors with a painted
                // protection band to a trolley's height over vinyl, or painted block with an oil-painted dado over terrazzo
                R(RoomType.Lobby, "Real_Plaster", 2.5f, "Real_PaneledWood", 1.1f, 1f, "Real_CeilingTiles", 1.2f, "Real_Marble", 2f, plain: false),
                R(RoomType.Lobby, "Real_Plaster", 2.5f, null, 0f, 1f, "Fin_PlasterCeiling", Plaster, "Fin_Terrazzo", 2f, plain: false),
                R(RoomType.Lobby, "Paint_Slate", 2.5f, "Real_PaneledWood", 1.1f, 1f, "Fin_Acoustic", Acoustic, "Fin_TerrazzoWarm", 2f, plain: false),
                R(RoomType.Corridor, "Real_BeigeWall", 2.5f, "Paint_Band", 1.0f, 1f, "Fin_Acoustic", Acoustic, "Fin_Vinyl", Vinyl, plain: false),
                R(RoomType.Corridor, "Real_Plaster", 2.5f, "Paint_Band", 1.0f, 1f, "Fin_Acoustic", Acoustic, "Fin_VinylBeige", Vinyl, plain: false),
                R(RoomType.Corridor, "Fin_BlockPainted", Block, "Fin_BlockGreen", 1.2f, Block, "Fin_Acoustic", Acoustic, "Fin_Terrazzo", 2f, plain: false),
                R(RoomType.Hall, "Real_BeigeWall", 2.5f, "Paint_Band", 1.0f, 1f, null, 0f, "Fin_Vinyl", Vinyl, plain: false),
                R(RoomType.Hall, "Real_Plaster", 2.5f, null, 0f, 1f, null, 0f, "Fin_Terrazzo", 2f, plain: false),
                // offices: plain beige, two-tone with a darker dado band and its rail, a sage wall, a slate one — over
                // broadloom or carpet tiles of three colours
                R(RoomType.Office, "Real_BeigeWall", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Real_Carpet", 2f, plain: false),
                R(RoomType.Office, "Real_BeigeWall", 2.5f, "Paint_Band", 0.9f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileGrey", Carpet, plain: false),
                R(RoomType.Office, "Paint_Sage", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileBlue", Carpet, plain: false),
                R(RoomType.Office, "Paint_Slate", 2.5f, "Paint_White", 0.9f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileBrown", Carpet, plain: false),
                R(RoomType.OpenSpace, "Real_BeigeWall", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileGrey", Carpet, plain: false),
                R(RoomType.OpenSpace, "Real_Plaster", 2.5f, "Paint_Band", 0.9f, 1f, "Fin_Acoustic", Acoustic, "Real_Carpet", 2f, plain: false),
                R(RoomType.OpenSpace, "Paint_Slate", 2.5f, null, 0f, 1f, "Fin_Acoustic", Acoustic, "Fin_CarpetTileBlue", Carpet, plain: false),
                R(RoomType.ChargingStation, "Wall_Panels", 2f, null, 0f, 1f, "Ceiling_Concrete", 3f, "Real_ConcreteClean", 2f),
            };
        }

        /// <summary>Walls and ceilings of the realistic facility style's rooms (<see cref="RealisticRooms"/>).</summary>
        internal static RoomLook[] RealisticRoomLooks() => RealisticRooms().Select(r => r.look).ToArray();

        /// <summary>Floors of the realistic facility style's rooms, one for each look (<see cref="RealisticRooms"/>).</summary>
        internal static RoomFloor[] RealisticRoomFloors() => RealisticRooms().Select(r => r.floor).ToArray();
    }
}
