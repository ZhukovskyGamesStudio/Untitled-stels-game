using System;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a hand takes on one face of a door's leaf (<see cref="DoorHandle.Bars"/>, <see cref="Vehicles.CarOpening.Bars"/>; the asset builder's word).</summary>
    [Serializable]
    public struct DoorBar
    {
        [Tooltip("The handle on its leaf: its origin on the leaf's face, +Z out of it (a face without one: an empty spot, the palm only).")]
        [SerializeField] internal Transform On;
        [Tooltip("The bar's middle and the way it runs, in the handle's own space, and how thick it is from its middle line, metres (0: no bar to take).")]
        [SerializeField] internal Vector3 Middle, Along;
        [SerializeField] internal float Radius;
        [Tooltip("A lever: it turns down under the hand.")]
        [SerializeField] internal bool Turns;

        /// <summary>The way out of the face it is on, in the world.</summary>
        internal readonly Vector3 Face => On.TransformVector(Vector3.forward).normalized;

        /// <summary>The fist round it, where it is now.</summary>
        internal readonly HandPlace Held => new()
        {
            Job = HandJob.Lever, Normal = Face, Radius = Radius, Point = On.TransformPoint(Middle), Along = On.TransformVector(Along).normalized,
        };

        /// <summary>The bar nearest (over the floor) to a person at <paramref name="from"/>, of those on a face towards them; −1: there is none.</summary>
        internal static int Nearest(DoorBar[] bars, Vector3 from)
        {
            int side = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < bars.Length; i++)
            {
                if (bars[i].On == null) continue;
                var to = from - bars[i].On.position;
                to.y = 0f;
                if (Vector3.Dot(to, bars[i].Face) <= 0f || to.sqrMagnitude >= best) continue;
                best = to.sqrMagnitude;
                side = i;
            }
            return side;
        }
    }
}
