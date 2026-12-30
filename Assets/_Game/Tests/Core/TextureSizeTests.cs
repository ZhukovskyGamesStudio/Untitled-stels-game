using System.Linq;
using NUnit.Framework;
using Stealth.Player;
using UnityEditor;

namespace Stealth.Tests
{
    /// <summary>The texture size setting: what it skips, its labels; mipmap streaming (P12): its budget, what streams.</summary>
    public class TextureSizeTests
    {
        [Test]
        public void TheSizeSkipsTopLevels()
        {
            Assert.AreEqual(0, TextureSizeRules.Skip(TextureSize.Full));
            Assert.AreEqual(1, TextureSizeRules.Skip(TextureSize.Half));
            Assert.AreEqual(2, TextureSizeRules.Skip(TextureSize.Quarter));
            Assert.AreEqual(TextureSizeRules.Default, TextureSizeRules.Clamp(7), "a stored value out of range: the default");
            Assert.AreEqual(TextureSize.Half, TextureSizeRules.Default, "1K by default: the 2K maps take about 1.8 GB of video memory");
            foreach (TextureSize s in System.Enum.GetValues(typeof(TextureSize)))
                StringAssert.StartsWith("menu.texture_size_", TextureSizeRules.Key(s));
        }
        [Test]
        public void TheStreamingBudgetFollowsTheSize()
        {
            Assert.AreEqual(2048, TextureSizeRules.Budget(TextureSize.Full, 2048));
            Assert.AreEqual(1024, TextureSizeRules.Budget(TextureSize.Half, 2048));
            Assert.AreEqual(512, TextureSizeRules.Budget(TextureSize.Quarter, 2048));
            Assert.AreEqual(64, TextureSizeRules.Budget(TextureSize.Quarter, 100), "never below 64 MB");
        }

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void TheWorldsTexturesStreamButNotTheModelsMaps()
        {
            static TextureImporter[] In(string folder) => AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
                .Select(g => AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(g)) as TextureImporter).Where(i => i != null).ToArray();
            var surfaces = In("Assets/_Game/Art/Textures/Surfaces").Concat(In("Assets/_Game/Art/External/Textures")).Where(i => i.mipmapEnabled && !i.isReadable)
                .Where(i => !(System.IO.Path.GetFileNameWithoutExtension(i.assetPath) is "wear" or "relief")).ToArray(); // (read by world metres: kept whole)
            Assert.Greater(surfaces.Length, 50);
            foreach (var i in surfaces) Assert.IsTrue(i.streamingMipmaps, $"{i.assetPath}: does not stream");
            // (copied whole into the arrays: every level must be on the card)
            foreach (var i in In("Assets/_Game/Art/Textures/Shapes")) Assert.IsFalse(i.streamingMipmaps, $"{i.assetPath}: a model's map streams");
            foreach (var i in In("Assets/_Game/Art/Textures/Screens")) Assert.IsFalse(i.streamingMipmaps, $"{i.assetPath}: a screen's picture streams (a property block: streaming does not see it)");
            var marks = In("Assets/_Game/Art/Textures/Traces");
            Assert.AreEqual(3, marks.Length);
            foreach (var i in marks) Assert.IsTrue(!i.streamingMipmaps && i.ignoreMipmapLimit, $"{i.assetPath}: the marks of use are blurred (streaming, or the texture size setting)");
        }
    }
}
