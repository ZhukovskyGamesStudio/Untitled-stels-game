using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>What is not a Stealth/Surface under the light the rooms carry: its shader (Stealth/Lit) and the bodies' shade.</summary>
    public class RoomLitTests
    {
        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void EveryOpaqueLitThingReadsItsRoomsLight()
        {
            int ours = 0, layers = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".mat")) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || !MaterialGloss.Plain(m.shader)) continue;
                bool clear = m.renderQueue >= (int)RenderQueue.Transparent;
                // (a see-through layer — a stain, a web — reads the room's light as the surface under it does; glass has a shader of its own, water stays URP's)
                bool layer = clear && MaterialGloss.Layer(m.name);
                Assert.AreEqual(!clear || layer ? MaterialGloss.RoomLitShader : MaterialGloss.Glass(m.name) ? MaterialGloss.GlassShader : MaterialGloss.LitShader, m.shader.name, $"{path} — run the asset build (RoomLitBuilder)");
                // (the shader draws a layer under its coverage by this switch alone: without it a stain is a solid sheet)
                Assert.AreEqual(layer, m.IsKeywordEnabled("_STEALTH_LAYER"), $"{path} — run the asset build (RoomLitBuilder)");
                if (layer)
                {
                    Assert.IsTrue(m.shader.keywordSpace.FindKeyword("_STEALTH_LAYER").isValid, "Stealth/Lit does not know the layers' switch");
                    layers++;
                    Assert.AreEqual((float)BlendMode.One, m.GetFloat("_SrcBlend"), $"{path}: our shader hands a layer's colour out under its coverage");
                    Assert.AreEqual((float)BlendMode.OneMinusSrcAlpha, m.GetFloat("_DstBlend"), path);
                    Assert.AreEqual(0f, m.GetFloat("_ZWrite"), $"{path}: a layer writes no depth");
                }
                else if (!clear)
                {
                    Assert.AreEqual((float)BlendMode.One, m.GetFloat("_SrcBlend"), $"{path}: an opaque thing is not blended");
                    Assert.AreEqual((float)BlendMode.Zero, m.GetFloat("_DstBlend"), path);
                    Assert.AreEqual(1f, m.GetFloat("_ZWrite"), $"{path}: an opaque thing writes depth");
                }
                if (clear) continue;
                ours++;
                Assert.AreEqual(m.IsKeywordEnabled("_ALPHATEST_ON"), m.IsKeywordEnabled("_STEALTH_CUTOUT"), $"{path}: cut out in the depth passes and not in the colour one, or the other way round");
            }
            Assert.Greater(ours, 300, "the materials are not on Stealth/Lit");
            Assert.GreaterOrEqual(layers, 10, "the stains and the web are see-through layers of ours");
        }

        [Test]
        public void TheShaderHoldsAsManyBodiesAsTheGameGivesIt()
        {
            string lighting = System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/SurfaceLighting.hlsl");
            StringAssert.Contains($"#define STEALTH_MAX_BODIES {BodyShades.Max}", lighting);
            StringAssert.Contains($"_StealthBodies[STEALTH_MAX_BODIES * {BodyShades.Stride}]", lighting);
        }

        [Test]
        public void ABodysShadeNeverJumpsFromRoomToRoom()
        {
            Rect hall = new(0f, 0f, 10f, 4f), ward = new(0f, 4f, 10f, 5f);
            var (room, share) = BodyShades.Follow(false, default, 0f, hall, 0.02f);
            Assert.AreEqual(hall, room);
            Assert.AreEqual(0f, share, "it comes up, it does not pop");
            for (int i = 0; i < 100; i++) (room, share) = BodyShades.Follow(true, room, share, hall, 0.02f);
            Assert.AreEqual(1f, share, 1e-4f);
            // through the doorway: out of the first room before it is in the second
            bool crossed = false;
            for (int i = 0; i < 100; i++)
            {
                var was = room;
                float before = share;
                (room, share) = BodyShades.Follow(true, room, share, ward, 0.02f);
                Assert.Less(Mathf.Abs(share - before), 0.2f, "smooth");
                if (room == was) continue;
                crossed = true;
                Assert.AreEqual(0f, share, "dark nowhere while it changes rooms");
            }
            Assert.IsTrue(crossed);
            Assert.AreEqual(ward, room);
            Assert.AreEqual(1f, share, 1e-4f);
        }

        [Test]
        public void ABodyIsPackedAsTheShaderReadsIt()
        {
            var data = new Vector4[BodyShades.Max * BodyShades.Stride];
            var body = new BodyShades.Body { Low = new Vector3(1f, 0.25f, 2f), High = new Vector3(1f, 1.55f, 2f), Radius = 0.25f };
            BodyShades.Pack(data, 2, body, new Rect(0f, 1f, 6f, 4f), 0.5f);
            Assert.AreEqual(new Vector4(1f, 0.25f, 2f, 0.25f), data[6]);
            Assert.AreEqual(new Vector4(1f, 1.55f, 2f, 0.5f), data[7]);
            Assert.AreEqual(new Vector4(0f, 1f, 6f, 5f), data[8]);
        }
    }
}
