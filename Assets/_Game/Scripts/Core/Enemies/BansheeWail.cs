using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the banshee lives (pure: a state stepped by time): a head of loudspeaker horns on a string of insulators over a long
    /// skirt, afloat. She drifts, tips into her way and dips to pass under doors; the skirt's four lengths trail and swing past, each in
    /// its own time, the long arms after them; her cables and the torn horn hang plumb. Blind, she listens: the horns twitch one at a time,
    /// and all snap to the front once she has heard someone. Her attack: she rises, the arms lift and spread, the head tips back, the
    /// horns draw in; then the head is thrown forward, the horns shake, cloth and arms are blown back, and it dies down slowly.
    /// Switched off she comes down onto her hem, her head drops. The limits are those <c>check</c> in
    /// <c>Tools/Blender/banshees/speakers.py</c> tries on the model (HEAD_PITCH, HEAD_ROLL, TWITCH, SHAKE, DRAWN, THRUST, FRONT, CLOTH_*,
    /// HAIR_SWING, HUNG_SWING, hair_near, hung_near, hung_far, STRAY, ARM_READY, ARM_SCREAM, CURL): change them together.
    /// </summary>
    public sealed class BansheeWail
    {
        public const int Horns = 8, Lengths = 4;
        /// <summary>Degrees: the head bows, tips back, to a side; a horn turns aside, shakes. Metres: a horn draws in and is thrust out.</summary>
        public const float HeadDown = 13f, HeadUp = 12f, HeadRoll = 6f, Twitch = 6f, Shake = 1.6f, Drawn = 0.006f, Thrust = 0.008f;
        /// <summary>The skirt's lengths, degrees: in, out, to a side.</summary>
        public const float ClothIn = 4f, ClothOut = 11f, ClothSide = 6f;
        /// <summary>The cables of her hair and the torn horn, degrees: towards her, away from her, to a side (the horn, then the cables).</summary>
        public const float HairNear = 0f, HairFar = 18f, HungNear = 3f, HungFar = 11f, HungSide = 4f, HangSide = 5f;
        /// <summary>The fingers, degrees: spread open and closed; the wrist either way.</summary>
        public const float Open = 24f, Closed = 16f, MaxWrist = 8f;
        /// <summary>The whole of her: her lean, degrees, about a point so high, metres.</summary>
        public const float MaxLean = 6f, LeansAbout = 1.15f;
        /// <summary>Where each horn looks at rest: degrees to her left of the front, and up.</summary>
        static readonly Vector2[] Looks = { new(0f, -33f), new(30f, 10f), new(-29f, 13f), new(82f, -13f), new(-84f, -6f), new(14f, 66f), new(136f, 24f), new(-131f, 27f) };
        /// <summary>How far each turns to the front as she attends to someone, degrees.</summary>
        static readonly float[] ToFront = { 1f, 2.5f, 2.5f, 7f, 7f, 7f, 7f, 7f };
        /// <summary>The skirt's lengths — right, front, left, back: the way each hangs out from her middle (x to her right, z ahead).</summary>
        static readonly Vector2[] Out = { new(1f, 0f), new(0f, 1f), new(-1f, 0f), new(0f, -1f) };

        /// <summary>An arm's place, degrees from how it hangs as modelled: forward, spread, the elbow's bend out, the forearm forward of the upper arm.</summary>
        public static readonly Vector4 Stray = new(18f, 6f, 8f, 10f), Ready = new(12f, 48f, 100f, 0f), Blown = new(-38f, 30f, 12f, -10f);

        const float LongestStep = 1f / 60f, RunDown = 0.9f, SpinUp = 1.4f, ScreamTime = 1.5f;
        /// <summary>Metres: she bobs, drifts aside, sinks as she goes (under a door), rises before a scream; metres a second and per second squared: she comes down and goes up.</summary>
        const float Bob = 0.014f, Drift = 0.018f, Dip = 0.075f, Rise = 0.07f, FallPull = 1.1f, FallMost = 0.55f, Climb = 0.22f;

        readonly float m_Seed;
        readonly Vector3[] m_Way = new Vector3[Horns], m_FrontTurn = new Vector3[Horns], m_Turn = new Vector3[Horns], m_TurnRate = new Vector3[Horns], m_Aside = new Vector3[Horns];
        readonly float[] m_AsideFor = new float[Horns];
        readonly Quaternion[] m_HornTurn = new Quaternion[Horns];
        readonly Vector3[] m_HornShift = new Vector3[Horns];
        readonly Vector2[] m_Cloth = new Vector2[Lengths], m_ClothRate = new Vector2[Lengths];
        readonly Vector4[] m_Arm = new Vector4[2], m_ArmRate = new Vector4[2];
        readonly float[] m_Wrist = new float[2], m_WristRate = new float[2], m_Curl = new float[2], m_CurlRate = new float[2];
        float m_Power = 1f, m_Clock, m_LastStart, m_LastStomp, m_LastSwing, m_Scream = -1f, m_Eager, m_Dip, m_Back, m_Through;
        float m_Pitch, m_PitchRate, m_Roll, m_RollRate, m_HeadPitchRate, m_HeadRollRate, m_FallSpeed;
        float m_TickIn, m_BowFor, m_BowPitch, m_BowRoll;
        Vector2 m_Hair, m_HairRate, m_Hung, m_HungRate;
        Vector3 m_LastVelocity;
        int m_Rolls;
        bool m_Started;

        public BansheeWail(float seed)
        {
            m_Seed = seed;
            m_Clock = seed * 7.3f;
            m_TickIn = 0.3f + Roll01();
            m_BowFor = 1f + 2f * Roll01();
            for (int k = 0; k < Horns; k++)
            {
                float a = Looks[k].x * Mathf.Deg2Rad, e = Looks[k].y * Mathf.Deg2Rad;
                m_Way[k] = new Vector3(-Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
                m_FrontTurn[k] = Vector3.Cross(m_Way[k], Vector3.forward).normalized * ToFront[k];
                m_HornTurn[k] = Quaternion.identity;
            }
        }

        /// <summary>The whole of her: her lean, degrees (nose down; to her left), and how far she is off her place.</summary>
        public float Pitch => m_Pitch;
        public float Roll => m_Roll;
        public Vector3 Shift { get; private set; }
        /// <summary>Metres she has come down from where she floats.</summary>
        public float Fallen { get; private set; }
        /// <summary>The head on her, degrees: bowed (below 0: tipped back), to her left.</summary>
        public float HeadPitch { get; private set; }
        public float HeadTilt { get; private set; }
        /// <summary>Degrees her hair and the torn horn have swung from the plumb, whichever way the head bows: their ends to her right, and ahead.</summary>
        public Vector2 Hair => m_Hair;
        public Vector2 Hung => m_Hung;
        /// <summary>0..1: how much of its power it has; how loud she screams now.</summary>
        public float Power => m_Power;
        public float Wail { get; private set; }
        /// <summary>Switched off and come to a stand: nothing changes until she is switched on.</summary>
        public bool Settled { get; private set; }

        /// <summary>The horn <paramref name="k"/> off its place on the head: its turn about its neck, and its way in or out.</summary>
        public Quaternion HornTurn(int k) => m_HornTurn[k];
        public Vector3 HornShift(int k) => m_HornShift[k];
        /// <summary>Degrees a length of the skirt (right, front, left, back) has swung: its hem to her right, and ahead.</summary>
        public Vector2 Cloth(int n) => m_Cloth[n];
        /// <summary>The arm of a side (0: her left), as <see cref="Stray"/> counts; its wrist, degrees forward; its fingers, over 0 closed.</summary>
        public Vector4 Arm(int side) => m_Arm[side];
        public float Wrist(int side) => m_Wrist[side];
        public float Curl(int side) => m_Curl[side];

        /// <summary>How far her hair must hang away from the plumb, the head bowed so: it lies over her shoulders.</summary>
        public static float HairAway(float bowed) => Mathf.Max(HairNear, 0.7f * bowed);
        /// <summary>How far the torn horn may swing to her (the head tipped back brings it to her breast) and away (bowed, the horn above comes down on it).</summary>
        public static float HungIn(float bowed) => HungNear * Mathf.Clamp01((bowed + HeadUp) / 8f);
        public static float HungOut(float bowed) => HungFar - 0.8f * Mathf.Max(0f, bowed);

        /// <summary>The turn that brings the end of what hangs so many degrees to the right and ahead.</summary>
        public static Quaternion Swinging(Vector2 to) => Turn(new Vector3(-to.y, 0f, to.x));

        static Quaternion Turn(Vector3 degrees) => Quaternion.AngleAxis(degrees.magnitude, degrees);

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f || Settled && m.Off >= 1f) return;
            var push = m_Started ? Vector3.ClampMagnitude((m.Velocity - m_LastVelocity) / dt, 8f) : Vector3.zero;
            if (m_Started && m.Start > m_LastStart + 0.25f) Startled();
            if (m_Started && m.Stomp > m_LastStomp + 0.25f) { m_HeadPitchRate += 70f * m.Stomp; m_RollRate += 10f * m.Stomp; }
            float swing = m.Attack == AttackKind.Shriek ? m.Pose.Swing : 0f;
            if (swing > 0f && m_LastSwing < 0f && m.Off <= 0f) m_Scream = 0f;
            (m_LastVelocity, m_LastStart, m_LastStomp, m_Started) = (m.Velocity, m.Start, m.Stomp, true);
            if (swing != 0f || m.Pose.Swing == 0f) m_LastSwing = swing;
            for (float left = dt; left > 1e-6f; left -= LongestStep) Live(m, swing, push, Mathf.Min(left, LongestStep));
            Settled = m_Power <= 0f && Fallen >= m.Hover && Still();
        }

        void Startled()
        {
            m_HeadPitchRate -= 130f;
            m_PitchRate -= 9f;
            for (int i = 0; i < 2; i++) m_CurlRate[i] -= 260f;
        }

        bool Still()
        {
            float moves = Mathf.Abs(m_HeadPitchRate) + Mathf.Abs(m_HeadRollRate) + m_HairRate.magnitude + m_HungRate.magnitude;
            for (int i = 0; i < 2; i++) moves += m_ArmRate[i].magnitude + Mathf.Abs(m_WristRate[i]) + Mathf.Abs(m_CurlRate[i]);
            for (int n = 0; n < Lengths; n++) moves += m_ClothRate[n].magnitude;
            for (int k = 0; k < Horns; k++) moves += m_TurnRate[k].magnitude;
            return moves < 0.6f && Mathf.Abs(m_Pitch) + Mathf.Abs(m_Roll) < 0.02f && m_Eager <= 0f && m_Back < 0.001f && m_Through < 0.001f && m_Dip < 0.001f;
        }

        void Live(in MachineMotion m, float swing, Vector3 push, float dt)
        {
            m_Clock += dt * m_Power;
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (m.Off > 0f ? RunDown : SpinUp));
            if (m_Scream >= 0f)
            {
                m_Scream += dt;
                if (m_Scream > ScreamTime || m_Power <= 0f) m_Scream = -1f;
            }
            // (full for a third of a second, then it dies down)
            Wail = m_Scream < 0f ? 0f : (1f - Mathf.SmoothStep(0f, 1f, (m_Scream - 0.35f) / (ScreamTime - 0.35f))) * m_Power;
            float back = m_Scream < 0f ? Mathf.Max(-swing, 0f) * m_Power : 0f;
            m_Back = Mathf.Lerp(back, m_Back, Mathf.Exp(-dt * (back > m_Back ? 30f : 22f)));
            m_Through = Mathf.Lerp(Wail, m_Through, Mathf.Exp(-dt * 34f));
            bool after = m.State is RobotState.Alerted or RobotState.Chase || swing != 0f || m_Scream >= 0f;
            float eager = after && m.Off <= 0f ? 1f : 0f;
            m_Eager = Mathf.MoveTowards(m_Eager, eager, dt * (eager > 0f ? 8f : 1.3f));
            float air = m.Hover > 0f ? 1f - Mathf.Clamp01(Fallen / m.Hover) : 0f;

            Come(m, dt);
            Float(m, push, air, dt);
            Bow(m.State, dt);
            Listen(m.State, dt);
            Trail(m, push, air, dt);
            Hang(m, push, dt);
            Reach(m, push, dt);
        }

        /// <summary>Without power she comes down, softly, and lies on her hem; with it she goes up again.</summary>
        void Come(in MachineMotion m, float dt)
        {
            if (m.Off > 0f && m_Power < 0.75f)
            {
                // (the big speaker's last breath under the skirt breaks the fall)
                float most = Mathf.Lerp(0.1f, FallMost, (m.Hover - Fallen) / 0.12f);
                m_FallSpeed = Mathf.Min(m_FallSpeed + FallPull * dt, most);
                Fallen = Mathf.Min(Fallen + m_FallSpeed * dt, m.Hover);
                return;
            }
            m_FallSpeed = 0f;
            if (m.Off <= 0f && Fallen > 0f) Fallen = Mathf.Max(0f, Fallen - Mathf.Clamp(Fallen * 3f, 0.05f, Climb) * m_Power * dt);
        }

        void Float(in MachineMotion m, Vector3 push, float air, float dt)
        {
            float held = m_Power * air, t = m_Clock;
            float pitch = Mathf.Clamp(m.Velocity.z * 1.1f + push.z * 0.35f, -4.5f, 4.5f) + 0.7f * Mathf.Sin(t * 0.61f) + 2.2f * m_Through - 2f * m_Back;
            float roll = Mathf.Clamp(-m.Velocity.x * 1.1f - push.x * 0.35f - m.Velocity.z * m.TurnRate * Mathf.Deg2Rad * 0.4f, -3f, 3f) + 0.8f * Mathf.Sin(t * 0.47f + 1.3f);
            m_Pitch = Swung(m_Pitch, ref m_PitchRate, pitch * held, 3.4f, 0.5f, -MaxLean, MaxLean, dt);
            m_Roll = Swung(m_Roll, ref m_RollRate, roll * held, 3.1f, 0.5f, -MaxLean, MaxLean, dt);
            // on the floor she stands straight: the hem is not to go through it
            float most = MaxLean * air;
            (m_Pitch, m_Roll) = (Mathf.Clamp(m_Pitch, -most, most), Mathf.Clamp(m_Roll, -most, most));
            float going = Mathf.Clamp01(new Vector2(m.Velocity.x, m.Velocity.z).magnitude / 0.8f) * m_Power;
            m_Dip = Mathf.Lerp(going, m_Dip, Mathf.Exp(-dt * 2.6f));
            float up = Bob * (0.7f * Mathf.Sin(t * 1.25f) + 0.3f * Mathf.Sin(t * 2.03f + m_Seed)) - Dip * m_Dip + Rise * m_Back - 0.03f * m_Through;
            var aside = new Vector3(Mathf.Sin(t * 0.53f + m_Seed), 0f, Mathf.Sin(t * 0.39f)) * Drift;
            var about = Vector3.up * LeansAbout;
            Shift = about - Quaternion.Euler(m_Pitch, 0f, m_Roll) * about + (aside + Vector3.up * up) * held + Vector3.down * Fallen;
            if (Fallen > 0f) Shift = new Vector3(Shift.x, Mathf.Max(Shift.y, -m.Hover), Shift.z);
        }

        /// <summary>The head: small bows to one side and the other at uneven moments; back before the scream, thrown forward with it, fallen without power.</summary>
        void Bow(RobotState state, float dt)
        {
            m_BowFor -= dt * m_Power;
            if (m_BowFor <= 0f)
            {
                bool seeks = state is RobotState.Suspicious or RobotState.Investigate;
                m_BowRoll = (2f * Roll01() - 1f) * (seeks ? 5.5f : 3.5f);
                m_BowPitch = (seeks ? 1f : 2.5f) + (2f * Roll01() - 1f) * 3f;
                m_BowFor = seeks ? 0.5f + 1.1f * Roll01() : 1.4f + 3.6f * Roll01();
            }
            float pitch = Mathf.Lerp(m_BowPitch, -1.5f, m_Eager);
            pitch = Mathf.Lerp(Mathf.Lerp(pitch, -HeadUp, m_Back), HeadDown * 0.9f, m_Through) + 1.1f * m_Through * Mathf.Sin(m_Clock * 51f);
            pitch = Mathf.Lerp(HeadDown, pitch, m_Power);
            float roll = Mathf.Lerp(HeadRoll * 0.8f * (Hash(m_Seed) > 0.5f ? 1f : -1f), m_BowRoll * (1f - m_Eager), m_Power);
            float swing = Mathf.Lerp(5.5f, m_Through > 0.05f ? 24f : Mathf.Lerp(5f, 13f, Mathf.Max(m_Eager, m_Back)), m_Power);
            HeadPitch = Swung(HeadPitch, ref m_HeadPitchRate, pitch, swing, 0.5f, -HeadUp, HeadDown, dt);
            HeadTilt = Swung(HeadTilt, ref m_HeadRollRate, roll, swing, 0.6f, -HeadRoll, HeadRoll, dt);
        }

        /// <summary>The horns: now one, now another turns to a sound with a jerk and stays; all at once to the front; drawn in; shaking.</summary>
        void Listen(RobotState state, float dt)
        {
            m_TickIn -= dt * m_Power;
            if (m_TickIn <= 0f)
            {
                int k = Mathf.Min((int)(Roll01() * Horns), Horns - 1);
                float a = Roll01() * 2f * Mathf.PI;
                var side = Vector3.Cross(m_Way[k], Mathf.Abs(m_Way[k].y) > 0.8f ? Vector3.right : Vector3.up).normalized;
                m_Aside[k] = (side * Mathf.Cos(a) + Vector3.Cross(m_Way[k], side) * Mathf.Sin(a)) * (Twitch * (0.55f + 0.45f * Roll01()));
                m_AsideFor[k] = 0.5f + 2.2f * Roll01();
                m_TickIn = state is RobotState.Suspicious or RobotState.Investigate ? 0.12f + 0.4f * Roll01() : 0.35f + 1.5f * Roll01();
            }
            for (int k = 0; k < Horns; k++)
            {
                m_AsideFor[k] -= dt;
                var to = Vector3.Lerp(m_AsideFor[k] > 0f ? m_Aside[k] : Vector3.zero, m_FrontTurn[k], m_Eager) * m_Power;
                m_TurnRate[k] += ((to - m_Turn[k]) * (26f * 26f) - m_TurnRate[k] * (2f * 0.6f * 26f)) * dt;
                m_Turn[k] = Vector3.ClampMagnitude(m_Turn[k] + m_TurnRate[k] * dt, Mathf.Lerp(Twitch, ToFront[k], m_Eager));
                float t = m_Clock * (165f + 9f * k), loud = Shake * m_Through;
                var shakes = Vector3.Cross(m_Way[k], new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.31f + k), Mathf.Sin(t * 0.83f + 2f * k)) / 1.7321f) * loud;
                m_HornTurn[k] = Turn(shakes) * Turn(m_Turn[k]);
                m_HornShift[k] = m_Way[k] * (Thrust * m_Through * (0.8f + 0.2f * Mathf.Sin(t * 1.1f)) - Drawn * m_Back * (1f - m_Through));
            }
        }

        /// <summary>The skirt: every length hangs from the waist and swings in its own time; it trails, winds about her as she turns, flutters over the speaker.</summary>
        void Trail(in MachineMotion m, Vector3 push, float air, float dt)
        {
            var trails = Vector2.ClampMagnitude(new Vector2(-m.Velocity.x, -m.Velocity.z) * 1.35f + new Vector2(-push.x, -push.z) * 0.9f, 7f);
            for (int n = 0; n < Lengths; n++)
            {
                var o = Out[n];
                var along = new Vector2(o.y, -o.x);
                float flutter = (0.5f * Mathf.Sin(m_Clock * (2.1f + 0.3f * n) + n) + 0.2f * Mathf.Sin(m_Clock * 7.7f + 2f * n)) * m_Power;
                var to = trails * air - along * Mathf.Clamp(m.TurnRate * 0.03f, -4f, 4f) + o * (0.6f * m_Power + flutter + 2.5f * m_Back);
                to += (new Vector2(0f, -6.5f) + o * (5f + 1.6f * Mathf.Sin(m_Clock * 31f + 2f * n))) * m_Through;
                to += o * (3.5f * (1f - air)); // (on the floor its folds spread)
                float swing = Mathf.Lerp(3.3f + 0.35f * (n * 3 % 4), 13f, m_Through), damping = Mathf.Lerp(0.6f, 0.18f, m_Power);
                m_ClothRate[n] += ((to - m_Cloth[n]) * (swing * swing) - m_ClothRate[n] * (2f * damping * swing)) * dt;
                m_Cloth[n] += m_ClothRate[n] * dt;
                // (on the floor nothing swings in under her: the hem would go through it)
                float a = Vector2.Dot(m_Cloth[n], o), b = Vector2.Dot(m_Cloth[n], along);
                float a2 = Mathf.Clamp(a, -ClothIn * air, ClothOut), b2 = Mathf.Clamp(b, -ClothSide, ClothSide);
                if (a2 == a && b2 == b) continue;
                m_Cloth[n] = o * a2 + along * b2;
                m_ClothRate[n] *= 0.6f;
            }
        }

        void Hang(in MachineMotion m, Vector3 push, float dt)
        {
            // (they hang plumb while she leans under them, and are thrown when the head is)
            var to = new Vector2(-m.Velocity.x * 1.6f - m_Roll, -m.Velocity.z * 1.6f + m_Pitch) - new Vector2(push.x, push.z) * 0.9f;
            to += new Vector2(-m.TurnRate * 0.02f, 0f) + new Vector2(Mathf.Sin(m_Clock * 1.1f), Mathf.Sin(m_Clock * 0.83f + 1f)) * (0.8f * m_Power);
            var head = new Vector2(0f, -m_HeadPitchRate * 0.05f);
            m_Hair = Hung2(m_Hair, ref m_HairRate, to + head + new Vector2(0f, -14f * m_Through), 4.6f, HangSide, -HairFar, -HairAway(HeadPitch), dt);
            m_Hung = Hung2(m_Hung, ref m_HungRate, to + head + new Vector2(1.5f * Mathf.Sin(m_Clock * 23f), 6f) * m_Through, 6.3f, HungSide, -HungIn(HeadPitch), HungOut(HeadPitch), dt);
        }

        static Vector2 Hung2(Vector2 at, ref Vector2 rate, Vector2 to, float swing, float side, float least, float most, float dt) => new(
            Swung(at.x, ref rate.x, to.x, swing, 0.2f, -side, side, dt), Swung(at.y, ref rate.y, to.y, swing, 0.2f, least, most, dt));

        /// <summary>The arms: they hang and trail, the forearm after the upper arm, the hand after both; lifted and spread for the scream, blown back by it.</summary>
        void Reach(in MachineMotion m, Vector3 push, float dt)
        {
            for (int i = 0; i < 2; i++)
            {
                float t = m_Clock * (i == 0 ? 1f : 0.87f) + 3f * i, out_ = i == 0 ? -1f : 1f;
                float trails = Mathf.Clamp(-m.Velocity.z * 3.2f - push.z * 1.3f, -15f, 15f), aside = Mathf.Clamp((-m.Velocity.x * 3f - push.x) * out_, -1f, 5f);
                var live = new Vector4(2f * Mathf.Sin(t * 0.71f), 1.6f + 1.2f * Mathf.Sin(t * 0.53f), 2.5f + 2f * Mathf.Sin(t * 0.9f), 2f * Mathf.Sin(t * 0.71f - 0.9f)) * m_Power;
                live += new Vector4(trails + 5f * m_Eager * m_Power, aside, 3f * m_Eager * m_Power, trails * 0.55f);
                float up = m_Back * (1f - m_Through);
                var to = Vector4.Lerp(Vector4.Lerp(Within(live, -Stray.x, -1f, -2f, -Stray.w, Stray), Ready, up), Blown, m_Through);
                float swing = Mathf.Lerp(Mathf.Lerp(3.4f, 14f, up), 17f, m_Through), damping = Mathf.Lerp(0.3f, 0.95f, Mathf.Max(up, m_Through));
                var rate = m_ArmRate[i];
                rate += ((to - m_Arm[i]) * (swing * swing) - rate * (2f * damping * swing)) * dt;
                var at = m_Arm[i] + rate * dt;
                // (what holds it now: how far it may stray hanging, or the way from there to the scream's poses)
                var least = Vector4.Min(new Vector4(-Stray.x, -1f, -2f, -Stray.w), Blown);
                var kept = Within(at, least.x, least.y, least.z, least.w, Vector4.Max(Stray, Ready));
                for (int q = 0; q < 4; q++) if (kept[q] != at[q]) rate[q] = 0f;
                (m_Arm[i], m_ArmRate[i]) = (kept, rate);

                float wrist = Mathf.Clamp(-rate.x * 0.06f, -5f, 5f) + 3f * Mathf.Sin(t * 1.3f) * m_Power;
                m_Wrist[i] = Swung(m_Wrist[i], ref m_WristRate[i], Mathf.Lerp(wrist, 0f, Mathf.Max(up, m_Through)), 6f, 0.4f, -MaxWrist, MaxWrist, dt);
                // the fingers are never still
                float curl = 5f * Mathf.Sin(t * 1.7f) + 4f * Mathf.Sin(t * 2.9f + 1f) + 2f * Mathf.Sin(t * 6.1f);
                curl = Mathf.Lerp(Mathf.Lerp(curl, -6f + 0.6f * curl, m_Eager), -Open + 2f * Mathf.Sin(m_Clock * 40f), Mathf.Max(up, m_Through));
                m_Curl[i] = Swung(m_Curl[i], ref m_CurlRate[i], Mathf.Lerp(7f, curl, m_Power), Mathf.Lerp(6f, 14f, m_Power), 0.55f, -Open, Closed, dt);
            }
        }

        static Vector4 Within(Vector4 v, float x, float y, float z, float w, Vector4 most) => new(
            Mathf.Clamp(v.x, x, most.x), Mathf.Clamp(v.y, y, most.y), Mathf.Clamp(v.z, z, most.z), Mathf.Clamp(v.w, w, most.w));

        /// <summary>A thing on a spring: pulled to <paramref name="to"/>, stopped at its limits.</summary>
        static float Swung(float at, ref float rate, float to, float swing, float damping, float least, float most, float dt)
        {
            rate += ((to - at) * swing * swing - rate * 2f * damping * swing) * dt;
            at += rate * dt;
            if (at >= least && at <= most) return at;
            rate *= -0.2f;
            return Mathf.Clamp(at, least, most);
        }

        static float Hash(float x) => Mathf.Repeat(Mathf.Sin(x) * 437.585f, 1f);

        /// <summary>The next of its own numbers, 0..1: the same for the same seed.</summary>
        float Roll01() => Hash(++m_Rolls * 12.9898f + m_Seed * 78.233f);
    }
}
