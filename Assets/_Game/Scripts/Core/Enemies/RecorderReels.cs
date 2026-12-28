using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// How the listener's tape recorder runs (pure: a state stepped by time) — what it hears can be told by its reels alone.
    /// Nobody about: it plays, slow and a little uneven. Something heard: it stops, jerks the tape back, plays that place
    /// again, over and over. Someone noticed: the tape flies back, screaming up. A blow: the brakes bite and the reels stand
    /// dead till it has landed. Switched off, the two run down each in its own time. The reel with less tape on it always
    /// turns faster: both feed one tape.
    /// </summary>
    public sealed class RecorderReels
    {
        /// <summary>The tape wound on each reel, metres of radius (Tools/Blender/listeners/recorder.py PACKS).</summary>
        public const float Full = 0.080f, Thin = 0.058f;
        /// <summary>The most a reel rocks on its stretched tape when it is braked or knocked, degrees.</summary>
        public const float MaxRock = 8f;

        /// <summary>The tape's speed, m/s, on (from the full reel to the thin one) or back (below 0).</summary>
        const float Play = 0.095f, Again = 0.19f, Back = -0.34f, Rewind = -2.2f;
        /// <summary>How fast the full reel gathers speed for each, degrees a second in a second; the thin, light one is quicker by as much as it turns faster.</summary>
        const float Gently = 130f, Halts = 480f, Snatches = 2200f, ScreamsUp = 1000f, Brakes = 14000f;
        /// <summary>Something heard: seconds it stands, jerks back and stands again; then it plays, and after a round it does it all again.</summary>
        const float Holds = 0.75f, Jerks = 0.42f, Waits = 0.38f, Round = 5.2f;
        const float Stretch = 26f, Settles = 0.17f, Given = 0.12f, LongestStep = 1f / 60f;

        enum Does { Plays, Listens, Flies, Stands }

        readonly float m_Seed;
        Reel m_A, m_B;
        Does m_Does;
        float m_Since, m_Clock, m_Start, m_Stomp;

        struct Reel
        {
            public float At, Rate, Rock, RockRate;

            public readonly float Shown => Mathf.Repeat(At + Rock, 360f);
            public readonly bool Still => Rate == 0f && Rock == 0f && RockRate == 0f;

            /// <summary>Towards a speed; its loss of speed pulls at the tape, the tape pulls it back.</summary>
            public void Drive(float to, float pull, float dt)
            {
                if (Mathf.Abs(to) < Mathf.Abs(Rate)) pull = Mathf.Max(pull, Mathf.Abs(Rate) * 4f); // (it slows no worse than it spins)
                float was = Rate;
                Rate = Mathf.MoveTowards(Rate, to, pull * dt);
                RockRate += (Rate - was) * Given;
                Turn(dt);
            }

            /// <summary>No motor: its own bearing slows it, harder on one side of its turn than on the other.</summary>
            public void RunDown(float rub, float drag, float dt)
            {
                Rate = Mathf.MoveTowards(Rate, 0f, (rub + drag * Mathf.Abs(Rate)) * (1f + 0.4f * Mathf.Cos(At * Mathf.Deg2Rad)) * dt);
                Turn(dt);
            }

            void Turn(float dt)
            {
                At = Mathf.Repeat(At + Rate * dt, 360f);
                RockRate -= (Rock * Stretch * Stretch + RockRate * 2f * Settles * Stretch) * dt;
                Rock += RockRate * dt;
                if (Mathf.Abs(Rock) > MaxRock)
                {
                    Rock = Mathf.Clamp(Rock, -MaxRock, MaxRock);
                    RockRate = 0f;
                }
                if (Mathf.Abs(Rock) < 0.01f && Mathf.Abs(RockRate) < 0.3f) Rock = RockRate = 0f;
            }
        }

        public RecorderReels(float seed)
        {
            m_Seed = seed;
            m_A.At = Mathf.Repeat(seed * 47f, 360f);
            m_B.At = Mathf.Repeat(seed * 113f, 360f);
        }

        /// <summary>Degrees each reel is turned (within a turn), over 0 the way it plays: the full one it plays from, the thin one it plays to.</summary>
        public float TurnA => m_A.Shown;
        public float TurnB => m_B.Shown;
        /// <summary>How fast they wind now, degrees a second.</summary>
        public float RateA => m_A.Rate;
        public float RateB => m_B.Rate;
        /// <summary>Switched off and run down: nothing of it moves.</summary>
        public bool Still { get; private set; }

        public void Step(in MachineMotion m, float dt)
        {
            if (dt <= 0f) return;
            // (startled or stomped by: the reels jump on their tape)
            float knock = Mathf.Max(m.Start - m_Start - 0.3f, 0f) * 230f + Mathf.Max(m.Stomp - m_Stomp - 0.3f, 0f) * 160f;
            m_Start = m.Start;
            m_Stomp = m.Stomp;
            Still &= m.Off > 0f && knock <= 0f;
            if (Still) return;
            m_A.RockRate += knock;
            m_B.RockRate -= knock * 0.7f;
            for (float left = dt; left > 0f; left -= LongestStep) Live(m, Mathf.Min(left, LongestStep));
            Still = m.Off > 0f && m_A.Still && m_B.Still;
        }

        void Live(in MachineMotion m, float dt)
        {
            m_Clock += dt;
            if (m.Off > 0f)
            {
                m_Since = 0f;
                m_A.RunDown(26f, 0.8f, dt);
                m_B.RunDown(130f, 1.7f, dt);
                return;
            }
            var does = Mathf.Abs(m.Pose.Swing) > 0.02f ? Does.Stands
                : m.State is RobotState.Alerted or RobotState.Chase ? Does.Flies
                : m.State is RobotState.Investigate or RobotState.Suspicious ? Does.Listens
                : Does.Plays;
            m_Since = does == m_Does ? m_Since + dt : 0f;
            m_Does = does;
            var (tape, pull) = does switch
            {
                Does.Stands => (0f, Brakes),
                Does.Flies => (Rewind, ScreamsUp),
                Does.Listens => Listens(m_Since),
                _ => (Play, Gently),
            };
            // it drags: the motor hunts, the full reel's bent cheek rubs once a turn
            float hunts = tape > 0f ? 1f + 0.06f * Mathf.Sin(m_Clock * 1.3f + m_Seed) + 0.03f * Mathf.Sin(m_Clock * 4.1f) : 1f;
            float rubs = tape > 0f ? 1f - 0.22f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(m_A.At * Mathf.Deg2Rad)), 6f) : 1f;
            m_A.Drive(tape * hunts * rubs / Full * Mathf.Rad2Deg, pull, dt);
            m_B.Drive(tape * hunts / Thin * Mathf.Rad2Deg, pull * (Full / Thin), dt);
        }

        (float, float) Listens(float since)
        {
            float t = Mathf.Repeat(since, Round + Mathf.Repeat(m_Seed, 1f));
            if (t < Holds) return (0f, Halts);
            if (t < Holds + Jerks) return (Back, Snatches);
            return t < Holds + Jerks + Waits ? (0f, Snatches) : (Again, Halts);
        }
    }
}
