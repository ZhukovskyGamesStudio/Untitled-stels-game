using Stealth.Configs;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's styles (see <see cref="AssetBuilder"/>): BuildStyles, BuildStyleModels.
    /// </summary>
    public static class StylesBuilder
    {
        internal const string StylesDir = DataDir + "/Styles";

        internal const string StyleConfigPath = StylesDir + "/Styles.asset";

        const string FxaaMaterialPath = StylesDir + "/ScreenFxaa.mat";

        const string FxaaShaderPath = Root + "/Art/Shaders/ScreenFxaa.shader";

        internal const string PcRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string TaaShaderPath = Root + "/Art/Shaders/StealthTemporalAA.shader";
        const string PostProcessDataPath = "Assets/Settings/StealthPostProcessData.asset";


        /// <summary>
        /// Visual styles: the whole-screen filter on the PC renderer, the style assets (created once from the definitions
        /// below and then tuned by hand; REBUILD_STYLES=1 recreates them) and the materials of the world sorted by kind.
        /// </summary>
        internal static void BuildStyles()
        {
            // (each part timed in the log, "[Builder]   styles: <part> <s>": the step costs minutes even with nothing missing)
            var part = System.Diagnostics.Stopwatch.StartNew();
            void Part(string name) { Debug.Log($"[Builder]   styles: {name} {part.Elapsed.TotalSeconds:F1} s"); part.Restart(); }
            EnsureFolder(StylesDir);
            // (the whole-screen style filter — outlines, hatching, pixels, 1-bit — went with the storybook, 2026-11-30:
            // the one style left draws none of it, and its pass was a full-screen copy every frame for nothing)
            RemoveRendererFeature("StyleScreen");
            AddFxaaFeature();
            AddTaaDisocclusion();
            AddXrayFeature();
            AddHauntFeatures();
            AddWorldTextFeature();
            AddGasFeature();
            AddFieldFeature();
            AddBounceFeature();
#if URP_SCREEN_SPACE_REFLECTION
            ReflectionsBuilder.AddReflectionFeature();
#endif
            Part("renderer features");

            StyleKitBuilder.BuildKitMaterials();
            FamiliesBuilder.BuildExternalKitMaterials();
            SurfacesBuilder.BuildFinishes();
            Part("kit materials and finishes");
            HumansBuilder.BuildHumanRig(); // the scientist: no style shows him now (the derelict station shows the departments too), the prefab stays for a style that wants him
            Part("human rig");
            // REBUILD_STYLES=1: every style from its definition below; REBUILD_STYLES=S16_Derelict: only the ones named
            var rebuildList = (Environment.GetEnvironmentVariable("REBUILD_STYLES") ?? "").Split(',').Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
            bool rebuildAll = rebuildList.Contains("1");
            var styles = new List<VisualStyle>();
            foreach (var def in StyleDefinitions())
            {
                var path = $"{StylesDir}/{def.name}.asset";
                var asset = AssetDatabase.LoadAssetAtPath<VisualStyle>(path);
                if (asset != null && (rebuildAll || rebuildList.Contains(def.name))) { EditorUtility.CopySerialized(def, asset); asset.name = def.name; EditorUtility.SetDirty(asset); }
                // ROOM_LOOKS=1: only the rooms' finishes (walls, ceilings, floors) anew from the definitions, the rest of a
                // hand-tuned style kept
                else if (asset != null && Environment.GetEnvironmentVariable("ROOM_LOOKS") == "1")
                {
                    asset.Geometry.RoomLooks = def.Geometry.RoomLooks;
                    asset.Geometry.RoomFloors = def.Geometry.RoomFloors;
                    EditorUtility.SetDirty(asset);
                }
                if (asset == null) { AssetDatabase.CreateAsset(def, path); asset = def; }
                FillGenerated(asset, def);
                styles.Add(asset);
            }
            Part("style assets");

            var config = AssetDatabase.LoadAssetAtPath<StyleConfig>(StyleConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<StyleConfig>();
                AssetDatabase.CreateAsset(config, StyleConfigPath);
            }
            config.Styles = styles.ToArray();
            // the game's look: the one style (the quiet facility)
            if (config.Default == null || !styles.Contains(config.Default)) config.Default = styles.FirstOrDefault(s => s.name == "S16_Derelict");
            config.Building = MaterialsIn("Environment");
            config.Furniture = MaterialsIn("Props");
            config.Robots = MaterialsIn("Robots");
            config.Players = MaterialsIn("Player");
            config.Loot = MaterialsIn("Items");
            var kits = StyleKitBuilder.BuildStyleKits();
            config.Kit = kits[(int)ModelFamily.None];
            SurfacesBuilder.PrintCovers();
            Part("kits and covers");
            SurfacesBuilder.BuildSurfaceSets();
            Part("surface sets");
            // the house kinds' looks and the families are loadable (P27 step 4): a house loads its own
            config.Houses = HouseLooksBuilder.BuildHouseLooks().Select(FamilyContentBuilder.LoadableOf).ToArray();
            Part("house looks");
            config.Batch = StyleKitBuilder.BuildBatchHolder();
            config.ShadowCaster = StyleKitBuilder.BuildShadowCaster("ShadowCaster", 2f);
            config.ShadowCasterTwoSided = StyleKitBuilder.BuildShadowCaster("ShadowCasterTwoSided", 0f);
            StyleKitBuilder.AddShadowCacheFeature(config.ShadowCaster);
            Part("batch and shadow casters");
            config.Families = FamilyContentBuilder.BuildFamilyContents(kits, config);
            Part("family contents");
            config.StyleModels = BuildStyleModels(styles);
            Part("style models");
            config.Wardrobe = HumansBuilder.BuildWardrobe();
            Part("wardrobe");
            config.PlayerHumans = HumansBuilder.BuildDepartmentHumans();
            Part("department humans");
            if (config.PlayerOutfits == null || config.PlayerOutfits.Length == 0) config.PlayerOutfits = HumansBuilder.DefaultOutfits();
            EditorUtility.SetDirty(config);

            var root = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigBuilder.GameConfigPath);
            if (root != null && root.Styles != config) { root.StylesAsset = FamilyContentBuilder.LoadableOf(config); EditorUtility.SetDirty(root); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Models designed for one style: every robot, device and sensor module (Tools/Blender/build_bestiary.py →
        /// Art/Models/Styles/PerStyle/&lt;style&gt;/&lt;model&gt;__&lt;style&gt;.fbx), matched to the original model by mesh name.
        /// </summary>
        static StyleMeshes[] BuildStyleModels(List<VisualStyle> styles)
        {
            var list = new List<StyleMeshes>();
            foreach (var style in styles)
            {
                var dir = $"{ModelsDir}/Styles/PerStyle/{style.name}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var from = new List<Mesh>();
                var to = new List<Mesh>();
                foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal))
                {
                    var file = Path.GetFileNameWithoutExtension(path);
                    int cut = file.LastIndexOf("__", System.StringComparison.Ordinal);
                    if (cut < 0) continue;
                    if (Level.VisualStyles.Creature(file.Substring(0, cut))) continue; // the robots look the same in every style (VisualStyles.Invariant)
                    string original;
                    try { original = ModelPath(file.Substring(0, cut)); }
                    catch (FileNotFoundException) { continue; }
                    var originals = AssetDatabase.LoadAllAssetsAtPath(original).OfType<Mesh>().ToDictionary(m => m.name, m => m);
                    // (by name: in no fixed order, the list was saved anew by every build)
                    foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderBy(m => m.name, System.StringComparer.Ordinal))
                        if (originals.TryGetValue(mesh.name, out var o)) { from.Add(o); to.Add(mesh); }
                }
                if (from.Count > 0) list.Add(new StyleMeshes { Style = style, From = from.ToArray(), To = to.ToArray() });
            }
            // the players by department (Tools/Blender/players.py → Styles/Players/player__<style>__<department>.fbx)
            var player = AssetDatabase.LoadAllAssetsAtPath(ModelPath("player")).OfType<Mesh>().ToDictionary(m => m.name, m => m);
            string[] departments = { "backend", "qa", "sysadmin", "designer" };
            foreach (var style in styles)
                for (int d = 0; d < departments.Length; d++)
                {
                    var path = $"{ModelsDir}/Styles/Players/player__{style.name}__{departments[d]}.fbx";
                    var meshes = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Where(m => player.ContainsKey(m.name)).OrderBy(m => m.name, System.StringComparer.Ordinal).ToArray();
                    if (meshes.Length == 0) continue;
                    list.Add(new StyleMeshes { Style = style, Variant = d, From = meshes.Select(m => player[m.name]).ToArray(), To = meshes });
                }
            return list.ToArray();
        }

        internal static Material[] MaterialsIn(string category) =>
            AssetDatabase.FindAssets("t:Material", new[] { $"{MaterialsDir}/{category}" })
                .Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null).OrderBy(m => m.name).ToArray();

        const string XrayMaterialPath = MaterialsDir + "/FX/MarkedXray.mat";

        /// <summary>
        /// Robots marked by a teammate are seen through walls: a RenderObjects pass draws the Marked layer
        /// (<see cref="Stealth.Enemies.Detector.XrayLayer"/>) again where it is hidden (depth test Greater), as a red glow.
        /// </summary>
        static void AddXrayFeature()
        {
            AddXray(XrayMaterialPath, "MarkedXray", new[] { "MarkedXrayVisible", "MarkedXray", "MarkedXrayOutline", "MarkedXrayFill" }, Stealth.Enemies.Detector.XrayLayer,
                null, null);
            // marked things (loot, crates, panels…): the same three passes on their own layer, in yellow-green
            AddXray(MaterialsDir + "/FX/MarkedThingXray.mat", "MarkedThingXray", new[] { "MarkedThingVisible", "MarkedThing", "MarkedThingOutline", "MarkedThingFill" },
                Stealth.Level.MarkedThings.XrayLayer, new Color(0.75f, 1f, 0.2f, 0.36f), new Color(0.85f, 1f, 0.35f, 1f));
            // Linus crawling in a duct: the team sees where he is, in pale blue
            AddXray(MaterialsDir + "/FX/MuleXray.mat", "MuleXray", new[] { "MuleXrayVisible", "MuleXray", "MuleXrayOutline", "MuleXrayFill" },
                Stealth.Game.StorageBotRules.XrayLayer, new Color(0.35f, 0.75f, 1f, 0.34f), new Color(0.55f, 0.88f, 1f, 1f));
            // Linus on his way to a call (floor or duct): green, so the team sees him coming
            AddXray(MaterialsDir + "/FX/MuleCalledXray.mat", "MuleCalledXray", new[] { "MuleCalledVisible", "MuleCalled", "MuleCalledOutline", "MuleCalledFill" },
                Stealth.Game.StorageBotRules.CalledLayer, new Color(0.3f, 1f, 0.45f, 0.34f), new Color(0.5f, 1f, 0.6f, 1f));
        }

        /// <summary>
        /// The RenderObjects passes of the x-ray shader (in view, mask, outline, fill) on one layer, in this order in the
        /// renderer's list, with their material (colours: null = the shader's).
        /// </summary>
        static void AddXray(string materialPath, string materialName, string[] names, int layer, Color? fill, Color? edge)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            var shader = Shader.Find("Stealth/MarkedXray");
            if (data == null || shader == null) { Debug.LogWarning("[Builder] no PC renderer or x-ray shader: marked things are not seen through walls"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (mat == null)
            {
                EnsureFolder(MaterialsDir + "/FX");
                mat = new Material(shader) { name = materialName };
                if (fill.HasValue) mat.SetColor("_Color", fill.Value);
                if (edge.HasValue) mat.SetColor("_Edge", edge.Value);
                AssetDatabase.CreateAsset(mat, materialPath);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }

            // The passes of the same material, in this order: where it is in view, mask (stencil), outline outside it, fill inside it.
            for (int pass = 0; pass < names.Length; pass++)
            {
                var feature = data.rendererFeatures.OfType<RenderObjects>().FirstOrDefault(f => f.name == names[pass]);
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<RenderObjects>();
                    feature.name = names[pass];
                    AssetDatabase.AddObjectToAsset(feature, data);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                    var so = new SerializedObject(data);
                    var list = so.FindProperty("m_RendererFeatures");
                    var map = so.FindProperty("m_RendererFeatureMap");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    so.ApplyModifiedProperties();
                }
                var s = feature.settings;
                s.passTag = names[pass];
                s.Event = RenderPassEvent.AfterRenderingTransparents;
                s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
                s.filterSettings.LayerMask = 1 << layer;
                s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material;
                s.overrideMaterial = mat;
                s.overrideMaterialPassIndex = pass;
                s.overrideDepthState = true;
                // the first pass marks where the object is in plain view (its own depth); the others draw behind walls only
                s.depthCompareFunction = pass == 0 ? UnityEngine.Rendering.CompareFunction.LessEqual : UnityEngine.Rendering.CompareFunction.Greater;
                s.enableWrite = false;
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }
            // passes of one event run in the list's order: keep ours together and in order (a pass added later lands at the end)
            var order = new SerializedObject(data);
            var features = order.FindProperty("m_RendererFeatures");
            var ids = order.FindProperty("m_RendererFeatureMap");
            int Index(string n)
            {
                for (int i = 0; i < features.arraySize; i++)
                    if (features.GetArrayElementAtIndex(i).objectReferenceValue is ScriptableRendererFeature f && f.name == n) return i;
                return -1;
            }
            for (int k = 1; k < names.Length; k++)
            {
                int prev = Index(names[k - 1]), at = Index(names[k]);
                if (prev < 0 || at < 0 || at == prev + 1) continue;
                int to = at > prev ? prev + 1 : prev;
                features.MoveArrayElement(at, to);
                ids.MoveArrayElement(at, to);
            }
            order.ApplyModifiedProperties();
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// The colour-mad eyes on robots and people (<see cref="Stealth.Level.HauntedSight"/>): two RenderObjects passes after
        /// the opaques draw the renderers with the robot or the people rendering layer once more over themselves (their own
        /// depth, none written) with Stealth/HauntedActors, blended in by the global _Hallucinate. Off in the player unless a
        /// sleeper's eyes are mad; the player's own body (its layer) never.
        /// </summary>
        static void AddHauntFeatures()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            var shader = Shader.Find("Stealth/HauntedActors");
            if (data == null || shader == null) { Debug.LogWarning("[Builder] no PC renderer or haunted shader: the colour-mad eyes leave robots and people as they are"); return; }
            string path = MaterialsDir + "/FX/HauntedActors.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                EnsureFolder(MaterialsDir + "/FX");
                mat = new Material(shader) { name = "HauntedActors" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            var passes = new[] { ("HauntRobots", Stealth.Level.HauntedSight.RobotMask), ("HauntPeople", Stealth.Level.HauntedSight.PeopleMask) };
            for (int pass = 0; pass < passes.Length; pass++)
            {
                var (name, layers) = passes[pass];
                var feature = data.rendererFeatures.OfType<RenderObjects>().FirstOrDefault(f => f.name == name);
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<RenderObjects>();
                    feature.name = name;
                    AssetDatabase.AddObjectToAsset(feature, data);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                    var so = new SerializedObject(data);
                    var list = so.FindProperty("m_RendererFeatures");
                    var map = so.FindProperty("m_RendererFeatureMap");
                    list.arraySize++;
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    so.ApplyModifiedProperties();
                }
                var s = feature.settings;
                s.passTag = name;
                s.Event = RenderPassEvent.AfterRenderingOpaques;
                s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
                s.filterSettings.LayerMask = ~(1 << Stealth.Player.PlayerController.OwnBodyLayer);
                s.filterSettings.RenderingLayerMask = new RenderingLayerMask { value = layers };
                s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material;
                s.overrideMaterial = mat;
                s.overrideMaterialPassIndex = pass;
                s.overrideDepthState = true;
                s.depthCompareFunction = UnityEngine.Rendering.CompareFunction.LessEqual;
                s.enableWrite = false;
                feature.SetActive(true);
                EditorUtility.SetDirty(feature);
            }
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// World-space text (route panels in the sewer, the stash board) is kept out of the normal passes and drawn by a
        /// RenderObjects pass after post-processing: no screen effect eats the letters.
        /// The scene depth still hides it behind walls.
        /// </summary>
        static void AddWorldTextFeature()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (data == null) return;
            int bit = 1 << Stealth.Level.LevelMetrics.WorldTextLayer;
            data.opaqueLayerMask &= ~bit;
            data.transparentLayerMask &= ~bit;
            const string name = "WorldText";
            var feature = data.rendererFeatures.OfType<RenderObjects>().FirstOrDefault(f => f.name == name);
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<RenderObjects>();
                feature.name = name;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedProperties();
            }
            var s = feature.settings;
            s.passTag = name;
            s.Event = RenderPassEvent.AfterRenderingPostProcessing + 1; // after post-processing
            s.filterSettings.RenderQueueType = RenderQueueType.Transparent;
            s.filterSettings.LayerMask = bit;
            s.overrideMode = RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
            s.overrideDepthState = false;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        /// <summary>Takes a renderer feature of ours off the PC renderer (and out of its asset), if it is there.</summary>
        static void RemoveRendererFeature(string name)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (data == null) return;
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            for (int i = list.arraySize - 1; i >= 0; i--)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue is not ScriptableRendererFeature f || f.name != name) continue;
                list.GetArrayElementAtIndex(i).objectReferenceValue = null;
                list.DeleteArrayElementAtIndex(i);
                map.DeleteArrayElementAtIndex(i);
                so.ApplyModifiedProperties();
                AssetDatabase.RemoveObjectFromAsset(f);
                UnityEngine.Object.DestroyImmediate(f, true);
                so.Update();
            }
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// The temporal filter that drops old frames where a mover uncovered what is behind it: PC_Renderer gets its own
        /// post-process data — URP's, with the TAA shader swapped for Hidden/Stealth/TemporalAA — and the pass that keeps
        /// last frame's depth for it (Game.TaaDisocclusionFeature).
        /// </summary>
        static void AddTaaDisocclusion()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(TaaShaderPath);
            if (data == null || shader == null) { Debug.LogWarning("[Builder] no PC renderer or Stealth TAA shader: URP's own temporal filter"); return; }
            var post = AssetDatabase.LoadAssetAtPath<PostProcessData>(PostProcessDataPath);
            if (post == null)
            {
                var urp = AssetDatabase.LoadAssetAtPath<PostProcessData>(UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
                if (urp == null) { Debug.LogWarning("[Builder] URP's post-process data not found: URP's own temporal filter"); return; }
                post = UnityEngine.Object.Instantiate(urp);
                post.name = "StealthPostProcessData";
                AssetDatabase.CreateAsset(post, PostProcessDataPath);
            }
            if (post.shaders.temporalAntialiasingPS != shader) { post.shaders.temporalAntialiasingPS = shader; EditorUtility.SetDirty(post); }
            if (data.postProcessData != post) { data.postProcessData = post; EditorUtility.SetDirty(data); }

            var feature = data.rendererFeatures.OfType<Stealth.Game.TaaDisocclusionFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<Stealth.Game.TaaDisocclusionFeature>();
                feature.name = "TaaDisocclusion";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedProperties();
            }
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// FXAA over the finished picture, after post-processing (the "FXAA" and "temporal + FXAA" smoothing choices).
        /// </summary>
        static void AddFxaaFeature()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(FxaaShaderPath);
            if (shader == null) { Debug.LogWarning("[Builder] FXAA shader not found"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FxaaMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "ScreenFxaa" };
                AssetDatabase.CreateAsset(mat, FxaaMaterialPath);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            AddFullScreenFeature("ScreenFxaa", mat, ScriptableRenderPassInput.None);
        }

        static void AddFullScreenFeature(string name, Material mat, ScriptableRenderPassInput requirements,
            FullScreenPassRendererFeature.InjectionPoint at = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (data == null) { Debug.LogWarning($"[Builder] PC renderer not found: no {name} pass"); return; }
            var feature = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f.name == name);
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = name;
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedProperties();
            }
            feature.injectionPoint = at;
            feature.fetchColorBuffer = true;
            feature.requirements = requirements;
            feature.passMaterial = mat;
            feature.passIndex = 0;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        /// <summary>
        /// Bounced light from the screen (Art/Shaders/ScreenBounce.shader): a full-screen pass over the opaque things, before the
        /// transparent ones and the gas; reads depth and normals. Its strength is the style's (StyleGrade.Bounce).
        /// </summary>
        static void AddBounceFeature()
        {
            const string path = StylesDir + "/ScreenBounce.mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/ScreenBounce.shader");
            if (shader == null) { Debug.LogWarning("[Builder] bounce shader not found"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = "ScreenBounce" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            AddFullScreenFeature("ScreenBounce", mat, ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal, FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents);
        }

        const string GasMaterialPath = StylesDir + "/GasFog.mat";

        /// <summary>
        /// The detectors' fields over the view (Art/Shaders/FieldContour.shader, fed by FieldContours on the level root): a
        /// full-screen pass after the gas and before post-processing, reading depth.
        /// </summary>
        static void AddFieldFeature()
        {
            const string path = StylesDir + "/FieldContour.mat";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/FieldContour.shader");
            if (shader == null) { Debug.LogWarning("[Builder] field contour shader not found"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = "FieldContour" };
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            AddFullScreenFeature("FieldContours", mat, ScriptableRenderPassInput.Depth, FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing);
        }

        const string SkyDir = Root + "/Art/Textures/Sky";

        const string DerelictSkyPath = SkyDir + "/derelict_night.png";
        const string DerelictDaySkyPath = SkyDir + "/derelict_day.png";

        /// <summary>
        /// The gas outside and the sky above it (Stealth.Level.GasView): a full-screen pass before post-processing that
        /// reads depth, and window glass that shows the same outside from within the house.
        /// </summary>
        static void AddGasFeature()
        {
            var shader = Shader.Find("Stealth/GasFog");
            if (shader == null) { Debug.LogWarning("[Builder] gas shader not found"); return; }
            var mat = AssetDatabase.LoadAssetAtPath<Material>(GasMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader) { name = "GasFog" };
                AssetDatabase.CreateAsset(mat, GasMaterialPath);
            }
            else if (mat.shader != shader) { mat.shader = shader; EditorUtility.SetDirty(mat); }
            AddFullScreenFeature("GasFog", mat, ScriptableRenderPassInput.Depth, FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing);

            // window glass: real clear glass (Glass) — the real outside shows through the hole, the room mirrors in it
            var window = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/Environment/Window.mat");
            if (window != null) Glass(window, new Color(0.08f, 0.1f, 0.095f), 0.08f);
        }

        /// <summary>The night sky of the derelict style (Tools/Blender/derelict_sky.py): a lat-long panorama imported as a cubemap.</summary>
        static Cubemap DerelictSky(string path = DerelictSkyPath)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter imp) return null;
            if (imp.textureShape != TextureImporterShape.TextureCube || imp.generateCubemap != TextureImporterGenerateCubemap.Cylindrical ||
                imp.maxTextureSize != 2048)
            {
                imp.textureType = TextureImporterType.Default;
                imp.textureShape = TextureImporterShape.TextureCube;
                imp.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
                imp.sRGBTexture = true;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.filterMode = FilterMode.Bilinear;
                imp.maxTextureSize = 2048;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        /// <summary>
        /// Generated lists a hand-tuned style asset lacks (it was made before they existed): decay decals and posters.
        /// Only fills what is empty, so hand edits stay.
        /// </summary>
        static void FillGenerated(VisualStyle asset, VisualStyle def)
        {
            var a = asset.Geometry;
            var d = def.Geometry;
            bool dirty = false;
            if ((a.FloorDecay == null || a.FloorDecay.Length == 0) && d.FloorDecay.Length > 0) { a.FloorDecay = d.FloorDecay; dirty = true; }
            if ((a.WallDecay == null || a.WallDecay.Length == 0) && d.WallDecay.Length > 0) { a.WallDecay = d.WallDecay; dirty = true; }
            if ((a.Posters == null || a.Posters.Length == 0) && d.Posters.Length > 0) { a.Posters = d.Posters; dirty = true; }
            if (a.DecayDensity <= 0f && d.DecayDensity > 0f) { a.DecayDensity = d.DecayDensity; dirty = true; }
            if (a.PosterChance <= 0f && d.PosterChance > 0f) { a.PosterChance = d.PosterChance; dirty = true; }
            if (a.ThingChance <= 0f && d.ThingChance > 0f) { a.ThingChance = d.ThingChance; dirty = true; }
            if (a.PlayerRig == null && d.PlayerRig != null) { a.PlayerRig = d.PlayerRig; dirty = true; }
            if ((a.RoomFloors == null || a.RoomFloors.Length == 0) && d.RoomFloors.Length > 0) { a.RoomFloors = d.RoomFloors; dirty = true; }
            if ((a.RoomLooks == null || a.RoomLooks.Length == 0) && d.RoomLooks.Length > 0) { a.RoomLooks = d.RoomLooks; dirty = true; }
            if (asset.World.Sky == null && def.World.Sky != null) { asset.World.Sky = def.World.Sky; dirty = true; }
            if (asset.World.Day.Sky == null && def.World.Day.Sky != null) { asset.World.Day.Sky = def.World.Day.Sky; dirty = true; }
            if (dirty) EditorUtility.SetDirty(asset);
        }

        static VisualStyle Style(string asset, string title, string refs, string pitch, Action<VisualStyle> setup)
        {
            var s = ScriptableObject.CreateInstance<VisualStyle>();
            s.name = asset;
            s.Title = title;
            s.References = refs;
            s.Pitch = pitch;
            setup(s);
            return s;
        }

        internal static Color C(float r, float g, float b) => new(r, g, b);

        /// <summary>
        /// The styles. Each is a whole look: models (treatment), architecture and finishes, screen filter, grading, air and
        /// palette — chosen after looking at screenshots of the reference games (see the comparison page).
        /// </summary>
        static IEnumerable<VisualStyle> StyleDefinitions()
        {
            // Sasha's style (merged from feature_visual_style_11_prototype), now the mood without the decay: the abandoned
            // station is a house of its own (HouseKind.Abandoned, Data/Styles/Houses) in every style; here every house keeps
            // its own look in realistic materials, each kind of room in its own finishes
            yield return Style("S16_Derelict", "Тихий комплекс", "Dead Space, SOMA, Alien: Isolation, Signalis", // loc-ok
                "Ночной комплекс, где давно никого нет: настоящие материалы — бетон, краска, плитка, ковролин, у каждой комнаты свои. " + // loc-ok
                "Почти темно — светят только лампы. Свои цвета материалов, зерно, мёртвый город за окнами; у каждого дома свой вид. " + // loc-ok
                "Модели реалистичные, люди похожи на людей.", // loc-ok
                s =>
                {
                    // The light is soft: a moderate exposure under the neutral curve and a fill in the shadows. It had been
                    // a high exposure (2.1 EV) under ACES with next to no fill (an ambient colour is sRGB: 0.07 is 0.5 % of
                    // white): walls near a lamp burnt out, everything a lamp did not reach was black, and each lit
                    // surface bloomed. The colours are the materials' own — the grade was taking a third of the
                    // saturation and tinting what was left green, the palette half of the rest: every room one grey-green.
                    var g = s.Grade;
                    // A film curve and muted colour over lamps that pool their light (LampPool): with the neutral curve, even
                    // lamps and the materials' full colours every room was lit like a toy shop — flat, clean, no depth
                    // (the user: "feels cartoonish"; the same models, relit, did not). Not the old burnt-out look: the
                    // exposure is set so that nothing under a lamp clips and what a lamp does not reach still shows.
                    // (first try: exposure 1.15, contrast +8, fill 0.35 — dark and dim rooms sank to black again; lifted)
                    g.Tonemap = StyleTonemap.AgX; g.Exposure = 1.35f; // (AgX at contrast 1.45, mid-grey 0.16 — the field defaults — chosen over ACES 2026-12-13)
                    g.Contrast = 0f; g.Saturation = -20f;
                    // the look before it, kept to set the two side by side (Settings → Look)
                    s.Old.Has = true; s.Old.Tonemap = StyleTonemap.Neutral; s.Old.Exposure = 0.9f; s.Old.Contrast = -4f; s.Old.Saturation = -8f;
                    s.Old.RoomFill = 0.6f; s.Old.LampPool = 0f; s.Old.Ambient = C(0.10f, 0.103f, 0.108f);
                    // (no green in it: that is the abandoned station's alone, its HouseLook)
                    g.ColorFilter = C(1f, 1f, 1f); g.Temperature = 3f; g.Tint = 0f;
                    g.SplitShadows = C(0.47f, 0.49f, 0.53f); g.SplitHighlights = C(0.55f, 0.52f, 0.47f); g.SplitBalance = 0f; // cool shadows under warm lamps
                    g.BloomIntensity = 0.1f; g.BloomThreshold = 1.2f; g.BloomScatter = 0.6f; // a little glow on what really shines, no halo over the room (0.3 until the lamps' faces got as bright as their light: LightMath.FaceGlow)
                    g.Vignette = 0.2f; g.VignetteColor = C(0f, 0f, 0f);
                    g.ChromaticAberration = 0f; g.FilmGrain = 0.2f; g.Reflections = 1f; g.LensDistortion = 0f; // (no lens defects: they read as a filter over the picture; the grain stays — it dithers the dark gradients)
                    g.Bounce = 0f; g.BounceReach = 1.6f; // off: unblurred, it drew a grainy halo round every glowing lampshade; the room fill does the soft light
                    g.Contact = 0.8f; // small things are grounded where they touch (ContactShadows)
                    g.Probes = 0.6f; // gloss and metal mirror their room (RoomProbes); matt things do not (RoomProbes.Mirrors)
                    // the room's own lamps fill its shadows with their solved bounce (RoomGI: the finishes' colours, furniture in the
                    // way, open doorways), not the even fill (RoomFill 0.45 before it: the same grey on every surface of the room)
                    g.RoomFill = 0f; g.HouseExposure = -0.25f; g.RoomGI = 1f; // (as the light really bounces: at 1.8 with the exposure lowered, lit rooms came out flat - play of 2026-12-10)
                    // a small fill everywhere (sRGB: about 1 % of white) — a room whose lamps are off is dark, a flashlight's
                    // job; a lit room's fill is its own lamps' (CeilingGlow: they light its ceiling and the tops of its walls)
                    s.World.Ambient = C(0.12f, 0.123f, 0.129f); // (0.10 under the neutral curve; the film curve takes some of it back — still under the guard: a room with its lamps off needs a flashlight)
                    s.World.IndoorFog = C(0.014f, 0.016f, 0.019f); s.World.IndoorFogDensity = 0.02f;
                    s.World.LightScale = 1f;
                    // (what was tuned under the old exposure keeps its look: the tunnels' lamps, the gas and the sky outside)
                    s.World.UndergroundLights = 3.2f; s.World.GasFog = C(0.32f, 0.44f, 0.29f); s.World.SkyExposure = 2.3f;
                    // soft ceiling lamps: the diffusers glow evenly and low (not burnt-out white rectangles), hot only in
                    // their middle, with a pool of light on the ceiling round the fixture
                    s.World.LampGlow = 0.12f; s.World.CeilingGlow = 1f;
                    s.World.LampPool = 1f; // …and most of their light goes down: pools under the lamps, dimmer walls between
                    s.World.FinishWear = 1f; // the rooms' own finishes are handled and scuffed like the things in them
                    s.World.EyeGlow = 0.09f; s.World.EyeGlowRange = 3.2f; // what is right before the player is never pitch black
                    s.World.Sky = DerelictSky(); // a dead city under toxic clouds, above the gas
                    s.World.Day.Sky = DerelictSky(DerelictDaySkyPath); // the same city by day (HouseWeather)
                    var p = s.Palette;
                    p.Building.Saturation = 0.9f; p.Building.Brightness = 1.1f;
                    p.Furniture.Saturation = 0.95f; p.Furniture.Brightness = 1.1f; p.Furniture.Smoothness = 0.25f;
                    var geo = s.Geometry;
                    geo.Family = ModelFamily.Realistic;
                    geo.Pipes = true; geo.Ceiling = CeilingKind.Trays; geo.Baseboard = true; geo.Doors = DoorTrim.Casing; geo.StripSpacing = 0f;
                    geo.Stairs = StairChoice.Concrete; // a facility's bare concrete stair
                    geo.Floor = StyleKitBuilder.K("Real_ConcreteClean"); geo.FloorTile = 2.5f; geo.Wall = StyleKitBuilder.K("Real_BeigeWall"); geo.WallTile = 2.5f;
                    geo.CeilingFinish = StyleKitBuilder.K("Real_CeilingTiles"); geo.CeilingTile = 1.2f;
                    // (door casings and skirting in the doors' own dark wood, pipes and trays plain galvanised steel: tread
                    // plate here read as rust on every doorway — that look is the abandoned station's alone, Data/Styles/Houses)
                    geo.Trim = StyleKitBuilder.K("Real_DarkWood"); geo.Pipe = StyleKitBuilder.K("Trim_Metal"); geo.Beam = StyleKitBuilder.K("Trim_Metal"); geo.Glow = StyleKitBuilder.K("Glow_DimCyan");
                    geo.RoomLooks = RoomsBuilder.RealisticRoomLooks();
                    geo.RoomFloors = RoomsBuilder.RealisticRoomFloors();
                    geo.ThingChance = 0.8f; // people hung things on these walls: prints, certificates, plans, signs (WallThings)
                });
        }
    }
}
