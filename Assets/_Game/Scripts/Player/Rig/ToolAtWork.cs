using UnityEngine;

namespace Stealth.Player
{
    /// <summary>A held tool on a thing of the world this frame (<see cref="HumanRig.Tool"/>).</summary>
    internal struct ToolAtWork
    {
        /// <summary>How far the hand has gone to it, 0 (held before the eyes) … 1 (on it).</summary>
        public float Weight;
        /// <summary>Where its working end is and which way it points, world; its turn about itself, degrees (+ the way a screw comes out).</summary>
        public Vector3 Point, Into;
        public float Spin;
        /// <summary>...and between which two turns it goes back and forth at its thing: the body leans for the farther of them, not to and fro with every stroke.</summary>
        public float SpinFrom, SpinTo;
        /// <summary>The place the trunk leans for (the next thing's, as soon as the tool leaves for it), and no further than this, degrees.</summary>
        public Vector3 LeansFor;
        public float Lean;
        /// <summary>The tool's working end, and the way it points, in the frame of its grip's anchor (<see cref="HeldGrip"/>).</summary>
        public Vector3 End, Tip;
    }
}
