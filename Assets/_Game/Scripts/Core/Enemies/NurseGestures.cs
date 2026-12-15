using Stealth.Level;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>What the nurse's body is up to, for her gestures (<see cref="NurseGestures"/>).</summary>
    public enum GestureAct : byte { Idle, Ride, Chase, Fight, Drag }

    /// <summary>
    /// One moment of the nurse's gestures on top of what every robot does (lean into speed, startle, attacks): the body
    /// about the wheel's contact, and where each hand goes — in the model's space (front +Z, her left −X: the arm she
    /// drags with and swings the hammer with; her right +X: the syringe), with the elbow's hint and how far the gesture
    /// takes the arm from where it is modelled (0: as modelled).
    /// </summary>
    public struct Gesture
    {
        /// <summary>Degrees: forward, to her right side down, turned to her left.</summary>
        public float Pitch, Roll, Yaw;
        /// <summary>Metres along the model's X.</summary>
        public float Sway;
        public Vector3 LeftHand, LeftElbow, RightHand, RightElbow;
        public float LeftWeight, RightWeight;

        /// <summary><paramref name="a"/> to <paramref name="b"/> by <paramref name="w"/>: a hand that only one of them moves comes from or goes to where it is modelled.</summary>
        public static Gesture Blend(Gesture a, Gesture b, float w)
        {
            w = Mathf.Clamp01(w);
            return new Gesture
            {
                Pitch = Mathf.Lerp(a.Pitch, b.Pitch, w), Roll = Mathf.Lerp(a.Roll, b.Roll, w), Yaw = Mathf.Lerp(a.Yaw, b.Yaw, w),
                Sway = Mathf.Lerp(a.Sway, b.Sway, w),
                LeftHand = a.LeftWeight <= 0f ? b.LeftHand : b.LeftWeight <= 0f ? a.LeftHand : Vector3.Lerp(a.LeftHand, b.LeftHand, w),
                LeftElbow = a.LeftWeight <= 0f ? b.LeftElbow : b.LeftWeight <= 0f ? a.LeftElbow : Vector3.Lerp(a.LeftElbow, b.LeftElbow, w),
                RightHand = a.RightWeight <= 0f ? b.RightHand : b.RightWeight <= 0f ? a.RightHand : Vector3.Lerp(a.RightHand, b.RightHand, w),
                RightElbow = a.RightWeight <= 0f ? b.RightElbow : b.RightWeight <= 0f ? a.RightElbow : Vector3.Lerp(a.RightElbow, b.RightElbow, w),
                LeftWeight = Mathf.Lerp(a.LeftWeight, b.LeftWeight, w), RightWeight = Mathf.Lerp(a.RightWeight, b.RightWeight, w),
            };
        }
    }

    /// <summary>
    /// The renegade nurse's gestures (pure): three ways of each thing she does — waiting (a hand on her hip, a look at her
    /// syringe, a slow sway), riding (arms easy, out for balance, a hand on her hip), chasing (needle first, syringe high,
    /// wagging a finger of a needle), squaring up to a servant robot (the hammer on her shoulder, raised, twirled) and
    /// dragging a body (pulling, looking back, the syringe up) — and three ways of each blow (<see cref="StrikeArc"/>).
    /// Times in seconds of the robot's own clock; the numbers are the model's (nurse.py: shoulders at ±0.2, 1.4).
    /// </summary>
    public static class NurseGestures
    {
        public const int Variants = 3;

        /// <summary>Where a hand rests on her hip (her left; her right mirrored).</summary>
        static readonly Vector3 LeftHip = new(-0.15f, 1.03f, -0.02f);
        /// <summary>A hand on the hip holds its elbow out and back.</summary>
        static readonly Vector3 LeftHipElbow = new(-0.4f, 1.2f, -0.12f);

        /// <summary>
        /// What she is up to: dragging before all, then a quarrel with a robot, a chase, riding, waiting. Riding starts
        /// above 0.45 m/s and ends below 0.25 (<paramref name="was"/>), so a slow roll does not flicker between the two.
        /// </summary>
        public static GestureAct ActOf(RobotState state, float speed, bool armed, bool dragging, GestureAct was) =>
            dragging ? GestureAct.Drag
            : armed ? GestureAct.Fight
            : state is RobotState.Chase or RobotState.Alerted ? GestureAct.Chase
            : speed > (was == GestureAct.Ride ? 0.25f : 0.45f) ? GestureAct.Ride
            : GestureAct.Idle;

        /// <summary>Which way of it this time: the robot's seed and how many times it has changed what it does.</summary>
        public static int VariantOf(int seed, int count) => (int)((uint)LevelRandom.Mix(seed, count, 0x4E47) % Variants);

        static Vector3 Mirror(Vector3 v) => new(-v.x, v.y, v.z);

        /// <summary>
        /// Her own pose switched off (hacked), in place of every robot's sag forward (the user, 2026-12-15: «sad and
        /// provocative»): her head bowed, the free hand raised to her cheek, the syringe hand on her hip, the body leaning
        /// towards the raised hand with the hip pushed out the other way.
        /// </summary>
        public static Gesture Off
        {
            get
            {
                var g = new Gesture { Pitch = 13f, Roll = -7f, Yaw = 9f, Sway = 0.03f };
                Left(ref g, new Vector3(-0.07f, 1.5f, 0.17f), new Vector3(-0.3f, 1.22f, 0.16f));
                Right(ref g, Mirror(LeftHip), Mirror(LeftHipElbow));
                return g;
            }
        }

        /// <summary>The gesture of <paramref name="act"/> in its <paramref name="variant"/> at time <paramref name="t"/>, riding at <paramref name="speed"/> m/s.</summary>
        public static Gesture Pose(GestureAct act, int variant, float t, float speed)
        {
            float s = Mathf.Clamp01(speed / 2.5f);
            var g = new Gesture();
            switch (act)
            {
                case GestureAct.Idle:
                    if (variant == 0)
                    {
                        // balancing on her wheel, a hand on her hip
                        g.Pitch = Mathf.Sin(t * Mathf.PI * 2f / 3.2f) * 2.5f;
                        g.Roll = Mathf.Sin(t * 0.9f) * 1.5f;
                        Left(ref g, LeftHip, LeftHipElbow);
                        Right(ref g, new Vector3(0.24f, 1.25f + Mathf.Sin(t * 1.3f) * 0.02f, 0.27f), new Vector3(0.3f, 1.12f, 0.02f));
                    }
                    else if (variant == 1)
                    {
                        // she lifts the syringe to her eye, flicks it twice with her other hand, lowers it
                        float p = Mathf.Repeat(t, 7f) / 7f;
                        float up = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.25f, p)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 0.9f, p)));
                        float flick = Mathf.InverseLerp(0.3f, 0.6f, p) > 0f && p < 0.6f ? Mathf.Abs(Mathf.Sin((p - 0.3f) / 0.3f * Mathf.PI * 2f)) : 0f;
                        g.Pitch = -2f * up;
                        Right(ref g, Vector3.Lerp(new Vector3(0.24f, 1.25f, 0.27f), new Vector3(0.1f, 1.5f, 0.3f), up), new Vector3(0.34f, 1.25f, 0.05f));
                        Left(ref g, Vector3.Lerp(new Vector3(-0.25f, 0.88f, 0.04f), new Vector3(0.0f, 1.44f + flick * 0.05f, 0.3f), up),
                            new Vector3(-0.32f, 1.15f, 0.15f));
                        g.LeftWeight = up;
                    }
                    else
                    {
                        // a slow sway of the hips, the free hand loose, the syringe turning
                        g.Roll = Mathf.Sin(t * 1.2f) * 4f;
                        g.Yaw = Mathf.Sin(t * 0.6f) * 7f;
                        g.Sway = Mathf.Sin(t * 1.2f) * 0.02f;
                        Left(ref g, new Vector3(-0.25f, 0.88f, 0.04f + Mathf.Sin(t * 1.2f + 1f) * 0.06f), new Vector3(-0.26f, 1.12f, -0.02f));
                        Right(ref g, new Vector3(0.24f + Mathf.Cos(t * 1.7f) * 0.03f, 1.27f, 0.27f + Mathf.Sin(t * 1.7f) * 0.03f), new Vector3(0.3f, 1.12f, 0.02f));
                    }
                    break;

                case GestureAct.Ride:
                    if (variant == 0)
                    {
                        // easy: the free arm swings with her speed
                        g.Roll = Mathf.Sin(t * 1.5f) * 2f;
                        Left(ref g, new Vector3(-0.25f, 0.88f, 0.04f + Mathf.Sin(t * 2.4f) * 0.09f * s), new Vector3(-0.26f, 1.12f, -0.02f));
                    }
                    else if (variant == 1)
                    {
                        // weaving, the free arm out for balance
                        g.Roll = Mathf.Sin(t * 1.9f) * 5f;
                        g.Yaw = Mathf.Sin(t * 1.9f - 0.5f) * 6f;
                        Left(ref g, new Vector3(-0.5f, 1.2f + Mathf.Sin(t * 1.9f) * 0.04f, 0.06f), new Vector3(-0.38f, 1.35f, -0.05f));
                    }
                    else
                    {
                        // gliding, a hand on her hip
                        g.Pitch = 2f;
                        g.Roll = Mathf.Sin(t * 1.3f) * 3f;
                        Left(ref g, LeftHip, LeftHipElbow);
                    }
                    break;

                case GestureAct.Chase:
                    if (variant == 0)
                    {
                        // needle first, the free arm back
                        g.Pitch = 6f;
                        Right(ref g, new Vector3(0.16f, 1.3f, 0.5f), new Vector3(0.36f, 1.3f, 0.1f));
                        Left(ref g, new Vector3(-0.3f, 1.0f, -0.25f), new Vector3(-0.3f, 1.2f, 0.05f));
                    }
                    else if (variant == 1)
                    {
                        // the syringe held high, the free hand reaching for her patient
                        g.Pitch = 4f;
                        Right(ref g, new Vector3(0.22f, 1.74f, 0.12f), new Vector3(0.42f, 1.55f, 0.0f));
                        Left(ref g, new Vector3(-0.17f, 1.25f, 0.46f), new Vector3(-0.36f, 1.25f, 0.12f));
                    }
                    else
                    {
                        // wagging the needle at them, a hand on her hip
                        g.Pitch = 5f;
                        g.Roll = Mathf.Sin(t * 3f) * 3f;
                        Right(ref g, new Vector3(0.2f + Mathf.Sin(t * 6f) * 0.08f, 1.36f, 0.42f), new Vector3(0.38f, 1.25f, 0.08f));
                        Left(ref g, LeftHip, LeftHipElbow);
                    }
                    break;

                case GestureAct.Fight:
                    if (variant == 0)
                    {
                        // the hammer on her shoulder, the needle at the robot
                        g.Pitch = 3f;
                        Left(ref g, new Vector3(-0.16f, 1.5f, -0.04f), new Vector3(-0.42f, 1.3f, 0.12f));
                        Right(ref g, new Vector3(0.16f, 1.3f, 0.46f), new Vector3(0.36f, 1.3f, 0.1f));
                    }
                    else if (variant == 1)
                    {
                        // the hammer raised high, turned to strike
                        g.Pitch = 2f;
                        g.Yaw = -10f;
                        Left(ref g, new Vector3(-0.28f, 1.8f, 0.04f), new Vector3(-0.45f, 1.55f, 0.0f));
                    }
                    else
                    {
                        // twirling the hammer at her side
                        g.Roll = Mathf.Sin(t * 2f) * 2f;
                        Left(ref g, new Vector3(-0.36f + Mathf.Cos(t * 7f) * 0.06f, 1.12f + Mathf.Sin(t * 7f) * 0.06f, 0.16f),
                            new Vector3(-0.4f, 1.2f, -0.05f));
                    }
                    break;

                case GestureAct.Drag:
                    // (the dragging arm is the body's: only the body and the syringe arm)
                    if (variant == 0)
                    {
                        g.Pitch = -6f;
                        g.Roll = Mathf.Sin(t * 1.4f) * 2f;
                    }
                    else if (variant == 1)
                    {
                        // looking back at what she drags, the other hand on her hip
                        g.Pitch = -3f;
                        g.Yaw = -16f + Mathf.Sin(t * 0.8f) * 4f;
                        Right(ref g, Mirror(LeftHip), Mirror(LeftHipElbow));
                    }
                    else
                    {
                        // the syringe up, showing off her catch
                        g.Pitch = -3f;
                        g.Sway = Mathf.Sin(t * 1.1f) * 0.015f;
                        Right(ref g, new Vector3(0.22f, 1.72f, 0.1f), new Vector3(0.42f, 1.55f, 0.0f));
                    }
                    break;
            }
            return g;
        }

        static void Left(ref Gesture g, Vector3 hand, Vector3 elbow)
        {
            g.LeftHand = hand;
            g.LeftElbow = elbow;
            g.LeftWeight = 1f;
        }

        static void Right(ref Gesture g, Vector3 hand, Vector3 elbow)
        {
            g.RightHand = hand;
            g.RightElbow = elbow;
            g.RightWeight = 1f;
        }

        /// <summary>
        /// Where an arm draws back to and where its blow ends, as directions from the shoulder times the share of its reach
        /// (<paramref name="side"/>: the arm's side, ±1; <paramref name="stab"/>: what the fist holds upright goes in point
        /// first). Variant 0 is every robot's blow: up and back over the shoulder, down and forward; 1 a thrust straight
        /// out (a stab) or a sweep from the side (a swing); 2 an overhand stab, or an uppercut from low behind.
        /// </summary>
        public static void StrikeArc(int variant, bool stab, float side, out Vector3 raised, out Vector3 struck)
        {
            switch (variant)
            {
                case 1:
                    raised = stab ? new Vector3(side * 0.25f, 0.1f, -0.6f).normalized * 0.7f : new Vector3(side * 1f, 0.25f, -0.4f).normalized * 0.9f;
                    struck = stab ? new Vector3(-side * 0.05f, -0.1f, 1f).normalized * 0.95f : new Vector3(-side * 0.8f, 0f, 0.7f).normalized * 0.95f;
                    return;
                case 2:
                    raised = stab ? new Vector3(side * 0.2f, 1f, 0.1f).normalized * 0.9f : new Vector3(side * 0.4f, -0.6f, -0.6f).normalized * 0.85f;
                    struck = stab ? new Vector3(-side * 0.1f, -0.7f, 0.7f).normalized * 0.92f : new Vector3(-side * 0.1f, 0.6f, 0.9f).normalized * 0.95f;
                    return;
                default:
                    raised = new Vector3(side * 0.3f, 0.9f, -0.35f).normalized * 0.85f;
                    struck = stab ? new Vector3(-side * 0.1f, -0.6f, 0.8f).normalized * 0.92f : new Vector3(-side * 0.2f, -0.3f, 1f).normalized * 0.98f;
                    return;
            }
        }
    }
}
