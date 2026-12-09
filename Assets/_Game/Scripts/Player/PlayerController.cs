using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// First person controller. Movement is owner-authoritative, health and "downed" state are server-authoritative.
    /// Rules live in pure classes (<see cref="PlayerMotor"/>, <see cref="HealthState"/>, <see cref="GasExposure"/>,
    /// <see cref="FootstepNoise"/>); this component wires them to input and the world. Security sees it as an <see cref="IIntruder"/>.
    ///
    /// No networking here: the twin component (PlayerNet, assembly Stealth.Net) calls <see cref="Bind"/> on spawn,
    /// replicates the state below (<see cref="ApplyServerState"/>, <see cref="ApplyOwnerState"/>) and carries the
    /// messages of <see cref="IPlayerLink"/>.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour, IIntruder
    {
        PlayerAilments m_AilmentsPart;
        PlayerBodyView m_BodyView;
        PlayerCallouts m_Callouts;
        PlayerCampStands m_CampStands;
        PlayerCaptivity m_Captivity;
        PlayerCraftedGear m_CraftedGear;
        PlayerLoadout m_Loadout;
        PlayerHand m_Hand;
        PlayerPlacement m_Placement;
        PlayerSafeCracking m_SafeCracking;
        PlayerTerminals m_Terminals;
        PlayerUpgradeBench m_UpgradeBench;
        PlayerUseActions m_UseActions;
        PlayerVaultPanels m_VaultPanels;
        internal PlayerAilments Ailments => m_AilmentsPart ??= new PlayerAilments(this);
        internal PlayerBodyView BodyView => m_BodyView ??= new PlayerBodyView(this);
        internal PlayerCallouts Callouts => m_Callouts ??= new PlayerCallouts(this);
        internal PlayerCampStands CampStands => m_CampStands ??= new PlayerCampStands(this);
        internal PlayerCaptivity Captivity => m_Captivity ??= new PlayerCaptivity(this);
        internal PlayerCraftedGear CraftedGear => m_CraftedGear ??= new PlayerCraftedGear(this);
        internal PlayerLoadout Loadout => m_Loadout ??= new PlayerLoadout(this);
        internal PlayerHand Hand => m_Hand ??= new PlayerHand(this);
        internal PlayerPlacement Placement => m_Placement ??= new PlayerPlacement(this);
        internal PlayerSafeCracking SafeCracking => m_SafeCracking ??= new PlayerSafeCracking(this);
        internal PlayerTerminals Terminals => m_Terminals ??= new PlayerTerminals(this);
        internal PlayerUpgradeBench UpgradeBench => m_UpgradeBench ??= new PlayerUpgradeBench(this);
        internal PlayerUseActions UseActions => m_UseActions ??= new PlayerUseActions(this);
        internal PlayerVaultPanels VaultPanels => m_VaultPanels ??= new PlayerVaultPanels(this);

        public static PlayerController Local { get; private set; }
        public static readonly List<PlayerController> All = new();
        /// <summary>The local player appeared (true) or left (false): the menu camera reacts.</summary>
        public static event System.Action<bool> LocalChanged;

        public const float StandHeight = 1.8f;
        /// <summary>The body's capsule radius, metres: as slim as the person drawn — one stands right up against furniture and walls.</summary>
        public const float BodyRadius = 0.25f;
        public const float CrouchHeight = 1.1f;

        [Header("Refs")]
        public Transform Head;
        public Camera Camera;
        public AudioListener Listener;
        [Tooltip("Plays this player's voice chat from the mouth (others hear it; the owner does not).")]
        public Stealth.Audio.VoicePlayback Voice;
        public Transform Model;
        public Transform HeadPivot;
        public Renderer[] BodyRenderers;

        public PlayerMotor Motor;

        /// <summary>Tuning from PlayerConfig (applied in Awake; defaults until then).</summary>
        FootstepNoise m_Footsteps = new();
        internal InteractionSettings Interaction = new();
        HealthSettings m_HealthSettings;

        // ------------------------------------------------------------------ replicated state

        /// <summary>Server-owned.</summary>
        public int Hp { get; private set; } = HealthState.MaxHp;
        /// <summary>Server-owned.</summary>
        public bool Downed { get; private set; }
        /// <summary>Server-owned: hiding in the hatch (robots do not see you; when the whole team is in, it leaves the house).</summary>
        public bool InHatch { get; private set; }
        /// <summary>Owner-owned.</summary>
        public bool Crouching { get; private set; }
        /// <summary>Owner-owned: camera pitch in degrees (updated ~10 times per second) so teammates see where you look.</summary>
        public sbyte LookPitch { get; internal set; }
        /// <summary>
        /// Owner-owned: the head's turn off the body in degrees, + to the right (updated with the pitch): the body held on the
        /// ladder or in a seat (<see cref="PlayerMotor.HeadYaw"/>), so teammates see the head turn where the player looks.
        /// </summary>
        public sbyte LookYaw { get; internal set; }
        /// <summary>The head's turn as shown here: the owner's own, a remote player's eased to what came over the network.</summary>
        public float ShownLookYaw => IsOwner && Motor != null ? Motor.HeadYaw : ShownYaw;
        internal float ShownYaw;
        /// <summary>
        /// Owner-owned: the owner's camera as it is, in the body's own space (its place off the player's position, its turn
        /// off the player's rotation: head height, bob, landing dip, shake, the look; a terminal's picture too) and its field
        /// of view — a knocked-out teammate watching this player sees exactly through these eyes.
        /// </summary>
        public Vector3 ViewOffset { get; private set; } = new(0f, 1.6f, 0f);
        public Quaternion ViewTurn { get; private set; } = Quaternion.identity;
        public float ViewFov { get; private set; } = 70f;
        /// <summary>Owner-owned: Steam name or empty.</summary>
        public string DisplayName { get; private set; } = "";
        public string Nick => DisplayName.Length > 0 ? DisplayName : Loc.F("player.nick", ClientId + 1);
        /// <summary>Who the player is across reconnects (<see cref="ISessionLauncher.LocalPlayerId"/>; the owner sets it, everyone sees it).</summary>
        public string Identity { get; private set; } = "";

        public ulong ClientId { get; private set; }
        /// <summary>This peer controls the player (input, camera).</summary>
        public bool IsOwner { get; private set; }
        /// <summary>This peer is the server (health, requests).</summary>
        public bool IsServer { get; private set; } = true;
        public bool IsSpawned { get; private set; }

        public bool CursorMode { get; private set; }
        /// <summary>Set by the inventory while an item is dragged out of the world: the camera stays put, the cursor is free.</summary>
        public static bool HoldCursor { get; set; }
        public GasExposure Gas { get; private set; } = new();
        public float ReviveProgress { get; private set; }
        public PlayerController ReviveTarget { get; private set; }
        /// <summary>Robot or device that can be hacked right now (hold E).</summary>
        public Detector HackTarget { get; private set; }
        public float HackProgress { get; private set; }
        readonly HoldProgress<Detector> m_HackHeld = new();
        readonly HoldProgress<AutoDoor> m_DoorHeld = new();
        /// <summary>0..1 of holding E over a downed teammate.</summary>
        public float ReviveShare => ReviveProgress / FreeTimeOf(ReviveTarget);
        /// <summary>0..1 of holding E at a robot / device.</summary>
        public float HackShare => HackProgress / HackHoldTime;
        /// <summary>Seconds of E the target in reach takes: a hack, or the upgraded screwdriver taking a device apart.</summary>
        float HackHoldTime => TakesCargo ? Interaction.TakeCargoTime : Unscrewing ? Configs.Tuning.Items.Crafted.UnscrewTime : Interaction.HackHoldTime;
        /// <summary>The robot under the crosshair is a worker with something in its bed: E takes it (no hack).</summary>
        public bool TakesCargo => HackTarget is Enemies.RobotController { GivesCargo: true };
        /// <summary>Owner: E at <see cref="HackTarget"/> (a robot or a device) takes it apart with the upgraded screwdriver (not a hack).</summary>
        public bool Unscrewing { get; private set; }
        public float HackReach => Interaction.HackReach;
        public float Height => Crouching ? CrouchHeight : StandHeight;
        public bool IsSprinting => Motor != null && Motor.IsSprinting;

        /// <summary>
        /// The person this player's look is made on (<see cref="HumanLook.Person"/>; untouched — the slot's): the rig, the
        /// preset, the template outfit. Purely visual: the class gives the main tool and nothing else.
        /// </summary>
        public Department Person => HumanLookRules.PersonOf(Look, PlayerLooks.SlotOf(ClientId));

        internal CharacterController Controller;
        IPlayerLink m_Link;
        IPlayerLink m_Offline;
        /// <summary>Where the owner's requests go: the network twin, or (no twin: offline, tests) straight to this player's server side.</summary>
        internal IPlayerLink Link => m_Link ?? (m_Offline ??= new OfflinePlayerLink(this));
        internal int PlacedSeed;
        HealthState m_Health = HealthState.Full(0f);
        Vector3 m_ServerLastPos;

        /// <summary>Horizontal speed measured on the server from the replicated position (for vibration sensors).</summary>
        public float ServerSpeed { get; private set; }
        /// <summary>Flat velocity measured on the server, smoothed like <see cref="ServerSpeed"/>.</summary>
        public Vector3 ServerVelocity { get; private set; }
        internal float PitchSyncTimer;
        internal Vector3 LastModelPos;
        internal float RemoteSpeed;

        // ------------------------------------------------------------------ IIntruder

        public Vector3 Position => transform.position;
        public bool IsCrouching => Crouching;
        public bool IsDown => !IsSpawned || Downed || InHatch || Invisible;

        /// <summary>How deep in the laughing gas this player is: 0 clear … 1 passing out (the owner's own, the others' replicated).</summary>
        public float GasShare { get; private set; }
        /// <summary>The share at which the laughing starts (the same settings on every peer).</summary>
        public float GasLaughShare => Gas.LaughAfter / Mathf.Max(0.01f, Gas.Limit);
        /// <summary>A copy of the owner's gas share (the network twin).</summary>
        public void ApplyGas(byte share) => GasShare = share / 255f;

        /// <summary>Server: cheats of the F4 panel — nothing hurts this player / robots do not perceive them.</summary>
        public bool Invulnerable { get; private set; }
        public bool Invisible { get; private set; }

        /// <summary>Owner: a cheat from the F4 panel (the server carries it out).</summary>
        /// <summary>Ghost mode (a cheat, this player's own): flying through walls (<see cref="PlayerMotor.SetGhost"/>); the gas outside does nothing to a ghost.</summary>
        public bool Ghost => Motor != null && Motor.Ghost;

        /// <summary>Owner: ghost mode on or off (the cheat panel's button, or its key).</summary>
        public void SetGhost(bool on)
        {
            if (Motor != null && IsOwner) Motor.SetGhost(on);
        }

        public void RequestCheat(Cheat cheat, bool on) => RequestCheat(cheat, on ? 1 : 0);

        /// <summary>Owner: a cheat from the F4 panel with its argument (<see cref="CheatArgs"/>).</summary>
        public void RequestCheat(Cheat cheat, int arg)
        {
            if (!BuildVariants.HasCheats) return; // (a release player has no cheats)
            // the owner runs its own gas and footsteps: it keeps the flags too (the server's copy is what robots use)
            if (cheat == Cheat.Invulnerable) Invulnerable = arg != 0;
            if (cheat == Cheat.Invisible) Invisible = arg != 0;
            Link.SendCheat(cheat, arg);
        }

        public void CheatServer(Cheat cheat, bool on) => CheatServer(cheat, on ? 1 : 0);

        /// <summary>Server: a player asks for a cheat — carried out only if this (the server's) player is a development build.</summary>
        public void OnCheatRequest(Cheat cheat, int arg)
        {
            if (BuildVariants.HasCheats) CheatServer(cheat, arg);
        }

        public void CheatServer(Cheat cheat, int arg)
        {
            var gm = GameManager.Instance;
            bool on = arg != 0;
            switch (cheat)
            {
                case Cheat.Invulnerable:
                    Invulnerable = on;
                    if (on) RestoreServer();
                    break;
                case Cheat.Invisible: Invisible = on; break;
                case Cheat.KillRobots: gm?.KillAllRobotsServer(); break;
                case Cheat.FillQuota: gm?.FillQuotaServer(); break;
                case Cheat.SpawnItem:
                {
                    var (shape, color) = CheatArgs.ItemOf(arg);
                    gm?.CheatItemServer(this, shape, color);
                    break;
                }
                case Cheat.SetUpgrade:
                {
                    var (upgrade, level) = CheatArgs.UpgradeOf(arg);
                    gm?.CheatUpgradeServer(upgrade, level);
                    break;
                }
                case Cheat.SetCamp:
                {
                    var (building, level) = CheatArgs.CampOf(arg);
                    gm?.CheatCampServer(building, level);
                    break;
                }
                case Cheat.ResetCamp: gm?.ResetCampServer(); break;
                case Cheat.Showroom: gm?.ShowroomServer(); break;
                case Cheat.Zoo: gm?.ZooServer(); break;
                default:
                    if (cheat >= Cheat.StartHouse) gm?.StartHouseServer((Stealth.Level.HouseKind)(cheat - Cheat.StartHouse));
                    break;
            }
        }
        /// <summary>Lying with no HP: only a teammate can lift you (lying with HP left you get up yourself).</summary>
        public bool KnockedOut => Downed && Hp == 0;
        /// <summary>Owner: lying with HP left long enough to get up (Space).</summary>
        public bool CanGetUp => Downed && Hp > 0 && Time.time >= m_DownedSince + m_HealthSettings.GetUpDelay;
        float m_DownedSince;
        public float GroundSpeed => ServerSpeed;
        public Vector3 GroundVelocity => ServerVelocity;
        public bool Carries(int color) => m_Inventory != null && m_Inventory.Backpack.Carries(color);

        static readonly (GameAction, byte)[] BotKeys = { (GameAction.BotCall, 0), (GameAction.BotExit, 1) };
        internal PlayerInventory m_Inventory;
        /// <summary>The player's inventory (held once: it was looked up several times a frame).</summary>
        public PlayerInventory Inventory => m_Inventory != null ? m_Inventory : m_Inventory = GetComponent<PlayerInventory>();

        public static PlayerController Find(ulong clientId)
        {
            foreach (var p in All) if (p.ClientId == clientId) return p;
            return null;
        }

        void Awake()
        {
            Controller = GetComponent<CharacterController>();
            m_Inventory = GetComponent<PlayerInventory>();
            if (Motor == null) Motor = GetComponent<PlayerMotor>();
            var tuning = Tuning.Player;
            Motor.Configure(tuning.Movement, tuning.Stamina);
            m_Footsteps = new FootstepNoise(tuning.Noise);
            Gas = new GasExposure(tuning.Gas);
            Interaction = tuning.Interaction;
            m_HealthSettings = tuning.Health;
            Captivity.CaptiveTuning = tuning.Captive;
            Ailments.AilmentTuning = tuning.Ailments;
            Motor.Landed += OnLanded;
        }

        void OnLanded(float impactSpeed)
        {
            float radius = FootstepNoise.LandingRadius(impactSpeed);
            if (IsOwner && IsSpawned && radius > 0f) EmitNoise(radius);
            Loadout.HardLanding(impactSpeed);
        }

        // ------------------------------------------------------------------ binding (called by the network twin)

        public void Bind(IPlayerLink link, ulong clientId, bool isOwner, bool isServer)
        {
            m_Link = link;
            ClientId = clientId;
            IsOwner = isOwner;
            IsServer = isServer;
            IsSpawned = true;
            All.Add(this);
            ApplyColor();
            name = $"Player_{clientId}";
            VisualStyles.Dress(gameObject);
            if (IsOwner)
            {
                Local = this;
                // (a house built before this player was there — joining on a drive: the server must still hear of it)
                if (Stealth.Level.ActiveLevel.Ready && Stealth.Level.ActiveLevel.Layout != null) ReportBuilt(Stealth.Level.ActiveLevel.Layout.Seed);
                GameSettings.EnsureLoaded(); // and the controls
                var nick = Session.Launcher?.LocalPlayerName ?? "";
                DisplayName = nick.Length > 28 ? nick.Substring(0, 28) : nick;
                Identity = Session.Launcher?.LocalPlayerId ?? "";
                BodyView.LoadOwnLook();                                                 // (the character editor's person: the wire takes it from here)
                Camera.enabled = true;
                Camera.clearFlags = CameraClearFlags.SolidColor; // the sky is drawn by the gas pass (GasView), never the engine's skybox
                Listener.enabled = true;
                foreach (var r in BodyRenderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                LocalChanged?.Invoke(true);
            }
            else
            {
                Camera.enabled = false;
                Listener.enabled = false;
                // CharacterController stays enabled: it is the collider robots raycast against.
            }
        }

        public void Unbind()
        {
            if (IsServer && !IsOwner) GameManager.Instance?.PlayerLeftServer(this); // keep the backpack and the spot for a reconnect
            All.Remove(this);
            IsSpawned = false;
            m_Link = null;
            if (Local != this) return;
            Local = null;
            GasView.Hide();
            LocalChanged?.Invoke(false);
        }

        /// <summary>Client: health as decided by the server.</summary>
        public void ApplyServerState(int hp, bool downed, bool inHatch, int hatch = 0, bool flashlight = false)
        {
            if (downed && !Downed) m_DownedSince = Time.time;
            Hp = hp;
            Downed = downed;
            InHatch = inHatch;
            HatchIndex = hatch;
            FlashlightOn = flashlight;
        }

        /// <summary>Which hatch of the house the player sits in: 0 the entry (where the team comes up), 1 the exit (the way down).</summary>
        public int HatchIndex { get; private set; }

        /// <summary>Other peers: what the owner reports.</summary>
        public void ApplyOwnerState(bool crouching, sbyte lookPitch, string displayName, BodyPose pose = BodyPose.None, sbyte lookYaw = 0)
        {
            Crouching = crouching;
            LookPitch = lookPitch;
            LookYaw = lookYaw;
            DisplayName = displayName ?? "";
            Pose = pose;
        }

        /// <summary>Other peers: the owner's camera (<see cref="ViewOffset"/>, <see cref="ViewTurn"/>, <see cref="ViewFov"/>).</summary>
        public void ApplyView(Vector3 offset, Quaternion turn, float fov)
        {
            ViewOffset = offset;
            ViewTurn = turn;
            ViewFov = fov;
        }

        /// <summary>Owner, after the view is placed for the frame: the camera in the body's space, for the teammates watching.</summary>
        void PublishView()
        {
            var cam = Camera.transform;
            var body = transform.rotation;
            var inverse = Quaternion.Inverse(body);
            ViewOffset = inverse * (cam.position - transform.position);
            ViewTurn = inverse * cam.rotation;
            ViewFov = Camera.fieldOfView;
        }

        /// <summary>Team colour on the small things only, the clothes of the top worn, skin, dark details (PlayerLooks).</summary>
        internal void ApplyColor()
        {
            int slot = PlayerLooks.SlotOf(ClientId);
            BodyView.LookDepartment = Person;
            if (Model != null)
            {
                VisualStyles.SetVariant(Model.gameObject, (int)BodyView.LookDepartment); // the template person's model in the current style
                PlayerPaint.Paint(Model, slot, BodyView.Clothes);
            }
        }

        void Update()
        {
            if (IsServer && Time.deltaTime > 0f)
            {
                var d = transform.position - m_ServerLastPos;
                m_ServerLastPos = transform.position;
                d.y = 0;
                float s = d.magnitude / Time.deltaTime;
                ServerSpeed = s > 20f ? 0f : Mathf.Lerp(ServerSpeed, s, 1f - Mathf.Exp(-10f * Time.deltaTime));
                ServerVelocity = s > 20f ? Vector3.zero : Vector3.Lerp(ServerVelocity, d / Time.deltaTime, 1f - Mathf.Exp(-10f * Time.deltaTime));
                Hand.UpdateFlashlightServer(Time.deltaTime);
                Ailments.UpdateAilmentsServer();
            }
            UnityEngine.Profiling.Profiler.BeginSample("PC.ViewPoseHeld");
            Hand.UpdateFlashlightView();
            BodyView.UpdateModelPose();
            Captivity.ShowHeld();
            UnityEngine.Profiling.Profiler.EndSample();
            if (!IsOwner) return;

            Placement.PlaceOnLevelIfNeeded();
            bool menu = UiFocus.PauseMenu || UiFocus.CheatPanel;
            if (Keyboard.current == null) return;
            if (!UiFocus.PauseMenu && Controls.Offered(GameAction.Ghost) && Controls.Pressed(GameAction.Ghost)) SetGhost(!Ghost);

            bool cracking = Cracking != null || UsingTerminal != null || AtConsole != null; // busy at a dial, a lock or a terminal: no walking
            UnityEngine.Profiling.Profiler.BeginSample("PC.BenchUpgrades");
            CraftedGear.UpdateBench(menu);
            UpgradeBench.UpdateUpgrades(menu);
            CampStands.UpdateCamp(menu);
            UnityEngine.Profiling.Profiler.EndSample();
            if (AtUpgrades || AtCamp != null) cracking = true; // at the car upgrade bench: the mouse picks, nobody walks
            CursorMode = !menu && !Downed && !cracking && // in the hatch too: the stash and the sell area are in reach
                          (Controls.Held(GameAction.Hands) || HoldCursor || DevFlags.ForceHandsMode || AtBench);
            // the start screen (just joined the camp): the figure stands on its spot, the mouse picks the look, it does not walk
            if (Choosing) cracking = true;
            // the run is over: the mouse is free for the sheet's button «to the camp»
            bool runOver = GameManager.Instance != null && GameManager.Instance.Phase == RunPhase.Failed;
            bool freeCursor = menu || CursorMode || Choosing || AtUpgrades || AtCamp != null || runOver;
            Cursor.lockState = freeCursor ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = freeCursor;

            // Turning a safe's dial: the player stays put (the mouse turns the dial). In the hatch: look around, no walking.
            var input = DevFlags.Autopilot ?? PlayerInputState.FromDevices(!freeCursor && !cracking);
            if (InHatch) input = new PlayerInputState { Look = input.Look };
            input = Ailments.AilInput(input);
            EnterHatchIfNeeded();
            Motor.InHatch = InHatch;
            Placement.UpdateLadder(input, Time.deltaTime);
            Placement.UpdatePassThrough();
            Motor.Seated = SeatIndex >= 0 || Climbing || Choosing; // on the ladder: the view turns, the ladder moves the body; picking the look: on the seat by the fire
            UnityEngine.Profiling.Profiler.BeginSample("PC.GearCrafted");
            UseActions.HoldLook();
            Loadout.UpdateGearMotion();
            CraftedGear.UpdateCrafted();
            UnityEngine.Profiling.Profiler.EndSample();
            // carried by a robot or held in a place: the body stays there (the view still turns)
            if (Captivity.HoldCaptive()) input = new PlayerInputState { Look = input.Look };
            else if (CrackingSafe != null && !menu && !Downed) // at a safe's dial: crouched before it, still (the mouse turns the dial)
                Motor.Tick(new PlayerInputState { CrouchHeld = true }, true, false, Head, Camera, Time.deltaTime);
            else
            Motor.Tick(input, !menu && !Downed && !cracking, Downed, Head, Camera, Time.deltaTime);
            UnityEngine.Profiling.Profiler.BeginSample("PC.DuctSeat");
            Placement.IntoDuctIfJumping();
            UseActions.UpdateSeat(menu);
            UnityEngine.Profiling.Profiler.EndSample();
            // seated, the body is put on its seat again now that the player is (UpdateModelPose ran before the seat moved
            // the player with the car: the body, and the view held to it, trailed by a frame's drive — the car shook)
            if (SeatIndex >= 0) BodyView.FollowRig();
            Crouching = Motor.IsCrouching;
            BodyView.SyncLookPitch();

            UnityEngine.Profiling.Profiler.BeginSample("PC.NoiseGas");
            UpdateNoise();
            UpdateGas();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.Hand");
            Hand.UpdateHand();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.Interactions");
            UpdateInteractions();
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.SoundsCalloutsFog");
            UseActions.WorkSounds();
            Callouts.UpdateCallouts();
            UpdateFog();
            UnityEngine.Profiling.Profiler.EndSample();
        }

        /// <summary>Dark haze indoors (it only takes the distance away, it does not light anything), the gas fog outside.</summary>
        /// <summary>Underground: the haze's least density, and how much of the style's ambient light is left.</summary>
        const float UndergroundFog = 0.085f, UndergroundAmbient = 0.15f;
        bool m_AmbientDimmed;
        static readonly Color SmokeColor = new(0.32f, 0.33f, 0.35f);

        /// <summary>
        /// The air of where the camera is, at once (not eased in): after a house is built under a camera in the sewer the
        /// game's atmosphere and the style were put back on — easing back from the street's haze and the style's full
        /// ambient read as the style changing for a second.
        /// </summary>
        public void SnapAir() => UpdateFog(true);

        void UpdateFog(bool snap = false)
        {
            float Toward(float from, float to, float rate) => snap ? to : Mathf.MoveTowards(from, to, Time.deltaTime * rate);
            Color Blend(Color from, Color to, float rate) => snap ? to : Color.Lerp(from, to, Time.deltaTime * rate);
            var layout = ActiveLevel.Layout;
            if (layout == null || Camera.transform.position.y < LevelLayout.Underground)
            {
                // The sewer (and the basement's tunnels): a damp indoor haze, the background is the haze too (never the default
                // sky colour) — the same on the drive in the sewer and in the basement's approach (Level.DrivePath).
                GasView.Hide();
                if (layout == null && SewerLocation.Active == null) return;
                var a = VisualStyles.World;
                // a thick black haze: the far tunnel sinks into black whatever the style's indoor haze looks like; the style's
                // own ambient (the picture's, not gameplay's) all but gone
                RenderSettings.fogDensity = Toward(RenderSettings.fogDensity, Mathf.Max(UndergroundFog, a.IndoorFogDensity * 3f), 3f);
                RenderSettings.fogColor = Blend(RenderSettings.fogColor, a.IndoorFog * 0.1f, 4f);
                RenderSettings.ambientLight = Blend(RenderSettings.ambientLight, VisualStyles.StyleAmbient * UndergroundAmbient, 4f);
                VisualStyles.Underground = Toward(VisualStyles.Underground, 1f, 1.2f); // the tunnels' lamps as the style shows them there
                m_AmbientDimmed = true;
                Camera.backgroundColor = RenderSettings.fogColor;
                return;
            }
            if (m_AmbientDimmed)
            {
                m_AmbientDimmed = false;
                RenderSettings.ambientLight = VisualStyles.StyleAmbient;
            }
            // The engine's fog is only the dark haze, inside and out. The gas is drawn in the world by the gas pass
            // (GasView): none at the walls, full 15 m out (lose sight of the house and you are lost), the sky above it.
            // Visual only — the gas still hurts where it did (UpdateGas).
            var air = VisualStyles.World;
            VisualStyles.Underground = Toward(VisualStyles.Underground, 0f, 1.2f);
            // in a smoke machine's cloud the air is thick and grey: a few steps of sight
            RenderSettings.fogDensity = Toward(RenderSettings.fogDensity, InSmoke ? Mathf.Max(air.IndoorFogDensity, Ailments.AilmentTuning.SmokeDensity) : air.IndoorFogDensity, InSmoke ? 1.2f : 3f);
            RenderSettings.fogColor = Blend(RenderSettings.fogColor, InSmoke ? SmokeColor : air.IndoorFog, 2f);
            Camera.backgroundColor = Color.black; // the gas pass adds the sky where nothing was drawn
            GasView.Show(layout, air, layout.IsInside(Camera.transform.position));
        }

        internal bool PlacedInHatch;

        float m_HatchGlideUntil;

        /// <summary>
        /// Owner: the server let us into the hatch — slide down into its middle (no jump: the body moves there over a moment,
        /// and the model sinks, <see cref="HatchDepth"/>); climbing out leaves us where we are.
        /// </summary>
        void EnterHatchIfNeeded()
        {
            if (InHatch != PlacedInHatch)
            {
                PlacedInHatch = InHatch;
                m_HatchGlideUntil = InHatch ? Time.time + 1.5f : 0f;
            }
            if (!InHatch || ActiveLevel.Layout == null || Time.time > m_HatchGlideUntil) return;
            var target = Hatch.PositionOf(HatchIndex) + Vector3.up * 0.05f;
            var away = target - transform.position;
            away.y = 0f;
            if (away.magnitude < 0.02f) { m_HatchGlideUntil = 0f; return; }
            Controller.Move(Vector3.ClampMagnitude(away, HatchGlideSpeed * Time.deltaTime));
        }

        /// <summary>How fast a body slides into a hatch's middle, metres a second.</summary>
        const float HatchGlideSpeed = 2.5f;

        void UpdateNoise()
        {
            float radius = m_Footsteps.Tick(Motor.HorizontalSpeed, Motor.Grounded && !Downed, Crouching, IsSprinting, Time.deltaTime);
            if (radius > 0f) EmitNoise(radius);
        }

        void UpdateGas()
        {
            var layout = ActiveLevel.Layout;
            bool outside = layout != null && !layout.IsInside(transform.position);
            // Lying, watching a teammate or in god mode, the gas has nothing to do with you (no overlay, no knockout).
            if (Downed || Invulnerable || Ghost) { Gas.Reset(); GasShare = 0f; return; }
            // (an exterminator's cloud is the same gas, indoors)
            outside |= Hazards.At(HazardKind.Gas, transform.position, Session.ServerTime);
            var effect = Gas.Tick(outside, Time.deltaTime);
            GasShare = Gas.Share;
            if (effect == GasExposure.Effect.Laugh) EmitNoise(Gas.Settings.LaughNoise);
            else if (effect == GasExposure.Effect.Knockout)
            {
                Link.SendGasKnockout();
            }
        }

        void UpdateInteractions()
        {
            // Knocked down with HP left: Space gets you up — when the robot that hit you has gone.
            if (Downed && !UiFocus.PauseMenu && CanGetUp && Controls.Pressed(GameAction.Jump))
            {
                Link.SendGetUp();
            }
            if (UiFocus.PauseMenu) { ReviveProgress = 0; ReviveTarget = null; return; }
            if (Controls.Pressed(GameAction.Unstuck) && !CursorMode) RequestUnstuck();
            if (Downed) { ReviveProgress = 0; ReviveTarget = null; SafeCracking.LeaveAllModes(); return; }
            bool holdE = Controls.Held(GameAction.Interact) || DevFlags.AutoInteract;
            if (UsingTerminal != null) { Terminals.UpdateTerminal(holdE); return; }

            // Revive: hold E next to a downed teammate.
            ReviveTarget = null;
            foreach (var p in All)
            {
                if (p == this || !p.CanBeFreed) continue;
                var at = p.transform.position;
                if (View is { } view && !view.At(at, at + Vector3.up * 0.5f, 0.7f)) continue; // looking at them
                if ((at - transform.position).magnitude <= Interaction.ReviveDistance) { ReviveTarget = p; break; }
            }
            if (ReviveTarget != null && holdE)
            {
                ReviveProgress += Loadout.WorkDt;
                if (ReviveProgress >= FreeTimeOf(ReviveTarget))
                {
                    Link.SendRevive(ReviveTarget);
                    ReviveProgress = 0;
                }
            }
            else ReviveProgress = 0;

            // Hack: hold E next to a device, or behind a robot that is not chasing you.
            // Walking away keeps the progress on that machine: coming back goes on from there.
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.HackTarget");
            HackTarget = ReviveTarget == null ? Terminals.FindHackTarget() : null;
            UnityEngine.Profiling.Profiler.EndSample();
            // the upgraded screwdriver (once per house): a robot or a device is taken apart instead of hacked — off for good,
            // no hack slot, its innards fall out (a hack is the keyboard's: two slots, three with the upgraded one)
            Unscrewing = HackTarget != null && !TakesCargo && CanUnscrew(m_Inventory);
            // (a hack needs the keyboard in the hand; taking a device apart needs only the screwdriver)
            if (HackTarget != null && !HackNeedsKeyboard && holdE && m_HackHeld.Hold(HackTarget, Loadout.WorkDt, HackHoldTime))
            {
                if (Unscrewing) Link.SendGear(GearAction.Unscrew, HackTarget, HackTarget.Position);
                else Link.SendHack(HackTarget);
            }
            HackProgress = m_HackHeld.Of(HackTarget);

            // A locked door: hold E next to it to hack the lock (when nothing more urgent is in reach).
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.DoorTarget");
            DoorTarget = ReviveTarget == null && HackTarget == null ? AutoDoor.LockedNear(transform.position, AutoDoor.HackReach, View) ?? UseActions.StorageDoorAtTerminal() : null;
            UnityEngine.Profiling.Profiler.EndSample();
            if (DoorTarget != null && holdE && m_DoorHeld.Hold(DoorTarget, Loadout.WorkDt, Interaction.DoorHackTime))
            {
                Link.SendUse(UseKind.DoorLock, DoorTarget.Index);
            }
            DoorProgress = m_DoorHeld.Of(DoorTarget);

            UnityEngine.Profiling.Profiler.BeginSample("PC.I.Safe"); SafeCracking.UpdateSafe(); UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.Console"); VaultPanels.UpdateConsole(); UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.Storage"); UseActions.UpdateStorage(); UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.Terminal"); Terminals.UpdateTerminal(holdE); UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("PC.I.Use"); UseActions.UpdateUse(holdE); UnityEngine.Profiling.Profiler.EndSample();
            // the storage robot: B calls it here, N sends it to the exit (once the exit room is known)
            if (!CursorMode && !Downed)
                foreach (var (action, command) in BotKeys)
                    if (Controls.Pressed(action))
                    {
                        Link.SendBot(command);
                    }

            var gm = GameManager.Instance;
            if (gm == null || !Controls.Pressed(GameAction.Interact) || gm.Phase != RunPhase.Playing) return;
            // (the exit is a shaft with a ladder like the entry's: nothing to sit in; out of a hatch if ever put in one)
            if (InHatch) SetHatch(false);
        }

        // ------------------------------------------------------------------ watching a teammate while knocked out

        /// <summary>Owner, knocked out: the teammate whose eyes the camera looks through (null = our own, lying on the floor).</summary>
        public PlayerController Watching { get; internal set; }
        internal int WatchIndex;
        internal Vector3 WatchOffset;
        internal Quaternion WatchTurn = Quaternion.identity;
        /// <summary>The local player looks through this one's eyes now (knocked out, watching): their head is out of the way.</summary>
        internal bool WatchedHere => !IsOwner && Local != null && Local.Watching == this;
        internal static readonly List<PlayerController> Mates = new();

        void LateUpdate()
        {
            Callouts.ShowCalling();
            if (!IsOwner) { HoldRemoteSeat(); return; }
            if (Camera == null) return;
            if (!ReferenceEquals(UsingTerminal, null) && UsingTerminal == null) StopTerminal(); // the house went away
            bool choosing = Choosing, carried = false;
            if (UsingTerminal != null) Terminals.ShowTerminalView();
            else if (choosing) Loadout.ShowChoosingView();
            else
            {
                if (Loadout.ChoosingView) { Loadout.ChoosingView = false; Camera.transform.localPosition = Vector3.zero; Camera.transform.localRotation = Quaternion.identity; }
                Terminals.UpdateWatching();
                carried = Watching == null && Captive == CaptiveKind.Carried && Captor != null;
                if (carried) ShowCarriedView();
                else if (m_CarriedView) { m_CarriedView = false; Camera.transform.localPosition = Vector3.zero; Camera.transform.localRotation = Quaternion.identity; }
            }
            // through a teammate's eyes the body lying on the floor is seen like anyone's (dragged away, from behind it, too);
            // on the start screen the figure stands on its spot
            BodyView.ShowOwnBody(Watching != null || choosing || carried);
            if (Watching == null) PublishView(); // (watching, the camera is someone else's: the last own view stays)
        }

        bool m_CarriedView;
        static readonly RaycastHit[] s_CarryHits = new RaycastHit[8];

        /// <summary>
        /// Owner, dragged away by a robot: the view from behind and over the body and the robot that drags it (from the
        /// head it looked out of the body's inside), kept off the walls.
        /// </summary>
        void ShowCarriedView()
        {
            var robot = Captor;
            m_CarriedView = true;
            var pivot = (robot.transform.position + transform.position) * 0.5f + Vector3.up * 0.9f;
            var back = Vector3.ProjectOnPlane(-robot.transform.forward, Vector3.up).normalized;
            var want = pivot + back * 2.8f + Vector3.up * 1.4f;
            var dir = want - pivot;
            float dist = dir.magnitude;
            dir /= Mathf.Max(dist, 1e-4f);
            int n = Physics.RaycastNonAlloc(pivot, dir, s_CarryHits, dist, Enemies.Perception.SightMask, QueryTriggerInteraction.Ignore);
            float free = dist;
            for (int i = 0; i < n; i++)
            {
                var h = s_CarryHits[i];
                if (h.collider.transform.IsChildOf(transform) || h.collider.transform.IsChildOf(robot.transform)) continue;
                free = Mathf.Min(free, Mathf.Max(0.3f, h.distance - 0.2f));
            }
            var at = pivot + dir * free;
            Camera.transform.SetPositionAndRotation(at, Quaternion.LookRotation(pivot - at, Vector3.up));
        }

        /// <summary>
        /// Someone else in a seat of the car on its drive (moved by the clock here, Level.DrivePath): on their seat here, facing
        /// the road — their own peer's position comes late over the network and would trail behind the car.
        /// </summary>
        void HoldRemoteSeat()
        {
            var car = Vehicles.Car.Active;
            if (SeatIndex < 0 || car == null || !car.Scripted || SeatIndex >= car.Seats.Length || car.Seats[SeatIndex] == null) return;
            transform.SetPositionAndRotation(car.Seats[SeatIndex].position - Vector3.up * SeatDrop, car.transform.rotation);
            // …and the body on its seat again now that the player is: it was put there in Update, off where the network's
            // transform had the player (behind the car) or the frame before — a frame's drive off the seat; while the next
            // house is built under the drive the frames are long, and the teammate shook about the car by metres
            BodyView.FollowRig();
        }

        // ------------------------------------------------------------------ server

        public void HitServer(Vector3 source, DownCause cause = DownCause.Servant)
        {
            if (!IsServer || Invulnerable) return;
            bool wasDown = Downed;
            if (!m_Health.TryHit(Time.time)) return;
            DownedBy = cause;
            HeldSince = Time.time;
            PublishHealth();
            if (Downed && !wasDown) GameManager.Instance?.NoteServer(this, StatKind.Downs);
            var away = transform.position - source;
            away.y = 0;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            Link.SendHitFeedback(away);
        }

        public void ReviveServer() => FreeServer();

        /// <summary>
        /// Server: the invulnerability cheat brings the player back at once — on their feet with full health (a gold heart
        /// kept), out of a robot's arms, a place, a net or a stun; a robot carrying them lets go (it sees them free).
        /// </summary>
        public void RestoreServer()
        {
            int had = m_Health.Hp;
            m_Health = HealthState.Full(Time.time, m_HealthSettings);
            if (had > HealthState.MaxHp) m_Health.Heal(had);
            Captivity.ClearCaptivityServer();
            Ailments.ClearAilmentsServer();
            PublishHealth();
        }

        /// <summary>Lying with nobody holding them (a carrier may lift them).</summary>
        public bool CanBeCarried => IsSpawned && KnockedOut && Captive == CaptiveKind.None && !InHatch;

        public void ResetForLevelServer()
        {
            m_Health = HealthState.Full(Time.time, m_HealthSettings);
            Captivity.ClearCaptivityServer();
            Ailments.ClearAilmentsServer();
            InHatch = false;
            PublishHealth();
        }

        void PublishHealth()
        {
            if (m_Health.Downed && !Downed) m_DownedSince = Time.time;
            Hp = m_Health.Hp;
            Downed = m_Health.Downed;
        }

        /// <summary>Server: the seed of the last house this player's peer has built (the car's arrival waits for every peer).</summary>
        public int BuiltSeed { get; private set; }

        /// <summary>Owner: this peer has built the house of this seed.</summary>
        public void ReportBuilt(int seed) => Link.SendBuilt(seed);

        /// <summary>Server: a peer has built a house.</summary>
        public void OnBuiltReport(int seed) => BuiltSeed = seed;

        /// <summary>Server: the owner wants to get up (lying with HP left).</summary>
        public void OnGetUpRequest()
        {
            if (m_Health.GetUp(Time.time)) PublishHealth();
        }

        // ------------------------------------------------------------------ messages (delivered by the network twin)

        /// <summary>This peer's own player was hit (the direction away from the source): the HUD flashes it.</summary>
        public static event System.Action<Vector3> LocalHit;

        /// <summary>Owner: the server says we were hit.</summary>
        public void OnHitFeedback(Vector3 awayFromSource)
        {
            Audio.Sfx.Ui(Audio.Sfx.Bank?.Hurt, 1f, Audio.Sfx.Group.Robots);
            Motor.AddImpulse(awayFromSource * 6f + Vector3.up * 2.5f);
            Motor.AddTrauma(0.7f);
            LocalHit?.Invoke(awayFromSource);
        }

        /// <summary>Last noise this player made (owner side, for the HUD meter).</summary>
        /// <summary>This player's own voice was sent with this noise radius: the HUD's speaker shows it like a step (the server makes the robots' noise, VoiceHub).</summary>
        public void HearOwnVoice(float radius)
        {
            if (radius <= 0f) return;
            if (Time.time - LastNoiseTime > 0.3f || radius >= LastNoiseRadius) LastNoiseRadius = radius;
            LastNoiseTime = Time.time;
        }

        public float LastNoiseRadius { get; private set; }
        public float LastNoiseTime { get; private set; } = -10f;

        internal void EmitNoise(float radius)
        {
            LastNoiseRadius = radius;
            LastNoiseTime = Time.time;
            Link.SendNoise(transform.position, radius);
        }

        /// <summary>Server: the owner made a noise.</summary>
        public void OnNoiseRequest(Vector3 position, float radius)
        {
            if (Downed || Invisible) return; // the invisibility cheat: robots ignore this player completely
            NoiseSystem.EmitServer(position, Mathf.Min(radius, 20f), ClientId);
            if (radius >= 6f) GameManager.Instance?.NoteServer(this, StatKind.Noise); // (a loud one: a run, a landing, not every step)
        }

        /// <summary>Server: out at once, whatever the health (a sedative).</summary>
        public void KnockOutServer(DownCause cause)
        {
            if (!IsServer || Downed || Invulnerable) return;
            m_Health.Knockout(Time.time);
            DownedBy = cause;
            HeldSince = Time.time;
            PublishHealth();
            GameManager.Instance?.NoteServer(this, StatKind.Downs);
        }

        /// <summary>Server: the owner passed out from the gas.</summary>
        public void OnGasKnockoutRequest()
        {
            if (Downed || Invulnerable) return;
            m_Health.Knockout(Time.time);
            DownedBy = DownCause.Self;
            HeldSince = Time.time;
            PublishHealth();
        }

        /// <summary>Server: the owner finished holding E over a downed teammate.</summary>
        public void OnReviveRequest(PlayerController other)
        {
            if (Downed || other == null || !other.CanBeFreed) return; // (not off a robot's back: stop the robot first)
            if ((other.transform.position - transform.position).magnitude > Interaction.ReviveDistance + 1f) return;
            other.FreeServer();
            GameManager.Instance?.NoteServer(this, StatKind.Revives);
        }

        /// <summary>Server: the owner finished holding E at a robot / device.</summary>
        public void OnHackRequest(IHackable target)
        {
            if (Downed || target == null || !target.CanBeHackedFrom(transform.position, HackReach + 0.5f) || !target.ReachableFrom(Hands)) return;
            // a worker with something in its bed: the thing is simply taken (no hack, no keyboard); it drives on
            if (target is Enemies.RobotController { GivesCargo: true } worker) { worker.TakeCargoServer(this); return; }
            // every robot and sensor needs the keyboard in the hand (terminals hack for anyone); without it, a robot that
            // carries something is only searched: it drops it
            if (target is Enemies.Detector && !CanHackByHand)
            {
                if (target is Enemies.RobotController robot && robot.Cargo >= 0) robot.SearchServer();
                return;
            }
            if (target is Enemies.Detector d && GameManager.Instance != null) { GameManager.Instance.TeamHackServer(d); GameManager.Instance.NoteHackServer(this); }
            else target.HackServer(Interaction.HackDuration);
        }

        /// <summary>Server-owned: stunned until this server time.</summary>
        public double StunnedUntil { get; internal set; }

        /// <summary>Server-owned: the muddle and when it wears off (server time).</summary>
        public Muddle Muddled { get; internal set; }

        public double MuddledUntil { get; internal set; }

        /// <summary>The muddle in effect now.</summary>
        public Muddle ActiveMuddle => Session.ServerTime < MuddledUntil ? Muddled : Muddle.None;

        /// <summary>Owner: 0..1 of tearing out of the net.</summary>
        public float StruggleShare => Ailments.AilmentTuning.NetHoldTime > 0f ? Mathf.Clamp01(Ailments.Struggle / Ailments.AilmentTuning.NetHoldTime) : 0f;

        /// <summary>Server-owned: caught in a net — no walking until torn out of it.</summary>
        public bool Netted { get; internal set; }

        public bool Stunned => Session.ServerTime < StunnedUntil;

        /// <summary>Owner: standing in the cleaner's goo / in smoke right now.</summary>
        public bool InGoo { get; internal set; }

        public bool InSmoke { get; internal set; }

        /// <summary>Owner: holding E in the net this frame - the body struggles (<see cref="BodyPose.Struggle"/>, seen by all).</summary>
        public bool Tearing { get; internal set; }

        /// <summary>Client: the server's ailments of this player.</summary>
        public void ApplyAilments(bool netted, double stunnedUntil, Muddle muddle, double muddledUntil)
        {
            Netted = netted;
            StunnedUntil = stunnedUntil;
            Muddled = muddle;
            MuddledUntil = muddledUntil;
        }

        /// <summary>Server: a net lands on the player.</summary>
        public void NetServer()
        {
            if (!IsServer || Downed || Invulnerable) return;
            Netted = true;
            Ailments.NettedAt = Time.time;
        }

        /// <summary>Server: the owner tore out of the net.</summary>
        public void OnStruggleRequest() => Netted = false;

        /// <summary>Server: stunned for so many seconds (a banshee's shriek).</summary>
        public void StunServer(float seconds)
        {
            if (!IsServer || Downed || Invulnerable) return;
            StunnedUntil = System.Math.Max(StunnedUntil, Session.ServerTime + seconds);
        }

        /// <summary>Server: a muddled head for a while (which one — by the seeded number).</summary>
        public void MuddleServer(int seed)
        {
            if (!IsServer) return;
            Muddled = AilmentRules.Pick(seed);
            MuddledUntil = Session.ServerTime + Ailments.AilmentTuning.MuddleTime;
        }

        /// <summary>How deep the model sits while hiding: only the head looks out of the hatch.</summary>
        public const float HatchDepth = 1.5f;

        /// <summary>
        /// The layer of the owner's own body (TagManager "OwnBody"): the owner's flashlight leaves it out (its culling mask,
        /// set in the prefab), so the beam from his head throws no shadows of his own legs, hair and sleeves before him.
        /// </summary>
        public const int OwnBodyLayer = 11;

        /// <summary>
        /// The person this player made in the character editor (main menu): the owner's from the profile
        /// (<see cref="HumanLookPrefs"/>), everyone else's from the wire (<see cref="ApplyLook"/>). Purely visual.
        /// </summary>
        public HumanLook Look
        {
            get => BodyView.CurrentLook;
            internal set { BodyView.CurrentLook = value; LookSaved = HumanLookRules.Save(value); }
        }

        /// <summary><see cref="Look"/> in its wire form (<see cref="HumanLookRules.Save"/>).</summary>
        public string LookSaved { get; private set; } = HumanLookRules.Save(default);

        /// <summary>Every peer but the owner: the owner's person from the wire.</summary>
        public void ApplyLook(string saved)
        {
            var look = HumanLookRules.Load(saved);
            if (look.Equals(Look)) return;
            Look = look;
            BodyView.DressOutfit(); // (another template person: UpdateRig swaps the rig and dresses the new one)
            if (BodyView.Rig != null) BodyView.Rig.ApplyLook(BodyView.ShownLook);
        }

        /// <summary>
        /// Owner, the start screen: come as the previous / next of the saved characters (<see cref="HumanRoster"/>; the choice is
        /// saved — the next game starts with it). The figure changes at once; the wire takes the new look. False: fewer than two.
        /// </summary>
        public bool StepOwnCharacter(int by)
        {
            if (!IsOwner) return false;
            var roster = HumanLookPrefs.LoadRoster();
            if (roster.Count < 2) return false;
            roster.Step(by);
            HumanLookPrefs.Save(roster);
            Look = roster.CurrentLook;
            BodyView.DressOutfit();
            if (BodyView.Rig != null) BodyView.Rig.ApplyLook(BodyView.ShownLook);
            return true;
        }

        /// <summary>What other players see of this one: the style's rigged human if it has one, otherwise the model.</summary>
        public Transform Visual => BodyView.Rig != null ? BodyView.Rig.transform : Model;

        /// <summary>
        /// What the body is busy with (the owner decides and replicates it; <see cref="HumanRig"/> plays a take for it): on a
        /// ladder, at a terminal or a dial, the hands at work — a hold's progress growing (hacking, a lock, a grille,
        /// reviving a teammate, anything held with E).
        /// </summary>
        public BodyPose Pose { get; internal set; }

        /// <summary>
        /// How high the body's feet are over its ladder's rung zero, metres (HumanRig.ClimbFeet; with no rigged body — the
        /// climb summed since it took the ladder): the feet and hands on the rungs sound by it (AudioDirector,
        /// <see cref="ClimbRules.Contacts"/>).
        /// </summary>
        public float ClimbFeet => BodyView.Rig != null ? BodyView.Rig.ClimbFeet : BodyView.ClimbFeetAt;

        /// <summary>The person's size (the rigged body's scale; 1 without one): how far its limbs reach on a ladder.</summary>
        public float BodySize => BodyView.Rig != null ? BodyView.Rig.transform.lossyScale.y : 1f;

        /// <summary>Owner: ping where the crosshair points, or mark the robot in it (falls back to a ping). Also a test hook.</summary>
        public void Callout(bool mark)
        {
            if (Camera == null) return;
            var eye = Camera.transform.position;
            var forward = Camera.transform.forward;
            if (UsingTerminal != null && Camera.transform.parent != null)
            {
                // at a terminal the camera is at its monitors: a callout still comes from the player's own eyes
                eye = Camera.transform.parent.position;
                forward = Camera.transform.parent.forward;
            }
            var view = (position: eye, forward: forward);
            if (mark)
            {
                var target = MarkTarget(view.position, view.forward, Callouts.Team.MarkRange, UsingTerminal != null ? TerminalView : null);
                if (target != null)
                {
                    Link.SendMark(target);
                    return;
                }
                // not a robot: a thing (loot, a crate, a panel…) — marked for the team in yellow-green
                if (MarkedThings.Target(view.position, view.forward, Callouts.Team.MarkRange, out var point) != null)
                {
                    Link.SendMarkThing(point);
                    return;
                }
            }
            if (!Physics.Raycast(view.position, view.forward, out var hit, Callouts.Team.PingRange, Perception.SightMask, QueryTriggerInteraction.Ignore)) return;
            var spot = hit.point + hit.normal * 0.05f;
            Link.SendPing(spot);
        }

        /// <summary>
        /// The robot / device the player aims at: the crosshair ray hits its body, or it is within a few degrees of the
        /// view and in plain sight (small devices are hard to hit exactly).
        /// </summary>
        public static Detector MarkTarget(Vector3 eye, Vector3 forward, float range, Detector except = null)
        {
            if (Physics.Raycast(eye, forward, out var direct, range, Perception.SightMask, QueryTriggerInteraction.Ignore))
            {
                var hit = direct.collider.GetComponentInParent<Detector>();
                if (hit != null && !hit.IsHacked && hit != except) return hit;
            }
            Detector best = null;
            float bestAngle = 5f;
            foreach (var d in Detector.All)
            {
                var to = d.Position - eye;
                float dist = to.magnitude;
                if (dist > range || dist < 0.01f || d.IsHacked || d == except) continue;
                float angle = Vector3.Angle(forward, to);
                if (angle >= bestAngle) continue;
                if (Physics.Raycast(eye, to / dist, out var block, dist - 0.6f, Perception.SightMask, QueryTriggerInteraction.Ignore)
                    && block.collider.GetComponentInParent<Detector>() != d) continue;
                best = d;
                bestAngle = angle;
            }
            return best;
        }

        /// <summary>Server: the owner hides in the hatch or climbs out of it.</summary>
        public void OnHatchRequest(bool hide)
        {
            var gm = GameManager.Instance;
            if (!hide) { InHatch = false; return; }
            if (Downed || gm == null || gm.Phase != RunPhase.Playing) return;
            int hatch = Hatch.IndexNear(transform.position);
            if (hatch < 0) return;
            InHatch = true;
            HatchIndex = hatch;
        }

        /// <summary>Server: the team left the house (or a new one starts).</summary>
        public void LeaveHatchServer() => InHatch = false;

        /// <summary>Server: a house starts with the team sitting in its entry hatch.</summary>
        public void EnterHatchServer(int hatch)
        {
            InHatch = true;
            HatchIndex = hatch;
        }

        /// <summary>Owner: the stand whose sheet is open (null: none). The cursor is free, the player stands.</summary>
        public CampStand AtCamp { get; internal set; }

        /// <summary>Owner: the sheet's own close button, or the stand is gone.</summary>
        public void CloseCamp()
        {
            AtCamp = null;
            CampStands.CampOpenedNow = false;
        }

        /// <summary>The pick of <paramref name="building"/>'s kind this player has (a class at the HR tent, a start item at the storehouse).</summary>
        public int PickOf(CampBuilding building) => building == CampBuilding.Hr ? LoadoutClass : building == CampBuilding.Storehouse ? LoadoutItem : MetaRules.NoPick;

        /// <summary>Owner: pick <paramref name="pick"/> at the open stand (<see cref="MetaRules.NoPick"/>, or the one picked again: take nothing).</summary>
        public void RequestCampPick(CampBuilding building, int pick)
        {
            if (pick == PickOf(building)) pick = MetaRules.NoPick;
            int cls = building == CampBuilding.Hr ? pick : LoadoutClass;
            int item = building == CampBuilding.Storehouse ? pick : LoadoutItem;
            Link.SendLoadout((byte)MetaRules.PackPick(cls), (byte)MetaRules.PackPick(item), false);
        }

        /// <summary>Server-owned: where the knocked-out player is held (none: lying where they fell, or up and about).</summary>
        public CaptiveKind Captive { get; internal set; }

        /// <summary>Server-owned: the robot carrying them (<see cref="Detector.NetId"/>; 0 none).</summary>
        public ulong CaptorId { get; internal set; }

        /// <summary>Server-owned: where the body is kept while held in a place.</summary>
        public Vector3 CaptiveSpot { get; private set; }

        /// <summary>Server: who put them down last (<see cref="CaptiveRules.Carried"/>: the servants carry theirs away).</summary>
        public DownCause DownedBy { get; internal set; }

        /// <summary>Server: when they fell or were locked up (Time.time): a lone player's way back counts from it.</summary>
        public float HeldSince { get; private set; }

        /// <summary>Server: a carrier is on its way to this body (one at a time).</summary>
        public RobotController Fetcher { get; set; }

        [Header("Held")]
        [Tooltip("The spider's cocoon round the player (shown while held in one).")]
        public GameObject CocoonView;

        [Tooltip("The drone's net over the player (shown while netted).")]
        public GameObject NetView;

        /// <summary>A teammate can bring this player round with E right now.</summary>
        public bool CanBeFreed => Downed && CaptiveRules.CanFree(Captive);

        /// <summary>Seconds of E it takes to bring <paramref name="other"/> round.</summary>
        public float FreeTimeOf(PlayerController other) =>
            CaptiveRules.FreeTime(other != null ? other.Captive : CaptiveKind.None, Interaction.ReviveTime, Captivity.CaptiveTuning);

        /// <summary>Client: where the server holds this player.</summary>
        public void ApplyCaptivity(CaptiveKind kind, ulong captor, Vector3 spot)
        {
            Captive = kind;
            CaptorId = captor;
            CaptiveSpot = spot;
        }

        /// <summary>The robot carrying this player on this peer, or null.</summary>
        public Detector Captor
        {
            get
            {
                if (Captive != CaptiveKind.Carried) return null;
                foreach (var d in Detector.All) if (d != null && d.NetId == CaptorId) return d;
                return null;
            }
        }

        /// <summary>The robot dragging this player on this peer, or null.</summary>
        public RobotController Dragger => Captor as RobotController;

        /// <summary>Where the dragged body's player is kept before its rig knows better: on the floor behind the robot.</summary>
        public static Vector3 DragPoint(Detector robot) => robot.transform.position - robot.transform.forward * (DragRules.Behind + 0.2f);

        /// <summary>Server: a robot takes the lying player by the ankle to drag away. False if they are not there to be lifted.</summary>
        public bool PickUpServer(Detector captor)
        {
            if (!IsServer || captor == null || !KnockedOut || Captive != CaptiveKind.None) return false;
            Captive = CaptiveKind.Carried;
            CaptorId = captor.NetId;
            Fetcher = null;
            return true;
        }

        /// <summary>Server: the robot carrying them was stopped (hacked, stunned) — they lie where it dropped them.</summary>
        public void DropServer()
        {
            if (!IsServer || Captive != CaptiveKind.Carried) return;
            Captive = CaptiveKind.None;
            CaptorId = 0;
            HeldSince = Time.time;
            DownedBy = DownCause.Self; // put down once: nobody comes for the body again, the team has its chance
        }

        /// <summary>Server: locked up in a place (the prison, a cocoon, the ward, a lair); the body is moved there.</summary>
        public void ImprisonServer(CaptiveKind kind, Vector3 at)
        {
            if (!IsServer || !KnockedOut || kind is CaptiveKind.None or CaptiveKind.Carried) return;
            Captive = kind;
            CaptorId = 0;
            CaptiveSpot = at;
            HeldSince = Time.time;
            Fetcher = null;
            GameManager.Instance?.RaiseDangerServer(DangerEvent.Capture);
        }

        /// <summary>Server: brought round (a teammate, or a lone player's own way back): free of whatever held them, on their feet.</summary>
        public void FreeServer()
        {
            if (!IsServer) return;
            Captive = CaptiveKind.None;
            CaptorId = 0;
            Fetcher = null;
            m_Health.Revive(Time.time);
            PublishHealth();
        }

        /// <summary>Server time the double espresso wears off (0: none), replicated: running into a robot knocks it out until then.</summary>
        public double RamUntil { get; internal set; }

        /// <summary>The double espresso works now (every peer).</summary>
        public bool Espresso => RamUntil > Session.ServerTime;

        /// <summary>This player has used a hammer in this house: they cannot again (a teammate can), every peer.</summary>
        public bool TiredArms => IsServer ? GameManager.Instance != null && GameManager.Instance.Phase == RunPhase.Playing && CraftedGear.HammeredIn == GameManager.Instance.Level.Seed : CraftedGear.TiredReplicated;

        /// <summary>The gear's flags for the wire: 1 tired arms.</summary>
        public byte GearFlags => (byte)(TiredArms ? 1 : 0);

        /// <summary>
        /// Owner: the car's workbench is open (E at it): the backpack is open as with Tab, the bench beside it. Closes on E
        /// or Tab again, the menu, a fall, or walking away from the car.
        /// </summary>
        public bool AtBench { get; internal set; }

        /// <summary>Every peer but the server: the server's word on the gear.</summary>
        public void ApplyGear(double coffeeUntil, ushort loadout, double ramUntil, byte flags)
        {
            ApplyGear(coffeeUntil, loadout);
            RamUntil = ramUntil;
            CraftedGear.TiredReplicated = (flags & 1) != 0;
        }

        /// <summary>Server: a request of a thing made at the workbench — every condition is checked again here.</summary>
        public void OnGearRequest(GearAction action, Detector target, Vector3 point)
        {
            var gm = GameManager.Instance;
            var inv = m_Inventory;
            if (gm == null || inv == null || Downed) return;
            switch (action)
            {
                case GearAction.Ram:
                    if (!Espresso || target is not RobotController || target.IsHacked) return;
                    if (!ServerReach.WithinFlat(transform.position, target.transform.position, PlayerCraftedGear.Crafted.RamReach)) return;
                    if (Mathf.Abs(target.transform.position.y - transform.position.y) > 1.5f) return;
                    gm.RamServer(this, target, PlayerCraftedGear.Crafted.RamStun);
                    break;
                case GearAction.Unscrew:
                    if (target == null || !CanUnscrew(inv)) return; // a robot or a device
                    if (!target.CanBeHackedFrom(transform.position, Interaction.HackReach + 0.5f)) return;
                    if (!target.ReachableFrom(Hands)) return;
                    if (!gm.UnscrewServer(this, target)) return;
                    inv.SetHeldColorServer(CraftedRules.UsedIn(gm.Level.Seed));
                    break;
                case GearAction.Hammer:
                    if (TiredArms || !inv.Backpack.HoldsExactly(ItemCatalog.Hammer)) return;
                    if (!ServerReach.Within(Head != null ? Head.position : transform.position + Vector3.up * 1.6f, point, PlayerCraftedGear.Crafted.HoleReach)) return;
                    if (!gm.BreakFloorServer(this, point)) return;
                    CraftedGear.HammeredIn = gm.Level.Seed;
                    break;
            }
        }

        /// <summary>The upgraded screwdriver in the hand, not yet used in this house: it can take a robot or a device apart.</summary>
        public bool CanUnscrew(PlayerInventory inv)
        {
            var gm = GameManager.Instance;
            if (inv == null || gm == null || !inv.Backpack.HoldsExactly(ItemCatalog.ProScrewdriver)) return false;
            return !CraftedRules.IsUsedIn(inv.Items[inv.Backpack.HandIndex()].Color, gm.Level.Seed);
        }

        /// <summary>The class picked at the camp's HR tent (index in <see cref="ItemCatalog.ClassTools"/>; <see cref="MetaRules.NoPick"/>: none), server-decided, replicated.</summary>
        public int LoadoutClass { get; private set; } = MetaRules.NoPick;

        /// <summary>The start item picked at the camp's food storehouse (index in <see cref="ItemCatalog.StartItems"/>; <see cref="MetaRules.NoPick"/>: none), replicated.</summary>
        public int LoadoutItem { get; private set; } = MetaRules.NoPick;

        /// <summary>
        /// Just joined the camp and picking the look on the start screen (server-decided, replicated): the figure stands on its
        /// spot before the car, nobody else waits; the car cannot leave until this player is out and sitting in it.
        /// </summary>
        public bool Choosing { get; private set; }

        /// <summary>The loadout as one number for the wire: class | item &lt;&lt; 4 | choosing &lt;&lt; 8 (no pick: 15, <see cref="MetaRules.PackPick"/>).</summary>
        public ushort LoadoutPacked => (ushort)(MetaRules.PackPick(LoadoutClass) | MetaRules.PackPick(LoadoutItem) << 4 | (Choosing ? 1 << 8 : 0));

        /// <summary>Server time the instant coffee wears off (0: none), replicated: the owner runs and works faster until then.</summary>
        public double CoffeeUntil { get; internal set; }

        /// <summary>The coffee is working now (every peer).</summary>
        public bool Caffeinated => CoffeeUntil > Session.ServerTime;

        /// <summary>Every peer but the server: the server's word on the gear.</summary>
        public void ApplyGear(double coffeeUntil, ushort loadout)
        {
            CoffeeUntil = coffeeUntil;
            LoadoutClass = MetaRules.UnpackPick(loadout);
            LoadoutItem = MetaRules.UnpackPick(loadout >> 4);
            Choosing = (loadout & 1 << 8) != 0;
        }

        /// <summary>Owner: the look is picked — into the camp (the start screen closes, the figure walks).</summary>
        public void FinishChoosing()
        {
            if (Choosing) Link.SendLoadout((byte)MetaRules.PackPick(LoadoutClass), (byte)MetaRules.PackPick(LoadoutItem), true);
        }

        /// <summary>
        /// Server: a loadout request — <paramref name="done"/>: the look is picked, into the camp; a class or a start item
        /// different from the one held: picked at its stand in the camp, if the server allows it there
        /// (<see cref="GameManager.CampPickAllowed"/>: in reach, the building's level has it open).
        /// </summary>
        public void OnLoadoutRequest(byte cls, byte item, bool done)
        {
            var gm = GameManager.Instance;
            if (done && Choosing)
            {
                Choosing = false;
                GameManager.StandUpServer(this); // up from the seat by the campfire
            }
            if (gm == null) return;
            int c = MetaRules.UnpackPick(cls), i = MetaRules.UnpackPick(item);
            if (c != LoadoutClass && gm.CampPickAllowed(this, CampBuilding.Hr, c)) LoadoutClass = c;
            if (i != LoadoutItem && gm.CampPickAllowed(this, CampBuilding.Storehouse, i)) LoadoutItem = i;
        }

        /// <summary>Server: a player new to the camp picks their look first (<see cref="GameManager"/> places them).</summary>
        public void BeginChoosingServer() => Choosing = true;

        /// <summary>Server: the picked class's tool and start item into the backpack (the tool in the hand when it is free); nothing picked — nothing.</summary>
        public void GiveLoadoutServer()
        {
            var inv = Inventory;
            if (inv == null) return;
            if (LoadoutClass >= 0 && LoadoutClass < ItemCatalog.ClassTools.Length)
            {
                byte tool = ItemCatalog.ClassTools[LoadoutClass];
                if (!inv.GiveToHandServer(tool, ItemCatalog.FreshColor(tool, 0))) inv.GiveServer(tool, ItemCatalog.FreshColor(tool, 0));
            }
            if (LoadoutItem >= 0 && LoadoutItem < ItemCatalog.StartItems.Length)
            {
                byte extra = ItemCatalog.StartItems[LoadoutItem];
                inv.GiveServer(extra, ItemCatalog.FreshColor(extra, 0));
            }
        }

        /// <summary>Server: the owner fell from too high (movement is the owner's: its word is taken).</summary>
        public void OnFallHurtRequest()
        {
            var inv = Inventory;
            if (inv != null && inv.Backpack.Carries(ItemCatalog.Boots)) return;
            GameManager.Instance?.NoteFallServer(this);
            HitServer(transform.position + Vector3.down, DownCause.Self);
        }

        /// <summary>Owner: 0..1, how fast it feels running on coffee now (the HUD's speed lines, the wider view).</summary>
        public float Rush { get; internal set; }

        /// <summary>Held-E work (hacking, unscrewing, picking, searching) runs this many times faster now: the coffee.</summary>
        public float WorkScale => Caffeinated ? PlayerLoadout.Gear.CoffeeWorkScale : 1f;

        /// <summary>The radio is in this player's hand: they hear the team from anywhere, and the radio sounds when they talk.</summary>
        public bool HoldsRadio => Inventory is { } inv && inv.Backpack.Holds(ItemCatalog.Radio);

        /// <summary>The keyboard is in this player's hand: robots can be hacked (devices need none).</summary>
        public bool HoldsKeyboard => Inventory is { } inv && inv.Backpack.Holds(ItemCatalog.Keyboard);

        /// <summary>Robots and sensors are hacked by hand only with the keyboard in it (the autopilot of the scenarios hacks as it always did).</summary>
        public bool CanHackByHand => HoldsKeyboard || DevFlags.AutoInteract;

        /// <summary>Looking at a robot or a sensor one cannot hack now for want of the keyboard (and it carries nothing to search it for).</summary>
        public bool HackNeedsKeyboard => HackTarget != null && !CanHackByHand && !Unscrewing && !(HackTarget is Enemies.RobotController && HackTarget.Cargo >= 0);

        [Tooltip("The flashlight's beam (off unless a charged flashlight in the hand is switched on).")]
        public Light Flashlight;

        [Tooltip("A faint light round the eyes, only its owner's (the style sets its strength: StyleWorld.EyeGlow).")]
        public Light EyeGlow;

        [Tooltip("The hand holding the flashlight, seen in the first-person view while a flashlight is in the hand slot (owner only).")]
        public GameObject ViewFlashlight;

        [Tooltip("The shelter map held open in front of the face while it is in the hand slot (every peer sees it: a thing in the world, not UI).")]
        public GameObject HeldMap;

        [Tooltip("Anything else in the hand slot (not the flashlight, not the map: they have their own), shown low in front of the view; every peer sees it. Its parent is the anchor that is shown and hidden.")]
        public MeshFilter HeldThing;

        [Tooltip("The right hand closed round what it holds, in the first-person view (owner only; a child of the held thing's anchor, its fist at the anchor).")]
        public GameObject HeldHand;

        [Tooltip("How the hand holds each thing (Data/HeldGrips, baked by Stealth → Bake Held Grips); none or no grip of a thing: the old fist at the anchor.")]
        public HeldGrips Grips;

        [Tooltip("The items' meshes, colours and models (Data/ItemVisuals).")]
        public Items.ItemVisuals Visuals;

        /// <summary>The flashlight in the hand shines (server-decided, replicated).</summary>
        public bool FlashlightOn { get; internal set; }

        /// <summary>Owner: the tablet is raised to the eyes (the hand key toggles it while the tablet is held).</summary>
        public bool TabletOpen { get; internal set; }

        /// <summary>
        /// Owner: the tablet in the hand — where its screen face is (<paramref name="parent"/>: the held thing, whose space
        /// is the model's: X along it, +Y up; <paramref name="box"/>: the screen face's box there). False without one.
        /// </summary>
        public bool HeldScreen(out Transform parent, out Bounds box)
        {
            parent = HeldThing != null ? HeldThing.transform : null;
            box = Hand.ScreenBounds;
            return IsOwner && Hand.HasScreen && parent != null && parent.gameObject.activeInHierarchy;
        }

        /// <summary>
        /// Server: the hand key. A flashlight switches on (if it has charge) or off; a battery goes into the first flashlight
        /// in the backpack that is not full.
        /// </summary>
        public void UseHandServer()
        {
            var inv = Inventory;
            int hand = inv.Backpack.HandIndex();
            if (Downed || hand < 0) return;
            var e = inv.Items[hand];
            if (Loadout.UseConsumableServer(inv, e)) return;
            if (e.Shape == Items.ItemCatalog.Flashlight)
            {
                FlashlightOn = !FlashlightOn && e.Color > 0;
                return;
            }
            if (e.Shape == Items.ItemCatalog.Battery)
                for (int i = 0; i < inv.Items.Count; i++)
                    if (inv.Backpack.CanRecharge(i)) { inv.RechargeServer(hand, i); return; }
        }

        /// <summary>The bounds a held model is fitted by: its catalogue size (a model lies along X, centred, on the floor).</summary>
        public static Bounds ModelBounds(int shape)
        {
            var size = Items.ItemCatalog.ModelSize(shape);
            return new Bounds(new Vector3(0f, size.y / 2f, 0f), size);
        }

        /// <summary>
        /// How a thing of <paramref name="shape"/> (its mesh or model within <paramref name="b"/>) sits in the fist, in the
        /// hand's anchor (+Z ahead, the grip at the origin): a long thing points ahead along +Z with its held end in the fist
        /// (turned about that way), a compact one rests on the closed fingers (<see cref="Items.ItemCatalog.HeldPoseOf"/>).
        /// The first-person hand and another player's rigged hand (HumanRig.PlaceHeld) hold it the same way.
        /// </summary>
        public static void HeldLocal(int shape, Bounds b, out Vector3 position, out Quaternion rotation, out float scale)
        {
            var pose = Items.ItemCatalog.HeldPoseOf(shape);
            float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            scale = longest > 1e-3f ? pose.Length / longest : 1f;
            if (pose.Compact)
            {
                // on the fingers: rolled (stood up), turned, then tilted (−: its far edge up, towards the eyes)
                rotation = Quaternion.Euler(pose.Pitch, 0f, 0f) * Quaternion.Euler(0f, pose.Yaw, 0f) * Quaternion.Euler(0f, 0f, pose.Roll);
                var e = b.extents * scale; // its half height as it now stands, resting on the fist
                float halfUp = Mathf.Abs((rotation * Vector3.right).y) * e.x + Mathf.Abs((rotation * Vector3.up).y) * e.y + Mathf.Abs((rotation * Vector3.forward).y) * e.z;
                position = new Vector3(0f, PlayerHand.FistTop + halfUp, 0f) - rotation * (b.center * scale);
            }
            else
            {
                // model X (its length) onto +Z: yaw −90 when +X is ahead, +90 when −X is; rolled about it, tipped up by the pitch
                rotation = Quaternion.Euler(-pose.Pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, pose.Roll)
                           * Quaternion.Euler(0f, pose.Forward > 0f ? -90f : 90f, 0f);
                var grip = new Vector3(b.center.x - pose.Forward * b.size.x * (0.5f - pose.Grip), b.center.y, b.center.z); // model space
                position = -(rotation * (grip * scale));
            }
        }

        /// <summary>Peers: the owner's identity arrived; the server gives a player who came back their things.</summary>
        public void ApplyIdentity(string identity)
        {
            if (string.IsNullOrEmpty(identity) || identity == Identity) return;
            Identity = identity;
            if (IsServer) GameManager.Instance?.PlayerJoinedServer(this);
        }

        /// <summary>Server: tell the owner where to stand (a reconnect).</summary>
        public void PlaceServer(Vector3 position, float yaw)
        {
            Link.PlaceOwner(position, yaw);
        }

        /// <summary>
        /// Owner: whether this player already stands where the current location put them (the sewer's spawn, the house's
        /// hatch, or the server's spot after a reconnect). Until then the screen stays black (<see cref="UI.LoadingRules"/>).
        /// </summary>
        public bool PlacedHere
        {
            get
            {
                if (Placement.ServerPlace != null) return false;
                var sewer = SewerLocation.Active;
                if (sewer != null && !sewer.UnderHouse) return Placement.PlacedSewer == sewer; // (a house's own sewer: the house is where we are put)
                var layout = ActiveLevel.Layout;
                return layout != null && (PlacedSeed == layout.Seed || layout.PlayerSpawns.Count == 0);
            }
        }

        /// <summary>Owner: the server's spot wins over the usual spawn, once the house or the sewer is built here.</summary>
        public void PlaceFromServer(Vector3 position, float yaw)
        {
            Placement.ServerPlace = position;
            Placement.ServerPlaceYaw = yaw;
        }

        /// <summary>Owner: "I'm stuck" — move to the nearest spot where you stand free (a cooldown keeps it from being an escape).</summary>
        public void RequestUnstuck()
        {
            if (!IsOwner || !IsSpawned) return;
            var gm = GameManager.Instance;
            if (Downed || InHatch) return;
            float wait = Placement.UnstuckAt + Interaction.UnstuckCooldown - Time.time;
            if (wait > 0f)
            {
                gm?.ShowBanner(Loc.F("unstuck.wait", Mathf.CeilToInt(wait)));
                return;
            }
            var fallback = new List<Vector3>();
            var sewer = SewerLocation.Active;
            if (sewer != null && (!sewer.UnderHouse || transform.position.y < LevelLayout.Underground)) // (up in the house: its own spots)
                foreach (var s in sewer.Spawns) fallback.Add(s.position);
            else if (ActiveLevel.Layout is { } layout)
            {
                int floor = LevelLayout.FloorOf(transform.position.y);
                foreach (var p in layout.PatrolPoints)
                    if (LevelLayout.FloorOf(p.y) == floor) fallback.Add(p);
                fallback.AddRange(layout.PlayerSpawns);
            }
            if (!Unstuck.FindSpot(transform.position, Controller.radius, Controller.height, fallback, transform, out var spot))
            {
                gm?.ShowBanner(Loc.T("unstuck.none"));
                return;
            }
            Placement.UnstuckAt = Time.time;
            SafeCracking.LeaveAllModes();
            TeleportOwner(spot, transform.rotation);
            Debug.Log($"[Player] Unstuck: moved to {spot}");
        }

        /// <summary>On the ladder between the basement and the lobby right now (<see cref="ShaftLadder"/>).</summary>
        public bool Climbing { get; internal set; }

        public void TeleportOwner(Vector3 position, Quaternion rotation)
        {
            Controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            Controller.enabled = true;
            Stealth.Level.PassableForPlayers.Refresh(Controller); // (a body switched off and on has lost what it went through)
            if (Motor != null) Motor.ResetMotion();
            Link.Teleport(position, rotation);
            // A teleport is not running: motion and seismic sensors must not feel it (host side; remote jumps are filtered by speed).
            m_ServerLastPos = position;
            ServerSpeed = 0f;
            ServerVelocity = Vector3.zero;
        }

        /// <summary>Owner: the dial being turned (null when not cracking a safe).</summary>
        public Items.SafeLock Cracking { get; internal set; }

        public Items.SafeBox CrackingSafe { get; internal set; }

        /// <summary>The vault's lock panel whose dial is being turned (the dial lock is the safe's minigame), or null.</summary>
        public VaultConsole CrackingConsole { get; internal set; }

        /// <summary>Owner: a closed safe in reach (press E to start), null if none.</summary>
        public Items.SafeBox SafeTarget { get; internal set; }

        /// <summary>Owner: the last try on the dial and when (for the minigame's feedback).</summary>
        public Items.SafeLock.Result LastTry { get; internal set; }

        public float LastTryTime { get; private set; } = -10f;

        /// <summary>Test hook: start cracking this safe as if E was pressed next to it.</summary>
        public void StartCrackForTest(Items.SafeBox safe)
        {
            if (safe == null) { SafeCracking.StopCracking(); return; }
            Cracking = SafeCracking.DialOf(safe);
            CrackingSafe = safe;
            SafeCracking.CrackStartFrame = Time.frameCount;
        }

        /// <summary>The safe whose dial this player turns (its index in the house's props, -1: none) — every peer (the owner's, replicated).</summary>
        public int DialSafe { get; internal set; } = -1;

        /// <summary>Where that dial stands, a share of a whole turn (0..1) — every peer.</summary>
        public float DialTurn { get; internal set; }

        /// <summary>How many numbers of its code the player at the dial has found — every peer (the safe's digit lamps).</summary>
        public int DialFound { get; internal set; }

        /// <summary>All three as one number for the wire: the safe + 1 in the high half (0: none), the numbers found in the next
        /// 2 bits, the turn in 1/16383 in the low 14.</summary>
        public int DialPacked => DialSafe < 0 ? 0 : ((DialSafe + 1) << 16) | (Mathf.Clamp(DialFound, 0, 3) << 14) | (Mathf.RoundToInt(Mathf.Repeat(DialTurn, 1f) * 16383f) & 0x3FFF);

        /// <summary>Other peers: the owner's dial (<see cref="DialPacked"/>).</summary>
        public void ApplyDial(int packed)
        {
            DialSafe = (packed >> 16) - 1;
            DialFound = (packed >> 14) & 3;
            DialTurn = (packed & 0x3FFF) / 16383f;
        }

        /// <summary>Owner: try the number under the pointer (LMB; also a test hook).</summary>
        public void TryDial()
        {
            var safe = CrackingSafe;
            var host = safe != null ? safe.transform : CrackingConsole != null ? CrackingConsole.transform : null;
            if (Cracking == null || host == null) return;
            LastTry = Cracking.Try();
            LastTryTime = Time.time;
            switch (LastTry)
            {
                case Items.SafeLock.Result.Wrong:
                    // A loud clank: robots with ears may come.
                    Audio.Sfx.At(Audio.Sfx.Bank?.Clank, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    EmitNoise(Tuning.Items.Safes.WrongNoise);
                    if (CrackingConsole != null) VaultPanels.PanelEventNow(VaultConsoleRules.Wrong);
                    break;
                case Items.SafeLock.Result.Digit:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Latch, host.position + Vector3.up, 0.9f, Audio.Sfx.Group.Items);
                    if (CrackingConsole != null) VaultPanels.PanelEventNow(VaultConsoleRules.Found);
                    break;
                case Items.SafeLock.Result.Opened:
                    Audio.Sfx.At(Audio.Sfx.Bank?.Unlock, host.position + Vector3.up, 1f, Audio.Sfx.Group.Items);
                    if (safe != null)
                    {
                        Link.SendUse(UseKind.Safe, safe.Index);
                    }
                    else VaultPanels.SolveConsole(CrackingConsole);
                    SafeCracking.StopCracking();
                    break;
            }
        }

        /// <summary>Owner: the terminal being used (null = none) and, at the hacking terminal, the robot picked on its list.</summary>
        public SecurityTerminal UsingTerminal { get; private set; }

        /// <summary>Server: the terminal this player sits at (-1 none): cameras do not notice them.</summary>
        public int AtTerminal { get; private set; } = -1;

        public void TerminalServer(int terminal, Detector steered, float yaw)
        {
            AtTerminal = terminal;
            var camera = terminal >= 0 ? steered as SecurityCamera : null;
            if (Terminals.Steered != null && Terminals.Steered != camera) Terminals.Steered.ReleaseServer(this);
            Terminals.Steered = camera;
            if (camera != null) camera.SteerServer(this, yaw);
        }

        public Detector TerminalView { get; internal set; }

        /// <summary>Owner at the hacking terminal: its list and which one is picked.</summary>
        public IReadOnlyList<Detector> TerminalTargets => Terminals.TerminalList;

        public int TerminalIndex => Terminals.TerminalAt;

        public int TerminalViewNumber => Terminals.TerminalAt + 1;

        public int TerminalViewCount => Terminals.TerminalList.Count;

        /// <summary>Owner: a terminal in reach (press E to use it), null if none.</summary>
        public SecurityTerminal TerminalTarget { get; internal set; }

        /// <summary>0..1 of holding E at a hacking terminal.</summary>
        public float TerminalHackShare => Terminals.TerminalHold / Mathf.Max(0.05f, Interaction.TerminalHackTime);

        /// <summary>Owner: Esc pressed while at a terminal, a safe's dial or a vault console — it leaves that (true), the pause menu stays shut.</summary>
        public bool LeaveModeOnEscape()
        {
            if (UsingTerminal == null && Cracking == null && AtConsole == null) return false;
            SafeCracking.LeaveAllModes();
            return true;
        }

        /// <summary>Owner: sit down at a terminal (also a test hook: <paramref name="waitRelease"/> false = E already counts).</summary>
        public void StartTerminal(SecurityTerminal terminal, bool waitRelease = true)
        {
            UsingTerminal = terminal;
            Terminals.SendTerminalState(terminal.Index, true);
            TerminalView = null;
            Terminals.TerminalAt = 0;
            Terminals.TerminalHold = 0f;
            Terminals.TerminalWaitRelease = waitRelease; // the E that sat us down is not a hack
            Terminals.TerminalPress = waitRelease ? -1f : 0f; // …nor a tap to leave
            Terminals.TerminalLook = 0f;
        }

        /// <summary>Test hook: the next robot on the hacking terminal's list (as if D was pressed).</summary>
        public void NextTerminalViewForTest() => Terminals.TerminalAt++;

        /// <summary>Owner: stand up from the terminal; the camera is ours again.</summary>
        public void StopTerminal()
        {
            if (ReferenceEquals(UsingTerminal, null)) return;
            UsingTerminal = null;
            TerminalView = null;
            Terminals.SendTerminalState(-1, true);
            Terminals.TerminalHold = 0f;
            if (Camera == null) return;
            Camera.transform.localPosition = Vector3.zero;
            Camera.transform.localRotation = Quaternion.identity;
        }

        public void OnPingRequest(Vector3 position)
        {
            var gm = GameManager.Instance;
            if (gm == null || (AtTerminal < 0 && !Terminals.WithinCallRange(position, Callouts.Team.PingRange + 5f))) return;
            // knocked out, calling at their own body: a call for help (the team sees them through walls)
            bool help = KnockedOut && (position - transform.position).magnitude < 1.5f;
            gm.CalloutServer(ClientId, help ? PingKind.Help : PingKind.Here, position, null);
        }

        /// <summary>Server: the owner marked a thing (every peer finds it at this point and lights it through walls).</summary>
        public void OnMarkThingRequest(Vector3 point)
        {
            var gm = GameManager.Instance;
            if (gm == null || (AtTerminal < 0 && !Terminals.WithinCallRange(point, Callouts.Team.MarkRange + 5f))) return;
            gm.CalloutServer(ClientId, PingKind.Thing, point, null);
        }

        /// <summary>Server: the owner marked a robot / device.</summary>
        public void OnMarkRequest(Detector target)
        {
            var gm = GameManager.Instance;
            if (gm == null || target == null || target.IsHacked) return;
            // at a terminal the player looks through the house's cameras: the mark comes from there, not from their eyes
            if (AtTerminal < 0 && !Terminals.WithinCallRange(target.Position, Callouts.Team.MarkRange + 5f)) return;
            gm.CalloutServer(ClientId, PingKind.Enemy, target.Position, target);
        }

        /// <summary>
        /// Where the player looks: E works on what is under the crosshair, not on whatever is nearest (null for the
        /// autopilot that holds E, <see cref="DevFlags.AutoInteract"/>: it uses whatever is in reach).
        /// </summary>
        public Aim? View => DevFlags.AutoInteract ? null
            : Camera != null ? new Aim(Camera.transform.position, Camera.transform.forward) : new Aim(Hands, transform.forward);

        /// <summary>Where the player reaches from (chest height): hacking and cracking need a clear line from here.</summary>
        public Vector3 Hands => transform.position + Vector3.up * (Height * 0.7f);

        /// <summary>
        /// Owner: the car upgrade bench's screen is open (E at the garage's bench): the cursor is free, the player stands.
        /// Closes on E or Tab again, the menu, a fall, or walking away from the bench.
        /// </summary>
        public bool AtUpgrades { get; internal set; }

        /// <summary>Owner: the screen's own close button, or the bench is gone.</summary>
        public void CloseUpgrades()
        {
            AtUpgrades = false;
            UpgradeBench.UpgradesOpenedNow = false;
        }

        /// <summary>The seat of the car this player sits on (0 the driver's … 3), −1 = on foot (from the car's replicated seats).</summary>
        public int SeatIndex => Vehicles.Car.Active != null ? Vehicles.Car.Active.SeatOf(ClientId) : -1;

        public bool Driving => SeatIndex == 0;

        /// <summary>Feet this far under the seat's cushion: a sitting player's eyes are ~0.8 m above it.</summary>
        public const float SeatDrop = 0.72f;

        /// <summary>Something in reach to use with E (a crate, the med table, a seat of the car…), or null.</summary>
        public Interactable UseTarget { get; internal set; }

        /// <summary>The hint for <see cref="UseTarget"/>, whether E does something now, and the hold progress (0..1).</summary>
        public string UsePrompt { get; internal set; }

        public bool UseAvailable { get; internal set; }

        public float UseProgress { get; internal set; }

        /// <summary>Server: the med table raised this player's health.</summary>
        public void HealServer(int hp)
        {
            m_Health.Heal(hp);
            PublishHealth();
        }

        /// <summary>Owner: hide in the hatch or climb out (also a test hook).</summary>
        public void SetHatch(bool hide)
        {
            Link.SendHatch(hide);
        }

        /// <summary>The drawer cabinet / lockers looked at and which part (E opens or closes it), or null.</summary>
        public Items.Storage StorageTarget { get; internal set; }

        public int StoragePart { get; internal set; } = -1;

        /// <summary>Locked door in reach (hold E to hack), or null.</summary>
        public AutoDoor DoorTarget { get; private set; }

        public float DoorProgress { get; private set; }

        public float DoorShare => DoorProgress / Interaction.DoorHackTime;

        /// <summary>The vault's lock panel whose switch or sequence lock the player works, or null (the dial: <see cref="CrackingConsole"/>).</summary>
        public VaultConsole AtConsole { get; internal set; }

        /// <summary>The switch lock being worked (<see cref="VaultGame.Switches"/>), or null.</summary>
        public Items.SwitchPuzzle Switches { get; internal set; }

        /// <summary>The sequence lock being worked (<see cref="VaultGame.Sequence"/>), or null.</summary>
        public Items.SequenceLock Sequence { get; internal set; }

        /// <summary>When a lock last clanked on a wrong press (the panel flashes red).</summary>
        public float ConsoleWrongTime { get; internal set; } = -10f;

        /// <summary>Busy at any lock of the vault (no walking, no reticle).</summary>
        public bool AtVaultLock => AtConsole != null || CrackingConsole != null;

        /// <summary>
        /// The face of the vault panel this player works, as one number (<see cref="VaultConsoleRules"/>: 0 — at none): the
        /// owner's, sent to everyone (<c>PlayerNet</c>), so the toggles, lamps, keys and the dial move for the whole team.
        /// </summary>
        public int ConsolePacked => VaultPanels.ConsoleWire;

        /// <summary>The panel this player works (−1: none) — every peer.</summary>
        public int ConsoleIndex => VaultConsoleRules.ConsoleOf(VaultPanels.ConsoleWire);

        /// <summary>Other peers: the owner's panel face (<see cref="ConsolePacked"/>).</summary>
        public void ApplyConsole(int packed) => VaultPanels.ConsoleWire = packed;
    }
}
