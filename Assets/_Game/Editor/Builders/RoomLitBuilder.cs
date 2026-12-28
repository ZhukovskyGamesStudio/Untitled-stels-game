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
    /// light per pixel, and so does a see-through layer (<see cref="MaterialGloss.Layer"/>: a stain, a web), blended as
    /// that shader draws it. Glass (<see cref="MaterialGloss.Glass"/>) goes onto <see cref="MaterialGloss.GlassShader"/>. Runs over all of them, whoever made them — a builder goes on making a plain URP Lit material.
    /// </summary>
    public static class RoomLitBuilder
    {
        /// <summary>The cutout by the name the forward pass asks it under (Art/Shaders/Lit.shader).</summary>
        const string CutoutKeyword = "_STEALTH_CUTOUT";

        /// <summary>A see-through layer, drawn under its coverage: without it the pass draws the whole sheet solid.</summary>
        const string LayerKeyword = "_STEALTH_LAYER";

        /// <summary>What URP's shader can do and ours cannot: a material that asks for it stays.</summary>
        static readonly string[] Missing = { "_PARALLAXMAP", "_SPECULAR_SETUP", "_RECEIVE_SHADOWS_OFF", "_SPECULARHIGHLIGHTS_OFF", "_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A" };

        internal static void MoveMaterials()
        {
            var ours = Shader.Find(MaterialGloss.RoomLitShader);
            var stock = Shader.Find(MaterialGloss.LitShader);
            var glass = Shader.Find(MaterialGloss.GlassShader);
            if (ours == null || stock == null || glass == null) { Debug.LogError($"[Builder] no shader {(ours == null ? MaterialGloss.RoomLitShader : stock == null ? MaterialGloss.LitShader : MaterialGloss.GlassShader)}"); return; }
            int moved = 0, all = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue; // (the city's too: the sky's light and what the eye makes of the outside, StealthOpenSky)
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || !MaterialGloss.Plain(m.shader)) continue;
                bool layer = !Opaque(m) && MaterialGloss.Layer(m.name);
                var to = (layer || Opaque(m)) && !Missing.Any(m.IsKeywordEnabled) ? ours : !Opaque(m) && MaterialGloss.Glass(m.name) ? glass : stock;
                if (to == ours) all++;
                bool cutout = m.IsKeywordEnabled("_ALPHATEST_ON");
                bool sheet = to == ours && layer;
                bool blended = (!sheet || Covers(m)) && m.IsKeywordEnabled(LayerKeyword) == sheet;
                if (m.shader == to && blended && (to != ours || m.IsKeywordEnabled(CutoutKeyword) == cutout)) continue;
                var keywords = m.shaderKeywords;
                int queue = m.rawRenderQueue; // (-1: the shader's own)
                m.shader = to;
                m.shaderKeywords = keywords;
                m.renderQueue = queue;
                if (to == ours && cutout) m.EnableKeyword(CutoutKeyword);
                else m.DisableKeyword(CutoutKeyword);
                if (sheet) m.EnableKeyword(LayerKeyword);
                else m.DisableKeyword(LayerKeyword);
                if (sheet)
                {
                    // (our shader hands a layer's colour out under its coverage: LitRoom.hlsl. URP's own check of a
                    // material, which set these on its shader whatever a builder wrote, does not run on ours)
                    m.SetFloat("_SrcBlend", (float)BlendMode.One);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                }
                EditorUtility.SetDirty(m);
                moved++;
            }
            Debug.Log($"[Builder] {all} materials on {MaterialGloss.RoomLitShader} ({moved} changed now)");
        }

        /// <summary>A layer's blend as our shader draws it: its colour comes out under its coverage already.</summary>
        internal static bool Covers(Material m) =>
            m.GetFloat("_SrcBlend") == (float)BlendMode.One && m.GetFloat("_DstBlend") == (float)BlendMode.OneMinusSrcAlpha
            && m.GetFloat("_SrcBlendAlpha") == (float)BlendMode.One && m.GetFloat("_DstBlendAlpha") == (float)BlendMode.OneMinusSrcAlpha
            && m.GetFloat("_ZWrite") == 0f;

        static bool Opaque(Material m) =>
            m.renderQueue < (int)RenderQueue.Transparent && !m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && (!m.HasProperty("_Surface") || m.GetFloat("_Surface") < 0.5f);
    }
}
