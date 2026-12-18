using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The furniture's height map (FurnitureHeights): its size for a house and the shader that draws it.</summary>
    public class FurnitureHeightsTests
    {
        [Test]
        public void AHouseGetsATexelOfFiveCentimetresAndABigOneCoarser()
        {
            var (w, h, texel) = FurnitureHeights.Size(58f, 45f);
            Assert.AreEqual(1160, w);
            Assert.AreEqual(900, h);
            Assert.AreEqual(0.05f, texel, 1e-6f);

            (w, h, texel) = FurnitureHeights.Size(240f, 60f);
            Assert.LessOrEqual(w, FurnitureHeights.MaxSide);
            Assert.Greater(texel, 0.05f);
            // (the map still covers the whole plan)
            Assert.GreaterOrEqual(w * texel, 240f - 1e-3f);
            Assert.GreaterOrEqual(h * texel, 60f - 1e-3f);
        }

        [Test]
        public void TheShaderThatDrawsItIsInThePlayer()
        {
            Assert.IsNotNull(Resources.Load<Shader>("Lighting/HeightBake"), "Resources/Lighting/HeightBake.shader");
        }

        [Test]
        public void ALampIsNotFurnitureThatShades()
        {
            var lamp = new GameObject("lamp");
            lamp.AddComponent<Light>();
            var chair = new GameObject("chair");
            try
            {
                Assert.IsFalse(FurnitureHeights.Shades(lamp));
                Assert.IsTrue(FurnitureHeights.Shades(chair));
            }
            finally { Object.DestroyImmediate(lamp); Object.DestroyImmediate(chair); }
        }
    }
}
