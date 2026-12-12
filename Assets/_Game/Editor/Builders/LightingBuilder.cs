using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's lighting (see <see cref="AssetBuilder"/>): BuildLighting.
    /// </summary>
    public static class LightingBuilder
    {
        /// <summary>Where the rectangle lamps' table lies (loaded by <see cref="Stealth.Level.PanelLights"/>).</summary>
        const string LtcPath = Root + "/Resources/Lighting/LtcGgx.asset";

        const string LtcSource = Root + "/Art/Textures/Lighting/ltc_ggx.bytes";

        /// <summary>
        /// The table the ceiling panels' highlights are drawn with (linearly transformed cosines for GGX, 64 × 64 half
        /// floats from Tools/Art/ltc_table.py): a texture with no mips and no compression, read in linear space.
        /// </summary>
        internal static void BuildLighting()
        {
            if (!s_Force && AssetDatabase.LoadAssetAtPath<Texture2D>(LtcPath) != null) return;
            if (!File.Exists(LtcSource)) { Debug.LogWarning($"[Builder] {LtcSource} is missing: run python Tools/Art/ltc_table.py"); return; }
            var bytes = File.ReadAllBytes(LtcSource);
            var tex = new Texture2D(64, 64, GraphicsFormat.R16G16B16A16_SFloat, TextureCreationFlags.None)
            {
                name = "LtcGgx",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 0,
            };
            tex.SetPixelData(bytes, 0);
            tex.Apply(false, false);
            Directory.CreateDirectory(Path.GetDirectoryName(LtcPath));
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(LtcPath);
            if (old != null)
            {
                EditorUtility.CopySerialized(tex, old);
                EditorUtility.SetDirty(old);
                Object.DestroyImmediate(tex);
            }
            else AssetDatabase.CreateAsset(tex, LtcPath);
        }
    }
}
