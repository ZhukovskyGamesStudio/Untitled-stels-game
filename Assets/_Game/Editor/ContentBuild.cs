using System.IO;
using System.Linq;
using Stealth.Game;
using Unity.Loading;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The game's content directory (Unity 6.6, P27): every catalogue in <c>Data/Content</c> is a root; the build follows
    /// their direct and loadable references and writes the content to <c>Builds/Content</c> (outside Assets: Unity would
    /// import every output file). The player build carries it in its streaming assets (<see cref="ContentIntoPlayer"/>),
    /// where <see cref="GameContent"/> registers it. Runs before every player build; Stealth → Build Content by hand.
    /// </summary>
    public static class ContentBuild
    {
        public const string OutputPath = "Builds/Content";

        [MenuItem("Stealth/Build Content")]
        public static void BuildMenu() => Build();

        /// <summary>Builds the content directory for the Windows player; false (logged) if it failed.</summary>
        public static bool Build()
        {
            EnsureCatalogues();
            var roots = AssetDatabase.FindAssets("t:ScriptableObject", new[] { GameContent.CatalogueFolder })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".asset")).OrderBy(p => p).ToArray();
            if (roots.Length == 0) { Debug.LogWarning("[Content] no catalogues: nothing to build"); return true; }
            // The content build keeps compiled shaders in its own cache, keyed by the shader's own text: after an engine
            // or render-pipeline upgrade it went on shipping a compile from the first days of the upgrade (6.7: the
            // Stealth/Surface DepthNormals pass with every variant stripped — furniture missing from the depth texture,
            // see-through under TAA and the screen-space passes). A new engine or pipeline starts from a clean cache.
            string stamp = BuildStamp(), stampPath = OutputPath + "Stamp.txt"; // (beside the content, not in it: the player ships the folder)
            bool clean = !File.Exists(stampPath) || File.ReadAllText(stampPath) != stamp || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLEANCONTENT"));
            var report = BuildPipeline.BuildContentDirectory(new BuildContentDirectoryParameters
            {
                name = "USG",
                outputPath = OutputPath,
                rootAssetPaths = roots,
                options = BuildContentOptions.UseArchive | (clean ? BuildContentOptions.CleanBuildCache : BuildContentOptions.None),
                // (M2: the archive was uncompressed, 3.47 GB; LZ4 is block-wise, so single assets still load on their own)
                compression = BuildCompression.LZ4,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            if (ok) File.WriteAllText(stampPath, stamp);
            Debug.Log($"[Content] build: {report.summary.result}{(clean ? " (clean cache)" : "")}, {roots.Length} catalogues, {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024)} MB → {OutputPath}");
            return ok;
        }

        /// <summary>What the content's compiled shaders depend on beyond their own text: the engine and the render pipeline.</summary>
        static string BuildStamp()
        {
            var urp = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).Assembly);
            var core = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UnityEngine.Rendering.CoreUtils).Assembly);
            return $"{Application.unityVersion} urp {urp?.version} core {core?.version}";
        }

        /// <summary>The catalogues the builder owns, made if missing (the probe of the pipeline: one model's normals).</summary>
        static void EnsureCatalogues()
        {
            if (!AssetDatabase.IsValidFolder(GameContent.CatalogueFolder)) AssetDatabase.CreateFolder("Assets/_Game/Data", "Content");
            string path = GameContent.CatalogueFolder + "/ContentProbe.asset";
            var probe = AssetDatabase.LoadAssetAtPath<ContentProbe>(path);
            if (probe == null)
            {
                probe = ScriptableObject.CreateInstance<ContentProbe>();
                AssetDatabase.CreateAsset(probe, path);
            }
            if (probe.Picture == null || !probe.Picture.LoadableObjectId.IsValid)
            {
                var picture = AssetDatabase.FindAssets("_n t:Texture2D", new[] { "Assets/_Game/Art/Textures/Shapes" })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p).Select(AssetDatabase.LoadAssetAtPath<Texture2D>).FirstOrDefault(t => t != null);
                if (picture != null)
                {
                    var id = LoadableObjectIdEditorUtility.CreateLoadableObjectId(picture);
                    probe.Picture = new Loadable<Texture2D>(in id);
                    EditorUtility.SetDirty(probe);
                    AssetDatabase.SaveAssets();
                }
            }
        }
    }

    /// <summary>Puts the built content into the player's streaming assets, under <see cref="GameContent.Folder"/>.</summary>
    public class ContentIntoPlayer : BuildPlayerProcessor
    {
        public override int callbackOrder => 0;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            if (!Directory.Exists(ContentBuild.OutputPath)) { Debug.LogWarning($"[Content] no built content in {ContentBuild.OutputPath}: the player has none"); return; }
            context.AddAdditionalPathToStreamingAssets(Path.GetFullPath(ContentBuild.OutputPath), GameContent.Folder);
        }
    }
}
