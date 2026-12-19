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

        /// <summary>The door with this index in the house, or null (none, or a negative index).</summary>
        public static AutoDoor ByIndex(int index)
        {
            if (index < 0) return null;
            foreach (var x in s_All)
                if (x != null && x.Index == index) return x;
            return null;
        }

        MeshFilter[] m_LeafMeshes;

        /// <summary>
        /// How far a thin beam (a robot's floor lidar) goes before a door leaf or panel stops it, as the leaves stand now —
        /// shut, half open or open (their colliders are off once a door starts opening, the leaves are still there). Pure
        /// geometry on the leaves' meshes, no physics.
        /// </summary>
        public static float Clip(Vector3 origin, Vector3 dir, float length)
        {
            foreach (var door in All)
            {
                if (door == null || (door.transform.position - origin).sqrMagnitude > (length + 3f) * (length + 3f)) continue;
                door.m_LeafMeshes ??= door.LeafMeshes();
                foreach (var f in door.m_LeafMeshes) length = ClipBy(f, origin, dir, length);
            }
            return length;
        }

        /// <summary>The leaves of the doors within <paramref name="range"/> of <paramref name="origin"/>: for many beams from one place (<see cref="Clip(List{MeshFilter}, Vector3, Vector3, float)"/>).</summary>
        public static void LeavesNear(Vector3 origin, float range, List<MeshFilter> into)
        {
            into.Clear();
            foreach (var door in All)
            {
                if (door == null || (door.transform.position - origin).sqrMagnitude > (range + 3f) * (range + 3f)) continue;
                door.m_LeafMeshes ??= door.LeafMeshes();
                foreach (var f in door.m_LeafMeshes) if (f != null && f.sharedMesh != null) into.Add(f);
            }
        }

        /// <summary><see cref="Clip(Vector3, Vector3, float)"/> by the leaves gathered once with <see cref="LeavesNear"/>.</summary>
        public static float Clip(List<MeshFilter> leaves, Vector3 origin, Vector3 dir, float length)
        {
            foreach (var f in leaves) length = ClipBy(f, origin, dir, length);
            return length;
        }

        static float ClipBy(MeshFilter f, Vector3 origin, Vector3 dir, float length)
        {
            if (f == null || f.sharedMesh == null) return length;
            var t = f.transform;
            var o = t.InverseTransformPoint(origin);
            var end = t.InverseTransformPoint(origin + dir * length);
            return RayBox(o, end - o, f.sharedMesh.bounds, out float k) ? length * k : length;
        }

        /// <summary>The meshes of the leaves (hinged) or panels (sliding): what stands in the doorway.</summary>
        MeshFilter[] LeafMeshes()
        {
            var list = new List<MeshFilter>();
            foreach (var part in new[] { Swing, SwingB, PanelA, PanelB })
            {
                if (part == null) continue;
                foreach (var f in part.GetComponentsInChildren<MeshFilter>(true))
                    if (part == PanelA || part == PanelB || HasLeafParent(f.transform, part)) list.Add(f);
            }
            return list.ToArray();
        }

        static bool HasLeafParent(Transform t, Transform stop)
        {
            for (; t != null && t != stop; t = t.parent) if (t.name == "Leaf") return true;
            return false;
        }

        /// <summary>Segment origin..origin+delta against a box: the fraction along it where it enters (true if it does, 0..1).</summary>
        static bool RayBox(Vector3 origin, Vector3 delta, Bounds box, out float enter)
        {
            float t0 = 0f, t1 = 1f;
            enter = 1f;
            for (int a = 0; a < 3; a++)
            {
                float o = origin[a], d = delta[a], min = box.min[a], max = box.max[a];
                if (Mathf.Abs(d) < 1e-7f)
                {
                    if (o < min || o > max) return false;
                    continue;
                }
                float ta = (min - o) / d, tb = (max - o) / d;
                if (ta > tb) (ta, tb) = (tb, ta);
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 > t1) return false;
            }
            enter = t0;
            return true;
        }

        [SerializeField] internal Transform PanelA, PanelB;
        [Tooltip("A door on a hinge instead of sliding panels (the vault's round door, the street doors): turns by SwingAngle when open.")]
        [SerializeField] internal Transform Swing;
        [Tooltip("The second leaf of a double swing door: turns the other way (by −SwingAngle).")]
        [SerializeField] internal Transform SwingB;
        [Tooltip("A door-and-a-half: the narrow second leaf opens only for robots (players pass the main leaf; robots need the whole width).")]
        [SerializeField] internal bool SecondForRobots;
        [Tooltip("The leaves swing either way, away from whoever comes (the hospital's corridor doors); hinged in the wall's middle.")]
        [SerializeField] internal bool BothWays;
        [Tooltip("The second leaf's own blocker (a door-and-a-half: it opens apart from the main leaf), or empty.")]
        [SerializeField] internal BoxCollider BlockerB;
        [Tooltip("What the door sounds like when it opens and shuts.")]
        [SerializeField] internal DoorSound Sound = DoorSound.Slide;
        [Tooltip("A flat's entry door: its number on the plate on the landing's face (set by the level builder), or empty.")]
        [SerializeField] internal UnityEngine.UI.Text Number;
        [SerializeField] internal float SwingAngle = 90f;
        [Tooltip("Seconds a swing door takes to open (the vault's: VaultSwingTime).")]
        [SerializeField] internal float SwingTime = VaultSwingTime;
        [Tooltip("The vault door's wheel (pivot on the disc's axis, local Z): spins before the door swings.")]
        [SerializeField] internal Transform Wheel;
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
        [SerializeField] internal BoxCollider Blocker;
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
        public int Spot { get; set; } = -1;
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
        public static AutoDoor StorageDoor
        {
            get
            {
                foreach (var d in All) if (d.Storage) return d;
                return null;
            }
        }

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

        /// <summary>The storage door's rule (pure): locked unless its terminal unlocked it, a player opened it from inside,
        /// or a worker is at the door or in the room.</summary>
        public static bool StorageLocked(bool terminal, bool escaping, bool worker) => !terminal && !escaping && !worker;

        /// <summary>The door terminal unlocked it for good (a lock hacked open).</summary>
        public bool TerminalOpen => HasLock && World.IsOpened(OpenKeys.Door(Index));

        /// <summary>The storage door: a working worker (one that moves loot, not hacked) at the door or in the room.</summary>
        public bool WorkerThere
        {
            get
            {
                if (!Storage) return false;
                var door = transform.position;
                foreach (var r in RobotController.Robots)
                {
                    if (r == null || r.IsHacked || !r.Traits.MovesLoot) continue;
                    var p = r.transform.position;
                    if (AtDoor(door, p) || InRoom(door, Inward, Room, p)) return true;
                }
                return false;
            }
        }

        /// <summary>Locked: players cannot pass (a lock not hacked yet; the storage door by <see cref="StorageLocked"/>).</summary>
        public bool Locked => HasLock && (Storage ? StorageLocked(World.IsOpened(OpenKeys.Door(Index)), World.IsOpened(OpenKeys.Escape(Index)), WorkerThere) : !World.IsOpened(OpenKeys.Door(Index)));
        MaterialPropertyBlock m_Block;
        int m_ShownLock = -1;

        public void Configure(int index, bool locked, bool keyed = false, bool vault = false, bool storage = false, Vector3 inward = default, Rect room = default,
            LockKind kind = LockKind.Electronic, bool boarded = false)
        {
            m_Lock = kind;
            Boarded = boarded;
            m_Posed = false;
            Room = room;
            Index = index;
            m_BuiltLock = locked || keyed || vault || storage || boarded;
            NeedsKey = keyed || vault || boarded; // none of them can be hacked
            Vault = vault;
            Storage = storage;
            Inward = inward;
            m_ShownLock = -1;
        }

        /// <summary>The door a player can hack from here (locked, close, same floor), or null.</summary>
        public static AutoDoor LockedNear(Vector3 player, float reach = HackReach, Aim? aim = null)
            => ReachSearch.Nearest(All, player, player, reach, aim);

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
        }

        /// <summary>Server: one frame of the door's word; true when it changed.</summary>
        public bool StepServer(float dt)
        {
            if (Boarded) return false; // (shut for good: not even for a robot)
            var here = transform.position;
            bool waits = Time.time < m_RobotUntil;
            var bot = TheStorageBot; // the team's storage robot: the door opens for it at once, it does not stop
            bool helper = bot != null && !bot.InDuct && Near(here, bot.transform.position);
            // a shut door nobody works at stays shut (DoorState.Step would say so): most doors, every frame — no robots or
            // doorway looked at (2026-12-03 profile: 62 doors were ~0.2 ms a frame)
            if (!State.Open && !waits && !helper && State.Work == 0f) return false;
            bool robot = false;
            foreach (var r in RobotController.Robots) if (r != null && !r.IsHacked && Near(here, r.Feet, RobotRadius)) { robot = true; break; }
            if (helper && !State.Open) OpenedWay = AwayFrom(here, transform.forward, bot.transform.position);
            return State.Step(new DoorInput
            {
                RobotWaits = waits, HelperComes = helper, RobotNear = robot || helper, Occupied = Occupied(), Locked = Locked,
            }, dt, Configs.Tuning.Level.Doors);
        }

        /// <summary>Server: a player opens or shuts it; false when it stays as it is (someone in the doorway).</summary>
        public bool ToggleServer(Vector3 player)
        {
            if (!State.Open) OpenedWay = AwayFrom(transform.position, transform.forward, player);
            return State.Toggle(Occupied());
        }

        /// <summary>A door a robot opened stays open while one is this near, metres.</summary>
        const float RobotRadius = 1.7f;

        /// <summary>Someone stands in the doorway.</summary>
        bool Occupied()
        {
            foreach (var p in PlayerController.All) if (p != null && InDoorway(p.transform.position)) return true;
            foreach (var r in RobotController.Robots) if (r != null && InDoorway(r.Feet)) return true;
            var bot = TheStorageBot;
            return bot != null && !bot.InDuct && InDoorway(bot.transform.position);
        }

        bool InDoorway(Vector3 p)
        {
            var d = p - transform.position;
            return Mathf.Abs(d.y) < 1.6f && Mathf.Abs(Vector3.Dot(d, transform.right)) < Width / 2f + 0.1f && Mathf.Abs(Vector3.Dot(d, transform.forward)) < 0.5f;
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

        /// <summary>The middle of a leaf as it stands now: the one nearer <paramref name="view"/> (what E is aimed at on an open door).</summary>
        public Vector3 LeafMiddle(Aim? view)
        {
            var best = transform.position + Vector3.up * 1.1f;
            float miss = float.MaxValue;
            foreach (var part in Swing != null ? new[] { Swing, SecondForRobots ? null : SwingB } : new[] { PanelA, PanelB })
            {
                var r = part != null ? part.GetComponentInChildren<MeshRenderer>() : null;
                if (r == null) continue;
                var c = r.bounds.center;
                float m = view.HasValue ? view.Value.Miss(c, c) : 0f;
                if (m < miss) { miss = m; best = c; }
            }
            return best;
        }

        OpenTween m_Open; // 0 closed .. 1 open
        OpenTween m_OpenB; // a door-and-a-half's narrow leaf
        float m_Spin; // the vault's wheel: 0 .. 1 turned
        float m_Way = 1f; // a both-ways door: +1 opens to +Z, −1 to −Z
        bool m_Mirrored;
        public bool IsOpen => m_Open.Value > 0.5f;
        /// <summary>Shut all the way, both leaves: nothing is seen past it (<see cref="RoomCulling"/>; a door on its way counts as open).</summary>
        public bool Shut => m_Open.Value <= 0f && m_OpenB.Value <= 0f && m_Spin <= 0f;
        /// <summary>The vault's door a player has opened (unlocking alone does not move it).</summary>
        public bool SwungOpen => Vault && World.IsOpened(OpenKeys.Stage(JobStage.VaultOpen));
        public float OpenAmount => m_Open.Value;

        /// <summary>
        /// Hangs the leaves on the other jamb (<see cref="DoorSpec.HingeRight"/>): the hinges, the leaves under them, the
        /// blockers and the padlocks mirror along X. The builder calls it once, right after placing the door.
        /// </summary>
        public void HingeRight()
        {
            if (m_Mirrored) return;
            m_Mirrored = true;
            m_Posed = false; // (its leaves are posed again)
            foreach (var t in new[] { Swing, SwingB })
            {
                if (t == null) continue;
                var p = t.localPosition;
                t.localPosition = new Vector3(-p.x, p.y, p.z);
                var s = t.localScale;
                t.localScale = new Vector3(-s.x, s.y, s.z);
            }
            foreach (var b in new[] { Blocker, BlockerB })
                if (b != null) b.center = new Vector3(-b.center.x, b.center.y, b.center.z);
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
        /// </summary>
        public void ShowSwing(float main, float second, float way = 1f)
        {
            float sign = (m_Mirrored ? -1f : 1f) * (BothWays ? way : 1f);
            Swing.localRotation = Quaternion.Euler(0f, sign * SwingAngle * Mathf.SmoothStep(0f, 1f, main), 0f);
            if (SwingB != null) SwingB.localRotation = Quaternion.Euler(0f, -sign * SwingAngle * Mathf.SmoothStep(0f, 1f, second), 0f);
        }

        /// <summary>Which way a both-ways door swings (pure): away from the agent that opens it (+1: to +Z).</summary>
        public static float AwayFrom(Vector3 door, Vector3 forward, Vector3 agent) => Vector3.Dot(agent - door, forward) > 0f ? -1f : 1f;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>Pure rule: open if any agent stands within the radius on the same floor.</summary>
        public static bool ShouldOpen(Vector3 door, IEnumerable<Vector3> agents, float radius = OpenRadius)
        {
            foreach (var a in agents)
                if (Near(door, a, radius)) return true;
            return false;
        }

        static bool Near(Vector3 door, Vector3 a, float radius = OpenRadius)
        {
            if (Mathf.Abs(a.y - door.y) > 1.6f) return false;
            var d = a - door;
            d.y = 0;
            return d.sqrMagnitude <= radius * radius;
        }

        static readonly List<Vector3> s_Agents = new();
        static int s_Players, s_GatheredFrame = -1;
        bool m_Posed;
        float m_PosedWay;

        /// <summary>
        /// Where everyone who opens doors stands, once a frame for all doors (they each gathered it, ~60 × ~30 positions):
        /// the players first (<see cref="s_Players"/> of them), then the robots and the storage robot.
        /// </summary>
        static void Gather()
        {
            if (Application.isPlaying && Time.frameCount == s_GatheredFrame) return;
            s_GatheredFrame = Time.frameCount;
            s_Agents.Clear();
            foreach (var p in PlayerController.All) s_Agents.Add(p.transform.position);
            s_Players = s_Agents.Count;
            foreach (var r in RobotController.Robots) if (r != null) s_Agents.Add(r.Feet); // (a drone hovers over the door's reach)
            var bot = TheStorageBot; // the team's storage robot walks through doors like a robot (a locked one too)
            if (bot != null && !bot.InDuct) s_Agents.Add(bot.transform.position);
        }

        bool m_WasLocked;

        void Update()
        {
            Gather();
            bool locked = Locked;
            // a lock picked or opened from a terminal: its bolt is heard on every peer (not on the first frame: a house built so)
            if (m_WasLocked && !locked && HasLock && !Storage && Time.timeSinceLevelLoad > 1f && Index >= 0)
                Audio.Sfx.At(Audio.Sfx.Bank == null ? null : Lock == LockKind.Electronic && !NeedsKey ? Audio.Sfx.Bank.UnlockUnit : Audio.Sfx.Bank.Unlock,
                    transform.position + Vector3.up * 1f, 0.8f, Audio.Sfx.Group.Items);
            m_WasLocked = locked;
            int from = locked ? s_Players : 0; // a locked door ignores players
            ShowLock(locked, Swing == null || m_Open.Value < 0.03f); // a hinged leaf swung open (a robot went through) takes no padlock in the air with it
            var here = transform.position;
            bool automatic = Automatic || Spot < 0, back = false, open;
            if (automatic)
            {
                open = false;
                for (int k = from; k < s_Agents.Count && !open; k++) open = Near(here, s_Agents[k]);
            }
            else
            {
                // the server's word
                back = World.IsOpened(OpenKeys.DoorSwung(Spot, true));
                open = back || World.IsOpened(OpenKeys.DoorSwung(Spot, false));
            }
            bool openB = open;
            if (SecondForRobots && open)
            {
                // the narrow leaf: for a robot near (players fit through the main leaf)
                openB = false;
                for (int k = s_Players; k < s_Agents.Count && !openB; k++) openB = Near(here, s_Agents[k]);
            }
            if (BothWays && open && !automatic && m_Open.Value < 0.02f) m_Way = back ? -1f : 1f;
            else if (BothWays && open && m_Open.Value < 0.02f && s_Agents.Count > from)
            {
                // from shut: away from the nearest agent
                var nearest = s_Agents[from];
                for (int k = from + 1; k < s_Agents.Count; k++)
                    if ((s_Agents[k] - here).sqrMagnitude < (nearest - here).sqrMagnitude) nearest = s_Agents[k];
                m_Way = AwayFrom(here, transform.forward, nearest);
            }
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
            }
            else move = m_Open.Step(open, dt, Swing != null ? Mathf.Max(0.05f, SwingTime) : SlideTime);
            // a slide sounds as it starts either way; a hinged door's latch as it meets the frame
            if (move == OpenMove.StartedOpening || (move == OpenMove.StartedShutting && Sound == DoorSound.Slide)) DoorSounds.Play(Sound, transform.position + Vector3.up * 1.2f, move == OpenMove.StartedOpening);
            else if (Sound != DoorSound.Slide && was > 0f && m_Open.Value <= 0f) DoorSounds.Play(Sound, transform.position + Vector3.up * 1.2f, false);
            if (Swing != null)
            {
                m_OpenB.Step(openB, dt, Mathf.Max(0.05f, SwingTime));
                // at rest as last frame: nothing to write (a written transform is work for the renderer, ~60 doors a house)
                if (m_Posed && m_Open.Value == was && m_OpenB.Value == wasB && m_Spin == wasSpin && m_Way == m_PosedWay) return;
                m_Posed = true;
                m_PosedWay = m_Way;
                if (Wheel != null) Wheel.localRotation = Quaternion.Euler(0f, 0f, -VaultWheelTurns * 360f * Mathf.SmoothStep(0f, 1f, m_Spin));
                ShowSwing(m_Open.Value, SecondForRobots ? m_OpenB.Value : m_Open.Value, m_Way);
                Blocker.enabled = m_Open.Value < 0.15f;
                if (BlockerB != null) BlockerB.enabled = m_OpenB.Value < 0.15f;
                if (m_Open.Value != was || m_OpenB.Value != wasB || m_Spin != wasSpin) ShadowRests.Stir(this); // (out of the shadow cache while it moves)
                return;
            }
            if (m_Posed && m_Open.Value == was) return;
            m_Posed = true;
            float slide = Width / 4f * m_Open.Value;
            PanelA.localPosition = new Vector3(-Width / 4f - slide, PanelA.localPosition.y, 0);
            PanelB.localPosition = new Vector3(Width / 4f + slide, PanelB.localPosition.y, 0);
            if (Padlocks != null)
                foreach (var p in Padlocks)
                    if (p != null) p.localPosition = new Vector3(-slide, p.localPosition.y, p.localPosition.z); // rides on panel A's edge
            // Solid only while (almost) closed: never trap anyone in the panels.
            Blocker.enabled = m_Open.Value < 0.15f;
            if (m_Open.Value != was) ShadowRests.Stir(this);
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
            s_Agents.Clear();
            s_Players = default;
            s_GatheredFrame = -1;
        }
    }
}
