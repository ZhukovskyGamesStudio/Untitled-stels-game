using System.IO;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A lamp's own caster (StillLamps.AnchorName) must never be hidden with its room: the pipeline would give the lamp no
    /// shadow map, and it would light through walls.
    /// </summary>
    public class StillLampAnchorTests
    {
        [Test]
        public void TheRoomCullingTakesNoRendererPastTheAnchorCheck()
        {
            var source = File.ReadAllText("Assets/_Game/Scripts/Level/RoomCulling.cs");
            int from = source.IndexOf("static void Register(", System.StringComparison.Ordinal);
            Assert.Greater(from, 0);
            var rest = source.Substring(from);
            foreach (var list in new[] { "Things.Add(", "s_City.Add(", "s_Below.Add(" })
                foreach (var line in rest.Split('\n'))
                    if (line.Contains(list) && !line.Contains("rooms.Count == 1"))
                        StringAssert.Contains("Hides(r)", line, "asked whether it may be hidden");
            StringAssert.Contains("r.name != StillLamps.AnchorName", rest);
        }

        /// <summary>
        /// A house may hang one kind of lamp only: each must give the standing lamps a caster to copy (2026-12-17: the big lamp's
        /// field was empty, and no standing lamp of a workshop or a flat ever used the shadow cache).
        /// </summary>
        [TestCase("RoomLight")]
        [TestCase("Troffer")]
        [TestCase("TrofferLouvre")]
        [TestCase("TrofferDisc")]
        [TestCase("TrofferBatten")]
        public void EveryCeilingLampHasACasterToCopy(string prefab)
        {
            var lamp = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Level/{prefab}.prefab").GetComponent<RoomLight>();
            var caster = StillLamps.CasterOf(lamp);
            Assert.IsNotNull(caster, prefab);
            var r = caster.GetComponent<MeshRenderer>();
            Assert.IsNotNull(r, prefab);
            Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly, r.shadowCastingMode, prefab);
        }
    }
}
