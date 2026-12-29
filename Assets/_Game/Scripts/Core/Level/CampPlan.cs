using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What the bunker is made of (a prefab each: SewerLocation.CampKit.Pieces, in this order; models
    /// Tools/Blender/bunker_*.py, Docs/BunkerCamp.md). The first block stands in the rooms (<see cref="CampPlan.Pieces"/>),
    /// the second block makes up the stations of the buildings (<see cref="CampPlan.StationParts"/>).
    /// </summary>
    public enum CampPieceKind : byte
    {
        /// <summary>A breeze-block partition, 8 m along the piece's X, with the wide doorless opening in its middle.</summary>
        WallBlocks,
        /// <summary>A breeze-block partition with no opening.</summary>
        WallSolid,
        /// <summary>A plywood-on-studs partition with the wide opening.</summary>
        WallPlywood,
        /// <summary>A sheet-steel partition with the wide opening.</summary>
        WallSteel,
        /// <summary>The block partition with the washroom's door, shut (the washroom not open yet); the door opens to the piece's +Z.</summary>
        WallWashroom,
        /// <summary>The washroom's wall with its door standing open.</summary>
        WallWashroomOpen,
        /// <summary>The pre-war blast gates into the garage, their leaves open toward the garage (the piece's −Z).</summary>
        BlastGate,
        /// <summary>A row of crates, 7 m along the piece's X with a gap in the middle a person passes and the car does not.</summary>
        Cordon,
        /// <summary>The oil-drum stove by the newcomers' seats, its flue up the wall behind it (and its glow).</summary>
        Stove,
        /// <summary>The scrap kitchen run against a wall.</summary>
        Kitchen,
        /// <summary>An old door on sawhorses: the long table.</summary>
        LongTable,
        /// <summary>The round rag rug under the seats round the stove.</summary>
        Rug,
        /// <summary>A string of warm bulbs 5 m along the piece's X, hung from the ceiling (and its lights).</summary>
        StringLights,
        /// <summary>A pallet of crates under a tarp.</summary>
        Crates,
        /// <summary>A drum and jerrycans.</summary>
        Jerrycans,
        /// <summary>A plain workbench with a vice, against a wall.</summary>
        Workbench,
        /// <summary>A plank shelf of tins on a wall.</summary>
        WallShelf,
        /// <summary>A steel shelving unit of supplies.</summary>
        SupplyShelf,
        /// <summary>A caged bulb on a wall (and its light), its light out along the piece's +X.</summary>
        Bulb,
        /// <summary>The AI's eye on a wall.</summary>
        Camera,
        /// <summary>The AI's horn loudspeaker on a wall.</summary>
        Speaker,
        /// <summary>The AI's core on its bench (stages 0–2; the cabinet replaces it).</summary>
        AiCore,
        /// <summary>The AI's core shut in its glazed cabinet, its sensor head on an arm (stage 3).</summary>
        AiCabinet,
        /// <summary>The cable tray over the AI's bench.</summary>
        AiTray,
        /// <summary>A rack of scrap computers, its cable trunk toward the piece's +X.</summary>
        AiRack,
        /// <summary>The same rack mirrored, its trunk toward the piece's −X.</summary>
        AiRackLeft,
        /// <summary>The six small screens over the AI's bench.</summary>
        AiMonitors,
        /// <summary>The tape-drive cabinet.</summary>
        AiTape,
        /// <summary>The screen bank beside the AI's terminal.</summary>
        OpsScreens,
        /// <summary>A stand of four screens beside the board.</summary>
        OpsMonitorRack,
        /// <summary>The map table in front of the board.</summary>
        OpsMapTable,
        /// <summary>The washroom's toilet cubicle, its door open.</summary>
        ToiletCubicle,
        /// <summary>The washroom's shower cubicle, its door open.</summary>
        ShowerCubicle,
        /// <summary>Old seats round the common room's rug: the sofa end, the car seat and the tyre stack the newcomers once sat on.</summary>
        SeatSofa,
        SeatCar,
        SeatTyres,
        /// <summary>A room's floor: the old facility's slab, 8 × 8 m centred on the piece, its top at 0.</summary>
        Floor,
        /// <summary>A room's ceiling at <see cref="CampPlan.WallHeight"/>, 8 × 8 m, the conduit across its middle.</summary>
        Ceiling,
        /// <summary>An outer wall of the old facility, 8 m along the piece's X, its inner face on the piece's line looking +Z, its concrete behind.</summary>
        OuterWall,
        /// <summary>The building's front over the blast gates as seen from the garage: the concrete filling the sewer's arch above them (in the gates' frame).</summary>
        Front,
        /// <summary>A room's lamp on its cord from the ceiling (and its light), over what the room is for.</summary>
        Lamp,
        /// <summary>What a room's people leave behind them, a set a room in <see cref="CampRoom"/>'s order (its papers, boots, washing, the dirt trodden in), laid out from the room's middle.</summary>
        TracesOperations,
        TracesServer,
        TracesBunkroom,
        TracesCommon,
        TracesGenerator,
        TracesWashroom,
        TracesOutfitting,
        TracesAirlock,
        TracesQuarters,

        // the stations' parts (CampPlan.StationParts): the outfitting room's rig …
        RigBare,
        RigBench,
        RigKeyboard,
        RigSeat,
        /// <summary>The radio station's desk: the valve receiver, the decoder, the mast behind it.</summary>
        RigRadio,
        RigDock,
        // … and its dispenser …
        DispenserDown,
        Dispenser,
        DispenserCoffee,
        DispenserTester,
        DispenserPress,
        // … the quarters' beds …
        Cot,
        Bunk,
        BunkCurtain,
        Locker,
        Heater,
        TvCrate,
        // … and the generator room's power
        Diesel,
        DieselCovered,
        ReactorFrame,
        ReactorPart,
        ReactorCooling,
        ReactorHood,
    }

    /// <summary>
    /// The bunker's rooms, each one cell of the hall (<see cref="CampPlan.Cell"/>); the outfitting room, where the team
    /// picks its classes and start items before it goes, is beside the airlock; the team sleeps in the bunkroom.
    /// </summary>
    public enum CampRoom : byte { Operations, Server, Bunkroom, Common, Generator, Washroom, Outfitting, Airlock, Quarters }

    /// <summary>One thing in the bunker (sewer-local): shown from camp stage <see cref="From"/> until (not at) <see cref="Until"/>.</summary>
    public struct CampPiece
    {
        public CampPieceKind Kind { get; init; }
        public Vector3 At { get; init; }
        public float Yaw { get; init; }
        public int From { get; init; }
        public int Until { get; init; }
        /// <summary>A lamp's or a bulb's: the share of its light it burns without (0: all of it burns).</summary>
        public float Dim { get; init; }
        public bool Shown(int stage) => stage >= From && stage < Until;
    }

    /// <summary>A part of a building's station at one level (in the plot's frame: its front +Z into the room).</summary>
    public readonly struct CampPart
    {
        public CampPieceKind Kind { get; init; }
        public Vector3 At { get; init; }
        public float Yaw { get; init; }
    }

    /// <summary>
    /// A building's place at its station (sewer-local): where one uses it (<see cref="At"/>, on the floor before the
    /// station: <see cref="CampStand"/> stands there) and its paper notice on the wall beside it (its face +Z into the room,
    /// its middle at the notice's height).
    /// </summary>
    public readonly struct CampStandSpot
    {
        public CampBuilding Building { get; init; }
        public Vector3 At { get; init; }
        public Pose Notice { get; init; }
    }

    /// <summary>
    /// Where a rescued person stands in the quarters (sewer-local, its face +Z): from the barracks' level
    /// <see cref="Level"/> on (<see cref="SewerLocation"/> puts a person there).
    /// </summary>
    public struct CampResident
    {
        public Pose Pose { get; init; }
        /// <summary>The building whose level brings it (the barracks).</summary>
        public CampBuilding Keeper { get; init; }
        /// <summary>The level it comes at.</summary>
        public int Level { get; init; }

        /// <summary>Whether it is in the bunker now.</summary>
        public bool Shown(System.Func<CampBuilding, int> level) => level(Keeper) >= Level;
    }

    /// <summary>
    /// The team's bunker in the run's first sewer (Docs/BunkerCamp.md; pure, unit tested): an old facility's building in
    /// the camp's hall (<see cref="SewerHall.MakeCamp"/>: x from the room's back wall toward the car's bay, z across, + left
    /// as one faces the bay) — each room's floor and ceiling, outer walls round the rooms and its front over the blast gates
    /// into the garage, the sewer's bay (the hall's tiles stand only there: <see cref="SewerCell"/>) — divided along the
    /// cell lines by partitions into nine small rooms that open into one another through wide doorless openings; only the
    /// washroom has a door. Looking at the bay: the outfitting room (the crew rig — the class — and the dispenser — the start
    /// item — side by side, the last thing before the gates), the airlock with the blast gates and the cordon before the
    /// car, the quarters (the barracks: bunks and the rescued personnel); the common room (the stove, the rug, the kitchen),
    /// the generator room (the reactor), the washroom; the operations room (the AI's terminal — the chief's errands — and
    /// the progress board), the server room (the AI's core), the bunkroom (the team's eight beds: each player's own, where
    /// they come in and sit while they pick their look — <see cref="Seat"/>). Each station grows a part per
    /// level (<see cref="StationParts"/>), used at its front with its notice on the wall beside it (<see cref="CampStand"/>);
    /// the AI and the rooms' life come with the camp's stage (<see cref="MetaRules.CampStage"/>). The same every run.
    /// </summary>
    public sealed class CampPlan
    {
        /// <summary>How many stages of the camp there are (0: the bare bunker … 3: lived in).</summary>
        public const int Stages = 4;
        /// <summary>Where the camp's hall begins (sewer-local x): the pieces are placed from there.</summary>
        public float HubX { get; private set; }
        /// <summary>Each building's plot (sewer-local; its front, +Z, into its room), in <see cref="CampBuilding"/>'s order.</summary>
        public readonly List<(CampBuilding building, Vector3 at, float yaw)> Buildings = new();
        /// <summary>Each building's place at its station: where it is used and its notice, in <see cref="CampBuilding"/>'s order.</summary>
        public readonly List<CampStandSpot> Stands = new();
        /// <summary>Where the progress board hangs: on the operations room's far wall, its face (+Z) into the room.</summary>
        public Pose Board { get; private set; }
        /// <summary>The AI's terminal (<see cref="CampChief"/>: the errands): against the operations room's side wall, its front (+Z) into the room.</summary>
        public Pose Chief { get; private set; }
        /// <summary>The team's beds in the bunkroom (sewer-local, on the floor; the bed's front +Z, the side one sits on, into the room), one per player.</summary>
        public readonly List<(Vector3 at, float yaw)> Beds = new();
        public readonly List<CampPiece> Pieces = new();
        /// <summary>The rescued personnel in the quarters, by the barracks' level.</summary>
        public readonly List<CampResident> Residents = new();
        /// <summary>A plot's half size: a station's parts stay round it.</summary>
        public const float PlotHalf = 2.5f;
        /// <summary>
        /// The beds (one per player: <see cref="SeatOf"/>), the mattress top one sits on (the sitter's hips), how far in front
        /// of the bed's middle one sits on its edge, and how far out a player who got up stands.
        /// </summary>
        public const int Seats = 8;
        public const float SeatTop = 0.5f, SitOff = 0.18f, StandOff = 1.05f;
        /// <summary>A bed's ground in its own frame (bunker_crew_bed: 1.98 × 0.90 m, the bricks under its head at -Z's back corner, the shelf at the head).</summary>
        public static readonly Rect BedFootprint = Rect.MinMaxRect(-1.02f, -0.52f, 1.13f, 0.48f);
        /// <summary>The cordon's half length and the gap in its middle a person passes (half of it): the van is 2.4 m wide.</summary>
        public const float CordonHalf = 3.55f, CordonGap = 0.6f;
        /// <summary>The cordon's line across the airlock before the blast gates (hall-local x), a little inside the room.</summary>
        public static readonly float CordonX = SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength - 0.8f;
        /// <summary>The blast gates' line (hall-local x): the room's far opening to the bay.</summary>
        public static readonly float GateX = SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength + 0.2f;
        /// <summary>How far the gates' frame stands into the airlock from their line (bunker_shell.py: the airlock-side ring).</summary>
        public const float GateFrame = 0.31f;
        /// <summary>A partition's half thickness: a room's floor ends this far from its line.</summary>
        public const float WallHalf = 0.1f;
        /// <summary>A partition's wide opening (in its middle) and the washroom's door.</summary>
        public const float OpeningWidth = 3.2f, OpeningHeight = 2.4f, DoorWidth = 0.9f, WallHeight = 3.2f;
        /// <summary>The camp stage the washroom opens at (its door shut before).</summary>
        public const int WashroomFrom = 2;
        /// <summary>The car's ground (hall-local, x → Rect.x, z → Rect.y): the bay, kept clear of the bunker.</summary>
        public static readonly Rect[] CarWays =
        {
            Rect.MinMaxRect(SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, -SewerHall.Cell / 2f,
                SewerHall.Wall + SewerHall.Cell * (SewerHall.CampLength + SewerHall.CampBay), SewerHall.Cell / 2f),
        };
        /// <summary>The room's inner faces (hall-local): x from the back wall to the far one, z between the side walls.</summary>
        public static readonly Rect Inside = Rect.MinMaxRect(SewerHall.Wall, -SewerHall.Cell * SewerHall.CampWidth / 2f,
            SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, SewerHall.Cell * SewerHall.CampWidth / 2f);

        /// <summary>A room's cell of the hall (along: 0 the back row … 2 by the bay; across: +1 left, 0 middle, −1 right).</summary>
        public static Vector2Int Cell(CampRoom room) => new((int)room / 3, 1 - (int)room % 3);

        /// <summary>A room's whole cell between the cell lines (hall-local, x → Rect.x, z → Rect.y).</summary>
        public static Rect CellArea(CampRoom room)
        {
            var m = SewerHall.CellCentre(Cell(room));
            return new Rect(m.x - SewerHall.Cell / 2f, m.z - SewerHall.Cell / 2f, SewerHall.Cell, SewerHall.Cell);
        }

        /// <summary>
        /// A room's floor (hall-local, x → Rect.x, z → Rect.y): its cell, less a partition's half where it meets another
        /// room (and the blast gates' frame at the airlock's far side).
        /// </summary>
        public static Rect Floor(CampRoom room)
        {
            var c = Cell(room);
            var r = CellArea(room);
            float In(bool partition) => partition ? WallHalf : 0f;
            bool last = c.x == SewerHall.CampLength - 1;
            float xMax = !last ? r.xMax - WallHalf : c.y == 0 ? GateX - GateFrame : r.xMax;
            return Rect.MinMaxRect(r.xMin + In(c.x > 0), r.yMin + In(c.y > -1), xMax, r.yMax - In(c.y < 1));
        }

        /// <summary>Whether a cell of the camp's hall is the sewer's (the car's bay) — the hall's tiles stand there; the building's cells have the bunker's own.</summary>
        public static bool SewerCell(Vector2Int cell) => cell.x >= SewerHall.CampLength;

        /// <summary>Whether the hall's column at a corner stands: only round the bay past the building's front (the building has walls, not columns; the front's own corners would poke into the rooms beside the airlock).</summary>
        public static bool SewerCorner(Vector2Int corner) =>
            corner.x > SewerHall.CampBayFirst.x && corner.x <= SewerHall.CampBayLast.x + 1 && (corner.y == 0 || corner.y == 1);

        /// <summary>Whether a hall-local point (a lamp, an arch) is in the sewer, past the building's front.</summary>
        public static bool InSewer(Vector3 hallLocal) => hallLocal.x > Inside.xMax + 0.01f;

        /// <summary>The room a hall-local point is in (null outside the bunker's room).</summary>
        public static CampRoom? RoomAt(Vector2 p)
        {
            for (int i = 0; i < 9; i++)
                if (CellArea((CampRoom)i).Contains(p)) return (CampRoom)i;
            return null;
        }

        /// <summary>How a partition lets one through: the wide opening, the washroom's door (shut or open), or not at all (0).</summary>
        public static float Passage(CampPieceKind wall) => wall switch
        {
            CampPieceKind.WallBlocks or CampPieceKind.WallPlywood or CampPieceKind.WallSteel => OpeningWidth,
            CampPieceKind.WallWashroomOpen => DoorWidth,
            _ => 0f,
        };

        /// <summary>Whether a piece is a partition (it stands on a cell line, 8 m long along its X).</summary>
        public static bool IsWall(CampPieceKind kind) => kind <= CampPieceKind.WallWashroomOpen;

        /// <summary>
        /// The ground a piece takes (its own frame, Unity axes: x → Rect.x, its front +Z → Rect.y; measured from its model);
        /// empty for what hangs on a wall or over the floor, lies flat, shares a partition's place or is checked apart.
        /// </summary>
        public static Rect Footprint(CampPieceKind kind) => kind switch
        {
            CampPieceKind.Stove => Rect.MinMaxRect(-0.31f, -0.5f, 0.31f, 0.52f),
            CampPieceKind.SeatSofa => Rect.MinMaxRect(-0.42f, -0.43f, 0.44f, 0.44f),
            CampPieceKind.SeatCar => Rect.MinMaxRect(-0.3f, -0.54f, 0.27f, 0.26f),
            CampPieceKind.SeatTyres => Rect.MinMaxRect(-0.35f, -0.33f, 0.32f, 0.33f),
            CampPieceKind.Kitchen => Rect.MinMaxRect(-1.33f, -0.46f, 1.33f, 0.34f),
            CampPieceKind.LongTable => Rect.MinMaxRect(-1.0f, -0.43f, 1.0f, 0.43f),
            CampPieceKind.Crates => Rect.MinMaxRect(-0.61f, -0.43f, 0.61f, 0.43f),
            CampPieceKind.Jerrycans => Rect.MinMaxRect(-0.73f, -0.36f, 0.65f, 0.51f),
            CampPieceKind.Workbench => Rect.MinMaxRect(-0.83f, -0.34f, 0.83f, 0.48f),
            CampPieceKind.WallShelf => Rect.MinMaxRect(-0.6f, -0.02f, 0.6f, 0.25f),
            CampPieceKind.SupplyShelf => Rect.MinMaxRect(-0.62f, -0.31f, 0.63f, 0.29f),
            CampPieceKind.AiCore => Rect.MinMaxRect(-0.98f, -0.46f, 1.6f, 0.3f),
            CampPieceKind.AiCabinet => Rect.MinMaxRect(-0.82f, -0.48f, 1.7f, 0.58f),
            CampPieceKind.AiRack => Rect.MinMaxRect(-0.48f, -0.3f, 1.01f, 0.25f),
            CampPieceKind.AiRackLeft => Rect.MinMaxRect(-1.01f, -0.3f, 0.48f, 0.25f),
            CampPieceKind.AiTape => Rect.MinMaxRect(-0.32f, -0.35f, 0.38f, 0.8f),
            CampPieceKind.OpsScreens => Rect.MinMaxRect(-0.88f, -0.09f, 0.61f, 0.37f),
            CampPieceKind.OpsMonitorRack => Rect.MinMaxRect(-0.46f, -0.27f, 0.73f, 0.23f),
            CampPieceKind.OpsMapTable => Rect.MinMaxRect(-1.07f, -0.44f, 1.21f, 0.44f),
            CampPieceKind.ToiletCubicle => Rect.MinMaxRect(-0.57f, -1.0f, 0.57f, 0.86f),
            CampPieceKind.ShowerCubicle => Rect.MinMaxRect(-0.57f, -0.56f, 0.57f, 0.61f),
            CampPieceKind.RigBare => Rect.MinMaxRect(-0.94f, -0.35f, 0.76f, 1.08f),
            CampPieceKind.RigBench => Rect.MinMaxRect(-0.53f, -0.35f, 0.53f, 0.4f),
            CampPieceKind.RigKeyboard => Rect.MinMaxRect(-0.53f, -0.35f, 0.45f, 0.38f),
            CampPieceKind.RigSeat => Rect.MinMaxRect(-0.53f, -0.41f, 0.53f, 0.38f),
            CampPieceKind.RigRadio => Rect.MinMaxRect(-1.09f, -0.4f, 0.49f, 0.38f),
            CampPieceKind.RigDock => Rect.MinMaxRect(-0.52f, -0.42f, 0.45f, 0.37f),
            CampPieceKind.DispenserDown => Rect.MinMaxRect(-0.93f, -0.67f, 1.04f, 1.09f),
            CampPieceKind.Dispenser => Rect.MinMaxRect(-0.55f, -0.47f, 0.57f, 0.47f),
            CampPieceKind.DispenserCoffee => Rect.MinMaxRect(-0.89f, -0.27f, -0.48f, 0.24f),
            CampPieceKind.DispenserPress => Rect.MinMaxRect(-1.55f, -0.37f, -0.55f, 0.3f), // (its chute runs over the machine)
            CampPieceKind.Cot => Rect.MinMaxRect(-0.98f, -0.34f, 1.5f, 0.34f),
            CampPieceKind.Bunk => Rect.MinMaxRect(-1.11f, -0.61f, 1.11f, 0.83f),
            CampPieceKind.Locker => Rect.MinMaxRect(-0.31f, -0.26f, 0.32f, 0.29f),
            CampPieceKind.Heater => Rect.MinMaxRect(-0.3f, -0.23f, 0.22f, 0.17f),
            CampPieceKind.TvCrate => Rect.MinMaxRect(-0.26f, -0.31f, 0.26f, 0.19f),
            CampPieceKind.Diesel => Rect.MinMaxRect(-0.61f, -0.69f, 1.17f, 0.53f),
            CampPieceKind.DieselCovered => Rect.MinMaxRect(-0.65f, -0.69f, 1.08f, 0.77f),
            CampPieceKind.ReactorFrame => Rect.MinMaxRect(-1.37f, -0.69f, 1.2f, 0.65f),
            CampPieceKind.ReactorCooling => Rect.MinMaxRect(0.92f, -0.39f, 2.01f, 0.06f),
            _ => Rect.zero,
        };

        /// <summary>
        /// What of a room's traces one does not walk through (boxes of papers, packed bags, the split wood, the crate
        /// before the sofa): on the ground from the room's middle, x toward the bay and z across, and how high
        /// (the model: Tools/Blender/bunker_traces.py).
        /// </summary>
        public static (Rect ground, float height)[] TraceSolids(CampRoom room) => room switch
        {
            CampRoom.Operations => new[] { (Rect.MinMaxRect(-3.83f, -3.26f, -3.4f, -2.34f), 0.4f) },
            CampRoom.Server => new[] { (Rect.MinMaxRect(2.52f, -3.65f, 2.98f, -3.25f), 0.35f) },
            CampRoom.Bunkroom => new[] { (Rect.MinMaxRect(-0.21f, -3.72f, 0.12f, -3.38f), 0.6f) },
            CampRoom.Common => new[] { (Rect.MinMaxRect(0.56f, 3.55f, 1.12f, 3.88f), 0.38f), (Rect.MinMaxRect(-2.49f, -3.27f, -2.01f, -2.63f), 0.41f) },
            CampRoom.Outfitting => new[] { (Rect.MinMaxRect(2.36f, -3.74f, 3.78f, -3.27f), 0.5f) },
            CampRoom.Quarters => new[] { (Rect.MinMaxRect(3.42f, -0.8f, 3.78f, -0.4f), 0.6f) },
            _ => System.Array.Empty<(Rect, float)>(),
        };

        /// <summary>A footprint (<see cref="Footprint"/>) set at <paramref name="at"/> turned by <paramref name="yaw"/> (a multiple of 90°), on the hall's ground.</summary>
        public static Rect Ground(Rect local, Vector3 at, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            var a = q * new Vector3(local.xMin, 0f, local.yMin);
            var b = q * new Vector3(local.xMax, 0f, local.yMax);
            return Rect.MinMaxRect(at.x + Mathf.Min(a.x, b.x), at.z + Mathf.Min(a.z, b.z), at.x + Mathf.Max(a.x, b.x), at.z + Mathf.Max(a.z, b.z));
        }

        /// <summary>Which bed a player has (the same on every peer: the order they joined in).</summary>
        public static int SeatOf(ulong clientId) => (int)(clientId % Seats);

        /// <summary>The way out of a bed into the room (its front, the side one sits on).</summary>
        public Vector3 BedFront(int seat) => Quaternion.Euler(0f, Beds[Mod(seat)].yaw, 0f) * Vector3.forward;

        static int Mod(int seat) => (seat % Seats + Seats) % Seats;

        /// <summary>Where one sits on a bed's edge (sewer-local, on the ground under the hips) and their turn: facing out into the room.</summary>
        public (Vector3 at, float yaw) Seat(int seat)
        {
            var (at, yaw) = Beds[Mod(seat)];
            return (at + BedFront(seat) * SitOff, yaw);
        }

        /// <summary>Where a player comes in and stands up from their bed: in front of it, facing out into the room.</summary>
        public (Vector3 at, float yaw) StandBy(int seat)
        {
            var (at, yaw) = Beds[Mod(seat)];
            return (at + BedFront(seat) * StandOff + Vector3.up * 0.05f, yaw);
        }

        /// <summary>
        /// The parts of <paramref name="b"/>'s station at <paramref name="level"/> (all of them, not what the level adds), in
        /// its plot's frame: the crew room's rig of tool bays (a bare frame, then a bay per class), the dispenser (fallen,
        /// then upright with an add-on per level), the quarters' beds (a cot, then bunks, lockers, a heater, a TV), the
        /// radio station (its parts in crates, then a desk with the valve set, more receivers, a tape cabinet, loudspeakers), the
        /// reactor (a diesel beside the frame, a part in a cradle per part handed in, the cooling at two, the hood and the
        /// diesel covered at three).
        /// </summary>
        public static List<CampPart> StationParts(CampBuilding b, int level)
        {
            var parts = new List<CampPart>();
            void Put(CampPieceKind kind, float x, float z, float yaw = 0f, float y = 0f) =>
                parts.Add(new CampPart { Kind = kind, At = new Vector3(x, y, z), Yaw = yaw });
            switch (b)
            {
                case CampBuilding.Hr:
                {
                    // the rig against the room's back wall, a bay per class from the left
                    const float rigZ = -2.3f;
                    float Bay(int n) => -(n - 1.5f) * 0.9f; // (the model's X is mirrored on import)
                    if (level == 0) { Put(CampPieceKind.RigBare, Bay(1), rigZ); break; }
                    var bays = new[] { CampPieceKind.RigBench, CampPieceKind.RigKeyboard, CampPieceKind.RigDock };
                    for (int n = 0; n < Mathf.Min(level, bays.Length); n++) Put(bays[n], Bay(n), rigZ);
                    if (level >= 2) Put(CampPieceKind.RigSeat, Bay(1), rigZ + 1.5f, 180f); // facing the keyboard, 0.75 m of floor between
                    break;
                }
                case CampBuilding.Storehouse:
                {
                    const float machineZ = -2.22f;
                    if (level == 0) { Put(CampPieceKind.DispenserDown, 0f, -1.2f); break; }
                    Put(CampPieceKind.Dispenser, 0f, machineZ);
                    Put(CampPieceKind.SupplyShelf, 1.35f, machineZ); // (where the press's chute expects it)
                    if (level >= 2) Put(CampPieceKind.DispenserCoffee, 0f, machineZ);
                    if (level >= 3) Put(CampPieceKind.DispenserTester, 0f, machineZ);
                    if (level >= 4) Put(CampPieceKind.DispenserPress, 0f, machineZ);
                    break;
                }
                case CampBuilding.Barracks:
                {
                    const float bunkZ = -2.086f, lockerX = -3.636f;
                    if (level == 0) { Put(CampPieceKind.Cot, 0f, -2.353f); break; }
                    var bunks = level >= 2 ? new[] { 0f, -2.4f, 2.4f } : new[] { 0f };
                    foreach (float x in bunks)
                    {
                        Put(CampPieceKind.Bunk, x, bunkZ);
                        if (level >= 2) Put(CampPieceKind.BunkCurtain, x, bunkZ);
                    }
                    Put(CampPieceKind.Locker, lockerX, 2.3f, 90f);
                    if (level >= 2) Put(CampPieceKind.Heater, 3.76f, 1.8f, -90f);
                    if (level >= 3)
                    {
                        Put(CampPieceKind.Locker, lockerX, 2.95f, 90f);
                        Put(CampPieceKind.Locker, lockerX, 3.6f, 90f);
                        Put(CampPieceKind.TvCrate, 3.686f, 3.7f, -90f);
                    }
                    break;
                }
                case CampBuilding.Radio:
                {
                    // along the room's outer wall: the parts in their crates, then the desk with the valve set and its mast, a stand
                    // of receivers beside it, a tape cabinet, the loudspeakers over them
                    const float backZ = -2.3f;
                    if (level == 0) { Put(CampPieceKind.Crates, 1.1f, backZ + 0.1f); break; }
                    Put(CampPieceKind.RigRadio, 1.4f, backZ);
                    if (level >= 2) Put(CampPieceKind.OpsMonitorRack, -0.45f, backZ - 0.05f);
                    if (level >= 3) Put(CampPieceKind.AiTape, -1.35f, backZ);
                    if (level >= 4)
                    {
                        Put(CampPieceKind.Speaker, 0.35f, -2.51f);
                        Put(CampPieceKind.Speaker, -0.95f, -2.51f);
                    }
                    break;
                }
                default:
                {
                    // the frame against the room's back wall, the diesel beside it; a part per cradle (bunker_power.py CRADLES, SEAT)
                    const float frameZ = -1.75f;
                    Put(CampPieceKind.ReactorFrame, 0f, frameZ);
                    float[] cradles = { 0.6f, 0f, -0.6f };
                    for (int k = 0; k < Mathf.Min(level, cradles.Length); k++) Put(CampPieceKind.ReactorPart, cradles[k], frameZ + 0.27f, 0f, 0.4f);
                    if (level >= 2) Put(CampPieceKind.ReactorCooling, 0f, frameZ);
                    if (level >= 3) Put(CampPieceKind.ReactorHood, 0f, frameZ);
                    Put(level >= 3 ? CampPieceKind.DieselCovered : CampPieceKind.Diesel, -2.75f, frameZ);
                    break;
                }
            }
            return parts;
        }

        /// <summary>The bunker in a sewer whose hall begins at <paramref name="hubX"/> (sewer-local x).</summary>
        public static CampPlan Make(float hubX)
        {
            var p = new CampPlan { HubX = hubX };
            var hub = new Vector3(hubX, 0f, 0f);
            // hall-local: x toward the bay, z across (+ left)
            void Add(CampPieceKind kind, float x, float z, float yaw, int from = 0, int until = Stages, float y = 0f, float dim = 0f) =>
                p.Pieces.Add(new CampPiece { Kind = kind, At = hub + new Vector3(x, y, z), Yaw = yaw, From = from, Until = until, Dim = dim });
            void Rescued(float x, float z, int level) =>
                p.Residents.Add(new CampResident { Pose = new Pose(hub + new Vector3(x, 0f, z), Quaternion.identity), Keeper = CampBuilding.Barracks, Level = level });
            // a station on its plot, where it is used and its notice on the wall (all hall-local)
            void Plot(CampBuilding b, float x, float z, float yaw, Vector2 use, Vector3 notice, float noticeYaw)
            {
                p.Buildings.Add((b, hub + new Vector3(x, 0f, z), yaw));
                p.Stands.Add(new CampStandSpot
                {
                    Building = b, At = hub + new Vector3(use.x, 0.02f, use.y),
                    Notice = new Pose(hub + notice, Quaternion.Euler(0f, noticeYaw, 0f)),
                });
            }
            // the outfitting room by the airlock: the crew rig against its outer wall, used at its first bays, and the
            // dispenser against the front wall, used at its hatch — the classes and the start items picked side by side (and the radios
            // at the station between them)
            Plot(CampBuilding.Hr, 19.6f, 9.29f, 180f, new Vector2(19.15f, 11.0f), new Vector3(16.745f, 1.55f, 10.75f), 90f);
            Plot(CampBuilding.Storehouse, 21.89f, 7.0f, -90f, new Vector2(23.5f, 7.0f), new Vector3(24.585f, 1.55f, 9.9f), -90f);
            Plot(CampBuilding.Barracks, 20.6f, -9.29f, 0f, new Vector2(24.0f, -6.1f), new Vector3(24.585f, 1.6f, -6.6f), -90f); // the quarters, by the bay on the right
            Plot(CampBuilding.Reactor, 11.2f, 0f, 90f, new Vector2(9.4f, -2.9f), new Vector3(8.745f, 1.6f, -2.9f), 90f);      // the generator room in the middle
            Plot(CampBuilding.Radio, 22.6f, 9.29f, 180f, new Vector2(21.4f, 11.0f), new Vector3(24.585f, 1.55f, 11.15f), -90f);      // the radio station: beside the crew rig, along the same wall
            p.Board = new Pose(hub + new Vector3(0.647f, 0f, 8.0f), Quaternion.Euler(0f, 90f, 0f));
            p.Chief = new Pose(hub + new Vector3(3.0f, 0f, 11.576f), Quaternion.Euler(0f, 180f, 0f));
            // the bunkroom: three beds along each side wall, two along the back between them, each its side to the room
            foreach (var (x, z, yaw) in new (float, float, float)[]
                     {
                         (1.15f, -10.45f, 90f), (1.15f, -8.0f, 90f), (1.15f, -5.55f, 90f),
                         (3.25f, -11.45f, 0f), (5.75f, -11.45f, 0f),
                         (7.95f, -10.45f, -90f), (7.95f, -8.0f, -90f), (7.95f, -5.55f, -90f),
                     })
                p.Beds.Add((hub + new Vector3(x, 0f, z), yaw));

            // the old facility: each room's floor and ceiling, the outer walls round the rooms (all but the airlock's far
            // side, where the blast gates are) and the front over the gates, seen from the garage
            for (int r = 0; r < 9; r++)
            {
                var room = (CampRoom)r;
                var c = Cell(room);
                var m = SewerHall.CellCentre(c);
                var area = CellArea(room);
                Add(CampPieceKind.Floor, m.x, m.z, 0f);
                Add(CampPieceKind.Ceiling, m.x, m.z, 0f);
                Add((CampPieceKind)((int)CampPieceKind.TracesOperations + r), m.x, m.z, 0f);
                if (c.x == 0) Add(CampPieceKind.OuterWall, area.xMin, m.z, 90f);
                if (c.x == SewerHall.CampLength - 1 && room != CampRoom.Airlock) Add(CampPieceKind.OuterWall, area.xMax, m.z, -90f);
                if (c.y == 1) Add(CampPieceKind.OuterWall, m.x, area.yMax, 180f);
                if (c.y == -1) Add(CampPieceKind.OuterWall, m.x, area.yMin, 0f);
            }
            Add(CampPieceKind.Front, GateX, 0f, -90f);
            // each room's lamp hangs over what the room is for, not over the middle of its floor: the light lies on the bench
            // and the way there, the far corners are left to what else glows (the user, 2026-12-29: no contrast)
            void Lamp(float x, float z, float dim = 0f) =>
                p.Pieces.Add(new CampPiece { Kind = CampPieceKind.Lamp, At = hub + new Vector3(x, 0f, z), Until = Stages, Dim = dim });
            Lamp(2.4f, 9.3f);           // operations: the map table, the board and the terminal round it
            Lamp(7.2f, -1.9f, 0.15f);   // server: the workbench; the AI across the room stands in its own light
            Lamp(4.6f, -8.8f, 0.4f);    // bunkroom: people sleep here
            Lamp(14.4f, 10.2f, 0.15f);  // common: the long table; the stove and the string lights have the rest
            Lamp(10.6f, -0.5f);         // generator: before the reactor's frame
            Lamp(11.4f, -9.3f, 0.3f);   // washroom: before the cubicles
            Lamp(21.0f, 10.5f);         // outfitting: before the rig and the radio, the dispenser at its edge
            Lamp(20.4f, 0.3f, 0.25f);   // airlock: the way to the gates (beside the conduit, not through it)
            Lamp(20.6f, -9.7f, 0.3f);   // quarters: before the bunks
            Add(CampPieceKind.Bulb, GateX + 0.21f, 0f, 0f, y: 1.0f);                  // over the gates, lighting the garage
            Add(CampPieceKind.Camera, GateX + 0.21f, -2.4f, 90f, 1, y: 1.3f);       // the AI's eye on the car

            // the partitions on the cell lines (yaw 0: along x, 90: along z), each room open to its neighbours but the
            // washroom (its one door from the generator room) and the server room's wall behind the reactor
            Add(CampPieceKind.WallBlocks, 4.6f, 4f, 0f);        // operations | server
            Add(CampPieceKind.WallPlywood, 12.6f, 4f, 0f);      // common | generator
            Add(CampPieceKind.WallSteel, 20.6f, 4f, 0f);        // outfitting | airlock
            Add(CampPieceKind.WallBlocks, 4.6f, -4f, 0f);       // server | bunkroom
            Add(CampPieceKind.WallWashroom, 12.6f, -4f, 180f, 0, WashroomFrom); // generator | washroom: the door opens into the washroom
            Add(CampPieceKind.WallWashroomOpen, 12.6f, -4f, 180f, WashroomFrom);
            Add(CampPieceKind.WallPlywood, 20.6f, -4f, 0f);     // airlock | quarters
            Add(CampPieceKind.WallSteel, 8.6f, 8f, 90f);        // operations | common
            Add(CampPieceKind.WallSolid, 8.6f, 0f, 90f);        // server | generator: the reactor's back
            Add(CampPieceKind.WallSolid, 8.6f, -8f, 90f);       // bunkroom | washroom
            Add(CampPieceKind.WallBlocks, 16.6f, 8f, 90f);      // common | outfitting
            Add(CampPieceKind.WallSteel, 16.6f, 0f, 90f);       // generator | airlock
            Add(CampPieceKind.WallSolid, 16.6f, -8f, 90f);      // washroom | quarters
            // the gates and the cordon before the car
            Add(CampPieceKind.BlastGate, GateX, 0f, -90f);
            Add(CampPieceKind.Cordon, CordonX, 0f, 90f);

            // the common room: the rug before the stove (its flue up the outer wall), old seats round it in the corners clear of
            // the openings, the kitchen beside it, the AI's voice; then its life
            Add(CampPieceKind.Stove, 12.6f, 11.38f, 180f);
            Add(CampPieceKind.Rug, 12.6f, 7.25f, 0f);
            Add(CampPieceKind.SeatSofa, 9.45f, 5.0f, 90f);
            Add(CampPieceKind.SeatCar, 10.3f, 9.95f, 180f);
            Add(CampPieceKind.SeatTyres, 14.8f, 9.95f, 180f);
            Add(CampPieceKind.Jerrycans, 16.0f, 5.2f, -90f);
            Add(CampPieceKind.Speaker, 14.6f, 11.8f, 180f);
            Add(CampPieceKind.Kitchen, 10.36f, 11.54f, 180f, 1);
            Add(CampPieceKind.StringLights, 12.6f, 7.25f, 0f, 1);
            Add(CampPieceKind.LongTable, 14.9f, 11.0f, 0f, 2);
            // the server room: the AI's core growing with the camp
            Add(CampPieceKind.AiCore, 1.075f, 0.3f, 90f, 0, 3);
            Add(CampPieceKind.AiCabinet, 1.075f, 0.3f, 90f, 3);
            Add(CampPieceKind.AiTray, 1.075f, 0.3f, 90f);
            Add(CampPieceKind.AiRack, 0.91f, 2.6f, 90f, 1);
            Add(CampPieceKind.AiRackLeft, 0.91f, -2.4f, 90f, 2);
            Add(CampPieceKind.AiMonitors, 1.075f, 0.3f, 90f, 2);
            Add(CampPieceKind.AiTape, 2.1f, -3.553f, 0f, 2);
            // the operations room round the AI's terminal and the board on its back wall; the AI's voice in the outfitting room too
            Add(CampPieceKind.Speaker, 8.425f, 10.8f, -90f);
            Add(CampPieceKind.Speaker, 16.9f, 10.8f, 90f);
            Add(CampPieceKind.OpsScreens, 4.6f, 11.901f, 180f, 1);
            Add(CampPieceKind.OpsMonitorRack, 0.875f, 10.3f, 90f, 2);
            Add(CampPieceKind.OpsMapTable, 2.9f, 8.0f, -90f, 3);
            // the airlock, the generator room, the server room, the outfitting room, the washroom: what the team keeps there
            Add(CampPieceKind.Crates, 17.55f, 3.15f, 0f);
            Add(CampPieceKind.Jerrycans, 17.6f, -3.2f, 0f);
            Add(CampPieceKind.Bulb, 23.4f, 3.9f, 90f, dim: 0.5f);
            Add(CampPieceKind.Jerrycans, 10.9f, 3.35f, 180f);
            Add(CampPieceKind.Bulb, 14.6f, -3.9f, -90f, dim: 0.65f); // (a second light, not the room's: it washed the reactor's room white)
            Add(CampPieceKind.Workbench, 8.08f, -2.0f, -90f);              // the server room, against the reactor's wall
            Add(CampPieceKind.WallShelf, 8.477f, -0.2f, -90f, 1);
            Add(CampPieceKind.SupplyShelf, 17.02f, 5.1f, 90f, 1);          // the outfitting room, by the airlock's opening
            Add(CampPieceKind.ToiletCubicle, 10.0f, -10.996f, 0f);
            Add(CampPieceKind.ShowerCubicle, 11.5f, -11.437f, 0f);
            Add(CampPieceKind.Jerrycans, 15.5f, -11.6f, 0f);
            Add(CampPieceKind.WallShelf, 16.485f, -8.0f, -90f, WashroomFrom);
            // the AI's eyes in every room but the washroom from stage 1
            Add(CampPieceKind.Camera, 8.82f, 10.6f, 90f, 1);    // common
            Add(CampPieceKind.Camera, 15.4f, 3.78f, 180f, 1);   // generator
            Add(CampPieceKind.Camera, 1.9f, 3.78f, 180f, 1);    // server
            Add(CampPieceKind.Camera, 0.72f, 11.0f, 90f, 1);    // operations
            Add(CampPieceKind.Camera, 1.8f, -11.88f, 0f, 1);    // bunkroom
            Add(CampPieceKind.Camera, 24.48f, -8.5f, -90f, 1);  // quarters
            Add(CampPieceKind.Camera, 24.48f, 5.2f, -90f, 1);   // outfitting
            Add(CampPieceKind.Camera, 16.82f, -2.6f, 90f, 1);   // airlock

            // the rescued personnel in the quarters: more with the barracks' level
            Rescued(20.6f, -9.9f, 1);
            Rescued(18.2f, -9.9f, 2);
            Rescued(23.0f, -9.9f, 3);
            return p;
        }
    }
}
