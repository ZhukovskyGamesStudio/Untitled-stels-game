using System;
using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>The run as the scene and the screens read it: where the team is, what it has, the alarm (read only).</summary>
    public interface IRunView
    {
        RunPhase Phase { get; }
        /// <summary>In the camp of survivors (the run's first sewer, the car parked).</summary>
        bool InCamp { get; }
        LevelInfo Level { get; }
        bool AlarmActive { get; }
        int Collected { get; }
        int Quota { get; }
        int RunTotal { get; }
        int KnownRecipes { get; }
        int Cassette { get; }
        int Errand { get; }
        int PartHouse { get; }
        double DriveUntil { get; }
        int ChosenLane { get; }
        /// <summary>The fuel this house asks; met once the team brought it.</summary>
        int FuelNeeded { get; }
        bool QuotaMet { get; }
        /// <summary>The fuel every way out costs, by lane.</summary>
        void RouteCosts(List<int> output);
        bool GateOpen { get; }
        double AlarmUntil { get; }
        /// <summary>Where the last alarm sounds (what raised it stood there), who raised it (a detector's network id, 0: none) and its floor.</summary>
        Vector3 AlarmAt { get; }
        ulong AlarmBy { get; }
        int AlarmFloor { get; }
        /// <summary>The alarm is on and sounds on <paramref name="floor"/> (its red lamps, its speakers).</summary>
        bool AlarmOnFloor(int floor);
        /// <summary>The alarm is on and <paramref name="position"/> is in a room of its floor (the red lamps are around it).</summary>
        bool AlarmAround(Vector3 position);
        /// <summary>The house's alarm speakers (<see cref="Stealth.Game.AlarmSpeakers.Plan"/>), the same on every peer.</summary>
        IReadOnlyList<AlarmSpeaker> AlarmSpeakers { get; }
        double LeaveAt { get; }
        /// <summary>When the house's clock started (server time), and how long it has run.</summary>
        double HouseClockAt { get; }
        float HouseClock { get; }
        /// <summary>The house's awareness of the team, 0..100 % (<see cref="Awareness"/>), and the seconds it takes to fill by itself.</summary>
        float HouseAwareness { get; }
        float AwarenessTime { get; }
        int ErrandTarget { get; }
        /// <summary>The errand was asked of the car's terminal, not of the camp's chief.</summary>
        bool ErrandFromCar { get; }
        /// <summary>How many robots a player may keep hacked at once.</summary>
        int MaxHacked { get; }
        /// <summary>The last house's titles, for which house, and whether they are fresh enough for the drive's report.</summary>
        IReadOnlyList<HouseTitle> LastTitles { get; }
        bool ResultsFresh { get; }
        int LastTitlesHouse { get; }
        /// <summary>When the car leaves for the chosen way (server time).</summary>
        double GoAt { get; }
        /// <summary>The fuel the way to a lane costs.</summary>
        int CostOf(int lane);
        /// <summary>The fuel the drive into the house at <paramref name="depth"/>, <paramref name="lane"/> costs, from any house of the column before (the route map).</summary>
        int CostInto(int depth, int lane);
        /// <summary>The bench's last combination (outcome in the low byte, the shape above).</summary>
        int LastCombine { get; }
        /// <summary>This run's recipes.</summary>
        CraftBook Book { get; }
        IReadOnlyList<int> RouteOptions { get; }
        bool TeleportReady { get; }
        int TeleportChargePercent { get; }
        Vector3? TradePosition { get; }
        bool CanTradeAt(Vector3 position);
        UI.ObjectiveState ObjectiveStage { get; }
    }

    /// <summary>Puts a thing into the house (server).</summary>
    public interface IItemSpawner
    {
        WorldItem SpawnItemServer(byte shape, byte color, Vector3 position, float yaw);
        WorldItem SpawnItemServer(byte shape, byte color, Vector3 position, Quaternion rotation);
        /// <summary>The thing's prefab (its parts and sizes, for a placement preview).</summary>
        GameObject ItemPrefab { get; }
    }

    /// <summary>Raises the house's alarm around a point (server).</summary>
    public interface IAlarm
    {
        /// <summary>
        /// An alarm about an intruder at <paramref name="position"/> (robots within <paramref name="radius"/> come); it
        /// sounds at <paramref name="soundAt"/> — from <paramref name="raiser"/> (a detector's network id, 0: none), and
        /// from the speakers of that floor.
        /// </summary>
        void RaiseAlarmServer(Vector3 position, float radius, Vector3 soundAt, ulong raiser);
    }

    /// <summary>The run's commands a screen or a player gives: callouts, banners, restart, the cheats' jumps.</summary>
    public interface IRunCommands
    {
        void CalloutServer(ulong owner, PingKind kind, Vector3 position, Detector target);
        void ShowBanner(string text);
        void RequestRestart();
        void StartHouseServer(HouseKind kind);
        void FillQuotaServer();
        void KillAllRobotsServer();
    }

    /// <summary>
    /// What the scene and the screens may take from the game: each subject by its name — <c>Run.Stats</c>, <c>Run.Sewer</c>,
    /// <c>Run.Items</c> — so a class's dependencies on the run read from its code, never "the whole GameManager"
    /// (DependencyTests.GameManagerIsReachedOnlyThroughRun). Everything is null while there is no game (menus, tests,
    /// a prefab in the editor): <see cref="Active"/> says whether there is one. A class lists what it takes at its head,
    /// one line each (<c>static GameSewer Sewer =&gt; Run.Sewer;</c>), and uses those names inside — never <c>Run.</c> in a
    /// method (DependencyTests.RunIsTakenOnlyInDependencyDeclarations). Read on every use, not kept: the manager comes and
    /// goes with the session, on a client after the players, and the screens outlive it.
    /// </summary>
    public static class Run
    {
        static GameManager G => GameManager.Instance;

        /// <summary>A game is running (its manager is alive).</summary>
        public static bool Active => G != null;

        public static IRunView View => G != null ? G : null;
        public static IItemSpawner Items => G != null ? G : null;
        public static IAlarm Alarm => G != null ? G : null;
        public static IRunCommands Commands => G != null ? G : null;

        // the run's subjects (the manager's parts and the state they own)
        public static GameStats Stats => G != null ? G.Stats : null;
        public static GameSewer Sewer => G != null ? G.Sewer : null;
        public static GameCamp CampSite => G != null ? G.CampSite : null;
        public static MetaProgress Camp => G != null ? G.Camp : null;
        public static GameUpgradeBench UpgradeBench => G != null ? G.UpgradeBench : null;
        public static CarUpgrades Upgrades => G != null ? G.Upgrades : null;
        public static Cargo Cargo => G != null ? G.Cargo : null;
        public static TeamStash Stash => G != null ? G.Stash : null;
        public static TeamStash Bench => G != null ? G.Bench : null;
        public static GameCrafting Crafting => G != null ? G.Crafting : null;
        public static GameRoles Roles => G != null ? G.Roles : null;
        public static GameHacks Hacks => G != null ? G.Hacks : null;
        public static GameFeatures Features => G != null ? G.Features : null;
        public static GameReconnects Reconnects => G != null ? G.Reconnects : null;
        public static GameWalls Walls => G != null ? G.Walls : null;
        public static GameCarExtras CarExtras => G != null ? G.CarExtras : null;
        public static GameDanger Danger => G != null ? G.Danger : null;
        public static GameZoo Zoo => G != null ? G.Zoo : null;
        public static GameWard Ward => G != null ? G.Ward : null;
        public static GameCheats Cheats => G != null ? G.Cheats : null;
        public static GameShowroom Showroom => G != null ? G.Showroom : null;
        public static GameChoosing Choosing => G != null ? G.Choosing : null;
        public static GameArrival Arrivals => G != null ? G.Arrivals : null;
        public static ExplorationMap Exploration => G != null ? G.Exploration : null;
        public static PingBoard Pings => G != null ? G.Pings : null;
        public static RouteVotes Votes => G != null ? G.Votes : null;
        public static RunMap Route => G != null ? G.Route : null;
        public static Shredder Shredder => G != null ? G.Shredder : null;
    }
}
