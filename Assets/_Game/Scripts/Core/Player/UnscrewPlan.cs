using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// A grille taken off by its four screws (pure, tested): which screw the tool is on at any share of the work, on its
    /// way to it or turning it, and how far each one is out — the upper two standing, then down on a knee for the lower
    /// two. Counted in shares of the work, not in seconds: a deft hand does it all quicker, and work left off goes on from
    /// where it was. Every peer sees the same from the share alone.
    /// </summary>
    public static class UnscrewPlan
    {
        /// <summary>The screws in the order they are taken out: up on the left and the right, then down on the right and the left (seen by the person).</summary>
        public const int Screws = 4;

        /// <summary>The shares of the work: the hand's first way, from one screw to its neighbour, from the upper ones down to the lower; the rest is turning, the same for each.</summary>
        const float First = 0.08f, Beside = 0.13f, Down = 0.18f;
        const float Turning = (1f - First - 2f * Beside - Down) / Screws;

        /// <summary>How many times the wrist turns a screw, going back for a new hold between.</summary>
        public const int Strokes = 3;
        /// <summary>One turn of the wrist, degrees, and the share of a stroke it takes (the rest: back for a new hold).</summary>
        public const float StrokeTurn = 90f, StrokeShare = 0.62f;
        /// <summary>
        /// The middle of the wrist's turn, degrees off the hand as it holds the tool (+ the way a screw comes out): a right
        /// hand starts well wound back and ends just past its hold — turned further that way the elbow comes up before the eyes.
        /// </summary>
        public const float StrokeMiddle = -30f;
        /// <summary>How far a screw has come out when it is loose, metres.</summary>
        public const float ComesOut = 0.014f;

        /// <summary>The tool now.</summary>
        public struct Moment
        {
            /// <summary>The screw it is on or on its way to, and the one it comes from (−1: from where the hand held it).</summary>
            public int Screw, From;
            /// <summary>The share of the way to it gone (1: on it), and of its turning done.</summary>
            public float Way, Turned;
        }

        static float WayTo(int screw) => screw switch { 0 => First, 2 => Down, _ => Beside };

        /// <summary>Where the tool is at <paramref name="share"/> (0…1) of the work.</summary>
        public static Moment At(float share)
        {
            share = Mathf.Clamp01(share);
            for (int i = 0; ; i++)
            {
                float way = WayTo(i);
                if (share < way + Turning)
                    return new Moment { Screw = i, From = i - 1, Way = Mathf.Clamp01(share / way), Turned = Mathf.Clamp01((share - way) / Turning) };
                if (i == Screws - 1) return new Moment { Screw = i, From = i - 1, Way = 1f, Turned = 1f };
                share -= way + Turning;
            }
        }

        /// <summary>How far screw <paramref name="screw"/> is turned out at <paramref name="share"/> of the work: 0 tight … 1 out of its hole.</summary>
        public static float Out(int screw, float share)
        {
            var now = At(share);
            return screw < now.Screw ? 1f : screw > now.Screw ? 0f : Loosened(now.Turned);
        }

        /// <summary>How far a screw has come (0…1) with <paramref name="turned"/> of its turning done: it moves while the wrist turns, and stands while the wrist goes back.</summary>
        public static float Loosened(float turned)
        {
            if (turned >= 1f) return 1f;
            float t = Mathf.Clamp01(turned) * Strokes;
            int done = Mathf.FloorToInt(t);
            return (done + HandMotion.MinJerk((t - done) / StrokeShare)) / Strokes;
        }

        /// <summary>The wrist's turn, degrees (half a <see cref="StrokeTurn"/> either way of <see cref="StrokeMiddle"/>; + the way a screw comes out): a stroke, back for a new hold, a stroke.</summary>
        public static float Wrist(float turned)
        {
            float t = Mathf.Clamp01(turned) * Strokes;
            int done = Mathf.Min(Mathf.FloorToInt(t), Strokes - 1);
            float s = t - done;
            float k = s < StrokeShare ? HandMotion.MinJerk(s / StrokeShare) : 1f - HandMotion.MinJerk((s - StrokeShare) / (1f - StrokeShare));
            // (the last stroke ends with the screw out: the hand goes on to the next one from there)
            if (done == Strokes - 1 && s >= StrokeShare) k = 1f;
            return StrokeMiddle + (k - 0.5f) * StrokeTurn;
        }

        /// <summary>How far a screw itself has turned, degrees.</summary>
        public static float ScrewTurn(float loosened) => loosened * Strokes * StrokeTurn;

        /// <summary>The share of the work at which the tool leaves for screw <paramref name="screw"/>.</summary>
        static float LeavesFor(int screw)
        {
            float at = 0f;
            for (int i = 0; i < screw; i++) at += WayTo(i) + Turning;
            return at;
        }

        /// <summary>
        /// Which column of screws the person stands to: 0 the left one … 1 the right one. The body starts over to the next
        /// column with the last turns at this one, and is there soon after the tool.
        /// </summary>
        public static float Column(float share)
        {
            float Over(int screw) => HandMotion.MinJerk((share - (LeavesFor(screw) - Early)) / (Early + WayTo(screw) + Late));
            return Over(1) - Over(3);
        }

        /// <summary>The body leaves for the next column this much of the work before the tool does, and is there this much after it.</summary>
        const float Early = 0.07f, Late = 0.01f;

        /// <summary>
        /// Where the person stands (<paramref name="kneels"/>: goes down on the knees for the lower screws) at a share of the
        /// work: x — metres to their right of the grille's middle, y — metres before the wall's: the right shoulder near the
        /// screw it turns, one step over from column to column. <paramref name="screws"/>: how far before the wall's middle, on their
        /// side of it, the screws are, metres (less than nothing from the back of the grille, through the wall: right up to it).
        /// </summary>
        public static Vector2 Stand(float share, bool kneels, float screws)
        {
            float low = kneels ? HandMotion.MinJerk((share - LeavesFor(2)) / Down) : 0f, column = Column(share);
            return new Vector2(Mathf.Lerp(Mathf.Lerp(-0.42f, 0.2f, column), Mathf.Lerp(-0.44f, 0.2f, column), low), Mathf.Max(AtTheWall, screws + Mathf.Lerp(0.33f, 0.36f, low)));
        }

        /// <summary>A body up against the wall is this far from its middle, metres.</summary>
        const float AtTheWall = 0.43f;

        /// <summary>The trunk leans for a screw no further than this, degrees: on one's feet, on one's knees.</summary>
        public const float LeanStanding = 28f, LeanKneeling = 45f;

        /// <summary>Down on a knee: from the way to the first of the lower screws to the end.</summary>
        public static bool Kneels(float share) => At(share).Screw >= 2;

        /// <summary>
        /// The share of the work for the steps an act carries (<see cref="HandAct.Count"/>), played on smoothly between two
        /// of them: <paramref name="share"/> as it was shown, a frame's <paramref name="more"/> added, kept within the step.
        /// </summary>
        public static float Follow(float share, float more, int steps)
        {
            float from = steps / (float)HandAct.Steps, to = (steps + 1) / (float)HandAct.Steps;
            return Mathf.Clamp(share + more, from, to);
        }

        /// <summary>The steps of the work done at a share of it, for <see cref="HandAct.Count"/>.</summary>
        public static int StepsAt(float share) => Mathf.Clamp(Mathf.FloorToInt(share * HandAct.Steps), 0, HandAct.Steps - 1);
    }
}
