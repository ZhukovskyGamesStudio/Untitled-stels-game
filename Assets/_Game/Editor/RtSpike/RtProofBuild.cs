using System.Diagnostics;
using System.IO;
using Stealth.Game;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The build of the proof that Unity's software ray tracer runs in a player (the scenario "rtproof",
    /// reports/Lighting tiers night experiments.md). Two things a player lacks for it: the library's own compute shaders
    /// and the spike's kernel — built here into a bundle the scenario reads (Builds/RtProofBundle/rtproof), so no asset of
    /// the player's own data changes; and the library's code, compiled out of a player unless the build has the define
    /// INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND (set in the project settings for this run alone). The player is then a
    /// scripts-only development build (PLAYERDIR: into a copy of the last full one), its content as it was.
    /// In batch: <c>-executeMethod Stealth.EditorTools.RtProofBuild.Batch</c>; RTPROOF_PLAYER=0: the bundle alone.
    /// </summary>
    public static class RtProofBuild
    {
        const string Core = "Packages/com.unity.render-pipelines.core/Runtime/UnifiedRayTracing/";
        public const string BundleDir = "Builds/RtProofBundle", BundleName = "rtproof";

        static readonly string[] s_Assets =
        {
            Core + "Common/GeometryPool/GeometryPoolKernels.compute",
            Core + "Common/Utilities/CopyBuffer.compute",
            Core + "Compute/RadeonRays/kernels/copyPositions.compute",
            Core + "Compute/RadeonRays/kernels/bit_histogram.compute",
            Core + "Compute/RadeonRays/kernels/block_reduce_part.compute",
            Core + "Compute/RadeonRays/kernels/block_scan.compute",
            Core + "Compute/RadeonRays/kernels/build_hlbvh.compute",
            Core + "Compute/RadeonRays/kernels/restructure_bvh.compute",
            Core + "Compute/RadeonRays/kernels/scatter.compute",
            "Assets/_Game/Editor/RtSpike/RtSpike.urtshader",
        };

        public static void Batch()
        {
            bool ok = false;
            try
            {
                ok = System.Environment.GetEnvironmentVariable("RTPROOF_BUNDLE") == "0" || Bundle();
                if (ok && System.Environment.GetEnvironmentVariable("RTPROOF_PLAYER") != "0")
                {
                    var defines = PlayerSettings.GetScriptingDefineSymbols(UnityEditor.Build.NamedBuildTarget.Standalone);
                    Debug.Log($"[RtProof] the player's defines: {defines}");
                    if (!defines.Contains("INCLUDE_UNIFIED_RAYTRACING_COMPUTE_BACKEND")) { Debug.LogError("[RtProof] the project settings lack the define: the player would have no ray tracing library"); ok = false; }
                    // (never into the development player's own folder, and never a content build: this is a scripts-only build into a copy)
                    else if (string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("PLAYERDIR"))) { Debug.LogError("[RtProof] PLAYERDIR is not set: the proof's player goes into a folder of its own"); ok = false; }
                    else if (OwnFolderOfAVariant(System.Environment.GetEnvironmentVariable("PLAYERDIR"))) { Debug.LogError("[RtProof] PLAYERDIR is a build variant's own folder: the proof's player goes into a copy"); ok = false; }
                    else if (!string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("CLEANCONTENT"))) { Debug.LogError("[RtProof] CLEANCONTENT is set: this would become a full content and player build"); ok = false; }
                    else if (!ContentBuild.IsComplete(BuildVariant.Development)) { Debug.LogError("[RtProof] no finished development content: this would become a full content and player build"); ok = false; }
                    else ok = AssetBuilder.BuildPlayerWindows(BuildVariant.Development, true);
                }
            }
            catch (System.Exception e) { Debug.LogException(e); ok = false; }
            Debug.Log($"[RtProof] build: {(ok ? "ok" : "FAILED")}");
            BatchExit.Quit(ok ? 0 : 1);
        }

        /// <summary>Builds/Dev, Builds/Release…: the folders the game's own players are built into, which the proof never writes.</summary>
        static bool OwnFolderOfAVariant(string dir)
        {
            string full = System.IO.Path.GetFullPath(dir).TrimEnd('\\', '/');
            foreach (var v in BuildVariants.All)
                if (string.Equals(full, System.IO.Path.GetFullPath(BuildVariants.Folder(v)).TrimEnd('\\', '/'), System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static bool Bundle()
        {
            foreach (var a in s_Assets)
                if (AssetDatabase.LoadMainAssetAtPath(a) == null) { Debug.LogError($"[RtProof] no asset at {a}"); return false; }
            Directory.CreateDirectory(BundleDir);
            var watch = Stopwatch.StartNew();
            var manifest = BuildPipeline.BuildAssetBundles(BundleDir, new[] { new AssetBundleBuild { assetBundleName = BundleName, assetNames = s_Assets } },
                BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
            string file = Path.Combine(BundleDir, BundleName);
            bool ok = manifest != null && File.Exists(file);
            if (ok)
            {
                // what is in it: every shader by the name the player will ask for
                var bundle = AssetBundle.LoadFromFile(file);
                if (bundle == null) ok = false;
                else
                {
                    foreach (var a in s_Assets)
                        if (bundle.LoadAsset<ComputeShader>(a) == null) { Debug.LogError($"[RtProof] the bundle has no compute shader at {a}"); ok = false; }
                    bundle.Unload(true);
                }
            }
            Debug.Log($"[RtProof] bundle: {(ok ? "ok" : "FAILED")} in {watch.Elapsed.TotalSeconds:0} s, {(ok ? new FileInfo(file).Length / 1024 : 0)} KB → {file}");
            return ok;
        }
    }
}
