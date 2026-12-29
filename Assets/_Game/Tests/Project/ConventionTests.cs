using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Stealth.Tests
{
    /// <summary>
    /// One way to do a thing: code an agent reads is the example it copies. A rule with a list of old exceptions — the
    /// list only shrinks: a new file may not join it, and a fixed file must leave it.
    /// </summary>
    public class ConventionTests
    {
        const string Scripts = "Assets/_Game/Scripts";

        static readonly Regex DeviceInput = new(@"\b(Keyboard|Mouse|Gamepad)\.current\b");
        static readonly Regex BuiltInCode = new(@"new\s+GameObject\s*\(|\.AddComponent\s*<|CreatePrimitive\s*\(");
        static readonly Regex AudioDirectorReach = new(@"\bAudioDirector\.Instance\b");

        /// <summary>Files that still read devices directly, from before the rule was checked. Move them onto Controls.</summary>
        static readonly string[] OldDeviceReaders =
        {
            "Dev/DevAutomation.cs",
        };

        /// <summary>Files that still build objects in code, from before the rule was checked. Make them prefabs.</summary>
        static readonly string[] OldObjectBuilders =
        {
            "Dev/Scenarios/LookShotsScenarios.cs", "Dev/Scenarios/MovementScenarios.cs",
        };

        /// <summary>Autopilot checks that count the director's voice lines.</summary>
        static readonly string[] OldAudioDirectorReaders =
        {
            "Dev/Scenarios/DetectScenarios.cs", "Dev/Scenarios/NewBotsScenarios.cs", "Dev/Scenarios/UiExtraScenarios.cs",
        };

        [Test]
        public void SoundGoesThroughSfx() =>
            Check(AudioDirectorReach, OldAudioDirectorReaders, "Audio/Sfx.cs",
                "play, read the bank or the muffle through Sfx, not AudioDirector.Instance");

        /// <summary>The lights robots never count (no LightSource on them): the only ones whose Light is written directly.</summary>
        static readonly string[] UncountedLights =
        {
            "Dev/Scenarios/CeilingScenarios.cs", "Dev/Scenarios/LookShotsScenarios.cs", "Enemies/FieldBeam.cs", "Enemies/SecurityCamera.cs", "Level/CampLight.cs", "Level/ElectricFire.cs", "Level/RoomLight.cs", "Level/RoomProbe.cs", "Player/Parts/PlayerHand.cs",
        };

        [Test]
        public void ALightsStrengthIsSetThroughLightSource() =>
            Check(new Regex(@"\.intensity\s*[*+\-/]?=[^=]"), UncountedLights, "Level/LightSource.cs",
                "set a light's strength with LightSource.Set / SetIntensity: nothing looks at the lights every frame to draw them with the style's scale");

        [Test]
        public void InputGoesThroughControls() =>
            Check(DeviceInput, OldDeviceReaders, "Player/Controls.cs",
                "read input through Controls (GameAction), not Keyboard/Mouse/Gamepad.current");

        [Test]
        public void RuntimeObjectsComeFromPrefabs() =>
            Check(BuiltInCode, OldObjectBuilders, null,
                "no new GameObject / AddComponent / CreatePrimitive at runtime: Instantiate a prefab from a field or LevelArt");

        [Test]
        public void FloorMeasuresComeFromFlatMath()
        {
            var copy = new Regex(@"^\s*(?:private\s+)?static\s+float\s+(?:Flat\w*|YawOf|Smooth)\s*\(", RegexOptions.Multiline);
            var breaking = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .Where(f => copy.IsMatch(File.ReadAllText(f))).Select(Path.GetFileName).ToArray();
            Assert.IsEmpty(breaking, "a private copy of a floor distance, a yaw or a smoothstep: use FlatMath and Mathf.SmoothStep");
        }

        [Test]
        public void RaysTakeTheirMaskFromLevelMetrics()
        {
            var own = new Regex(@"~0\s*[,;)]|~\(1 << (?:2\b|[\w.]*CeilingLayer)|DefaultRaycastLayers|Physics\.AllLayers");
            var breaking = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/Dev/") && Path.GetFileName(f) != "LevelMetrics.cs")
                .Where(f => File.ReadLines(f).Any(l => !l.TrimStart().StartsWith("//") && own.IsMatch(l))).Select(Path.GetFileName).ToArray();
            Assert.IsEmpty(breaking, "a layer mask of its own: say what the ray is with LevelMetrics.LightMask, SightMask, SolidMask or SolidAndCeilingMask (an open door's leaf stops a look, not a body)");
        }

        [Test]
        public void TheAutopilotIsInItsOwnNamespace()
        {
            var game = Directory.GetFiles($"{Scripts}/Dev", "*.cs", SearchOption.AllDirectories)
                .Where(f => !Regex.IsMatch(File.ReadAllText(f), @"^namespace Stealth\.Dev\b", RegexOptions.Multiline))
                .Select(Path.GetFileName).ToArray();
            Assert.IsEmpty(game, "the autopilot (Scripts/Dev) is namespace Stealth.Dev: in Stealth.Game it reads as the game's own code");
        }

        [Test]
        public void TestsTakeSharedAssetsFromTestAssets()
        {
            const string tests = "Assets/_Game/Tests";
            var spelled = new Regex(@"LoadAssetAtPath<\w+>\(""Assets/_Game/(Data/LevelArt\.asset|Prefabs/Player/Player\.prefab)""\)");
            var breaking = Directory.GetFiles(tests, "*.cs", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/'))
                .Where(f => !f.EndsWith("/Game/TestAssets.cs") && spelled.IsMatch(File.ReadAllText(f)))
                .ToArray();
            Assert.IsEmpty(breaking, "take the level art and the player prefab from TestAssets, not by their path");
        }

        [Test]
        public void TestNamesAreSentencesWithoutUnderscores()
        {
            var underscored = new Regex(@"\[Test(Case[^\]]*)?\]\s*(?:\[[^\]]*\]\s*)*public\s+(?:static\s+)?(?:void|IEnumerator)\s+(\w*_\w*)\s*\(");
            var breaking = Directory.GetFiles("Assets/_Game/Tests", "*.cs", SearchOption.AllDirectories)
                .SelectMany(f => underscored.Matches(File.ReadAllText(f)).Select(m => $"{Path.GetFileName(f)}: {m.Groups[2].Value}"))
                .ToArray();
            Assert.IsEmpty(breaking, "a test's name is one PascalCase sentence (WhatHappensWhen…), no underscores");
        }

        /// <summary>
        /// Every Update, LateUpdate and FixedUpdate of the game opens with its own marker (the autopilot aside): a long frame in
        /// a development player's [Perf] log names the component that took it. Profiler.BeginSample is not used — the
        /// recorders that write the log never see it (2026-12-21: a 266 ms frame of the scripts' Update had no name). A part of a
        /// method is an Auto scope too, not a marker's Begin/End: those are compiled only where ENABLE_PROFILER is, and the
        /// development player's log never had one of them (2026-12-21: LightBudget's, the manager's and the player's parts).
        /// </summary>
        [Test]
        public void EveryFrameMethodCarriesItsMarker()
        {
            var frame = new Regex(@"void (Update|LateUpdate|FixedUpdate)\(\)(?!\s*\{\s*using var frameMark = s_\1Mark\.Auto\(\);)");
            var part = new Regex(@"\bs_\w+\.(Begin|End)\(\)");
            var breaking = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Replace('\\', '/').Contains("/Dev/"))
                .Where(f => frame.IsMatch(File.ReadAllText(f)) || File.ReadAllText(f).Contains("Profiler.BeginSample") || part.IsMatch(File.ReadAllText(f)))
                .Select(Path.GetFileName).ToArray();
            Assert.IsEmpty(breaking, "open a frame method with its marker: static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new(\"<Class>.Update\"); " +
                "then `using var frameMark = s_UpdateMark.Auto();` first in it; a part of a method is `var partMark = s_PartMark.Auto();` … `partMark.Dispose();` (or a using block), never a marker's Begin/End or Profiler.BeginSample");
        }

        static void Check(Regex rule, string[] old, string home, string message)
        {
            var breaking = Directory.GetFiles(Scripts, "*.cs", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/').Substring(Scripts.Length + 1))
                .Where(f => f != home && rule.IsMatch(File.ReadAllText(Path.Combine(Scripts, f))))
                .ToArray();
            Assert.IsEmpty(breaking.Except(old).ToArray(), message);
            Assert.IsEmpty(old.Except(breaking).ToArray(), "fixed: take these files off the list of old exceptions");
        }
    }
}
