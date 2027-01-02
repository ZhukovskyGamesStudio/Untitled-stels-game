using System.IO;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A model's own baked maps (<see cref="ShapeMaps"/>, <see cref="ShapeLibrary"/>, Tools/Blender/shapebake.py): every
    /// model that has the two pictures is in the library and its props name their slice; the meshes have the second UV
    /// set the pictures were baked over; a mesh merged of many models keeps both.
    /// </summary>
    public class ShapeMapsTests
    {
        [Test]
        public void TheMapsHaveRoomForABigHouseFromTheStart()
        {
            int start = ShapeLibrary.CapacityFor(0);
            Assert.GreaterOrEqual(start, 157 + 20, "the widest house's models (ShapeRoomAudit), the car, the team and the loot: no growth on a drive");
            Assert.AreEqual(start, ShapeLibrary.CapacityFor(start));
            int more = ShapeLibrary.CapacityFor(start + 1);
            Assert.Greater(more, start + 8, "a growth is a long frame: it brings room for many");
            Assert.AreEqual(more, ShapeLibrary.CapacityFor(more), "and is not asked for again before that room is full");
        }

        /// <summary>The arrays are made before the library is in, from constants: the pictures must be what those say, or they are made twice.</summary>
        [Test]
        public void TheRoomMadeAtTheLaunchFitsThePictures()
        {
            var (normal, mask) = (Library.NeutralNormal, Library.NeutralMask);
            Assert.AreEqual((ShapeLibrary.NormalSide, ShapeLibrary.NormalSide, ShapeLibrary.NormalFormat, 12), (normal.width, normal.height, normal.graphicsFormat, normal.mipmapCount));
            Assert.AreEqual((ShapeLibrary.MaskSide, ShapeLibrary.MaskSide, ShapeLibrary.MaskFormat, 11), (mask.width, mask.height, mask.graphicsFormat, mask.mipmapCount));
        }

        const string Textures = "Assets/_Game/Art/Textures/Shapes";

        static ShapeLibrary Library => AssetDatabase.LoadAssetAtPath<ShapeLibrary>("Assets/_Game/Data/ShapeLibrary.asset");

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void TheLibraryListsEveryBakedModelAndItsPicturesFitOneArray()
        {
            if (!Directory.Exists(Textures)) Assert.Ignore("no model has baked maps");
            var library = Library;
            Assert.IsNotNull(library, "no ShapeLibrary (build the assets)");
            var baked = Directory.GetFiles(Textures, "*_n.png").Select(f => Path.GetFileName(f).Replace("_n.png", "")).OrderBy(m => m, System.StringComparer.Ordinal).ToArray();
            CollectionAssert.AreEqual(baked, library.Models, "the library and the folder of pictures differ (build the assets)");
            // (the pictures are loadable content, P27: only their catalogue knows them; the library holds no texture of theirs)
            var content = AssetDatabase.LoadAssetAtPath<ShapeMapsContent>("Assets/_Game/Data/Content/ShapeMaps.asset");
            Assert.IsNotNull(content, "no ShapeMaps catalogue (build the assets)");
            Assert.AreEqual(library.Models.Length, content.Normals.Length);
            Assert.AreEqual(library.Models.Length, content.Masks.Length);
            Texture2D[] Pictures(Unity.Loading.Loadable<Texture2D>[] l) => l.Select(x => x != null ? LoadableObjectIdEditorUtility.LoadableObjectIdToObject(x.LoadableObjectId) as Texture2D : null).ToArray();
            var normals = Pictures(content.Normals);
            foreach (var (pictures, kind, neutral) in new[] { (normals, "normals", library.NeutralNormal), (Pictures(content.Masks), "masks", library.NeutralMask) })
            {
                Assert.IsFalse(pictures.Any(p => p == null), $"a model's {kind} are missing");
                Assert.IsNotNull(neutral, $"no neutral {kind}: a slot would show garbage until its model's arrive");
                Assert.AreEqual((pictures[0].width, pictures[0].format, pictures[0].mipmapCount), (neutral.width, neutral.format, neutral.mipmapCount), $"the neutral {kind} do not fit the array");
                var first = pictures[0];
                foreach (var p in pictures)
                {
                    // (the game copies them into one array block for block: one size, one format)
                    Assert.AreEqual((first.width, first.height, first.format, first.mipmapCount), (p.width, p.height, p.format, p.mipmapCount), $"{p.name}: does not fit the array of {kind}");
                    Assert.IsFalse(((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(p))).sRGBTexture, $"{p.name}: numbers, not colour");
                }
            }
            Assert.AreEqual(TextureFormat.BC5, normals[0].format, "the shader reads the normals' two channels");
        }

        [Test]
        public void TheLibraryKnowsTheMeshesOfEveryBakedModelAndTheyHaveTheSecondUvSet()
        {
            if (!Directory.Exists(Textures)) Assert.Ignore("no model has baked maps");
            var library = Library;
            Assert.AreEqual(library.Meshes.Length, library.Slices.Length);
            var styles = AssetDatabase.LoadAssetAtPath<Stealth.Configs.StyleConfig>("Assets/_Game/Data/Styles/Styles.asset");
            Assert.AreSame(library, styles.Shapes, "the styles' dressing does not know the library: no part would be told its maps");
            var seen = new System.Collections.Generic.HashSet<int>();
            var fileOf = new System.Collections.Generic.Dictionary<int, string>();
            for (int i = 0; i < library.Meshes.Length; i++)
            {
                var mesh = library.Meshes[i];
                Assert.IsNotNull(mesh);
                string model = library.Models[library.Slices[i]];
                string file = AssetDatabase.GetAssetPath(mesh);
                if (file.Contains("/Merged/"))
                {
                    // a prefab's parts merged into one mesh (AssetBuilder.Merge): named after the model whose maps it shows
                    StringAssert.StartsWith($"{model}@", Path.GetFileName(file), $"{mesh.name}: another model's maps");
                    Assert.AreEqual(1, library.Channels[i], $"{mesh.name}: a merged mesh keeps the maps' UVs in its second set");
                    Assert.AreEqual(mesh.vertexCount, mesh.uv2.Length, $"{mesh.name}: no UV set of the maps");
                    continue;
                }
                if (file.Contains("/Props/Looks/"))
                {
                    // a broken piece (PropLooks): what it kept of its kind's own model shows that model's maps
                    Assert.AreEqual(model, PropLooks.BaseName(Path.GetFileNameWithoutExtension(file)), $"{file} {mesh.name}: another model's maps");
                    Assert.AreEqual(library.Slices[i], library.SliceOf(mesh));
                    CheckMapUvs(library, i, mesh, model);
                    continue;
                }
                StringAssert.EndsWith($"/{model}.fbx", file, $"{mesh.name}: another model's maps");
                // (a style's own furniture has the base model's file name and is another model: the base model's maps
                // must not land on its UVs)
                if (fileOf.TryGetValue(library.Slices[i], out string first))
                    Assert.AreEqual(first, file, $"{model}: two different files share the maps baked for one of them");
                else fileOf[library.Slices[i]] = file;
                Assert.AreEqual(library.Slices[i], library.SliceOf(mesh));
                seen.Add(library.Slices[i]);
                CheckMapUvs(library, i, mesh, model);
            }
            Assert.AreEqual(library.Models.Length, seen.Count, "maps baked for a model whose file is not there");
        }

        [Test, Category("Assets")]
        public void WhatABrokenPieceKeptOfItsKindShowsTheKindsMaps()
        {
            if (!Directory.Exists(Textures)) Assert.Ignore("no model has baked maps");
            var library = Library;
            int found = 0;
            foreach (string file in Directory.GetFiles("Assets/_Game/Art/Models/Props/Looks", "*.fbx"))
            {
                int slice = System.Array.IndexOf(library.Models, PropLooks.BaseName(Path.GetFileNameWithoutExtension(file)));
                if (slice < 0) continue;
                foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(file.Replace('\\', '/')).OfType<Mesh>())
                {
                    bool kept = mesh.uv2.Length == mesh.vertexCount;
                    Assert.AreEqual(kept ? slice : -1, library.SliceOf(mesh), $"{file} {mesh.name}: {(kept ? "without its kind's maps" : "maps on what was made anew")}");
                    if (kept) found++;
                }
            }
            Assert.Greater(found, 100, "parts with maps");
        }

        static void CheckMapUvs(ShapeLibrary library, int i, Mesh mesh, string model)
        {
            if (!ShapeMaps.Takes(mesh.name)) return;      // (a screen, a print: never read with the maps)
            var uv = library.Channels[i] == 2 ? mesh.uv3 : mesh.uv2;
            Assert.AreEqual(mesh.vertexCount, uv.Length, $"{model}/{mesh.name}: no UV set of the maps — they would lie on it at random");
            Assert.IsTrue(uv.All(t => t.x > -0.001f && t.x < 1.001f && t.y > -0.001f && t.y < 1.001f), $"{model}/{mesh.name}: its second UV set leaves the picture");
        }

        [Test]
        public void APartIsToldTheMapsOfTheMeshItShowsAndForgetsThemWhenItShowsAnother()
        {
            if (!Directory.Exists(Textures)) Assert.Ignore("no model has baked maps");
            var library = Library;
            var baked = library.Meshes.First(m => ShapeMaps.Takes(m.name));
            var go = new GameObject("Body");
            var filter = go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            var surface = new Material(Shader.Find("Stealth/Surface"));
            var other = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            renderer.sharedMaterials = new[] { surface, other };
            filter.sharedMesh = baked;
            var block = new MaterialPropertyBlock();
            ShapeMaps.Tag(renderer, library);
            Assert.AreEqual(library.SliceOf(baked), ShapeMaps.SliceOf(renderer));
            // (2026-12-01: the renderer's own number, not a property block — a block took it out of the SRP Batcher)
            uint told = renderer.GetShaderUserValue();
            Assert.AreEqual(ShapeLibrary.SlotFor(library.SliceOf(baked)) + 1, (int)(told & 0xFFFF), "its slot (+ 1: zero is nobody's) travels in the renderer's value while it is drawn alone");
            Assert.AreEqual(0u, (told >> 18) & 1u, "not merged");
            renderer.GetPropertyBlock(block, 0);
            Assert.IsTrue(block.isEmpty, "no property block: it would take the part out of the batcher");
            Assert.IsFalse(MeshBatcher.DrawsItself(renderer), "the renderer's own block is not ours to take: it is the sign of a part that draws itself");
            var plain = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up }, triangles = new[] { 0, 1, 2 } };
            filter.sharedMesh = plain;                           // (the style changed: another variant of the model, without maps)
            ShapeMaps.Tag(renderer, library);
            Assert.AreEqual(-1, ShapeMaps.SliceOf(renderer));
            Assert.AreEqual(0u, renderer.GetShaderUserValue(), "the maps of the model it showed before were left on it");
            go.name = "EyeScreen";
            filter.sharedMesh = baked;
            ShapeMaps.Tag(renderer, library);
            Assert.AreEqual(-1, ShapeMaps.SliceOf(renderer), "what glows shows nothing of its shape");
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(plain);
            Object.DestroyImmediate(surface);
            Object.DestroyImmediate(other);
        }

        [Test]
        public void APartThatDrawsItselfStaysOutOfTheMergeWithItsMapsOrWithout()
        {
            // the play of 2026-11-25: with the slice in the renderer's own block, a block "that only names the maps" was
            // let into the merge — and so was every drawer, cabinet door and lamp shade whose block said something else
            if (!Directory.Exists(Textures)) Assert.Ignore("no model has baked maps");
            var library = Library;
            var baked = library.Meshes.First(m => ShapeMaps.Takes(m.name) && MeshBatcher.CanMerge(m));
            var go = new GameObject("BodyDrawer0");
            go.AddComponent<MeshFilter>().sharedMesh = baked;
            var renderer = go.AddComponent<MeshRenderer>();
            var surface = new Material(Shader.Find("Stealth/Surface"));
            renderer.sharedMaterials = Enumerable.Repeat(surface, baked.subMeshCount).ToArray();
            ShapeMaps.Tag(renderer, library);
            Assert.IsTrue(MeshBatcher.CanMerge(renderer, out _), "a still part with maps merges with the furniture round it");
            var block = new MaterialPropertyBlock();
            block.SetFloat("_StorageMoving", 1f);                 // (what Items.Storage puts on its drawers and doors)
            renderer.SetPropertyBlock(block);
            Assert.IsFalse(MeshBatcher.CanMerge(renderer, out _), "a part that moves was merged into the room: it would stand still while the real one moves unseen");
            ShapeMaps.Tag(renderer, library);                    // (the style is applied again)
            Assert.IsFalse(MeshBatcher.CanMerge(renderer, out _), "…after its maps were named again");
            renderer.GetPropertyBlock(block);
            Assert.AreEqual(1f, block.GetFloat("_StorageMoving"), "the renderer's own block is left as it was");
            Assert.AreNotEqual(0u, renderer.GetShaderUserValue(), "…and the maps are named beside it");
            Object.DestroyImmediate(go);
            Object.DestroyImmediate(surface);
        }

        [Test]
        public void TheMovingPartsOfFurnitureThatOpensDrawThemselves([Values("FilePedestal", "FilingCabinet", "Credenza", "Lockers", "Cabinet")] string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");
            Assert.IsNotNull(prefab, name);
            var go = Object.Instantiate(prefab, new Vector3(960f, 0f, 960f), Quaternion.identity);
            try
            {
                var storage = go.GetComponent<Stealth.Items.Storage>();
                Assert.IsNotNull(storage, $"{name} does not open");
                storage.Configure(0);
                ShapeMaps.Tag(go, Library);
                int moving = 0;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                {
                    bool part = false;
                    for (var t = r.transform; t != null && t != go.transform; t = t.parent)
                        part |= t.name.Contains("Door") || t.name.Contains("Drawer");
                    if (!part) continue;
                    moving++;
                    Assert.IsFalse(MeshBatcher.CanMerge(r, out _), $"{name}/{r.name}: a door or a drawer in the merged furniture stands shut while the real one opens");
                }
                Assert.Greater(moving, 0, $"{name}: no doors and no drawers found");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void AMergedMeshKeepsEveryModelsMapsApart()
        {
            // two quads, one with maps (slice 3) and one without, merged: each vertex says whose pictures it reads
            Mesh Quad(bool second)
            {
                var m = new Mesh { vertices = new[] { Vector3.zero, Vector3.right, Vector3.up, new Vector3(1, 1, 0) }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
                m.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
                if (second) m.uv2 = new[] { new Vector2(0.1f, 0.1f), new Vector2(0.2f, 0.1f), new Vector2(0.1f, 0.2f), new Vector2(0.2f, 0.2f) };
                m.RecalculateNormals();
                return m;
            }
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var batcher = new MeshBatcher(Matrix4x4.identity);
            var look = default(BatchLook);
            var a = Quad(true);
            var b = Quad(false);
            batcher.Add(Vector3Int.zero, look, material, a, 0, Matrix4x4.identity, null, null, 3);
            batcher.Add(Vector3Int.zero, look, material, b, 0, Matrix4x4.Translate(Vector3.right * 2f));
            batcher.Add(Vector3Int.zero, look, material, a, 0, Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)), null, null, 3);
            var baked = batcher.Bake();
            Assert.AreEqual(1, baked.Count);
            var mesh = baked[0].Mesh;
            var ids = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(3, ids);
            Assert.AreEqual(12, ids.Count, "every vertex names its maps");
            for (int i = 0; i < 4; i++) Assert.AreEqual(new Vector2(4f, 2f), ids[i], "slice 3, as it stands");
            for (int i = 4; i < 8; i++) Assert.AreEqual(Vector2.zero, ids[i], "no maps of its own");
            for (int i = 8; i < 12; i++) Assert.AreEqual(new Vector2(4f, -2f), ids[i], "slice 3, mirrored: its frame turns over");
            Assert.AreEqual(new Vector2(0.2f, 0.2f), mesh.uv2[3]);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(a);
            Object.DestroyImmediate(b);
        }

        [Test]
        public void TheRenderersNumberCarriesSlotUvSetAndMerge()
        {
            // (ShapeMaps.Pack, read in SurfaceVertex: slot + 1 in bits 0–15, the UV set in 16–17, merged in 18)
            uint v = ShapeMaps.Pack(37, 2, false);
            Assert.AreEqual(37u, v & 0xFFFF);
            Assert.AreEqual(2u, (v >> 16) & 3u, "a part whose maps lie over its third UV set");
            Assert.AreEqual(0u, (v >> 18) & 1u);
            Assert.AreEqual(0u, ShapeMaps.Pack(0, 0, false), "nothing: the material's own values");
            var go = new GameObject("Batch");
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            ShapeMaps.MarkMerged(r);
            Assert.AreEqual(1u, (r.GetShaderUserValue() >> 18) & 1u, "a merged mesh says its vertices name the maps");
            Assert.IsFalse(MeshBatcher.DrawsItself(r), "no property block: the batcher takes it");
            Object.DestroyImmediate(go);
        }

        [Test]
        public void TheSurfaceShaderReadsThem()
        {
            var shader = Shader.Find("Stealth/Surface");
            Assert.IsNotNull(shader);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_ShapeSlice"), 0, "Stealth/Surface has no _ShapeSlice");
            var material = new Material(shader);
            // zero is nobody's: a value that never reached a draw reads as zero, and must not be the first model's maps
            // (drawers and stall doors wore the acoustic panel's relief)
            Assert.AreEqual(0f, material.GetFloat("_ShapeSlice"), "a model without maps of its own is shaded as before");
            string code = System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/SurfaceForward.hlsl");
            StringAssert.Contains("shapeSlice) : 0.0) - 1.0", code, "the shader no longer reads the number as the slice + 1");
            StringAssert.Contains("unity_RendererUserValue", code, "the renderer's own value (ShapeMaps.Pack) is not read");
            foreach (var path in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m != null && m.shader == shader) Assert.LessOrEqual(m.GetFloat("_ShapeSlice"), 0f, $"{path}: a material names maps for everything it paints");
            }
            Object.DestroyImmediate(material);
        }
    }
}
