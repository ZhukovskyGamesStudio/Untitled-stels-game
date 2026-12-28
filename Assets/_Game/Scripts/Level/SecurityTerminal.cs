using System.Collections.Generic;
using Stealth.Enemies;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A security terminal on a desk (<see cref="LevelLayout.Terminals"/>): the camera terminal shows on its monitors what
    /// the house's cameras see (a monitor a camera, up to six, pictures taken once a second), the hacking terminal hacks
    /// robots and devices from afar (a few charges per house; its list on its one monitor), the map terminal shows the
    /// building (a monitor a floor, up to three, live: <see cref="UI.TerminalScreens"/>). How many monitors and which —
    /// <see cref="MonitorRules"/>. Built on every peer with the level; its screens glow in its colour (green cameras,
    /// blue hacking, amber map, dim when spent). The player uses it (<see cref="Player.PlayerController"/>: no screen of
    /// the HUD, the look goes to the monitors — <see cref="LookFrom"/>); the server counts the hacks (<see cref="Game.GameManager"/>).
    /// </summary>
    public class SecurityTerminal : MonoBehaviour, IReachTarget
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Player.PlayerController LocalPlayer => Stealth.Player.PlayerController.Local;

        static readonly List<SecurityTerminal> s_All = new();
        public static readonly Registry<SecurityTerminal> All = new(s_All);

        /// <summary>Stand this close (metres, horizontally) to use it.</summary>
        public const float Reach = 1.7f;
        /// <summary>The camera terminal's monitors take a new picture this often, seconds (one camera a frame).</summary>
        public const float FeedPeriod = 1f;
        /// <summary>Its monitors live (pictures taken, maps drawn) only for eyes this close, metres.</summary>
        public const float LiveRange = 9f;

        [Tooltip("The glowing screens (kept out of the merged furniture by their property block).")]
        [SerializeField] internal Renderer Screens;
        [Tooltip("The robots' control console (hacking, cameras) and the storage door's access kiosk: the one for its kind shows.")]
        [SerializeField] internal GameObject Console, Access;
        [Tooltip("The kiosk's screen and beacon.")]
        [SerializeField] internal Renderer AccessScreens;
        [Tooltip("A charging room's overload terminal (TerminalKind.Overload): a console with a screen that looks into its room and a power dial.")]
        [SerializeField] internal GameObject Overload;
        [Tooltip("Its lamps, and its screen (EyeScreen: UVs 0..1 — the room's live picture).")]
        [SerializeField] internal Renderer OverloadScreens, OverloadPictures;
        [Tooltip("Its screen's middle (+Z into it, X to the operator's right) and size, metres; the dial's, for the eyes to take in both.")]
        [SerializeField] internal Transform OverloadFrame, DialFrame;
        [SerializeField] internal Vector2 OverloadSize, DialSize;
        [Tooltip("What it becomes when it overflows (FX/ElectricFire), made on it then.")]
        [SerializeField] internal ElectricFire FirePrefab;
        [Tooltip("The kiosk's screen (EyeScreen: UVs 0..1): the kind's picture. (The console's monitors have their own: MonitorScreens.)")]
        [SerializeField] internal Renderer Pictures, AccessPictures;
        [Tooltip("What the screens show (Tools/Art/generate_screens.py): the camera feeds, hacking, the door's access, the floor plan.")]
        [SerializeField] internal Texture2D CamerasPicture, HackingPicture, DoorsPicture, MapPicture;
        [Tooltip("The door's station once the storeroom is unlocked: the doorway open, the padlock off.")]
        [SerializeField] internal Texture2D DoorsOpenPicture;

        [Header("Monitors (MonitorRules: 0..2 on the desk left to right as the operator sees them, 3..5 over them)")]
        [Tooltip("Each monitor (case, stand, screen): only those the terminal uses show.")]
        [SerializeField] internal GameObject[] Monitors;
        [Tooltip("Each monitor's screen (UVs 0..1): the kind's picture, or a camera's feed.")]
        [SerializeField] internal Renderer[] MonitorScreens;
        [Tooltip("Each screen's middle: +Z into the screen, X to the operator's right (a world-space canvas lies on it).")]
        [SerializeField] internal Transform[] ScreenFrames;
        [Tooltip("Each screen's size, metres.")]
        [SerializeField] internal Vector2[] ScreenSizes;
        [Tooltip("The kiosk's screen, the same way (a map terminal standing as a kiosk shows its floors side by side on it).")]
        [SerializeField] internal Transform KioskFrame;
        public Vector2 KioskSize;
        [Tooltip("The console's keyboard: the middle of its caps, +Y out of them, +Z away from the operator; its size, metres.")]
        [SerializeField] internal Transform Keyboard;
        [SerializeField] internal Vector2 KeysSize;
        [Tooltip("Takes the camera terminal's pictures: put where a camera's lens is and on for a frame, into its feed.")]
        [SerializeField] internal Camera FeedCamera;
        [Tooltip("The camera terminal's pictures, one per monitor (shared by every camera terminal: the one watched draws them).")]
        [SerializeField] internal RenderTexture[] Feeds;

        public int Index { get; private set; } = -1;
        public TerminalKind Kind { get; private set; }
        public int Charges => Kind == TerminalKind.Hacking ? World.State.TerminalCharges(Index) : 0;
        /// <summary>Nothing left to do: a hacking terminal out of charges, a door terminal whose door is open, an overload terminal that has burnt its docks.</summary>
        public bool Spent => Kind switch
        {
            TerminalKind.Hacking => Charges <= 0,
            TerminalKind.Doors => AutoDoor.StorageDoor?.TerminalOpen ?? true,
            TerminalKind.Overload => World.IsOpened(OpenKeys.Overload(Index)),
            _ => false,
        };

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), EmissionMapId = Shader.PropertyToID("_EmissionMap");
        static readonly Color CamerasColor = new(0.3f, 1f, 0.45f), HackingColor = new(0.3f, 0.65f, 1f),
            MapColor = new(1f, 0.72f, 0.25f), OverloadColor = new(1f, 0.4f, 0.1f), SpentColor = new(0.25f, 0.27f, 0.3f);
        /// <summary>The storeroom locked and open: the same on its station and over its door (<see cref="AutoDoor.Pictures"/>).</summary>
        public static readonly Color DoorsColor = new(1f, 0.25f, 0.15f), DoorsOpenColor = new(0.3f, 1f, 0.45f);

        MaterialPropertyBlock m_Block;
        int m_Shown = -1;
        int m_Count = -1, m_Cameras = -1, m_Storeys = -1;
        readonly List<int> m_Slots = new(), m_Floors = new();

        /// <summary>Standing as a kiosk (the door's station, or a map terminal with no desk): one screen, no monitors.</summary>
        public bool OnKiosk { get; private set; }
        /// <summary>It is worked at a keyboard, before its screens (a kiosk has none).</summary>
        public bool HasKeys => Keyboard != null && Player.TerminalRules.HasKeys(Kind, OnKiosk);
        /// <summary>It is worked by a finger on its one screen (a kiosk).</summary>
        public bool HasTouch => KioskFrame != null && Player.TerminalRules.HasTouch(Kind, OnKiosk);
        /// <summary>It is worked by a hand on its power dial (a charging room's).</summary>
        public bool HasDial => DialFrame != null && Player.TerminalRules.HasDial(Kind);
        /// <summary>One types at it all along; at the others a key, or the screen, is touched only as what they show is flipped: the hands rest while one reads.</summary>
        internal bool TypedAt => HasKeys && Kind != TerminalKind.Map;
        /// <summary>What the hands work: its keyboard, the screen one touches or its dial (+Z away from the person, X to their right); null — none of them.</summary>
        internal Transform WorkedAt => HasKeys ? Keyboard : HasTouch ? KioskFrame : HasDial ? DialFrame : null;
        /// <summary>Where a finger touches the kiosk's screen for the next of what it shows (low on its right half), or for the one before (<paramref name="back"/>: on its left).</summary>
        internal Player.HandPlace TouchOn(bool back) => new()
        {
            Job = Player.HandJob.Press,
            Point = KioskFrame.TransformPoint(new Vector3((back ? -TouchAside : TouchAside) * KioskSize.x, -TouchUnder * KioskSize.y, 0f)),
            Normal = -KioskFrame.forward,
        };
        /// <summary>...off its middle, shares of its size.</summary>
        const float TouchAside = 0.26f, TouchUnder = 0.28f;
        /// <summary>How many pictures it shows: monitors lit on a console, tiles on a kiosk's screen (<see cref="MonitorRules.Count"/>).</summary>
        public int Shown => Mathf.Max(0, m_Count);
        /// <summary>The places of the lit monitors, left to right (<see cref="MonitorRules.Slots"/>).</summary>
        public IReadOnlyList<int> Slots => m_Slots;
        /// <summary>A map terminal: the floor on each of its pictures, lowest first (<see cref="MonitorRules.MapFloors"/>).</summary>
        public IReadOnlyList<int> MapFloors => m_Floors;

        static readonly Numbered<SecurityTerminal> s_ByIndex = new();

        void OnEnable()
        {
            s_All.Add(this);
            s_ByIndex.Put(Index, this);
        }

        void OnDisable()
        {
            s_All.Remove(this);
            s_ByIndex.Drop(Index, this);
            if (s_Feeding == this) s_Feeding = null;
        }

        public void Configure(int index, TerminalKind kind, bool kiosk = false)
        {
            s_ByIndex.Drop(Index, this);
            Index = index;
            if (isActiveAndEnabled) s_ByIndex.Put(Index, this);
            Kind = kind;
            // the door's terminal is a kiosk, never mistaken for the robots' console (and a map terminal with no desk to stand on)
            // a charging room's overload terminal is its own console: a screen showing the room and one power dial
            bool overload = kind == TerminalKind.Overload && Overload != null;
            bool access = !overload && (kind == TerminalKind.Doors || kiosk) && Access != null;
            OnKiosk = access || overload;
            if (Console != null) Console.SetActive(!access && !overload);
            if (Access != null) Access.SetActive(access);
            if (Overload != null) Overload.SetActive(overload);
            if (access && AccessScreens != null) Screens = AccessScreens;
            if (access && AccessPictures != null) Pictures = AccessPictures;
            if (overload)
            {
                Screens = OverloadScreens;
                Pictures = OverloadPictures;
                BindDial();
            }
            m_Shown = -1;
            m_Count = -1;
            LayOut();
            Show();
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SecurityTerminal.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            LayOut();
            Sound(); // (first: it times the overflow that Show reads — Off)
            Feed();
            Show();
            if (Kind == TerminalKind.Overload) PoseDial(Time.deltaTime);
        }

        /// <summary>The monitors its work needs lit, the rest dark (again when a camera more or less is in the house: they come with the robots).</summary>
        void LayOut()
        {
            if (Index < 0) return;
            int floors = ActiveLevel.Layout != null ? ActiveLevel.Layout.Floors : 1;
            int cameras = Kind == TerminalKind.Cameras ? Detector.CountOf(RobotKind.Camera) : 0;
            if (m_Count >= 0 && cameras == m_Cameras && floors == m_Storeys) return;
            m_Storeys = floors;
            m_Cameras = cameras;
            MonitorRules.MapFloors(floors, Mathf.Max(0, LevelLayout.FloorOf(transform.position.y)), m_Floors);
            Light(MonitorRules.Count(Kind, floors, cameras));
        }

        /// <summary>So many monitors lit, the rest dark.</summary>
        internal void Light(int count)
        {
            m_Count = count;
            m_Shown = -1;
            m_Slots.Clear();
            m_Slots.AddRange(MonitorRules.Slots(count));
            if (Monitors == null) return;
            for (int i = 0; i < Monitors.Length; i++)
                if (Monitors[i] != null && Monitors[i].activeSelf != m_Slots.Contains(i)) Monitors[i].SetActive(m_Slots.Contains(i));
            ShadowRests.StirParts(this);
        }

        /// <summary>
        /// Where the <paramref name="i"/>-th of its pictures lies: on a console the screen of its monitor, on a kiosk its
        /// tile of the one screen (<paramref name="centre"/> in the frame's space, <paramref name="size"/> in metres).
        /// </summary>
        public bool PictureFrame(int i, out Transform frame, out Vector3 centre, out Vector2 size)
        {
            frame = null;
            centre = Vector3.zero;
            size = Vector2.zero;
            if (i < 0 || i >= Shown) return false;
            if (Kind == TerminalKind.Overload)
            {
                if (OverloadFrame == null || i > 0) return false;
                frame = OverloadFrame;
                size = OverloadSize;
                return true;
            }
            if (OnKiosk)
            {
                if (KioskFrame == null) return false;
                var tile = MonitorRules.Tile(i, Shown);
                frame = KioskFrame;
                size = new Vector2(KioskSize.x * tile.width, KioskSize.y * tile.height);
                centre = new Vector3((tile.center.x - 0.5f) * KioskSize.x, (tile.center.y - 0.5f) * KioskSize.y, 0f);
                return true;
            }
            int slot = i < m_Slots.Count ? m_Slots[i] : -1;
            if (ScreenFrames == null || slot < 0 || slot >= ScreenFrames.Length || ScreenFrames[slot] == null) return false;
            frame = ScreenFrames[slot];
            size = ScreenSizes != null && slot < ScreenSizes.Length ? ScreenSizes[slot] : new Vector2(0.5f, 0.29f);
            return true;
        }

        /// <summary>
        /// For whoever works at its keyboard, its touch screen or its dial, from their own eyes: the look that has all its lit monitors and
        /// the hands on the keys, or the whole dial, in the picture (<see cref="MonitorRules.LookAt"/>).
        /// </summary>
        internal bool LookFrom(Vector3 eyes, float aspect, out Quaternion rotation, out float verticalFov)
        {
            rotation = Quaternion.identity;
            verticalFov = 0f;
            if (WorkedAt == null || !PictureCorners()) return false;
            for (int k = 0; k < 4 && !HasTouch; k++)
            {
                Vector2 corner = new((k & 1) == 0 ? -0.5f : 0.5f, k < 2 ? -0.5f : 0.5f);
                s_Corners.Add(HasKeys ? Keyboard.TransformPoint(new Vector3(corner.x * KeysSize.x, 0f, corner.y * KeysSize.y)) : DialFrame.TransformPoint(corner * DialSize));
            }
            if (HasTouch) MonitorRules.LookAt(eyes, s_Corners, aspect, out rotation, out verticalFov, MonitorRules.LookLeastKiosk);
            else MonitorRules.LookAt(eyes, s_Corners, aspect, out rotation, out verticalFov);
            return true;
        }

        /// <summary>The corners of all its lit pictures (<see cref="s_Corners"/>); false — it has none.</summary>
        bool PictureCorners()
        {
            s_Corners.Clear();
            for (int i = 0; i < Shown; i++)
            {
                if (!PictureFrame(i, out var frame, out var centre, out var size)) continue;
                for (int k = 0; k < 4; k++)
                    s_Corners.Add(frame.TransformPoint(centre + new Vector3((k & 1) == 0 ? -size.x / 2f : size.x / 2f, k < 2 ? -size.y / 2f : size.y / 2f, 0f)));
            }
            return s_Corners.Count > 0;
        }

        static readonly List<Vector3> s_Corners = new();

        readonly Texture[] m_Live = new Texture[MonitorRules.MaxMonitors];

        /// <summary>
        /// A picture drawn live for the <paramref name="i"/>-th of its pictures (the map terminal's floors, rendered by
        /// <see cref="UI.TerminalScreens"/>): it becomes that monitor's own screen texture (on a kiosk: its one screen); null — its kind's picture again.
        /// </summary>
        public void SetLive(int i, Texture picture)
        {
            if (i < 0 || i >= m_Live.Length || m_Live[i] == picture) return;
            m_Live[i] = picture;
            m_Shown = -1;
        }

        /// <summary>No live pictures any more: every monitor shows its kind's picture.</summary>
        public void ClearLive()
        {
            for (int i = 0; i < m_Live.Length; i++) SetLive(i, null);
        }

        /// <summary>Eyes here see its monitors live (near it, on its floor) — or the local player sits at it.</summary>
        public bool Live(Vector3 eye)
        {
            var me = LocalPlayer;
            if (me != null && me.UsingTerminal == this) return true;
            var to = eye - transform.position;
            return Mathf.Abs(to.y) < 2.6f && to.sqrMagnitude < LiveRange * LiveRange;
        }

        /// <summary>The eyes of the local player (null: none yet).</summary>
        public static Vector3? LocalEye()
        {
            var me = LocalPlayer;
            if (me == null) return null;
            return me.Camera != null ? me.Camera.transform.position : me.transform.position + Vector3.up * 1.6f;
        }

        static SecurityTerminal s_Feeding;

        /// <summary>
        /// Claims the shared feed pictures for this terminal (<paramref name="live"/>: the local player watches it), or lets
        /// them go: one terminal feeds at a time, and the one the player sits at takes them from one merely nearby.
        /// </summary>
        bool TakeFeed(bool live)
        {
            if (!live)
            {
                if (s_Feeding == this) s_Feeding = null;
                return false;
            }
            if (s_Feeding != null && s_Feeding != this)
            {
                var me = LocalPlayer;
                if (me == null || me.UsingTerminal != this) return false;
            }
            s_Feeding = this;
            return true;
        }
        int m_FeedStep = -1;
        float m_NextFeed;
        readonly List<Detector> m_Feeds = new();

        /// <summary>
        /// The camera terminal the local player watches: once a second each camera's picture is taken into its monitor's
        /// feed — the feed camera put at the lens and on for one frame, a camera a frame (cheap: small pictures, rarely).
        /// </summary>
        void Feed()
        {
            if (Kind == TerminalKind.Overload) { FeedRoom(); return; }
            if (FeedCamera == null || Feeds == null || Kind != TerminalKind.Cameras || OnKiosk || Index < 0) return;
            var eye = LocalEye();
            bool live = eye.HasValue && Live(eye.Value);
            if (!TakeFeed(live))
            {
                if (FeedCamera.enabled) FeedCamera.enabled = false;
                m_FeedStep = -1;
                return;
            }
            float now = Time.unscaledTime;
            if (m_FeedStep < 0)
            {
                if (now < m_NextFeed)
                {
                    if (FeedCamera.enabled) FeedCamera.enabled = false;
                    return;
                }
                m_NextFeed = now + FeedPeriod;
                m_FeedStep = 0;
                Targets(TerminalKind.Cameras, transform.position, m_Feeds);
                // the cameras' rooms drawn for their pictures, before the first is taken (one a frame from the next)
                if (ActiveLevel.Layout is { } l)
                    foreach (var watched in m_Feeds)
                        if (watched != null && l.RoomAt(watched.Position) is { } seen) RoomCulling.Watch(seen.Id, Time.time);
                // (the first picture next frame: the culling puts the rooms back on their renderers at its tick)
                if (FeedCamera.enabled) FeedCamera.enabled = false;
                return;
            }
            int n = Mathf.Min(m_Feeds.Count, Mathf.Min(Feeds.Length, Shown));
            while (m_FeedStep < n && (m_Feeds[m_FeedStep] == null || Feeds[m_FeedStep] == null)) m_FeedStep++;
            if (m_FeedStep >= n)
            {
                FeedCamera.enabled = false;
                m_FeedStep = -1;
                return;
            }
            var d = m_Feeds[m_FeedStep];
            var pivot = d is SecurityCamera cam && cam.Pivot != null ? cam.Pivot : d.transform;
            // just in front of the lens: the camera's own housing and glow stay behind the picture
            FeedCamera.transform.SetPositionAndRotation(d.Position + pivot.forward * 0.4f, pivot.rotation);
            FeedCamera.targetTexture = Feeds[m_FeedStep];
            FeedCamera.enabled = true;
            m_FeedStep++;
        }

        int m_Charges = -1, m_Open = -1;

        /// <summary>What a terminal says when its work is done (every peer, from the replicated state; not on the first look at it).</summary>
        void Sound()
        {
            if (Index < 0) return;
            var bank = Audio.Sfx.Bank;
            var at = transform.position + Vector3.up * 1.1f;
            if (Kind == TerminalKind.Hacking)
            {
                int charges = Charges;
                if (m_Charges >= 0 && charges < m_Charges) Audio.Sfx.At(bank == null ? null : bank.TerminalHackDone, at, 0.9f, Audio.Sfx.Group.Items);
                m_Charges = charges;
            }
            else if (Kind == TerminalKind.Overload)
            {
                int burnt = Spent ? 1 : 0;
                if (m_Open == 0 && burnt == 1)
                {
                    // the overflow, seen happen: the room's picture stays on a few seconds, then it dies — and burns
                    m_BrokeAt = Time.time;
                    Audio.Sfx.At(bank == null ? null : bank.StunBlast, at, 1f, Audio.Sfx.Group.Items);
                }
                m_Open = burnt;
            }
            else if (Kind == TerminalKind.Doors)
            {
                int open = Spent ? 1 : 0;
                if (m_Open == 0 && open == 1)
                {
                    Audio.Sfx.At(bank == null ? null : bank.TerminalGranted, at, 1f, Audio.Sfx.Group.Items);
                    // …and the door itself, rooms away: its bolts
                    var door = AutoDoor.StorageDoor;
                    if (door != null) Audio.Sfx.At(bank == null ? null : bank.UnlockUnit, door.transform.position + Vector3.up * 1.2f, 1f, Audio.Sfx.Group.Items, 0.8f);
                }
                m_Open = open;
            }
        }

        // ------------------------------------------------------------------ the overload terminal

        float m_BrokeAt = float.NegativeInfinity;   // when we saw it overflow (−∞: it already had when the house came)
        bool m_Burning;
        int m_LocalLevel = -1;
        float m_LocalUntil;
        Pose? m_View;

        /// <summary>Its power dial's setting (<see cref="ChargePower"/>: 0 … 20 for 0 … 200 %) as the server has it.</summary>
        public int Level => Kind == TerminalKind.Overload ? ChargePower.LevelOf(World.State.Opened, Index) : ChargePower.Default;

        /// <summary>The setting it shows: the player at it sees their own turn at once, before the server's comes back.</summary>
        public int ShownLevel => Time.time < m_LocalUntil && !Spent ? m_LocalLevel : Level;

        /// <summary>The local player turned its dial to <paramref name="level"/> (the request is on its way).</summary>
        public void PreviewLevel(int level)
        {
            m_LocalLevel = Mathf.Clamp(level, 0, ChargePower.Steps);
            m_LocalUntil = Time.time + 1f;
        }

        /// <summary>An overload terminal dead after its overflow: dark, nothing to sit at (a few seconds after it, the room's picture still on).</summary>
        public bool Off => Kind == TerminalKind.Overload && Spent
            && Time.time - m_BrokeAt >= Configs.Tuning.Level.Security.Charging.OverflowOffDelay;

        /// <summary>Its lamps and screen: the room's live picture while watched, dim at rest, black once dead — and on fire then.</summary>
        void ShowOverload()
        {
            bool off = Off;
            if (off && !m_Burning)
            {
                m_Burning = true;
                if (FirePrefab != null && m_BrokeAt > float.NegativeInfinity)
                {
                    var fire = Instantiate(FirePrefab, transform.position + Vector3.up * 0.9f, transform.rotation, transform);
                    fire.Ignite(Configs.Tuning.Level.Security.Charging.OverflowFireTime, Index);
                    Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.StunBlast : null, transform.position + Vector3.up, 0.9f, Audio.Sfx.Group.Items);
                }
            }
            var c = off ? Color.black : Spent ? DoorsColor : OverloadColor;
            Screens.GetPropertyBlock(m_Block);
            m_Block.SetColor(BaseColorId, off ? new Color(0.03f, 0.03f, 0.035f) : c);
            m_Block.SetColor(EmissionId, c * (off ? 0f : 1.6f));
            Screens.SetPropertyBlock(m_Block);
            if (off) Paint(Pictures, Texture2D.whiteTexture, new Color(0.02f, 0.02f, 0.025f), true, 1f, 0f);
            else if (s_Feeding == this && Feeds != null && Feeds.Length > 0 && Feeds[0] != null) Paint(Pictures, Feeds[0], Color.white, false, 0.25f, 1.1f);
            else Paint(Pictures, Texture2D.whiteTexture, OverloadColor * 0.3f, true, 1f, 0.4f); // (nobody watching: a dim glow, no picture)
        }

        /// <summary>
        /// Its screen while the local player watches it (sits at it, or stands near): the charging room's picture, taken
        /// again every <see cref="ChargingSettings.FeedPeriod"/> from high in its corner (<see cref="ChargePower.View"/>).
        /// </summary>
        void FeedRoom()
        {
            if (FeedCamera == null || Feeds == null || Feeds.Length == 0 || Feeds[0] == null || Index < 0) return;
            var eye = LocalEye();
            bool live = eye.HasValue && Live(eye.Value) && !Off;
            if (!TakeFeed(live))
            {
                if (FeedCamera.enabled) FeedCamera.enabled = false;
                return;
            }
            // its room drawn while watched (the culling hides the furniture of rooms the player does not see into)
            if (ActiveLevel.Layout is { } l && l.OverloadRooms.TryGetValue(Index, out int shown)) RoomCulling.Watch(shown, Time.time);
            if (FeedCamera.enabled) { FeedCamera.enabled = false; return; } // (on for one frame)
            float now = Time.unscaledTime;
            if (now < m_NextFeed) return;
            m_NextFeed = now + Configs.Tuning.Level.Security.Charging.FeedPeriod;
            if (m_View == null)
            {
                var layout = ActiveLevel.Layout;
                if (layout == null || !layout.OverloadRooms.TryGetValue(Index, out int room)) return;
                m_View = ChargePower.View(layout, room);
            }
            if (ActiveLevel.Layout is { } lay && lay.OverloadRooms.TryGetValue(Index, out int its) && !RoomCulling.Shows(its)) { m_NextFeed = 0f; return; } // (its furniture not back yet)
            FeedCamera.transform.SetPositionAndRotation(m_View.Value.position, m_View.Value.rotation);
            FeedCamera.targetTexture = Feeds[0];
            FeedCamera.enabled = true;
        }

        /// <summary>The dial's parts (the knob, its line: every part named …Dial…), each as it sits at 100 %.</summary>
        readonly List<(Transform t, Vector3 pos, Quaternion rot)> m_Dial = new();
        Transform m_DialParent;
        Vector3 m_Pivot, m_Axis;
        float m_DialShown = float.NaN;

        void BindDial()
        {
            m_Dial.Clear();
            m_DialParent = null;
            bool any = false;
            var b = new Bounds();
            if (Overload == null) return;
            foreach (var r in Overload.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.name.Contains("Dial")) continue;
                m_DialParent ??= r.transform.parent;
                m_Dial.Add((r.transform, r.transform.localPosition, r.transform.localRotation));
                if (!r.name.StartsWith("Body")) continue; // (the knob, not its line, gives the middle)
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            if (m_DialParent == null || !any) { m_Dial.Clear(); return; }
            m_Pivot = m_DialParent.InverseTransformPoint(b.center);
            m_Axis = m_DialParent.InverseTransformDirection(transform.forward);
            m_DialShown = float.NaN;
        }

        /// <summary>The middle of the dial's knob, of its face (world), and its axis out of the panel: where a hand takes it.</summary>
        internal Vector3 KnobPoint => DialFrame.position;
        internal Vector3 KnobOutward => -DialFrame.forward;
        /// <summary>The knob's radius, metres (terminals.py overload_terminal_parts: without the skirt behind it).</summary>
        internal const float KnobRadius = 0.048f;
        /// <summary>How far the knob is turned as it is seen now, a share of a whole turn, the way a safe's dial counts it (<see cref="Player.HumanMath.DialRoll"/>).</summary>
        internal float KnobTurn => -ChargePower.Angle(float.IsNaN(m_DialShown) ? ShownLevel : m_DialShown) / 360f;
        /// <summary>The knob is not at its setting yet: it turns, or waits for the hand.</summary>
        internal bool KnobTurns => !float.IsNaN(m_DialShown) && m_DialShown != ShownLevel;

        bool m_HandComes, m_HandOn;  // since the dial was last posed: somebody who works it has no hand on it yet; somebody's hand is on it
        bool m_HandWalks;            // …and they are not within their arm's reach of it yet
        float m_HandWaited, m_WalkWaited; // the knob has waited for the hand so long, and for the one it belongs to to walk up, seconds

        /// <summary>
        /// Told every frame by a body that works the dial, whether its hand is <paramref name="on"/> the knob, or it still <paramref name="walks"/> up to it: the
        /// knob does not turn by itself under a hand on its way — but it waits <see cref="HandWait"/> at most, the walk up aside (<see cref="WalkWait"/>), and for
        /// nobody else once a hand is on it.
        /// </summary>
        internal void HandAtKnob(bool on, bool walks = false)
        {
            m_HandOn |= on;
            m_HandComes |= !on;
            m_HandWalks |= walks;
        }

        const float HandWait = 0.8f, WalkWait = 2.5f;

        /// <summary>The dial turns to the setting it shows, as a hand turns it (<see cref="ChargePower.Turned"/>; a remote player's turns come a step at a time).</summary>
        internal void PoseDial(float dt)
        {
            bool waits = m_HandComes && !m_HandOn;
            bool walks = m_HandWalks;
            m_HandComes = m_HandOn = m_HandWalks = false;
            if (m_Dial.Count == 0) return;
            int target = ShownLevel;
            float was = m_DialShown;
            if (!walks) m_WalkWaited = 0f; // (once for a walk up: whoever cannot get to it turns it all the same)
            if (was == target) m_HandWaited = 0f;
            else if (waits && (walks ? (m_WalkWaited += dt) < WalkWait : (m_HandWaited += dt) < HandWait)) return;
            m_DialShown = float.IsNaN(was) ? target : ChargePower.Turned(was, target, dt);
            if (was == m_DialShown) return;
            // clockwise seen from the front: a positive turn about the axis out of the panel (toward the one looking: left-handed)
            var turn = Quaternion.AngleAxis(ChargePower.Angle(m_DialShown), m_Axis);
            foreach (var (part, pos, rot) in m_Dial)
                if (part != null) part.SetLocalPositionAndRotation(m_Pivot + turn * (pos - m_Pivot), turn * rot);
            ShadowRests.StirParts(this);
        }

        void Show()
        {
            int state = ((int)Kind * 2 + (Spent ? 1 : 0)) | (Shown << 4)
                | (Kind == TerminalKind.Overload && Off ? 1 << 8 : 0) | (s_Feeding == this ? 1 << 9 : 0);
            if (state == m_Shown || Screens == null) return;
            m_Shown = state;
            m_Block ??= new MaterialPropertyBlock();
            if (Kind == TerminalKind.Overload)
            {
                ShowOverload();
                return;
            }
            // the door's station never goes dark: red while the storeroom is locked, green — its picture the open doorway — once it is not
            bool open = Spent && Kind == TerminalKind.Doors, dim = Spent && !open;
            var c = open ? DoorsOpenColor : dim ? SpentColor : Kind switch
            {
                TerminalKind.Cameras => CamerasColor, TerminalKind.Doors => DoorsColor, TerminalKind.Map => MapColor, TerminalKind.Overload => OverloadColor, _ => HackingColor,
            };
            Screens.GetPropertyBlock(m_Block);
            m_Block.SetColor(BaseColorId, c);
            m_Block.SetColor(EmissionId, c * (dim ? 0.3f : 1.6f));
            Screens.SetPropertyBlock(m_Block);
            var picture = Kind switch
            {
                TerminalKind.Cameras => CamerasPicture, TerminalKind.Doors => open && DoorsOpenPicture != null ? DoorsOpenPicture : DoorsPicture,
                TerminalKind.Map => MapPicture, _ => HackingPicture,
            };
            if (OnKiosk || MonitorScreens == null || MonitorScreens.Length == 0)
            {
                if (m_Live[0] != null) Paint(Pictures, m_Live[0], Color.white, false, 0.25f, 1f);
                else Paint(Pictures, picture, c, dim);
                return;
            }
            // the console: its kind's picture on each lit monitor (the hacking list lies over it on a canvas); the camera
            // terminal shows its feeds instead, a camera a monitor, and the map terminal its floors drawn live — in their own colours
            for (int k = 0; k < m_Slots.Count; k++)
            {
                int slot = m_Slots[k];
                if (slot >= MonitorScreens.Length) continue;
                bool feed = Kind == TerminalKind.Cameras && s_Feeding == this && FeedCamera != null && Feeds != null && k < Feeds.Length && Feeds[k] != null;
                if (feed) Paint(MonitorScreens[slot], Feeds[k], Color.white, false, 0.25f, 1.1f);
                else if (m_Live[k] != null) Paint(MonitorScreens[slot], m_Live[k], Color.white, false, 0.25f, 1f);
                else Paint(MonitorScreens[slot], picture, c, dim);
            }
        }

        void Paint(Renderer screen, Texture picture, Color c, bool dim, float baseShare = 0.35f, float glow = 1.3f)
        {
            if (screen == null) return;
            screen.GetPropertyBlock(m_Block);
            if (picture != null)
            {
                m_Block.SetTexture(BaseMapId, picture);
                m_Block.SetTexture(EmissionMapId, picture);
            }
            m_Block.SetColor(BaseColorId, c * baseShare);
            m_Block.SetColor(EmissionId, c * (dim ? 0.25f : glow));
            screen.SetPropertyBlock(m_Block);
        }
        /// <summary>Where the player looks at it from: the side of the desk with the keyboard.</summary>
        public Vector3 Front => transform.position + transform.forward * 0.4f;

        /// <summary>The terminal a player can use from here (same floor, nothing in between), or null.</summary>
        public static SecurityTerminal Near(Vector3 player, Vector3 hands, float reach = Reach, Player.Aim? aim = null)
            => ReachSearch.Nearest<SecurityTerminal>(player, hands, reach, aim);

        bool IReachTarget.CanReach(Vector3 player) => Index >= 0;
        (Vector3, Vector3, float) IReachTarget.AimSpan => (transform.position + Vector3.up * 0.6f, transform.position + Vector3.up * 1.3f, 0.55f);
        Vector3 IReachTarget.ReachPoint => transform.position + Vector3.up * ReachSearch.Middle;
        float IReachTarget.MaxReach => float.PositiveInfinity;
        Transform IReachTarget.ReachRoot => transform;
        Vector3? IReachTarget.HandsTo => transform.position + Vector3.up * 0.9f;

        /// <summary>The terminal with this index in the house, or null.</summary>
        public static SecurityTerminal Find(int index) => s_ByIndex.Of(index);

        /// <summary>
        /// What the terminal shows: the cameras nearest first (camera terminal, seen through them), or a list of every robot
        /// and device in the house but the cameras, hacked ones too, by kind — not by distance: the list tells nothing of where
        /// they are (hacking terminal). Pure apart from reading the detectors' positions.
        /// </summary>
        public static void Targets(TerminalKind kind, Vector3 from, List<Detector> into)
        {
            into.Clear();
            foreach (var d in Detector.All)
            {
                bool camera = d.Kind == RobotKind.Camera;
                // the cameras have a terminal of their own: the hacking one lists the robots and the other devices
                if (kind == TerminalKind.Cameras ? camera : !camera) into.Add(d);
            }
            if (kind == TerminalKind.Cameras)
            {
                s_SortFrom = from; // (read by the cached comparison at once: a lambda over `from` would be made anew each call)
                into.Sort(s_NearestFirst);
            }
            else into.Sort(s_HackListOrder);
        }

        static Vector3 s_SortFrom;
        static readonly System.Comparison<Detector> s_NearestFirst = (a, b) => (a.Position - s_SortFrom).sqrMagnitude.CompareTo((b.Position - s_SortFrom).sqrMagnitude);
        static readonly System.Comparison<Detector> s_HackListOrder = HackListOrder;

        /// <summary>The hacking terminal's list order: by kind, then by network id (stable, and nothing about distance).</summary>
        public static int HackListOrder(Detector a, Detector b)
        {
            int k = ((int)a.Kind).CompareTo((int)b.Kind);
            return k != 0 ? k : a.NetId.CompareTo(b.NetId);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_ByIndex.Clear();
            s_Corners.Clear();
            s_Feeding = default;
            s_SortFrom = default;
        }
    }
}
