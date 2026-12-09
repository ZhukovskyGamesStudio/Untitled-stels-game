using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>Every model mesh and its variant in one family (Art/Models/Styles/&lt;Family&gt;).</summary>
    [Serializable]
    public class MeshVariants
    {
        public ModelFamily Family;
        public Mesh[] From = new Mesh[0];
        public Mesh[] To = new Mesh[0];
    }

    /// <summary>Every material of the world and its version in one family (flat, glossy plastic, pixel, PBR…).</summary>
    [Serializable]
    public class MaterialVariants
    {
        public ModelFamily Family;
        public Material[] From = new Material[0];
        public Material[] To = new Material[0];
    }

    /// <summary>
    /// Wear levels of one material (painted metal from clean to rotten): every object picks one by where it stands
    /// (<see cref="WearMath.Pick"/>), so no two cupboards rust the same way. Visual only.
    /// </summary>
    [Serializable]
    public class WearVariants
    {
        public Material From;
        [Tooltip("From the least worn to the most")] public Material[] To = new Material[0];
    }
}
