using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Stealth.Game;

namespace Stealth.Tests
{
    /// <summary>
    /// The build drops only shader variants no frame can ask for (<see cref="ShaderVariantRules"/>): a dropped variant the
    /// game does ask for is not an error anywhere — the player draws with the nearest one it has. So the rule is held to
    /// what it rests on: the game's own code, its scenes, and the variants traced from real runs.
    /// </summary>
    public class ShaderVariantRulesTests
    {
        const string Own = "Stealth/Surface", Pipeline = "Universal Render Pipeline/Lit";

        [Test]
        public void OnlyTheFogCurvesTheGameNeverSetsAreDropped()
        {
            foreach (var shader in new[] { Own, Pipeline })
            {
                Assert.IsTrue(ShaderVariantRules.Built(shader, false, false, true, false), shader + ": the game's own fog");
                Assert.IsFalse(ShaderVariantRules.Built(shader, true, false, false, true), shader + ": linear fog");
                Assert.IsFalse(ShaderVariantRules.Built(shader, false, true, false, true), shader + ": exponential fog");
            }
        }

        [Test]
        public void TheGamesOwnShadersAreNotBuiltWithoutFogWhereTheSameWithFogIs()
        {
            Assert.IsFalse(ShaderVariantRules.Built(Own, false, false, false, true), "the game's shader without fog: no frame draws it");
            Assert.IsTrue(ShaderVariantRules.Built(Own, false, false, false, false), "a pass that knows no fog (depth, shadows) keeps everything");
            Assert.IsTrue(ShaderVariantRules.Built(Pipeline, false, false, false, true), "the pipeline's shaders keep theirs");
            Assert.IsTrue(ShaderVariantRules.Built(null, false, false, false, true));
        }

        /// <summary>Nothing in the game or in what builds its scene names a fog curve other than the exponential squared one.</summary>
        [Test]
        public void TheGameSetsNoOtherFogCurve()
        {
            var mode = new Regex(@"\bFogMode\b(?!\.ExponentialSquared\b)");
            var others = new List<string>();
            int files = 0;
            foreach (var path in Sources())
            {
                string text = File.ReadAllText(path);
                if (text.Contains("FogMode")) files++;
                foreach (Match m in mode.Matches(text)) others.Add(Place(path, text, m.Index));
            }
            Assert.GreaterOrEqual(files, 2, "the game and the scene's builder set the fog curve");
            Assert.IsEmpty(others, "another fog curve needs its shader variants: ShaderVariantRules drops " + ShaderVariantRules.FogLinear + " and " + ShaderVariantRules.FogExp + "\n" + string.Join("\n", others));
        }

        /// <summary>
        /// The fog is switched on and never off: the only mention of the fog's switch in the game, its dev scenarios and
        /// the scene's builder is setting it (comments apart). Clear air for a scenario's view is the same fog with no
        /// density (DevFlags.ClearAir).
        /// </summary>
        [Test]
        public void TheFogIsNeverSwitchedOff()
        {
            var fog = new Regex(@"\bRenderSettings\s*\.\s*fog\b");
            var on = new Regex(@"\GRenderSettings\s*\.\s*fog\s*=\s*true\s*;");
            var others = new List<string>();
            int sets = 0;
            foreach (var path in Sources())
                foreach (var line in File.ReadAllLines(path))
                {
                    string code = line.Split("//")[0];
                    foreach (Match m in fog.Matches(code))
                        if (on.IsMatch(code, m.Index)) sets++;
                        else others.Add(Place(path, code, m.Index));
                }
            Assert.GreaterOrEqual(sets, 2, "the game and the scene's builder switch the fog on");
            Assert.IsEmpty(others, "the fog's switch read or turned off: the build has no variants of the game's shaders without fog (ShaderVariantRules) — "
                + "thin the fog to nothing instead (DevFlags.ClearAir)\n" + string.Join("\n", others));
        }

        /// <summary>
        /// One scene, with its own fog: a scene made or loaded while the game runs, or a camera sent to draw another
        /// scene, would bring that scene's render settings — fog off unless somebody set it.
        /// </summary>
        [Test]
        public void NoOtherSceneBringsItsOwnFog()
        {
            var scene = new Regex(@"\bSceneManager\s*\.\s*(CreateScene|LoadScene\w*|SetActiveScene)\b|\.\s*scene\s*=(?!=)");
            var others = new List<string>();
            foreach (var path in Sources())
                foreach (var line in File.ReadAllLines(path))
                {
                    string code = line.Split("//")[0];
                    foreach (Match m in scene.Matches(code)) others.Add(Place(path, code, m.Index));
                }
            Assert.IsEmpty(others, "another scene's render settings: its fog must be on and exponential squared (ShaderVariantRules), and this test must learn of it\n" + string.Join("\n", others));
        }

        /// <summary>The menu and the boot draw with the fog the scene was saved with: on, and 3 — exponential squared.</summary>
        [Test]
        public void TheScenesAreSavedWithTheGamesFogOn()
        {
            var scenes = Directory.GetFiles("Assets/_Game/Scenes", "*.unity", SearchOption.AllDirectories);
            Assert.IsNotEmpty(scenes);
            foreach (var path in scenes)
            {
                string text = File.ReadAllText(path).Replace("\r\n", "\n");
                StringAssert.Contains("\n  m_Fog: 1\n", text, path + ": saved with the fog off — the game's shaders have no variants without fog");
                StringAssert.Contains("\n  m_FogMode: 3\n", text, path + ": saved with another fog curve — its variants are not built");
            }
        }

        /// <summary>
        /// Every variant traced from real runs of the player (the warm-up list) is one the rule builds. A traced line
        /// names the keywords of its whole shader, so a line of a shader that declares fog with no fog on is a frame
        /// drawn with the fog off.
        /// </summary>
        [Test]
        public void TheVariantsTracedFromTheGameAreAllBuilt()
        {
            var foggy = new List<string>();
            var named = new Regex("^\\s*Shader\\s+\"([^\"]+)\"", RegexOptions.Multiline);
            var declares = new Regex(@"multi_compile_fog|ShaderLibrary/Fog\.hlsl");
            foreach (var path in Directory.GetFiles("Assets/_Game/Art/Shaders", "*.shader", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(path);
                var name = named.Match(text);
                if (name.Success && declares.IsMatch(text)) foggy.Add(name.Groups[1].Value);
            }
            // (found by the text of the .shader file: a fog include moved into a shared .hlsl would take its shader out of the check)
            CollectionAssert.AreEquivalent(new[] { "Stealth/Cloud", "Stealth/Glass", "Stealth/Goo", "Stealth/Hair", "Stealth/Lit", "Stealth/Shade", "Stealth/SignInk", "Stealth/Skin", Own }, foggy, "the game's shaders that declare fog");
            var dropped = new List<string>();
            int count = 0;
            foreach (var line in File.ReadAllLines("Assets/_Game/Data/WarmShaders.txt"))
            {
                var parts = line.Split('\t');
                if (parts.Length != 3) continue;
                count++;
                var on = new HashSet<string>(parts[2].Split(' '));
                if (!ShaderVariantRules.Built(parts[0], on.Contains(ShaderVariantRules.FogLinear), on.Contains(ShaderVariantRules.FogExp),
                        on.Contains(ShaderVariantRules.FogExp2), foggy.Contains(parts[0])))
                    dropped.Add(line);
            }
            Assert.Greater(count, 100, "the list of traced variants is there");
            Assert.IsEmpty(dropped, "variants the game drew with and the build would drop:\n" + string.Join("\n", dropped));
        }

        /// <summary>The code that runs in the player (the game, its dev scenarios) and what builds the scene.</summary>
        static IEnumerable<string> Sources()
        {
            foreach (var folder in new[] { "Assets/_Game/Scripts", "Assets/_Game/Editor/Builders" })
                foreach (var path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                    yield return path;
        }

        static string Place(string path, string text, int index)
            => $"{path.Replace('\\', '/')}: {text.Substring(index, System.Math.Min(48, text.Length - index)).Split('\n')[0]}";
    }
}
