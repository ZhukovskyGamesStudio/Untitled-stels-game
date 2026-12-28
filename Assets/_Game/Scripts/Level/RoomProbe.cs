using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A room's reflection probe (prefab Level/RoomProbe, one a room, several in a corridor; rules — <see cref="RoomProbes"/>): the engine takes
    /// its cube picture when <see cref="RoomProbeField"/> asks, a face a frame.
    /// </summary>
    public class RoomProbe : MonoBehaviour
    {
        /// <summary>Every room probe standing in the world.</summary>
        static readonly List<RoomProbe> s_All = new();
        public static readonly Registry<RoomProbe> All = new(s_All);

        [SerializeField] internal ReflectionProbe Probe;

        /// <summary>Its room's id in the plan.</summary>
        public int Room { get; private set; } = -1;
        /// <summary>Its box in the world.</summary>
        public Bounds Box { get; private set; }
        /// <summary>The room's lamps when the picture was taken (−1: no picture yet).</summary>
        public float LampsThen { get; private set; } = -1f;
        /// <summary>When the picture was taken.</summary>
        public float TakenAt { get; private set; }

        int m_Render = -1;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>Stands it in its room (<see cref="RoomProbes.Boxes"/>).</summary>
        public void Setup(int room, Vector3 eye, Vector3 centre, Vector3 size)
        {
            Room = room;
            transform.position = eye;
            Probe.center = centre - eye;
            Probe.size = size;
            Probe.farClipPlane = RoomProbes.Sight(eye, centre, size); // (its own room, not 30 m of the house round it)
            Box = new Bounds(centre, size);
            Probe.enabled = false; // (no picture: nothing to show yet)
        }

        /// <summary>Whether a picture is being taken now.</summary>
        public bool Busy => m_Render >= 0 && !Probe.IsFinishedRendering(m_Render);

        /// <summary>
        /// Starts a new picture, the lamps burning like this: a face a frame — or, <paramref name="atOnce"/>, all of it in
        /// this frame (the whole house at load, <see cref="RoomProbeField.Prime"/>).
        /// </summary>
        public void Take(float lamps, float now, bool atOnce = false)
        {
            Probe.enabled = true;
            Probe.timeSlicingMode = atOnce ? UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing : UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            m_Render = Probe.RenderProbe();
            if (Debug.isDebugBuild) FrameEvents.Add(atOnce ? "probe whole" : "probe started");
            LampsThen = lamps;
            TakenAt = now;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
        }
    }
}
