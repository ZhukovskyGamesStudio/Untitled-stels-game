using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Dev
{
    /// <summary>
    /// Command line helpers for quick testing of builds:
    ///   -host-local / -join-local 127.0.0.1     start a local (UDP) host / client
    ///   -autotest &lt;scenario&gt; -shotdir dir      run a scripted scenario, log [AUTOTEST] lines, save screenshots
    ///   -autotest-linger                        keep running 45 s after the scenario (host waiting for clients)
    ///   -autotest-sound / -autotest-front       autotests are muted and stay behind other windows unless asked
    ///   -traceshaders file                      write every shader variant and state the run draws with to this file when it
    ///                                           ends (a .graphicsstate: what the game warms up behind the menu)
    ///   -ward                                   a game by hand (with -host-local) that starts in the cheat's nurse's ward:
    ///                                           one room, a bed, a nurse (NurseWard; Tools/dev.sh ward)
    /// </summary>
    public class DevAutomation : MonoBehaviour
    {
        BenchScenarios m_BenchPart;
        CacheRedrawScenarios m_CacheRedrawPart;
        CampScenarios m_CampPart;
        ContentScenarios m_ContentPart;
        DarkBoxScenarios m_DarkBoxPart;
        DetectScenarios m_DetectPart;
        DistanceScenarios m_DistancePart;
        FeaturesScenarios m_FeaturesPart;
        FinishesScenarios m_FinishesPart;
        FloorsScenarios m_FloorsPart;
        FrameShotsScenarios m_FrameShotsPart;
        GpuScenarios m_GpuPart;
        HeldShotsScenarios m_HeldShotsPart;
        HousesScenarios m_HousesPart;
        BasementScenarios m_BasementPart;
        IsolateScenarios m_IsolatePart;
        KindRoomsScenarios m_KindRoomsPart;
        LampsScenarios m_LampsPart;
        LeaksScenarios m_LeaksPart;
        CloseupsScenarios m_CloseupsPart;
        LegsScenarios m_LegsPart;
        LivePerfRunsScenarios m_LivePerfRunsPart;
        LookShotsScenarios m_LookShotsPart;
        MapScenarios m_MapPart;
        MarksScenarios m_MarksPart;
        MovementScenarios m_MovementPart;
        NewBotsScenarios m_NewBotsPart;
        ObjectiveScenarios m_ObjectivePart;
        OutsideScenarios m_OutsidePart;
        PropsScenarios m_PropsPart;
        RobotChecksScenarios m_RobotChecksPart;
        RobotsScenarios m_RobotsPart;
        RunThroughScenarios m_RunThroughPart;
        HudScenarios m_HudPart;
        AlbedoScenarios m_AlbedoPart;
        BigSurfacesScenarios m_BigSurfacesPart;
        CeilingScenarios m_CeilingPart;
        FixtureScenarios m_FixturePart;
        GiScenarios m_GiPart;
        GlossScenarios m_GlossPart;
        GridScenarios m_GridPart;
        LayoutsScenarios m_LayoutsPart;
        MirrorsScenarios m_MirrorsPart;
        FaultsScenarios m_FaultsPart;
        LampBakeScenarios m_LampBakePart;
        RoomExportScenarios m_RoomExportPart;
        SheensScenarios m_SheensPart;
        SkyScenarios m_SkyPart;
        TonemapScenarios m_TonemapPart;
        WalkRecordScenarios m_WalkRecordPart;
        WeatherScenarios m_WeatherPart;
        SewerScenarios m_SewerPart;
        SpikesScenarios m_SpikesPart;
        StripesScenarios m_StripesPart;
        SwitchScenarios m_SwitchPart;
        TerminalsScenarios m_TerminalsPart;
        TexMemScenarios m_TexMemPart;
        ThemedScenarios m_ThemedPart;
        ThresholdScenarios m_ThresholdPart;
        UiExtraScenarios m_UiExtraPart;
        public BenchScenarios Bench => m_BenchPart ??= new BenchScenarios(this);
        public CacheRedrawScenarios CacheRedraw => m_CacheRedrawPart ??= new CacheRedrawScenarios(this);
        public CampScenarios Camp => m_CampPart ??= new CampScenarios(this);
        public ContentScenarios Content => m_ContentPart ??= new ContentScenarios(this);
        public DarkBoxScenarios DarkBox => m_DarkBoxPart ??= new DarkBoxScenarios(this);
        public DetectScenarios Detect => m_DetectPart ??= new DetectScenarios(this);
        public DistanceScenarios Distance => m_DistancePart ??= new DistanceScenarios(this);
        public FeaturesScenarios Features => m_FeaturesPart ??= new FeaturesScenarios(this);
        public FinishesScenarios Finishes => m_FinishesPart ??= new FinishesScenarios(this);
        public FloorsScenarios Floors => m_FloorsPart ??= new FloorsScenarios(this);
        public FrameShotsScenarios FrameShots => m_FrameShotsPart ??= new FrameShotsScenarios(this);
        public GpuScenarios Gpu => m_GpuPart ??= new GpuScenarios(this);
        public HeldShotsScenarios HeldShots => m_HeldShotsPart ??= new HeldShotsScenarios(this);
        public HousesScenarios Houses => m_HousesPart ??= new HousesScenarios(this);
        public BasementScenarios Basement => m_BasementPart ??= new BasementScenarios(this);
        public IsolateScenarios Isolate => m_IsolatePart ??= new IsolateScenarios(this);
        public KindRoomsScenarios KindRooms => m_KindRoomsPart ??= new KindRoomsScenarios(this);
        public LampsScenarios Lamps => m_LampsPart ??= new LampsScenarios(this);
        public LeaksScenarios Leaks => m_LeaksPart ??= new LeaksScenarios(this);
        public CloseupsScenarios Closeups => m_CloseupsPart ??= new CloseupsScenarios(this);
        public LegsScenarios Legs => m_LegsPart ??= new LegsScenarios(this);
        public LivePerfRunsScenarios LivePerfRuns => m_LivePerfRunsPart ??= new LivePerfRunsScenarios(this);
        public LookShotsScenarios LookShots => m_LookShotsPart ??= new LookShotsScenarios(this);
        public MapScenarios Map => m_MapPart ??= new MapScenarios(this);
        public MarksScenarios Marks => m_MarksPart ??= new MarksScenarios(this);
        public MovementScenarios Movement => m_MovementPart ??= new MovementScenarios(this);
        public NewBotsScenarios NewBots => m_NewBotsPart ??= new NewBotsScenarios(this);
        public ObjectiveScenarios Objective => m_ObjectivePart ??= new ObjectiveScenarios(this);
        public OutsideScenarios Outside => m_OutsidePart ??= new OutsideScenarios(this);
        public PropsScenarios Props => m_PropsPart ??= new PropsScenarios(this);
        public RobotChecksScenarios RobotChecks => m_RobotChecksPart ??= new RobotChecksScenarios(this);
        public RobotsScenarios Robots => m_RobotsPart ??= new RobotsScenarios(this);
        public RunThroughScenarios RunThrough => m_RunThroughPart ??= new RunThroughScenarios(this);
        public HudScenarios Hud => m_HudPart ??= new HudScenarios(this);
        public AlbedoScenarios Albedo => m_AlbedoPart ??= new AlbedoScenarios(this);
        public BigSurfacesScenarios BigSurfaces => m_BigSurfacesPart ??= new BigSurfacesScenarios(this);
        public CeilingScenarios Ceiling => m_CeilingPart ??= new CeilingScenarios(this);
        public FixtureScenarios Fixture => m_FixturePart ??= new FixtureScenarios(this);
        public GiScenarios Gi => m_GiPart ??= new GiScenarios(this);
        public GlossScenarios Gloss => m_GlossPart ??= new GlossScenarios(this);
        public GridScenarios Grid => m_GridPart ??= new GridScenarios(this);
        public LayoutsScenarios Layouts => m_LayoutsPart ??= new LayoutsScenarios(this);
        public MirrorsScenarios Mirrors => m_MirrorsPart ??= new MirrorsScenarios(this);
        public FaultsScenarios Faults => m_FaultsPart ??= new FaultsScenarios(this);
        public LampBakeScenarios LampBakes => m_LampBakePart ??= new LampBakeScenarios(this);
        public RoomExportScenarios RoomExport => m_RoomExportPart ??= new RoomExportScenarios(this);
        public SheensScenarios Sheens => m_SheensPart ??= new SheensScenarios(this);
        public SkyScenarios Sky => m_SkyPart ??= new SkyScenarios(this);
        public TonemapScenarios Tonemap => m_TonemapPart ??= new TonemapScenarios(this);
        public WalkRecordScenarios WalkRecord => m_WalkRecordPart ??= new WalkRecordScenarios(this);
        public WeatherScenarios Weather => m_WeatherPart ??= new WeatherScenarios(this);
        public SewerScenarios Sewer => m_SewerPart ??= new SewerScenarios(this);
        public SpikesScenarios Spikes => m_SpikesPart ??= new SpikesScenarios(this);
        public StripesScenarios Stripes => m_StripesPart ??= new StripesScenarios(this);
        public SwitchScenarios Switch => m_SwitchPart ??= new SwitchScenarios(this);
        public TerminalsScenarios Terminals => m_TerminalsPart ??= new TerminalsScenarios(this);
        public TexMemScenarios TexMem => m_TexMemPart ??= new TexMemScenarios(this);
        public ThemedScenarios Themed => m_ThemedPart ??= new ThemedScenarios(this);
        public ThresholdScenarios Threshold => m_ThresholdPart ??= new ThresholdScenarios(this);
        public UiExtraScenarios UiExtra => m_UiExtraPart ??= new UiExtraScenarios(this);

        string m_Name;
        string m_ShotDir;
        int m_ShotIndex;
        readonly Dictionary<string, Func<IEnumerator>> m_Scenarios = new();

        /// <summary>The shader globals of -global, set again every frame: the style sets its own when it is put on, later than this starts.</summary>
        static IEnumerator HoldGlobals(System.Collections.Generic.List<(int id, float value)> held)
        {
            var endOfFrame = new WaitForEndOfFrame();
            while (true)
            {
                foreach (var (id, value) in held) Shader.SetGlobalFloat(id, value);
                yield return endOfFrame;
            }
        }

        internal static string Arg(string key)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, key);
            if (i < 0) return null;
            return i + 1 < args.Length && !args[i + 1].StartsWith("-") ? args[i + 1] : "";
        }

        void Awake()
        {
            m_Scenarios["full"] = FullScenario;
            m_Scenarios["client"] = FullScenario;
            m_Scenarios["coop"] = CoopScenario;
            m_Scenarios["move"] = MoveScenario;
            RegisterExtraScenarios();
            // Silent from the very first frame (the developer keeps working while autotests run).
            if (Arg("-autotest") != null) DevFlags.AutotestCheats = true; // (its scenarios turn on invulnerability, kill robots… in any build)
            if (Arg("-autotest") != null) DevFlags.SkipPicking = true; // the autopilot does not pick a look
            if (Arg("-autotest") != null || Arg("-ward") != null) DevFlags.SkipLobby = true; // straight into the run, the other windows join when they are up
            if (Arg("-autotest") != null) DevFlags.CampFile = ""; // the autopilot's runs never touch the player's camp
            // (-mysettings: with the developer's own saved settings — texture size, smoothing — as they play; 2026-11-30, the
            // spikes seen only in hand play. Nothing is saved over them all the same: scenarios change settings in place)
            if (Arg("-autotest") != null && Arg("-mysettings") != null)
            {
                GameSettings.EnsureLoaded();
                DevFlags.DefaultSettings = true; // (loaded first: the saved values are in, and nothing writes over them)
            }
            else if (Arg("-autotest") != null)
            {
                // (…and plays with the default settings: the developer's own — texture size, smoothing, field of view — changed
                // its pictures from one day to the next)
                DevFlags.DefaultSettings = true;
                GameSettings.EnsureLoaded(); // (once: read again later it would undo -smoothing)
            }
            if ((Arg("-autotest") != null || Arg("-perfunfocused") != null) && Arg("-autotest-sound") == null)
            {
                DevFlags.Mute = true;
                AudioListener.volume = 0f;
            }
            if (Arg("-traceshaders") is string trace)
            {
                m_Trace = new UnityEngine.Rendering.GraphicsStateCollection();
                m_TracePath = trace;
                UnityEngine.Rendering.GraphicsSettings.logWhenShaderIsCompiled = true; // (and each in the log as the driver is given it: which frame waited for which)
                Debug.Log($"[Dev] tracing shaders: {(m_Trace.BeginTrace() ? "started" : "REFUSED")}, {SystemInfo.graphicsDeviceType}");
            }
            if (Arg("-ward") != null)
            {
                DevFlags.AutotestCheats = true; // (the ward is a cheat: in any build)
                DevFlags.CampFile = "";         // a test game never touches the player's camp
            }
            LivePerfRuns.StartLivePerf(); // (a development build played by hand: its long frames to the log)
        }

        UnityEngine.Rendering.GraphicsStateCollection m_Trace;
        string m_TracePath;

        void OnApplicationQuit()
        {
            if (m_Trace == null) return;
            m_Trace.EndTrace();
            bool saved = m_Trace.SaveToFile(m_TracePath);
            Debug.Log($"[Dev] shaders traced: {m_Trace.variantCount} variants, {m_Trace.totalGraphicsStateCount} states, {m_Trace.computeVariantCount} compute; {(saved ? "written to " + m_TracePath : "NOT written")}");
            m_Trace = null;
        }

        IEnumerator Start()
        {
            if (int.TryParse(Arg("-seed"), out var seed)) DevFlags.ForcedSeed = seed;
            DevFlags.Peaceful = Arg("-peaceful") != null;
            if (int.TryParse(Arg("-level"), out var level)) DevFlags.ForcedLevel = level;
            // -time day | night: every house at that time (else by its seed: HouseWeather)
            if (Arg("-time") is string time) DevFlags.ForcedTime = time == "day" ? 1 : time == "night" ? 0 : -1;
            if (int.TryParse(Arg("-shapeskip"), out int shapeSkip)) DevFlags.ShapeSkip = shapeSkip;
            DevFlags.NoStreaming = Arg("-nostream") != null;
            // (-smoothing DlssBalanced: the picture's smoothing for this run, by the enum's name or number — nothing is saved.
            // Written into the registry from outside it may never reach the game: a packaged app's writes stay its own copy)
            if (Arg("-autotest") != null && System.Enum.TryParse(Arg("-smoothing"), true, out Stealth.Player.Smoothing smoothing)) GameSettings.Smoothing = smoothing;
            DevFlags.PointLamps = Arg("-pointlamps") != null;
            if (Arg("-nogrid") != null) // (no ceiling grid: every house hangs the old lamps — the picture and the frame against the grid's)
                foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind))) Stealth.Configs.Tuning.LevelOf(kind).Building.Ceiling = null;
            if (Arg("-nofocus") != null) // (partly lit rooms as before the trial: the middle panel, a room found lit burns its whole grid — the picture to compare with)
                foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
                    if (Stealth.Configs.Tuning.LevelOf(kind).Building.Ceiling is { } ceiling) ceiling.Focus = false;
            DevFlags.NoShadowProxies = Arg("-noshadowproxies") != null;
            DevFlags.NoShadowCache = Arg("-noshadowcache") != null;
            DevFlags.MergeZTest = int.TryParse(Arg("-mergeztest"), out int zt) ? zt : 0;
            if ((Arg("-perfoff") ?? "").Contains("shadows")) DevFlags.NoLampShadows = true; // (any scenario: the lamps light without shadow maps — the light's own cost)
            // (-lampbake 0: the fallback of a device that cannot bake the lamps' shadows; anything else is the game as it is)
            DevFlags.NoLampBake = Arg("-lampbake") is "0" or "off";
            // (rays a frame for the rooms baked anew; "all": no limit, a room at once — a value that starts with a dash is not read as one)
            if (Arg("-rebakerays") is { Length: > 0 } rebake) DevFlags.RebakeRays = rebake == "all" ? -1 : int.TryParse(rebake, out int rays) ? Mathf.Max(0, rays) : 0;
            if (long.TryParse(Arg("-bakerays"), out long bakeRays)) DevFlags.BakeRays = bakeRays;
            // (-perfoff normals: without the features that ask for the depth-normals prepass — what drawing the house a
            // second time costs, the most a deferred path could save; -perfoff feature:<Name> switches one off)
            FloorsScenarios.FeaturesOff(Arg("-perfoff") ?? "");
            // (-global _RoomGIStrength=0,_SpecularAAOff=1: shader globals held through the run — what one part of the picture costs)
            var held = new System.Collections.Generic.List<(int id, float value)>();
            foreach (var pair in (Arg("-global") ?? "").Split(',', System.StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value)) { Debug.LogError($"[AUTOTEST] -global: cannot read {pair}"); continue; }
                held.Add((Shader.PropertyToID(kv[0]), value));
                Debug.Log($"[AUTOTEST] global {kv[0]} = {kv[1]}");
            }
            if (held.Count > 0) StartCoroutine(HoldGlobals(held));
            DevFlags.SoftShadows = (Arg("-softshadows") ?? "").ToLowerInvariant() switch { "low" => 1, "medium" => 2, "high" => 3, _ => 0 };
            if (float.TryParse(Arg("-shadowbudget"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float budget)) DevFlags.ShadowBudget = budget; // (perf and look scenarios compare the lamps' shadow budgets)
            m_Name = Arg("-autotest");
            // Scenarios start right in a house; the sewer scenario starts a run the normal way, in the sewer.
            DevFlags.StartInHouse = (m_Name != null && m_Name != "sewer" && m_Name != "camp") || Arg("-ward") != null;
            if (m_Name != null)
            {
                m_ShotDir = Arg("-shotdir") ?? Path.Combine(Application.persistentDataPath, "shots");
                Directory.CreateDirectory(m_ShotDir);
            }
            yield return new WaitForSeconds(0.5f);
            while (Boot.Root == null) yield return null; // (the game's content in: the menu, the session, the prefabs)
            if (m_Name == "menu")
            {
                yield return new WaitForSeconds(0.5f);
                yield return Shot("main_menu");
                // The friends list as it looks when friends are playing (Steam is off in autotests).
                DevFlags.FriendLobbiesOverride = new[]
                {
                    new FriendLobby { LobbyId = 1, FriendName = "Саша", Players = 2, MaxPlayers = LobbyState.MaxPlayers, Compatible = true },
                    new FriendLobby { LobbyId = 2, FriendName = "Коля", Players = LobbyState.MaxPlayers, MaxPlayers = LobbyState.MaxPlayers, Compatible = true },
                    new FriendLobby { LobbyId = 3, FriendName = "Лёша", Players = 1, MaxPlayers = LobbyState.MaxPlayers, Compatible = false },
                };
                yield return new WaitForSeconds(0.3f);
                yield return Shot("main_menu_friends");
                DevFlags.FriendLobbiesOverride = null;
            }
            if (Arg("-host-local") != null) Session.Launcher.HostLocal();
            var join = Arg("-join-local");
            if (join != null) Session.Launcher.JoinLocal(string.IsNullOrEmpty(join) ? "127.0.0.1" : join);
            if (m_Name == null)
            {
                if (Arg("-ward") != null) yield return WardByHand();
                yield break;
            }

            float timeout = Time.time + 30f;
            while ((PlayerController.Local == null || (ActiveLevel.Layout == null && SewerLocation.Active == null) || GameManager.Instance == null) && Time.time < timeout)
                yield return null;
            if (PlayerController.Local == null) { Log("FAIL: no local player"); Quit(); yield break; }
            yield return new WaitForSeconds(2f);
            // the screen stays black until the house's bounce light is solved (GameHUD.ShowLoadingFade): no shots of it
            var built = ActiveLevel.Layout;
            if (built != null)
            {
                float lit = Time.realtimeSinceStartup;
                while (!(RoomGIField.LightReady(built.Seed) && RoomProbeField.PicturesReady(built.Seed)) && Time.realtimeSinceStartup - lit < Stealth.UI.LoadingRules.LightGiveUp + 5f) yield return null;
                yield return new WaitForSeconds(0.5f); // (the fade's own ease out)
            }
            // a house starts with the team in its entry hatch: the checks start standing next to it (the car scenario climbs out itself)
            if (PlayerController.Local.InHatch && m_Name != "sewer" && m_Name != "features")
            {
                PlayerController.Local.UseActions.SetHatch(false);
                yield return new WaitForSeconds(0.4f);
            }

            if (m_Scenarios.TryGetValue(m_Name, out var scenario)) yield return scenario();
            else Log($"FAIL: unknown scenario '{m_Name}'");

            DevFlags.Autopilot = null;
            Log("DONE");
            yield return new WaitForSeconds(Arg("-autotest-linger") != null ? 45f : 1f);
            Quit();
        }

        /// <summary>
        /// -ward: a game played by hand that starts in the cheat's nurse's ward (<see cref="NurseWard"/>) — once the house
        /// stands, the ward's cheat is asked for as the F4 panel asks for it; the player arrives on the walk before the
        /// room and plays from there. Nothing is scripted and nothing quits.
        /// </summary>
        IEnumerator WardByHand()
        {
            float timeout = Time.time + 180f;
            while (Time.time < timeout && (PlayerController.Local == null || GameManager.Instance == null || GameManager.Instance.Phase != RunPhase.Playing
                || ActiveLevel.Layout == null || !ActiveLevel.Ready))
                yield return null;
            if (PlayerController.Local == null || ActiveLevel.Layout == null) yield break;
            yield return new WaitForSeconds(1f);
            PlayerController.Local.Cheats.RequestCheat(Cheat.Ward, true);
            Debug.Log("[Dev] -ward: the nurse's ward is asked for");
        }

        /// <summary>Where the run's pictures go.</summary>
        internal string ShotDir => m_ShotDir;

        internal void Log(string msg) => Debug.Log($"[AUTOTEST {m_Name}] {msg}");

        internal IEnumerator Shot(string label)
        {
            yield return new WaitForEndOfFrame();
            var path = Path.Combine(m_ShotDir, $"{m_Name}_{++m_ShotIndex:00}_{label}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
        }

        internal static PlayerController Me => PlayerController.Local;

        /// <summary>Holds keys on the real keyboard device for a while (a player driving with W, steering with A/D).</summary>
        internal static IEnumerator HoldKeys(float seconds, params UnityEngine.InputSystem.Key[] keys)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) yield break;
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var was = settings.backgroundBehavior;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            if (!kb.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
            float t0 = Time.time;
            while (Time.time - t0 < seconds)
            {
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(keys));
                yield return null;
            }
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            settings.backgroundBehavior = was;
        }

        /// <summary>Presses and releases a key on the real keyboard device (what a player's finger does).</summary>
        internal static IEnumerator PressKey(UnityEngine.InputSystem.Key key)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) yield break;
            // the autotest window runs in the background, where the keyboard is switched off: only for this press
            var settings = UnityEngine.InputSystem.InputSystem.settings;
            var was = settings.backgroundBehavior;
            settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            if (!kb.enabled) UnityEngine.InputSystem.InputSystem.EnableDevice(kb);
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState(key));
            yield return null;
            yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(kb, new UnityEngine.InputSystem.LowLevel.KeyboardState());
            yield return null;
            settings.backgroundBehavior = was;
        }

        internal static void Drive(Vector2 move, bool sprint = false, bool crouch = false, Vector2 look = default) =>
            DevFlags.Autopilot = new PlayerInputState { Move = move, Sprint = sprint, CrouchHeld = crouch, Look = look };

        internal static void Release() => DevFlags.Autopilot = new PlayerInputState();

        internal static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        /// <summary>A standing spot near <paramref name="target"/> on the open side (towards the room centre), facing it.</summary>
        internal static Pose ViewPoint(Vector3 target, float distance)
        {
            var center = ActiveLevel.Layout.RoomCenterAt(target);
            var dir = Flat(center - target);
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            var floorY = Mathf.Floor((target.y + 0.5f) / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight;
            var stand = target + dir.normalized * Mathf.Min(distance, dir.magnitude + 1f);
            stand.y = floorY + 0.05f;
            return new Pose(stand, Quaternion.LookRotation(Flat(target - stand)));
        }

        /// <summary>Stands at <paramref name="at"/> (feet) facing <paramref name="target"/> and looks right at it.</summary>
        internal void LookFrom(Vector3 at, Vector3 target) =>
            LookAtFrom(new Pose(at, Quaternion.LookRotation(Flat(target - at).sqrMagnitude > 1e-4f ? Flat(target - at) : Vector3.forward)), target);

        /// <summary>Teleports in front of a world point and pitches the camera to look right at it.</summary>
        internal void LookAtFrom(Pose pose, Vector3 target)
        {
            Me.Placement.TeleportOwner(pose.position, pose.rotation);
            var head = pose.position + Vector3.up * 1.6f;
            var to = target - head;
            Me.Motor.SetPitch(-Mathf.Atan2(to.y, Flat(to).magnitude) * Mathf.Rad2Deg);
        }

        // ------------------------------------------------------------------ scenarios

        IEnumerator MoveScenario()
        {
            var layout = ActiveLevel.Layout;
            var start = layout.HatchPosition + new Vector3(-3.5f, 0.05f, 1.6f);
            Me.Placement.TeleportOwner(start, Quaternion.LookRotation(Vector3.right));
            Release();
            yield return new WaitForSeconds(0.5f);

            // Acceleration from rest.
            Drive(Vector2.up);
            float t0 = Time.time, t90 = -1f;
            while (Time.time - t0 < 1f)
            {
                if (t90 < 0 && Me.Motor.HorizontalSpeed >= Me.Motor.WalkSpeed * 0.9f) t90 = Time.time - t0;
                yield return null;
            }
            Log($"walk: 90% speed after {t90:0.000}s, speed {Me.Motor.HorizontalSpeed:0.00}");

            // Stop distance.
            var p0 = Me.transform.position;
            Release();
            yield return new WaitForSeconds(0.5f);
            Log($"stop: slid {Vector3.Distance(Flat(p0), Flat(Me.transform.position)):0.000} m");

            // Sprint & crouch.
            Me.Placement.TeleportOwner(start, Quaternion.LookRotation(Vector3.right));
            Drive(Vector2.up, sprint: true);
            yield return new WaitForSeconds(0.6f);
            Log($"sprint: speed {Me.Motor.HorizontalSpeed:0.00}");
            yield return Shot("sprint");
            Drive(Vector2.up, crouch: true);
            yield return new WaitForSeconds(0.6f);
            Log($"crouch: speed {Me.Motor.HorizontalSpeed:0.00}, height {Me.GetComponent<CharacterController>().height:0.00}");
            yield return Shot("crouch");
            Release();

            // Mouse look.
            float yaw0 = Me.transform.eulerAngles.y;
            Drive(Vector2.zero, look: new Vector2(10f, 0f));
            yield return null;
            Release();
            Log($"look: yaw changed by {Mathf.DeltaAngle(yaw0, Me.transform.eulerAngles.y):0.0} deg for 10 px");
            yield return MoveScenarioExtra();
        }

        IEnumerator MoveScenarioExtra()
        {
            var steps = new List<IEnumerator>();
            Movement.MoveScenarioExtraImpl(steps);
            foreach (var s in steps) yield return s;
        }

        IEnumerator FullScenario()
        {
            var gm = GameManager.Instance;
            var layout = ActiveLevel.Layout;
            Log($"connected: players={PlayerController.All.Count} level={gm.Level.Index} seed={gm.Level.Seed} house={layout.Mass} {layout.SizeX:0}x{layout.SizeZ:0}m rooms={layout.Rooms.Count} floors={layout.Floors} " +
                $"items={WorldItem.All.Count} robots={RobotController.Robots.Count} cameras={FindObjectsByType<SecurityCamera>().Length} " +
                $"lasers={FindObjectsByType<LaserGate>().Length} quota={gm.Quota}");
            var kinds = new System.Collections.Generic.Dictionary<string, int>();
            foreach (var d in Detector.All)
            {
                string k = d.Kind.ToString();
                kinds[k] = kinds.TryGetValue(k, out var n) ? n + 1 : 1;
            }
            Log("security on this level: " + string.Join(", ", kinds.Select(kv => $"{kv.Key}x{kv.Value}")));
            yield return Shot("spawn");

            // Pick up an item through the same RPC the UI uses; each player takes a different one.
            var inv = Me.GetComponent<PlayerInventory>();
            var item = WorldItem.All.OrderBy(i => Vector3.Distance(i.transform.position, Me.transform.position))
                .Skip((int)Me.ClientId).FirstOrDefault();
            if (item != null)
            {
                var itemPos = item.transform.position;
                var stand = itemPos + Flat(Me.transform.position - itemPos).normalized * 1.6f;
                stand.y = itemPos.y < 0.5f ? itemPos.y + 0.05f : Mathf.Floor(itemPos.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + 0.05f;
                Me.Placement.TeleportOwner(stand, Quaternion.LookRotation(Flat(itemPos - stand)));
                yield return new WaitForSeconds(1f);
                yield return Shot("item");
                if (inv.Backpack.FindSpot(item.Shape, out var x, out var y, out var rot)) inv.RequestPickup(item, x, y, rot);
                yield return new WaitForSeconds(1f);
                Log($"pickup: inventory={inv.Items.Count} value={inv.Backpack.TotalValue} itemStillInWorld={item != null && item.isActiveAndEnabled}");

                Me.Placement.TeleportOwner(layout.HatchPosition + new Vector3(1.2f, 0.05f, 0), Quaternion.LookRotation(Vector3.left));
                yield return new WaitForSeconds(1f);
                // Through the team stash and back (server-authoritative, replicated to everyone).
                if (inv.Items.Count > 0)
                {
                    inv.Stash.RequestStash(0, 0, 0, inv.Items[0].Rot);
                    yield return new WaitForSeconds(1f);
                    int stashed = gm.Stash.Items.Count, carried = inv.Items.Count;
                    if (stashed > 0)
                    {
                        var e = gm.Stash.Items[0];
                        if (inv.Backpack.FindSpot(e.Shape, out var ux, out var uy, out var ur)) inv.Stash.RequestUnstash(e, ux, uy, ur);
                        yield return new WaitForSeconds(1f);
                    }
                    Log($"stash: in -> stash {stashed}, backpack {carried}; back -> stash {gm.Stash.Items.Count}, backpack {inv.Items.Count}");
                }
                int before = gm.Collected;
                if (inv.Items.Count > 0) inv.RequestDeposit(0);
                yield return new WaitForSeconds(1f);
                Log($"deposit: collected {before} -> {gm.Collected}, inventory={inv.Items.Count}");
                yield return Shot("hatch");
            }
            else Log("no items found");

            var guard = RobotController.Robots.FirstOrDefault(r => r.Senses.HasEyes) ?? RobotController.Robots.FirstOrDefault();
            if (guard != null)
            {
                var gp = guard.transform.position;
                var spot = gp + guard.transform.forward * 5f;
                spot.y = gp.y + 0.05f;
                Me.Placement.TeleportOwner(spot, Quaternion.LookRotation(Flat(gp - spot)));
                DevFlags.HoldRobots = true; // noticing takes seconds now: keep it from walking off meanwhile
                yield return new WaitForSeconds(0.6f);
                yield return Shot("robot");
                float until = Time.time + 10f;
                while (Time.time < until && guard != null && guard.State != RobotState.Chase) yield return null;
                DevFlags.HoldRobots = false;
                Log($"robot '{guard.name}': state={guard.State}");
                yield return new WaitForSeconds(3f);
                Log($"robot attack: downed={Me.Downed}");
            }

            var cam = FindObjectsByType<SecurityCamera>().FirstOrDefault();
            if (cam != null && !Me.Downed)
            {
                var c = cam.transform.position;
                var spot = new Vector3(c.x, Mathf.Floor(c.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + 0.05f, c.z) + cam.transform.forward * 5f;
                Me.Placement.TeleportOwner(spot, Quaternion.LookRotation(Flat(c - spot)));
                float t0 = Time.time, max = 0f;
                while (Time.time - t0 < 12f && cam.Alert != 2)
                {
                    max = Mathf.Max(max, cam.AwarenessOf(Me.ClientId));
                    yield return null;
                }
                Log($"camera: alert={cam.Alert} after {Time.time - t0:0.0} s (max awareness {max:0.00}), alarmActive={gm.AlarmActive}");
                yield return Shot("camera");
            }

            var laser = FindObjectsByType<LaserGate>().FirstOrDefault();
            if (laser != null)
            {
                var lp = laser.transform.position;
                Me.Placement.TeleportOwner(lp - laser.transform.forward * 2.5f + Vector3.up * 0.05f, Quaternion.LookRotation(laser.transform.forward));
                yield return new WaitForSeconds(0.8f);
                yield return Shot("laser");
                float until = Time.time + 5f;
                while (Time.time < until && !laser.BeamsOn) yield return null;
                Me.Placement.TeleportOwner(lp + Vector3.up * 0.05f, Quaternion.LookRotation(laser.transform.forward));
                yield return new WaitForSeconds(0.6f);
                Log($"laser pattern={laser.Pattern}: downed={Me.Downed}");
            }

            var outside = new Vector3(-6f, 0.05f, layout.HatchPosition.z);
            Me.Placement.TeleportOwner(outside, Quaternion.LookRotation(Vector3.right));
            yield return new WaitForSeconds(10f);
            Log($"gas: time={Me.Gas.Time:0.0} laughing={Me.Gas.Laughing}");
            yield return Shot("gas");
        }

        /// <summary>Two players: the host walks and looks around, the client watches and takes pictures.</summary>
        IEnumerator CoopScenario()
        {
            yield return UiExtra.CoopTeamShots();
            var hatch = ActiveLevel.Layout.HatchPosition;
            float t0 = Time.time;
            while (PlayerController.All.Count < 2 && Time.time - t0 < 20f) yield return null;
            if (Me.IsServer)
            {
                Me.Placement.TeleportOwner(hatch + new Vector3(-1f, 0.05f, -2.5f), Quaternion.LookRotation(Vector3.right));
                yield return new WaitForSeconds(4f);
                Drive(new Vector2(0, 0), look: new Vector2(0, -350f)); // look up 35 deg
                yield return null;
                Drive(new Vector2(-1, 0)); // strafe left, towards +z
                yield return new WaitForSeconds(1.2f);
                Drive(Vector2.zero, look: new Vector2(0, 700f)); // look down
                yield return null;
                Release();
                yield return new WaitForSeconds(4f);
            }
            else
            {
                Me.Placement.TeleportOwner(hatch + new Vector3(3.8f, 0.05f, 0f), Quaternion.LookRotation(Vector3.left));
                Me.Motor.SetPitch(3f);
                yield return new WaitForSeconds(4.6f);
                yield return Shot("host_looking_up_walking");
                yield return new WaitForSeconds(1.6f);
                yield return Shot("host_looking_down");
                var host = PlayerController.All.FirstOrDefault(p => p != Me);
                Log($"remote host pitch={host?.LookPitch}");
            }
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void RegisterExtraScenarios()
        {
            m_Scenarios["ui"] = Hud.UiScenario;
            m_Scenarios["switch"] = Switch.SwitchScenario;
            m_Scenarios["watch"] = Switch.WatchScenario;
            m_Scenarios["menu"] = Movement.MenuScenario;
            m_Scenarios["floors"] = Floors.FloorsScenario;
            m_Scenarios["rooms"] = Floors.RoomsScenario;
            m_Scenarios["themed"] = Themed.ThemedScenario;
            m_Scenarios["tour"] = Themed.TourScenario;
            m_Scenarios["doors"] = Floors.DoorsScenario;
            m_Scenarios["stairs"] = Floors.StairsScenario;
            m_Scenarios["objective"] = Objective.ObjectiveScenario;
            m_Scenarios["marks"] = Marks.MarksScenario;
            m_Scenarios["vent"] = Floors.VentScenario;
            m_Scenarios["perf"] = Floors.PerfScenario;
            m_Scenarios["look"] = LookShots.LookScenario;
            m_Scenarios["distance"] = Distance.DistanceScenario;
            m_Scenarios["stripes"] = Stripes.StripesScenario;
            m_Scenarios["finishes"] = Finishes.FinishesScenario;
            m_Scenarios["spikes"] = Spikes.SpikesScenario;
            m_Scenarios["alarm"] = Spikes.AlarmScenario;
            m_Scenarios["gallery"] = Robots.GalleryScenario;
            m_Scenarios["lamps"] = Lamps.LampsScenario;
            m_Scenarios["threshold"] = Threshold.ThresholdScenario;
            m_Scenarios["cacheredraw"] = CacheRedraw.CacheRedrawScenario;
            m_Scenarios["props"] = Props.PropsScenario;
            m_Scenarios["gpu"] = Gpu.GpuScenario;
            m_Scenarios["geometry"] = Gpu.GeometryScenario;
            m_Scenarios["passes"] = Gpu.PassesScenario;
            m_Scenarios["seen"] = Gpu.SeenScenario;
            m_Scenarios["trials"] = Gpu.TrialsScenario;
            m_Scenarios["steps"] = Gpu.StepsScenario;
            m_Scenarios["plants"] = Gpu.PlantsScenario;
            m_Scenarios["texmem"] = TexMem.TexMemScenario;
            m_Scenarios["content"] = Content.ContentScenario;
            m_Scenarios["houses"] = Houses.HousesScenario;
            m_Scenarios["basement"] = Basement.BasementScenario;
            m_Scenarios["kindrooms"] = KindRooms.KindRoomsScenario;
            m_Scenarios["outside"] = Outside.OutsideScenario;
            m_Scenarios["lasers"] = RobotChecks.LasersScenario;
            m_Scenarios["radio"] = RobotChecks.RadioScenario;
            m_Scenarios["hack"] = RobotChecks.HackScenario;
            m_Scenarios["detect"] = Detect.DetectScenario;
            m_Scenarios["darkbox"] = DarkBox.DarkBoxScenario;
            m_Scenarios["leaks"] = Leaks.LeaksScenario;
            m_Scenarios["closeups"] = Closeups.CloseupsScenario;
            m_Scenarios["bench"] = Bench.BenchScenario;
            m_Scenarios["frame"] = FrameShots.FrameScenario;
            m_Scenarios["isolate"] = Isolate.IsolateScenario;
            m_Scenarios["runthrough"] = RunThrough.RunThroughScenario;
            m_Scenarios["newbots"] = NewBots.NewBotsScenario;
            m_Scenarios["fog"] = DarkBox.FogScenario;
            m_Scenarios["map"] = Map.MapScenario;
            m_Scenarios["sewer"] = Sewer.SewerScenario;
            m_Scenarios["legs"] = Legs.LegsScenario;
            m_Scenarios["terminals"] = Terminals.TerminalsScenario;
            m_Scenarios["cheats"] = Hud.CheatsScenario;
            m_Scenarios["features"] = Features.FeaturesScenario;
            m_Scenarios["held"] = HeldShots.HeldScenario;
            m_Scenarios["camp"] = Camp.CampScenario;
            m_Scenarios["stall"] = Camp.StallScenario;
            m_Scenarios["walkrec"] = WalkRecord.WalkRecordScenario;
            m_Scenarios["mirrors"] = Mirrors.MirrorsScenario;
            m_Scenarios["faults"] = Faults.FaultsScenario;
            m_Scenarios["lampbake"] = LampBakes.LampBakeScenario;
            m_Scenarios["gi"] = Gi.GiScenario;
            m_Scenarios["grade"] = Gi.GradeScenario;
            m_Scenarios["albedo"] = Albedo.AlbedoScenario;
            m_Scenarios["ceiling"] = Ceiling.CeilingScenario;
            m_Scenarios["gi2"] = Gi.Gi2Scenario;
            m_Scenarios["gistr"] = Gi.GiStrengthScenario;
            m_Scenarios["roomexport"] = RoomExport.RoomExportScenario;
            m_Scenarios["tasklight"] = RoomExport.TaskLightScenario;
            m_Scenarios["gloss"] = Gloss.GlossScenario;
            m_Scenarios["botlooks"] = Gloss.BotLooksScenario;
            m_Scenarios["steel"] = Gloss.SteelScenario;
            m_Scenarios["fixture"] = Fixture.FixtureScenario;
            m_Scenarios["layouts"] = Layouts.LayoutsScenario;
            m_Scenarios["troffers"] = Layouts.TroffersScenario;
            m_Scenarios["grid"] = Grid.GridScenario;
            m_Scenarios["bigsurf"] = BigSurfaces.BigSurfacesScenario;
            m_Scenarios["aodirect"] = Layouts.AoDirectScenario;
            m_Scenarios["sheens"] = Sheens.SheensScenario;
            m_Scenarios["value"] = RoomExport.ValueScenario;
            m_Scenarios["occl"] = RoomExport.OcclusionScenario;
            m_Scenarios["giswitch"] = RoomExport.GiSwitchScenario;
            m_Scenarios["area"] = RoomExport.AreaScenario;
            m_Scenarios["cost"] = RoomExport.CostScenario;
            m_Scenarios["now"] = RoomExport.NowScenario;
            m_Scenarios["routes"] = RoomExport.RoutesScenario;
#if INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND || UNITY_EDITOR
            m_Scenarios["rtproof"] = new RtProofScenarios(this).RtProofScenario;
#endif
            m_Scenarios["finish"] = RoomExport.FinishScenario;
            m_Scenarios["audit"] = RoomExport.AuditScenario;
            m_Scenarios["weather"] = Weather.WeatherScenario;
            m_Scenarios["terrace"] = Weather.TerraceScenario;
            m_Scenarios["sky"] = Sky.SkyScenario;
            m_Scenarios["tonemap"] = Tonemap.TonemapScenario;
        }
    }
}
