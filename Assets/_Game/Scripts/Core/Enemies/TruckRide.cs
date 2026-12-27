using System;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What a truck does this frame, as its body needs to know it.</summary>
    public struct TruckMotion
    {
        /// <summary>Forward speed, m/s (backwards: below 0), and turn, degrees a second (to the right: over 0).</summary>
        public float Speed, TurnRate;
        /// <summary>Shares 0..1: how far its arm reaches out in front, how far it is switched off, a stomp near it, a start.</summary>
        public float Reach, Off, Stomp, Start;
        /// <summary>The springs pressed down by what the arm does, metres.</summary>
        public float Dip;
        /// <summary>Something lies in its bed.</summary>
        public bool Loaded;
    }

    /// <summary>
    /// How the worker's truck rides (pure: a state stepped by time). Its wheels stay on the floor, roll as far as each side
    /// goes and the front pair steers; the body over them hangs on springs: its nose lifts as it sets off and dives as it
    /// brakes, it leans out of a turn, sits down on its rear under a load and on its nose under the arm, sinks switched off.
    /// The springs never give more than the model has room for between its wheels and mudguards: the limits are those
    /// <c>Tools/Blender/workers/build.py</c> checks (TRAVEL, STEER), change them together.
    /// </summary>
    public sealed class TruckRide
    {
        /// <summary>The model's (Tools/Blender/workers/truck.py WHEEL_R, AXLES, TRACK), metres; <see cref="HalfTrack"/>: a wheel from the middle.</summary>
        public const float WheelRadius = 0.15f, Wheelbase = 0.72f, HalfTrack = 0.283f;
        /// <summary>The most the front wheels turn, the body tips each way (degrees) and sinks (metres).</summary>
        public const float MaxSteer = 12f, MaxTip = 2f, MaxSink = 0.014f;
        /// <summary>The most a corner of the body comes down on its wheel, tipped and sunk together, metres.</summary>
        public const float MaxCorner = 0.027f;

        /// <summary>Degrees of nose for each m/s² of setting off, of lean for each m/s² across a turn.</summary>
        const float TipByPush = 0.5f, TipByTurn = 0.9f;
        /// <summary>The springs: how fast they swing (radians a second) and how much of it is lost.</summary>
        const float Swing = 15f, Damping = 0.35f;
        const float SteerRate = 60f, SlowestSteer = 0.4f, LongestStep = 1f / 60f;

        float m_Pitch, m_Roll, m_Sink, m_PitchRate, m_RollRate, m_SinkRate, m_LastSpeed;
        bool m_Started;

        /// <summary>The body: degrees nose down, degrees leaning to its left, metres down.</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public float Sink { get; private set; }
        /// <summary>The front wheels, degrees to the right.</summary>
        public float Steer { get; private set; }
        /// <summary>How far the wheels of each side have rolled, degrees (kept within a turn).</summary>
        public float RolledLeft { get; private set; }
        public float RolledRight { get; private set; }

        public void Step(in TruckMotion m, float dt)
        {
            if (dt <= 0f) return;
            float turn = m.TurnRate * Mathf.Deg2Rad;
            RolledLeft = Rolled(RolledLeft, m.Speed + turn * HalfTrack, dt);
            RolledRight = Rolled(RolledRight, m.Speed - turn * HalfTrack, dt);
            // turning where it stands the wheels are as far over as they go
            float over = Mathf.Atan(turn * Wheelbase / Mathf.Max(Mathf.Abs(m.Speed), SlowestSteer)) * Mathf.Rad2Deg * (m.Speed < -0.05f ? -1f : 1f);
            Steer = Mathf.MoveTowards(Steer, Mathf.Clamp(over, -MaxSteer, MaxSteer), SteerRate * dt * (1f - m.Off));

            float push = m_Started ? (m.Speed - m_LastSpeed) / dt : 0f;
            m_LastSpeed = m.Speed;
            m_Started = true;
            float load = m.Loaded ? 1f : 0f;
            float pitch = Mathf.Clamp(-push * TipByPush, -MaxTip, MaxTip) + m.Reach * CargoMotion.BowAngle - load * 0.6f - m.Start * 2.5f + m.Off * 0.7f;
            float roll = Mathf.Clamp(m.Speed * turn * TipByTurn, -MaxTip, MaxTip);
            float sink = load * 0.004f + m.Dip + m.Stomp * MaxSink + m.Off * 0.008f;
            for (float left = dt; left > 0f; left -= LongestStep) // (a slow frame: the springs stay calm)
            {
                float step = Mathf.Min(left, LongestStep);
                Spring(ref m_Pitch, ref m_PitchRate, pitch, step);
                Spring(ref m_Roll, ref m_RollRate, roll, step);
                Spring(ref m_Sink, ref m_SinkRate, sink, step);
            }
            float p = Mathf.Clamp(m_Pitch, -MaxTip, MaxTip), r = Mathf.Clamp(m_Roll, -MaxTip, MaxTip), s = Mathf.Clamp(m_Sink, -MaxSink, MaxSink);
            float corner = Corner(p, r, s), room = corner > MaxCorner ? MaxCorner / corner : 1f;
            Pitch = p * room;
            Roll = r * room;
            Sink = s * room;
        }

        /// <summary>How far the lowest corner of a body tipped and sunk so comes down on its wheel, metres.</summary>
        public static float Corner(float pitch, float roll, float sink) =>
            Mathf.Max(sink, 0f) + (Mathf.Abs(pitch) * Wheelbase / 2f + Mathf.Abs(roll) * HalfTrack) * Mathf.Deg2Rad;

        static float Rolled(float was, float speed, float dt) => Mathf.Repeat(was + speed / WheelRadius * Mathf.Rad2Deg * dt, 360f);

        static void Spring(ref float at, ref float rate, float to, float dt)
        {
            rate += ((to - at) * Swing * Swing - rate * 2f * Damping * Swing) * dt;
            at += rate * dt;
            if (Math.Abs(to - at) < 1e-5f && Math.Abs(rate) < 1e-5f) (at, rate) = (to, 0f); // (come to rest: no endless trembling)
        }
    }
}
