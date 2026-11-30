using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The style kit's finishes on Stealth/Surface (walls, floors, ceilings, trims): each has the flat mask — without one
    /// the shader reads white and the house is metal — is marked a finish (its wear in world metres, as much as the style
    /// gives), and the drawn style keeps its finishes clean.
    /// </summary>
    public class KitFinishTests
    {
        const string Kit = "Assets/_Game/Data/Styles/Kit";

        const string FlatMask = "Assets/_Game/Art/Textures/Surfaces/flat/mask.png";

        /// <summary>The kit's materials on Stealth/Surface: the finishes, and the scanned and painted ones with maps of their own.</summary>
        static Material[] Surfaces() =>
            AssetDatabase.FindAssets("t:Material", new[] { Kit }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(m => m != null && m.shader != null && m.shader.name == MaterialGloss.SurfaceShader).ToArray();

        /// <summary>The finishes: the kit's materials with no maps of their own (AssetBuilder.StyleKit's KitWear).</summary>
        static Material[] Finishes() => Surfaces().Where(m => m.GetFloat("_Finish") > 0.5f).ToArray();

        [Test]
        public void EveryFinishHasAMaskThatIsNotMetal()
        {
            foreach (var m in Surfaces())
                Assert.NotNull(m.GetTexture("_MetallicGlossMap"), $"{m.name}: no mask — the shader reads white, the surface is metal (python Tools/Art/generate_surfaces.py flat, then the asset build)");
            var finishes = Finishes();
            Assert.Greater(finishes.Length, 60, "the kit's finishes are on Stealth/Surface");
            foreach (var m in finishes)
            {
                var mean = MaterialGloss.Mean(m.GetTexture("_MetallicGlossMap"));
                Assert.Less(mean.r, 0.01f, $"{m.name}: its mask is metal; a finish says so with _Metallic");
                // (a flat finish: unoccluded; one with its own relief — a tile's grout, a brick wall's mortar — is occluded
                // in its joints, as it is)
                if (m.GetTexture("_BumpMap") == null) Assert.Greater(mean.g, 0.99f, $"{m.name}: its mask is occluded");
            }
        }

        [Test]
        public void EveryFinishIsMarkedOne()
        {
            var flat = AssetDatabase.LoadAssetAtPath<Texture2D>(FlatMask);
            Assert.NotNull(flat, FlatMask);
            int flats = 0;
            foreach (var m in Surfaces())
                if (m.GetTexture("_MetallicGlossMap") == flat)
                {
                    flats++;
                    Assert.AreEqual(1f, m.GetFloat("_Finish"), $"{m.name}: _Finish (its wear would be sized by the room's tile, and worn in the drawn style)");
                }
            Assert.Greater(flats, 60, "the kit's finishes wear the flat mask");
        }

        [Test]
        public void OnlyRealisticStylesWearTheirFinishes()
        {
            var config = Resources.Load<GameConfig>(GameConfig.ResourcePath).Styles;
            foreach (var style in config.Styles)
            {
                if (style == null) continue;
                // a drawn style — no room fill, no reflections of the rooms — keeps clean walls
                bool drawn = style.Grade.Probes <= 0f && style.Grade.RoomFill <= 0f;
                if (drawn) Assert.AreEqual(0f, style.World.FinishWear, $"{style.name}: a drawn style's finishes are clean");
            }
            Assert.Greater(config.Default.World.FinishWear, 0f, $"{config.Default.name}: the game's own look wears its finishes");
        }
    }
}
