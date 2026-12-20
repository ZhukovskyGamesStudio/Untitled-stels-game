using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The lift's doors on one landing (prefab Level/LiftDoor, in the doorway <see cref="EdgeType.Lift"/>; +Z out onto the
    /// landing): two steel panels that slide apart only while the cab stands at this floor (<see cref="LiftRules.DoorOpen"/>)
    /// and stay open there, the call button beside them (<see cref="Call"/>), a lamp over them lit while the cab is here and
    /// arrows while it rides. Shut, the panels block the way, sight and sound into the empty shaft.
    /// </summary>
    public class LiftDoor : MonoBehaviour
    {
        static readonly Numbered<LiftDoor> s_ByLanding = new();

        /// <summary>The doors of a lift on one floor, or null.</summary>
        internal static LiftDoor On(int lift, int floor) => floor >= 0 ? s_ByLanding.Of(LiftRules.Key(lift, floor)) : null;

        [SerializeField] internal Transform PanelA, PanelB;
        [Tooltip("The panels' colliders, on the panels themselves (DoorLeaf).")]
        [SerializeField] internal Collider LeafA, LeafB;
        [Tooltip("The call button on the landing beside the doors.")]
        [SerializeField] internal LiftButton Call;
        [Tooltip("Lit while the cab stands at this floor.")]
        [SerializeField] internal Renderer HereLamp;
        [Tooltip("The arrows over the doors: lit while the cab rides up / down.")]
        [SerializeField] internal Renderer UpLamp, DownLamp;
        [Tooltip("The clear opening, metres (the panels part to its sides).")]
        [SerializeField] internal float Width = LevelMetrics.ClearWidth(LevelMetrics.LiftDoorWidth);

        /// <summary>Which of the house's lifts, and the landing's floor.</summary>
        public int Lift { get; private set; }
        public int Floor { get; private set; } = -1;

        static float FloorTime => Configs.Tuning.Level.Building.LiftFloorTime;
        static float DoorTime => Configs.Tuning.Level.Building.LiftDoorTime;

        float m_ShownOpen = -1f;
        int m_ShownLamps = -1;

        public void Configure(int lift, int floor)
        {
            Lift = lift;
            Floor = floor;
            if (Call != null) Call.Configure(LiftRules.Key(lift, floor));
            Look();
        }

        /// <summary>A point in the doorway, between the landing and the cab (the doors must not shut on it).</summary>
        public bool InDoorway(Vector3 p)
        {
            var local = transform.InverseTransformPoint(p);
            return Mathf.Abs(local.y) < 1.2f && Mathf.Abs(local.x) < Width / 2f + 0.15f && local.z > -0.7f && local.z < 0.45f;
        }

        void OnEnable()
        {
            Look();
        }

        void OnDisable()
        {
            if (Floor >= 0) s_ByLanding.Drop(LiftRules.Key(Lift, Floor), this);
            m_Watch?.Stop();
            m_Trip?.Stop();
        }

        WhileMoving m_Trip;

        KeyWatch m_Watch;

        void Look()
        {
            if (Floor < 0) return;
            s_ByLanding.Put(LiftRules.Key(Lift, Floor), this);
            (m_Watch ??= new KeyWatch(this, Follow, World.LiftChanged)).Set(Lift);
            Follow();
        }

        /// <summary>Its lift got another word: the doors and lamps follow it through the trip.</summary>
        void Follow() => (m_Trip ??= new WhileMoving(this, Step)).Wake();

        /// <summary>One frame of a trip; false once the cab stands open at its floor.</summary>
        bool Step()
        {
            var s = World.State.LiftAt(Lift);
            double now = World.State.Now;
            float open = LiftRules.DoorOpen(s, Floor, now, FloorTime, DoorTime);
            if (!Mathf.Approximately(open, m_ShownOpen))
            {
                if (m_ShownOpen >= 0f && (m_ShownOpen <= 0f || m_ShownOpen >= 1f) && open > 0f && open < 1f)
                    DoorSounds.Play(DoorSound.Slide, transform.position + Vector3.up * 1.2f, open > m_ShownOpen);
                m_ShownOpen = open;
                float slide = Width / 2f * Mathf.SmoothStep(0f, 1f, open);
                if (PanelA != null) PanelA.localPosition = new Vector3(-Width / 4f - slide, PanelA.localPosition.y, PanelA.localPosition.z);
                if (PanelB != null) PanelB.localPosition = new Vector3(Width / 4f + slide, PanelB.localPosition.y, PanelB.localPosition.z);
                DoorLeaf.SetSolid(LeafA, open < 0.95f);
                DoorLeaf.SetSolid(LeafB, open < 0.95f);
            }
            var phase = LiftRules.Phase(s, now, FloorTime, DoorTime);
            bool here = LiftRules.StandsAt(s, now, FloorTime, DoorTime) == Floor;
            int lamps = (here ? 1 : 0) | (phase == LiftPhase.Riding && s.To > s.From ? 2 : 0) | (phase == LiftPhase.Riding && s.To < s.From ? 4 : 0);
            bool rides = phase != LiftPhase.Open;
            if (lamps == m_ShownLamps) return rides;
            m_ShownLamps = lamps;
            if (HereLamp != null) HereLamp.enabled = (lamps & 1) != 0;
            if (UpLamp != null) UpLamp.enabled = (lamps & 2) != 0;
            if (DownLamp != null) DownLamp.enabled = (lamps & 4) != 0;
            return rides;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_ByLanding.Clear();
        }
    }
}
