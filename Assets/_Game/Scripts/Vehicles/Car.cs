using System.Collections.Generic;
using Stealth.Audio;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Player;
using Stealth.UI;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// The team's car in the sewer (the van, prefab Vehicles/Van; the pickup, Vehicles/Car; networked): its seats — the
    /// driver's, the passenger's, then the van's couch along a wall or the pickup's open bed, each facing its own way — an
    /// engine that eats anything (<see cref="CarHopper"/>: loot becomes fuel), a floor and shelves where things
    /// lie loose (<see cref="Cargo"/>, kept by the game for the whole run), a stack of crates (<see cref="CarCrateStack"/>).
    /// What is inside rides the body's bounce (<see cref="Frame"/>). The driver drives it
    /// (<see cref="CarPhysics"/>): the network twin hands the car to the driver's peer, which moves it; everyone else
    /// sees it move and spin its wheels. The server decides who sits where (<see cref="SitServer"/>); a car driven into a
    /// tunnel of the sewer chooses the way on.
    /// </summary>
    [DefaultExecutionOrder(-20)] // the car moves before the players seated in it are put on their seats
    public class Car : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static GameArrival Arrivals => Run.Arrivals;
        static bool InRun => Run.Active;
        static Cargo RunCargo => Run.Cargo;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        public static Car Active { get; private set; }
        public const ulong Nobody = ulong.MaxValue;

        [Header("Model")]
        [Tooltip("Everything that bounces, pitches and rolls on the suspension.")]
        public Transform Body;
        [Tooltip("The painted model under Body (mirrored for a left-hand car, CarLook).")]
        [SerializeField] internal Transform Model;
        [Tooltip("The middle of the windscreen's outer face, +Z out along the glass's normal, +Y up its slope (the drive's report stands before it).")]
        public Transform Windscreen;
        [Tooltip("The model is built with its wheel on the left (the van); off — on the right (the pickup). Mirrored when the settings want the other side.")]
        [SerializeField] internal bool LeftHandModel;
        [Tooltip("Front left, front right, rear left, rear right (each pivoted at its centre).")]
        [SerializeField] internal Transform[] Wheels = new Transform[4];
        [SerializeField] internal Transform Steering;
        [SerializeField] internal Transform Grinder;
        [Tooltip("The shredder's second drum, turning against the first (the van's); none — one drum.")]
        [SerializeField] internal Transform Grinder2;
        [SerializeField] internal Light[] Headlights;
        [Tooltip("The cab's dome light (a warm point light under the roof), on like the beams.")]
        [SerializeField] internal Light DomeLight;
        [SerializeField] internal Renderer[] LightGlow;

        [Header("Use")]
        [Tooltip("The driver's, the passenger's, then the rest (the pickup's bed, the van's couch): where a sitting player's feet go, facing the seat's own forward; each carries its CarSeat.")]
        [SerializeField] internal Transform[] Seats = System.Array.Empty<Transform>();
        [Tooltip("The floor's frame things lie in (Cargo: x across, z along, cm), on the floor's top, under the body.")]
        public Transform Bed;
        [Tooltip("Where things may lie, the floor's frame, cm: stretches of the floor clear of the seats, the bench, the crates and the way through, and the shelves over it.")]
        [SerializeField] internal CargoArea[] FloorAreas = System.Array.Empty<CargoArea>();
        [SerializeField] internal CargoPiece CargoPrefab;
        public ItemVisuals Visuals;
        [SerializeField] internal Transform CargoRoot;
        [Tooltip("Where Linus curls up, +Z the way he lies: the van's bed under the crates (he comes and goes by the rear doors); none — the bed by the tailgate.")]
        [SerializeField] internal Transform Den;
        [Tooltip("The stack of the team's crates (E opens their grids; GameManager.Crates).")]
        [SerializeField] internal CarCrateStack Crates;
        [Tooltip("The doors that open (the van's, CarOpening: both rear leaves are one door); none on the pickup, whose seats are free to take.")]
        [SerializeField] internal CarOpening[] Doors;
        [Tooltip("The solid hull: what stops at walls.")]
        [SerializeField] internal BoxCollider Hull;
        [Tooltip("The solid chassis: pushed out of walls it ended up in (Physics.ComputePenetration).")]
        [SerializeField] internal BoxCollider Chassis;
        [Tooltip("The hollow body one can walk into (the van's); none — the car is boarded by its seats only.")]
        [SerializeField] internal CarShell Shell;
        [SerializeField] internal AudioSource Engine;
        [Tooltip("The car's own screens a house's results show on (the van's: over the terminal for the couch, on the dash for the front seats); none — a sheet before the windscreen.")]
        [SerializeField] internal CarScreen[] Screens = System.Array.Empty<CarScreen>();
        [Tooltip("The Bunker's terminal (the van's, at its tube); none on the pickup.")]
        [SerializeField] internal CarTerminal Terminal;

        /// <summary>This peer moves the car (the network twin: it owns it). Without a session — always.</summary>
        public bool HasAuthority { get; set; } = true;
        public bool IsServer { get; private set; } = true;

        ulong[] m_Occupants = System.Array.Empty<ulong>();
        byte m_DoorsOpen;
        ICarLink m_Link;
        CarPhysics m_Physics;
        readonly CarEngine m_Motor = new();
        CarInput m_Input;
        Quaternion[] m_WheelRest;
        Quaternion m_SteeringRest, m_GrinderRest, m_GrinderRest2;
        Vector3 m_BodyRest;
        float m_Spin, m_Distance, m_Grind, m_RemoteSpeed, m_RemoteSteer;
        float m_ShownSpin = float.NaN, m_ShownSteer = float.NaN, m_ShownRatio = float.NaN, m_ShownGrind = float.NaN; // what the parts show
        Vector3 m_LastPos;
        float m_LastYaw;
        Pose m_Was, m_Now;   // where the car stood as this frame began and where its Update put it: who walks in it goes along
        Pose m_DrivePose;
        float m_DriveSpeed;
        bool m_Scripted;
        // the drive takes over from where this peer saw the car (the server's start lags the driver's a little): eased out
        Vector3 m_DriveOffset;
        Quaternion m_DriveTurn = Quaternion.identity;
        float m_DriveSince;
        bool m_WasEngine;
        int m_CargoShown = -1;
        readonly List<CargoPiece> m_Pieces = new();
        /// <summary>The things shown in the bed (inactive ones are spare).</summary>
        public IReadOnlyList<CargoPiece> Pieces => m_Pieces;
        /// <summary>The engine's hopper on the hood (things dragged onto it burn into fuel).</summary>
        public CarHopper Hopper => m_Hopper != null ? m_Hopper : m_Hopper = GetComponentInChildren<CarHopper>();
        CarHopper m_Hopper;
        /// <summary>The workbench in the bed (the team's bench: <see cref="Game.GameManager.Bench"/>).</summary>
        public CarWorkbench Bench => m_Bench != null ? m_Bench : m_Bench = GetComponentInChildren<CarWorkbench>();
        CarWorkbench m_Bench;

        /// <summary>Where loose things may lie, the floor and the shelves (<see cref="Cargo.Settle"/>).</summary>
        public IReadOnlyList<CargoArea> Floor => FloorAreas;

        /// <summary>The screens in the car a house's results show on (none: the sheet before the windscreen).</summary>
        public IReadOnlyList<CarScreen> OwnScreens => Screens;

        /// <summary>
        /// The frame what is inside rides in: the body on its springs (no body — the car itself). Its seats, floor, crates,
        /// Linus's den and the hollow one walks in hang under it, so they bounce with it; the players standing in it are
        /// carried by it (<see cref="CarryAt"/>) and shown in it (<see cref="Player.PlayerController.CarSpot"/>).
        /// </summary>
        public Transform Frame => Body != null ? Body : transform;

        Pose FramePose => new(Frame.position, Frame.rotation);
        static readonly RaycastHit[] s_Hits = new RaycastHit[16];
        static readonly Collider[] s_Overlaps = new Collider[16];

        public IReadOnlyList<ulong> Occupants => Occupied;
        public ulong Driver => OccupantOf(0);

        /// <summary>How many seats it has (the pickup 4, the van 6).</summary>
        public int SeatCount => Seats != null ? Seats.Length : 0;

        /// <summary>Who sits where, one per seat (sized to the seats the first time it is asked).</summary>
        ulong[] Occupied
        {
            get
            {
                if (m_Occupants.Length != SeatCount)
                {
                    m_Occupants = new ulong[SeatCount];
                    System.Array.Fill(m_Occupants, Nobody);
                }
                return m_Occupants;
            }
        }
        public bool EngineOn => Driver != Nobody;
        /// <summary>The shredder has things to chew (CarShredder): its blades spin fast.</summary>
        public bool Grinding { get; set; }
        /// <summary>On the drive to the next house: moved by the clock (Level.DrivePath), not by a driver.</summary>
        public bool Scripted => m_Scripted;
        public float Speed => HasAuthority ? m_Physics.Speed : m_RemoteSpeed;
        public float SteerAngle => HasAuthority ? m_Physics.SteerAngle : m_RemoteSteer;
        /// <summary>How much the car turned since the last frame (seated players turn with it), degrees.</summary>
        public float YawDelta { get; private set; }
        public CarSettings Settings => m_Physics.Settings;
        /// <summary>The engine and the pedals (the dash's needles, the driver's feet, the sound).</summary>
        public CarEngine Motor => m_Motor;
        /// <summary>The dash: the needles and the pedals, or null.</summary>
        public CarDash Dash => m_Dash != null ? m_Dash : m_Dash = GetComponentInChildren<CarDash>();
        CarDash m_Dash;

        void Awake()
        {
            Active = this;
            m_Physics = new CarPhysics(Tuning.Run.Car);
            ApplySides(m_Physics.Settings);
            m_WheelRest = new Quaternion[Wheels.Length];
            for (int i = 0; i < Wheels.Length; i++) if (Wheels[i] != null) m_WheelRest[i] = Wheels[i].localRotation;
            ReadSteeringRest();
            if (Grinder != null) m_GrinderRest = Grinder.localRotation;
            if (Grinder2 != null) m_GrinderRest2 = Grinder2.localRotation;
            if (Shell != null) Shell.Show(m_DoorsOpen);
            if (Body != null) m_BodyRest = Body.localPosition;
            m_LastPos = transform.position;
            m_LastYaw = transform.eulerAngles.y;
            m_Was = m_Now = FramePose;
            if (Engine != null) { Engine.loop = true; Engine.volume = 0f; if (Engine.clip != null) Engine.Play(); }
        }

        bool m_SteeringRestRead;

        /// <summary>The steering wheel's pose with the front wheels straight (once, after the mirror; editor pictures read it lazily).</summary>
        void ReadSteeringRest()
        {
            if (m_SteeringRestRead || Steering == null) return;
            m_SteeringRest = Steering.localRotation;
            m_SteeringRestRead = true;
        }

        /// <summary>How far the steering wheel is turned now, degrees (+ clockwise as the driver sees it: a right turn).</summary>
        public float WheelTurn => m_Physics == null ? 0f : SteerAngle * Settings.SteeringRatio;

        /// <summary>
        /// Where a driver's hand holds the steering wheel, in the world: the rim's point <paramref name="rimDegrees"/> clockwise
        /// from its top as the driver sees it (<see cref="CarLook.RimPoint"/>), the wheel turned <paramref name="turn"/> degrees
        /// — the point as the model shows it, mirrored car or not (through the wheel's own rest pose and scale). Also the hub
        /// and the steering column there (from the wheel's face to the driver).
        /// </summary>
        public Vector3 WheelGrip(float rimDegrees, float turn, out Vector3 hub, out Vector3 column)
        {
            ReadSteeringRest();
            var parent = Steering.parent;
            Vector3 Local(Vector3 v) => Steering.localPosition + m_SteeringRest * (CarLook.SteeringWheel(turn, 1f) * Vector3.Scale(Steering.localScale, v));
            hub = parent.TransformPoint(Steering.localPosition);
            column = parent.TransformVector(m_SteeringRest * Vector3.Scale(Steering.localScale, CarLook.SteeringAxis)).normalized;
            return parent.TransformPoint(Local(CarLook.RimPoint(rimDegrees)));
        }

        /// <summary>The wheel's own left (<see cref="WheelGrip"/> at −degrees) lies on the right of a driver facing so (<paramref name="right"/> — his right, the world's): the mirrored car.</summary>
        public bool HandsCrossed(Vector3 right) => Vector3.Dot(WheelGrip(-CarLook.HandsAt, 0f, out var hub, out _) - hub, right) > 0f;

        /// <summary>The wheel on the side the settings want (<see cref="CarLook.NeedsMirror"/>): in Awake, or for an editor picture.</summary>
        public void ApplySides(CarSettings settings)
        {
            if (CarLook.NeedsMirror(settings, LeftHandModel)) MirrorSides();
        }

        /// <summary>
        /// The steering wheel to the other side: the model mirrored, every seat with it (the driver's and the passenger's
        /// swapped, the couch at the other wall), the screens, the terminal, Linus's den; the floor's frame is reflected too (its areas,
        /// laid out for the model's side, follow it).
        /// </summary>
        void MirrorSides()
        {
            CarLook.Mirror(Model);
            for (int i = 0; i < Seats.Length; i++)
            {
                if (Seats[i] == null) continue;
                CarLook.MirrorPose(Seats[i]);
                if (Seats[i].TryGetComponent<CarSeat>(out var seat)) seat.Stand.x = -seat.Stand.x;
            }
            if (Shell != null) Shell.Mirror();
            foreach (var screen in Screens) if (screen != null) CarLook.MirrorPose(screen.transform);
            if (Terminal != null) CarLook.MirrorPose(Terminal.transform);
            if (Den != null) CarLook.MirrorPose(Den);
            if (Bed != null)
            {
                // a reflection is no turn: the floor's frame turned to its mirror image and its across flipped (scale −1)
                CarLook.MirrorPose(Bed);
                var s = Bed.localScale;
                Bed.localScale = new Vector3(-s.x, s.y, s.z);
            }
        }

        void OnDestroy()
        {
            if (Active == this) Active = null;
        }

        /// <summary>The network twin at spawn.</summary>
        public void Bind(ICarLink link, bool isServer)
        {
            m_Link = link;
            IsServer = isServer;
        }

        // ------------------------------------------------------------------ seats

        public int SeatOf(ulong client)
        {
            var occupied = Occupied;
            for (int i = 0; i < occupied.Length; i++) if (occupied[i] == client) return i;
            return -1;
        }

        public ulong OccupantOf(int seat) => seat >= 0 && seat < SeatCount ? Occupied[seat] : Nobody;

        /// <summary>The door a seat is reached through (<see cref="CarSeat.Door"/>, <see cref="CarDoors"/>); −1 none.</summary>
        public int DoorOf(int seat)
        {
            var use = UseOf(seat);
            return use != null ? use.Door : -1;
        }

        CarSeat[] m_SeatUses;

        /// <summary>A seat's <see cref="CarSeat"/>, or null (looked up once: asked many times a frame).</summary>
        CarSeat UseOf(int seat)
        {
            if (seat < 0 || seat >= SeatCount) return null;
            if (m_SeatUses == null || m_SeatUses.Length != Seats.Length)
            {
                m_SeatUses = new CarSeat[Seats.Length];
                for (int i = 0; i < Seats.Length; i++) if (Seats[i] != null) Seats[i].TryGetComponent(out m_SeatUses[i]);
            }
            return m_SeatUses[seat];
        }

        /// <summary>Which way this seat faces, level with the car (the couch along a wall faces across it).</summary>
        public Quaternion SeatRotation(int seat) =>
            seat >= 0 && seat < SeatCount && Seats[seat] != null ? transform.rotation * Seats[seat].localRotation : transform.rotation;

        /// <summary>The heading one sitting on this seat faces, degrees about up in the world.</summary>
        public float SeatYaw(int seat) => SeatRotation(seat).eulerAngles.y;

        /// <summary>How far down one looks sitting down on this seat, degrees (<see cref="CarSeat.Look"/>).</summary>
        public float SeatPitch(int seat) => UseOf(seat) is var use && use != null ? use.Look : 6f;

        /// <summary>
        /// Whether this player is at a teleport button of the car: on a front seat (the glovebox) or standing in the car (the one
        /// over the windscreen); the client's prompt and the server agree.
        /// </summary>
        public bool ReachesPanic(PlayerController player) =>
            player != null && (SeatOf(player.ClientId) is 0 or 1 || SeatOf(player.ClientId) < 0 && player.InCar);

        // ------------------------------------------------------------------ doors

        /// <summary>The car has doors that open (the van); the pickup has none.</summary>
        public bool HasDoors => Doors != null && Doors.Length > 0;

        /// <summary>Which doors stand open (<see cref="CarDoors"/>' bits), as the server has them.</summary>
        public byte DoorsOpen => m_DoorsOpen;

        /// <summary>This door stands open (a car with no doors: always).</summary>
        public bool DoorOpen(int door) => !HasDoors || CarDoors.IsOpen(m_DoorsOpen, door);

        /// <summary>One can sit down on this seat now: its door is open (a car with no doors: always).</summary>
        public bool CanSit(int seat) => !HasDoors || CarDoors.CanSit(m_DoorsOpen, DoorOf(seat));

        /// <summary>
        /// The same for this player: standing in the car, any seat whatever the doors do; sitting, the seats one can move over
        /// to (<see cref="CanMove"/>).
        /// </summary>
        public bool CanSit(int seat, PlayerController player)
        {
            if (player == null) return CanSit(seat);
            int now = SeatOf(player.ClientId);
            return now >= 0 ? CanMove(now, seat) : player.InCar || CanSit(seat);
        }

        /// <summary>One sitting on the first seat can move over to the second without getting out: anywhere in the van, whose middle is one walkway; on the pickup within the cab or within the bed.</summary>
        public bool CanMove(int from, int to) => from != to && (HasDoors || from < 2 == to < 2);

        // ------------------------------------------------------------------ walking inside

        /// <summary>How high this seat is over the floor under its feet, metres.</summary>
        public float SeatHeight(int seat) => UseOf(seat) is var use && use != null ? use.Height : 0.43f;

        /// <summary>Whether feet at this point stand inside the car (<see cref="CarShell"/>; a car without one — never).</summary>
        public bool Inside(Vector3 world) => Shell != null && Shell.Holds(Frame.InverseTransformPoint(world));

        /// <summary>
        /// How a player standing at <paramref name="p"/> goes along with the car this frame (the owner's motor, as in the
        /// lift: <see cref="Level.LiftCab.CarryAt"/>): the step and the turn, or false — not in it, or it has not moved.
        /// </summary>
        public static bool CarryAt(Vector3 p, out Vector3 step, out float turn)
        {
            step = default;
            turn = 0f;
            var car = Active;
            if (car == null || car.Shell == null) return false;
            var local = Quaternion.Inverse(car.m_Was.rotation) * (p - car.m_Was.position);
            if (!car.Shell.Holds(local)) return false;
            step = car.m_Now.position + car.m_Now.rotation * local - p;
            turn = Mathf.DeltaAngle(car.m_Was.rotation.eulerAngles.y, car.m_Now.rotation.eulerAngles.y);
            // (put somewhere else at once — a restart, the next house: whoever stands there is placed by the game)
            return (step.sqrMagnitude > 1e-10f || Mathf.Abs(turn) > 1e-4f) && step.sqrMagnitude < CarryMost * CarryMost;
        }

        /// <summary>The longest way of one frame still driven, not put there, metres: a frame of 0.8 s at full speed (a hitch must not leave one on the road).</summary>
        const float CarryMost = 8f;

        /// <summary>
        /// Of the seats behind this door the one a player standing at <paramref name="player"/> on the door's side looks at —
        /// standing in the car, of them all: in reach, the free ones before the taken, then the one the view passes nearest to; −1 none.
        /// </summary>
        public int SeatLookedAt(int door, Vector3 player, Aim view)
        {
            bool inside = Inside(player);
            if (!inside && PartOf(door) is CarOpening part
                && transform.InverseTransformPoint(part.ShutPosition).x * transform.InverseTransformPoint(player).x <= 0f) return -1;
            int best = -1;
            float bestMiss = float.PositiveInfinity;
            for (int i = 0; i < SeatCount; i++)
            {
                var seat = UseOf(i);
                if (seat == null || (!inside && DoorOf(i) != door)) continue;
                var to = seat.Point - player;
                to.y = 0f;
                float miss = view.Miss(seat.Point, seat.Point);
                if (to.magnitude > seat.ReachFrom(inside) || miss > seat.AimRadius) continue;
                if (OccupantOf(i) != Nobody) miss += 10f;
                if (miss >= bestMiss) continue;
                best = i;
                bestMiss = miss;
            }
            return best;
        }

        /// <summary>
        /// The free seat one sitting on <paramref name="from"/> looks at and can move over to (<see cref="CanMove"/>): the one the
        /// view passes nearest to; −1 none. The cushion and the low of its back must be looked at, not the cab round it as from
        /// outside: the eyes sit right beside it, and past the seats ahead they look at the road.
        /// </summary>
        public int SeatBeside(int from, Aim view)
        {
            int best = -1;
            float bestMiss = float.PositiveInfinity;
            for (int i = 0; i < SeatCount; i++)
            {
                if (Seats[i] == null || OccupantOf(i) != Nobody || !CanMove(from, i)) continue;
                var point = Seats[i].position + Vector3.up * BesideUp;
                float miss = view.Miss(point, point);
                bool row = Mathf.Abs(Seats[from].InverseTransformPoint(Seats[i].position).z) < 0.4f;
                if (miss > (row ? BesideRadius : AheadRadius) || miss >= bestMiss) continue;
                best = i;
                bestMiss = miss;
            }
            return best;
        }

        /// <summary>
        /// What of a seat is looked at from another: this far round a point this high over its cushion, metres — less of one
        /// in another row (it is right under the eyes on the road, or across the car).
        /// </summary>
        const float BesideRadius = 0.3f, AheadRadius = 0.2f, BesideUp = 0.25f;

        /// <summary>Client: the doors as the server has them.</summary>
        public void ApplyDoors(byte open) => Doored(open);

        /// <summary>The doors stand so now: the openings of the hollow body with them.</summary>
        void Doored(byte open)
        {
            m_DoorsOpen = open;
            if (Shell != null) Shell.Show(open);
        }

        /// <summary>How far open this door is shown now, 0…1 (no such door: 1).</summary>
        public float DoorAjar(int door) => PartOf(door) is CarOpening part ? part.Openness : 1f;

        /// <summary>
        /// Server: E from outside at a door part (its place in <see cref="Doors"/>: each leaf its own, so the server checks the
        /// reach to the very leaf the player looked at) opens its door, or shuts it — both rear leaves are one door.
        /// </summary>
        public void ToggleDoorServer(int leaf)
        {
            if (HasDoors && leaf >= 0 && leaf < Doors.Length && Doors[leaf] != null)
                Doored(CarDoors.Toggle(m_DoorsOpen, Doors[leaf].Door));
        }

        /// <summary>Server: a door opened or shut outright (Linus going out, the autopilot's way in).</summary>
        public void SetDoorServer(int door, bool open)
        {
            if (HasDoors) Doored(CarDoors.Set(m_DoorsOpen, door, open));
        }

        /// <summary>A part of this door (the first of the rear leaves), or null (no such door, no doors).</summary>
        CarOpening PartOf(int door)
        {
            if (!HasDoors || door < 0) return null;
            foreach (var d in Doors) if (d != null && d.Door == door) return d;
            return null;
        }

        /// <summary>How far out from the middle one stands getting out through a door: clear of the body (half 1.18 m) and the capsule.</summary>
        const float DoorExit = 1.85f;

        /// <summary>Client: the seats as the server has them.</summary>
        public void ApplySeats(IReadOnlyList<ulong> seats)
        {
            var occupied = Occupied;
            for (int i = 0; i < occupied.Length; i++) occupied[i] = i < seats.Count ? seats[i] : Nobody;
        }

        /// <summary>Server: a player gets in (onto a free seat), moves over to another (<see cref="CanMove"/>) or gets up (pressing on their own seat): inside the van, out of the pickup.</summary>
        public void SitServer(PlayerController player, int seat, bool anyDoor = false)
        {
            if (player == null || seat < 0 || seat >= SeatCount) return;
            var occupied = Occupied;
            int now = SeatOf(player.ClientId);
            if (now == seat)
            {
                occupied[seat] = Nobody;
                // (one's way out stands open; getting up inside one is still in the car, its doors as they were)
                if (HasDoors && StandPoint(seat) == null) Doored(CarDoors.AfterLeaving(m_DoorsOpen, DoorOf(seat)));
                return;
            }
            if (occupied[seat] != Nobody || player.Downed || (!anyDoor && !CanSit(seat, player))) return; // (anyDoor: the panic button puts them in through shut doors)
            if (now >= 0) occupied[now] = Nobody;
            occupied[seat] = player.ClientId;
            if (HasDoors) Doored(CarDoors.AfterSitting(m_DoorsOpen, DoorOf(seat))); // (a cab door shuts behind them)
        }

        /// <summary>Server: one on a front seat gets out through its own door (<see cref="CarDoor"/>), which stands open after them.</summary>
        public void LeaveByDoorServer(PlayerController player, int seat)
        {
            if (player == null || seat is not (0 or 1) || SeatOf(player.ClientId) != seat) return; // (the driver's and the passenger's: the others have no door of their own)
            Occupied[seat] = Nobody;
            if (HasDoors) Doored(CarDoors.AfterLeaving(m_DoorsOpen, DoorOf(seat)));
        }

        /// <summary>Server: everybody out (the drive to the next house, a player who left the session).</summary>
        public void ClearSeatsServer(System.Predicate<ulong> keep = null)
        {
            var occupied = Occupied;
            for (int i = 0; i < occupied.Length; i++)
                if (occupied[i] != Nobody && (keep == null || !keep(occupied[i]))) occupied[i] = Nobody;
        }

        /// <summary>Where one stands getting up from a seat inside the car (<see cref="CarSeat.Stand"/>: the van's walkway), in the world; null — one gets out beside the car.</summary>
        public Vector3? StandPoint(int seat) =>
            UseOf(seat) is var use && use != null && use.Stand != Vector3.zero
                ? transform.TransformPoint(use.Stand) : null;

        /// <summary>Whether one who has just left this seat stands inside the car: it has a place to stand, and its cab door is shut (getting out through it leaves it open).</summary>
        public bool GotUpInside(int seat) =>
            StandPoint(seat) != null && !(CarDoors.IsCab(DoorOf(seat)) && DoorOpen(DoorOf(seat)));

        /// <summary>
        /// Where a player gets out of a seat: beside the car on its side; the van's out through the seat's door — beside the
        /// cab door level with the seat, the couch's in front of the sliding door's opening.
        /// </summary>
        public Vector3 ExitPoint(int seat)
        {
            var s = SeatCount > 0 ? Seats[Mathf.Clamp(seat, 0, SeatCount - 1)] : null;
            if (s == null) return transform.position + transform.right * 1.8f;
            var local = transform.InverseTransformPoint(s.position);
            int door = DoorOf(seat);
            if (PartOf(door) is CarOpening part)
            {
                var shut = transform.InverseTransformPoint(part.ShutPosition);
                float z = door == CarDoors.Slide ? shut.z : local.z;
                var outside = transform.TransformPoint(new Vector3((shut.x < 0f ? -1f : 1f) * DoorExit, 0f, z));
                return new Vector3(outside.x, transform.position.y + 0.1f, outside.z);
            }
            float side = Mathf.Sign(local.x);
            if (side == 0f) side = 1f;
            var at = s.position + transform.right * side * 1.7f;
            return new Vector3(at.x, transform.position.y + 0.1f, at.z);
        }

        /// <summary>The spot behind the rear doors' middle, a little to the side of this place in the car (Linus's way out of his den), <paramref name="step"/> metres behind the hull, level with the place.</summary>
        public Vector3 BehindDoors(Vector3 place, float step)
        {
            var local = transform.InverseTransformPoint(place);
            float back = Hull != null ? Hull.transform.localPosition.z + Hull.center.z - Hull.size.z / 2f : local.z;
            return transform.TransformPoint(new Vector3(Mathf.Clamp(local.x, -0.5f, 0.5f), local.y, back - step));
        }

        // ------------------------------------------------------------------ the floor

        /// <summary>How far ahead of the driver's seat the cab's floor ends (the toe board under the dash), metres.</summary>
        const float DashAhead = 0.8f;

        /// <summary>Is this point (where a thing was dropped) in the car, over its floor? Its spot in the floor's frame in cm if so (x across, y up, z along).</summary>
        public bool OverBed(Vector3 world, out Vector3 spot)
        {
            spot = default;
            if (Bed == null) return false;
            var local = Bed.InverseTransformPoint(world);
            spot = local * 100f;
            // the van's floor is all inside its walls (not through them from the street, nor under the floor or the bonnet): a
            // thing let go anywhere on it lies on it (Cargo) — lying loose in the world it would stay behind as the car drives off
            if (HasDoors) return InsideHull(world) && local.y > -0.3f && transform.InverseTransformPoint(world).z < Seats[0].localPosition.z + DashAhead;
            return Mathf.Abs(local.x) <= 1.2f && local.z >= -0.5f && local.z <= 2.4f && local.y > -0.9f && local.y < 2.2f;
        }

        /// <summary>The floor's frame is reflected (a car mirrored to the other side: <see cref="MirrorSides"/>).</summary>
        bool FloorMirrored => Bed != null && Bed.lossyScale.x < 0f;

        /// <summary>A world heading (degrees about up) as the floor keeps a thing's turn (<see cref="CargoItem.Yaw"/>).</summary>
        public byte FloorYaw(float worldYaw)
        {
            float bed = Bed != null ? Bed.eulerAngles.y : transform.eulerAngles.y;
            return Cargo.YawOf(FloorMirrored ? bed - worldYaw : worldYaw - bed);
        }

        /// <summary>Whether a point is inside the car's body box (<see cref="Hull"/>; no hull — anywhere).</summary>
        bool InsideHull(Vector3 world)
        {
            if (Hull == null) return true;
            var p = Hull.transform.InverseTransformPoint(world) - Hull.center;
            var half = Hull.size / 2f;
            return Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
        }

        void ShowCargo()
        {
            if (!InRun || CargoPrefab == null || Bed == null || RunCargo.Version == m_CargoShown) return;
            m_CargoShown = RunCargo.Version;
            var items = RunCargo.Items;
            while (m_Pieces.Count < items.Count) m_Pieces.Add(Instantiate(CargoPrefab, CargoRoot != null ? CargoRoot : Bed));
            for (int i = 0; i < m_Pieces.Count; i++)
            {
                bool on = i < items.Count;
                if (m_Pieces[i].gameObject.activeSelf != on) m_Pieces[i].gameObject.SetActive(on);
                if (!on) continue;
                var e = items[i];
                var piece = m_Pieces[i];
                var (position, rotation) = Cargo.Place(e);
                if (FloorMirrored) rotation = Quaternion.Inverse(rotation); // (its place reflects with the floor, the thing itself is no mirror image)
                piece.transform.SetPositionAndRotation(Bed.TransformPoint(position), Bed.rotation * rotation);
                piece.transform.localScale = Vector3.one;
                piece.Show(i, e, Visuals);
                piece.transform.position += Bed.up * piece.Lift;
            }
        }

        // ------------------------------------------------------------------ driving

        bool LocalDriver => Driver != Nobody && Driver == Session.LocalClientId;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("Car.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            float dt = Time.deltaTime;
            m_Was = m_Now = FramePose;
            if (dt <= 0f) return;
            if (!HasAuthority) m_Link?.PlaceCar();
            // the drive on to the next house: every peer moves the car by the server's clock (Level.DrivePath), nobody steers it,
            // whatever the network has just said
            bool was = m_Scripted;
            bool scripted = m_Scripted = InRun && Arrivals.Driving(out m_DrivePose, out m_DriveSpeed, out _);
            if (scripted && !was)
            {
                m_DriveSince = Time.time;
                m_DriveOffset = transform.position - m_DrivePose.position;
                m_DriveTurn = transform.rotation * Quaternion.Inverse(m_DrivePose.rotation);
                if (m_DriveOffset.magnitude > 4f) { m_DriveOffset = Vector3.zero; m_DriveTurn = Quaternion.identity; } // (far off: no glide)
            }
            if (scripted)
            {
                float k = 1f - Mathf.Clamp01((Time.time - m_DriveSince) / 1.2f);
                k = k * k * (3f - 2f * k);
                m_DrivePose = new Pose(m_DrivePose.position + m_DriveOffset * k, Quaternion.Slerp(Quaternion.identity, m_DriveTurn, k) * m_DrivePose.rotation);
            }
            bool drive = LocalDriver && !UiFocus.PauseMenu && !UiFocus.CheatPanel && !scripted;
            m_Input = drive
                ? new CarInput
                {
                    Throttle = (Controls.Held(GameAction.Forward) ? 1f : 0f) - (Controls.Held(GameAction.Back) ? 1f : 0f),
                    Steer = (Controls.Held(GameAction.Right) ? 1f : 0f) - (Controls.Held(GameAction.Left) ? 1f : 0f),
                    Brake = Controls.Held(GameAction.Jump),
                }
                : new CarInput { Brake = !EngineOn };
            if (DevFlags.CarInput is CarInput forced && (LocalDriver || !Session.IsRunning) && !scripted) m_Input = forced;
            if (drive && Controls.Pressed(GameAction.Horn)) Horn();

            if (scripted)
            {
                transform.SetPositionAndRotation(m_DrivePose.position, m_DrivePose.rotation);
                m_Physics.Speed = m_DriveSpeed;
                m_RemoteSpeed = m_DriveSpeed;
                m_RemoteSteer = 0f;
            }
            else if (HasAuthority) Simulate(dt);
            else
            {
                var delta = transform.position - m_LastPos;
                float along = Vector3.Dot(delta, transform.forward) / dt;
                m_RemoteSpeed = Mathf.Lerp(m_RemoteSpeed, Mathf.Abs(along) < 30f ? along : 0f, 1f - Mathf.Exp(-10f * dt));
                float turn = Mathf.DeltaAngle(m_LastYaw, transform.eulerAngles.y) / dt;
                float wanted = Mathf.Abs(m_RemoteSpeed) > 0.3f ? Mathf.Atan(turn * Mathf.Deg2Rad * m_Physics.Settings.Wheelbase / m_RemoteSpeed) * Mathf.Rad2Deg : 0f;
                m_RemoteSteer = Mathf.Lerp(m_RemoteSteer, Mathf.Clamp(wanted, -m_Physics.Settings.MaxSteer, m_Physics.Settings.MaxSteer), 1f - Mathf.Exp(-8f * dt));
            }
            YawDelta = Mathf.DeltaAngle(m_LastYaw, transform.eulerAngles.y);
            m_Motor.Step(Speed, m_Physics.Settings.MaxSpeed, EngineOn || scripted, !scripted && LocalDriver ? m_Input : null, dt);
            m_LastPos = transform.position;
            m_LastYaw = transform.eulerAngles.y;

            Animate(dt);
            m_Now = FramePose; // (after the body's bounce: who stands in it bounces with it)
            Sound();
            ShowCargo();
        }

        /// <summary>The driver's peer moves the car: the bicycle model, stopped by walls, kept on the floor.</summary>
        void Simulate(float dt)
        {
            var (forward, yaw) = m_Physics.Step(m_Input, dt);
            var rot = transform.rotation * Quaternion.Euler(0f, yaw, 0f);
            var dir = (transform.rotation * Quaternion.Euler(0f, yaw / 2f, 0f)) * Vector3.forward * Mathf.Sign(forward);
            float distance = Mathf.Abs(forward);
            if (distance > 1e-4f && Blocked(dir, distance, out float free))
            {
                if (Mathf.Abs(m_Physics.Speed) > 2.5f) Sfx.At(Sfx.Bank?.CarBump, transform.position + dir * 2f, Mathf.Clamp01(Mathf.Abs(m_Physics.Speed) / 8f), Sfx.Group.Items);
                m_Physics.Bump();
                distance = Mathf.Max(0f, free - 0.05f);
            }
            var pos = transform.position + dir * distance;
            // The cast above sweeps the old heading only: turning beside a wall would swing the hull into it. A pose that
            // ends inside something keeps the old heading (slides on), or turns on the spot, or stays where it was.
            if (Overlaps(pos, rot))
            {
                if (!Overlaps(pos, transform.rotation)) rot = transform.rotation;
                else if (!Overlaps(transform.position, rot)) pos = transform.position;
                else { pos = transform.position; rot = transform.rotation; }
                m_Physics.Bump();
            }
            pos = PushedOut(pos, rot); // already in a wall (spawned so, pushed by the network): out of it, never through
            // on the floor: the grate under the wheels (not the car itself, a player, a thing lying around)
            if (Ground(pos, out float floor)) pos.y = Mathf.MoveTowards(pos.y, floor, 4f * dt);
            // parked: the same pose again would re-sync the whole car's hierarchy and its colliders for nothing (exact compare:
            // a crawl of a hair a frame still moves it)
            if (!pos.Equals(transform.position) || !rot.Equals(transform.rotation)) transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>The hull's box for wall checks at a pose: a little lower than the hull and lifted off the floor.</summary>
        (Vector3 center, Vector3 half) HullBox(Vector3 pos, Quaternion rot)
        {
            var half = Vector3.Scale(Hull.size, Hull.transform.lossyScale) * 0.49f;
            half.y *= 0.7f; // the floor under the wheels is not a wall
            var local = transform.InverseTransformPoint(Hull.transform.TransformPoint(Hull.center)) + Vector3.up * half.y * 0.35f;
            return (pos + rot * local, half);
        }

        /// <summary>What the car cannot drive through: not players nor things lying around.</summary>
        const int DriveMask = Level.LevelMetrics.SolidMask & ~(Level.LevelMetrics.PlayersMask | Level.LevelMetrics.LooseMask);

        /// <summary>Not a part of the car itself.</summary>
        bool NotOwn(Collider c) => c != null && !c.transform.IsChildOf(transform);

        bool Overlaps(Vector3 pos, Quaternion rot)
        {
            if (Hull == null) return false;
            var (center, half) = HullBox(pos, rot);
            int n = Physics.OverlapBoxNonAlloc(center, half, s_Overlaps, rot, DriveMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (NotOwn(s_Overlaps[i])) return true;
            return false;
        }

        /// <summary>The pose moved out of whatever the chassis sits in, sideways only (a few passes for corners).</summary>
        Vector3 PushedOut(Vector3 pos, Quaternion rot)
        {
            if (Chassis == null) return pos;
            var t = Chassis.transform;
            var localPos = transform.InverseTransformPoint(t.position);
            var localRot = Quaternion.Inverse(transform.rotation) * t.rotation;
            for (int pass = 0; pass < 3; pass++)
            {
                var at = pos + rot * localPos;
                var turn = rot * localRot;
                var center = at + turn * Vector3.Scale(Chassis.center, t.lossyScale);
                var half = Vector3.Scale(Chassis.size, t.lossyScale) * 0.5f;
                int n = Physics.OverlapBoxNonAlloc(center, half, s_Overlaps, turn, DriveMask, QueryTriggerInteraction.Ignore);
                bool moved = false;
                for (int i = 0; i < n; i++)
                {
                    var c = s_Overlaps[i];
                    if (!NotOwn(c)) continue;
                    if (!Physics.ComputePenetration(Chassis, at, turn, c, c.transform.position, c.transform.rotation, out var away, out float depth)) continue;
                    away.y = 0f;
                    if (away.sqrMagnitude < 1e-6f || depth <= 0f) continue;
                    pos += away.normalized * (depth + 0.01f);
                    moved = true;
                }
                if (!moved) break;
            }
            return pos;
        }

        bool Ground(Vector3 at, out float y)
        {
            y = at.y;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.5f, Vector3.down, s_Hits, 3.5f, DriveMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (NotOwn(s_Hits[i].collider) && s_Hits[i].distance < best) { best = s_Hits[i].distance; y = s_Hits[i].point.y; }
            }
            return best < float.MaxValue;
        }

        /// <summary>Would the hull hit something solid (not the car itself, a player or a thing lying around) moving this far?</summary>
        bool Blocked(Vector3 dir, float distance, out float free)
        {
            free = distance;
            if (Hull == null) return false;
            var center = Hull.transform.TransformPoint(Hull.center);
            var half = Vector3.Scale(Hull.size, Hull.transform.lossyScale) * 0.49f;
            half.y *= 0.7f; // the floor under the wheels is not a wall
            center += Vector3.up * half.y * 0.35f;
            int n = Physics.BoxCastNonAlloc(center, half, dir, s_Hits, transform.rotation, distance + 0.05f, DriveMask, QueryTriggerInteraction.Ignore);
            bool hit = false;
            for (int i = 0; i < n; i++)
            {
                if (!NotOwn(s_Hits[i].collider) || s_Hits[i].distance <= 0f) continue;
                if (s_Hits[i].distance < free) { free = s_Hits[i].distance; hit = true; }
            }
            return hit;
        }

        void Animate(float dt)
        {
            float speed = Speed, steer = SteerAngle;
            var s = m_Physics.Settings;
            m_Distance += Mathf.Abs(speed) * dt;
            m_Spin = (m_Spin + speed * dt / 0.42f * Mathf.Rad2Deg) % 360f;
            // a standing car's wheels, steering wheel and grinders are not written again (the same pose as last frame)
            if (m_Spin != m_ShownSpin || steer != m_ShownSteer)
            {
                for (int i = 0; i < Wheels.Length; i++)
                {
                    if (Wheels[i] == null) continue;
                    float yaw = i < 2 ? steer : 0f;
                    Wheels[i].localRotation = m_WheelRest[i] * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(m_Spin, 0f, 0f);
                }
                m_ShownSpin = m_Spin;
            }
            if (steer != m_ShownSteer || s.SteeringRatio != m_ShownRatio)
            {
                if (Steering != null) Steering.localRotation = m_SteeringRest * CarLook.SteeringWheel(steer, s.SteeringRatio);
                m_ShownSteer = steer;
                m_ShownRatio = s.SteeringRatio;
            }
            m_Grind = (m_Grind + (Grinding ? 1800f : EngineOn ? 540f : 0f) * dt) % 360f;
            if (m_Grind != m_ShownGrind)
            {
                if (Grinder != null) Grinder.localRotation = m_GrinderRest * Quaternion.Euler(m_Grind, 0f, 0f);
                if (Grinder2 != null) Grinder2.localRotation = m_GrinderRest2 * Quaternion.Euler(-m_Grind, 0f, 0f);
                m_ShownGrind = m_Grind;
            }
            if (Body != null)
            {
                // the suspension: a light bounce on the grate's panels, a nod when speeding up / braking, a lean in turns
                float moving = Mathf.Clamp01(Mathf.Abs(speed) / 3f);
                float bounce = (Mathf.PerlinNoise(m_Distance * 1.7f, 0.37f) - 0.5f) * 2f * s.Bounce * moving
                               + (EngineOn ? Mathf.Sin(Time.time * 47f) * 0.0025f : 0f); // the engine shakes it a little
                float pitch = Mathf.Clamp(-(HasAuthority ? m_Physics.Accel : 0f) * s.PitchPerAccel, -3f, 3f);
                float roll = steer / Mathf.Max(1f, s.MaxSteer) * Mathf.Clamp01(Mathf.Abs(speed) / s.MaxSpeed) * s.Roll;
                Body.GetLocalPositionAndRotation(out var bodyAt, out var bodyTurn);
                var at = Vector3.Lerp(bodyAt, m_BodyRest + Vector3.up * bounce, 1f - Mathf.Exp(-20f * dt));
                var turn = Quaternion.Slerp(bodyTurn, Quaternion.Euler(pitch, 0f, -roll), 1f - Mathf.Exp(-6f * dt));
                // settled: the same pose is not written again (the body carries the shell's colliders)
                if (!at.Equals(bodyAt) || !turn.Equals(bodyTurn)) Body.SetLocalPositionAndRotation(at, turn);
            }
            const bool lights = true; // high beams on all the time: the sewer is pitch dark
            if (Headlights == null) return;
            // (their strength as built, without the style's visual scale)
            m_HeadlightFull ??= System.Array.ConvertAll(Headlights, l => l == null ? 0f : Stealth.Level.LightSource.IntensityOf(l));
            m_HeadlightNow ??= (float[])m_HeadlightFull.Clone();
            m_HeadlightWant ??= (float[])m_HeadlightFull.Clone();
            // what is ahead of the beams, looked at again only when the car has moved or a while has passed (2026-12-03: a
            // parked car cast its lamps' rays through the house every frame): a player walking into a beam dims it a little later
            bool look = Time.time >= m_AheadUntil || (transform.position - m_AheadPos).sqrMagnitude > 1e-4f || Quaternion.Angle(transform.rotation, m_AheadRot) > 0.1f;
            if (look)
            {
                m_AheadUntil = Time.time + AheadEvery;
                m_AheadPos = transform.position;
                m_AheadRot = transform.rotation;
            }
            for (int i = 0; i < Headlights.Length; i++)
            {
                var l = Headlights[i];
                if (l == null) continue;
                if (l.enabled != lights) l.enabled = lights;
                // close to a wall the beam dims (CarLook.Headlight): what it shines at is never burnt out
                if (look) m_HeadlightWant[i] = CarLook.Headlight(m_HeadlightFull[i], AheadOf(l.transform, s.HeadlightReach), s.HeadlightGlare);
                float want = m_HeadlightWant[i];
                if (m_HeadlightNow[i] == want) continue; // (settled)
                m_HeadlightNow[i] = Mathf.Abs(m_HeadlightNow[i] - want) < 1e-4f ? want : Mathf.Lerp(m_HeadlightNow[i], want, 1f - Mathf.Exp(-s.HeadlightEase * dt));
                Stealth.Level.LightSource.SetIntensity(l, m_HeadlightNow[i]);
            }
        }

        /// <summary>How often a standing car's beams look again at what is ahead (seconds).</summary>
        const float AheadEvery = 0.25f;
        float[] m_HeadlightFull, m_HeadlightNow, m_HeadlightWant;
        float m_AheadUntil;
        Vector3 m_AheadPos;
        Quaternion m_AheadRot = Quaternion.identity;
        static readonly RaycastHit[] s_Ahead = new RaycastHit[8];

        /// <summary>How far before a lamp the first thing it shines at is (not the car itself, not a trigger), or infinity within <paramref name="reach"/>.</summary>
        float AheadOf(Transform lamp, float reach)
        {
            int n = Physics.RaycastNonAlloc(lamp.position, lamp.forward, s_Ahead, reach, Level.LevelMetrics.LightMask, QueryTriggerInteraction.Ignore);
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
                if (!s_Ahead[i].collider.transform.IsChildOf(transform) && s_Ahead[i].distance < nearest) nearest = s_Ahead[i].distance;
            return nearest;
        }

        void Sound()
        {
            if (EngineOn != m_WasEngine)
            {
                m_WasEngine = EngineOn;
                if (!m_Scripted) // (arriving, the engine has been running all the way)
                    Sfx.At(EngineOn ? Sfx.Bank?.CarStart : Sfx.Bank?.CarStop, transform.position + transform.forward * 1.5f, 1f, Sfx.Group.Items);
            }
            if (Engine == null) return;
            if (Engine.clip == null && Sfx.Bank != null) { Engine.clip = Sfx.Bank.CarEngine; if (Engine.clip != null) Engine.Play(); }
            float revs = m_Motor.Load;
            float target = EngineOn || m_Scripted ? 0.55f + 0.35f * revs : 0f;
            float muffle = Sfx.Muffle(transform.position);
            Engine.volume = Mathf.MoveTowards(Engine.volume, target * muffle, Time.deltaTime * 1.5f);
            Engine.pitch = Mathf.Lerp(Engine.pitch, 0.8f + revs * 1.1f + m_Motor.Gas * 0.15f, 1f - Mathf.Exp(-5f * Time.deltaTime));
        }

        /// <summary>The driver honks (everyone hears it).</summary>
        public void Horn()
        {
            if (LocalPlayer != null) LocalPlayer.Noise.EmitNoise(Tuning.Player.Noise.HornRadius);
            if (m_Link != null) m_Link.SendHorn();
            else PlayHorn();
        }

        public void PlayHorn() => Sfx.At(Sfx.Bank?.CarHorn, transform.position + transform.forward * 2f, 1f, Sfx.Group.Items);

        /// <summary>Test hook: put the car somewhere (its owner moves it, the twin syncs it).</summary>
        public void Place(Vector3 position, Quaternion rotation)
        {
            transform.SetPositionAndRotation(position, rotation);
            m_Physics.Speed = 0f;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Active = default;
        }
    }
}
