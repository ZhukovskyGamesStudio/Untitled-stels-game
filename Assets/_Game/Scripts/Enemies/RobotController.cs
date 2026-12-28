using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Enemies
{
    /// <summary>
    /// Mobile robot on the navmesh. This component is the robot's body and sensors (server side);
    /// decisions live in <see cref="RobotBrain"/>. Which sensors it has and how it moves is configured per prefab
    /// (<see cref="Senses"/>, <see cref="Traits"/>): guard, listener, drone, thumper, worker, sweeper and the rest.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class RobotController : Detector, IRobotBody
    {
        // what it takes from the run (null with no game)
        static IAlarm Alarm => Run.Alarm;
        static bool InRun => Run.Active;
        static IItemSpawner Items => Run.Items;
        static IRunView View => Run.View;
        static GameDanger RunDanger => Run.Danger;

        RobotDoorways m_Doorways;
        RobotCarrier m_Carrier;
        RobotLootErrands m_Errands;
        RobotRoles m_Roles;
        RobotTelegraph m_Telegraph;
        RobotTripodGait m_Gait;
        RobotFeud m_Feud;
        RobotTarget m_AsTarget;
        /// <summary>At doorways: waiting at shut doors, letting others through, getting unstuck.</summary>
        internal RobotDoorways Doorways => m_Doorways ??= new RobotDoorways(this);
        /// <summary>Dragging knocked-out players to their place.</summary>
        internal RobotCarrier Carrier => m_Carrier ??= new RobotCarrier(this);
        /// <summary>A worker's errands with loot.</summary>
        internal RobotLootErrands Errands => m_Errands ??= new RobotLootErrands(this);
        /// <summary>The kind's role and attack.</summary>
        internal RobotRoles Roles => m_Roles ??= new RobotRoles(this);
        /// <summary>The windup before an attack and how every peer shows it.</summary>
        internal RobotTelegraph Telegraph => m_Telegraph ??= new RobotTelegraph(this);
        /// <summary>A tripod's own walk.</summary>
        internal RobotTripodGait Gait => m_Gait ??= new RobotTripodGait(this);
        /// <summary>A renegade's quarrel with the servants (the nurse).</summary>
        internal RobotFeud Feud => m_Feud ??= new RobotFeud(this);
        /// <summary>This robot as another robot's target (<see cref="RobotFeud"/>).</summary>
        internal RobotTarget AsTarget => m_AsTarget ??= new RobotTarget(this);

        static readonly List<RobotController> s_Robots = new();
        public static readonly Registry<RobotController> Robots = new(s_Robots);
        static readonly List<RobotController> s_Workers = new(), s_Mufflers = new(), s_Feuding = new();
        /// <summary>Those that carry loot about (<see cref="RobotTraits.MovesLoot"/>).</summary>
        internal static readonly Registry<RobotController> Workers = new(s_Workers);
        /// <summary>Those that smother the sound round them (<see cref="SoundMufflers"/>).</summary>
        internal static readonly Registry<RobotController> Mufflers = new(s_Mufflers);
        /// <summary>The renegades at odds with the servants (<see cref="RobotFeud"/>).</summary>
        internal static readonly Registry<RobotController> Feuding = new(s_Feuding);

        [Tooltip("How this kind senses, moves and is animated (Robot<Kind>Config next to the prefab).")]
        [SerializeField] internal RobotProfile Profile;

        public override DetectorProfile ProfileBase => Profile;
        public RobotSenses Senses => Profile.Senses;
        public RobotTraits Traits => Profile.Traits;

        RobotDefinition m_Definition;

        /// <summary>A robot made of parts (<see cref="RobotParts"/>): its behaviour, animation, faction and sounds come from <paramref name="definition"/>.</summary>
        internal void UseParts(RobotDefinition definition)
        {
            m_Definition = definition;
            Profile = definition.Behaviour;
        }

        /// <summary>How it sounds (null for a robot not yet made of parts: the sound director's tables by kind).</summary>
        public RobotSoundSet Sounds => m_Definition != null && m_Definition.Sounds != null ? m_Definition.Sounds : null;

        public override AnimationSettings Animation =>
            m_Definition != null && m_Definition.Animation != null ? m_Definition.Animation.Settings : base.Animation;

        public override Faction Faction => m_Definition != null ? m_Definition.Faction : base.Faction;

        [Header("Parts")]
        [SerializeField] internal Transform Eye;
        [Tooltip("Ring of a shriek's reach (the banshee): drawn in as it draws breath, out as it lands. No other attack has one.")]
        [SerializeField] internal RadioRipple RadioRipplePrefab;
        [Tooltip("Where its spoken lines come from (walls, rooms, real distance fade).")]
        [SerializeField] internal Audio.RobotMouth Mouth;
        [Tooltip("Ring running along the floor when a seismic robot stomps.")]
        [SerializeField] internal RadioRipple StompRipplePrefab;
        [Tooltip("Spinning floor lidar (robots with Senses.LidarRange > 0).")]
        [SerializeField] internal RobotLidar Lidar;
        [Tooltip("Where what it carries shows (workers, the cage's key on a guard): the thing's model hangs here.")]
        [SerializeField] internal Transform CargoSlot;
        [SerializeField] internal ItemVisuals CargoVisuals;

        /// <summary>What it is doing (the replicated mode's low bits; the top bit: resting on its dock).</summary>
        public RobotState State => (RobotState)(Mode & 0x0F);
        /// <summary>After another robot (every peer: a bit of the replicated mode): it draws its weapon, the nurse her hammer.</summary>
        public bool ArmedShown => (Mode & 0x20) != 0;
        /// <summary>Resting on its charging dock (every peer: the top bit of the replicated mode).</summary>
        public bool RestingShown => (Mode & 0x80) != 0;
        /// <summary>Up a wall at its work (the repairman at a high grille; every peer: a bit of the replicated mode).</summary>
        public bool ClimbingShown => (Mode & 0x40) != 0;
        /// <summary>Its net is thrown and there is no new one yet (the drone; every peer: a bit of the replicated mode).</summary>
        public bool NetSpentShown => (Mode & 0x10) != 0;
        /// <summary>The drone's body (null on any other robot).</summary>
        internal DroneBody Drone { get; set; }
        /// <summary>The polluter's body (null on any other robot).</summary>
        internal WasherBody Washer { get; set; }
        byte ModeOf(RobotState s) => (byte)((byte)s | (Roles.NetSpent ? 0x10 : 0) | (m_Brain != null && m_Brain.Resting ? 0x80 : 0) | (Roles.Climbing ? 0x40 : 0) | (Feud.Armed ? 0x20 : 0));

        internal NavMeshAgent Agent;
        internal RobotBrain m_Brain;

        public RobotBrain Brain => m_Brain;
        public float Suspicion => m_Brain?.Suspicion ?? 0f;
        public override bool IsInvestigating => State == RobotState.Investigate;
        public override bool IsChasing => State == RobotState.Chase;
        /// <summary>The warning moment: it has noticed someone and is about to chase («Обнаружен нарушитель»).</summary>
        public bool IsAlerted => State == RobotState.Alerted;

        protected override bool AtEase => State == RobotState.Patrol;
        /// <summary>Its eye glows only when it sees; its ear lamps only when it hears.</summary>
        public override bool GlowEyes => Profile != null && Senses.HasEyes;
        public override bool GlowEars => Profile != null && Senses.HearingMultiplier > 0f;

        protected override Color StatusColor =>
            SecurityPalette.ForState(State, SecurityPalette.Calm);

        // ------------------------------------------------------------------ lifecycle

        protected override void OnSpawned()
        {
            s_Robots.Add(this);
            if (Traits.MovesLoot) s_Workers.Add(this);
            if (Senses.MuffleRadius > 0f) s_Mufflers.Add(this);
            if (Traits.FightsServants) s_Feuding.Add(this);
            Agent = GetComponent<NavMeshAgent>();
            if (!IsServer) return;

            Agent.enabled = true;
            // robots do not climb ladders (the shaft's link is the storage robot's alone); stairs only on legs
            int mask = NavMesh.AllAreas & ~(1 << LevelMetrics.LadderArea);
            Agent.areaMask = Traits.CanUseStairs ? mask : mask & ~(1 << LevelMetrics.StairsArea);
            Agent.baseOffset = Traits.HoverHeight;
            Agent.Warp(transform.position);
            Agent.speed = Traits.PatrolSpeed;
            Doorways.SetUpAvoidance();
            // Everything random about this robot comes from its own stream of the house seed (the n-th robot spawned).
            var rng = LevelRandom.Next(RandomChannel.Robots);
            if (Traits.CargoChance > 0f && rng.Value() < Traits.CargoChance)
            {
                byte shape = ItemCatalog.LootShape(rng);
                SetCargo(EncodeCargo(shape, ItemCatalog.FreshColor(shape, ItemCatalog.RandomColor(rng, 0))));
            }
            m_NextStomp = Time.time + rng.Range(0.5f, Senses.SeismicPeriod);

            m_Brain = new RobotBrain(Senses, Traits, this, new System.Random(rng.Next()));
            m_Brain.StateChanged += s =>
            {
                SetMode(ModeOf(s));
                if (s == RobotState.Alerted) RunDanger?.SpottedServer(NetId, Faction); // (spotted someone: the house hears of it)
            };
            Errands.LootRng = new System.Random(rng.Next());
            Roles.BeginRoleServer();
            // every mobile servant's battery runs down off a dock (2026-12-18 playtest); not a renegade's, not the listener's (no rounds)
            m_Brain.SetBattery(Faction == Faction.Servant && Traits.HeardOnly <= 0f ? Tuning.Level.Security.Charging.BatteryLife : 0f);
            Gait.BeginTripodServer();
            NoiseSystem.OnNoise.Listen(OnNoise);
            if (Traits.HeardOnly <= 0f) PatrolToNextPoint(); // (ears only: it stands where it was put)
        }

        protected override void OnDespawned()
        {
            s_Robots.Remove(this);
            s_Workers.Remove(this);
            s_Mufflers.Remove(this);
            s_Feuding.Remove(this);
            if (IsServer) NoiseSystem.OnNoise.Unlisten(OnNoise);
        }

        public override bool CanBeHackedFrom(Vector3 player, float reach) =>
            !IsHacked && (GivesCargo ? Hacking.CanHackDevice(transform.position, player, reach)
                : Hacking.CanHackRobot(transform.position, transform.forward, player, State is RobotState.Chase or RobotState.Alerted, reach));

        /// <summary>
        /// A worker with something in its bed: a player in reach, from any side, just takes it (no hack, no keyboard) —
        /// E on it is "take", and only an empty worker is hacked.
        /// </summary>
        public bool GivesCargo => Profile != null && Traits.MovesLoot && Cargo >= 0 && !IsHacked;

        protected override void OnHackedServer()
        {
            m_Brain?.Reset(Time.time);
            if (Agent != null && Agent.isOnNavMesh)
            {
                Agent.isStopped = true;
                Agent.velocity = Vector3.zero; // dead where it stands: no rolling on (the agent would brake slowly)
            }
            Carrier.DropHauledServer(); // the body on its back falls where it stands
            Roles.EndRoleErrand();
            Errands.EndLootErrand(); // whatever it was lifting or lowering falls in front of it
            Errands.WasRobbed = false;
            DropCargoServer();
        }

        /// <summary>
        /// Server: struck by another robot (the nurse's hammer): off for <paramref name="seconds"/> like a hacked one — what
        /// it dragged falls where it stands — and no slot of the team's hacks is taken. Every peer hears the blow.
        /// </summary>
        public void KnockOutServer(float seconds)
        {
            if (!IsServer) return;
            Pulse(PulseStruck);
            HackServer(Mathf.Max(seconds, 0.1f));
        }

        /// <summary>Server: searched by a player with no keyboard: what it carries (the cage's key, loot) falls off; it is not hacked.</summary>
        public void SearchServer() => DropCargoServer();

        /// <summary>Server: a hacked worker drops what it carried in front of itself — take it.</summary>
        void DropCargoServer()
        {
            if (Cargo < 0 || !InRun) return;
            var (shape, color) = DecodeCargo(Cargo);
            SetCargo(-1);
            var at = transform.position + transform.forward * 0.8f;
            if (NavMesh.SamplePosition(at, out var hit, 1.5f, NavMesh.AllAreas)) at = hit.position;
            Items.SpawnItemServer(shape, color, at + Vector3.up * 0.02f, transform.eulerAngles.y);
        }

        protected override void OnStatusChanged()
        {
            ShowCargo();
            // its light is its zone: shone only while it sees (a blind robot has none)
            if (GlowEyes && Profile != null && Status.Light != null) FieldBeam.Shine(Status.Light, Field(out var field) && field.Kind == FieldKind.Cone, EyeCone);
        }

        readonly ItemModel m_CargoModel = new();

        /// <summary>What it carries hangs in its slot, looking as it does on a floor.</summary>
        void ShowCargo()
        {
            if (CargoSlot == null) return;
            var (shape, color) = Cargo >= 0 ? DecodeCargo(Cargo) : ((byte)0, (byte)0);
            m_CargoModel.Show(CargoSlot, CargoVisuals, Cargo >= 0 ? shape : -1, color);
        }

        /// <summary>Server: the robot carries this thing (the cage's key on a guard's back); hacked, it drops it.</summary>
        public void CarryServer(byte shape, byte color)
        {
            if (IsServer) SetCargo(EncodeCargo(shape, color));
        }

        /// <summary>Server: go and check a spot (alarm, radio).</summary>
        public void InvestigateServer(Vector3 position, bool alarm)
        {
            if (Hauling) return; // (busy with a body)
            if (alarm) Searching();
            m_Brain?.Investigate(position, alarm, Time.time);
        }

        /// <summary>Until then it searches the dead rooms too (an alarm made it hunt: <see cref="DangerZones.Patrols"/>).</summary>
        float m_SearchUntil = -1f;
        void Searching() => m_SearchUntil = Time.time + Tuning.Level.Security.Danger.DeadSearchTime;
        /// <summary>Hunting intruders after an alarm: its rounds take in the dead rooms as well.</summary>
        bool Hunting => Time.time < m_SearchUntil || (m_Brain != null && m_Brain.Docked && m_Brain.Shift == GuardShift.Hunting);

        AwarenessStage m_Stage;

        /// <summary>
        /// Server: follows the house's awareness (<see cref="Stealth.Game.Awareness"/>). A servant that senses players gets up from its dock
        /// for good at its stage (<see cref="Stealth.Game.Awareness.WakesAt"/>: the guards at patrol, the red zone's sleepers at full) and
        /// searches actively from search on (the red zone's robots only at full: <see cref="Stealth.Game.Awareness.Searches"/>). The
        /// renegades and the robots that sense nothing keep to their own ways.
        /// </summary>
        void FollowAwarenessServer(float now)
        {
            var view = View;
            var stage = view != null ? Stealth.Game.Awareness.Stage(view.HouseAwareness, Tuning.Run.Rules.Awareness) : AwarenessStage.Calm;
            if (stage == m_Stage) return;
            m_Stage = stage;
            if (Faction == Faction.Renegade || !SensesPlayers) return;
            var zone = RobotRoster.ZoneOf(Kind);
            if (m_Brain.Docked && stage >= Stealth.Game.Awareness.WakesAt(zone)) m_Brain.Undock(now);
            bool search = Stealth.Game.Awareness.Searches(zone, stage);
            if (search == m_Brain.Searching) return;
            m_Brain.SetSearching(search, Tuning.Run.Rules.Awareness.SearchPauseShare);
            m_PlannedPoint = null; // (a spot planned for the old rounds: the next one is the search's)
        }

        /// <summary>It has a sense that finds players (eyes, ears, the floor, a lidar).</summary>
        bool SensesPlayers => Profile != null && (Senses.HasEyes || Senses.HearingMultiplier > 0f || Senses.SeismicRange > 0f || Senses.LidarRange > 0f);

        /// <summary>
        /// The next spot of an active search: a patrol point near a player of the house (picked at random, the house does not
        /// know exactly where), within <see cref="AwarenessSettings.SearchRadius"/> — or none (anywhere, then).
        /// </summary>
        List<Vector3> SearchSpots(List<Vector3> options, System.Random rng)
        {
            float radius = Tuning.Run.Rules.Awareness.SearchRadius;
            if (radius <= 0f || PlayerController.All.Count == 0) return null;
            var players = new List<PlayerController>();
            foreach (var p in PlayerController.All)
                if (!p.Downed && p.transform.position.y > LevelLayout.Underground + 1f) players.Add(p);
            if (players.Count == 0) return null;
            var near = players[rng.Next(players.Count)].transform.position;
            var spots = options.FindAll(o => Vector3.Distance(o, near) <= radius);
            return spots.Count > 0 ? spots : null;
        }

        /// <summary>Server: rests on a charging dock here until an alarm (<see cref="RobotBrain.SetDock"/>).</summary>
        public void DockServer(Vector3 dock, Vector3 facing) => m_Brain?.SetDock(dock, facing, Time.time);

        /// <summary>
        /// Server: stuck again and again on its way (<see cref="DoorSettings.StuckGiveUp"/>): it gives up where it was going and
        /// goes elsewhere (<see cref="RobotBrain.GiveUpGoal"/>) — a role's errand or a loot errand ends. Not while it drags a body
        /// (that has its own give-up: <see cref="RobotTraits.HaulGiveUp"/>). True if it gave up.
        /// </summary>
        internal bool GiveUpGoalServer(float now)
        {
            if (m_Brain == null || Hauling) return false;
            if (!m_Brain.GiveUpGoal(now)) return false;
            Roles.EndRoleErrand();
            Errands.EndLootErrand();
            return true;
        }

        /// <summary>
        /// Server: its battery is flat — it drops whatever it was at (a chase, a role's errand, a loot errand) and goes to
        /// charge: a docked robot to its own dock, any other to the nearest free one (<see cref="RobotRoles.ChargeSpotServer"/>).
        /// </summary>
        void GoChargeServer(float now)
        {
            Telegraph.CancelAttackServer();
            Roles.EndRoleErrand();
            Errands.EndLootErrand();
            m_Brain.GoCharge(m_Brain.Docked ? m_Brain.DockSpot : Roles.ChargeSpotServer(), now, sees: false);
        }
        /// <summary>Server: an alarm on <paramref name="floor"/>: it goes to <paramref name="position"/> and searches that floor (a docked robot wakes).</summary>
        public void AlarmServer(Vector3 position, int floor, float search)
        {
            Searching();
            m_AlarmFloor = floor;
            m_PlannedPoint = null; // (a spot planned for the old rounds)
            m_Brain?.Alarm(position, Time.time, search);
        }

        int m_AlarmFloor;

        /// <summary>An alarm on <paramref name="floor"/> is its business: a servant that can find players and get there, with no body on its hands.</summary>
        public bool HeedsAlarm(int floor) => Faction == Faction.Servant && !IsHacked && !Hauling && SensesPlayers
            && (Traits.CanUseStairs || LevelLayout.FloorOf(transform.position.y) == floor);

        /// <summary>Called to <paramref name="floor"/> by an alarm, on its way there or searching it.</summary>
        public bool SearchesFloor(int floor) => CalledFloor == floor;

        /// <summary>Server: a place of <paramref name="floor"/> to search first.</summary>
        public Vector3 SearchSpot(int floor) => ChoosePatrolPoint(floor);

        /// <summary>
        /// Server, chasing: another servant near it after the same player and seeing them tells it where they are
        /// (<see cref="RobotBrain.Told"/>): neither gives up while one of them still has them in sight.
        /// </summary>
        void HearPartners(float now)
        {
            if (m_Brain.State != RobotState.Chase || Faction != Faction.Servant) return;
            float share = Tuning.Level.Security.Backup.ChaseShare;
            foreach (var r in Robots)
            {
                if (r == this || r.Faction != Faction.Servant || r.IsHacked || r.m_Brain == null || !r.m_Brain.Follows(m_Brain.Target, now)) continue;
                if ((r.transform.position - transform.position).sqrMagnitude > share * share) continue;
                m_Brain.Told(m_Brain.Target.Position, now);
                return;
            }
        }
        /// <summary>Server: goes where it is called right now (<see cref="RobotBrain.Answers"/>; hacked — no).</summary>
        public bool Answers(bool alarm) => !IsHacked && !Hauling && m_Brain != null && m_Brain.Answers(alarm);
        /// <summary>Has a charging dock (a guard of the new enemy mode).</summary>
        public bool Docked => m_Brain != null && m_Brain.Docked;
        /// <summary>Resting on its dock right now.</summary>
        public bool Resting => m_Brain != null && m_Brain.Resting;
        /// <summary>Where its charging dock puts it (meaningful while <see cref="Docked"/>).</summary>
        public Vector3 DockSpot => m_Brain != null ? m_Brain.DockSpot : transform.position;

        // ------------------------------------------------------------------ update

        /// <summary>
        /// Server: resting, it backs right up to its charging dock and stands on the dock's spot exactly (the navmesh ends
        /// short of the dock, it would stand off it and to the side); off the dock the agent takes the body again.
        /// </summary>
        void HoldOnDock(float dt)
        {
            bool rest = m_Brain.Resting;
            if (rest)
            {
                if (Agent.updatePosition) Agent.updatePosition = false;
                var spot = m_Brain.DockSpot;
                spot.y = transform.position.y;
                transform.position = Vector3.MoveTowards(transform.position, spot, dt * 1.2f);
            }
            else if (!Agent.updatePosition)
            {
                Agent.updatePosition = true;
                Agent.nextPosition = transform.position; // off the dock from where it stands
            }
        }

        float m_NextRateLook;

        /// <summary>Server, twice a second: how fast its dock charges now (its charging room's power dial: <see cref="ChargePower.RateAt"/>).</summary>
        void UpdateChargeRateServer(float now)
        {
            if (now < m_NextRateLook || !m_Brain.Docked) return;
            m_NextRateLook = now + 0.5f;
            m_Brain.SetChargeRate(ChargePower.RateAt(ActiveLevel.Layout, m_Brain.DockSpot, World.State.Opened), now);
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("RobotController.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            Telegraph.ShowAttack();
            FollowTheEye();
            if (!IsServer || m_Brain == null || !Agent.isOnNavMesh) return;
            UpdateChargeRateServer(Time.time); // (even hacked or frozen: its battery follows the dial all along)
            FollowAwarenessServer(Time.time);
            Roles.UpdateNetServer(Time.time); // (a net in the air comes down whatever became of who threw it)
            if (DevFlags.FreezeRobots || UpdateHackServer() || !GameManager.IsPlaying)
            {
                Agent.isStopped = true;
                Telegraph.CancelAttackServer();
                return;
            }
            float now = Time.time, dt = Time.deltaTime;
            m_Brain.TickBattery(dt);
            if (m_Brain.Flat && !Hauling) GoChargeServer(now);
            Doorways.ReadPath();
            if (GameManager.SensorsAllowed)
            {
                m_Brain.OnSensed(Sense(), now, dt);
                HearPartners(now);
                if (Senses.SeismicRange > 0f) Stomp(now, dt);
            }
            if (Carrier.UpdateHaulServer(now, dt)) { }
            else if (Roles.UpdateRoleServer(now, dt)) { }
            else if (!Traits.MovesLoot || m_Brain.Recharging || !Errands.UpdateLootErrandServer(now, dt)) m_Brain.Tick(now, dt);
            if (m_Brain.ReserveSpent) Telegraph.CancelAttackServer();
            Doorways.UpdateDoorways(now, dt);
            Telegraph.UpdateAttackServer(now, dt);
            HoldOnDock(dt);
            if (Tripod != null) Gait.UpdateTripodServer(now);
            SetMode(ModeOf(m_Brain.State)); // (resting comes and goes without a change of state)
            SetCharge(m_Brain.Charge(now));
            if (DevFlags.HoldRobots) Agent.isStopped = true;
            ReportAwarenessServer(m_Brain.Awareness, m_Brain.AwarenessFocus);
        }

        // ------------------------------------------------------------------ sensors

        /// <summary>Every sensor channel gives a detection rate per player; the strongest one wins.</summary>
        Sighting Sense()
        {
            var best = Sighting.None;
            var perception = Tuning.Perception;
            foreach (var p in PlayerController.All)
            {
                IIntruder target = p;
                if (target.IsDown) continue;
                if (Traits.Role == RobotRole.Maniac && Roles.PreyId != Nobody && target.ClientId != Roles.PreyId) continue; // it has eyes for its prey only
                // (no "contact": a robot touched from behind does not notice it — it notices only with its sensors)

                float rate = 0f;
                if (Senses.HasEyes && Look(target, perception.Vision, out var glimpse))
                    rate = Mathf.Max(rate, Senses.DetectionSpeed * SensorMath.VisionFactor(glimpse, -1f, perception.Vision));
                if (Lidar != null && Senses.LidarRange > 0f && Lidar.Touches(target.Position))
                    rate = Mathf.Max(rate, Senses.LidarRate);
                if (rate > best.Rate) best = new Sighting { Target = target, Rate = rate, ChasePoint = target.Position };
            }
            return Feud.Sense(best); // (a renegade that fights the servants looks at the robots too)
        }

        // ------------------------------------------------------------------ seismic stomps

        float m_NextStomp = float.MaxValue, m_StompAt = float.NegativeInfinity;
        readonly HashSet<ulong> m_Felt = new();

        /// <summary>
        /// Server: every <see cref="RobotSenses.SeismicPeriod"/> the robot stomps and a wave runs along its floor (through walls);
        /// whoever is moving when the front passes adds suspicion — standing still, you are not felt.
        /// </summary>
        void Stomp(float now, float dt)
        {
            if (now >= m_NextStomp)
            {
                m_NextStomp = now + Senses.SeismicPeriod;
                m_StompAt = now;
                m_Felt.Clear();
                Pulse(PulseStomp);
            }
            float radius = SeismicSense.WaveRadius(now - m_StompAt, Senses.SeismicWaveSpeed);
            if (radius > Senses.SeismicRange + 1f) return;
            var vibration = Tuning.Perception.Vibration;
            foreach (var p in PlayerController.All)
            {
                IIntruder target = p;
                if (target.IsDown || m_Felt.Contains(target.ClientId) || !Perception.SameFloor(transform.position, target.Position)) continue;
                var flat = target.Position - transform.position;
                flat.y = 0f;
                float d = flat.magnitude;
                if (!SeismicSense.WaveTouches(d, radius, Senses.SeismicWaveSpeed, dt)) continue;
                m_Felt.Add(target.ClientId);
                float s = SeismicSense.WaveSuspicion(Senses.SeismicSpeed, target.GroundSpeed, target.IsCrouching, d, Senses.SeismicRange, vibration);
                m_Brain.OnFelt(target.Position, s, target, now);
            }
        }

        internal Vector3 EyePosition => Eye != null ? Eye.position : transform.position + Vector3.up * 1.6f;

        /// <summary>
        /// How well the eye sees a player right now: in range and in the cone (or close by — peripheral vision),
        /// and how much of the body is not hidden. False when nothing of them is visible.
        /// </summary>
        public bool Look(IIntruder p, VisionSettings v, out Glimpse glimpse)
        {
            var eye = EyePosition;
            var aim = Perception.AimPoint(p, 0.6f);
            glimpse = default;
            float distance = Vector3.Distance(eye, aim);
            float range = Senses.ViewDistance * (p.IsCrouching ? v.CrouchRangeFactor : 1f);
            if (distance > range) return false;
            var forward = Senses.EyePitch > 0f ? Perception.PitchedForward(transform, Senses.EyePitch) : transform.forward;
            // A cone from the lens, as its zone shows it (the user 2026-12-18: «it sees with its sensor, not its legs»);
            // within the peripheral distance a level eye looks down at whoever is at its feet, and it notices who is beside it.
            var to = aim - eye;
            bool near = distance <= Senses.PeripheralDistance;
            bool level = near && Senses.EyePitch <= 0f && Perception.SameFloor(transform.position, p.Position);
            float half = Senses.ViewAngle / 2f;
            // (the turn to them is its body's: from a lens ahead of its middle, who stands at its shoulder is behind)
            float offCentre = SensorMath.OffCentre(forward, level ? p.Position - transform.position : to, half, level);
            if (offCentre > 1f && !near) return false;
            // (past its own shoulder, but not through its own back: sneaking up from behind stays possible)
            float beside = SensorMath.Beside(offCentre, half, v);
            float exposure = Perception.Exposure(eye, p, beside > 0f ? transform : null);
            if (exposure <= 0f) return false;
            glimpse = new Glimpse
            {
                Distance = distance,
                Range = range,
                Exposure = exposure,
                OffCentre = offCentre, // above 1: outside the cone, sensed close by
                Beside = beside,
                Close = level ? SensorMath.Closeness(new Vector2(to.x, to.z).magnitude, beside, v) : 0f,
                Crouching = p.IsCrouching,
                Moving = p.GroundSpeed > v.StillSpeed,
                Light = Perception.LightFactor(p),
            };
            return true;
        }

        /// <summary>
        /// A noise somewhere on the level: loudness here = distance within its radius × hearing, muffled by every wall,
        /// door and slab on the way. Quiet noises only add a little suspicion.
        /// </summary>
        void OnNoise(Vector3 position, float radius, ulong source)
        {
            if (Hauling) return; // (busy with a body: a teammate's step near by turned it off its way, and it let the body go)
            float suspicion = HeardSuspicion(position, radius);
            if (suspicion > 0f) m_Brain.OnNoise(position, suspicion, PlayerController.Find(source), Time.time);
        }

        /// <summary>
        /// Its field, drawn along the floor on every peer: the thumper's muffling cylinder in yellow; a robot with eyes its view in
        /// blue — the cone from its lens, which its light fills (<see cref="FieldBeam"/>). None while off or asleep on its dock.
        /// </summary>
        public override bool Field(out FieldView field)
        {
            field = default;
            if (IsHacked || Profile == null || RestingShown) return false;
            float muffle = SoundMufflers.RadiusOf(this);
            if (muffle > 0f)
            {
                field = FieldView.Floor(transform.position, transform.forward, 360f, muffle, AtEase ? SecurityPalette.Hearing : StatusColor);
                return true;
            }
            if (!Senses.HasEyes) return false;
            field = EyeCone;
            return true;
        }

        /// <summary>The cone its eyes look through, seeing now or not, in the colour its light shines in (a blue zone under a red light was a dirty mix).</summary>
        FieldView EyeCone => FieldView.Cone(EyePosition, Senses.EyePitch > 0f ? Perception.PitchedForward(transform, Senses.EyePitch) : transform.forward,
            Senses.ViewAngle, Senses.ViewDistance, StatusColor);

        /// <summary>A noise this loud (its radius, metres: a walking step) is swallowed by a thumper's field at full loudness; a crouched step a third of it.</summary>
        const float SmotheredStep = 6f;

        /// <summary>How much suspicion a noise of <paramref name="radius"/> at <paramref name="position"/> gives it (0: not heard).</summary>
        float HeardSuspicion(Vector3 position, float radius)
        {
            if (m_Brain == null || IsHacked || Senses.HearingMultiplier <= 0f) return 0f;
            if (Senses.MuffleRadius > 0f)
            {
                // the thumper hears nothing but what its own field swallows: whoever makes a sound in it is noticed by how
                // loud it was, wherever in the field (the user 2026-12-17: «it notices that it is muffling someone»)
                return MuffleRules.Inside(position + Vector3.up * 0.1f, transform.position, SoundMufflers.RadiusOf(this))
                    ? SensorMath.NoiseSuspicion(Mathf.Clamp01(radius / SmotheredStep), Tuning.Perception.Hearing) : 0f;
            }
            float hearing = radius * Senses.HearingMultiplier;
            var from = position + Vector3.up * Perception.EarHeight;
            var ear = transform.position + Vector3.up * Perception.EarHeight;
            float distance = Vector3.Distance(from, ear);
            if (distance >= hearing) return 0f;
            var settings = Tuning.Perception.Hearing;
            float loudness = SensorMath.Loudness(distance, hearing, Perception.SoundTransmission(from, ear, settings) * SoundMufflers.Through(from, ear, this));
            return SensorMath.NoiseSuspicion(loudness, settings);
        }

        // ------------------------------------------------------------------ IRobotBody

        Vector3 IRobotBody.Position => transform.position;

        public bool Arrived => !Agent.pathPending && (Agent.remainingDistance <= Agent.stoppingDistance + 0.4f || Doorways.GaveUp);

        public void MoveTo(Vector3 destination, float speed)
        {
            Agent.isStopped = false;
            Agent.speed = (AskedSpeed = speed) * Gait.Pace;
            // (a chase or a carrier asks every frame: the same spot again is no new path — planning it anew each frame was
            // a path search per robot per frame, and the corners the doorways read went stale with it)
            // (compared with what was asked, not Agent.destination: that is the spot put onto the navmesh, a player's position is above it)
            if ((Agent.hasPath || Agent.pathPending) && (m_Asked - destination).sqrMagnitude <= SameDestination) return;
            m_Asked = destination;
            Agent.SetDestination(destination);
        }

        Vector3 m_Asked;
        /// <summary>The speed its brain asked for last, m/s (a tripod goes slower while it waits for its legs).</summary>
        internal float AskedSpeed { get; private set; }

        /// <summary>How close (squared metres) a destination asked again may be to the one the agent goes to and still be the same.</summary>
        const float SameDestination = 0.01f;

        public void Move(float speed)
        {
            Agent.isStopped = false;
            Agent.speed = (AskedSpeed = speed) * Gait.Pace;
        }

        public void Stop() => Agent.isStopped = true;

        public void Face(Vector3 point, float dt)
        {
            if (Attacking) return; // (its blow goes where it was drawn back to, not round after the player)
            FaceNow(point, dt);
        }

        internal void FaceNow(Vector3 point, float dt)
        {
            var dir = point - transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 240f * dt);
        }

        /// <summary>How high over the floor it looks about: over beds and desks, not over lockers, metres.</summary>
        const float ViewHeight = 1.3f;

        public float FreeView(Vector3 direction) =>
            Physics.Raycast(Feet + Vector3.up * ViewHeight, direction, out var hit, LookRules.Far, LevelMetrics.SightMask & ~LevelMetrics.MovingMask, QueryTriggerInteraction.Ignore)
                ? hit.distance : LookRules.Far;

        public void Attack(IIntruder target)
        {
            // by its kind of attack — a hit (not through a shut door or a wall), a net, a shot… — after its windup
            Telegraph.BeginAttackServer(target);
        }

        public void RaiseAlarm(Vector3 at)
        {
            if (Faction == Stealth.Level.Faction.Renegade) return; // on its own: it calls nobody
            if (InRun) Alarm.RaiseAlarmServer(at);
        }

        /// <summary>
        /// Radio: nearby robots on the same floor come to check the spot (they do not chase right away) — a little ahead of
        /// where the intruder was seen, where they were heading; each to its own place round it (<see cref="BackupPlan"/>).
        /// </summary>
        public void CallForBackup(Vector3 at, Vector3 heading)
        {
            if (Faction == Stealth.Level.Faction.Renegade) return;
            var positions = new List<Vector3>(Robots.Count);
            foreach (var r in Robots) positions.Add(r.transform.position);
            var called = new List<RobotController>();
            foreach (int i in RobotRadio.Recipients(transform.position, positions))
                if (Robots[i].Faction == Stealth.Level.Faction.Servant && Robots[i].Answers(false)) called.Add(Robots[i]);
            var s = Tuning.Level.Security?.Backup ?? new BackupSettings();
            var spot = Ahead(at, BackupPlan.Lead(at, heading, s.LeadTime, s.MaxLead), Agent.areaMask);
            var to = PlacesRound(spot, called, Agent.areaMask);
            for (int i = 0; i < called.Count; i++) called[i].InvestigateServer(to[i], false);
            Pulse(PulseRadio);
        }

        /// <summary>The spot ahead on the navmesh in a straight line from where they were seen (not through a wall).</summary>
        static Vector3 Ahead(Vector3 seen, Vector3 ahead, int mask)
        {
            if ((ahead - seen).sqrMagnitude < 0.01f || !NavMesh.SamplePosition(seen, out var from, 1.5f, mask)) return seen;
            return NavMesh.Raycast(from.position, ahead, out var hit, mask) ? hit.position : ahead;
        }

        /// <summary>
        /// Server: where each of <paramref name="robots"/> goes when called to <paramref name="spot"/> — the nearest to it,
        /// the next ones inside the doorways of its room, the rest round it (<see cref="BackupPlan.Assign"/>), all on the
        /// navmesh in a straight line from the spot.
        /// </summary>
        public static Vector3[] PlacesRound(Vector3 spot, IReadOnlyList<RobotController> robots, int mask)
        {
            var s = Tuning.Level.Security?.Backup ?? new BackupSettings();
            var from = new List<Vector3>(robots.Count);
            foreach (var r in robots) from.Add(r.transform.position);
            var to = BackupPlan.Assign(spot, from, DoorwayPosts(spot, s), s.Spread);
            bool onMesh = NavMesh.SamplePosition(spot, out var at, 1.5f, mask);
            for (int i = 0; i < to.Length; i++)
            {
                if (!onMesh || (to[i] - spot).sqrMagnitude < 0.01f) continue;
                // (a doorway's post or a place round the spot behind a wall or a piece of furniture: as far as the way is clear)
                if (NavMesh.Raycast(at.position, to[i], out var hit, mask)) to[i] = (hit.position - at.position).magnitude > 1f ? hit.position : spot;
            }
            return to;
        }

        /// <summary>Just inside each doorway of the spot's room (not a vent, not too far): where the called robots after the first stand.</summary>
        static List<Vector3> DoorwayPosts(Vector3 spot, BackupSettings s)
        {
            var posts = new List<Vector3>();
            var l = ActiveLevel.Layout;
            if (l?.Plan == null || l.Plan.RoomAt(spot + Vector3.up * 0.3f) is not PlanRoom room) return posts;
            foreach (var d in l.Doorways)
            {
                if (d.High || d.Floor != room.Floor || (d.RoomA != room.Id && d.RoomB != room.Id)) continue;
                var across = d.Rotation * Vector3.forward;
                across.y = 0f;
                foreach (float side in new[] { 1f, -1f })
                {
                    var p = d.Position + across.normalized * (side * s.PostInset);
                    if (l.Plan.RoomAt(p + Vector3.up * 0.3f) != room) continue;
                    p.y = spot.y;
                    if (new Vector2(p.x - spot.x, p.z - spot.z).magnitude <= s.PostReach) posts.Add(p);
                    break;
                }
            }
            return posts;
        }

        protected override void OnPulse(byte effect)
        {
            if (Telegraph.OnAttackPulse(effect) || Roles.OnRolePulse(effect)) return;
            if (effect == PulseStomp)
            {
                // The wave on every peer: a ring along the floor, a thump, the body dips.
                if (StompRipplePrefab != null)
                {
                    var ring = Instantiate(StompRipplePrefab, transform.position, Quaternion.identity);
                    ring.EndRadius = Senses.SeismicRange;
                    ring.Duration = Senses.SeismicRange / Mathf.Max(Senses.SeismicWaveSpeed, 0.1f);
                }
                Audio.Sfx.At(Audio.Sfx.Bank?.SeismicThump, transform.position, 1f, Audio.Sfx.Group.Robots, LevelRandom.Shared(RandomChannel.Audio).Range(0.92f, 1.05f));
                var anim = GetComponent<RobotAnimator>();
                if (anim != null) anim.Stomp();
                return;
            }
            if (effect == PulseStruck)
            {
                // a hammer on its shell: a crack of metal, the body starts (and then slumps, switched off)
                Audio.Sfx.At(Audio.Sfx.Bank?.DoorBreak, Position, 0.8f, Audio.Sfx.Group.Robots, 1.5f);
                var struck = GetComponent<RobotAnimator>();
                if (struck != null) struck.Jolt();
                return;
            }
            if (effect == PulseRobbed)
            {
                // the bed is empty: the arm pats it, the body jolts (RobotAnimator), a dismayed beep
                var arm = GetComponent<RobotAnimator>();
                if (arm != null) arm.ShowBedEmpty();
                Audio.Sfx.At(Audio.Sfx.Bank?.Radio, Position, 0.7f, Audio.Sfx.Group.Robots);
                return;
            }
            if (effect >= RobotLootErrands.PulseLiftFrom)
            {
                Errands.PlayCargoMotion(SwingKind.Lift, RobotLootErrands.LiftSurface(effect)); // a lift off a table: the surface's height rides in the pulse
                return;
            }
            if (effect is PulseLift or PulseLower or PulseShelve)
            {
                Errands.PlayCargoMotion(effect == PulseLift ? SwingKind.Pickup : effect == PulseLower ? SwingKind.PutDown : SwingKind.Shelve);
                return;
            }
            if (effect != PulseRadio) return;
            Audio.Sfx.At(Audio.Sfx.Bank?.Radio, Position);
        }

        public Vector3 Forward => new Vector3(transform.forward.x, 0f, transform.forward.z).normalized;

        Vector3? m_PlannedPoint;

        public Vector3 PlanNextPatrolPoint()
        {
            m_PlannedPoint ??= ChoosePatrolPoint(CalledFloor);
            return FirstBend(m_PlannedPoint.Value);
        }

        NavMeshPath m_Way;

        /// <summary>The first bend of the way to a point that is more than a step off (the point itself lies behind walls: it would turn to face one).</summary>
        Vector3 FirstBend(Vector3 goal)
        {
            if (!Agent.isOnNavMesh || !Agent.CalculatePath(goal, m_Way ??= new NavMeshPath())) return goal;
            foreach (var corner in m_Way.corners)
                if (FlatMath.Distance(corner, transform.position) > 0.8f) return corner;
            return goal;
        }

        public void PatrolToNextPoint()
        {
            var goal = m_PlannedPoint ?? ChoosePatrolPoint(CalledFloor);
            m_PlannedPoint = null;
            if (Agent == null || !Agent.isOnNavMesh) return;
            m_Asked = goal; // (else a MoveTo back to the spot asked before this one was taken for the same way: it went to the patrol point)
            Agent.SetDestination(goal);
        }

        /// <summary>It stops this far from the edge of where it can walk at least (walls, furniture), metres, where there is such a spot.</summary>
        const float StopClear = 0.5f;

        /// <summary>The floor an alarm called it to search, while it does.</summary>
        int? CalledFloor => m_Brain != null && m_Brain.SearchingFloor ? m_AlarmFloor : null;

        /// <summary>The next spot of its round: a patrol point near "its" area — or, searching <paramref name="called"/>, of that floor.</summary>
        Vector3 ChoosePatrolPoint(int? called)
        {
            var layout = ActiveLevel.Layout;
            // in a pen of the cheat's robot zoo, or in the cheat's ward, its rounds are that room
            if (layout != null && layout.CheatRoomAt(transform.position, out var pen, out float penY))
            {
                var stop = RobotZoo.PatrolSpot(pen, penY, LevelRandom.Shared(RandomChannel.Patrol));
                return NavMesh.SamplePosition(stop, out var inPen, 2f, Agent.areaMask) ? inPen.position : transform.position;
            }
            if (layout != null && Traits.KeepsToRoom && SpotInOwnRoom(layout) is Vector3 inRoom) return inRoom;
            if (layout == null || layout.PatrolPoints.Count == 0) return transform.position;
            int myFloor = LevelLayout.FloorOf(transform.position.y);
            // Robots without legs patrol only their floor; walkers mostly stay but sometimes change floors.
            var rng = LevelRandom.Shared(RandomChannel.Patrol);
            bool searching = m_Brain != null && m_Brain.Searching && called == null; // (an active search: the whole house, the team's floor too)
            bool sameFloorOnly = !Traits.CanUseStairs || (!searching && called == null && rng.Value() < 0.75f);
            var options = layout.PatrolPoints.FindAll(p => (called is int floor ? LevelLayout.FloorOf(p.y) == floor : !sameFloorOnly || LevelLayout.FloorOf(p.y) == myFloor) && RobotDoorways.MayVisit(layout, p));
            // its rounds keep to rooms dangerous enough for it: the staff goes anywhere, a guard not into the green rooms;
            // no servant into the dead ones but on a hunt; a renegade keeps to its dead part (its lair) where the house has one
            var own = searching || called != null ? DangerZone.Green : RobotRoster.ZoneOf(Kind);
            bool hunting = Hunting || searching || called != null;
            List<Vector3> zoned;
            if (Faction == Faction.Renegade)
            {
                var lair = layout.ZoneAt(Roles.HomeSpot) == DangerZone.Dead;
                zoned = lair ? options.FindAll(p => layout.ZoneAt(p) == DangerZone.Dead && Vector3.Distance(p, Roles.HomeSpot) < 25f) : options;
            }
            else zoned = options.FindAll(p => DangerZones.Patrols(own, layout.ZoneAt(p), hunting));
            if (zoned.Count > 0) options = zoned;
            if (options.Count == 0) options = layout.PatrolPoints;
            // searching: a spot near one of the team, at random among them
            var near = searching && Faction != Faction.Renegade ? SearchSpots(options, rng) : null;
            if (near != null) options = near;
            // Prefer nearby rooms so that robots keep "their" area.
            var here = transform.position;
            Vector3 best = options[rng.Next(options.Count)];
            for (int i = 0; i < 3 && near == null; i++)
            {
                var p = options[rng.Next(options.Count)];
                if (Vector3.Distance(p, here) < Vector3.Distance(best, here) && Vector3.Distance(p, here) > 3f) best = p;
            }
            // a step aside from the point, in the same room with space round it: never in a doorway, never up against a wall
            var room = layout.RoomAt(best + Vector3.up * 0.3f);
            for (int i = 0; i < 6; i++)
            {
                var aside = best + new Vector3(rng.Range(-2.5f, 2.5f), 0, rng.Range(-2.5f, 2.5f));
                if (!ClearOfDoorways(layout.Doorways, aside)) continue;
                if (!NavMesh.SamplePosition(aside, out var at, 0.5f, Agent.areaMask) || layout.RoomAt(at.position + Vector3.up * 0.3f) != room) continue;
                if (NavMesh.FindClosestEdge(at.position, out var edge, Agent.areaMask) && edge.distance < StopClear) continue;
                return at.position;
            }
            return NavMesh.SamplePosition(best, out var hit, 3f, Agent.areaMask) ? hit.position : transform.position;
        }

        /// <summary>
        /// The next spot of rounds that keep to one room (<see cref="RobotTraits.KeepsToRoom"/>: the nurse's bay): a free
        /// place on the navmesh in the room it was put into, not in a doorway, a few steps from where it stands; null if
        /// the room cannot be found (its rounds are the house's then).
        /// </summary>
        Vector3? SpotInOwnRoom(LevelLayout layout)
        {
            var home = Roles.HomeSpot;
            var room = layout.RoomAt(home + Vector3.up * 0.3f);
            if (room == null) return null;
            var rng = LevelRandom.Shared(RandomChannel.Patrol);
            var b = room.Bounds;
            Vector3? any = null;
            for (int i = 0; i < 10; i++)
            {
                var p = new Vector3(rng.Range(b.xMin + 0.6f, b.xMax - 0.6f), home.y, rng.Range(b.yMin + 0.6f, b.yMax - 0.6f));
                if (layout.RoomAt(p + Vector3.up * 0.3f) != room || !ClearOfDoorways(layout.Doorways, p)) continue;
                if (!NavMesh.SamplePosition(p, out var hit, 0.8f, Agent.areaMask) || layout.RoomAt(hit.position + Vector3.up * 0.3f) != room) continue;
                any ??= hit.position;
                if (Vector3.Distance(hit.position, transform.position) > 2f) return hit.position; // (a walk, not a shuffle on the spot)
            }
            return any ?? (NavMesh.SamplePosition(home, out var back, 2f, Agent.areaMask) ? back.position : home);
        }

        /// <summary>Where it stands on the floor (a flying robot hovers above it).</summary>
        public Vector3 Feet => Profile != null && Traits.HoverHeight > 0f ? transform.position - Vector3.up * Traits.HoverHeight : transform.position;

        /// <summary>Nobody stops in a doorway on purpose (pure): the point is at least this far from every one of them on its floor.</summary>
        public static bool ClearOfDoorways(IReadOnlyList<Doorway> doorways, Vector3 p, float clear = 1.4f)
        {
            foreach (var d in doorways)
                if (Mathf.Abs(d.Position.y - p.y) < 1.6f && new Vector2(d.Position.x - p.x, d.Position.z - p.z).sqrMagnitude < clear * clear) return false;
            return true;
        }

        /// <summary>Busy with a body: walking to it, lifting, carrying, putting down.</summary>
        public bool Hauling => Carrier.HaulState != HaulStep.None;

        public HaulStep HaulStep => Carrier.HaulState;

        /// <summary>Server: go and take this body away. False if it cannot (hacked, busy, not a carrier, the body is not free).</summary>
        public bool FetchServer(PlayerController body)
        {
            if (!IsServer || IsHacked || Hauling || !Traits.CarriesPlayers || body == null || !body.CanBeCarried) return false;
            if (body.Fetcher != null && body.Fetcher != this && body.Fetcher.Hauling) return false;
            Carrier.Hauled = body;
            body.Fetcher = this;
            Carrier.HaulState = HaulStep.Fetch;
            MoveTo(body.transform.position, Traits.InvestigateSpeed);
            return true;
        }

        /// <summary>
        /// Server: a player takes what the robot carries — out of a worker's bed, off a guard's belt — with no hack: it goes
        /// into their backpack if it fits, else it falls by the robot. A worker does not feel it: it drives on to where it
        /// was taking the thing and finds out there (<see cref="NoticeTheftServer"/>).
        /// </summary>
        public void TakeCargoServer(Player.PlayerController by)
        {
            if (!InRun || !HandOverCargoServer(out byte shape, out byte color)) return;
            var at = CargoPoint;
            var item = Items.SpawnItemServer(shape, color, at, transform.eulerAngles.y);
            var bag = by != null ? by.GetComponent<Player.PlayerInventory>() : null;
            if (bag != null && item != null && bag.Backpack.FindSpot(shape, out byte x, out byte y, out byte rot)) bag.PickupServer(item, x, y, rot);
        }

        /// <summary>Where the bed's thing is (world): a player drags it from here.</summary>
        public Vector3 CargoPoint => CargoSlot != null ? CargoSlot.position : transform.position + Vector3.up * 0.5f;

        /// <summary>
        /// Server: the thing in the bed leaves it for a player's hands (dragged into a backpack, or taken by E); a worker
        /// drives on as if loaded and finds out at the storage. False: nothing to give.
        /// </summary>
        public bool HandOverCargoServer(out byte shape, out byte color)
        {
            shape = color = 0;
            if (!GivesCargo) return false;
            (shape, color) = DecodeCargo(Cargo);
            SetCargo(-1);
            if (Traits.MovesLoot && !IsHacked) Errands.WasRobbed = true;
            return true;
        }

        /// <summary>Server: it thinks it is loaded though its bed is empty (a test's and the HUD's question).</summary>
        public bool Robbed => Errands.WasRobbed;

        [Tooltip("The cloud this robot leaves (smoke or gas; the polluter's goo comes out of its body): shown on every peer where it is announced.")]
        [SerializeField] internal HazardView PatchPrefab;

        [Tooltip("The line of a shot (a robot with a gun): flashes from the muzzle to where it hit.")]
        [SerializeField] internal LineRenderer Tracer;

        [Tooltip("Where its shots come from.")]
        [SerializeField] internal Transform Muzzle;

        [Tooltip("Its rotary gun arm (the gunner): aimed by the arm's own joints, a laser sight, spinning barrels and the burst's rounds.")]
        [SerializeField] internal RobotGun Gun;

        internal const byte PulsePatch = 7, PulseShriek = 8, PulseNet = 9, PulseGun = 10, PulseTalk = 11, PulseBreak = 12, PulseWork = 13, PulseRobbed = 14, PulseReady = 15, PulseReadyFoe = 16, PulseStruck = 17, PulseBurst = 18;

        /// <summary>Server: the maniac's prey (a client id; <see cref="Detector.Nobody"/>: none).</summary>
        public ulong Prey => Roles.PreyId;

        /// <summary>Server: where it was put into the house (a maniac's lair).</summary>
        public Vector3 Home => Roles.HomeSpot;

        /// <summary>The kinds of attack a robot makes standing (it does not run into the player's arms).</summary>
        public bool AttacksFromAfar => RoleRules.Ranged(Traits.Attack);

        /// <summary>Server: a player tried to search the "crate": the mimic wakes, goes for them, and will freeze somewhere else.</summary>
        public void StirServer(PlayerController player)
        {
            if (!IsServer || IsHacked || m_Brain == null || !m_Brain.Resting || Traits.Role != RobotRole.Mimic) return;
            var layout = ActiveLevel.Layout;
            var next = transform.position;
            if (layout != null && layout.PatrolPoints.Count > 0)
            {
                var rng = LevelRandom.Shared(RandomChannel.Patrol);
                for (int k = 0; k < 8; k++)
                {
                    var p = layout.PatrolPoints[rng.Next(layout.PatrolPoints.Count)];
                    if (RobotDoorways.MayVisit(layout, p) && Vector3.Distance(p, transform.position) > 6f) { next = p; break; }
                }
            }
            m_Brain.Wake(player, next, Time.time);
        }

        /// <summary>Server: in the middle of an attack (or just after it): it stands and does not turn after its target.</summary>
        public bool Attacking => Telegraph.AttackTarget != null || Time.time < Telegraph.AttackStandUntil;

        [Tooltip("A tripod's body (the listener): the robot props itself along between the floor, the walls and the ceiling (BraceLegs).")]
        [SerializeField] internal TripodRig Tripod;

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Robots.Clear();
            s_Workers.Clear();
            s_Mufflers.Clear();
            s_Feuding.Clear();
        }
    }
}
