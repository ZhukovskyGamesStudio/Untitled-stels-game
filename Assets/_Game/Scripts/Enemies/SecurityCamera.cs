using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// A works' television camera under the ceiling, sweeping left-right. Rotation is derived from the shared server time, so it is identical
    /// on every peer without syncing transforms. Spotting a player raises an alarm: nearby robots come running.
    /// A player at a camera terminal can take it over and turn it by hand (<see cref="SteerServer"/>, the yaw is
    /// replicated as <see cref="Detector.AimDegrees"/>): while steered it raises nothing, and no camera notices whoever
    /// sits at a terminal.
    /// </summary>
    public class SecurityCamera : SecurityDevice
    {
        static readonly Unity.Profiling.ProfilerMarker s_TickMark = new("SecurityCamera.Tick");
        protected override Unity.Profiling.ProfilerMarker TickMark => s_TickMark;

        [Tooltip("Tuning (CameraProfile) — a separate asset next to the prefab.")]
        [SerializeField] internal CameraProfile Profile;
        protected override DeviceProfile Device => Profile;
        [Header("Camera")]
        [Tooltip("Turns about the upright: the fork, and the head in it.")]
        [SerializeField] internal Transform Fork;
        [Tooltip("The head: nods in the fork; it looks where this one looks.")]
        [SerializeField] internal Transform Pivot;
        [SerializeField] internal Light Spot;
        internal override Light Beam => Spot;

        static readonly Color s_Idle = new(0.35f, 0.82f, 1f); // (a tube's blue: its glass is large, a paler one was a white square)

        float m_Phase;

        protected override Color IdleColor => s_Idle;

        protected override void OnDeviceSpawned()
        {
            m_Phase = NetId % 11 * 0.73f;
            if (Spot == null) return;
            FieldBeam.Shape(Spot, FieldView.Cone(Spot.transform.position, Spot.transform.forward, Profile.ViewAngle, Profile.ViewDistance, SecurityPalette.Calm));
        }

        /// <summary>Yaw of the sweep at a moment of the shared clock (pure).</summary>
        public static float SweepYaw(float time, float sweepAngle, float period) => Mathf.Sin(time * Mathf.PI * 2f / period) * sweepAngle / 2f;

        float m_Yaw, m_Droop;
        bool m_Posed;

        /// <summary>Degrees a second the head may turn to catch up with the sweep (faster than the sweep itself).</summary>
        const float CatchUpSpeed = 90f;
        /// <summary>A hacked camera hangs its head by this much, degrees (before raising it: Tools/Blender/sensors/build.py check).</summary>
        const float HackedDroop = 21f;

        /// <summary>How far a player may turn a camera from its middle, degrees.</summary>
        public const float SteerLimit = 80f;
        /// <summary>The head's yaw now, degrees from the middle.</summary>
        public float CurrentYaw => m_Yaw;

        List<MountWall> m_Mount;

        /// <summary>
        /// The walls it hangs by (found once, server: the faces of walls within <see cref="MountReach"/> round it, looking
        /// into its room). Nothing seen through them counts: rays past a corner camera slipped through its own corner, and it
        /// saw into the next room (play of P46, 2026-12-05). A doorway further along the same wall line still lets it see.
        /// </summary>
        List<MountWall> MountWalls()
        {
            if (m_Mount != null) return m_Mount;
            m_Mount = new List<MountWall>();
            var from = transform.position;
            for (int k = 0; k < 8; k++)
            {
                var dir = Quaternion.Euler(0f, k * 45f, 0f) * Vector3.forward;
                if (!Physics.Raycast(from, dir, out var hit, MountReach, Level.LevelMetrics.SolidMask, QueryTriggerInteraction.Ignore)) continue;
                if (hit.collider.GetComponentInParent<Level.SoundBlocker>() is not { } wall || wall.Material != Level.SoundMaterial.Wall) continue;
                var size = hit.collider.bounds.size;
                if (Mathf.Max(size.x, size.z) < 1f) continue; // (a wall, not a door's trim beside it: its side would cut the room)
                var n = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (n.sqrMagnitude < 0.5f) continue;
                m_Mount.Add(new MountWall(new Plane(n.normalized, hit.point), hit.collider.bounds));
            }
            return m_Mount;
        }

        /// <summary>How far from its spot a wall counts as one it hangs by, metres (it hangs 0.45 m in from both walls of its corner).</summary>
        const float MountReach = 0.8f;

        float m_PreviewYaw, m_PreviewUntil;
        object m_SteeredBy;
        float m_SteerYaw, m_SteerAt;

        /// <summary>Owner at the terminal: turn the head right away (the server's copy follows a moment later).</summary>
        public void PreviewAim(float yaw)
        {
            m_PreviewYaw = Mathf.Clamp(yaw, -SteerLimit, SteerLimit);
            m_PreviewUntil = Time.time + 0.4f;
        }

        /// <summary>Server: a player at a terminal turns the camera (refreshed while they stay; released after a pause).</summary>
        public void SteerServer(object by, float yaw)
        {
            m_SteeredBy = by;
            m_SteerYaw = Mathf.Clamp(yaw, -SteerLimit, SteerLimit);
            m_SteerAt = Time.time;
        }

        public void ReleaseServer(object by)
        {
            if (m_SteeredBy == by) m_SteeredBy = null;
        }

        protected override void TickLocal()
        {
            float t = Session.ServerTimeF + m_Phase;
            float sweep = SweepYaw(t, Profile.SweepAngle, Profile.SweepPeriod);
            bool preview = Time.time < m_PreviewUntil;
            float goal = preview ? m_PreviewYaw : IsSteered ? AimDegrees : sweep;
            // Hacked: the head stops where it was and hangs; back on, it eases into the sweep again.
            if (!m_Posed) { m_Yaw = goal; m_Posed = true; }
            else if (preview) m_Yaw = goal;
            else if (!IsHacked) m_Yaw = Mathf.MoveTowards(m_Yaw, goal, (IsSteered ? 4f : 1f) * CatchUpSpeed * Time.deltaTime);
            m_Droop = Mathf.MoveTowards(m_Droop, IsHacked ? HackedDroop : 0f, 60f * Time.deltaTime);
            Fork.localRotation = Quaternion.Euler(0f, m_Yaw, 0f);
            Pivot.localRotation = Quaternion.Euler(Profile.Tilt + m_Droop, 0f, 0f);
        }

        protected override void OnStatusChanged()
        {
            if (Spot == null) return;
            Spot.color = Status.Current;
            Spot.intensity = Alert == 2 && !IsHacked ? 1.1f : IsHacked ? 0f : 0.4f;
        }

        /// <summary>Its view: the cone from the lens, blue like the camera (the user 2026-12-17).</summary>
        public override bool Field(out FieldView field)
        {
            field = default;
            if (IsHacked || Pivot == null || Profile == null) return false;
            var eye = Point != null ? Point.position : Pivot.position + Pivot.forward * 0.5f;
            field = FieldView.Cone(eye, Pivot.forward, Profile.ViewAngle, Profile.ViewDistance, AtEase ? SecurityPalette.Calm : StatusColor);
            return true;
        }

        protected override void TickServer()
        {
            if (m_SteeredBy != null && Time.time - m_SteerAt > 1.5f) m_SteeredBy = null; // the player left the terminal
            SetAim(m_SteeredBy != null ? (short)Mathf.RoundToInt(m_SteerYaw * 10f) : NotSteered);
            if (m_SteeredBy != null) { Forget(); return; } // in a player's hands: it reports nothing
            var eye = Point != null ? Point.position : Pivot.position + Pivot.forward * 0.5f; // the lens
            var vision = Tuning.Perception.Vision;
            IIntruder seen = null;
            float best = 0f;
            foreach (var p in PlayerController.All)
            {
                IIntruder target = p;
                if (target.IsDown || p.AtTerminal >= 0) continue; // the one watching the cameras is not on them
                if (SensorMath.BehindAny(eye, target.Position + Vector3.up * 0.9f, MountWalls())) continue;
                if (!Perception.Look(eye, Pivot.forward, target, Profile.ViewDistance, Profile.ViewAngle, vision, out var g)) continue;
                // Fully visible and moving at mid range in a lit room: about DetectTime / 0.7 seconds to detect.
                float rate = SensorMath.VisionFactor(g, -1f, vision) / Mathf.Max(Profile.DetectTime, 0.05f);
                if (rate > best) { seen = target; best = rate; }
            }
            if (seen == null) { Forget(); return; }
            Notice(seen, best);
        }
    }
}
