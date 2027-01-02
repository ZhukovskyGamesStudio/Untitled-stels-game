using Stealth.Audio;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Vehicles
{
    /// <summary>
    /// A door of the van, from outside or from inside (on the model's door part, Tools/Blender/minibus/export.py: its origin on the hinge): E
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

        [Tooltip("What a hand takes: its face outside, its face inside; on a leaf without a handle outside, last, the handle of the leaf beside it that opens both.")]
        [SerializeField] internal DoorBar[] Bars = System.Array.Empty<DoorBar>();

        /// <summary>The sliding door first steps out of its opening this far, metres, then rolls back its own length.</summary>
        const float StepOut = 0.07f;

        Renderer m_Renderer;
        Vector3 m_RestPosition, m_Out, m_Back, m_Axis;
        Quaternion m_RestRotation;
        float m_Sign = 1f, m_Open, m_Leaf;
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
            if (mesh != null && mesh.sharedMesh != null) m_Leaf = FromHinge(car, transform, mesh.sharedMesh.bounds);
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

        /// <summary>How far over the floor a leaf reaches from its hinge, metres.</summary>
        static float FromHinge(Transform car, Transform part, Bounds local)
        {
            float most = 0f;
            for (int i = 0; i < 8; i++)
            {
                var corner = local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                most = Mathf.Max(most, Vector3.ProjectOnPlane(part.TransformPoint(corner) - part.position, car.up).magnitude);
            }
            return most;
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

        /// <summary>
        /// By its handle on the face towards the person; a hinged one standing open is pushed shut by the palm from outside. (The
        /// sliding door is rolled by its handle both ways, the bonnet lifted and let down by its lip.)
        /// </summary>
        public override HandJob HandFor(Vector3 from, bool hurry, out int side)
        {
            side = DoorBar.Nearest(Bars, from);
            if (Moves == Motion.Slide && OpenShare > 0.5f && side == Inside) side = -1; // (rolled back, that handle is behind the van's side)
            if (side < 0) return HandJob.None;
            if (Moves == Motion.Hinge && OpenShare > 0.5f && side != Inside) return HandJob.Shove;
            if (Bars[side].Radius <= 0f) side = Bars.Length > Inside + 1 ? Inside + 1 : -1;
            return side < 0 ? HandJob.None : HandJob.Lever;
        }

        public override HandPlace HandOn(HandJob job, int side) => side < 0 || side >= Bars.Length || Bars[side].On == null ? default
            : job == HandJob.Lever ? Bars[side].Held
            : new HandPlace { Job = job, Normal = Bars[side].Face, Point = Bars[side].On.TransformPoint(PalmOff) };

        /// <summary>
        /// A hinged leaf pulled open from outside comes round at who pulls it: they step up only as near as it leaves them
        /// room, or back out of its way (both leaves of the rear, which open together).
        /// </summary>
        internal override Vector3 StepClear(Vector3 from, Vector3 step)
        {
            if (Moves != Motion.Hinge || OpenShare > 0.5f || Car == null || Car.Doors == null || DoorBar.Nearest(Bars, from) == Inside) return step;
            var to = from + step;
            for (int pass = 0; pass < 2; pass++) // (out of the one's way may be into the other's)
                foreach (var d in Car.Doors)
                    if (d != null && d.Door == Door && d.Moves == Motion.Hinge) to = DoorRoom.OutOfArc(to, d.ShutPosition, d.m_Leaf, BackMost);
            return to - from;
        }

        /// <summary>One steps back with a leaf no farther than this, metres.</summary>
        const float BackMost = 0.5f;

        /// <summary>Which of its <see cref="Bars"/> is the one inside; and the palm goes on the leaf this far under the handle outside, metres.</summary>
        internal const int Inside = 1;
        static readonly Vector3 PalmOff = new(0f, -0.16f, 0f);

        public override float OpenShare => m_Open;
        internal override int StandsAs => Car != null && Car.DoorOpen(Door) ? 1 : 0;

        public override string Prompt(PlayerController player, out bool available)
        {
            available = Car != null;
            return available ? Loc.T(Car.DoorOpen(Door) ? "use.door_shut" : "use.door_open") : null;
        }
    }
}
