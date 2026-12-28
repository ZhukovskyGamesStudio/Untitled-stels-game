using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the salesman lives (pure: a state stepped by time): a soda water machine on castors, tall, heavy and rigid, that rocks
    /// from one pair of them to the other as it sets off, brakes and hurries. Its horn mutters by itself and turns about, the
    /// arm keeps the tray in and lifts it now and then, the coin flap claps, the glass trembles. It has noticed someone: horn and
    /// tray snap to them. Its attack: it rears and draws the tray up, then leans in, shoves the tray out and barks, a jerk of the
    /// horn a word. Switched off the arm sinks, the horn drops and it all stands. The limits are those <c>check</c> in
    /// <c>Tools/Blender/salesmen/soda.py</c> tries on the model (YAW, NOD_DOWN, NOD_UP, AHEAD, UP, UP_FAR, LEVEL, FLAP, RATTLE), change them together.
    /// </summary>
    public sealed class VendorSway
    {
        /// <summary>The model's castors, metres: their radius, half the way between them across and along.</summary>
        public const float WheelRadius = 0.076f, HalfTrack = 0.25f, HalfBase = 0.20f;
        /// <summary>The most, degrees: the cabinet leans, the horn turns, nods down and up, the flap opens; the glass goes off its place, metres.</summary>
        public const float MaxLean = 6f, MaxYaw = 75f, MaxNodDown = 7f, MaxNodUp = 14f, MaxFlap = 38f, MaxRattle = 0.0008f;
        /// <summary>Where the wrist under the tray goes, metres before the robot's middle and over the floor; the farther out, the higher it stays (the arm would come up through the tray).</summary>
        public const float HandNear = 0.352f, HandFar = 0.565f, HandLow = 0.860f, HandLowFar = 0.980f, HandHigh = 1.120f;
        /// <summary>The arm's joints as modelled (x: ahead of the middle, y: over the floor).</summary>
        public static readonly Vector2 Shoulder = new(-0.090f, 1.130f), Elbow = new(0.010f, 0.835f), Wrist = new(0.352f, 1.005f);

        /// <summary>The wrist's places: held in, held ready, drawn up before the shove, shoved out, sunk.</summary>
        static readonly Vector2 Ready = new(0.440f, 1.030f), Drawn = new(0.365f, 1.080f), Shoved = new(0.555f, 1.085f), Sunk = new(0.385f, 0.885f);
        /// <summary>When the words of a shout come, seconds after it begins; and when it is over.</summary>
        static readonly float[] Words = { 0f, 0.17f, 0.33f, 0.56f, 0.70f };
        const float ShoutTime = 0.9f, RunDown = 1.1f, SpinUp = 0.8f, LongestStep = 1f / 60f;
        /// <summary>The cabinet's rocking: radians a second, how fast it dies; the glass's radius, metres.</summary>
        const float Rock = 6.2f, RockDamping = 0.14f, GlassRadius = 0.036f;

        readonly float m_Seed;
        float m_Power = 1f, m_LastSpeed, m_LastStart, m_LastStomp, m_Eager, m_Grip = 7f, m_Way, m_Buzz;
        float m_Pitch, m_PitchRate, m_Roll, m_RollRate, m_Bow, m_YawRate, m_NodRate, m_FlapRate, m_Shake;
        float m_LookFor, m_LookTo, m_LiftFor, m_SyllableIn, m_HumFor, m_Shout = -1f;
        int m_Rolls, m_Syllables;
        bool m_Started, m_Hums, m_Drawn;
        Vector2 m_Hand = Wrist, m_HandRate;

        public VendorSway(float seed)
        {
            m_Seed = seed;
            m_LookFor = 1f + 2f * Roll01();
            m_SyllableIn = 1f + 3f * Roll01();
            m_HumFor = 3f + 6f * Roll01();
            Bend();
        }

        /// <summary>The cabinet's lean, degrees (nose down; to its left), and how it moves off its place so that the castors it leans on stay on the floor.</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public Vector3 Shift { get; private set; }
        /// <summary>The horn: degrees to the right and down.</summary>
        public float Yaw { get; private set; }
        public float Nod { get; private set; }
        /// <summary>Degrees each joint is turned from how it was modelled, over its parent, the front going down; the tray's keeps it level.</summary>
        public float Upper { get; private set; }
        public float Lower { get; private set; }
        public float Tray { get; private set; }
        /// <summary>Where the wrist is (x: ahead of the middle, y: over the floor, the cabinet upright).</summary>
        public Vector2 Hand => m_Hand;
        /// <summary>The coin flap: degrees open.</summary>
        public float Flap { get; private set; }
        /// <summary>The glass off its place, metres, and its tilt, degrees (about x and z).</summary>
        public Vector3 GlassShift { get; private set; }
        public Vector2 GlassTilt { get; private set; }
        /// <summary>How far the castors of each side have rolled, degrees (kept within a turn).</summary>
        public float RolledLeft { get; private set; }
        public float RolledRight { get; private set; }
        /// <summary>0..1: how much of its power it has.</summary>
        public float Power => m_Power;
        /// <summary>Switched off and come to a stand: nothing changes until it is switched on.</summary>
        public bool Settled { get; private set; }

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            float speed = m.Velocity.z, turn = m.TurnRate * Mathf.Deg2Rad;
            RolledLeft = Mathf.Repeat(RolledLeft + (speed + turn * HalfTrack) / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            RolledRight = Mathf.Repeat(RolledRight + (speed - turn * HalfTrack) / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            float push = m_Started ? Mathf.Clamp((speed - m_LastSpeed) / dt, -8f, 8f) : 0f;
            // blows: it noticed someone, something heavy came down beside it
            if (m_Started && m.Start > m_LastStart + 0.25f) { m_PitchRate -= 17f; m_NodRate -= 120f; m_FlapRate += 420f; }
            if (m_Started && m.Stomp > m_LastStomp + 0.25f) { m_RollRate += 14f * m.Stomp; m_FlapRate += 300f * m.Stomp; }
            float swing = m.Attack == AttackKind.Pester ? m.Pose.Swing : 0f;
            if (swing > 0f && m_Drawn && m.Off <= 0f) m_Shout = 0f;
            if (swing != 0f) m_Drawn = swing < 0f;
            (m_LastSpeed, m_LastStart, m_LastStomp, m_Started) = (speed, m.Start, m.Stomp, true);

            if (Settled && m.Off >= 1f && Mathf.Abs(push) < 0.01f) return;
            for (float left = dt; left > 1e-6f; left -= LongestStep) Live(m, swing, push, Mathf.Min(left, LongestStep));
            Settled = m_Power <= 0f && Mathf.Abs(speed) < 0.01f && Still();
        }

        bool Still() => Mathf.Abs(m_PitchRate) + Mathf.Abs(m_RollRate) + Mathf.Abs(m_Pitch) + Mathf.Abs(m_Roll) < 0.05f && Mathf.Abs(m_YawRate) + Mathf.Abs(m_NodRate) < 0.3f
            && Mathf.Abs(m_FlapRate) < 1f && Flap < 0.1f && m_HandRate.magnitude < 0.002f && m_Bow == 0f && m_Shake <= 0f;

        void Live(in MachineMotion m, float swing, float push, float dt)
        {
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (m.Off > 0f ? RunDown : SpinUp));
            float back = Mathf.Max(-swing, 0f) * m_Power, through = Mathf.Max(swing, 0f) * m_Power;
            bool after = m.State is RobotState.Alerted or RobotState.Chase, attacks = swing != 0f || m_Shout >= 0f;
            m_Eager = Mathf.MoveTowards(m_Eager, after || attacks ? 1f : 0f, dt * (after || attacks ? 9f : 1.2f));

            Talk(after, dt);
            Sway(m, push, back, through, dt);
            TurnHorn(m.State, after || attacks, back, through, dt);
            HoldTray(back, through, Mathf.Abs(m.Velocity.z), dt);
            Clap(push, dt);
            Tremble(Mathf.Abs(m.Velocity.z), dt);
        }

        /// <summary>The horn's jerks: the words of a shout, or what it mutters to itself — a few syllables, then a silence, never twice the same.</summary>
        void Talk(bool after, float dt)
        {
            if (m_Shout >= 0f)
            {
                float was = m_Shout;
                m_Shout += dt;
                foreach (float word in Words)
                    if (word >= was && word < m_Shout)
                    {
                        m_NodRate -= 185f * m_Power;
                        m_FlapRate += 620f * m_Power;
                        m_PitchRate += 5f * m_Power;
                        m_Shake = m_Power;
                    }
                if (m_Shout >= ShoutTime || m_Power <= 0f) m_Shout = -1f;
                return;
            }
            m_SyllableIn -= dt * m_Power;
            if (m_SyllableIn > 0f) return;
            if (m_Syllables-- > 0)
            {
                m_NodRate -= (after ? 70f : 34f) * (0.6f + 0.8f * Roll01()) * m_Power;
                m_SyllableIn = 0.13f + 0.15f * Roll01();
                return;
            }
            m_Syllables = 2 + (int)(6f * Roll01());
            m_SyllableIn = after ? 0.25f + 0.5f * Roll01() : 1.8f + 4.5f * Roll01();
            if (Roll01() > 0.6f) m_FlapRate += 190f * m_Power;
        }

        void Sway(in MachineMotion m, float push, float back, float through, float dt)
        {
            float speed = m.Velocity.z, run = Mathf.Clamp01(Mathf.Abs(speed) / 4.2f);
            m_Way = Mathf.Repeat(m_Way + Mathf.Abs(speed) * dt, 1000f);
            // in a hurry it goes from side to side, nearly in time with its own rocking
            float weave = run * run * (0.85f * Mathf.Sin(m_Way * 1.7f + m_Seed) + 1.05f * Mathf.Sin(m_Way * 2.9f + 2f * m_Seed));
            float into = -Mathf.Clamp(speed * m.TurnRate * Mathf.Deg2Rad * 0.45f, -3.6f, 3.6f);
            m_Pitch = Swung(m_Pitch, ref m_PitchRate, -push * 0.42f + run * run * 0.4f * Mathf.Sin(m_Way * 2.3f), Rock, RockDamping, -MaxLean, MaxLean, dt);
            m_Roll = Swung(m_Roll, ref m_RollRate, into + weave, Rock * 0.93f, RockDamping, -MaxLean, MaxLean, dt);
            m_Bow = Mathf.MoveTowards(m_Bow, 3.4f * through - 1.8f * back, dt * 45f);
            var lean = Vector2.ClampMagnitude(new Vector2(m_Pitch + m_Bow, m_Roll), MaxLean);
            (Pitch, Roll) = (lean.x, lean.y);
            var edge = new Vector3(Roll > 0f ? -HalfTrack : HalfTrack, 0f, Pitch > 0f ? HalfBase : -HalfBase);
            Shift = edge - Quaternion.Euler(Pitch, 0f, Roll) * edge;
        }

        void TurnHorn(RobotState state, bool ahead, float back, float through, float dt)
        {
            m_LookFor -= dt * m_Power;
            if (m_LookFor <= 0f)
            {
                bool seeks = state is RobotState.Suspicious or RobotState.Investigate;
                m_LookTo = Roll01() < 0.3f ? 0f : (2f * Roll01() - 1f) * (seeks ? 65f : 42f);
                m_LookFor = seeks ? 0.7f + 1.3f * Roll01() : 1.6f + 4.2f * Roll01();
                if (Roll01() > 0.72f) m_LiftFor = 0.9f + 0.9f * Roll01();
            }
            float yaw = Yaw, nod = Nod;
            float stiff = ahead ? 17f : 5.5f;
            // (without power nothing holds it round: it stays where it is and hangs)
            Yaw = Swung(yaw, ref m_YawRate, Mathf.Lerp(yaw, ahead ? 0f : m_LookTo, m_Power), stiff, 0.62f, -MaxYaw, MaxYaw, dt);
            Nod = Swung(nod, ref m_NodRate, Mathf.Lerp(MaxNodDown * 0.9f, 2.5f * through - 9f * back, m_Power), Mathf.Lerp(8f, 15f, m_Power), 0.33f, -MaxNodUp, MaxNodDown, dt);
        }

        void HoldTray(float back, float through, float speed, float dt)
        {
            m_LiftFor = Mathf.Max(0f, m_LiftFor - dt);
            var to = Vector2.Lerp(Wrist + (m_LiftFor > 0f ? new Vector2(0.030f, 0.036f) : Vector2.zero), Ready, m_Eager);
            to.y += 0.007f * Mathf.Clamp01(speed / 3f) * Mathf.Sin(m_Way * 5.3f + m_Seed);
            to = Vector2.Lerp(Vector2.Lerp(to, Drawn, back), Shoved, through);
            to = Vector2.Lerp(Sunk, to, m_Power);
            m_Grip = Mathf.MoveTowards(m_Grip, Mathf.Lerp(3.6f, back + through > 0f ? 27f : Mathf.Lerp(6.5f, 13f, m_Eager), m_Power), dt * 160f);
            var rate = m_HandRate + ((to - m_Hand) * (m_Grip * m_Grip) - m_HandRate * (2f * 0.62f * m_Grip)) * dt;
            var hand = m_Hand + rate * dt;
            var kept = new Vector2(Mathf.Clamp(hand.x, HandNear, HandFar), hand.y);
            kept.y = Mathf.Clamp(hand.y, LowestAt(kept.x), HandHigh);
            if (kept.x != hand.x) rate.x = 0f;
            if (kept.y != hand.y) rate.y = 0f;
            (m_Hand, m_HandRate) = (kept, rate);
            Bend();
        }

        /// <summary>How low the wrist goes so far out.</summary>
        public static float LowestAt(float ahead) => Mathf.Lerp(HandLow, HandLowFar, (ahead - HandNear) / (HandFar - HandNear));

        /// <summary>The joints' turns that bring the wrist to its place, the elbow hanging; the tray turned back by as much, and by the cabinet's own lean.</summary>
        void Bend()
        {
            float upper = (Elbow - Shoulder).magnitude, fore = (Wrist - Elbow).magnitude;
            var d = m_Hand - Shoulder;
            float far = d.magnitude, along = (upper * upper - fore * fore + far * far) / (2f * far);
            var line = d / far;
            var elbow = Shoulder + line * along + new Vector2(line.y, -line.x) * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Upper = Down(elbow - Shoulder) - Down(Elbow - Shoulder);
            float lower = Down(m_Hand - elbow) - Down(Wrist - Elbow);
            Lower = lower - Upper;
            Tray = -lower - Pitch;
        }

        /// <summary>How far below the level a link points, degrees.</summary>
        static float Down(Vector2 d) => Mathf.Atan2(-d.y, d.x) * Mathf.Rad2Deg;

        void Clap(float push, float dt)
        {
            m_FlapRate += (-Flap * 225f - m_FlapRate * 3f - push * 110f) * dt;
            float at = Flap + m_FlapRate * dt;
            if (at > MaxFlap) m_FlapRate *= -0.3f;
            else if (at < 0f) m_FlapRate = m_FlapRate > -25f ? 0f : m_FlapRate * -0.3f; // (it claps shut)
            Flap = Mathf.Clamp(at, 0f, MaxFlap);
        }

        /// <summary>Its cooler hums by fits, and every blow and joint of the floor goes into the glass on its rinser.</summary>
        void Tremble(float speed, float dt)
        {
            m_HumFor -= dt * m_Power;
            if (m_HumFor <= 0f)
            {
                m_Hums = !m_Hums;
                m_HumFor = m_Hums ? 4f + 4f * Roll01() : 7f + 9f * Roll01();
            }
            float shaken = Mathf.Clamp01((m_Hums ? 0.3f : 0f) * m_Power + speed * 0.16f + (Mathf.Abs(m_PitchRate) + Mathf.Abs(m_RollRate)) / 45f - 0.02f);
            m_Shake = shaken > m_Shake ? shaken : Mathf.MoveTowards(m_Shake, shaken, dt * 1.8f);
            m_Buzz = Mathf.Repeat(m_Buzz + dt, 100f);
            GlassShift = new Vector3(Mathf.Sin(m_Buzz * 97f), 0f, Mathf.Sin(m_Buzz * 83f + 1f)) * (0.7f * MaxRattle * m_Shake);
            GlassTilt = new Vector2(Mathf.Sin(m_Buzz * 61f), Mathf.Sin(m_Buzz * 73f + 2f)) * (0.8f * m_Shake);
            GlassShift += Vector3.up * (GlassRadius * GlassTilt.magnitude * Mathf.Deg2Rad); // (it stands on its rim)
        }

        /// <summary>A thing on a spring: pulled to <paramref name="to"/>, stopped hard at its limits.</summary>
        static float Swung(float at, ref float rate, float to, float swing, float damping, float least, float most, float dt)
        {
            rate += ((to - at) * swing * swing - rate * 2f * damping * swing) * dt;
            at += rate * dt;
            if (at >= least && at <= most) return at;
            rate *= -0.25f;
            return Mathf.Clamp(at, least, most);
        }

        /// <summary>The next of its own numbers, 0..1: the same for the same seed.</summary>
        float Roll01() => Mathf.Repeat(Mathf.Sin(++m_Rolls * 12.9898f + m_Seed * 78.233f) * 437.585f, 1f);
    }
}
