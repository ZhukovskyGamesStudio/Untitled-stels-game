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
            BuildLampBakeKit();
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

        /// <summary>Where the compute shaders of the house's baked lamp shadows are named (loaded by <see cref="Stealth.Level.LampBakeKit.Load"/>).</summary>
        const string KitPath = Root + "/Resources/" + Stealth.Level.LampBakeKit.ResourcePath + ".asset";

        /// <summary>
        /// The kit of the baked lamp shadows: the software ray tracer's own compute shaders (a player keeps none of the
        /// package's otherwise), the bake's kernel and its fill, named by an asset in Resources so that the player holds them.
        /// </summary>
        internal static void BuildLampBakeKit()
        {
            var kit = AssetDatabase.LoadAssetAtPath<Stealth.Level.LampBakeKit>(KitPath);
            if (!s_Force && kit != null && kit.Whole) return;
            var sources = Stealth.Level.LampBakeKit.Sources;
            var shaders = new ComputeShader[sources.Length];
            for (int i = 0; i < sources.Length; i++)
            {
                shaders[i] = AssetDatabase.LoadAssetAtPath<ComputeShader>(sources[i]);
                if (shaders[i] == null) { Debug.LogWarning($"[Builder] no compute shader at {sources[i]}: the baked lamp shadows' kit is not written"); return; }
            }
            if (kit == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(KitPath));
                kit = ScriptableObject.CreateInstance<Stealth.Level.LampBakeKit>();
                kit.Set(shaders);
                AssetDatabase.CreateAsset(kit, KitPath);
            }
            else
            {
                kit.Set(shaders);
                EditorUtility.SetDirty(kit);
            }
        }
    }
}
