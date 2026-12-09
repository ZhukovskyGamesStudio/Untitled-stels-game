using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// A model replaced as a whole in one family (a CC0 scanned desk for ours): placed in the model's space. The replacement
    /// is loadable (P27): it loads with a house that places one of <see cref="Kinds"/> (none listed: with every house).
    /// </summary>
    [Serializable]
    public class PropReplacement
    {
        public ModelFamily Family;
        [Tooltip("The Body mesh of our model: where it is, the replacement goes")] public Mesh Key;
        public Unity.Loading.Loadable<GameObject> Prefab;
        [Tooltip("The furniture kinds whose prefab carries the key (filled by the asset builder); empty — something always in the game carries it, load it with every house")]
        public Stealth.Level.PropKind[] Kinds = new Stealth.Level.PropKind[0];
        public Vector3 Position;
        public Vector3 Scale = Vector3.one;
        [Tooltip("The replacement brings its own screens: hide our glowing Eye parts too")] public bool HideGlow;
    }
}
