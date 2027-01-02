using System.IO;
using System.Linq;
using NUnit.Framework;
using Stealth.Configs;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What things are made of: the surface sets of the houses, the items' surfaces, the printed covers.</summary>
    public class SurfaceTests
    {
        static StyleConfig Styles => GameConfig.Load().Styles;
        static ItemVisuals Visuals => AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");

        static SurfaceSet Set(string name) => AssetDatabase.LoadAssetAtPath<SurfaceSet>($"Assets/_Game/Data/Styles/Surfaces/{name}.asset");

        [Test]
        public void TheSampleHousesWearTheirSurfaces()
        {
            Assert.AreEqual(Set("Clean"), Styles.LookOf(HouseKind.Office).SurfacesFor(ModelFamily.Realistic));
            Assert.AreEqual(Set("Worn"), Styles.LookOf(HouseKind.Abandoned).SurfacesFor(ModelFamily.Realistic));
            Assert.AreEqual(Set("Used"), Styles.LookOf(HouseKind.Garage).SurfacesFor(ModelFamily.Realistic));
            foreach (HouseKind kind in System.Enum.GetValues(typeof(HouseKind)))
                Assert.IsNotNull(Styles.LookOf(kind).SurfacesFor(ModelFamily.Realistic), $"{kind}: its things are still plain colours");
            // used things are scuffed more than kept ones and less than abandoned ones
            var kept = Set("Clean").Materials.First(m => m.From.name == "PropBody").To;
            var used = Set("Used").Materials.First(m => m.From.name == "PropBody").To;
            Assert.Greater(used.GetFloat("_FloorDirt"), kept.GetFloat("_FloorDirt"));
            Assert.Less(used.GetFloat("_FloorDirt"), 0.9f);
            Assert.IsNull(Styles.LookOf(HouseKind.Office).SurfacesFor(ModelFamily.Clean), "the drawn style keeps its drawn colours");
        }

        [Test]
        public void EverySurfaceHasItsRelief([Values("Clean", "Used", "Worn")] string name)
        {
            var set = Set(name);
            Assert.Greater(set.Materials.Length, 25);
            Assert.Greater(set.Parts.Length, 40);
            foreach (var (from, to) in set.Materials.Select(m => (m.From, m.To)).Concat(set.Parts.Select(p => (p.From, p.To))))
            {
                Assert.IsNotNull(from);
                Assert.IsNotNull(to, from.name);
                Assert.IsNotNull(to.GetTexture("_BumpMap"), $"{to.name}: no relief");
                Assert.IsNotNull(to.GetTexture("_MetallicGlossMap"), $"{to.name}: no sheen");
                Assert.AreEqual("Stealth/Surface", to.shader.name, to.name);
                Assert.IsNotNull(to.GetTexture("_WearMap"), $"{to.name}: no wear");
                Assert.IsNotNull(to.GetTexture("_ReliefMap"), $"{to.name}: flat from across the room");
                StringAssert.DoesNotContain("rust", AssetDatabase.GetAssetPath(to.GetTexture("_BaseMap")).ToLowerInvariant(), "wear without rust");
                Assert.IsFalse(from.name is "Wall" or "Floor" or "Ceiling" && set.Materials.Any(m => m.From == from), "the slabs are stretched cubes: no texture fits them");
            }
        }

        [Test]
        public void PaintedWallsAreNotOneFlatColour()
        {
            foreach (var name in new[] { "Real_BeigeWall", "Real_Plaster", "Real_Plaster2", "Paint_White", "Paint_Band", "Real_CeilingTiles" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Data/Styles/Kit/{name}.mat");
                Assert.AreEqual("Stealth/Surface", m.shader.name, name);
                Assert.IsNotNull(m.GetTexture("_BumpMap"), name);
                Assert.Greater(m.GetFloat("_Clouds"), 0f, name);
                Assert.Greater(m.GetFloat("_Relief"), 0f, name);
            }
            // the map of slopes is read as numbers: not a colour texture, not squeezed into blocks
            var relief = (TextureImporter)AssetImporter.GetAtPath("Assets/_Game/Art/Textures/Surfaces/relief.png");
            Assert.IsFalse(relief.sRGBTexture);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, relief.textureCompression);
        }

        [Test]
        public void TheHousesServicesAreMadeOfSomething([Values("Clean", "Used", "Worn")] string name)
        {
            var art = TestAssets.LevelArt;
            foreach (var m in art.UtilityMaterials)
                Assert.IsTrue(Set(name).TryGet(null, m, out _), $"{m.name}: a flat colour");
        }

        [Test]
        public void ASurfaceStandsForOneMaterialOnly([Values("Clean", "Used", "Worn")] string name)
        {
            var set = Set(name);
            foreach (var g in set.Materials.Select(m => (m.From, m.To)).Concat(set.Parts.Select(p => (p.From, p.To))).GroupBy(m => m.To))
                Assert.AreEqual(1, g.Select(m => m.From).Distinct().Count(), $"{g.Key.name}: a change of style could not find the way back");
            foreach (var p in set.Parts)
            {
                Assert.IsTrue(set.TryGet(p.Mesh, p.From, out var to));
                Assert.AreEqual(p.To, to, "a part's own rule comes before its material's");
            }
            var m0 = set.Materials[0];
            Assert.IsTrue(set.TryGet(null, m0.From, out var any));
            Assert.AreEqual(m0.To, any);
            Assert.IsFalse(set.TryGet(null, m0.To, out _), "a surface has no surface");
        }

        [Test]
        public void TheModelsOnScreenHaveUvsForTheSurfaces()
        {
            var realistic = Styles.FamilyOf(ModelFamily.Realistic).Meshes;
            var own = Styles.StyleModels.Where(m => m.Style == Styles.Default).ToArray();
            foreach (var p in Set("Clean").Parts)
            {
                var mesh = p.Mesh;
                var styled = own.Select(m => (m, i: System.Array.IndexOf(m.From, mesh))).FirstOrDefault(x => x.i >= 0);
                int k = System.Array.IndexOf(realistic.From, mesh);
                if (styled.m != null) mesh = styled.m.To[styled.i];
                else if (k >= 0) mesh = realistic.To[k];
                Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0), $"{AssetDatabase.GetAssetPath(mesh)} {mesh.name}");
            }
        }

        [Test]
        public void ItemsAreMadeOfSomething()
        {
            var realistic = Styles.FamilyOf(ModelFamily.Realistic).Materials;
            foreach (var model in Visuals.Models.Where(m => m != null && m.name != "LureSpeakerModel"))
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (r.name.StartsWith("Eye") || m.GetTexture("_BaseMap") != null || m.IsKeywordEnabled("_EMISSION")) continue;
                    int i = System.Array.IndexOf(realistic.From, m);
                    if (m.name is "FlashlightLens" or "MapInk" or "MapPaper") continue; // glass, ink
                    Assert.GreaterOrEqual(i, 0, $"{model.name}/{r.name}: {m.name}");
                    Assert.IsNotNull(realistic.To[i].GetTexture("_BumpMap"), $"{model.name}/{r.name}: {m.name} is flat");
                }
        }

        /// <summary>A thing in the hand fills half the screen: each has its own sheet, where its edges, prints and dirt are, and only what glows or is glass keeps a flat colour.</summary>
        [Test]
        public void EveryThingWearsItsOwnBakedSheet()
        {
            var printed = new[] { "LureSpeakerModel", "BookModel", "MagazineModel", "DiamondModel" }; // covers printed on them, a cut stone
            var worn = new System.Collections.Generic.Dictionary<Material, string>();
            foreach (var model in Visuals.Models.Where(m => m != null && !printed.Contains(m.name)))
            {
                var own = model.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.StartsWith("Eye") && r.name != "AccentLens").Select(r => r.sharedMaterial).Distinct().ToArray();
                Assert.AreEqual(1, own.Length, $"{model.name}: one sheet for all its parts, not {string.Join(", ", own.Select(m => m.name))}");
                foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) Assert.IsNotNull(own[0].GetTexture(map), $"{model.name}: no {map}");
                Assert.IsFalse(worn.TryGetValue(own[0], out var other), $"{model.name} wears the sheet of {other}");
                worn[own[0]] = model.name;
                string maps = AssetDatabase.GetAssetPath(own[0].GetTexture("_BaseMap")).Replace("_base.png", "");
                Assert.AreEqual(TextureImporterType.NormalMap, ((TextureImporter)AssetImporter.GetAtPath(maps + "_normal.png")).textureType, maps);
                Assert.IsFalse(((TextureImporter)AssetImporter.GetAtPath(maps + "_mask.png")).sRGBTexture, $"{maps}: the mask is numbers, not colour");
            }
            Assert.Greater(worn.Count, 60);
        }

        /// <summary>The bunker's furniture and machines each have their own sheet, as the things have; only the shell, the traces of its people and what glows or is glass keep shared materials.</summary>
        [Test]
        public void EveryPieceOfTheBunkerWearsItsOwnBakedSheet()
        {
            // (five of the newcomers' seats have a model and stand nowhere)
            var shared = new System.Text.RegularExpressions.Regex("^bunker_(wall_(blocks|plywood|steel|washroom)|outer_wall|floor|ceiling|front|blast_gate|cubicle_|string_lights|traces_|seat_(bucket|crate|folding|office|stool))");
            var lit = new[] { "Amber", "Screen", "Glow", "Glass", "Print", "Marks", "Oil", "Soot", "Leak" };
            var bare = new System.Collections.Generic.HashSet<string>(AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Art/Models/Sewer/Bunker" })
                .Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g))).Where(n => !shared.IsMatch(n)));
            Assert.Greater(bare.Count, 50);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Level/Sewer/Bunker" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    string model = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(f.sharedMesh));
                    if (!model.StartsWith("bunker_") || shared.IsMatch(model) || lit.Any(p => f.name.StartsWith(p))) continue;
                    var m = f.GetComponent<MeshRenderer>().sharedMaterial;
                    foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) Assert.IsNotNull(m.GetTexture(map), $"{prefab.name}/{model}/{f.name}: no {map}");
                    Assert.AreEqual($"Assets/_Game/Art/Textures/Bunker/{model.Substring("bunker_".Length)}_base.png", AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")), $"{prefab.name}/{f.name}");
                    bare.Remove(model);
                }
            }
            CollectionAssert.IsEmpty(bare, "furniture of the bunker that stands nowhere in its sheet");
        }

        [Test]
        public void TheStunnerIsAThingNotATintedGlowingPiece()
        {
            var model = Visuals.Model(ItemCatalog.Stun);
            Assert.IsNotNull(model);
            var parts = model.GetComponentsInChildren<MeshRenderer>(true);
            Assert.AreEqual(2, parts.Select(r => r.sharedMaterial).Distinct().Count(), "its worn sheet (case, rubber, steel, copper, paint) and the glow");
            foreach (var r in parts)
                Assert.AreEqual(r.name.StartsWith("Eye"), r.sharedMaterial.IsKeywordEnabled("_EMISSION"), r.name);
        }

        [Test]
        public void BooksAndMagazinesArePrinted()
        {
            foreach (var name in new[] { "BookRed", "BookBlue", "BookGreen", "BookOchre", "BookBrown", "BookBlack", "BookCream", "BookTeal", "BookPages", "Printed" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Materials/Props/{name}.mat");
                Assert.IsNotNull(m.GetTexture("_BaseMap"), name);
                foreach (var set in Styles.AllFamilies().Select(c => c.Materials))
                {
                    int i = System.Array.IndexOf(set.From, m);
                    if (i >= 0) Assert.AreEqual(m.GetTexture("_BaseMap"), set.To[i].GetTexture("_BaseMap"), $"{name} in {set.Family}");
                }
            }
            foreach (int shape in new[] { (int)ItemCatalog.Book, ItemCatalog.Radio + 9 })
                Assert.IsTrue(Visuals.Model(shape).GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name.StartsWith("Body") && r.sharedMaterial.GetTexture("_BaseMap") != null),
                    Visuals.Model(shape).name);
            var board = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/NoticeBoard.prefab").GetComponentsInChildren<MeshRenderer>(true).First(r => r.name.StartsWith("Accent"));
            Assert.AreEqual("Sheets", board.sharedMaterial.name);
            Assert.IsNotNull(board.sharedMaterial.GetTexture("_BaseMap"));
            var bookcase = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/TallBookcase.prefab");
            Assert.IsFalse(bookcase.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name.StartsWith("Trim") || r.name.StartsWith("Accent") || r.name == "Book"),
                "the bookcase's boards are bare: real books lie there now and then");
            Assert.IsNotNull(bookcase.GetComponent<PropSpots>(), "a spot for a book on its boards");
        }

        [Test]
        public void LitSurfacesBounceTheirLightInTheDefaultStyleOnly()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var pass = renderer.rendererFeatures.OfType<UnityEngine.Rendering.Universal.FullScreenPassRendererFeature>().FirstOrDefault(f => f.name == "ContactShadows");
            Assert.IsNotNull(pass, "no contact shadow pass on the renderer");
            Assert.IsTrue(pass.isActive);
            Assert.AreEqual("Stealth/ContactShadows", pass.passMaterial.shader.name);
            Assert.AreEqual(UnityEngine.Rendering.Universal.FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents, pass.injectionPoint, "glass and the gas take no contact shadow");
            Assert.IsTrue((pass.requirements & UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Normal) != 0 && (pass.requirements & UnityEngine.Rendering.Universal.ScriptableRenderPassInput.Depth) != 0);
            foreach (var style in Styles.Styles)
            {
                // a room's own lamps fill its shadows: the bounce solved per room (RoomRadiosity)
                if (style.name == "S16_Derelict") Assert.That(style.Grade.RoomGI, Is.InRange(0.3f, 3f), "the default style fills a lit room's shadows");
                else Assert.AreEqual(0f, style.Grade.RoomGI, $"{style.name}: a drawn style has its own shading");
            }
            // (a dark room stays black with it: Stealth → Surface Room Pictures with DARK=1 prints the brightest pixel — 0)
        }
    }
}
