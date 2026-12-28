using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What a drone does this frame, as its body needs to know it.</summary>
    public struct DroneMotion
    {
        /// <summary>Its velocity in its own axes, m/s (x to the right, z forward), and turn, degrees a second (to the right: over 0).</summary>
        public Vector3 Velocity;
        public float TurnRate;
        /// <summary>The attack's pose: shares −1..1 of the lean, the lift and the push (<see cref="AttackPose"/>).</summary>
        public float Lean, Lift, Push;
        /// <summary>Shares 0..1: startled, a stomp near it.</summary>
        public float Start, Stomp;
        /// <summary>Switched off.</summary>
        public bool Off;
        /// <summary>It has noticed someone: its camera stands still on them.</summary>
        public bool Alert;
        /// <summary>Degrees it tips at speed (<see cref="AnimationSettings.Lean"/>), its propellers' speed, degrees a second.</summary>
        public float Tip, RotorSpeed;
    }

    /// <summary>
    /// How the drone flies (pure: a state stepped by time). It hangs on its four propellers like a weight on a spring: tips into its
    /// speed, sways past level as it stops, rides the air; each propeller works as hard as its corner needs; the net's tube
    /// swings under it; the camera glances about by itself. Switched off the propellers run down and it falls to the floor,
    /// bounces and stays on its legs; switched on it climbs back. The limits are those <c>Tools/Blender/drones/build.py</c>
    /// checks (GAZE, SWING), change them together.
    /// </summary>
    public sealed class DroneFlight
    {
        /// <summary>The most the camera turns in its socket and the net's tube swings, degrees.</summary>
        public const float MaxGaze = 5f, MaxSwing = 9f;
        /// <summary>Its feet under the ball's middle, metres (Tools/Blender/drones/drone.py FEET).</summary>
        public const float Feet = 0.358f;

        /// <summary>Its feet stand so far from the middle, metres.</summary>
        const float LegSpread = 0.24f;
        const float Spring = 8f, Damping = 0.42f, SwingSpring = 7f, SwingDamping = 0.16f;
        /// <summary>It falls slower than a stone (its propellers still turn), bounces back with this share of its speed, climbs so fast.</summary>
        const float Gravity = 7f, Bounce = 0.24f, Climb = 1.5f;
        /// <summary>Seconds its propellers take to stand still and to speed up.</summary>
        const float RunDown = 1.4f, SpinUp = 0.7f;
        const float LongestStep = 1f / 60f;
        /// <summary>One of its legs is a stick a little too long: it stands so, degrees.</summary>
        static readonly Vector2 s_Lying = new(-1.6f, 2.4f);

        readonly float m_Seed;
        float m_PitchRate, m_RollRate, m_FallSpeed, m_Clock;
        Vector2 m_SwingRate, m_LastTilt;
        Vector3 m_LastVelocity;
        bool m_Landed;

        /// <summary>The body: degrees nose down, degrees leaning to its left, and where it is off its place, metres (down when it falls).</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public Vector3 Shift { get; private set; }
        /// <summary>How far it has fallen, metres.</summary>
        public float Fallen { get; private set; }
        /// <summary>0..1: how fast its propellers turn, of flying.</summary>
        public float Power { get; private set; } = 1f;
        /// <summary>The camera in its socket: degrees down and to the right.</summary>
        public Vector2 Gaze { get; private set; }
        /// <summary>The net's tube: degrees back (nose down over 0) and to the side.</summary>
        public Vector2 Swing { get; private set; }
        /// <summary>It hit the floor in this step, at this speed, m/s (0: it did not).</summary>
        public float Hit { get; private set; }

        readonly float[] m_Turned = new float[4];
        /// <summary>How far a propeller has turned, degrees: front left, front right, rear left, rear right.</summary>
        public float Turned(int rotor) => m_Turned[rotor];

        public DroneFlight(float seed = 0f) => m_Seed = seed;

        /// <summary><paramref name="drop"/>: how far down the floor is for its feet, metres.</summary>
        public void Tick(in DroneMotion m, float drop, float dt)
        {
            Hit = 0f;
            for (float left = Mathf.Min(dt, 0.25f); left > 0f; left -= LongestStep) Step(m, drop, Mathf.Min(left, LongestStep));
        }

        /// <summary>The net was thrown: the tube kicks back under it.</summary>
        public void Kick()
        {
            m_SwingRate.x += 120f;
            m_PitchRate -= 60f;
        }

        void Step(in DroneMotion m, float drop, float dt)
        {
            m_Clock += dt;
            float t = m_Clock + m_Seed;
            Power = Mathf.MoveTowards(Power, m.Off ? 0f : 1f, dt / (m.Off ? RunDown : SpinUp));
            Fall(m.Off, drop, dt);
            bool lies = Fallen >= drop - 1e-3f && drop > 0f;
            float air = 1f - Mathf.Clamp01(Fallen / Mathf.Max(drop, 0.01f));

            var push = (m.Velocity - m_LastVelocity) / dt;
            m_LastVelocity = m.Velocity;
            // speed tips it, setting off tips it more, and it sways back past level as it stops
            float pitch = Mathf.Clamp(m.Velocity.z * m.Tip / 5f + push.z * 0.9f, -m.Tip * 1.4f, m.Tip * 1.4f) - m.Start * 18f + m.Lean * 24f;
            float roll = Mathf.Clamp(-m.Velocity.x * m.Tip / 5f - push.x * 0.9f - m.TurnRate * 0.05f, -m.Tip * 1.4f, m.Tip * 1.4f);
            // the air: never quite level, never quite still
            pitch += (Mathf.Sin(t * 1.7f) + 0.6f * Mathf.Sin(t * 2.9f + 1f)) * 0.9f;
            roll += (Mathf.Sin(t * 1.3f + 2f) + 0.6f * Mathf.Sin(t * 3.3f)) * 0.9f;
            if (m.Off)
            {
                // one propeller gives up before the others: it falls on its side, the floor puts it back on its legs
                pitch = lies ? s_Lying.x : 9f * (1f - air) + pitch * air * Power;
                roll = lies ? s_Lying.y : 16f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(1f - air)) + roll * air * Power;
            }
            float stiff = lies ? 22f : Spring, damp = lies ? 0.3f : Damping;
            Pitch = Sprung(Pitch, ref m_PitchRate, pitch, stiff, damp, dt);
            Roll = Sprung(Roll, ref m_RollRate, roll, stiff, damp, dt);

            float bob = Mathf.Sin(t * 2.2f) * 0.035f + Mathf.Sin(t * 0.9f + 1f) * 0.02f;
            Shift = new Vector3(Mathf.Sin(t * 0.8f) * 0.03f * Power * air, (bob - m.Stomp * 0.06f + m.Start * 0.15f + m.Lift * 0.22f) * Power * air - Fallen, m.Push * 0.12f * air);

            // tipped over the floor its low side stands on it: that much higher is its middle
            float stands = Mathf.Sin(Mathf.Min(new Vector2(Pitch, Roll).magnitude, 60f) * Mathf.Deg2Rad) * LegSpread;
            if (m.Off || Fallen > 0f) Shift = new Vector3(Shift.x, Mathf.Max(Shift.y, stands - drop), Shift.z);
            Hang(push, dt, lies);
            Look(t, m, dt);
            for (int i = 0; i < 4; i++)
            {
                // the corner that is to rise works harder: nose down — the rear pair, leaning left — the right pair
                float ahead = i < 2 ? -1f : 1f, side = i % 2 == 0 ? -1f : 1f;
                float work = 1f + Mathf.Clamp((pitch - Pitch) * 0.012f * ahead + (roll - Roll) * 0.012f * side + m.Lift * 0.15f, -0.25f, 0.35f);
                float spin = (i == 0 || i == 3 ? 1f : -1f) * m.RotorSpeed * work * Power * (m.Off ? Power : 1f); // (neighbours turn opposite ways)
                m_Turned[i] = Mathf.Repeat(m_Turned[i] + spin * dt, 360f);
            }
        }

        void Fall(bool off, float drop, float dt)
        {
            if (!off)
            {
                m_FallSpeed = 0f;
                m_Landed = false;
                // the propellers first, then up
                if (Power > 0.5f) Fallen = Mathf.Max(0f, Fallen - Mathf.Max(0.12f, Mathf.Min(Climb, Fallen * 3f)) * dt);
                return;
            }
            if (m_Landed || drop <= 0f) return;
            m_FallSpeed += Gravity * (1f - 0.7f * Power * Power) * dt;
            Fallen += m_FallSpeed * dt;
            if (Fallen < drop) return;
            Fallen = drop;
            Hit = Mathf.Max(Hit, m_FallSpeed);
            m_FallSpeed *= -Bounce;
            if (m_FallSpeed > -0.25f)
            {
                m_FallSpeed = 0f;
                m_Landed = true;
            }
        }

        /// <summary>The tube on its hangers: left behind as the body sets off, tipped as it tips, and it takes a while to hang still.</summary>
        void Hang(Vector3 push, float dt, bool lies)
        {
            var tilt = new Vector2(Pitch, Roll);
            var turn = (tilt - m_LastTilt) / dt;
            m_LastTilt = tilt;
            // (degrees: the tube keeps to the plumb line, so it swings against the body's tilt)
            var to = lies ? Vector2.zero : new Vector2(-tilt.x * 0.5f + push.z * 0.8f, -tilt.y * 0.5f - push.x * 0.8f);
            m_SwingRate += ((to - Swing) * (SwingSpring * SwingSpring) - m_SwingRate * (2f * SwingDamping * SwingSpring) - turn * 1.5f) * dt;
            var at = Swing + m_SwingRate * dt;
            for (int a = 0; a < 2; a++)
                if (Mathf.Abs(at[a]) > MaxSwing)
                {
                    at[a] = Mathf.Clamp(at[a], -MaxSwing, MaxSwing);             // (the hangers' stops)
                    m_SwingRate[a] *= -0.3f;
                }
            Swing = at;
        }

        /// <summary>The camera: a glance somewhere every second or three, quick there, then still; on someone — straight.</summary>
        void Look(float t, in DroneMotion m, float dt)
        {
            const float every = 1.7f;
            float n = Mathf.Floor(t / every);
            var to = new Vector2(Noise(n * 1.3f + 0.7f), Noise(n * 2.1f + 5.3f)) * MaxGaze;
            if (Noise(n * 3.7f) < -0.2f) to = Gaze;                              // (it keeps looking where it did)
            if (m.Alert) to = Vector2.zero;
            if (m.Off) to = new Vector2(MaxGaze, 0f);                            // (it hangs its head)
            Gaze = Vector2.MoveTowards(Gaze, to, (m.Off ? 6f : m.Alert ? 90f : 45f) * dt);
            Gaze = Vector2.ClampMagnitude(Gaze, MaxGaze);
        }

        /// <summary>−1..1, the same for the same number.</summary>
        static float Noise(float x) => Mathf.Repeat(Mathf.Sin(x * 12.9898f) * 43758.547f, 1f) * 2f - 1f;

        static float Sprung(float at, ref float rate, float to, float stiff, float damping, float dt)
        {
            rate += ((to - at) * stiff * stiff - rate * 2f * damping * stiff) * dt;
            return at + rate * dt;
        }
    }
}
