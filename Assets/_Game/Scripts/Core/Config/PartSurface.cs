using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>The surface of one part of one model.</summary>
    [Serializable]
    public struct PartSurface
    {
        [Tooltip("The part's mesh (in its model's FBX)")] public Mesh Mesh;
        [Tooltip("The material it carries")] public Material From;
        public Material To;
    }
}
