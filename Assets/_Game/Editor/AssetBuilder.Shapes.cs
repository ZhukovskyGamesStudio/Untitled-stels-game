using System.IO;
using System.Linq;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.EditorTools
{
    public static partial class AssetBuilder
    {
        /// <summary>Where the models' own baked maps are (Tools/Blender/shapebake.py): &lt;model&gt;_n.png and _m.png.</summary>
        public const string ShapeTextures = Root + "/Art/Textures/Shapes";
        const string ShapeLibraryPath = DataDir + "/ShapeLibrary.asset";
        /// <summary>The styles' own furniture: models of their own under the base models' file names (no baked maps).</summary>
        const string StylePropsDir = ModelsDir + "/StyleProps";

        /// <summary>The side of every model's normals and of its masks in the game (the arrays want one size each; a picture baked bigger is brought down).</summary>
        public const int ShapeNormalSize = 2048, ShapeMaskSize = 1024;

        static ShapeLibrary s_Shapes;

        /// <summary>
        /// The list of the models that have baked maps (<see cref="ShapeLibrary"/>): every pair of pictures in the folder,
        /// by name, imported the way the game's arrays want them — one size and one block format each kind (two-channel
        /// normals; the masks half the side: they are soft).
        /// </summary>
        static ShapeLibrary Shapes()
        {
            if (s_Shapes != null) return s_Shapes;
            var models = Directory.Exists(ShapeTextures)
                ? Directory.GetFiles(ShapeTextures, "*_n.png").Select(f => Path.GetFileName(f).Replace("_n.png", "")).Where(m => File.Exists($"{ShapeTextures}/{m}_m.png")).OrderBy(m => m, System.StringComparer.Ordinal).ToArray()
                : new string[0];
            foreach (string m in models)
            {
                ShapeImport($"{ShapeTextures}/{m}_n.png", ShapeNormalSize, TextureImporterFormat.BC5);
                ShapeImport($"{ShapeTextures}/{m}_m.png", ShapeMaskSize, TextureImporterFormat.BC7);
            }
            s_Shapes = DataAsset<ShapeLibrary>(ShapeLibraryPath, l => { });
            var normals = models.Select(m => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShapeTextures}/{m}_n.png")).ToArray();
            var masks = models.Select(m => AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShapeTextures}/{m}_m.png")).ToArray();
            // the neutral pair a slot shows until its model's maps arrive (the same size and format as theirs)
            foreach (var (file, size, format) in new[] { ("neutral_n", ShapeNormalSize, TextureImporterFormat.BC5), ("neutral_m", ShapeMaskSize, TextureImporterFormat.BC7) })
            {
                string path = $"{ShapeNeutralDir}/{file}.png";
                if (AssetImporter.GetAtPath(path) == null) AssetDatabase.ImportAsset(path);
                ShapeImport(path, size, format);
            }
            var neutralNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShapeNeutralDir}/neutral_n.png");
            var neutralMask = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShapeNeutralDir}/neutral_m.png");
            // the pictures themselves are loadable content (P27): only their catalogue knows them, the player does not
            WriteShapeMapsContent(normals, masks);
            // the surfaces that came at 2K (the furniture's and the rooms' scans): the old-models look reads them a level down
            var highRes = AssetDatabase.FindAssets("t:Texture2D", new[] { SurfaceTextures, ExternalDir + "/Textures" }.Where(AssetDatabase.IsValidFolder).ToArray())
                .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g))).Where(t => t != null && t.width >= 2048)
                .OrderBy(t => AssetDatabase.GetAssetPath(t), System.StringComparer.Ordinal).ToArray();
            // every mesh of every baked model (its file, wherever under the models it lies: a base model, a style's variant).
            // A style's own furniture (StyleProps: the derelict set) is another model under the base model's file name and
            // was never baked: it must never be given the base model's maps
            var files = Directory.GetFiles(ModelsDir, "*.fbx", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/'))
                .Where(f => !f.StartsWith(StylePropsDir + "/")).ToLookup(f => Path.GetFileNameWithoutExtension(f));
            var meshes = new System.Collections.Generic.List<Mesh>();
            var slices = new System.Collections.Generic.List<int>();
            var channels = new System.Collections.Generic.List<int>();
            var scratch = new System.Collections.Generic.List<Vector2>();
            int spare = 0;
            for (int i = 0; i < models.Length; i++)
                foreach (string file in files[models[i]])
                    foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(file).OfType<Mesh>().OrderBy(m => m.name, System.StringComparer.Ordinal))
                    {
                        // the baked set is the last one the mesh has: a part that came out of its script with a spare set
                        // of its own carries the baked one third (a fourth or further: none here — its part goes without)
                        int channel = 0;
                        for (int k = 1; k < 4; k++)
                        {
                            mesh.GetUVs(k, scratch);
                            if (scratch.Count == mesh.vertexCount) channel = k;
                        }
                        if (channel < 1 || channel > 2) continue;
                        if (channel == 2) spare++;
                        meshes.Add(mesh);
                        slices.Add(i);
                        channels.Add(channel);
                    }
            // the meshes merged of a prefab's parts (AssetBuilder.Merge): <model>@<part>.asset shows that model's maps in its second set
            if (Directory.Exists(MergedDir))
                foreach (string file in Directory.GetFiles(MergedDir, "*@*.asset").Select(f => f.Replace('\\', '/')).OrderBy(f => f, System.StringComparer.Ordinal))
                {
                    string model = Path.GetFileName(file);
                    int i = System.Array.IndexOf(models, model.Substring(0, model.IndexOf('@')));
                    var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
                    if (i < 0 || mesh == null) continue;
                    meshes.Add(mesh);
                    slices.Add(i);
                    channels.Add(1);
                }
            if (spare > 0) Debug.Log($"[Builder] {spare} of {meshes.Count} baked meshes carry their maps' UVs as the third set");
            if (!s_Shapes.Models.SequenceEqual(models) || !s_Shapes.HighRes.SequenceEqual(highRes) || s_Shapes.NeutralNormal != neutralNormal || s_Shapes.NeutralMask != neutralMask
                || !s_Shapes.Meshes.SequenceEqual(meshes) || !s_Shapes.Slices.SequenceEqual(slices) || !s_Shapes.Channels.SequenceEqual(channels))
            {
                s_Shapes.Models = models;
                s_Shapes.NeutralNormal = neutralNormal;
                s_Shapes.NeutralMask = neutralMask;
                s_Shapes.HighRes = highRes;
                s_Shapes.Meshes = meshes.ToArray();
                s_Shapes.Slices = slices.ToArray();
                s_Shapes.Channels = channels.ToArray();
                s_Shapes.Forget();
                EditorUtility.SetDirty(s_Shapes);
            }
            // the styles' dressing tells every renderer the slice of the mesh it shows
            var styles = AssetDatabase.LoadAssetAtPath<Stealth.Configs.StyleConfig>(StyleConfigPath);
            if (styles != null && styles.Shapes != s_Shapes)
            {
                styles.Shapes = s_Shapes;
                EditorUtility.SetDirty(styles);
            }
            return s_Shapes;
        }

        const string ShapeNeutralDir = Root + "/Art/Textures/ShapeNeutral";
        public const string ShapeMapsContentPath = Stealth.Game.GameContent.CatalogueFolder + "/ShapeMaps.asset";

        /// <summary>The catalogue of the models' maps (<see cref="ShapeMapsContent"/>): a loadable pair per slice, in the library's order.</summary>
        static void WriteShapeMapsContent(Texture2D[] normals, Texture2D[] masks)
        {
            EnsureFolder(Stealth.Game.GameContent.CatalogueFolder);
            var content = AssetDatabase.LoadAssetAtPath<ShapeMapsContent>(ShapeMapsContentPath);
            if (content == null)
            {
                content = ScriptableObject.CreateInstance<ShapeMapsContent>();
                AssetDatabase.CreateAsset(content, ShapeMapsContentPath);
            }
            static Unity.Loading.Loadable<Texture2D> L(Texture2D t)
            {
                if (t == null) return null;
                var id = LoadableObjectIdEditorUtility.CreateLoadableObjectId(t);
                return new Unity.Loading.Loadable<Texture2D>(in id);
            }
            static bool Same(Unity.Loading.Loadable<Texture2D>[] a, Texture2D[] b) =>
                a != null && a.Length == b.Length && a.Zip(b, (l, t) => l != null && t != null && LoadableObjectIdEditorUtility.LoadableObjectIdToObject(l.LoadableObjectId) == t).All(x => x);
            if (Same(content.Normals, normals) && Same(content.Masks, masks)) return;
            content.Normals = normals.Select(L).ToArray();
            content.Masks = masks.Select(L).ToArray();
            EditorUtility.SetDirty(content);
        }

        static void ShapeImport(string path, int size, TextureImporterFormat format)
        {
            if (AssetImporter.GetAtPath(path) is not TextureImporter imp) return;
            var platform = imp.GetPlatformTextureSettings("Standalone");
            if (imp.textureType == TextureImporterType.Default && !imp.sRGBTexture && imp.mipmapEnabled && imp.wrapMode == TextureWrapMode.Clamp
                && platform.overridden && platform.format == format && platform.maxTextureSize == size && imp.npotScale == TextureImporterNPOTScale.ToNearest
                && imp.ignoreMipmapLimit) return;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 4;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.npotScale = TextureImporterNPOTScale.ToNearest;
            imp.maxTextureSize = size;
            imp.ignoreMipmapLimit = true; // (ShapeLibrary packs the arrays from the level the texture size setting names)
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Standalone", overridden = true, maxTextureSize = size, format = format, textureCompression = TextureImporterCompression.CompressedHQ,
            });
            imp.SaveAndReimport();
        }
    }
}
