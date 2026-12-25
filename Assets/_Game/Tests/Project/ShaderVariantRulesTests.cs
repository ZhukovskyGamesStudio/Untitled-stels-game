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
        [Test]
        public void OnlyTheFogCurvesTheGameNeverSetsAreDropped()
        {
            Assert.IsTrue(ShaderVariantRules.Built(false, false), "no fog, or the game's own");
            Assert.IsFalse(ShaderVariantRules.Built(true, false), "linear fog");
            Assert.IsFalse(ShaderVariantRules.Built(false, true), "exponential fog");
        }

        /// <summary>Nothing in the game or in what builds its scene names a fog curve other than the exponential squared one.</summary>
        [Test]
        public void TheGameSetsNoOtherFogCurve()
        {
            var mode = new Regex(@"\bFogMode\b(?!\.ExponentialSquared\b)");
            var others = new List<string>();
            int files = 0;
            foreach (var folder in new[] { "Assets/_Game/Scripts", "Assets/_Game/Editor/Builders" })
                foreach (var path in Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories))
                {
                    string text = File.ReadAllText(path);
                    if (text.Contains("FogMode")) files++;
                    foreach (Match m in mode.Matches(text)) others.Add($"{path.Replace('\\', '/')}: {text.Substring(m.Index, System.Math.Min(40, text.Length - m.Index)).Split('\n')[0]}");
                }
            Assert.GreaterOrEqual(files, 2, "the game and the scene's builder set the fog curve");
            Assert.IsEmpty(others, "another fog curve needs its shader variants: ShaderVariantRules drops " + ShaderVariantRules.FogLinear + " and " + ShaderVariantRules.FogExp + "\n" + string.Join("\n", others));
        }

        /// <summary>The menu and the boot draw with the fog the scene was saved with (3 — exponential squared).</summary>
        [Test]
        public void TheScenesAreSavedWithTheGamesFogCurve()
        {
            var scenes = Directory.GetFiles("Assets/_Game/Scenes", "*.unity", SearchOption.AllDirectories);
            Assert.IsNotEmpty(scenes);
            foreach (var path in scenes)
                StringAssert.Contains("\n  m_FogMode: 3\n", File.ReadAllText(path).Replace("\r\n", "\n"), path + ": saved with another fog curve — its variants are not built");
        }

        /// <summary>Every variant traced from real runs of the player (the warm-up list) is one the rule builds.</summary>
        [Test]
        public void TheVariantsTracedFromTheGameAreAllBuilt()
        {
            var dropped = new List<string>();
            int count = 0;
            foreach (var line in File.ReadAllLines("Assets/_Game/Data/WarmShaders.txt"))
            {
                var parts = line.Split('\t');
                if (parts.Length != 3) continue;
                count++;
                var on = new HashSet<string>(parts[2].Split(' '));
                if (!ShaderVariantRules.Built(on.Contains(ShaderVariantRules.FogLinear), on.Contains(ShaderVariantRules.FogExp))) dropped.Add(line);
            }
            Assert.Greater(count, 100, "the list of traced variants is there");
            Assert.IsEmpty(dropped, "variants the game drew with and the build would drop:\n" + string.Join("\n", dropped));
        }
    }
}
