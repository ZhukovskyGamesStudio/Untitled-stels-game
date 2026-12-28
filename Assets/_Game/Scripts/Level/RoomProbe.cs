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

        /// <summary>Whether the room's things mirror its picture now.</summary>
        public bool Shown { get; private set; }

        int m_Render = -1;
        Vector3 m_Centre;
        static readonly Vector3 OutOfSight = new(0f, 10000f, 0f);

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        /// <summary>Stands it in its room (<see cref="RoomProbes.Boxes"/>).</summary>
        public void Setup(int room, Vector3 eye, Vector3 centre, Vector3 size)
        {
            Room = room;
            transform.position = eye;
            m_Centre = centre - eye;
            Shown = false;
            Probe.center = m_Centre + OutOfSight;
            Probe.size = size;
            Probe.farClipPlane = RoomProbes.Sight(eye, centre, size); // (its own room, not 30 m of the house round it)
            Box = new Bounds(centre, size);
            Probe.enabled = false; // (no picture: nothing to show yet; from its first picture on it stays on — see Show)
        }

        /// <summary>
        /// Shows its picture or not. Never by switching the probe off: the engine drops a probe's picture with that, and
        /// every room whose probe was off after the load mirrored nothing until its picture was taken again (2026-12-28:
        /// steel black wherever the screen had nothing for it). Its box goes out of every camera's sight instead, which
        /// keeps it out of the pipeline's atlas as well.
        /// </summary>
        public void Show(bool on)
        {
            if (Shown == on) return;
            Shown = on;
            Probe.center = on ? m_Centre : m_Centre + OutOfSight;
        }

        /// <summary>How much of its picture's light is shown (1: all of it). The engine takes a probe's strength for a colour's: 0.6 came to the shaders as 0.32.</summary>
        public void Strengthen(float share)
        {
            float strength = Mathf.LinearToGammaSpace(share);
            if (Mathf.Abs(Probe.intensity - strength) > 0.01f) Probe.intensity = strength;
        }

        /// <summary>Whether it holds a picture (none while its first is being taken: the pipeline skips such a probe but counts it, and the ones after it would mirror the wrong rooms).</summary>
        public bool Taken => LampsThen >= 0f && Probe.texture != null;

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
