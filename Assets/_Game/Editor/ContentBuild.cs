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
    /// their direct and loadable references and writes the content to the variant's folder (<see cref="BuildVariants.ContentFolder"/>;
    /// outside Assets: Unity would import every output file) — loose files for the development player
    /// (<see cref="BuildVariants.LooseContent"/>: a changed model rewrites only its own files), one archive for the others
    /// (uncompressed for the release player, LZ4 for the shipping ones). The player build carries it in its streaming assets (<see cref="ContentIntoPlayer"/>),
    /// where <see cref="GameContent"/> registers it. Runs before every player build unless the content there was built from
    /// the same files (<see cref="Ensure"/>); Stealth → Build Content by hand.
    /// </summary>
    public static class ContentBuild
    {
        /// <summary>
        /// Written when a content build has finished well — the stamp of the files it was built from (DevCycle.ContentStamp) —
        /// and deleted when one starts: a killed or failed one leaves none.
        /// </summary>
        /// <summary>The variant's content folder; a DirectX 12 trial's (<see cref="Dx12Trial"/>) is another, so the usual players keep theirs.</summary>
        internal static string FolderOf(BuildVariant variant) => BuildVariants.ContentFolder(variant) + (Dx12Trial ? "Dx12" : "");

        static string DonePath(BuildVariant variant) => FolderOf(variant) + "Done.txt";

        /// <summary>The content folder of this variant holds a whole, finished build (a scripts-only player may keep it).</summary>
        public static bool IsComplete(BuildVariant variant) => Directory.Exists(FolderOf(variant)) && File.Exists(DonePath(variant));

        [MenuItem("Stealth/Build Content")]
        public static void BuildMenu() => Build(BuildVariant.Development);

        /// <summary>
        /// The variant's content, built only if it is not already there from the same files: a release player after a
        /// development one (or the other way round) takes the content as it is. FULL=1 or CLEANCONTENT build it anyway (after
        /// a serialized class or field was renamed the files' stamp stays the same, but the content's data does not).
        /// </summary>
        public static bool Ensure(BuildVariant variant)
        {
            bool force = System.Environment.GetEnvironmentVariable("FULL") == "1" || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLEANCONTENT"));
            if (!force && IsComplete(variant) && File.ReadAllText(DonePath(variant)) == DoneText(variant, DevCycle.ContentStamp()))
            {
                Debug.Log($"[Content] up to date: {FolderOf(variant)} was built from the same files, kept");
                return true;
            }
            return Build(variant);
        }

        /// <summary>
        /// Builds the content directory for a player of this variant; false (logged) if it failed. The plain players' archive
        /// is uncompressed (2026-12-06: Unity's BuildCompression.LZ4 is LZ4HC, and compressing 3.3 GB took ~19 min of every
        /// cycle against ~3 min uncompressed); the shipping players' is LZ4 — the fast kind (<see cref="ShippingCompression"/>).
        /// </summary>
        public static bool Build(BuildVariant variant)
        {
            string output = FolderOf(variant), done = DonePath(variant);
            bool shipping = BuildVariants.IsShipping(variant);
            if (File.Exists(done)) File.Delete(done);
            Dx11Only();
            // (the development player's own content: its next cycle is a full build — its content changed)
            // (not for a measurement build into its own folder: the development player keeps the content it was built with)
            if (variant == BuildVariant.Development && SceneBuilder.PlayerDir == null && File.Exists(DevCycle.StampPath)) File.Delete(DevCycle.StampPath);
            EnsureCatalogues();
            var roots = AssetDatabase.FindAssets("t:ScriptableObject", new[] { GameContent.CatalogueFolder })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".asset")).OrderBy(p => p).ToArray();
            if (roots.Length == 0) { Debug.LogWarning("[Content] no catalogues: nothing to build"); return true; }
            // The content build keeps compiled shaders in its own cache, keyed by the shader's own text: after an engine
            // or render-pipeline upgrade it went on shipping a compile from the first days of the upgrade (6.7: the
            // Stealth/Surface DepthNormals pass with every variant stripped — furniture missing from the depth texture,
            // see-through under TAA and the screen-space passes). A new engine or pipeline starts from a clean cache.
            // (one for both content folders: the cache it guards is the project's, not a folder's — a first shipping build
            // must not throw away the shaders the plain one compiled; beside the content, not in it: the player ships the folder)
            string stamp = BuildStamp(), stampPath = "Builds/ContentStamp.txt";
            bool clean = !File.Exists(stampPath) || File.ReadAllText(stampPath) != stamp || !string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLEANCONTENT"));
            // (a clean build that fails or is killed must not leave the old stamp: going back to the old state would then
            // reuse what this one had already compiled)
            if (clean && File.Exists(stampPath)) File.Delete(stampPath);
            var (compression, compressionName) = shipping ? ShippingCompression() : (BuildCompression.Uncompressed, "uncompressed");
            var report = BuildPipeline.BuildContentDirectory(new BuildContentDirectoryParameters
            {
                name = "USG",
                outputPath = output,
                rootAssetPaths = roots,
                // (loose files: the build cache keeps every built file whose sources did not change; an archive is written whole)
                options = (BuildVariants.LooseContent(variant) ? BuildContentOptions.None : BuildContentOptions.UseArchive)
                          | (clean ? BuildContentOptions.CleanBuildCache : BuildContentOptions.None),
                // (M2: the archive was uncompressed, 3.47 GB; LZ4 is block-wise, so single assets still load on their own)
                compression = compression,
            });
            bool ok = report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
            // (the stamp taken after the build: it may save the content probe, and the files as built are what the next must meet)
            if (ok) { File.WriteAllText(stampPath, stamp); File.WriteAllText(done, DoneText(variant, DevCycle.ContentStamp())); }
            Debug.Log($"[Content] build: {report.summary.result}{(clean ? " (clean cache)" : "")} ({LayoutOf(variant)}, {compressionName}) in {report.summary.totalTime.TotalSeconds:0} s, {roots.Length} catalogues, {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024)} MB → {output}");
            return ok;
        }

        /// <summary>
        /// The Windows player runs DirectX 11 only: DX12 measured slower in Unity, and each graphics API listed compiles every
        /// shader variant again (DX12 was ~half of the content's shader time). Called before the content and the player build,
        /// so the setting holds even if the project settings are changed back. <c>WINAPI=dx12</c>: a DirectX 12 player instead,
        /// for a trial (<c>Tools/dev.sh player</c>, not <c>cycle</c>, and only with PLAYERDIR: a folder of its own); its content has its shaders alone.
        /// </summary>
        public static void Dx11Only()
        {
            if (Dx12Trial && SceneBuilder.PlayerDir == null) throw new System.InvalidOperationException("WINAPI=dx12 is a trial: give PLAYERDIR (say Builds/Dx12), the usual player stays as it is");
            var want = new[] { Dx12Trial ? UnityEngine.Rendering.GraphicsDeviceType.Direct3D12 : UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 };
            var target = BuildTarget.StandaloneWindows64;
            if (PlayerSettings.GetUseDefaultGraphicsAPIs(target) || !PlayerSettings.GetGraphicsAPIs(target).SequenceEqual(want))
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, want);
                Debug.Log($"[Builder] Windows graphics APIs set to {want[0]} only");
            }
        }

        internal static bool Dx12Trial => System.Environment.GetEnvironmentVariable("WINAPI")?.Trim().ToLowerInvariant() == "dx12";

        /// <summary>
        /// What the Done file says: the layout, the compression and the files' stamp (a COMPRESSION= comparison build is not
        /// reused as the usual one, nor content built in another layout).
        /// </summary>
        static string DoneText(BuildVariant variant, string filesStamp) =>
            LayoutOf(variant) + "|" + (BuildVariants.IsShipping(variant) ? ShippingCompression().Item2 : "uncompressed") + (Dx12Trial ? "|dx12" : "") + "|" + filesStamp;

        static string LayoutOf(BuildVariant variant) => BuildVariants.LooseContent(variant) ? "loose files" : "archive";

        /// <summary>
        /// The shipping content's compression: LZ4 (Unity's LZ4Runtime — the fast LZ4, the same speed to read as LZ4HC, a little
        /// bigger, many times quicker to write). <c>COMPRESSION=lz4hc</c> or <c>none</c> for a comparison.
        /// </summary>
        static (BuildCompression, string) ShippingCompression()
        {
            switch (System.Environment.GetEnvironmentVariable("COMPRESSION")?.Trim().ToLowerInvariant())
            {
                case "lz4hc": return (BuildCompression.LZ4, "LZ4HC");
                case "none": return (BuildCompression.Uncompressed, "uncompressed");
                default: return (BuildCompression.LZ4Runtime, "LZ4");
            }
        }

        /// <summary>
        /// What the content's compiled shaders depend on beyond their own text: the engine, the render pipeline and which
        /// variants the build drops (<see cref="ShaderVariantFilter"/>).
        /// </summary>
        static string BuildStamp()
        {
            var urp = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).Assembly);
            var core = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UnityEngine.Rendering.CoreUtils).Assembly);
            return $"{Application.unityVersion} urp {urp?.version} core {core?.version} variants {ShaderVariantFilter.Stamp}";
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

        /// <summary>The variant being built (set around <c>BuildPipeline.BuildPlayer</c>); a build Unity starts itself counts as Development.</summary>
        internal static BuildVariant? Variant;

        public override void PrepareForBuild(BuildPlayerContext context)
        {
            var variant = Variant ?? BuildVariant.Development;
            string folder = ContentBuild.FolderOf(variant);
            // (a full build empties the player's content first: loose files of assets since changed or deleted, or an archive
            // of the other layout, would stay beside the new content — gigabytes; a scripts-only build keeps it as it is)
            var options = context.BuildPlayerOptions;
            if ((options.options & BuildOptions.BuildScriptsOnly) == 0 && !string.IsNullOrEmpty(options.locationPathName))
            {
                string exe = options.locationPathName;
                string old = Path.Combine(Path.GetDirectoryName(exe)!, Path.GetFileNameWithoutExtension(exe) + "_Data", "StreamingAssets", GameContent.Folder);
                if (Directory.Exists(old)) Directory.Delete(old, true);
            }
            if (!Directory.Exists(folder)) { Debug.LogWarning($"[Content] no built content in {folder}: the player has none"); return; }
            context.AddAdditionalPathToStreamingAssets(Path.GetFullPath(folder), GameContent.Folder);
        }
    }
}
