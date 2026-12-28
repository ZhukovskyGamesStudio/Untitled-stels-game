using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the repairman lives (pure: a state stepped by time): a busy little craftsman, a toolbox on four quick legs. Its lamp
    /// is a bird's head: it whips from one thing to the next and holds still between, looks ahead, stretches, bends to the
    /// floor, glances over its shoulder and into its own box. The lid hangs loose and flaps with the steps, the arm with the
    /// drill twitches and gives a short whirr. It has noticed someone: it jerks back, the lamp shoots up, the lid claps shut and
    /// open. Up a wall (<see cref="Climb"/>) it bends the lamp to its work, stretches the arm out and drills by fits. Switched off
    /// the lamp comes back over the box and droops past its side, the legs give, the lid falls shut. The lamp, the arm and the
    /// lid only take the ways between their poses that <c>check</c> in <c>Tools/Blender/repairmen/toolbox.py</c> tries on the
    /// model (LAMP, ARM, ARM_OUT, ARM_DOWN, LID_SHUT, LID_FLAP, SINK, SPREAD): change them together.
    /// </summary>
    public sealed class ToolboxLife
    {
        /// <summary>
        /// A pose of the lamp: how far its foot is turned (degrees to its left), how far out and up from the foot its head is
        /// (metres), where the shade looks (degrees to its left and down, over the body).
        /// </summary>
        public readonly struct Look
        {
            public readonly float Turn, Out, Up, Left, Down;

            public Look(float turn, float @out, float up, float left, float down) => (Turn, Out, Up, Left, Down) = (turn, @out, up, left, down);

            public static Look Lerp(in Look a, in Look b, float t) => new(Mathf.Lerp(a.Turn, b.Turn, t), Mathf.Lerp(a.Out, b.Out, t), Mathf.Lerp(a.Up, b.Up, t),
                Mathf.Lerp(a.Left, b.Left, t), Mathf.Lerp(a.Down, b.Down, t));
        }

        // ---- the model's joints (toolbox.py), in the robot's axes: x to its right, y up, z forward
        public static readonly Vector3 LampFoot = new(0.228f, 0.602f, 0.005f), LampElbow = new(0.320f, 1.125f, -0.0335f), LampHead = new(0f, 1.148f, 0.100f);
        public static readonly Vector3 Shoulder = new(-0.236f, 0.585f, 0.005f), Elbow = new(-0.244f, 0.805f, -0.165f), Wrist = new(-0.244f, 0.905f, 0.075f);
        /// <summary>A leg's joints: 0 right front, 1 left front, 2 right back, 3 left back; 0 and 3 step together.</summary>
        public static Vector3 Hip(int leg) => Corner(leg, 0.250f, 0.480f, 0.100f);
        public static Vector3 Knee(int leg) => Corner(leg, 0.400f, 0.600f, 0.295f);
        public static Vector3 Foot(int leg) => Corner(leg, 0.365f, 0f, 0.265f);
        public static int Group(int leg) => leg is 0 or 3 ? 0 : 1;
        static Vector3 Corner(int leg, float x, float y, float z) => new(leg % 2 == 0 ? x : -x, y, leg < 2 ? z : -z);
        public static readonly float Thigh = Vector3.Distance(Hip(0), Knee(0)), Shin = Vector3.Distance(Knee(0), Foot(0));

        // ---- the poses
        public static readonly Look Rest = new(0f, 0.247f, 0.546f, 0f, 28f), Ahead = new(-14f, 0.330f, 0.500f, 0f, 14f), Stretch = new(-45f, 0.448f, 0.378f, -4f, 16f),
            Low = new(-53f, 0.511f, 0.150f, -6f, 52f), Back = new(62f, 0.190f, 0.560f, 140f, 20f), Right = new(-88f, 0.175f, 0.520f, -70f, 12f), Left = new(4f, 0.366f, 0.518f, 60f, 14f),
            Tools = new(-6f, 0.250f, 0.440f, 0f, 66f), High = new(-22f, 0.240f, 0.625f, 0f, -4f), Drooped = new(-62f, 0.560f, -0.170f, -10f, 62f);
        /// <summary>The arm: its wrist ahead of the shoulder and over it, metres; how far down the drill points, degrees.</summary>
        public static readonly Vector3 ArmRest = new(0.070f, 0.320f, 9f), ArmFidget = new(0.150f, 0.290f, 17f), ArmCocked = new(0.050f, 0.335f, -4f),
            ArmStart = new(0.020f, 0.365f, -16f), ArmWork = new(0.415f, -0.265f, 80f), ArmSunk = new(0.190f, 0.250f, 20f);
        /// <summary>The ways it takes to its work and down are bent by these (a Bezier's inner points): the drill keeps off its own arm and the box.</summary>
        static readonly Vector3 OutFirst = new(0.260f, 0.330f, 0f), OutThen = new(0.560f, 0.100f, 30f), DownBy = new(0.210f, 0.330f, 5f);
        /// <summary>The lid, degrees from open: shut, and the most it flaps about; how far the body comes down switched off and its feet slide out, metres.</summary>
        public const float LidShut = 96f, LidFlap = 14f, MaxSink = 0.18f, Spread = 0.15f;
        /// <summary>The body: the most it leans of itself and with the stairs, degrees; the point it leans about, over the floor.</summary>
        public const float MaxLean = 5f, MaxSlope = 32f, LeanAt = 0.480f;
        /// <summary>How near a foot may come to its hip and how far it may be, metres: past these the body rises or comes down.</summary>
        public const float Nearest = 0.37f, Farthest = 0.86f;

        static readonly Look[] Rounds = { Rest, Ahead, Low, Right, Left, Tools, Back, Stretch }, Seeks = { Stretch, Low, Left, Right, Ahead, Low }, Flees = { Ahead, High, Back, Ahead };

        const float RunDown = 0.9f, SpinUp = 0.7f, LongestStep = 1f / 60f;
        /// <summary>The bit, degrees a second: at its work, in a whirr.</summary>
        const float Drills = 2200f, Whirrs = 1300f;

        readonly float m_Seed;
        readonly Vector3[] m_Feet = { Foot(0), Foot(1), Foot(2), Foot(3) };
        float m_Power = 1f, m_LastSpeed, m_LastStart, m_LastStomp;
        bool m_Started, m_Startled, m_Clap;
        int m_Rolls, m_Seen;
        Look m_From = Rest, m_To = Rest;
        Vector3 m_ArmFrom = ArmRest, m_ArmTo = ArmRest;
        float m_LookT = 1f, m_LookTime = 0.3f, m_HoldFor, m_ArmT = 1f, m_ArmTime = 0.2f, m_ArmFor, m_WhirrFor, m_PressFor, m_BitRate;
        float m_Down, m_DownRate, m_Work, m_WorkRate, m_LidRate, m_LidMost = LidFlap;
        float m_Pitch, m_PitchRate, m_Roll, m_RollRate, m_Back, m_BackRate, m_Bob, m_BobRate, m_Slope, m_Rise;

        public ToolboxLife(float seed)
        {
            m_Seed = seed;
            m_HoldFor = 0.4f + Roll01();
            m_ArmFor = 1f + 2f * Roll01();
            Pose();
        }

        /// <summary>0..1: up a wall at its work (set by the body before each step).</summary>
        public float Climb { get; set; }

        /// <summary>The body's lean, degrees (nose down; to its left), and how it goes off its place.</summary>
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        public Vector3 Shift { get; private set; }
        /// <summary>Metres it has come down, switched off.</summary>
        public float Sink { get; private set; }
        /// <summary>Metres its feet stand out from their places, so that the legs can fold.</summary>
        public float Splay => m_Power <= 0.5f ? Spread : 0f;
        /// <summary>Where the lamp is, and the degrees its two links are turned from how they were modelled, each over the one before, towards its head.</summary>
        public Look Lamp { get; private set; }
        public float LampLower { get; private set; }
        public float LampUpper { get; private set; }
        /// <summary>Where the arm is, and the degrees its joints are turned from how they were modelled, each over the one before, forward and down.</summary>
        public Vector3 Arm { get; private set; }
        public float ArmUpper { get; private set; }
        public float ArmLower { get; private set; }
        public float Driver { get; private set; }
        /// <summary>The bit about its line, degrees; the lid, degrees from open.</summary>
        public float Bit { get; private set; }
        public float Lid { get; private set; }
        public float Power => m_Power;
        /// <summary>Switched off and come to rest: nothing changes until it is switched on.</summary>
        public bool Settled { get; private set; }

        /// <summary>Where a foot stands or is about to, in the robot's own axes: the body leans and rises after its feet, on the stairs above all.</summary>
        public void Stands(int leg, Vector3 foot) => m_Feet[leg] = foot;

        /// <summary>A foot has come down: the box jogs, the lid jumps.</summary>
        public void Landed(int leg)
        {
            if (m_Power <= 0f) return;
            m_BobRate -= 0.12f;
            m_RollRate += Group(leg) == 0 ? 5f : -5f;
            m_LidRate += 45f + 50f * Roll01();
        }

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            float push = m_Started ? Mathf.Clamp((m.Velocity.z - m_LastSpeed) / dt, -8f, 8f) : 0f;
            if (m_Started && m.Start > m_LastStart + 0.25f && m.Off <= 0f)
            {
                m_Startled = true;
                m_PitchRate -= 95f;
                m_BackRate -= 1.6f;
            }
            if (m_Started && m.Stomp > m_LastStomp + 0.25f && m.Off < 1f)
            {
                m_BobRate -= 0.2f * m.Stomp;
                m_RollRate += 20f * m.Stomp;
                m_LidRate += 160f * m.Stomp;
            }
            (m_LastSpeed, m_LastStart, m_LastStomp, m_Started) = (m.Velocity.z, m.Start, m.Stomp, true);
            if (Settled && m.Off >= 1f) return;
            for (float left = dt; left > 1e-6f; left -= LongestStep) Live(m, push, Mathf.Min(left, LongestStep));
            Settled = m_Power <= 0f && m_Down >= 0.9999f && Lid >= LidShut - 0.01f && m_BitRate <= 0f
                && Mathf.Abs(m_DownRate) < 0.01f && Mathf.Abs(m_LidRate) < 1f
                && Mathf.Abs(m_Pitch) + Mathf.Abs(m_Roll) + Mathf.Abs(m_PitchRate) + Mathf.Abs(m_RollRate) < 0.05f && Mathf.Abs(m_BobRate) + Mathf.Abs(m_BackRate) < 0.001f;
        }

        void Live(in MachineMotion m, float push, float dt)
        {
            bool off = m.Off > 0f;
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (off ? RunDown : SpinUp));
            if (off) (m_Startled, m_Clap) = (false, false);
            TurnLamp(m.State, off, dt);
            MoveArm(off, dt);
            // the lamp is over the box and the arm in: only then do they fall
            bool folded = m_LookT >= 1f && m_To.Equals(Rest) && m_ArmT >= 1f && m_ArmTo == ArmRest && m_Work <= 0f;
            m_Down = Swung(m_Down, ref m_DownRate, off && folded ? 1f : 0f, off ? 5f : 6f, off ? 0.55f : 1f, 0f, 1f, dt);
            SwingLid(off, dt);
            SpinBit(off, dt);
            Carry(push, dt);
            Pose();
        }

        /// <summary>Quick moves with holds between; one is always finished before the next begins, but for a fright.</summary>
        void TurnLamp(RobotState state, bool off, float dt)
        {
            if (m_LookT < 1f) m_LookT = Mathf.Min(1f, m_LookT + dt / m_LookTime);
            else m_HoldFor -= dt;
            // (the lid out of its place, the arm out at its work, the lamp drooped: it waits for them)
            if (Lid > LidFlap + 0.01f || m_Clap || m_Work > 0f || m_Down > 0f) return;
            if (m_Startled)
            {
                m_Startled = false;
                m_Clap = true;
                LookAt(High, 0.17f, 1.1f);
                ArmTo(ArmStart, 0.12f, 0.9f);
                return;
            }
            if (m_LookT < 1f) return;
            if (off)
            {
                if (!m_To.Equals(Rest)) LookAt(Rest, 0.55f, 0.4f);
                return;
            }
            if (Climb > 0.3f)
            {
                if (!m_To.Equals(Low)) LookAt(Low, 0.4f, 0.5f);
                return;
            }
            if (m_HoldFor > 0f) return;
            bool flees = state is RobotState.Alerted or RobotState.Chase, seeks = state is RobotState.Suspicious or RobotState.Investigate;
            var among = flees ? Flees : seeks ? Seeks : Rounds;
            m_Seen += 1 + (int)(Roll01() * (among.Length - 1));
            var next = among[m_Seen % among.Length];
            // (straight from the floor to over its shoulder the shade would go through the drill)
            if (m_To.Equals(Low) && next.Equals(Back) || m_To.Equals(Back) && next.Equals(Low)) next = Rest;
            float way = Mathf.Max(Mathf.Abs(next.Turn - m_To.Turn), Mathf.Abs(next.Left - m_To.Left));
            float hold = flees ? 0.25f + 0.6f * Roll01() : seeks ? 0.35f + 0.9f * Roll01() : 0.6f + 2.6f * Roll01() * Roll01();
            LookAt(next, (flees ? 0.16f : 0.22f) + way * 0.0016f, hold);
        }

        void LookAt(in Look to, float time, float hold)
        {
            m_From = Look.Lerp(m_From, m_To, Ease(m_LookT));
            (m_To, m_LookT, m_LookTime, m_HoldFor) = (to, 0f, time, hold);
        }

        void ArmTo(Vector3 to, float time, float hold)
        {
            m_ArmFrom = Vector3.Lerp(m_ArmFrom, m_ArmTo, Ease(m_ArmT));
            (m_ArmTo, m_ArmT, m_ArmTime, m_ArmFor) = (to, 0f, time, hold);
        }

        void MoveArm(bool off, float dt)
        {
            if (m_ArmT < 1f) m_ArmT = Mathf.Min(1f, m_ArmT + dt / m_ArmTime);
            else m_ArmFor -= dt;
            bool atRest = m_ArmT >= 1f && m_ArmTo == ArmRest;
            bool works = !off && !m_Startled && Climb > 0.6f && atRest && m_LookT >= 1f && m_To.Equals(Low);
            m_Work = Swung(m_Work, ref m_WorkRate, works ? 1f : 0f, works ? 7f : 11f, 1f, 0f, 1f, dt);
            if (m_Work < 1e-3f && !works) (m_Work, m_WorkRate) = (0f, 0f);
            if (m_Work > 0f || m_Down > 0f || m_ArmT < 1f) return;
            if (off || Climb > 0.3f)
            {
                if (!atRest) ArmTo(ArmRest, 0.25f, 1f);
                return;
            }
            if (m_ArmFor > 0f) return;
            if (!atRest) ArmTo(ArmRest, 0.18f, 1.2f + 4f * Roll01());
            else
            {
                bool cocks = Roll01() > 0.5f;
                ArmTo(cocks ? ArmCocked : ArmFidget, 0.13f, 0.12f + 0.5f * Roll01());
                if (Roll01() > 0.45f) m_WhirrFor = 0.18f + 0.3f * Roll01();
            }
        }

        void SwingLid(bool off, float dt)
        {
            // the lamp is up and out of its way: it claps
            bool shuts = m_Clap && m_LookT >= 1f;
            float most = off ? Mathf.Max(LidFlap, LidShut * m_Down) : m_Clap ? LidShut : Mathf.Max(LidFlap, LidShut * m_Down);
            m_LidMost = Mathf.MoveTowards(m_LidMost, most, 700f * dt);
            float lid = Lid;
            Lid = off && m_Down > 0f ? Swung(lid, ref m_LidRate, LidShut + 20f, 6f, 0.2f, 0f, m_LidMost, dt)
                : Swung(lid, ref m_LidRate, shuts ? LidShut + 30f : 0f, shuts ? 17f : 15f, 0.16f, 0f, m_LidMost, dt);
            if (off && m_Down >= 1f && Lid > LidShut - 0.5f && Mathf.Abs(m_LidRate) < 12f) (Lid, m_LidRate) = (LidShut, 0f);
            if (shuts && Lid >= LidShut - 2f) m_Clap = false;
        }

        void SpinBit(bool off, float dt)
        {
            m_WhirrFor = Mathf.Max(0f, m_WhirrFor - dt);
            m_PressFor -= dt;
            if (m_PressFor < -0.25f) m_PressFor = 0.5f + 0.7f * Roll01(); // (it presses, lets go, presses again)
            float to = off ? 0f : m_Work > 0.9f ? m_PressFor > 0f ? Drills : 0.25f * Drills : m_WhirrFor > 0f ? Whirrs : 0f;
            m_BitRate = Mathf.MoveTowards(m_BitRate, to, dt * (to > m_BitRate ? 16000f : 5000f));
            Bit = Mathf.Repeat(Bit + m_BitRate * dt, 360f);
        }

        /// <summary>The box on its legs: it jogs, leans as it sets off and stops, tips with the stairs and keeps every foot in reach.</summary>
        void Carry(float push, float dt)
        {
            m_Pitch = Swung(m_Pitch, ref m_PitchRate, -push * 0.3f, 13f, 0.4f, -MaxLean, MaxLean, dt);
            m_Roll = Swung(m_Roll, ref m_RollRate, 0f, 15f, 0.35f, -2f, 2f, dt);
            m_Back = Swung(m_Back, ref m_BackRate, 0f, 11f, 0.6f, -0.04f, 0.02f, dt);
            m_Bob = Swung(m_Bob, ref m_BobRate, 0f, 24f, 0.35f, -0.008f, 0.008f, dt);

            bool stands = Climb <= 0f;
            float rise = (m_Feet[0].y + m_Feet[1].y - m_Feet[2].y - m_Feet[3].y) * 0.5f, run = (m_Feet[0].z + m_Feet[1].z - m_Feet[2].z - m_Feet[3].z) * 0.5f;
            float slope = stands && run > 0.1f && Mathf.Abs(rise) > 0.08f ? -Mathf.Atan2(rise, run) * Mathf.Rad2Deg : 0f;
            m_Slope = Mathf.Lerp(m_Slope, Mathf.Clamp(slope, -MaxSlope, MaxSlope), 1f - Mathf.Exp(-8f * dt));
            if (slope == 0f && Mathf.Abs(m_Slope) < 0.01f) m_Slope = 0f;
            (Pitch, Roll) = (m_Pitch + m_Slope, m_Roll);

            var lean = Quaternion.Euler(Pitch, 0f, Roll);
            var about = new Vector3(0f, LeanAt, 0f);
            var off = about - lean * about + new Vector3(0f, 0f, m_Back);
            float wants = m_Bob - MaxSink * m_Down, least = -9f, most = 9f;
            if (stands)
                for (int i = 0; i < 4; i++)
                {
                    var hip = off + lean * Hip(i);
                    float dx = hip.x - m_Feet[i].x, dz = hip.z - m_Feet[i].z, away = dx * dx + dz * dz, up = m_Feet[i].y - hip.y;
                    least = Mathf.Max(least, up + Mathf.Sqrt(Mathf.Max(0f, Nearest * Nearest - away)));
                    most = Mathf.Min(most, up + Mathf.Sqrt(Mathf.Max(0f, Farthest * Farthest - away)));
                }
            float to = Mathf.Max(Mathf.Min(wants, most), least);
            m_Rise = Mathf.Lerp(m_Rise, to, 1f - Mathf.Exp(-(to > m_Rise ? 40f : 12f) * dt));
            // (nor may a leg fold past its end: there it is held up at once)
            m_Rise = Mathf.Max(m_Rise, Mathf.Min(least - 0.02f, m_Rise + 3f * dt));
            Sink = Mathf.Max(0f, -m_Rise) * m_Down;
            Shift = off + new Vector3(0f, m_Rise, 0f);
        }

        void Pose()
        {
            Lamp = Look.Lerp(Look.Lerp(m_From, m_To, Ease(m_LookT)), Drooped, m_Down);
            var way = new Vector2(LampHead.x - LampFoot.x, LampHead.z - LampFoot.z).normalized;
            Vector2 Flat(Vector3 a, Vector3 b) => new((b.x - a.x) * way.x + (b.z - a.z) * way.y, b.y - a.y);
            Bend(Lamp.Out, Lamp.Up, Flat(LampFoot, LampElbow), Flat(LampElbow, LampHead), out float lower, out float upper);
            (LampLower, LampUpper) = (lower, upper - lower);

            var arm = Vector3.Lerp(m_ArmFrom, m_ArmTo, Ease(m_ArmT));
            float w = m_Work, d = m_Down; // (either only from its rest)
            if (w > 0f) arm = Vector3.Lerp(Curve(arm, OutFirst, OutThen, w), Curve(OutFirst, OutThen, ArmWork, w), w);
            Arm = d > 0f ? Curve(arm, DownBy, ArmSunk, d) : arm;
            Vector2 Along(Vector3 a, Vector3 b) => new(b.z - a.z, b.y - a.y);
            Bend(Arm.x, Arm.y, Along(Shoulder, Elbow), Along(Elbow, Wrist), out float first, out float second);
            (ArmUpper, ArmLower, Driver) = (first, second - first, Arm.z - ArmRest.z - second);
        }

        /// <summary>
        /// The two links of an arm (as modelled: x out, y up) whose end is to be so far out and up, the elbow over and behind:
        /// degrees each is turned from how it was modelled, outwards and down (toolbox.py's two_bones).
        /// </summary>
        static void Bend(float @out, float up, Vector2 a, Vector2 b, out float first, out float second)
        {
            float la = a.magnitude, lb = b.magnitude, d = Mathf.Clamp(Mathf.Sqrt(@out * @out + up * up), Mathf.Abs(la - lb) + 0.01f, la + lb - 0.005f);
            float way = Mathf.Atan2(@out, up), at = way - Mathf.Acos((la * la + d * d - lb * lb) / (2f * la * d));
            var end = new Vector2(Mathf.Sin(way), Mathf.Cos(way)) * d - new Vector2(Mathf.Sin(at), Mathf.Cos(at)) * la;
            first = (at - Mathf.Atan2(a.x, a.y)) * Mathf.Rad2Deg;
            second = (Mathf.Atan2(end.x, end.y) - Mathf.Atan2(b.x, b.y)) * Mathf.Rad2Deg;
        }

        static Vector3 Curve(Vector3 a, Vector3 b, Vector3 c, float t) => Vector3.Lerp(Vector3.Lerp(a, b, t), Vector3.Lerp(b, c, t), t);

        static float Ease(float t) => t * t * (3f - 2f * t);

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
