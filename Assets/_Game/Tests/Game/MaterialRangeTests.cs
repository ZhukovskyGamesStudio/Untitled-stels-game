using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The numbers every surface of the house is given, against what real surfaces keep to (Docs/PbrAssetResearch.md,
    /// reports/PBR material authoring practice.md): a metal is a metal or it is not, and a surface is never one gloss —
    /// the shader's uneven sheen and its shinier fingerprints are on (all four of those terms were at 0 on every material
    /// until 2026-12-12).
    /// </summary>
    public class MaterialRangeTests
    {
        /// <summary>The Stealth/Surface materials the styles' assets use (the folders also hold files no asset names any more).</summary>
        static Material[] Surfaces() =>
            AssetDatabase.GetDependencies(AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Game/Data/Styles" }).Select(AssetDatabase.GUIDToAssetPath).ToArray(), true)
                .Where(p => p.EndsWith(".mat") && (p.StartsWith("Assets/_Game/Data/Styles/Kit/") || p.StartsWith("Assets/_Game/Data/Styles/Surfaces/")))
                .Select(AssetDatabase.LoadAssetAtPath<Material>)
                .Where(m => m != null && m.shader != null && m.shader.name == MaterialGloss.SurfaceShader).ToArray();

        [Test]
        public void AMetalIsAMetalOrItIsNot()
        {
            var surfaces = Surfaces();
            Assert.Greater(surfaces.Length, 500, "the kit's and the surface sets' materials are on Stealth/Surface");
            foreach (var m in surfaces)
            {
                float metal = m.GetFloat("_Metallic");
                Assert.IsTrue(metal < 0.01f || metal > 0.99f, $"{m.name}: metal {metal:0.##} — neither a metal nor not (paint over steel is no metal; bare steel is 1)");
                float under = m.GetFloat("_WearMetal");
                Assert.IsTrue(under < 0.01f || under > 0.99f, $"{m.name}: what shows through its worn edges is metal {under:0.##} — neither a metal nor not");
            }
        }

        [Test]
        public void NoSurfaceIsOneGloss()
        {
            foreach (var m in Surfaces())
            {
                Assert.Greater(m.GetFloat("_SheenVary"), 0.1f, $"{m.name}: one gloss all over (_SheenVary)");
                Assert.Greater(m.GetFloat("_SmudgeSheen"), 0.5f, $"{m.name}: a print on satin paint shows nothing (_SmudgeSheen)");
            }
        }

        [Test]
        public void EveryModelsMaskHasItsOwnSheenPattern()
        {
            var masks = System.IO.Directory.GetFiles("Assets/_Game/Art/Textures/Shapes", "*_m.png").Select(p => p.Replace('\\', '/')).ToArray();
            Assert.Greater(masks.Length, 200, "the models' baked masks");
            foreach (var path in masks.Append("Assets/_Game/Art/Textures/ShapeNeutral/neutral_m.png"))
            {
                // (a PNG's colour type is the 26th byte of the file: 6 is RGBA)
                using var file = System.IO.File.OpenRead(path);
                var head = new byte[26];
                Assert.AreEqual(26, file.Read(head, 0, 26), path);
                Assert.AreEqual(6, head[25], $"{path}: no alpha — the shader reads 1, polished all over (python Tools/Art/shape_story.py after the bake)");
            }
        }
    }
}
