using Stealth.Player;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// What a player sees of himself is his own person (<see cref="HumanRig"/>) without its head: a person of
    /// a figure whose arms are a part of their own has the head's skin as a part of its own (the view only hides it); an older one (head and
    /// hands in one part) gets a copy of the skin without the head and the neck here (from inside his own head only torn
    /// edges of the face were seen, and down the empty collar) — Art/Models/Humans/View. The hand holding a thing in the
    /// view is the body's own, put there by IK (HumanRig.HoldInView): nothing is made for it.
    /// </summary>
    public static class OwnViewBuilder
    {
        const string OwnViewDir = ModelsDir + "/Humans/View";

        /// <summary>The arms' skin as a part of its own (tinted the skin's tone like the head: its name starts the same).</summary>
        const string HumanArmsPart = "AccentHeadArms";

        /// <summary>The share of each vertex that hangs on the bones <paramref name="pick"/> names.</summary>
        static float[] WeightOn(SkinnedMeshRenderer r, System.Func<string, bool> pick)
        {
            var on = r.bones.Select(b => b != null && pick(b.name)).ToArray();
            return r.sharedMesh.boneWeights.Select(w =>
            {
                float s = 0f;
                if (w.weight0 > 0f && on[w.boneIndex0]) s += w.weight0;
                if (w.weight1 > 0f && on[w.boneIndex1]) s += w.weight1;
                if (w.weight2 > 0f && on[w.boneIndex2]) s += w.weight2;
                if (w.weight3 > 0f && on[w.boneIndex3]) s += w.weight3;
                return s;
            }).ToArray();
        }

        static Mesh MeshAsset(string name, Mesh fresh)
        {
            EnsureFolder(OwnViewDir);
            string path = $"{OwnViewDir}/{name}.asset";
            fresh.name = name;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(fresh, path); return fresh; }
            EditorUtility.CopySerialized(fresh, old); // (the same asset: the prefabs keep their reference)
            old.name = name;
            EditorUtility.SetDirty(old);
            Object.DestroyImmediate(fresh);
            return old;
        }

        /// <summary>Fills in <see cref="HumanRig.Skin"/>, <see cref="HumanRig.OwnSkin"/> and the arms of the view for a rig being built.</summary>
        internal static void AddOwnView(HumanRig rig, string who)
        {
            var skin = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "AccentHead");
            if (skin == null || !skin.sharedMesh.isReadable) { Debug.LogWarning($"[Builder] human_{who}: no readable AccentHead, no own view"); return; }
            // a person whose arms are a part of their own: the head's part is hidden in the own view, nothing else is needed
            if (rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r => r.name == HumanArmsPart))
            {
                rig.Skin = skin;
                rig.HeadAlone = true;
                rig.OwnSkin = null;
                return;
            }
            // the skin without its head and neck: a second renderer on the same bones, off until the owner looks out of it
            var head = WeightOn(skin, b => b is "head" or "neck");
            var mesh = Object.Instantiate(skin.sharedMesh);
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var kept = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                    if (head[tris[i]] < 0.05f && head[tris[i + 1]] < 0.05f && head[tris[i + 2]] < 0.05f) kept.AddRange(new[] { tris[i], tris[i + 1], tris[i + 2] });
                mesh.SetTriangles(kept, s);
            }
            var own = Object.Instantiate(skin, skin.transform.parent);
            own.name = "AccentHeadOwn";
            own.sharedMesh = MeshAsset($"own_{who}_skin", mesh);
            own.shadowCastingMode = ShadowCastingMode.Off;
            own.enabled = false;
            rig.Skin = skin;
            rig.OwnSkin = own;
        }
    }
}
