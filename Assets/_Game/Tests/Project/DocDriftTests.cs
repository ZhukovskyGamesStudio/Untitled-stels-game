using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// The docs agents read (CLAUDE.md, README, the skills, Docs/ except plans) name only what exists: every CamelCase
    /// name and file name in backticks is in the code, the shaders, the tools or an asset's file name. A stale name is a
    /// bad example — an agent looks for it or makes it again. The same check, with a list: python Tools/doc_drift.py.
    /// </summary>
    public class DocDriftTests
    {
        /// <summary>Unity's, Steam's and other people's names and files (keep in step with ENGINE/EXTERNAL in doc_drift.py).</summary>
        static readonly HashSet<string> NotOurs = new()
        {
            "OnGUI", "BoxCast", "SetLookAtPosition", "PascalCase", "SerializeReference", "GlobalIllumination",
            "InitializeBakedGIData", "LitMetaPass", "LitInput", "GetNativeTexturePtr", "GraphicsStateCollection",
            "ShaderVariantCollection", "BakeNavMeshAsync", "UserSettings", "SendUserFile", "IsSpecularSetup",
            "BakedEmissive", "PlaybackEngines", "UniversalFragmentPBR", "UniversalFragmentMetaLit", "UniversalVertexMeta",
            "SurfaceCacheGIRendererFeature", "SurfaceCacheGIVolumeOverride",
            "GetVoice", "addon.py", "bx_sculpt.py", "critique.md",
        };

        static readonly string[] Plans = { "Docs/Backlog.md", "Docs/LevelRefinementPlan.md" };
        static readonly string[] SkipDirs = { ".git", "Library", "Logs", "Builds", "Temp", "__pycache__", "UserSettings" };
        static readonly string[] SourceExtensions = { ".cs", ".csv", ".py", ".sh", ".shader", ".hlsl", ".cginc" };

        static readonly Regex Tick = new(@"`([^`\n]+)`");
        static readonly Regex FileName = new(@"([\w.*-]+\.(?:cs|py|sh|asset|prefab|md))\b");
        static readonly Regex Camel = new(@"\b([A-Z][a-z]+(?:[A-Z][a-z0-9]*)+)\b");
        static readonly Regex Word = new(@"\b[A-Z][A-Za-z0-9]*\b");
        static readonly Regex Output = new(@"\b(Logs|Builds)/");

        [Test]
        public void DocsNameOnlyWhatExists()
        {
            var files = new HashSet<string>();
            var names = new HashSet<string>();
            foreach (var path in Walk("."))
            {
                string rel = path.Replace('\\', '/').TrimStart('.', '/');
                string name = Path.GetFileName(path);
                files.Add(name);
                if (rel.StartsWith("Assets/_Game")) files.Add(Path.GetFileNameWithoutExtension(name.Replace(".meta", "")));
                if ((rel.StartsWith("Assets/_Game") || rel.StartsWith("Tools")) && SourceExtensions.Contains(Path.GetExtension(name)))
                    foreach (Match m in Word.Matches(File.ReadAllText(path))) names.Add(m.Value);
            }

            var docs = new[] { "CLAUDE.md", "README.md" }
                .Concat(Directory.GetDirectories(".claude/skills").Select(d => Path.Combine(d, "SKILL.md")).Where(File.Exists))
                .Concat(Directory.GetFiles("Docs", "*.md"))
                .Select(p => p.Replace('\\', '/'))
                .Where(p => !Plans.Contains(p));

            var stale = new List<string>();
            foreach (var doc in docs)
            {
                var found = new SortedSet<string>();
                foreach (Match t in Tick.Matches(File.ReadAllText(doc)))
                {
                    string tick = t.Groups[1].Value;
                    if (Output.IsMatch(tick)) continue; // an output the tools write, not a source
                    foreach (Match f in FileName.Matches(tick))
                        if (!f.Value.Contains('*') && !files.Contains(Path.GetFileName(f.Value))) found.Add(f.Value);
                    foreach (Match c in Camel.Matches(FileName.Replace(tick, " ")))
                        if (!names.Contains(c.Value) && !files.Contains(c.Value)) found.Add(c.Value);
                }
                found.ExceptWith(NotOurs);
                if (found.Count > 0) stale.Add($"{doc}: {string.Join(", ", found)}");
            }
            Assert.IsEmpty(stale, "names the code no longer has: fix the doc (python Tools/doc_drift.py lists them)");
        }

        static IEnumerable<string> Walk(string dir)
        {
            foreach (var f in Directory.GetFiles(dir)) yield return f;
            foreach (var d in Directory.GetDirectories(dir))
                if (!SkipDirs.Contains(Path.GetFileName(d)))
                    foreach (var f in Walk(d)) yield return f;
        }
    }
}
