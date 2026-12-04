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
    }

    /// <summary>One thing in the camp (sewer-local): shown from camp stage <see cref="From"/> until (not at) <see cref="Until"/>.</summary>
    public struct CampPiece
    {
        public CampPieceKind Kind;
        public Vector3 At;
        public float Yaw;
        public int From, Until;

        public bool Shown(int stage) => stage >= From && stage < Until;

        /// <summary>The ground the piece takes (a circle round <see cref="At"/>); 0: it stands under or over others (a deck, a garland's wire).</summary>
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
            _ => 0f,
        };
    }

    /// <summary>
    /// Where a resident of the camp stands (sewer-local, its face +Z) and when: from a camp stage on, or — the keeper of a
    /// building, by its stand — once the building is built (M9: <see cref="SewerLocation"/> puts a person there).
    /// </summary>
    public struct CampResident
    {
        public Pose Pose;
        /// <summary>The camp stage it comes at (not a keeper's).</summary>
        public int From;
        /// <summary>Squatting (warming its hands at a fire) instead of standing.</summary>
        public bool Crouch;
        /// <summary>Sitting on a bench (its <see cref="Pose"/> on the bench's top, facing the table) instead of standing.</summary>
        public bool Seated;
        /// <summary>The building it keeps (shown once that is built), −1: a resident of the camp.</summary>
        public int Keeper;

        /// <summary>Whether it is in the camp now: its stage reached, or its building built.</summary>
        public bool Shown(int stage, System.Func<CampBuilding, int> level) =>
            Keeper >= 0 ? level((CampBuilding)Keeper) > 0 : stage >= From;
    }

    /// <summary>
    /// The camp of survivors in the run's first sewer (Docs/Metaprogression.md; pure, unit tested): where each building's
    /// plot is (its stages: SewerLocation.CampKit), the stand in front of it (<see cref="CampStand"/>), the progress board,
    /// and the camp's life — tents, fires, garlands, a table, a garden — each shown from a stage of how lived-in the camp is
    /// (<see cref="MetaRules.CampStage"/>: the sum of the buildings' levels), and where its people stand (<see cref="CampResident"/>, M9). A draft
    /// laid by hand in the camp's hall (<see cref="SewerHall.MakeCamp"/>: x along the way in from its entry wall, the
    /// middle rows kept clear for the car's ways to the tunnels); the run's seed only turns the tents a little.
    /// </summary>
    public sealed class CampPlan
    {
        /// <summary>How many stages of the camp there are (0: a few tents and a fire … 3: a lived-in community).</summary>
        public const int Stages = 4;

        /// <summary>Each building's plot (sewer-local; its front, +Z, to the hall's middle), in <see cref="CampBuilding"/>'s order.</summary>
        public readonly List<(CampBuilding building, Vector3 at, float yaw)> Buildings = new();
        /// <summary>The stand in front of each plot (its notice to the hall's middle).</summary>
        public readonly List<(CampBuilding building, Vector3 at, float yaw)> Stands = new();
        /// <summary>Where the progress board stands (M6), its face (+Z) to the way in.</summary>
        public Pose Board;
        /// <summary>Where the camp's chief stands (<see cref="CampChief"/>): by the HR tent's plot, off the way to its stand, facing the hall.</summary>
        public Pose Chief;
        public readonly List<CampPiece> Pieces = new();
        /// <summary>Where the camp's people stand (M9): residents from a stage on, and a keeper by each building's stand.</summary>
        public readonly List<CampResident> Residents = new();

        /// <summary>How far a keeper stands aside from its building's stand (along the hall, away from the garland's pole).</summary>
        public const float KeeperAside = 1.3f;

        /// <summary>The common table's benches (camp_table): how far from its middle across, and their top's height.</summary>
        public const float BenchOff = 0.75f, BenchTop = 0.465f;

        /// <summary>The board's turn: its face to the way in (and the car's stretch behind it), so it greets the team coming in.</summary>
        public const float BoardYaw = -160f;

        /// <summary>Where the chief stands from the HR tent's stand (along the hall, across), and his turn: to the hall and the way in.</summary>
        public static readonly Vector2 ChiefAt = new(3.3f, 0.5f);
        public const float ChiefYaw = 200f;

        /// <summary>A plot's half size: the building's stages stay inside it.</summary>
        public const float PlotHalf = 2.5f;
        /// <summary>How far a plot's middle is from the hall's side wall, and its stand from the plot's middle.</summary>
        public const float PlotFromWall = 3.6f, StandAhead = 3.3f;

        /// <summary>
        /// The ground kept clear for the car (hall-local, x → Rect.x, z → Rect.y): the cell straight in, and the two far
        /// columns of the middle rows, where it turns to the tunnels.
        /// </summary>
        public static readonly Rect[] CarWays =
        {
            Rect.MinMaxRect(SewerHall.Wall, -SewerHall.Cell / 2f, SewerHall.Wall + SewerHall.Cell, SewerHall.Cell / 2f),
            Rect.MinMaxRect(SewerHall.Wall + SewerHall.Cell, -SewerHall.Cell * 1.5f, SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, SewerHall.Cell * 1.5f),
        };

        /// <summary>The hall's inner faces (hall-local): x from the entry wall to the far one, z between the side walls.</summary>
        public static readonly Rect Inside = Rect.MinMaxRect(SewerHall.Wall, -SewerHall.Cell * SewerHall.CampWidth / 2f,
            SewerHall.Wall + SewerHall.Cell * SewerHall.CampLength, SewerHall.Cell * SewerHall.CampWidth / 2f);

        /// <summary>The camp in a sewer whose hall begins at <paramref name="hubX"/> (sewer-local x), from its own stream.</summary>
        public static CampPlan Make(float hubX, System.Random rng)
        {
            var p = new CampPlan();
            var hub = new Vector3(hubX, 0f, 0f);
            float side = Inside.yMax - PlotFromWall; // a plot's middle across the hall
            float x0 = SewerHall.CellCentre(new Vector2Int(0, 0)).x, x1 = SewerHall.CellCentre(new Vector2Int(1, 0)).x;
            // the buildings face the hall's middle: the HR tent and the barracks along the left wall, the food storehouse
            // and the reactor along the right, the first two by the way in
            void Plot(CampBuilding b, float x, int s)
            {
                float yaw = s > 0 ? 180f : 0f;
                p.Buildings.Add((b, hub + new Vector3(x, 0f, s * side), yaw));
                p.Stands.Add((b, hub + new Vector3(x, 0.02f, s * (side - StandAhead)), yaw));
                // its keeper beside the stand, facing the hall's middle too: the first two toward the way in, the far two away
                float aside = x < x1 - 0.1f ? -KeeperAside : KeeperAside;
                p.Residents.Add(new CampResident
                {
                    Pose = new Pose(hub + new Vector3(x + aside, 0f, s * (side - StandAhead)), Quaternion.Euler(0f, yaw, 0f)),
                    Keeper = (int)b,
                });
            }
            Plot(CampBuilding.Hr, x0, 1);
            Plot(CampBuilding.Storehouse, x0, -1);
            Plot(CampBuilding.Barracks, x1, 1);
            Plot(CampBuilding.Reactor, x1, -1);
            p.Board = new Pose(hub + new Vector3(2.4f, 0f, 6.2f), Quaternion.Euler(0f, BoardYaw, 0f));
            p.Chief = new Pose(hub + new Vector3(x0 + ChiefAt.x, 0f, side - StandAhead + ChiefAt.y), Quaternion.Euler(0f, ChiefYaw, 0f));

            // hall-local: x along the way in, z across (+ left); tents turn a little each run
            void Add(CampPieceKind kind, float x, float z, float yaw, int from, int until = Stages)
            {
                if (kind is CampPieceKind.TentSmall or CampPieceKind.TentBig or CampPieceKind.Canopy) yaw += (float)(rng.NextDouble() * 16.0 - 8.0);
                p.Pieces.Add(new CampPiece { Kind = kind, At = hub + new Vector3(x, 0f, z), Yaw = yaw, From = from, Until = until });
            }
            void Resident(float x, float z, float yaw, int from, bool crouch = false) =>
                p.Residents.Add(new CampResident { Pose = new Pose(hub + new Vector3(x, 0f, z), Quaternion.Euler(0f, yaw, 0f)), From = from, Crouch = crouch, Keeper = -1 });
            // on the bench of the table at (tx, tz) by its +z side (side 1, facing −z) or its −z side (side −1)
            void Sitter(float tx, float tz, float along, int side, int from) =>
                p.Residents.Add(new CampResident
                {
                    Pose = new Pose(hub + new Vector3(tx + along, BenchTop, tz + side * BenchOff), Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f)),
                    From = from, Seated = true, Keeper = -1,
                });

            // stage 0: a few tents by the way in, a fire and a tarp over the supplies at the far end
            Add(CampPieceKind.TentSmall, 21.0f, 17.6f, 200f, 0, 2);
            Add(CampPieceKind.TentSmall, 2.4f, 10.0f, 90f, 0);
            Add(CampPieceKind.TentSmall, 2.4f, -10.0f, 90f, 0);
            Add(CampPieceKind.FireBarrel, 19.6f, 14.4f, 0f, 0);
            Add(CampPieceKind.Canopy, 21.0f, -17.0f, 0f, 0);
            Add(CampPieceKind.Crates, 6.8f, 10.6f, 15f, 0);
            Resident(18.8f, 13.4f, 40f, 0, true);
            Resident(20.6f, 13.3f, -20f, 0);
            // stage 1: more tents, the first garland over the fire
            Add(CampPieceKind.Garland, 20.6f, 12.7f, 0f, 1);
            Add(CampPieceKind.TentSmall, 17.9f, 17.9f, 160f, 1);
            Add(CampPieceKind.TentSmall, 7.0f, -9.8f, 90f, 1);
            Add(CampPieceKind.Barrels, 7.2f, 9.0f, 0f, 1);
            Resident(3.2f, -7.8f, 120f, 1);
            // stage 2: a big tent, a common table under lights, a second fire
            Add(CampPieceKind.TentBig, 21.8f, 17.4f, 180f, 2);
            Add(CampPieceKind.Table, 20.2f, -13.4f, 0f, 2);
            Add(CampPieceKind.Garland, 20.6f, -12.7f, 0f, 2);
            Add(CampPieceKind.FireBarrel, 6.4f, -7.0f, 0f, 2);
            Add(CampPieceKind.TentSmall, 23.2f, -14.2f, 270f, 2);
            Sitter(20.2f, -13.4f, -0.6f, 1, 2);
            Sitter(20.2f, -13.4f, 0.75f, 1, 2);
            Resident(7.2f, -6.2f, 220f, 2, true);
            // stage 3: a community — decks under the tents, a garden, garlands along the plots (the way from the hall's
            // middle to each stand stays free: StandWays)
            Add(CampPieceKind.Deck, 2.8f, 10.0f, 90f, 3);
            Add(CampPieceKind.Deck, 21.8f, 17.4f, 180f, 3);
            Add(CampPieceKind.Garden, 2.6f, -6.4f, 0f, 3);
            Add(CampPieceKind.Garland, 8.6f, 13.0f, 0f, 3);
            Add(CampPieceKind.Garland, 8.6f, -13.0f, 0f, 3);
            Resident(3.2f, -4.9f, 200f, 3);
            Resident(22.4f, 14.6f, 230f, 3);
            Sitter(20.2f, -13.4f, 0.1f, -1, 3);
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
