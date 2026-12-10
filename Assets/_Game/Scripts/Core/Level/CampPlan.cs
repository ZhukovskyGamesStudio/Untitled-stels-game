using System.Collections.Generic;
using Stealth.Game;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What stands in the camp of survivors besides its buildings (a prefab each: SewerLocation.CampKit.Pieces, in this order).</summary>
    public enum CampPieceKind : byte
    {
        /// <summary>A small ridge tent someone sleeps in.</summary>
        TentSmall,
        /// <summary>A big wall tent.</summary>
        TentBig,
        /// <summary>A tarp on four poles over crates and a barrel.</summary>
        Canopy,
        /// <summary>A barrel with a fire in it (and its light).</summary>
        FireBarrel,
        /// <summary>A wire of bulbs between two poles, 6 m along the piece's X (and its lights).</summary>
        Garland,
        /// <summary>A long table with benches.</summary>
        Table,
        /// <summary>A floor of pallets under a tent.</summary>
        Deck,
        /// <summary>A raised bed of greens under a grow lamp.</summary>
        Garden,
        /// <summary>A stack of crates.</summary>
        Crates,
        /// <summary>A few barrels.</summary>
        Barrels,
        /// <summary>A row of crates, 7 m along the piece's X with a gap in the middle a person passes and the car does not.</summary>
        Cordon,
        /// <summary>The campfire newcomers sit round (and its light).</summary>
        Campfire,
        /// <summary>A wooden chair (its seat's front +Z).</summary>
        Chair,
        /// <summary>A rack of food and goods, 2 m along the piece's X.</summary>
        Rack,
    }

    /// <summary>
    /// One thing in the camp (sewer-local): shown from camp stage <see cref="From"/> until (not at) <see cref="Until"/> — or,
    /// a thing of a building (<see cref="OfBuilding"/>: the storehouse's tables and racks), from that building's level
    /// <see cref="From"/> on.
    /// </summary>
    public struct CampPiece
    {
        public CampPieceKind Kind { get; init; }
        public Vector3 At { get; init; }
        public float Yaw { get; init; }
        public int From { get; init; }
        public int Until { get; init; }
        /// <summary>Shown by <see cref="Building"/>'s level, not by the camp's stage.</summary>
        public bool OfBuilding { get; init; }
        public CampBuilding Building { get; init; }
        public bool Shown(int stage, System.Func<CampBuilding, int> level) =>
            OfBuilding ? level(Building) >= From : stage >= From && stage < Until;
        /// <summary>The ground the piece takes (a circle round <see cref="At"/>); 0: it stands under or over others (a deck, a garland's wire) or is checked apart (the cordon).</summary>
        public float Radius => Kind switch
        {
            CampPieceKind.TentSmall => 1.3f,
            CampPieceKind.TentBig => 2.4f,
            CampPieceKind.Canopy => 1.8f,
            CampPieceKind.FireBarrel => 0.4f,
            CampPieceKind.Table => 1.3f,
            CampPieceKind.Garden => 1.2f,
            CampPieceKind.Crates => 0.75f,
            CampPieceKind.Barrels => 0.75f,
            CampPieceKind.Campfire => 0.8f,
            CampPieceKind.Chair => 0.35f,
            CampPieceKind.Rack => 1.0f,
            _ => 0f,
        };
    }

    /// <summary>
    /// Where a resident of the camp stands (sewer-local, its face +Z) and when: from a camp stage on, or — the keeper of a
    /// building, by its stand — once the building is built (M9: <see cref="SewerLocation"/> puts a person there).
    /// </summary>
    public struct CampResident
    {
        public Pose Pose { get; init; }
        /// <summary>The camp stage it comes at (not a keeper's).</summary>
        public int From { get; init; }
        /// <summary>Squatting (warming its hands at a fire) instead of standing.</summary>
        public bool Crouch { get; init; }
        /// <summary>Sitting on a bench (its <see cref="Pose"/> on the bench's top, facing the table) instead of standing.</summary>
        public bool Seated { get; init; }
        /// <summary>The building it keeps (shown once that is built), −1: a resident of the camp.</summary>
        public int Keeper { get; init; }

        /// <summary>Whether it is in the camp now: its stage reached, or its building built.</summary>
        public bool Shown(int stage, System.Func<CampBuilding, int> level) =>
            Keeper >= 0 ? level((CampBuilding)Keeper) > 0 : stage >= From;
    }

    /// <summary>
    /// The camp of survivors in the run's first sewer (Docs/Metaprogression.md; pure, unit tested), laid out from the user's
    /// sketch (2026-12-04) in the camp's hall (<see cref="SewerHall.MakeCamp"/>: x from the room's back wall toward the car's
    /// bay, z across, + left as one faces the bay): the car in its bay behind a cordon of crates; by the bay on the left the
    /// progress board with crates and chairs round it (the planning centre to come), on the right the barracks' tents
    /// (the sleeping quarters); the campfire newcomers sit round on the left in the middle (<see cref="Seat"/>); the reactor
    /// in the middle among the four columns; the food storehouse at the back on the right with its tables and racks (more
    /// with its level), the HR tent (the research post) at the back on the left with the chief beside it. Each building's
    /// plot has its stand in front (<see cref="CampStand"/>); the camp's life — tents, fires, garlands, a table, a garden —
    /// comes with the stage of how lived-in it is (<see cref="MetaRules.CampStage"/>), and its people (<see cref="CampResident"/>,
    /// M9). The run's seed only turns the tents a little.
    /// </summary>
    public sealed class CampPlan
    {
        /// <summary>How many stages of the camp there are (0: a few tents and a fire … 3: a lived-in community).</summary>
        public const int Stages = 4;
        /// <summary>Each building's plot (sewer-local; its front, +Z, into the room), in <see cref="CampBuilding"/>'s order.</summary>
        public readonly List<(CampBuilding building, Vector3 at, float yaw)> Buildings = new();
        /// <summary>The stand in front of each plot (its notice into the room).</summary>
        public readonly List<(CampBuilding building, Vector3 at, float yaw)> Stands = new();
        /// <summary>Where the progress board stands (M6), against the room's far wall by the bay, its face (+Z) into the room.</summary>
        public Pose Board { get; private set; }
        /// <summary>Where the camp's chief stands (<see cref="CampChief"/>): by the HR tent, facing the room and the campfire.</summary>
        public Pose Chief { get; private set; }
        /// <summary>The campfire (sewer-local): newcomers sit round it on their seats (<see cref="Seat"/>).</summary>
        public Vector3 Fire { get; private set; }
        public readonly List<CampPiece> Pieces = new();
        /// <summary>Where the camp's people stand (M9): residents from a stage on, and a keeper by each building's stand.</summary>
        public readonly List<CampResident> Residents = new();
        /// <summary>How far a keeper stands aside from its building's stand.</summary>
        public const float KeeperAside = 1.3f;
        /// <summary>The common table's benches (camp_table): how far from its middle across, and their top's height.</summary>
        public const float BenchOff = 0.75f, BenchTop = 0.465f;
        /// <summary>The board's turn: its face to the room (and the campfire), its back to the far wall.</summary>
        public const float BoardYaw = -90f;
        /// <summary>A plot's half size: the building's stages stay inside it.</summary>
        public const float PlotHalf = 2.5f;
        /// <summary>How far a building's stand is before its plot's middle.</summary>
        public const float StandAhead = 3.3f;
        /// <summary>
        /// The seats round the campfire (camp_seat, one per player: <see cref="SeatOf"/>), how far from the fire's middle, the
        /// seat's top (the sitter's hips), and how far out from the fire a player who got up stands.
        /// </summary>
        public const int Seats = 8;
        public const float SeatRadius = 2.3f, SeatTop = 0.5f, StandOff = 3.15f;
        /// <summary>The cordon's half length and the gap in its middle a person passes (half of it): the car is 1.9 m wide.</summary>
        public const float CordonHalf = 3.55f, CordonGap = 0.6f;
        /// <summary>The cordon's line across the room's far opening to the bay (hall-local x), a little inside the room.</summary>
        public static readonly float CordonX = SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength - 0.8f;
        /// <summary>The car's ground (hall-local, x → Rect.x, z → Rect.y): the bay, kept clear of the camp.</summary>
        public static readonly Rect[] CarWays =
        {
            Rect.MinMaxRect(SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, -SewerHall.Cell / 2f,
                SewerHall.Wall + SewerHall.Cell * (SewerHall.CampLength + SewerHall.CampBay), SewerHall.Cell / 2f),
        };
        /// <summary>The room's inner faces (hall-local): x from the back wall to the far one, z between the side walls.</summary>
        public static readonly Rect Inside = Rect.MinMaxRect(SewerHall.Wall, -SewerHall.Cell * SewerHall.CampWidth / 2f,
            SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, SewerHall.Cell * SewerHall.CampWidth / 2f);

        /// <summary>Which seat round the campfire a player has (the same on every peer: the order they joined in).</summary>
        public static int SeatOf(ulong clientId) => (int)(clientId % Seats);

        /// <summary>The way out from the fire to a seat: the first ahead, toward the bay, then round to the left.</summary>
        public static Vector3 SeatWay(int seat)
        {
            float a = Mathf.Abs(seat) % Seats * Mathf.PI * 2f / Seats;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        /// <summary>A seat (sewer-local, on the ground) and its turn: its face (+Z, the painted name) to the fire.</summary>
        public (Vector3 at, float yaw) Seat(int seat)
        {
            var way = SeatWay(seat);
            return (Fire + way * SeatRadius, Quaternion.LookRotation(-way).eulerAngles.y);
        }

        /// <summary>Where a player stands up from their seat: behind it, out from the fire, facing it.</summary>
        public (Vector3 at, float yaw) StandBy(int seat)
        {
            var way = SeatWay(seat);
            return (Fire + way * StandOff + Vector3.up * 0.05f, Quaternion.LookRotation(-way).eulerAngles.y);
        }

        /// <summary>The camp in a sewer whose hall begins at <paramref name="hubX"/> (sewer-local x), from its own stream.</summary>
        public static CampPlan Make(float hubX, System.Random rng)
        {
            var p = new CampPlan();
            var hub = new Vector3(hubX, 0f, 0f);
            // a building on its plot, its stand before it, its keeper aside (along the plot's front, toward the given side)
            void Plot(CampBuilding b, float x, float z, float yaw, Vector3 aside)
            {
                var front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                var at = hub + new Vector3(x, 0f, z);
                var stand = at + front * StandAhead;
                p.Buildings.Add((b, at, yaw));
                p.Stands.Add((b, stand + Vector3.up * 0.02f, yaw));
                p.Residents.Add(new CampResident
                {
                    Pose = new Pose(stand + aside * KeeperAside, Quaternion.Euler(0f, yaw, 0f)),
                    Keeper = (int)b,
                });
            }
            Plot(CampBuilding.Hr, 3.6f, 8.6f, 180f, Vector3.right);              // the back left corner, facing across the room
            Plot(CampBuilding.Storehouse, 3.6f, -8.6f, 0f, Vector3.right);       // the back right corner
            Plot(CampBuilding.Barracks, 21.4f, -9.2f, 0f, Vector3.left);         // by the bay on the right
            Plot(CampBuilding.Reactor, 12.6f, 0f, 90f, Vector3.back);            // in the middle, its front to the bay
            p.Board = new Pose(hub + new Vector3(24.0f, 0f, 8.4f), Quaternion.Euler(0f, BoardYaw, 0f));
            p.Chief = new Pose(hub + new Vector3(7.0f, 0f, 6.2f), Quaternion.Euler(0f, 100f, 0f));
            p.Fire = hub + new Vector3(12.6f, 0f, 8.2f);
            // hall-local: x toward the bay, z across (+ left); tents turn a little each run
            void Add(CampPieceKind kind, float x, float z, float yaw, int from, int until = Stages)
            {
                if (kind is CampPieceKind.TentSmall or CampPieceKind.TentBig or CampPieceKind.Canopy) yaw += (float)(rng.NextDouble() * 16.0 - 8.0);
                p.Pieces.Add(new CampPiece { Kind = kind, At = hub + new Vector3(x, 0f, z), Yaw = yaw, From = from, Until = until });
            }
            void Of(CampBuilding b, CampPieceKind kind, float x, float z, float yaw, int level) =>
                p.Pieces.Add(new CampPiece { Kind = kind, At = hub + new Vector3(x, 0f, z), Yaw = yaw, From = level, OfBuilding = true, Building = b });
            void Resident(float x, float z, float yaw, int from, bool crouch = false) =>
                p.Residents.Add(new CampResident { Pose = new Pose(hub + new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f)), From = from, Crouch = crouch, Keeper = -1 });
            // on the bench of the table at (tx, tz) by its +z side (side 1, facing −z) or its −z side (side −1)
            void Sitter(float tx, float tz, float along, int side, int from) =>
                p.Residents.Add(new CampResident
                {
                    Pose = new Pose(hub + new Vector3(tx + along, BenchTop, tz + side * BenchOff), Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f)),
                    From = from, Seated = true, Keeper = -1,
                });
            // always: the cordon before the bay, the campfire, the board's corner (crates and chairs: the planning centre to come)
            Add(CampPieceKind.Cordon, CordonX, 0f, 90f, 0);
            Add(CampPieceKind.Campfire, 12.6f, 8.2f, 0f, 0);
            Add(CampPieceKind.Crates, 23.4f, 11.2f, 0f, 0);
            Add(CampPieceKind.Crates, 23.5f, 5.4f, 90f, 0);
            Add(CampPieceKind.Chair, 21.6f, 9.2f, 95f, 0);
            Add(CampPieceKind.Chair, 21.4f, 7.3f, 75f, 0);
            // stage 0: a tent in the sleeping quarters, someone at the board, someone about
            Add(CampPieceKind.TentSmall, 16.4f, -10.0f, 90f, 0);
            Resident(22.0f, 10.4f, 90f, 0);
            Resident(8.0f, 1.5f, 200f, 0);
            // stage 1: a second tent, the first garland over the campfire, barrels by the board
            Add(CampPieceKind.TentSmall, 16.9f, -6.6f, 90f, 1);
            Add(CampPieceKind.Garland, 12.6f, 11.2f, 0f, 1);
            Add(CampPieceKind.Barrels, 19.4f, 11.2f, 0f, 1);
            Resident(5.4f, -2.4f, 300f, 1);
            // stage 2: a common table at the back, a fire barrel by it
            Add(CampPieceKind.Table, 4.0f, 0f, 0f, 2);
            Add(CampPieceKind.FireBarrel, 7.4f, 2.6f, 0f, 2);
            Sitter(4.0f, 0f, -0.6f, 1, 2);
            Sitter(4.0f, 0f, 0.75f, 1, 2);
            Resident(7.0f, 1.7f, 20f, 2, true);
            // stage 3: a community — a garden under its lamp, a garland along the way from the cordon
            Add(CampPieceKind.Garden, 7.0f, -1.5f, 90f, 3);
            Add(CampPieceKind.Garland, 19.8f, -2.2f, 0f, 3);
            Resident(19.0f, 2.6f, 250f, 3);
            Sitter(4.0f, 0f, 0.1f, -1, 3);
            // the storehouse's tables, chairs and racks: more with its level
            Of(CampBuilding.Storehouse, CampPieceKind.Table, 11.0f, -9.2f, 0f, 1);
            Of(CampBuilding.Storehouse, CampPieceKind.Rack, 7.4f, -10.8f, 90f, 1);
            Of(CampBuilding.Storehouse, CampPieceKind.Table, 11.0f, -5.8f, 0f, 2);
            Of(CampBuilding.Storehouse, CampPieceKind.Chair, 13.4f, -5.8f, -90f, 2);
            Of(CampBuilding.Storehouse, CampPieceKind.Rack, 13.0f, -10.95f, 0f, 2);
            Of(CampBuilding.Storehouse, CampPieceKind.Rack, 7.4f, -6.6f, 90f, 3);
            Of(CampBuilding.Storehouse, CampPieceKind.Chair, 9.6f, -11.0f, 20f, 3);
            return p;
        }

        /// <summary>A garland's two poles (sewer-local): they stand on the ground, its wire hangs over everything.</summary>
        public static (Vector3 a, Vector3 b) GarlandPoles(CampPiece garland)
        {
            var along = Quaternion.Euler(0f, garland.Yaw, 0f) * Vector3.right * 3f;
            return (garland.At - along, garland.At + along);
        }
    }
}
