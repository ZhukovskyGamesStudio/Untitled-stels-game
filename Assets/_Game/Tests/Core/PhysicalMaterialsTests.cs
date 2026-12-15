using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    public class PhysicalMaterialsTests
    {
        static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        static void Near(Color expected, Color actual, float within, string what)
        {
            Assert.AreEqual(expected.r, actual.r, within, what + " r");
            Assert.AreEqual(expected.g, actual.g, within, what + " g");
            Assert.AreEqual(expected.b, actual.b, within, what + " b");
        }

        [Test]
        public void AFinishIsAsSmoothAsItsGlossIsMeasured()
        {
            foreach (string finish in new[] { "ceiling_paint", "plaster_ceiling", "wallpaint", "block_painted", "vinyl", "tile_floor", "terrazzo", "powdercoat", "laminate", "gloss", "wood", "oak" })
            {
                Assert.IsTrue(PhysicalMaterials.Sheen(finish, out float matt, out float glossy), finish);
                Assert.Less(matt, glossy, finish);
                Assert.That(matt, Is.InRange(0.4f, 0.9f), $"{finish}: no clean finish is rougher than a flat ceiling paint");
                Assert.LessOrEqual(glossy, 0.95f, $"{finish}: not a mirror");
                Assert.AreEqual(matt, PhysicalMaterials.Sheen(finish, 0f), 1e-5f, finish);
                Assert.AreEqual(glossy, PhysicalMaterials.Sheen(finish, 1f), 1e-5f, finish);
                Assert.AreEqual((matt + glossy) / 2f, PhysicalMaterials.Sheen(finish, 0.5f), 1e-5f, finish);
            }
            // a wall is glossier than a ceiling, painted steel than a wall, a buffed floor than them all but gloss enamel
            Assert.Less(PhysicalMaterials.Sheen("ceiling_paint", 1f), PhysicalMaterials.Sheen("wallpaint", 0.5f));
            Assert.Less(PhysicalMaterials.Sheen("wallpaint", 1f), PhysicalMaterials.Sheen("powdercoat", 0.5f));
            Assert.Less(PhysicalMaterials.Sheen("vinyl", 1f), PhysicalMaterials.Sheen("gloss", 0.5f));
            Assert.IsFalse(PhysicalMaterials.Sheen("carpet_tile", out _, out _), "nothing is measured of it: its texture's own sheen stays");
            Assert.AreEqual(0f, PhysicalMaterials.Sheen("carpet_tile", 0.5f));
        }

        [Test]
        public void TheUsualSteelGreyIsStainlessSteel() =>
            Near(PhysicalMaterials.Stainless, PhysicalMaterials.MetalF0(Hex("B6BABC")), 0.01f, "a handle");

        [Test]
        public void EveryGreyAPartIsPaintedReflectsLikeARealSteel()
        {
            float last = 0f;
            foreach (string hex in new[] { "5E6062", "6E7276", "8A8D90", "A9ADB0", "B6BABC", "C8CCCE", "D4D7D9", "FFFFFF" })
            {
                var f0 = PhysicalMaterials.MetalF0(Hex(hex));
                float luma = PhysicalMaterials.Luminance(f0);
                Assert.That(luma, Is.InRange(0.55f, 0.75f), $"{hex}: between iron and polished stainless");
                Assert.GreaterOrEqual(luma, last, $"{hex}: a brighter grey is not a darker steel");
                last = luma;
            }
            Near(PhysicalMaterials.Iron, PhysicalMaterials.MetalF0(Hex("5E6062")), 0.001f, "the darkest");
        }

        [Test]
        public void YellowIsBrassSaturatedYellowGoldAndReddishCopper()
        {
            Near(PhysicalMaterials.Brass, PhysicalMaterials.MetalF0(Hex("B08D57")), 0.001f, "a desk's brass pull");
            Near(PhysicalMaterials.Brass, PhysicalMaterials.MetalF0(new Color(0.72f, 0.6f, 0.34f)), 0.001f, "a door's brass number");
            Near(PhysicalMaterials.Gold, PhysicalMaterials.MetalF0(new Color(1f, 0.76f, 0.22f)), 0.001f, "the vault's bars");
            Near(PhysicalMaterials.Gold, PhysicalMaterials.MetalF0(new Color(1f, 0.76f, 0.3f)), 0.001f, "a necklace");
            Near(PhysicalMaterials.Brass, PhysicalMaterials.MetalF0(new Color(0.86f, 0.66f, 0.25f)), 0.001f, "a brass key");
            Near(PhysicalMaterials.Brass, PhysicalMaterials.MetalF0(new Color(0.8f, 0.6f, 0.25f)), 0.001f, "a reactor part's brass");
            Near(PhysicalMaterials.Copper, PhysicalMaterials.MetalF0(new Color(0.72f, 0.42f, 0.24f)), 0.001f, "a copper pipe");
        }

        [Test]
        public void TheColourToPaintAMetalGivesItsReflectanceBack() =>
            Near(PhysicalMaterials.Brass, PhysicalMaterials.Metal(Hex("B08D57")).linear, 0.002f, "brass");

        [Test]
        public void NothingButMetalIsDarkerThanCoalOrLighterThanSnow()
        {
            Assert.AreEqual(PhysicalMaterials.DarkestAlbedo, PhysicalMaterials.Luminance(PhysicalMaterials.Albedo(Color.black).linear), 0.002f, "black");
            Assert.AreEqual(PhysicalMaterials.DarkestAlbedo, PhysicalMaterials.Luminance(PhysicalMaterials.Albedo(Hex("1A1A1C")).linear), 0.002f, "a black cable");
            Assert.AreEqual(PhysicalMaterials.LightestAlbedo, PhysicalMaterials.Luminance(PhysicalMaterials.Albedo(Color.white).linear), 0.004f, "white");
            var blue = PhysicalMaterials.Albedo(new Color(0f, 0f, 0.3f));
            Assert.AreEqual(PhysicalMaterials.DarkestAlbedo, PhysicalMaterials.Luminance(blue.linear), 0.002f, "a dark blue");
            Assert.Greater(blue.b, blue.r, "…still blue");
            Assert.LessOrEqual(Mathf.Max(blue.r, blue.g, blue.b), 1f);
        }

        [Test]
        public void AColourInsideTheLimitsIsLeftAsItIs()
        {
            foreach (string hex in new[] { "2A2A2D", "B23A34", "CFD0CE", "94693F" })
                Assert.AreEqual(Hex(hex), PhysicalMaterials.Albedo(Hex(hex)), hex);
        }
    }
}
