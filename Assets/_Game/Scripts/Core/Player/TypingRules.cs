using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// Two hands on a keyboard (pure, tested): each finger over its own keys, one of them down at a time, now the left hand
    /// and now the right, in bursts with a pause to read the screen between them. By time alone, no random numbers: every
    /// peer sees the same hands.
    /// </summary>
    public static class TypingRules
    {
        /// <summary>Keys a second in a burst, and a burst and the pause after it, seconds.</summary>
        public const float KeysPerSecond = 6.5f, Burst = 1.5f, Pause = 1.1f;
        /// <summary>The share of a key's time its finger takes down and up again.</summary>
        const float StrokeShare = 1.3f;

        /// <summary>One hand on the keys now.</summary>
        public struct Hand
        {
            /// <summary>How far the wrist has gone off its home place with the finger's reach, −1…1 along the keyboard and across it (away from the person).</summary>
            public Vector2 Off;
            /// <summary>Which finger goes down (1 index … 4 little) and how far, 0…1.</summary>
            internal int Finger;
            public float Down;
        }

        /// <summary>Typing (not reading the screen) at a time; <paramref name="busy"/>: without pauses.</summary>
        public static bool Types(float time, bool busy) => busy || Mathf.Repeat(time, Burst + Pause) < Burst;

        /// <summary>A hand at <paramref name="time"/> seconds at the keyboard.</summary>
        public static Hand At(float time, bool left, bool busy)
        {
            var hand = new Hand { Finger = 1 };
            float t = Mathf.Max(0f, time) * KeysPerSecond;
            int now = Mathf.FloorToInt(t);
            // this key or the one before it (a finger is on its way up while the next goes down)
            for (int k = now; k >= Mathf.Max(0, now - 1); k--)
            {
                if (IsLeft(k) != left || !Types(k / KeysPerSecond, busy)) continue;
                float s = (t - k) / StrokeShare;
                if (s >= 1f) continue;
                hand.Finger = FingerOf(k);
                hand.Down = Mathf.Sin(s * Mathf.PI);
                hand.Down *= hand.Down;
                break;
            }
            hand.Off = Drift(time, left) * (Types(time, busy) ? 1f : Still);
            return hand;
        }

        /// <summary>The wrist drifts after its fingers: a slow, even sway between the rows.</summary>
        static Vector2 Drift(float time, bool left)
        {
            float drift = time * 1.7f + (left ? 0f : 2.1f);
            return new Vector2(Mathf.Sin(drift), Mathf.Sin(drift * 1.31f + 0.7f));
        }

        /// <summary>The share of the sway left while no key is typed.</summary>
        const float Still = 0.35f;

        /// <summary>A key's stroke of a resting hand, down and up, seconds.</summary>
        public const float StrokeTime = StrokeShare / KeysPerSecond;

        /// <summary>A hand that lies on the keys while one reads the screen, its index finger pressing one now and then: <paramref name="since"/> seconds ago the last time.</summary>
        public static Hand Resting(float time, bool left, float since)
        {
            var hand = new Hand { Finger = 1, Off = Drift(time, left) * Still };
            if (since < 0f || since >= StrokeTime) return hand;
            hand.Down = Mathf.Sin(since / StrokeTime * Mathf.PI);
            hand.Down *= hand.Down;
            return hand;
        }

        /// <summary>The key pressed again <paramref name="since"/> seconds after the last time: from when on its stroke runs — the finger still on its way up goes down again from where it is.</summary>
        public static float Again(float since) => since >= StrokeTime ? 0f : Mathf.Min(since, StrokeTime - since);

        /// <summary>The shape of a hand on the keys: the fingers bent over them, the one that types a little further down.</summary>
        public static HandShape Shape(Hand hand)
        {
            float Curl(int finger) => Rest + (finger == hand.Finger ? Stroke * hand.Down : 0f);
            return new HandShape(Curl(1), Curl(2) + 0.03f, Curl(3) + 0.02f, Curl(4) - 0.03f, 0.3f, 0.35f, 0.25f);
        }

        /// <summary>How bent the fingers lie over the keys, and how much further one goes down on its key (curls of a <see cref="HandShape"/>).</summary>
        const float Rest = 0.36f, Stroke = 0.12f;

        /// <summary>Which hand has the <paramref name="n"/>-th key: mostly in turns, now and then two in a row.</summary>
        static bool IsLeft(int n) => (Mathf.FloorToInt(Mathf.Repeat(n * 0.754878f + 0.31f, 1f) * 10f) < 2 ? n / 2 : n) % 2 == 0;

        /// <summary>Which finger has it: the index and the middle one more often than the outer two.</summary>
        static int FingerOf(int n)
        {
            float a = Mathf.Repeat(n * 0.618034f, 1f);
            return a < 0.38f ? 1 : a < 0.68f ? 2 : a < 0.88f ? 3 : 4;
        }
    }
}
