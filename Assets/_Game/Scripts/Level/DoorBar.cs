using System;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>What a hand takes on one face of a door's leaf (<see cref="DoorHandle.Bars"/>; the asset builder's word).</summary>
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
    }
}
