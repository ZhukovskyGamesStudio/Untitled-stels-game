using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Plays the nurse's gestures (pure; <see cref="NurseGestures"/>): picks one of the ways of what she is up to each time
    /// that changes — and another way of waiting every 9–15 s of standing about — and fades from the last pose to the new
    /// one. Times in seconds; <see cref="Tick"/> once a frame.
    /// </summary>
    public sealed class GesturePlayer
    {
        /// <summary>Seconds of the fade from one gesture to the next.</summary>
        public const float Fade = 0.6f;
        /// <summary>Seconds she keeps one way of waiting before another (the least, and the most on top).</summary>
        public const float IdleFor = 9f, IdleMore = 6f;

        readonly int m_Seed;
        int m_Count;
        float m_Fade = 1f, m_Since, m_Hold = IdleFor;
        Gesture m_From;

        public GesturePlayer(int seed) => m_Seed = seed;

        public GestureAct Act { get; private set; }
        public int Variant { get; private set; }
        public Gesture Current { get; private set; }

        /// <summary>One frame: <paramref name="t"/> the robot's own clock, the rest what it does now.</summary>
        public Gesture Tick(float dt, float t, float speed, RobotState state, bool armed, bool dragging)
        {
            var act = NurseGestures.ActOf(state, speed, armed, dragging, Act);
            m_Since += dt;
            if (act != Act || (act == GestureAct.Idle && m_Since >= m_Hold))
            {
                int variant = NurseGestures.VariantOf(m_Seed, ++m_Count);
                if (act == Act && variant == Variant) variant = (variant + 1) % NurseGestures.Variants; // another way of waiting
                m_From = Current;
                m_Fade = 0f;
                m_Since = 0f;
                m_Hold = IdleFor + IdleMore * (NurseGestures.VariantOf(m_Seed ^ 0x5A5A, m_Count) / (float)(NurseGestures.Variants - 1));
                Act = act;
                Variant = variant;
            }
            m_Fade = Mathf.Min(1f, m_Fade + dt / Fade);
            Current = Gesture.Blend(m_From, NurseGestures.Pose(Act, Variant, t, speed), Mathf.SmoothStep(0f, 1f, m_Fade));
            return Current;
        }
    }
}
