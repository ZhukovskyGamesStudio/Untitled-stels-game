using System.Collections.Generic;
using Stealth.Enemies;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A door in a doorway: sliding leaves (<see cref="PanelA"/>/<see cref="PanelB"/>) or leaves on hinges (<see cref="Swing"/>,
    /// <see cref="SwingB"/>; <see cref="DoorRules"/> decides the kind, the way it opens and the hinges' jamb). Players open and shut it
    /// with E (<see cref="DoorHandle"/>), a robot opens it after a moment at it and it shuts behind the robot: the server keeps the
    /// door's word (<see cref="State"/>, <see cref="DoorState"/>) and every peer moves the leaves by it. With
    /// <see cref="DoorSettings.Automatic"/> it opens by itself when a player or a robot is close and closes behind them, as it used to.
    /// A door-and-a-half opens its narrow leaf only for robots (<see cref="SecondForRobots"/>: they need the width); a both-ways
    /// door swings away from whoever comes (<see cref="BothWays"/>). A closed door blocks
    /// vision (robots, cameras) but is ignored by the navmesh, so robots path through and open it on arrival
    /// (<see cref="RobotController"/> waits at a shut one); only the vault's is a barrier to them (<see cref="Barrier"/>).
    /// The server's state is what sensors use.
    /// A locked door (<see cref="LevelLayout.LockedDoors"/>) opens only for robots until a player hacks its lock
    /// (hold E; the server keeps the list of unlocked doors, <see cref="World"/>): a padlock people left is picked, the robots'
    /// electronic unit on the leaf is hacked (<see cref="LockKind"/>; its window and the lamps over the door: red, then green).
    /// A key door (<see cref="LevelLayout.KeyDoors"/>) cannot be hacked: it opens with a key block (<see cref="KeyLock"/>),
    /// its lamp is amber. The storage room's door (<see cref="LevelLayout.StorageDoor"/>) is locked unless: the door terminal
    /// unlocked it (for good); a worker is at the door or in the room (it lets them through — a player may slip in behind
    /// one — and locks again once no worker is left inside); a player inside held E at it (<see cref="World"/>: until
    /// no player is in the room or at the door any more).
    /// </summary>
    public class AutoDoor : MonoBehaviour, IReachTarget
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Stealth.Game.StorageBot TheStorageBot => Stealth.Game.StorageBot.Active;

        public const float OpenRadius = 2.3f;
        public const float SlideTime = 0.35f;
        /// <summary>Seconds the vault's door takes to swing open.</summary>
        public const float VaultSwingTime = 2.6f;
        /// <summary>Seconds the vault door's wheel spins (drawing the bolts) before the door moves, and how many turns.</summary>
        public const float VaultSpinTime = 1.8f, VaultWheelTurns = 1.5f;

        static readonly List<AutoDoor> s_All = new();
        public static readonly Registry<AutoDoor> All = new(s_All);
        static readonly Numbered<AutoDoor> s_ByIndex = new();
        static readonly List<AutoDoor> s_Busy = new();

        /// <summary>The door with this index in the house, or null (none, or a negative index).</summary>
        public static AutoDoor ByIndex(int index) => s_ByIndex.Of(index);

        /// <summary>Server: the doors something happens at — open, or a robot at one. Every other stays shut by itself.</summary>
        internal static readonly Registry<AutoDoor> Busy = new(s_Busy);

        [SerializeField] internal Transform PanelA, PanelB;
        [Tooltip("A door on a hinge instead of sliding panels (the vault's round door, the street doors): turns by SwingAngle when open.")]
        [SerializeField] internal Transform Swing;
        [Tooltip("The second leaf of a double swing door: turns the other way (by −SwingAngle).")]
        [SerializeField] internal Transform SwingB;
        [Tooltip("A door-and-a-half: the narrow second leaf opens only for robots (players pass the main leaf; robots need the whole width).")]
        [SerializeField] internal bool SecondForRobots;
        [Tooltip("The leaves swing either way, away from whoever comes (the hospital's corridor doors); hinged in the wall's middle.")]
        [SerializeField] internal bool BothWays;
        [Tooltip("What the door sounds like when it opens and shuts.")]
        [SerializeField] internal DoorSound Sound = DoorSound.Slide;
        [Tooltip("A flat's entry door: its number on the plate on the landing's face (set by the level builder), or empty.")]
        [SerializeField] internal UnityEngine.UI.Text Number;
        [SerializeField] internal float SwingAngle = 90f;
        [Tooltip("Seconds a swing door takes to open (the vault's: VaultSwingTime).")]
        [SerializeField] internal float SwingTime = VaultSwingTime;
        [Tooltip("The vault door's wheel (pivot on the disc's axis, local Z): spins before the door swings.")]
        [SerializeField] internal Transform Wheel;
        /// <summary>How far the vault's wheel has been turned, degrees.</summary>
        internal float WheelTurned => VaultWheelTurns * 360f * Mathf.SmoothStep(0f, 1f, m_Spin);
        [Tooltip("Padlocks on both faces, hung on the panels' seam: shown while a hackable lock holds the door.")]
        [SerializeField] internal Transform[] Padlocks;
        [Tooltip("The robots' electronic lock on both faces of the main leaf: shown on doors with such a lock, also once it is hacked.")]
        [SerializeField] internal GameObject[] LockUnits;
        [Tooltip("The units' status windows: red while locked, green once hacked.")]
        [SerializeField] internal Renderer[] UnitLamps;
        [Tooltip("The storage room's door: the picture on its sign, both sides — the same its terminal shows, locked and open — or empty.")]
        [SerializeField] internal Renderer[] Pictures;
        [SerializeField] internal Texture2D LockedPicture, OpenPicture;
        [Tooltip("The lamps' and the sign pictures' materials by the lock's state (shared, built by the asset builder): swapped, " +
                 "not tinted by a property block — a block takes a renderer out of the SRP Batcher. Empty: the old tint by block.")]
        [SerializeField] internal Material LampLocked, LampOpen, LampKey, PictureLocked, PictureOpen;
        [Tooltip("Parts that are the wall itself (the corners round the vault's round door): dressed in the style's wall finish by StyleDecor.")]
        [SerializeField] internal MeshRenderer[] WallParts;
        [Tooltip("The collider of the main leaf (or panel A), on the leaf itself: it moves with it (DoorLeaf).")]
        [SerializeField] internal Collider Leaf;
        [Tooltip("The collider of the second leaf (or panel B); empty on a door of one leaf (the vault's).")]
        [SerializeField] internal Collider LeafB;
        [Tooltip("The vault's door: carves its doorway out of the navmesh until a player has opened it (robots do not walk through it), or empty.")]
        [SerializeField] internal UnityEngine.AI.NavMeshObstacle Barrier;
        [SerializeField] internal float Width = LevelMetrics.DoorWidth;
        [Tooltip("Lock lamps on both sides above the door (shown only on locked doors).")]
        [SerializeField] internal Renderer[] LockLamps;

        /// <summary>Hold E this close to the door to hack its lock.</summary>
        public const float HackReach = 1.9f;

        /// <summary>The vault's door a player has opened (set by the game): unlocking alone does not move it.</summary>

        /// <summary>
        /// The vault door's motion (pure): <paramref name="spin"/> 0..1 of the wheel's turning, then <paramref name="swing"/>
        /// 0..1 of the door's — the door waits for the wheel, and closes (never, in play) only after it has.
        /// </summary>
        public static void VaultStep(bool opened, float dt, ref float spin, ref float swing)
        {
            if (opened)
            {
                spin = Mathf.MoveTowards(spin, 1f, dt / VaultSpinTime);
                if (spin >= 1f) swing = Mathf.MoveTowards(swing, 1f, dt / VaultSwingTime);
            }
            else
            {
                swing = Mathf.MoveTowards(swing, 0f, dt / VaultSwingTime);
                if (swing <= 0f) spin = Mathf.MoveTowards(spin, 0f, dt / VaultSpinTime);
            }
        }

        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap"), EmissionMapId = Shader.PropertyToID("_EmissionMap");
        /// <summary>The lock lamps' colours (base; their glow is <see cref="LampGlow"/> times it).</summary>
        public static readonly Color LockedColor = new(1f, 0.12f, 0.08f), OpenColor = new(0.2f, 1f, 0.35f), KeyColor = new(1f, 0.62f, 0.05f);

        /// <summary>How much a lock lamp glows, times its colour.</summary>
        public const float LampGlow = 2.5f;

        /// <summary>Index in <see cref="LevelLayout.AutoDoors"/> (-1: an outer door).</summary>
        public int Index { get; private set; } = -1;
        /// <summary>Which door of the house this is for players and the server's word (inner doors first, then the outer ones); -1: none.</summary>
        public int Spot
        {
            get => m_Spot;
            set
            {
                m_Spot = value;
                LookAgain();
            }
        }
        int m_Spot = -1;
        /// <summary>A lock holds it (one it was built with, or a padlock a warden hung on it since: <see cref="HungLock"/>).</summary>
        public bool HasLock => m_BuiltLock || HungLock;
        bool m_BuiltLock;
        /// <summary>A warden hung a padlock on this door that had no lock (every peer: it is one of the opened keys).</summary>
        public bool HungLock => !m_BuiltLock && Index >= 0 && World.IsOpened(OpenKeys.Padlock(Index));
        /// <summary>What holds it shut: a padlock of the people who lived here (or a warden's), or the robots' electronic unit.</summary>
        public LockKind Lock => HungLock ? LockKind.Mechanical : m_Lock;
        LockKind m_Lock = LockKind.Electronic;
        /// <summary>Opens only with a key block (not hacked).</summary>
        public bool NeedsKey { get; private set; }
        /// <summary>The vault's door: opened by its three lock panels (not hacked, no key).</summary>
        public bool Vault { get; private set; }
        /// <summary>Boarded up for good (the conspiracy theorist's room, <see cref="LevelLayout.BoardedDoors"/>): shut for players and robots alike, nothing on it to use.</summary>
        public bool Boarded { get; private set; }
        /// <summary>The storage room's door: opened from the door terminal, or from inside.</summary>
        public bool Storage { get; private set; }
        /// <summary>The storage room's door: the way into the room (flat, unit).</summary>
        public Vector3 Inward { get; private set; }
        /// <summary>The storage room's door: the room's bounds on the plan (x, z).</summary>
        public Rect Room { get; private set; }

        /// <summary>The storage room's door in this house, or null.</summary>
        public static AutoDoor StorageDoor { get; private set; }
        /// <summary>The vault's door in this house, or null.</summary>
        public static AutoDoor VaultDoor { get; private set; }

        /// <summary>A point on the room's side of the storage door (pure).</summary>
        public static bool IsInside(Vector3 door, Vector3 inward, Vector3 p)
        {
            var to = p - door;
            to.y = 0f;
            return Vector3.Dot(to, inward) > 0.15f;
        }
        /// <summary>A point in the storage room behind this door (pure): its side of the door, within the room's bounds, its floor.</summary>
        public static bool InRoom(Vector3 door, Vector3 inward, Rect room, Vector3 p) =>
            Mathf.Abs(p.y - door.y) <= 1.6f && IsInside(door, inward, p) && room.Contains(new Vector2(p.x, p.z));

        /// <summary>A point at the door (pure): close, on its floor.</summary>
        public static bool AtDoor(Vector3 door, Vector3 p, float radius = OpenRadius)
        {
            var d = p - door;
            d.y = 0f;
            return Mathf.Abs(p.y - door.y) <= 1.6f && d.sqrMagnitude <= radius * radius;
        }

        /// <summary>The door terminal unlocked it for good (a lock hacked open).</summary>
        public bool TerminalOpen => HasLock && World.IsOpened(OpenKeys.Door(Index));

        /// <summary>The storage door: a working worker (one that moves loot, not hacked) at the door or in the room.</summary>
        public bool WorkerThere
        {
            get
            {
                if (!Storage) return false;
                var door = transform.position;
                foreach (var r in RobotController.Workers)
                {
                    if (r == null || r.IsHacked) continue;
                    var p = r.transform.position;
                    if (AtDoor(door, p) || InRoom(door, Inward, Room, p)) return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Locked: players cannot pass (a lock not hacked yet; the storage door's too, unless a player holds it open from
        /// inside or a worker is at the door or in the room).
        /// </summary>
        public bool Locked => HasLock && !World.IsOpened(OpenKeys.Door(Index)) && !(Storage && (World.IsOpened(OpenKeys.Escape(Index)) || WorkerThere));
        MaterialPropertyBlock m_Block;
        int m_ShownLock = -1;

        public void Configure(int index, bool locked, bool keyed = false, bool vault = false, bool storage = false, Vector3 inward = default, Rect room = default,
            LockKind kind = LockKind.Electronic, bool boarded = false)
        {
            m_Lock = kind;
            Boarded = boarded;
            m_Posed = false;
            Room = room;
            s_ByIndex.Drop(Index, this);
            Index = index;
            m_BuiltLock = locked || keyed || vault || storage || boarded;
            NeedsKey = keyed || vault || boarded; // none of them can be hacked
            Vault = vault;
            Storage = storage;
            Inward = inward;
            if (isActiveAndEnabled) Enrol();
            m_ShownLock = -1;
            LookAgain();
        }

        /// <summary>Found by its index, and as the storage room's or the vault's, from now on.</summary>
        void Enrol()
        {
            s_ByIndex.Put(Index, this);
            if (Storage) StorageDoor = this;
            if (Vault) VaultDoor = this;
        }

        /// <summary>The door a player can hack from here (locked, close, same floor), or null.</summary>
        public static AutoDoor LockedNear(Vector3 player, float reach = HackReach, Aim? aim = null)
            => ReachSearch.Nearest<AutoDoor>(player, player, reach, aim);

        // from outside the storage room's door: its terminal
        // (the storage room's door is no lock to work on: its terminal outside, its exit button inside)
        bool IReachTarget.CanReach(Vector3 player) => Locked && !NeedsKey && !Storage;
        (Vector3, Vector3, float) IReachTarget.AimSpan => (transform.position + Vector3.up * 0.2f, transform.position + Vector3.up * 2.1f, 0.6f);
        Vector3 IReachTarget.ReachPoint => transform.position + Vector3.up * ReachSearch.Middle;
        float IReachTarget.MaxReach => float.PositiveInfinity;
        Transform IReachTarget.ReachRoot => transform;
        Vector3? IReachTarget.HandsTo => null; // the door is the wall

        /// <summary>Doors open by themselves (the config, or the autopilot, which has no hand for them).</summary>
        public static bool Automatic => Configs.Tuning.Level.Doors.Automatic || Game.DevFlags.Autopilot.HasValue;

        /// <summary>Server: the door's word and what moved it.</summary>
        public DoorState State { get; } = new();
        /// <summary>Server: which way a both-ways door was last opened (+1 to its +Z).</summary>
        public float OpenedWay { get; private set; } = 1f;
        float m_RobotUntil;

        /// <summary>Server: a robot stands at the door, wanting through (said every frame it does).</summary>
        public void RobotAtServer(Vector3 robot)
        {
            m_RobotUntil = Time.time + 0.15f;
            if (!State.Open) OpenedWay = AwayFrom(transform.position, transform.forward, robot);
            WakeServer();
        }

        bool m_Busy;

        /// <summary>Server: something happens at it: it is among <see cref="Busy"/> until it rests.</summary>
        internal void WakeServer()
        {
            if (m_Busy || !isActiveAndEnabled) return;
            m_Busy = true;
            s_Busy.Add(this);
        }

        /// <summary>Server: after its step — with nothing more to do at it, it leaves <see cref="Busy"/>.</summary>
        internal void RestServer()
        {
            if (!Idle) return;
            m_Busy = false;
            s_Busy.Remove(this);
        }

        /// <summary>Server: shut, and no robot works at it: it stays so until somebody comes (<see cref="StepServer"/> has nothing to do).</summary>
        public bool Idle => !State.Open && State.Work == 0f && Time.time >= m_RobotUntil;

        /// <summary>Server: one frame of the door's word; true when it changed.</summary>
        public bool StepServer(float dt)
        {
            if (Boarded) return false; // (shut for good: not even for a robot)
            // a player's open door without a lock stays open whoever is near (DoorState.Step's first case): no asking the
            // physics for robots and the doorway for people — every open door of the house asked twice a frame
            if (State.Open && !State.ByRobot && !Locked && !State.WaitsToShut) return State.Step(default, dt, Configs.Tuning.Level.Doors);
            var here = transform.position;
            bool waits = Time.time < m_RobotUntil;
            var bot = TheStorageBot; // the team's storage robot: the door opens for it at once, it does not stop
            bool helper = bot != null && !bot.InDuct && Near(here, bot.transform.position);
            if (!State.Open && !waits && !helper && State.Work == 0f) return false; // (a shut door nobody works at stays shut)
            bool robot = false;
            foreach (var d in Detector.Around(here + Vector3.up, RobotRadius + BodyMargin))
                if (d is RobotController r && !r.IsHacked && Near(here, r.Feet, RobotRadius)) { robot = true; break; }
            if (helper && !State.Open) OpenedWay = AwayFrom(here, transform.forward, bot.transform.position);
            return State.Step(new DoorInput
            {
                RobotWaits = waits, HelperComes = helper, RobotNear = robot || helper, Occupied = Occupied(), Locked = Locked,
            }, dt, Configs.Tuning.Level.Doors);
        }

        /// <summary>Server: a player opens or shuts it; false when it stays as it is (someone in the doorway: it shuts once they are out of it).</summary>
        public bool ToggleServer(Vector3 player)
        {
            if (!State.Open) OpenedWay = AwayFrom(transform.position, transform.forward, player);
            WakeServer();
            return State.Toggle(Occupied());
        }

        /// <summary>A door a robot opened stays open while one is this near, metres.</summary>
        const float RobotRadius = 1.7f;
        /// <summary>How much wider the physics is asked for robots than their feet are measured, metres: a drone hovers over its place, a body is a step behind.</summary>
        const float BodyMargin = 1f;

        /// <summary>Someone stands in the doorway (<paramref name="but"/> one player).</summary>
        internal bool Occupied(PlayerController but = null)
        {
            // (a leaf still ajar keeps to its side, whichever way it was asked to open since)
            float way = m_Open.Value < 0.02f ? OpenedWay : m_Way;
            foreach (var p in PlayerController.All) if (p != null && p != but && DoorRoom.HasPerson(Local(p.transform.position), Width, LeafSide(way))) return true;
            foreach (var d in Detector.Around(transform.position + Vector3.up, Width / 2f + BodyMargin))
                if (d is RobotController r && InDoorway(r.Feet)) return true;
            var bot = TheStorageBot;
            return bot != null && !bot.InDuct && InDoorway(bot.transform.position);
        }

        bool InDoorway(Vector3 p) => DoorRoom.Has(Local(p), Width);

        /// <summary>A place off the door: x across it, z out of it.</summary>
        Vector3 Local(Vector3 p) => Quaternion.Inverse(transform.rotation) * (p - transform.position);

        /// <summary>The side its leaves swing out to, ±1 (<paramref name="way"/>: a both-ways door's); 0: they slide.</summary>
        float LeafSide(float way) => Swing == null ? 0f : BothWays ? way : 1f;

        /// <summary>A step up to it that leaves the doorway free: whoever stepped into it could not shut the door after a look (<see cref="DoorRoom.StepShare"/>).</summary>
        internal Vector3 StepClear(Vector3 from, Vector3 step) => Swing == null ? step : // (its panels go aside)
            step * DoorRoom.StepShare(Local(from), Local(from + step), Width, LeafSide(IsOpen ? m_Way : AwayFrom(transform.position, transform.forward, from)));

        /// <summary>
        /// The step of who shuts it, standing open, from <paramref name="from"/>: out of its way (a door does not shut on who stands
        /// in it), else up to its handle, <paramref name="step"/>, as far as its leaves leave them room (<see cref="DoorRoom.ShutStep"/>).
        /// </summary>
        internal Vector3 ShutStep(Vector3 from, Vector3 step)
        {
            var turn = transform.rotation;
            return turn * DoorRoom.ShutStep(Local(from), Quaternion.Inverse(turn) * step, Swings);
        }

        /// <summary>Its leaves as a person meets them (a door-and-a-half's narrow one stays shut for people).</summary>
        DoorSwing Swings
        {
            get
            {
                if (Swing == null) return new DoorSwing(Width, 0f);
                float side = LeafSide(m_Way), span = Width - 2f * DoorRules.Lining;
                if (SwingB == null || SecondForRobots) return new DoorSwing(Width, side, Swing.localPosition, SwingB == null ? span : span * DoorRules.MainShare);
                return new DoorSwing(Width, side, Swing.localPosition, span / 2f, SwingB.localPosition, span / 2f);
            }
        }

        /// <summary>A robot can walk through it now: the leaves are out of its way.</summary>
        public bool Passable => m_Open.Value >= 0.8f && (!SecondForRobots || m_OpenB.Value >= 0.8f);

        /// <summary>The leaf a robot at <paramref name="at"/> must stand clear of while it opens (0: sliding, or swinging away from it).</summary>
        public float LeafTowards(Vector3 at)
        {
            if (Swing == null || BothWays || Vector3.Dot(at - transform.position, transform.forward) < 0f) return 0f; // (leaves open to +Z)
            float span = Width - 2f * DoorRules.Lining;
            return SecondForRobots ? span * DoorRules.MainShare : span / 2f;
        }

        OpenTween m_Open; // 0 closed .. 1 open
        OpenTween m_OpenB; // a door-and-a-half's narrow leaf
        float m_Spin; // the vault's wheel: 0 .. 1 turned
        float m_Way = 1f; // a both-ways door: +1 opens to +Z, −1 to −Z
        bool m_Mirrored;
        public bool IsOpen => m_Open.Value > 0.5f;
        /// <summary>Shut all the way, both leaves: nothing is seen past it (<see cref="RoomCulling"/>; a door on its way counts as open).</summary>
        public bool Shut => m_Open.Value <= 0f && m_OpenB.Value <= 0f && m_Spin <= 0f;
        bool m_WasShut = true;
        /// <summary>Counts every time a door of the house comes to stand <see cref="Shut"/> or starts to open.</summary>
        public static int ShutChanges { get; private set; }
        /// <summary>The vault's door a player has opened (unlocking alone does not move it).</summary>
        public bool SwungOpen => Vault && World.IsOpened(OpenKeys.Stage(JobStage.VaultOpen));
        public float OpenAmount => m_Open.Value;

        /// <summary>
        /// Hangs the leaves on the other jamb (<see cref="DoorSpec.HingeRight"/>): the hinges, the leaves under them and
        /// the padlocks mirror along X. The builder calls it once, right after placing the door.
        /// </summary>
        public void HingeRight()
        {
            if (m_Mirrored) return;
            m_Mirrored = true;
            m_Posed = false; // (its leaves are posed again)
            LookAgain();
            foreach (var t in new[] { Swing, SwingB })
            {
                if (t == null) continue;
                var p = t.localPosition;
                t.localPosition = new Vector3(-p.x, p.y, p.z);
                var s = t.localScale;
                t.localScale = new Vector3(-s.x, s.y, s.z);
            }
            foreach (var leaf in new[] { Leaf, LeafB })
            {
                // (mirrored back inside its mirrored hinge: a box collider takes no negative scale, and is the same either way)
                if (leaf == null) continue;
                var s = leaf.transform.localScale;
                leaf.transform.localScale = new Vector3(-s.x, s.y, s.z);
            }
            if (Padlocks != null)
                foreach (var p in Padlocks)
                    if (p != null) p.localPosition = new Vector3(-p.localPosition.x, p.localPosition.y, p.localPosition.z);
            if (Number != null)
            {
                // the number rides on the mirrored leaf: mirrored back, it reads the right way round
                var s = Number.transform.localScale;
                Number.transform.localScale = new Vector3(-s.x, s.y, s.z);
            }
        }

        /// <summary>
        /// Turns the hinged leaves: <paramref name="main"/> and <paramref name="second"/> 0 shut .. 1 open, a both-ways door to
        /// <paramref name="way"/> (+1: +Z). A leaf hung on the other jamb (mirrored) turns the other way to open to the same side.
        /// Each stops people only while it is shut (<see cref="DoorLeaf"/>).
        /// </summary>
        public void ShowSwing(float main, float second, float way = 1f)
        {
            float sign = (m_Mirrored ? -1f : 1f) * (BothWays ? way : 1f);
            Swing.localRotation = Quaternion.Euler(0f, sign * SwingAngle * Mathf.SmoothStep(0f, 1f, main), 0f);
            if (SwingB != null) SwingB.localRotation = Quaternion.Euler(0f, -sign * SwingAngle * Mathf.SmoothStep(0f, 1f, second), 0f);
            DoorLeaf.SetSolid(Leaf, main < DoorLeaf.SolidUntil);
            DoorLeaf.SetSolid(LeafB, second < DoorLeaf.SolidUntil);
        }

        /// <summary>It stands this far open (0 shut .. 1 open), said and shown: for the films and the tests, where no frames of the game move it.</summary>
        internal void StandAt(float open, float way = 1f)
        {
            m_Open.Value = open;
            m_Way = way;
            ShowSwing(open, SecondForRobots ? 0f : open, way);
        }

        /// <summary>A vault door's wheel stands turned this share (0 .. 1) of its way round: for the films, as <see cref="StandAt"/>.</summary>
        internal void StandWheel(float spin)
        {
            m_Spin = spin;
            Wheel.localRotation = Quaternion.Euler(0f, 0f, -WheelTurned);
        }

        /// <summary>Slides the panels apart: <paramref name="open"/> 0 shut .. 1 open.</summary>
        public void ShowSlide(float open)
        {
            float slide = Width / 4f * open;
            PanelA.localPosition = new Vector3(-Width / 4f - slide, PanelA.localPosition.y, 0);
            PanelB.localPosition = new Vector3(Width / 4f + slide, PanelB.localPosition.y, 0);
            if (Padlocks != null)
                foreach (var p in Padlocks)
                    if (p != null) p.localPosition = new Vector3(-slide, p.localPosition.y, p.localPosition.z); // rides on panel A's edge
            DoorLeaf.SetSolid(Leaf, open < DoorLeaf.SolidUntil);
            DoorLeaf.SetSolid(LeafB, open < DoorLeaf.SolidUntil);
        }

        /// <summary>Which way a both-ways door swings (pure): away from the agent that opens it (+1: to +Z).</summary>
        public static float AwayFrom(Vector3 door, Vector3 forward, Vector3 agent) => Vector3.Dot(agent - door, forward) > 0f ? -1f : 1f;

        void OnEnable()
        {
            s_All.Add(this);
            Enrol();
            LookAgain();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            s_ByIndex.Drop(Index, this);
            if (StorageDoor == this) StorageDoor = null;
            if (VaultDoor == this) VaultDoor = null;
            if (m_Busy) s_Busy.Remove(this);
            m_Busy = false;
            m_Watch?.Stop();
            m_Moving?.Stop();
        }

        /// <summary>Somebody at <paramref name="a"/> is at the door (pure): within the radius, on its floor.</summary>
        internal static bool Near(Vector3 door, Vector3 a, float radius = OpenRadius)
        {
            if (Mathf.Abs(a.y - door.y) > 1.6f) return false;
            var d = a - door;
            d.y = 0;
            return d.sqrMagnitude <= radius * radius;
        }

        bool m_Posed;
        float m_PosedWay;

        /// <summary>
        /// Whether somebody who opens doors by coming is at it, and where the nearest of them stands: the robots, the team's
        /// storage robot (a locked one lets them through too) and — <paramref name="players"/> — the players.
        /// </summary>
        bool SomebodyAt(bool players, out Vector3 nearest)
        {
            var here = transform.position;
            Vector3? best = null;
            foreach (var d in Detector.Around(here + Vector3.up, OpenRadius + BodyMargin))
                if (d is RobotController r) Take(r.Feet); // (a drone hovers over the door's reach)
            var bot = TheStorageBot;
            if (bot != null && !bot.InDuct) Take(bot.transform.position);
            if (players) foreach (var p in PlayerController.All) Take(p.transform.position);
            nearest = best ?? default;
            return best.HasValue;

            void Take(Vector3 at)
            {
                if (Near(here, at) && (best == null || (at - here).sqrMagnitude < (best.Value - here).sqrMagnitude)) best = at;
            }
        }

        bool m_WasLocked;
        WhileMoving m_Moving;
        int m_Word = -1; // the state the leaves went by on the last step (Word)

        /// <summary>Its lock, its spot, who may use it or whether it stands open changed: what is used on it (<see cref="DoorPart"/>) looks at it again.</summary>
        internal event System.Action WordChanged;

        /// <summary>What the house's state says of this door, as one number: locked, with a lock, swung open (which way), the vault's opened.</summary>
        int Word(bool locked) => (locked ? 1 : 0) | (HasLock ? 2 : 0) | (SwungOpen ? 4 : 0)
            | SwungTo switch { 1 => 8, 2 => 16, _ => 0 };

        /// <summary>How it stands by the house's word (its leaves may be on their way yet): 0 — shut, 1 or 2 — swung open, to one side or the other.</summary>
        internal int SwungTo => m_Spot < 0 ? 0 : World.IsOpened(OpenKeys.DoorSwung(m_Spot, true)) ? 1 : World.IsOpened(OpenKeys.DoorSwung(m_Spot, false)) ? 2 : 0;

        KeyWatch m_Watch;

        /// <summary>It is another door now (placed, configured, switched on): it follows that door's keys, and everything about it is looked at on the next frame.</summary>
        void LookAgain()
        {
            m_Word = -1;
            var keys = new List<int>();
            if (Index >= 0) keys.AddRange(new[] { OpenKeys.Door(Index), OpenKeys.Padlock(Index), OpenKeys.Escape(Index) });
            if (Vault) keys.Add(OpenKeys.Stage(JobStage.VaultOpen));
            if (m_Spot >= 0) keys.AddRange(new[] { OpenKeys.DoorSwung(m_Spot, true), OpenKeys.DoorSwung(m_Spot, false) });
            (m_Watch ??= new KeyWatch(this, Wake)).Set(keys.ToArray());
            Wake();
        }

        void Wake() => (m_Moving ??= new WhileMoving(this, Step)).Wake();

        /// <summary>
        /// One frame of the door: its leaves towards the state's word, its lock's look, its sounds. False once it stands as it
        /// should with nobody to watch for — then nothing is asked until the state changes. It keeps watching who is near
        /// where that decides something: a door that opens by itself, the storage room's (its workers), a wide one open (its
        /// narrow leaf is for robots).
        /// </summary>
        bool Step()
        {
            bool locked = Locked, stoodOpen = IsOpen;
            int word = Word(locked);
            bool told = word != m_Word;
            m_Word = word;
            // a lock picked or opened from a terminal: its bolt is heard on every peer (not on the first frame: a house built so)
            if (m_WasLocked && !locked && HasLock && !Storage && Time.timeSinceLevelLoad > 1f && Index >= 0)
                Audio.Sfx.At(Audio.Sfx.Bank == null ? null : Lock == LockKind.Electronic && !NeedsKey ? Audio.Sfx.Bank.UnlockUnit : Audio.Sfx.Bank.Unlock,
                    transform.position + Vector3.up * 1f, 0.8f, Audio.Sfx.Group.Items);
            m_WasLocked = locked;
            ShowLock(locked, Swing == null || m_Open.Value < 0.03f); // a hinged leaf swung open (a robot went through) takes no padlock in the air with it
            var here = transform.position;
            bool automatic = Automatic || Spot < 0, back = false, open;
            Vector3 comer = default;
            if (automatic) open = SomebodyAt(!locked, out comer); // (a locked door ignores players)
            else
            {
                // the server's word
                back = (word & 8) != 0;
                open = back || (word & 16) != 0;
            }
            bool watches = automatic || (Storage && HasLock) || (SecondForRobots && open);
            bool openB = open;
            if (SecondForRobots && open)
            {
                // the narrow leaf: for a robot near (players fit through the main leaf)
                openB = SomebodyAt(false, out _);
            }
            if (BothWays && open && !automatic && m_Open.Value < 0.02f) m_Way = back ? -1f : 1f;
            else if (BothWays && open && m_Open.Value < 0.02f) m_Way = AwayFrom(here, transform.forward, comer); // from shut: away from the nearest who comes
            if (Swing != null && Vault) open = !locked && SwungOpen; // unlocked by the panels, opened by a player
            if (Barrier != null && Barrier.enabled == open) Barrier.enabled = !open; // robots stay out of the vault until it is open
            float dt = Time.deltaTime, was = m_Open.Value, wasB = m_OpenB.Value, wasSpin = m_Spin;
            OpenMove move;
            if (Swing != null && Vault)
            {
                // the vault door: heavy and slow; its wheel turns first, then it swings in and stays open
                move = m_Open.Step(open, 0f, 1f); // the word only (a house built with it open: snapped open, wheel turned)
                if (m_Open.Value >= 1f) m_Spin = 1f;
                VaultStep(open, dt, ref m_Spin, ref m_Open.Value);
                watches |= m_Spin != (open ? 1f : 0f);
            }
            else move = m_Open.Step(open, dt, Swing != null ? Mathf.Max(0.05f, SwingTime) : SlideTime);
            // a slide sounds as it starts either way; a hinged door's latch as it meets the frame
            if (move == OpenMove.StartedOpening || (move == OpenMove.StartedShutting && Sound == DoorSound.Slide)) DoorSounds.Play(Sound, transform.position + Vector3.up * 1.2f, move == OpenMove.StartedOpening);
            else if (Sound != DoorSound.Slide && was > 0f && m_Open.Value <= 0f) DoorSounds.Play(Sound, transform.position + Vector3.up * 1.2f, false);
            watches |= m_Open.Value != (open ? 1f : 0f);
            if (Swing != null)
            {
                m_OpenB.Step(openB, dt, Mathf.Max(0.05f, SwingTime));
                watches |= m_OpenB.Value != (openB ? 1f : 0f);
            }
            bool moved = m_Open.Value != was || m_OpenB.Value != wasB || m_Spin != wasSpin;
            // at rest as last frame: nothing to write (a written transform is work for the renderer)
            if (!m_Posed || moved || (Swing != null && m_Way != m_PosedWay))
            {
                m_Posed = true;
                m_PosedWay = m_Way;
                if (Swing == null) ShowSlide(m_Open.Value);
                else
                {
                    if (Wheel != null) Wheel.localRotation = Quaternion.Euler(0f, 0f, -WheelTurned);
                    ShowSwing(m_Open.Value, SecondForRobots ? m_OpenB.Value : m_Open.Value, m_Way);
                }
                if (moved) ShadowRests.Stir(this); // (out of the shadow cache while it moves)
            }
            if (Shut != m_WasShut)
            {
                m_WasShut = !m_WasShut;
                ShutChanges++;
            }
            if (told || IsOpen != stoodOpen) WordChanged?.Invoke();
            return watches || moved || told; // (once more after its last move: its lock hangs on the shut leaf again)
        }

        /// <summary>The parts of the door that move or come and go — its leaves, the vault's wheel, the padlocks and lock units (the rest is its frame: <see cref="ShadowRests.TrackFrame"/>).</summary>
        internal Transform[] MovingParts()
        {
            var list = new List<Transform> { PanelA, PanelB, Swing, SwingB, Wheel };
            if (Padlocks != null) list.AddRange(Padlocks);
            if (LockUnits != null) foreach (var u in LockUnits) if (u != null) list.Add(u.transform);
            return list.ToArray();
        }

        /// <summary>The lock's look: padlocks while a hackable lock holds the door and its hinged leaf is <paramref name="shut"/>, lamps' colour.</summary>
        void ShowLock(bool locked, bool shut)
        {
            int state = !HasLock ? 0 : locked ? (shut ? 1 : 3) : 2;
            if (state == m_ShownLock) return;
            ShadowRests.Stir(this); // (padlocks shown or hidden)
            bool lampsSame = (state == 1 && m_ShownLock == 3) || (state == 3 && m_ShownLock == 1);
            m_ShownLock = state;
            if (Padlocks != null)
            {
                bool padlock = locked && shut && !NeedsKey && !Storage && Lock == LockKind.Mechanical; // a key door has its key panels, the vault its lamps
                foreach (var p in Padlocks)
                    if (p != null && p.gameObject.activeSelf != padlock) p.gameObject.SetActive(padlock);
            }
            bool unit = HasLock && !NeedsKey && !Storage && Lock == LockKind.Electronic;
            if (LockUnits != null)
                foreach (var u in LockUnits)
                    if (u != null && u.activeSelf != unit) u.SetActive(unit);
            if (lampsSame) return;
            m_Block ??= new MaterialPropertyBlock();
            var c = locked ? (NeedsKey ? KeyColor : LockedColor) : OpenColor;
            Show(LockLamps, !Boarded && HasLock && (unit || NeedsKey || Storage)); // a padlock has no lamps
            Show(UnitLamps, unit);
            if (Pictures == null) return;
            foreach (var r in Pictures)
            {
                // as its terminal's screen (SecurityTerminal.Show): the shut doorway in red, the open one in green
                if (r == null) continue;
                var shared = locked ? PictureLocked : PictureOpen;
                if (shared != null) { if (r.sharedMaterial != shared) r.sharedMaterial = shared; continue; }
                var picture = locked ? LockedPicture : OpenPicture;
                r.GetPropertyBlock(m_Block);
                if (picture != null)
                {
                    m_Block.SetTexture(BaseMapId, picture);
                    m_Block.SetTexture(EmissionMapId, picture);
                }
                var tint = locked ? SecurityTerminal.DoorsColor : SecurityTerminal.DoorsOpenColor;
                m_Block.SetColor(BaseColorId, tint * 0.35f);
                m_Block.SetColor(EmissionId, tint * 1.3f);
                r.SetPropertyBlock(m_Block);
            }

            void Show(Renderer[] lamps, bool on)
            {
                if (lamps == null) return;
                foreach (var r in lamps)
                {
                    if (r == null) continue;
                    r.enabled = on;
                    var shared = locked ? (NeedsKey ? LampKey : LampLocked) : LampOpen;
                    if (shared != null) { if (r.sharedMaterial != shared) r.sharedMaterial = shared; continue; }
                    r.GetPropertyBlock(m_Block);
                    m_Block.SetColor(BaseColorId, c);
                    m_Block.SetColor(EmissionId, c * LampGlow);
                    r.SetPropertyBlock(m_Block);
                }
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_ByIndex.Clear();
            s_Busy.Clear();
            StorageDoor = null;
            VaultDoor = null;
            ShutChanges = default;
        }
    }
}
