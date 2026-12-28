using System;
using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>
    /// Everything about a detector that the other peers need to see. The server owns it; the network twin
    /// (DetectorNet, assembly Stealth.Net) replicates it as a whole for every kind of robot and device.
    /// </summary>
    public struct DetectorSnapshot : IEquatable<DetectorSnapshot>
    {
        /// <summary>0..255 = 0..1 awareness; 255 = fully detected (chasing / alarm).</summary>
        public byte Awareness;
        /// <summary>Client id of the player it is noticing, <see cref="Detector.Nobody"/> if none.</summary>
        public ulong Focus;
        public bool Hacked;
        /// <summary>Kind-specific mode: robot state, device alert level.</summary>
        public byte Mode;
        /// <summary>Kind-specific variant (-1 none; no kind uses one since the colour sorter went).</summary>
        public sbyte Variant;
        /// <summary>Kind-specific target client: turret aim (<see cref="Detector.Nobody"/> if none).</summary>
        public ulong Target;
        /// <summary>Loot a worker carries: shape * 16 + colour, -1 none (<see cref="Detector.EncodeCargo"/>).</summary>
        public short Cargo;
        /// <summary>Marked for the team until this server time (shown through walls), 0 = never.</summary>
        public float MarkedUntil;
        /// <summary>A camera steered from a terminal: its yaw in tenths of a degree; <see cref="Detector.NotSteered"/> = sweeping by itself.</summary>
        public short Aim;
        /// <summary>The battery's charge left before it goes to its dock, 0..255 (<see cref="BatteryRules.Pack"/>); 255: full, or a kind that never charges.</summary>
        public byte Charge;
        /// <summary>Kind-specific point of the world: how a tripod's body lies: x — to which side, y — its crown over the floor (<see cref="Detector.Anchor"/>); <see cref="Detector.NoAnchor"/> = none.</summary>
        public Vector3 Anchor;

        public static DetectorSnapshot Initial => new() { Focus = Detector.Nobody, Variant = -1, Target = Detector.Nobody, Cargo = -1, Aim = Detector.NotSteered, Charge = 255, Anchor = Detector.NoAnchor };

        public bool Equals(DetectorSnapshot o) =>
            Awareness == o.Awareness && Focus == o.Focus && Hacked == o.Hacked && Mode == o.Mode && Variant == o.Variant && Target == o.Target
            && Cargo == o.Cargo && MarkedUntil.Equals(o.MarkedUntil) && Aim == o.Aim && Charge == o.Charge && Anchor == o.Anchor;
    }

    /// <summary>
    /// Base of everything that watches the players: mobile robots (<see cref="RobotController"/>) and devices
    /// (<see cref="SecurityDevice"/>: camera, turret, spider, vacuum, lidar, PIR, live floor).
    ///
    /// Owns what they all share:
    ///  * identity (<see cref="Kind"/>) and the indicator point for the HUD;
    ///  * awareness — how much it notices whom (detection arcs, "?" / "!" icons);
    ///  * hacking (<see cref="IHackable"/>): a hacked detector is dark and senses nothing;
    ///  * status lights coloured by the subclass state;
    ///  * a registry of spawned detectors (<see cref="All"/>).
    /// No networking here: the twin calls <see cref="Spawned"/> / <see cref="ApplyReplicated"/> and carries pulses.
    /// </summary>
    public abstract class Detector : MonoBehaviour, IHackable
    {
        // what it takes from the run (null with no game)
        static GameStats Stats => Run.Stats;

        public const ulong Nobody = ulong.MaxValue;
        static readonly List<Detector> s_All = new();
        public static readonly Registry<Detector> All = new(s_All);

        /// <summary>
        /// A foot of this robot or device came down on the surface (the end of its step: <see cref="ProceduralLegs"/>, a
        /// tripod's leg <see cref="TripodRig"/>), on every peer: the sound director plays the step there.
        /// </summary>
        public static readonly Signal<Detector, Vector3> FootDown = new();

        static readonly List<Detector> s_Stirred = new(), s_Marked = new();
        /// <summary>Those that notice, look for or chase somebody now (every peer): what the screen and the sound tell of them is asked of these only.</summary>
        public static readonly Registry<Detector> Stirred = new(s_Stirred);
        /// <summary>Those marked for the team (<see cref="IsMarked"/>).</summary>
        public static readonly Registry<Detector> Marked = new(s_Marked);
        bool m_InStirred, m_InMarked;

        /// <summary>Its state is another: sent on (the server), and it is among the stirred and the marked as it is now.</summary>
        void Told()
        {
            Changed?.Invoke();
            Enlist();
        }

        void Enlist()
        {
            Keep(s_Stirred, ref m_InStirred, Awareness > 0f || IsInvestigating || IsChasing || IsScanning);
            if (IsMarked) Keep(s_Marked, ref m_InMarked, true); // (it leaves as its time runs out: ShowMarks)
        }

        void Keep(List<Detector> among, ref bool there, bool on)
        {
            on &= IsSpawned;
            if (on == there) return;
            there = on;
            if (on) among.Add(this);
            else among.Remove(this);
        }

        /// <summary>Every frame, every peer: the marked ones are drawn through walls; one whose mark has run out no longer is.</summary>
        public static void ShowMarks()
        {
            for (int i = s_Marked.Count - 1; i >= 0; i--) // (backwards: one that is done leaves the list)
            {
                var d = s_Marked[i];
                d.ShowThroughWalls(d.IsMarked && !d.IsHacked);
                if (!d.IsMarked) d.Keep(s_Marked, ref d.m_InMarked, false);
            }
        }

        static readonly Dictionary<ulong, Detector> s_ById = new();
        static readonly int[] s_OfKind = new int[RobotRoster.KindCount];

        /// <summary>The robot or device of this network id on this peer, or null.</summary>
        public static Detector Find(ulong netId) => s_ById.TryGetValue(netId, out var d) && d != null ? d : null;

        /// <summary>How many of this kind there are (hacked ones too).</summary>
        internal static int CountOf(RobotKind kind) => s_OfKind[(int)kind];

        /// <summary>Counts the robots and devices that came or went: the same number — the same ones are there.</summary>
        internal static int Comings { get; private set; }

        /// <summary>A robot carrying a thing of this shape (the first found), or null.</summary>
        public static Detector Carrying(byte shape)
        {
            foreach (var x in s_All)
                if (x != null && x.Cargo >= 0 && DecodeCargo(x.Cargo).shape == shape) return x;
            return null;
        }

        static readonly List<Detector> s_Around = new();
        static readonly HashSet<Detector> s_AroundSet = new();
        static Collider[] s_Met = new Collider[256];
        /// <summary>
        /// Whose each collider met by <see cref="Around"/> is (a body's part or an aim zone's <see cref="Level.AimShape.Of"/>),
        /// null for an aim zone of something else: they never change hands — no part of a robot is moved to another, a zone's
        /// thing is set in its prefab (a collider of no one by the hierarchy is not kept: it is looked up again). Emptied when
        /// one goes (<see cref="Despawned"/>). A motion sensor asks every frame: two component searches a collider.
        /// </summary>
        static readonly Dictionary<Collider, Detector> s_OwnerOf = new();

        /// <summary>
        /// The robots and devices whose body (or, of a device without one, whose <see cref="Level.AimShape"/>) comes within
        /// <paramref name="radius"/> of a point, switched off ones too, in no order: what is near anything is asked of the
        /// physics, not of every one in the house. Shared: read it at once. A body is where the physics last had it (up to
        /// a fixed step ago): ask a little wider and measure by the transform.
        /// </summary>
        public static List<Detector> Around(Vector3 at, float radius)
        {
            s_Around.Clear();
            s_AroundSet.Clear();
            const int Mask = Level.LevelMetrics.RobotsMask | Level.LevelMetrics.AimMask;
            int n;
            while ((n = Physics.OverlapSphereNonAlloc(at, radius, s_Met, Mask, QueryTriggerInteraction.Collide)) == s_Met.Length)
                s_Met = new Collider[n * 2]; // (as many as it holds: some may be missing)
            for (int i = 0; i < n; i++)
            {
                var c = s_Met[i];
                if (!s_OwnerOf.TryGetValue(c, out var d))
                {
                    bool aimZone = c.TryGetComponent<Level.AimShape>(out var zone);
                    d = aimZone ? zone.Of as Detector : c.GetComponentInParent<Detector>();
                    if (d != null || aimZone) s_OwnerOf[c] = d; // (a zone of a door or an item is no one's for good: kept as none)
                }
                if (d != null && d.isActiveAndEnabled && s_AroundSet.Add(d)) s_Around.Add(d);
            }
            return s_Around;
        }

        /// <summary>One-shot effects shown on every peer (see <see cref="Pulse"/>).</summary>
        protected internal const byte PulseRadio = 1, PulseShot = 2, PulseStomp = 3, PulseLift = 4, PulseLower = 5, PulseShelve = 6;

        [Header("Detector")]
        public RobotKind Kind;
        [Tooltip("World point the HUD indicators point to (eye / lens). Defaults to 1 m above the pivot.")]
        [SerializeField] internal Transform Point;
        [SerializeField] internal StatusLights Status = new();

        DetectorSnapshot m_State = DetectorSnapshot.Initial;
        IDetectorLink m_Link;
        float m_HackedUntil;
        float m_NextAwarenessSend;

        /// <summary>This peer is the server (senses and decides).</summary>
        public bool IsServer { get; private set; }
        public bool IsSpawned { get; private set; }
        /// <summary>Stable id shared by all peers (phases of sweeps and scans).</summary>
        public ulong NetId { get; private set; }

        public DetectorSnapshot Snapshot => m_State;

        /// <summary>Server: something the other peers see of it has changed (the network twin sends it on).</summary>
        public event Action Changed;
        public float Awareness => m_State.Awareness / 255f;
        public ulong FocusClient => m_State.Focus;
        public bool IsHacked => m_State.Hacked;
        protected internal byte Mode => m_State.Mode;
        protected internal sbyte Variant => m_State.Variant;
        protected internal ulong TargetClient => m_State.Target;

        public Vector3 Position => Point != null ? Point.position : transform.position + Vector3.up;
        /// <summary>A servant of the machine (alarms, radio) or a renegade on its own (<see cref="RobotRoster.FactionOf"/>; a robot made of parts: its definition's).</summary>
        public virtual Faction Faction => RobotRoster.FactionOf(Kind);
        /// <summary>Whose hit this robot's is: a servant's victim is carried to prison, a renegade's is its own business.</summary>
        public Stealth.Player.DownCause Cause => Faction == Stealth.Level.Faction.Renegade ? Stealth.Player.DownCause.Renegade : Stealth.Player.DownCause.Servant;
        public string DisplayName => RobotInfo.Name(Kind);
        public string SensesDescription => RobotInfo.Senses(Kind);

        /// <summary>Awareness of a specific player (0 if it is focused on someone else).</summary>
        public float AwarenessOf(ulong clientId) => FocusClient == clientId ? Awareness : 0f;

        /// <summary>Tuning asset of this kind (next to the prefab).</summary>
        public abstract DetectorProfile ProfileBase { get; }

        /// <summary>How its body is animated: its profile's numbers (a robot made of parts: its animation set's).</summary>
        public virtual AnimationSettings Animation => ProfileBase != null ? ProfileBase.Animation : null;

        /// <summary>Walking over to check a spot (orange "?").</summary>
        public virtual bool IsInvestigating => false;
        /// <summary>Chasing someone (red "!").</summary>
        public virtual bool IsChasing => false;
        /// <summary>Its suspicion is full and it is making sure before the verdict (the motion sensor's scan).</summary>
        public virtual bool IsScanning => false;

        /// <summary>Sensors may run this frame: server, the session allows sensing, not hacked.</summary>
        protected internal bool SensorsActive => IsServer && GameManager.SensorsAllowed && !IsHacked;

        // ------------------------------------------------------------------ lifecycle (called by the network twin)

        public void Spawned(IDetectorLink link, ulong netId, bool isServer)
        {
            m_Link = link;
            NetId = netId;
            IsServer = isServer;
            IsSpawned = true;
            s_All.Add(this);
            s_ById[netId] = this;
            m_CountedAs = Kind;
            s_OfKind[(int)m_CountedAs]++;
            Comings++;
            Enlist();
            OnSpawned();
            RefreshStatus();
            VisualStyles.Dress(gameObject);
            ShadowLights.Meet(Beam); // (shaped by now: RefreshStatus)
            SpawnedHere?.Invoke();
        }

        /// <summary>Every peer: it has been spawned here, its <see cref="NetId"/> known (what hangs on it learns its number: <see cref="MimicBait"/>).</summary>
        internal event Action SpawnedHere;

        RobotAnimator m_BodyAnimator;
        bool m_BodyAnimatorSought;

        /// <summary>The animator of its body (on the root), or null: found once.</summary>
        internal RobotAnimator BodyAnimator
        {
            get
            {
                if (!m_BodyAnimatorSought)
                {
                    m_BodyAnimatorSought = true;
                    m_BodyAnimator = GetComponent<RobotAnimator>();
                }
                return m_BodyAnimator;
            }
        }

        /// <summary>The light it shines (a seeing robot's, a camera's), or null.</summary>
        internal virtual Light Beam => Status.Light;

        RobotKind m_CountedAs;

        public void Despawned()
        {
            if (s_All.Remove(this)) s_OfKind[(int)m_CountedAs]--;
            if (s_ById.TryGetValue(NetId, out var its) && ReferenceEquals(its, this)) s_ById.Remove(NetId);
            Comings++;
            Keep(s_Stirred, ref m_InStirred, false);
            Keep(s_Marked, ref m_InMarked, false);
            s_OwnerOf.Clear(); // (its colliders are no one's now; the rest are found again)
            IsSpawned = false;
            m_Link = null;
            OnDespawned();
        }

        /// <summary>Client: the server's state of this detector.</summary>
        public void ApplyReplicated(DetectorSnapshot s)
        {
            if (s.Equals(m_State)) return;
            m_State = s;
            Enlist();
            RefreshStatus();
        }

        /// <summary>Every peer: a one-shot effect announced by the server.</summary>
        public void ReceivePulse(byte effect) => OnPulse(effect);

        /// <summary>
        /// Where it senses now, for the zone drawn over the floor and walls on every peer (<see cref="FieldContours"/>):
        /// false — nothing to draw (no eyes, switched off).
        /// </summary>
        public virtual bool Field(out FieldView field)
        {
            field = default;
            return false;
        }

        protected virtual void OnSpawned() { }
        protected virtual void OnDespawned() { }
        protected virtual void OnPulse(byte effect) { }

        /// <summary>Server: show an effect on every peer.</summary>
        protected internal void Pulse(byte effect)
        {
            if (m_Link != null) m_Link.BroadcastPulse(effect);
            else OnPulse(effect);
        }

        // ------------------------------------------------------------------ server-side state

        protected internal void SetMode(byte mode)
        {
            if (m_State.Mode == mode) return;
            m_State.Mode = mode;
            Told();
            RefreshStatus();
        }

        protected internal void SetVariant(sbyte variant)
        {
            if (m_State.Variant == variant) return;
            m_State.Variant = variant;
            Told();
            RefreshStatus();
        }

        protected internal void SetTarget(ulong target)
        {
            if (m_State.Target == target) return;
            m_State.Target = target;
            Told();
        }

        // ------------------------------------------------------------------ marked for the team

        /// <summary>A teammate marked it: everyone sees it through walls for a while.</summary>
        public bool IsMarked => m_State.MarkedUntil > Session.ServerTimeF;
        public float MarkedUntil => m_State.MarkedUntil;

        /// <summary>Server: marked by a player until <paramref name="serverTime"/>.</summary>
        public void MarkServer(float serverTime)
        {
            if (serverTime <= m_State.MarkedUntil) return;
            m_State.MarkedUntil = serverTime;
            Told();
        }

        bool m_Xray;

        /// <summary>Every peer: the models are drawn through walls while marked (<see cref="XrayPasses"/>).</summary>
        void ShowThroughWalls(bool on)
        {
            if (on == m_Xray) return;
            m_Xray = on;
            if (on) XrayPasses.Show(this, XrayLook.Marked, GetComponentsInChildren<Renderer>());
            else XrayPasses.Hide(this);
        }

        /// <summary>Carried loot (-1 none), see <see cref="EncodeCargo"/>.</summary>
        public short Cargo => m_State.Cargo;

        public const short NotSteered = short.MinValue;
        /// <summary>A player at a terminal turns this camera by hand (<see cref="AimDegrees"/>), it does not sweep.</summary>
        public bool IsSteered => m_State.Aim != NotSteered;
        public float AimDegrees => m_State.Aim / 10f;

        protected internal void SetAim(short aim)
        {
            if (m_State.Aim == aim) return;
            m_State.Aim = aim;
            Told();
        }

        /// <summary>No anchor (a kind without one, or not yet sent).</summary>
        public static readonly Vector3 NoAnchor = new(0f, -10000f, 0f);
        /// <summary>The kind's point: a tripod's side and height, what a sensor or a turret looks at (every peer; see <see cref="HasAnchor"/>).</summary>
        public Vector3 Anchor => m_State.Anchor;
        public bool HasAnchor => m_State.Anchor.y > -9000f;

        /// <summary>Server: the kind's point.</summary>
        protected internal void SetAnchor(Vector3 anchor)
        {
            if (m_State.Anchor == anchor) return;
            m_State.Anchor = anchor;
            Told();
        }

        /// <summary>The battery's charge left before it goes off to charge, 0..1 (every peer; 1 for a kind that never does).</summary>
        public float Charge => BatteryRules.Unpack(m_State.Charge);

        /// <summary>Server: the battery's charge now (sent in coarse steps).</summary>
        protected internal void SetCharge(float share)
        {
            byte packed = BatteryRules.Pack(share);
            if (m_State.Charge == packed) return;
            m_State.Charge = packed;
            Told();
        }

        public static short EncodeCargo(byte shape, byte color) => (short)(shape * 16 + color);
        public static (byte shape, byte color) DecodeCargo(short cargo) => ((byte)(cargo / 16), (byte)(cargo % 16));

        protected internal void SetCargo(short cargo)
        {
            if (m_State.Cargo == cargo) return;
            m_State.Cargo = cargo;
            Told();
            RefreshStatus();
        }

        // ------------------------------------------------------------------ hacking

        public virtual bool CanBeHackedFrom(Vector3 player, float reach) => !IsHacked && Hacking.CanHackDevice(transform.position, player, reach);

        public bool ReachableFrom(Vector3 hands) => Perception.ReachClear(hands, Position, transform);

        /// <summary>Server: off for <paramref name="seconds"/> (0 or less: for good, until <see cref="WakeServer"/>); never shortens a longer hack.</summary>
        public void HackServer(float seconds)
        {
            if (!IsServer) return;
            float until = seconds > 0f ? Time.time + seconds : float.PositiveInfinity;
            m_HackedUntil = m_State.Hacked ? Mathf.Max(m_HackedUntil, until) : until;
            m_State.Hacked = true;
            Told();
            ReportAwarenessServer(0f, null);
            OnHackedServer();
            RefreshStatus();
        }

        /// <summary>Server: a hacked robot / device switches back on now (a hack over the team's limit woke it).</summary>
        public void WakeServer()
        {
            if (!IsServer || !m_State.Hacked) return;
            m_HackedUntil = Time.time;
            UpdateHackServer();
        }

        /// <summary>Server: forget the current target / suspicion.</summary>
        protected virtual void OnHackedServer() { }

        /// <summary>Server, every frame: ends an expired hack. Returns true while still hacked.</summary>
        protected internal bool UpdateHackServer()
        {
            if (m_State.Hacked && Time.time >= m_HackedUntil)
            {
                m_State.Hacked = false;
                Told();
                RefreshStatus();
            }
            return m_State.Hacked;
        }

        // ------------------------------------------------------------------ awareness

        /// <summary>Server: report current awareness (0..1) of <paramref name="focus"/>. Throttled to ~12 Hz.</summary>
        public void ReportAwarenessServer(float level, IIntruder focus)
        {
            if (!IsServer) return;
            byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(level) * 255f), 0, 255);
            ulong f = focus != null && b > 0 ? focus.ClientId : Nobody;
            var old = m_State.Awareness;
            bool important = (b == 255) != (old == 255) || f != m_State.Focus || (b == 0) != (old == 0);
            if (!important && (Time.time < m_NextAwarenessSend || Mathf.Abs(b - old) < 6)) return;
            m_NextAwarenessSend = Time.time + 0.08f;
            // spotted for sure (the scale just filled up on this player): counted for the house's titles
            if (b == 255 && (old != 255 || f != m_State.Focus) && f != Nobody)
                Stats?.NoteServer(Player.PlayerController.Find(f), Game.StatKind.Spotted);
            if (b == old && f == m_State.Focus) return;
            m_State.Awareness = b;
            m_State.Focus = f;
            Told();
        }

        // ------------------------------------------------------------------ status lights

        /// <summary>Colour of the status lights in the current state (hacked is handled by the base).</summary>
        protected abstract Color StatusColor { get; }

        /// <summary>Calm now (patrolling, idle): the ear lamps show their own yellow, not the status colour.</summary>
        protected virtual bool AtEase => true;
        /// <summary>It has a visual sensor: its eye glows (blue when calm).</summary>
        public virtual bool GlowEyes => true;
        /// <summary>It hears: its ear lamps glow (yellow when calm).</summary>
        public virtual bool GlowEars => false;

        /// <summary>
        /// A device that neither sees nor hears still shows its state — armed, hacked, tripped — by a faint line of its
        /// status colour on its glowing parts (this share of the colour: well under a glow, no light cast); 0 — nothing.
        /// </summary>
        public virtual float StateLine => 0f;

        protected internal void RefreshStatus()
        {
            var colour = IsHacked ? SecurityPalette.Hacked : StatusColor;
            FollowTheEye();
            Status.Apply(colour, !IsHacked && AtEase, GlowEyes, GlowEars);
            if (!GlowEyes && !GlowEars && StateLine > 0f) Status.Line(colour, IsHacked ? 0f : StateLine);
            ShowPower();
            OnStatusChanged();
        }

        /// <summary>Every frame: its lamps keep their colour as the player's eye gets used to the dark (<see cref="StatusLights.Follow"/>).</summary>
        protected void FollowTheEye() => Status.Follow(Level.VisualStyles.EyeLift);

        Audio.LoopSound[] m_Loops;

        /// <summary>
        /// Every peer: hacked — from the terminal, by hand, taken apart with the screwdriver, any way — it is powered down,
        /// and its own hum (a motor, a brush, a rotor: <see cref="Audio.LoopSound"/>) goes quiet with it; back on, it hums again.
        /// </summary>
        void ShowPower()
        {
            m_Loops ??= GetComponentsInChildren<Audio.LoopSound>(true);
            foreach (var loop in m_Loops)
                if (loop != null) loop.SetActive(!IsHacked);
        }

        /// <summary>Extra visuals after the status colour changed (spot lights, beams).</summary>
        protected virtual void OnStatusChanged() { }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_ById.Clear();
            s_Stirred.Clear();
            s_Marked.Clear();
            s_Met = new Collider[256];
            Array.Clear(s_OfKind, 0, s_OfKind.Length);
            Comings = default;
            s_Around.Clear();
            s_AroundSet.Clear();
            s_OwnerOf.Clear();
        }
    }
}
