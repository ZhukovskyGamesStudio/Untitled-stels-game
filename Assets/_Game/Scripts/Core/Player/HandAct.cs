using Stealth.Level;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>What a hand does with a thing of the world.</summary>
    public enum HandJob : byte
    {
        /// <summary>Nothing: the hands are the take's.</summary>
        None,
        /// <summary>Held before a key it is about to press: the finger near it, off its face.</summary>
        Ready,
        /// <summary>A key or a button pressed with the index finger.</summary>
        Press,
        /// <summary>Round a door's lever: turned down, the leaf led by it.</summary>
        Lever,
        /// <summary>The palm on a door's leaf, pushing it.</summary>
        Shove,
        /// <summary>A screwdriver on a grille's screws one after another, the other palm on its frame.</summary>
        Screws,
        /// <summary>Both hands on a terminal's keyboard, a finger on its screen when it has none (a kiosk), or a hand on its power dial.</summary>
        Keys,
        /// <summary>The key in the right hand goes into its lock and turns there.</summary>
        Turn,
        /// <summary>A blow that knocks a piece of furniture open (<see cref="HitRules"/>): the whole body's, by the fist, the foot, the hip or the head.</summary>
        Hit,
    }

    /// <summary>
    /// What a player's hands are doing with which thing (pure, tested): the owner says it, every peer plays the same hand
    /// from it — the thing is found by its kind and index, where on it the hand goes the thing itself says
    /// (<see cref="HandPlace"/>), how long everything takes is a rule (<see cref="HandWorkRules"/>). Packed into one number
    /// for the network.
    /// </summary>
    public readonly struct HandAct
    {
        public readonly HandJob Job;
        /// <summary>By the left hand (the right one holds a thing, or the thing is on the left). At a terminal: what it shows was flipped back last — by the left hand's key, on the left of its screen.</summary>
        public readonly bool Left;
        public readonly UseKind Kind;
        public readonly int Index;
        /// <summary>
        /// A press, a lever, a shove: counts up with each (the same key pressed twice is two acts). At the screws: how many
        /// <see cref="Steps"/>ths of the work are done. At a terminal typed at: 1 while the fingers do not pause; at one that is
        /// read (a map, a kiosk): counts up with each flip of what it shows. A blow: which one it is (<see cref="HitRules.Count"/>).
        /// </summary>
        public readonly int Count;

        public HandAct(HandJob job, bool left, UseKind kind, int index, int count)
        {
            Job = job;
            Left = left;
            Kind = kind;
            Index = index;
            Count = count;
        }

        const int JobBits = 4, KindBits = 6, CountBits = 4;
        const int KindAt = JobBits + 1, CountAt = KindAt + KindBits, IndexAt = CountAt + CountBits;

        /// <summary>How many different counts there are.</summary>
        public const int Steps = 1 << CountBits;

        /// <summary>As one number (a long: the index has all its bits, a keypad's key counts over a million); 0 — nothing.</summary>
        public long Packed => Job == HandJob.None || Index < 0 ? 0
            : (long)((int)Job | (Left ? 1 << JobBits : 0) | (int)Kind << KindAt | (Count & (Steps - 1)) << CountAt) | (long)Index << IndexAt;

        public static HandAct Of(long packed)
        {
            var job = (HandJob)(packed & ((1 << JobBits) - 1));
            return job == HandJob.None ? default : new HandAct(job, (packed >> JobBits & 1) != 0,
                (UseKind)(packed >> KindAt & ((1 << KindBits) - 1)), (int)(packed >> IndexAt), (int)(packed >> CountAt & (Steps - 1)));
        }

        /// <summary>
        /// Whether this is the same act going on, not a new one: the screws and the terminal only count along (there by either
        /// hand); the hand ready at a key follows the eyes from key to key; every other count is a new press.
        /// </summary>
        public bool GoesOn(HandAct before) => Job == before.Job && Kind == before.Kind && (Left == before.Left || Job == HandJob.Keys)
            && (Job == HandJob.Ready || (Index == before.Index && (Job is HandJob.Screws or HandJob.Keys || Count == before.Count)));
    }

    /// <summary>
    /// Where a hand goes on a thing, world space, as the thing says it (it may move: a door's leaf). What the fields mean
    /// goes by the job: a key's middle and the way out of its face; the middle of a lever's bar with the way along it; the
    /// spot on a leaf.
    /// </summary>
    public struct HandPlace
    {
        /// <summary>What a hand does there (<see cref="HandJob.None"/>: nothing for a hand on it).</summary>
        public HandJob Job;
        public Vector3 Point;
        /// <summary>Out of the thing, to the person.</summary>
        public Vector3 Normal;
        /// <summary>A bar's way (a lever: from its spindle to its free end) and its half thickness, metres.</summary>
        public Vector3 Along;
        public float Radius;
    }
}
