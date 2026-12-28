using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the exterminator lives (pure: a state stepped by time). It is a gas stove on four odd wheels, and everything it does
    /// comes of its pressure: the gauges' needles stand at it and tremble, the burners' caps hop by it, the gas mask over the
    /// hob breathes and throws short looks about. Getting ready to gas somebody the pressure climbs into the red, all four caps
    /// dance, the hoses rear up and the mask tips back; then the oven's door is blown open, the whole stove is thrown back and
    /// rocks on its wheels, and a little after the door slams shut. Switched off the pressure leaks away and it all settles.
    /// The limits are those <c>Tools/Blender/exterminators/stove.py</c> checks (TURN, NOD, TIP, OPEN, REACH, SWAY, TILT,
    /// CAP_LIFT, NEEDLES), change them together.
    /// </summary>
    public sealed class StovePressure
    {
        /// <summary>Its wheels, no two alike (stove.py WHEELS): where each stands, x to the right and z forward, y — its radius; metres. Front right, front left, back right, back left.</summary>
        public static readonly Vector3[] Wheels = { new(0.330f, 0.100f, 0.24f), new(-0.268f, 0.096f, 0.24f), new(0.330f, 0.092f, -0.24f), new(-0.402f, 0.125f, -0.24f) };
        /// <summary>The most each part moves: the mask to a side, down and back, the door, a hose forward or back and to a side, a hopping cap's tilt, degrees; a cap's hop, metres.</summary>
        public const float MaxTurn = 32f, MaxNod = 11f, MaxTip = 14f, MaxDoor = 72f, MaxReach = 9f, MaxSway = 5f, MaxTilt = 8f, MaxHop = 0.012f;
        /// <summary>The whole stove: rocks, degrees; slides, metres.</summary>
        public const float MaxRock = 4.5f, MaxSlide = 0.07f;
        /// <summary>The needles from how they are modelled at no pressure and at the most, degrees clockwise as one reads the gauge; from <see cref="Red"/> of the way they are in the red.</summary>
        static readonly Vector2[] s_Dials = { new(-150f, 86f), new(-100f, 140f) };
        public const float Red = 0.87f;

        const float RunDown = 1.8f, StartUp = 1f, LongestStep = 1f / 60f, Gravity = 9.8f;
        /// <summary>The door: seconds it hangs open, degrees a second it is blown open with, degrees a second² it falls and is pulled shut by.</summary>
        const float HangsOpen = 0.8f, Blown = 850f, Falls = 950f, Pulls = 1500f;

        readonly float m_Seed;
        readonly float[] m_HopRate = new float[4], m_HopIn = new float[4], m_NeedleRate = new float[2];
        readonly Vector2[] m_HoseRate = new Vector2[2];
        int m_Rolls;
        float m_Power = 1f, m_Pressure = 0.3f, m_Clock, m_Breath, m_LookIn, m_DoorRate, m_Since = 100f, m_LastSwing, m_Wound;
        float m_PitchRate, m_RollRate, m_SlideRate, m_Rock, m_Lean, m_LastStomp, m_LastStart;
        bool m_Charged, m_Blew, m_Started;
        Vector2 m_Look, m_MaskRate;
        Vector3 m_LastVelocity;

        public StovePressure(float seed)
        {
            m_Seed = seed;
            m_Clock = seed * 1.7f;
            m_Breath = Roll();
            for (int i = 0; i < 4; i++) m_HopIn[i] = 3f * Roll();
        }

        /// <summary>0..1: the gas in it, and how much of its power it has.</summary>
        public float Pressure => m_Pressure;
        public float Power => m_Power;
        /// <summary>The mask: degrees down and to the right.</summary>
        public Vector2 Mask { get; private set; }
        /// <summary>The oven's door: degrees open.</summary>
        public float Door { get; private set; }
        /// <summary>Metres each cap is off its burner, and which way it tilts as it hops, degrees round.</summary>
        public float[] Hops { get; } = new float[4];
        public float[] HopWays { get; } = new float[4];
        /// <summary>0..1: where each gauge's needle stands.</summary>
        public float[] Needles { get; } = { 0.3f, 0.3f };
        /// <summary>The hoses: degrees forward and to the left.</summary>
        public Vector2[] Hoses { get; } = new Vector2[2];
        /// <summary>How far each wheel has rolled, degrees (kept within a turn).</summary>
        public float[] Rolled { get; } = new float[4];
        /// <summary>The whole stove, rocking on its wheels' rims: degrees nose down and leaning to its left, metres off its place (some wheel always stands on the floor).</summary>
        public float Pitch { get; private set; }
        public float Lean { get; private set; }
        public Vector3 Shift { get; private set; }
        /// <summary>Switched off, and everything has come to rest.</summary>
        public bool Still { get; private set; }

        /// <summary>A needle's turn from how it is modelled, degrees clockwise as one reads the gauge.</summary>
        public float NeedleTurn(int i) => Mathf.Lerp(s_Dials[i].x, s_Dials[i].y, Needles[i]);

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            float turn = m.TurnRate * Mathf.Deg2Rad;
            for (int i = 0; i < 4; i++)
                Rolled[i] = Mathf.Repeat(Rolled[i] + (m.Velocity.z - turn * Wheels[i].x) / Wheels[i].y * Mathf.Rad2Deg * dt, 360f);
            var push = m_Started ? Vector3.ClampMagnitude((m.Velocity - m_LastVelocity) / dt, 6f) : Vector3.zero;
            push.x += m.Velocity.z * turn; // (going round a bend is a push to the inside)
            m_LastVelocity = m.Velocity;
            m_Started = true;
            Events(m);
            if (Still && m.Off >= 1f && push.sqrMagnitude < 1e-4f && m_Since > HangsOpen) return;
            Still = false;
            for (float left = dt; left > 1e-6f; left -= LongestStep) Live(m, push, Mathf.Min(left, LongestStep));
            Settle(m);
        }

        /// <summary>What happens at one moment: it notices someone, something stomps by it, the pressure bursts out.</summary>
        void Events(in MachineMotion m)
        {
            if (m.Start > m_LastStart + 0.2f && m_Power > 0.5f)
            {
                m_PitchRate -= 14f;
                m_MaskRate.x -= 90f;
                HopAll(0.6f);
            }
            if (m.Stomp > m_LastStomp + 0.2f)
            {
                m_PitchRate += 5f;
                m_RollRate += 6f;
                HopAll(0.5f);
            }
            (m_LastStart, m_LastStomp) = (m.Start, m.Stomp);

            // the swing only goes down through the windup: as it turns up, the gas is out (at 0 the attack was dropped: no blow)
            float swing = m.Pose.Swing;
            m_Wound = Mathf.Max(-swing, 0f);
            if (swing < -0.5f) m_Charged = true;
            if (m_Charged && swing > m_LastSwing + 1e-4f)
            {
                m_Charged = false;
                if (swing != 0f) Burst();
            }
            m_LastSwing = swing;
        }

        void Burst()
        {
            m_Since = 0f;
            m_Blew = true;
            m_DoorRate = Blown;
            m_PitchRate = -46f;
            m_RollRate += 9f;
            m_SlideRate = -1.1f;
            HopAll(1f);
            for (int i = 0; i < 2; i++) m_HoseRate[i] += new Vector2(150f, i == 0 ? 25f : -25f);
        }

        void Live(in MachineMotion m, Vector3 push, float dt)
        {
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (m.Off > 0f ? RunDown : StartUp));
            m_Clock += dt;
            m_Since += dt;
            float wound = m_Wound * m_Power;
            bool hunts = m.State is RobotState.Alerted or RobotState.Chase;
            float speed = Mathf.Clamp01(Mathf.Abs(m.Velocity.z) / 1.5f);

            // the pressure: a leak and a feed that never quite agree, more of it as it hunts; the windup fills it, the burst empties it
            float kept = hunts ? 0.56f : m.State == RobotState.Patrol ? 0.34f : 0.44f;
            kept += 0.05f * Mathf.Sin(m_Clock * 0.61f + m_Seed) + 0.03f * Mathf.Sin(m_Clock * 1.37f);
            if (m_Since < 1.6f) kept = 0.06f;
            m_Pressure += (Mathf.Lerp(kept, 1f, wound) * m_Power - m_Pressure) * (1f - Mathf.Exp(-(wound > 0f ? 13f : m_Since < 1.6f ? 7f : 1.6f) * dt));

            StepMask(m, wound, hunts, dt);
            StepDoor(wound, speed, dt);
            for (int i = 0; i < 4; i++) StepCap(i, speed, dt);
            for (int i = 0; i < 2; i++)
            {
                float swing = i == 0 ? 15f : 11f;
                float tremble = (0.012f + 0.03f * wound) * m_Power * Mathf.Sin(m_Clock * (i == 0 ? 67f : 53f));
                Needles[i] = Swung(Needles[i], ref m_NeedleRate[i], m_Pressure, swing, 0.45f, tremble * swing * swing * 3f, 0f, 1f, dt);
                StepHose(i, push, wound, dt);
            }
            StepBody(push, wound, speed, dt);
        }

        /// <summary>It breathes with its whole face, throws short looks about, looks where it steers; its chin goes up as it fills.</summary>
        void StepMask(in MachineMotion m, float wound, bool hunts, float dt)
        {
            m_LookIn -= dt * m_Power;
            if (hunts) m_LookIn = Mathf.Min(m_LookIn, 0.75f);
            if (m_LookIn <= 0f)
            {
                // (a look or two, then a longer stop; hunting, only short starts to either side of who it is after)
                m_LookIn = hunts ? 0.25f + 0.5f * Roll() : Roll() < 0.35f ? 0.3f + 0.3f * Roll() : 1f + 2.4f * Roll();
                float wide = hunts ? 6f : 24f;
                m_Look = new Vector2((Roll() - 0.4f) * (hunts ? 3f : 7f), (Roll() * 2f - 1f) * wide);
            }
            m_Breath = Mathf.Repeat(m_Breath + dt * m_Power / (hunts ? 1.15f : 3.3f), 1f);
            // in quickly, out slowly
            float full = m_Breath < 0.38f ? Mathf.SmoothStep(0f, 1f, m_Breath / 0.38f) : 1f - Mathf.SmoothStep(0f, 1f, (m_Breath - 0.38f) / 0.62f);
            float breath = (0.5f - full) * (hunts ? 5f : 3.2f);
            var to = new Vector2(m_Look.x + breath, m_Look.y + Mathf.Clamp(m.TurnRate * 0.3f, -18f, 18f));
            to = Vector2.Lerp(to, new Vector2(-12.5f + 1f * Mathf.Sin(m_Clock * 60f), 0f), wound);
            if (m_Since < 0.4f) to = new Vector2(9f, 0f);
            to = Vector2.Lerp(new Vector2(10f, 5f), to, m_Power); // (switched off its chin is on its chest)
            float swing = Mathf.Lerp(5f, hunts || wound > 0f || m_Since < 0.4f ? 22f : 17f, m_Power);
            float down = Swung(Mask.x, ref m_MaskRate.x, to.x, swing, 0.7f, 0f, -MaxTip, MaxNod, dt);
            float side = Swung(Mask.y, ref m_MaskRate.y, to.y, swing, 0.7f, 0f, -MaxTurn, MaxTurn, dt);
            Mask = new Vector2(down, side);
        }

        /// <summary>Shut, it chatters on its latch as the gas strains at it; blown open it drops to its stop, hangs there, is pulled shut.</summary>
        void StepDoor(float wound, float speed, float dt)
        {
            if (!m_Blew)
            {
                float ajar = (1.8f * wound * wound + 0.25f * speed) * m_Power * Mathf.Abs(Mathf.Sin(m_Clock * 41f));
                Door = Mathf.MoveTowards(Door, ajar, 60f * dt);
                return;
            }
            m_DoorRate += (m_Since < HangsOpen ? Falls : -Pulls) * dt;
            Door += m_DoorRate * dt;
            if (Door >= MaxDoor)
            {
                Door = MaxDoor;
                if (m_DoorRate > 200f) m_PitchRate += 10f; // (its weight comes on the hinges)
                m_DoorRate = m_DoorRate > 40f ? -0.18f * m_DoorRate : 0f;
            }
            else if (Door <= 0f)
            {
                Door = 0f;
                if (m_DoorRate < -200f)
                {
                    m_PitchRate -= 12f;
                    HopAll(0.45f);
                }
                m_DoorRate = m_DoorRate < -60f ? -0.2f * m_DoorRate : 0f;
                m_Blew = m_DoorRate > 0f;
            }
        }

        /// <summary>A cap lies on its burner until the gas throws it up; the more of it, the oftener and the higher.</summary>
        void StepCap(int i, float speed, float dt)
        {
            float gas = Mathf.Clamp01((m_Pressure - 0.25f) / 0.7f);
            if (Hops[i] > 0f || m_HopRate[i] > 0f)
            {
                m_HopRate[i] -= Gravity * dt;
                Hops[i] = Mathf.Min(Hops[i] + m_HopRate[i] * dt, MaxHop);
                if (Hops[i] > 0f) return;
                Hops[i] = 0f;
                m_HopRate[i] = m_HopRate[i] < -0.2f ? -0.3f * m_HopRate[i] : 0f;
                return;
            }
            m_HopIn[i] -= dt * (Mathf.Lerp(0.35f, 22f, gas * gas) + speed); // (the more gas, the sooner)
            if (m_HopIn[i] > 0f || gas <= 0f) return;
            m_HopIn[i] = 0.3f + 2f * Roll();
            Hop(i, Mathf.Lerp(0.55f, 1f, gas) * (0.7f + 0.3f * Roll()));
        }

        /// <summary>Thrown up from its burner; <paramref name="hard"/> 1: as high as it goes.</summary>
        void Hop(int i, float hard)
        {
            if (Hops[i] > 0f) return;
            HopWays[i] = 360f * Roll(); // (it lies flat now: which way it will tilt does not show)
            m_HopRate[i] = hard * Mathf.Sqrt(2f * Gravity * MaxHop);
        }

        void HopAll(float hard)
        {
            for (int i = 0; i < 4; i++) Hop(i, hard * (0.8f + 0.2f * Roll()));
        }

        /// <summary>A hose sways behind the way it goes; the gas stiffens it: it rears up, then lashes forward.</summary>
        void StepHose(int i, Vector3 push, float wound, float dt)
        {
            float side = i == 0 ? 1f : -1f; // (the first stands on its right, the second on its left)
            var to = new Vector2(-7.5f * wound + 0.5f * Mathf.Sin(m_Clock * 0.9f + i * 2f) * m_Power + 1.5f * (1f - m_Power), -2f * side * wound);
            float swing = Mathf.Lerp(i == 0 ? 7f : 6f, 17f, wound), damping = Mathf.Lerp(0.16f, 0.6f, wound);
            var kick = new Vector2(-push.z * 45f, push.x * 30f);
            kick.x += wound * 700f * Mathf.Sin(m_Clock * 58f + i);
            var at = Hoses[i];
            at.x = Swung(at.x, ref m_HoseRate[i].x, to.x, swing, damping, kick.x, -MaxReach, MaxReach, dt);
            at.y = Swung(at.y, ref m_HoseRate[i].y, to.y, swing, damping, kick.y, -MaxSway, MaxSway, dt);
            Hoses[i] = at;
        }

        /// <summary>Iron with no springs: it rocks over the rims of its wheels and drops back, and no two of the wheels are round alike.</summary>
        void StepBody(Vector3 push, float wound, float speed, float dt)
        {
            m_Rock = Swung(m_Rock, ref m_PitchRate, -0.7f * wound, 11f, 0.17f, -push.z * 14f, -MaxRock * 0.85f, MaxRock * 0.85f, dt);
            m_Lean = Swung(m_Lean, ref m_RollRate, 0f, 12f, 0.17f, push.x * 10f, -MaxRock * 0.6f, MaxRock * 0.6f, dt);
            float hum = wound * wound * m_Power;
            float Bump(int i) => Mathf.Sin(Rolled[i] * Mathf.Deg2Rad + i * 1.9f) * speed;
            Pitch = Mathf.Clamp(m_Rock + 0.18f * (Bump(0) - Bump(2)) + 0.25f * hum * Mathf.Sin(m_Clock * 83f), -MaxRock, MaxRock);
            Lean = Mathf.Clamp(m_Lean + 0.22f * (Bump(1) - Bump(3)) + 0.2f * hum * Mathf.Sin(m_Clock * 71f + 1f), -MaxRock, MaxRock);
            float slide = Swung(Shift.z, ref m_SlideRate, -0.012f * wound, 9f, 0.75f, 0f, -MaxSlide, MaxSlide, dt);
            // it stands on whichever rim is the lowest
            float pitch = Mathf.Sin(Pitch * Mathf.Deg2Rad), lean = Mathf.Sin(Lean * Mathf.Deg2Rad), lowest = float.MaxValue;
            foreach (var w in Wheels) lowest = Mathf.Min(lowest, w.x * lean * Mathf.Cos(Pitch * Mathf.Deg2Rad) - w.z * pitch);
            Shift = new Vector3(0f, -lowest, slide);
        }

        /// <summary>Has it come to rest, switched off? Then nothing is stepped until something wakes it.</summary>
        void Settle(in MachineMotion m)
        {
            if (m.Off < 1f || m_Power > 0f || m_Pressure > 0.004f || m_Blew || Door > 0f) return;
            float moves = Mathf.Abs(m_PitchRate) + Mathf.Abs(m_RollRate) + Mathf.Abs(m_SlideRate) * 50f + m_MaskRate.magnitude;
            for (int i = 0; i < 2; i++) moves += m_HoseRate[i].magnitude + Mathf.Abs(m_NeedleRate[i]) * 20f;
            for (int i = 0; i < 4; i++) moves += Hops[i] * 1000f + Mathf.Abs(m_HopRate[i]) * 10f;
            if (moves > 0.25f || Mathf.Abs(m_Rock) + Mathf.Abs(m_Lean) > 0.05f || new Vector2(Mask.x - 10f, Mask.y - 5f).magnitude > 0.2f) return;
            Still = true;
            m_PitchRate = m_RollRate = m_SlideRate = 0f;
            m_MaskRate = m_HoseRate[0] = m_HoseRate[1] = Vector2.zero;
            m_NeedleRate[0] = m_NeedleRate[1] = 0f;
        }

        /// <summary>A loose thing pulled to <paramref name="to"/>, struck by <paramref name="kick"/>, stopped hard at its limits.</summary>
        static float Swung(float at, ref float rate, float to, float swing, float damping, float kick, float least, float most, float dt)
        {
            rate += ((to - at) * swing * swing - rate * 2f * damping * swing + kick) * dt;
            at += rate * dt;
            if (at >= least && at <= most) return at;
            rate *= -0.3f;
            return Mathf.Clamp(at, least, most);
        }

        /// <summary>The next of its own numbers, 0..1.</summary>
        float Roll()
        {
            float x = Mathf.Sin(++m_Rolls * 12.9898f + m_Seed * 7.31f) * 4375.85f;
            return x - Mathf.Floor(x);
        }
    }
}
