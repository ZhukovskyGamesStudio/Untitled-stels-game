using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What a mobile robot is doing. <see cref="Alerted"/> is the warning moment between noticing a player
    /// («Обнаружен нарушитель») and the chase («Веду преследование»). Values are replicated: append only.
    /// </summary>
    public enum RobotState : byte { Patrol, Suspicious, Investigate, Chase, Alerted }

    /// <summary>How a robot senses players. Set per prefab.</summary>
    [Serializable]
    public class RobotSenses
    {
        [Header("Eyes")]
        public bool HasEyes = true;
        public float ViewDistance = 13f;
        public float ViewAngle = 100f;
        [Tooltip("Players this close are noticed regardless of the view angle (if visible).")]
        public float PeripheralDistance = 2.5f;
        [Tooltip("Suspicion per second for a fully visible, moving player ~5 m away in the middle of the view in a lit room. " +
                 "Farther, partly hidden, crouching, still, in the dark or at the edge of the view — slower (Data/Config/Perception).")]
        public float DetectionSpeed = 0.6f;
        [Tooltip("Pitch of the eye in degrees (drones look down-forward). 0 = flat cone on its floor.")]
        public float EyePitch;

        [Header("Hearing")]
        [Tooltip("Hears a noise this many times its radius away (0 = deaf). Each heard noise adds suspicion by its loudness " +
                 "at the robot; walls, doors and slabs muffle it (Data/Config/Perception).")]
        public float HearingMultiplier;
        [Tooltip("How fast what it hears makes it suspicious: each heard noise adds this share of its suspicion " +
                 "(1 = as loud as it is; 0.25 = four times as many noises before it is sure).")]
        [SerializeField] internal float HearingSpeed = 1f;
        [Tooltip("A noise is not a click: for this many seconds after it the robot still hears its source — it follows where " +
                 "the source is now and that noise's suspicion goes on adding up, spread over this time (0: only the instant of the noise).")]
        [SerializeField] internal float HearingLinger;
        [Tooltip("Enough noise makes it sure of who made it (it warns and chases). Off: what it hears only shows it a place — it turns, " +
                 "it comes to check — and it must see someone to go after them.")]
        [SerializeField] internal bool SureByEar = true;
        [Tooltip("For this many seconds after a noise its suspicion does not fade: quiet noises one after another add up.")]
        [SerializeField] internal float HeardHold;

        [Header("Other")]
        [Tooltip("Seismic: stomps the floor and a wave runs out to this range along its floor, through walls (0 = no seismic sensor). " +
                 "A player moving when the wave passes is felt; one standing still is not.")]
        public float SeismicRange;
        [Tooltip("Suspicion one wave adds for a player walking at the reference speed close by (faster — more, crouching or far — less).")]
        public float SeismicSpeed = 0.8f;
        [Tooltip("Seconds between stomps.")]
        public float SeismicPeriod = 2.6f;
        [Tooltip("How fast the wave runs, m/s.")]
        public float SeismicWaveSpeed = 9f;

        [Header("Muffling field")]
        [Tooltip("The thumper: round it, floor to ceiling, sound dies (MuffleRules): a player inside hears next to nothing, nothing " +
                 "made inside is heard outside — by players or robots — and nothing outside is heard inside. The robot itself hears " +
                 "only what is made inside its field: it notices whom it is muffling. Radius when calm, metres (0 = no field).")]
        public float MuffleRadius;
        [Tooltip("The field grows this many times once it has noticed someone (warning, chase).")]
        public float MuffleAlertScale = 2f;

        [Header("Floor lidar")]
        [Tooltip("A laser line spinning around the robot at ankle height, this long (0 = none). Feet on the floor that cross it " +
                 "are noticed; standing on a chair or a desk, or jumping over it, is not.")]
        public float LidarRange;
        [Tooltip("Height of the line above the floor, m.")]
        public float LidarHeight = 0.22f;
        [Tooltip("Turn speed of the line, degrees per second.")]
        public float LidarTurnSpeed = 140f;
        [Tooltip("Suspicion per second while the line touches someone's feet: a tripwire, one pass of the line is enough.")]
        public float LidarRate = 15f;
    }

    /// <summary>How a robot moves and reacts. Set per prefab.</summary>
    [Serializable]
    public class RobotTraits
    {
        [Tooltip("Legs / propellers: can use stairs. Wheels / tracks: stays on its floor.")]
        public bool CanUseStairs = true;
        [Tooltip("Flying robots hover this high above the navmesh.")]
        public float HoverHeight;
        public float PatrolSpeed = 2f;
        public float InvestigateSpeed = 3f;
        [SerializeField] internal float ChaseSpeed = 4.6f;
        [Tooltip("Without any sensor contact for this long the chase turns into an investigation.")]
        [SerializeField] internal float LoseTargetAfter = 4f;
        [Tooltip("Seconds between «Обнаружен нарушитель» and the chase: the player's moment to react.")]
        [SerializeField] internal float WarningTime = 1.5f;

        [Header("Reaction")]
        [Tooltip("Can this robot hit players? If not, it snitches: raises an alarm and goes back to work.")]
        public bool CanAttack = true;
        [Tooltip("Chance to carry a piece of loot (hack it to make it drop the cargo).")]
        [Range(0f, 1f)] public float CargoChance;
        [Tooltip("Raise the house's alarm when it starts chasing a player (guards, drones; not when it fights back against a robot).")]
        [SerializeField] internal bool AlarmOnDetect;
        [Tooltip("A snitch reports again only after this many seconds.")]
        [SerializeField] internal float SnitchCooldown = 12f;
        public float AttackRange = 1.7f;
        [SerializeField] internal float AttackCooldown = 1.7f;

        [Header("Role and attack")]
        [Tooltip("What it does besides its rounds (RobotRole): the numbers below are the role's.")]
        public RobotRole Role;
        [Tooltip("Seconds between the role's uses (a puff of smoke, a puddle, a look for a door to shut, news of the maniac's prey).")]
        public float RolePeriod = 20f;
        [Tooltip("The role's or the attack's radius, metres (a cloud, a puddle, a shriek, how loud the talk is, how far a door or a grille is noticed).")]
        public float RoleRadius = 4f;
        [Tooltip("Seconds the role's or the attack's effect lasts (a cloud, a puddle, a stun).")]
        public float RoleDuration = 10f;
        [Tooltip("The polluter: seconds it pours one puddle for (it rolls on meanwhile: the puddle is a trail).")]
        public float PourTime = 4.5f;
        [Tooltip("Uses of the role, 0 = no limit: per house (the driller's breaches); a warden's locks per charge — set or hung, " +
                 "then it goes to a charging dock to recharge them (RechargeTime).")]
        public int RoleLimit;
        [Tooltip("A warden: seconds between the padlocks it hangs on doors that have no lock (0 = never).")]
        public float HangLockPeriod;
        [Tooltip("What it does to the player it has caught up with (AttackKind): AttackRange and AttackCooldown are its reach and pace.")]
        public AttackKind Attack;
        [Tooltip("Seconds it shows the attack before it lands (it draws back, aims, breathes in): the stronger what the attack does, " +
                 "the longer. A player who steps out of reach — or off the spot a shot or a net was aimed at — in that time is missed. 0: at once.")]
        public float Windup = 0.55f;
        [Tooltip("A robot with a staff: the blows it strikes, a different one each time, each with its own windup, reach and way out " +
                 "(empty: the one common blow with Windup and AttackRange). It starts any of them within AttackRange.")]
        public BlowSettings[] Blows = Array.Empty<BlowSettings>();

        /// <summary>The windup a robot gets with its kind of attack unless its config says otherwise: by what the attack does to a player.</summary>
        public static float WindupOf(AttackKind kind) => kind switch
        {
            AttackKind.Pester => 0.25f, // only noise
            AttackKind.Net => 0.35f,    // holds for a moment
            AttackKind.Gas => 0.5f,
            AttackKind.Shriek => 0.6f,  // deafens everyone near
            AttackKind.Sedate => 0.8f,  // out whatever the health
            AttackKind.Shoot => 0.9f,   // from across the room
            _ => 0.55f,                 // a blow
        };

        [Tooltip("Attacks it has before it must recharge (0 = no limit): a drone carries one net — thrown, it raises the alarm and flies off to a charging dock.")]
        [SerializeField] internal int AttacksPerCharge;
        [Tooltip("Seconds it stays at the charging dock to make its attacks again (a new net).")]
        [SerializeField] internal float RechargeTime = 10f;
        [Tooltip("Its battery flat, it keeps its senses on the way to the dock and has this many seconds of reserve to go after whoever it " +
                 "notices; spent, it walks on deaf and blind. 0 — deaf and blind from the start.")]
        [SerializeField] internal float ReserveTime;
        [Tooltip("A shooting robot's burst (the gunner's rotary gun, MinigunRules), seconds of fire into the point its aim stopped on; 0 — one shot.")]
        public float BurstTime;
        [Tooltip("Rounds a second in a burst.")]
        public float BurstRate = 12f;
        [Tooltip("How wide the rounds of a burst scatter round its aim, metres across.")]
        public float BurstSpread = 0.35f;

        [Header("Carrying players")]
        [Tooltip("A player it knocks out (or one lying near, put down by its side) it lifts and carries away: a servant to the prison, a renegade to its lair.")]
        public bool CarriesPlayers;
        [Tooltip("How fast it walks dragging a body.")]
        public float CarrySpeed = 2.2f;
        [Tooltip("Seconds it takes to take hold of a body.")]
        public float LiftTime = 1.5f;
        [Tooltip("Walking to a body or dragging it to its place, it gives up after this many seconds of getting no nearer (a locked door, " +
                 "a crowd): a body it drags it lets fall where it stands. 0: never.")]
        public float HaulGiveUp = 10f;
        [Tooltip("Seconds after giving up on a body before it is sent for that body again (another carrier may go meanwhile).")]
        public float HaulRetry = 30f;
        [Tooltip("Where its hand holds the ankle of the body it drags, in its own frame (x right, y up from its feet, z forward), metres.")]
        public Vector3 DragGrip = new(0.42f, 0.55f, -0.2f);

        [Header("Against the servants (a renegade)")]
        [Tooltip("Seeing a servant drag a knocked-out player, it turns on the servants for the rest of the house: it knocks that robot out, " +
                 "takes the body to its own place, and from then on strikes every servant it sees (RescueRules).")]
        public bool FightsServants;
        [Tooltip("Seconds a robot it strikes stays switched off (what that robot dragged falls where it stands).")]
        public float FoeKnockOut = 25f;
        [Tooltip("Seconds it shows the blow at a robot before it lands.")]
        public float FoeWindup = 0.6f;
        [Tooltip("How fast it makes out a servant it goes for, suspicion per second (a robot does not hide in the dark).")]
        public float FoeNotice = 2.5f;

        [Header("Its own room")]
        [Tooltip("Its rounds keep to the room it was put into (the nurse's medical bay): it leaves it only after someone, and comes back.")]
        public bool KeepsToRoom;

        [Header("Moving loot (workers)")]
        [Tooltip("On patrol it picks up loot lying on the floor nearby and puts what it carries down somewhere else.")]
        public bool MovesLoot;
        [Tooltip("How far it notices loot lying on the floor, metres (in a straight line over the navmesh).")]
        public float LootSeekRadius = 6f;
        [Tooltip("Chance to put down what it carries at a patrol stop.")]
        [Range(0f, 1f)] public float PutDownChance = 0.3f;
        [Tooltip("Seconds after a pickup or put-down before the next one.")]
        public float LootErrandCooldown = 12f;
        [Tooltip("How long lifting or lowering takes, seconds (the animation and the stop).")]
        public float LootHandleTime = 1.8f;

        [Header("Ears only (the listener)")]
        [Tooltip("0: off. Above 0, the robot has no rounds — it stands where it is — and it moves and strikes only while it " +
                 "hears: for this many seconds after the last noise it heard. Silence: it freezes as it is. It answers no alarm and no radio.")]
        public float HeardOnly;
        [Tooltip("How a robot that is a tripod props itself along (a body with a TripodRig).")]
        public TripodSettings Tripod = new();

        [Header("Attention")]
        [Tooltip("Above this suspicion a patrolling robot stops and stares.")]
        [SerializeField] internal float SuspiciousAt = 0.25f;
        [Tooltip("Suspicion lost per second while it senses nobody.")]
        [SerializeField] internal float SuspicionDecay = 0.35f;
        [Tooltip("Pause at a patrol point, seconds (random between min and max).")]
        [SerializeField] internal float PatrolWaitMin = 2.5f;
        [SerializeField] internal float PatrolWaitMax = 5f;
        [Tooltip("Pausing it looks around, where its view is free (LookRules): at least this far between two looks, degrees.")]
        [SerializeField] internal float PauseScanAngle = 55f;
        [Tooltip("The end of a pause: it turns to where it goes next this many seconds before it walks (a player sees it is about to move).")]
        [SerializeField] internal float PauseReadyTime = 1.1f;
        [Tooltip("Seconds it looks around after reaching a spot it went to check.")]
        [SerializeField] internal float InvestigateLookTime = 3f;
        [Tooltip("Seconds of staring before it walks over to check.")]
        [SerializeField] internal float StareTime = 4f;

        [Header("Docked (guards)")]
        [Tooltip("Woken by an alarm, a docked guard hunts through the house for this long after the last alarm, then goes back to its charging dock and sleeps.")]
        [SerializeField] internal float AlarmHuntTime = 60f;
    }

    /// <summary>
    /// A docked robot's shift (a guard): it rests at its charging dock, deaf and blind; an alarm
    /// wakes it — it runs to the alarm and hunts through the house; <see cref="RobotTraits.AlarmHuntTime"/> after the last
    /// alarm it walks back to the dock and rests again.
    /// </summary>
    public enum GuardShift : byte { Resting, Hunting, Returning }

    /// <summary>
    /// A robot off to recharge (<see cref="RobotBrain.GoCharge"/>): its battery ran flat, its attacks ran out
    /// (<see cref="RobotTraits.AttacksPerCharge"/>: a drone's net thrown) or a warden's locks — going to a charging dock
    /// (deaf and blind on the way, but a warden and a guard with some reserve left: <see cref="RobotTraits.ReserveTime"/>), charging there for <see cref="RobotTraits.RechargeTime"/> and until its
    /// battery is full; or neither.
    /// </summary>
    public enum RechargeStep : byte { None, Going, Charging }

    /// <summary>Strongest sensor contact of one frame (computed by the robot's sensors).</summary>
    public struct Sighting
    {
        public IIntruder Target;
        /// <summary>Suspicion per second.</summary>
        public float Rate { get; init; }
        /// <summary>Where to run while chasing (the target).</summary>
        public Vector3 ChasePoint { get; init; }

        public static Sighting None => default;
    }

    /// <summary>
    /// Decision making of a mobile robot (pure C#, unit tested with a fake body):
    /// patrol → suspicious (stops and stares) → investigate (walks to the spot, looks around) →
    /// alerted (stops: «Обнаружен нарушитель», a moment to react) → chase (hits).
    /// Sensors feed <see cref="OnSensed"/> / <see cref="OnNoise"/>; <see cref="Tick"/> runs once per frame.
    /// </summary>
    public sealed class RobotBrain
    {
        readonly RobotSenses m_Senses;
        readonly RobotTraits m_Traits;
        readonly IRobotBody m_Body;
        readonly System.Random m_Rng;

        public RobotState State { get; private set; }
        public float Suspicion { get; private set; }
        public IIntruder Target { get; private set; }
        public IIntruder Suspect { get; private set; }
        public Vector3 LastKnown { get; private set; }
        /// <summary>Where the last thing it noticed was (a seen player, a heard noise): it looks and walks there.</summary>
        public Vector3 LookPoint { get; private set; }

        float m_LastSense; // it last knew where its target was: by its own senses or told by another after them
        float m_OwnSense;  // … by its own senses
        float m_WaitUntil = -1f;
        float m_PauseStart;
        Vector3 m_PauseNext, m_LooksFrom;
        readonly System.Collections.Generic.List<Vector3> m_Looks = new();
        readonly Func<Vector3, float> m_FreeView;
        bool m_PauseReady;
        float m_NextAttack;
        float m_StateTime;
        float m_SnitchUntil = float.NegativeInfinity;

        public event Action<RobotState> StateChanged;

        /// <summary>It is off to recharge (<see cref="RechargeStep"/>).</summary>
        public RechargeStep Recharge { get; private set; }
        public bool Recharging => Recharge != RechargeStep.None;
        /// <summary>Off to recharge with its senses off: it notices nothing on the way and at the dock (all but a warden's trip and a guard's on its reserve).</summary>
        bool Blind => Recharging && !m_ChargeSees;
        Vector3 m_ChargeSpot;
        float m_ChargeAt;
        bool m_ChargeSees, m_ChargeBound;
        bool m_OnReserve; // its battery is flat and it is off to charge with its senses on (RobotTraits.ReserveTime)
        float m_Reserve;  // … the seconds it may still spend on whoever it notices
        int m_Spent;

        /// <summary>Off to charge its flat battery, with a reserve on the way (<see cref="RobotTraits.ReserveTime"/>) — left or spent: no strength to drag a body.</summary>
        public bool OnReserve => Recharging && m_OnReserve;
        /// <summary>That reserve is spent: it lets everything go, a blow it had drawn back too.</summary>
        public bool ReserveSpent => OnReserve && !m_ChargeSees;

        /// <summary>The dock it is off to recharge at (where no other robot should be sent), while <see cref="Recharging"/>.</summary>
        public Vector3 ChargeSpot => m_ChargeSpot;

        /// <summary>The longest it flies to its dock, seconds: a way it cannot finish — it charges where it got to.</summary>
        public const float RechargeTrip = 40f;

        /// <summary>
        /// Its body made an attack that spends a charge (a net thrown). The last one of the charge: it raises the alarm where
        /// the target is, forgets whom it was after and flies off to recharge at <paramref name="dock"/>.
        /// </summary>
        public void Spend(Vector3 dock, float now)
        {
            if (m_Traits.AttacksPerCharge <= 0 || Recharging || ++m_Spent < m_Traits.AttacksPerCharge) return;
            m_Spent = 0;
            m_Body.RaiseAlarm(Target != null ? Target.Position : LastKnown);
            GoCharge(dock, now, sees: false);
        }

        /// <summary>
        /// Off to recharge at <paramref name="dock"/> now: it forgets whom it was after (a chase ends here) and walks to the
        /// dock. <paramref name="sees"/>: it keeps its senses on the way (a warden out of locks can still report someone, and
        /// walks on to the dock after); otherwise deaf and blind until charged — but one gone flat that has a reserve
        /// (<see cref="RobotTraits.ReserveTime"/>) notices players until it is spent or the dock is reached. A docked robot going to its own dock rests there.
        /// </summary>
        public void GoCharge(Vector3 dock, float now, bool sees)
        {
            Target = null;
            Suspect = null;
            Suspicion = 0f;
            EndFloorSearch();
            SetState(RobotState.Patrol, now);
            Recharge = RechargeStep.Going;
            m_ChargeSpot = dock;
            m_ChargeAt = now;
            m_OnReserve = !sees && m_BatteryLife > 0f && m_Battery <= 0f && m_Traits.ReserveTime > 0f;
            m_Reserve = m_Traits.ReserveTime;
            m_ChargeSees = sees || m_OnReserve;
            m_ChargeBound = true;
            m_HomeBound = false;
            m_Body.MoveTo(dock, m_Traits.InvestigateSpeed);
        }

        /// <summary>The recharge's part of a tick; true while it drives the body (flying to the dock, charging there).</summary>
        bool TickRecharge(float now, float dt)
        {
            if (m_OnReserve && m_ChargeSees && State != RobotState.Patrol && (m_Reserve -= dt) <= 0f)
            {
                // the last of its battery is gone: it lets them go and walks on, deaf and blind
                m_ChargeSees = m_ChargeBound = false;
                Target = null;
                Suspect = null;
                Suspicion = 0f;
                SetState(RobotState.Patrol, now);
            }
            if (Recharging && m_ChargeSees && State != RobotState.Patrol)
            {
                // it noticed someone on its way: that first, then on to the dock
                if (Recharge == RechargeStep.Charging) Recharge = RechargeStep.Going;
                m_ChargeBound = false;
                return false;
            }
            switch (Recharge)
            {
                case RechargeStep.Going:
                    if (!m_ChargeBound)
                    {
                        m_Body.MoveTo(m_ChargeSpot, m_Traits.InvestigateSpeed);
                        m_ChargeBound = true;
                        m_ChargeAt = now;
                    }
                    var flat = m_ChargeSpot - m_Body.Position;
                    flat.y = 0f;
                    bool there = m_Body.Arrived && (flat.magnitude < 1.5f || now - m_ChargeAt > 1f); // (as near as its way goes)
                    if (there || now - m_ChargeAt > RechargeTrip)
                    {
                        if (Docked && (m_ChargeSpot - m_Dock).sqrMagnitude < 0.01f)
                        {
                            // home to its own dock: it rests there, filling up, until an alarm wakes it
                            Recharge = RechargeStep.None;
                            Rest(now);
                            return true;
                        }
                        Recharge = RechargeStep.Charging;
                        if (m_OnReserve) m_ChargeSees = false; // (asleep at the dock, as at its own)
                        m_ChargeAt = now;
                        m_Body.Stop();
                    }
                    else m_Body.Move(m_Traits.InvestigateSpeed);
                    return true;
                case RechargeStep.Charging:
                    m_Body.Stop();
                    if (now - m_ChargeAt < m_Traits.RechargeTime || m_BatteryLife > 0f && m_Battery < 1f) return true;
                    Recharge = RechargeStep.None; // charged: its rounds again
                    NextPatrolPoint();
                    return true;
            }
            return false;
        }

        /// <summary>Docked (a charging dock to rest at): the shift below drives it; otherwise it patrols as always.</summary>
        public bool Docked { get; private set; }
        public GuardShift Shift { get; private set; }
        Vector3 m_Dock, m_DockFacing;
        float m_HuntUntil;
        bool m_HomeBound;

        /// <summary>Gives it a charging dock: it rests there (from now) until an alarm wakes it.</summary>
        public void SetDock(Vector3 dock, Vector3 facing, float now)
        {
            Docked = true;
            m_Dock = dock;
            m_DockFacing = facing.sqrMagnitude > 1e-4f ? facing.normalized : Vector3.forward;
            Rest(now);
            m_RestFrom = 1f; // put into the house charged
            m_Battery = 1f;
        }

        /// <summary>Where it rests at its dock (its back to the station).</summary>
        public Vector3 DockSpot => m_Dock;

        /// <summary>
        /// Up from its dock for good (the house's awareness, <see cref="Game.Awareness.WakesAt"/>): from now on it walks rounds
        /// like any patrolling robot, answers alarms by going to check and never goes back to rest. A hunt or a check under
        /// way goes on.
        /// </summary>
        public void Undock(float now)
        {
            if (!Docked) return;
            bool resting = Resting;
            Docked = false;
            Shift = GuardShift.Resting; // (no shift without a dock)
            m_HomeBound = false;
            if (!resting && State != RobotState.Patrol) return; // (busy checking or chasing: that first)
            SetState(RobotState.Patrol, now);
            if (Recharging)
            {
                // flat on its way home: it goes on to that dock and charges there like any robot (no rest: it has no dock now)
                m_ChargeBound = false;
                return;
            }
            NextPatrolPoint(); // (one walking home: no more home)
        }

        /// <summary>Searching actively (the house's awareness): its rounds go at the speed of a check, with shorter pauses.</summary>
        public bool Searching { get; private set; }
        float m_SearchPause = 0.5f;

        /// <summary>
        /// An alarm called it to a floor: it goes there and searches that floor (its rounds are there, brisk as in an active
        /// search) for the time it was given, counted from when it has looked round where it was sent. Which floor, the body knows.
        /// </summary>
        public bool SearchingFloor { get; private set; }
        float m_SearchFor, m_SearchUntil;

        void TickFloorSearch(float now)
        {
            if (!SearchingFloor) return;
            if (m_SearchFor > 0f)
            {
                if (State != RobotState.Patrol) return; // still on its way, or after someone: the search comes then
                m_SearchUntil = now + m_SearchFor;
                m_SearchFor = 0f;
            }
            else if (now >= m_SearchUntil) SearchingFloor = false;
        }

        void EndFloorSearch()
        {
            SearchingFloor = false;
            m_SearchFor = 0f;
        }

        bool Brisk => Searching || SearchingFloor;

        /// <summary>Starts or ends the active search; <paramref name="pauseShare"/> — its pauses as a share of a patrol's.</summary>
        public void SetSearching(bool on, float pauseShare)
        {
            Searching = on;
            m_SearchPause = Mathf.Clamp(pauseShare, 0.05f, 1f);
        }

        float RoundSpeed => Brisk ? m_Traits.InvestigateSpeed : m_Traits.PatrolSpeed;

        /// <summary>
        /// Woken by hand (a mimic a player tried to search): it goes for <paramref name="who"/> at once, and when the hunt
        /// is over it settles at <paramref name="dock"/> instead of where it stood.
        /// </summary>
        public void Wake(IIntruder who, Vector3 dock, float now)
        {
            if (!Docked) return;
            m_Dock = dock;
            m_HuntUntil = now + m_Traits.AlarmHuntTime;
            Shift = GuardShift.Hunting;
            if (who != null && !who.IsDown) Detect(who, now);
        }

        /// <summary>Resting at its dock: no patrol, no senses — only an alarm wakes it.</summary>
        public bool Resting => Docked && Shift == GuardShift.Resting;

        /// <summary>
        /// An alarm calls it to <paramref name="position"/>: it runs there and then searches that floor for
        /// <paramref name="search"/> seconds (<see cref="SearchingFloor"/>). A docked robot resting or walking home wakes; one
        /// already hunting hunts longer. One busy with someone searches after that (a snitch goes back to its work).
        /// </summary>
        public void Alarm(Vector3 position, float now, float search = 0f)
        {
            if (Recharging || EarsOnly) return;
            if (Docked)
            {
                // woken on its dock it hunts as long as its battery lasts (one starved by a dialled-down dock barely gets up);
                // already up, a new alarm tops it up as before
                float charge = Shift == GuardShift.Resting ? Charge(now) : 1f;
                m_HuntUntil = now + m_Traits.AlarmHuntTime * charge;
                search *= charge;
                Shift = GuardShift.Hunting;
            }
            bool busy = State == RobotState.Chase || State == RobotState.Alerted;
            if (search > 0f && (!busy || m_Traits.CanAttack))
            {
                SearchingFloor = true;
                m_SearchFor = search;
            }
            if (!busy) BeginInvestigation(position, true, now);
        }

        float m_RestSince, m_RestFrom;

        /// <summary>
        /// The battery's charge left, 0..1: one with a battery that runs down (<see cref="SetBattery"/>) — what it has; else a
        /// docked robot's runs down while it hunts and fills on its dock (<see cref="BatteryRules.Charge"/>); one without a
        /// dock never goes to charge — full.
        /// </summary>
        public float Charge(float now) => m_BatteryLife > 0f ? m_Battery : !Docked ? 1f
            : BatteryRules.Charge(Shift, m_HuntUntil - now, m_Traits.AlarmHuntTime, now - m_RestSince, m_Traits.RechargeTime, m_RestFrom, m_ChargeRate);

        float m_BatteryLife, m_Battery = 1f;

        /// <summary>
        /// Its battery runs down whenever it is off a charging dock: full, it lasts <paramref name="life"/> seconds (0: it
        /// never runs down). Put into the house, a robot on its rounds starts with a share of its own (they do not all go to
        /// charge at once); a docked one starts full.
        /// </summary>
        public void SetBattery(float life)
        {
            m_BatteryLife = Mathf.Max(0f, life);
            m_Battery = m_BatteryLife > 0f && !Docked ? Range(BatteryRules.StartLow, 1f) : 1f;
        }

        /// <summary>On a charging dock: resting at its own or charging at one it went to.</summary>
        bool OnDock => Resting || Recharge == RechargeStep.Charging;

        /// <summary>
        /// Its battery's part of a frame (while it is not switched off): down off a dock, up on one — its own at its
        /// room's power dial (<see cref="SetChargeRate"/>), another at full speed.
        /// </summary>
        public void TickBattery(float dt)
        {
            if (m_BatteryLife <= 0f) return;
            m_Battery = BatteryRules.Step(m_Battery, OnDock, dt, m_BatteryLife, m_Traits.RechargeTime, Resting ? m_ChargeRate : 1f);
        }

        /// <summary>Its battery is flat and it is not on its way to charge yet: it must go now (<see cref="GoCharge"/>, by the body).</summary>
        public bool Flat => m_BatteryLife > 0f && m_Battery <= 0f && (!Recharging || m_ChargeSees && !m_OnReserve) && !Resting;

        float m_ChargeRate = 1f;

        /// <summary>How fast its dock charges it now (a share of its speed: a charging room's power dial, 0 once the room burnt out).</summary>
        public float ChargeRate => m_ChargeRate;

        /// <summary>
        /// Its dock's power changed (<see cref="Level.ChargePower.RateAt"/>): resting, it keeps what it has and fills on at the
        /// new speed from now.
        /// </summary>
        public void SetChargeRate(float rate, float now)
        {
            rate = Mathf.Max(0f, rate);
            if (Mathf.Approximately(rate, m_ChargeRate)) return;
            if (Resting)
            {
                m_RestFrom = Charge(now);
                m_RestSince = now;
            }
            m_ChargeRate = rate;
        }

        void Rest(float now)
        {
            m_RestFrom = Docked && Shift != GuardShift.Resting ? Charge(now) : m_RestFrom; // it fills from what it came home with
            m_RestSince = now;
            Shift = GuardShift.Resting;
            EndFloorSearch();
            Target = null;
            Suspect = null;
            Suspicion = 0f;
            SetState(RobotState.Patrol, now);
            m_Body.Stop();
        }

        /// <summary>The shift's part of a tick; true when it took the body over (resting or walking home).</summary>
        bool TickShift(float now, float dt)
        {
            if (!Docked) return false;
            switch (Shift)
            {
                case GuardShift.Resting:
                    m_Body.Stop();
                    m_Body.Face(m_Body.Position + m_DockFacing, dt * 0.5f);
                    return true;
                case GuardShift.Hunting:
                    // the hunt is over once it has nobody in sight and no spot to check: it heads home
                    if (now >= m_HuntUntil && State == RobotState.Patrol && !SearchingFloor)
                    {
                        Shift = GuardShift.Returning;
                        m_Body.MoveTo(m_Dock, m_Traits.PatrolSpeed);
                        m_HomeBound = true;
                        return true;
                    }
                    return false;
                case GuardShift.Returning:
                    if (State != RobotState.Patrol) { m_HomeBound = false; return false; } // noticed something on the way: that first
                    var flat = m_Dock - m_Body.Position;
                    flat.y = 0f;
                    if (m_HomeBound && m_Body.Arrived && flat.magnitude < 1.5f) { Rest(now); return true; }
                    if (!m_HomeBound) { m_Body.MoveTo(m_Dock, m_Traits.PatrolSpeed); m_HomeBound = true; }
                    else m_Body.Move(m_Traits.PatrolSpeed);
                    return true;
            }
            return false;
        }

        public RobotBrain(RobotSenses senses, RobotTraits traits, IRobotBody body, System.Random rng)
        {
            m_Senses = senses;
            m_Traits = traits;
            m_Body = body;
            m_Rng = rng;
            m_FreeView = body.FreeView;
        }

        bool Detected => State == RobotState.Alerted || State == RobotState.Chase && Target != null;

        /// <summary>Awareness for the HUD: full once it has detected someone, otherwise the suspicion.</summary>
        public float Awareness => Detected ? 1f : Suspicion;
        /// <summary>Whom the awareness refers to.</summary>
        public IIntruder AwarenessFocus => State == RobotState.Chase && Target != null ? Target : Suspect;

        // ------------------------------------------------------------------ input

        /// <summary>The strongest sensor contact of this frame (eyes, floor) — or none.</summary>
        public void OnSensed(in Sighting s, float now, float dt)
        {
            if (Resting) return; // asleep on its dock
            if (s.Target == null || Blind) // (off to recharge: nothing else matters)
            {
                if (State != RobotState.Alerted && (Blind || now - m_LastHeard > m_Senses.HeardHold)) Suspicion = Mathf.Max(0f, Suspicion - m_Traits.SuspicionDecay * dt);
                return;
            }
            if (State == RobotState.Chase)
            {
                if (s.Target != Target) return; // busy with someone else
                LastKnown = s.ChasePoint;
                m_LastSense = m_OwnSense = now;
                return;
            }
            if (State == RobotState.Alerted)
            {
                if (s.Target == Suspect) LookPoint = s.Target.Position;
                return;
            }
            Suspect = s.Target;
            LookPoint = s.Target.Position;
            Suspicion = Mathf.Min(1f, Suspicion + s.Rate * dt);
            if (Suspicion >= 1f) Detect(s.Target, now);
            // Only a patrolling robot stops to stare; one already walking over to check keeps walking.
            else if (Suspicion > m_Traits.SuspiciousAt && State == RobotState.Patrol) SetState(RobotState.Suspicious, now);
        }

        /// <summary>It is after <paramref name="who"/> and has them in its own senses now: it can tell another where they are (<see cref="Told"/>).</summary>
        public bool Follows(IIntruder who, float now) => State == RobotState.Chase && who != null && Target == who && now - m_OwnSense < 0.5f;

        /// <summary>
        /// Another robot after the same one has them in sight at <paramref name="at"/>: it does not lose them while that lasts
        /// (two guards in one corridor: the one behind stopped, the other ran on). A robot without eyes goes by its own senses.
        /// </summary>
        public void Told(Vector3 at, float now)
        {
            if (State != RobotState.Chase || BlindChase) return;
            if (now - m_OwnSense >= 0.5f) LastKnown = at;
            m_LastSense = now;
        }

        /// <summary>
        /// A noise at <paramref name="position"/> that adds <paramref name="suspicion"/> (by its loudness at the robot,
        /// see <see cref="SensorMath.NoiseSuspicion"/>). Quiet ones make it glance, louder ones send it to check,
        /// enough of them — it has detected the source.
        /// </summary>
        public void OnNoise(Vector3 position, float suspicion, IIntruder source, float now)
        {
            if (m_Senses.HearingMultiplier <= 0f) return;
            if (suspicion > 0f && !Resting && !Blind)
            {
                m_LastHeard = now;
                if (source != null)
                {
                    m_HeardSource = source;
                    m_HeardSuspicion = suspicion;
                }
            }
            OnStimulus(position, suspicion * Mathf.Max(0f, m_Senses.HearingSpeed), source, now, m_Senses.SureByEar);
        }

        float m_LastHeard = float.NegativeInfinity;
        IIntruder m_HeardSource;      // whom the last noise came from, and how much suspicion it gave (HearingLinger)
        float m_HeardSuspicion;

        /// <summary>
        /// The last noise still rings (<see cref="RobotSenses.HearingLinger"/>): its source is heard where it is now, and the
        /// noise's suspicion goes on adding up over the linger — between two steps of a player running past it the robot
        /// no longer loses him (it heard each step only for its instant, at the spot it was made).
        /// </summary>
        void TickLinger(float now, float dt)
        {
            float linger = m_Senses.HearingLinger;
            if (linger <= 0f || m_HeardSource == null || now - m_LastHeard > linger || Resting || Blind) return;
            if (m_HeardSource.IsDown) { m_HeardSource = null; return; }
            OnStimulus(m_HeardSource.Position, m_HeardSuspicion * Mathf.Max(0f, m_Senses.HearingSpeed) * dt / linger, m_HeardSource, now, m_Senses.SureByEar);
        }

        /// <summary>
        /// It may move and strike now: always, but for a robot of ears only (<see cref="RobotTraits.HeardOnly"/>) — that one
        /// only for a moment after each noise it hears.
        /// </summary>
        public bool Hears(float now) => m_Traits.HeardOnly <= 0f || now - m_LastHeard <= m_Traits.HeardOnly;

        /// <summary>A robot of ears only: no rounds, no answer to alarms.</summary>
        bool EarsOnly => m_Traits.HeardOnly > 0f;

        /// <summary>A floor wave caught a moving player (seismic): like a noise, but felt through walls.</summary>
        public void OnFelt(Vector3 position, float suspicion, IIntruder source, float now) => OnStimulus(position, suspicion, source, now);

        /// <summary>The most suspicion noises alone give a robot that is not <see cref="RobotSenses.SureByEar"/>.</summary>
        public const float HeardMost = 0.6f;

        void OnStimulus(Vector3 position, float suspicion, IIntruder source, float now, bool sure = true)
        {
            if (suspicion <= 0f || Resting || Blind) return;
            if (State == RobotState.Chase)
            {
                if (source != null && source == Target)
                {
                    LastKnown = position;
                    if (sure) m_LastSense = m_OwnSense = now; // (else it goes where it heard them, but gives up unless it sees them)
                }
                return;
            }
            if (State == RobotState.Alerted) return;
            bool person = source != null && !source.IsDown;
            if (person) Suspect = source;
            LookPoint = position;
            Suspicion = Mathf.Max(Suspicion, Mathf.Min(sure ? 1f : HeardMost, Suspicion + suspicion));
            if (sure && Suspicion >= 1f && person) Detect(source, now);
            else if (Suspicion > m_Traits.SuspiciousAt) BeginInvestigation(position, false, now);
            else if (State == RobotState.Patrol) SetState(RobotState.Suspicious, now); // turns to the sound
        }

        /// <summary>Go and check a spot (radio call, alarm, noise). Ignored once it has detected someone.</summary>
        /// <summary>
        /// Goes where it is called (<see cref="Investigate"/>, an alarm: <see cref="Alarm"/>): not chasing or warning, not
        /// on its way to charge, not ears only; resting — only a docked guard woken by an alarm.
        /// </summary>
        public bool Answers(bool alarm) =>
            State != RobotState.Chase && State != RobotState.Alerted && !Recharging && !EarsOnly && (!Resting || (alarm && Docked));

        public void Investigate(Vector3 position, bool alarm, float now)
        {
            if (State == RobotState.Chase || State == RobotState.Alerted || Resting || Recharging || EarsOnly) return; // (ears only: what it hears itself)
            BeginInvestigation(position, alarm, now);
        }

        /// <summary>Hacked: forget everything (a docked robot: back to resting where it is woken next).</summary>
        public void Reset(float now)
        {
            Target = null;
            Suspect = null;
            Suspicion = 0f;
            SetState(RobotState.Patrol, now);
            EndFloorSearch();
            if (Docked && Shift == GuardShift.Hunting) m_HuntUntil = now; // its hunt is over: home when it wakes
        }

        // ------------------------------------------------------------------ decisions

        void BeginInvestigation(Vector3 position, bool alarm, float now)
        {
            LastKnown = position;
            LookPoint = position;
            SetState(RobotState.Investigate, now);
            m_InvestigateSpeed = alarm ? m_Traits.ChaseSpeed * 0.85f : m_Traits.InvestigateSpeed;
            m_Body.MoveTo(position, m_InvestigateSpeed);
            m_WaitUntil = -1f;
        }

        float m_InvestigateSpeed;

        /// <summary>Noticed for sure: stop, face the intruder and warn («Обнаружен нарушитель») before acting.</summary>
        void Detect(IIntruder p, float now)
        {
            if (State == RobotState.Chase || State == RobotState.Alerted) return;
            if (!m_Traits.CanAttack && now < m_SnitchUntil) return; // reported recently
            Suspect = p;
            Suspicion = 1f;
            LookPoint = p.Position;
            m_Body.Stop();
            SetState(RobotState.Alerted, now);
        }

        /// <summary>
        /// Something more urgent than whoever it is busy with (a renegade sees a servant dragging a player:
        /// <see cref="RescueRules"/>): it lets its suspect or its chase go and turns on <paramref name="to"/> — the warning
        /// starts anew, at this one. Nothing for a calm robot (it notices the ordinary way, <see cref="OnSensed"/>), one
        /// asleep on its dock or off to recharge, or one already after <paramref name="to"/>.
        /// </summary>
        public void TurnOn(IIntruder to, float now)
        {
            if (to == null || Resting || Blind) return;
            if (State != RobotState.Chase && State != RobotState.Alerted) return;
            if (State == RobotState.Chase ? Target == to : Suspect == to) return;
            Target = null;
            Suspect = to;
            Suspicion = 1f;
            LookPoint = to.Position;
            m_Body.Stop();
            SetState(RobotState.Alerted, now);
            m_StateTime = now; // (already warning someone else: the warning is this one's from now)
        }

        /// <summary>
        /// Attacked by <paramref name="attacker"/> (a renegade going for it, or seen going for one of its own: <see cref="RescueRules.Answers"/>):
        /// it needs no suspicion to fill — it turns to the attacker and warns at once, then acts as on an intruder (a fighter
        /// chases and strikes it and radios the others, a snitch raises the alarm). One already after the attacker only learns
        /// where it is now; one after someone else turns on it. Nothing for one asleep on its dock, off to recharge or of ears only.
        /// </summary>
        public void FightBack(IIntruder attacker, float now)
        {
            if (attacker == null || attacker.IsDown || Resting || Blind || EarsOnly) return;
            m_Foe = attacker;
            switch (State)
            {
                case RobotState.Chase:
                    if (Target != attacker) TurnOn(attacker, now);
                    else
                    {
                        LastKnown = attacker.Position;
                        m_LastSense = m_OwnSense = now;
                    }
                    return;
                case RobotState.Alerted:
                    if (Suspect != attacker) TurnOn(attacker, now);
                    else LookPoint = attacker.Position;
                    return;
                default:
                    Detect(attacker, now);
                    return;
            }
        }

        // the robot it last fought back against: its chase sounds no alarm (AlarmOnDetect is for intruders)
        IIntruder m_Foe;

        /// <summary>The warning is over: a fighter chases («Веду преследование»), a snitch raises the alarm.</summary>
        void Act(IIntruder p, float now)
        {
            if (!m_Traits.CanAttack)
            {
                // Snitch: cannot fight, so it reports the intruder to everyone and goes back to work.
                m_SnitchUntil = now + m_Traits.SnitchCooldown;
                Suspicion = 0f;
                m_Body.RaiseAlarm(LookPoint);
                SetState(RobotState.Suspicious, now);
                m_Body.Stop();
                return;
            }
            if (m_Traits.AlarmOnDetect && p != m_Foe) m_Body.RaiseAlarm(LookPoint); // (a fight with a robot: the radio only)
            m_Body.CallForBackup(LookPoint, p.GroundVelocity);
            Target = p;
            Suspicion = 1f;
            // Runs to where it last noticed them: hiding during the warning pays off.
            LastKnown = LookPoint;
            m_LastSense = m_OwnSense = now;
            SetState(RobotState.Chase, now);
            m_Body.MoveTo(LastKnown, m_Traits.ChaseSpeed);
        }

        public void Tick(float now, float dt)
        {
            TickFloorSearch(now);
            if (TickRecharge(now, dt)) return;
            if (TickShift(now, dt)) return;
            TickLinger(now, dt);
            if (!Hears(now))
            {
                // silence: it stands as it is — no step, no turn, no strike; long enough, and it forgets whom it was after
                m_Body.Stop();
                if (State != RobotState.Patrol && now - m_LastHeard > m_Traits.HeardOnly + m_Traits.LoseTargetAfter + m_Traits.InvestigateLookTime)
                {
                    Target = null;
                    Suspect = null;
                    Suspicion = 0f;
                    SetState(RobotState.Patrol, now);
                }
                return;
            }
            switch (State)
            {
                case RobotState.Patrol:
                    if (EarsOnly) { m_Body.Stop(); break; } // no rounds: it stands where it is until it hears something
                    if (!m_Body.Arrived)
                    {
                        m_Body.Move(RoundSpeed);
                        break;
                    }
                    if (m_WaitUntil < 0f)
                    {
                        m_WaitUntil = now + Range(m_Traits.PatrolWaitMin, m_Traits.PatrolWaitMax) * (Brisk ? m_SearchPause : 1f);
                        m_PauseStart = now;
                        PickLooks();
                        m_PauseReady = false;
                    }
                    m_Body.Stop();
                    switch (PausePhase(now - m_PauseStart, m_WaitUntil - m_PauseStart, m_Traits.PauseReadyTime))
                    {
                        case PatrolPause.Scan:
                            // slowly from one open view to the next: a robot that has stood a while
                            m_Body.Face(m_Body.Position + LookRules.At(m_Looks, now - m_PauseStart - SettleTime, m_WaitUntil - m_PauseStart - SettleTime - m_Traits.PauseReadyTime), dt * 0.45f);
                            break;
                        case PatrolPause.Ready:
                            // about to go: it picks the next point and turns to it first
                            if (!m_PauseReady) { m_PauseNext = m_Body.PlanNextPatrolPoint(); m_PauseReady = true; }
                            m_Body.Face(m_PauseNext, dt * 0.6f);
                            break;
                    }
                    if (now > m_WaitUntil) NextPatrolPoint();
                    break;

                case RobotState.Suspicious:
                    m_Body.Stop();
                    m_Body.Face(LookPoint, dt);
                    if (!m_Traits.CanAttack && now < m_SnitchUntil)
                    {
                        if (now - m_StateTime > 3f) BackToPatrol(now);
                    }
                    else if (Suspicion <= 0.05f) SetState(RobotState.Patrol, now);
                    else if (now - m_StateTime > m_Traits.StareTime) BeginInvestigation(LookPoint, false, now);
                    break;

                case RobotState.Investigate:
                    if (m_Body.Arrived)
                    {
                        if (m_WaitUntil < 0f)
                        {
                            m_WaitUntil = now + m_Traits.InvestigateLookTime;
                            if (m_Looks.Count == 0 || (m_Body.Position - m_LooksFrom).sqrMagnitude > 0.1f) // (noise after noise begins the look-round anew)
                                PickLooks();
                        }
                        // looks around: wherever its view is free from here
                        m_Body.Face(m_Body.Position + LookRules.At(m_Looks, m_Traits.InvestigateLookTime - (m_WaitUntil - now), m_Traits.InvestigateLookTime), dt * 0.7f);
                        if (now > m_WaitUntil) BackToPatrol(now);
                    }
                    // on its way: walking on after it stood for a doorway or a door (which stops the body) — else it stood
                    // there for good, a jam for everyone behind it
                    else m_Body.Move(m_InvestigateSpeed);
                    break;

                case RobotState.Alerted:
                    m_Body.Stop();
                    m_Body.Face(LookPoint, dt);
                    if (Suspect == null || Suspect.IsDown)
                    {
                        Suspect = null;
                        Suspicion = 0f;
                        BackToPatrol(now);
                    }
                    else if (now - m_StateTime >= m_Traits.WarningTime) Act(Suspect, now);
                    break;

                case RobotState.Chase:
                    if (Target == null || Target.IsDown)
                    {
                        Target = null;
                        Suspicion = 0f;
                        BackToPatrol(now);
                        break;
                    }
                    if (now - m_LastSense > m_Traits.LoseTargetAfter)
                    {
                        // Lost them: go to the last known spot and look around.
                        Target = null;
                        Suspicion = 0.3f;
                        BeginInvestigation(LastKnown, false, now);
                        break;
                    }
                    // a robot without eyes knows only where it last sensed them (a noise, a tremor): it goes there and
                    // strikes there, and only while that is fresh — a player gone silent beside it is not found (the play of
                    // 2026-12-17: the banshee shrieked at players it could not hear)
                    var aim = BlindChase ? LastKnown : Target.Position;
                    var to = aim - m_Body.Position;
                    float above = to.y;
                    to.y = 0; // flying robots dive at the player
                    // a blow from the floor: not at someone a flight of stairs up or down (it struck through the landing)
                    // (no reach — the thumper — strikes nothing, even standing on the spot it heard: the play of 2026-12-18)
                    bool inReach = m_Traits.CanAttack && m_Traits.AttackRange > 0f && to.magnitude <= m_Traits.AttackRange
                                   && (!BlindChase || now - m_LastSense <= BlindStrikeFresh)
                                   && (RoleRules.Ranged(m_Traits.Attack) || m_Traits.HoverHeight > 0f || TelegraphRules.ReachesHeight(above));
                    // an attack made from afar (a shot, a net, a shriek): it stands while it has them in reach and in its senses
                    if (inReach && RoleRules.Ranged(m_Traits.Attack) && now - m_OwnSense < 1f) m_Body.Stop();
                    else m_Body.MoveTo(LastKnown, m_Traits.ChaseSpeed);
                    if (inReach)
                    {
                        m_Body.Face(aim, dt);
                        if (now >= m_NextAttack)
                        {
                            m_NextAttack = now + m_Traits.AttackCooldown;
                            m_Body.Attack(Target);
                        }
                    }
                    break;
            }
        }

        /// <summary>It chases without eyes: by what it last heard or felt, not by where its target is.</summary>
        bool BlindChase => !m_Senses.HasEyes;

        /// <summary>A robot without eyes strikes only this soon after it last sensed its target, seconds.</summary>
        public const float BlindStrikeFresh = 1.2f;

        /// <summary>
        /// Its way is blocked again and again (a crowd in a narrow place): it gives up where it was going — a spot it went to
        /// check, a patrol point — and goes on its rounds elsewhere. Not while it chases or warns, rests, is off to charge or
        /// walks home to its dock, nor one of ears only. True if it gave up.
        /// </summary>
        public bool GiveUpGoal(float now)
        {
            if (Resting || Recharging || EarsOnly || Docked && Shift == GuardShift.Returning) return false;
            switch (State)
            {
                case RobotState.Investigate:
                    BackToPatrol(now);
                    return true;
                case RobotState.Patrol:
                    NextPatrolPoint();
                    return true;
                default:
                    return false;
            }
        }

        void BackToPatrol(float now)
        {
            SetState(RobotState.Patrol, now);
            NextPatrolPoint();
        }

        /// <summary>The phases of a pause at a patrol point, readable from afar: it stops, looks around, turns to go.</summary>
        public enum PatrolPause { Settle, Scan, Ready }

        /// <summary>Which phase a pause is in, <paramref name="t"/> seconds into a pause of <paramref name="length"/> (pure).</summary>
        public static PatrolPause PausePhase(float t, float length, float ready)
        {
            if (t >= length - ready) return PatrolPause.Ready;
            return t < SettleTime ? PatrolPause.Settle : PatrolPause.Scan;
        }

        const float SettleTime = 0.6f;

        void PickLooks()
        {
            m_LooksFrom = m_Body.Position;
            LookRules.Pick(m_Body.Forward, m_FreeView, m_Traits.PauseScanAngle, m_Looks);
        }

        void NextPatrolPoint()
        {
            m_WaitUntil = -1f;
            if (EarsOnly) { m_Body.Stop(); return; } // it stays where the trail went cold
            m_Body.PatrolToNextPoint();
        }

        void SetState(RobotState s, float now)
        {
            if (State == s) return;
            State = s;
            m_StateTime = now;
            StateChanged?.Invoke(s);
        }

        float Range(float min, float max) => min + (float)m_Rng.NextDouble() * (max - min);
    }
}
