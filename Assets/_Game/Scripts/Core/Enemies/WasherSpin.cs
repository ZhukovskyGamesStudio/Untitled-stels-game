using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What a washing machine on wheels does this frame, as its body needs to know it.</summary>
    public struct WasherMotion
    {
        /// <summary>Forward speed, m/s (backwards: below 0), and turn, degrees a second (to the right: over 0).</summary>
        public float Speed, TurnRate;
        /// <summary>Shares 0..1: how far it is switched off, a stomp near it, how hard it pours.</summary>
        public float Off, Stomp, Pour;
    }

    /// <summary>
    /// How the polluter lives (pure: a state stepped by time). It is a machine in the middle of its washing: the drum tumbles one
    /// way, rests, tumbles the other; the wringer grinds at its rag by fits; the timer ticks round; its lens looks about; the
    /// open door and lid swing with the way it goes. When it pours it goes into its spin: the drum races, the whole body shakes
    /// on its springs, the lid claps. Switched off it all runs down. The limits are those
    /// <c>Tools/Blender/polluters/build.py</c> checks (SHAKE, DOOR, LID, LOOK), change them together.
    /// </summary>
    public sealed class WasherSpin
    {
        /// <summary>The model's (Tools/Blender/polluters/washer.py WHEEL_R, WHEELS), metres.</summary>
        public const float WheelRadius = 0.098f, HalfTrack = 0.288f;
        /// <summary>The most the body shakes (metres, degrees), its door and lid swing and its lens turns, degrees.</summary>
        public const float MaxShift = 0.004f, MaxTip = 1f, MaxDoor = 12f, MaxLid = 7f, MaxGaze = 9f;

        /// <summary>The washing: seconds it tumbles one way and rests; the drum's degrees a second washing and in its spin.</summary>
        const float Tumble = 5f, Rest = 1.4f, Wash = 230f, Spin = 900f;
        /// <summary>Its shaking, times a second: washing, in its spin; and how much of the most it is, washing.</summary>
        const float Slow = 3.1f, Fast = 8.3f, Hum = 0.16f;
        const float RunDown = 1.1f, SpinUp = 0.8f, Tick = 1.5f, LongestStep = 1f / 60f;

        readonly float m_Seed;
        float m_Clock, m_Shake, m_Power = 1f, m_DrumSpeed, m_DoorRate, m_LidRate, m_LastSpeed;
        bool m_Started;

        public WasherSpin(float seed) => m_Seed = seed;

        /// <summary>The body on its springs: metres off its place, degrees nose down and leaning to its left.</summary>
        public Vector3 Shift { get; private set; }
        public float Pitch { get; private set; }
        public float Roll { get; private set; }
        /// <summary>Degrees turned (within a turn): the drum and its pulley, the crank with the lower roller, the timer.</summary>
        public float Drum { get; private set; }
        public float Crank { get; private set; }
        public float Timer { get; private set; }
        /// <summary>Degrees from how they hang: the door further open, the lid further back (both: over 0).</summary>
        public float Door { get; private set; }
        public float Lid { get; private set; }
        /// <summary>The lens: degrees down and to the right.</summary>
        public Vector2 Gaze { get; private set; }
        /// <summary>How far the wheels of each side have rolled, degrees (kept within a turn).</summary>
        public float RolledLeft { get; private set; }
        public float RolledRight { get; private set; }
        /// <summary>0..1: how much of its power it has.</summary>
        public float Power => m_Power;

        public void Step(in WasherMotion m, float dt)
        {
            if (dt <= 0f) return;
            float turn = m.TurnRate * Mathf.Deg2Rad;
            RolledLeft = Mathf.Repeat(RolledLeft + (m.Speed + turn * HalfTrack) / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            RolledRight = Mathf.Repeat(RolledRight + (m.Speed - turn * HalfTrack) / WheelRadius * Mathf.Rad2Deg * dt, 360f);
            float push = m_Started ? Mathf.Clamp((m.Speed - m_LastSpeed) / dt, -6f, 6f) : 0f;
            m_LastSpeed = m.Speed;
            m_Started = true;
            for (float left = dt; left > 0f; left -= LongestStep) Live(m, push, Mathf.Min(left, LongestStep));
        }

        void Live(in WasherMotion m, float push, float dt)
        {
            m_Power = Mathf.MoveTowards(m_Power, 1f - m.Off, dt / (m.Off > 0f ? RunDown : SpinUp));
            m_Clock += dt * m_Power;

            float round = Tumble + Rest, at = Mathf.Repeat(m_Clock + m_Seed, round * 2f);
            float way = at < round ? 1f : -1f, into = at % round;
            float washing = into < Tumble ? 1f : 0f;
            float speed = Mathf.Lerp(way * washing * Wash, Spin, m.Pour) * m_Power;
            m_DrumSpeed = Mathf.MoveTowards(m_DrumSpeed, speed, dt * 700f);
            Drum = Mathf.Repeat(Drum + m_DrumSpeed * dt, 360f);
            // (the rag jams it: it turns by fits, and never gives up)
            float fit = Mathf.Max(0f, Mathf.Sin(m_Clock * 2.1f + m_Seed) + 0.35f * Mathf.Sin(m_Clock * 5.3f));
            Crank = Mathf.Repeat(Crank + Mathf.Lerp(95f * fit, 260f, m.Pour) * m_Power * dt, 360f);
            Timer = Mathf.Repeat(Mathf.Floor(m_Clock / Tick) * 6f, 360f);

            // shaken by its drum
            float turning = Mathf.Abs(m_DrumSpeed) / Wash;
            float hard = Mathf.Clamp01(Mathf.Max(Hum * Mathf.Min(turning, 1f), m.Pour * Mathf.Clamp01(Mathf.Abs(m_DrumSpeed) / Spin * 1.2f)) + m.Stomp * 0.6f);
            m_Shake = Mathf.Repeat(m_Shake + Mathf.Lerp(Slow, Fast, m.Pour) * dt, 1000f);
            float a = m_Shake * 2f * Mathf.PI;
            Shift = new Vector3(Mathf.Sin(a), 0.45f * Mathf.Abs(Mathf.Sin(a * 1.31f + 1f)), 0.6f * Mathf.Sin(a * 0.83f + 2f)) * (MaxShift * 0.8f * hard);
            Roll = MaxTip * hard * (0.75f * Mathf.Sin(a + 0.6f) + 0.25f * Mathf.Sin(a * 2.3f));
            Pitch = MaxTip * hard * 0.7f * Mathf.Sin(a * 0.83f + 2.9f);

            // the door and the lid hang loose: they swing on as it sets off, brakes and shakes
            Door = Swung(Door, ref m_DoorRate, 4.2f * m.Pour + push * -1.6f, 7f, 0.12f, hard * 260f * Mathf.Sin(a * 0.5f), MaxDoor, dt);
            Lid = Swung(Lid, ref m_LidRate, push * 0.8f, 13f, 0.10f, hard * 1100f * Mathf.Sin(a * 0.71f), MaxLid, dt);

            // looks about; when it pours, at what it does
            var look = m.Pour > 0.3f ? new Vector2(0.9f, 0f) : Glance(m_Clock * 0.45f + m_Seed);
            look = Vector2.Lerp(new Vector2(1f, 0.2f), look, m_Power);
            Gaze = Vector2.MoveTowards(Gaze, Vector2.ClampMagnitude(look, 1f) * (MaxGaze * 0.99f), dt * Mathf.Lerp(12f, 55f, m_Power));
        }

        /// <summary>A loose leaf on its hinge: pulled to where it hangs, struck by <paramref name="kick"/>, stopped hard at its limit.</summary>
        static float Swung(float at, ref float rate, float to, float swing, float damping, float kick, float most, float dt)
        {
            rate += ((to - at) * swing * swing - rate * 2f * damping * swing + kick) * dt;
            at += rate * dt;
            if (Mathf.Abs(at) <= most) return at;
            rate *= -0.35f;
            return Mathf.Clamp(at, -most, most);
        }

        /// <summary>Where it looks now, −1..1 down and to the right: another place each whole <paramref name="t"/>, straight ahead every third.</summary>
        static Vector2 Glance(float t)
        {
            float n = Mathf.Floor(t);
            if (Mathf.Repeat(n, 3f) < 0.5f) return Vector2.zero;
            return new Vector2(Mathf.Sin(n * 12.9898f) * 0.5f, Mathf.Sin(n * 78.233f)) * 0.95f;
        }
    }
}
