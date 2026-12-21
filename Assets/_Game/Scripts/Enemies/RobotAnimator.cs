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

        [Header("A second arm and a weapon")]
        [Tooltip("The arm that holds its tool (the nurse's syringe), two links like the dragging arm: with one, it strikes a player with this arm and keeps the dragging arm for bodies and for its weapon.")]
        [SerializeField] internal Transform ToolUpper;
        [SerializeField] internal Transform ToolFore;
        [Tooltip("The tool arm's shoulder, elbow and the middle of its hand as modelled, in the model's space.")]
        [SerializeField] internal Vector3 ToolShoulder, ToolElbow, ToolHand;
        [Tooltip("Its weapon against robots where it hangs (the hammer on the nurse's belt): shown while the weapon is not out.")]
        [SerializeField] internal GameObject WeaponStowed;
        [Tooltip("The same weapon in the hand of the dragging arm: shown while it is after a robot and while it strikes one.")]
        [SerializeField] internal GameObject WeaponDrawn;

        /// <summary>It has a second arm that holds a tool (<see cref="AnimateToolArm"/>).</summary>
        public bool HasToolArm => ToolUpper != null && ToolFore != null && Model != null;

        bool m_ToolStruck;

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
            SolveDragArm(out _, out var hand);
            return Model.TransformPoint(hand);
        }

        /// <summary>The dragging arm's elbow and hand now, in the model's space: from its modelled pose to the ankle's place, eased.</summary>
        void SolveDragArm(out Vector3 elbow, out Vector3 hand)
        {
            float w = Mathf.SmoothStep(0f, 1f, m_DragArm);
            var target = Vector3.Lerp(m_DragFrom, Model.InverseTransformPoint(transform.TransformPoint(m_AnkleWant)), w);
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
                // free: it strikes with this arm — a robot with a tool arm only at another robot, its weapon in this hand;
                // after the blow the arm is put back exactly as modelled
                if ((!HasToolArm || m_AttackFoe) && StrikeWith(DragUpper, DragFore, DragShoulder, DragElbow, DragHand, m_DragFrom, false)) m_ArmStruck = true;
                else if (m_Gesture.LeftWeight > 0.001f)
                {
                    m_DragFrom = ReachArm(DragUpper, DragFore, DragShoulder, DragElbow, DragHand, m_Gesture.LeftHand, m_Gesture.LeftElbow, m_Gesture.LeftWeight);
                    m_ArmStruck = true; // (put back as modelled once the gesture lets the arm go)
                }
                else
                {
                    m_DragFrom = DragHand;
                    if (m_ArmStruck)
                    {
                        m_ArmStruck = false;
                        PlaceDragArm(DragElbow, DragHand);
                    }
                }
                return;
            }
            m_DragArm = Mathf.MoveTowards(m_DragArm, holding ? 1f : 0f, dt / DragArmTime);
            if (m_DragArm >= 1f || m_DragArm <= 0f) m_DragFrom = DragHand; // (once the ankle is in hand she lets go back to rest: dragging has no gesture of that arm)
            // (let go before the hand got there: ease the start back to rest too, so the arm ends at rest, not where a gesture had it)
            else if (!holding) m_DragFrom = Vector3.MoveTowards(m_DragFrom, DragHand, dt / DragArmTime * (m_DragFrom - DragHand).magnitude + 1e-4f);
            SolveDragArm(out var elbow, out var hand);
            PlaceDragArm(elbow, hand);
        }

        // ------------------------------------------------------------------ an attack shown (TelegraphRules)

        /// <summary>
        /// The tool arm's part of a frame: it strikes a player with what it holds (a syringe goes in point first: a stab
        /// down and forward), and is put back as modelled after.
        /// </summary>
        public void AnimateToolArm()
        {
            if (!HasToolArm) return;
            if (!m_AttackFoe && StrikeWith(ToolUpper, ToolFore, ToolShoulder, ToolElbow, ToolHand, m_ToolFrom, m_AttackKind == AttackKind.Sedate)) m_ToolStruck = true;
            else if (m_Gesture.RightWeight > 0.001f)
            {
                m_ToolFrom = ReachArm(ToolUpper, ToolFore, ToolShoulder, ToolElbow, ToolHand, m_Gesture.RightHand, m_Gesture.RightElbow, m_Gesture.RightWeight);
                m_ToolStruck = true;
            }
            else
            {
                m_ToolFrom = ToolHand;
                if (m_ToolStruck)
                {
                    m_ToolStruck = false;
                    PlaceArm(ToolUpper, ToolFore, ToolShoulder, ToolElbow, ToolHand, ToolElbow, ToolHand);
                }
            }
        }

        /// <summary>The weapon against robots is in the hand while it is after one or strikes one, on the belt else (a switched-off robot: on the belt).</summary>
        void ShowWeapon(bool hacked)
        {
            if (WeaponDrawn == null && WeaponStowed == null) return;
            bool drawn = !hacked && ((m_AttackT >= 0f && m_AttackFoe) || (m_Robot != null && m_Robot.ArmedShown));
            if (WeaponDrawn != null && WeaponDrawn.activeSelf != drawn) WeaponDrawn.SetActive(drawn);
            if (WeaponStowed != null && WeaponStowed.activeSelf == drawn) WeaponStowed.SetActive(!drawn);
        }

        float m_AttackT = -1f, m_AttackWindup = 0.5f;
        AttackKind m_AttackKind;
        /// <summary>The attack shown goes at another robot (the weapon, not the tool).</summary>
        bool m_AttackFoe;
        AttackPose m_Attack;
        Vector3 m_ModelScale = Vector3.one;
        ProceduralLegs m_WalkLegs;

        /// <summary>How far the body goes with an attack's pose: degrees of lean, metres of lift and of push, share of swelling, metres of tremble.</summary>
        const float AttackLean = 14f, AttackLift = 0.1f, AttackPush = 0.12f, AttackSwell = 0.14f, AttackShake = 0.012f;
        /// <summary>A body on wheels or tracks: a small tip, a long roll back and forward.</summary>
        const float RollLean = 5f, RollPush = 0.28f;
        /// <summary>A flyer has the room to show more.</summary>
        const float FlyerLean = 24f, FlyerLift = 0.22f;

        /// <summary>Every peer: an attack starts — the body gets ready for <paramref name="windup"/> seconds, acts, comes back (<see cref="TelegraphRules.Pose"/>).</summary>
        public void Telegraph(AttackKind kind, float windup, bool atRobot = false)
        {
            m_AttackKind = kind;
            m_AttackFoe = atRobot;
            m_AttackWindup = Mathf.Max(windup, 0.05f);
            m_AttackT = 0f;
            // the nurse strikes one of three ways each time (every other robot: the one blow)
            m_StrikeVariant = m_Gestures != null ? NurseGestures.VariantOf(Mathf.RoundToInt(m_Seed * 1000f) ^ 0x51, ++m_Strikes) : 0;
        }

        /// <summary>The attack's pose now, at rest when there is none (a hacked robot drops it).</summary>
        void AnimateAttack(float dt, bool hacked)
        {
            if (m_AttackT >= 0f)
            {
                m_AttackT += dt;
                if (hacked || TelegraphRules.Done(m_AttackT, m_AttackWindup)) m_AttackT = -1f;
            }
            m_Attack = m_AttackT >= 0f ? TelegraphRules.Pose(m_AttackKind, m_AttackT, m_AttackWindup) : default;
            // only while an attack is shown and on the frame it ends: a spider's coil is its own (SpiderBot.TickLocal, another
            // Update in no set order), a zero written here every frame could wipe it
            if (m_WalkLegs != null && (m_AttackT >= 0f || m_TuckShown))
            {
                m_WalkLegs.Tuck = m_Attack.Tuck;
                m_TuckShown = m_AttackT >= 0f;
            }
        }

        bool m_TuckShown;

        /// <summary>
        /// A robot with an arm strikes with it: drawn up and back over the shoulder through the windup, down and forward
        /// with the blow, back to where it hangs. In the model's space, like the arm that drags. Any arm of two links
        /// (<paramref name="shoulder"/>, <paramref name="elbowRest"/> and <paramref name="handRest"/> as modelled).
        /// <paramref name="from"/>: where the hand was when the blow began (a gesture's pose, or as modelled), where it
        /// draws back from and comes back to. <paramref name="stab"/>: what the fist holds upright goes in point first — the arm ends lower and steeper than
        /// a swing. False while no blow is shown.
        /// </summary>
        bool StrikeWith(Transform upperLink, Transform foreLink, Vector3 shoulder, Vector3 elbowRest, Vector3 handRest, Vector3 from, bool stab)
        {
            if (m_AttackT < 0f || !TelegraphRules.Melee(m_AttackKind)) return false;
            float side = Mathf.Sign(shoulder.x);
            float upper = (elbowRest - shoulder).magnitude, fore = (handRest - elbowRest).magnitude, reach = upper + fore;
            NurseGestures.StrikeArc(m_StrikeVariant, stab, side, out var drawBack, out var blow);
            var raised = shoulder + drawBack * reach;
            var struck = shoulder + blow * reach;
            float swing = m_Attack.Swing;
            var target = TelegraphRules.Phase(m_AttackT, m_AttackWindup) == AttackPhase.Act ? Vector3.Lerp(raised, struck, (swing + 1f) * 0.5f)
                : swing < 0f ? Vector3.Lerp(from, raised, -swing)
                : Vector3.Lerp(from, struck, swing);
            // the elbow leads: out to the arm's side and up
            var hint = Vector3.Lerp(elbowRest, shoulder + new Vector3(side * 0.6f, 0.35f, 0.25f), Mathf.Abs(swing));
            Player.LimbIK.Solve(shoulder, upper, fore, target, hint, out var elbow, out var hand);
            PlaceArm(upperLink, foreLink, shoulder, elbowRest, handRest, elbow, hand);
            return true;
        }

        void PlaceDragArm(Vector3 elbow, Vector3 hand) => PlaceArm(DragUpper, DragFore, DragShoulder, DragElbow, DragHand, elbow, hand);

        /// <summary>An arm's two pivots (children of the model, at the shoulder and the elbow) turned so its links run to <paramref name="elbow"/> and <paramref name="hand"/>.</summary>
        static void PlaceArm(Transform upperLink, Transform foreLink, Vector3 shoulder, Vector3 elbowRest, Vector3 handRest, Vector3 elbow, Vector3 hand)
        {
            upperLink.localRotation = Quaternion.FromToRotation(elbowRest - shoulder, elbow - shoulder);
            foreLink.localPosition = elbow;
            foreLink.localRotation = Quaternion.FromToRotation(handRest - elbowRest, hand - elbow);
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
                var hand = Vector3.Lerp(CargoMotion.Rest, CargoMotion.Over(CargoMotion.BedSpot) - Vector3.up * 0.08f, down);
                pose.Hand = CargoMotion.Reachable(hand);
                pose.Elbow = CargoMotion.ElbowFor(pose.Hand);
                if (m_Pat >= 1f) m_Pat = -1f;
            }
            if (m_Slump > 0f)
            {
                // switched off: the arm sinks onto the bed
                pose.Hand = CargoMotion.Reachable(Vector3.Lerp(pose.Hand, CargoMotion.Over(CargoMotion.BedSpot), m_Slump));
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
        static void Place(Transform link, Vector3 from, Vector3 to)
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
            // a robot with a tool arm as well as the dragging arm (the nurse) has gestures of her own
            m_Gestures = HasToolArm && HasDragArm ? new GesturePlayer(Mathf.RoundToInt(m_Seed * 1000f)) : null;
            m_DragFrom = DragHand;
            m_ToolFrom = ToolHand;
            // a device with nothing of its own to move (a plate, a motion sensor): its frame would do nothing — the body's
            // motion, the capsule and passing through are a robot's only, an attack is shown only by a robot (RobotTelegraph)
            if (m_Robot == null && m_Rotors.Count == 0 && m_Wheels.Count == 0 && m_Drills.Count == 0 && m_Legs.Count == 0 && m_WalkLegs == null
                && (ArmUpper == null || ArmFore == null || ArmHand == null) && !HasDragArm && !HasToolArm && WeaponDrawn == null && WeaponStowed == null)
                enabled = false;
        }

        /// <summary>Its body's capsule (on the root, found once), or null.</summary>
        internal CapsuleCollider Capsule => m_Capsule;

        // ------------------------------------------------------------------ the nurse's gestures (NurseGestures)

        GesturePlayer m_Gestures;
        /// <summary>Where each arm's hand was last put by a gesture (as modelled without one): a blow or a drag starts there, not with a jump to rest.</summary>
        Vector3 m_DragFrom, m_ToolFrom;
        Gesture m_Gesture;
        int m_StrikeVariant, m_Strikes;

        /// <summary>It has a switched-off pose of its own (<see cref="NurseGestures.Off"/>) in place of the common sag.</summary>
        bool OwnOffPose => m_Gestures != null;

        /// <summary>
        /// Her gesture this frame, scaled by <paramref name="power"/> (a hacked nurse winds down into her own switched-off
        /// pose, NurseGestures.Off) and held back while a blow is shown (the blow owns the arm, the body mostly).
        /// </summary>
        void AnimateGestures(float dt, RobotState state, float power)
        {
            if (m_Gestures == null) { m_Gesture = default; return; }
            bool dragging = Time.frameCount - m_AnkleFrame <= 1 || m_DragArm > 0f;
            var g = m_Gestures.Tick(dt, Time.time + m_Seed, m_Speed, state, m_Robot != null && m_Robot.ArmedShown, dragging);
            m_Gesture = Gesture.Blend(default, g, power * (m_AttackT >= 0f ? 0.4f : 1f));
            // hacked: her own pose, not the sag every other robot has (OwnOffPose)
            m_Gesture = Gesture.Blend(m_Gesture, NurseGestures.Off, m_Slump);
        }

        /// <summary>An arm of two links reaches for <paramref name="hand"/> with its elbow towards <paramref name="elbow"/>, <paramref name="weight"/> of the way from where it is modelled.</summary>
        static Vector3 ReachArm(Transform upperLink, Transform foreLink, Vector3 shoulder, Vector3 elbowRest, Vector3 handRest, Vector3 hand, Vector3 elbow, float weight)
        {
            var target = Vector3.Lerp(handRest, hand, weight);
            var hint = Vector3.Lerp(elbowRest, elbow, weight);
            Player.LimbIK.Solve(shoulder, (elbowRest - shoulder).magnitude, (handRest - elbowRest).magnitude, target, hint, out var e, out var h);
            PlaceArm(upperLink, foreLink, shoulder, elbowRest, handRest, e, h);
            return h;
        }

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
            if (state == RobotState.Alerted && m_LastState != RobotState.Alerted) m_Recoil = 1f; // startled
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
            float swing = Mathf.Clamp01(m_Speed / 2f) * LegSwing;
            // (standing, the legs hang straight: put so once, not every frame)
            if (swing != 0f || !m_LegsStill)
                foreach (var (leg, phase) in m_Legs)
                    leg.localRotation = Quaternion.Euler(Mathf.Sin(m_Phase + phase) * swing, 0f, 0f);
            m_LegsStill = swing == 0f;

            AnimateArm(dt);
            AnimateGestures(dt, state, power);
            AnimateDragArm(dt);
            AnimateToolArm();
            ShowWeapon(hacked);
            // Devices (turret, spider, vacuum…) move their bodies themselves; only mobile robots get the body motion.
            if (Model == null || m_Robot == null) return;

            var local = transform.InverseTransformDirection(m_Velocity);
            float t = Time.time + m_Seed;
            // an attack: the body swells with a breath in and trembles, whatever it moves by
            Model.localScale = m_ModelScale * (1f + m_Attack.Swell * AttackSwell);
            var shake = m_Attack.Shake > 0f ? new Vector3(Mathf.Sin(t * 71f), 0f, Mathf.Sin(t * 53f + 1.3f)) * (AttackShake * m_Attack.Shake) : Vector3.zero;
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
            bool legged = m_WalkLegs != null && m_WalkLegs.Legs.Length > 0;
            float attackLean = m_Attack.Lean * (legged ? AttackLean : RollLean);
            if (!legged && m_Drills.Count > 0) shake += new Vector3(Mathf.Sin(t * 83f), 0f, 0f) * (AttackShake * 0.6f * m_Attack.Spin);
            // a robot with its own switched-off pose (the nurse's gestures) does not sag forward on top of it; it only settles
            bool ownOff = OwnOffPose;
            float pitch = Mathf.Clamp(local.z, -3f, 6f) * (chasing ? 1.6f : 0.9f) - m_Recoil * 10f + m_Slump * (ownOff ? 0f : 14f) + m_Bow * CargoMotion.BowAngle + attackLean
                + m_Gesture.Pitch;
            float roll = Mathf.Clamp(-m_TurnRate * 0.03f, -7f, 7f) * Mathf.Clamp01(m_Speed) + m_Gesture.Roll;
            Model.localRotation = m_ModelRest * Quaternion.Euler(pitch, m_Gesture.Yaw, roll);
            float bob = Bob > 0f ? Mathf.Abs(Mathf.Sin(m_Phase)) * Bob * Mathf.Clamp01(m_Speed / 2f) : 0f;
            float breathe = Mathf.Sin(t * 1.6f) * 0.012f * (1f - Mathf.Clamp01(m_Speed)) * power;
            // the attack's lean turns a body on legs about its middle, not about its feet (the hips stay over the legs)
            float middle = legged ? (m_Capsule != null ? (m_CapTop + m_CapBottom) * 0.5f : 0.8f) : 0f, lean = attackLean * Mathf.Deg2Rad;
            var hold = new Vector3(0f, middle * (1f - Mathf.Cos(lean)), -middle * Mathf.Sin(lean));
            Model.localPosition = m_ModelBase + shake + hold + Vector3.right * m_Gesture.Sway + Vector3.forward * (m_Attack.Push * (legged ? AttackPush : RollPush))
                + Vector3.up * (bob + breathe + m_Recoil * 0.06f - m_Stomp * 0.14f - m_Slump * (ownOff ? 0.03f : 0.08f) - m_Dip + (legged ? m_Attack.Lift * AttackLift : 0f));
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
            if (m_Capsule == null || m_Robot == null || Mathf.Approximately(m_Slump, m_CapSlump)) return;
            m_CapSlump = m_Slump;
            float top = m_CapTop - m_Slump * (Lean > 0f ? 0.6f : 0.08f);
            float bottom = Mathf.Lerp(m_CapBottom, 0f, m_Slump);
            float height = Mathf.Max(top - bottom, m_Capsule.radius * 2f);
            m_Capsule.height = height;
            m_Capsule.center = new Vector3(m_Capsule.center.x, bottom + height * 0.5f, m_Capsule.center.z);
        }
    }
}
