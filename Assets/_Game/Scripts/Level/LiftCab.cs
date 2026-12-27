using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A lift's cab (prefab Level/LiftCab, one per lift of the house): its root stands in the well on
    /// the ground floor, +Z towards the landings; <see cref="Car"/> (floor, walls, ceiling, lamp, the floor buttons) rides
    /// up and down to where <see cref="LiftRules.CabFloor"/> has it from the replicated state — every peer the same.
    /// A player standing in it is carried with it (<see cref="CarryAt"/>, used by the owner's motor). Robots never ride:
    /// the cab is left out of the navmesh and the landing doorways keep them out.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LiftCab : MonoBehaviour
    {
        [Tooltip("What rides: the cab's floor, walls, ceiling, lamp and buttons.")]
        [SerializeField] internal Transform Car;
        [Tooltip("The floor buttons on the cab's panel, bottom up; those over the house's floors are hidden.")]
        [SerializeField] internal LiftButton[] Buttons = new LiftButton[0];
        [Tooltip("The cab's inside, half extents in its own frame (x across, z from the back to the doors).")]
        [SerializeField] internal Vector2 HalfSize = new(1.3f, 1.05f);

        static readonly List<LiftCab> s_All = new();
        public static readonly Registry<LiftCab> All = new(s_All);

        /// <summary>The cab of one of this house's lifts, or null (no such lift).</summary>
        public static LiftCab Of(int lift)
        {
            foreach (var cab in s_All) if (cab.Lift == lift) return cab;
            return null;
        }

        /// <summary>Which of the house's lifts (<see cref="HousePlan.Lifts"/>).</summary>
        public int Lift { get; private set; }

        static float FloorTime => Configs.Tuning.Level.Building.LiftFloorTime;
        static float DoorTime => Configs.Tuning.Level.Building.LiftDoorTime;

        public int Floors { get; private set; } = 1;

        /// <summary>
        /// Sets it up for a house of <paramref name="floors"/> storeys: a button for each from <paramref name="lowest"/> (the
        /// street's floor: the lift does not go down into the apartment block's basement), bottom up.
        /// </summary>
        public void Configure(int lift, int floors, int lowest = 0)
        {
            Lift = lift;
            Floors = Mathf.Max(1, floors);
            Look();
            for (int i = 0; i < Buttons.Length; i++)
            {
                if (Buttons[i] == null) continue;
                int floor = lowest + i;
                Buttons[i].gameObject.SetActive(floor < Floors);
                if (floor < Floors) Buttons[i].Configure(LiftRules.Key(lift, floor));
            }
        }

        /// <summary>The cab's floor height above the ground floor now, metres.</summary>
        public float CabHeight => LiftRules.CabFloor(World.State.LiftAt(Lift), World.State.Now, FloorTime, DoorTime) * LevelMetrics.FloorHeight;

        /// <summary>The cab's height inside, metres (its model: Tools/Blender/doors.py lift_cab).</summary>
        const float Height = 2.4f;
        /// <summary>The middle of the cab's inside now (world), and half its size in its own frame.</summary>
        public Vector3 Middle => Car.position + Vector3.up * (Height * 0.5f);
        public Vector3 Half => new(HalfSize.x, Height * 0.5f, HalfSize.y);

        Light m_Lamp;
        (float[] light, float[] seen) m_OwnLight; // (by LiftCabLight.Way, under its lamp at brightness 1)

        /// <summary>The light the cab's lamp leaves on its faces besides its drawn cone (<see cref="LiftCabLight"/>), at brightness 1; false: the lamp is out.</summary>
        internal bool OwnLight(out Vector3 colour, out float[] light, out float[] seen)
        {
            colour = Vector3.zero;
            light = seen = null;
            if (m_Lamp == null) m_Lamp = Car.GetComponentInChildren<Light>(true);
            if (m_Lamp == null || !m_Lamp.isActiveAndEnabled || m_Lamp.intensity <= 0f) return false;
            var c = m_Lamp.color.linear * m_Lamp.intensity;
            colour = new Vector3(c.r, c.g, c.b);
            if (m_OwnLight.light == null) m_OwnLight = LiftCabLight.Solve(Half, new LiftCabLight.Lamp
            {
                At = Car.InverseTransformPoint(m_Lamp.transform.position) - Vector3.up * (Height * 0.5f),
                Range = m_Lamp.range, Outer = m_Lamp.spotAngle, Inner = m_Lamp.innerSpotAngle,
            });
            (light, seen) = m_OwnLight;
            return true;
        }

        /// <summary>A point inside the cab (on its floor, under its ceiling).</summary>
        public bool Holds(Vector3 p)
        {
            var local = transform.InverseTransformPoint(p);
            float y = local.y - CabHeight;
            return Mathf.Abs(local.x) < HalfSize.x && Mathf.Abs(local.z) < HalfSize.y + 0.1f && y > -0.4f && y < 2.2f;
        }

        /// <summary>How far the cab carries a rider standing at <paramref name="p"/> over the last <paramref name="dt"/> seconds (0: not in it).</summary>
        public static float CarryAt(Vector3 p, float dt)
        {
            double now = World.State.Now;
            foreach (var cab in s_All)
                if (cab.Holds(p)) return LiftRules.Carry(World.State.LiftAt(cab.Lift), now - dt, now, FloorTime, DoorTime);
            return 0f;
        }

        void OnEnable()
        {
            s_All.Add(this);
            Look();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            m_Watch?.Stop();
        }

        KeyWatch m_Watch;
        bool m_Riding = true;              // its lift got a word: the cab follows it until it stands open at a floor
        float m_ShownHeight = float.NaN;

        void Look()
        {
            (m_Watch ??= new KeyWatch(this, Follow, World.LiftChanged)).Set(Lift);
            Follow();
        }

        void Follow() => m_Riding = true;

        // (an Update, not WhileMoving: the cab's floor must move before the riders' motors this frame — the execution order)
        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("LiftCab.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            if (!m_Riding) return;
            var s = World.State.LiftAt(Lift);
            double now = World.State.Now;
            float height = LiftRules.CabFloor(s, now, FloorTime, DoorTime) * LevelMetrics.FloorHeight;
            // the cab carries colliders: written only when it has moved
            if (Car != null && height != m_ShownHeight) Car.localPosition = new Vector3(0f, height, 0f);
            m_ShownHeight = height;
            m_Riding = LiftRules.Phase(s, now, FloorTime, DoorTime) != LiftPhase.Open;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }
    }
}
