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

        /// <summary>The finishes that are bare metal in their own mask (Tools/Art/generate_finishes.py).</summary>
        static readonly string[] BareMetal = { "corrugated", "diamond_plate", "grating" };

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
                // (bare metal finishes say it texel by texel: a grating's bars are zinc, the void between them is not)
                if (!BareMetal.Contains(SurfaceOf(m)))
                    Assert.Less(mean.r, 0.01f, $"{m.name}: its mask is metal; a finish says so with _Metallic");
                // (a flat finish: unoccluded; one with its own relief — a tile's grout, a brick wall's mortar — is occluded
                // in its joints, as it is)
                if (m.GetTexture("_BumpMap") == null) Assert.Greater(mean.g, 0.99f, $"{m.name}: its mask is occluded");
            }
        }

        /// <summary>The surface a material's maps are of (their folder): "wallpaint", "vinyl"…</summary>
        static string SurfaceOf(Material m)
        {
            var mask = m.GetTexture("_MetallicGlossMap");
            return mask == null ? null : System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(mask)));
        }

        [Test]
        public void WallsFloorsAndCeilingsAreAsGlossyAsRealFinishesAre()
        {
            // (they were what habit makes "matt": walls 0.23–0.44 — a flat ceiling paint — where a wall's paint is 0.5–0.75,
            // plain vinyl and floor tile 0.45–0.52 where the factory's matt wear layer is 0.59)
            int walls = 0, floors = 0, ceilings = 0;
            foreach (var m in Surfaces())
            {
                string surface = SurfaceOf(m);
                bool paint = surface == "wallpaint", ceiling = paint && m.name.Contains("Ceiling");
                if (!PhysicalMaterials.Sheen(ceiling ? "ceiling_paint" : surface, out float matt, out float glossy)) continue;
                float smoothness = MaterialGloss.Of(m).smoothness;
                Assert.That(smoothness, Is.InRange(matt - 0.01f, glossy + 0.01f), $"{m.name} ({(ceiling ? "ceiling paint" : surface)}): as smooth as the finish is sold");
                if (ceiling || surface == "plaster_ceiling") ceilings++;
                else if (paint || surface == "block_painted") walls++;
                else if (surface is "vinyl" or "tile_floor" or "terrazzo") floors++;
                // a wall's paint is glossier seen along the wall, a ceiling's flat paint is not
                if (paint && !ceiling) Assert.That(m.GetFloat("_GrazeSheen"), Is.InRange(0.67f, 0.78f), $"{m.name}: 10–35 gloss units at 85°");
            }
            Assert.Greater(walls, 12, "painted walls");
            Assert.Greater(floors, 8, "vinyl, tile and terrazzo floors");
            Assert.GreaterOrEqual(ceilings, 3, "painted ceilings");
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
            // (the finishes the house looks use have surfaces of their own since 2026-12-13 — RoomFinishTests; the old
            // kit's others, which no look uses, still wear the flat mask)
            Assert.Greater(flats, 30, "the kit's unused finishes wear the flat mask");
        }

        /// <summary>
        /// A floor reflects a fifth to two fifths of the light that falls on it (lighting design counts 0.2; pale vinyl and
        /// terrazzo reach 0.4). The hospital's was 0.66: under any lamp the whole room was one white box — the floor took
        /// most of the lamps' light and sent two thirds of it back at everything (the path traced room, 2026-12-08).
        /// </summary>
        [Test]
        public void NoFloorIsBrighterThanARealOne()
        {
            int floors = 0;
            var bright = new System.Collections.Generic.List<string>();
            foreach (var m in Surfaces())
            {
                if (!new[] { "Floor", "Vinyl", "Terrazzo", "Carpet" }.Any(m.name.Contains)) continue;
                // (polished white stone and glazed white tiles do reflect 0.6: a lobby's and a bathroom's floor, not a ward's)
                if (m.name.Contains("Marble") || m.name.Contains("SmallTiles")) continue;
                // (a bare metal floor — tread plate, grating — has no diffuse colour: its colour is what it mirrors)
                var mask = m.GetTexture("_MetallicGlossMap");
                if (m.GetFloat("_Metallic") > 0.5f || mask != null && MaterialGloss.Mean(mask).r > 0.5f) continue;
                floors++;
                var c = m.GetColor("_BaseColor").linear;
                var map = m.GetTexture("_BaseMap");
                var t = map != null ? MaterialGloss.Mean(map).linear : Color.white;
                float albedo = 0.2126f * c.r * t.r + 0.7152f * c.g * t.g + 0.0722f * c.b * t.b;
                if (albedo >= 0.5f) bright.Add($"{m.name} {albedo:0.00}");
            }
            Assert.IsEmpty(bright, "floors that reflect half the light or more — no vinyl, terrazzo or carpet does (AssetBuilder's Finish: its colour)");
            Assert.Greater(floors, 8, "the kit's floors are named so");
        }

        [Test]
        public void OnlyRealisticStylesWearTheirFinishes()
        {
            var config = GameConfig.Load().Styles;
            foreach (var style in config.Styles)
            {
                if (style == null) continue;
                // a drawn style — no room fill, no reflections of the rooms — keeps clean walls
                bool drawn = style.Grade.Probes <= 0f && style.Grade.RoomFill <= 0f && style.Grade.RoomGI <= 0f;
                if (drawn) Assert.AreEqual(0f, style.World.FinishWear, $"{style.name}: a drawn style's finishes are clean");
            }
            Assert.Greater(config.Default.World.FinishWear, 0f, $"{config.Default.name}: the game's own look wears its finishes");
        }
    }
}
