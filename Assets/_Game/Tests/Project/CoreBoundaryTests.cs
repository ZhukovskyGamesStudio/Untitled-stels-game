using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Stealth.Level;

namespace Stealth.Tests
{
    /// <summary>
    /// Stealth.Core holds the pure rules and data (Scripts/Core): no components or assets, nothing from the game, the
    /// network, input, UI or rendering, and no calls that act on the scene, the frame or the app. Docs/AssemblyMap.md.
    /// </summary>
    public class CoreBoundaryTests
    {
        const string CoreDir = "Assets/_Game/Scripts/Core";

        /// <summary>What Core code must not call (Tools/asmdef_map.py CORE_BAN holds the same list).</summary>
        static readonly Regex Banned = new(
            @"\b(GetComponent\w*|AddComponent|Instantiate|Destroy\w*|FindObject\w*|FindAnyObject\w*|FindFirstObject\w*|" +
            @"Physics\w*\.|NavMesh\w*|Resources\.|Camera\.main|Input\.|StartCoroutine|Time\.|Application\.)");

        /// <summary>Files allowed one banned call each, and why.</summary>
        static readonly string[] Allowed = { "Game/Loc.cs" }; // the string tables load from Resources

        static System.Reflection.Assembly Core => typeof(LevelGenerator).Assembly;

        [Test]
        public void CoreIsItsOwnAssembly() => Assert.AreEqual("Stealth.Core", Core.GetName().Name);

        [Test]
        public void CoreHoldsNoComponentsOrAssets()
        {
            var unity = Core.GetTypes().Where(t => typeof(UnityEngine.Object).IsAssignableFrom(t)).Select(t => t.FullName).ToArray();
            CollectionAssert.IsEmpty(unity, "a MonoBehaviour or a ScriptableObject belongs in Stealth.Game");
        }

        [Test]
        public void CoreUsesNoPackageOrGameAssembly()
        {
            // (the engine's own assemblies, UnityEngine.* and Unity.Scripting among them, are fine; the packages are not)
            string[] forbidden = { "Stealth.", "Unity.InputSystem", "UnityEngine.UI", "Unity.RenderPipelines", "Unity.AI.Navigation",
                                   "Unity.Netcode", "Unity.Networking", "Unity.Collections", "com.rlabrecque" };
            foreach (var r in Core.GetReferencedAssemblies().Select(a => a.Name))
                Assert.IsFalse(forbidden.Any(r.StartsWith), $"Stealth.Core must not use {r}: a rule gets what it needs as a value or an interface");
        }

        [Test]
        public void CoreCodeDoesNotActOnTheScene()
        {
            int files = 0;
            foreach (var path in Directory.GetFiles(CoreDir, "*.cs", SearchOption.AllDirectories))
            {
                files++;
                var rel = path.Replace('\\', '/').Substring(CoreDir.Length + 1);
                if (Allowed.Contains(rel)) continue;
                var code = Strip(File.ReadAllText(path));
                var hit = Banned.Match(code);
                Assert.IsFalse(hit.Success, $"{rel}: '{hit.Value}' acts on the scene, the frame or the app — keep it in a component (Stealth.Game) and pass the result in");
            }
            Assert.Greater(files, 150);
        }

        /// <summary>The code without comments and string literals (a doc comment may name a component's call).</summary>
        static string Strip(string code) => Regex.Replace(code,
            @"//[^\n]*|/\*.*?\*/|@""(?:[^""]|"""")*""|\$?""(?:[^""\\\n]|\\.)*""|'(?:[^'\\\n]|\\.)'",
            m => m.Value.StartsWith("/") ? " " : "\"\"", RegexOptions.Singleline);
    }
}
