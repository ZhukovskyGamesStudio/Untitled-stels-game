using Stealth.Configs;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What things are made of: the PBR surfaces of Art/Textures/Surfaces (Tools/Art/generate_surfaces.py) on the furniture
    /// and fittings of a house (<see cref="SurfaceSet"/>, worn by the houses whose <see cref="HouseLook.Surfaces"/> names it)
    /// and on the items. A surface is neutral: a thing keeps its colour, the surface gives it grain, sheen and wear.
    /// </summary>
    public static class SurfacesBuilder
    {
        internal const string SurfaceTextures = Root + "/Art/Textures/Surfaces", CoverTextures = Root + "/Art/Textures/Covers", SurfacesDir = StylesBuilder.StylesDir + "/Surfaces";

        /// <summary>A surface: how many metres one tile covers (the models' UVs are metres), how light its texture is.</summary>
        static readonly Dictionary<string, SurfaceLook> Surfaces = new()
        {
            // (factory paint is even: its clouds at 0.035 mottled a server rack and a steel cabinet like plaster)
            ["powdercoat"] = new(0.6f) { Relief = 0.45f, Clouds = 0.018f, Under = 0.66f, UnderMetal = 0.4f, UnderSmooth = 0.5f, Smudges = 0.5f, Scratches = 0.45f, Edges = 0.45f },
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
            // the overload terminal (terminals.py overload_terminal_parts): a blue-grey powder-coated console, a dark control
            // panel with a black knob and a white pointer, white ticks over a green-amber-red scale, a yellow bolt badge,
            // a dark-framed monitor on a steel column
            ["Terminal/BodyConsole"] = ("powdercoat", "5E6B73"), ["Terminal/AccentPlinth"] = ("plastic_rough", "2A2B2E"),
            ["Terminal/AccentPanel"] = ("powdercoat", "26282B"), ["Terminal/AccentBezel"] = ("plastic", "1B1C1E"),
            ["Terminal/BodyDialKnob"] = ("plastic", "1E1F21"), ["Terminal/AccentDialLine"] = ("plastic", "ECEAE2"),
            ["Terminal/AccentTicks"] = ("plastic", "E4E2DA"), ["Terminal/AccentScaleGreen"] = ("gloss", "3FA046"),
            ["Terminal/AccentScaleAmber"] = ("gloss", "E0A020"), ["Terminal/AccentScaleRed"] = ("gloss", "C8281E"),
            ["Terminal/AccentBolt"] = ("gloss", "E6B91E"), ["Terminal/AccentMark"] = ("plastic", "151517"),
            ["Terminal/AccentCable"] = ("rubber", "1E1E20"), ["Terminal/TrimSteel"] = ("steel", "B6BABC"),
            // desks and tables: laminate tops and carcasses, the accents are their steel and plastic
            ["Desk/Body"] = ("laminate", "8F8A80"), ["Desk/Accent"] = ("powdercoat", null), ["MeetingTable/Body"] = ("wood", "7A5638"), ["MeetingTable/Accent"] = ("powdercoat", null),
            
            ["AvCredenza/Body"] = ("laminate", null), ["Credenza/Body"] = ("laminate", "DAD6CE"),
            ["LabBench/Body"] = ("laminate", "A9ABA8"), ["StandingDesk/Accent"] = ("powdercoat", null), ["ExecutiveDesk/Body"] = ("wood", "7A5034"),
            ["ExecutiveDesk/Trim"] = ("leather", "26302A"), ["ConferenceTable/Body"] = ("wood", "8A6444"),
            ["RobotTable/Body"] = ("laminate", null), ["StudyCarrel/Trim"] = ("oak", "B08A5E"), ["DoctorDesk/Body"] = ("laminate", "A08A6C"), ["Terminal/Body"] = ("powdercoat", null),
            // seats
            ["StudioCouch/Body"] = ("leather", null),
            ["EggChair/Body"] = ("plastic", null), ["Wheelchair/Accent"] = ("leather", null), ["ExamTable/Body"] = ("powdercoat", null), ["ExamTable/Accent"] = ("leather", null),
            ["WeightBench/Accent"] = ("leather", "3C3D41"), ["PunchingBag/Body"] = ("leather", "2A2422"),
            ["RowingMachine/Trim"] = ("rubber", null),
            // storage
            ["Bookshelf/Body"] = ("laminate", "B08A60"), ["TallBookcase/Body"] = ("wood", "4E3320"), ["CardCatalog/Body"] = ("oak", "A97C50"), ["Wardrobe/Body"] = ("wood", "8C6646"),
            ["Crate/Body"] = ("timber", "97764E"), ["CrateStack/Body"] = ("timber", "97764E"), ["Pallet/Accent"] = ("timber", "97764E"), ["GoldPallet/Accent"] = ("timber", "97764E"),
            ["OilDrums/Accent"] = ("timber", "8A6E4A"), ["Bench/Body"] = ("timber", "9A7448"), ["BenchIsland/Accent"] = ("timber", "9A7448"), ["HallBench/Body"] = ("oak", "9A7448"),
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
            ["ShowerStall/Body"] = ("ceramic", "D8D8D4"), ["DoubleSink/Body"] = ("laminate", "CFC9BA"), ["KitchenSink/Body"] = ("laminate", "BFBDB6"), ["KitchenCounter/Body"] = ("laminate", "BFBDB6"),
            ["KitchenCounter/Accent"] = ("laminate", "34353A"), ["KitchenIsland/Body"] = ("laminate", "8296A8"), ["KitchenIsland/Trim"] = ("stone", "DCD8D0"), ["PantryCabinet/Body"] = ("laminate", "CFC9BA"),
            ["WallCabinet/Body"] = ("laminate", "BFBDB6"), ["Fridge/Body"] = ("gloss", "CFD0CE"), ["Fridge/AccentGasket"] = ("rubber", "2A2A2D"), ["Fridge/AccentKick"] = ("plastic_rough", "303236"), ["Lockers/AccentHandle"] = ("steel", "B6BABC"), ["Lockers/AccentKick"] = ("plastic_rough", "303236"), ["KitchenCounter/AccentHandle"] = ("steel", "B6BABC"), ["KitchenCounter/AccentKick"] = ("plastic_rough", "303236"), ["KitchenSink/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentKick"] = ("plastic_rough", "303236"), ["Stove/AccentGrate"] = ("powdercoat", "232325"), ["Stove/AccentGlass"] = ("ceramic", "1B1D20"), ["FilingCabinet/AccentKick"] = ("plastic_rough", "303236"), ["Stove/Body"] = ("gloss", "CFD0CE"), ["Microwave/Body"] = ("gloss", "CFD0CE"),
            ["Dishwasher/Body"] = ("gloss", "CFD0CE"), ["WashingMachine/Body"] = ("gloss", "D6D6D4"), ["HandDryer/Body"] = ("gloss", "D6D6D4"), ["MedTable/Body"] = ("gloss", "CFD2D2"),
            ["DefibCabinet/Body"] = ("gloss", null), ["FireCabinet/Body"] = ("gloss", "8E1B18"), ["GuitarStand/Body"] = ("gloss", "2E5E8C"), ["SynthStand/Body"] = ("powdercoat", "A9322C"),
            ["HandTruck/Body"] = ("powdercoat", "9C2A1E"), ["PaintRack/Body"] = ("powdercoat", null), ["PokerTable/Trim"] = ("leather", null),
            
            // moulded plastic
            ["Copier/Body"] = ("plastic", "E4E2DC"), ["Printer/Body"] = ("plastic", "E4E2DC"), ["Plotter/Body"] = ("plastic", "B8B8B2"), ["Printer3d/Body"] = ("plastic", null),
            ["InfoKiosk/Body"] = ("powdercoat", "D2D3D0"), ["LogoTotem/Body"] = ("gloss", "B4B6B6"), ["BinPair/Body"] = ("plastic", null),
            ["RecyclingBins/"] = ("plastic", null), ["JanitorCart/Body"] = ("plastic", "A08A34"), ["CrashCart/Body"] = ("plastic", "A3A6A8"), ["RobotArm/Body"] = ("gloss", null),
            ["SleepPod/Body"] = ("plastic_rough", "CFCDC4"), ["VitalsMonitor/Body"] = ("plastic", "CFCFC8"), ["AirHockey/Body"] = ("gloss", null), ["PingPongTable/Accent"] = ("plastic", null),
            ["VocalBooth/Body"] = ("fabric", "BEBAB0"), ["FumeHood/Body"] = ("powdercoat", "B4B6B2"), ["AmpCabinet/Body"] = ("leather", "3C3A38"),
            // cloth among the plastics
            ["TowelShelf/Accent"] = ("cloth", "D8D6D0"), ["ShowerStall/Accent"] = ("steel", null), ["HospitalBed/Body"] = ("powdercoat", "CFD0CE"), ["Gurney/Body"] = ("powdercoat", "CFD0CE"),
            ["SurgicalTable/Body"] = ("powdercoat", "E0E1DE"), ["CashShelf/Accent"] = ("paper", "5F7A5A"), ["MoneyCart/Trim"] = ("paper", "5F7A5A"),
            ["DrumKit/Body"] = ("gloss", "8E3A32"), ["Sculpture/Body"] = ("stone", "C6C4BC"), ["CarOnStands/Body"] = ("gloss", "C4C6C8"), ["GarageDoor/Body"] = ("powdercoat", "B6B8B8"),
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
            ["DoctorDesk/BodyDrawer"] = ("laminate", "D8D6D0"), ["DoctorDesk/Trim"] = ("steel", "B6BABC"),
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
            ["ClinicBench/BodyFront"] = ("laminate", "C4CDD1"), ["ClinicBench/BodyDrawer"] = ("laminate", "C4CDD1"), ["ClinicBench/BodyDoor"] = ("laminate", "C4CDD1"), ["ClinicBench/AccentTop"] = ("plastic", "A3A8AB"), ["ClinicBench/AccentKick"] = ("plastic_rough", "303236"),
            ["ClinicBench/AccentFrame"] = ("powdercoat", "C6CACC"), ["ClinicBench/AccentDuct"] = ("powdercoat", "B8BCBE"), ["ClinicBench/Trim"] = ("steel", "B6BABC"),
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
            // the morgue (hospital_morgue.py): stainless steel, rubber seals, chrome latches; the trolley's black vinyl bag
            ["MorgueCooler/Body"] = ("steel", "B6BABC"), ["MorgueCooler/AccentGasket"] = ("rubber", "2A2A2D"), ["MorgueCooler/AccentLatch"] = ("steel", "D4D7D9"),
            ["MorgueCooler/TrimPlate"] = ("steel", "C8CBCD"), ["MorgueCooler/TrimHinge"] = ("steel", "D4D7D9"), ["MorgueCooler/TrimTray"] = ("steel", "A9ADB0"),
            ["MorgueCooler/AccentKick"] = ("plastic_rough", "303236"), ["MorgueCooler/AccentGrille"] = ("powdercoat", "232325"), ["MorgueCooler/AccentDisplay"] = ("plastic", "1E1F22"),
            ["MorgueCoolerSmall/Body"] = ("steel", "B6BABC"), ["MorgueCoolerSmall/AccentGasket"] = ("rubber", "2A2A2D"), ["MorgueCoolerSmall/AccentLatch"] = ("steel", "D4D7D9"),
            ["MorgueCoolerSmall/TrimPlate"] = ("steel", "C8CBCD"), ["MorgueCoolerSmall/TrimHinge"] = ("steel", "D4D7D9"), ["MorgueCoolerSmall/TrimTray"] = ("steel", "A9ADB0"),
            ["MorgueCoolerSmall/AccentKick"] = ("plastic_rough", "303236"), ["MorgueCoolerSmall/AccentGrille"] = ("powdercoat", "232325"), ["MorgueCoolerSmall/AccentDisplay"] = ("plastic", "1E1F22"),
            ["AutopsyTable/Body"] = ("steel", "B6BABC"), ["AutopsyTable/TrimPanel"] = ("steel", "A9ADB0"), ["AutopsyTable/AccentHeadrest"] = ("rubber", "2A2A2D"),
            ["AutopsyTable/AccentDrain"] = ("rubber", "1E1F22"), ["AutopsyTable/TrimFaucet"] = ("steel", "D4D7D9"), ["AutopsyTable/AccentHose"] = ("rubber", "2A2A2D"),
            ["AutopsyTable/AccentGrip"] = ("plastic", "2E2F33"), ["AutopsyTable/TrimPipe"] = ("plastic", "9EA3A8"),
            ["BodyTrolley/Body"] = ("steel", "B6BABC"), ["BodyTrolley/TrimFrame"] = ("steel", "C8CBCD"), ["BodyTrolley/AccentCastor"] = ("rubber", "3A3C40"),
            ["BodyTrolley/AccentBag"] = ("leather", "232528"), ["BodyTrolley/AccentZip"] = ("steel", "6E7276"), ["BodyTrolley/AccentHandle"] = ("cloth", "2A2B2E"),
            // the morgue's variants (hospital_morgue.py): the steel counter, the sheeted table and trolley, the empty trolley, the light box
            ["MorgueCounter/Body"] = ("steel", "B6BABC"), ["MorgueCounter/TrimShelf"] = ("steel", "A9ADB0"), ["MorgueCounter/TrimLeg"] = ("steel", "C8CBCD"),
            ["MorgueCounter/AccentFoot"] = ("steel", "D4D7D9"), ["MorgueCounter/TrimFaucet"] = ("steel", "D4D7D9"), ["MorgueCounter/AccentDrain"] = ("rubber", "1E1F22"),
            ["MorgueCounter/TrimPipe"] = ("plastic", "9EA3A8"),
            // the pharmacy's dispensing machine (drug_dispenser.py; its window's pane is the clear glass: RoomsBuilder.LockLikeASafe)
            ["DrugDispenser/BodyShell"] = ("steel", "B6BABC"), ["DrugDispenser/BodyDoor"] = ("steel", "B6BABC"), ["DrugDispenser/BodyDialDoor"] = ("steel", "8E9396"),
            ["DrugDispenser/AccentHandleDoor"] = ("steel", "D4D7D9"), ["DrugDispenser/AccentHingeDoor"] = ("steel", "D4D7D9"), ["DrugDispenser/AccentPanelDoor"] = ("plastic", "1E1F22"),
            ["DrugDispenser/AccentGasket"] = ("rubber", "2A2A2D"), ["DrugDispenser/AccentRack"] = ("steel", "A9ADB0"), ["DrugDispenser/AccentInterior"] = ("plastic_rough", "3A3D42"),
            ["DrugDispenser/AccentPackWhite"] = ("cardboard", "EEEEEA"), ["DrugDispenser/AccentPackBlue"] = ("cardboard", "2F6DB5"),
            ["DrugDispenser/AccentPackGreen"] = ("cardboard", "4E9A5A"), ["DrugDispenser/AccentPackOrange"] = ("cardboard", "E08A2E"),
            // the intensive care's fittings (hospital_icu_fit.py): a wall counter in dark wood under a stone top, the glass partition's
            // dark frame (its pane is the game's clear glass, SeeThroughGlass), the louvred linen cupboard, the nurse's workstation and its stool
            ["IcuWallCounter/Body"] = ("laminate", "D3D7DA") /* (pale grey laminate doors under the white top: the wood read as a kitchen, not a care unit — user, 2026-12-10) */, ["IcuWallCounter/TrimTop"] = ("stone", "EEEDE8"), ["IcuWallCounter/AccentTile"] = ("ceramic", "E8E8E4"),
            ["IcuWallCounter/AccentKick"] = ("plastic_rough", "303236"), ["IcuWallCounter/AccentHandle"] = ("steel", "B6BABC"), ["IcuWallCounter/AccentSink"] = ("steel", "C8CCCF"),
            ["IcuWallCounter/TrimTap"] = ("steel", "D0D3D6"), ["IcuWallCounter/AccentLight"] = ("plastic", "E8ECEE"), ["IcuWallCounter/AccentDispenser"] = ("plastic", "2E3033"),
            ["IcuWallCounter/AccentSoap"] = ("plastic", "F0F0EC"), ["IcuWallCounter/AccentPaper"] = ("paper", "EEEEEA"),
            ["GlassPartition/Body"] = ("powdercoat", "1E1F21"),
            ["LouvredCupboard/Body"] = ("gloss", "E6E6E0"), ["LouvredCupboard/BodyDoor"] = ("gloss", "E6E6E0"), ["LouvredCupboard/AccentHandleDoor"] = ("steel", "B6BABC"),
            ["LouvredCupboard/AccentKick"] = ("plastic_rough", "303236"), ["LouvredCupboard/AccentLinen"] = ("cloth", "EEEEEA"), ["LouvredCupboard/AccentLinenBlue"] = ("cloth", "A9C3D6"),
            ["LouvredCupboard/AccentBox"] = ("cardboard", "B08A5A"),
            ["AdvancedPc/Body"] = ("powdercoat", "9A9FA5"), ["AdvancedPc/BodyDrawer"] = ("powdercoat", "9A9FA5"), ["AdvancedPc/TrimTop"] = ("laminate", "B89870"),
            ["AdvancedPc/AccentEdge"] = ("plastic", "5A3E2C"), ["AdvancedPc/AccentFoot"] = ("rubber", "2A2A2D"), ["AdvancedPc/AccentKick"] = ("plastic_rough", "303236"),
            ["AdvancedPc/AccentCase"] = ("plastic_rough", "26282B"), ["AdvancedPc/TrimPole"] = ("steel", "B6BABC"), ["AdvancedPc/AccentMonitor"] = ("plastic", "1E1F21"),
            ["AdvancedPc/AccentPhone"] = ("plastic", "2A2B2E"), ["AdvancedPc/AccentPaper"] = ("paper", "EEEEEA"), ["AdvancedPc/AccentTub"] = ("plastic", "F0F0EC"),
            ["AdvancedPc/AccentLid"] = ("plastic", "4A2E5A"), ["AdvancedPc/AccentCable"] = ("rubber", "2A2A2D"), ["AdvancedPc/AccentHandleDrawer"] = ("steel", "B6BABC"),
            ["AdvancedPc/TrimLockDrawer"] = ("steel", "C8CCCF"),
            ["TallStool/Body"] = ("plastic_rough", "26272A"), ["TallStool/AccentCushion"] = ("leather", "222326"), ["TallStool/TrimChrome"] = ("steel", "C8CCCF"),
            ["TallStool/AccentCastor"] = ("plastic", "333438"),
            // the intensive care's own kit (hospital_icu_bedside.py)
            ["OverbedTable/Body"] = ("plastic", "E6E7E3"), ["OverbedTable/AccentBumper"] = ("rubber", "4A7FB8"), ["OverbedTable/AccentLid"] = ("plastic", "D2D6D8"),
            ["OverbedTable/AccentColumn"] = ("powdercoat", "9EA3A8"), ["OverbedTable/TrimColumn"] = ("steel", "B6BABC"), ["OverbedTable/AccentBase"] = ("powdercoat", "D8DAD8"),
            ["OverbedTable/AccentShroud"] = ("plastic", "E2E4E1"), ["OverbedTable/AccentCastor"] = ("rubber", "2E3034"), ["OverbedTable/AccentLever"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/Body"] = ("plastic", "E2E3E0"), ["CrrtMachine/AccentPanel"] = ("plastic_rough", "8C9298"), ["CrrtMachine/AccentPump"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/TrimRotor"] = ("steel", "C8CCCF"), ["CrrtMachine/AccentFilter"] = ("plastic", "F0F2F0"), ["CrrtMachine/AccentLineRed"] = ("plastic", "B83A3A"),
            ["CrrtMachine/AccentLineBlue"] = ("plastic", "3A6AB8"), ["CrrtMachine/AccentLine"] = ("plastic", "D8DEE0"), ["CrrtMachine/TrimBag"] = ("plastic", "D2DADE"),
            ["CrrtMachine/TrimEffluent"] = ("plastic", "E0D9A8"), ["CrrtMachine/AccentScale"] = ("plastic_rough", "4A4E54"), ["CrrtMachine/AccentBase"] = ("plastic_rough", "3A3D42"),
            ["CrrtMachine/AccentCastor"] = ("rubber", "2E3034"), ["CrrtMachine/AccentCap"] = ("plastic", "3C6EA8"), ["CrrtMachine/AccentBezel"] = ("plastic_rough", "2A2C30"),
            ["CrrtMachine/TrimHandle"] = ("steel", "B6BABC"),
            ["ChartingCart/Body"] = ("plastic", "E6E7E3"), ["ChartingCart/AccentBase"] = ("plastic_rough", "3A3D42"), ["ChartingCart/AccentCastor"] = ("rubber", "2E3034"),
            ["ChartingCart/AccentColumn"] = ("plastic_rough", "4A4E54"), ["ChartingCart/TrimColumn"] = ("steel", "B6BABC"), ["ChartingCart/AccentBattery"] = ("plastic_rough", "303236"),
            ["ChartingCart/AccentTray"] = ("plastic", "D2D4D2"), ["ChartingCart/AccentWrist"] = ("rubber", "2A2A2D"), ["ChartingCart/AccentBin"] = ("plastic_rough", "8E949A"),
            ["ChartingCart/AccentBinFront"] = ("plastic", "3C6EA8"), ["ChartingCart/TrimLock"] = ("steel", "C8CCCF"), ["ChartingCart/TrimHandle"] = ("steel", "B6BABC"),
            ["ChartingCart/TrimPole"] = ("steel", "B6BABC"), ["ChartingCart/AccentMonitor"] = ("plastic", "1E1F21"), ["ChartingCart/AccentBezel"] = ("plastic_rough", "2A2C30"),
            ["ChartingCart/AccentScanner"] = ("plastic", "2A2B2E"), ["ChartingCart/AccentHolster"] = ("plastic_rough", "26282B"),
            // (hospital_icu_carts.py)
            ["IcuCrashCart/Body"] = ("powdercoat", "C8262A"), ["IcuCrashCart/BodyDrawer"] = ("powdercoat", "C8262A"), ["IcuCrashCart/AccentPull"] = ("steel", "B6BABC"),
            ["IcuCrashCart/TrimTop"] = ("plastic", "D3D5D2"), ["IcuCrashCart/AccentBase"] = ("plastic_rough", "303236"), ["IcuCrashCart/AccentBumper"] = ("rubber", "5A5E62"),
            ["IcuCrashCart/AccentCastor"] = ("rubber", "2A2A2D"), ["IcuCrashCart/AccentBrake"] = ("plastic", "8A8D90"), ["IcuCrashCart/AccentHasp"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentSeal"] = ("plastic", "F2C230"), ["IcuCrashCart/TrimHandle"] = ("steel", "C8CCCE"), ["IcuCrashCart/TrimPole"] = ("steel", "C8CCCE"),
            ["IcuCrashCart/AccentDefib"] = ("plastic_rough", "2E3034"), ["IcuCrashCart/AccentDefibFace"] = ("plastic", "8E9296"), ["IcuCrashCart/AccentBezel"] = ("ceramic", "1B1D20"),
            ["IcuCrashCart/AccentKnob"] = ("plastic", "232325"), ["IcuCrashCart/AccentPaddle"] = ("plastic", "3A3C40"), ["IcuCrashCart/TrimPaddle"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentCable"] = ("rubber", "1E1F22"), ["IcuCrashCart/AccentSharps"] = ("plastic", "E8C21E"), ["IcuCrashCart/AccentSharpsLid"] = ("plastic", "B8282A"),
            ["IcuCrashCart/AccentBottle"] = ("gloss", "2E7D4F"), ["IcuCrashCart/AccentBottleTop"] = ("gloss", "E9E9E4"), ["IcuCrashCart/TrimValve"] = ("steel", "B6BABC"),
            ["IcuCrashCart/AccentGauge"] = ("plastic", "F0F0EC"), ["IcuCrashCart/AccentBracket"] = ("powdercoat", "2A2B2E"), ["IcuCrashCart/AccentBoard"] = ("plastic", "F09A1A"),
            ["IcuCrashCart/AccentStrap"] = ("fabric", "2A2A2D"),
            ["SupplyCart/Body"] = ("steel", "C3C7CA"), ["SupplyCart/TrimPost"] = ("steel", "C8CCCE"), ["SupplyCart/TrimCollar"] = ("steel", "C8CCCE"),
            ["SupplyCart/AccentCastor"] = ("rubber", "2A2A2D"), ["SupplyCart/AccentBumper"] = ("plastic", "6A6E72"), ["SupplyCart/AccentBinBlue"] = ("plastic", "2F6FB3"),
            ["SupplyCart/AccentBinGrey"] = ("plastic", "8C9094"), ["SupplyCart/AccentBinClear"] = ("plastic", "DCE4E8"), ["SupplyCart/AccentGloves"] = ("paper", "E8ECF0"),
            ["SupplyCart/AccentPack"] = ("paper", "F1F0EA"), ["SupplyCart/AccentBandage"] = ("fabric", "EAE4D8"), ["SupplyCart/AccentBag"] = ("plastic", "DDE6EA"),
            ["SupplyCart/AccentCarton"] = ("cardboard", "B38A5C"), ["SupplyCart/AccentCover"] = ("plastic", "DFE5E6"),
            // the records archive (hospital_archive_charts.py)
            ["ChartShelf/Body"] = ("powdercoat", "C4C6C4"), ["ChartShelf/AccentKick"] = ("powdercoat", "4A4D52"), ["ChartShelf/AccentManila"] = ("paper", "D9C08A"),
            ["ChartShelf/AccentFolderRed"] = ("paper", "B83A32"), ["ChartShelf/AccentFolderYellow"] = ("paper", "E3C12F"), ["ChartShelf/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["ChartShelf/AccentFolderBlue"] = ("paper", "2F63A8"), ["ChartShelf/AccentFolderOrange"] = ("paper", "E07A2A"), ["ChartShelf/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["ChartShelf/AccentFolderWhite"] = ("paper", "ECECE6"),
            ["ChartShelfDouble/Body"] = ("powdercoat", "C4C6C4"), ["ChartShelfDouble/AccentKick"] = ("powdercoat", "4A4D52"), ["ChartShelfDouble/TrimBrace"] = ("steel", "9EA3A8"),
            ["ChartShelfDouble/TrimHolder"] = ("steel", "B6BABC"), ["ChartShelfDouble/AccentLabel"] = ("paper", "EEEEEA"), ["ChartShelfDouble/AccentManila"] = ("paper", "D9C08A"),
            ["ChartShelfDouble/AccentFolderRed"] = ("paper", "B83A32"), ["ChartShelfDouble/AccentFolderYellow"] = ("paper", "E3C12F"), ["ChartShelfDouble/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["ChartShelfDouble/AccentFolderBlue"] = ("paper", "2F63A8"), ["ChartShelfDouble/AccentFolderOrange"] = ("paper", "E07A2A"), ["ChartShelfDouble/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["ChartShelfDouble/AccentFolderWhite"] = ("paper", "ECECE6"),
            ["FileTrolley/Body"] = ("powdercoat", "C4C6C4"), ["FileTrolley/AccentCastor"] = ("rubber", "2A2A2D"), ["FileTrolley/AccentBumper"] = ("rubber", "5A5E63"),
            ["FileTrolley/AccentCap"] = ("plastic_rough", "303236"), ["FileTrolley/AccentGrip"] = ("rubber", "2E3034"), ["FileTrolley/AccentManila"] = ("paper", "D9C08A"),
            ["FileTrolley/AccentFolderRed"] = ("paper", "B83A32"), ["FileTrolley/AccentFolderYellow"] = ("paper", "E3C12F"), ["FileTrolley/AccentFolderGreen"] = ("paper", "3E8E4E"),
            ["FileTrolley/AccentFolderBlue"] = ("paper", "2F63A8"), ["FileTrolley/AccentFolderOrange"] = ("paper", "E07A2A"), ["FileTrolley/AccentFolderPurple"] = ("paper", "6E4A9A"),
            ["FileTrolley/AccentFolderWhite"] = ("paper", "ECECE6"),
            // the records archive (hospital_archive_desks.py)
            ["FilmRack/Body"] = ("powdercoat", "8C9196"), ["FilmRack/AccentKick"] = ("plastic_rough", "303236"), ["FilmRack/AccentLabel"] = ("paper", "EDEBE3"),
            ["FilmRack/AccentEnvelope"] = ("paper", "D9C08E"), ["FilmRack/AccentEnvelopeBrown"] = ("cardboard", "A57C52"),
            ["MicroficheDesk/Body"] = ("powdercoat", "8C9196"), ["MicroficheDesk/TrimTop"] = ("laminate", "C9C6BE"), ["MicroficheDesk/AccentPedestal"] = ("powdercoat", "9AA0A4"), ["MicroficheDesk/BodyDrawer"] = ("powdercoat", "9AA0A4"),
            ["MicroficheDesk/AccentKick"] = ("plastic_rough", "303236"), ["MicroficheDesk/AccentHandle"] = ("steel", "B6BABC"), ["MicroficheDesk/AccentFoot"] = ("rubber", "2A2A2D"),
            ["MicroficheDesk/AccentReader"] = ("plastic", "E2D9C2"), ["MicroficheDesk/AccentHood"] = ("plastic_rough", "2E3033"), ["MicroficheDesk/AccentScreen"] = ("gloss", "1B1D20"),
            ["MicroficheDesk/AccentLens"] = ("plastic", "1E1F21"), ["MicroficheDesk/AccentTray"] = ("steel", "A9AEB2"), ["MicroficheDesk/AccentGlass"] = ("gloss", "9FB3B5"),
            ["MicroficheDesk/AccentKnob"] = ("plastic", "2A2B2E"), ["MicroficheDesk/AccentCable"] = ("rubber", "1F2022"), ["MicroficheDesk/AccentGrommet"] = ("plastic_rough", "2C2D30"),
            ["MicroficheDesk/AccentIndexBox"] = ("powdercoat", "8E9497"), ["MicroficheDesk/AccentFiche"] = ("paper", "EEEAE0"), ["MicroficheDesk/AccentFicheTab"] = ("plastic", "3F6FB0"),
            ["MicroficheDesk/AccentLabel"] = ("paper", "EDEBE3"),
            ["SortingTable/Body"] = ("powdercoat", "8C9196"), ["SortingTable/TrimTop"] = ("laminate", "D8D3C6"), ["SortingTable/AccentFoot"] = ("rubber", "2A2A2D"),
            ["SortingTable/AccentBox"] = ("cardboard", "A9875A"), ["SortingTable/AccentLabel"] = ("paper", "EDEBE3"), ["SortingTable/AccentBoxFile"] = ("plastic", "2F3A4F"),
            ["SortingTable/AccentPaper"] = ("paper", "F0EEE8"), ["SortingTable/AccentFolder"] = ("paper", "D6BC88"), ["SortingTable/AccentFolderRed"] = ("paper", "B5453A"),
            ["SortingTable/AccentFolderBlue"] = ("paper", "3F6A9E"), ["SortingTable/AccentFolderGreen"] = ("paper", "4E8A5A"),
            // the records archive (hospital_archive_store.py)
            ["CompactShelving/Body"] = ("powdercoat", "C9CBC8"), ["CompactShelving/AccentPanel"] = ("powdercoat", "D2C7B0"), ["CompactShelving/AccentBumper"] = ("rubber", "2E2E30"),
            ["CompactShelving/AccentBase"] = ("powdercoat", "4A4D50"), ["CompactShelving/AccentRail"] = ("steel", "8E9296"), ["CompactShelving/AccentWheel"] = ("steel", "D8DADC"),
            ["CompactShelving/AccentKnob"] = ("plastic", "2A2A2D"), ["CompactShelving/AccentHolder"] = ("steel", "B6BABC"), ["CompactShelving/AccentCard"] = ("paper", "EEEBE2"),
            ["CompactShelving/AccentBox"] = ("cardboard", "A88158"), ["CompactShelving/AccentBoxGrey"] = ("cardboard", "8E8C86"), ["CompactShelving/AccentBoxWhite"] = ("cardboard", "E2DFD6"),
            ["CompactShelving/AccentBoxLid"] = ("cardboard", "9A754E"), ["CompactShelving/AccentBoxFile"] = ("cardboard", "3C3F45"), ["CompactShelving/AccentBoxFileBlue"] = ("cardboard", "3F5A7E"),
            ["CompactShelving/AccentLabel"] = ("paper", "EEEBE2"), ["CompactShelving/AccentFolder"] = ("paper", "D9C08A"), ["CompactShelving/AccentTape"] = ("fabric", "B5474A"),
            ["ArchiveShelf/Body"] = ("powdercoat", "8F9398"), ["ArchiveShelf/AccentFoot"] = ("plastic_rough", "2F3033"), ["ArchiveShelf/AccentBox"] = ("cardboard", "A88158"),
            ["ArchiveShelf/AccentBoxDark"] = ("cardboard", "85613F"), ["ArchiveShelf/AccentBoxWhite"] = ("cardboard", "E0DDD3"), ["ArchiveShelf/AccentHole"] = ("plastic_rough", "2B2622"),
            ["ArchiveShelf/AccentLabel"] = ("paper", "EEEBE2"), ["ArchiveShelf/AccentFolder"] = ("paper", "D9C08A"), ["ArchiveShelf/AccentTape"] = ("fabric", "B5474A"),
            // the dental clinic (hospital_dental_chair/cabinets/reception.py)
            ["DentalChair/Body"] = ("gloss", "F2F3F1"), ["DentalChair/AccentUpholstery"] = ("leather", "5FB8AC"), ["DentalChair/AccentBase"] = ("steel", "B8BCBE"),
            ["DentalChair/AccentSteel"] = ("steel", "C4C8CA"), ["DentalChair/AccentJoint"] = ("plastic", "B9BEC2"), ["DentalChair/AccentCeramic"] = ("ceramic", "F4F4F0"),
            ["DentalChair/AccentGlass"] = ("gloss", "E6ECEE"), ["DentalChair/AccentHose"] = ("rubber", "3A3D40"), ["DentalChair/AccentHolder"] = ("plastic_rough", "5A6066"),
            ["DentalChair/AccentRubber"] = ("rubber", "2A2A2D"),
            ["OperatorStool/AccentUpholstery"] = ("leather", "5FB8AC"), ["OperatorStool/Body"] = ("plastic", "303236"), ["OperatorStool/AccentBase"] = ("steel", "C8CCCE"),
            ["OperatorStool/AccentCastor"] = ("plastic_rough", "2A2A2D"), ["OperatorStool/AccentSteel"] = ("steel", "C4C8CA"), ["OperatorStool/AccentShroud"] = ("plastic", "232427"),
            ["XrayArm/Body"] = ("gloss", "F0F1EF"), ["XrayArm/AccentJoint"] = ("plastic", "B9BEC2"), ["XrayArm/AccentHead"] = ("gloss", "E8E4D8"),
            ["XrayArm/AccentCone"] = ("plastic", "DCDDD8"), ["XrayArm/AccentRubber"] = ("rubber", "2A2A2D"), ["XrayArm/AccentScreen"] = ("gloss", "1B1D20"),
            ["DentalCounter/Body"] = ("gloss", "F2F3F3"), ["DentalCounter/TrimTop"] = ("plastic", "F4F4F1"), ["DentalCounter/AccentKick"] = ("plastic_rough", "C9CDD0"),
            ["DentalCounter/AccentHandle"] = ("steel", "B6BABC"), ["DentalCounter/AccentSink"] = ("steel", "B9BDBF"), ["DentalCounter/TrimTap"] = ("steel", "D4D7D9"),
            ["DentalCounter/AccentPanel"] = ("gloss", "CFE5DF"), ["DentalCounter/AccentFrame"] = ("steel", "C2C6C8"), ["DentalCounter/BodyDoor10"] = ("steel", "C2C6C8"), ["DentalCounter/BodyDoor11"] = ("steel", "C2C6C8"), // (the glazed wall doors: their frames)
            ["DentalCounter/AccentGlass"] = ("gloss", "E6ECEC"),
            ["DentalCounter/AccentBox"] = ("cardboard", "E8E4DA"), ["DentalCounter/AccentAutoclave"] = ("plastic", "F0F1F0"), ["DentalCounter/AccentAutoclaveFace"] = ("plastic", "D9DDE0"),
            ["DentalCounter/AccentSteel"] = ("steel", "BFC3C5"), ["DentalCounter/AccentDisplay"] = ("ceramic", "1B1D20"), ["DentalCounter/AccentFoot"] = ("rubber", "2A2A2D"),
            ["DentalCounter/AccentRack"] = ("steel", "B6BABC"), ["DentalCounter/AccentGloves"] = ("cardboard", "4F86C6"), ["DentalCounter/AccentGlovesViolet"] = ("cardboard", "8A6FB8"),
            ["DentalCounter/AccentGlovesWhite"] = ("cardboard", "E9EAEA"), ["DentalCounter/AccentGlove"] = ("rubber", "7FA6D9"), ["DentalCounter/AccentDispenser"] = ("plastic", "ECEDEC"),
            ["DentalCounter/AccentPaper"] = ("paper", "EEEBE2"),
            ["DentalCart/Body"] = ("plastic", "F2F3F3"), ["DentalCart/AccentFront"] = ("gloss", "DDE2E5"), ["DentalCart/BodyDrawer"] = ("gloss", "DDE2E5"), ["DentalCart/TrimTop"] = ("plastic", "F4F4F1"),
            ["DentalCart/AccentBase"] = ("plastic_rough", "4A4E53"), ["DentalCart/AccentCastor"] = ("rubber", "2A2A2D"), ["DentalCart/AccentHandle"] = ("steel", "B6BABC"),
            ["DentalCart/AccentRail"] = ("steel", "C4C8CA"), ["DentalCart/AccentTray"] = ("steel", "C9CDCF"), ["DentalCart/AccentInstrument"] = ("steel", "D2D5D7"),
            ["DentalCart/AccentCotton"] = ("fabric", "F3F1EA"), ["DentalCart/AccentBurBlock"] = ("steel", "3F7FC0"), ["DentalCart/AccentBur"] = ("steel", "D6D9DB"),
            ["DentalPartition/Body"] = ("laminate", "F1F2F2"), ["DentalPartition/AccentFrame"] = ("steel", "C2C6C8"), ["DentalPartition/AccentGlass"] = ("gloss", "E6ECEC"),
            ["DentalPartition/AccentKick"] = ("powdercoat", "4A4E53"),
            // (the aquarium's glass and water: see-through, AssetBuilder.Rooms.TankGlass)
            ["DentalReception/Body"] = ("wood", "C9A57A"), ["DentalReception/TrimTop"] = ("gloss", "F2F1EC"), ["DentalReception/AccentStrip"] = ("gloss", "7FD1C0"),
            ["DentalReception/AccentKick"] = ("plastic_rough", "303236"), ["DentalReception/AccentLining"] = ("laminate", "EDEDEA"), ["DentalReception/AccentWorktop"] = ("laminate", "D9DADB"),
            ["DentalReception/AccentPedestal"] = ("laminate", "F0F0EE"), ["DentalReception/BodyDrawer"] = ("laminate", "F0F0EE"), ["DentalReception/AccentHandle"] = ("steel", "B6BABC"), ["DentalReception/AccentMonitor"] = ("plastic", "2A2C30"),
            ["DentalReception/AccentPhone"] = ("plastic", "2E3034"), ["DentalReception/AccentBottle"] = ("plastic", "E9EEF0"), ["DentalReception/AccentPump"] = ("plastic", "3A3D42"),
            ["DentalReception/AccentAcrylic"] = ("gloss", "D8E4E6"), ["DentalReception/AccentLeaflet"] = ("paper", "A8DCD2"),
            ["KidsCorner/Body"] = ("wood", "D2B48C"), ["KidsCorner/TrimTop"] = ("laminate", "F2F2EE"), ["KidsCorner/AccentCrate"] = ("wood", "DABF8C"),
            ["KidsCorner/AccentMat"] = ("plastic_rough", "E25B4A"), ["KidsCorner/AccentMatBlue"] = ("plastic_rough", "4A8FD8"), ["KidsCorner/AccentMatGreen"] = ("plastic_rough", "6CBF5A"),
            ["KidsCorner/AccentMatYellow"] = ("plastic_rough", "F2C94C"), ["KidsCorner/AccentPlasticRed"] = ("plastic", "D93A32"), ["KidsCorner/AccentPlasticBlue"] = ("plastic", "2F6FC9"),
            ["KidsCorner/AccentPlasticYellow"] = ("plastic", "F2C230"), ["KidsCorner/AccentPlasticGreen"] = ("plastic", "4DAE4F"),
            ["OralCareDisplay/Body"] = ("laminate", "F2F2F0"), ["OralCareDisplay/AccentBack"] = ("laminate", "CDEBE4"), ["OralCareDisplay/AccentKick"] = ("plastic_rough", "303236"),
            ["OralCareDisplay/AccentLip"] = ("gloss", "DDE8EA"), ["OralCareDisplay/AccentPictogram"] = ("gloss", "4FBFAE"), ["OralCareDisplay/AccentCap"] = ("plastic", "F4F4F4"),
            ["OralCareDisplay/AccentPackRed"] = ("cardboard", "D8403A"), ["OralCareDisplay/AccentPackBlue"] = ("cardboard", "2F6DB5"), ["OralCareDisplay/AccentPackWhite"] = ("cardboard", "ECEEF0"),
            ["OralCareDisplay/AccentPackGreen"] = ("plastic", "5DBE9A"),
            ["Aquarium/Body"] = ("laminate", "3B3E42"), ["Aquarium/AccentKick"] = ("plastic_rough", "202124"), ["Aquarium/AccentGap"] = ("plastic_rough", "141516"),
            ["Aquarium/AccentRim"] = ("plastic", "1E1F21"), ["Aquarium/AccentBackdrop"] = ("plastic", "1C2E4A"), ["Aquarium/AccentGravel"] = ("plastic_rough", "C8B89A"),
            ["Aquarium/AccentRock"] = ("plastic_rough", "7C7A74"), ["Aquarium/AccentWood"] = ("wood", "7A5A3C"), ["Aquarium/AccentPlant"] = ("plastic", "4C8F3A"),
            ["Aquarium/AccentPlantRed"] = ("plastic", "A0453A"), ["Aquarium/AccentFish"] = ("plastic", "E8732A"), ["Aquarium/AccentFishBlue"] = ("plastic", "3A8FD9"),
            ["Aquarium/AccentHood"] = ("plastic", "26282B"), ["Aquarium/AccentLight"] = ("plastic", "F2F4F2"),
            // the eye clinic (hospital_eye_*.py): its screens (the chart's face) keep the prefab's screen material
            ["VisionChart/Body"] = ("plastic", "F2F3F4"), ["VisionChart/AccentLetters"] = ("plastic", "151617"), ["VisionChart/AccentRed"] = ("plastic", "C8262A"),
            ["VisionChart/AccentGreen"] = ("plastic", "2E9E4A"), ["VisionChart/AccentSensor"] = ("gloss", "1B1D20"), ["VisionChart/AccentRemote"] = ("plastic_rough", "3A3D42"),
            ["EyeExamUnit/Body"] = ("plastic", "E6E9EC"), ["EyeExamUnit/AccentUpholstery"] = ("leather", "1F2D4E"), ["EyeExamUnit/AccentBase"] = ("powdercoat", "C3C8CD"),
            ["EyeExamUnit/AccentSteel"] = ("steel", "B6BABC"), ["EyeExamUnit/AccentJoint"] = ("plastic", "3A3D42"), ["EyeExamUnit/AccentInstrument"] = ("plastic", "26282C"),
            ["EyeExamUnit/AccentDial"] = ("plastic_rough", "8A8F95"), ["EyeExamUnit/AccentLens"] = ("gloss", "1B1D20"), ["EyeExamUnit/AccentRubber"] = ("rubber", "2A2A2D"),
            ["EyeExamUnit/TrimTop"] = ("laminate", "F2F2F0"),
            ["EyeInstrumentTable/Body"] = ("powdercoat", "D9DDE0"), ["EyeInstrumentTable/TrimTop"] = ("laminate", "F2F2F0"), ["EyeInstrumentTable/AccentBase"] = ("steel", "A8ADB2"),
            ["EyeInstrumentTable/AccentDevice"] = ("plastic", "D5D9DD"), ["EyeInstrumentTable/AccentInstrument"] = ("plastic", "26282C"), ["EyeInstrumentTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["EyeInstrumentTable/AccentLens"] = ("gloss", "1B1D20"), ["EyeInstrumentTable/AccentSteel"] = ("steel", "B6BABC"), ["EyeInstrumentTable/AccentRubber"] = ("rubber", "2A2A2D"),
            ["EyeInstrumentTable/AccentUpholstery"] = ("leather", "1F2D4E"),
            ["FrameDisplayWall/AccentLens"] = ("gloss", "D8E2E6"), ["FrameDisplayWall/AccentFrameBlack"] = ("gloss", "202022"), ["FrameDisplayWall/AccentFrameTortoise"] = ("gloss", "5A3A22"),
            ["FrameDisplayWall/AccentFrameGold"] = ("steel", "C9A65C"), ["FrameDisplayWall/AccentFrameSteel"] = ("steel", "A8ADB2"), ["FrameDisplayWall/AccentFrameRed"] = ("gloss", "9E2A2B"),
            ["FrameDisplayWall/AccentFrameBlue"] = ("gloss", "2B4A86"), ["FrameDisplayWall/AccentFrameClear"] = ("gloss", "C9CDD0"), ["FrameDisplayWall/AccentSteel"] = ("steel", "B8BCBF"),
            ["FrameDisplayWall/AccentBack"] = ("laminate", "EEEEEB"), ["FrameDisplayWall/AccentKick"] = ("powdercoat", "1F2C4A"), ["FrameDisplayWall/Body"] = ("wood", "D9C6A5"),
            ["FrameDisplayWall/TrimTop"] = ("wood", "DCC9A8"), ["FrameDisplayWall/AccentPanel"] = ("laminate", "F0F0EE"), ["FrameDisplayWall/AccentGap"] = ("plastic_rough", "2A2C30"),
            ["FrameDisplayWall/AccentLight"] = ("plastic", "F4F6F8"),
            ["FrameDisplayTower/AccentLens"] = ("gloss", "D8E2E6"), ["FrameDisplayTower/AccentFrameBlack"] = ("gloss", "202022"), ["FrameDisplayTower/AccentFrameTortoise"] = ("gloss", "5A3A22"),
            ["FrameDisplayTower/AccentFrameGold"] = ("steel", "C9A65C"), ["FrameDisplayTower/AccentFrameSteel"] = ("steel", "A8ADB2"), ["FrameDisplayTower/AccentFrameRed"] = ("gloss", "9E2A2B"),
            ["FrameDisplayTower/AccentFrameBlue"] = ("gloss", "2B4A86"), ["FrameDisplayTower/AccentFrameClear"] = ("gloss", "C9CDD0"), ["FrameDisplayTower/AccentSteel"] = ("steel", "B8BCBF"),
            ["FrameDisplayTower/AccentBack"] = ("laminate", "EEEEEB"), ["FrameDisplayTower/AccentKick"] = ("powdercoat", "1F2C4A"), ["FrameDisplayTower/Body"] = ("wood", "D9C6A5"),
            ["FrameDisplayTower/AccentMirror"] = ("steel", "D0D6D9"),
            ["OpticalReception/AccentMirror"] = ("gloss", "BFC6CC"), ["OpticalReception/AccentMirrorFrame"] = ("powdercoat", "26272A"), ["OpticalReception/AccentSteel"] = ("steel", "A9ADB0"),
            ["OpticalReception/AccentVelvet"] = ("fabric", "1E2846"), ["OpticalReception/AccentFrames"] = ("gloss", "1C1C1E"), ["OpticalReception/AccentFramesTortoise"] = ("gloss", "6B4428"),
            ["OpticalReception/AccentFramesMetal"] = ("steel", "C9A85C"), ["OpticalReception/AccentLens"] = ("gloss", "D8E0E4"), ["OpticalReception/Body"] = ("wood", "D9C7A6"),
            ["OpticalReception/TrimTop"] = ("laminate", "EEEEEA"), ["OpticalReception/AccentWorktop"] = ("laminate", "D3D6D8"), ["OpticalReception/AccentCarcass"] = ("laminate", "E6E8E8"), ["OpticalReception/BodyDrawer"] = ("laminate", "E6E8E8"),
            ["OpticalReception/AccentPlinth"] = ("powdercoat", "1F2A44"), ["OpticalReception/AccentHandle"] = ("steel", "B6BABC"), ["OpticalReception/AccentMonitor"] = ("plastic", "2A2B2E"),
            ["OpticalReception/Eye"] = ("gloss", "1B1D20"), ["OpticalReception/AccentTerminal"] = ("plastic_rough", "333539"),
            ["FittingTable/AccentMirror"] = ("gloss", "BFC6CC"), ["FittingTable/AccentMirrorFrame"] = ("powdercoat", "26272A"), ["FittingTable/AccentSteel"] = ("steel", "A9ADB0"),
            // the dental and eye clinics' own rooms (hospital_dental_lab, _dental_imaging, _eye_lab, _eye_diagnostics, _day_surgery.py)
            ["DentalLabBench/Body"] = ("laminate", "EDEDEA"), ["DentalLabBench/TrimTop"] = ("laminate", "C8CCCE"), ["DentalLabBench/AccentKick"] = ("plastic_rough", "303236"), ["DentalLabBench/AccentHandle"] = ("steel", "B6BABC"), ["DentalLabBench/AccentGrate"] = ("plastic_rough", "2A2C30"), ["DentalLabBench/AccentSteel"] = ("steel", "B6BABC"),
            ["DentalLabBench/AccentJoint"] = ("plastic", "2A2C30"), ["DentalLabBench/AccentGlass"] = ("gloss", "DCE6E8"), ["DentalLabBench/AccentLamp"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentDisplay"] = ("plastic", "2A2C30"), ["DentalLabBench/AccentDevice"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentKnob"] = ("rubber", "2A2C30"),
            ["DentalLabBench/AccentCable"] = ("rubber", "3A3C40"), ["DentalLabBench/AccentTray"] = ("plastic", "C8CCCE"), ["DentalLabBench/AccentPlaster"] = ("plastic_rough", "EFE6C8"), ["DentalLabBench/AccentJar"] = ("plastic", "F2F2EE"), ["DentalLabBench/AccentLid"] = ("plastic", "4A9C94"),
            ["PlasterUnit/Body"] = ("laminate", "EDEDEA"), ["PlasterUnit/TrimTop"] = ("laminate", "C8CCCE"), ["PlasterUnit/AccentKick"] = ("plastic_rough", "303236"), ["PlasterUnit/AccentHandle"] = ("steel", "B6BABC"), ["PlasterUnit/AccentSink"] = ("steel", "B6BABC"), ["PlasterUnit/TrimTap"] = ("steel", "C4C8CA"),
            ["PlasterUnit/AccentMachine"] = ("plastic", "8C9094"), ["PlasterUnit/AccentWheel"] = ("plastic_rough", "4A4C50"), ["PlasterUnit/AccentSteel"] = ("steel", "B6BABC"), ["PlasterUnit/AccentGlass"] = ("gloss", "DCE6E8"), ["PlasterUnit/AccentKnob"] = ("rubber", "2A2C30"), ["PlasterUnit/AccentCable"] = ("rubber", "3A3C40"),
            ["PlasterUnit/AccentVibrator"] = ("plastic", "F2F2EE"), ["PlasterUnit/AccentRubber"] = ("rubber", "2A2C30"), ["PlasterUnit/AccentBowl"] = ("rubber", "4FA89A"), ["PlasterUnit/AccentSack"] = ("paper", "D8CBA8"), ["PlasterUnit/AccentTub"] = ("plastic", "EDEDEA"), ["PlasterUnit/AccentLid"] = ("plastic", "3D6FA8"),
            ["MillingUnit/Body"] = ("plastic", "EDEDEA"), ["MillingUnit/AccentKick"] = ("plastic_rough", "303236"), ["MillingUnit/AccentSeam"] = ("plastic_rough", "2A2C30"), ["MillingUnit/AccentBezel"] = ("plastic", "C8CCCE"), ["MillingUnit/AccentGlass"] = ("ceramic", "1B1D20"), ["MillingUnit/AccentScreen"] = ("gloss", "1B1D20"),
            ["MillingUnit/AccentButton"] = ("plastic", "2A2C30"),
            ["PanoramicXray/Body"] = ("plastic", "EDEDEA"), ["PanoramicXray/AccentBase"] = ("plastic_rough", "C8CCCE"), ["PanoramicXray/AccentJoint"] = ("plastic", "C8CCCE"), ["PanoramicXray/AccentHead"] = ("plastic", "2A2C30"), ["PanoramicXray/AccentSensor"] = ("plastic", "5A5E62"), ["PanoramicXray/AccentScreen"] = ("gloss", "1B1D20"),
            ["PanoramicXray/AccentMirror"] = ("gloss", "A8AEB2"), ["PanoramicXray/AccentSteel"] = ("steel", "B6BABC"), ["PanoramicXray/AccentRubber"] = ("rubber", "2A2A2D"),
            ["CbctScanner/Body"] = ("plastic", "EDEDEA"), ["CbctScanner/AccentBase"] = ("plastic_rough", "C8CCCE"), ["CbctScanner/AccentJoint"] = ("plastic", "C8CCCE"), ["CbctScanner/AccentHead"] = ("plastic", "2A2C30"), ["CbctScanner/AccentSensor"] = ("plastic", "5A5E62"), ["CbctScanner/AccentScreen"] = ("gloss", "1B1D20"),
            ["CbctScanner/AccentUpholstery"] = ("leather", "3E8C86"), ["CbctScanner/AccentSteel"] = ("steel", "B6BABC"), ["CbctScanner/AccentRubber"] = ("rubber", "2A2A2D"),
            ["GlazingBench/Body"] = ("laminate", "F2F2EE"), ["GlazingBench/TrimTop"] = ("laminate", "C8CCCE"), ["GlazingBench/AccentKick"] = ("plastic_rough", "303236"), ["GlazingBench/AccentHandle"] = ("steel", "B6BABC"), ["GlazingBench/AccentDevice"] = ("plastic", "EDEDEA"), ["GlazingBench/AccentDeviceGrey"] = ("plastic", "C8CCCE"),
            ["GlazingBench/AccentBlack"] = ("plastic", "2A2C30"), ["GlazingBench/AccentScreen"] = ("ceramic", "1B1D20"), ["GlazingBench/AccentHeater"] = ("plastic", "F2F2EE"), ["GlazingBench/AccentGrille"] = ("powdercoat", "2A2C30"), ["GlazingBench/AccentTrayBlue"] = ("plastic", "2F5FA8"), ["GlazingBench/AccentTrayRed"] = ("plastic", "B8363A"),
            ["GlazingBench/AccentTrayGrey"] = ("plastic", "9A9EA2"), ["GlazingBench/AccentLabel"] = ("paper", "F2F0E8"), ["GlazingBench/AccentLens"] = ("gloss", "D8E4E8"), ["GlazingBench/AccentFrameBlack"] = ("gloss", "26262A"), ["GlazingBench/AccentFrameTortoise"] = ("gloss", "6E4A2E"), ["GlazingBench/AccentToolTray"] = ("plastic_rough", "7C8086"),
            ["GlazingBench/AccentGripRed"] = ("rubber", "B8363A"), ["GlazingBench/AccentGripBlue"] = ("rubber", "2F5FA8"), ["GlazingBench/AccentSteel"] = ("steel", "B6BABC"),
            ["LensEdger/Body"] = ("laminate", "F2F2EE"), ["LensEdger/TrimTop"] = ("laminate", "C8CCCE"), ["LensEdger/AccentKick"] = ("plastic_rough", "303236"), ["LensEdger/AccentHandle"] = ("steel", "B6BABC"), ["LensEdger/AccentMachine"] = ("plastic", "C8CCCE"), ["LensEdger/AccentLid"] = ("plastic", "EDEDEA"),
            ["LensEdger/AccentGlass"] = ("ceramic", "1B1D20"), ["LensEdger/AccentBlack"] = ("plastic", "2A2C30"), ["LensEdger/AccentScreen"] = ("ceramic", "1B1D20"), ["LensEdger/AccentHose"] = ("rubber", "8A8E92"), ["LensEdger/AccentHoseDrain"] = ("rubber", "2A2A2D"), ["LensEdger/AccentRubber"] = ("rubber", "2A2A2D"),
            ["LensTrayRack/Body"] = ("powdercoat", "EEEEEA"), ["LensTrayRack/AccentKick"] = ("powdercoat", "303236"), ["LensTrayRack/AccentRunner"] = ("steel", "B6BABC"), ["LensTrayRack/AccentTrayBlue"] = ("plastic", "2F5FA8"), ["LensTrayRack/AccentTrayRed"] = ("plastic", "B8363A"), ["LensTrayRack/AccentTrayGrey"] = ("plastic", "9A9EA2"),
            ["LensTrayRack/AccentTrayYellow"] = ("plastic", "D8B030"), ["LensTrayRack/AccentLabel"] = ("paper", "F2F0E8"), ["LensTrayRack/AccentLens"] = ("gloss", "D8E4E8"), ["LensTrayRack/AccentFrameBlack"] = ("gloss", "26262A"), ["LensTrayRack/AccentFrameTortoise"] = ("gloss", "6E4A2E"), ["LensTrayRack/AccentEnvelope"] = ("paper", "F4F2EC"),
            ["OctTable/Body"] = ("plastic", "EFEFEB"), ["OctTable/TrimTop"] = ("laminate", "F2F2EE"), ["OctTable/AccentBase"] = ("powdercoat", "C8CCCE"), ["OctTable/AccentDevice"] = ("plastic", "C8CCCE"), ["OctTable/AccentInstrument"] = ("plastic", "2A2C30"), ["OctTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["OctTable/AccentLens"] = ("gloss", "1B1D20"), ["OctTable/AccentScreen"] = ("gloss", "16181B"), ["OctTable/AccentSteel"] = ("steel", "B6BABC"), ["OctTable/AccentRubber"] = ("rubber", "2A2A2D"), ["OctTable/AccentCamera"] = ("plastic_rough", "232528"), ["OctTable/AccentDial"] = ("plastic", "C8CCCE"),
            ["FundusTable/Body"] = ("plastic", "EFEFEB"), ["FundusTable/TrimTop"] = ("laminate", "F2F2EE"), ["FundusTable/AccentBase"] = ("powdercoat", "C8CCCE"), ["FundusTable/AccentDevice"] = ("plastic", "C8CCCE"), ["FundusTable/AccentInstrument"] = ("plastic", "2A2C30"), ["FundusTable/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["FundusTable/AccentLens"] = ("gloss", "1B1D20"), ["FundusTable/AccentScreen"] = ("gloss", "16181B"), ["FundusTable/AccentSteel"] = ("steel", "B6BABC"), ["FundusTable/AccentRubber"] = ("rubber", "2A2A2D"), ["FundusTable/AccentHousing"] = ("plastic", "44474D"), ["FundusTable/AccentCamera"] = ("plastic_rough", "232528"),
            ["FundusTable/AccentDial"] = ("plastic", "C8CCCE"),
            ["VisualFieldAnalyzer/Body"] = ("plastic", "EFEFEB"), ["VisualFieldAnalyzer/TrimTop"] = ("laminate", "F2F2EE"), ["VisualFieldAnalyzer/AccentBase"] = ("powdercoat", "C8CCCE"), ["VisualFieldAnalyzer/AccentDevice"] = ("plastic", "C8CCCE"), ["VisualFieldAnalyzer/AccentInstrument"] = ("plastic", "2A2C30"), ["VisualFieldAnalyzer/AccentJoint"] = ("plastic_rough", "3A3D42"),
            ["VisualFieldAnalyzer/AccentLens"] = ("gloss", "1B1D20"), ["VisualFieldAnalyzer/AccentScreen"] = ("gloss", "16181B"), ["VisualFieldAnalyzer/AccentSteel"] = ("steel", "B6BABC"), ["VisualFieldAnalyzer/AccentRubber"] = ("rubber", "2A2A2D"), ["VisualFieldAnalyzer/AccentCamera"] = ("plastic_rough", "232528"), ["VisualFieldAnalyzer/AccentDial"] = ("plastic", "C8CCCE"),
            ["OphthalmicMicroscope/Body"] = ("plastic", "EDEDEA"), ["OphthalmicMicroscope/AccentBase"] = ("plastic_rough", "2A2C30"), ["OphthalmicMicroscope/AccentJoint"] = ("plastic", "C8CCCE"), ["OphthalmicMicroscope/AccentOptics"] = ("plastic", "2A2C30"), ["OphthalmicMicroscope/AccentLens"] = ("ceramic", "1B1D20"), ["OphthalmicMicroscope/AccentRubber"] = ("rubber", "2A2A2D"),
            ["OphthalmicMicroscope/AccentCastor"] = ("rubber", "303236"), ["OphthalmicMicroscope/AccentScreen"] = ("ceramic", "1B1D20"), ["OphthalmicMicroscope/AccentSteel"] = ("steel", "B6BABC"), ["OphthalmicMicroscope/AccentCable"] = ("plastic_rough", "8A8F94"),
            ["PhacoMachine/Body"] = ("plastic", "EDEDEA"), ["PhacoMachine/AccentBase"] = ("plastic", "C8CCCE"), ["PhacoMachine/AccentPanel"] = ("plastic", "2A2C30"), ["PhacoMachine/AccentCassette"] = ("plastic_rough", "D6DADC"), ["PhacoMachine/AccentScreen"] = ("ceramic", "1B1D20"), ["PhacoMachine/AccentJoint"] = ("plastic", "C8CCCE"),
            ["PhacoMachine/AccentSteel"] = ("steel", "B6BABC"), ["PhacoMachine/AccentBottle"] = ("gloss", "E4EAEC"), ["PhacoMachine/AccentLine"] = ("gloss", "D8DEE0"), ["PhacoMachine/AccentCastor"] = ("rubber", "303236"), ["PhacoMachine/AccentRubber"] = ("plastic_rough", "2A2C30"), ["PhacoMachine/AccentCable"] = ("rubber", "3A3C40"),
            ["RecoveryRecliner/Body"] = ("plastic", "EDEDEA"), ["RecoveryRecliner/AccentUpholstery"] = ("leather", "3F8C82"), ["RecoveryRecliner/AccentSteel"] = ("steel", "B6BABC"), ["RecoveryRecliner/AccentJoint"] = ("plastic", "C8CCCE"), ["RecoveryRecliner/AccentCastor"] = ("rubber", "303236"), ["RecoveryRecliner/AccentTray"] = ("plastic", "F2F2EE"),
            ["FittingTable/AccentVelvet"] = ("fabric", "1E2846"), ["FittingTable/AccentFrames"] = ("gloss", "1C1C1E"), ["FittingTable/AccentFramesTortoise"] = ("gloss", "6B4428"),
            ["FittingTable/AccentFramesMetal"] = ("steel", "C9A85C"), ["FittingTable/AccentLens"] = ("gloss", "D8E0E4"), ["FittingTable/Body"] = ("wood", "D9C7A6"),
            ["FittingTable/AccentUpholstery"] = ("fabric", "1F2A4A"), ["FittingTable/AccentGlide"] = ("rubber", "2A2A2D"), ["FittingTable/AccentHeater"] = ("plastic", "E4E6E6"),
            ["FittingTable/AccentGrille"] = ("plastic_rough", "232427"),
            ["TrialLensCabinet/Body"] = ("laminate", "EEF0F1"), ["TrialLensCabinet/TrimTop"] = ("laminate", "D9DDE0"), ["TrialLensCabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["TrialLensCabinet/AccentHandle"] = ("steel", "B6BABC"), ["TrialLensCabinet/AccentCase"] = ("steel", "BFC3C7"), ["TrialLensCabinet/AccentVelvet"] = ("fabric", "1F2A4A"),
            ["TrialLensCabinet/AccentRim"] = ("steel", "C2C5C8"), ["TrialLensCabinet/AccentRimRed"] = ("powdercoat", "B0282C"), ["TrialLensCabinet/AccentRimBlack"] = ("powdercoat", "232325"),
            ["TrialLensCabinet/AccentLens"] = ("gloss", "1B1D20"), ["TrialLensCabinet/AccentStrap"] = ("fabric", "141A2E"), ["TrialLensCabinet/AccentTrialFrame"] = ("plastic", "1E1F21"),
            ["KickStool/Body"] = ("plastic", "8A96A3"), ["KickStool/AccentBumper"] = ("rubber", "2A2A2D"), ["KickStool/AccentTread"] = ("rubber", "2E2F31"),
            // the intensive care's bed-side equipment (hospital_icu.py)
            ["IcuBed/Body"] = ("powdercoat", "D8DAD8"), ["IcuBed/AccentBase"] = ("plastic_rough", "9EA3A8"), ["IcuBed/AccentLift"] = ("steel", "A8ACAF"), ["IcuBed/AccentCastor"] = ("rubber", "2E3034"), ["IcuBed/AccentCap"] = ("plastic", "3C6EA8"), ["IcuBed/AccentBoard"] = ("plastic", "E6E7E3"), ["IcuBed/AccentRail"] = ("plastic", "E2E4E1"), ["IcuBed/AccentStripe"] = ("plastic", "2F64A8"), ["IcuBed/AccentBumper"] = ("rubber", "4A7FB8"), ["IcuBed/AccentPanel"] = ("plastic_rough", "3A3D42"), ["IcuBed/AccentMattress"] = ("fabric", "2F6590"), ["IcuBed/AccentSheet"] = ("fabric", "E4E6E4"), ["IcuBed/AccentBlanket"] = ("fabric", "A9BFD0"),
            ["IcuBoom/Body"] = ("powdercoat", "DADCDA"), ["IcuBoom/AccentJoint"] = ("plastic_rough", "8E949A"), ["IcuBoom/AccentMonitor"] = ("plastic", "D2D4D2"), ["IcuBoom/AccentBezel"] = ("plastic_rough", "2A2C30"), ["IcuBoom/AccentOutlet"] = ("plastic", "3E8A55"), ["IcuBoom/AccentSocket"] = ("plastic", "EAEAE6"), ["IcuBoom/TrimHandle"] = ("steel", "B6BABC"), ["IcuBoom/AccentShelf"] = ("plastic", "C8CACA"), ["IcuBoom/AccentCable"] = ("rubber", "2A2A2D"),
            ["Ventilator/Body"] = ("plastic", "E2E3E0"), ["Ventilator/AccentFront"] = ("plastic_rough", "8C9298"), ["Ventilator/AccentBase"] = ("plastic_rough", "3A3D42"), ["Ventilator/AccentCastor"] = ("rubber", "2E3034"), ["Ventilator/TrimPost"] = ("steel", "B6BABC"), ["Ventilator/AccentPort"] = ("plastic_rough", "4A4E54"), ["Ventilator/AccentKnob"] = ("plastic", "5A7FA8"), ["Ventilator/AccentBezel"] = ("plastic_rough", "2A2C30"), ["Ventilator/AccentHose"] = ("plastic", "C9D3DA"), ["Ventilator/TrimHandle"] = ("steel", "B6BABC"), ["Ventilator/AccentHumidifier"] = ("plastic", "B8C8D0"),
            ["InfusionPole/Body"] = ("steel", "B6BABC"), ["InfusionPole/AccentHub"] = ("plastic_rough", "3A3C40"), ["InfusionPole/AccentCastor"] = ("rubber", "2E2F33"), ["InfusionPole/AccentCollar"] = ("plastic_rough", "404348"), ["InfusionPole/AccentRack"] = ("plastic_rough", "4A4E54"), ["InfusionPole/AccentPumpFace"] = ("plastic_rough", "8A9096"), ["InfusionPole/AccentPump"] = ("plastic", "DADCD8"), ["InfusionPole/AccentKeys"] = ("plastic", "2F64A8"), ["InfusionPole/TrimSyringe"] = ("plastic", "E8ECEC"), ["InfusionPole/AccentLine"] = ("plastic", "D8DEE0"), ["InfusionPole/TrimBag"] = ("plastic", "D2DADE"), ["InfusionPole/AccentCable"] = ("rubber", "2A2A2D"),
            ["PatientRecliner/Body"] = ("leather", "7E8388"), ["PatientRecliner/AccentShell"] = ("plastic", "E6E7E4"), ["PatientRecliner/AccentArm"] = ("rubber", "2C2E32"), ["PatientRecliner/AccentFrame"] = ("plastic_rough", "3A3D42"), ["PatientRecliner/AccentCastor"] = ("rubber", "2E3034"), ["PatientRecliner/AccentCap"] = ("plastic", "2F64A8"),
            ["DrugDispenser/AccentScreen"] = ("ceramic", "1B1D20"), ["DrugDispenser/AccentBezel"] = ("plastic", "1E1F22"), ["DrugDispenser/AccentHatch"] = ("plastic", "C9CDD1"),
            ["DrugDispenser/AccentBand"] = ("gloss", "1F6FC4"), ["DrugDispenser/AccentKick"] = ("plastic_rough", "303236"),
            // the pharmacy's furniture (hospital_pharmacy.py): white laminate fronts, wood veneer, grey steel stock shelving; packs of paper board
            ["PharmacyCounter/Body"] = ("laminate", "EDEDEA"), ["PharmacyCounter/TrimTop"] = ("gloss", "F2F2EF"), ["PharmacyCounter/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyCounter/AccentStrip"] = ("plastic", "E8ECEE"), ["PharmacyCounter/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyCounter/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyCounter/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyCounter/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyCounter/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyCounter/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyCounter/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyCounter/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyCounterBow/Body"] = ("laminate", "EDEDEA"), ["PharmacyCounterBow/TrimTop"] = ("stone", "E6DDC6"), ["PharmacyCounterBow/AccentVeneer"] = ("wood", "7A5034"),
            ["PharmacyCounterBow/AccentKick"] = ("steel", "B6BABC"), ["PharmacyCounterBow/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyCounterBow/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyCounterBow/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyCounterBow/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyCounterBow/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyCounterBow/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyCounterBow/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyCounterBow/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyShelf/Body"] = ("laminate", "EDEDEA"), ["PharmacyShelf/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyShelf/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyShelf/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyShelf/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyShelf/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyShelf/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyShelf/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyShelf/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyShelf/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyShelf/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyShelfWood/Body"] = ("laminate", "EDEDEA"), ["PharmacyShelfWood/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyShelfWood/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyShelfWood/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyShelfWood/AccentVeneer"] = ("wood", "7A5034"), ["PharmacyShelfWood/BodyDoor"] = ("wood", "7A5034"), ["PharmacyShelfWood/TrimTop"] = ("laminate", "E4E0D6"),
            ["PharmacyShelfWood/AccentHandle"] = ("steel", "B6BABC"), ["PharmacyShelfWood/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyShelfWood/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyShelfWood/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyShelfWood/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyShelfWood/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyShelfWood/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyShelfWood/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyGondola/Body"] = ("laminate", "EDEDEA"), ["PharmacyGondola/AccentBack"] = ("laminate", "E2E2DE"), ["PharmacyGondola/AccentKick"] = ("plastic_rough", "303236"),
            ["PharmacyGondola/AccentBand"] = ("plastic", "2F6FB8"), ["PharmacyGondola/AccentLabel"] = ("plastic", "C4CCD3"), ["PharmacyGondola/AccentPackWhite"] = ("paper", "EEEEEA"),
            ["PharmacyGondola/AccentPackBlue"] = ("paper", "2F5FA8"), ["PharmacyGondola/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyGondola/AccentPackGreen"] = ("paper", "3E9A4A"),
            ["PharmacyGondola/AccentPackYellow"] = ("paper", "E8B82E"), ["PharmacyGondola/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyGondola/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacySteelShelf/Body"] = ("powdercoat", "8E9399"), ["PharmacySteelShelf/AccentFoot"] = ("rubber", "2A2A2D"), ["PharmacySteelShelf/TrimBrace"] = ("steel", "9EA3A8"),
            ["PharmacySteelShelf/AccentCardboard"] = ("cardboard", "B08A5A"), ["PharmacySteelShelf/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacySteelShelf/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacySteelShelf/AccentPackRed"] = ("paper", "C0282D"), ["PharmacySteelShelf/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacySteelShelf/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacySteelShelf/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacySteelShelf/AccentTub"] = ("plastic", "F0F0EC"),
            ["PharmacyTable/TrimTop"] = ("stone", "E4E2DC"), ["PharmacyTable/Body"] = ("powdercoat", "9A9FA5"), ["PharmacyTable/TrimLeg"] = ("powdercoat", "8E9399"),
            ["PharmacyTable/AccentFoot"] = ("rubber", "2A2A2D"), ["PharmacyTable/AccentKick"] = ("plastic_rough", "303236"), ["PharmacyTable/AccentHandle"] = ("steel", "B6BABC"),
            ["PharmacyTable/AccentCardboard"] = ("cardboard", "B08A5A"), ["PharmacyTable/AccentPackWhite"] = ("paper", "EEEEEA"), ["PharmacyTable/AccentPackBlue"] = ("paper", "2F5FA8"),
            ["PharmacyTable/AccentPackRed"] = ("paper", "C0282D"), ["PharmacyTable/AccentPackGreen"] = ("paper", "3E9A4A"), ["PharmacyTable/AccentPackYellow"] = ("paper", "E8B82E"),
            ["PharmacyTable/AccentBottle"] = ("gloss", "8A4A14"), ["PharmacyTable/AccentTub"] = ("plastic", "F0F0EC"),
            ["AutopsyTableCovered/Body"] = ("steel", "B6BABC"), ["AutopsyTableCovered/TrimPanel"] = ("steel", "A9ADB0"), ["AutopsyTableCovered/AccentHeadrest"] = ("rubber", "2A2A2D"),
            ["AutopsyTableCovered/AccentDrain"] = ("rubber", "1E1F22"), ["AutopsyTableCovered/TrimFaucet"] = ("steel", "D4D7D9"), ["AutopsyTableCovered/AccentHose"] = ("rubber", "2A2A2D"),
            ["AutopsyTableCovered/AccentGrip"] = ("plastic", "2E2F33"), ["AutopsyTableCovered/TrimPipe"] = ("plastic", "9EA3A8"), ["AutopsyTableCovered/AccentSheet"] = ("cloth", "D8D6D0"),
            ["BodyTrolleySheet/Body"] = ("steel", "B6BABC"), ["BodyTrolleySheet/TrimFrame"] = ("steel", "C8CBCD"), ["BodyTrolleySheet/AccentCastor"] = ("rubber", "3A3C40"),
            ["BodyTrolleySheet/AccentSheet"] = ("cloth", "D8D6D0"),
            ["BodyTrolleyEmpty/Body"] = ("steel", "B6BABC"), ["BodyTrolleyEmpty/TrimFrame"] = ("steel", "C8CBCD"), ["BodyTrolleyEmpty/AccentCastor"] = ("rubber", "3A3C40"),
            ["XrayViewer/Body"] = ("powdercoat", "E6E6E2"), ["XrayViewer/AccentFilm"] = ("gloss", "2A3540"), ["XrayViewer/TrimRibs"] = ("plastic", "D6DCE0"),
            ["XrayViewer/AccentClip"] = ("plastic", "2E2F33"),
            // the clinical lab (hospital_lab.py): white powder coat, steel, an epoxy worktop; glass as gloss (vials, bottles) or tinted
            // ceramic (a sash, a lid); racks of tubes with coloured caps — what reads from across the room
            ["BloodAnalyser/Body"] = ("powdercoat", "E4E2DC"), ["BloodAnalyser/AccentKick"] = ("plastic_rough", "2E3034"), ["BloodAnalyser/AccentGrip"] = ("plastic_rough", "3A3D42"),
            ["BloodAnalyser/AccentShelf"] = ("plastic", "B8BCC0"), ["BloodAnalyser/AccentRack"] = ("plastic", "7E8A96"), ["BloodAnalyser/AccentTube"] = ("gloss", "7A1F24"),
            ["BloodAnalyser/AccentLid"] = ("ceramic", "3A2F2A"), ["BloodAnalyser/AccentLidHandle"] = ("plastic", "4A4D52"), ["BloodAnalyser/AccentGrille"] = ("plastic_rough", "5A5E64"),
            ["BloodAnalyser/AccentIndicator"] = ("plastic", "3F8F4A"), ["BloodAnalyser/TrimArm"] = ("steel", "B6BABC"), ["BloodAnalyser/AccentScreen"] = ("plastic", "2A2C30"),
            ["BloodAnalyser/AccentCapPurple"] = ("plastic", "7B4FA8"), ["BloodAnalyser/AccentCapRed"] = ("plastic", "C0282D"), ["BloodAnalyser/AccentCapBlue"] = ("plastic", "4D9BD6"), ["BloodAnalyser/AccentCapGreen"] = ("plastic", "3E9A4A"), ["BloodAnalyser/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["ReagentShelf/Body"] = ("powdercoat", "E6E6E2"), ["ReagentShelf/AccentKick"] = ("plastic_rough", "303236"), ["ReagentShelf/AccentHandle"] = ("steel", "B6BABC"),
            ["ReagentShelf/AccentHazard"] = ("plastic", "F2C200"), ["ReagentShelf/TrimLock"] = ("steel", "B6BABC"), ["ReagentShelf/TrimFrame"] = ("steel", "C4C8CA"),
            ["ReagentShelf/AccentBack"] = ("powdercoat", "D4D6D8"), ["ReagentShelf/AccentRack"] = ("plastic", "ECECEA"), ["ReagentShelf/AccentVial"] = ("gloss", "DDE6EA"),
            ["ReagentShelf/AccentAmber"] = ("gloss", "8A4A14"), ["ReagentShelf/AccentGlass"] = ("gloss", "D8E2E6"), ["ReagentShelf/AccentPlastic"] = ("plastic_rough", "F0F0EC"),
            ["ReagentShelf/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["ReagentShelf/AccentCapPurple"] = ("plastic", "7B4FA8"), ["ReagentShelf/AccentCapRed"] = ("plastic", "C0282D"), ["ReagentShelf/AccentCapBlue"] = ("plastic", "4D9BD6"), ["ReagentShelf/AccentCapGreen"] = ("plastic", "3E9A4A"), ["ReagentShelf/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["LabIsland/Trim"] = ("ceramic", "A3A8AB"), ["LabIsland/AccentFrame"] = ("powdercoat", "C6CACC"), ["LabIsland/AccentFoot"] = ("rubber", "2A2A2D"),
            ["LabIsland/Body"] = ("laminate", "E6E6E2"), ["LabIsland/TrimPull"] = ("steel", "B6BABC"), ["LabIsland/AccentPanel"] = ("powdercoat", "9AA0A4"),
            ["LabIsland/AccentDuct"] = ("powdercoat", "C8CACC"), ["LabIsland/AccentDevice"] = ("plastic", "E0E0DC"), ["LabIsland/AccentDark"] = ("plastic", "3A3D42"),
            ["LabIsland/TrimCock"] = ("steel", "B6BABC"), ["LabIsland/AccentShelf"] = ("powdercoat", "DCDEDD"), ["LabIsland/AccentRack"] = ("plastic", "ECECEA"),
            ["LabIsland/AccentTube"] = ("gloss", "7A1F24"), ["LabIsland/AccentVial"] = ("gloss", "DDE6EA"), ["LabIsland/AccentAmber"] = ("gloss", "8A4A14"),
            ["LabIsland/AccentGlass"] = ("gloss", "D8E2E6"), ["LabIsland/AccentPlastic"] = ("plastic_rough", "F0F0EC"), ["LabIsland/AccentLiquid"] = ("gloss", "2F7FC0"),
            ["LabIsland/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["LabIsland/AccentCapPurple"] = ("plastic", "7B4FA8"), ["LabIsland/AccentCapRed"] = ("plastic", "C0282D"), ["LabIsland/AccentCapBlue"] = ("plastic", "4D9BD6"), ["LabIsland/AccentCapGreen"] = ("plastic", "3E9A4A"), ["LabIsland/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["BiosafetyCabinet/Body"] = ("powdercoat", "E8E8E4"), ["BiosafetyCabinet/AccentStand"] = ("powdercoat", "4A4D52"), ["BiosafetyCabinet/AccentFoot"] = ("rubber", "2A2A2D"),
            ["BiosafetyCabinet/TrimInterior"] = ("steel", "C4C8CA"), ["BiosafetyCabinet/TrimTray"] = ("steel", "C4C8CA"), ["BiosafetyCabinet/AccentGrille"] = ("steel", "8A8E92"),
            ["BiosafetyCabinet/AccentArmrest"] = ("rubber", "2E3034"), ["BiosafetyCabinet/AccentGlass"] = ("ceramic", "2A3236"), ["BiosafetyCabinet/TrimSash"] = ("steel", "B6BABC"),
            ["BiosafetyCabinet/AccentLamp"] = ("plastic", "F4F4EE"), ["BiosafetyCabinet/AccentPanel"] = ("plastic", "2E3034"), ["BiosafetyCabinet/AccentIndicator"] = ("plastic", "3F8F4A"),
            ["BiosafetyCabinet/TrimCollar"] = ("steel", "B6BABC"), ["BiosafetyCabinet/AccentRack"] = ("plastic", "ECECEA"), ["BiosafetyCabinet/AccentTube"] = ("gloss", "7A1F24"),
            ["BiosafetyCabinet/AccentPlastic"] = ("plastic_rough", "F0F0EC"),
            ["BiosafetyCabinet/AccentCapPurple"] = ("plastic", "7B4FA8"), ["BiosafetyCabinet/AccentCapRed"] = ("plastic", "C0282D"), ["BiosafetyCabinet/AccentCapBlue"] = ("plastic", "4D9BD6"), ["BiosafetyCabinet/AccentCapGreen"] = ("plastic", "3E9A4A"), ["BiosafetyCabinet/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["LabFreezer/Body"] = ("powdercoat", "E8E8E4"), ["LabFreezer/AccentPanel"] = ("plastic", "2E3034"), ["LabFreezer/AccentIndicator"] = ("plastic", "C0282D"),
            ["LabFreezer/TrimLock"] = ("steel", "B6BABC"), ["LabFreezer/AccentKick"] = ("plastic_rough", "303236"), ["LabFreezer/AccentGrille"] = ("plastic_rough", "3A3D42"),
            ["LabFreezer/AccentCastor"] = ("rubber", "2A2A2D"), ["LabFreezer/TrimCastor"] = ("steel", "B6BABC"), ["LabFreezer/TrimHinge"] = ("steel", "B6BABC"),
            ["LabFreezer/TrimPort"] = ("steel", "B6BABC"), ["LabFreezer/TrimShelf"] = ("steel", "C4C8CA"), ["LabFreezer/AccentBox"] = ("plastic_rough", "E8E4DA"),
            ["LabFreezer/AccentHandle"] = ("plastic", "3A3D42"), ["LabFreezer/AccentGasket"] = ("rubber", "1E1E20"),
            ["LabFreezer/AccentCapPurple"] = ("plastic", "7B4FA8"), ["LabFreezer/AccentCapRed"] = ("plastic", "C0282D"), ["LabFreezer/AccentCapBlue"] = ("plastic", "4D9BD6"), ["LabFreezer/AccentCapGreen"] = ("plastic", "3E9A4A"), ["LabFreezer/AccentCapYellow"] = ("plastic", "E8B82E"),
            ["Gurney/AccentPedal"] = ("plastic_rough", "6E747B"), ["Gurney/AccentBellows"] = ("rubber", "34363A"), ["Gurney/AccentMattress"] = ("leather", "3F6690"),
            ["Gurney/AccentSheet"] = ("cloth", "C8C8C2"), ["Gurney/AccentGrip"] = ("rubber", "2E2F33"), ["Gurney/TrimRail"] = ("steel", "B6BABC"), ["Gurney/TrimBag"] = ("plastic", "D2DADE"),
            ["NurseStationDesk/Body"] = ("laminate", "B89A74"), ["NurseStationDesk/AccentBand"] = ("laminate", "4E8C92"), ["NurseStationDesk/AccentKick"] = ("plastic_rough", "3A3C40"),
            ["NurseStationDesk/TrimLedge"] = ("plastic", "D6D3CB"), ["NurseStationDesk/AccentTop"] = ("laminate", "CFCDC6"), ["NurseStationDesk/BodyDrawer"] = ("laminate", "CFCDC6"), ["NurseStationDesk/AccentPull"] = ("steel", "B6BABC"),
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
            // batch 5 (after the critic: dark paints lifted, wood-looking parts on wood not laminate — the laminate grain read as leather). The flat's kitchen and hall (home_kitchen.py): an oak farmhouse table on painted legs, a painted island
            // under quartz, a pantry, a vanity with two basins and a mirror, a walnut shoe cabinet with louvred doors
            ["DiningTable/Body"] = ("oak", "B08A5E"), ["DiningTable/AccentFrame"] = ("plastic_rough", "8E9A88"), ["DiningTable/AccentGlide"] = ("rubber", "2A2A2D"),
            ["KitchenIsland/AccentHandle"] = ("steel", "B6BABC"), ["KitchenIsland/AccentKick"] = ("plastic_rough", "303236"), ["KitchenIsland/AccentBowl"] = ("ceramic", "D9D4C8"),
            ["KitchenIsland/AccentFruit"] = ("plastic", "D07A2E"),
            ["PantryCabinet/AccentHandle"] = ("steel", "B6BABC"), ["PantryCabinet/AccentBack"] = ("laminate", "9A9284"), ["PantryCabinet/AccentKick"] = ("plastic_rough", "303236"),
            ["PantryCabinet/AccentGoods"] = ("plastic", "B5763C"),
            ["DoubleSink/AccentKnob"] = ("steel", "B6BABC"), ["DoubleSink/Trim"] = ("stone", "4A4A4C"), ["DoubleSink/AccentTile"] = ("ceramic", "D6D2C8"),
            ["DoubleSink/AccentBasin"] = ("ceramic", "DCDCD8"), ["DoubleSink/AccentTap"] = ("steel", "C8CCCE"), ["DoubleSink/AccentFrame"] = ("steel", "A8ACAE"),
            ["DoubleSink/AccentKick"] = ("plastic_rough", "303236"),
            ["ShoeCabinet/Body"] = ("wood", "A27A50"), ["ShoeCabinet/AccentKnob"] = ("steel", "B6BABC"), ["ShoeCabinet/TrimTop"] = ("wood", "8A6440"),
            ["ShoeCabinet/AccentBack"] = ("laminate", "9A9284"), ["ShoeCabinet/AccentKick"] = ("plastic_rough", "303236"), ["ShoeCabinet/AccentShoe"] = ("leather", "4A3A30"),
            // the game room and the scanner (game_room.py): an oak pool table in green baize with leather pockets, a laminate
            // foosball table on steel rods, a blue arcade cabinet with gold mouldings, a CT gantry and its table
            ["PoolTable/Body"] = ("oak", "9C6A44"), ["PoolTable/Accent"] = ("wool", "2F6B45"), ["PoolTable/AccentPocket"] = ("leather", "5A3E2C"),
            ["PoolTable/AccentCue"] = ("wood", "C29A68"), ["PoolTable/AccentBall"] = ("plastic", "A8322A"), ["PoolTable/TrimBall"] = ("plastic", "DCDAD2"),
            ["PoolTable/TrimIron"] = ("steel", "B8BCC0"), ["PoolTable/TrimSight"] = ("plastic", "DCD8CC"),
            ["Foosball/Body"] = ("wood", "C49A6C"), ["Foosball/AccentField"] = ("laminate", "3E7A45"), ["Foosball/AccentLeg"] = ("powdercoat", "5A5D62"),
            ["Foosball/AccentHandle"] = ("rubber", "2E2E30"), ["Foosball/TrimRod"] = ("steel", "B8BCC0"), ["Foosball/TrimLine"] = ("plastic", "DCDCD6"),
            ["Foosball/TrimTeamA"] = ("plastic", "B83A32"), ["Foosball/TrimTeamB"] = ("plastic", "2F5AA8"), ["Foosball/TrimBall"] = ("plastic", "DCDCD6"),
            ["ArcadeMachine/Body"] = ("laminate", "4A6AAE"), ["ArcadeMachine/AccentMolding"] = ("plastic", "D6A72E"), ["ArcadeMachine/AccentPanel"] = ("powdercoat", "3A3A3E"),
            ["ArcadeMachine/AccentCoinDoor"] = ("steel", "B0B4B8"), ["ArcadeMachine/TrimStick"] = ("plastic", "D03C30"), ["ArcadeMachine/TrimMarquee"] = ("plastic", "E0D2A8"),
            ["ArcadeMachine/TrimSideArt"] = ("plastic", "C0442E"),
            ["CtScanner/Body"] = ("plastic", "DCDCD8"), ["CtScanner/AccentBand"] = ("plastic", "A4A8AC"), ["CtScanner/AccentKick"] = ("rubber", "3C3E42"),
            ["CtScanner/AccentTop"] = ("plastic_rough", "34363A"), ["CtScanner/AccentPad"] = ("leather", "3C4654"), ["CtScanner/AccentPanel"] = ("plastic", "4A4D52"),
            ["CtScanner/TrimBore"] = ("plastic", "C8CACC"), ["CtScanner/Trim"] = ("steel", "B8BCC0"),
            // appliances (home_appliances.py): white enamel washer, dishwasher and microwave with dark glass and rubber, a
            // bean-to-cup coffee machine in graphite and brushed steel
            ["WashingMachine/AccentTop"] = ("plastic", "DADAD6"), ["WashingMachine/AccentDark"] = ("plastic", "3C3F44"), ["WashingMachine/AccentSoap"] = ("plastic", "D0D2D2"),
            ["WashingMachine/AccentButton"] = ("plastic", "C8CACC"), ["WashingMachine/AccentRing"] = ("steel", "B6BABC"), ["WashingMachine/AccentKnob"] = ("plastic", "D0D2D3"),
            ["WashingMachine/AccentGasket"] = ("rubber", "2A2A2D"), ["WashingMachine/AccentGlass"] = ("ceramic", "1E2226"), ["WashingMachine/AccentKick"] = ("rubber", "2A2A2D"),
            ["WashingMachine/AccentPlug"] = ("plastic_rough", "5A5C5E"), ["ArcadeMachine/AccentBezel"] = ("gloss", "1C1D20"), ["DoubleSink/AccentBack"] = ("laminate", "9A8C78"),
            ["Dishwasher/AccentHandle"] = ("steel", "B6BABC"), ["Dishwasher/AccentRack"] = ("plastic_rough", "8C9094"), ["Dishwasher/AccentDish"] = ("ceramic", "D8D8D4"),
            ["Dishwasher/Trim"] = ("laminate", "BFBDB6"), ["Dishwasher/AccentDark"] = ("plastic", "3C3F44"), ["Dishwasher/AccentButton"] = ("plastic", "C8CACC"),
            ["Dishwasher/AccentGasket"] = ("rubber", "2A2A2D"), ["Dishwasher/AccentKick"] = ("plastic_rough", "303236"),
            ["Microwave/AccentFrame"] = ("plastic", "33363A"), ["Microwave/AccentGlass"] = ("ceramic", "1B1D20"), ["Microwave/AccentHandle"] = ("steel", "B6BABC"),
            ["Microwave/AccentPanel"] = ("plastic", "A6AAAE"), ["Microwave/AccentButton"] = ("plastic", "3A3C40"), ["Microwave/AccentKnob"] = ("steel", "B6BABC"),
            ["Microwave/AccentDark"] = ("plastic", "2A2C30"), ["Microwave/AccentKick"] = ("rubber", "2A2A2D"),
            ["CoffeeMachine/Body"] = ("plastic", "4A4D52"), ["CoffeeMachine/AccentFront"] = ("steel", "B0B4B8"), ["CoffeeMachine/AccentDark"] = ("plastic", "3A3C40"),
            ["CoffeeMachine/AccentButton"] = ("plastic", "3A3C40"), ["CoffeeMachine/AccentSpout"] = ("steel", "B6BABC"), ["CoffeeMachine/AccentGrate"] = ("steel", "B0B4B6"),
            ["CoffeeMachine/AccentCup"] = ("ceramic", "D8D8D4"), ["CoffeeMachine/AccentLid"] = ("plastic_rough", "5A6066"),
            // the gym (gym.py): powder-coated frames, rubber treads, mats and feet, leather pads, steel bars and handles
            ["Treadmill/Body"] = ("powdercoat", "B4B8BC"), ["Treadmill/AccentRail"] = ("steel", "A9AEB3"), ["Treadmill/AccentTread"] = ("rubber", "34363A"),
            ["Treadmill/AccentBelt"] = ("rubber", "3A3C3F"), ["Treadmill/AccentHood"] = ("plastic", "4E5156"), ["Treadmill/AccentKeys"] = ("plastic", "8C9096"),
            ["Treadmill/AccentGrip"] = ("rubber", "3A3B3D"), ["Treadmill/AccentFoot"] = ("rubber", "333438"),
            ["ExerciseBike/Body"] = ("plastic", "C8CBCE"), ["ExerciseBike/AccentFrame"] = ("powdercoat", "3E4147"), ["ExerciseBike/AccentDisc"] = ("plastic", "6E737A"),
            ["ExerciseBike/AccentCrank"] = ("steel", "B6BABC"), ["ExerciseBike/AccentPedal"] = ("plastic_rough", "3A3B3E"), ["ExerciseBike/AccentPost"] = ("steel", "B6BABC"),
            ["ExerciseBike/AccentKnob"] = ("plastic", "B8322A"), ["ExerciseBike/AccentSeat"] = ("leather", "3A3B3E"), ["ExerciseBike/AccentGrip"] = ("rubber", "3A3B3D"),
            ["ExerciseBike/AccentConsole"] = ("plastic_rough", "45484D"), ["ExerciseBike/AccentFoot"] = ("rubber", "333438"),
            ["WeightBench/Body"] = ("powdercoat", "474A50"), ["WeightBench/AccentBoard"] = ("wood", "9C7650"), ["WeightBench/AccentHook"] = ("steel", "A9AEB3"),
            ["WeightBench/AccentLiner"] = ("plastic_rough", "3A3B3E"), ["WeightBench/AccentPlate"] = ("powdercoat", "55585C"), ["WeightBench/TrimBar"] = ("steel", "B6BABC"),
            ["WeightBench/AccentFoot"] = ("rubber", "333438"),
            ["DumbbellRack/Body"] = ("powdercoat", "474A50"), ["DumbbellRack/AccentMat"] = ("rubber", "34363A"), ["DumbbellRack/AccentFrame"] = ("powdercoat", "3E4147"),
            ["DumbbellRack/AccentHead"] = ("rubber", "3A3B3E"), ["DumbbellRack/TrimHandle"] = ("steel", "B6BABC"), ["DumbbellRack/AccentFoot"] = ("rubber", "333438"),
            // batch 6. Lobby and hall (lobby_hall.py): steel speed gates with black glass tops, an oak slatted bench, painted
            // steel mailboxes, a beech hook rail with brass hooks, a side table with a lamp and a book
            ["SecurityTurnstile/Body"] = ("steel", "B4B8BA"), ["SecurityTurnstile/AccentTop"] = ("ceramic", "1E2024"), ["SecurityTurnstile/AccentKick"] = ("plastic_rough", "303236"),
            ["SecurityTurnstile/AccentSeal"] = ("rubber", "2A2A2D"), ["SecurityTurnstile/AccentClamp"] = ("steel", "C0C3C5"), ["SecurityTurnstile/AccentReader"] = ("plastic", "2E3034"),
            ["HallBench/AccentFrame"] = ("powdercoat", "3A3C40"), ["HallBench/AccentGlide"] = ("rubber", "2A2A2D"),
            ["Mailboxes/Body"] = ("powdercoat", "A9B4AE"), ["Mailboxes/AccentBack"] = ("powdercoat", "2A2B2E"), ["Mailboxes/AccentSlot"] = ("plastic_rough", "1F2023"),
            ["Mailboxes/AccentPlate"] = ("plastic", "E2E0D8"), ["Mailboxes/AccentGland"] = ("plastic_rough", "2B2B2B"),
            ["HallHooks/Body"] = ("wood", "B8935E"), ["HallHooks/Accent"] = ("steel", "B08D57"),
            ["SideTable/Body"] = ("wood", "9C7650"), ["SideTable/AccentLeg"] = ("oak", "A9845A"), ["SideTable/AccentFerrule"] = ("steel", "B89A5E"),
            ["SideTable/AccentLampBase"] = ("ceramic", "D8CCB4"), ["SideTable/AccentStem"] = ("steel", "B89A5E"),
            // the library (library.py): oak with brass, green glass shades, a carrel in fabric panels (its printed books, the
            // globe's map and the lectern's pages keep their own materials: no rules for those Trim parts)
            ["ReadingTable/Body"] = ("oak", "A47B4E"), ["ReadingTable/AccentLamp"] = ("steel", "B08D57"), ["ReadingTable/AccentShade"] = ("gloss", "357A50"),
            ["Globe/Body"] = ("oak", "A47B4E"), ["Globe/Accent"] = ("steel", "B08D57"), ["Globe/AccentHorizon"] = ("paper", "D9CFB4"),
            ["CardCatalog/Accent"] = ("steel", "B08D57"), ["CardCatalog/AccentLabel"] = ("paper", "E6E0D0"),
            ["StudyCarrel/Body"] = ("fabric", "5A6470"), ["StudyCarrel/AccentLight"] = ("powdercoat", "C8CACC"), ["StudyCarrel/AccentPower"] = ("plastic_rough", "303236"),
            ["StudyCarrel/AccentGlide"] = ("plastic_rough", "2A2A2D"), ["StudyCarrel/AccentNote"] = ("paper", "E2DCC8"),
            ["Lectern/Body"] = ("oak", "A47B4E"), ["Lectern/Accent"] = ("leather", "6E3A2A"),
            // the server room (server_room.py): powder-coated cabinets behind glass with their 19" gear, a UPS, a tape library
            // of cartridges, a video wall on its stand
            ["NetworkCabinet/Body"] = ("powdercoat", "3A3C40"), ["NetworkCabinet/AccentRail"] = ("steel", "B8BCBE"), ["NetworkCabinet/AccentServer"] = ("powdercoat", "2E3034"),
            ["NetworkCabinet/AccentSilver"] = ("steel", "A8ACAF"), ["NetworkCabinet/AccentBlank"] = ("powdercoat", "34363A"), ["NetworkCabinet/AccentHandle"] = ("plastic", "2A2B2E"),
            ["NetworkCabinet/AccentCable"] = ("plastic", "2F5FA8"), ["NetworkCabinet/AccentFoot"] = ("steel", "9EA2A4"), ["NetworkCabinet/AccentKick"] = ("rubber", "2A2A2D"),
            ["UpsUnit/Body"] = ("powdercoat", "45484C"), ["UpsUnit/AccentFascia"] = ("plastic", "2B2D30"), ["UpsUnit/AccentGrille"] = ("powdercoat", "33363A"),
            ["UpsUnit/AccentKey"] = ("plastic_rough", "5A5D61"), ["UpsUnit/AccentHandle"] = ("plastic", "2A2B2E"), ["UpsUnit/AccentSilver"] = ("steel", "A8ACAF"),
            ["UpsUnit/AccentFan"] = ("plastic_rough", "2C2E31"), ["UpsUnit/AccentKick"] = ("plastic_rough", "303236"), ["UpsUnit/AccentWheel"] = ("rubber", "2A2A2D"),
            ["TapeLibrary/Body"] = ("powdercoat", "3A3C40"), ["TapeLibrary/AccentTape"] = ("plastic", "32343A"), ["TapeLibrary/AccentLabel"] = ("plastic_rough", "D8D6CE"),
            ["TapeLibrary/AccentMag"] = ("plastic_rough", "45474B"), ["TapeLibrary/AccentRobot"] = ("steel", "B8BCBE"), ["TapeLibrary/AccentSilver"] = ("steel", "A8ACAF"),
            ["TapeLibrary/AccentBezel"] = ("plastic", "2A2B2E"), ["TapeLibrary/AccentHandle"] = ("plastic", "2A2B2E"), ["TapeLibrary/AccentVent"] = ("powdercoat", "2E3034"),
            ["TapeLibrary/AccentKick"] = ("plastic_rough", "303236"),
            ["MonitorWall/Body"] = ("plastic", "2E3033"), ["MonitorWall/AccentFrame"] = ("powdercoat", "3A3C40"), ["MonitorWall/AccentMount"] = ("steel", "9EA2A4"),
            ["MonitorWall/AccentFoot"] = ("rubber", "2A2A2D"), ["MonitorWall/AccentCable"] = ("rubber", "26272A"), ["MonitorWall/AccentBox"] = ("powdercoat", "34363A"),
            // batch 7. Rest rooms (rest_rooms.py): a gloss nap pod on a dark plinth, a powder-coated bunk bed with timber slats,
            // an oak daybed, a quilted sofa booth
            ["SleepPod/AccentPlinth"] = ("plastic_rough", "4A4C50"), ["SleepPod/AccentRim"] = ("rubber", "3C3D40"), ["SleepPod/AccentPanel"] = ("plastic", "5A5E63"),
            ["SleepPod/AccentBlind"] = ("fabric", "9A968C"), ["SleepPod/AccentMattress"] = ("fabric", "6E7E8E"), ["SleepPod/AccentSheet"] = ("cloth", "C4C4BE"),
            ["SleepPod/AccentBlanket"] = ("wool", "8A5A48"),
            ["BunkBed/Body"] = ("powdercoat", "4C5056"), ["BunkBed/AccentCap"] = ("plastic_rough", "3E3F43"), ["BunkBed/AccentHead"] = ("laminate", "B8B2A6"),
            ["BunkBed/AccentSlat"] = ("timber", "C9A877"), ["BunkBed/AccentMattress"] = ("fabric", "C2C6C8"), ["BunkBed/AccentSheet"] = ("cloth", "C6C6C0"),
            ["BunkBed/AccentBlanket"] = ("wool", "5E6B5A"), ["BunkBed/AccentBlanketLow"] = ("wool", "B87A4E"), ["DrumKit/AccentPort"] = ("rubber", "2A2A2C"), ["VocalBooth/AccentPlate"] = ("steel", "B4B8BC"),
            ["Daybed/Body"] = ("oak", "B08A5E"), ["Daybed/AccentMattress"] = ("fabric", "6F7E86"), ["Daybed/AccentCushion"] = ("fabric", "8B8577"),
            ["Daybed/AccentBolster"] = ("wool", "B48A48"), ["Daybed/AccentThrow"] = ("wool", "8C4A3E"),
            ["SofaPod/Body"] = ("wool", "4E5D6B"), ["SofaPod/AccentInner"] = ("fabric", "8E8A80"), ["SofaPod/AccentPiping"] = ("wool", "3F4B57"),
            ["SofaPod/AccentLeg"] = ("powdercoat", "45474B"),
            // the music studio, part 2 (studio2.py): a guitar on its stand, a synth on its stand, a vocal booth of laminate panels
            ["GuitarStand/AccentGuard"] = ("plastic", "DCD8CC"), ["GuitarStand/AccentPickup"] = ("plastic_rough", "3C3C3E"), ["GuitarStand/AccentChrome"] = ("steel", "C4C8CC"),
            ["GuitarStand/TrimNeck"] = ("wood", "C9A36B"), ["GuitarStand/TrimBoard"] = ("wood", "7A5034"), ["GuitarStand/AccentStand"] = ("powdercoat", "3F4044"),
            ["GuitarStand/AccentPad"] = ("rubber", "404144"), ["GuitarStand/AccentHub"] = ("plastic_rough", "4A4B4E"),
            ["SynthStand/AccentCheek"] = ("wood", "8A5E3C"), ["SynthStand/AccentPanel"] = ("powdercoat", "46484C"), ["SynthStand/AccentKnob"] = ("plastic", "B8BABC"),
            ["SynthStand/AccentButton"] = ("plastic", "D8D6CE"), ["SynthStand/AccentWheel"] = ("rubber", "404144"), ["SynthStand/AccentBlackKey"] = ("plastic", "3A3A3D"),
            ["SynthStand/AccentFelt"] = ("fabric", "7A2A2A"), ["SynthStand/AccentJack"] = ("steel", "C0C4C8"), ["SynthStand/TrimKey"] = ("plastic", "DFDCD3"),
            ["SynthStand/AccentStand"] = ("powdercoat", "3F4044"), ["SynthStand/AccentPad"] = ("rubber", "404144"), ["SynthStand/AccentHub"] = ("plastic_rough", "4A4B4E"),
            ["VocalBooth/AccentFrame"] = ("steel", "A2A6AA"), ["VocalBooth/AccentKick"] = ("plastic_rough", "45474B"), ["VocalBooth/AccentLeaf"] = ("laminate", "8E918C"),
            ["VocalBooth/AccentSeal"] = ("rubber", "3E3F42"), ["VocalBooth/AccentHandle"] = ("steel", "C0C4C8"), ["VocalBooth/AccentSign"] = ("plastic_rough", "3E4044"),
            ["VocalBooth/AccentVent"] = ("powdercoat", "8E9296"), ["VocalBooth/AccentPort"] = ("steel", "A2A6AA"), ["VocalBooth/AccentMic"] = ("powdercoat", "4A4C50"),
            ["VocalBooth/AccentCarpet"] = ("fabric", "55575C"), ["VocalBooth/TrimFoam"] = ("fabric", "4E5054"),
            // the music studio, part 1 (studio.py): a walnut mixing desk with its console and rack, a wine-lacquered drum kit
            // with bronze cymbals, a mic on its stand, a tolex amp
            ["MixingDesk/Body"] = ("laminate", "8A6446"), ["MixingDesk/AccentArm"] = ("leather", "3E3A37"), ["MixingDesk/AccentKick"] = ("plastic_rough", "3A3B3D"),
            ["MixingDesk/AccentMixer"] = ("powdercoat", "6A6E72"), ["MixingDesk/AccentCheek"] = ("oak", "A8825A"), ["MixingDesk/AccentKnob"] = ("plastic", "45474B"),
            ["MixingDesk/TrimFader"] = ("plastic", "C9C9C3"), ["MixingDesk/AccentRack"] = ("powdercoat", "3C3D40"), ["MixingDesk/TrimGear"] = ("steel", "B8BBBE"),
            ["MixingDesk/AccentHandle"] = ("steel", "B6BABC"), ["MixingDesk/AccentPc"] = ("powdercoat", "3E3F42"), ["MixingDesk/AccentMonitor"] = ("plastic", "404246"),
            ["MixingDesk/AccentSpeaker"] = ("plastic_rough", "3E3E40"), ["MixingDesk/AccentCone"] = ("plastic", "D8D6CE"), ["MixingDesk/AccentPad"] = ("rubber", "46464A"),
            ["DrumKit/AccentHead"] = ("plastic_rough", "DCDAD2"), ["DrumKit/AccentFront"] = ("plastic_rough", "CFC9BC"), ["DrumKit/TrimHoop"] = ("steel", "C4C8CC"),
            ["DrumKit/AccentStand"] = ("steel", "B8BCC0"), ["DrumKit/AccentFoot"] = ("rubber", "3A3A3C"), ["DrumKit/TrimCymbal"] = ("steel", "D2B06A"),
            ["DrumKit/AccentSeat"] = ("leather", "3F3B38"), ["DrumKit/AccentPedal"] = ("steel", "A8AAAC"), ["DrumKit/AccentBeater"] = ("wool", "D8D2C0"),
            ["MicStand/Body"] = ("powdercoat", "3E3F42"), ["MicStand/AccentHub"] = ("plastic", "4A4B4F"), ["MicStand/AccentFoot"] = ("rubber", "3A3A3C"),
            ["MicStand/AccentMic"] = ("steel", "C4C2BA"), ["MicStand/AccentGrille"] = ("steel", "B8B8B4"), ["MicStand/AccentMount"] = ("plastic", "46474B"),
            ["MicStand/AccentElastic"] = ("cloth", "5A5A5E"), ["MicStand/TrimPop"] = ("cloth", "4A4A4E"), ["MicStand/AccentCable"] = ("rubber", "3C3C3E"),
            ["AmpCabinet/AccentInside"] = ("plastic_rough", "3A3836"), ["AmpCabinet/AccentGrille"] = ("cloth", "8C8A84"), ["AmpCabinet/TrimPiping"] = ("plastic", "D0CCC0"),
            ["AmpCabinet/TrimPanel"] = ("steel", "B4B6B8"), ["AmpCabinet/TrimLogo"] = ("steel", "C0C2C4"), ["AmpCabinet/AccentKnob"] = ("plastic", "3E3E40"),
            ["AmpCabinet/AccentJack"] = ("steel", "B6BABC"), ["AmpCabinet/AccentCorner"] = ("steel", "B6BABC"), ["AmpCabinet/AccentHandle"] = ("steel", "B6BABC"),
            ["AmpCabinet/AccentFoot"] = ("rubber", "3A3A3C"), ["AmpCabinet/AccentMagnet"] = ("steel", "6A6C70"), ["AmpCabinet/AccentCone"] = ("plastic_rough", "4A4642"),
            ["AmpCabinet/AccentChassis"] = ("steel", "9A9C9E"), ["AmpCabinet/AccentTube"] = ("ceramic", "6A6660"),
            // control room desks (control_desks.py): pale laminate on dark powder-coated frames, rubber edges; a maple
            // butcher-block work table; a lobby kiosk in white powder coat with a brushed front
            ["SupervisorDesk/Body"] = ("laminate", "D6D4CE"), ["SupervisorDesk/AccentEdge"] = ("rubber", "2C2D30"), ["SupervisorDesk/TrimRail"] = ("steel", "A8ACB0"),
            ["SupervisorDesk/AccentKick"] = ("plastic_rough", "2A2B2E"), ["SupervisorDesk/AccentFrame"] = ("powdercoat", "3C3F44"), ["SupervisorDesk/AccentGlide"] = ("rubber", "2A2A2D"),
            ["SupervisorDesk/AccentPanel"] = ("powdercoat", "6E7378"), ["SupervisorDesk/AccentTray"] = ("steel", "8E9296"), ["SupervisorDesk/AccentCable"] = ("plastic_rough", "303236"),
            ["SupervisorDesk/AccentMonitor"] = ("plastic", "2E3034"), ["SupervisorDesk/AccentPhone"] = ("plastic", "3A3C40"), ["SupervisorDesk/AccentMic"] = ("powdercoat", "35373B"),
            ["ConsoleDesk/Body"] = ("laminate", "D2D1CC"), ["ConsoleDesk/AccentEnd"] = ("powdercoat", "3C3F44"), ["ConsoleDesk/AccentEdge"] = ("rubber", "2C2D30"),
            ["ConsoleDesk/AccentBay"] = ("powdercoat", "4A4D52"), ["ConsoleDesk/AccentKick"] = ("plastic_rough", "2A2B2E"), ["ConsoleDesk/AccentPanel"] = ("plastic_rough", "34373C"),
            ["ConsoleDesk/AccentMonitor"] = ("plastic", "2E3034"), ["ConsoleDesk/AccentPhone"] = ("plastic", "3A3C40"), ["ConsoleDesk/TrimLock"] = ("steel", "B6BABC"),
            ["WorkTable/Body"] = ("oak", "C9A878"), ["WorkTable/AccentFrame"] = ("powdercoat", "5A6470"), ["WorkTable/AccentGlide"] = ("plastic_rough", "2A2A2D"),
            ["WorkTable/AccentBox"] = ("cardboard", "A88B62"), ["WorkTable/TrimPaper"] = ("paper", "DCDAD2"), ["WorkTable/AccentTrimmer"] = ("plastic", "5C6B5E"),
            ["WorkTable/TrimRail"] = ("steel", "B6BABC"), ["WorkTable/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["InfoKiosk/AccentBase"] = ("powdercoat", "3A3C40"), ["InfoKiosk/AccentFront"] = ("steel", "B6BABC"), ["InfoKiosk/AccentCap"] = ("powdercoat", "3C3F44"),
            ["InfoKiosk/AccentGlass"] = ("ceramic", "1B1D20"), ["InfoKiosk/AccentSlot"] = ("plastic_rough", "2A2A2D"), ["InfoKiosk/AccentKick"] = ("plastic_rough", "2A2B2E"),
            ["InfoKiosk/TrimLock"] = ("steel", "B6BABC"), ["InfoKiosk/AccentLed"] = ("plastic", "3F8F4A"),
        };

        /// <summary>The surface in a house long left (nothing: the house's own paint, with its own wear, stays).</summary>
        static string Worn(string surface) => surface switch
        {
            "powdercoat" or "wood" or "oak" or "timber" => null, // the facility's painted steel, every piece worn its own way (WearVariants)
            "plastic" => "plastic_rough",
            _ => surface,
        };

        /// <summary>The surface on a material: its textures, its own colour, the wear of a kept thing — or, worn, of one left for years.</summary>
        internal static void SetSurface(Material m, string surface, Color color, float scale = 1f, float wear = 0f, bool thing = false, string folder = null, bool furniture = false)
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
            FamiliesBuilder.SetPbr(m, folder ?? $"{SurfaceTextures}/{surface}", Tint(1f), 1f, 1f / (s.Tile * scale));
            foreach (var map in new[] { "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTextureScale(map, m.GetTextureScale("_BaseMap"));
            m.SetTexture("_WearMap", FamiliesBuilder.Tex($"{SurfaceTextures}/wear.png"));
            m.SetTexture("_ReliefMap", FamiliesBuilder.Tex($"{SurfaceTextures}/relief.png"));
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
            // (on dark paint the scuffs show the pale primer under it: the critic read a dark cabinet's scratches as the veins of
            // marble — fewer the darker the paint, a third at the darkest; 2026-11-30)
            float scuffs = furniture && folder == null && !worn ? Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(0.12f, 0.4f, color.grayscale)) : 1f;
            m.SetFloat("_Scratches", Mathf.Clamp01(s.Scratches * k * scuffs));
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
        internal static void WallPaint(string name, string hex, float sheen, bool ceiling = false)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            SetSurface(m, "wallpaint", Hex(hex));
            m.SetFloat("_Finish", 0f); // (a kit material made before by Mat/KitWear has it on: world-space wear at another scale)
            m.SetFloat("_Smoothness", sheen);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_WallBand", 1f);
            m.SetFloat("_Contact", ceiling ? 0f : 0.16f);
            m.SetFloat("_Corners", ceiling ? 0.15f : 0.3f);
            if (ceiling)
                foreach (var p in new[] { "_Smudges", "_Scratches", "_FloorDirt", "_Streaks" }) m.SetFloat(p, 0f);
            EditorUtility.SetDirty(m);
            StyleKitBuilder.Kit[name] = m;
        }

        /// <summary>
        /// A room finish of the style's kit on Stealth/Surface with its own relief and sheen (a glazed tile's mirror face and
        /// matt grout, a carpet's pile, an acoustic tile's fissures), worn the way a wall, a floor or a ceiling is (the kit's
        /// world-space wear, <see cref="KitWear"/>'s numbers). <paramref name="folder"/>: a scan's folder instead of one of
        /// our neutral surfaces (its own colour, <paramref name="hex"/> null).
        /// </summary>
        internal static void Finish(string name, string surface, string hex, StyleKitBuilder.KitPart part, float sheen = 1f, string folder = null)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            SetSurface(m, surface, hex != null ? Hex(hex) : Color.white, folder: folder);
            m.SetFloat("_Smoothness", sheen);
            m.SetFloat("_Finish", 1f);
            m.SetFloat("_WearTile", 1.7f);
            m.SetFloat("_ReliefTile", 1.6f);
            m.SetColor("_DirtColor", new Color(0.4f, 0.36f, 0.31f));
            //                                     smudge scratch stains corners floor band contact
            var (smudges, scratches, stains, corners, floorDirt, band, contact) = part switch
            {
                StyleKitBuilder.KitPart.Wall => (0.22f, 0.25f, 0.02f, 0.3f, 0f, 1f, 0.16f),
                StyleKitBuilder.KitPart.Floor => (0.1f, 0.3f, 0.03f, 0f, 0f, 0f, 0f), // (see KitWear: no floor or corner dirt on a floor; stains at 0.08 were metre-wide dark patches from across a corridor)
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
            StyleKitBuilder.Kit[name] = m;
        }

        /// <summary>
        /// The rooms' finishes made of what they are (<see cref="Finish"/>): tiles, wallpapers, painted block, vinyl,
        /// terrazzo, carpet tiles, acoustic and plaster ceilings in the colours real rooms have them.
        /// </summary>
        internal static void BuildFinishes()
        {
            // (without them every Fin_* is missing: the rooms' looks and floors would no longer pair)
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/tile_square")) throw new System.IO.DirectoryNotFoundException($"{SurfaceTextures}/tile_square is missing: run python Tools/Art/generate_finishes.py");
            var W = StyleKitBuilder.KitPart.Wall; var F = StyleKitBuilder.KitPart.Floor; var C = StyleKitBuilder.KitPart.Ceiling;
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

        internal static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        /// <summary>The material of a surface in a set, one for each material it stands for (a style change must find the way back).</summary>
        /// <summary>What a broken wall is made of (brick, mortar, plaster shards): one material of a surface and a colour, the same in every house.</summary>
        internal static Material RuinMaterial(string name, string surface, string hex)
        {
            var m = FamiliesBuilder.LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            SetSurface(m, surface, Hex(hex), 1f, 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material SurfaceMaterial(string set, Material from, string surface, string hex)
        {
            if (!AssetDatabase.IsValidFolder($"{SurfaceTextures}/{surface}")) return null;
            var m = FamiliesBuilder.LitAsset($"{SurfacesDir}/{set}/{from.name}_{surface}{(hex != null ? "_" + hex : "")}.mat");
            // (as it was: a material made anew the same as it is on disk stays clean — saving ~2000 of them every run cost 40-80 s;
            // one already changed in this run and not saved yet is not what is on disk: it stays dirty)
            bool saved = !EditorUtility.IsDirty(m);
            string before = saved ? EditorJsonUtility.ToJson(m) : null;
            m.CopyPropertiesFromMaterial(from);
            m.shaderKeywords = from.shaderKeywords;
            var color = hex != null ? Hex(hex) : from.GetColor("_BaseColor");
            if (set == "Worn") color = FamiliesBuilder.Saturate(color, 0.55f, 0.8f); // faded
            SetSurface(m, surface, color, 1f, set == "Worn" ? 1f : set == "Used" ? 0.5f : 0f, furniture: true);
            // (the gloss rule too, as OnlyGlossMirrors leaves it at the end: the copy above takes the source's keywords)
            if (Stealth.Level.MaterialGloss.Lit(m) && !MirrorsBuilder.OwnMirror.Contains(m.name)) MirrorsBuilder.GlossMirror(m, out _);
            if (saved && EditorJsonUtility.ToJson(m) == before) { EditorUtility.ClearDirty(m); s_SurfacesKept++; }
            else EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>How many surface materials were made anew the same as they were (not saved); logged per run.</summary>
        static int s_SurfacesKept;

        /// <summary>The three sets: clean (kept things: a little handled), used (worked with every day: scuffed, grimy at the floor, its colours whole)
        /// and worn (years without care; faded, scuffs and dirt, no rust).</summary>
        internal static Dictionary<string, SurfaceSet> BuildSurfaceSets()
        {
            var sets = new Dictionary<string, SurfaceSet>();
            if (!AssetDatabase.IsValidFolder(SurfaceTextures)) return sets;
            s_SurfacesKept = 0;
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
                foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { LevelPrefabBuilder.PropPrefabs }))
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
            Debug.Log($"[Builder] surface sets: {s_SurfacesKept} materials unchanged, not saved");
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
        internal static SurfaceSet SurfacesOf(Stealth.Level.HouseKind kind)
        {
            string name = kind switch
            {
                Stealth.Level.HouseKind.Abandoned => "Worn",
                Stealth.Level.HouseKind.Garage or Stealth.Level.HouseKind.Warehouse => "Used",
                _ => "Clean",
            };
            return AssetDatabase.LoadAssetAtPath<SurfaceSet>($"{SurfacesDir}/{name}.asset");
        }

        /// <summary>The surface of every item's material (Art/Materials/Items), and how small it is drawn (share of its tile).</summary>
        internal static readonly Dictionary<string, (string surface, float scale)> ItemSurfaces = new()
        {
            ["Gear_radio_Body"] = ("plastic", 0.5f), ["Gear_radio_Accent"] = ("rubber", 0.5f), ["Gear_keyboard_Body"] = ("plastic", 0.5f), ["Gear_keyboard_Accent"] = ("plastic", 0.4f),
            ["Gear_tablet_Body"] = ("rubber", 0.5f), ["Gear_tablet_Accent"] = ("plastic", 0.5f), ["Gear_medkit_Body"] = ("plastic", 0.7f), ["Gear_medkit_Accent"] = ("steel", 0.4f),
            ["Gear_medkit_Trim"] = ("plastic", 0.7f), ["Gear_coffee_Body"] = ("ceramic", 0.4f), ["Gear_coffee_Accent"] = ("steel", 0.3f),             ["Gear_finder_Body"] = ("powdercoat", 0.4f), ["Gear_finder_Accent"] = ("steel", 0.3f), ["Gear_boots_Body"] = ("leather", 0.5f), ["Gear_boots_Accent"] = ("rubber", 0.5f),
            ["Gear_boots_Trim"] = ("cloth", 0.5f), ["Gear_tomatoes_Accent"] = ("steel", 0.3f), ["Gear_chess_Body"] = ("wood", 0.4f),
            ["Gear_chess_Accent"] = ("wood", 0.3f), ["Gear_magazine_Accent"] = ("paper", 0.5f), ["Gear_pills_Accent"] = ("steel", 0.2f),
            ["Gear_toothpaste_Body"] = ("plastic", 0.5f), ["Gear_toothpaste_Accent"] = ("plastic", 0.4f), ["Gear_tape_Body"] = ("cloth", 0.5f), ["Gear_tape_Accent"] = ("cardboard", 0.4f),
            ["Gear_mouse_Body"] = ("plastic", 0.5f), ["Gear_mouse_Accent"] = ("plastic", 0.4f), ["Gear_mouse_Trim"] = ("rubber", 0.4f), ["Gear_mouse_TrimSteel"] = ("steel", 0.5f),
            ["Gear_reactor_Body"] = ("steel", 0.5f), ["Gear_reactor_Accent"] = ("steel", 0.4f), ["Gear_reactor_Trim"] = ("rubber", 0.4f),
            ["Gear_stethoscope_Body"] = ("rubber", 0.5f), ["Gear_stethoscope_Accent"] = ("steel", 0.5f), ["Gear_stethoscope_Trim"] = ("rubber", 0.4f),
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
        internal static void PrintCovers()
        {
            void Print(string material, string texture, bool tinted = false, float tiling = 1f)
            {
                Mats.TryGetValue(material, out var m); // (the items' own come after the styles)
                var tex = FamiliesBuilder.Tex($"{CoverTextures}/{texture}.png");
                if (m == null || tex == null) return;
                // (a forced rebuild keeps the material's texture but gives it back its colour: the white goes on again too)
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one * tiling);
                // (the legacy _Color too: the surface copies take it from here, and a tint left in it flipped them between
                // a forced run and a missing-only one)
                if (!tinted) { m.SetColor("_BaseColor", Color.white); m.SetColor("_Color", Color.white); }
                EditorUtility.SetDirty(m);
            }
            foreach (var c in VariantsBuilder.BookColours.Where(Mats.ContainsKey)) Print(c, "spines_" + c.Substring("Book".Length).ToLowerInvariant());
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
                var tex = FamiliesBuilder.Tex($"{CoverTextures}/{texture}.png");
                if (!Mats.TryGetValue(material, out var m) || tex == null || m.GetTexture("_EmissionMap") == tex) continue;
                m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
            }
            Print("BookPages", "pages", false, 8f);
        }
    }
}
