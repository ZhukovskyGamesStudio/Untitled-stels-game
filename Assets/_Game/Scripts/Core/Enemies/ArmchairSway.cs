using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the thumper's armchair hangs on its eight legs (pure: a state stepped by time): a heavy load on springs. It sinks after
    /// every footfall, leans back as it sets off and sways past as it stops, leans out of a turn; at rest its springs settle a
    /// little and now and then it shifts its weight; feeling someone it lurches up. Before a blow it rears up on its hind legs and
    /// holds, then comes down forward with its whole mass, squashes its springs and rebounds. Switched off it sinks onto its frame,
    /// one side first. The limits are those <c>Tools/Blender/thumpers/armchair.py</c> checks (SWAY, REAR, SLAM, OFF), change them together.
    /// </summary>
    public sealed class ArmchairSway
    {
        /// <summary>The model's legs (armchair.py LEGS, HIP_X, HIP_Z, KNEE_Z), metres: how far out and how high hips, knees and feet are…</summary>
        const float HipOut = 0.420f, HipHigh = 0.306f, KneeHigh = 0.530f;
        /// <summary>…and along a side from its front: the hip forward, the knee out, the foot out, the foot forward.</summary>
        static readonly Vector4[] s_Legs = { new(0.405f, 0.685f, 0.665f, 0.630f), new(0.160f, 0.705f, 0.685f, 0.350f), new(-0.160f, 0.705f, 0.685f, -0.310f), new(-0.405f, 0.685f, 0.665f, -0.610f) };

        public const int LegCount = 8;

        /// <summary>The joints of leg <paramref name="k"/> at rest in the robot's axes: 0..3 on its right from front to back, 4..7 on its left.</summary>
        public static Vector3 Hip(int k) => new(Side(k) * HipOut, HipHigh, s_Legs[k % 4].x);
        public static Vector3 Knee(int k)
        {
            var leg = s_Legs[k % 4];
            return new Vector3(Side(k) * leg.y, KneeHigh, leg.x + (leg.w - leg.x) * (leg.y - HipOut) / (leg.z - HipOut));
        }
        public static Vector3 Foot(int k) => new(Side(k) * s_Legs[k % 4].z, 0f, s_Legs[k % 4].w);
        static float Side(int k) => k < 4 ? 1f : -1f;
        /// <summary>Which of the two groups it steps with: a side's legs go in pairs (hammers near each other never pass one another), crosswise to the other side.</summary>
        public static int Group(int k) => (k % 4 / 2 + k / 4) % 2;

        /// <summary>The most its springs give by themselves: metres down and up, degrees either way.</summary>
        public const float MaxSink = 0.045f, MaxRise = 0.035f, MaxLean = 4f;
        /// <summary>Reared up before the blow: degrees nose up, metres up and back.</summary>
        public const float RearLean = 14f, RearLift = 0.05f, RearBack = 0.08f;
        /// <summary>Slammed down: degrees nose down, metres down and forward.</summary>
        public const float SlamLean = 7f, SlamSink = 0.055f, SlamForward = 0.13f;
        /// <summary>Switched off: metres down, degrees to the side that gives first and nose down.</summary>
        public const float OffSink = 0.165f, OffLean = 4f, OffNod = 2f;

        /// <summary>Its springs: times a second it bounces and leans, and how soon that dies (1: at once).</summary>
        const float Bounce = 2.1f, BounceDamping = 0.30f, Rock = 1.35f, RockDamping = 0.27f;
        /// <summary>What sets it going, metres or degrees a second: a footfall, a stomp, feeling someone, the blow landing.</summary>
        const float Footfall = 0.055f, FootRock = 1.6f, StompKick = 0.38f, StartKick = 0.42f, StartRock = 30f, BlowKick = 0.55f, BlowRock = 38f;
        /// <summary>Degrees a second of rocking for each m/s it gains; degrees out of a turn for each m/s² across.</summary>
        const float SpeedRock = 18f, TurnLean = 0.55f;
        /// <summary>As TelegraphRules.Pose draws the legs in for a blow.</summary>
        const float DrawIn = 0.6f;
        const float SinkTime = 2.3f, RiseTime = 0.9f, LongestStep = 1f / 60f;
        /// <summary>How fast it follows a blow's pose and lets go of one that was dropped, shares a second.</summary>
        const float FollowRate = 25f, DropRate = 4f;

        readonly float m_Seed, m_Side;
        Vector3 m_Speed;
        float m_Y, m_YRate, m_Nod, m_NodRate, m_Roll, m_RollRate, m_TurnRate;
        float m_Clock, m_Sag, m_LastOff, m_LastStart, m_LastStomp, m_Swing, m_NextShift, m_ShiftNod, m_ShiftRoll;
        int m_Shifts;
        bool m_Started, m_Off;

        public ArmchairSway(float seed)
        {
            m_Seed = seed;
            m_Side = Mathf.Repeat(seed * 7.31f, 1f) < 0.5f ? -1f : 1f;
            m_NextShift = 2f + 4f * Chance(0);
        }

        /// <summary>The whole model off its rest: metres in its own axes, degrees nose down (over 0) and leaning to its left (over 0).</summary>
        public Vector3 Shift { get; private set; }
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        /// <summary>0..<see cref="DrawIn"/>: its feet are drawn in under it as it rears up (<see cref="AttackPose.Tuck"/>).</summary>
        public float Tuck { get; private set; }
        /// <summary>Metres it has sunk switched off.</summary>
        public float Fallen { get; private set; }
        /// <summary>Switched off, down and still: nothing moves until it is switched on.</summary>
        public bool Still { get; private set; }

        /// <summary>A foot came down at this place beside it (its own axes, metres from its middle): that corner gives.</summary>
        public void Land(Vector3 foot)
        {
            if (Still) return;
            float live = 1f - m_Sag;
            m_YRate -= Footfall * live;
            m_NodRate += FootRock * Mathf.Clamp(foot.z / 0.5f, -1f, 1f) * live;
            m_RollRate -= FootRock * Mathf.Sign(foot.x) * live;
        }

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            // it knows only how far it is switched off: on its way there or there — off; on its way back — on
            if (m.Off >= 1f || m.Off > m_LastOff) m_Off = true;
            else if (m.Off <= 0f || m.Off < m_LastOff) m_Off = false;
            m_LastOff = m.Off;
            if (m_Off && Still) return;
            Still = false;

            // knocks: what began since the last frame
            float live = 1f - m_Sag;
            var gained = m_Started ? Vector3.ClampMagnitude(m.Velocity - m_Speed, 3f) : Vector3.zero;
            m_Speed = m.Velocity;
            m_Started = true;
            m_NodRate -= gained.z * SpeedRock * live;
            m_RollRate += gained.x * SpeedRock * live;
            if (m.Start > m_LastStart)
            {
                m_YRate += StartKick * live;
                m_NodRate -= StartRock * live;
            }
            if (m.Stomp > m_LastStomp) m_YRate -= StompKick * live;
            // (switched off in the middle of a blow, the pose is gone at once: a mass like this is not)
            float swing = Mathf.MoveTowards(m_Swing, m.Pose.Swing, dt * (m.Pose.Swing == 0f ? DropRate : FollowRate));
            if (swing > 0.75f && m_Swing <= 0.75f)
            {
                m_YRate -= BlowKick * live;
                m_NodRate += BlowRock * live;
            }
            (m_LastStart, m_LastStomp, m_Swing) = (m.Start, m.Stomp, swing);

            for (float left = dt; left > 0f; left -= LongestStep) Live(m, Mathf.Min(left, LongestStep));
            Show(swing);
        }

        void Live(in MachineMotion m, float dt)
        {
            float before = m_Sag;
            m_Sag = Mathf.MoveTowards(m_Sag, m_Off ? 1f : 0f, dt / (m_Off ? SinkTime : RiseTime));
            float live = 1f - m_Sag;
            m_Clock += dt * live;
            // a side reaches its stop: a last jolt goes through it
            if (m_Off && (before < FirstDown && m_Sag >= FirstDown || before < 1f && m_Sag >= 1f)) m_YRate -= 0.05f;

            // at rest: the springs settle, now and then the weight goes over to other legs
            float going = Mathf.Clamp01(m.Velocity.magnitude / 0.4f + Mathf.Abs(m.TurnRate) / 40f), rest = (1f - going) * live;
            if (m_Clock >= m_NextShift)
            {
                m_Shifts++;
                m_NextShift = m_Clock + 4f + 9f * Chance(m_Shifts * 3);
                bool back = m_Shifts % 3 == 0;                          // (every third time: straight again)
                m_ShiftRoll = back ? 0f : (Chance(m_Shifts * 3 + 1) - 0.5f) * 3.4f;
                m_ShiftNod = back ? 0f : (Chance(m_Shifts * 3 + 2) - 0.5f) * 2f;
                m_YRate -= 0.05f * rest;
            }
            float t = m_Clock + m_Seed;
            float breath = 0.0016f * Mathf.Sin(t * 1.27f) + 0.0011f * Mathf.Sin(t * 0.83f + 1f);
            float alert = m.State is RobotState.Alerted or RobotState.Chase ? 0.012f : 0f;

            float across = m.Velocity.z * m.TurnRate * Mathf.Deg2Rad;
            float rock = (m.TurnRate - m_TurnRate) * (1f - Mathf.Exp(-5f * dt)); // (a turn begun or ended drags the load after it)
            m_TurnRate += rock;
            float y = (breath * rest + alert) * live;
            float nod = (m_ShiftNod * rest + Mathf.Clamp(m.Velocity.z, -2f, 3f) * 0.5f) * live;
            float roll = (m_ShiftRoll * rest + Mathf.Clamp(across * TurnLean, -3f, 3f)) * live;
            m_RollRate += Mathf.Clamp(rock, -20f, 20f) * 0.35f * live;

            Spring(ref m_Y, ref m_YRate, y, Bounce, BounceDamping + 0.5f * m_Sag, dt);
            Spring(ref m_Nod, ref m_NodRate, nod, Rock, RockDamping + 0.5f * m_Sag, dt);
            Spring(ref m_Roll, ref m_RollRate, roll, Rock, RockDamping + 0.5f * m_Sag, dt);
            Within(ref m_Y, ref m_YRate, -MaxSink, MaxRise);
            Within(ref m_Nod, ref m_NodRate, -MaxLean, MaxLean);
            Within(ref m_Roll, ref m_RollRate, -MaxLean, MaxLean);

            if (m_Sag < 1f || Mathf.Abs(m_Y) + Mathf.Abs(m_YRate) > 2e-4f || Mathf.Abs(m_Nod) + Mathf.Abs(m_NodRate) + Mathf.Abs(m_Roll) + Mathf.Abs(m_RollRate) > 0.02f) return;
            m_Y = m_YRate = m_Nod = m_NodRate = m_Roll = m_RollRate = 0f;
            Still = true;
        }

        /// <summary>The share of the way down at which the side that gives first is down; the other starts at <see cref="SecondGives"/>.</summary>
        const float FirstDown = 0.62f, SecondGives = 0.36f;

        void Show(float swing)
        {
            // the first side, then the other, each slowly and faster and faster
            float first = Mathf.Clamp01(m_Sag / FirstDown), second = Mathf.Clamp01((m_Sag - SecondGives) / (1f - SecondGives));
            first *= first;
            second *= second;
            Fallen = OffSink * (first + second) * 0.5f;
            float live = 1f - m_Sag, back = Mathf.Max(-swing, 0f) * live, through = Mathf.Max(swing, 0f) * live;
            Tuck = DrawIn * back;
            // (nearly at a stop the legs' springs have no more to give)
            float give = 1f - 0.55f * second;
            // (reared up it is held: its load rocks half as far)
            Pitch = m_Nod * give * (1f - 0.5f * back) + OffNod * second - RearLean * back + SlamLean * through;
            Roll = m_Side * OffLean * (first - 0.7f * second) + m_Roll * (1f - first);
            Shift = new Vector3(-0.004f * m_Roll * (1f - first), m_Y * give - Fallen + RearLift * back - SlamSink * through, -RearBack * back + SlamForward * through);
        }

        /// <summary>A damped spring's step.</summary>
        static void Spring(ref float at, ref float rate, float to, float times, float damping, float dt)
        {
            float w = times * 2f * Mathf.PI;
            rate += ((to - at) * w * w - 2f * damping * w * rate) * dt;
            at += rate * dt;
        }

        /// <summary>Its stops are soft: what runs into one loses most of its speed there.</summary>
        static void Within(ref float at, ref float rate, float low, float high)
        {
            if (at >= low && at <= high) return;
            at = Mathf.Clamp(at, low, high);
            rate *= -0.2f;
        }

        /// <summary>0..1, always the same for the same <paramref name="n"/> and seed.</summary>
        float Chance(int n) => Mathf.Repeat(Mathf.Sin((n + 1) * 12.9898f + m_Seed * 4.137f) * 4375.85f, 1f);
    }
}
