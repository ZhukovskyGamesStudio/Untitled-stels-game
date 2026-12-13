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

        [Test]
        public void InputGoesThroughControls() =>
            Check(DeviceInput, OldDeviceReaders, "Player/Controls.cs",
                "read input through Controls (GameAction), not Keyboard/Mouse/Gamepad.current");

        [Test]
        public void RuntimeObjectsComeFromPrefabs() =>
            Check(BuiltInCode, OldObjectBuilders, null,
                "no new GameObject / AddComponent / CreatePrimitive at runtime: Instantiate a prefab from a field or LevelArt");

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
