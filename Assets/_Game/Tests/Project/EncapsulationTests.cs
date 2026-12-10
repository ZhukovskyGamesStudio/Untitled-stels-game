using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// A public field is open to every layer above it, so a side effect can come from anywhere. A field is public only when
    /// another layer of the game's code (Core, Game, UI, Net) names it; otherwise it is <c>internal</c>, or
    /// <c>[SerializeField] internal</c> where Unity saves it (a component's prefab reference, a config's number). The asset
    /// builder, the tests and the autopilot see internals (<c>AssemblyInfo.cs</c> of each assembly), so they never need a
    /// field to be public. Runtime state others only read is a property with a private setter; data filled once is
    /// <c>{ get; init; }</c>.
    /// </summary>
    public class EncapsulationTests
    {
        const string Root = "Assets/_Game/Scripts/";

        static readonly Regex Field = new(
            @"^[ \t]*(?:\[[^\]\n]*\]\s*)*public\s+(?!static\b|const\b|readonly\b|event\b|override\b|abstract\b|virtual\b|class\b|struct\b|enum\b|interface\b|delegate\b|new\b|record\b|unsafe\b|fixed\b|volatile\b)"
            + @"(?:\([^()]*\)|[\w.]+(?:\s*<[^;=(){}]*>)?)(?:\[[\s,]*\])*\??\s+(?<names>\w+(?:\s*=(?!>)[^;]+?)?(?:\s*,\s*\w+(?:\s*=[^;,]+?)?)*)\s*;",
            RegexOptions.Multiline);
        static readonly Regex Comment = new(@"//[^\n]*");
        static readonly Regex TypeLine = new(@"^(?<ind>[ \t]*)(?:\[[^\]\n]*\]\s*)*(?<mods>(?:\w+\s+)*)(?:class|struct|record)\s+\w+", RegexOptions.Multiline);
        static readonly Regex Member = new(@"\.\s*([A-Za-z_]\w*)");
        static readonly Regex Initializer = new(@"[{,(]\s*([A-Za-z_]\w*)\s*[=:](?!=)");

        static string Layer(string rel) =>
            rel.StartsWith("Core/") ? "Core" : rel.StartsWith("UI/") ? "UI" : rel.StartsWith("Net/") ? "Net" : rel.StartsWith("Dev/") ? "Dev" : "Game";

        [Test]
        public void PublicFieldsAreOnlyThoseAnotherLayerNames()
        {
            var code = Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories)
                .ToDictionary(p => p.Replace('\\', '/').Substring(Root.Length), p => Comment.Replace(File.ReadAllText(p), ""));
            var namedBy = new Dictionary<string, HashSet<string>>();
            foreach (var (rel, text) in code)
            {
                string layer = Layer(rel);
                foreach (Match m in Member.Matches(text)) Add(m.Groups[1].Value, layer);
                foreach (Match m in Initializer.Matches(text)) Add(m.Groups[1].Value, layer);
            }
            void Add(string name, string layer)
            {
                if (!namedBy.TryGetValue(name, out var set)) namedBy[name] = set = new HashSet<string>();
                set.Add(layer);
            }

            var open = new List<string>();
            foreach (var (rel, text) in code)
            {
                string layer = Layer(rel);
                if (layer == "Dev") continue;
                foreach (Match m in Field.Matches(text))
                {
                    if (!InOpenType(text, m.Index)) continue; // (a field of a private nested type is private already)
                    foreach (string decl in Regex.Split(m.Groups["names"].Value, @",(?![^<(\[{]*[>)\]}])"))
                    {
                        string name = decl.Split('=')[0].Trim();
                        bool needed = namedBy.TryGetValue(name, out var layers) && layers.Any(l => l != layer && l != "Dev");
                        if (!needed) open.Add($"{rel}: {name}");
                    }
                }
            }
            CollectionAssert.IsEmpty(open, "public fields no other layer names — make them internal ([SerializeField] internal where Unity saves them):\n"
                + string.Join("\n", open));
        }

        /// <summary>Whether the field at the position (the start of its line) is in public types all the way out.</summary>
        static bool InOpenType(string text, int at)
        {
            int column = Indent(text.Substring(at, text.Length - at - text.Substring(at).TrimStart(' ', '\t').Length));
            foreach (Match t in TypeLine.Matches(text.Substring(0, at)).Cast<Match>().Reverse())
            {
                int ind = Indent(t.Groups["ind"].Value);
                if (ind >= column) continue;
                column = ind;
                if (!t.Groups["mods"].Value.Contains("public")) return false;
            }
            return true;
        }

        static int Indent(string space) => space.Replace("\t", "    ").Length;
    }
}
