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
        /// <summary>Kind-specific point of the world: a tripod's planted foot (<see cref="Detector.Anchor"/>); <see cref="Detector.NoAnchor"/> = none.</summary>
        public Vector3 Anchor;

        public static DetectorSnapshot Initial => new() { Focus = Detector.Nobody, Variant = -1, Target = Detector.Nobody, Cargo = -1, Aim = Detector.NotSteered, Charge = 255, Anchor = Detector.NoAnchor };

        public bool Equals(DetectorSnapshot o) =>
            Awareness == o.Awareness && Focus == o.Focus && Hacked == o.Hacked && Mode == o.Mode && Variant == o.Variant && Target == o.Target
            && Cargo == o.Cargo && MarkedUntil.Equals(o.MarkedUntil) && Aim == o.Aim && Charge == o.Charge && Anchor == o.Anchor;
    }

    /// <summary>
    /// Base of everything that watches the players: mobile robots (<see cref="RobotController"/>) and devices
    /// (<see cref="SecurityDevice"/>: camera, turret, spider, vacuum, lidar, PIR, pressure plate).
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
        /// <summary>Layer of a marked detector's models: the renderer draws them through walls (feature "MarkedXray").</summary>
        public const int XrayLayer = 8;
        static readonly List<Detector> s_All = new();
        public static readonly Registry<Detector> All = new(s_All);

        /// <summary>
        /// A foot of this robot or device came down on the surface (the end of its step: <see cref="ProceduralLegs"/>, a
        /// tripod's leg <see cref="TripodRig"/>), on every peer: the sound director plays the step there.
        /// </summary>
        public static readonly Signal<Detector, Vector3> FootDown = new();

        /// <summary>A robot carrying a thing of this shape (the first found), or null.</summary>
        public static Detector Carrying(byte shape)
        {
            foreach (var x in s_All)
                if (x != null && x.Cargo >= 0 && DecodeCargo(x.Cargo).shape == shape) return x;
            return null;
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
            OnSpawned();
            RefreshStatus();
            VisualStyles.Dress(gameObject);
        }

        public void Despawned()
        {
            s_All.Remove(this);
            IsSpawned = false;
            m_Link = null;
            OnDespawned();
        }

        /// <summary>Client: the server's state of this detector.</summary>
        public void ApplyReplicated(DetectorSnapshot s)
        {
            if (s.Equals(m_State)) return;
            m_State = s;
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
            RefreshStatus();
        }

        protected internal void SetVariant(sbyte variant)
        {
            if (m_State.Variant == variant) return;
            m_State.Variant = variant;
            RefreshStatus();
        }

        protected internal void SetTarget(ulong target) => m_State.Target = target;

        // ------------------------------------------------------------------ marked for the team

        /// <summary>A teammate marked it: everyone sees it through walls for a while.</summary>
        public bool IsMarked => m_State.MarkedUntil > Session.ServerTimeF;
        public float MarkedUntil => m_State.MarkedUntil;

        /// <summary>Server: marked by a player until <paramref name="serverTime"/>.</summary>
        public void MarkServer(float serverTime) => m_State.MarkedUntil = Mathf.Max(m_State.MarkedUntil, serverTime);

        readonly List<(Renderer renderer, int layer)> m_XrayLayers = new();
        bool m_Xray;

        /// <summary>Every peer: put the models on the x-ray layer while marked (the renderer outlines them through walls).</summary>
        public void ShowThroughWalls(bool on)
        {
            if (on == m_Xray) return;
            m_Xray = on;
            Stealth.Level.XrayPasses.Use(this, XrayLayer, on);
            if (on)
            {
                m_XrayLayers.Clear();
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.gameObject.layer == LevelMetrics.CeilingLayer) continue;
                    m_XrayLayers.Add((r, r.gameObject.layer));
                    r.gameObject.layer = XrayLayer;
                }
                return;
            }
            foreach (var (r, layer) in m_XrayLayers)
                if (r != null) r.gameObject.layer = layer;
            m_XrayLayers.Clear();
        }

        /// <summary>
        /// Every peer: a thing mark (<see cref="Stealth.Level.MarkedThings"/>) that ends while this robot mark still holds
        /// <paramref name="r"/> hands over the layer it saved, so the robot mark puts that one back, not the thing's x-ray layer.
        /// </summary>
        public bool TakeSavedLayer(Renderer r, int layer)
        {
            for (int i = 0; i < m_XrayLayers.Count; i++)
                if (m_XrayLayers[i].renderer == r) { m_XrayLayers[i] = (r, layer); return true; }
            return false;
        }

        /// <summary>Carried loot (-1 none), see <see cref="EncodeCargo"/>.</summary>
        public short Cargo => m_State.Cargo;

        public const short NotSteered = short.MinValue;
        /// <summary>A player at a terminal turns this camera by hand (<see cref="AimDegrees"/>), it does not sweep.</summary>
        public bool IsSteered => m_State.Aim != NotSteered;
        public float AimDegrees => m_State.Aim / 10f;

        protected internal void SetAim(short aim)
        {
            if (m_State.Aim != aim) m_State.Aim = aim;
        }

        /// <summary>No anchor (a kind without one, or not yet sent).</summary>
        public static readonly Vector3 NoAnchor = new(0f, -10000f, 0f);
        /// <summary>A tripod's planted foot (every peer; see <see cref="HasAnchor"/>).</summary>
        public Vector3 Anchor => m_State.Anchor;
        public bool HasAnchor => m_State.Anchor.y > -9000f;

        /// <summary>Server: the kind's point (a tripod's planted foot).</summary>
        protected internal void SetAnchor(Vector3 anchor)
        {
            if (m_State.Anchor != anchor) m_State.Anchor = anchor;
        }

        /// <summary>The battery's charge left before it goes off to charge, 0..1 (every peer; 1 for a kind that never does).</summary>
        public float Charge => BatteryRules.Unpack(m_State.Charge);

        /// <summary>Server: the battery's charge now (sent in coarse steps).</summary>
        protected internal void SetCharge(float share)
        {
            byte packed = BatteryRules.Pack(share);
            if (m_State.Charge != packed) m_State.Charge = packed;
        }

        public static short EncodeCargo(byte shape, byte color) => (short)(shape * 16 + color);
        public static (byte shape, byte color) DecodeCargo(short cargo) => ((byte)(cargo / 16), (byte)(cargo % 16));

        protected internal void SetCargo(short cargo)
        {
            if (m_State.Cargo == cargo) return;
            m_State.Cargo = cargo;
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
            m_State.Awareness = b;
            m_State.Focus = f;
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
        }
    }
}
