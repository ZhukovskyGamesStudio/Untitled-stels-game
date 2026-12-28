using Stealth.Audio;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A door of the van, from outside or from inside (on the model's door part, Tools/Blender/van.py: its origin on the hinge): E
    /// opens it, E shuts it (the server toggles <see cref="Car.DoorsOpen"/>, every peer swings its own door to it). A cab
    /// door turns out about its front edge, a rear door about the body's corner, the sliding door steps out and rolls back
    /// along the body. The way it opens is worked out from where it stands on the car when it starts — after the car took
    /// its side (<see cref="CarLook.Mirror"/>) — so the mirrored left-hand van opens its doors the right way too.
    /// </summary>
    public class CarOpening : Interactable
    {
        /// <summary>How it opens: turning on an upright hinge, sliding back along the body, lifting on a hinge across the car (the bonnet).</summary>
        public enum Motion : byte { Hinge, Slide, Lift }

        [SerializeField] internal Car Car;
        [Tooltip("Which door (CarDoors): 0 the driver's, 1 the passenger's, 2 the sliding door, 3 the rear doors (both leaves), 4 the bonnet. Its use index is its place in Car.Doors.")]
        [SerializeField] internal int Door;
        [SerializeField] internal Motion Moves;
        [Tooltip("A hinged door (or the bonnet) opens this far, degrees.")]
        [SerializeField] internal float Angle = 70f;
        [Tooltip("Seconds from shut to open (and back).")]
        [SerializeField] internal float Swing = 0.55f;

        /// <summary>The sliding door first steps out of its opening this far, metres, then rolls back its own length.</summary>
        const float StepOut = 0.07f;

        Renderer m_Renderer;
        Vector3 m_RestPosition, m_Out, m_Back, m_Axis;
        Quaternion m_RestRotation;
        float m_Sign = 1f, m_Open;
        bool m_Ready, m_WasOpen;

        public override UseKind Kind => UseKind.CarDoor;
        public override float Reach => 1.9f;
        public override float AimRadius => 0.5f;
        public override Vector3 Point => m_Renderer != null ? m_Renderer.bounds.center : transform.position;
        // the van's own body must not hide its door from the hands
        public override Transform ReachRoot => Car != null ? Car.transform : transform;

        /// <summary>How far open it stands now, 0…1 (as shown on this peer).</summary>
        public float Openness => m_Open;

        /// <summary>From inside one works the sliding and the rear doors; a cab door is worked from its seat (CarDoor), the bonnet from outside.</summary>
        public override bool Usable(PlayerController player) => player == null || !player.InCar || Door is CarDoors.Slide or CarDoors.Rear;

        void Awake()
        {
            // each leaf its own index, its place in the car's doors (the server checks the reach to the leaf looked at)
            Index = Car != null && Car.Doors != null ? System.Array.IndexOf(Car.Doors, this) : -1;
            m_Renderer = GetComponent<Renderer>();
        }

        void Start()
        {
            ReadRest();
            FitAim(); // (it rides on the door from here)
        }

        /// <summary>
        /// The shut pose and the way it opens, in its parent's space: a hinge turns about the car's up so that the door's
        /// free edge goes out away from the car; the sliding door steps out to its side and rolls towards the back.
        /// </summary>
        void ReadRest()
        {
            if (m_Ready || Car == null) return;
            if (m_Renderer == null) m_Renderer = GetComponent<Renderer>();
            m_Ready = true;
            var parent = transform.parent;
            m_RestPosition = transform.localPosition;
            m_RestRotation = transform.localRotation;
            var car = Car.transform;
            var centre = m_Renderer != null ? m_Renderer.bounds.center : transform.position;
            var up = car.up;
            if (Moves == Motion.Lift)
            {
                // about the car's across, the free edge going up
                var across = car.right;
                m_Axis = parent.InverseTransformDirection(across);
                m_Sign = Vector3.Dot(Vector3.Cross(across, centre - transform.position), up) >= 0f ? 1f : -1f;
            }
            else
            {
                m_Axis = parent.InverseTransformDirection(up);
                var outward = Vector3.ProjectOnPlane(centre - car.position, up);
                var edge = Vector3.ProjectOnPlane(centre - transform.position, up);
                m_Sign = Vector3.Dot(Vector3.Cross(up, edge), outward) >= 0f ? 1f : -1f;
            }
            float side = Mathf.Sign(car.InverseTransformPoint(centre).x);
            float length = TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh != null ? AlongCar(car, transform, mesh.sharedMesh.bounds) : 1f;
            m_Out = parent.InverseTransformVector(car.right * (side * StepOut));
            m_Back = parent.InverseTransformVector(-car.forward * (length * 0.96f));
        }

        /// <summary>Where the door's origin is with the door shut, in the world (the sliding door's middle, a hinged door's hinge).</summary>
        public Vector3 ShutPosition
        {
            get
            {
                ReadRest();
                return m_Ready && transform.parent != null ? transform.parent.TransformPoint(m_RestPosition) : transform.position;
            }
        }

        /// <summary>How long a part is along the car (its mesh's box seen in the car's space), metres.</summary>
        static float AlongCar(Transform car, Transform part, Bounds local)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                float z = car.InverseTransformPoint(part.TransformPoint(corner)).z;
                lo = Mathf.Min(lo, z);
                hi = Mathf.Max(hi, z);
            }
            return hi - lo;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("CarOpening.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (Car == null) return;
            ReadRest();
            bool open = Car.DoorOpen(Door);
            if (open != m_WasOpen)
            {
                m_WasOpen = open;
                var bank = Sfx.Bank;
                if (bank != null) Sfx.At(Moves == Motion.Slide ? bank.DoorSlide : open ? bank.DoorOpen : bank.DoorShut, Point, 0.8f, Sfx.Group.Items);
            }
            float target = open ? 1f : 0f;
            if (Mathf.Approximately(m_Open, target)) return;
            m_Open = Mathf.MoveTowards(m_Open, target, Time.deltaTime / Mathf.Max(0.05f, Swing));
            Show(m_Open);
        }

        /// <summary>Stood this far open at once (an editor picture: no frames run there).</summary>
        internal void Pose(float t)
        {
            ReadRest();
            m_Open = t;
            Show(t);
        }

        void Show(float t)
        {
            float k = t * t * (3f - 2f * t);
            if (Moves != Motion.Slide)
            {
                transform.localRotation = Quaternion.AngleAxis(m_Sign * Angle * k, m_Axis) * m_RestRotation;
                return;
            }
            // out first (the first fifth of the way), then back along the body
            float outK = Mathf.Clamp01(k / 0.2f), backK = Mathf.Clamp01((k - 0.2f) / 0.8f);
            transform.localPosition = m_RestPosition + m_Out * outK + m_Back * backK;
        }

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Car != null;
            return available ? Loc.T(Car.DoorOpen(Door) ? "use.door_shut" : "use.door_open") : null;
        }
    }
}
