using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// Dependencies a method's signature does not show — a search of the whole scene, a global — are kept to the few places
    /// that need them, so what a class depends on can be read from its fields and parameters.
    /// </summary>
    public class DependencyTests
    {
        const string Root = "Assets/_Game/Scripts/";
        static readonly Regex Comment = new(@"//[^\n]*");

        /// <summary>The game's code (the autopilot aside), path relative to Scripts/ → text without comments.</summary>
        internal static Dictionary<string, string> Code() => Directory.GetFiles(Root, "*.cs", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/').Substring(Root.Length))
            .Where(rel => !rel.StartsWith("Dev/"))
            .ToDictionary(rel => rel, rel => Comment.Replace(File.ReadAllText(Root + rel), ""));

        static readonly Regex SceneSearch = new(
            @"\b(?:FindObjects?(?:Of|By)Type|FindAnyObjectByType|FindFirstObjectByType|GameObject\.Find\w*|Camera\.main)\b");

        [Test]
        public void SceneIsSearchedOnlyBySceneQuery()
        {
            var found = Code().Where(f => f.Key != "Level/SceneQuery.cs")
                .SelectMany(f => SceneSearch.Matches(f.Value).Cast<Match>().Select(m => $"{f.Key}: {m.Value}")).ToList();
            CollectionAssert.IsEmpty(found, "a search of the whole scene outside SceneQuery — take a reference (builder, field, registry), "
                + "or add a named query to SceneQuery that says why it must see everything:\n" + string.Join("\n", found));
        }
    }
}
