using System.Linq;
using Stealth.Audio;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Enemies
{
    /// <summary>
    /// Puts a robot together from the parts its <see cref="RobotDefinition"/> lists, on every peer, before anything else on
    /// the robot wakes: the body (model) goes under the shell, the controller gets its behaviour, the animator its model
    /// and arm, the capsule and the agent the body's size, the status lights the body's lamps (which of them is the eye
    /// follows from the behaviour), the motor and voice their clips. The shell prefab holds no model, so a new model, other
    /// senses or another voice never rebuild it. Edit-mode tools and tests call <see cref="Assemble"/> themselves
    /// (nothing wakes there); it is safe to call twice.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [RequireComponent(typeof(RobotController))]
    public class RobotParts : MonoBehaviour
    {
        [Tooltip("The robot's parts (Prefabs/Robots/Robot<Kind>.asset).")]
        [SerializeField] internal RobotDefinition Definition;

        RobotBody m_Body;

        /// <summary>The body put in place (null before <see cref="Assemble"/>, or without a definition).</summary>
        public RobotBody Body => m_Body;

        void Awake() => Assemble();

        /// <summary>Builds the robot from its parts once; later calls return the body already in place.</summary>
        public RobotBody Assemble()
        {
            if (m_Body != null) return m_Body;
            if (Definition == null || Definition.Body == null || Definition.Behaviour == null)
            {
                Debug.LogError($"[RobotParts] {name}: the definition, its body or its behaviour is missing", this);
                return null;
            }
            var robot = GetComponent<RobotController>();
            // the behaviour and the animation first: the body's legs read them as they wake
            robot.UseParts(Definition);
            m_Body = GetComponentInChildren<RobotBody>(true);
            if (m_Body == null)
            {
                m_Body = Instantiate(Definition.Body, transform, false);
                m_Body.name = Definition.Body.name;
            }
            Fit(robot, m_Body);
            Wire(robot, m_Body);
            Voice(Definition.Sounds);
            return m_Body;
        }

        /// <summary>The capsule and the agent the body's size.</summary>
        void Fit(RobotController robot, RobotBody body)
        {
            var capsule = GetComponent<CapsuleCollider>();
            if (capsule != null)
            {
                capsule.radius = body.Radius;
                capsule.height = Mathf.Max(body.Height, body.Radius * 2f);
                capsule.center = new Vector3(0f, body.CenterY, 0f);
            }
            var agent = robot.GetComponent<NavMeshAgent>(); // (RobotController requires one)
            if (agent == null) return;
            agent.radius = body.Radius;
            agent.height = body.AgentHeight;
        }

        /// <summary>The controller, the animator and the lamps get the body's parts.</summary>
        void Wire(RobotController robot, RobotBody body)
        {
            robot.Eye = body.Eye;
            robot.Point = body.Point;
            robot.CargoSlot = body.CargoSlot;
            if (body.Muzzle != null) robot.Muzzle = body.Muzzle;
            robot.Drone = body.GetComponent<DroneBody>();
            robot.Washer = body.GetComponent<WasherBody>();
            if (body.TryGetComponent(out TripodRig tripod))
            {
                robot.Tripod = tripod;
                tripod.Robot = robot;
            }
            // what glows says what it senses (SecurityPalette.Glow): the lens is blue on a robot that sees; on a blind one
            // it is a lamp like the rest, which go with its hearing
            bool sees = Definition.Behaviour.Senses.HasEyes;
            robot.Status.Light = body.StatusLight;
            robot.Status.Renderers = sees ? body.Lens : new Renderer[0];
            robot.Status.Ears = sees ? body.Lamps : body.Lens.Concat(body.Lamps).ToArray();
            robot.Status.Dark = new Renderer[0];

            var anim = GetComponent<RobotAnimator>();
            if (anim != null)
            {
                anim.Model = body.Model;
                anim.DragUpper = body.DragUpper;
                anim.DragFore = body.DragFore;
                anim.DragShoulder = body.DragShoulder;
                anim.DragElbow = body.DragElbow;
                anim.DragHand = body.DragHand;
                anim.ArmUpper = body.ArmUpper;
                anim.ArmFore = body.ArmFore;
                anim.ArmHand = body.ArmHand;
                anim.ArmFingers = body.ArmFingers;
                anim.WeaponStowed = body.WeaponStowed;
                anim.WeaponDrawn = body.WeaponDrawn;
            }
            foreach (var gauge in body.GetComponentsInChildren<BatteryGauge>(true)) gauge.Robot = robot;
        }

        /// <summary>The motor loop and the voice loops their clips (an empty clip stays silent).</summary>
        void Voice(RobotSoundSet sounds)
        {
            if (sounds == null) return;
            var motor = GetComponent<LoopSound>();
            if (motor != null && motor.Source != null)
            {
                motor.Source.clip = sounds.Motor;
                motor.Source.pitch = sounds.MotorPitch;
                motor.ByMotion(sounds.MotorFullSpeed);
            }
            var voice = GetComponent<GuardSounds>();
            if (voice != null)
            {
                voice.Charging = sounds.Charging;
                voice.Patrolling = sounds.Patrolling;
                voice.Chasing = sounds.Chasing;
            }
        }
    }
}
