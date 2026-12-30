using System;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// A piece of furniture with a part in the house's one accent (a ward bed's panel, its curtain, the visitor's sofa): the
    /// part is painted in the colour of the hospital's finish, the one its handrails and signs wear (<see cref="DecorLooks.AccentOf"/>).
    /// The builder paints the first colour, so a piece that stands outside a house is whole too.
    /// </summary>
    public class AccentParts : MonoBehaviour
    {
        /// <summary>One part and what it is painted in, a colour a finish in the finishes' order.</summary>
        [Serializable]
        internal struct Part
        {
            public MeshRenderer Renderer;
            public Material[] Colours;
        }

        [Tooltip("The parts in the house's accent, each with its material for every finish.")]
        [SerializeField] internal Part[] Parts = new Part[0];

        /// <summary>Paints the parts for the house's finish (before the style dresses the piece).</summary>
        public void Wear(int finish)
        {
            foreach (var p in Parts)
                if (p.Renderer != null && p.Colours.Length > 0) p.Renderer.sharedMaterial = p.Colours[Mathf.Clamp(finish, 0, p.Colours.Length - 1)];
        }
    }
}
