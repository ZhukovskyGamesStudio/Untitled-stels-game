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
    [DefaultExecutionOrder(-10)] // after the car (-20), before the bodies: HumanRig poses a body where its player has been put
    public class PlayerController : MonoBehaviour, IIntruder
    {
        static readonly Unity.Profiling.ProfilerMarker s_PcViewPoseHeld = new("PC.ViewPoseHeld");
        static readonly Unity.Profiling.ProfilerMarker s_PcBenchUpgrades = new("PC.BenchUpgrades");
        static readonly Unity.Profiling.ProfilerMarker s_PcGearCrafted = new("PC.GearCrafted");
        static readonly Unity.Profiling.ProfilerMarker s_PcDuctSeat = new("PC.DuctSeat");
        static readonly Unity.Profiling.ProfilerMarker s_PcNoiseGas = new("PC.NoiseGas");
        static readonly Unity.Profiling.ProfilerMarker s_PcHand = new("PC.Hand");
        static readonly Unity.Profiling.ProfilerMarker s_PcInteractions = new("PC.Interactions");
        static readonly Unity.Profiling.ProfilerMarker s_PcSoundsCalloutsFog = new("PC.SoundsCalloutsFog");
        static readonly Unity.Profiling.ProfilerMarker s_PcISafe = new("PC.I.Safe");
        static readonly Unity.Profiling.ProfilerMarker s_PcIConsole = new("PC.I.Console");
        static readonly Unity.Profiling.ProfilerMarker s_PcIStorage = new("PC.I.Storage");
        static readonly Unity.Profiling.ProfilerMarker s_PcITerminal = new("PC.I.Terminal");
        static readonly Unity.Profiling.ProfilerMarker s_PcIUse = new("PC.I.Use");
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameReconnects Reconnects => Run.Reconnects;
        static IRunView RunView => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Vehicles.Car TheCar => Stealth.Vehicles.Car.Active;
        static SewerLocation TheSewer => SewerLocation.Active;

        PlayerAilments m_AilmentsPart;
        PlayerAir m_AirPart;
        PlayerBodyView m_BodyViewPart;
        PlayerCallouts m_CalloutsPart;
        PlayerCampStands m_CampStandsPart;
        PlayerCaptivity m_CaptivityPart;
        PlayerCraftedGear m_CraftedGearPart;
        PlayerLoadout m_LoadoutPart;
        PlayerHand m_HandPart;
        PlayerPlacement m_PlacementPart;
        PlayerSafeCracking m_SafeCrackingPart;
        PlayerTerminals m_TerminalsPart;
        PlayerUpgradeBench m_UpgradeBenchPart;
        PlayerUseActions m_UseActionsPart;
        PlayerVaultPanels m_VaultPanelsPart;
        PlayerCheats m_CheatsPart;
        PlayerVitals m_VitalsPart;
        PlayerHolds m_HoldsPart;
        PlayerNoise m_NoisePart;
        PlayerCarriedView m_CarriedViewPart;
        public PlayerAilments Ailments => m_AilmentsPart ??= new PlayerAilments(this);
        public PlayerAir Air => m_AirPart ??= new PlayerAir(this);
        public PlayerBodyView BodyView => m_BodyViewPart ??= new PlayerBodyView(this);
        public PlayerCallouts Callouts => m_CalloutsPart ??= new PlayerCallouts(this);
        public PlayerCampStands CampStands => m_CampStandsPart ??= new PlayerCampStands(this);
        public PlayerCaptivity Captivity => m_CaptivityPart ??= new PlayerCaptivity(this);
        public PlayerCraftedGear CraftedGear => m_CraftedGearPart ??= new PlayerCraftedGear(this);
        public PlayerLoadout Loadout => m_LoadoutPart ??= new PlayerLoadout(this);
        public PlayerHand Hand => m_HandPart ??= new PlayerHand(this);
        PlayerHandWork m_HandWorkPart;
        public PlayerHandWork HandWork => m_HandWorkPart ??= new PlayerHandWork(this);
        PlayerFurnitureHit m_FurnitureHitPart;
        public PlayerFurnitureHit FurnitureHit => m_FurnitureHitPart ??= new PlayerFurnitureHit(this);
        PlayerDeskSeat m_DeskSeatPart;
        public PlayerDeskSeat DeskSeat => m_DeskSeatPart ??= new PlayerDeskSeat(this);
        PlayerPullUp m_PullUpPart;
        public PlayerPullUp PullingUp => m_PullUpPart ??= new PlayerPullUp(this);
        public PlayerPlacement Placement => m_PlacementPart ??= new PlayerPlacement(this);
        public PlayerSafeCracking SafeCracking => m_SafeCrackingPart ??= new PlayerSafeCracking(this);
        public PlayerTerminals Terminals => m_TerminalsPart ??= new PlayerTerminals(this);
        public PlayerUpgradeBench UpgradeBench => m_UpgradeBenchPart ??= new PlayerUpgradeBench(this);
        public PlayerUseActions UseActions => m_UseActionsPart ??= new PlayerUseActions(this);
        public PlayerVaultPanels VaultPanels => m_VaultPanelsPart ??= new PlayerVaultPanels(this);
        public PlayerCheats Cheats => m_CheatsPart ??= new PlayerCheats(this);
        public PlayerVitals Vitals => m_VitalsPart ??= new PlayerVitals(this);
        public PlayerHolds Holds => m_HoldsPart ??= new PlayerHolds(this);
        public PlayerNoise Noise => m_NoisePart ??= new PlayerNoise(this);
        public PlayerCarriedView CarriedView => m_CarriedViewPart ??= new PlayerCarriedView(this);

        public static PlayerController Local { get; private set; }
        static readonly List<PlayerController> s_All = new();
        public static readonly Registry<PlayerController> All = new(s_All);
        /// <summary>The local player appeared (true) or left (false): the menu camera reacts.</summary>
        public static readonly Signal<bool> LocalChanged = new();

        public const float StandHeight = 1.8f;
        /// <summary>The body's capsule radius, metres: as slim as the person drawn — one stands right up against furniture and walls.</summary>
        public const float BodyRadius = 0.25f;
        public const float CrouchHeight = 1.1f;

        [Header("Refs")]
        [SerializeField] internal Transform Head;
        public Camera Camera;
        [SerializeField] internal AudioListener Listener;
        [Tooltip("The low-pass on the ears: the haunted ears dull the world through it (AudioDirector.UpdateHaunt).")]
        [SerializeField] internal AudioLowPassFilter ListenerMuffle;
        [Tooltip("Plays this player's voice chat from the mouth (others hear it; the owner does not).")]
        public Stealth.Audio.VoicePlayback Voice;

        public PlayerMotor Motor;

        /// <summary>Tuning from PlayerConfig (applied in Awake; defaults until then).</summary>
        internal FootstepNoise m_Footsteps = new();
        internal InteractionSettings Interaction = new();
        internal HealthSettings m_HealthSettings;
        internal TraumaSettings TraumaTuning = new();

        // ------------------------------------------------------------------ replicated state

        /// <summary>Server-owned: what the body carries from house to house until healed.</summary>
        public Trauma Traumas { get; internal set; }
        /// <summary>The seed of this player's coughs (<see cref="TraumaRules.Coughs"/>): the same on every peer.</summary>
        public int CoughSeed => (int)ClientId;
        /// <summary>Server-owned.</summary>
        public bool Downed { get; internal set; }
        /// <summary>Server-owned: hiding in the hatch (robots do not see you; when the whole team is in, it leaves the house).</summary>
        public bool InHatch { get; internal set; }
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
        public string Identity { get; internal set; } = "";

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
        public float ReviveProgress { get; internal set; }
        public PlayerController ReviveTarget { get; internal set; }
        /// <summary>Robot or device that can be hacked right now (hold E).</summary>
        public Detector HackTarget { get; internal set; }
        public float HackProgress { get; internal set; }
        /// <summary>0..1 of holding E over a downed teammate.</summary>
        public float ReviveShare => ReviveProgress / Captivity.FreeTimeOf(ReviveTarget);
        /// <summary>0..1 of holding E at a robot / device.</summary>
        public float HackShare => HackProgress / HackHoldTime;
        /// <summary>Seconds of E the target in reach takes: a hack, or the upgraded screwdriver taking a device apart.</summary>
        internal float HackHoldTime => TakesCargo ? Interaction.TakeCargoTime : Unscrewing ? Configs.Tuning.Items.Crafted.UnscrewTime : Interaction.HackHoldTime;
        /// <summary>The robot under the crosshair is a worker with something in its bed: E takes it (no hack).</summary>
        public bool TakesCargo => HackTarget is Enemies.RobotController { GivesCargo: true };
        /// <summary>Owner: E at <see cref="HackTarget"/> (a robot or a device) takes it apart with the upgraded screwdriver (not a hack).</summary>
        public bool Unscrewing { get; internal set; }
        public float HackReach => Interaction.HackReach;
        public float Height => Crouching ? CrouchHeight : StandHeight;
        public bool IsSprinting => Motor != null && Motor.IsSprinting;

        /// <summary>
        /// The person this player's look is made on (<see cref="HumanLook.Person"/>; untouched — the slot's): the rig, the
        /// preset, the template outfit. Purely visual: the class gives the main tool and nothing else.
        /// </summary>
        public Department Person => HumanLookRules.PersonOf(Look, Slot);

        internal CharacterController Controller;
        IPlayerLink m_Link;
        IPlayerLink m_Offline;
        /// <summary>Where the owner's requests go: the network twin, or (no twin: offline, tests) straight to this player's server side.</summary>
        internal IPlayerLink Link => m_Link ?? (m_Offline ??= new OfflinePlayerLink(this));
        internal int PlacedSeed;
        internal HealthState Health = HealthState.Fresh(0f);
        internal Vector3 ServerLastPos;

        /// <summary>Horizontal speed measured on the server from the replicated position (for vibration sensors).</summary>
        public float ServerSpeed { get; internal set; }
        /// <summary>Flat velocity measured on the server, smoothed like <see cref="ServerSpeed"/>.</summary>
        public Vector3 ServerVelocity { get; internal set; }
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
        public bool Invulnerable { get; internal set; }
        public bool Invisible { get; internal set; }

        /// <summary>Ghost mode (a cheat, this player's own): flying through walls (<see cref="PlayerMotor.SetGhost"/>); the gas outside does nothing to a ghost.</summary>
        public bool Ghost => Motor != null && Motor.Ghost;

        /// <summary>Owner: ghost mode on or off (the cheat panel's button, or its key).</summary>
        public void SetGhost(bool on)
        {
            if (Motor != null && IsOwner) Motor.SetGhost(on);
        }

        public float GroundSpeed => ServerSpeed;
        public Vector3 GroundVelocity => ServerVelocity;

        static readonly (GameAction, byte)[] BotKeys = { (GameAction.BotCall, 0), (GameAction.BotExit, 1) };
        internal PlayerInventory m_Inventory;
        /// <summary>The player's inventory (held once: it was looked up several times a frame).</summary>
        public PlayerInventory Inventory => m_Inventory != null ? m_Inventory : m_Inventory = GetComponent<PlayerInventory>();

        int? m_Slot;
        /// <summary>The player's place in the team, 0…5 (<see cref="LobbyMember.Slot"/>): their colour, bed and spot; the same after a reconnect.</summary>
        public int Slot { get => m_Slot ?? SlotFor(ClientId); set => m_Slot = value; }

        /// <summary>A place for a connection no lobby knows (tests, a session without one).</summary>
        public static int SlotFor(ulong clientId) => (int)(clientId % LobbyState.MaxPlayers);

        /// <summary>The place of whoever has this connection (somebody gone: by the connection).</summary>
        public static int SlotOf(ulong clientId) { var p = Find(clientId); return p != null ? p.Slot : SlotFor(clientId); }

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
            TraumaTuning = tuning.Traumas;
            Captivity.CaptiveTuning = tuning.Captive;
            Ailments.AilmentTuning = tuning.Ailments;
            Motor.Landed += OnLanded;
            Motor.Jumped += OnJumped;
        }

        void OnJumped()
        {
            if (IsOwner && IsSpawned) Noise.EmitNoise(Tuning.Player.Noise.JumpRadius);
        }

        void OnLanded(float impactSpeed)
        {
            float radius = FootstepNoise.LandingRadius(impactSpeed);
            if (IsOwner && IsSpawned && radius > 0f) Noise.EmitNoise(radius);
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
            s_All.Add(this);
            name = $"Player_{clientId}";
            VisualStyles.Dress(gameObject);
            if (IsOwner)
            {
                Local = this;
                Stealth.Level.LiveMirror.WholeBody.Listen(BodyView.MirrorBody);
                GameSettings.EnsureLoaded(); // and the controls
                var nick = Session.Launcher?.LocalPlayerName ?? "";
                DisplayName = nick.Length > 28 ? nick.Substring(0, 28) : nick;
                Identity = Session.Launcher?.LocalPlayerId ?? "";
                BodyView.LoadOwnLook();                                                 // (the character editor's person: the wire takes it from here)
                Camera.enabled = true;
                Camera.clearFlags = CameraClearFlags.SolidColor; // the sky is drawn by the gas pass (GasView), never the engine's skybox
                Listener.enabled = true;
                LocalChanged.Raise(true);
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
            if (IsServer && !IsOwner) Reconnects?.PlayerLeftServer(this); // keep the backpack and the spot for a reconnect
            s_All.Remove(this);
            IsSpawned = false;
            m_Link = null;
            if (Local != this) return;
            Local = null;
            Stealth.Level.LiveMirror.WholeBody.Unlisten(BodyView.MirrorBody);
            GasView.Hide();
            LocalChanged.Raise(false);
        }

        /// <summary>Client: health as decided by the server.</summary>
        public void ApplyServerState(Trauma traumas, bool downed, bool inHatch, int hatch = 0, bool flashlight = false)
        {
            Traumas = traumas;
            Downed = downed;
            InHatch = inHatch;
            HatchIndex = hatch;
            FlashlightOn = flashlight;
        }

        /// <summary>Which hatch of the house the player sits in: 0 the entry (where the team comes up), 1 the exit (the way down).</summary>
        public int HatchIndex { get; internal set; }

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

        /// <summary>Server: how fast the player moves (as robots and the noise rules see it), the flashlight's charge, the ailments.</summary>
        void UpdateServer()
        {
            var d = transform.position - ServerLastPos;
            ServerLastPos = transform.position;
            d.y = 0;
            float s = d.magnitude / Time.deltaTime;
            ServerSpeed = s > 20f ? 0f : Mathf.Lerp(ServerSpeed, s, 1f - Mathf.Exp(-10f * Time.deltaTime));
            ServerVelocity = s > 20f ? Vector3.zero : Vector3.Lerp(ServerVelocity, d / Time.deltaTime, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Hand.UpdateFlashlightServer(Time.deltaTime);
            Ailments.UpdateAilmentsServer();
        }

        /// <summary>
        /// Owner: the mouse is free (a menu, the hands mode, the start screen, a bench, the camp's stands, the run over — the
        /// sheet's button «to the camp») or locked to the view; true: free.
        /// </summary>
        bool FreeCursor(bool menu)
        {
            bool runOver = InRun && RunView.Phase == RunPhase.Failed;
            bool free = menu || CursorMode || Choosing || AtUpgrades || AtCamp != null || runOver;
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
            return free;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("PlayerController.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (IsServer && Time.deltaTime > 0f) UpdateServer();
            var pcViewPoseHeldMark = s_PcViewPoseHeld.Auto();
            Hand.UpdateFlashlightView();
            BodyView.UpdateBody();
            Captivity.ShowHeld();
            pcViewPoseHeldMark.Dispose();
            if (!IsOwner) return;

            if (RunView is { Moving: true })
            {
                Placement.StandAside(); // (no floor, no air, nothing in reach until the place stands: the body rests)
                return;
            }
            if (Placement.Nowhere) return;
            Placement.PlaceOnLevelIfNeeded();
            bool menu = UiFocus.PauseMenu || UiFocus.CheatPanel;
            if (!Controls.HasKeyboard) return;
            if (!UiFocus.PauseMenu && Controls.Offered(GameAction.Ghost) && Controls.Pressed(GameAction.Ghost)) SetGhost(!Ghost);

            bool cracking = Cracking != null || UsingTerminal != null || AtConsole != null; // busy at a dial, a lock or a terminal: no walking
            var pcBenchUpgradesMark = s_PcBenchUpgrades.Auto();
            CraftedGear.UpdateBench(menu);
            UpgradeBench.UpdateUpgrades(menu);
            CampStands.UpdateCamp(menu);
            pcBenchUpgradesMark.Dispose();
            if (AtUpgrades || AtCamp != null) cracking = true; // at the car upgrade bench: the mouse picks, nobody walks
            CursorMode = !menu && !Downed && !cracking && // in the hatch too: the stash and the sell area are in reach
                          (Controls.Held(GameAction.Hands) || HoldCursor || DevFlags.ForceHandsMode || AtBench || AtCrates);
            // the start screen (just joined the camp): the figure stands on its spot, the mouse picks the look, it does not walk
            if (Choosing) cracking = true;
            bool freeCursor = FreeCursor(menu);

            // Turning a safe's dial: the player stays put (the mouse turns the dial). In the hatch: look around, no walking.
            var input = DevFlags.Autopilot ?? PlayerInputState.FromDevices(!freeCursor && !cracking);
            if (InHatch) input = new PlayerInputState { Look = input.Look };
            input = Ailments.AilInput(input);
            if (Audio.VoiceCapture.CranksRadio) input.Jump = false; // (talking over the dynamo radio: Space turns the dynamo)
            DeskSeat.UpdateOwner(input.Move != Vector2.zero, Time.deltaTime);
            var own = input; // (the step up to a thing is not one onto a ladder)
            input = HandWork.StepUp(input, Time.deltaTime);
            EnterHatchIfNeeded();
            Motor.InHatch = InHatch;
            if (!PullingUp.Active) Placement.UpdateLadder(own, Time.deltaTime);
            Placement.UpdatePassThrough();
            Motor.Seated = SeatIndex >= 0 || Climbing || Choosing || DeskSeat.Holds || PullingUp.Active; // on the ladder: the view turns, the ladder moves the body; picking the look: on the edge of their bed; a console's chair moves it itself
            var pcGearCraftedMark = s_PcGearCrafted.Auto();
            UseActions.HoldLook();
            Loadout.UpdateGearMotion();
            CraftedGear.UpdateCrafted();
            pcGearCraftedMark.Dispose();
            // carried by a robot or held in a place: the body stays there (the view still turns)
            if (Captivity.HoldCaptive()) input = new PlayerInputState { Look = input.Look };
            else if (CrackingSafe != null && !menu && !Downed) // at a safe's dial: crouched before it, still (the mouse turns the dial) but for the step up to it
                Motor.Tick(new PlayerInputState { CrouchHeld = true, Move = HandWork.Walks ? input.Move : Vector2.zero }, true, false, Head, Camera, Time.deltaTime);
            else if ((CrackingConsole != null || AtConsole != null) && HandWork.Walks && !menu && !Downed) // the step up to a vault's panel
                Motor.Tick(new PlayerInputState { Move = input.Move }, true, false, Head, Camera, Time.deltaTime);
            else if (UsingTerminal != null && (HandWork.Walks || UsingTerminal.HasDial) && !menu && !Downed) // the last steps up to a terminal; before a power dial crouched, once they are there (and not up again for a last step)
                Motor.Tick(new PlayerInputState { Move = HandWork.Walks ? input.Move : Vector2.zero, CrouchHeld = input.CrouchHeld || (UsingTerminal.HasDial && (Motor.IsCrouching || !HandWork.SteppingUp)) }, true, false, Head, Camera, Time.deltaTime);
            else
            Motor.Tick(input, !menu && !Downed && !cracking, Downed, Head, Camera, Time.deltaTime);
            var pcDuctSeatMark = s_PcDuctSeat.Auto();
            PullingUp.Update(!menu && !CursorMode && !cracking, Time.deltaTime);
            UseActions.UpdateSeat();
            UpdateCarSpot();
            pcDuctSeatMark.Dispose();
            // seated, the body is put on its seat again now that the player is (UpdateBody ran before the seat moved
            // the player with the car: the body, and the view held to it, trailed by a frame's drive — the car shook)
            if (SeatIndex >= 0) BodyView.FollowRig();
            Crouching = Motor.IsCrouching;
            BodyView.SyncLookPitch();

            var pcNoiseGasMark = s_PcNoiseGas.Auto();
            Noise.UpdateNoise();
            UpdateGas();
            pcNoiseGasMark.Dispose();
            var pcHandMark = s_PcHand.Auto();
            Hand.UpdateHand();
            pcHandMark.Dispose();
            var pcInteractionsMark = s_PcInteractions.Auto();
            UpdateInteractions();
            pcInteractionsMark.Dispose();
            HandWork.UpdateOwner(Time.deltaTime);
            var pcSoundsCalloutsFogMark = s_PcSoundsCalloutsFog.Auto();
            UseActions.WorkSounds();
            Callouts.UpdateCallouts();
            Air.UpdateFog();
            pcSoundsCalloutsFogMark.Dispose();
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
            if (effect == GasExposure.Effect.Laugh) Noise.EmitNoise(Gas.Settings.LaughNoise);
            else if (effect == GasExposure.Effect.Knockout)
            {
                Link.SendGasKnockout();
            }
        }

        void UpdateInteractions()
        {
            if (UiFocus.PauseMenu) { ReviveProgress = 0; ReviveTarget = null; FurnitureHit.Stop(); return; }
            if (Controls.Pressed(GameAction.Unstuck) && !CursorMode) Placement.RequestUnstuck();
            if (Downed) { ReviveProgress = 0; ReviveTarget = null; SafeCracking.LeaveAllModes(); return; }
            if (PullingUp.TakesE)
            {
                ReviveProgress = 0;
                (ReviveTarget, HackTarget, DoorTarget, SafeTarget, StorageTarget, TerminalTarget, UseTarget) = (null, null, null, null, null, null, null);
                FurnitureHit.Stop();
                return;
            }
            FurnitureHit.GiveWay();
            bool holdE = (Controls.Held(GameAction.Interact) || DevFlags.AutoInteract) && !FurnitureHit.Strikes; // (a blow takes the whole body)
            if (UsingTerminal != null) { FurnitureHit.Stop(); Terminals.UpdateTerminal(holdE); return; }

            Holds.UpdateRevive(holdE);
            Holds.UpdateHack(holdE);
            Holds.UpdateDoorHack(holdE);

            var pcISafeMark = s_PcISafe.Auto(); SafeCracking.UpdateSafe(); pcISafeMark.Dispose();
            var pcIConsoleMark = s_PcIConsole.Auto(); VaultPanels.UpdateConsole(); pcIConsoleMark.Dispose();
            var pcIStorageMark = s_PcIStorage.Auto(); UseActions.UpdateStorage(); FurnitureHit.UpdateHit(Time.deltaTime); pcIStorageMark.Dispose();
            var pcITerminalMark = s_PcITerminal.Auto(); Terminals.UpdateTerminal(holdE); pcITerminalMark.Dispose();
            var pcIUseMark = s_PcIUse.Auto(); UseActions.UpdateUse(holdE); pcIUseMark.Dispose();
            // the quick slots: 1–3 put their thing in the hand (not at a lock panel: its number keys are its own)
            if (!AtVaultLock && CrackingSafe == null && !Driving && Inventory != null)
                for (int slot = 0; slot < Backpack.QuickSlots; slot++)
                    if (Controls.Pressed(Controls.QuickAction(slot))) Inventory.RequestQuick(slot);
            // the storage robot: B calls it here, N sends it to the exit (once the exit room is known)
            if (!CursorMode && !Downed)
                foreach (var (action, command) in BotKeys)
                    if (Controls.Pressed(action))
                    {
                        Link.SendBot(command);
                    }

            if (!InRun || !Controls.Pressed(GameAction.Interact) || RunView.Phase != RunPhase.Playing) return;
            // (the exit is a shaft with a ladder like the entry's: nothing to sit in; out of a hatch if ever put in one)
            if (InHatch) UseActions.SetHatch(false);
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

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("PlayerController.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            Callouts.ShowCalling();
            if (!IsOwner) { CarriedView.HoldInCar(); return; }
            if (Camera == null) return;
            if (!ReferenceEquals(UsingTerminal, null) && UsingTerminal == null) Terminals.StopTerminal(); // the house went away
            bool choosing = Choosing, carried = false;
            if (UsingTerminal != null) Terminals.ShowTerminalView(Time.unscaledDeltaTime);
            else if (choosing) Loadout.ShowChoosingView();
            else
            {
                if (Loadout.ChoosingView) { Loadout.ChoosingView = false; Camera.transform.localPosition = Vector3.zero; Camera.transform.localRotation = Quaternion.identity; }
                Terminals.LookBack(Time.unscaledDeltaTime);
                Terminals.UpdateWatching();
                carried = Watching == null && Captive == CaptiveKind.Carried && Captor != null;
                if (carried) CarriedView.ShowCarriedView();
                else CarriedView.LeaveCarriedView();
            }
            // through a teammate's eyes the body lying on the floor is seen like anyone's (dragged away, from behind it, too);
            // on the start screen the figure stands on its spot
            BodyView.ShowOwnBody(Watching != null || choosing || carried);
            if (Watching == null) PublishView(); // (watching, the camera is someone else's: the last own view stays)
        }

        // ------------------------------------------------------------------ server

        /// <summary>Server: one hit coming from <paramref name="source"/> (<see cref="IIntruder"/>; <see cref="PlayerVitals.HitServer"/>).</summary>
        public void HitServer(Vector3 source, DownCause cause = DownCause.Servant) => Vitals.HitServer(source, cause);

        /// <summary>Lying with nobody holding them (a carrier may lift them).</summary>
        public bool CanBeCarried => IsSpawned && Downed && Captive == CaptiveKind.None && !InHatch;

        /// <summary>Server: the seed of the last house this player's peer has built (the car's arrival waits for every peer).</summary>
        public int BuiltSeed { get; private set; }

        /// <summary>Owner: this peer has built the house of this seed.</summary>
        public void ReportBuilt(int seed) => Link.SendBuilt(seed);

        /// <summary>Server: a peer has built a house.</summary>
        public void OnBuiltReport(int seed) => BuiltSeed = seed;

        // ------------------------------------------------------------------ messages (delivered by the network twin)

        /// <summary>This peer's own player was hit (the direction away from the source): the HUD flashes it.</summary>
        public static readonly Signal<Vector3> LocalHit = new();

        /// <summary>Owner: the server says we were hit.</summary>
        public void OnHitFeedback(Vector3 awayFromSource)
        {
            Audio.Sfx.Ui(Audio.Sfx.Bank?.Hurt, 1f, Audio.Sfx.Group.Robots);
            Motor.AddImpulse(awayFromSource * 6f + Vector3.up * 2.5f);
            Motor.AddTrauma(0.7f);
            LocalHit.Raise(awayFromSource);
        }

        /// <summary>Server-owned: caught in a net — no walking until torn out of it.</summary>
        public bool Netted { get; internal set; }

        /// <summary>Server-owned: hears nothing of the game until this server time, then hearing comes back (a banshee's shriek, <see cref="AilmentRules.Hearing"/>).</summary>
        public double DeafUntil { get; internal set; }

        /// <summary>How deaf they are now, 0..1: all through the shriek's spell, less as hearing comes back.</summary>
        public float Deafness => 1f - AilmentRules.Hearing(Session.ServerTime, DeafUntil, Tuning.Player.Ailments);

        /// <summary>Server-owned: the muddle and when it wears off (server time).</summary>
        public Muddle Muddled { get; internal set; }

        public double MuddledUntil { get; internal set; }

        /// <summary>Server-owned: the room swims round the player until this server time (after the nurse's bed).</summary>
        public double DizzyUntil { get; internal set; }

        /// <summary>Server-owned: teammates' voices are heard backwards until this server time (after the nurse's bed).</summary>
        public double BackwardsUntil { get; internal set; }

        /// <summary>Server-owned: the ears are haunted until this server time (after the nurse's bed, Stealth.Audio.HauntRules).</summary>
        public double HauntedUntil { get; internal set; }

        /// <summary>Server-owned: the eyes see the house in wrong colours until this server time (after the nurse's bed, Stealth.Level.HauntedSight).</summary>
        public double ColoursUntil { get; internal set; }

        /// <summary>This player hears voices backwards now: the others' and the robots' lines.</summary>
        public bool HearsBackwards => Session.ServerTime < BackwardsUntil;


        /// <summary>The muddle in effect now.</summary>
        public Muddle ActiveMuddle => Session.ServerTime < MuddledUntil ? Muddled : Muddle.None;

        /// <summary>Owner: 0..1 of tearing out of the net.</summary>
        public float StruggleShare => Ailments.AilmentTuning.NetHoldTime > 0f ? Mathf.Clamp01(Ailments.Struggle / Ailments.AilmentTuning.NetHoldTime) : 0f;

        /// <summary>Owner: standing in the polluter's goo / in smoke right now.</summary>
        public bool InGoo { get; internal set; }

        public bool InSmoke { get; internal set; }

        /// <summary>On its own feet, with nobody and nothing holding it: its hands and its place are its own.</summary>
        internal bool Free => !Downed && !Netted && !InHatch && !Climbing && Captive == CaptiveKind.None;

        /// <summary>Owner: holding E in the net this frame - the body struggles (<see cref="BodyPose.Struggle"/>, seen by all).</summary>
        public bool Tearing { get; internal set; }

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

        /// <summary>What other players see of this one: the style's rigged human (null until it is there).</summary>
        public Transform Visual => BodyView.Rig != null ? BodyView.Rig.transform : null;

        /// <summary>
        /// What the body is busy with (the owner decides and replicates it; <see cref="HumanRig"/> plays a take for it): on a
        /// ladder, at a terminal or a dial, the hands at work — a hold's progress growing (hacking, a lock, a grille,
        /// reviving a teammate, anything held with E).
        /// </summary>
        public BodyPose Pose { get; internal set; }

        /// <summary>
        /// How high the body's feet are over its ladder's rung zero, metres (HumanRig.ClimbFeet): the feet and hands on the rungs sound by it (AudioDirector,
        /// <see cref="ClimbRules.Contacts"/>).
        /// </summary>
        public float ClimbFeet => BodyView.Rig != null ? BodyView.Rig.ClimbFeet : 0f;

        /// <summary>The person's size (the rigged body's scale; 1 without one): how far its limbs reach on a ladder.</summary>
        public float BodySize => BodyView.Rig != null ? BodyView.Rig.transform.lossyScale.y : 1f;

        /// <summary>Owner: the stand whose sheet is open (null: none). The cursor is free, the player stands.</summary>
        public CampStand AtCamp { get; internal set; }

        /// <summary>Server-owned: where the knocked-out player is held (none: lying where they fell, or up and about).</summary>
        public CaptiveKind Captive { get; internal set; }

        /// <summary>Server-owned: the robot carrying them (<see cref="Detector.NetId"/>; 0 none).</summary>
        public ulong CaptorId { get; internal set; }

        /// <summary>Server-owned: where the body is kept while held in a place.</summary>
        public Vector3 CaptiveSpot { get; internal set; }

        /// <summary>Server: who put them down last (<see cref="CaptiveRules.Carried"/>: the servants carry theirs away).</summary>
        public DownCause DownedBy { get; internal set; }

        /// <summary>Server: when they fell or were locked up (Time.time): a lone player's way back counts from it.</summary>
        public float HeldSince { get; internal set; }

        /// <summary>Server: a carrier is on its way to this body (one at a time).</summary>
        public RobotController Fetcher { get; set; }

        [Header("Held")]
        [Tooltip("The spider's cocoon round the player (shown while held in one).")]
        [SerializeField] internal GameObject CocoonView;

        [Tooltip("The drone's net: hung over a player found netted with none thrown at them in sight (someone who joined later).")]
        [SerializeField] internal Enemies.ThrownNet NetPrefab;

        /// <summary>A teammate can bring this player round with E right now.</summary>
        public bool CanBeFreed => Downed && CaptiveRules.CanFree(Captive);

        /// <summary>The robot carrying this player on this peer, or null.</summary>
        public Detector Captor => Captive == CaptiveKind.Carried ? Detector.Find(CaptorId) : null;

        /// <summary>The robot dragging this player on this peer, or null.</summary>
        public RobotController Dragger => Captor as RobotController;

        /// <summary>Where the dragged body's player is kept before its rig knows better: on the floor behind the robot.</summary>
        public static Vector3 DragPoint(Detector robot) => robot.transform.position - robot.transform.forward * (DragRules.Behind + 0.2f);

        /// <summary>Server time the double espresso wears off (0: none), replicated: running into a robot knocks it out until then.</summary>
        public double RamUntil { get; internal set; }

        /// <summary>The double espresso works now (every peer).</summary>
        public bool Espresso => RamUntil > Session.ServerTime;

        /// <summary>This player has used a hammer in this house: they cannot again (a teammate can), every peer.</summary>
        public bool TiredArms => IsServer ? InRun && RunView.Phase == RunPhase.Playing && CraftedGear.HammeredIn == RunView.Level.Seed : CraftedGear.TiredReplicated;

        /// <summary>The gear's flags for the wire: 1 tired arms.</summary>
        public byte GearFlags => (byte)(TiredArms ? 1 : 0);

        /// <summary>
        /// Owner: the car's workbench is open (E at it): the backpack is open as with Tab, the bench beside it. Closes on E
        /// or Tab again, the menu, a fall, or walking away from the car.
        /// </summary>
        public bool AtBench { get; internal set; }

        /// <summary>Owner: the car's crates are open (E at their stack): the backpack open as with Tab, the crates' grids beside it; closes as the bench does.</summary>
        public bool AtCrates { get; internal set; }

        /// <summary>Every peer but the server: the server's word on the gear.</summary>
        public void ApplyGear(double coffeeUntil, ushort loadout, double ramUntil, byte flags)
        {
            ApplyGear(coffeeUntil, loadout);
            RamUntil = ramUntil;
            CraftedGear.TiredReplicated = (flags & 1) != 0;
        }

        /// <summary>The class picked at the crew rig (index in <see cref="ItemCatalog.ClassTools"/>; <see cref="MetaRules.NoPick"/>: none), server-decided, replicated.</summary>
        public int LoadoutClass { get; internal set; } = MetaRules.NoPick;

        /// <summary>The start item picked at the camp's Supplies (the dispenser) (index in <see cref="ItemCatalog.StartItems"/>; <see cref="MetaRules.NoPick"/>: none), replicated.</summary>
        public int LoadoutItem { get; internal set; } = MetaRules.NoPick;

        /// <summary>The radio this player carries, always (picked at the camp's radio station; the first one until then), server-decided, replicated: its fault is heard in their voice.</summary>
        public Audio.RadioKind LoadoutRadio { get; internal set; }

        /// <summary>
        /// Just joined the camp and picking the look on the start screen (server-decided, replicated): the figure stands on its
        /// spot before the car, nobody else waits; the car cannot leave until this player is out and sitting in it.
        /// </summary>
        public bool Choosing { get; internal set; }

        /// <summary>The loadout as one number for the wire: class | item &lt;&lt; 4 | choosing &lt;&lt; 8 | radio &lt;&lt; 9 (no pick: 15, <see cref="MetaRules.PackPick"/>).</summary>
        public ushort LoadoutPacked => (ushort)(MetaRules.PackPick(LoadoutClass) | MetaRules.PackPick(LoadoutItem) << 4 | (Choosing ? 1 << 8 : 0) | (int)LoadoutRadio << 9);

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
            LoadoutRadio = Audio.RadioRules.Allowed(loadout >> 9 & 7, Audio.RadioKind.Drift, Audio.RadioRules.Count);
        }

        /// <summary>Owner: 0..1, how fast it feels running on coffee now (the HUD's speed lines, the wider view).</summary>
        public float Rush { get; internal set; }

        /// <summary>Held-E work (hacking, unscrewing, picking, searching) runs this many times faster now: the coffee.</summary>
        public float WorkScale => Caffeinated ? PlayerLoadout.Gear.CoffeeWorkScale : 1f;

        /// <summary>The keyboard is in this player's hand: robots can be hacked (devices need none).</summary>
        public bool HoldsKeyboard => Inventory is { } inv && inv.Backpack.Holds(ItemCatalog.Keyboard);

        /// <summary>Robots and sensors are hacked by hand only with the keyboard in it (the autopilot of the scenarios hacks as it always did).</summary>
        public bool CanHackByHand => HoldsKeyboard || DevFlags.AutoInteract;

        /// <summary>Looking at a robot or a sensor one cannot hack now for want of the keyboard (and it carries nothing to search it for).</summary>
        public bool HackNeedsKeyboard => HackTarget != null && !CanHackByHand && !Unscrewing && !(HackTarget is Enemies.RobotController && HackTarget.Cargo >= 0);

        [Tooltip("The flashlight's beam (off unless a charged flashlight in the hand is switched on).")]
        [SerializeField] internal Light Flashlight;

        [Tooltip("A faint light round the eyes, only its owner's (the style sets its strength: StyleWorld.EyeGlow).")]
        [SerializeField] internal Light EyeGlow;

        [Tooltip("The shelter map held open in front of the face while it is in the hand slot (every peer sees it: a thing in the world, not UI).")]
        [SerializeField] internal GameObject HeldMap;

        [Tooltip("Anything else in the hand slot (not the map: it has its own), shown low in front of the view; every peer sees it. Its parent is the anchor that is shown and hidden.")]
        [SerializeField] internal Transform HeldThing;

        [Tooltip("How the hand holds each thing (Data/HeldGrips, baked by Stealth → Bake Held Grips).")]
        [SerializeField] internal HeldGrips Grips;

        [Tooltip("The items' models and pictures (Data/ItemVisuals).")]
        public Items.ItemVisuals Visuals;

        /// <summary>The flashlight in the hand shines (server-decided, replicated).</summary>
        public bool FlashlightOn { get; internal set; }

        /// <summary>Owner: the tablet is raised to the eyes (the hand key toggles it while the tablet is held).</summary>
        public bool TabletOpen { get; internal set; }

        /// <summary>
        /// Owner: whether this player already stands where the current location put them (the sewer's spawn, the house's
        /// hatch, or the server's spot after a reconnect). Until then the screen stays black (<see cref="UI.LoadingRules"/>).
        /// </summary>
        public bool PlacedHere
        {
            get
            {
                if (Placement.ServerPlace != null) return false;
                var sewer = TheSewer;
                if (sewer != null && !sewer.UnderHouse) return Placement.PlacedSewer == sewer; // (a house's own sewer: the house is where we are put)
                var layout = ActiveLevel.Layout;
                return layout != null && (PlacedSeed == layout.Seed || layout.PlayerSpawns.Count == 0);
            }
        }

        /// <summary>On the ladder between the basement and the lobby right now (<see cref="ShaftLadder"/>).</summary>
        public bool Climbing { get; internal set; }

        /// <summary>Owner: the dial being turned (null when not cracking a safe).</summary>
        public Items.SafeLock Cracking { get; internal set; }

        public Items.SafeBox CrackingSafe { get; internal set; }

        /// <summary>The vault's lock panel whose dial is being turned (the dial lock is the safe's minigame), or null.</summary>
        public VaultConsole CrackingConsole { get; internal set; }

        /// <summary>Owner: a closed safe in reach (press E to start), null if none.</summary>
        public Items.SafeBox SafeTarget { get; internal set; }

        /// <summary>Owner: the last try on the dial and when (for the minigame's feedback).</summary>
        public Items.SafeLock.Result LastTry { get; internal set; }

        public float LastTryTime { get; internal set; } = -10f;

        /// <summary>The safe whose dial this player turns (its index in the house's props, -1: none) — every peer (the owner's, replicated).</summary>
        public int DialSafe { get; internal set; } = -1;

        /// <summary>Where that dial stands, a share of a whole turn (0..1) — every peer.</summary>
        public float DialTurn { get; internal set; }

        /// <summary>How many numbers of its code the player at the dial has found — every peer (the safe's digit lamps).</summary>
        public int DialFound { get; internal set; }

        /// <summary>All three as one number for the wire: the safe + 1 in the high half (0: none), the numbers found in the next
        /// 2 bits, the turn in 1/16383 in the low 14.</summary>
        public int DialPacked => DialSafe < 0 ? 0 : ((DialSafe + 1) << 16) | (Mathf.Clamp(DialFound, 0, 3) << 14) | (Mathf.RoundToInt(Mathf.Repeat(DialTurn, 1f) * 16383f) & 0x3FFF);

        /// <summary>Owner: the terminal being used (null = none) and, at the hacking terminal, the robot picked on its list.</summary>
        public SecurityTerminal UsingTerminal { get; internal set; }

        /// <summary>Server: the terminal this player sits at (-1 none): cameras do not notice them.</summary>
        public int AtTerminal { get; internal set; } = -1;

        public Detector TerminalView { get; internal set; }

        /// <summary>Owner at the hacking terminal: its list and which one is picked.</summary>
        public IReadOnlyList<Detector> TerminalTargets => Terminals.TerminalList;

        public int TerminalIndex => Terminals.TerminalAt;
        /// <summary>The floor the map terminal's big map shows (<see cref="PlayerTerminals.Floor"/>).</summary>
        public int TerminalFloor => Terminals.Floor;

        public int TerminalViewNumber => Terminals.TerminalAt + 1;

        public int TerminalViewCount => Terminals.TerminalList.Count;

        /// <summary>Owner: a terminal in reach (press E to use it), null if none.</summary>
        public SecurityTerminal TerminalTarget { get; internal set; }

        /// <summary>0..1 of holding E at a hacking terminal.</summary>
        public float TerminalHackShare => Terminals.TerminalHold / Mathf.Max(0.05f, Interaction.TerminalHackTime);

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

        /// <summary>The seat of the car this player sits on (0 the driver's), −1 = on foot (from the car's replicated seats).</summary>
        public int SeatIndex => TheCar != null ? TheCar.SeatOf(ClientId) : -1;

        public bool Driving => SeatIndex == 0;

        /// <summary>
        /// Walking about inside the car (the van, <see cref="Vehicles.CarShell"/>): the owner's feet in the car's space,
        /// to the centimetre, replicated — every peer shows the body there, in the car as it sees it (the world place comes
        /// late behind a moving car); zero — not in it.
        /// </summary>
        public Vector3 CarSpot { get; private set; }

        /// <summary>On foot inside the car (<see cref="CarSpot"/>).</summary>
        public bool InCar => CarSpot != Vector3.zero && SeatIndex < 0;

        /// <summary>Where the body's own steps are counted: its place, or inside the car its place in it (the car's road is not walked).</summary>
        public Vector3 StepsAt => !InCar ? transform.position : IsOwner ? m_SpotNow : BodyView.ShownCarSpot;

        Vector3 m_SpotNow; // (the owner's own, every frame: CarSpot moves by the centimetre)

        /// <summary>Other peers: where the owner stands in the car.</summary>
        public void ApplyCarSpot(Vector3 spot) => CarSpot = spot;

        /// <summary>Owner: whether he stands in the car now, and where.</summary>
        void UpdateCarSpot()
        {
            var car = TheCar;
            if (car == null || SeatIndex >= 0 || CaptiveRules.Held(Captive) || !car.Inside(transform.position)) { CarSpot = Vector3.zero; return; }
            var spot = car.Frame.InverseTransformPoint(transform.position);
            m_SpotNow = spot;
            // (still where it was to a centimetre: nothing to send)
            if ((spot - CarSpot).sqrMagnitude > 1e-4f) CarSpot = spot;
        }

        /// <summary>Feet this far under the seat's cushion: a sitting player's eyes are ~0.8 m above it.</summary>
        public const float SeatDrop = 0.72f;

        /// <summary>Something in reach to use with E (a crate, the med table, a seat of the car…), or null.</summary>
        public Interactable UseTarget { get; internal set; }

        /// <summary>The hint for <see cref="UseTarget"/>, whether E does something now, and the hold progress (0..1).</summary>
        public string UsePrompt { get; internal set; }

        public bool UseAvailable { get; internal set; }

        public float UseProgress { get; internal set; }

        /// <summary>The drawer cabinet / lockers looked at and which part (E opens or closes it), or null.</summary>
        public Items.Storage StorageTarget { get; internal set; }

        public int StoragePart { get; internal set; } = -1;

        /// <summary>Locked door in reach (hold E to hack), or null.</summary>
        public AutoDoor DoorTarget { get; internal set; }

        public float DoorProgress { get; internal set; }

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

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Local = default;
            s_All.Clear();
            HoldCursor = default;
            Mates.Clear();
        }
    }
}
