using Stealth.Level;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's mirrors (see <see cref="AssetBuilder"/>).
    /// </summary>
    public static class MirrorsBuilder
    {
        /// <summary>Materials whose answer is their own, whatever the rule says (the car's glass: only darkens what is behind it).</summary>
        internal static readonly HashSet<string> OwnMirror = new() { "CarGlass", "ClinicDoorBaked" }; // (the baked door: matt laminate and steel in one mask — its steel mirrors)

        /// <summary>
        /// Only what is glossy or metal mirrors its room (<see cref="RoomProbes.Mirrors"/>): every lit material of the game
        /// is measured (<see cref="MaterialGloss"/>) and the matt ones leave the room's picture alone. Runs last, over all
        /// of them, whoever made them — a material made tomorrow follows the rule without knowing of it.
        /// </summary>
        internal static void OnlyGlossMirrors()
        {
            int matt = 0, all = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue; // (a material inside an imported model is the importer's: it is not shown as it is)
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!MaterialGloss.Lit(m) || OwnMirror.Contains(m.name)) continue;
                all++;
                if (!GlossMirror(m, out bool mirrors)) EditorUtility.SetDirty(m);
                if (!mirrors) matt++;
            }
            Debug.Log($"[Builder] {all - matt} of {all} lit materials mirror their room");
        }

        /// <summary>
        /// The rule on one lit material (not one of <see cref="OwnMirror"/>): <paramref name="mirrors"/> — whether it mirrors
        /// its room; true when it already followed the rule, false when it was changed now (not marked dirty here).
        /// </summary>
        internal static bool GlossMirror(Material m, out bool mirrors)
        {
            var (smoothness, metal) = MaterialGloss.Of(m);
            mirrors = RoomProbes.Mirrors(smoothness, metal);
            if (m.IsKeywordEnabled(MaterialGloss.NoMirrorKeyword) == !mirrors &&
                (!m.HasProperty(MaterialGloss.MirrorProperty) || Mathf.Approximately(m.GetFloat(MaterialGloss.MirrorProperty), mirrors ? 1f : 0f))) return true;
            if (m.HasProperty(MaterialGloss.MirrorProperty)) m.SetFloat(MaterialGloss.MirrorProperty, mirrors ? 1f : 0f);
            if (mirrors) m.DisableKeyword(MaterialGloss.NoMirrorKeyword);
            else m.EnableKeyword(MaterialGloss.NoMirrorKeyword);
            return false;
        }
    }
}
