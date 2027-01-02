using System.Collections.Generic;
using UnityEngine;
using static Stealth.Level.LevelMetrics;
using static Stealth.Level.PlanGenerator;

namespace Stealth.Level
{
    internal sealed class PlanContext
    {
        public int Seed { get; init; }
        public int Floors { get; init; }
        public BuildingSettings B { get; init; }
        public HousePlan Plan;

        /// <summary>The street's floor (<see cref="HousePlan.Ground"/>): the apartment block stands over its basement, the final house hangs under its dock.</summary>
        public int Ground => Final != null ? Floors - 1 : Apartments != null && Floors >= 2 ? 1 : 0;
        internal bool[,] Footprint;                // [x, z] cells inside the building
        public readonly List<RectInt> Wings = new(); // cells
        public RectInt Lobby;                    // cells, ground floor
        public readonly List<(int floor, RectInt hall, Vector2Int corner)> Halls = new(); // stair from floor to floor + 1
        public readonly Dictionary<(int, int, int), bool> Galleries = new();
        public readonly List<int> StairRooms = new();  // per hall: room on the lower floor, then on the upper
        internal LinkedMass Linked;                       // a house of blocks joined by corridors (null: one mass)
        public GarageLayout Garage;                     // the auto repair shop's parts (null: any other house)
        internal BlockPlan Blocks;                        // a building of blocks and corridors between them (the hospital, the station, the offices)
        public ApartmentLayout Apartments;              // the apartment block's landing and bands (null: any other house)
        internal FinalLayout Final;                     // the final house's shaft and rings (null: any other house)
        public RoomProgram Program { get; init; } // the rooms the house is to have (decided first)
        /// <summary>A hospital's main front: the side of the lobby its street doors are in (a unit step of the raster out of the house; zero: none).</summary>
        internal Vector2Int Entrance;
        /// <summary>A hospital's emergency treatment room: a cell of it, and the way out of its ambulance door (zero: none).</summary>
        internal Vector2Int EmergencyCell, EmergencyOut;
        /// <summary>A hospital's lift lobbies, the same on every floor (<see cref="LiftPlanner"/>).</summary>
        internal readonly List<LiftCore> LiftCores = new();
        /// <summary>A hospital's main corridor, the same on every floor (<see cref="HospitalSpine"/>; null: none).</summary>
        internal HospitalSpine Spine;
        internal RectInt? LobbyWant;                      // cells: where the plan wants its lobby (a court's entrance, an axis)
        public readonly List<RectInt> KeepClear = new();     // cells: no lobby or stair hall here (a court and its gallery, an axis)
        public readonly HashSet<int> CourtRooms = new();     // plan rooms: the courts (their galleries are always open)
        public readonly List<RectInt> LinkBlocks = new();    // cells
        public readonly List<RectInt> LinkCorridors = new(); // cells
        public System.Random Rng(int channel, int k = 0) => new(LevelRandom.Mix(Seed, channel, k));
        /// <summary>
        /// A slope's strip may run along a facade through a row of rooms (<see cref="RiserPlanner"/>: a program-first
        /// hospital's wings, whose rooms are too narrow along it for one to hold a slope).
        /// </summary>
        internal bool RiserRuns;
        /// <summary>The floor being zoned: which sides of a rectangle (W, E, S, N) lie on a corridor, hall or lobby.</summary>
        internal System.Func<RectInt, bool[]> Front;
    }
}
