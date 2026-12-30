using Object = UnityEngine.Object;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Net;
using Stealth.Player;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Creates the project's assets from code: materials, prefabs (level pieces, props, player, items, robots,
    /// sensors, FX, UI), data assets, the network prefab list and the Game scene.
    ///
    /// Two modes:
    ///  * <b>missing only</b> (default, menu "Stealth / Build Missing Assets"): existing assets are loaded and kept,
    ///    so hand edits in prefabs survive; only absent ones are created;
    ///  * <b>overwrite</b> ("Stealth / Rebuild All Assets", batch flag -force): everything is regenerated
    ///    in place (GUIDs and network hashes are preserved because paths do not change).
    ///
    /// Tuning assets (Data/Config, …Config.asset next to robot / device prefabs, Data/Config/GameConfig) are only ever created, never overwritten —
    /// even with -force: they hold hand-tuned balance.
    ///
    /// Batch: Unity -batchmode -executeMethod Stealth.EditorTools.AssetBuilder.BuildAllBatch [-force]
    /// The parts live in partial files: Config, Materials, Level, Actors, UI, Scene.
    /// </summary>
    public static class AssetBuilder
    {
        internal const string Root = "Assets/_Game";
        internal const string MaterialsDir = Root + "/Art/Materials";
        internal const string ModelsDir = Root + "/Art/Models";
        internal const string SpritesDir = Root + "/Art/Sprites";
        internal const string PrefabsDir = Root + "/Prefabs";
        internal const string DataDir = Root + "/Data";
        internal const string ScenePath = Root + "/Scenes/Game.unity";

        internal static bool s_Force;

        [MenuItem("Stealth/Build Missing Assets")]
        public static void BuildMissing() => BuildAll(false);

        /// <summary>
        /// REBUILD in an open editor (its process cannot be given the variable): the prefab names, comma separated, from
        /// Temp/rebuild.txt; then the missing assets as usual.
        /// </summary>
        [MenuItem("Stealth/Rebuild Listed Prefabs (Temp-rebuild.txt)")]
        public static void RebuildListed()
        {
            const string file = "Temp/rebuild.txt";
            string list = File.Exists(file) ? File.ReadAllText(file).Trim() : "";
            if (list.Length == 0) { Debug.LogWarning($"[Builder] {file} is empty: nothing to rebuild"); return; }
            Environment.SetEnvironmentVariable("REBUILD", list);
            try { BuildAll(false); }
            finally { Environment.SetEnvironmentVariable("REBUILD", null); }
            Debug.Log($"[Builder] rebuilt {list}");
        }

        [MenuItem("Stealth/Rebuild All Assets (overwrite)")]
        public static void RebuildAll()
        {
            if (EditorUtility.DisplayDialog("Rebuild all assets",
                    "Regenerate every material, prefab and the Game scene from code? Manual edits in them will be lost.", "Rebuild", "Cancel"))
                BuildAll(true);
        }

        public static void BuildAllBatch()
        {
            try
            {
                BuildAll(Environment.GetCommandLineArgs().Contains("-force"));
                BatchExit.Quit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                BatchExit.Quit(1);
            }
        }

        public static void BuildAll(bool force)
        {
            s_Force = force;
            try
            {
                // (every step timed in the log: "[Builder] step <name>: <s>" — what a rebuild is waiting on)
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var total = System.Diagnostics.Stopwatch.StartNew();
                void Step(string name)
                {
                    Debug.Log($"[Builder] step {name}: {watch.Elapsed.TotalSeconds:F1} s");
                    watch.Restart();
                }
                ConfigureModelImport(); Step("model import");
                ConfigBuilder.BuildConfigs(); Step("configs");
                BuildMaterials(); Step("materials");
                StreamingBuilder.StreamTextures(); Step("mipmap streaming");
                LightingBuilder.BuildLighting(); Step("lighting");
                StylesBuilder.BuildStyles(); Step("styles (humans, wardrobe)");
                BuildSprites(); Step("sprites");
                AudioBuilder.AudioDirectorPrefab = AudioBuilder.BuildAudioDirector(AudioBuilder.BuildSoundBank()); Step("audio");
                var art = LevelPrefabBuilder.BuildLevelArt(); Step("level art");
                var actors = ActorsBuilder.BuildActors(); Step("actors");
                var ui = BuildUi(); Step("ui");
                var car = SewerBuilder.BuildSewerPrefab(art, ui.RouteSign, out var van); Step("sewer");
                SceneBuilder.BuildSceneAndSession(art, actors, ui, car, van); Step("scene");
                FamilyContentBuilder.ScanKinds(art); Step("scans by furniture kind"); // (after every prefab that may carry a key: the car, the sewer, the actors)
                RoomsTestBuilder.BuildRoomsTest(); Step("rooms test");
                PrintsBuilder.SharpPrints(); Step("sharp prints");
                ShapesBuilder.Shapes(); Step("shapes");
                AimZonesBuilder.AddMissing(); Step("aim zones");
                RoomLitBuilder.MoveMaterials(); Step("lit materials onto our shader");
                MirrorsBuilder.OnlyGlossMirrors(); Step("gloss mirrors"); // (after the shaders: the rule asks which one a material wears)
                AssetDatabase.SaveAssets(); Step("save");
                Debug.Log($"[Builder] Assets built ({(force ? "overwrite" : "missing only")}) in {total.Elapsed.TotalSeconds:F1} s");
            }
            finally
            {
                s_Force = false;
            }
        }

        // ------------------------------------------------------------------ asset helpers

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Loads the prefab at <paramref name="path"/>, or builds and saves it (always in overwrite mode).</summary>
        internal static GameObject Prefab(string path, Func<GameObject> build)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !s_Force && !Rebuild(path)) return existing;
            EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            var go = build();
            AimZonesBuilder.Dress(go);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>REBUILD=AutoDoor,Safe rebuilds just these prefabs (by file name) from code, keeping their GUIDs.</summary>
        static bool Rebuild(string path)
        {
            var list = Environment.GetEnvironmentVariable("REBUILD");
            if (string.IsNullOrEmpty(list)) return false;
            var name = Path.GetFileNameWithoutExtension(path);
            foreach (var n in list.Split(','))
                if (n.Trim() == name) return true;
            return false;
        }

        /// <summary>
        /// Points a field of an asset at what was just built (a field newer than the asset gets filled; nothing else is
        /// touched): the one line a new <see cref="LevelArt"/> field needs.
        /// </summary>
        internal static void Link<T>(Object asset, ref T field, T value) where T : Object
        {
            if (field == value) return;
            field = value;
            EditorUtility.SetDirty(asset);
        }

        /// <summary><see cref="Link{T}"/> for an array of assets (compared item by item).</summary>
        internal static void LinkAll<T>(Object asset, ref T[] field, T[] value) where T : Object
        {
            if (field != null && value != null && System.Linq.Enumerable.SequenceEqual(field, value)) return;
            field = value;
            EditorUtility.SetDirty(asset);
        }

        /// <summary>Loads or creates a ScriptableObject; <paramref name="fill"/> runs on creation and in overwrite mode.</summary>
        internal static T DataAsset<T>(string path, Action<T> fill) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool create = asset == null;
            if (create)
            {
                EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            if (create || s_Force)
            {
                fill(asset);
                EditorUtility.SetDirty(asset);
            }
            return asset;
        }

        /// <summary>Instantiates a prefab as a linked (nested) instance under <paramref name="parent"/>.</summary>
        internal static GameObject Nested(GameObject prefab, Transform parent, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            if (name != null) go.name = name;
            return go;
        }

        internal static GameObject Child(Transform parent, string name, Vector3 localPosition = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }

        /// <summary>A cube primitive (optionally without collider) with a material and no shadows.</summary>
        internal static GameObject Cube(Transform parent, string name, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>
        /// Like <see cref="Cube"/> without a collider, but a box with its edges chamfered (<paramref name="chamfer"/> m): door
        /// linings, casings and lamp housings read as made things, not as the raw cube's knife edges. The mesh is built
        /// here, once per size, and saved under Art/Models/Generated (no runtime geometry).
        /// </summary>
        internal static GameObject ChamferBox(Transform parent, string name, Vector3 center, Vector3 size, Material mat, float chamfer = 0.006f)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<MeshFilter>().sharedMesh = ChamferMesh(size, Mathf.Min(chamfer, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.3f));
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        internal const string GeneratedDir = ModelsDir + "/Generated";

        /// <summary>A chamfered box mesh of this size (flat faces, chamfer strips and corner triangles; UVs in metres), cached as an asset.</summary>
        static Mesh ChamferMesh(Vector3 size, float c)
        {
            string key = $"box_{size.x:0.###}x{size.y:0.###}x{size.z:0.###}_{c:0.####}".Replace(',', '.');
            string path = $"{GeneratedDir}/{key}.asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null && !s_Force) return have;
            Vector3 h = size / 2f;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void Poly(Vector3 normal, params Vector3[] p)
            {
                int b = verts.Count;
                verts.AddRange(p);
                // fan, wound so the face looks along its normal
                // Unity's face normal is Cross(p1 − p0, p2 − p0) (left-handed, clockwise front): reverse when it points inwards
                bool flip = Vector3.Dot(Vector3.Cross(p[1] - p[0], p[2] - p[0]), normal) < 0f;
                for (int i = 1; i + 1 < p.Length; i++)
                {
                    if (flip) { tris.Add(b); tris.Add(b + i + 1); tris.Add(b + i); }
                    else { tris.Add(b); tris.Add(b + i); tris.Add(b + i + 1); }
                }
            }
            Vector3 V(int a, float va, int b, float vb, int k, float vk)
            {
                var v = Vector3.zero;
                v[a] = va; v[b] = vb; v[k] = vk;
                return v;
            }
            for (int a = 0; a < 3; a++)
            {
                int b = (a + 1) % 3, k = (a + 2) % 3;
                foreach (float sa in new[] { -1f, 1f })
                {
                    // the face
                    var n = Vector3.zero; n[a] = sa;
                    Poly(n, V(a, sa * h[a], b, -(h[b] - c), k, -(h[k] - c)), V(a, sa * h[a], b, h[b] - c, k, -(h[k] - c)),
                        V(a, sa * h[a], b, h[b] - c, k, h[k] - c), V(a, sa * h[a], b, -(h[b] - c), k, h[k] - c));
                    // the chamfer strips between this face and the next axis's faces (each edge once)
                    foreach (float sb in new[] { -1f, 1f })
                    {
                        var en = Vector3.zero; en[a] = sa; en[b] = sb;
                        Poly(en.normalized, V(a, sa * h[a], b, sb * (h[b] - c), k, -(h[k] - c)), V(a, sa * (h[a] - c), b, sb * h[b], k, -(h[k] - c)),
                            V(a, sa * (h[a] - c), b, sb * h[b], k, h[k] - c), V(a, sa * h[a], b, sb * (h[b] - c), k, h[k] - c));
                    }
                }
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sy in new[] { -1f, 1f })
                    foreach (float sz in new[] { -1f, 1f })
                        Poly(new Vector3(sx, sy, sz).normalized, new Vector3(sx * h.x, sy * (h.y - c), sz * (h.z - c)),
                            new Vector3(sx * (h.x - c), sy * h.y, sz * (h.z - c)), new Vector3(sx * (h.x - c), sy * (h.y - c), sz * h.z));
            var uvs = new List<Vector2>(new Vector2[verts.Count]); // box-projected, in metres, by each vertex's normal (below)
            var mesh = have != null ? have : new Mesh();
            mesh.Clear();
            mesh.name = key;
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int i = 0; i < verts.Count; i++)
            {
                var an = new Vector3(Mathf.Abs(normals[i].x), Mathf.Abs(normals[i].y), Mathf.Abs(normals[i].z));
                var v = verts[i] + h;
                uvs[i] = an.x >= an.y && an.x >= an.z ? new Vector2(v.z, v.y) : an.y >= an.z ? new Vector2(v.x, v.z) : new Vector2(v.x, v.y);
            }
            mesh.SetUVs(0, uvs);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            if (have == null)
            {
                EnsureFolder(GeneratedDir);
                AssetDatabase.CreateAsset(mesh, path);
            }
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        internal static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // ------------------------------------------------------------------ models

        static void ConfigureModelImport()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelsDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.StartsWith(ModelsDir + "/Humans/")) continue; // rigged and animated: AssetBuilder.Humans sets them up
                if (path.StartsWith(ModelsDir + "/Raccoon/")) continue; // the rigged raccoon and its pack: AssetBuilder.Raccoon
                if (path.StartsWith(GuardBuilder.Models + "/")) continue; // the rigged guards: GuardBuilder sets them up
                if (path.StartsWith(NurseBuilder.Files)) continue; // the rigged nurse: NurseBuilder
                if (path == WorkerBuilder.File || path == DroneBuilder.File || path == PolluterBuilder.File || path == SensorsBuilder.CameraFile || path == SensorsBuilder.LaserFile || path == SpiderBuilder.File || RigidRobot.Is(path)) continue; // the baked machines of rigid pieces: their builders
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                bool dirty = false;
                if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
                if (importer.animationType != ModelImporterAnimationType.None) { importer.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!importer.isReadable) { importer.isReadable = true; dirty = true; } // runtime static batching of props
                if (dirty) importer.SaveAndReimport();
            }
        }

        internal static string ModelPath(string file)
        {
            foreach (var guid in AssetDatabase.FindAssets(file + " t:Model", new[] { ModelsDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(path) == file) return path;
            }
            throw new FileNotFoundException($"Model {file}.fbx not found under {ModelsDir} — run Tools/Blender/generate_models.py / robots.py");
        }

        internal static GameObject Model(string file)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath(file));
            var go = (GameObject)Object.Instantiate(asset);
            go.name = "Model";
            return go;
        }

        /// <summary>Assigns materials by child name: Body / Accent / Eye.</summary>
        internal static void Paint(GameObject model, string body, string accent, string eye)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                string mat = n.StartsWith("Eye") ? eye : n.StartsWith("Accent") ? accent : body;
                r.sharedMaterial = M(mat);
            }
        }

        internal static Renderer[] Parts(GameObject model, string prefix) =>
            model.GetComponentsInChildren<Renderer>(true).Where(r => r.gameObject.name.StartsWith(prefix)).ToArray();

        internal static Transform Find(GameObject root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        internal static Bounds LocalBounds(GameObject root)
        {
            var b = new Bounds(Vector3.zero, Vector3.zero);
            bool first = true;
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                var rb = r.bounds;
                var min = root.transform.InverseTransformPoint(rb.min);
                var max = root.transform.InverseTransformPoint(rb.max);
                var lb = new Bounds((min + max) / 2f, new Vector3(Mathf.Abs(max.x - min.x), Mathf.Abs(max.y - min.y), Mathf.Abs(max.z - min.z)));
                if (first) { b = lb; first = false; }
                else b.Encapsulate(lb);
            }
            return b;
        }

        static List<string> s_Log = new();

        /// <summary>
        /// How deep a texture folder's relief is, as a share of one repeat (Tools/Art/generate_heights.py writes heights.csv
        /// beside the folders and height.png in them); 0 — flat, no parallax.
        /// </summary>
        public static float ParallaxOf(string folder)
        {
            string set = Path.GetDirectoryName(folder)!.Replace('\\', '/');
            if (!FamiliesBuilder.Heights.TryGetValue(set, out var table))
            {
                FamiliesBuilder.Heights[set] = table = new Dictionary<string, float>();
                string csv = Path.Combine(Directory.GetCurrentDirectory(), set, "heights.csv");
                if (File.Exists(csv))
                    foreach (var line in File.ReadAllLines(csv).Skip(1))
                    {
                        var cells = line.Split(',');
                        if (cells.Length == 2 && float.TryParse(cells[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v))
                            table[cells[0]] = v;
                    }
            }
            return table.TryGetValue(Path.GetFileName(folder), out float depth) ? depth : 0f;
        }

        /// <summary>
        /// <c>Tools/dev.sh humans</c>: only the people — the wardrobe's prefabs (new items) and the four departments' prefabs
        /// (made anew: their preset, their own view) — over what is built, then saved. The whole builder walks every style,
        /// kit and variant first; for a human's change that was most of the wait.
        /// </summary>
        public static void BuildHumansBatch()
        {
            int code = 0;
            try
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("REBUILD")))
                {
                    // (the items too: a wear prefab only mirrors its FBX, and a remade item — the beard now of cards only —
                    // kept its old parts, one without a mesh, when only the missing were built)
                    var items = AssetDatabase.FindAssets("human_ t:Model", new[] { ModelsDir + "/Humans" })
                        .Select(g => System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)))
                        .Where(f => f.Contains("__")).Select(f => f.Substring(f.IndexOf("__", System.StringComparison.Ordinal) + 2));
                    System.Environment.SetEnvironmentVariable("REBUILD", string.Join(",", items.Prepend("HumanRig_Backend,HumanRig_Qa,HumanRig_Sysadmin,HumanRig_Designer")));
                }
                var config = AssetDatabase.LoadAssetAtPath<Stealth.Configs.StyleConfig>(StylesBuilder.StyleConfigPath);
                config.Wardrobe = HumansBuilder.BuildWardrobe();
                Debug.Log($"[Builder] step wardrobe: {watch.Elapsed.TotalSeconds:F1} s");
                config.PlayerHumans = HumansBuilder.BuildDepartmentHumans();
                Debug.Log($"[Builder] step departments: {watch.Elapsed.TotalSeconds:F1} s");
                EditorUtility.SetDirty(config);
                StreamingBuilder.StreamTextures();
                AssetDatabase.SaveAssets();
                Debug.Log($"[Builder] Humans built in {watch.Elapsed.TotalSeconds:F1} s");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }

        internal static bool TakeLoops(string take) => !take.StartsWith("Hit");

        internal static void ConfigureHumanImport(ModelImporter imp, bool force = false)
        {
            string stamp = HumansBuilder.HumanStamp(imp.assetPath);
            bool dirty = force || imp.animationType != ModelImporterAnimationType.Human || imp.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel
                         || imp.humanDescription.human == null || imp.humanDescription.human.Length != HumanSkeleton.Map.Length
                         || imp.userData != stamp
                         || imp.materialImportMode != ModelImporterMaterialImportMode.None ||
                         !imp.bakeAxisConversion || !imp.importAnimation || imp.clipAnimations.Length == 0 || imp.clipAnimations.Any(c => c.loopTime != TakeLoops(c.name) || !c.lockRootRotation)
                         || imp.clipAnimations.Length != imp.defaultClipAnimations.Length // a take was added in Blender (Sit, Climb…)
                         || imp.importNormals != ModelImporterNormals.Import || imp.importTangents != ModelImporterTangents.CalculateMikk
                         || imp.maxBonesPerVertex != 4 || !imp.isReadable || !imp.importBlendShapes
                         || imp.importBlendShapeNormals != ModelImporterNormals.None || imp.importBlendShapeDeformPercent;
            if (!dirty) return;
            // the Avatar: our bones mapped onto the humanoid ones, described in a T-pose worked out from the model itself
            var description = HumansBuilder.HumanDescriptionOf(imp.assetPath);
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            if (description is HumanDescription d) imp.humanDescription = d;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.bakeAxisConversion = true;
            imp.importAnimation = true;
            // the normal maps were baked against these normals and MikkTSpace tangents (Blender's bake uses the same)
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.maxBonesPerVertex = 4;
            imp.isReadable = true; // the own view is cut out of these meshes (AssetBuilder.OwnView)
            imp.importBlendShapes = true; // the character editor's sliders (humanlib/morph.py, HumanRig.ApplyLook)
            // (the shapes move the surface by millimetres: normals computed for each of them made dark blotches by the nose
            // and the mouth against the baked normal map — the model's own normals serve every shape)
            imp.importBlendShapeNormals = ModelImporterNormals.None;
            // (no shape in the takes: Blender bakes every shape key's value into them, and the Animator set them all to
            // full every frame over the player's look — every slider at both its ends, every face alike)
            imp.importBlendShapeDeformPercent = false;
            imp.skinWeights = ModelImporterSkinWeights.Standard;
            imp.userData = stamp;
            imp.SaveAndReimport();
            // every take loops but a blow's (its phase stands at its end), is called by its action name (the exporter writes "Rig|Walk") and stays in place: the player
            // controller moves the body, the takes keep the root where it was (height and turn included: lying, sitting)
            imp.clipAnimations = imp.defaultClipAnimations.Select(c =>
            {
                c.name = c.takeName.Contains('|') ? c.takeName.Substring(c.takeName.LastIndexOf('|') + 1) : c.takeName;
                c.loopTime = TakeLoops(c.name);
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
                c.heightFromFeet = false;
                return c;
            }).ToArray();
            imp.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(imp.assetPath).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) Debug.LogError($"[Builder] {imp.assetPath}: the humanoid Avatar is not valid");
            else Debug.Log($"[Builder] {imp.assetPath}: humanoid Avatar ok");
        }

        /// <summary>
        /// Puts the bones of a model where its skinned meshes were bound (the rest pose), whatever pose the import left it
        /// in. Returns how many bones of the common skeleton no mesh is bound to.
        /// </summary>
        internal static int ToBindPose(GameObject go)
        {
            var bound = new System.Collections.Generic.Dictionary<Transform, Matrix4x4>();
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (r.sharedMesh == null) continue;
                var poses = r.sharedMesh.bindposes;
                var bones = r.bones;
                for (int i = 0; i < bones.Length && i < poses.Length; i++)
                    if (bones[i] != null && !bound.ContainsKey(bones[i])) bound[bones[i]] = r.transform.localToWorldMatrix * poses[i].inverse;
            }
            // (parents come first in the hierarchy's order)
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (bound.TryGetValue(t, out var m)) t.SetPositionAndRotation(m.GetColumn(3), m.rotation);
            return HumanSkeleton.Map.Count(m => bound.Keys.All(t => t.name != m.bone));
        }

        /// <summary>
        /// A see-through material stays out of the screen-space effects (2026-12-04: blotches on what one sees through car and
        /// house windows). It does not draw into the depth-normals prepass — there it stood in for the surface behind it, and
        /// SSR, SSAO and the bounce lit that surface as if it were glass — and it does not take SSR: at its pixel the SSR
        /// picture is the reflection of what lies behind it. URP's material editor sets both for transparents (BaseShaderGUI:
        /// UpdateScreenSpaceReflection*); a material made in code kept the defaults.
        /// </summary>
        internal static void NoScreenReflections(Material mat)
        {
            if (mat.HasProperty("_ScreenSpaceReflections")) mat.SetFloat("_ScreenSpaceReflections", 0f);
            if (mat.HasProperty("_ScreenSpaceReflectionsContributeTransparent")) mat.SetFloat("_ScreenSpaceReflectionsContributeTransparent", 0f);
            mat.EnableKeyword("_SCREENSPACEREFLECTIONS_OFF");
            mat.SetShaderPassEnabled("DepthNormals", false);
            mat.SetShaderPassEnabled("DepthNormalsOnly", false);
        }

        /// <summary>Where the meshes taken out of a prefab's parts are kept (<see cref="MergeBuilder.TakeOut"/>): &lt;model&gt;@&lt;prefab part&gt;.asset.</summary>
        public const string MergedDir = ModelsDir + "/Merged";

        /// <summary>Folders of pictures with words and fine lines on them: labels, covers, sheets, machine fronts, screens.</summary>
        public static readonly string[] PrintFolders = { Root + "/Art/Textures/Covers", Root + "/Art/Textures/Screens" };

        /// <summary>Anisotropic samples of a printed picture: a label or a screen is nearly always looked at from an angle.</summary>
        public const int PrintAniso = 8;

        /// <summary>
        /// A printed picture is read half a detail level finer than its size on the screen asks for: the temporal smoothing
        /// gathers the extra detail over frames instead of letting it crawl, and small letters keep their strokes (at the
        /// plain level a drawer label two metres away was a grey smudge).
        /// </summary>
        public const float PrintBias = -0.5f;

        /// <summary>The development player (the dev cycle's, the autopilot's).</summary>
        public static readonly string PlayerExe = BuildVariants.Exe(BuildVariant.Development);

        [MenuItem("Stealth/Build Player/Development")]
        public static void BuildDevelopmentMenu() => BuildPlayerWindows(BuildVariant.Development);

        [MenuItem("Stealth/Build Player/Release")]
        public static void BuildReleaseMenu() => BuildPlayerWindows(BuildVariant.Release);

        [MenuItem("Stealth/Build Player/Development Shipping")]
        public static void BuildDevelopmentShippingMenu() => BuildPlayerWindows(BuildVariant.DevelopmentShipping);

        [MenuItem("Stealth/Build Player/Release Shipping")]
        public static void BuildReleaseShippingMenu() => BuildPlayerWindows(BuildVariant.ReleaseShipping);

        /// <summary>
        /// The variant a batch build makes: <c>BUILD=dev|release|devship|ship</c> (<see cref="BuildVariants.TryParse"/>);
        /// without it Release, or Development with the older <c>DEV=1</c>. False (logged) for a name it does not know.
        /// </summary>
        public static bool VariantFromEnv(out BuildVariant variant)
        {
            var name = System.Environment.GetEnvironmentVariable("BUILD");
            if (string.IsNullOrWhiteSpace(name))
            {
                variant = System.Environment.GetEnvironmentVariable("DEV") == "1" ? BuildVariant.Development : BuildVariant.Release;
                return true;
            }
            if (BuildVariants.TryParse(name, out variant)) return true;
            Debug.LogError($"[Builder] BUILD={name}: not a build variant (dev, release, devship, ship)");
            return false;
        }

        /// <summary>The application's icon (for now the HUD's eye on the studio's navy, Tools/Art/generate_icons.py → Art/Sprites/AppIcon.png).</summary>
        public static void SetAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(SpritesDir + "/AppIcon.png");
            if (icon == null) return;
            var target = UnityEditor.Build.NamedBuildTarget.Unknown; // the default icon, every platform
            var now = PlayerSettings.GetIcons(target, IconKind.Any);
            if (now.Length == 1 && now[0] == icon) return;
            PlayerSettings.SetIcons(target, new[] { icon }, IconKind.Any);
        }

        /// <summary>
        /// A Windows player of this variant into its own folder (<see cref="BuildVariants.Folder"/>). <paramref name="scriptsOnly"/>:
        /// only the code (DevCycle, when no content changed since the last full build).
        /// </summary>
        public static bool BuildPlayerWindows(BuildVariant variant, bool scriptsOnly = false)
        {
            // no Unity splash: the game opens with the studio's own (StudioSplash, over the menu)
            if (PlayerSettings.SplashScreen.show) { PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false; }
            ContentBuild.Dx11Only();
            // native graphics jobs (DX11): the draw setup leaves the main thread — 2026-12-03 bench, where the CPU is the limit,
            // main 6.2 → 4.9 ms (whole house, lamps off), 4.5 → 4.1 ms (a room). They were off from A36 to A100: the player crashed now
            // and then at a level's start (ShaderRuntime::Variants::ShaderVariantMonitor::FrameFinished, a race with the workers
            // uploading new shader variants); a soak of 60 house starts on Unity 6.6 did not crash. Split jobs (what DX12 runs) made
            // the GPU ~1 ms slower. A measurement build — GFXJOBS=off|split|native|legacy, P34 — gets its own and puts the default back.
            var jobs = System.Environment.GetEnvironmentVariable("GFXJOBS");
            bool off = string.Equals(jobs, "off", System.StringComparison.OrdinalIgnoreCase);
            GraphicsJobMode mode = GraphicsJobMode.Native;
            bool trial = off || !string.IsNullOrEmpty(jobs) && System.Enum.TryParse(jobs, true, out mode) && System.Enum.IsDefined(typeof(GraphicsJobMode), mode);
            if (!trial) mode = GraphicsJobMode.Native;
            if (PlayerSettings.graphicsJobs != !off) PlayerSettings.graphicsJobs = !off;
            if (!off && PlayerSettings.graphicsJobMode != mode) PlayerSettings.graphicsJobMode = mode;
            Debug.Log(off ? "[Builder] graphics jobs off (a measurement build)" : $"[Builder] graphics jobs on, {PlayerSettings.graphicsJobMode}{(trial ? " (a measurement build)" : "")}");
            // IL2CPP=1: a measurement build on IL2CPP instead of the usual backend (CoreCLR on Unity 7, there is no Mono player) (2026-12-02: URP's frame setup and our scripts are C#,
            // ~4 ms of the main thread), the setting put back afterwards
            var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
            var backend = PlayerSettings.GetScriptingBackend(standalone);
            bool il2cpp = System.Environment.GetEnvironmentVariable("IL2CPP") == "1";
            if (il2cpp)
            {
                PlayerSettings.SetScriptingBackend(standalone, ScriptingImplementation.IL2CPP);
                Debug.Log("[Builder] IL2CPP (a measurement build)");
            }
            try { return SceneBuilder.BuildPlayerWithSettings(variant, scriptsOnly); }
            // (saved now: a batch run ends without Unity's teardown, which used to save the project settings — BatchExit)
            finally
            {
                if (trial) { PlayerSettings.graphicsJobs = true; PlayerSettings.graphicsJobMode = GraphicsJobMode.Native; }
                if (il2cpp) PlayerSettings.SetScriptingBackend(standalone, backend);
                AssetDatabase.SaveAssets(); // (the default jobs setting lands in ProjectSettings too)
            }
        }

        /// <summary>
        /// Unity's options for a variant: Development adds Unity's development player (its console of errors, the profiler);
        /// Shipping compresses the player's own data with LZ4 — the fast one, not LZ4HC (Unity's CompressWithLz4HC packs a
        /// little tighter and takes many times longer).
        /// </summary>
        public static BuildOptions OptionsOf(BuildVariant variant, bool scriptsOnly) =>
            (BuildVariants.IsDevelopment(variant) ? BuildOptions.Development : BuildOptions.None)
            | (BuildVariants.IsShipping(variant) ? BuildOptions.CompressWithLz4 : BuildOptions.None)
            | (scriptsOnly ? BuildOptions.BuildScriptsOnly : BuildOptions.None);

        public static void BuildPlayerBatch()
        {
            // (a failed build — the player's exe locked by a running game — leaves the old player: the caller must hear of it)
            bool ok = false;
            try { ok = VariantFromEnv(out var variant) && BuildPlayerWindows(variant); }
            catch (System.Exception e) { Debug.LogException(e); }
            if (!ok) Debug.Log("[Builder] Player build: Failed"); // (the line Tools/dev.sh waits for, when the build never started)
            BatchExit.Quit(ok ? 0 : 1);
        }

        /// <summary>Where the models' own baked maps are (Tools/Blender/shapebake.py): &lt;model&gt;_n.png and _m.png.</summary>
        public const string ShapeTextures = Root + "/Art/Textures/Shapes";

        /// <summary>The side of every model's normals and of its masks in the game (the arrays want one size each; a picture baked bigger is brought down).</summary>
        public const int ShapeNormalSize = 2048, ShapeMaskSize = 1024;

        public const string ShapeMapsContentPath = Stealth.Game.GameContent.CatalogueFolder + "/ShapeMaps.asset";
    }
}
