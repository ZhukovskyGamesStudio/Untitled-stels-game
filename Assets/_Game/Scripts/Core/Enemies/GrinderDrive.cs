using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the driller lives (pure: a state stepped by time): a cast-iron meat grinder on tracks, turned by a moped's engine. On its rounds
    /// the auger creeps and sticks each time an arm of the knife passes the plate; after someone it grinds fast and evenly and the hull
    /// shakes on its tracks; before a blow it rolls back while the auger races up, then lunges — rolling, hardly tipping — and the auger
    /// runs down by its own weight. Its lens looks about on a thin stalk that sways as the machine brakes. Switched off, the
    /// auger runs down and the heavy crank swings to its last place. The limits are those <c>Tools/Blender/drillers/grinder.py</c>
    /// checks (LOOK, WHIP, SHAKE, TIP_OVER), change them together.
    /// </summary>
    public sealed class GrinderDrive
    {
        /// <summary>The model's track (FRONT, REAR, THICK, LINKS, TEETH), how far each lies from the middle (TRACK_X), a small wheel's radius (SMALL_R), metres.</summary>
        public static readonly TrackPath Way = new(0.420f, 0.620f, 0.024f, 42, 18, 0.010f);
        public const float HalfTrack = 0.410f, RollerRadius = 0.088f;
        /// <summary>The most the lens turns and its stalk sways, degrees; the hull shakes, metres on each axis, and tips, degrees.</summary>
        public const float MaxGaze = 38f, MaxWhip = 5f, MaxShift = 0.005f, MaxTip = 1.3f;
        /// <summary>It rolls so far back before a blow and so far forward in it, metres.</summary>
        public const float Lunge = 0.28f;

        /// <summary>The auger, degrees a second: on its rounds, looking into something, after someone, in a blow.</summary>
        internal const float Creep = 75f, Search = 240f, Grind = 640f, Strike = 1500f;
        /// <summary>How fast it gains and loses speed, degrees a second each second: by the engine, before a blow, by its own weight.</summary>
        const float SpinUp = 700f, StrikeUp = 2800f, RunDown = 480f;
        /// <summary>Unpowered and slower than this the crank's weight moves it: its pull and what sticks, degrees a second each second.</summary>
        const float Loose = 130f, CrankPull = 330f, Stick = 150f;
        /// <summary>Where the crank hangs from straight down as the auger stands at 0, degrees the way it turns (the model's: up and to its left).</summary>
        const float CrankAt = 140f;
        /// <summary>The engine's small wheel turns so many times to one of the crank's (PULLEY_R - .006 to .0345).</summary>
        const float BeltRatio = 3.25f;
        const float PowerDown = 0.5f, PowerUp = 0.9f, LungeRate = 7f, SettleRate = 0.8f, CoastRate = 0.25f, LongestStep = 1f / 60f;

        readonly float m_Seed;
        float m_Clock, m_Shake, m_Power = 1f, m_Rate, m_LastSpeed, m_LastStart, m_LungeSpeed;
        float m_Pitch, m_PitchRate, m_Roll, m_RollRate, m_WhipX, m_WhipXRate, m_WhipZ, m_WhipZRate;
        bool m_Started;

        public GrinderDrive(float seed)
        {
            m_Seed = seed;
            Auger = Mathf.Repeat(seed * 31f, 360f);
        }

        /// <summary>The auger, the knife and the crank, and the engine's small wheel: degrees turned clockwise as seen from behind (within a turn).</summary>
        public float Auger { get; private set; }
        public float Pulley { get; private set; }
        /// <summary>How fast the auger turns, degrees a second.</summary>
        public float Rate => m_Rate;
        /// <summary>Metres the whole machine rolled forward out of its place in an attack.</summary>
        public float Rolled { get; private set; }
        /// <summary>The hull on its tracks: metres off its place, degrees nose down and leaning to its left.</summary>
        public Vector3 Shift { get; private set; }
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        /// <summary>The lens, degrees to the right, and its stalk's sway: degrees forward and to the left.</summary>
        public float Gaze { get; private set; }
        public Vector2 Whip { get; private set; }
        /// <summary>How far each track ran, metres (within its length), and its wheels turned, degrees (within a turn): the big ones, the small ones.</summary>
        public float TrackLeft { get; private set; }
        public float TrackRight { get; private set; }
        public Vector2 WheelsLeft { get; private set; }
        public Vector2 WheelsRight { get; private set; }
        /// <summary>0..1: how much of its power it has.</summary>
        public float Power => m_Power;
        /// <summary>Switched off, and all of it (but the tracks, if it is moved) came to rest.</summary>
        public bool Still { get; private set; }

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            float push = m_Started ? Mathf.Clamp((m.Velocity.z - m_LastSpeed) / dt, -5f, 5f) : 0f;
            m_LastSpeed = m.Velocity.z;
            m_Started = true;
            if (m.Start > m_LastStart + 0.3f)
            {
                // it noticed someone: a jolt through the iron
                m_PitchRate -= 24f;
                m_WhipXRate -= 70f;
                m_Rate += 170f * m_Power;
            }
            m_LastStart = m.Start;
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / LongestStep - 1e-3f));
            for (int i = 0; i < steps; i++) Live(m, push, dt / steps);
        }

        void Live(in MachineMotion m, float push, float dt)
        {
            bool off = m.Off > 0f, after = m.State is RobotState.Alerted or RobotState.Chase, seeks = m.State is RobotState.Suspicious or RobotState.Investigate;
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (off ? PowerDown : PowerUp));
            m_Clock += dt * m_Power;
            float strike = off ? 0f : m.Pose.Spin;

            float was = Rolled;
            Rolled = Mathf.MoveTowards(Rolled, m.Pose.Push * Lunge, dt * (m.Pose.Push != 0f ? LungeRate : off ? CoastRate : SettleRate));
            float own = (Rolled - was) / dt;
            push = Mathf.Clamp(push + Mathf.Clamp((own - m_LungeSpeed) / dt, -40f, 40f), -9f, 9f);
            m_LungeSpeed = own;
            Run(m.Velocity.z + own, m.TurnRate * Mathf.Deg2Rad, dt);

            float before = m_Rate;
            Turn(after ? Grind : seeks ? Search : Creep, strike, off, dt);
            float twist = (m_Rate - before) / dt;

            // the hull: its nose lifts as it sets off and dives as it brakes; it leans out of a turn and against the auger it turns
            float bend = m.Velocity.z * m.TurnRate * Mathf.Deg2Rad;
            Swing(ref m_Pitch, ref m_PitchRate, -push * 0.1f, 19f, 0.3f, 0f, MaxTip, dt);
            Swing(ref m_Roll, ref m_RollRate, Mathf.Clamp(bend * 0.12f + twist * 0.00025f, -0.8f, 0.8f), 16f, 0.3f, 0f, MaxTip, dt);
            float fast = Mathf.Clamp01(Mathf.Abs(m_Rate) / Strike);
            // (starting and dying the engine coughs)
            float hard = m_Power > 0f ? Mathf.Clamp01((0.12f + (after ? 0.33f : 0f) + 0.5f * fast) * m_Power + 1.2f * m_Power * (1f - m_Power)) : 0f;
            hard = Mathf.Clamp01(hard + m.Stomp * 0.5f);
            m_Shake = Mathf.Repeat(m_Shake + Mathf.Lerp(7f, 16f, fast) * dt, 1000f);
            float a = m_Shake * 2f * Mathf.PI;
            Shift = new Vector3(Mathf.Sin(a), 0.8f * Mathf.Abs(Mathf.Sin(a * 0.71f + 1f)), 0.6f * Mathf.Sin(a * 0.83f + 2f)) * (MaxShift * 0.8f * hard) + Vector3.down * (MaxShift * 0.7f * m.Stomp);
            Pitch = Mathf.Clamp(m_Pitch + 0.30f * hard * Mathf.Sin(a * 0.83f + 2.9f), -MaxTip, MaxTip);
            Roll = Mathf.Clamp(m_Roll + 0.45f * hard * Mathf.Sin(a + 0.6f), -MaxTip, MaxTip);

            Look(m, after, seeks, push, bend, hard, a, dt);
            Still = m_Power <= 0f && m_Rate == 0f && Rolled == 0f && m.Stomp <= 0f && m_PitchRate == 0f && m_RollRate == 0f && m_WhipXRate == 0f && m_WhipZRate == 0f && Gaze == OffGaze;
        }

        void Run(float speed, float turn, float dt)
        {
            float left = (speed + turn * HalfTrack) * dt, right = (speed - turn * HalfTrack) * dt;
            TrackLeft = Mathf.Repeat(TrackLeft + left, Way.Length);
            TrackRight = Mathf.Repeat(TrackRight + right, Way.Length);
            WheelsLeft = Wheels(WheelsLeft, left);
            WheelsRight = Wheels(WheelsRight, right);
        }

        static Vector2 Wheels(Vector2 at, float run) => new(
            Mathf.Repeat(at.x + run / Way.Radius * Mathf.Rad2Deg, 360f), Mathf.Repeat(at.y + run / RollerRadius * Mathf.Rad2Deg, 360f));

        void Turn(float drive, float strike, bool off, float dt)
        {
            if (off && m_Power <= 0f) RunOut(dt);
            else
            {
                // an arm of the knife bites as it passes the plate: slow, it nearly stops there and then slips on
                float into = Mathf.Repeat(Auger, 90f) / 90f, slow = 1f - Mathf.Clamp01(m_Rate / Search);
                float bite = Bump((into - 0.45f) / 0.17f), slip = Bump((into - 0.75f) / 0.2f);
                float to = Mathf.Lerp(drive * (1f - 0.85f * slow * bite + 0.6f * slow * slip), Strike, strike) * m_Power;
                m_Rate = Mathf.MoveTowards(m_Rate, to, dt * (to < m_Rate ? RunDown : strike > 0f ? StrikeUp : SpinUp));
            }
            Auger = Mathf.Repeat(Auger + m_Rate * dt, 360f);
            Pulley = Mathf.Repeat(Pulley + m_Rate * BeltRatio * dt, 360f);
        }

        /// <summary>Nothing drives it: it runs down, over the top a last time or not, and the crank swings to where it sticks.</summary>
        void RunOut(float dt)
        {
            if (m_Rate > Loose)
            {
                m_Rate = Mathf.Max(Loose, m_Rate - RunDown * dt);
                return;
            }
            float pull = -CrankPull * Mathf.Sin((Auger + CrankAt) * Mathf.Deg2Rad);
            float rate = m_Rate + pull * dt;
            m_Rate = Mathf.MoveTowards(rate, 0f, Stick * dt);
            if (Mathf.Abs(m_Rate) < 3f && Mathf.Abs(pull) < Stick) m_Rate = 0f;
        }

        const float OffGaze = 13f;

        void Look(in MachineMotion m, bool after, bool seeks, float push, float bend, float hard, float a, float dt)
        {
            float to = after ? 0f : seeks ? Glance(m_Clock * 0.95f + m_Seed) * 30f : Glance(m_Clock * 0.42f + m_Seed) * 36f;
            to = m_Power > 0f ? Mathf.Clamp(to + Mathf.Clamp(m.TurnRate * 0.12f, -12f, 12f), -MaxGaze, MaxGaze) : OffGaze;
            float rate = m_Power <= 0f ? 14f : after ? 260f : seeks ? 120f : 62f;
            Gaze = Mathf.MoveTowards(Gaze, to, rate * dt);
            // (a weight on a thin rod: it stays behind as the machine sets off, goes on as it brakes, and trembles with the hull)
            float hangs = m_Power > 0f ? 0f : 2.2f;
            Swing(ref m_WhipX, ref m_WhipXRate, Mathf.Clamp(hangs - push * 0.7f, -4f, 4f), 15f, 0.10f, hard * 330f * Mathf.Sin(a * 0.31f), MaxWhip, dt);
            Swing(ref m_WhipZ, ref m_WhipZRate, Mathf.Clamp(bend * 0.9f, -3f, 3f), 17f, 0.10f, hard * 260f * Mathf.Sin(a * 0.37f + 1f), MaxWhip, dt);
            Whip = new Vector2(m_WhipX, m_WhipZ);
        }

        /// <summary>What springs back to <paramref name="to"/> (<paramref name="swing"/> radians a second), struck by <paramref name="kick"/>, and is stopped at its limit; near its place and slow it stands.</summary>
        static void Swing(ref float at, ref float rate, float to, float swing, float damping, float kick, float most, float dt)
        {
            if (kick == 0f && Mathf.Abs(at - to) < 0.01f && Mathf.Abs(rate) < 0.2f)
            {
                (at, rate) = (to, 0f);
                return;
            }
            rate += ((to - at) * swing * swing - rate * 2f * damping * swing + kick) * dt;
            at += rate * dt;
            if (Mathf.Abs(at) <= most) return;
            rate *= -0.3f;
            at = Mathf.Clamp(at, -most, most);
        }

        /// <summary>1 at 0, down to 0 at −1 and 1, smooth.</summary>
        static float Bump(float x)
        {
            float t = Mathf.Max(0f, 1f - x * x);
            return t * t;
        }

        /// <summary>Where it looks, −1..1: another place each whole <paramref name="t"/>, straight ahead every third.</summary>
        static float Glance(float t)
        {
            float n = Mathf.Floor(t);
            return Mathf.Repeat(n, 3f) < 0.5f ? 0f : Mathf.Sin(n * 78.233f);
        }
    }
}
