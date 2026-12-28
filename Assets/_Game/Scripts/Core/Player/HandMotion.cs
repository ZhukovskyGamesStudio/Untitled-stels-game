using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How a person's hand moves in time (pure, tested): a reach is fast in its middle and slow at both ends (the
    /// minimum-jerk profile, Flash and Hogan 1985), takes longer the farther and the finer the place (Fitts' law), falls a
    /// little short and is brought on by a small second move; a hand held before the eyes trails behind a turning head
    /// and rises and falls with the breath.
    /// </summary>
    public static class HandMotion
    {
        /// <summary>The share of the way done at <paramref name="s"/> (0…1) of the time: 10s³ − 15s⁴ + 6s⁵ — no jolt at either end.</summary>
        public static float MinJerk(float s)
        {
            s = Mathf.Clamp01(s);
            return s * s * s * (10f + s * (-15f + 6f * s));
        }

        /// <summary>The speed of <see cref="MinJerk"/> (the share of the way a share of the time): 30s²(1 − s)², 1.875 at the middle.</summary>
        public static float MinJerkSpeed(float s)
        {
            if (s <= 0f || s >= 1f) return 0f;
            float k = s * (1f - s);
            return 30f * k * k;
        }

        /// <summary>
        /// Fitts' law for an arm (Shannon's form): <see cref="FittsStart"/> + <see cref="FittsPerBit"/> · log₂(distance /
        /// width + 1) seconds, at an everyday pace (not a lab's "as fast as you can") — a touch on a key 2 cm wide half a metre
        /// away takes 0.75 s, a hand put on a table top 0.5 s.
        /// </summary>
        public const float FittsStart = 0.18f, FittsPerBit = 0.12f;

        /// <summary>How long a hand takes to go <paramref name="distance"/> metres to a place <paramref name="width"/> metres wide.</summary>
        public static float Duration(float distance, float width)
        {
            if (distance <= 0f) return 0f;
            return FittsStart + FittsPerBit * Mathf.Log(distance / Mathf.Max(width, 1e-3f) + 1f, 2f);
        }

        /// <summary>
        /// How fast the body bends to help a hand: the hips go down at <see cref="DropSpeed"/> metres a second, the trunk
        /// bows at <see cref="BowSpeed"/> degrees a second (on average over the move) — a body is heavier than an arm.
        /// </summary>
        public const float DropSpeed = 0.8f, BowSpeed = 110f;

        /// <summary>How long a reach takes when the body goes down <paramref name="drop"/> metres and bows <paramref name="bow"/> degrees for it (both at once).</summary>
        public static float BodyTime(float drop, float bow) =>
            drop <= 0f && bow <= 0f ? 0f : FittsStart + Mathf.Max(drop / DropSpeed, bow / BowSpeed);

        /// <summary>
        /// A reach is two moves (the primary one falls short: Meyer et al. 1988): the first takes the hand <see cref="Primary"/>
        /// of the way in <see cref="PrimaryTime"/> of the time, the second, overlapping it, brings it the rest in <see cref="ClosingTime"/>.
        /// </summary>
        public const float Primary = 0.96f, PrimaryTime = 0.82f, ClosingTime = 0.35f;

        /// <summary>The share of a reach's way done at <paramref name="s"/> (0…1) of its time: the primary move and the closing one.</summary>
        public static float Reach(float s)
        {
            if (s >= 1f) return 1f;
            float first = MinJerk(s / PrimaryTime);
            float second = MinJerk((s - (1f - ClosingTime)) / ClosingTime);
            return Primary * first + (1f - Primary) * second;
        }

        /// <summary>
        /// How much of a way's stand-off (<see cref="Path.Off"/>) the hand has at <paramref name="s"/> of its time: none at
        /// the start, all of it as the primary move ends, none again when the closing move is done — the primary move aims
        /// off the surface and the closing one comes in along its normal, as a finger comes onto a key.
        /// </summary>
        public static float Hover(float s)
        {
            if (s <= 0f || s >= 1f) return 0f;
            return MinJerk(s / PrimaryTime) * (1f - MinJerk((s - (1f - ClosingTime)) / ClosingTime));
        }

        /// <summary>
        /// A hand's way from where it is (moving at <see cref="Speed"/>) to <see cref="To"/>: <see cref="At"/> gives the place
        /// <see cref="Time"/> seconds in. A way started while the hand still moves carries its speed into the new one
        /// (a quintic from the place and the speed it has to the place at rest), so a hand that changes its mind halfway
        /// bends its way, it does not stop dead.
        /// </summary>
        public struct Path
        {
            public Vector3 From, Speed, To;
            /// <summary>Where the primary move aims off the place (out of a surface along its normal: <see cref="Hover"/>).</summary>
            public Vector3 Off;
            public float Length, Time;

            /// <summary>A way for a hand at <paramref name="from"/> moving at <paramref name="speed"/> (m/s) to a place <paramref name="width"/> metres wide, aiming <paramref name="off"/> off it first.</summary>
            public static Path Start(Vector3 from, Vector3 speed, Vector3 to, float width, Vector3 off = default) =>
                new() { From = from, Speed = speed, To = to, Off = off, Length = Mathf.Max(Duration((to - from).magnitude, width), MinTime), Time = 0f };

            /// <summary>The share of its time gone (0…1).</summary>
            public float Done => Length > 0f ? Mathf.Clamp01(Time / Length) : 1f;

            /// <summary>Where the hand is now.</summary>
            public Vector3 At
            {
                get
                {
                    float s = Done;
                    // the speed it came with dies away like a quintic's start, the way itself goes by the reach's two moves
                    float carry = s * (1f - s) * (1f - s) * (1f - s) * (1f + 3f * s);
                    return From + (To - From) * Reach(s) + Speed * (Length * carry) + Off * Hover(s);
                }
            }
        }

        /// <summary>The shortest way, seconds: a hand moved a few millimetres still takes a moment.</summary>
        public const float MinTime = 0.12f;

        /// <summary>
        /// How fast a hand held before the eyes follows the head's turn: half the gap closed in <see cref="TrailHalf"/>
        /// seconds, never more than <see cref="TrailMost"/> degrees behind — the arm's weight, not a thing glued to the eyes.
        /// </summary>
        public const float TrailHalf = 0.045f, TrailMost = 10f;

        /// <summary>The hand's own turn trailing the view's <paramref name="view"/> after <paramref name="dt"/> seconds.</summary>
        public static Quaternion Trail(Quaternion hand, Quaternion view, float dt)
        {
            if (dt <= 0f) return hand;
            float k = 1f - Mathf.Pow(0.5f, dt / TrailHalf);
            var now = Quaternion.Slerp(hand, view, k);
            float behind = Quaternion.Angle(now, view);
            return behind > TrailMost ? Quaternion.Slerp(view, now, TrailMost / behind) : now;
        }

        /// <summary>A hand on its way goes round its owner's eyes no nearer than this, metres, turning off its way over the last <see cref="EyesEase"/> before it.</summary>
        public const float EyesClear = 0.32f;
        const float EyesEase = 0.06f;
        /// <summary>A hand let go right before the eyes is out there after this share of its way back.</summary>
        const float EyesOut = 0.4f;

        /// <summary>
        /// Where a hand on its way at <paramref name="at"/> to <paramref name="to"/> is drawn, its owner looking from
        /// <paramref name="eyes"/>: as far from them as a hand passes (straight through the view, it was cut open by it, a glove
        /// seen from the inside) — or as the place itself, if that is nearer; let go of such a place (<paramref name="back"/>: the
        /// share of the way back gone) it goes out to there first.
        /// </summary>
        public static Vector3 RoundEyes(Vector3 at, Vector3 to, Vector3 eyes, float size, float back = 0f)
        {
            var off = at - eyes;
            float far = off.magnitude, ease = EyesEase * size, clear = Mathf.Min(EyesClear * size, (to - eyes).magnitude - ease);
            clear = Mathf.Lerp(clear, EyesClear * size, MinJerk(back / EyesOut));
            if (far >= clear + ease || far < 1e-4f) return at;
            float over = Mathf.Max(0f, far - (clear - ease));
            return eyes + off * ((clear + over * over / (4f * ease)) / far);
        }

        /// <summary>A breath, seconds (15 a minute at rest); how far a held hand rises with it, metres, and tips, degrees.</summary>
        public const float BreathTime = 4f, BreathRise = 0.004f, BreathTip = 0.4f;

        /// <summary>How far a held hand is lifted (metres, up) and tipped back (degrees) by the breath at <paramref name="time"/>: a slow in, a slower out.</summary>
        public static void Breath(float time, out float rise, out float tip)
        {
            float s = time / BreathTime % 1f;
            // in over the first 40 % of a breath, out over the rest
            float k = s < 0.4f ? MinJerk(s / 0.4f) : 1f - MinJerk((s - 0.4f) / 0.6f);
            rise = BreathRise * k;
            tip = BreathTip * k;
        }
    }
}
