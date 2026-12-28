using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>How a person knocks a piece of furniture open (<see cref="HitRules"/>).</summary>
    public enum HitMove : byte
    {
        /// <summary>The fist comes down on its top.</summary>
        Fist,
        /// <summary>The sole of a foot into its front.</summary>
        Kick,
        /// <summary>The backside bumps it.</summary>
        Hip,
        /// <summary>The forehead against a tall door.</summary>
        Head,
        /// <summary>The flat hand against something hung on a wall.</summary>
        Slap,
    }

    /// <summary>A piece of furniture as a blow sees it, metres over the floor its person stands on: where its opening fronts begin and end, and its top.</summary>
    public readonly struct HitPiece
    {
        public readonly float Low, High, Top;

        public HitPiece(float low, float high, float top)
        {
            Low = low;
            High = high;
            Top = top;
        }
    }

    /// <summary>Knocking a piece of furniture open: how long it takes, how far what lies in it flies.</summary>
    [Serializable]
    public class FurnitureHitSettings
    {
        [Tooltip("How long the key is held to knock a piece of furniture open, seconds: the blow lands at its end, and everything in the piece is open at once.")]
        [Range(0.3f, 3f)] public float HoldTime = 0.9f;
        [Tooltip("How long the body gets over the blow (a hurt hand shaken, a forehead rubbed), seconds; walking off ends it.")]
        [Range(0.2f, 3f)] public float RecoverTime = 1f;
        [Tooltip("How fast what lay inside flies out over the floor, metres a second: at least, at most.")]
        [SerializeField] internal Vector2 ThrowSpeed = new(1.5f, 2.4f);
        [Tooltip("...and up, metres a second: at least, at most (less when a drawer over it comes out too).")]
        [SerializeField] internal Vector2 ThrowUp = new(0.9f, 1.8f);
        [Tooltip("A part knocked open is out in this long, seconds (opened by hand: a third of a second).")]
        [Range(0.05f, 1f)] public float OpenTime = 0.24f;
        [Tooltip("How much the blow shakes the view of whoever strikes it, 0…1.")]
        [Range(0f, 1f)] public float ViewShake = 0.35f;
    }

    /// <summary>
    /// A person knocks a piece of furniture open: one blow, every door and drawer of it flies open and what lay inside flies
    /// out — faster than one drawer after another by hand, and louder (pure, tested). Which blow is by the piece's height;
    /// never the same twice in a row where another fits. The swing takes <see cref="FurnitureHitSettings.HoldTime"/>, the key
    /// held; the takes are played by <see cref="Phase"/>, the blow lands at <see cref="Contact"/>.
    /// </summary>
    public static class HitRules
    {
        static readonly HitMove[] s_Moves = { HitMove.Fist, HitMove.Kick, HitMove.Hip, HitMove.Slap, HitMove.Head };

        /// <summary>A blow of this kind lands on this piece where a body can strike it.</summary>
        public static bool Fits(HitMove move, in HitPiece p) => move switch
        {
            HitMove.Fist => p.Top is >= 0.6f and <= 1.3f,
            HitMove.Kick => p.Low < 0.6f && p.High > 0.35f,
            HitMove.Hip => p.Low < 0.9f && p.High > 0.8f,
            HitMove.Head => p.Low < 1.45f && p.High > 1.6f,
            HitMove.Slap => p.Low >= 0.9f,
            _ => false,
        };

        /// <summary>By a hand: with both of them full (the map) another blow is struck where one fits.</summary>
        public static bool ByHand(HitMove move) => move is HitMove.Fist or HitMove.Slap;

        /// <summary>
        /// The next blow for this piece: the fitting ones in turn (<paramref name="roll"/> counts), not the
        /// <paramref name="last"/> one again when there is another. <paramref name="room"/>: how far before the front a body
        /// can stand, metres — a kick needs the most.
        /// </summary>
        public static HitMove Pick(in HitPiece p, int roll, HitMove? last, bool handsFull = false, float room = float.PositiveInfinity)
        {
            Span<HitMove> fit = stackalloc HitMove[s_Moves.Length];
            int n = 0;
            for (int pass = handsFull ? 0 : 1; pass < 2 && n == 0; pass++) // (with full hands one without them, if there is one)
                foreach (var m in s_Moves)
                    if (Fits(m, p) && Before(m) <= room + Cramped && (pass > 0 || !ByHand(m))) fit[n++] = m;
            if (n == 0) return p.Low < 0.8f ? HitMove.Kick : HitMove.Slap;
            int k = (roll & int.MaxValue) % n;
            return fit[k] == last ? fit[(k + 1) % n] : fit[k];
        }

        /// <summary>A blow is struck from this much nearer than it should be, metres, before another is taken for want of room.</summary>
        const float Cramped = 0.12f;

        /// <summary>How high on the piece the blow lands, metres over the floor: a fist on its top, the others on its front where they meet it best.</summary>
        public static float Height(HitMove move, in HitPiece p)
        {
            if (move == HitMove.Fist) return p.Top;
            float best = move switch { HitMove.Kick => 0.55f, HitMove.Hip => 0.92f, HitMove.Head => 1.58f, _ => 1.45f };
            float low = p.Low + EdgeRoom, high = p.High - EdgeRoom;
            return low < high ? Mathf.Clamp(best, low, high) : (p.Low + p.High) / 2f;
        }

        /// <summary>A blow keeps this far from the fronts' own edges, metres.</summary>
        const float EdgeRoom = 0.06f;

        /// <summary>How far before the front the body's middle stands as the blow lands, metres.</summary>
        public static float Before(HitMove move) => move switch
        {
            HitMove.Kick => 0.78f,
            HitMove.Hip => 0.36f,
            HitMove.Head => 0.46f,
            _ => 0.5f,
        };

        /// <summary>The blow lands at this phase of its take: the swing before it, getting over it after it.</summary>
        public const float Contact = 0.5f;

        /// <summary>Where in its take (0…1) a blow is <paramref name="time"/> seconds after the key went down.</summary>
        public static float Phase(float time, FurnitureHitSettings s) => time < s.HoldTime
            ? Contact * Mathf.Clamp01(time / Mathf.Max(0.01f, s.HoldTime))
            : Contact + (1f - Contact) * Mathf.Clamp01((time - s.HoldTime) / Mathf.Max(0.01f, s.RecoverTime));

        /// <summary>
        /// How much a piece whose top is <paramref name="over"/> metres over the eyes (under them: negative) is before them, 0…1: that
        /// much the view is kept out of it. (The eyes go up and down with the blow: a yes or no made the view hop.)
        /// </summary>
        public static float InTheWay(float over) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.32f, -0.12f, over));

        /// <summary>
        /// How much farther ahead a hand is held before its owner's own eyes (the hurt fist blown on, the bumped forehead rubbed),
        /// metres; <paramref name="palm"/>: its middle from the eyes, by the look's axes. At the face, as others see it, the view
        /// was inside the hand; one beside or behind the head is left alone.
        /// </summary>
        public static float OffEyes(Vector3 palm)
        {
            float aside = palm.x * palm.x + palm.y * palm.y;
            if (aside >= FromEyes * FromEyes) return 0f;
            return Mathf.Max(0f, Mathf.Sqrt(FromEyes * FromEyes - aside) - palm.z) * Mathf.InverseLerp(-0.1f, 0f, palm.z);
        }

        /// <summary>The middle of a hand is seen no nearer than this, metres: its fingers reach some 12 cm from there.</summary>
        public const float FromEyes = 0.25f;

        /// <summary>
        /// <paramref name="time"/> seconds after the key went down the body still swings, or follows its blow through: only then
        /// the player's own keys end it — whoever held one down as it landed cut the blow off as it was struck, before anyone
        /// else saw it land.
        /// </summary>
        public static bool Follows(float time, FurnitureHitSettings s) => time < s.HoldTime + FollowsFor;
        const float FollowsFor = 0.25f;

        /// <summary>
        /// How much the striking limb is put on the very spot of the piece (0…1): none through the swing, all as the blow
        /// lands and for a moment after, none again as it is drawn back — the take alone lands near it, a tall person's higher.
        /// </summary>
        public static float Meets(float phase) => phase <= Contact
            ? HandMotion.MinJerk((phase - (Contact - MeetsIn)) / MeetsIn)
            : 1f - HandMotion.MinJerk((phase - Contact - MeetsFor) / MeetsOut);

        const float MeetsIn = 0.09f, MeetsFor = 0.03f, MeetsOut = 0.09f;

        /// <summary>How much the knees bend for a low top (0…1): with the swing, the weight behind the fist, and up again after it.</summary>
        public static float Sinks(float phase) => HandMotion.MinJerk((phase - 0.25f) / (Contact - 0.25f)) * (1f - HandMotion.MinJerk((phase - Contact - 0.06f) / 0.3f));

        /// <summary>
        /// How far the hips go down for a fist to get to a top, metres: until the arm (<paramref name="arm"/> long, from
        /// <paramref name="shoulder"/>) reaches <paramref name="wrist"/>, <see cref="SinksMost"/> at most. Stepping up to it they go
        /// down as for the place it is struck from: none till the arm reached that far, they dropped in one frame as it did.
        /// </summary>
        public static float Sink(Vector3 shoulder, Vector3 wrist, float arm)
        {
            float far = arm * ReachRules.StretchArm;
            Vector3 off = shoulder - wrist;
            float flat = new Vector2(off.x, off.z).magnitude;
            float struck = Mathf.Min(flat, far * StruckFrom);
            return Mathf.Clamp(off.y - Mathf.Sqrt(far * far - struck * struck), 0f, SinksMost) * Mathf.InverseLerp(far + 0.8f, far + 0.3f, flat);
        }

        const float SinksMost = 0.32f;
        /// <summary>A top is struck from no farther over the floor than this share of the arm.</summary>
        const float StruckFrom = 0.94f;

        /// <summary>How the blow and which of two in a row it is go into a hand act's count (<see cref="HandAct.Count"/>), and back.</summary>
        public static int Count(HitMove move, int blow) => (int)move | (blow & 1) << 3;

        public static HitMove MoveOf(int count) => (HitMove)(count & 7);

        /// <summary>
        /// How far the view is turned towards the blow (degrees to add to its pitch, down positive): as little as brings the
        /// spot within <see cref="InSight"/> of its middle — one sees what one strikes, and what falls out.
        /// </summary>
        public static float LooksBy(float pitch, float toSpot)
        {
            float off = toSpot - pitch;
            return off > InSight ? off - InSight : off < -InSight ? off + InSight : 0f;
        }

        /// <summary>A spot this near to the middle of the view is seen well, degrees up or down.</summary>
        const float InSight = 22f;

        /// <summary>
        /// How a thing knocked out of a part flies: out of its front and to the side away from the person
        /// (<paramref name="person"/>: metres to the right of the part, seen into the room along <paramref name="front"/>), up a little
        /// — hardly, with a part over it (<paramref name="covered"/>) — and tumbling. Its speed and its spin (radians a second).
        /// </summary>
        public static (Vector3 speed, Vector3 spin) Throw(Vector3 front, float person, bool covered, System.Random rng, FurnitureHitSettings s)
        {
            front.y = 0f;
            front.Normalize();
            var right = Vector3.Cross(Vector3.up, front);
            float aside = rng.Range(AsideLeast, AsideMost) * (Mathf.Abs(person) < 0.08f ? rng.Next(2) * 2 - 1 : person > 0f ? -1f : 1f) * Mathf.Deg2Rad;
            float out_ = rng.Range(s.ThrowSpeed.x, s.ThrowSpeed.y), up = rng.Range(s.ThrowUp.x, s.ThrowUp.y);
            var speed = (front * Mathf.Cos(aside) + right * Mathf.Sin(aside)) * out_ + Vector3.up * (covered ? up * Covered : up);
            var spin = new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)) * Tumble;
            return (speed, spin);
        }

        // how far to a side of its front a thing flies, degrees; how much of its throw up is left under another part; how fast it tumbles, radians a second
        const float AsideLeast = 14f, AsideMost = 42f, Covered = 0.35f, Tumble = 7f;
    }
}
