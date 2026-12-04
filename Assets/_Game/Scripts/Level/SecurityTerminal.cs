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
    /// the HUD, the eyes go to the monitors — <see cref="ViewPose"/>); the server counts the hacks (<see cref="Game.GameManager"/>).
    /// </summary>
    public class SecurityTerminal : MonoBehaviour, IReachTarget
    {
        public static readonly List<SecurityTerminal> All = new();

        /// <summary>Stand this close (metres, horizontally) to use it.</summary>
        public const float Reach = 1.7f;
        /// <summary>The camera terminal's monitors take a new picture this often, seconds (one camera a frame).</summary>
        public const float FeedPeriod = 1f;
        /// <summary>Its monitors live (pictures taken, maps drawn) only for eyes this close, metres.</summary>
        public const float LiveRange = 9f;
        /// <summary>The eyes come no nearer to its monitors than this, metres.</summary>
        const float NearestView = 0.45f;

        [Tooltip("The glowing screens (kept out of the merged furniture by their property block).")]
        public Renderer Screens;
        [Tooltip("The robots' control console (hacking, cameras) and the storage door's access kiosk: the one for its kind shows.")]
        public GameObject Console, Access;
        [Tooltip("The kiosk's screen and beacon.")]
        public Renderer AccessScreens;
        [Tooltip("The kiosk's screen (EyeScreen: UVs 0..1): the kind's picture. (The console's monitors have their own: MonitorScreens.)")]
        public Renderer Pictures, AccessPictures;
        [Tooltip("What the screens show (Tools/Art/generate_screens.py): the camera feeds, hacking, the door's access, the floor plan.")]
        public Texture2D CamerasPicture, HackingPicture, DoorsPicture, MapPicture;
        [Tooltip("The door's station once the storeroom is unlocked: the doorway open, the padlock off.")]
        public Texture2D DoorsOpenPicture;

        [Header("Monitors (MonitorRules: 0..2 on the desk left to right as the operator sees them, 3..5 over them)")]
        [Tooltip("Each monitor (case, stand, screen): only those the terminal uses show.")]
        public GameObject[] Monitors;
        [Tooltip("Each monitor's screen (UVs 0..1): the kind's picture, or a camera's feed.")]
        public Renderer[] MonitorScreens;
        [Tooltip("Each screen's middle: +Z into the screen, X to the operator's right (a world-space canvas lies on it).")]
        public Transform[] ScreenFrames;
        [Tooltip("Each screen's size, metres.")]
        public Vector2[] ScreenSizes;
        [Tooltip("The kiosk's screen, the same way (a map terminal standing as a kiosk shows its floors side by side on it).")]
        public Transform KioskFrame;
        public Vector2 KioskSize;
        [Tooltip("Where the seated operator's eyes are: every monitor of the console is turned to face them, the view goes there.")]
        public Transform SeatEye;
        [Tooltip("Takes the camera terminal's pictures: put where a camera's lens is and on for a frame, into its feed.")]
        public Camera FeedCamera;
        [Tooltip("The camera terminal's pictures, one per monitor (shared by every camera terminal: the one watched draws them).")]
        public RenderTexture[] Feeds;

        public int Index { get; private set; } = -1;
        public TerminalKind Kind { get; private set; }
        public int Charges => Kind == TerminalKind.Hacking ? World.State.TerminalCharges(Index) : 0;
        /// <summary>Nothing left to do: a hacking terminal out of charges, a door terminal whose door is open.</summary>
        public bool Spent => Kind == TerminalKind.Hacking ? Charges <= 0 : Kind == TerminalKind.Doors && (AutoDoor.StorageDoor?.TerminalOpen ?? true);

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), EmissionMapId = Shader.PropertyToID("_EmissionMap");
        static readonly Color CamerasColor = new(0.3f, 1f, 0.45f), HackingColor = new(0.3f, 0.65f, 1f),
            MapColor = new(1f, 0.72f, 0.25f), SpentColor = new(0.25f, 0.27f, 0.3f);
        /// <summary>The storeroom locked and open: the same on its station and over its door (<see cref="AutoDoor.Pictures"/>).</summary>
        public static readonly Color DoorsColor = new(1f, 0.25f, 0.15f), DoorsOpenColor = new(0.3f, 1f, 0.45f);

        MaterialPropertyBlock m_Block;
        int m_Shown = -1;
        int m_Count = -1, m_Cameras = -1;
        float m_NextCount;
        readonly List<int> m_Slots = new(), m_Floors = new();

        /// <summary>Standing as a kiosk (the door's station, or a map terminal with no desk): one screen, no monitors.</summary>
        public bool OnKiosk { get; private set; }
        /// <summary>How many pictures it shows: monitors lit on a console, tiles on a kiosk's screen (<see cref="MonitorRules.Count"/>).</summary>
        public int Shown => Mathf.Max(0, m_Count);
        /// <summary>The places of the lit monitors, left to right (<see cref="MonitorRules.Slots"/>).</summary>
        public IReadOnlyList<int> Slots => m_Slots;
        /// <summary>A map terminal: the floor on each of its pictures, lowest first (<see cref="MonitorRules.MapFloors"/>).</summary>
        public IReadOnlyList<int> MapFloors => m_Floors;

        void OnEnable() => All.Add(this);

        void OnDisable()
        {
            All.Remove(this);
            if (s_Feeding == this) s_Feeding = null;
        }

        public void Configure(int index, TerminalKind kind, bool kiosk = false)
        {
            Index = index;
            Kind = kind;
            // the door's terminal is a kiosk, never mistaken for the robots' console (and a map terminal with no desk to stand on)
            bool access = (kind == TerminalKind.Doors || kiosk) && Access != null;
            OnKiosk = access;
            if (Console != null) Console.SetActive(!access);
            if (Access != null) Access.SetActive(access);
            if (access && AccessScreens != null) Screens = AccessScreens;
            if (access && AccessPictures != null) Pictures = AccessPictures;
            m_Shown = -1;
            m_Count = -1;
            LayOut();
            Show();
        }

        void Update()
        {
            LayOut();
            Show();
            Sound();
            Feed();
        }

        /// <summary>The monitors its work needs lit, the rest dark (re-counted twice a second: the cameras come with the robots).</summary>
        void LayOut()
        {
            if (Index < 0 || (Time.unscaledTime < m_NextCount && m_Count >= 0)) return;
            m_NextCount = Time.unscaledTime + 0.5f;
            int floors = ActiveLevel.Layout != null ? ActiveLevel.Layout.Floors : 1;
            int cameras = 0;
            if (Kind == TerminalKind.Cameras)
                foreach (var d in Detector.All) if (d.Kind == RobotKind.Camera) cameras++;
            int count = MonitorRules.Count(Kind, floors, cameras);
            if (count == m_Count && cameras == m_Cameras) return;
            m_Count = count;
            m_Cameras = cameras;
            m_Shown = -1;
            m_Slots.Clear();
            m_Slots.AddRange(MonitorRules.Slots(count));
            MonitorRules.MapFloors(floors, Mathf.Max(0, LevelLayout.FloorOf(transform.position.y)), m_Floors);
            if (Monitors == null) return;
            for (int i = 0; i < Monitors.Length; i++)
                if (Monitors[i] != null && Monitors[i].activeSelf != m_Slots.Contains(i)) Monitors[i].SetActive(m_Slots.Contains(i));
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
        /// Where the eyes go to see all its lit monitors comfortably (a camera of this vertical field of view and aspect):
        /// straight in front of them, at the distance that fits them with a little air (<see cref="MonitorRules.FitDistance"/>).
        /// </summary>
        public bool ViewPose(float verticalFov, float aspect, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            s_Corners.Clear();
            for (int i = 0; i < Shown; i++)
            {
                if (!PictureFrame(i, out var frame, out var centre, out var size)) continue;
                for (int k = 0; k < 4; k++)
                    s_Corners.Add(frame.TransformPoint(centre + new Vector3((k & 1) == 0 ? -size.x / 2f : size.x / 2f, k < 2 ? -size.y / 2f : size.y / 2f, 0f)));
            }
            if (s_Corners.Count == 0) return false;
            var middle = Vector3.zero;
            foreach (var c in s_Corners) middle += c;
            middle /= s_Corners.Count;
            // from the seat the monitors are turned to (a console's SeatEye; the kiosk: straight in front of it, a little above)
            bool seat = SeatEye != null && !OnKiosk;
            var toEye = seat ? (SeatEye.position - middle).normalized : (transform.forward + Vector3.up * 0.08f).normalized;
            var inverse = Quaternion.Inverse(Quaternion.LookRotation(-toEye, Vector3.up));
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            foreach (var c in s_Corners)
            {
                Vector2 local = inverse * (c - middle);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            // (one monitor alone fills the view from a hand's breadth: not nearer than a seat at the desk)
            float distance = Mathf.Max(NearestView, MonitorRules.FitDistance((max.x - min.x) / 2f, (max.y - min.y) / 2f, verticalFov, aspect));
            position = middle + toEye * distance;
            rotation = Quaternion.LookRotation(middle - position, Vector3.up);
            return true;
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
            var me = Player.PlayerController.Local;
            if (me != null && me.UsingTerminal == this) return true;
            var to = eye - transform.position;
            return Mathf.Abs(to.y) < 2.6f && to.sqrMagnitude < LiveRange * LiveRange;
        }

        /// <summary>The eyes of the local player (null: none yet).</summary>
        public static Vector3? LocalEye()
        {
            var me = Player.PlayerController.Local;
            if (me == null) return null;
            return me.Camera != null ? me.Camera.transform.position : me.transform.position + Vector3.up * 1.6f;
        }

        static SecurityTerminal s_Feeding;
        int m_FeedStep = -1;
        float m_NextFeed;
        readonly List<Detector> m_Feeds = new();

        /// <summary>
        /// The camera terminal the local player watches: once a second each camera's picture is taken into its monitor's
        /// feed — the feed camera put at the lens and on for one frame, a camera a frame (cheap: small pictures, rarely).
        /// </summary>
        void Feed()
        {
            if (FeedCamera == null || Feeds == null || Kind != TerminalKind.Cameras || OnKiosk || Index < 0) return;
            var eye = LocalEye();
            bool live = eye.HasValue && Live(eye.Value);
            if (!live || (s_Feeding != null && s_Feeding != this))
            {
                if (s_Feeding == this) s_Feeding = null;
                if (FeedCamera.enabled) FeedCamera.enabled = false;
                m_FeedStep = -1;
                return;
            }
            s_Feeding = this;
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

        void Show()
        {
            int state = ((int)Kind * 2 + (Spent ? 1 : 0)) | (Shown << 4);
            if (state == m_Shown || Screens == null) return;
            m_Shown = state;
            m_Block ??= new MaterialPropertyBlock();
            // the door's station never goes dark: red while the storeroom is locked, green — its picture the open doorway — once it is not
            bool open = Spent && Kind == TerminalKind.Doors, dim = Spent && !open;
            var c = open ? DoorsOpenColor : dim ? SpentColor : Kind switch
            {
                TerminalKind.Cameras => CamerasColor, TerminalKind.Doors => DoorsColor, TerminalKind.Map => MapColor, _ => HackingColor,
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
                bool feed = Kind == TerminalKind.Cameras && FeedCamera != null && Feeds != null && k < Feeds.Length && Feeds[k] != null;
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
            => ReachSearch.Nearest(All, player, hands, reach, aim);

        bool IReachTarget.CanReach(Vector3 player) => Index >= 0;
        (Vector3, Vector3, float) IReachTarget.AimSpan => (transform.position + Vector3.up * 0.6f, transform.position + Vector3.up * 1.3f, 0.55f);
        Vector3 IReachTarget.ReachPoint => transform.position + Vector3.up * ReachSearch.Middle;
        float IReachTarget.MaxReach => float.PositiveInfinity;
        Transform IReachTarget.ReachRoot => transform;
        Vector3? IReachTarget.HandsTo => transform.position + Vector3.up * 0.9f;

        public static SecurityTerminal Find(int index)
        {
            foreach (var t in All) if (t.Index == index) return t;
            return null;
        }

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
            if (kind == TerminalKind.Cameras) into.Sort((a, b) => (a.Position - from).sqrMagnitude.CompareTo((b.Position - from).sqrMagnitude));
            else into.Sort(HackListOrder);
        }

        /// <summary>The hacking terminal's list order: by kind, then by network id (stable, and nothing about distance).</summary>
        public static int HackListOrder(Detector a, Detector b)
        {
            int k = ((int)a.Kind).CompareTo((int)b.Kind);
            return k != 0 ? k : a.NetId.CompareTo(b.NetId);
        }
    }
}
