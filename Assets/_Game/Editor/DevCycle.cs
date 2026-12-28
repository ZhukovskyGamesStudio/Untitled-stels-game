using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The whole dev loop in ONE Unity launch (<c>Tools/dev.sh cycle</c>): build the missing assets, run the EditMode tests
    /// in-process, build the player. Starting the editor costs a minute or two each time; doing the three steps in three
    /// launches paid that three times. The player is a development build, and when nothing but code changed since the last
    /// one it is a scripts-only build (seconds instead of minutes): every content file's size and time go into a stamp next
    /// to the exe, and a different stamp means a full build. Env: FILTER (tests), FORCE / REBUILD / REBUILD_UI (assets),
    /// NOASSETS / NOTESTS / NOPLAYER = 1 to skip a step, FULL = 1 to force a full player build. Every test runs every
    /// time (the houses they look at are shared and made on several threads: Tests/Core/TestHouses.cs).
    /// </summary>
    public static class DevCycle
    {
        internal const string StampPath = "Builds/Dev/dev_build_stamp.txt";

        static bool Env(string name) => Environment.GetEnvironmentVariable(name) == "1";

        public static void RunBatch()
        {
            int code = Run();
            // (the result line before the exit: Tools/dev.sh goes on by it when Unity hangs in its own shutdown)
            Debug.Log(code == 0 ? "[Cycle] done" : "[Cycle] FAILED (see the lines above)");
            AssetDatabase.SaveAssets();
            BatchExit.Quit(code); // (never through Unity's own teardown: BatchExit)
        }

        /// <summary>The same loop in an open editor (its player build blocks the editor until it is done).</summary>
        [MenuItem("Stealth/Dev Cycle (assets + tests + dev build)")]
        public static void RunInEditor()
        {
            int code = Run();
            Debug.Log(code == 0 ? "[Cycle] done" : "[Cycle] FAILED (see the lines above)");
        }

        /// <summary>The steps (see the class); 0 when every step that ran succeeded.</summary>
        static int Run()
        {
            int code = 0;
            try
            {
                if (!Env("NOASSETS"))
                {
                    AssetBuilder.BuildAll(Environment.GetCommandLineArgs().Contains("-force"));
                    AssetDatabase.SaveAssets();
                }
                if (!Env("NOTESTS") && !RunTests()) code = 1;
                if (code == 0 && !Env("NOPLAYER") && !BuildPlayer()) code = 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            return code;
        }

        // ------------------------------------------------------------------ tests

        sealed class Results : ICallbacks
        {
            public int Total, Passed, Failed, Skipped;
            public readonly List<string> Failures = new();
            /// <summary>Seconds per test (Logs/test_times.txt: the slowest first, and per class).</summary>
            public readonly List<(double seconds, string name)> Times = new();
            public bool Done;

            public void RunStarted(ITestAdaptor tests) { }
            public void RunFinished(ITestResultAdaptor result) => Done = true;
            public void TestStarted(ITestAdaptor test) { }

            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.Test.IsSuite) return;
                Total++;
                Times.Add((result.Duration, result.FullName));
                switch (result.TestStatus)
                {
                    case TestStatus.Passed: Passed++; break;
                    case TestStatus.Failed:
                        Failed++;
                        Failures.Add($"FAILED {result.FullName} - {(result.Message ?? "").Trim().Replace('\n', ' ')}");
                        break;
                    default: Skipped++; break;
                }
            }
        }

        /// <summary>The EditMode tests, synchronously, in this process. True when they ran and none failed.</summary>
        static bool RunTests()
        {
            // The asset step leaves an unsaved scene behind: the test runner then asks to save it — a dialog batchmode
            // cannot show — and quietly ran no test at all, while the cycle reported success. An empty scene, unsaved.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var results = new Results();
            api.RegisterCallbacks(results);
            var filter = new Filter { testMode = TestMode.EditMode };
            var only = Environment.GetEnvironmentVariable("FILTER");
            if (!string.IsNullOrEmpty(only)) filter.groupNames = new[] { only };
            // the test assemblies the change asks for (Tools/test_scope.py, set by Tools/dev.sh cycle); unset: all of them
            var scope = Environment.GetEnvironmentVariable("TEST_ASSEMBLIES");
            if (string.IsNullOrEmpty(only) && !string.IsNullOrEmpty(scope))
            {
                filter.assemblyNames = scope.Split(';');
                // the reports (Unity runs the explicit tests of the assemblies it is given: they are run by name) and the asset
                // scans, which only an asset change asks for (Tools/test_scope.py --format exclude)
                var cats = Environment.GetEnvironmentVariable("TEST_CATEGORIES");
                filter.categoryNames = (string.IsNullOrEmpty(cats) ? "!Report" : cats).Split(';');
            }
            api.Execute(new ExecutionSettings(filter) { runSynchronously = true });
            api.UnregisterCallbacks(results);
            if (filter.assemblyNames != null) Debug.Log("[Cycle] test assemblies: " + string.Join(", ", filter.assemblyNames));
            Debug.Log($"[Cycle] tests: total={results.Total} passed={results.Passed} failed={results.Failed} in {results.Times.Sum(t => t.seconds):0} s");
            WriteTimes(results.Times);
            foreach (var f in results.Failures) Debug.Log("[Cycle] " + f);
            if (results.Total == 0) Debug.Log("[Cycle] no test ran: the cycle fails");
            return results.Failed == 0 && results.Total > 0;
        }

        /// <summary>Logs/test_times.txt: the classes by their total time, then the slowest tests.</summary>
        static void WriteTimes(List<(double seconds, string name)> times)
        {
            var sb = new StringBuilder();
            double total = times.Sum(t => t.seconds);
            sb.Append($"total {total:0} s, {times.Count} tests\n\nby class:\n");
            static string ClassOf(string name)
            {
                int paren = name.IndexOf('(');
                var method = paren >= 0 ? name.Substring(0, paren) : name;
                return method.Substring(0, Math.Max(0, method.LastIndexOf('.')));
            }
            foreach (var g in times.GroupBy(t => ClassOf(t.name)).OrderByDescending(g => g.Sum(x => x.seconds)))
                sb.Append($"{g.Sum(x => x.seconds),8:0.0} {g.Count(),5} {g.Key}\n");
            sb.Append("\nslowest:\n");
            foreach (var t in times.OrderByDescending(t => t.seconds).Take(80)) sb.Append($"{t.seconds,8:0.0} {t.name}\n");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/test_times.txt", sb.ToString());
        }

        // ------------------------------------------------------------------ the player

        /// <summary>A development player: scripts only when the content is the same as at the last full one.</summary>
        static bool BuildPlayer()
        {
            string stamp = ContentStamp();
            bool clean = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("CLEANCONTENT")); // (as ContentBuild reads it)
            bool scriptsOnly = !Env("FULL") && !clean && File.Exists(AssetBuilder.PlayerExe) && File.Exists(StampPath) && File.ReadAllText(StampPath) == stamp
                               // (no finished content — a new layout, or its folder gone: the builder would build it and the player in full
                               // anyway; decided here too, so the stamp of that full build is written)
                               && ContentBuild.IsComplete(Stealth.Game.BuildVariant.Development);
            if (!scriptsOnly && File.Exists(FilesPath) && File.Exists(StampPath))
            {
                // (what made it a full build: the files whose contents differ from the last full one's, and those gone)
                var before = new HashSet<string>(File.ReadAllLines(FilesPath));
                var now = new HashSet<string>(s_Files);
                static string PathOf(string entry) => entry.Substring(0, entry.IndexOf('|'));
                var changed = s_Files.Where(f => !before.Contains(f)).Select(PathOf).ToList();
                var nowPaths = new HashSet<string>(s_Files.Select(PathOf));
                var gone = before.Where(f => !now.Contains(f)).Select(PathOf).Where(p => !nowPaths.Contains(p)).ToList();
                Debug.Log($"[Cycle] content changed since the last full build: {changed.Count} files {string.Join(", ", changed.Take(12))}"
                          + (gone.Count > 0 ? $"; removed {gone.Count}: {string.Join(", ", gone.Take(6))}" : ""));
            }
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool ok = AssetBuilder.BuildPlayerWindows(Stealth.Game.BuildVariant.Development, scriptsOnly);
            Debug.Log($"[Cycle] player: {(scriptsOnly ? "scripts only" : "full")} development build, {(ok ? "ok" : "FAILED")} in {watch.Elapsed.TotalSeconds:0} s");
            // (taken again after the build: it saves settings of its own — icon, splash, the content probe — and the stamp of
            // the files as the player was built from them is the one the next cycle must meet)
            if (ok && !scriptsOnly) { File.WriteAllText(StampPath, ContentStamp()); File.WriteAllLines(FilesPath, s_Files); }
            if (!ok && File.Exists(StampPath)) File.Delete(StampPath);
            return ok;
        }

        /// <summary>
        /// What the player's data is made of: every file under Assets (but code) and the project settings, by path and
        /// contents. The same stamp — only code changed: a scripts-only build is enough. By contents, not time: the asset
        /// builder saves some assets anew on every run with nothing in them changed, and every cycle was a full build
        /// (2026-12-06). A file's hash is kept by its size and time (<see cref="HashCachePath"/>): only touched files are read.
        /// </summary>
        internal static string ContentStamp()
        {
            var cache = new Dictionary<string, (long size, long ticks, string hash)>();
            if (File.Exists(HashCachePath))
                foreach (var line in File.ReadAllLines(HashCachePath))
                {
                    var p = line.Split('|');
                    if (p.Length == 4 && long.TryParse(p[1], out var size) && long.TryParse(p[2], out var ticks)) cache[p[0]] = (size, ticks, p[3]);
                }
            var fresh = new List<string>();
            s_Files.Clear();
            using var md5 = MD5.Create();
            var sb = new StringBuilder();
            // (the packages too: a render pipeline upgrade must rebuild the content's shaders)
            foreach (var f in new[] { "Packages/manifest.json", "Packages/packages-lock.json" })
                if (File.Exists(f)) sb.Append(f).Append('|').Append(File.ReadAllText(f)).Append('|'); // (the text itself: hashed with the rest)
            // (and which shader variants the build drops: code, but it decides what the content's shaders hold)
            sb.Append("shader variants|").Append(ShaderVariantFilter.Stamp).Append('|');
            foreach (var root in new[] { "Assets", "ProjectSettings" })
            {
                if (!Directory.Exists(root)) continue;
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.Ordinal);
                foreach (var f in files)
                {
                    if (f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs.meta", StringComparison.OrdinalIgnoreCase)) continue;
                    var info = new FileInfo(f);
                    long ticks = info.LastWriteTimeUtc.Ticks;
                    bool known = true;
                    if (!cache.TryGetValue(f, out var c) || c.size != info.Length || c.ticks != ticks)
                    {
                        try
                        {
                            // (shared: a tool may be writing the file — Blender exporting a model — and that must not fail the cycle)
                            using var stream = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20, FileOptions.SequentialScan);
                            c = (info.Length, ticks, f.EndsWith("ProjectSettings.asset", StringComparison.Ordinal)
                                ? BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(WithoutPreloaded(new StreamReader(stream).ReadToEnd()))))
                                : BitConverter.ToString(md5.ComputeHash(stream)));
                        }
                        catch (IOException)
                        {
                            c = (info.Length, ticks, Guid.NewGuid().ToString()); // (unread: matches nothing, the build is a full one)
                            known = false;
                        }
                    }
                    if (known) fresh.Add($"{f}|{c.size}|{c.ticks}|{c.hash}");
                    sb.Append(f).Append('|').Append(c.hash).Append('\n');
                    s_Files.Add($"{f}|{c.hash}");
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(HashCachePath)!);
            File.WriteAllLines(HashCachePath, fresh);
            return BitConverter.ToString(md5.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())));
        }

        /// <summary>
        /// The player settings without their preloaded assets: Unity swaps one entry of that list by itself when the tests
        /// run (a GUID that is no asset of the project), and every cycle after the tests was a full build (2026-12-06).
        /// </summary>
        static string WithoutPreloaded(string text)
        {
            var sb = new StringBuilder();
            bool inList = false;
            foreach (var line in text.Split('\n'))
            {
                if (line.StartsWith("  preloadedAssets:", StringComparison.Ordinal)) { inList = true; continue; }
                if (inList && line.StartsWith("  - ", StringComparison.Ordinal)) continue;
                inList = false;
                sb.Append(line).Append('\n');
            }
            return sb.ToString();
        }

        /// <summary>Each content file's hash by its size and time (Library: this machine's, never committed).</summary>
        const string HashCachePath = "Library/ContentStampHashes.txt";

        /// <summary>The content files and hashes of the last full build (beside its stamp), and of this one.</summary>
        const string FilesPath = "Builds/Dev/dev_build_files.txt";
        static readonly List<string> s_Files = new();
    }
}
