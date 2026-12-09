using System;
using UnityEngine;

namespace Stealth.Configs
{
    /// <summary>
    /// The modelling language of a style (Tools/Blender/style_families.py rebuilds every model per family; the realistic
    /// family also swaps furniture for CC0 scanned models and uses PBR materials; the derelict family is the abandoned
    /// sci-fi facility: dented, panelled, self-made grimy PBR surfaces and its own furniture). Append only.
    /// </summary>
    public enum ModelFamily { None, Lowpoly, Toy, Lofi, Clean, Realistic, Derelict }

    /// <summary>
    /// The families the game still has (2026-11-30: one style, "Quiet facility", in the realistic family; the abandoned
    /// station's furniture in the derelict one). Lowpoly, Toy, Lofi and Clean are gone with the storybook and the old
    /// styles — their values stay in the enum only so saved data keeps its numbers.
    /// </summary>
    public static class ModelFamilies
    {
        public static bool InUse(ModelFamily f) => f is ModelFamily.None or ModelFamily.Realistic or ModelFamily.Derelict;
    }
}
