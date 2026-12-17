using System.IO;
using NUnit.Framework;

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
    }
}
