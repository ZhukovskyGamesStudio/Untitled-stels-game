using System.Collections.Generic;
using UnityEngine;
using Stealth.Configs;

namespace Stealth.Enemies
{
    /// <summary>
    /// Procedural placeholder animation by part names (from the Blender models):
    /// rotors spin, wheels roll, legs swing while moving, flyers lean, walkers bob.
    /// Parts are animated through "*_Pivot" parents baked into the prefab by the asset builder
    /// (RobotRigBaker in the editor), because mesh origins sit at the model origin.
    /// Runs on every peer from the replicated transform (speed is measured locally).
    /// </summary>
    public class RobotAnimator : MonoBehaviour
    {
        public const string PivotSuffix = "_Pivot";

        [SerializeField] internal Transform Model;

        /// <summary>From the robot's profile (DetectorProfile.Animation); defaults without one.</summary>
        AnimationSettings m_S = new();
        float RotorSpeed => m_S.RotorSpeed;
        float StepFrequency => m_S.StepFrequency;
        float LegSwing => m_S.LegSwing;
        float Lean => m_S.Lean;
        float Bob => m_S.Bob;

        Vector3 m_ModelBase;
        Vector3 m_Velocity;
        readonly List<Transform> m_Rotors = new();
        readonly List<Transform> m_Wheels = new();
        /// <summary>Drills: they spin about the forward axis, fast while the robot is after someone.</summary>
        readonly List<Transform> m_Drills = new();
        float m_Climb;
        /// <summary>How high a robot at work up a wall hangs, and how far it leans in to it, metres.</summary>
        const float ClimbHeight = 1.5f, ClimbReach = 0.35f;
        readonly List<(Transform t, float phase)> m_Legs = new();
        /// <summary>The swinging legs were last put with no swing (hanging straight).</summary>
        bool m_LegsStill;
        Vector3 m_LastPos;
        float m_Speed, m_Phase;

        public float Speed => m_Speed;

        /// <summary>Thigh / shin of a leg that walks by inverse kinematics (<see cref="ProceduralLegs"/>), not by swinging.</summary>
        internal static bool IsJointedLeg(string n) => n.Contains(ProceduralLegs.UpperSuffix) || n.Contains(ProceduralLegs.LowerSuffix);

        Detector m_Detector;
        RobotController m_Robot;
        Quaternion m_ModelRest;
        float m_Seed, m_LastYaw, m_TurnRate;
        float m_Recoil, m_Stomp, m_Slump;
        RobotState m_LastState;
        CapsuleCollider m_Capsule;
        float m_CapBottom, m_CapTop, m_CapSlump = -1f;

        /// <summary>Seismic stomp (every peer, from the network pulse): the body dips, the floor probes punch.</summary>
        public void Stomp() => m_Stomp = 1f;

        /// <summary>Struck by another robot (every peer, from the network pulse): the body starts back.</summary>
        public void Jolt() => m_Recoil = 1f;

        [Tooltip("Worker: the arm's upper link, a pivot at its shoulder (CargoMotion.Shoulder); the link runs along the pivot's +Y.")]
        [SerializeField] internal Transform ArmUpper;
        [Tooltip("Worker: the arm's fore link, a pivot at the elbow; the link runs along the pivot's +Y.")]
        [SerializeField] internal Transform ArmFore;
        [Tooltip("Worker: the gripper, a pivot at the wrist; it stays level, its fingers down.")]
        [SerializeField] internal Transform ArmHand;
        [Tooltip("Worker: the gripper's two fingers (they close on what it holds), children of the wrist.")]
        [SerializeField] internal Transform[] ArmFingers = new Transform[0];

        [Header("Dragging a body")]
        [Tooltip("A carrier: the upper link of the arm it drags a body with, a pivot at the shoulder (a child of the model; the parts *ArmUpper hang on it).")]
        [SerializeField] internal Transform DragUpper;
        [Tooltip("A carrier: the arm's fore link with the hand, a pivot at the elbow (a child of the model; the parts *ArmFore hang on it).")]
        [SerializeField] internal Transform DragFore;
        [Tooltip("A carrier: the arm's shoulder, elbow and the middle of its hand as modelled, in the model's space.")]
        [SerializeField] internal Vector3 DragShoulder, DragElbow, DragHand;

        [Header("A weapon")]
        [Tooltip("Its weapon against robots where it hangs (the hammer on the nurse's belt): shown while the weapon is not out.")]
        [SerializeField] internal GameObject WeaponStowed;
        [Tooltip("The same weapon in the hand of the dragging arm: shown from when it is drawn until it is put back.")]
        [SerializeField] internal GameObject WeaponDrawn;

        int m_AnkleFrame = -10;
        Vector3 m_AnkleWant;
        float m_DragArm;
        bool m_ArmStruck;
        /// <summary>Seconds the arm takes to reach for the ankle and to go back.</summary>
        const float DragArmTime = 0.4f;

        /// <summary>It has an arm of two links to drag a body with (<see cref="HoldAnkle"/>).</summary>
        public bool HasDragArm => DragUpper != null && DragFore != null && Model != null;

        /// <summary>
        /// Every peer, every frame while this robot drags a body (the dragged player calls it): the hand goes to
        /// <paramref name="offset"/> (the robot's own frame: RobotTraits.DragGrip) as far as the arm reaches. Returns where
        /// the hand is, in the world — the ankle it holds. Without such an arm: the point itself.
        /// </summary>
        public Vector3 HoldAnkle(Vector3 offset)
        {
            m_AnkleFrame = Time.frameCount;
            m_AnkleWant = offset;
            if (!HasDragArm) return transform.TransformPoint(offset);
            if (m_Takes != null && m_Takes.TryPalm(out var palm)) return palm; // (the hand as it is shown: its shoulder moves with the take)
            SolveDragArm(out _, out var hand);
            return Model.TransformPoint(hand);
        }

        /// <summary>The dragging arm's elbow and hand now, in the model's space: from its modelled pose to the ankle's place, eased.</summary>
        void SolveDragArm(out Vector3 elbow, out Vector3 hand)
        {
            float w = Mathf.SmoothStep(0f, 1f, m_DragArm);
            var target = Vector3.Lerp(DragHand, Model.InverseTransformPoint(transform.TransformPoint(m_AnkleWant)), w);
            // reaching down and back, the elbow goes back and out to the arm's own side (at rest: where it is modelled)
            var back = DragShoulder + new Vector3(Mathf.Sign(DragShoulder.x) * 0.4f, 0.1f, -0.8f);
            Player.LimbIK.Solve(DragShoulder, (DragElbow - DragShoulder).magnitude, (DragHand - DragElbow).magnitude, target,
                Vector3.Lerp(DragElbow, back, w), out elbow, out hand);
        }

        /// <summary>The dragging arm's part of a frame (the game's Update; a still picture's tool calls it itself).</summary>
        public void AnimateDragArm(float dt)
        {
            if (!HasDragArm) return;
            bool holding = Time.frameCount - m_AnkleFrame <= 1;
            if (!holding && m_DragArm <= 0f)
            {
                // free: it strikes with this arm; after the blow the arm is put back exactly as modelled
                if (StrikeWithArm()) m_ArmStruck = true;
                else if (m_ArmStruck)
                {
                    m_ArmStruck = false;
                    PlaceDragArm(DragElbow, DragHand);
                }
                return;
            }
            m_DragArm = Mathf.MoveTowards(m_DragArm, holding ? 1f : 0f, dt / DragArmTime);
            SolveDragArm(out var elbow, out var hand);
            PlaceDragArm(elbow, hand);
        }

        // ------------------------------------------------------------------ an attack shown (TelegraphRules)

        /// <summary>The weapon against robots shows where the takes have it: in the hand or on the belt.</summary>
        void ShowWeapon()
        {
            if (WeaponDrawn == null && WeaponStowed == null) return;
            bool drawn = m_Takes.WeaponInHand;
            if (WeaponDrawn != null && WeaponDrawn.activeSelf != drawn) WeaponDrawn.SetActive(drawn);
            if (WeaponStowed != null && WeaponStowed.activeSelf == drawn) WeaponStowed.SetActive(!drawn);
        }

        float m_AttackT = -1f, m_AttackWindup = 0.5f;
        AttackKind m_AttackKind;
        AttackPose m_Attack;
        Vector3 m_ModelScale = Vector3.one;
        ProceduralLegs m_WalkLegs;
        /// <summary>A body with a skeleton and takes (the guard, the nurse): it goes, stands and strikes by them, not by the motion made here.</summary>
        RobotTakes m_Takes;
        /// <summary>A body on four wheels and springs (the worker).</summary>
        TruckBody m_Truck;
        /// <summary>A body on four propellers with a net under it (the drone).</summary>
        DroneBody m_Drone;
        WasherBody m_Washer;
        /// <summary>Any other body in rigid pieces: its own rule moves its parts and leans it.</summary>
        MachineBody m_Machine;

        /// <summary>How far the body goes with an attack's pose: degrees of lean, metres of lift and of push, share of swelling, metres of tremble.</summary>
        const float AttackLean = 14f, AttackLift = 0.1f, AttackPush = 0.12f, AttackSwell = 0.14f, AttackShake = 0.012f;
        /// <summary>A body on wheels or tracks: a small tip, a long roll back and forward.</summary>
        const float RollLean = 5f, RollPush = 0.28f;
        /// <summary>A flyer has the room to show more.</summary>
        const float FlyerLean = 24f, FlyerLift = 0.22f;

        /// <summary>Every peer: an attack starts — the body gets ready for <paramref name="windup"/> seconds, acts, comes back (<see cref="TelegraphRules.Pose"/>).</summary>
        public void Telegraph(AttackKind kind, float windup, bool atRobot = false, StaffBlow blow = StaffBlow.None)
        {
            m_Blow = m_Takes != null ? m_Takes.Shows(blow, atRobot) : StaffBlow.None; // (its take shows the blow: no lean, no arm of the common one)
            m_AttackKind = kind;
            m_AttackWindup = Mathf.Max(windup, 0.05f);
            m_AttackT = 0f;
        }

        /// <summary>The attack's pose now, at rest when there is none (a hacked robot drops it).</summary>
        void AnimateAttack(float dt, bool hacked)
        {
            if (m_AttackT >= 0f)
            {
                m_AttackT += dt;
                if (hacked || TelegraphRules.Done(m_AttackT, m_AttackWindup) || m_Takes != null && m_Robot != null && m_Takes.Drops(m_Blow, m_Robot.ArmedShown)) m_AttackT = -1f;
            }
            if (m_AttackT < 0f) m_Blow = StaffBlow.None;
            m_Attack = m_AttackT >= 0f && m_Blow == StaffBlow.None ? TelegraphRules.Pose(m_AttackKind, m_AttackT, m_AttackWindup) : default;
            // only while an attack is shown and on the frame it ends: a spider's coil is its own (SpiderBot.TickLocal, another
            // Update in no set order), a zero written here every frame could wipe it
            if (m_WalkLegs != null && (m_AttackT >= 0f || m_TuckShown))
            {
                m_WalkLegs.Tuck = m_Attack.Tuck;
                m_TuckShown = m_AttackT >= 0f;
            }
        }

        bool m_TuckShown;
        StaffBlow m_Blow;

        /// <summary>
        /// A robot with an arm strikes with it: drawn up and back over the shoulder through the windup, down and forward
        /// with the blow, back to where it hangs. In the model's space, like the arm that drags. False while no blow is
        /// shown, or a take shows it.
        /// </summary>
        bool StrikeWithArm()
        {
            if (m_AttackT < 0f || m_Blow != StaffBlow.None || !TelegraphRules.Melee(m_AttackKind)) return false;
            float side = Mathf.Sign(DragShoulder.x);
            float upper = (DragElbow - DragShoulder).magnitude, fore = (DragHand - DragElbow).magnitude, reach = upper + fore;
            var raised = DragShoulder + new Vector3(side * 0.3f, 0.9f, -0.35f).normalized * (0.85f * reach);
            var struck = DragShoulder + new Vector3(-side * 0.2f, -0.3f, 1f).normalized * (0.98f * reach);
            float swing = m_Attack.Swing;
            var target = TelegraphRules.Phase(m_AttackT, m_AttackWindup) == AttackPhase.Act ? Vector3.Lerp(raised, struck, (swing + 1f) * 0.5f)
                : swing < 0f ? Vector3.Lerp(DragHand, raised, -swing)
                : Vector3.Lerp(DragHand, struck, swing);
            // the elbow leads: out to the arm's side and up
            var hint = Vector3.Lerp(DragElbow, DragShoulder + new Vector3(side * 0.6f, 0.35f, 0.25f), Mathf.Abs(swing));
            Player.LimbIK.Solve(DragShoulder, upper, fore, target, hint, out var elbow, out var hand);
            PlaceDragArm(elbow, hand);
            return true;
        }

        /// <summary>The dragging arm is doing something of its own: dragging, striking (a body with takes takes it over then: <see cref="RobotTakes"/>).</summary>
        internal bool ArmBusy => HasDragArm && (m_DragArm > 0f || m_ArmStruck);

        /// <summary>Where the dragging arm's elbow and hand are put now, in the world.</summary>
        internal void DragArmNow(out Vector3 elbow, out Vector3 hand)
        {
            elbow = DragFore.position;
            hand = DragFore.TransformPoint(DragHand - DragElbow);
        }

        /// <summary>The arm's two pivots (children of the model, at the shoulder and the elbow) turned so its links run to <paramref name="elbow"/> and <paramref name="hand"/>.</summary>
        void PlaceDragArm(Vector3 elbow, Vector3 hand)
        {
            DragUpper.localRotation = Quaternion.FromToRotation(DragElbow - DragShoulder, elbow - DragShoulder);
            DragFore.localPosition = elbow;
            DragFore.localRotation = Quaternion.FromToRotation(DragHand - DragElbow, hand - elbow);
        }

        // one motion of the worker's arm (CargoMotion), from the network pulse
        float m_SwingT = -1f, m_SwingTime = 1f, m_Bow, m_Dip;
        SwingKind m_Swing;
        float m_Surface;
        // the bed found empty: the gripper pats it, the body jolts
        float m_Pat = -1f;
        const float PatTime = 1.1f;
        Vector3[] m_FingerRest;

        /// <summary>How far a finger closes on a thing, metres (towards the gripper's middle, along its X).</summary>
        const float FingerGrip = 0.035f;

        /// <summary>Every peer: one motion of the arm in <paramref name="seconds"/> (taking a thing into the bed, leaving it on the floor or a shelf).</summary>
        public void HandleCargo(SwingKind kind, float seconds, float surface = -1f)
        {
            if (ArmUpper == null || ArmFore == null || ArmHand == null) return;
            m_Swing = kind;
            m_Surface = surface >= 0f ? surface : CargoMotion.Surface(kind);
            m_SwingTime = Mathf.Max(seconds, 0.1f);
            m_SwingT = 0f;
            m_Pat = -1f;
        }

        /// <summary>Every peer: the worker reached into its bed and it is empty — the gripper pats the bed twice, the body starts.</summary>
        public void ShowBedEmpty()
        {
            m_SwingT = -1f;
            m_Pat = 0f;
            m_Recoil = 1f;
        }

        /// <summary>The arm's rest pose is what was last put on it, with this cargo slot (a worker mostly stands with its arm at rest).</summary>
        bool m_ArmRestShown;
        Transform m_ArmRestCargo;

        void AnimateArm(float dt)
        {
            m_Bow = m_Dip = 0f;
            if (ArmUpper == null || ArmFore == null || ArmHand == null) return;
            bool atRest = m_SwingT < 0f && m_Pat < 0f && !(m_Slump > 0f);
            var pose = CargoMotion.AtRest;
            if (m_SwingT >= 0f)
            {
                float before = m_SwingT;
                m_SwingT = Mathf.Min(m_SwingT + dt / m_SwingTime, 1f);
                pose = CargoMotion.At(m_SwingT, m_Swing, m_Surface);
                if (CargoMotion.Touched(before, m_SwingT))
                    Audio.Sfx.At(CargoMotion.Taking(m_Swing) ? Audio.Sfx.Bank?.Pickup : Audio.Sfx.Bank?.Drop, ArmHand.position, 0.8f, Audio.Sfx.Group.Robots);
                if (m_SwingT >= 1f) m_SwingT = -1f;
            }
            else if (m_Pat >= 0f)
            {
                m_Pat += dt / PatTime;
                // down into the bed and up, twice
                float down = Mathf.Abs(Mathf.Sin(Mathf.Clamp01(m_Pat) * Mathf.PI * 2f));
                var hand = Vector3.Lerp(CargoMotion.Rest, CargoMotion.Over(CargoMotion.BedSpot), down);
                pose.Hand = CargoMotion.Reachable(hand);
                pose.Elbow = CargoMotion.ElbowFor(pose.Hand);
                if (m_Pat >= 1f) m_Pat = -1f;
            }
            else if (atRest && m_Truck != null && ArmHabits.At(Time.time + m_Seed, m_Seed, m_LastState is RobotState.Alerted or RobotState.Chase, out var habit))
            {
                atRest = false;
                pose = habit;
            }
            if (m_Slump > 0f)
            {
                // switched off: the arm sinks onto the bed
                pose.Hand = CargoMotion.Reachable(Vector3.Lerp(pose.Hand, CargoMotion.Over(CargoMotion.BedSpot), m_Slump));
                pose.Elbow = CargoMotion.ElbowFor(pose.Hand);
            }
            if (m_Truck != null && Model != null && pose.Bow > 0f)
            {
                // reaching out it bows on its springs, and the gripper still comes down where the thing lies
                var there = Model.localPosition + Model.localRotation * pose.Hand - m_ModelBase;
                pose.Hand = CargoMotion.Reachable(pose.Hand - (there - pose.Hand) * pose.Bow);
                pose.Elbow = CargoMotion.ElbowFor(pose.Hand);
            }
            var cargo = m_Robot != null ? m_Robot.CargoSlot : null;
            // at rest and already put so: the same pose again would be a dozen transform writes a frame for nothing
            if (atRest && m_ArmRestShown && m_ArmRestCargo == cargo)
            {
                m_Bow = pose.Bow;
                m_Dip = pose.Dip;
                return;
            }
            m_ArmRestShown = atRest;
            m_ArmRestCargo = cargo;
            Place(ArmUpper, CargoMotion.Shoulder, pose.Elbow);
            Place(ArmFore, pose.Elbow, pose.Hand);
            ArmHand.localPosition = pose.Hand;
            ArmHand.localRotation = Quaternion.identity; // level, fingers down
            if (ArmFingers != null && ArmFingers.Length > 0)
            {
                m_FingerRest ??= System.Array.ConvertAll(ArmFingers, f => f != null ? f.localPosition : Vector3.zero);
                for (int i = 0; i < ArmFingers.Length; i++)
                {
                    if (ArmFingers[i] == null) continue;
                    var rest = m_FingerRest[i];
                    ArmFingers[i].localPosition = rest - new Vector3(Mathf.Sign(rest.x) * FingerGrip * pose.Grip, 0f, 0f);
                }
            }
            // what it carries: in the gripper on the way, in the bed else
            if (cargo != null && cargo.parent == ArmUpper.parent) cargo.localPosition = CargoMotion.CargoSpot(pose);
            m_Bow = pose.Bow;
            m_Dip = pose.Dip;
        }

        /// <summary>A link's pivot at <paramref name="from"/>, its +Y towards <paramref name="to"/> (the arm works in its own plane: about X).</summary>
        internal static void Place(Transform link, Vector3 from, Vector3 to)
        {
            var d = to - from;
            link.localPosition = from;
            link.localRotation = Quaternion.Euler(Mathf.Atan2(d.z, d.y) * Mathf.Rad2Deg, 0f, 0f);
        }

        void Awake() => Setup();

        /// <summary>Finds its parts (the game's Awake; a still picture's tool calls it itself).</summary>
        public void Setup()
        {
            MadeOfParts.Assemble(gameObject); // (a robot or device made of parts: its model is the body's, put in place first)
            m_Detector = GetComponent<Detector>();
            m_Robot = m_Detector as RobotController;
            if (m_Detector != null && m_Detector.Animation != null) m_S = m_Detector.Animation;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith(PivotSuffix)) continue;
                if (t.name.StartsWith("AccentDrill")) m_Drills.Add(t);
                else if (t.name.StartsWith("AccentRotor")) m_Rotors.Add(t);
                else if (t.name.StartsWith("AccentWheel")) m_Wheels.Add(t);
                else if (t.name.StartsWith("AccentLeg") && !IsJointedLeg(t.name)) m_Legs.Add((t, m_Legs.Count % 2 == 0 ? 0f : Mathf.PI));
            }
            m_Capsule = GetComponent<CapsuleCollider>();
            if (m_Capsule != null)
            {
                m_CapBottom = m_Capsule.center.y - m_Capsule.height * 0.5f;
                m_CapTop = m_Capsule.center.y + m_Capsule.height * 0.5f;
            }
            m_LastPos = transform.position;
            m_LastYaw = transform.eulerAngles.y;
            m_Seed = (transform.position.x * 7.1f + transform.position.z * 3.3f) % 11f; // robots out of step with each other
            if (Model != null)
            {
                m_ModelBase = Model.localPosition;
                m_ModelRest = Model.localRotation;
                m_ModelScale = Model.localScale;
            }
            m_WalkLegs = GetComponentInChildren<ProceduralLegs>(true);
            m_Takes = GetComponentInChildren<RobotTakes>(true);
            if (m_Takes != null) m_Takes.Setup(this, m_Detector, m_Seed);
            m_Truck = GetComponentInChildren<TruckBody>(true);
            m_Drone = GetComponentInChildren<DroneBody>(true);
            m_Washer = GetComponentInChildren<WasherBody>(true);
            m_Machine = GetComponentInChildren<MachineBody>(true);
            // a device with nothing of its own to move (a plate, a motion sensor): its frame would do nothing — the body's
            // motion, the capsule and passing through are a robot's only, an attack is shown only by a robot (RobotTelegraph)
            if (m_Robot == null && m_Rotors.Count == 0 && m_Wheels.Count == 0 && m_Drills.Count == 0 && m_Legs.Count == 0 && m_WalkLegs == null
                && (ArmUpper == null || ArmFore == null || ArmHand == null) && !HasDragArm && WeaponDrawn == null && WeaponStowed == null)
                enabled = false;
        }

        /// <summary>Its body's capsule (on the root, found once), or null.</summary>
        internal CapsuleCollider Capsule => m_Capsule;

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("RobotAnimator.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            Tick(Time.deltaTime);
        }

        /// <summary>One frame of the body (the game's Update; a still picture's tool steps it itself).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            var at = transform.position;
            var d = at - m_LastPos;
            m_LastPos = at;
            d.y = 0;
            float speed = d.magnitude / dt;
            if (speed < 30f) m_Velocity = Vector3.Lerp(m_Velocity, d / dt, 1f - Mathf.Exp(-6f * dt));
            else speed = 0f; // teleport
            m_Speed = Mathf.Lerp(m_Speed, speed, 1f - Mathf.Exp(-8f * dt));
            // (the easing alone never reaches 0: it sticks at a denormal, slow arithmetic, and a standing robot's wheels and
            // legs were turned by nothing every frame; 1e-12 m/s moves nothing a pixel could show)
            if (m_Speed < 1e-12f) m_Speed = 0f;
            m_Phase += m_Speed * StepFrequency * dt * Mathf.PI;
            float yaw = transform.eulerAngles.y;
            m_TurnRate = Mathf.Lerp(m_TurnRate, Mathf.DeltaAngle(m_LastYaw, yaw) / dt, 1f - Mathf.Exp(-6f * dt));
            m_LastYaw = yaw;

            bool hacked = m_Detector != null && m_Detector.IsHacked;
            var state = m_Robot != null ? m_Robot.State : RobotState.Patrol;
            if (state == RobotState.Alerted && m_LastState != RobotState.Alerted && !(m_Takes != null && m_Robot.ArmedShown)) m_Recoil = 1f; // startled (not as it draws its weapon on a robot: a take of its own, the nurse's Draw)
            m_LastState = state;
            m_Recoil = Mathf.MoveTowards(m_Recoil, 0f, dt * 2.2f);
            m_Stomp = Mathf.MoveTowards(m_Stomp, 0f, dt * 3.5f);
            m_Slump = Mathf.MoveTowards(m_Slump, hacked ? 1f : 0f, dt * (hacked ? 1.5f : 3f));

            FitCapsule();
            PassThrough(hacked && m_Robot != null);
            float power = 1f - m_Slump; // a hacked robot winds down: rotors, wheels and legs stop
            // (a turn by nothing is skipped: a standing or switched-off robot's transform writes for no change)
            float rotor = RotorSpeed * dt * power;
            if (rotor != 0f) foreach (var r in m_Rotors) r.Rotate(0f, rotor, 0f, Space.Self); // (hacked: to a standstill)
            float turn = m_Speed / 0.12f * Mathf.Rad2Deg * dt;
            if (turn != 0f) foreach (var w in m_Wheels) w.Rotate(turn, 0f, 0f, Space.Self);
            AnimateAttack(dt, hacked);
            float drill = Mathf.Max(state is RobotState.Chase or RobotState.Alerted ? 1f : 0.18f, m_Attack.Spin * 2.5f); // (a drill screams up before the blow)
            float bore = RotorSpeed * 0.6f * drill * dt * power;
            if (bore != 0f) foreach (var bit in m_Drills) bit.Rotate(0f, 0f, bore, Space.Self);
            m_Climb = Mathf.MoveTowards(m_Climb, m_Robot != null && m_Robot.ClimbingShown && !hacked ? 1f : 0f, dt * 0.9f);
            if (m_WalkLegs != null) (m_WalkLegs.Carrier, m_WalkLegs.Carried) = (Model, RoleRules.ClimbEase(m_Climb)); // (its feet go up with it)
            float swing = Mathf.Clamp01(m_Speed / 2f) * LegSwing;
            // (standing, the legs hang straight: put so once, not every frame)
            if (swing != 0f || !m_LegsStill)
                foreach (var (leg, phase) in m_Legs)
                    leg.localRotation = Quaternion.Euler(Mathf.Sin(m_Phase + phase) * swing, 0f, 0f);
            m_LegsStill = swing == 0f;

            AnimateArm(dt);
            AnimateDragArm(dt);
            // Devices (turret, spider, vacuum…) move their bodies themselves; only mobile robots get the body motion.
            if (Model == null || m_Robot == null) return;

            var local = transform.InverseTransformDirection(m_Velocity);
            if (m_Takes != null)
            {
                m_Takes.Play(dt, new RobotMotion
                {
                    Speed = m_Speed, Forward = local.z, State = state, Off = hacked, Resting = m_Robot.RestingShown,
                    Armed = m_Robot.ArmedShown, Drags = m_DragArm > 0f,
                }, m_Blow, BlowRules.TakeAt(m_AttackT, m_AttackWindup));
                ShowWeapon();
            }
            float t = Time.time + m_Seed;
            // an attack: the body swells with a breath in and trembles, whatever it moves by
            if (m_Machine == null) Model.localScale = m_ModelScale * (1f + m_Attack.Swell * AttackSwell); // (iron does not swell)
            var shake = m_Attack.Shake > 0f ? new Vector3(Mathf.Sin(t * 71f), 0f, Mathf.Sin(t * 53f + 1.3f)) * (AttackShake * m_Attack.Shake) : Vector3.zero;
            if (m_Truck != null)
            {
                m_Truck.Ride(new TruckMotion
                {
                    Speed = local.z, TurnRate = m_TurnRate, Reach = m_Bow, Dip = m_Dip, Off = m_Slump, Stomp = m_Stomp, Start = m_Recoil, Loaded = m_Robot.Cargo >= 0,
                }, dt, out var tilt, out var sunk);
                Model.localRotation = m_ModelRest * tilt;
                Model.localPosition = m_ModelBase + sunk;
                return;
            }
            if (m_Washer != null)
            {
                m_Washer.Ride(new WasherMotion { Speed = local.z, TurnRate = m_TurnRate, Off = m_Slump, Stomp = m_Stomp }, m_Seed, dt, out var tilt, out var shaken);
                Model.localRotation = m_ModelRest * tilt;
                Model.localPosition = m_ModelBase + shaken;
                return;
            }
            if (m_Machine != null)
            {
                m_Machine.Move(new MachineMotion
                {
                    Velocity = local, TurnRate = m_TurnRate, State = state, Off = m_Slump, Start = m_Recoil, Stomp = m_Stomp,
                    Attack = m_AttackKind, Pose = m_Attack, Hover = m_Robot.Traits.HoverHeight, Climb = m_Climb, Seed = m_Seed,
                }, dt, out var tilt, out var shift);
                if (m_Climb <= 0f)                                        // (up a wall the climb below holds the model)
                {
                    Model.localRotation = m_ModelRest * tilt;
                    Model.localPosition = m_ModelBase + shift;
                    return;
                }
            }
            if (m_Drone != null)
            {
                m_Drone.ShowNet(m_Robot.NetSpentShown);
                m_Drone.Fly(new DroneMotion
                {
                    Velocity = local, TurnRate = m_TurnRate, Lean = m_Attack.Lean, Lift = m_Attack.Lift, Push = m_Attack.Push, Start = m_Recoil, Stomp = m_Stomp,
                    Off = hacked, Alert = state is RobotState.Alerted or RobotState.Chase, Tip = Lean, RotorSpeed = RotorSpeed,
                }, m_Robot.Traits.HoverHeight, m_Seed, dt, out var tilt, out var shift);
                Model.localRotation = m_ModelRest * tilt;
                Model.localPosition = m_ModelBase + shift;
                return;
            }
            if (Lean > 0f)
            {
                // Flyers tilt towards the local velocity (forward speed pitches, sideways rolls) and wobble on the air.
                Model.localRotation = m_ModelRest * Quaternion.Euler(
                    Mathf.Clamp(local.z * Lean / 5f, -Lean, Lean) - m_Recoil * 18f + m_Slump * 25f + m_Attack.Lean * FlyerLean, 0f,
                    Mathf.Clamp(-local.x * Lean / 5f - m_TurnRate * 0.05f, -Lean, Lean));
                Model.localPosition = m_ModelBase + shake + Vector3.forward * (m_Attack.Push * AttackPush)
                    + Vector3.up * (Mathf.Sin(t * 2.2f) * 0.05f * power - m_Slump * 0.6f + m_Recoil * 0.15f + m_Attack.Lift * FlyerLift);
                return;
            }
            if (m_Climb > 0f)
            {
                // up the wall in front of it: the body rises and turns its belly to the wall (a repairman at a high grille)
                float up = RoleRules.ClimbEase(m_Climb);
                Model.localRotation = m_ModelRest * Quaternion.Euler(-88f * up, 0f, 0f);
                Model.localPosition = m_ModelBase + new Vector3(0f, ClimbHeight * up, ClimbReach * up) + Vector3.up * (Mathf.Sin(t * 9f) * 0.01f * up);
                return;
            }
            // Ground robots: lean into speed and turns, startle back when they spot someone, sag when hacked,
            // breathe a little when standing, dip on a seismic stomp.
            bool chasing = state == RobotState.Chase;
            // on wheels or tracks it cannot crouch or tip far (it would go through the floor): it rolls back and lunges instead
            bool legged = m_Takes != null || m_WalkLegs != null && m_WalkLegs.Legs.Length > 0;
            float attackLean = m_Attack.Lean * (legged ? AttackLean : RollLean);
            if (!legged && m_Drills.Count > 0) shake += new Vector3(Mathf.Sin(t * 83f), 0f, 0f) * (AttackShake * 0.6f * m_Attack.Spin);
            // (a take leans into its run, bobs, breathes and hangs switched off by itself)
            float pitch = (m_Takes != null ? 0f : Mathf.Clamp(local.z, -3f, 6f) * (chasing ? 1.6f : 0.9f) + m_Slump * 14f) - m_Recoil * 10f + m_Bow * CargoMotion.BowAngle + attackLean;
            float roll = Mathf.Clamp(-m_TurnRate * 0.03f, -7f, 7f) * Mathf.Clamp01(m_Speed);
            Model.localRotation = m_ModelRest * Quaternion.Euler(pitch, 0f, roll);
            float bob = m_Takes == null && Bob > 0f ? Mathf.Abs(Mathf.Sin(m_Phase)) * Bob * Mathf.Clamp01(m_Speed / 2f) : 0f;
            float breathe = m_Takes != null ? 0f : Mathf.Sin(t * 1.6f) * 0.012f * (1f - Mathf.Clamp01(m_Speed)) * power;
            // the attack's lean turns a body on legs about its middle, not about its feet (the hips stay over the legs)
            float middle = legged ? (m_Capsule != null ? (m_CapTop + m_CapBottom) * 0.5f : 0.8f) : 0f, lean = attackLean * Mathf.Deg2Rad;
            var hold = new Vector3(0f, middle * (1f - Mathf.Cos(lean)), -middle * Mathf.Sin(lean));
            Model.localPosition = m_ModelBase + shake + hold + Vector3.forward * (m_Attack.Push * (legged ? AttackPush : RollPush))
                + Vector3.up * (bob + breathe + m_Recoil * (m_Takes != null && m_Takes.Wheel != null ? 0f : 0.06f) - m_Stomp * 0.14f - m_Slump * (m_Takes != null ? 0f : 0.08f) - m_Dip + (legged ? m_Attack.Lift * AttackLift : 0f));
        }

        /// <summary>
        /// The body stays solid where it is seen: a hacked robot slumps (a flyer drops to the floor), so its collider follows
        /// the slumped body down to the floor — nobody walks or crouches through a switched-off robot.
        /// </summary>
        Collider[] m_Solid;
        bool m_Passable;

        /// <summary>
        /// A switched-off robot is walked through: its colliders turn into triggers on every peer (players' bodies pass, the
        /// aim and the walls' rays ignore it); switched on again, solid again.
        /// </summary>
        void PassThrough(bool off)
        {
            if (off == m_Passable) return;
            m_Passable = off;
            if (m_Solid == null)
            {
                var list = new System.Collections.Generic.List<Collider>();
                foreach (var c in GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) list.Add(c);
                m_Solid = list.ToArray();
            }
            foreach (var c in m_Solid)
            {
                if (c == null) continue;
                if (c is MeshCollider { convex: false }) c.enabled = !off; // (a concave mesh cannot be a trigger)
                else c.isTrigger = off;
            }
        }

        void FitCapsule()
        {
            if (m_Capsule == null || m_Robot == null) return;
            if (m_Drone != null || m_Machine != null)
            {
                // it goes down whole, as far as the body fell
                float middle = (m_CapTop + m_CapBottom) * 0.5f - (m_Drone != null ? m_Drone.Fallen : m_Machine.Fallen);
                if (m_Capsule.center.y != middle) m_Capsule.center = new Vector3(m_Capsule.center.x, middle, m_Capsule.center.z);
                return;
            }
            if (Mathf.Approximately(m_Slump, m_CapSlump)) return;
            m_CapSlump = m_Slump;
            float top = m_CapTop - m_Slump * (Lean > 0f ? 0.6f : 0.08f);
            float bottom = Mathf.Lerp(m_CapBottom, 0f, m_Slump);
            float height = Mathf.Max(top - bottom, m_Capsule.radius * 2f);
            m_Capsule.height = height;
            m_Capsule.center = new Vector3(m_Capsule.center.x, bottom + height * 0.5f, m_Capsule.center.z);
        }
    }
}
