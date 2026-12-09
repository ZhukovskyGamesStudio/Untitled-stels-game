using System;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>One material for another.</summary>
    [Serializable]
    public struct MaterialSwap
    {
        [Tooltip("The material the models carry (Art/Materials)")] public Material From;
        public Material To;
    }
}
