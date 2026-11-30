using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Configs;
using UnityEditor;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What things are made of: the PBR surfaces of Art/Textures/Surfaces (Tools/Art/generate_surfaces.py) on the furniture
    /// and fittings of a house (<see cref="SurfaceSet"/>, worn by the houses whose <see cref="HouseLook.Surfaces"/> names it)
    /// and on the items. A surface is neutral: a thing keeps its colour, the surface gives it grain, sheen and wear.
    /// </summary>
    public static partial class AssetBuilder
    {
        const string SurfaceTextures = Root + "/Art/Textures/Surfaces", CoverTextures = Root + "/Art/Textures/Covers", SurfacesDir = StylesDir + "/Surfaces";

        /// <summary>A surface: how many metres one tile covers (the models' UVs are metres), how light its texture is.</summary>
        static readonly Dictionary<string, SurfaceLook> Surfaces = new()
        {
            // (factory paint is even: its clouds at 0.035 mottled a server rack and a steel cabinet like plaster)
            ["powdercoat"] = new(0.6f) { Relief = 1.0f, Clouds = 0.018f, Under = 0.66f, UnderMetal = 0.4f, UnderSmooth = 0.5f, Smudges = 0.5f, Scratches = 0.45f, Edges = 0.45f },
            // enamel and lacquer (appliances, vending machines, car paint, arcade cabinets): one even gloss — fingerprints dull
            // it in a few places, a chip at an edge shows a dark primer (not steel: under car paint, a cabinet's lacquer or a
            // plastic there is none); heavy prints and a pale rubbed edge read as chalk, not enamel
            ["gloss"] = new(1f) { Relief = 0.2f, Clouds = 0.008f, Under = 0.4f, UnderMetal = 0f, UnderSmooth = 0.35f, Smudges = 0.3f, Scratches = 0.2f, Edges = 0.12f },
            ["plastic"] = new(0.9f) { Relief = 0.6f, Clouds = 0.03f, Lighter = 1.25f, UnderSmooth = 0.6f, Smudges = 0.5f, Scratches = 0.4f, Edges = 0.35f },
            ["plastic_rough"] = new(0.9f) { Relief = 0.6f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.55f, Smudges = 0.6f, Scratches = 0.6f, Edges = 0.5f },
            ["laminate"] = new(0.8f) { Relief = 0.35f, Clouds = 0.025f, Lighter = 0.62f, UnderSmooth = 0.2f, Smudges = 0.55f, Scratches = 0.5f, Edges = 0.4f },
            ["fabric"] = new(0.35f) { Relief = 1.6f, Clouds = 0.06f, Lighter = 1.25f, UnderSmooth = 0.08f, Edges = 0.3f, Stains = 0.25f },
            ["wool"] = new(0.4f) { Relief = 1.6f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.06f, Edges = 0.25f, Stains = 0.2f },
            ["cloth"] = new(0.22f) { Relief = 0.7f, Clouds = 0.05f, Lighter = 1.15f, UnderSmooth = 0.1f, Edges = 0.15f, Stains = 0.15f },
            ["felt"] = new(0.5f) { Relief = 0.5f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.08f, Edges = 0.3f, Stains = 0.2f },
            ["leather"] = new(0.45f) { Relief = 1.8f, Clouds = 0.06f, Lighter = 1.28f, UnderSmooth = 0.55f, Smudges = 0.45f, Scratches = 0.25f, Edges = 0.5f },
            ["rubber"] = new(0.25f) { Relief = 0.8f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.3f, Smudges = 0.2f, Scratches = 0.25f, Edges = 0.2f, Stains = 0.25f },
            ["steel"] = new(0.6f) { Relief = 0.8f, Clouds = 0.03f, Lighter = 1.2f, UnderMetal = 0.8f, UnderSmooth = 0.7f, Smudges = 0.6f, Scratches = 0.5f, Edges = 0.3f },
            ["ceramic"] = new(0.9f) { Relief = 0.5f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.35f, Scratches = 0.1f, Edges = 0.05f, Runs = 0.25f },
            ["cardboard"] = new(0.6f) { Relief = 1.4f, Clouds = 0.05f, Lighter = 1.2f, UnderSmooth = 0.15f, Edges = 0.5f, Stains = 0.3f, Scratches = 0.2f },
            ["paper"] = new(0.8f) { Relief = 0.8f, Clouds = 0.03f, Lighter = 1f, UnderSmooth = 0.2f, Edges = 0.15f, Stains = 0.1f },
            ["wood"] = new(0.9f) { Relief = 0.3f, Clouds = 0.05f, Lighter = 1.35f, UnderSmooth = 0.25f, Smudges = 0.5f, Scratches = 0.45f, Edges = 0.5f },
            ["oak"] = new(1.1f) { Relief = 0.3f, Clouds = 0.05f, Lighter = 1.25f, UnderSmooth = 0.25f, Smudges = 0.5f, Scratches = 0.4f, Edges = 0.45f },
            ["timber"] = new(1.1f) { Relief = 0.6f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.15f, Scratches = 0.4f, Edges = 0.55f, Stains = 0.35f },
            ["leaf"] = new(0.25f) { Relief = 0.0f, Clouds = 0.05f, Lighter = 1.1f, UnderSmooth = 0.4f, Edges = 0f },
            // (the slow waves and clouds are what is left of a wall from across a room — the stipple melts away there: at 0.8 and
            // 0.03 an office wall read blotchy at a distance; its grain close up is the texture's, not these)
            ["wallpaint"] = new(2.5f) { Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.22f, Scratches = 0.25f, Stains = 0.02f, Edges = 0f, Relief = 0.3f, Clouds = 0.012f },
            ["stone"] = new(0.3f) { Relief = 0.6f, Clouds = 0.06f, Lighter = 1.2f, UnderSmooth = 0.3f, Edges = 0.4f, Stains = 0.3f, Runs = 0.3f, Smudges = 0.1f },
            // the rooms' finishes (Tools/Art/generate_finishes.py: the tile is the texture's real size — a room look gives it
            // again as its WallTile / Tile, which is what the decor uses)
            ["tile_square"] = new(0.6f) { Relief = 0.15f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.2f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_subway"] = new(0.6f) { Relief = 0.15f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.8f, Smudges = 0.2f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_mosaic"] = new(0.3f) { Relief = 0.15f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.7f, Smudges = 0.15f, Scratches = 0.05f, Edges = 0f, Runs = 0.1f },
            ["tile_floor"] = new(1.2f) { Relief = 0.1f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.25f, Edges = 0f, Stains = 0.1f },
            ["terrazzo"] = new(2f) { Relief = 0.1f, Clouds = 0.006f, Lighter = 1f, UnderSmooth = 0.6f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.08f },
            ["vinyl"] = new(1.5f) { Relief = 0.12f, Clouds = 0.008f, Lighter = 1f, UnderSmooth = 0.4f, Smudges = 0.1f, Scratches = 0.35f, Edges = 0f, Stains = 0.1f },
            ["carpet_tile"] = new(2f) { Relief = 0.15f, Clouds = 0.015f, Lighter = 1f, UnderSmooth = 0.04f, Smudges = 0f, Scratches = 0f, Edges = 0f, Stains = 0.2f },
            ["acoustic"] = new(1.2f) { Relief = 0.1f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.08f, Edges = 0f },
            ["wallpaper_stripe"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["wallpaper_diamond"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["wallpaper_floral"] = new(0.53f) { Relief = 0.4f, Clouds = 0.015f, Lighter = 1.1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
            ["block_painted"] = new(1.2f) { Relief = 0.4f, Clouds = 0.02f, Lighter = 1.1f, UnderSmooth = 0.25f, Smudges = 0.25f, Scratches = 0.3f, Edges = 0f },
            ["plaster_ceiling"] = new(2.5f) { Relief = 0.3f, Clouds = 0.012f, Lighter = 1f, UnderSmooth = 0.12f, Edges = 0f },
            // the scanned finishes (Art/External/Textures): their wear as of the surface they are
            ["scan_floor"] = new(2f) { Under = 0.38f, Relief = 0.12f, Clouds = 0.01f, Lighter = 1f, UnderSmooth = 0.3f, Smudges = 0.1f, Scratches = 0.3f, Edges = 0f, Stains = 0.08f },
            // (carpet does not scratch or take fingerprints: it stains)
            ["scan_carpet"] = new(2f) { Under = 0.3f, Relief = 0.15f, Clouds = 0.015f, Lighter = 1f, UnderSmooth = 0.04f, Smudges = 0f, Scratches = 0f, Edges = 0f, Stains = 0.2f },
            ["scan_wall"] = new(2.5f) { Under = 0.42f, Relief = 0.25f, Clouds = 0.012f, Lighter = 1f, UnderSmooth = 0.2f, Smudges = 0.2f, Scratches = 0.2f, Edges = 0f },
        };

        /// <summary>
        /// A surface: the metres its tile covers (the models' UVs are metres), what shows where it is rubbed through (a grey of
        /// its own, or its colour so much lighter), and how it wears in a kept house.
        /// </summary>
        sealed class SurfaceLook
        {
            public readonly float Tile;
            public float Under, Lighter = 1.2f, UnderMetal, UnderSmooth = 0.5f, Smudges, Scratches, Stains = 0.06f, Runs, Edges = 0.3f;
            /// <summary>Slow waves and dents (1: about two degrees), how uneven its colour and sheen are from across the room.</summary>
            public float Relief, Clouds;
            public SurfaceLook(float tile) => Tile = tile;
        }

        /// <summary>How light the plain surfaces' textures are (generate_surfaces.BASE): the tint makes up for it.</summary>
        const float SurfaceLight = 0.86f;

        /// <summary>
        /// The surface of every material of the furniture and the fittings, and another colour where the plain one was
        /// made for the toy look (nothing: its own). "Ceiling" is not here: it is also the slabs (their stretched cubes take
        /// no texture), so the props painted with it are named part by part.
        /// </summary>
        static readonly Dictionary<string, (string surface, string color)> MaterialSurfaces = new()
        {
            ["PropBody"] = ("powdercoat", null), ["PropAccent"] = ("plastic", null), ["Metal"] = ("steel", null), ["Rack"] = ("powdercoat", null),
            ["Wood"] = ("oak", "9A744C"), ["Rubber"] = ("rubber", null), ["Fabric"] = ("wool", "4A5566"), ["Folders"] = ("plastic", "3E5672"),
            ["Vending"] = ("gloss", "9C1F1C"), ["Cardboard"] = ("cardboard", "A5825A"), ["BeanBag"] = ("leather", "8A4A2A"), ["Felt"] = ("felt", null),
            ["Lockers"] = ("powdercoat", "5A7183"), ["Stall"] = ("laminate", null), ["ToolRed"] = ("powdercoat", null), ["ShopYellow"] = ("powdercoat", null),
            ["MedicalBlue"] = ("leather", null), ["SurgicalGreen"] = ("cloth", null), ["Curtain"] = ("cloth", null), ["PlantPot"] = ("stone", "8C6A55"),
            ["Plant"] = ("leaf", "35592F"), ["SafeMetal"] = ("powdercoat", null), ["ShopSteel"] = ("powdercoat", null), ["LiftSteel"] = ("steel", null),
            ["DoorFrameAlu"] = ("steel", null), ["ClinicDoor"] = ("laminate", null), ["ClinicFrame"] = ("powdercoat", null), ["FlatDoor"] = ("leather", null),
            ["FlatDoorTrim"] = ("steel", null), ["WoodDoor"] = ("oak", "94693F"), ["EntranceSteel"] = ("powdercoat", null), ["DoorFrame"] = ("wood", "5E4632"),
            ["DoorSeal"] = ("rubber", null), ["LampHousing"] = ("powdercoat", null), ["Blinds"] = ("fabric", null), ["Arcade"] = ("gloss", null),
            ["PingPong"] = ("laminate", null), ["CarRed"] = ("gloss", null), ["CarBlue"] = ("gloss", null), ["CarSilver"] = ("gloss", null), ["Gold"] = ("steel", null),
            ["Rope"] = ("cloth", null), ["CageWood"] = ("wood", null), ["CageBrass"] = ("steel", null), ["LiftFloor"] = ("rubber", null),
            ["ClothNavy"] = ("cloth", null), ["ClothGrey"] = ("cloth", null), ["ClothBeige"] = ("cloth", null), ["ClothBlack"] = ("cloth", null),
            // the house's services (UtilityPlan)
            ["UtilDuct"] = ("steel", "8A8D90"), ["UtilGrille"] = ("powdercoat", null), ["UtilPipe"] = ("gloss", "A9A8A2"), ["UtilCopper"] = ("steel", null),
            ["UtilConduit"] = ("powdercoat", "7C7E80"), ["UtilPlate"] = ("plastic", "C9C8C2"), ["UtilDark"] = ("rubber", null), ["UtilPanel"] = ("powdercoat", "8E9290"),
            ["UtilWarning"] = ("gloss", "C9961C"),
            ["VaseGreen"] = ("ceramic", null), ["VaseCream"] = ("ceramic", null), ["VaseBlue"] = ("ceramic", null), ["Wicker"] = ("timber", null),
            ["ClothRed"] = ("cloth", null), ["ClothOlive"] = ("cloth", null), ["ClothBrown"] = ("cloth", null), ["ClothDenim"] = ("cloth", null),
        };

        /// <summary>"Prefab/Part" (a part's name begins with it) → surface, colour: where the material's own rule says the wrong thing.</summary>
        static readonly Dictionary<string, (string surface, string color)> PartSurfaces = new()
        {
            // desks and tables: laminate tops and carcasses, the accents are their steel and plastic
            ["Desk/Body"] = ("laminate", "8F8A80"), ["Desk/Accent"] = ("powdercoat", null), ["MeetingTable/Body"] = ("wood", "7A5638"), ["MeetingTable/Accent"] = ("powdercoat", null),
            ["WorkTable/Body"] = ("laminate", null), ["WorkTable/Accent"] = ("powdercoat", null), ["WorkTable/Trim"] = ("paper", null),
            ["SupervisorDesk/Body"] = ("laminate", null), ["ConsoleDesk/Body"] = ("laminate", null), ["AvCredenza/Body"] = ("laminate", null), ["Credenza/Body"] = ("laminate", "DAD6CE"),
            ["LabBench/Body"] = ("laminate", "A9ABA8"), ["StandingDesk/Accent"] = ("powdercoat", null), ["ExecutiveDesk/Body"] = ("wood", "7A5034"),
            ["ExecutiveDesk/Trim"] = ("leather", "26302A"), ["ConferenceTable/Body"] = ("wood", "8A6444"),
            ["RobotTable/Body"] = ("laminate", null), ["StudyCarrel/Trim"] = ("oak", null), ["DoctorDesk/Body"] = ("laminate", "A08A6C"), ["Terminal/Body"] = ("powdercoat", null),
            // seats
            ["StudioCouch/Body"] = ("leather", null),
            ["EggChair/Body"] = ("plastic", null), ["Wheelchair/Accent"] = ("leather", null), ["ExamTable/Body"] = ("powdercoat", null), ["ExamTable/Accent"] = ("leather", null),
            ["SofaPod/Trim"] = ("plastic", null), ["WeightBench/Accent"] = ("leather", null), ["PunchingBag/Body"] = ("leather", "2A2422"),
            ["RowingMachine/Trim"] = ("rubber", null),
            // storage
            ["Bookshelf/Body"] = ("laminate", "B08A60"), ["TallBookcase/Body"] = ("wood", "4E3320"), ["CardCatalog/Body"] = ("wood", "6E4A2C"), ["Wardrobe/Body"] = ("wood", "8C6646"),
            ["Crate/Body"] = ("timber", "97764E"), ["CrateStack/Body"] = ("timber", "97764E"), ["Pallet/Accent"] = ("timber", "97764E"), ["GoldPallet/Accent"] = ("timber", "97764E"),
            ["OilDrums/Accent"] = ("timber", "8A6E4A"), ["Bench/Body"] = ("timber", "9A7448"), ["BenchIsland/Accent"] = ("timber", "9A7448"), ["HallBench/Body"] = ("timber", "8A6440"),
            ["Workbench/Body"] = ("timber", "B08A5C"), ["DrumPair/Body"] = ("powdercoat", "2F4E74"), ["Boxes/"] = ("cardboard", "A5825A"), ["TapeLibrary/Accent"] = ("plastic", null),
            ["BookCart/Trim"] = ("cardboard", "6C4A3A"), ["MailCart/Trim"] = ("paper", null), ["MailShelf/Accent"] = ("paper", null), ["SupplyShelf/Trim"] = ("paper", null),
            ["PaperStack/Accent"] = ("paper", null), ["PaperBin/Trim"] = ("paper", "D8D4C8"), ["Lectern/Trim"] = ("paper", null), ["FilePedestal/Accent"] = ("plastic", null),
            // paper, boards and signs
            ["Flipchart/Trim"] = ("paper", null), ["NoticeBoard/Body"] = ("cardboard", "8C6A42"), ["MapBoard/Body"] = ("cardboard", "8C6A42"),
            ["MapBoard/Trim"] = ("paper", null), ["Whiteboard/Body"] = ("gloss", "D8DAD8"), ["MobileWhiteboard/Trim"] = ("gloss", "D8DAD8"), ["ProjectorScreen/Trim"] = ("cloth", "DCDCD8"),
            ["DirectoryBoard/Trim"] = ("gloss", null), ["WallClock/Body"] = ("plastic", null), ["DartBoard/Accent"] = ("felt", null),
            // glazed ware and enamel
            ["WashBasin/Body"] = ("ceramic", "DCDAD4"), ["Urinal/Body"] = ("gloss", "DCDAD4"), ["HomeToilet/"] = ("ceramic", "DDDDD8"), ["Bathtub/"] = ("ceramic", "DDDDD8"),
            ["MirrorSink/Body"] = ("ceramic", "DDDDD8"), ["MirrorSink/BodyDoor"] = ("laminate", "D2D2CC"), ["ToiletStall/Accent"] = ("ceramic", "DCDAD4"), ["BathVanity/Body"] = ("laminate", "D2D2CC"),
            ["ShowerStall/Body"] = ("ceramic", "D8D8D4"), ["DoubleSink/Body"] = ("laminate", "BFBDB6"), ["KitchenSink/Body"] = ("laminate", "BFBDB6"), ["KitchenCounter/Body"] = ("laminate", "BFBDB6"),
            ["KitchenCounter/Accent"] = ("laminate", "34353A"), ["KitchenIsland/Body"] = ("laminate", "BFBDB6"), ["KitchenIsland/Trim"] = ("laminate", "34353A"), ["PantryCabinet/Body"] = ("laminate", "BFBDB6"),
            ["WallCabinet/Body"] = ("laminate", "BFBDB6"), ["Fridge/Body"] = ("gloss", "CFD0CE"), ["Fridge/AccentGasket"] = ("rubber", "2A2A2D"), ["Fridge/AccentKick"] = ("plastic_rough", "303236"), ["Lockers/AccentHandle"] = ("steel", "B6BABC"), ["Lockers/AccentKick"] = ("plastic_rough", "303236"), ["KitchenCounter/AccentHandle"] = ("steel", "B6BABC"), ["KitchenCounter/AccentKick"] = ("plastic_rough", "303236"), ["KitchenSink/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentGrate"] = ("powdercoat", "232325"), ["Stove/AccentGlass"] = ("ceramic", "1B1D20"), ["FilingCabinet/AccentKick"] = ("plastic_rough", "303236"), ["Stove/Body"] = ("gloss", "CFD0CE"), ["Microwave/Body"] = ("gloss", "CFD0CE"),
            ["Dishwasher/Body"] = ("gloss", "CFD0CE"), ["WashingMachine/Body"] = ("gloss", "D6D6D4"), ["HandDryer/Body"] = ("gloss", "D6D6D4"), ["MedTable/Body"] = ("gloss", "CFD2D2"),
            ["DefibCabinet/Body"] = ("gloss", null), ["FireCabinet/Body"] = ("gloss", "8E1B18"), ["GuitarStand/Body"] = ("gloss", null), ["SynthStand/Body"] = ("gloss", null),
            ["HandTruck/Body"] = ("powdercoat", "9C2A1E"), ["PaintRack/Body"] = ("powdercoat", null), ["PokerTable/Trim"] = ("leather", null),
            
            // moulded plastic
            ["Copier/Body"] = ("plastic", "E4E2DC"), ["Printer/Body"] = ("plastic", "E4E2DC"), ["Plotter/Body"] = ("plastic", "B8B8B2"), ["Printer3d/Body"] = ("plastic", null),
            ["InfoKiosk/Body"] = ("gloss", "B4B6B6"), ["LogoTotem/Body"] = ("gloss", "B4B6B6"), ["BinPair/Body"] = ("plastic", null),
            ["RecyclingBins/"] = ("plastic", null), ["JanitorCart/Body"] = ("plastic", "A08A34"), ["CrashCart/Body"] = ("plastic", "A3A6A8"), ["RobotArm/Body"] = ("gloss", null),
            ["SleepPod/Body"] = ("plastic", "CFCFC8"), ["VitalsMonitor/Body"] = ("plastic", "CFCFC8"), ["AirHockey/Body"] = ("gloss", null), ["PingPongTable/Accent"] = ("plastic", null),
            ["VocalBooth/Body"] = ("laminate", null), ["FumeHood/Body"] = ("powdercoat", "B4B6B2"), ["AmpCabinet/Body"] = ("leather", "1D1D1F"),
            // cloth among the plastics
            ["TowelShelf/Accent"] = ("cloth", "D8D6D0"), ["ShowerStall/Accent"] = ("steel", null), ["HospitalBed/Body"] = ("powdercoat", "CFD0CE"), ["Gurney/Body"] = ("powdercoat", "CFD0CE"),
            ["BunkBed/Trim"] = ("cloth", "D4D2CC"), ["SurgicalTable/Body"] = ("powdercoat", "E0E1DE"), ["CashShelf/Accent"] = ("paper", "5F7A5A"), ["MoneyCart/Trim"] = ("paper", "5F7A5A"),
            ["DrumKit/Body"] = ("gloss", "C8C6C0"), ["Sculpture/Body"] = ("stone", "C6C4BC"), ["CarOnStands/Body"] = ("gloss", "C4C6C8"), ["GarageDoor/Body"] = ("powdercoat", "B6B8B8"),
            ["Programmer/Body"] = ("powdercoat", null), ["Cage/"] = (null, null),
            // the designed pieces (skill designed-model, 2026-11-29): every part of another real material its own rule
            // task chair (office_seating.py): fabric over a moulded shell, an aluminium star and chrome column, castors
            ["Chair/Body"] = ("fabric", "3E4148"), ["Chair/AccentShell"] = ("plastic_rough", "36373B"), ["Chair/AccentBase"] = ("steel", "B4B8BB"),
            ["Chair/AccentCastor"] = ("plastic", "333438"), ["Chair/AccentMech"] = ("powdercoat", "333436"), ["Chair/AccentPad"] = ("rubber", "38383B"),
            ["GuestChair/Body"] = ("fabric", "3F5560"), ["GuestChair/AccentShell"] = ("plastic_rough", "36373B"), ["GuestChair/AccentFrame"] = ("steel", "B8BCBF"),
            ["GuestChair/AccentArmPad"] = ("oak", "A07A52"),
            // upholstered (upholstery.py): wool cover, leather welt, oak legs
            ["Armchair/Body"] = ("wool", "5B6670"), ["Armchair/AccentPiping"] = ("leather", "2E2A28"), ["Armchair/AccentLeg"] = ("oak", "8A6440"),
            ["Sofa/Body"] = ("wool", "5B6670"), ["Sofa/AccentPiping"] = ("leather", "2E2A28"), ["Sofa/AccentLeg"] = ("oak", "8A6440"),
            // storage (office_storage.py): powder-coated steel with steel pulls and a dark plinth; a painted bedside table on oak
            ["Cabinet/Body"] = ("powdercoat", "B8BAB5"), ["Cabinet/AccentDrawer"] = ("steel", "B6BABC"), ["Cabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["NightTable/Body"] = ("laminate", "D9D4CA"), ["NightTable/TrimTop"] = ("oak", "A47A4E"), ["NightTable/AccentLeg"] = ("oak", "A47A4E"),
            ["NightTable/AccentKnob"] = ("steel", "B5925A"), ["NightTable/Accent"] = ("ceramic", "2F4A45"),
            // desks (office_desks.py): laminate tops with a dark edge band, powder-coated frames, a pedestal, steel pulls
            ["Desk/AccentEdge"] = ("plastic", "3A3B3E"), ["Desk/AccentFrame"] = ("powdercoat", "3C3F44"), ["Desk/AccentPanel"] = ("powdercoat", "3C3F44"),
            ["Desk/AccentGlide"] = ("rubber", "2A2A2D"), ["Desk/AccentKick"] = ("plastic_rough", "303236"), ["Desk/BodyPedestal"] = ("laminate", "B8B4AA"),
            ["Desk/AccentPull"] = ("steel", "B6BABC"), ["Desk/AccentGrommet"] = ("plastic", "2B2B2E"), ["Desk/AccentMonitor"] = ("plastic", "2A2B2E"),
            ["Desk/AccentCable"] = ("rubber", "1E1E20"),
            ["DoctorDesk/BodyCase"] = ("laminate", "D8D6D0"), ["DoctorDesk/AccentKick"] = ("plastic_rough", "303236"), ["DoctorDesk/AccentMonitor"] = ("plastic", "2A2B2E"),
            ["DoctorDesk/AccentTube"] = ("rubber", "1E1E20"), ["DoctorDesk/Trim"] = ("steel", "B6BABC"),
            // storage, second batch (office_storage2.py): a melamine credenza on an oak top and steel legs; an oak cube shelf
            ["Credenza/TrimTop"] = ("laminate", "A47A52"), ["Credenza/AccentHandle"] = ("steel", "B6BABC"), ["Credenza/AccentLeg"] = ("powdercoat", "2A2B2E"),
            ["LowShelf/Body"] = ("oak", "B48A5E"), ["LowShelf/AccentBack"] = ("laminate", "D9D5CC"), ["LowShelf/AccentKick"] = ("plastic_rough", "2E2F33"),
            // wall units (wall_units.py): steel pulls and hinge fittings; a powder-coated medicine cabinet with plastic
            // bottles and sign; the vanity's laminate carcass under a ceramic basin, a steel tap and mirror frame
            ["WallCabinet/AccentHandle"] = ("steel", "B6BABC"), ["WallCabinet/AccentFitting"] = ("steel", "B6BABC"),
            ["MedicineCabinet/Body"] = ("powdercoat", "E4E5E1"), ["MedicineCabinet/AccentFrame"] = ("powdercoat", "E4E5E1"),
            ["MedicineCabinet/AccentHandle"] = ("steel", "B6BABC"), ["MedicineCabinet/AccentKick"] = ("plastic_rough", "303236"), ["MedicineCabinet/Trim"] = ("plastic", "B23A34"),
            ["MirrorSink/BodyCarcass"] = ("laminate", "D2D2CC"), ["MirrorSink/AccentHandle"] = ("steel", "B6BABC"), ["MirrorSink/Accent"] = ("steel", "C8CCCE"),
            ["MirrorSink/AccentKick"] = ("plastic_rough", "303236"),
            // seating, second batch (office_seating2.py): an oxblood bar stool on chrome, a leather sling meeting chair on
            // polished aluminium ribs, a fabric 24/7 operator chair on a nylon star
            ["BarStool/Body"] = ("leather", "6B2A26"), ["BarStool/AccentBase"] = ("steel", "D2D5D8"), ["BarStool/AccentFoot"] = ("rubber", "3A3A3D"),
            ["BarStool/AccentMech"] = ("powdercoat", "3A3C40"), ["BarStool/AccentShell"] = ("plastic_rough", "333539"),
            ["MeetingChair/Body"] = ("leather", "3A302B"), ["MeetingChair/AccentFrame"] = ("steel", "C8CBCE"), ["MeetingChair/AccentBase"] = ("steel", "C8CBCE"),
            ["MeetingChair/AccentCastor"] = ("plastic", "333539"), ["MeetingChair/AccentShell"] = ("plastic_rough", "333539"), ["MeetingChair/AccentPad"] = ("rubber", "3A3A3D"),
            ["OperatorChair/Body"] = ("fabric", "3F434A"), ["OperatorChair/AccentBase"] = ("plastic_rough", "333539"), ["OperatorChair/AccentCastor"] = ("plastic", "333539"),
            ["OperatorChair/AccentFrame"] = ("steel", "D2D5D8"), ["OperatorChair/AccentMech"] = ("powdercoat", "3A3C40"), ["OperatorChair/AccentShell"] = ("plastic", "3B3E44"),
            ["OperatorChair/AccentPad"] = ("rubber", "3A3A3D"),
            // tech (tech_units.py): a powder-coated 42U rack of dark servers on zinc rails; a gloss hand dryer with a chrome nozzle
            ["ServerRack/Body"] = ("powdercoat", "383A3E"), ["ServerRack/AccentRail"] = ("steel", "A9ADB0"), ["ServerRack/AccentHandle"] = ("steel", "B6BABC"),
            ["ServerRack/AccentServer"] = ("plastic_rough", "35373B"), ["ServerRack/AccentSilver"] = ("plastic", "8E9297"), ["ServerRack/AccentBlank"] = ("powdercoat", "2E3033"),
            ["ServerRack/AccentCable"] = ("plastic", "2F6DB5"), ["ServerRack/AccentBundle"] = ("plastic_rough", "44464A"), ["ServerRack/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["HandDryer/AccentBack"] = ("plastic_rough", "5A5C60"), ["HandDryer/AccentNozzle"] = ("steel", "C8CCCF"), ["HandDryer/AccentGlass"] = ("ceramic", "1B1D20"),
            // misc (misc_designed.py): a lab bench with an epoxy top and its instruments; a sit-stand desk; a vinyl bean bag
            ["ClinicBench/BodyFront"] = ("laminate", "C4CDD1"), ["ClinicBench/AccentTop"] = ("plastic", "2B2E31"), ["ClinicBench/AccentKick"] = ("plastic_rough", "303236"),
            ["ClinicBench/AccentFrame"] = ("powdercoat", "3B3F43"), ["ClinicBench/AccentDuct"] = ("powdercoat", "B8BCBE"), ["ClinicBench/Trim"] = ("steel", "B6BABC"),
            ["ClinicBench/AccentBottle"] = ("ceramic", "7A4A20"), ["ClinicBench/AccentCap"] = ("plastic", "2A5FA8"), ["ClinicBench/AccentDevice"] = ("plastic", "E4E2DA"),
            ["ClinicBench/AccentOptic"] = ("plastic", "25272A"),
            ["StandingDesk/Body"] = ("oak", "B88C5C"), ["StandingDesk/AccentGlide"] = ("rubber", "2A2A2D"), ["StandingDesk/AccentPaddle"] = ("plastic", "1F2022"),
            ["StandingDesk/AccentArm"] = ("steel", "B4B7B9"), ["StandingDesk/AccentMonitor"] = ("plastic", "1C1D20"), ["StandingDesk/AccentCable"] = ("rubber", "1A1A1C"),
            ["BeanBag/Body"] = ("leather", "8C5230"), ["BeanBag/AccentHandle"] = ("cloth", "2E2B28"),
            // bins and the cooler (bins.py)
            ["TrashBin/Body"] = ("powdercoat", "5B6066"), ["TrashBin/AccentLiner"] = ("plastic", "2A2B2D"), ["TrashBin/AccentFoot"] = ("rubber", "26272A"),
            ["WaterCooler/Body"] = ("plastic", "D8D8D2"), ["WaterCooler/AccentTapHot"] = ("plastic", "B83A32"), ["WaterCooler/AccentTapCold"] = ("plastic", "2F6DB5"),
            ["WaterCooler/AccentTray"] = ("plastic_rough", "3A3D42"), ["WaterCooler/AccentCollar"] = ("plastic_rough", "3A3D42"), ["WaterCooler/AccentKick"] = ("plastic_rough", "303236"),
            // the hospital's scrub trough is stainless steel (it was the dark grey of plastic)
            ["ScrubSink/Body"] = ("steel", "B6BABC"), ["ClinicBench/Body"] = ("laminate", "D2D4D0"), ["MedFridge/Body"] = ("powdercoat", "D6D8D6"), ["MedWorkstation/Body"] = ("powdercoat", "D6D8D6"),
            // batch 3 (2026-11-29; the dark woods lifted ~+30 % after the critic: faces away from the lamp fell to black). Shelves (office_shelves.py): a laminate bookshelf, a boltless rack of powder-coated angle
            // with particleboard decks
            ["MetalShelving/Body"] = ("powdercoat", "8C9196"), ["MetalShelving/AccentDeck"] = ("wood", "B89B72"), ["MetalShelving/AccentFoot"] = ("plastic_rough", "2A2B2E"),
            // beds and storage (home_beds.py): a ward bed on a powder-coated chassis with a cloth-made bed; a walnut double bed,
            // wardrobe and dresser with steel pulls, a dark plinth and a hardboard back
            ["HospitalBed/AccentBase"] = ("powdercoat", "4A4D52"), ["HospitalBed/AccentCastor"] = ("rubber", "2A2A2D"), ["HospitalBed/AccentBoard"] = ("laminate", "A0805F"),
            ["HospitalBed/AccentRail"] = ("plastic", "C8CBCB"), ["HospitalBed/AccentMattress"] = ("fabric", "4F7186"), ["HospitalBed/AccentBlanket"] = ("cloth", "B9C4CC"),
            ["HospitalBed/AccentSheet"] = ("cloth", "C8C6C0"),
            ["DoubleBed/Body"] = ("wood", "8C6646"), ["DoubleBed/AccentSheet"] = ("cloth", "C6C2BA"), ["DoubleBed/AccentDuvet"] = ("cloth", "7F8FA0"),
            ["Wardrobe/AccentHandle"] = ("steel", "B6BABC"), ["Wardrobe/AccentKick"] = ("laminate", "3B2E25"), ["Wardrobe/AccentBack"] = ("laminate", "A08C72"),
            ["Wardrobe/Trim"] = ("steel", "C8CCCE"),
            ["Dresser/Body"] = ("wood", "8C6646"), ["Dresser/TrimTop"] = ("wood", "96704E"), ["Dresser/AccentHandle"] = ("steel", "B6BABC"),
            ["Dresser/AccentKick"] = ("laminate", "3B2E25"), ["Dresser/AccentBack"] = ("laminate", "A08C72"),
            // boards and machines (office_boards.py): an aluminium-framed whiteboard with its markers; a fabric desk screen; a
            // cast-iron coat stand; a printer on its stand cabinet and a copier, pale plastic with dark trays
            ["Whiteboard/AccentFrame"] = ("steel", "C4C8CC"), ["Whiteboard/AccentBack"] = ("steel", "A8ACAE"), ["Whiteboard/AccentCap"] = ("plastic", "5A5D62"),
            ["Whiteboard/AccentPost"] = ("powdercoat", "3A3C40"), ["Whiteboard/AccentMarker"] = ("plastic", "E8E8E4"), ["Whiteboard/AccentInkRed"] = ("plastic", "B02A22"),
            ["Whiteboard/AccentInkBlue"] = ("plastic", "2A4A9A"), ["Whiteboard/AccentInkBlack"] = ("plastic", "2A2B2E"), ["Whiteboard/AccentEraser"] = ("plastic_rough", "3C3E42"),
            ["Partition/Body"] = ("fabric", "5E6670"), ["Partition/AccentFrame"] = ("steel", "B8BCC0"), ["Partition/AccentLower"] = ("laminate", "C8C8C2"),
            ["Partition/AccentGlide"] = ("plastic_rough", "2E2F32"),
            ["CoatRack/Body"] = ("powdercoat", "2C2D30"), ["CoatRack/AccentBase"] = ("powdercoat", "26272A"), ["CoatRack/AccentFoot"] = ("rubber", "2A2A2D"),
            ["CoatRack/AccentWood"] = ("wood", "C8A272"),
            ["Printer/AccentDark"] = ("plastic_rough", "3E4044"), ["Printer/AccentPaper"] = ("plastic_rough", "F0F0EA"), ["Printer/AccentKick"] = ("rubber", "2A2A2D"),
            ["Printer/AccentStand"] = ("powdercoat", "8E9196"), ["Printer/AccentBox"] = ("plastic_rough", "B89A6E"), ["Printer/AccentButton"] = ("plastic", "3A7FC0"),
            ["Copier/AccentDark"] = ("plastic_rough", "3E4044"), ["Copier/AccentPaper"] = ("plastic_rough", "F0F0EA"), ["Copier/AccentKick"] = ("plastic_rough", "2E3034"),
            ["Copier/AccentButton"] = ("plastic", "3A7FC0"),
            // tables (office_tables.py): oak and walnut tops on powder-coated frames, aluminium cable lids; a slatted wooden
            // reception desk with a solid-surface ledge; an executive desk with brass pulls and a banker's lamp
            ["MeetingTable/AccentFrame"] = ("powdercoat", "2E3033"), ["MeetingTable/AccentGlide"] = ("plastic_rough", "2A2A2D"), ["MeetingTable/TrimLid"] = ("steel", "B6BABC"),
            ["ConferenceTable/AccentApron"] = ("powdercoat", "26272A"), ["ConferenceTable/AccentKick"] = ("plastic_rough", "303236"), ["ConferenceTable/Trim"] = ("steel", "B6BABC"),
            ["ReceptionDesk/Body"] = ("wood", "9C7650"), ["ReceptionDesk/Accent"] = ("laminate", "E6E2DA"), ["ReceptionDesk/AccentTop"] = ("laminate", "D8D5CE"),
            ["ReceptionDesk/AccentBacker"] = ("powdercoat", "1F2022"), ["ReceptionDesk/AccentKick"] = ("plastic_rough", "303236"), ["ReceptionDesk/TrimPin"] = ("steel", "B6BABC"),
            ["ReceptionDesk/AccentPull"] = ("steel", "B6BABC"), ["ReceptionDesk/AccentMonitor"] = ("plastic", "2A2B2E"), ["ReceptionDesk/AccentPhone"] = ("plastic", "3A3B3E"),
            ["ExecutiveDesk/AccentPull"] = ("steel", "B08D57"), ["ExecutiveDesk/AccentLamp"] = ("steel", "B08D57"), ["ExecutiveDesk/AccentShade"] = ("gloss", "1E5C3A"),
            // batch 4. Theatre (hospital_theatre.py): a powder-coated operating table on a steel shroud with vinyl pads; LED theatre
            // lamps on spring arms; an X-ray room set with a carbon table top; a server-room KVM cart on steel posts
            ["SurgicalTable/Trim"] = ("steel", "B8BCBE"), ["SurgicalTable/AccentPad"] = ("leather", "2C3038"), ["SurgicalTable/AccentKick"] = ("rubber", "2A2A2D"),
            ["SurgicalTable/AccentHandset"] = ("plastic", "3A3D42"),
            ["SurgicalLights/Body"] = ("powdercoat", "E0E1DE"), ["SurgicalLights/AccentJoint"] = ("plastic", "8C9096"), ["SurgicalLights/AccentHandle"] = ("plastic", "C8CACB"),
            ["SurgicalLights/AccentGlass"] = ("ceramic", "1B1D20"),
            ["XrayMachine/Body"] = ("plastic", "DCDAD2"), ["XrayMachine/AccentTop"] = ("plastic", "2C2E32"), ["XrayMachine/Trim"] = ("steel", "B8BCBE"),
            ["XrayMachine/AccentRail"] = ("steel", "A8ACAF"), ["XrayMachine/AccentPanel"] = ("plastic", "4A4E54"), ["XrayMachine/AccentKick"] = ("rubber", "2A2A2D"),
            ["XrayMachine/AccentCable"] = ("rubber", "222326"), ["XrayMachine/AccentDetector"] = ("plastic", "C8CACA"),
            ["CrashCart/AccentPost"] = ("steel", "B6BABC"), ["CrashCart/AccentCaster"] = ("rubber", "2A2A2D"), ["CrashCart/AccentDevice"] = ("plastic", "26272A"),
            ["CrashCart/AccentCable"] = ("rubber", "222326"),
            // bathrooms (bathrooms.py): enamel and vitreous china capped at ~DCDAD4, tiles with dark grout round the bath, a
            // laminate cubicle on steel, a stone vanity slab on brackets
            ["Bathtub/Body"] = ("gloss", "DCDAD4"), ["Bathtub/AccentTile"] = ("ceramic", "9FB9B5"), ["Bathtub/AccentGrout"] = ("stone", "4A4A46"),
            ["Bathtub/AccentHatch"] = ("plastic", "D6D3CA"), ["Bathtub/Trim"] = ("steel", "C8CCCE"),
            ["HomeToilet/Body"] = ("gloss", "DCDAD4"), ["HomeToilet/AccentSeat"] = ("plastic", "D2CCBE"), ["HomeToilet/AccentGasket"] = ("rubber", "2A2A2D"),
            ["HomeToilet/AccentOutlet"] = ("plastic_rough", "8A8C88"), ["HomeToilet/Trim"] = ("steel", "C8CCCE"),
            ["Urinal/Accent"] = ("steel", "C8CCCE"), ["Urinal/AccentMat"] = ("plastic", "3F7FB8"),
            ["ToiletStall/Body"] = ("laminate", "8C9AA0"), ["ToiletStall/AccentSeat"] = ("plastic", "D6D3CB"), ["ToiletStall/AccentRoll"] = ("plastic_rough", "E4E0D6"),
            ["ToiletStall/Trim"] = ("steel", "B6BABC"), ["ToiletStall/AccentEdge"] = ("plastic", "5E646B"), ["ToiletStall/AccentIndicator"] = ("plastic", "3F8F4A"),
            ["WashBasin/TrimTop"] = ("stone", "8A8780"), ["WashBasin/Accent"] = ("steel", "C8CCCE"), ["WashBasin/AccentBracket"] = ("powdercoat", "9A9C9C"),
            ["WashBasin/AccentFrame"] = ("steel", "B0B4B6"), ["WashBasin/AccentSensor"] = ("plastic", "1E1F21"),
            // the ward (hospital_ward.py): a gurney on a plastic shroud with a vinyl mattress, a laminate station counter with a
            // teal band, linked vinyl seats on a beam, a steel drip stand with its pump
            ["Gurney/AccentBase"] = ("plastic_rough", "5A5F66"), ["Gurney/AccentBumper"] = ("rubber", "3A3C40"), ["Gurney/AccentCastor"] = ("rubber", "2E2F33"),
            ["Gurney/AccentPedal"] = ("plastic_rough", "6E747B"), ["Gurney/AccentBellows"] = ("rubber", "34363A"), ["Gurney/AccentMattress"] = ("leather", "3F6690"),
            ["Gurney/AccentSheet"] = ("cloth", "C8C8C2"), ["Gurney/AccentGrip"] = ("rubber", "2E2F33"), ["Gurney/TrimRail"] = ("steel", "B6BABC"), ["Gurney/TrimBag"] = ("plastic", "D2DADE"),
            ["NurseStationDesk/Body"] = ("laminate", "B89A74"), ["NurseStationDesk/AccentBand"] = ("laminate", "4E8C92"), ["NurseStationDesk/AccentKick"] = ("plastic_rough", "3A3C40"),
            ["NurseStationDesk/TrimLedge"] = ("plastic", "D6D3CB"), ["NurseStationDesk/AccentTop"] = ("laminate", "CFCDC6"), ["NurseStationDesk/AccentPull"] = ("steel", "B6BABC"),
            ["NurseStationDesk/AccentMonitor"] = ("plastic_rough", "2E3034"), ["NurseStationDesk/AccentPhone"] = ("plastic", "3A3D42"), ["NurseStationDesk/AccentBinder"] = ("plastic", "3F5F8A"),
            ["WaitingSeats/Body"] = ("leather", "4A7F8C"), ["WaitingSeats/AccentShell"] = ("plastic_rough", "55595F"), ["WaitingSeats/AccentArm"] = ("rubber", "2E2F33"),
            ["WaitingSeats/AccentGlide"] = ("rubber", "2A2A2D"), ["WaitingSeats/AccentBeam"] = ("powdercoat", "54575C"), ["WaitingSeats/TrimCast"] = ("steel", "A8ACB0"),
            ["IvStand/Body"] = ("steel", "B6BABC"), ["IvStand/AccentHub"] = ("plastic_rough", "3A3C40"), ["IvStand/AccentCastor"] = ("rubber", "2E2F33"),
            ["IvStand/AccentCollar"] = ("plastic_rough", "404348"), ["IvStand/AccentPump"] = ("plastic", "D4D6D2"), ["IvStand/AccentPumpFace"] = ("plastic_rough", "34373C"),
            ["IvStand/AccentLine"] = ("plastic", "D8DEE0"), ["IvStand/TrimBag"] = ("plastic", "D2DADE"),
            // the repair shop (garage_shop.py): a red roll cab with steel pulls, a blue tyre rack with orange beams, an engine on
            // its stand (cast-iron block, alloy head, rusty manifold), the work station on a butcher-block top
            ["ToolChest/Body"] = ("powdercoat", "B3241C"), ["ToolChest/Accent"] = ("rubber", "2E2E31"), ["ToolChest/AccentBumper"] = ("plastic_rough", "303236"),
            ["ToolChest/TrimPull"] = ("steel", "B9BDC0"), ["ToolChest/TrimTop"] = ("steel", "C4C7C9"), ["ToolChest/TrimBadge"] = ("steel", "D0D3D6"),
            ["ToolChest/TrimCaster"] = ("steel", "9EA2A6"), ["ToolChest/TrimHandle"] = ("steel", "C8CBCE"),
            ["TireRack/Body"] = ("powdercoat", "2D5C8E"), ["TireRack/AccentBeam"] = ("powdercoat", "D4601C"), ["TireRack/Accent"] = ("rubber", "333336"), ["TireRack/Trim"] = ("steel", "A8ACAE"),
            ["EngineStand/Body"] = ("powdercoat", "B3241C"), ["EngineStand/Accent"] = ("plastic", "333336"), ["EngineStand/Trim"] = ("steel", "A4A8AC"),
            ["EngineStand/AccentBlock"] = ("steel", "5E6062"), ["EngineStand/TrimAlloy"] = ("steel", "A9ACAE"), ["EngineStand/AccentBlack"] = ("powdercoat", "38393B"),
            ["EngineStand/AccentManifold"] = ("powdercoat", "6B4A36"), ["EngineStand/AccentFilter"] = ("gloss", "C8551E"),
            ["Workbench/Accent"] = ("steel", "A4A8AC"), ["Workbench/AccentCabinet"] = ("powdercoat", "4C5156"), ["Workbench/AccentKick"] = ("plastic_rough", "303236"),
            ["Workbench/AccentBoard"] = ("laminate", "8A7458"), ["Workbench/BluePaint"] = ("powdercoat", "2F5C9A"), ["Workbench/Hazard"] = ("powdercoat", "DDAA1E"),
            ["Workbench/Dark"] = ("rubber", "333336"), ["Workbench/TrimChrome"] = ("steel", "C8CBCE"), ["Workbench/TrimHandle"] = ("gloss", "B8261E"),
            ["Workbench/AccentBlock"] = ("steel", "5E6062"), ["Workbench/TrimAlloy"] = ("steel", "A9ACAE"), ["Workbench/AccentManifold"] = ("powdercoat", "6B4A36"),
        };

        /// <summary>The surface in a house long left (nothing: the house's own paint, with its own wear, stays).</summary>
        static string Worn(string surface) => surface switch
        {
            "powdercoat" or "wood" or "oak" or "timber" => null, // the facility's painted steel, every piece worn its own way (WearVariants)
            "plastic" => "plastic_rough",
            _ => surface,
        };

        /// <summary>The surface on a material: its textures, its own colour, the wear of a kept thing — or, worn, of one left for years.</summary>
        static void SetSurface(Material m, string surface, Color color, float scale = 1f, float wear = 0f, bool thing = false, string folder = null, bool furniture = false)
        {
            // wear: 0 kept, 0.5 in daily hard use, 1 years without care
            bool worn = wear >= 0.99f;
            float W(float kept, float left) => Mathf.Lerp(kept, left, wear);
            var s = Surfaces[surface];
            m.shader = Shader.Find("Stealth/Surface");
            float lit = Mathf.GammaToLinearSpace(SurfaceLight);
            var linear = color.linear;
            // (a scan has its own colour: the tint is only a shift of it; our surfaces are neutral round SurfaceLight)
            Color Tint(float k) => folder != null ? color : new(Mathf.LinearToGammaSpace(linear.r / lit * k), Mathf.LinearToGammaSpace(linear.g / lit * k), Mathf.LinearToGammaSpace(linear.b / lit * k), color.a);
            SetPbr(m, folder ?? $"{SurfaceTextures}/{surface}", Tint(1f), 1f, 1f / (s.Tile * scale));
            foreach (var map in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTextureScale(map, m.GetTextureScale("_BaseMap"));
            m.SetTexture("_WearMap", Tex($"{SurfaceTextures}/wear.png"));
            m.SetTexture("_ReliefMap", Tex($"{SurfaceTextures}/relief.png"));
            m.SetFloat("_ReliefTile", thing ? 0.35f : 1.6f);
            m.SetFloat("_Relief", s.Relief * (thing ? 0.6f : W(1f, 1.5f)));
            // (grime shows on a pale thing: a kept white cabinet's dirt is at its edges, handles and plinth, not in blotches
            // over its doors — the critic read our clouds and floor dirt on white laminate as mould and concrete)
            bool pale = furniture && folder == null && !worn && color.grayscale > 0.6f;
            m.SetFloat("_Clouds", s.Clouds * W(1f, 1.6f) * (pale ? 0.45f : 1f));
            m.SetFloat("_WallBand", 0f);
            m.SetFloat("_Contact", 0f);
            m.SetFloat("_RoomHeight", Stealth.Level.LevelMetrics.WallHeight);
            m.SetFloat("_WearTile", thing ? 0.38f : 1.15f);
            float k = W(1f, 1.9f);
            m.SetFloat("_Smudges", Mathf.Clamp01(s.Smudges * (worn || thing ? 1.2f : pale ? 0.7f : 1f)));
            m.SetFloat("_Scratches", Mathf.Clamp01(s.Scratches * k));
            m.SetFloat("_Stains", Mathf.Clamp01(W(0f, 0.55f) + s.Stains));
            m.SetFloat("_Streaks", Mathf.Clamp01(W(0f, 0.6f) + s.Runs));
            m.SetFloat("_EdgeWear", Mathf.Clamp01(s.Edges * (thing ? 1.4f : W(1.1f, 1.9f))));
            var under = s.Under > 0f ? new Color(s.Under, s.Under, s.Under) : s.Lighter < 1f ? color * s.Lighter : Color.Lerp(color, new Color(0.86f, 0.84f, 0.8f), (s.Lighter - 1f) * 1.1f); // scuffed paler
            m.SetColor("_WearColor", under);
            m.SetFloat("_WearMetal", s.UnderMetal);
            m.SetFloat("_WearSmooth", s.UnderSmooth);
            m.SetFloat("_Corners", W(pale ? 0.3f : 0.5f, 0.9f));
            m.SetFloat("_FloorDirt", thing ? 0f : W(pale ? 0.18f : 0.45f, 0.95f));
            m.SetFloat("_FloorHeight", Stealth.Level.LevelMetrics.FloorHeight);
            m.SetColor("_DirtColor", Color.Lerp(new Color(0.4f, 0.36f, 0.31f), new Color(0.27f, 0.24f, 0.2f), wear));
        }

        /// <summary>
        /// A painted wall of the style's kit (a ceiling: clean, nothing reaches it): plaster under roller paint, uneven from
        /// across the room, marked where hands, chairs and feet reach, a little darker where it meets the floor and the ceiling.
        /// </summary>
        static void WallPaint(string name, string hex, float sheen, bool ceiling = false)
        {
            var m = LitAsset($"{KitMaterialsDir}/{name}.mat");
            SetSurface(m, "wallpaint", Hex(hex));
            m.SetFloat("_Smoothness", sheen);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_WallBand", 1f);
            m.SetFloat("_Contact", ceiling ? 0f : 0.16f);
            m.SetFloat("_Corners", ceiling ? 0.15f : 0.3f);
            if (ceiling)
                foreach (var p in new[] { "_Smudges", "_Scratches", "_FloorDirt", "_Streaks" }) m.SetFloat(p, 0f);
            EditorUtility.SetDirty(m);
            s_Kit[name] = m;
        }

        /// <summary>
        /// A room finish of the style's kit on Stealth/Surface with its own relief and sheen (a glazed tile's mirror face and
        /// matt grout, a carpet's pile, an acoustic tile's fissures), worn the way a wall, a floor or a ceiling is (the kit's
        /// world-space wear, <see cref="KitWear"/>'s numbers). <paramref name="folder"/>: a scan's folder instead of one of
        /// our neutral surfaces (its own colour, <paramref name="hex"/> null).
        /// </summary>
        static void Finish(string name, string surface, string hex, KitPart part, float sheen = 1f, string folder = null)
        {
            var m = LitAsset($"{KitMaterialsDir}/{name}.mat");
            SetSurface(m, surface, hex != null ? Hex(hex) : Color.white, folder: folder);
            m.SetFloat("_Smoothness", sheen);
            m.SetFloat("_Finish", 1f);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_ReliefTile", 1.6f);
            m.SetColor("_DirtColor", new Color(0.4f, 0.36f, 0.31f));
            //                                     smudge scratch stains corners floor band contact
            var (smudges, scratches, stains, corners, floorDirt, band, contact) = part switch
            {
                KitPart.Wall => (0.22f, 0.25f, 0.02f, 0.3f, 0f, 1f, 0.16f),
                KitPart.Floor => (0.1f, 0.3f, 0.03f, 0f, 0f, 0f, 0f), // (see KitWear: no floor or corner dirt on a floor; stains at 0.08 were metre-wide dark patches from across a corridor)
                _ => (0f, 0f, 0f, 0.15f, 0f, 0f, 0f),
            };
            var s = Surfaces[surface];
            m.SetFloat("_Smudges", s.Smudges > 0f ? Mathf.Min(smudges, s.Smudges + 0.05f) : 0f);
            m.SetFloat("_Scratches", s.Scratches > 0f ? Mathf.Min(scratches, s.Scratches + 0.05f) : 0f);
            m.SetFloat("_Stains", stains);
            m.SetFloat("_Streaks", 0f);
            m.SetFloat("_EdgeWear", 0f);
            m.SetFloat("_Corners", corners);
            m.SetFloat("_FloorDirt", floorDirt);
            m.SetFloat("_WallBand", band);
            m.SetFloat("_Contact", contact);
            EditorUtility.SetDirty(m);
            s_Kit[name] = m;
        }

        /// <summary>
        /// The rooms' finishes made of what they are (<see cref="Finish"/>): tiles, wallpapers, painted block, vinyl,
        /// terrazzo, carpet tiles, acoustic and plaster ceilings in the colours real rooms have them.
        /// </summary>
        static void BuildFinishes()
        {
            // (without them every Fin_* is missing: the rooms' looks and floors would no longer pair)
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/tile_square")) throw new System.IO.DirectoryNotFoundException($"{SurfaceTextures}/tile_square is missing: run python Tools/Art/generate_finishes.py");
            var W = KitPart.Wall; var F = KitPart.Floor; var C = KitPart.Ceiling;
            // glazed wall tiles: white, pale blue, sage green, cream; white and bottle-green metro; mosaic
            Finish("Fin_TileWhite", "tile_square", "E6E8E4", W);
            Finish("Fin_TileBlue", "tile_square", "9DB6C6", W);
            Finish("Fin_TileGreen", "tile_square", "A3BFA8", W);
            Finish("Fin_TileCream", "tile_square", "E0D4B8", W);
            Finish("Fin_SubwayWhite", "tile_subway", "E4E5E0", W);
            Finish("Fin_SubwayGreen", "tile_subway", "6F8F7A", W);
            Finish("Fin_MosaicBlue", "tile_mosaic", "7FA2BA", W);
            Finish("Fin_MosaicGrey", "tile_mosaic", "B4B8B8", W);
            // painted block: off-white, grey, and the oil-painted green dado of a service corridor
            Finish("Fin_BlockPainted", "block_painted", "C8C4B8", W);
            Finish("Fin_BlockGrey", "block_painted", "9A9E9E", W);
            Finish("Fin_BlockGreen", "block_painted", "7F967F", W, 1.3f);
            // wallpapers
            Finish("Fin_PaperStripe", "wallpaper_stripe", "C8BEA6", W);
            Finish("Fin_PaperStripeGreen", "wallpaper_stripe", "A7B29A", W);
            Finish("Fin_PaperDiamond", "wallpaper_diamond", "C2BEAE", W);
            Finish("Fin_PaperBlue", "wallpaper_diamond", "A2AEBA", W);
            Finish("Fin_PaperFloral", "wallpaper_floral", "CCBDA6", W);
            // floors: porcelain tiles, mosaic, terrazzo, vinyl, carpet tiles
            Finish("Fin_FloorTileGrey", "tile_floor", "9A9A96", F);
            Finish("Fin_FloorTileBeige", "tile_floor", "B9AC94", F);
            Finish("Fin_FloorTileDark", "tile_floor", "5C5C5A", F);
            Finish("Fin_MosaicFloor", "tile_mosaic", "8C9496", F, 0.8f);
            Finish("Fin_Terrazzo", "terrazzo", "C6C2B8", F);
            Finish("Fin_TerrazzoWarm", "terrazzo", "B6A891", F);
            Finish("Fin_Vinyl", "vinyl", "A6B2AE", F);
            Finish("Fin_VinylBlue", "vinyl", "8E9EB2", F);
            Finish("Fin_VinylBeige", "vinyl", "C0B6A0", F);
            Finish("Fin_CarpetTileGrey", "carpet_tile", "6A6D72", F);
            Finish("Fin_CarpetTileBlue", "carpet_tile", "586676", F);
            Finish("Fin_CarpetTileBrown", "carpet_tile", "73675A", F);
            // ceilings
            Finish("Fin_Acoustic", "acoustic", "E4E2DA", C);
            Finish("Fin_PlasterCeiling", "plaster_ceiling", "E6E6E0", C);
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <summary>The material of a surface in a set, one for each material it stands for (a style change must find the way back).</summary>
        /// <summary>What a broken wall is made of (brick, mortar, plaster shards): one material of a surface and a colour, the same in every house.</summary>
        static Material RuinMaterial(string name, string surface, string hex)
        {
            var m = LitAsset($"{KitMaterialsDir}/{name}.mat");
            SetSurface(m, surface, Hex(hex), 1f, 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SurfaceMaterial(string set, Material from, string surface, string hex)
        {
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/{surface}")) return null;
            var m = LitAsset($"{SurfacesDir}/{set}/{from.name}_{surface}{(hex != null ? "_" + hex : "")}.mat");
            m.CopyPropertiesFromMaterial(from);
            m.shaderKeywords = from.shaderKeywords;
            var color = hex != null ? Hex(hex) : from.GetColor("_BaseColor");
            if (set == "Worn") color = Saturate(color, 0.55f, 0.8f); // faded
            SetSurface(m, surface, color, 1f, set == "Worn" ? 1f : set == "Used" ? 0.5f : 0f, furniture: true);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The three sets: clean (kept things: a little handled), used (worked with every day: scuffed, grimy at the floor, its colours whole)
        /// and worn (years without care; faded, scuffs and dirt, no rust).</summary>
        static Dictionary<string, SurfaceSet> BuildSurfaceSets()
        {
            var sets = new Dictionary<string, SurfaceSet>();
            if (!AssetDatabase.IsValidFolder(SurfaceTextures)) return sets;
            foreach (var name in new[] { "Clean", "Used", "Worn" })
            {
                EnsureFolder($"{SurfacesDir}/{name}");
                string Of(string surface) => surface == null ? null : name == "Worn" ? Worn(surface) : surface;
                var swaps = new List<MaterialSwap>();
                foreach (var kv in MaterialSurfaces)
                {
                    var from = new[] { "Props", "Environment", "City" }.Select(d => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{d}/{kv.Key}.mat")).FirstOrDefault(m => m != null);
                    // (the services have no paint of the facility's own to keep)
                    string surface = kv.Key.StartsWith("Util") ? kv.Value.surface : Of(kv.Value.surface);
                    if (from == null || surface == null) continue;
                    var to = SurfaceMaterial(name, from, surface, kv.Value.color);
                    if (to != null) swaps.Add(new MaterialSwap { From = from, To = to });
                }
                var parts = new List<PartSurface>();
                var known = new HashSet<(Mesh, Material)>();
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { PropPrefabs }))
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var from = r.sharedMaterial;
                        var mesh = r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
                        if (from == null || mesh == null || r.name.StartsWith("Eye") || from.shader.name != "Universal Render Pipeline/Lit" || from.IsKeywordEnabled("_EMISSION")) continue;
                        bool own = PartRule(prefab.name, r.name, out var rule);
                        if (!own && from.name == "Ceiling") { rule = ("plastic", "CCCCC6"); own = true; }
                        if (!own || Of(rule.surface) == null || !known.Add((mesh, from))) continue;
                        var to = SurfaceMaterial(name, from, Of(rule.surface), rule.color);
                        if (to != null) parts.Add(new PartSurface { Mesh = mesh, From = from, To = to });
                    }
                }
                var path = $"{SurfacesDir}/{name}.asset";
                var set = AssetDatabase.LoadAssetAtPath<SurfaceSet>(path);
                if (set == null) { set = ScriptableObject.CreateInstance<SurfaceSet>(); AssetDatabase.CreateAsset(set, path); }
                set.Materials = swaps.ToArray();
                set.Parts = parts.ToArray();
                set.Forget();
                EditorUtility.SetDirty(set);
                sets[name] = set;
            }
            AssetDatabase.SaveAssets();
            return sets;
        }

        /// <summary>The rule of a prefab's part: the longest one its name begins with.</summary>
        static bool PartRule(string prefab, string part, out (string surface, string color) rule)
        {
            rule = default;
            int best = -1;
            foreach (var kv in PartSurfaces)
            {
                int cut = kv.Key.IndexOf('/');
                string p = kv.Key.Substring(cut + 1);
                if (kv.Key.Substring(0, cut) != prefab || !part.StartsWith(p) || p.Length <= best) continue;
                best = p.Length;
                rule = kv.Value;
            }
            return best >= 0;
        }

        /// <summary>The set every kind of house wears (a house that names its set by hand keeps it): kept places — clean, the repair shop and the warehouse — used, the abandoned facility — worn.</summary>
        static SurfaceSet SurfacesOf(Stealth.Level.HouseKind kind)
        {
            string name = kind switch
            {
                Stealth.Level.HouseKind.Abandoned => "Worn",
                Stealth.Level.HouseKind.Garage or Stealth.Level.HouseKind.Warehouse => "Used",
                _ => "Clean",
            };
            return AssetDatabase.LoadAssetAtPath<SurfaceSet>($"{SurfacesDir}/{name}.asset");
        }

        // ------------------------------------------------------------------ items

        /// <summary>The surface of every item's material (Art/Materials/Items), and how small it is drawn (share of its tile).</summary>
        static readonly Dictionary<string, (string surface, float scale)> ItemSurfaces = new()
        {
            ["Gear_radio_Body"] = ("plastic", 0.5f), ["Gear_radio_Accent"] = ("rubber", 0.5f), ["Gear_keyboard_Body"] = ("plastic", 0.5f), ["Gear_keyboard_Accent"] = ("plastic", 0.4f),
            ["Gear_tablet_Body"] = ("rubber", 0.5f), ["Gear_tablet_Accent"] = ("plastic", 0.5f), ["Gear_medkit_Body"] = ("plastic", 0.7f), ["Gear_medkit_Accent"] = ("steel", 0.4f),
            ["Gear_medkit_Trim"] = ("plastic", 0.7f), ["Gear_coffee_Body"] = ("ceramic", 0.4f), ["Gear_coffee_Accent"] = ("steel", 0.3f),             ["Gear_finder_Body"] = ("powdercoat", 0.4f), ["Gear_finder_Accent"] = ("steel", 0.3f), ["Gear_boots_Body"] = ("leather", 0.5f), ["Gear_boots_Accent"] = ("rubber", 0.5f),
            ["Gear_boots_Trim"] = ("cloth", 0.5f), ["Gear_tomatoes_Accent"] = ("steel", 0.3f), ["Gear_chess_Body"] = ("wood", 0.4f),
            ["Gear_chess_Accent"] = ("wood", 0.3f), ["Gear_magazine_Accent"] = ("paper", 0.5f), ["Gear_pills_Accent"] = ("steel", 0.2f),
            ["Gear_toothpaste_Body"] = ("plastic", 0.5f), ["Gear_toothpaste_Accent"] = ("plastic", 0.4f), ["Gear_tape_Body"] = ("cloth", 0.5f), ["Gear_tape_Accent"] = ("cardboard", 0.4f),
            ["Gear_matches_Accent"] = ("timber", 0.15f), ["Gear_matches_Trim"] = ("rubber", 0.3f), ["Gear_toiletpaper_Body"] = ("paper", 0.4f),
            ["Gear_toiletpaper_Accent"] = ("cardboard", 0.4f), ["Gear_applecore_Body"] = ("leaf", 0.3f), ["Gear_applecore_Accent"] = ("leaf", 0.4f), ["Gear_applecore_Trim"] = ("timber", 0.1f),
            ["Gear_soap_Body"] = ("ceramic", 0.3f), ["Gear_soap_Accent"] = ("plastic", 0.4f), ["Gear_cassette_Body"] = ("plastic", 0.4f), ["Gear_cassette_Trim"] = ("paper", 0.4f), ["Gear_cassette_AccentStripe"] = ("paper", 0.4f),
            ["Gear_cassette_AccentReel"] = ("plastic", 0.3f), ["Gear_cassette_Accent"] = ("plastic", 0.2f), ["Gear_ssd_Body"] = ("powdercoat", 0.3f), ["Gear_ssd_Accent"] = ("steel", 0.2f),
            ["Gear_ssd_Trim"] = ("paper", 0.4f), ["Gear_gamepad_Body"] = ("plastic", 0.4f), ["Gear_gamepad_Accent"] = ("rubber", 0.4f), ["Gear_gamepad_Trim"] = ("plastic", 0.4f),
            ["Gear_gamekeyboard_Body"] = ("powdercoat", 0.5f), ["Gear_gamekeyboard_Accent"] = ("plastic", 0.4f), ["Gear_gamekeyboard_Trim"] = ("plastic", 0.4f),
            ["Gear_canister_Body"] = ("powdercoat", 0.7f), ["Gear_canister_Accent"] = ("rubber", 0.5f), ["Gear_canister_Trim"] = ("plastic", 0.5f), ["Gear_bandage_Body"] = ("cloth", 0.4f),
            ["Gear_bandage_Accent"] = ("cloth", 0.4f), ["Gear_gloves_Body"] = ("leather", 0.4f), ["Gear_gloves_Accent"] = ("cloth", 0.5f), ["Gear_necklace_Body"] = ("steel", 0.2f),
            ["Gear_necklace_Accent"] = ("ceramic", 0.3f), ["Gear_mop_Body"] = ("gloss", 0.5f), ["Gear_mop_Accent"] = ("cloth", 0.6f), ["Gear_plush_Body"] = ("felt", 0.5f),
            ["Gear_plush_Accent"] = ("felt", 0.5f), ["Gear_plush_Trim"] = ("plastic", 0.3f), ["Gear_socks_Body"] = ("fabric", 0.3f), ["Gear_socks_Accent"] = ("fabric", 0.3f),
            ["Gear_stun_Body"] = ("powdercoat", 0.6f), ["Gear_stun_Accent"] = ("rubber", 0.6f), ["Gear_stun_AccentSteel"] = ("steel", 0.4f), ["Gear_stun_AccentCoil"] = ("steel", 0.3f),
            ["Gear_stun_Trim"] = ("powdercoat", 0.4f),
            // the car bench's crafted things (Tools/Blender/items_more.py, «upgraded tools, gadgets, parts»)
            ["Gear_proscrewdriver_Body"] = ("plastic", 0.4f), ["Gear_proscrewdriver_Accent"] = ("rubber", 0.4f), ["Gear_proscrewdriver_Trim"] = ("steel", 0.2f),
            ["Gear_proscrewdriver_TrimSteel"] = ("steel", 0.2f), ["Gear_prokeyboard_Body"] = ("powdercoat", 0.5f), ["Gear_prokeyboard_Accent"] = ("plastic", 0.4f),
            ["Gear_protablet_Body"] = ("rubber", 0.5f), ["Gear_protablet_Accent"] = ("plastic", 0.5f), ["Gear_espresso_Body"] = ("paper", 0.4f),
            ["Gear_espresso_Trim"] = ("cardboard", 0.4f), ["Gear_espresso_TrimBand"] = ("cardboard", 0.4f), ["Gear_espresso_Accent"] = ("plastic", 0.3f),
            ["Gear_jumpboots_Body"] = ("leather", 0.5f), ["Gear_jumpboots_Accent"] = ("rubber", 0.5f), ["Gear_jumpboots_Trim"] = ("cloth", 0.5f),
            ["Gear_jumpboots_TrimSpring"] = ("steel", 0.3f), ["Gear_gasmask_Body"] = ("rubber", 0.5f), ["Gear_gasmask_Accent"] = ("plastic", 0.3f),
            ["Gear_gasmask_Trim"] = ("plastic", 0.4f), ["Gear_gasmask_AccentFilter"] = ("powdercoat", 0.4f), ["Gear_hammer_Body"] = ("timber", 0.5f),
            ["Gear_hammer_Accent"] = ("steel", 0.4f), ["Gear_hammer_Trim"] = ("rubber", 0.4f), ["Gear_robosensor_Body"] = ("plastic", 0.4f),
            ["Gear_robosensor_Accent"] = ("plastic", 0.3f), ["Gear_robosensor_Trim"] = ("rubber", 0.3f), ["Gear_chessdetector_Body"] = ("plastic", 0.4f),
            ["Gear_chessdetector_Accent"] = ("rubber", 0.4f), ["Gear_chessdetector_Trim"] = ("steel", 0.2f), ["Gear_profinder_Body"] = ("plastic", 0.4f),
            ["Gear_profinder_Accent"] = ("steel", 0.3f), ["Gear_profinder_Trim"] = ("plastic", 0.3f), ["Gear_profinder_TrimLcd"] = ("gloss", 0.3f),
            ["Gear_blueprint_Body"] = ("paper", 0.6f), ["Gear_blueprint_Accent"] = ("paper", 0.6f), ["Gear_circuit_Body"] = ("plastic", 0.3f),
            ["Gear_circuit_Accent"] = ("plastic", 0.2f), ["Gear_circuit_Trim"] = ("steel", 0.2f), ["Gear_circuit_TrimGold"] = ("steel", 0.15f),
            ["Gear_wires_Body"] = ("rubber", 0.3f), ["Gear_wires_Accent"] = ("rubber", 0.3f), ["Gear_wires_AccentYellow"] = ("rubber", 0.3f),
            ["Gear_wires_Trim"] = ("plastic", 0.3f), ["Gear_wires_TrimCopper"] = ("steel", 0.15f), ["Gear_chip_Body"] = ("plastic", 0.2f),
            ["Gear_chip_Accent"] = ("steel", 0.15f), ["Gear_chip_Trim"] = ("steel", 0.15f), ["Gear_magazine_Trim"] = ("paper", 0.5f),
            // the collectible chess pieces: turned wood on a felt base
            ["Gear_pawn_w_Body"] = ("wood", 0.3f), ["Gear_pawn_b_Body"] = ("wood", 0.3f), ["Gear_rook_w_Body"] = ("wood", 0.3f), ["Gear_rook_b_Body"] = ("wood", 0.3f),
            ["Gear_knight_w_Body"] = ("wood", 0.3f), ["Gear_knight_b_Body"] = ("wood", 0.3f), ["Gear_bishop_w_Body"] = ("wood", 0.3f), ["Gear_bishop_b_Body"] = ("wood", 0.3f),
            ["Gear_queen_w_Body"] = ("wood", 0.3f), ["Gear_queen_b_Body"] = ("wood", 0.3f), ["Gear_king_w_Body"] = ("wood", 0.3f), ["Gear_king_b_Body"] = ("wood", 0.3f),
            ["Gear_pawn_w_Accent"] = ("felt", 0.3f), ["Gear_pawn_b_Accent"] = ("felt", 0.3f), ["Gear_rook_w_Accent"] = ("felt", 0.3f), ["Gear_rook_b_Accent"] = ("felt", 0.3f),
            ["Gear_knight_w_Accent"] = ("felt", 0.3f), ["Gear_knight_b_Accent"] = ("felt", 0.3f), ["Gear_bishop_w_Accent"] = ("felt", 0.3f), ["Gear_bishop_b_Accent"] = ("felt", 0.3f),
            ["Gear_queen_w_Accent"] = ("felt", 0.3f), ["Gear_queen_b_Accent"] = ("felt", 0.3f), ["Gear_king_w_Accent"] = ("felt", 0.3f), ["Gear_king_b_Accent"] = ("felt", 0.3f),
            ["BagFabric"] = ("cloth", 0.6f), ["BagStrap"] = ("cloth", 0.5f), ["BatteryLabel"] = ("plastic", 0.4f), ["BatterySteel"] = ("steel", 0.3f), ["CageIron"] = ("powdercoat", 0.5f),
            ["CanLabel"] = ("paper", 0.5f), ["CanTin"] = ("steel", 0.4f), ["FlashlightBody"] = ("rubber", 0.5f), ["FlashlightMetal"] = ("steel", 0.3f), ["KeyBrass"] = ("steel", 0.25f),
            ["KeyTag"] = ("plastic", 0.4f), ["MapPaper"] = ("paper", 1f), ["MapString"] = ("cloth", 0.3f), ["ScrewHandle"] = ("plastic", 0.3f), ["ShovelSteel"] = ("steel", 0.6f),
            ["ShovelWood"] = ("timber", 0.4f),
        };

        /// <summary>The printed covers and the page edges: on the materials themselves, in every style.</summary>
        static void PrintCovers()
        {
            void Print(string material, string texture, bool tinted = false, float tiling = 1f)
            {
                s_Mats.TryGetValue(material, out var m); // (the items' own come after the styles)
                var tex = Tex($"{CoverTextures}/{texture}.png");
                if (m == null || tex == null || (m.GetTexture("_BaseMap") == tex && m.GetTextureScale("_BaseMap").x == tiling)) return;
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one * tiling);
                if (!tinted) m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
            }
            foreach (var c in BookColours.Where(s_Mats.ContainsKey)) Print(c, "spines_" + c.Substring("Book".Length).ToLowerInvariant());
            Print("Printed", "printed");
            Print("Gear_magazine_Body", "printed");
            // labels of the small things (labels.png, Tools/Art/generate_labels.py): they keep their print in every look
            foreach (var label in new[] { "Gear_coffee_Trim", "Gear_tomatoes_Body", "Gear_pills_Body", "Gear_matches_Body" }) Print(label, "labels");
            Print("BookCover", "printed");
            Print("BookPagesFlat", "pages_flat", false, 8f);
            Print("Sheets", "sheets");
            Print("KeyCaps", "keyboard");
            Print("BoardSheet", "boards");
            Print("ThingPrint", "wall_things");
            Print("MirrorGlass", "mirror");
            Print("ProjectorCloth", "projector");
            Print("GlobeMap", "globe");
            Print("MachinePrint", "machines");
            // what shines through its own picture
            foreach (var (material, texture) in new[] { ("MachineLit", "machines"), ("MachineGlow", "machine_glow"), ("Displays", "displays") })
            {
                Print(material, texture, true);
                var tex = Tex($"{CoverTextures}/{texture}.png");
                if (!s_Mats.TryGetValue(material, out var m) || tex == null || m.GetTexture("_EmissionMap") == tex) continue;
                m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
            }
            Print("BookPages", "pages", false, 8f);
        }
    }
}
