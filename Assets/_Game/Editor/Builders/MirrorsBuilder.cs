using Stealth.Level;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        /// The live mirror (<see cref="LiveMirror"/>): a camera that films the reflection of the nearest mirror looked at
        /// into a linear HDR picture (saved once under Art/Textures/Screens), and the view that shows it on the mirror.
        /// </summary>
        internal static GameObject BuildLiveMirror()
        {
            var root = new GameObject("LiveMirror");
            var live = root.AddComponent<LiveMirror>();
            root.AddComponent<KeepUnmerged>(); // (its view moves from mirror to mirror: never static-batched)
            var camera = Child(root.transform, "Camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.depth = -15f; // (before the player's view, which shows its picture)
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 18f;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            // not the view itself, world-space text and the interface; the own body is in (LiveMirror.WholeBody)
            camera.cullingMask = ~LayerMask.GetMask("TransparentFX", "WorldText", "UI"); // (the marked are in: their outlines are held off, XrayPasses.Hold)
            // a game camera, like the terminal feeds: URP's full-screen features (the room's bounce and fill, the gas) skip
            // reflection cameras, and the mirror showed a darker room than the one it faces; with no shadows of its own
            // (renderShadows off: one shadow atlas a frame), its lamps light without shadows (the shadow cache skips it too)
            camera.cameraType = CameraType.Game;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false; // (linear light: the player's view applies exposure and tone mapping to it)
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            var target = MirrorTarget();
            camera.targetTexture = target;
            var view = Child(root.transform, "View");
            view.layer = LayerMask.NameToLayer("TransparentFX");
            var filter = view.AddComponent<MeshFilter>();
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MirrorViewMaterial(target);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            live.Mirror = camera;
            live.View = filter;
            live.Target = target;
            return root;
        }

        /// <summary>The live mirror's picture: half-float, its own depth, saved once.</summary>
        static RenderTexture MirrorTarget()
        {
            string dir = Root + "/Art/Textures/Screens";
            EnsureFolder(dir);
            string path = $"{dir}/mirror.renderTexture";
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
            if (rt != null) return rt;
            rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "mirror", useMipMap = false, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            AssetDatabase.CreateAsset(rt, path);
            return rt;
        }

        /// <summary>What shows the live picture (Stealth/MirrorView): the reflection through the mirror's state sheet.</summary>
        static Material MirrorViewMaterial(RenderTexture target)
        {
            string path = $"{MaterialsDir}/Props/MirrorView.mat";
            var shader = Shader.Find("Stealth/MirrorView");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader) { name = "MirrorView" }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;
            m.SetTexture("_MirrorTex", target);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{SurfacesBuilder.CoverTextures}/mirror.png"));
            m.SetFloat("_Reflectance", 0.9f);
            m.SetFloat("_Clean", 0.8f);
            EditorUtility.SetDirty(m);
            return m;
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
