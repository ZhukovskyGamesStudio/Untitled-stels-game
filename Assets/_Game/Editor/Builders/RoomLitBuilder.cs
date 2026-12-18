using System.Linq;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's last word on which lit shader a material wears (see <see cref="AssetBuilder"/>): every opaque one
    /// on URP's goes onto the game's own version of it (<see cref="MaterialGloss.RoomLitShader"/>), which reads the room's
    /// light per pixel. Runs over all of them, whoever made them — a builder goes on making a plain URP Lit material.
    /// </summary>
    public static class RoomLitBuilder
    {
        /// <summary>The cutout by the name the forward pass asks it under (Art/Shaders/Lit.shader).</summary>
        const string CutoutKeyword = "_STEALTH_CUTOUT";

        /// <summary>What URP's shader can do and ours cannot: a material that asks for it stays.</summary>
        static readonly string[] Missing = { "_PARALLAXMAP", "_SPECULAR_SETUP", "_RECEIVE_SHADOWS_OFF", "_SPECULARHIGHLIGHTS_OFF", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A" };

        internal static void MoveMaterials()
        {
            var ours = Shader.Find(MaterialGloss.RoomLitShader);
            var stock = Shader.Find(MaterialGloss.LitShader);
            if (ours == null || stock == null) { Debug.LogError($"[Builder] no shader {(ours == null ? MaterialGloss.RoomLitShader : MaterialGloss.LitShader)}"); return; }
            int moved = 0, all = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat") || path.StartsWith(CityPrefabBuilder.CityMaterialsDir + "/")) continue; // (the city: outside, no room's light)
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || !MaterialGloss.Plain(m.shader)) continue;
                var to = Opaque(m) && !Missing.Any(m.IsKeywordEnabled) ? ours : stock;
                if (to == ours) all++;
                bool cutout = m.IsKeywordEnabled("_ALPHATEST_ON");
                if (m.shader == to && (to == stock || m.IsKeywordEnabled(CutoutKeyword) == cutout)) continue;
                var keywords = m.shaderKeywords;
                int queue = m.rawRenderQueue; // (-1: the shader's own)
                m.shader = to;
                m.shaderKeywords = keywords;
                m.renderQueue = queue;
                if (to == ours && cutout) m.EnableKeyword(CutoutKeyword);
                else m.DisableKeyword(CutoutKeyword);
                EditorUtility.SetDirty(m);
                moved++;
            }
            Debug.Log($"[Builder] {all} materials on {MaterialGloss.RoomLitShader} ({moved} changed now)");
        }

        static bool Opaque(Material m) =>
            m.renderQueue < (int)RenderQueue.Transparent && !m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && (!m.HasProperty("_Surface") || m.GetFloat("_Surface") < 0.5f);
    }
}
