using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// How the right hand holds one thing, in the held anchor's frame (the anchor hangs before the eyes): where the wrist
    /// is and how the hand is turned — by an arm at ease, not a hand wrung on a still arm (<see cref="ArmRules"/>) —,
    /// where that puts the thing itself, and every finger joint's turn: closed onto the thing's own surface when the
    /// grip was made (Editor/HeldGripSolver), so no finger passes through it and none hangs in the air.
    /// </summary>
    [System.Serializable]
    public class HeldGrip
    {
        /// <summary>The wrist in the anchor's frame, metres, and the hand bone's turn there.</summary>
        public Vector3 Wrist;
        public Quaternion WristTurn = Quaternion.identity;
        /// <summary>The thing itself in the anchor's frame: the hand's natural pose puts it there (not the other way round).</summary>
        public Vector3 Thing;
        public Quaternion ThingTurn = Quaternion.identity;
        /// <summary>Local turns of the right hand's fifteen finger bones: thumb, index, middle, ring, little — three each from the knuckle out.</summary>
        public Quaternion[] Fingers;
        /// <summary>The way the hand took it, and how wrung the wrist was when the grip was made (<see cref="WristStrain.Worst"/>: over 1 — an unnatural hold).</summary>
        public GripKind Kind;
        public float Strain;

        public const int FingerBones = 15;
        public static HumanBodyBones Bone(int i, bool left = false) =>
            (HumanBodyBones)((int)(left ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal) + i);

        /// <summary>
        /// The same grip for the other hand: mirrored in the frame's own middle plane (x = 0) — a thing held by both hands
        /// (the map) is as wide to the left as to the right. The skeleton's left bones are the right ones mirrored, so a
        /// mirrored turn is the left bone's turn.
        /// </summary>
        public HeldGrip Mirrored() => new()
        {
            Wrist = Flip(Wrist), WristTurn = Flip(WristTurn), Thing = Flip(Thing), ThingTurn = Flip(ThingTurn),
            Fingers = Fingers == null ? null : System.Array.ConvertAll(Fingers, Flip), Kind = Kind, Strain = Strain,
        };

        static Vector3 Flip(Vector3 v) => new(-v.x, v.y, v.z);
        static Quaternion Flip(Quaternion q) => new(q.x, -q.y, -q.z, q.w);
    }

    /// <summary>The ways a hand takes a thing (the user's reference photos, Docs/HeldRefs).</summary>
    public enum GripKind
    {
        /// <summary>A fist round a handle or a body, the working end out on the thumb's side: a hammer, a screwdriver, a radio, a jar.</summary>
        Wrap,
        /// <summary>A flat thing lying on the fingers from below, the thumb over its near edge: a keyboard, a tablet.</summary>
        Plate,
        /// <summary>A small thing in the palm, the fingers closed up round it.</summary>
        Palm,
        /// <summary>A small flat thing between the thumb's pad and the side of the index finger, the other fingers tucked in: a key.</summary>
        Pinch,
    }

    /// <summary>Where a hand goes on a thing, by rule (no engine objects: tested).</summary>
    public static class HeldGripRules
    {
        /// <summary>From the wrist to the elbow of an arm holding a thing before oneself, in the view's frame: below, out to the right, back.</summary>
        public static readonly Vector3 ElbowFromWrist = new(0.22f, -0.78f, -0.58f);

        /// <summary>
        /// Where the wrist of a hand holding a thing is, from the eyes: low to the right, a forearm ahead — the whole fist in
        /// the view's lower right, the thing rising to the view's middle (the user: 0.27 below the eyes was too low — the
        /// wrist was at the frame's very edge, 38° down of the view's 37.5°).
        /// </summary>
        public static readonly Vector3 WristFromEyes = new(0.2f, -0.185f, 0.35f);

        /// <summary>
        /// The held thing's anchor from the eyes (the player's prefab has it there under the camera; another player's is
        /// put there from his head's bone: <see cref="HumanMath.ViewFrom"/>) — one place for the holder's view and for
        /// everyone else's.
        /// </summary>
        public static readonly Vector3 AnchorFromEyes = new(0.16f, -0.2f, 0.3f);
        public static readonly Quaternion AnchorTurn = Quaternion.Euler(-4f, -6f, 0f);

        /// <summary>The shelter map, held open in both hands, from the eyes (its own frame: the sheet's middle).</summary>
        public static readonly Vector3 MapFromEyes = new(0f, -0.2f, 0.42f);

        /// <summary>
        /// Out of the pocket and back: where the anchor is when the thing is in the pocket, from its place before the eyes
        /// (down by the right hip, a little back), how it is tipped there, and how long the hand takes up and down, seconds.
        /// </summary>
        public static readonly Vector3 PocketOff = new(0.08f, -0.46f, -0.3f);
        public static readonly Quaternion PocketTip = Quaternion.Euler(50f, 10f, -25f);
        public const float DrawTime = 0.3f, StowTime = 0.22f;

        /// <summary>
        /// The held thing's anchor from the eyes, <paramref name="lowered"/> of the way into the pocket (0: held up, 1: in
        /// the pocket): eased at both ends, the hand swinging a little out on its way (an arc, not a slide down the chest).
        /// </summary>
        public static void Anchor(float lowered, out Vector3 at, out Quaternion turn)
        {
            float k = Mathf.Clamp01(lowered);
            k = k * k * (3f - 2f * k);
            at = AnchorFromEyes + PocketOff * k + new Vector3(0.05f, 0f, 0.04f) * Mathf.Sin(k * Mathf.PI);
            turn = Quaternion.Slerp(AnchorTurn, AnchorTurn * PocketTip, k);
        }

        /// <summary>A handle lies across the palm from the heel of the hand to the index finger's root: degrees off the knuckles' line.</summary>
        public const float WrapSlant = 18f;
        /// <summary>… and a thing held to point ahead lies this far off the knuckles' line: along the hand, the thumb on it.</summary>
        public const float PointSlant = 52f;

        /// <summary>
        /// The hand's turn that puts its own axes — <paramref name="fingers0"/> (wrist to knuckles), <paramref name="palm0"/>
        /// (out of the palm), in the hand bone's frame — onto <paramref name="fingers"/> and <paramref name="palm"/>.
        /// </summary>
        public static Quaternion Turn(Vector3 fingers0, Vector3 palm0, Vector3 fingers, Vector3 palm) =>
            Quaternion.LookRotation(fingers, palm) * Quaternion.Inverse(Quaternion.LookRotation(fingers0, palm0));
    }

    /// <summary>
    /// How far a held hand is from a hand at ease, degrees: <see cref="Bend"/> (+ flexed, palm towards the forearm; −
    /// bent back), <see cref="Side"/> (+ tipped to the thumb's side, − to the little finger's), <see cref="Twist"/> of
    /// the forearm (+ palm turned down, − turned up; 0: the thumb up, a handshake).
    /// </summary>
    public readonly struct WristStrain
    {
        public readonly float Bend, Side, Twist;
        public WristStrain(float bend, float side, float twist) { Bend = bend; Side = side; Twist = twist; }

        /// <summary>The worst of the three as a share of what a wrist holds without effort (over 1: an unnatural hold).</summary>
        public float Worst => Mathf.Max(Bend > 0f ? Bend / ArmRules.FlexMost : -Bend / ArmRules.ExtendMost,
            Mathf.Max(Side > 0f ? Side / ArmRules.ThumbwardMost : -Side / ArmRules.LittlewardMost,
                Twist > 0f ? Twist / ArmRules.PalmDownMost : -Twist / ArmRules.PalmUpMost));

        public override string ToString() => $"bend {Bend:0} side {Side:0} twist {Twist:0} ({Worst:0.00})";
    }

    /// <summary>
    /// What a right arm may do while it holds a thing up (no engine objects: tested). A hand is held by the arm, not
    /// turned on a still forearm: the wrist bends and tips a little, the forearm twists the rest of the way, and past
    /// these the hold is wrung — a held pose is checked against them (<see cref="Of"/>) when a grip is made.
    /// </summary>
    public static class ArmRules
    {
        // what a wrist holds without effort, degrees (its full range is about half as much again): flexed, bent back,
        // tipped to the thumb, tipped to the little finger; the forearm's twist from thumb-up to palm down and to palm up
        // (a tray is carried palm up: all of that way is easy with the elbow by the side)
        public const float FlexMost = 40f, ExtendMost = 40f, ThumbwardMost = 15f, LittlewardMost = 28f, PalmDownMost = 75f, PalmUpMost = 88f;

        /// <summary>
        /// The strain of a right hand at the end of an arm. <paramref name="fingers"/>: from the wrist to the knuckles;
        /// <paramref name="palm"/>: out of the palm. The forearm's ease is thumb-up: the thumb's side towards the shoulder.
        /// </summary>
        public static WristStrain Of(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 fingers, Vector3 palm)
        {
            var fore = (wrist - elbow).normalized;
            var upper = (elbow - shoulder).normalized;
            fingers = fingers.normalized;
            palm = Vector3.ProjectOnPlane(palm, fingers).normalized;
            var thumb = Vector3.Cross(palm, fingers);               // a right hand: palm × fingers = the thumb's side
            // the forearm seen from the hand: straight on at ease; off towards the back of the hand when flexed
            float along = Vector3.Dot(fore, fingers);
            float bend = Mathf.Atan2(-Vector3.Dot(fore, palm), along) * Mathf.Rad2Deg;
            float side = Mathf.Atan2(-Vector3.Dot(fore, thumb), along) * Mathf.Rad2Deg;
            // the twist: the thumb's side about the forearm, from where it is with the thumb up (towards the shoulder)
            var ease = Vector3.ProjectOnPlane(-upper, fore);
            var now = Vector3.ProjectOnPlane(thumb, fore);
            float twist = ease.sqrMagnitude < 1e-6f || now.sqrMagnitude < 1e-6f ? 0f : Vector3.SignedAngle(ease, now, fore);
            return new WristStrain(bend, side, twist);
        }

        /// <summary>The hand's axes at ease at the end of this arm: the fingers on along the forearm, the thumb up.</summary>
        public static void AtEase(Vector3 shoulder, Vector3 elbow, Vector3 wrist, out Vector3 fingers, out Vector3 palm)
        {
            fingers = (wrist - elbow).normalized;
            var thumb = Vector3.ProjectOnPlane(-(elbow - shoulder).normalized, fingers).normalized;
            palm = Vector3.Cross(fingers, thumb);
        }
    }
}
