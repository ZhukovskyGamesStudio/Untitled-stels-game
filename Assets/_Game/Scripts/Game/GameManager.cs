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
    public class GameManager : MonoBehaviour, IWorldState
    {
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
        GameObjective m_ObjectivePart;
        GameReconnects m_ReconnectsPart;
        GameRoles m_RolesPart;
        GameSewer m_SewerPart;
        GameShowroom m_ShowroomPart;
        GameStats m_StatsPart;
        GameUpgradeBench m_UpgradeBenchPart;
        GameWalls m_WallsPart;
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
        public GameObjective Objective => m_ObjectivePart ??= new GameObjective(this);
        public GameReconnects Reconnects => m_ReconnectsPart ??= new GameReconnects(this);
        public GameRoles Roles => m_RolesPart ??= new GameRoles(this);
        public GameSewer Sewer => m_SewerPart ??= new GameSewer(this);
        public GameShowroom Showroom => m_ShowroomPart ??= new GameShowroom(this);
        public GameStats Stats => m_StatsPart ??= new GameStats(this);
        public GameUpgradeBench UpgradeBench => m_UpgradeBenchPart ??= new GameUpgradeBench(this);
        public GameWalls Walls => m_WallsPart ??= new GameWalls(this);
        public GameZoo Zoo => m_ZooPart ??= new GameZoo(this);

        public static GameManager Instance { get; private set; }

        [Header("Content")]
        public LevelArt Art;
        public GameObject ItemPrefab;
        [Tooltip("Indexed by RobotKind (robots, devices and the wall camera). Empty entries are skipped.")]
        public GameObject[] RobotPrefabs = new GameObject[RobotRoster.KindCount];
        public GameObject LaserPrefab;

        public static float LevelStartTime { get; private set; }

        /// <summary>
        /// Server: someone climbed up into the house (out of the basement or up the exit's ladder): its clock runs from then
        /// on without a break, wherever the team goes (the sewer under it included) — the
        /// reinforcements count on it (<see cref="HouseTime"/>).
        /// </summary>
        bool m_HouseEntered;

        /// <summary>Server: seconds since the first player climbed up into this house (0 until then).</summary>
        float HouseTime => m_HouseEntered ? Time.time - LevelStartTime : 0f;

        /// <summary>
        /// The server time the house's clock started (the first player up in it), 0 before that — replicated: every peer
        /// shows the clock counting up and when the next reinforcement comes (<see cref="UI.HouseClockRules"/>).
        /// </summary>
        public double HouseClockAt { get; internal set; }

        /// <summary>Client: the server's house clock.</summary>
        public void ApplyHouseClock(double at) => HouseClockAt = at;

        /// <summary>Seconds on the house's clock now (0 until someone is up in the house), on every peer.</summary>
        public float HouseClock => HouseClockAt > 0 ? Mathf.Max(0f, (float)(Session.ServerTime - HouseClockAt)) : 0f;

        /// <summary>Server: the clock starts when the first player is up in the house (the sensors' grace period with it).</summary>
        void UpdateHouseEntry()
        {
            if (m_HouseEntered) return;
            foreach (var p in PlayerController.All)
                if (!p.Downed && p.SeatIndex < 0 && p.transform.position.y > LevelLayout.Underground + 1f)
                {
                    m_HouseEntered = true;
                    LevelStartTime = Time.time;
                    HouseClockAt = Session.ServerTime - Danger.CarriedDanger; // the run's danger so far: the clock does not start at zero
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
        int m_RunSeed;

        /// <summary>Server: the seed of the whole run — every house, loot, robot and patrol follows from it (<see cref="LevelRandom"/>).</summary>
        public int RunSeed => m_RunSeed;

        public LevelInfo Level { get; private set; }
        /// <summary>What the team has seen of this house (every peer; the server reveals, the twin replicates).</summary>
        public ExplorationMap Exploration { get; private set; }
        /// <summary>Teammates' pings and marks on this peer.</summary>
        public PingBoard Pings { get; } = new();
        /// <summary>The route of this run through the sewers (every peer draws it from <see cref="LevelInfo.RunSeed"/>).</summary>
        public RunMap Route { get; private set; }
        /// <summary>The team's votes for the next house (in the sewer).</summary>
        public RouteVotes Votes { get; } = new();
        /// <summary>Server time the team leaves the house (everyone is hiding in the hatch), 0 = not leaving.</summary>
        public double LeaveAt { get; private set; }
        /// <summary>Server time the team goes on to the house it voted for, 0 = still voting.</summary>
        public double GoAt { get; internal set; }
        /// <summary>The row of the next column the team voted for (-1 = not decided).</summary>
        public int ChosenLane { get; internal set; } = -1;
        /// <summary>Hacked doors and cracked safes of this house (<see cref="OpenKeys"/>).</summary>
        internal readonly HashSet<int> OpenedKeys = new();
        public IReadOnlyCollection<int> Opened => OpenedKeys;
        public int OpenedVersion { get; internal set; }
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
        public Vector3? TradePosition => PlayerController.Local != null ? Sewer.TradePositionFor(PlayerController.Local.transform.position) : Sewer.TradePositionFor(Vector3.zero);

        /// <summary>A player standing here can use the stash of a hatch (the entry or the exit of the house).</summary>
        public bool CanTradeAt(Vector3 position) => Sewer.StashAt(position) != null;
        float m_NextReveal;
        /// <summary>The stash in the house's entry hatch: what came up from the car (it stays in the house unless carried to the exit).</summary>
        public TeamStash Stash { get; } = new();
        public RunState Run => m_Run;
        /// <summary>The house's quota: the fuel a drive on costs by an average way (each way its share of it, <see cref="CostOf"/>).</summary>
        public int Quota => m_Run.Quota;
        public int Collected => m_Run.Collected;

        /// <summary>The fuel the drive to the house in row <paramref name="lane"/> of the next column costs (every peer works it out the same way).</summary>
        public int CostOf(int lane) => Vehicles.CarUpgrades.EngineCost(RunState.RouteCost(Quota, RunState.RouteShare(Level.RunSeed, Level.Index + 1, lane, m_Run.Settings.RouteFuel)),
            Upgrades.Level(Vehicles.CarUpgrade.Engine), GameUpgradeBench.UpgradeSettings); // (the upgraded engine burns less)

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
                foreach (int lane in options) best = Mathf.Min(best, CostOf(lane));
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
                var sewer = SewerLocation.Active;
                var car = Vehicles.Car.Active;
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

        public event Action<string> OnBanner;
        /// <summary>Any banner on this peer (the sound director listens).</summary>
        public static event Action<string> BannerShown;

        // ------------------------------------------------------------------ binding (called by the network twin)

        public void Bind(IGameLink link, bool isServer)
        {
            Instance = this;
            m_Link = link;
            IsServerSide = isServer;
            m_Run = new RunState(Tuning.Run.Rules);
            World.Set(this);
            if (!isServer) return;
            CampSite.LoadCampServer();
            // A run starts in the sewer, at the first fork (tests and -level start right in a house).
            if (DevFlags.StartInHouse || DevFlags.ForcedLevel > 0)
            {
                m_RunSeed = 0; // a run that starts right in a house: a fresh seed
                StartLevel(DevFlags.ForcedLevel, 0);
            }
            else StartRunServer();
            DevFlags.ForcedLevel = 0;
        }

        public void Unbind()
        {
            CampSite.SaveCampServer();
            ActiveLevel.Clear();
            LeaveSewerLocal();
            m_Link = null;
            World.Clear(this);
            if (Instance == this) Instance = null;
        }

        /// <summary>Client: the server's view of the run.</summary>
        public void ApplyReplicated(LevelInfo level, int quota, int collected, int runTotal, RunPhase phase, double alarmUntil,
            double leaveAt, double goAt, int chosenLane)
        {
            m_Run.ApplyReplicated(level.Index, quota, collected, runTotal, phase, alarmUntil);
            LeaveAt = leaveAt;
            GoAt = goAt;
            ChosenLane = chosenLane;
            if (!level.Equals(Level))
            {
                Level = level;
                EnsureRoute(level.RunSeed);
                Arrivals.BuildLocal();
            }
            SyncLocation();
        }

        /// <summary>Client: the server's hacked doors and cracked safes.</summary>
        public void ApplyOpened(IEnumerable<int> keys)
        {
            OpenedKeys.Clear();
            foreach (var k in keys) OpenedKeys.Add(k);
            OpenedVersion++;
        }

        void EnsureRoute(int runSeed)
        {
            if (Route == null || Route.RunSeed != runSeed) Route = new RunMap(runSeed, Tuning.Run.Rules.LateHouses);
        }

        // ------------------------------------------------------------------ the sewer between houses

        /// <summary>Every peer: build the sewer when the run is there, take it away when a house starts, flood it when the run ends there.</summary>
        internal void SyncLocation()
        {
            // on the drive the sewer stays as it is (the next house goes up meanwhile; UpdateDrive takes it away behind the car)
            if (DriveUntil > 0 && SewerSite != null && Phase is RunPhase.Sewer or RunPhase.Playing) { if (Phase == RunPhase.Playing && ActiveLevel.Layout == null) Arrivals.BuildLocal(); return; }
            // a new run after the water rose (or another run's sewer): built afresh, dry
            if (Phase == RunPhase.Sewer && SewerSite != null && (SewerSite.Flooded || m_SewerFor != (Level.RunSeed, Level.Index))) LeaveSewerLocal();
            if (Phase == RunPhase.Sewer && SewerSite == null) EnterSewerLocal();
            else if (Phase == RunPhase.Playing)
            {
                // The new house and the phase arrive as separate updates: the house may have been built (and taken
                // away by the sewer) before the phase said "playing" — then it is built again now.
                if (SewerSite != null && !IsHouseSewer(SewerSite)) LeaveSewerLocal(); // (this house's own stays: EnsureHouseSewer)
                if (ActiveLevel.Layout == null) Arrivals.BuildLocal();
            }
            else if (Phase == RunPhase.Failed && SewerSite != null) SewerSite.Flood();
        }

        void EnterSewerLocal()
        {
            ActiveLevel.Clear();
            BuiltSeed = 0;
            Exploration = null;
            Pings.Clear();
            if (Art.Sewer == null) { Debug.LogError("[Game] LevelArt has no sewer"); return; }
            SewerSite = Instantiate(Art.Sewer, SewerLocation.Origin, Quaternion.identity).GetComponent<SewerLocation>();
            SewerSite.Build(SewerPlan.Make(Level.RunSeed, Level.Index));
            m_SewerFor = (Level.RunSeed, Level.Index);
            ApplyAtmosphere();
            VisualStyles.Dress(SewerSite.gameObject);
            Debug.Log("[Game] In the sewer");
        }

        internal void LeaveSewerLocal()
        {
            if (m_SewerBuild != null) StopCoroutine(m_SewerBuild);
            m_SewerBuild = null;
            if (SewerSite != null) Destroy(SewerSite.gameObject);
            SewerSite = null;
            m_SewerShifted = false;
        }

        Coroutine m_SewerBuild;
        /// <summary>The house's sewer went down out of the way on the drive (<see cref="ShiftSewerForDrive"/>).</summary>
        bool m_SewerShifted;

        /// <summary>This house's own sewer (under it, of its depth), not the one between houses or another house's.</summary>
        bool IsHouseSewer(SewerLocation sewer) => sewer != null && sewer.UnderHouse && m_SewerFor == (Level.RunSeed, Level.Index);

        /// <summary>
        /// Every peer, a house standing (not on the drive): its sewer goes on from the basement's gate under it — the descent
        /// from the exit hatch, the hall, the tunnels on — built a piece of a frame at a time; the basement's own gate and
        /// the stretch past it give way to it. Another house's sewer (left from the drive) goes first.
        /// </summary>
        void EnsureHouseSewer()
        {
            if (Phase != RunPhase.Playing || DriveUntil > 0 || Art == null || Art.Sewer == null) return;
            var l = ActiveLevel.Layout;
            if (l == null || !ActiveLevel.Ready || l.Seed != Level.Seed) return;
            if (SewerSite != null)
            {
                if (IsHouseSewer(SewerSite)) return;
                LeaveSewerLocal();
            }
            var frame = l.Cellar;
            var exit = frame.ToLocal(l.ExitHatchPosition); // (the passage to its shaft: SewerPlan.Passage)
            var plan = SewerPlan.Make(Level.RunSeed, Level.Index, new Vector2(exit.x, exit.z));
            var at = frame.ToWorld(new Vector3(Basement.GateX - plan.GateX, 0f, 0f)); // its gate where the basement's stands
            SewerSite = Instantiate(Art.Sewer, at, frame.Rotation).GetComponent<SewerLocation>();
            SewerSite.MarkUnderHouse(); // (before any frame passes: nobody takes it for the sewer between houses)
            m_SewerFor = (Level.RunSeed, Level.Index);
            m_SewerShifted = false;
            m_SewerBuild = StartCoroutine(BuildHouseSewer(SewerSite, plan));
        }

        IEnumerator BuildHouseSewer(SewerLocation sewer, SewerPlan plan)
        {
            foreach (var _ in sewer.BuildSteps(plan)) yield return null;
            if (sewer == null) yield break;
            VisualStyles.Dress(sewer.gameObject);
            // the basement's stand-in gate and the stretch past it (built with the house) give way to the sewer's own
            var root = ActiveLevel.Root;
            if (root != null)
                foreach (Transform piece in root.transform)
                    if (piece.name == "BasementGate" || piece.name == "BasementFarCap" || piece.name.StartsWith("BasementBeyond", System.StringComparison.Ordinal))
                        piece.gameObject.SetActive(false);
            m_SewerBuild = null;
        }

        /// <summary>
        /// Every peer, the moment the car drives off: the house's sewer (the car in its tunnel, the team in the car) goes down
        /// deep under the house in one frame, as the sewer between houses always stood (<see cref="SewerLocation.Origin"/>):
        /// the next house goes up where this one stands, its basement and sewer with it. Everything in it moves together —
        /// the car's drive is worked out in its tunnel's frame — so nothing changes on screen; a body on foot down here
        /// (lying, left behind) moves with it.
        /// </summary>
        internal void ShiftSewerForDrive()
        {
            if (m_SewerShifted || SewerSite == null || !SewerSite.UnderHouse || DriveUntil <= 0) return;
            m_SewerShifted = true;
            var delta = new Vector3(0f, SewerLocation.Origin.y - SewerSite.transform.position.y, 0f);
            var me = PlayerController.Local;
            bool carry = me != null && me.SeatIndex < 0 && me.transform.position.y < LevelLayout.Underground;
            SewerSite.transform.position += delta;
            Physics.SyncTransforms();
            if (carry) me.Placement.TeleportOwner(me.transform.position + delta, me.transform.rotation);
        }

        (int seed, int depth) m_SewerFor;

        // ------------------------------------------------------------------ level lifecycle

        /// <summary>
        /// Every peer: builds the house of <paramref name="info"/> (its layout from the background generation when it is
        /// the house the drive went to, else generated now), a piece per step.
        /// </summary>
        internal IEnumerator BuildLocalSteps(LevelInfo info, bool canWait)
        {
            if (info.Seed == 0 || info.Seed == BuiltSeed) yield break;
            BuiltSeed = info.Seed;
            if (DriveUntil <= 0) LeaveSewerLocal(); // (on the drive the car is still in it: UpdateDrive takes it away)
            // Every peer: the streams of this house restart from its seed (cosmetic rolls match across peers too).
            LevelRandom.Begin(info.Seed);
            UnityEngine.Random.InitState(LevelRandom.Mix(info.Seed, (int)RandomChannel.Engine, 0));
            var level = Tuning.LevelOf(HouseKinds.Of(info.Seed, info.Index)); // (the test rooms: their own settings)
            ItemCatalog.ConfigureLoot(level.Loot.Table); // what this house's loot is (every peer: the same table)
            FrameBudget.Step = "the plan (generated in the background, else here)";
            var layout = Arrivals.TakePrepared(info) ?? LevelGenerator.Generate(info.Seed, info.Index, level.Building, level.Security, Mathf.Max(1, info.Players), level.Features);
            // what this house places and the game does not hold always (P27): loaded before it is built — on the drive
            // asynchronously, a house built at once in this frame
            FrameBudget.Step = "the house's own furniture: loading";
            var kinds = new HashSet<PropKind>(HouseManifest.PropKinds(layout));
            foreach (var _ in Art.LoadSteps(kinds, canWait)) yield return null;
            FrameBudget.Step = "the house's look, model families and scans: loading";
            foreach (var _ in VisualStyles.LoadSteps(layout, kinds, canWait)) yield return null; // (its look, the derelict furniture of an abandoned house, the scans it places)
            foreach (var _ in ActiveLevel.LoadSteps(layout, Art)) yield return null;
            int build = ++m_Builds;
            Exploration = new ExplorationMap(layout);
            Pings.Clear();
            ApplyAtmosphere();
            FrameBudget.Step = "style: dressing, architecture, merging";
            foreach (var _ in VisualStyles.ReapplySteps()) yield return null; // (a piece of a frame at a time: FrameBudget)
            // the house before is let go only now: the styles go on over many frames, and until a piece is dressed anew it still
            // wears the look of the house before — let go earlier, those materials were destroyed under it (pink, for everyone)
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(ReleaseAfterTeardown(build));
            if (Debug.isDebugBuild) VisualStyles.AuditMissing(); // (dev builds: what would draw pink, named)
            PlayerController.Local?.ReportBuilt(info.Seed); // (the server holds the car's arrival until every peer says so)
            if (PlayerController.Local != null) PlayerController.Local.SnapAir(); // under the house in the sewer: its air at once
            Debug.Log($"[Game] Level {info.Index} built: seed {info.Seed}, {HouseKinds.Name(layout.Kind)} ({layout.Mass}) {layout.SizeX:0}x{layout.SizeZ:0} m, {layout.Rooms.Count} rooms, {layout.Floors} floors for {layout.Players} players");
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

        static void ApplyAtmosphere()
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

        void StartLevel(int index, int lane, int houseSeed = 0)
        {
            var all = StartLevelSteps(index, lane, houseSeed, false);
            while (all.MoveNext()) { }
        }

        /// <summary>
        /// Server: a house starts — built (a piece per step when <paramref name="arriving"/>: the drive scene is on), its
        /// content spawned, the team's car in its basement. Arriving, the team rides in in the seats it left in
        /// (<see cref="ArriveCarServer"/>); else everyone stands up in the basement and the car stands at the gate. The house's
        /// info and the phase go out together in the last step (a client builds it when it hears of it).
        /// </summary>
        internal IEnumerator StartLevelSteps(int index, int lane, int houseSeed, bool arriving)
        {
            m_HouseEntered = false;
            HouseClockAt = 0;
            Danger.BeginHouseDangerServer();
            Captives.BeginHouseCaptivesServer();
            Roles.BeginHouseRolesServer();
            Hazards.Clear();
            FrameBudget.Step = "the old house's things despawned";
            Stats.BeginHouseStatsServer();
            foreach (var obj in Spawned.ToArray())
            {
                Session.Despawn(obj);
                if (arriving && FrameBudget.Over) yield return null;
            }
            Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray())
            {
                Session.Despawn(item.gameObject);
                if (arriving && FrameBudget.Over) yield return null;
            }
            m_RunSeed = RunMap.SeedFor(m_RunSeed, DevFlags.ForcedSeed, () => new System.Random().Next(1, int.MaxValue));
            DevFlags.ForcedSeed = 0;
            EnsureRoute(m_RunSeed);
            lane = Mathf.Clamp(lane, 0, Route.LanesAt(index) - 1);
            int seed = houseSeed != 0 ? houseSeed : Route.Node(index, lane).Seed;
            // The house is sized for the team that is here now (friends who join later raise only the quota).
            int players = TeamSize;
            var info = new LevelInfo { Seed = seed, Index = index, Players = players, Lane = lane, RunSeed = m_RunSeed };
            if (!arriving) Arrivals.Prepared = null; // (a house started some other way: nothing generated for it)
            var build = BuildLocalSteps(info, arriving);
            while (build.MoveNext()) if (arriving) yield return null;
            var layout = ActiveLevel.Layout;

            // The level root prefab carries a configured NavMeshSurface (children, physics colliders, no ceiling layer).
            // On the drive it is baked on worker threads (the whole house in one frame was the drive's longest stall).
            var surface = ActiveLevel.Root.GetComponent<NavMeshSurface>();
            if (arriving)
            {
                FrameBudget.Step = "navmesh: sources gathered a piece at a time";
                AsyncOperation bake = null;
                foreach (var _ in NavBake.Steps(surface, op => bake = op)) yield return null;
                FrameBudget.Step = "navmesh: baking on worker threads";
                while (bake != null && !bake.isDone) yield return null;
                yield return null;
            }
            else surface.BuildNavMesh();

            foreach (var obj in Spawned) Session.Despawn(obj);
            Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray()) Session.Despawn(item.gameObject);
            OpenedKeys.Clear();
            Hacks.Hacked.Clear();
            CodeSafes.ClearSafeEntries();
            OpenedVersion++;
            Lift = LiftState.ParkedAt(0); // a new house: the lift stands open on the ground floor
            LeaveAt = 0;
            GoAt = 0;
            ChosenLane = -1;
            Votes.Clear();
            Level = info;
            var counted = new int[1];
            FrameBudget.Step = "the house's content spawned (robots, loot)";
            foreach (var _ in SpawnContentSteps(layout, seed, counted)) if (arriving) yield return null; // (a piece of a frame at a time)
            int totalValue = counted[0];
            m_Run.BeginLevel(index, players);
            LevelStartTime = Time.time;
            m_Reinforcements = 0;
            // Linus rides in the car's trunk: arriving, he is there once the car stops; the first house's car is parked already
            UpgradeBench.MuleInKennel = arriving;
            foreach (var p in PlayerController.All) p.ResetForLevelServer(); // (the team arrives down in the basement)
            // arriving: the car drives on until every peer has built the house too (UpdateArrivalServer)
            if (arriving) { Arrivals.AwaitingPeers = true; Arrivals.ArrivalLayout = layout; Arrivals.ArrivalBuiltAt = Session.ServerTime; }
            else Arrivals.SpawnBasementCarServer(layout);
            if (!UpgradeBench.MuleInKennel) Sewer.SpawnStorageBotServer(layout);
            SyncLocation();
            Debug.Log($"[Game] Level {index} (lane {lane}) started (run seed {m_RunSeed}, house seed {seed}): items worth {totalValue}, quota {Quota}, robots {layout.RobotSpawns.Count}, cameras {layout.CameraSpots.Count}, lasers {layout.LaserSpots.Count}");
        }

        int SpawnContent(LevelLayout layout, int seed)
        {
            var counted = new int[1];
            foreach (var _ in SpawnContentSteps(layout, seed, counted)) { }
            return counted[0];
        }

        /// <summary>
        /// Server: the house's loot, features, main job, robots, cameras and lasers, a piece of a frame at a time
        /// (<see cref="FrameBudget"/>: on the drive); the loot's value into <paramref name="counted"/>[0].
        /// </summary>
        IEnumerable<bool> SpawnContentSteps(LevelLayout layout, int seed, int[] counted)
        {
            var rng = LevelRandom.Stream(RandomChannel.Loot);
            var hideRng = LevelRandom.Stream(RandomChannel.Storage);
            var free = new List<int>();
            var parts = new Dictionary<int, (Items.Storage storage, int part)>();
            foreach (var s in Items.Storage.All)
                if (s.Index >= 0 && !s.NoLoot)
                    for (int part = 0; part < s.PartCount; part++)
                    {
                        free.Add(OpenKeys.Storage(s.Index, part));
                        parts[OpenKeys.Storage(s.Index, part)] = (s, part);
                    }
            free.Sort(); // the same order on every run of the same house
            Hidden.Clear();
            HideShelterMap(layout, free, parts, hideRng);
            int total = 0;
            var lootSettings = HouseLevel.Loot;
            float inStorage = lootSettings.InStorageChance;
            var planned = LootPlanner.Plan(layout, rng, lootSettings, m_Run.LootFor(layout.LevelIndex, TeamSize), HouseLevel.Security.Danger);
            foreach (var loot in planned)
            {
                float yaw = rng.Next(4) * 90f + (float)rng.NextDouble() * 20f;
                // a part it fits in: a shovel only stands in a tall compartment, small things go in drawers and cupboards too
                int key = Items.StorageMath.Hide(free, hideRng, inStorage, k => parts[k].storage.Fits(parts[k].part, loot.Shape));
                if (key >= 0)
                {
                    // hidden in a drawer or a locker: it appears when that part is first opened (it still counts)
                    Hidden[key] = ((byte)loot.Shape, (byte)loot.Color);
                    total += ItemCatalog.Value(loot.Shape, loot.Color);
                    continue;
                }
                total += SpawnItemServer((byte)loot.Shape, (byte)loot.Color, loot.Position, yaw).Value;
                if (FrameBudget.Over) yield return true;
            }
            // what belongs to the furniture: books on a bookcase, a roll in a cubicle, junk in a bin (now and then)
            SpotSet SpotsOf(PropKind kind) => Art != null && Art.Prop(kind) is { } prefab ? prefab.GetComponent<PropSpots>()?.Set : null;
            // (in the spot's pose: a book upright among the grey ones, a magazine leaning in its slot; every peer hid the grey stand-in there — LevelBuilder)
            foreach (var thing in PropDressing.Plan(layout, PropDressing.Stream(layout), lootSettings.Dressing, SpotsOf))
                total += SpawnItemServer(thing.Shape, ItemCatalog.FreshColor(thing.Shape, 0), thing.Position, thing.Rotation).Value;
            total += Features.SpawnFeatures(layout);
            total += Crafting.SpawnCraftingLoot(layout, seed, planned);
            CampSite.SpawnReactorPartServer(layout, seed, planned); // not in the total: not fuel worth carrying
            yield return true;
            Objective.SpawnObjective(layout); // not in the total: the main job is optional
            counted[0] = total;
            yield return true;

            for (int si = 0; si < layout.RobotSpawns.Count; si++)
            {
                var spawn = layout.RobotSpawns[si];
                var pos = spawn.Position;
                bool onFloor = !RobotRoster.IsDevice(spawn.Kind) || spawn.Kind is RobotKind.Lidar or RobotKind.Relay;
                if (onFloor && NavMesh.SamplePosition(spawn.Position, out var hit, 2f, NavMesh.AllAreas)) pos = hit.position;
                var robot = SpawnRobotServer(spawn.Kind, pos, spawn.Rotation);
                // (its exact spot at the dock, not the navmesh's nearest: the dock's own carving would push it aside)
                if (spawn.Docked && robot != null && robot.TryGetComponent<RobotController>(out var docked)) docked.DockServer(spawn.Position, spawn.Rotation * Vector3.forward);
                Objective.GiveCageKey(layout, si, robot);
                if (FrameBudget.Over) yield return true;
            }

            foreach (var pose in layout.CameraSpots)
            {
                SpawnRobotServer(RobotKind.Camera, pose.position, pose.rotation);
                if (FrameBudget.Over) yield return true;
            }

            foreach (var spot in layout.LaserSpots)
                Spawned.Add(Session.Spawn(LaserPrefab, spot.Position, spot.Rotation, go => go.GetComponent<LaserGate>().Configure(spot.Kind, spot.Width)));
        }

        /// <summary>
        /// Server, an apartment block: the shelter map into a cupboard of its flat (a wardrobe, a chest of drawers, the hall's
        /// shoe cabinet…; the planned room's first) — it appears when that part is opened — or onto the room's floor.
        /// </summary>
        void HideShelterMap(LevelLayout layout, List<int> free, Dictionary<int, (Items.Storage storage, int part)> parts, System.Random rng)
        {
            if (layout.MapFlat < 0) return;
            int best = -1, bestRank = -1;
            foreach (int key in free)
            {
                var (storage, part) = parts[key];
                if (storage.Index < 0 || storage.Index >= layout.Props.Count || !storage.Fits(part, ItemCatalog.ShelterMap)) continue;
                var at = layout.Props[storage.Index].Position;
                if (HouseFeatures.FlatAt(layout, at) != layout.MapFlat) continue;
                var room = layout.Plan.RoomAt(at + Vector3.up * 0.3f);
                int rank = (room != null && room.Id == layout.MapRoom ? 100 : 0) + rng.Next(50);
                if (rank > bestRank) { bestRank = rank; best = key; }
            }
            if (best >= 0)
            {
                Hidden[best] = (ItemCatalog.ShelterMap, 0);
                free.Remove(best);
                return;
            }
            SpawnItemServer(ItemCatalog.ShelterMap, 0, layout.MapSpot + Vector3.up * 0.1f, rng.Next(360));
        }

        // ------------------------------------------------------------------ server API

        /// <summary>Spawns a robot / device of the given kind (server). Returns null if there is no prefab.</summary>
        public GameObject SpawnRobotServer(RobotKind kind, Vector3 position, Quaternion rotation)
        {
            int i = (int)kind;
            if (RobotPrefabs == null || i >= RobotPrefabs.Length || RobotPrefabs[i] == null) return null;
            var obj = Session.Spawn(RobotPrefabs[i], position, rotation);
            Spawned.Add(obj);
            return obj;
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

        public void RaiseAlarmServer(Vector3 position, float radius)
        {
            int alarms = m_Run.Alarms;
            m_Run.RaiseAlarm(Session.ServerTime);
            if (m_Run.Alarms > alarms) Danger.RaiseDangerServer(DangerEvent.Alarm);
            Sewer.Bot?.HideServer(ActiveLevel.Layout); // the team's storage robot runs home to the basement
            // who answers: resting guards wherever they are, the others near it; the renegades answer nobody's alarm
            // (one that will not come — chasing, the one that raised it — takes no place: the spot would stay empty)
            var called = new List<RobotController>();
            foreach (var robot in RobotController.Robots)
                if (robot.Faction == Stealth.Level.Faction.Renegade) continue;
                else if (!robot.Answers(true)) { if (robot.Docked) robot.AlarmServer(position); } // (a docked one hunts anyway)
                else if (robot.Docked || (robot.transform.position - position).magnitude <= radius) called.Add(robot);
            // each to its own place round the spot (they jammed in it): the nearest to it, the next to its room's doorways
            var to = RobotController.PlacesRound(position, called, NavMesh.AllAreas);
            for (int i = 0; i < called.Count; i++)
                if (called[i].Docked) called[i].AlarmServer(to[i]);
                else called[i].InvestigateServer(to[i], true);
        }

        /// <summary>Players in the session (at least 1).</summary>
        internal static int TeamSize => Mathf.Max(1, PlayerController.All.Count);

        void Update()
        {
            UnityEngine.Profiling.Profiler.BeginSample("GM.RevealMap");
            Pings.Expire(Time.time);
            RevealMap();
            UnityEngine.Profiling.Profiler.EndSample();
            _ = Book; // this run's recipes on every peer (a blueprint's worth reads them)
            UnityEngine.Profiling.Profiler.BeginSample("GM.HolesWalls");
            Crafting.UpdateHoles();
            Walls.UpdateWallBreaks();
            Showroom.UpdateShowroom();
            Zoo.UpdateZoo();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("GM.DriveSewer");
            Arrivals.PrepareNextHouse();
            Arrivals.UpdateDrive();
            EnsureHouseSewer();
            UnityEngine.Profiling.Profiler.EndSample();
            if (!IsServerSide) return;
            CampSite.UpdateCampServer();
            Arrivals.UpdateArrivalServer();
            if (DriveUntil > 0 && Phase == RunPhase.Playing && !Arrivals.Arriving && !Arrivals.AwaitingPeers && Session.ServerTime >= ArriveAt)
            {
                DriveUntil = 0; // the car stands at the gate: the team gets out
                CampSite.NoteArrivalForCampServer();
                UpgradeBench.ReleaseMuleServer();
                Banner(Loc.Pack("banner.house", Level.Index + 1));
            }
            Sewer.UpdateShredderServer();
            if (m_Run.SetPlayers(TeamSize))
                Banner(Loc.Pack("banner.team_quota", m_Run.Players, Quota));
            UnityEngine.Profiling.Profiler.BeginSample("GM.Stats");
            Stats.UpdateStatsServer();
            UnityEngine.Profiling.Profiler.EndSample();
            Choosing.UpdateChoosingServer();
            if (Phase == RunPhase.Sewer) { Sewer.UpdateSewer(); return; }
            if (Phase != RunPhase.Playing || PlayerController.All.Count == 0) return;
            UnityEngine.Profiling.Profiler.BeginSample("GM.LuresHacksSensors");
            Features.UpdateLures();
            Hacks.UpdateHacks();
            Crafting.UpdateRoboSensorsServer();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("GM.DoorsLift");
            Features.UpdateDryers();
            UpdateStorageDoor();
            Doors.UpdateDoorsServer();
            Lifts.UpdateLift();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("GM.ObjectiveEntry");
            Objective.UpdateObjective();
            UpdateHouseEntry();
            UnityEngine.Profiling.Profiler.EndSample();
            if (SewerSite != null && SewerSite.UnderHouse && SewerSite.Built && ActiveLevel.Ready) Sewer.UpdateRouteServer(); // (may drive off)
            if (Phase != RunPhase.Playing) return;
            UpdateReinforcements();
            if (!Captives.UpdateCaptivesServer()) return; // somebody is up, or comes back by themself
            if (m_Run.Wipe()) Banner(Loc.Pack("banner.run_over", RunTotal));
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
                if (!IsServerSide && p != PlayerController.Local) continue;
                var eye = p.Camera != null && p.IsOwner ? p.Camera.transform.position : p.transform.position + Vector3.up * p.Height * 0.9f;
                if (eye.y < LevelLayout.Underground) continue; // down in the basement or the sewer: the house's floor is not seen through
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

        int m_Reinforcements;

        /// <summary>
        /// Server: the house sends more robots the longer the team stays, slower in a bigger house and not without end
        /// (<see cref="ReinforcementClock"/>, RunSettings); any kind of the house's table but a
        /// harmless one, coming in through the furthest room of the ground floor from the players.
        /// </summary>
        void UpdateReinforcements()
        {
            var layout = ActiveLevel.Layout;
            if (layout == null || layout.PatrolPoints.Count == 0 || DriveUntil > 0 || !m_HouseEntered) return;
            var s = m_Run.Settings;
            Danger.UpdateEscalation(layout);
            // (the house's clock is the danger: it also jumps forward with what the team does, Escalation)
            int due = s.ReinforcementsFor(layout.FloorArea).Due(HouseClock);
            if (m_Reinforcements >= due) return;
            var rng = new System.Random(LevelRandom.Mix(layout.Seed, Salt.Reinforcements, m_Reinforcements));
            m_Reinforcements++;
            var roster = HouseLevel.Security.Roster.Robots;
            var kind = RobotRoster.PickReinforcement(roster, layout.LevelIndex, rng, Escalation.Tier(HouseClock, s.Escalation), layout.Kind, HouseLevel.Security.Roster.ByHouse);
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

        /// <summary>
        /// Server: a new run — fresh seed, empty stash and backpacks, the team in the sewer before the first fork.
        /// </summary>
        void StartRunServer()
        {
            foreach (var obj in Spawned) Session.Despawn(obj);
            Spawned.Clear();
            foreach (var item in WorldItem.All.ToArray()) Session.Despawn(item.gameObject);
            m_RunSeed = DevFlags.ForcedSeed != 0 ? DevFlags.ForcedSeed : new System.Random().Next(1, int.MaxValue);
            DevFlags.ForcedSeed = 0;
            EnsureRoute(m_RunSeed);
            m_Run.BeginRun();
            Danger.ResetDangerServer();
            OpenedKeys.Clear();
            Hacks.Hacked.Clear();
            CodeSafes.ClearSafeEntries();
            Reconnects.ForgetLeavers();
            OpenedVersion++;
            LeaveAt = 0;
            GoAt = 0;
            ChosenLane = -1;
            Votes.Clear();
            Level = new LevelInfo { Seed = 0, Index = RunMap.StartDepth, Players = TeamSize, Lane = 0, RunSeed = m_RunSeed };
            Cargo.Clear();
            Stash.Clear();
            Crafting.ClearCraftingServer();
            UpgradeBench.ClearUpgradesServer();
            PartHouse = -1; // a part carried when the run ended is gone: it lies in a house again later
            Arrivals.CancelArrival();
            DriveUntil = 0;
            OpenedKeys.Add(OpenKeys.Gate); // the start of the run: no gate to open
            OpenedVersion++;
            foreach (var p in PlayerController.All)
            {
                // left lying in the house: back with the team, but whatever they carried stayed there
                if (p.KnockedOut) p.GetComponent<PlayerInventory>()?.ClearServer();
                p.Callouts.LeaveHatchServer();
                p.ResetForLevelServer();
            }
            SyncLocation();
            Sewer.SpawnCarServer();
            Choosing.PlaceTeamInCampServer();
            Debug.Log($"[Game] Run started in the sewer (run seed {m_RunSeed}): {RouteOptions.Count} ways");
        }

        // ------------------------------------------------------------------ locked doors and safes

        /// <summary>Server: a player finished hacking a locked door.</summary>
        internal void UnlockDoorServer(PlayerController player, int door)
        {
            if (Phase != RunPhase.Playing || player == null || player.Downed) return;
            var d = AutoDoor.All.FirstOrDefault(a => a.Index == door && a.HasLock && !a.NeedsKey); // a key door needs its key
            if (d == null) return;
            var at = player.transform.position;
            bool byHand = ServerReach.Within(at, d.transform.position, AutoDoor.HackReach);
            if (d.Storage)
            {
                // the storage room's door: from its terminal, or by hand from inside
                bool terminal = SecurityTerminal.All.Any(t => t.Kind == TerminalKind.Doors
                    && ServerReach.WithinFlat(at, t.transform.position, SecurityTerminal.Reach) && Mathf.Abs(t.transform.position.y - at.y) < 2f);
                if (!terminal) return; // (from inside: the exit button, EscapeStorageServer)
            }
            else if (!byHand) return;
            if (OpenedKeys.Add(OpenKeys.Door(door))) { OpenedVersion++; Stats.NoteServer(player, StatKind.Locks); }
        }

        /// <summary>Server: the exit button inside the storage room — the door opens for now, so who is in gets out; it locks again behind them (<see cref="UpdateStorageDoor"/>).</summary>
        public void EscapeStorageServer(PlayerController player, int door)
        {
            if (Phase != RunPhase.Playing || player == null || player.Downed) return;
            var d = AutoDoor.All.FirstOrDefault(a => a.Index == door && a.Storage);
            if (d == null || !AutoDoor.IsInside(d.transform.position, d.Inward, player.transform.position)) return;
            m_EscapeSeen = Time.time;
            if (OpenedKeys.Add(OpenKeys.Escape(door))) OpenedVersion++;
        }

        static Vector3 Flat(Vector3 p) => new(p.x, 0f, p.z);

        /// <summary>Server: last time a player was in the storage room or at its door while it was held open from inside.</summary>
        float m_EscapeSeen;
        /// <summary>Server: how long the storage door stays open from inside with nobody left in the room or at the door, s.</summary>
        const float EscapeLinger = 1f;

        /// <summary>Server: the storage door opened from inside locks again once no player is in the room or at the door.</summary>
        void UpdateStorageDoor()
        {
            var d = AutoDoor.StorageDoor;
            if (d == null || !IsOpened(OpenKeys.Escape(d.Index))) return;
            var at = d.transform.position;
            foreach (var p in PlayerController.All)
                if (AutoDoor.AtDoor(at, p.transform.position) || AutoDoor.InRoom(at, d.Inward, d.Room, p.transform.position))
                {
                    m_EscapeSeen = Time.time;
                    return;
                }
            if (Time.time - m_EscapeSeen < EscapeLinger) return;
            OpenedKeys.Remove(OpenKeys.Escape(d.Index));
            OpenedVersion++;
        }

        /// <summary>Server: a player at a hacking terminal hacks a robot / device anywhere in the house (a charge is spent).</summary>
        public void RemoteHackServer(PlayerController player, int terminal, Detector target)
        {
            if (Phase != RunPhase.Playing || player == null || player.Downed || target == null || target.IsHacked) return;
            if (target.Kind == RobotKind.Camera) return; // the cameras are not on the hacking terminal's list
            var t = SecurityTerminal.Find(terminal);
            if (t == null || t.Kind != TerminalKind.Hacking) return;
            if (!ServerReach.WithinFlat(player.transform.position, t.transform.position, SecurityTerminal.Reach)) return;
            int uses = TerminalUses(terminal);
            if (uses >= Tuning.Player.Interaction.TerminalHacks) return;
            OpenedKeys.Add(OpenKeys.Terminal(terminal, uses));
            OpenedVersion++;
            Hacks.TeamHackServer(target);
        }

        /// <summary>
        /// Server: a player opens or closes a drawer / locker door (looking right at it). A part with hidden loot opens:
        /// the item appears inside. One drawer of a column is open at a time (an open one covers those under it): opening
        /// one pushes the others back; and what lies in a drawer that shuts goes in with it (<see cref="StowServer"/>). A
        /// drawer pushed back empty stays ajar (<see cref="OpenKeys.Ajar"/>): the team sees it has been searched; one with
        /// something still in it shuts, like one never opened. A drawer a player shuts himself is left the same way.
        /// </summary>
        internal void ToggleStorageServer(PlayerController player, int prop, int part)
        {
            if (Phase != RunPhase.Playing || player == null || player.Downed) return;
            var storage = Items.Storage.All.FirstOrDefault(s => s.Index == prop);
            if (storage == null || part < 0 || part >= storage.PartCount || storage.Locked) return;
            if (Vector3.Distance(storage.transform.position, player.transform.position) > StorageReach) return;
            int key = OpenKeys.Storage(prop, part);
            bool open = !OpenedKeys.Remove(key);
            if (open)
            {
                OpenedKeys.Add(key);
                OpenedKeys.Remove(OpenKeys.Ajar(prop, part));
                foreach (int other in storage.Stacked(part))
                    if (OpenedKeys.Remove(OpenKeys.Storage(prop, other)) && !StowServer(storage, other)) OpenedKeys.Add(OpenKeys.Ajar(prop, other));
            }
            else if (storage.IsDrawer(part) && !StowServer(storage, part)) OpenedKeys.Add(OpenKeys.Ajar(prop, part));
            OpenedVersion++;
            if (!open || !Hidden.Remove(key, out var loot)) return;
            var (pos, rot) = storage.LootPose(part, loot.shape);
            var item = Session.Spawn(ItemPrefab, pos, rot, go => go.GetComponent<WorldItem>().SetLook(loot.shape, loot.color));
            if (item != null) item.GetComponent<WorldItem>().RideServer(storage, part);
        }

        /// <summary>
        /// Server: a drawer shuts — the item lying in it goes back in with it, hidden again until the drawer is opened
        /// (left where the drawer had been, it hung in the air before the cabinet). One item a drawer, as hidden loot is.
        /// True: something is in the drawer now.
        /// </summary>
        bool StowServer(Items.Storage storage, int part)
        {
            int key = OpenKeys.Storage(storage.Index, part);
            if (Hidden.ContainsKey(key)) return true;
            var inside = storage.OpenInside(part);
            foreach (var item in WorldItem.All)
            {
                if (item == null || item.Taking || !inside.Contains(item.transform.position)) continue;
                Hidden[key] = (item.Shape, item.Color);
                Session.Despawn(item.gameObject);
                return true;
            }
            return false;
        }

        /// <summary>How far from a drawer cabinet / lockers a player can be to use them (the client asks by looking at a part).</summary>
        const float StorageReach = 3.2f;

        /// <summary>Server: a player cracked a safe — its door unlocks, the valuables lie inside (behind the shut door: whoever opens it finds them).</summary>
        internal void OpenSafeServer(PlayerController player, int safe)
        {
            if (Phase != RunPhase.Playing || player == null || player.Downed || IsOpened(OpenKeys.Safe(safe))) return;
            var box = Items.SafeBox.All.FirstOrDefault(s => s.Index == safe);
            if (box == null || box.HasCode || !ServerReach.Within(player.transform.position, box.transform.position, Items.SafeBox.Reach)) return; // (a code safe: only its code)
            if (!Perception.ReachClear(player.Hands, box.transform.position + Vector3.up * 0.5f, box.transform)) return; // not through a wall
            UnlockSafeServer(player, box);
        }

        /// <summary>Server: a safe cracked at its dial or opened with its code (checked by the caller) — its door unlocks, the valuables lie inside.</summary>
        internal void UnlockSafeServer(PlayerController player, Items.SafeBox box)
        {
            int safe = box.Index;
            if (!OpenedKeys.Add(OpenKeys.Safe(safe))) return;
            OpenedVersion++;
            // the valuable end of the loot table, worth several loose things (Items.SafeLoot); its own stream of the house's seed.
            // No banner: what is inside is the reward, found by whoever opens the door.
            var rng = new System.Random(LevelRandom.Mix(Level.Seed, Salt.SafeLoot, safe));
            var things = Items.SafeLoot.Plan(rng, Tuning.Items.Safes, shape => Items.SafeBox.FitsInside(ItemCatalog.ModelSize(shape)));
            for (int i = 0; i < things.Count; i++)
                SpawnItemServer(things[i].shape, things[i].color, box.LootSpot(i), box.transform.eulerAngles.y + rng.Next(-8, 9));
            Stats.NoteServer(player, StatKind.Locks);
        }

        /// <summary>Server: a player pressed R after a failed run.</summary>
        int m_CheatHouses;

        /// <summary>
        /// Server, cheat (F4 panel): a house of <paramref name="kind"/> starts now, whatever is going on — in a house, in the
        /// sewer, on the drive, after the run failed: the drive and the countdowns stop, the car's seats and the hatches empty,
        /// everyone stands up and comes up in the new house's entry hatch (its number stays: the same depth of the run).
        /// </summary>
        public void StartHouseServer(HouseKind kind)
        {
            Arrivals.CancelArrival();
            DriveUntil = 0;
            GoAt = 0;
            LeaveAt = 0;
            Vehicles.Car.Active?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            int index = Mathf.Max(0, Level.Index);
            int seed = HouseKinds.SeedOf(kind, index, LevelRandom.Mix(m_RunSeed, Level.Seed, ++m_CheatHouses));
            if (seed == 0) return;
            StartLevel(index, Mathf.Max(0, Level.Lane), seed);
            Banner(Loc.Pack("banner.house", index + 1));
        }

        public void RestartRunServer()
        {
            if (!m_Run.Restart()) return;
            foreach (var p in PlayerController.All) p.GetComponent<PlayerInventory>().ClearServer();
            Stash.Clear();
            StartRunServer();
        }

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
            OnBanner?.Invoke(text);
            BannerShown?.Invoke(text);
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

        /// <summary>Server: a player onto their seat by the campfire, facing the fire (they sit while they pick their look).</summary>
        public static void SitDownServer(PlayerController p)
        {
            var sewer = GameChoosing.CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.Seat(CampPlan.SeatOf(p.ClientId));
            p.Placement.PlaceServer(sewer.transform.TransformPoint(at + Vector3.up * CampPlan.SeatTop), yaw + sewer.transform.eulerAngles.y);
        }

        /// <summary>Server: a player up from their seat (the look picked, or a new run): behind it, facing the fire.</summary>
        public static void StandUpServer(PlayerController p)
        {
            var sewer = GameChoosing.CampSewer;
            if (sewer == null) return;
            var (at, yaw) = sewer.Plan.Camp.StandBy(CampPlan.SeatOf(p.ClientId));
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

        /// <summary>Where the lift goes and since when (server; replicated by the network twin).</summary>
        public LiftState Lift { get; set; } = LiftState.ParkedAt(0);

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
                    Found = l.Objective == ObjectiveKind.Vault ? IsOpened(OpenKeys.Stage(JobStage.VaultFound)) || VaultSolved > 0 : IsOpened(OpenKeys.Stage(JobStage.CageFound)),
                    Solved = VaultSolved,
                    Locks = l.VaultConsoles.Count,
                    KeyHeld = IsOpened(OpenKeys.Stage(JobStage.CageKeyHeld)),
                    Done = ObjectiveDone,
                };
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
                    _ => false,
                };
            }
        }

        /// <summary>A relay never calls in the name (or the voice) of a player this close to it, metres: they would know.</summary>
        public const float LureNear = 6f;

        [Tooltip("The team's pickup (networked, spawned in the sewer).")]
        public GameObject CarPrefab;

        [Tooltip("The team's storage robot (StorageBot): the stash rides in it.")]
        public GameObject StorageBotPrefab;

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

        /// <summary>The last house's titles on this peer (empty until a house is left).</summary>
        public readonly List<HouseTitle> LastTitles = new();

        /// <summary>Which house (1-based) <see cref="LastTitles"/> are of.</summary>
        public int LastTitlesHouse { get; internal set; }

        /// <summary>When <see cref="LastTitles"/> arrived (local time), -1 never.</summary>
        public float LastTitlesAt { get; internal set; } = -1f;

        /// <summary>The car's upgrades this run.</summary>
        public CarUpgrades Upgrades { get; } = new();

        /// <summary>
        /// The trunk's shelves in the car's bed, 1, 2, 4 by level (<see cref="CarShelves"/>): what lies on each — the team's, for
        /// the whole run, like the bench's. A shelf takes things once its level is bought.
        /// </summary>
        public TeamStash[] Shelves { get; } =
        {
            new(CarShelves.Columns, CarShelves.Rows), new(CarShelves.Columns, CarShelves.Rows), new(CarShelves.Columns, CarShelves.Rows),
            new(CarShelves.Columns, CarShelves.Rows),
        };

        /// <summary>The table key of an upgrade's name (<c>upgrade.&lt;name&gt;</c>; its effect: the same key + <c>.what</c>).</summary>
        public static string UpgradeKey(CarUpgrade u) => "upgrade." + u.ToString().ToLowerInvariant();
    }
}
