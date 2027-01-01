using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// Session state, spawned by the host on the Session prefab. Owns the level lifecycle: generation (on every peer
    /// from a shared seed), navmesh + content spawning (server), quota, alarms and reinforcements. The rules are in
    /// <see cref="RunState"/>; the network twin (GameManagerNet) replicates <see cref="Level"/> and the run state and
    /// carries requests and banners (<see cref="IGameLink"/>).
    /// </summary>
    public class GameManager : MonoBehaviour, IWorldState, IRunView, IItemSpawner, IAlarm, IRunCommands
    {
        static readonly Unity.Profiling.ProfilerMarker s_GmRevealMap = new("GM.RevealMap");
        static readonly Unity.Profiling.ProfilerMarker s_GmHolesWalls = new("GM.HolesWalls");
        static readonly Unity.Profiling.ProfilerMarker s_GmDriveSewer = new("GM.DriveSewer");
        static readonly Unity.Profiling.ProfilerMarker s_GmStats = new("GM.Stats");
        static readonly Unity.Profiling.ProfilerMarker s_GmLuresHacksSensors = new("GM.LuresHacksSensors");
        static readonly Unity.Profiling.ProfilerMarker s_GmDoorsLift = new("GM.DoorsLift");
        static readonly Unity.Profiling.ProfilerMarker s_GmObjectiveEntry = new("GM.ObjectiveEntry");
        static readonly Unity.Profiling.ProfilerMarker s_GmCampArrival = new("GM.CampArrival");
        static readonly Unity.Profiling.ProfilerMarker s_GmShredder = new("GM.Shredder");
        static readonly Unity.Profiling.ProfilerMarker s_GmRouteReinforcementsCaptives = new("GM.RouteReinforcementsCaptives");
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;
        static SewerLocation TheSewer => SewerLocation.Active;

        GameArrival m_ArrivalsPart;
        GameCamp m_CampSitePart;
        GameCaptives m_CaptivesPart;
        GameCarExtras m_CarExtrasPart;
        GameCheats m_CheatsPart;
        GameChoosing m_ChoosingPart;
        GameCodeSafes m_CodeSafesPart;
        GameCrafting m_CraftingPart;
        GameDanger m_DangerPart;
        GameDoors m_DoorsPart;
        GameFeatures m_FeaturesPart;
        GameHacks m_HacksPart;
        GameLift m_LiftsPart;
        GameLocks m_LocksPart;
        GameMoves m_MovesPart;
        GameObjective m_ObjectivePart;
        GameReconnects m_ReconnectsPart;
        GameRoles m_RolesPart;
        GameSewer m_SewerPart;
        GameSewerScene m_SewerScenePart;
        GameShowroom m_ShowroomPart;
        GameStocking m_StockingPart;
        GameStats m_StatsPart;
        GameUpgradeBench m_UpgradeBenchPart;
        GameStarts m_StartsPart;
        GameWalls m_WallsPart;
        GameWard m_WardPart;
        GameZoo m_ZooPart;
        public GameArrival Arrivals => m_ArrivalsPart ??= new GameArrival(this);
        public GameCamp CampSite => m_CampSitePart ??= new GameCamp(this);
        public GameCaptives Captives => m_CaptivesPart ??= new GameCaptives(this);
        public GameCarExtras CarExtras => m_CarExtrasPart ??= new GameCarExtras(this);
        public GameCheats Cheats => m_CheatsPart ??= new GameCheats(this);
        public GameChoosing Choosing => m_ChoosingPart ??= new GameChoosing(this);
        public GameCodeSafes CodeSafes => m_CodeSafesPart ??= new GameCodeSafes(this);
        public GameCrafting Crafting => m_CraftingPart ??= new GameCrafting(this);
        public GameDanger Danger => m_DangerPart ??= new GameDanger(this);
        public GameDoors Doors => m_DoorsPart ??= new GameDoors(this);
        public GameFeatures Features => m_FeaturesPart ??= new GameFeatures(this);
        public GameHacks Hacks => m_HacksPart ??= new GameHacks(this);
        public GameLift Lifts => m_LiftsPart ??= new GameLift(this);
        public GameLocks Locks => m_LocksPart ??= new GameLocks(this);
        public GameMoves Moves => m_MovesPart ??= new GameMoves(this);
        public GameObjective Objective => m_ObjectivePart ??= new GameObjective(this);
        internal GameSaves Saves => m_SavesPart ??= new GameSaves(this);
        GameSaves m_SavesPart;
        public GameReconnects Reconnects => m_ReconnectsPart ??= new GameReconnects(this);
        public GameRoles Roles => m_RolesPart ??= new GameRoles(this);
        public GameSewer Sewer => m_SewerPart ??= new GameSewer(this);
        public GameSewerScene SewerScene => m_SewerScenePart ??= new GameSewerScene(this);
        public GameShowroom Showroom => m_ShowroomPart ??= new GameShowroom(this);
        public GameStocking Stocking => m_StockingPart ??= new GameStocking(this);
        public GameStats Stats => m_StatsPart ??= new GameStats(this);
        public GameUpgradeBench UpgradeBench => m_UpgradeBenchPart ??= new GameUpgradeBench(this);
        public GameStarts Starts => m_StartsPart ??= new GameStarts(this);
        public GameWalls Walls => m_WallsPart ??= new GameWalls(this);
        public GameWard Ward => m_WardPart ??= new GameWard(this);
        public GameZoo Zoo => m_ZooPart ??= new GameZoo(this);

        public static GameManager Instance { get; private set; }

        [Header("Content")]
        [SerializeField] internal LevelArt Art;
        public GameObject ItemPrefab;
        GameObject IItemSpawner.ItemPrefab => ItemPrefab;
        [Tooltip("Indexed by RobotKind (robots, devices and the wall camera). Empty entries are skipped.")]
        [SerializeField] internal GameObject[] RobotPrefabs = new GameObject[RobotRoster.KindCount];
        [Tooltip("Other looks of the kinds that have more than one (the nurse): prefabs tagged with the kind they are a look of. A robot of such a kind is spawned as its own prefab or one of these, by the house's seed.")]
        [SerializeField] internal GameObject[] RobotLooks = new GameObject[0];
        readonly List<GameObject> m_Looks = new();
        [SerializeField] internal GameObject LaserPrefab;

        public static float LevelStartTime { get; internal set; }

        /// <summary>
        /// Server: someone climbed up into the house (out of the basement or up the exit's ladder): its clock runs from then
        /// on without a break, wherever the team goes (the sewer under it included) — the
        /// reinforcements count on it (<see cref="HouseTime"/>).
        /// </summary>
        internal bool m_HouseEntered;

        /// <summary>Server: seconds since the first player climbed up into this house (0 until then).</summary>
        float HouseTime => m_HouseEntered ? Time.time - LevelStartTime : 0f;

        /// <summary>
        /// The server time the house's clock started (the first player up in it), 0 before that — replicated: every peer
        /// shows the clock counting up and when the next reinforcement comes (<see cref="UI.HouseClockRules"/>).
        /// </summary>
        public double HouseClockAt { get; internal set; }

        /// <summary>Someone is up in the house: its clock runs.</summary>
        public bool HouseClockRuns => Awareness.Runs(HouseClockAt);

        /// <summary>Client: the server's house clock.</summary>
        public void ApplyHouseClock(double at) => HouseClockAt = at;

        /// <summary>Seconds on the house's clock now (0 until someone is up in the house), on every peer.</summary>
        public float HouseClock => Awareness.Clock(HouseClockAt, Session.ServerTime);

        LevelLayout m_TimeOf;
        float m_AwarenessTime;

        /// <summary>
        /// Seconds the house's awareness takes to fill by itself (<see cref="Awareness.HouseTime"/>: its floor area and the
        /// run's depth, by the run's difficulty), on every peer — worked out once per house.
        /// </summary>
        public float AwarenessTime
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return 0f;
                if (m_TimeOf != l) (m_TimeOf, m_AwarenessTime) = (l, Awareness.HouseTime(l.FloorArea, l.LevelIndex, Tuning.Run.Rules.Awareness) * Tuning.Run.Rules.ShareOf(Level.Terms.Difficulty).AwarenessTime);
                return m_AwarenessTime;
            }
        }

        /// <summary>
        /// The house's awareness of the team, 0..100 %, on every peer: the house's clock over its time (what the team does moves
        /// the clock forward, <see cref="GameDanger.RaiseDangerServer"/>).
        /// </summary>
        public float HouseAwareness => Awareness.Percent(HouseClock, AwarenessTime);

        /// <summary>The stage of the house's awareness (what the robots do).</summary>
        public AwarenessStage AwarenessStage => Awareness.Stage(HouseAwareness, Tuning.Run.Rules.Awareness);

        /// <summary>Server: the clock starts when the first player is up in the house (the sensors' grace period with it).</summary>
        void UpdateHouseEntry()
        {
            if (m_HouseEntered) return;
            foreach (var p in PlayerController.All)
                if (!p.Downed && p.SeatIndex < 0 && p.transform.position.y > LevelLayout.Underground + 1f)
                {
                    m_HouseEntered = true;
                    LevelStartTime = Time.time;
                    HouseClockAt = Session.ServerTime; // (each house's awareness starts at zero)
                    return;
                }
        }
        /// <summary>Sensors stay off for a moment after a house starts (RunConfig.GracePeriod).</summary>
        public static bool InGracePeriod => Instance != null && !DevFlags.SkipGracePeriod && Time.time - LevelStartTime < Instance.m_Run.Settings.GracePeriod;

        /// <summary>Robots and devices may sense players now (not in the grace period, not disabled by a test flag).</summary>
        public static bool SensorsAllowed => !DevFlags.Peaceful && !DevFlags.FreezeRobots && !InGracePeriod;

        /// <summary>The run is going on (or there is no session yet, e.g. in tools): robots may act.</summary>
        public static bool IsPlaying => Instance == null || Instance.Phase == RunPhase.Playing;

        internal RunState m_Run = new();
        internal readonly List<GameObject> Spawned = new();
        /// <summary>The new enemy mode: this house's time is up and its guards are off their docks for good.</summary>
        IGameLink m_Link;
        IGameLink m_Offline;
        /// <summary>Requests and broadcasts: through the network twin, or (no twin) handled right here.</summary>
        internal IGameLink Link => m_Link ?? (m_Offline ??= new OfflineGameLink(this));
        internal bool IsServerSide;
        internal int BuiltSeed;

        /// <summary>A client: the house that already stood when this peer joined (0: none).</summary>
        internal int JoinedHouse { get; private set; }
        internal int m_RunSeed;

        /// <summary>Server: the seed of the whole run — every house, loot, robot and patrol follows from it (<see cref="LevelRandom"/>).</summary>
        public int RunSeed => m_RunSeed;

        public LevelInfo Level { get; internal set; }
        /// <summary>What the team has seen of this house (every peer; the server reveals, the twin replicates).</summary>
        public ExplorationMap Exploration { get; internal set; }
        /// <summary>Teammates' pings and marks on this peer.</summary>
        public PingBoard Pings { get; } = new();
        /// <summary>The route of this run through the sewers (every peer draws it from <see cref="LevelInfo.RunSeed"/>).</summary>
        public RunMap Route { get; private set; }
        /// <summary>The team's votes for the next house (in the sewer).</summary>
        public RouteVotes Votes { get; } = new();
        /// <summary>Server time the team leaves the house (everyone is hiding in the hatch), 0 = not leaving.</summary>
        public double LeaveAt { get; internal set; }
        /// <summary>Server time the team goes on to the house it voted for, 0 = still voting.</summary>
        public double GoAt { get; internal set; }
        /// <summary>The row of the next column the team voted for (-1 = not decided).</summary>
        public int ChosenLane { get; internal set; } = -1;
        /// <summary>Hacked doors and cracked safes of this house (<see cref="OpenKeys"/>).</summary>
        internal readonly KeySet OpenedKeys = new();
        public IKeySet Opened => OpenedKeys;
        internal SewerLocation SewerSite;

        /// <summary>Server: loot hidden behind a drawer / locker door (<see cref="OpenKeys.Storage"/> → shape, colour) until it is opened.</summary>
        internal readonly Dictionary<int, (byte shape, byte color)> Hidden = new();

        /// <summary>Hacks already made from this terminal in this house (kept with the opened doors and safes, so replicated).</summary>
        public int TerminalUses(int terminal)
        {
            int n = 0;
            while (n < OpenKeys.TerminalUses && OpenedKeys.Contains(OpenKeys.Terminal(terminal, n))) n++;
            return n;
        }
        public bool IsOpened(int key) => OpenedKeys.Contains(key);
        public int TerminalCharges(int terminal) => Mathf.Max(0, Tuning.Player.Interaction.TerminalHacks - TerminalUses(terminal));
        double IWorldState.Now => Session.ServerTime;

        /// <summary>The ways on from the house just left (rows of the next column).</summary>
        public IReadOnlyList<int> RouteOptions => Route != null ? Route.Next(Level.Index, Level.Lane) : System.Array.Empty<int>();

        /// <summary>Where the team trades now: the hatch in a house, the stash board in the sewer.</summary>
        /// <summary>Where the stash board hangs for the local player (the hatch of the house they are at), null outside a house.</summary>
        public Vector3? TradePosition => LocalPlayer != null ? Sewer.TradePositionFor(LocalPlayer.transform.position) : Sewer.TradePositionFor(Vector3.zero);

        /// <summary>A player standing here can use the stash of a hatch (the entry or the exit of the house).</summary>
        public bool CanTradeAt(Vector3 position) => Sewer.StashAt(position) != null;
        float m_NextReveal;
        /// <summary>Where each player's eyes last looked round the map from, in which house, with how many openings in its walls.</summary>
        readonly Dictionary<PlayerController, (ExplorationMap map, Vector3 eye, int openings)> m_LookedFrom = new();
        /// <summary>Eyes that moved less than this see no more of the map than they did, metres (a tile is half a metre).</summary>
        const float LookAgainAfter = 0.05f;
        /// <summary>The stash in the house's entry hatch: what came up from the car (it stays in the house unless carried to the exit).</summary>
        public TeamStash Stash { get; } = new();
        public RunState Run => m_Run;
        /// <summary>The house's quota: the fuel a drive on costs by an average way (each way its share of it, <see cref="CostOf"/>).</summary>
        public int Quota => m_Run.Quota;
        public int Collected => m_Run.Collected;

        /// <summary>The fuel the drive to the house in row <paramref name="lane"/> of the next column costs (every peer works it out the same way).</summary>
        public int CostOf(int lane) => Vehicles.CarUpgrades.EngineCost(RunState.RouteCost(Quota, RunState.RouteShare(Level.RunSeed, Level.Index + 1, lane, m_Run.Settings.RouteFuel)),
            Upgrades.Level(Vehicles.CarUpgrade.Engine), GameUpgradeBench.UpgradeSettings); // (the upgraded engine burns less)

        public int CostInto(int depth, int lane)
        {
            // the quota of the house the drive leaves: this one's as it is now, a later one's at today's penalties; none from the camp
            int from = depth - 1;
            int quota = from == Level.Index ? Quota : from < 0 ? 0 : m_Run.QuotaOf(from);
            return Vehicles.CarUpgrades.EngineCost(RunState.RouteCost(quota, RunState.RouteShare(Level.RunSeed, depth, lane, m_Run.Settings.RouteFuel)),
                Upgrades.Level(Vehicles.CarUpgrade.Engine), GameUpgradeBench.UpgradeSettings);
        }

        /// <summary>What each way on from here costs, in the order of <see cref="RouteOptions"/> (the HUD's fuel ticks).</summary>
        public void RouteCosts(List<int> output)
        {
            output.Clear();
            var options = RouteOptions;
            for (int i = 0; i < options.Count; i++) output.Add(CostOf(options[i]));
        }

        /// <summary>The cheapest way on from here (what the team must at least get).</summary>
        public int CheapestCost
        {
            get
            {
                var options = RouteOptions;
                if (options.Count == 0) return Quota;
                int best = int.MaxValue;
                for (int i = 0; i < options.Count; i++) best = Mathf.Min(best, CostOf(options[i])); // (no boxed enumerator: read every frame)
                return best;
            }
        }

        /// <summary>
        /// The fuel the team is after now: the way chosen (the car standing in its tunnel), else the cheapest — the fuel on
        /// the HUD and "enough" everywhere mean this.
        /// </summary>
        public int FuelNeeded
        {
            get
            {
                if (ChosenLane >= 0) return CostOf(ChosenLane);
                var sewer = TheSewer;
                var car = TheCar;
                var options = RouteOptions;
                if (sewer != null && car != null && options.Count > 0)
                {
                    int way = SewerBranches.WayOf(sewer.BranchAt(car.transform.position), options.Count);
                    if (way >= 0) return CostOf(options[way]);
                }
                return CheapestCost;
            }
        }
        public int RunTotal => m_Run.RunTotal;
        public RunPhase Phase => m_Run.Phase;
        public double AlarmUntil => m_Run.AlarmUntil;
        public bool AlarmActive => m_Run.AlarmActive(Session.ServerTime);

        /// <summary>Where the last alarm reported an intruder (replicated: <see cref="ApplyAlarm"/>).</summary>
        public Vector3 AlarmAt { get; internal set; }

        /// <summary>Client: where the server's last alarm is.</summary>
        public void ApplyAlarm(Vector3 at) => AlarmAt = at;

        /// <summary>The floor the alarm was raised for (<see cref="Stealth.Game.AlarmSpeakers.FloorOf"/>), on every peer.</summary>
        public int AlarmFloor => FloorOfAlarm(AlarmAt);

        static int FloorOfAlarm(Vector3 at) => Stealth.Game.AlarmSpeakers.FloorOf(at, ActiveLevel.Layout != null ? ActiveLevel.Layout.Floors : 1);

        public bool AlarmAround(Vector3 position)
        {
            var l = ActiveLevel.Layout;
            return AlarmActive && l != null && position.y >= LevelLayout.Underground && l.RoomAt(position + Vector3.up * 0.3f) != null;
        }

        LevelLayout m_SpeakersOf;
        List<AlarmSpeaker> m_Speakers = new();

        /// <summary>The house's alarm speakers, planned once per house from its plan and seed (every peer the same).</summary>
        public IReadOnlyList<AlarmSpeaker> AlarmSpeakers
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return System.Array.Empty<AlarmSpeaker>();
                if (m_SpeakersOf != l) (m_SpeakersOf, m_Speakers) = (l, Stealth.Game.AlarmSpeakers.Plan(l.Plan, l.Seed, Tuning.Run.Rules.AlarmSound));
                return m_Speakers;
            }
        }

        /// <summary>Any banner on this peer (the HUD shows it, the sound director answers it).</summary>
        public static readonly Signal<string> BannerShown = new();

        // ------------------------------------------------------------------ binding (called by the network twin)

        public void Bind(IGameLink link, bool isServer)
        {
            Scopes.Begin(Scope.Session);
            Instance = this;
            m_Link = link;
            IsServerSide = isServer;
            m_Run = new RunState(Tuning.Run.Rules);
            World.Set(this);
            if (!isServer) return;
            CampSite.LoadCampServer();
            // A run starts in the sewer, at the first fork (tests and -level start right in a house).
            int forcedLevel = DevFlags.TakeLevel();
            if (DevFlags.StartInHouse || forcedLevel > 0)
            {
                m_RunSeed = 0; // a run that starts right in a house: a fresh seed
                Starts.StartLevel(forcedLevel, 0);
            }
            else if (Session.Launcher?.Saved is { } saved) Saves.ContinueServer(saved);
            else Starts.StartRunServer();
        }

        public void Unbind()
        {
            FrameBudget.Covered = UiFocus.Loading = false;
            Moves.CancelServer();
            CampSite.SaveCampServer();
            ActiveLevel.Clear();
            SewerScene.LeaveSewerLocal();
            m_Link = null;
            World.Clear(this);
            if (Instance == this) Instance = null;
            Scopes.Begin(Scope.Session); // back in the menu: nothing of the session stays
        }

        /// <summary>Client: the server's view of the run.</summary>
        public void ApplyReplicated(LevelInfo level, int quota, int collected, int runTotal, RunPhase phase, double alarmUntil,
            double leaveAt, double goAt, int chosenLane)
        {
            m_Run.Difficulty = level.Terms.Difficulty;
            m_Run.ApplyReplicated(level.Index, quota, collected, runTotal, phase, alarmUntil);
            LeaveAt = leaveAt;
            GoAt = goAt;
            ChosenLane = chosenLane;
            if (!level.Equals(Level))
            {
                if (Level.RunSeed == 0) JoinedHouse = level.Seed;
                if (level.RunSeed != Level.RunSeed) Scopes.Begin(Scope.Run); // the server began a run (the camp again)
                Level = level;
                EnsureRoute(level.RunSeed, level.Terms);
                Arrivals.BuildLocal();
            }
            if (!Moves.Switching) SewerScene.SyncLocation(); // (else once it is over: the house comes before the phase that goes with it)
        }

        /// <summary>Client: the server's hacked doors and cracked safes.</summary>
        public void ApplyOpened(IEnumerable<int> keys)
        {
            OpenedKeys.Clear();
            foreach (var k in keys) OpenedKeys.Add(k);
        }

        /// <summary>Client: the server opened or shut one thing.</summary>
        public void ApplyOpened(int key, bool open) => OpenedKeys.Set(key, open);

        /// <summary>The run's route, as long as the lobby chose (every peer lays the same one).</summary>
        internal void EnsureRoute(int runSeed, RunTerms terms)
        {
            int houses = Tuning.Run.Rules.HousesOf(terms.Length);
            if (Route == null || Route.RunSeed != runSeed || Route.Houses != houses) Route = new RunMap(runSeed, Tuning.Run.Rules.LateHouses, houses);
        }

        // ------------------------------------------------------------------ the sewer between houses

        // ------------------------------------------------------------------ level lifecycle

        /// <summary>
        /// Every peer: builds the house of <paramref name="info"/> (its layout from the background generation when it is
        /// the house the drive went to, else generated now), a piece per step.
        /// </summary>
        internal IEnumerator BuildLocalSteps(LevelInfo info, bool canWait)
        {
            if (info.Seed == 0 || info.Seed == BuiltSeed) yield break;
            BuiltSeed = info.Seed;
            if (DriveUntil <= 0) SewerScene.LeaveSewerLocal(); // (on the drive the car is still in it: UpdateDrive takes it away)
            // Every peer: the streams of this house restart from its seed (cosmetic rolls match across peers too).
            LevelRandom.Begin(info.Seed);
            UnityEngine.Random.InitState(LevelRandom.Mix(info.Seed, (int)RandomChannel.Engine, 0));
            var level = Tuning.LevelOf(HouseKinds.Of(info.Seed, info.Index)); // (the test rooms: their own settings)
            ItemCatalog.ConfigureLoot(level.Loot.Table); // what this house's loot is (every peer: the same table)
            FrameBudget.Begin(HouseStep.Plan);
            var made = canWait ? Arrivals.TaskFor(info) : null;
            while (made != null && !made.IsCompleted) { FrameBudget.EndFrame(); yield return null; }
            var layout = made?.Result ?? LevelGenerator.Generate(info.Seed, info.Index, level.Building, GameArrival.SecurityOf(level, info), Mathf.Max(1, info.Players), level.Features, info.Conspiracy);
            // what this house places and the game does not hold always (P27): loaded before it is built — on the drive
            // asynchronously, a house built at once in this frame
            FrameBudget.Begin(HouseStep.Furniture);
            var kinds = new HashSet<PropKind>(HouseManifest.PropKinds(layout));
            foreach (var _ in Art.LoadSteps(kinds, HouseManifest.Looks(layout), canWait)) yield return null;
            FrameBudget.Begin(HouseStep.Look);
            foreach (var _ in VisualStyles.LoadSteps(layout, kinds, canWait)) yield return null; // (its look, the derelict furniture of an abandoned house, the scans it places)
            foreach (var _ in ActiveLevel.LoadSteps(layout, Art)) yield return null;
            int build = ++m_Builds;
            Exploration = new ExplorationMap(layout);
            Pings.Clear();
            ApplyAtmosphere();
            FrameBudget.Begin(HouseStep.Style);
            foreach (var _ in VisualStyles.ReapplySteps()) yield return null; // (a piece of a frame at a time: FrameBudget)
            // the house before is let go only now: the styles go on over many frames, and until a piece is dressed anew it still
            // wears the look of the house before — let go earlier, those materials were destroyed under it (pink, for everyone)
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(ReleaseAfterTeardown(build));
            if (Debug.isDebugBuild)
                foreach (var _ in VisualStyles.AuditMissing()) yield return null; // (dev builds: what would draw pink, named)
            // (the server holds the car's arrival until every peer says so — and a peer says so once its house's light is solved)
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(ReportWhenLit(info.Seed));
            else LocalPlayer?.ReportBuilt(info.Seed);
            if (LocalPlayer != null) LocalPlayer.Air.SnapAir(); // under the house in the sewer: its air at once
            Debug.Log($"[Game] Level {info.Index} built: seed {info.Seed}, {HouseKinds.Name(layout.Kind)} ({layout.Mass}) {layout.SizeX:0}x{layout.SizeZ:0} m, {layout.Rooms.Count} rooms, {layout.Floors} floors for {layout.Players} players");
        }

        /// <summary>Every peer: says the house is built once its bounce light is solved (<see cref="Arrival.LightWait"/> at most) and its rooms' reflections are taken (<see cref="Arrival.PicturesWait"/>).</summary>
        IEnumerator ReportWhenLit(int seed)
        {
            float from = Time.realtimeSinceStartup;
            var frames = new FrameLog();
            // (a few frames first: the field sees the furniture and the style that went up in the last steps)
            for (int i = 0; i < 3; i++) yield return null;
            while (!RoomGIField.LightReady(seed) && Time.realtimeSinceStartup - from < Arrival.LightWait)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            if (BuiltSeed != seed) yield break; // (another house started meanwhile)
            if (!RoomGIField.LightReady(seed)) Debug.LogWarning($"[Game] house {seed}: its light is not solved after {Arrival.LightWait:0} s — it shows unlit until it is");
            else if (Debug.isDebugBuild) Debug.Log($"[Game] house {seed}: light solved {Time.realtimeSinceStartup - from:0.0} s after it was built (the game's frames meanwhile: {frames})");
            // (then its rooms' reflections, so that nothing of the house is left to do once the team walks in)
            float lit = Time.realtimeSinceStartup;
            frames = new FrameLog();
            while (BuiltSeed == seed && !RoomProbeField.PicturesReady(seed) && Time.realtimeSinceStartup - lit < Arrival.PicturesWait)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            while (BuiltSeed == seed && LocalPlayer == null) yield return null; // (joining on a drive: its player comes later)
            if (BuiltSeed != seed) yield break;
            if (Debug.isDebugBuild) Debug.Log($"[Game] house {seed}: its rooms' reflections {(RoomProbeField.PicturesReady(seed) ? "taken" : "not all taken")} after {Time.realtimeSinceStartup - lit:0.0} s (the game's frames meanwhile: {frames})");
            LocalPlayer.ReportBuilt(seed);
        }

        /// <summary>Houses built so far this play: a release belongs to the build that started it.</summary>
        int m_Builds;

        /// <summary>A couple of frames after a house went up: the old one is destroyed by then — the furniture only it placed is let go.</summary>
        IEnumerator ReleaseAfterTeardown(int build)
        {
            yield return null;
            yield return null;
            if (build != m_Builds) yield break; // (another house began meanwhile: its own build lets go of what it does not place)
            int released = Art != null ? Art.ReleaseUnwanted() : 0;
            if (released > 0) Debug.Log($"[Content] {released} kinds of furniture of the house before let go ({Art.HeldCount} held)");
            int looks = VisualStyles.ReleaseUnwanted();
            if (looks > 0) Debug.Log($"[Content] {looks} looks, model families and scans of the house before let go ({VisualStyles.HeldCount} held)");
        }

        /// <summary>The level settings of the house now standing (<see cref="Tuning.LevelOf"/>: the test rooms have their own).</summary>
        internal static LevelConfig HouseLevel => Tuning.LevelOf(ActiveLevel.Layout != null ? ActiveLevel.Layout.Kind : HouseKind.Office);

        internal static void ApplyAtmosphere()
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Stealth.Level.LightMath.GasFog;
            RenderSettings.fogDensity = 0.045f;
            // Night: no fill light from nowhere, no sky reflections — only the lamps and the moon light anything up.
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Stealth.Level.LightMath.NightAmbient;
            RenderSettings.reflectionIntensity = 0f; // (the sky mirrors nothing; the rooms' probes do not depend on it)
            QualitySettings.realtimeReflectionProbes = true; // the rooms' reflections (RoomProbes)
        }



        // ------------------------------------------------------------------ server API

        /// <summary>Spawns a robot / device of the given kind (server). Returns null if there is no prefab.</summary>
        public GameObject SpawnRobotServer(RobotKind kind, Vector3 position, Quaternion rotation)
        {
            int i = (int)kind;
            if (RobotPrefabs == null || i >= RobotPrefabs.Length || RobotPrefabs[i] == null) return null;
            var obj = Session.Spawn(LookOfServer(kind, RobotPrefabs[i]), position, rotation);
            Spawned.Add(obj);
            return obj;
        }

        /// <summary>Server: the prefab a new robot of <paramref name="kind"/> is — its <paramref name="own"/>, or another look of the kind (<see cref="RobotLooks"/>, <see cref="RobotRoster.LookOf"/>).</summary>
        GameObject LookOfServer(RobotKind kind, GameObject own)
        {
            if (RobotLooks == null || RobotLooks.Length == 0) return own;
            m_Looks.Clear();
            m_Looks.Add(own);
            foreach (var look in RobotLooks)
                if (look != null && look.TryGetComponent<Detector>(out var d) && d.Kind == kind) m_Looks.Add(look);
            int seed = ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0;
            return m_Looks[RobotRoster.LookOf(seed, Spawned.Count, m_Looks.Count)];
        }

        /// <summary>Spawns a loot item (server): level loot and items dropped from inventories.</summary>
        public WorldItem SpawnItemServer(byte shape, byte color, Vector3 position, float yaw) => SpawnItemServer(shape, color, position, Quaternion.Euler(0, yaw, 0));

        /// <summary>Server: a loot item at <paramref name="position"/> in any pose (standing on a shelf, leaning in a rack).</summary>
        public WorldItem SpawnItemServer(byte shape, byte color, Vector3 position, Quaternion rotation) =>
            Session.Spawn(ItemPrefab, position, rotation, go => go.GetComponent<WorldItem>().SetLook(shape, color))
                .GetComponent<WorldItem>();

        public void AddCollectedServer(int value) => m_Run.Deposit(value);

        /// <summary>Server, cheat: every robot and device switched off for good (hacked for a day).</summary>
        public void KillAllRobotsServer()
        {
            foreach (var d in Detector.All.ToArray()) d.HackServer(86400f);
            Banner(Loc.Pack("banner.cheat_robots_off"));
        }

        /// <summary>Server, cheat: fuel for any way on from this house.</summary>
        public void FillQuotaServer()
        {
            int most = Quota;
            foreach (int lane in RouteOptions) most = Mathf.Max(most, CostOf(lane));
            if (Collected < most) AddCollectedServer(most - Collected);
        }

        /// <summary>
        /// Server: an intruder is reported at <paramref name="position"/> — one event, not a state: the loudspeakers tell every
        /// floor, the lamps burn red for a moment, and the servants that look for players go to that floor and search it
        /// (<see cref="RunSettings.AlarmSearchTime"/>); the renegades answer nobody's alarm.
        /// </summary>
        public void RaiseAlarmServer(Vector3 position)
        {
            int floor = FloorOfAlarm(position);
            bool news = m_Run.RaiseAlarm(Session.ServerTime, floor);
            if (news)
            {
                AlarmAt = position;
                Danger.RaiseDangerServer(DangerEvent.Alarm);
            }
            Sewer.Bot?.HideServer(ActiveLevel.Layout); // the team's storage robot runs home to the basement
            float search = Tuning.Run.Rules.AlarmSearchTime;
            var called = new List<RobotController>();
            foreach (var robot in RobotController.Robots)
                if (!robot.HeedsAlarm(floor)) continue;
                else if (robot.Answers(true)) called.Add(robot);
                else robot.AlarmServer(position, floor, search); // (busy with someone: after that; it takes no place)
            // the nearest few to the spot, each to its own place round it (they jammed in it); the rest spread over the floor
            float Way(RobotController r) => Vector3.Distance(r.transform.position, position) + (Perception.SameFloor(r.transform.position, position) ? 0f : 25f); // (another floor: round by the stairs)
            called.Sort((a, b) => Way(a).CompareTo(Way(b)));
            var crew = called.GetRange(0, Mathf.Min(called.Count, Mathf.Max(1, Tuning.Run.Rules.AlarmSpotCrew)));
            var to = RobotController.PlacesRound(position, crew, NavMesh.AllAreas);
            for (int i = 0; i < called.Count; i++)
                if (i < to.Length) called[i].AlarmServer(to[i], floor, search);
                else if (news || !called[i].SearchesFloor(floor)) called[i].AlarmServer(called[i].SearchSpot(floor), floor, search); // (raised again, a searching one keeps to its search)
        }

        /// <summary>Players in the session (at least 1).</summary>
        internal static int TeamSize => Mathf.Max(1, PlayerController.All.Count);

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("GameManager.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            World.Tell(); // what was opened, shut or switched since the last frame
            FrameBudget.Covered = Moves.Moving || UiFocus.Loading;
            if (IsServerSide && Moves.Switching) return; // (half a house: its rules rest until it stands)
            var gmRevealMapMark = s_GmRevealMap.Auto();
            Pings.Expire(Time.time);
            RevealMap();
            gmRevealMapMark.Dispose();
            _ = Book; // this run's recipes on every peer (a blueprint's worth reads them)
            var gmHolesWallsMark = s_GmHolesWalls.Auto();
            Crafting.UpdateHoles();
            Walls.UpdateWallBreaks();
            Showroom.UpdatePlatform();
            Zoo.UpdatePlatform();
            Ward.UpdatePlatform();
            gmHolesWallsMark.Dispose();
            var gmDriveSewerMark = s_GmDriveSewer.Auto();
            Arrivals.PrepareNextHouse();
            Arrivals.UpdateDrive();
            SewerScene.EnsureHouseSewer();
            gmDriveSewerMark.Dispose();
            if (!IsServerSide) return;
            var gmCampArrivalMark = s_GmCampArrival.Auto();
            CampSite.UpdateCampServer();
            Arrivals.UpdateArrivalServer();
            gmCampArrivalMark.Dispose();
            if (DriveUntil > 0 && Phase == RunPhase.Playing && !Arrivals.Arriving && !Arrivals.AwaitingPeers && Session.ServerTime >= ArriveAt)
            {
                DriveUntil = 0; // the car stands at the gate: the team gets out
                CampSite.NoteArrivalForCampServer();
                Saves.SaveServer();
                UpgradeBench.ReleaseMuleServer();
                Banner(Loc.Pack("banner.house", Level.Index + 1));
            }
            var gmShredderMark = s_GmShredder.Auto();
            Sewer.UpdateShredderServer();
            gmShredderMark.Dispose();
            if (m_Run.SetPlayers(TeamSize))
                Banner(Loc.Pack("banner.team_quota", m_Run.Players, Quota));
            var gmStatsMark = s_GmStats.Auto();
            Stats.UpdateStatsServer();
            gmStatsMark.Dispose();
            Choosing.UpdateChoosingServer();
            if (Phase == RunPhase.Sewer) { Sewer.UpdateSewer(); return; }
            if (Phase != RunPhase.Playing || PlayerController.All.Count == 0) return;
            var gmLuresHacksSensorsMark = s_GmLuresHacksSensors.Auto();
            Features.UpdateLures();
            Hacks.UpdateHacks();
            Crafting.UpdateRoboSensorsServer();
            gmLuresHacksSensorsMark.Dispose();
            var gmDoorsLiftMark = s_GmDoorsLift.Auto();
            Features.UpdateDryers();
            Locks.UpdateStorageDoor();
            Doors.UpdateDoorsServer();
            Lifts.UpdateLift();
            gmDoorsLiftMark.Dispose();
            var gmObjectiveEntryMark = s_GmObjectiveEntry.Auto();
            Objective.UpdateObjective();
            UpdateHouseEntry();
            gmObjectiveEntryMark.Dispose();
            var gmRouteReinforcementsCaptivesMark = s_GmRouteReinforcementsCaptives.Auto();
            try
            {
                if (SewerSite != null && SewerSite.UnderHouse && SewerSite.Built && ActiveLevel.Ready) Sewer.UpdateRouteServer(); // (may drive off)
                if (Phase != RunPhase.Playing) return;
                UpdateReinforcements();
                if (!Captives.UpdateCaptivesServer()) return; // somebody is up, or comes back by themself
            }
            finally { gmRouteReinforcementsCaptivesMark.Dispose(); }
            if (!m_Run.Wipe()) return;
            Saves.ForgetServer();
            Banner(Loc.Pack("banner.run_over", RunTotal));
        }

        /// <summary>
        /// The map clears around the players: the server reveals around everyone, a client also around itself at once
        /// (it would arrive from the server a moment later anyway).
        /// </summary>
        void RevealMap()
        {
            var map = Exploration;
            if (map == null || Time.time < m_NextReveal) return;
            m_NextReveal = Time.time + 0.2f;
            float radius = Tuning.Player.Team.RevealRadius;
            foreach (var p in PlayerController.All)
            {
                if (!IsServerSide && p != LocalPlayer) continue;
                var eye = p.Camera != null && p.IsOwner ? p.Camera.transform.position : p.transform.position + Vector3.up * p.Height * 0.9f;
                if (eye.y < LevelLayout.Underground) continue; // down in the basement or the sewer: the house's floor is not seen through
                int openings = map.Layout.Plan?.Openings.Count ?? 0; // (a wall broken through is one more)
                if (m_LookedFrom.TryGetValue(p, out var last) && last.map == map && last.openings == openings && (last.eye - eye).sqrMagnitude < LookAgainAfter * LookAgainAfter) continue;
                m_LookedFrom[p] = (map, eye, openings);
                map.RevealAround(eye, radius, Tuning.Player.Team.OutsideRevealRadius);
            }
        }

        // ------------------------------------------------------------------ pings and marks

        /// <summary>Server: a player pinged a spot or marked a robot — everyone hears and sees it.</summary>
        public void CalloutServer(ulong owner, PingKind kind, Vector3 position, Detector target)
        {
            var team = Tuning.Player.Team;
            if (!Pings.TryCallout(owner, Time.time, team.Cooldown)) return;
            if (target != null) target.MarkServer(Session.ServerTimeF + team.MarkDuration);
            ulong id = target != null ? target.NetId : 0;
            Link.BroadcastPing(owner, kind, position, id);
        }

        /// <summary>Every peer: a teammate's ping (delivered by the network twin).</summary>
        public void ReceivePing(ulong owner, PingKind kind, Vector3 position, ulong target)
        {
            var team = Tuning.Player.Team;
            float duration = kind is PingKind.Enemy or PingKind.Thing or PingKind.Help ? team.MarkDuration : team.PingDuration;
            Pings.Add(new TeamPing { Owner = owner, Kind = kind, Position = position, Target = target, Born = Time.time, Until = Time.time + duration });
            var bank = Audio.Sfx.Bank;
            Audio.Sfx.Ui(kind is PingKind.Enemy or PingKind.Thing ? bank?.Mark : bank?.Ping, 0.8f);
        }

        internal int m_Reinforcements;

        /// <summary>
        /// Server: the house's awareness (<see cref="GameDanger.UpdateAwarenessServer"/>: the armed guards at full awareness),
        /// and — only if switched on (<see cref="RunSettings.PeriodicReinforcements"/>, off by default) — the old extra robots
        /// on the house's clock (<see cref="ReinforcementClock"/>), quietly, through the furthest room of the ground floor.
        /// </summary>
        void UpdateReinforcements()
        {
            var layout = ActiveLevel.Layout;
            if (layout == null || layout.PatrolPoints.Count == 0 || DriveUntil > 0 || !m_HouseEntered) return;
            var s = m_Run.Settings;
            Danger.UpdateAwarenessServer(layout);
            if (!s.PeriodicReinforcements) return;
            int due = s.ReinforcementsFor(layout.FloorArea).Due(HouseClock);
            if (m_Reinforcements >= due) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.Reinforcements, m_Reinforcements));
            m_Reinforcements++;
            var roster = HouseLevel.Security.Roster.Robots;
            var tier = AwarenessStage >= AwarenessStage.Full ? DangerZone.Red : DangerZone.Yellow;
            var kind = RobotRoster.PickReinforcement(roster, layout.LevelIndex, rng, tier, layout.Kind, HouseLevel.Security.Roster.ByHouse);
            var at = FurthestEntry(layout);
            if (SpawnRobotServer(kind, at, Quaternion.identity) == null) return; // quietly: no banner, no sound (the house's clock shows it)
            Debug.Log($"[Game] Reinforcement #{m_Reinforcements}: {kind} at {at}");
        }

        /// <summary>The ground floor's patrol point furthest from every player (on the navmesh): where things come in unseen.</summary>
        internal Vector3 FurthestEntry(LevelLayout layout)
        {
            Vector3 best = layout.PatrolPoints[0];
            float bestScore = -1f;
            foreach (var p in layout.PatrolPoints)
            {
                if (LevelLayout.FloorOf(p.y) != 0 || layout.IsVault(p)) continue;
                float score = float.MaxValue;
                foreach (var pl in PlayerController.All) score = Mathf.Min(score, Vector3.Distance(p, pl.transform.position));
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (NavMesh.SamplePosition(best, out var hit, 3f, NavMesh.AllAreas)) best = hit.position;
            return best;
        }

        // ------------------------------------------------------------------ requests

        public void RequestRestart()
        {
            Link.RequestRestart();
        }

        /// <summary>Enough fuel for the way the team is after (<see cref="FuelNeeded"/>).</summary>
        public bool QuotaMet => Collected >= FuelNeeded;


        // ------------------------------------------------------------------ locked doors and safes



        /// <summary>Server, cheat: a house of this kind now (<see cref="GameStarts.StartHouseServer"/>).</summary>
        public void StartHouseServer(HouseKind kind) => Starts.StartHouseServer(kind);

        /// <summary>Server, cheat: the same behind the loading screen (<see cref="GameMoves"/>).</summary>
        public void SwitchHouseServer(HouseKind kind) => Moves.SwitchHouseServer(kind);

        public bool Moving => Moves.Moving;
        public string MoveTitle => Moves.Title;
        public float MoveProgress => Moves.Progress;
        public float DriveProgress => Arrivals.Progress;

        /// <summary>The autopilot: a house of <paramref name="kind"/> where the conspiracy theorist lives (<see cref="GameStarts.StartConspiracyHouseServer"/>).</summary>
        public void StartConspiracyHouseServer(HouseKind kind) => Starts.StartConspiracyHouseServer(kind);

        /// <summary>Server: a player pressed R after a failed run (<see cref="GameStarts.RestartRunServer"/>).</summary>
        public void RestartRunServer() => Starts.RestartRunServer();

        // ------------------------------------------------------------------ banners

        /// <summary>Server: a banner for everyone — a <see cref="Loc.Pack"/>ed text, each peer reads it in its own language.</summary>
        internal void Banner(string text)
        {
            Link.BroadcastBanner(text);
        }

        /// <summary>Every peer: show a banner (delivered by the network twin).</summary>
        public void ShowBanner(string text)
        {
            text = Loc.Unpack(text);
            Debug.Log("[Game] " + text);
            BannerShown.Raise(text);
        }

        /// <summary>Server time the car stops beside the alcove in the new house's basement, replicated.</summary>
        public double ArriveAt { get; set; }

        /// <summary>Server time the car drove off, replicated.</summary>
        public double DepartAt { get; set; }

        /// <summary>Where the car drove off from in its tunnel (x, heading in radians, z: the tunnel's frame) and how fast (w), replicated.</summary>
        public Vector4 DriveFrom { get; set; }

        /// <summary>The tunnel the car drove off down (<see cref="SewerLocation.BranchFrame"/>), replicated; −1 none.</summary>
        public int DriveBranch { get; set; } = -1;

        /// <summary>The camp's progress: the host's own, a copy from the host on the others.</summary>
        public MetaProgress Camp { get; } = new();

        /// <summary>The camp's tuning (thresholds, unlocks).</summary>
        public static MetaSettings CampRules => Configs.Tuning.Meta.Rules;

        /// <summary>
        /// The house the reactor part about now first lay in (-1: none about) — the courier waits under every later one
        /// (<see cref="MetaRules.CourierHere"/>); replicated by the network twin (<see cref="ApplyPartHouse"/>).
        /// </summary>
        public int PartHouse { get; internal set; } = -1;

        /// <summary>
        /// The errand the camp's chief gave the team (a <see cref="CampBuilding"/>; -1: none) and the counter it waits for:
        /// shown to everyone under the tasks until the camp's counter gets there (then it is gone — the chief gives the next
        /// one when the team is in the camp again); replicated by the network twin (<see cref="ApplyErrand"/>).
        /// </summary>
        public int Errand { get; internal set; } = -1;

        public int ErrandTarget { get; internal set; }

        /// <summary>The errand was asked of the car's terminal: its AI says it, the camp's chief stays silent.</summary>
        public bool ErrandFromCar { get; internal set; }

        /// <summary>Fuel put into the shredder over what the drive needs since the button was last pressed (full: ready).</summary>
        public int TeleportCharge { get; internal set; }

        /// <summary>The button can be pressed: fitted and charged.</summary>
        public bool TeleportReady => Upgrades.Level(CarUpgrade.Teleport) > 0 && TeleportCharge >= GameCarExtras.TeleportNeed;

        /// <summary>How charged it is, 0..100 (the button's prompt).</summary>
        public int TeleportChargePercent => Mathf.Clamp(TeleportCharge * 100 / GameCarExtras.TeleportNeed, 0, 100);

        /// <summary>
        /// How much of a deposit charges the teleport (pure): only the fuel over what the drive needs — the part of
        /// <paramref name="added"/> that takes the tank from <paramref name="before"/> above <paramref name="need"/>.
        /// </summary>
        public static int OverTheNeed(int before, int added, int need) => Mathf.Max(0, before + added - Mathf.Max(before, need));

        /// <summary>The cassette in the car's radio (its song, 0..ItemCatalog.CassetteSongs − 1), −1: none.</summary>
        public int Cassette { get; internal set; } = -1;

        /// <summary>The team is in the camp of survivors: the run's first sewer, the car not on its way yet.</summary>
        public bool InCamp => Phase == RunPhase.Sewer && Level.Index == RunMap.StartDepth && DriveUntil <= 0;

        /// <summary>Server: a player onto the edge of their bed in the bunkroom, facing out into the room (they sit while they pick their look).</summary>
        public static void SitDownServer(PlayerController p)
        {
            var sewer = GameChoosing.CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.Seat(p.Slot);
            p.Placement.PlaceServer(sewer.transform.TransformPoint(at + Vector3.up * CampPlan.SeatTop), yaw + sewer.transform.eulerAngles.y);
        }

        /// <summary>Server: a player up from their bed (the look picked, or a new run): in front of it, facing the room.</summary>
        public static void StandUpServer(PlayerController p)
        {
            var sewer = GameChoosing.CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.StandBy(p.Slot);
            p.Placement.PlaceServer(sewer.transform.TransformPoint(at), yaw + sewer.transform.eulerAngles.y);
        }

        /// <summary>Bumped on every change of the keypads' entries (the network twin resends them).</summary>
        public int SafeEntriesVersion { get; internal set; }

        /// <summary>The entries for the wire, one int a safe (<see cref="CodeLock.Wire"/>).</summary>
        public IEnumerable<int> SafeEntryWire
        {
            get { foreach (var kv in CodeSafes.SafeEntries) yield return CodeLock.Wire(kv.Key, kv.Value); }
        }

        public CodeEntry SafeEntry(int safe) => CodeSafes.SafeEntries.TryGetValue(safe, out var e) ? e : default;

        /// <summary>The workbench in the car's bed: what lies on it (it rides with the car the whole run).</summary>
        public TeamStash Bench { get; } = new(CraftBook.BenchSize, CraftBook.BenchSize);

        /// <summary>The recipes the team has made this run (a bit per recipe of <see cref="Book"/>): the bench shows their result.</summary>
        public int KnownRecipes { get; internal set; }

        /// <summary>
        /// The last press of «combine», for every peer's bench: its count in the high bits, what came of it in the low byte
        /// (<see cref="BenchOutcome"/>) and the shape that was made or broke in the next.
        /// </summary>
        public int LastCombine { get; internal set; }

        /// <summary>What a press of «combine» did.</summary>
        public enum BenchOutcome : byte { None, Made, Failed, Broke }

        /// <summary>This run's recipes (every peer makes the same from the run's seed).</summary>
        public CraftBook Book => CraftBook.Use(Level.RunSeed, Tuning.Items.Crafting);

        /// <summary>Server time until which every robot and camera is stunned (the stun cube), 0 = never. Replicated.</summary>
        public double StunnedUntil { get; internal set; }

        /// <summary>What a crate holds (the same on every call: from the house's seed and the crate).</summary>
        public static List<(byte shape, byte color)> CrateContents(LevelLayout l, int prop, GadgetSettings g, LootSettings loot)
        {
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.CrateContents, prop));
            int count = rng.Next(g.CrateItems.x, g.CrateItems.y + 1);
            int bonus = l.LevelIndex * loot.BonusPerHouse + g.CrateBonus;
            var list = new List<(byte, byte)>();
            for (int i = 0; i < count; i++)
            {
                // only what lies inside the crate (a shovel is longer than the crate: drawn again)
                byte shape = ItemCatalog.LootShape(rng);
                for (int tries = 0; tries < 8 && ItemCatalog.ModelSize(shape).x > SearchCrate.InsideLength; tries++) shape = ItemCatalog.LootShape(rng);
                if (ItemCatalog.ModelSize(shape).x > SearchCrate.InsideLength) shape = ItemCatalog.Battery;
                list.Add((shape, ItemCatalog.FreshColor(shape, ItemCatalog.RandomColor(rng, bonus))));
            }
            return list;
        }

        /// <summary>How many of the team's hack slots are in use (every peer).</summary>
        public int HackedCount
        {
            get
            {
                int n = 0;
                while (Hacks.HackedKind(n) >= 0) n++;
                return n;
            }
        }

        /// <summary>The team's hack slots (every peer): one more while anyone carries an upgraded keyboard.</summary>
        public int MaxHacked => Crafting.CraftedHackSlots();

        readonly LiftState[] m_Lifts = { LiftState.ParkedAt(0), LiftState.ParkedAt(0), LiftState.ParkedAt(0) }; // (LiftRules.Most)

        /// <summary>Where a lift goes and since when (server; replicated by the network twin).</summary>
        public LiftState LiftAt(int lift) => m_Lifts[lift];
        public void SetLift(int lift, LiftState state)
        {
            var was = m_Lifts[lift];
            m_Lifts[lift] = state;
            if (was.From != state.From || was.To != state.To || !was.Start.Equals(state.Start)) World.LiftChanged.Raise(lift);
        }

        /// <summary>Where the job stands, for the task list (every peer: from the replicated keys and the layout).</summary>
        public UI.ObjectiveState ObjectiveStage
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return default;
                return new UI.ObjectiveState
                {
                    Kind = l.Objective,
                    Found = l.Objective switch
                    {
                        ObjectiveKind.Vault => IsOpened(OpenKeys.Stage(JobStage.VaultFound)) || VaultSolved > 0,
                        ObjectiveKind.Conspiracy => IsOpened(OpenKeys.Stage(JobStage.ConspiracyFound)) || SealedSolved > 0,
                        _ => IsOpened(OpenKeys.Stage(JobStage.CageFound)),
                    },
                    Solved = l.Objective == ObjectiveKind.Conspiracy ? SealedSolved : VaultSolved,
                    Locks = l.Objective == ObjectiveKind.Conspiracy ? ConspiracyRoom.Alphabets.Length : l.VaultConsoles.Count,
                    KeyHeld = IsOpened(OpenKeys.Stage(JobStage.CageKeyHeld)),
                    Done = ObjectiveDone,
                };
            }
        }

        /// <summary>How many of the conspiracy hatch's code locks the team has opened.</summary>
        int SealedSolved
        {
            get
            {
                int n = 0;
                for (int part = 0; part < ConspiracyRoom.Alphabets.Length; part++) if (IsOpened(OpenKeys.Safe(ConspiracyRoom.LockIndex(part)))) n++;
                return n;
            }
        }

        /// <summary>How many of the vault's lock panels the team has solved (0 when the house has no vault).</summary>
        public int VaultSolved
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null || l.Objective != ObjectiveKind.Vault) return 0;
                int n = 0;
                for (int i = 0; i < l.VaultConsoles.Count; i++) if (IsOpened(OpenKeys.Console(i))) n++;
                return n;
            }
        }

        /// <summary>The job is done: the vault opened, the hostage freed.</summary>
        public bool ObjectiveDone
        {
            get
            {
                var l = ActiveLevel.Layout;
                if (l == null) return false;
                return l.Objective switch
                {
                    ObjectiveKind.Vault => IsOpened(OpenKeys.Stage(JobStage.VaultEntered)),
                    ObjectiveKind.Hostage => l.Cage >= 0 && IsOpened(OpenKeys.CageOpen(l.Cage)),
                    ObjectiveKind.Conspiracy => IsOpened(OpenKeys.Stage(JobStage.ConspiracyEntered)),
                    _ => false,
                };
            }
        }

        /// <summary>A relay never calls in the name (or the voice) of a player this close to it, metres: they would know.</summary>
        public const float LureNear = 6f;

        [Tooltip("The team's pickup (networked, spawned in the sewer).")]
        [SerializeField] internal GameObject CarPrefab;

        [Tooltip("The team's minibus (networked): ridden instead of the pickup while the run's settings say so (CarSettings.Van).")]
        [SerializeField] internal GameObject VanPrefab;

        /// <summary>The car the team rides this run: the minibus or the pickup (<see cref="Vehicles.CarSettings.Van"/>).</summary>
        internal GameObject TeamCarPrefab => Tuning.Run.Car.Van && VanPrefab != null ? VanPrefab : CarPrefab;

        [Tooltip("The team's storage robot (StorageBot): the stash rides in it.")]
        [SerializeField] internal GameObject StorageBotPrefab;

        /// <summary>What lies in the car's bed (the whole run, replicated).</summary>
        public Cargo Cargo { get; } = new();

        /// <summary>The car's shredder: things thrown into its hopper heap up and are torn up a few at a time into fuel (replicated).</summary>
        public Shredder Shredder { get; } = new();

        /// <summary>Server time until which the drive to the next house is shown on every peer, 0 = not driving. Replicated.</summary>
        public double DriveUntil { get; set; }

        public bool GateOpen => IsOpened(OpenKeys.Gate);

        /// <summary>In the basement the team arrives in.</summary>
        public static bool InBasement(Vector3 position)
        {
            var l = ActiveLevel.Layout;
            return l != null && Basement.Contains(l.Cellar, position);
        }

        /// <summary>What this peer was told of the last house left in this run (nothing before the first).</summary>
        sealed class HouseReport
        {
            public readonly List<HouseTitle> Titles = new();
            public int House;
            public float At = float.NegativeInfinity;
        }

        readonly Scoped<HouseReport> m_Report = new(Scope.Run, () => new HouseReport());

        /// <summary>How long the drive's report shows them after they came, seconds (longer than any drive).</summary>
        const float ReportFor = 240f;

        /// <summary>The last house's titles on this peer (empty until a house is left).</summary>
        public List<HouseTitle> LastTitles => m_Report.Value.Titles;
        IReadOnlyList<HouseTitle> IRunView.LastTitles => LastTitles;

        /// <summary>Which house (1-based) <see cref="LastTitles"/> are of.</summary>
        public int LastTitlesHouse => m_Report.Value.House;

        /// <summary>There are titles, of the house just left: the drive's report shows them.</summary>
        public bool ResultsFresh => LastTitles.Count > 0 && Time.time - m_Report.Value.At < ReportFor;

        /// <summary>The titles of the house just left have come (<see cref="LastTitles"/> holds them).</summary>
        internal void NoteTitles(int house) => (m_Report.Value.House, m_Report.Value.At) = (house, Time.time);

        /// <summary>The car's upgrades this run.</summary>
        public CarUpgrades Upgrades { get; } = new();

        /// <summary>
        /// The car's crates in their stack by the workbench, one and one more per trunk level (<see cref="CarCrates"/>): what
        /// each holds — the team's, for the whole run, like the bench's. A crate takes things once it stands in the stack.
        /// </summary>
        public TeamStash[] Crates { get; } =
        {
            new(CarCrates.Columns, CarCrates.Rows), new(CarCrates.Columns, CarCrates.Rows), new(CarCrates.Columns, CarCrates.Rows),
            new(CarCrates.Columns, CarCrates.Rows),
        };

        /// <summary>The table key of an upgrade's name (<c>upgrade.&lt;name&gt;</c>; its effect: the same key + <c>.what</c>).</summary>
        public static string UpgradeKey(CarUpgrade u) => "upgrade." + u.ToString().ToLowerInvariant();

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
            LevelStartTime = default;
        }
    }
}
