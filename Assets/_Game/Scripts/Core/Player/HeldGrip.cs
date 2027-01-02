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
        [SerializeField] internal float Strain;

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

        public static Vector3 Flip(Vector3 v) => new(-v.x, v.y, v.z);
        public static Quaternion Flip(Quaternion q) => new(q.x, -q.y, -q.z, q.w);
    }

    /// <summary>
    /// The left hand as it types on a keyboard held in the right (baked with the grips: Editor/HeldGripBaker): its fingers
    /// — the index finger out, the rest tucked —, where the index fingertip is from the wrist, and the hand's own axes
    /// (wrist to knuckles, out of the palm), all in the hand bone's frame, metres of a person of scale 1.
    /// </summary>
    [System.Serializable]
    public class TypingHand
    {
        public Quaternion[] Fingers;
        public Vector3 Tip, Along = Vector3.up, Palm = Vector3.forward;
        public bool Made => Fingers != null && Fingers.Length == HeldGrip.FingerBones;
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
        /// Where the wrist of a hand holding a thing is (what points ahead a little lower and farther: <see cref="HoldRules.Of"/>),
        /// from the eyes: low to the right, a forearm ahead — the whole fist in
        /// the view's lower right, the thing rising to the view's middle (the user: 0.27 below the eyes was too low — the
        /// wrist was at the frame's very edge, 38° down of the view's 37.5°).
        /// </summary>
        public static readonly Vector3 WristFromEyes = new(0.2f, -0.185f, 0.35f);

        /// <summary>
        /// The arm goes on in the hand's line (<see cref="LimbIK.EaseWrist"/>): how much of the way the elbow is brought there
        /// (0 — hanging, 1 — the wrist quite straight), and the highest it lifts over the shoulder for it, metres of a person of
        /// scale 1. The game's arm and the grips' (Editor/HeldGripSolver) are one.
        /// </summary>
        public const float WristEase = 0.75f, ElbowRise = 0.1f;

        /// <summary>
        /// The held thing's anchor from the eyes (the player's prefab has it there under the camera; another player's is
        /// put there from his head's bone: <see cref="HumanMath.ViewFrom"/>) — one place for the holder's view and for
        /// everyone else's.
        /// </summary>
        public static readonly Vector3 AnchorFromEyes = new(0.16f, -0.2f, 0.3f);
        public static readonly Quaternion AnchorTurn = Quaternion.Euler(-4f, -6f, 0f);

        /// <summary>The shelter map, held open in both hands, from the eyes (its own frame: the sheet's middle).</summary>
        public static readonly Vector3 MapFromEyes = new(0f, -0.2f, 0.42f);

        /// <summary>The open map's turn about the eyes on top of the look's (<paramref name="pitch"/>, degrees, down is more): it goes down with the look but not up over the level — one looks up over it; held up there, the arms were too short for it.</summary>
        public static Quaternion MapTurn(float pitch) => Quaternion.Euler(Mathf.Max(0f, -pitch), 0f, 0f);

        /// <summary>
        /// Out of the pocket and back: where the anchor is when the thing is in the pocket, from its place before the eyes
        /// (down by the right hip, a little back), how it is tipped there, and how long the hand takes up and down, seconds.
        /// </summary>
        public static readonly Vector3 PocketOff = new(0.1f, -0.56f, -0.32f);
        public static readonly Quaternion PocketTip = Quaternion.Euler(50f, 10f, -25f);
        public const float DrawTime = 0.3f, StowTime = 0.22f;

        /// <summary>
        /// The held thing's anchor from the eyes, <paramref name="lowered"/> of the way into the pocket (0: held up, 1: in
        /// the pocket): fast in the middle and slow at both ends (<see cref="HandMotion.MinJerk"/>), the hand swinging a little out on its way (an arc, not a slide down the chest).
        /// </summary>
        public static void Anchor(float lowered, out Vector3 at, out Quaternion turn)
        {
            float k = HandMotion.MinJerk(lowered);
            at = AnchorFromEyes + PocketOff * k + new Vector3(0.05f, 0f, 0.04f) * Mathf.Sin(k * Mathf.PI);
            turn = Quaternion.Slerp(AnchorTurn, AnchorTurn * PocketTip, k);
        }

        // ---- a screwdriver at work: the hand brings its tip to the thing and turns it, a wrist's turn at a time
        /// <summary>How far the tool is turned a go, degrees; how long a go and the hand's way back for the next take, seconds.</summary>
        public const float UnscrewTurn = 65f, UnscrewLead = 12f, UnscrewGo = 0.38f, UnscrewBack = 0.2f;
        /// <summary>How far the tool is brought on along itself and how much of the way its tip is turned to where the work is.</summary>
        public const float UnscrewReach = 0.09f, UnscrewAim = 0.7f;
        /// <summary>Where the work is, in the anchor's frame: ahead, a little down and to the middle.</summary>
        public static readonly Vector3 WorkAhead = new Vector3(-0.3f, -0.15f, 1f).normalized;

        /// <summary>The tool's turn about itself at a time, degrees: a go one way (the screw comes out), a quicker way back, round the hand's middle turn.</summary>
        public static float UnscrewAngle(float time)
        {
            float t = Mathf.Repeat(time, UnscrewGo + UnscrewBack);
            float k = t < UnscrewGo ? t / UnscrewGo : 1f - (t - UnscrewGo) / UnscrewBack;
            k = k * k * (3f - 2f * k);
            // (all of it to one side of how the hand holds the tool: turned the other way the forearm came up across the view)
            return -(UnscrewLead + UnscrewTurn * k);
        }

        /// <summary>
        /// The anchor of a screwdriver at work (<paramref name="blend"/> 0…1 of the way into it): turned so the tool's
        /// working end (<paramref name="tip"/>, a direction; <paramref name="pivot"/>, a point on the tool's axis — both in
        /// the anchor's frame) looks to where the work is, brought on along it, and turned about the tool itself
        /// (<see cref="UnscrewAngle"/>). The hand and the arm follow the anchor: the grip is counted from it.
        /// </summary>
        public static void Unscrew(ref Vector3 at, ref Quaternion turn, Vector3 pivot, Vector3 tip, float blend, float time)
        {
            if (blend <= 0f) return;
            tip.Normalize();
            var aim = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(tip, WorkAhead), UnscrewAim * blend);
            var r = aim * Quaternion.AngleAxis(UnscrewAngle(time) * blend, tip);
            var off = pivot - r * pivot + aim * tip * (UnscrewReach * blend);
            at += turn * off;
            turn *= r;
        }

        /// <summary>
        /// The anchor of a tool whose working end is on a thing of the world: the end (<paramref name="end"/>, and the way it
        /// points, <paramref name="tip"/> — in the anchor's frame) at <paramref name="point"/>, pointing
        /// <paramref name="into"/> it, the hand otherwise turned as it holds the tool before a body turned
        /// <paramref name="body"/>, and <paramref name="spin"/> degrees about the tool itself.
        /// </summary>
        public static void AtWork(Quaternion body, Vector3 tip, Vector3 end, Vector3 point, Vector3 into, float spin, out Vector3 at, out Quaternion turn)
        {
            var held = body * AnchorTurn;
            turn = Quaternion.AngleAxis(spin, into) * Quaternion.FromToRotation(held * tip, into) * held;
            at = point - turn * end;
        }

        /// <summary>
        /// The same for an arm that does not get there: the hand (its <paramref name="wrist"/>, in the anchor's frame) comes no
        /// farther than <paramref name="arm"/> from its <paramref name="shoulder"/>, and the tool points at its thing from there.
        /// </summary>
        public static void AsFarAsTheArm(Vector3 shoulder, float arm, Vector3 wrist, Vector3 end, Vector3 point, ref Vector3 at, ref Quaternion turn)
        {
            var way = at + turn * wrist - shoulder;
            if (way.magnitude <= arm) return;
            var hand = shoulder + way.normalized * arm;
            turn = Quaternion.FromToRotation(turn * (end - wrist), point - hand) * turn;
            at = hand - turn * wrist;
        }

        // ---- a keyboard typed on: the other hand's index finger from key to key
        public const float TapsPerSecond = 4.5f;
        /// <summary>The share of a tap the finger stays down on its key, and how high it lifts on its way to the next, metres.</summary>
        public const float TapDown = 0.3f, TapLift = 0.022f;

        /// <summary>
        /// Where the typing finger is at a time: over which key (<paramref name="key"/>: −1…1 along the keyboard and across
        /// it) and how high over the keys, 0…1 of <see cref="TapLift"/> — down on a key, then over to the next in an arc.
        /// The keys follow one another by a fixed rule (no random numbers: every peer sees the same hand).
        /// </summary>
        public static void Typing(float time, out Vector2 key, out float lift)
        {
            float t = Mathf.Max(0f, time) * TapsPerSecond;
            int i = Mathf.FloorToInt(t);
            float f = t - i;
            float move = Mathf.Clamp01((f - TapDown) / (1f - TapDown));
            lift = Mathf.Sin(move * Mathf.PI);
            move = move * move * (3f - 2f * move);
            key = Vector2.Lerp(Key(i), Key(i + 1), move);
        }

        static Vector2 Key(int n)
        {
            // (golden-ratio steps: all over the keys, never twice the same one in a row)
            float a = Mathf.Repeat(n * 0.618034f, 1f), b = Mathf.Repeat(n * 0.754878f + 0.31f, 1f);
            return new Vector2(a * 1.5f - 0.8f, b * 1.2f - 0.6f);     // (the left hand's side of the keyboard and its middle)
        }

        /// <summary>A handle lies across the palm from the heel of the hand to the index finger's root: degrees off the knuckles' line.</summary>
        public const float WrapSlant = 18f;
        /// <summary>… and a thing held to point ahead lies this far off the knuckles' line: along the hand, the thumb on it.</summary>
        public const float PointSlant = 60f;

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

    /// <summary>How an arm likes to hold a thing of one kind: where the hand is and what it gives up for the thing to show as it should.</summary>
    public readonly struct HoldWish
    {
        /// <summary>The wrist from the eyes, metres.</summary>
        public readonly Vector3 Wrist;
        /// <summary>The forearm's twist such a thing is held with at ease, degrees (<see cref="WristStrain.Twist"/>: 0 — a handshake, − the palm up).</summary>
        public readonly float Twist;
        /// <summary>How far the thing may be off the way it should show before that is as bad as a wrist bent out of ease, degrees.</summary>
        public readonly float Off;
        public HoldWish(Vector3 wrist, float twist, float off) { Wrist = wrist; Twist = twist; Off = off; }
    }

    /// <summary>
    /// The hold a person takes of himself (no engine objects: tested): of all the turns of a hand the one that costs the
    /// arm and the thing least together — not the first one a wrist can bear, which was always at the edge of what it bears:
    /// a flashlight under a palm turned down, a cup of things on a hand bent back.
    /// </summary>
    public static class HoldRules
    {
        // off ease by this much, each of the arm's four ways costs one: the wrist bent, tipped (its ease is a little to the
        // little finger's side), the forearm twisted, the elbow lifted out from under the arm
        const float Bend = 22f, Side = 14f, SideEase = -6f, Twist = 35f, Out = 40f;

        /// <summary>
        /// What the arm wants for a thing taken so, its elbow bent: nine tenths of the arm's length away. One that points
        /// <paramref name="ahead"/> (a flashlight, a screwdriver) is held a little farther and lower, a handshake with the thumb
        /// on top: the steeper the forearm rises, the more the hand must tip at the wrist to point ahead. One whose
        /// <paramref name="face"/> is to be read (a radio, a dial) is held with the palm half up.
        /// </summary>
        public static HoldWish Of(GripKind kind, bool ahead, bool face = false) =>
            ahead ? new HoldWish(new Vector3(0.19f, -0.2f, 0.365f), 15f, 14f)
            : face && kind == GripKind.Wrap ? new HoldWish(HeldGripRules.WristFromEyes, -45f, 20f)
            : kind switch
            {
                GripKind.Plate => new HoldWish(HeldGripRules.WristFromEyes, -50f, 16f), // (a screen and keys are to be read)
                GripKind.Palm => new HoldWish(HeldGripRules.WristFromEyes, -50f, 28f),
                GripKind.Pinch => new HoldWish(HeldGripRules.WristFromEyes, 5f, 28f),
                _ => new HoldWish(HeldGripRules.WristFromEyes, 0f, 16f),                // (a cup stays upright)
            };

        /// <summary>What a hold costs: how far the arm is from its ease (<paramref name="strain"/>, the elbow <paramref name="elbowOut"/> degrees out) and the thing <paramref name="off"/> degrees from the way it should show.</summary>
        public static float Cost(WristStrain strain, float elbowOut, float off, HoldWish wish)
        {
            float b = strain.Bend / Bend, s = (strain.Side - SideEase) / Side, t = (strain.Twist - wish.Twist) / Twist, o = elbowOut / Out, d = off / wish.Off;
            float wrung = Mathf.Max(0f, strain.Worst - 0.85f) * 20f;                                       // (past what a wrist bears nothing makes up for it)
            return b * b + s * s + t * t + o * o + d * d + wrung * wrung;
        }

        /// <summary>How far an elbow is swung out from under its arm, degrees about the line from the shoulder to the wrist (0: it hangs straight under it).</summary>
        public static float ElbowOut(Vector3 shoulder, Vector3 elbow, Vector3 wrist, Vector3 up)
        {
            var line = (wrist - shoulder).normalized;
            var hang = Vector3.ProjectOnPlane(-up, line);
            var now = Vector3.ProjectOnPlane(elbow - shoulder, line);
            return hang.sqrMagnitude < 1e-8f || now.sqrMagnitude < 1e-8f ? 0f : Vector3.Angle(hang, now);
        }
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
