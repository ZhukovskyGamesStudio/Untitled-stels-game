using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Game;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The van's terminal and the AI's eye: every line it says has its voice, the eye looks where it is told without rolling over.</summary>
    public class CarTerminalTests
    {
        /// <summary>English always (a language with no voice of its own hears it); another language's lines all of them or none: not half a voice.</summary>
        [Test]
        public void EveryLineTheAiSaysIsVoiced()
        {
            var bank = UnityEditor.AssetDatabase.LoadAssetAtPath<Stealth.Audio.SoundBank>("Assets/_Game/Data/SoundBank.asset");
            var names = new HashSet<string>(bank.AiVoice.Where(c => c != null).Select(c => c.name));
            var lines = System.Enum.GetValues(typeof(CarAiLine)).Cast<CarAiLine>().Where(l => l != CarAiLine.None).ToArray();
            foreach (var line in lines) Assert.IsTrue(names.Contains(CarAiRules.ClipName(line, Language.En)), $"{line}: run python Tools/Audio/generate_voices.py --ai");
            int russian = lines.Count(l => names.Contains(CarAiRules.ClipName(l, Language.Ru)));
            Assert.IsTrue(russian == 0 || russian == lines.Length, $"{russian} Russian lines of {lines.Length}");
        }

        [Test]
        public void TheEyeLooksAtWhomItWatchesAndNeverRollsOver()
        {
            var lens = Vector3.left;
            foreach (var look in new[] { new Vector3(-1f, 0f, 0f), new Vector3(-1f, -0.5f, 1f), new Vector3(-0.3f, -0.8f, -1f), new Vector3(0.4f, -0.4f, -1f) })
            {
                var turn = CarAiEye.Turn(lens, look);
                Assert.Less(Vector3.Angle(turn * lens, look), 0.1f, $"at {look}");
                Assert.AreEqual(0f, (turn * Vector3.Cross(Vector3.up, lens)).y, 1e-3f, $"{look}: level");
            }
            Assert.Less(Vector3.Angle(CarAiEye.Turn(lens, new Vector3(-0.01f, -1f, 0f)) * lens, Vector3.down), 21f, "straight down: as far as its bracket lets it");
            Assert.Greater(Vector3.Angle(CarAiEye.Turn(lens, new Vector3(-0.01f, -1f, 0f)) * lens, Vector3.down), 19f);
            Assert.Less((CarAiEye.Turn(lens, new Vector3(-0.2f, 1f, 0f)) * lens).y, 0.25f, "not up into the ceiling");
        }
    }
}
