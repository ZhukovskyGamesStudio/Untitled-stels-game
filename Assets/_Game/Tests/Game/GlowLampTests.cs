using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>A lamp that is part of a piece of furniture gives real light (<see cref="GlowLamp"/>): a glowing shade alone lit nothing.</summary>
    public class GlowLampTests
    {
        [Test]
        public void TheLightHangsOverWhatGlows()
        {
            var shade = new Bounds(new Vector3(0.1f, 0.87f, 0.08f), new Vector3(0.23f, 0.16f, 0.23f));
            var at = GlowLamp.Above(shade, 0.5f);
            Assert.AreEqual(0.1f, at.x, 1e-4f);
            Assert.AreEqual(0.08f, at.z, 1e-4f);
            Assert.AreEqual(0.95f + 0.5f, at.y, 1e-4f, "over the top of the shade, not in it");
        }

        [Test]
        public void ALampsFaceIsAsBrightAsTheLightItGives()
        {
            // a ward's 0.6 m panel: 0.9 of a lamp's light, 2.26 times that straight down. The floor 2.7 m under it gets
            // shown / d² of it; the face is some sixty times that, as a real panel's is against the floor under it alone
            float panel = CeilingGrid.AreaOf(CeilingFixture.Panel), shown = 0.9f * 2.26f;
            float face = LightMath.FaceGlow(shown, panel);
            Assert.AreEqual(Mathf.PI * shown / panel, face, 1e-4f);
            Assert.That(face / (shown / (2.7f * 2.7f)), Is.InRange(55f, 75f), "a real 600 mm panel: about 3000 cd/m² over a floor it lights with 150 lx");
            Assert.AreEqual(0f, LightMath.FaceGlow(0f, panel), 1e-6f, "an unlit one does not glow");
            Assert.AreEqual(face * 0.3f, LightMath.FaceGlow(shown * 0.3f, panel), 1e-4f, "a dimmed lamp's face falls with its light");
            Assert.Greater(LightMath.FaceGlow(shown, CeilingGrid.AreaOf(CeilingFixture.Disc)), face * 3f, "the same light through a smaller face: a brighter one");
            Assert.Less(LightMath.FaceGlow(shown, CeilingGrid.AreaOf(CeilingFixture.Louvre)), face, "and through a wider one, dimmer");
        }

        [Test]
        public void AFaceSetAsNumbersIsDrawnAtThoseNumbers()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("no graphics device");
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Materials/Environment/LampPanel.mat");
            Assert.NotNull(mat);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var eye = new GameObject("FaceEye", typeof(Camera));
            var target = new RenderTexture(8, 8, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var read = new Texture2D(8, 8, TextureFormat.RGBAFloat, false, true);
            var ambient = (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog);
            try
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                RenderSettings.fog = false;
                quad.transform.position = new Vector3(0f, -500f, 0f);
                var r = quad.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                var want = new Vector4(18f, 9f, 4.5f, 1f);
                GlowMaterials.Show(r, Shader.PropertyToID("_EmissionColor"), want, true);
                var cam = eye.GetComponent<Camera>();
                cam.transform.position = quad.transform.position - Vector3.forward;
                cam.orthographic = true;
                cam.orthographicSize = 0.1f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 5f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
                cam.allowHDR = true;
                cam.targetTexture = target;
                Color Shot()
                {
                    cam.Render();
                    var was = RenderTexture.active;
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                    RenderTexture.active = was;
                    return read.GetPixel(4, 4);
                }
                Shot(); // (the first draw of a variant may come before it is compiled)
                var px = Shot();
                Debug.Log($"[face] set ({want.x}, {want.y}, {want.z}) as numbers: drawn ({px.r:0.00}, {px.g:0.00}, {px.b:0.00})");
                Assert.AreEqual(want.x, px.r, 2f, $"drawn {px.r:0.0}: the face is not drawn at the value set (an [HDR] colour is taken as linear numbers, 2026-12-12)");
                Assert.AreEqual(want.y, px.g, 1.2f);
                Assert.AreEqual(want.z, px.b, 0.8f);
            }
            finally
            {
                (RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.fog) = ambient;
                Object.DestroyImmediate(quad);
                Object.DestroyImmediate(eye);
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(read);
            }
        }

        [Test]
        public void AFixtureShowsThatFace()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/Troffer.prefab");
            Assert.NotNull(prefab, "the panel's prefab (build the assets)");
            var go = Object.Instantiate(prefab);
            try
            {
                var lamp = go.GetComponent<RoomLight>();
                var colour = new Color(1f, 0.94f, 0.85f);
                lamp.Panel(false, 7.5f, 0.3f, 0.5f, false, CeilingGrid.AreaOf(CeilingFixture.Panel));
                lamp.Init(colour, 0.9f, false, 0f, 3, false, colour, 0.9f);
                var source = lamp.Lamp.GetComponent<LightSource>();
                float want = LightMath.FaceGlow(0.9f * LightSource.VisualScale * source.VisualShare, CeilingGrid.AreaOf(CeilingFixture.Panel));
                Assert.IsNotEmpty(lamp.Panels);
                foreach (var p in lamp.Panels)
                {
                    var e = p.sharedMaterial.GetVector("_EmissionColor"); // (set as raw numbers: linear)
                    Assert.IsTrue(p.sharedMaterial.IsKeywordEnabled("_EMISSION"), p.name);
                    Assert.AreEqual(want * colour.linear.g, e.y, want * 0.03f, $"{p.name}: the face is {e.y:0.00}, its light needs {want * colour.linear.g:0.00}");
                    Assert.Greater(e.y, 5f, "a lit panel is far over white: the brightest thing in its room");
                }
                lamp.Init(colour, 0f, false, 0f, 3, false, colour, 0.9f);
                foreach (var p in lamp.Panels)
                    Assert.AreEqual(0f, p.sharedMaterial.GetVector("_EmissionColor").y, 1e-4f, "out: its face is dark");
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>
        /// The ceiling lamps are stepped from one place (<see cref="RoomLight.StepAll"/>, by <see cref="LightBudget"/>), not
        /// each by the engine: a lamp told of a change shows it at the next step, one told of nothing is left as it is, and the
        /// lamp has no Update of its own for the engine to call besides.
        /// </summary>
        [Test]
        public void TheLampsAreSteppedFromOnePlace()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/Troffer.prefab");
            Assert.NotNull(prefab, "the panel's prefab (build the assets)");
            var go = Object.Instantiate(prefab);
            var lamp = go.GetComponent<RoomLight>();
            try
            {
                Color white = new(1f, 0.94f, 0.85f), red = new(1f, 0.2f, 0.1f);
                lamp.Panel(false, 7.5f, 0.3f, 0.5f, false, CeilingGrid.AreaOf(CeilingFixture.Panel));
                lamp.Init(white, 0.9f, false, 0f, -1, false, white, 0.9f);
                Assert.AreEqual(white, lamp.Lamp.color);
                lamp.Recolor(red, red);
                if (!RoomLight.All.Contains(lamp)) RoomLight.All.Add(lamp); // (as enabling it does)
                Assert.AreEqual(white, lamp.Lamp.color, "shown on the lamps' frame, not at once");
                RoomLight.StepAll(1f);
                Assert.AreEqual(red, lamp.Lamp.color, "told: the step shows its new colour");
                lamp.Lamp.color = white; // (nobody's business: nothing told the lamp)
                RoomLight.StepAll(2f);
                RoomLight.StepAll(60f);
                Assert.AreEqual(white, lamp.Lamp.color, "steady and not told of anything: it is not looked at at all");
                RoomLight.RefreshAll();
                RoomLight.StepAll(61f);
                Assert.AreEqual(red, lamp.Lamp.color, "the style dressed the house: every lamp shows itself again");
                const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                Assert.IsNull(typeof(RoomLight).GetMethod("Update", Any), "an Update of its own would step every lamp twice, by the engine");
            }
            finally
            {
                RoomLight.All.Remove(lamp);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ALampThatGivesLightIsBrighterThanWhatItLights()
        {
            foreach (string name in new[] { "DeskLamp", "FloorLamp", "NightTable", "SideTable", "ReadingTable", "SleepPod" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");
                Assert.IsNotNull(prefab, name);
                Assert.IsNotNull(prefab.GetComponentInChildren<Light>(true), $"{name}: no light");
                int glowing = 0;
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.StartsWith("Eye")) continue;
                    var m = r.sharedMaterial;
                    Assert.IsTrue(m.IsKeywordEnabled("_EMISSION") || m.shader.name == "Stealth/Shade", $"{name}/{r.name}: {m.name} does not glow");
                    Assert.GreaterOrEqual(m.GetColor("_EmissionColor").maxColorComponent, 1f, $"{name}/{r.name}: {m.name} glows like dim decor, darker than the pool of light under it");
                    Assert.IsFalse(LightLeakTests.DimDecor.Contains(m.name), $"{name}/{r.name}: wears dim decor's {m.name}");
                    glowing++;
                }
                Assert.Greater(glowing, 0, $"{name}: nothing glows");
                if (name is "NightTable" or "SideTable")
                {
                    var shade = prefab.GetComponent<ShadeGlow>();
                    Assert.IsNotNull(shade, $"{name}: its shade glows evenly, with no bulb in it");
                    Assert.IsNotEmpty(shade.Shades);
                    foreach (var s in shade.Shades) Assert.AreEqual("Stealth/Shade", s.sharedMaterial.shader.name, $"{name}/{s.name}");
                }
            }
        }

        /// <summary>E at a lamp table's lamp (<see cref="TableLamp"/>): out, nothing of it is left — not its light, not its glow, not what robots count.</summary>
        [Test]
        public void ATablesLampIsSwitchedOffAndOnAgain()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/SideTable.prefab");
            var go = Object.Instantiate(prefab, new Vector3(0f, 500f, 0f), Quaternion.Euler(0f, 70f, 0f));
            try
            {
                var lamp = go.GetComponent<TableLamp>();
                Assert.IsNotNull(lamp, "its lamp cannot be switched");
                Assert.AreEqual(UseKind.Lamp, lamp.Kind);
                Assert.AreEqual(0f, lamp.HoldTime, "one press");
                Assert.IsNotNull(lamp.Glow);
                Assert.IsNotNull(lamp.Shade);
                var shade = lamp.Glow.Bulbs[0];
                Assert.IsTrue(shade.bounds.Contains(lamp.Point), "the hand goes to the shade");
                Assert.IsTrue(lamp.On, "a house starts with it lit");
                var block = new MaterialPropertyBlock();
                int emission = Shader.PropertyToID("_EmissionColor");
                Color own = shade.sharedMaterial.GetColor(emission);
                foreach (bool on in new[] { true, false, true })
                {
                    lamp.Show(on);
                    Assert.AreEqual(on, lamp.Glow.Lamp.gameObject.activeInHierarchy, $"on {on}: the light robots count");
                    Assert.AreEqual(on, lamp.Glow.Picture.gameObject.activeInHierarchy, $"on {on}: the light the eye sees");
                    lamp.Glow.Apply(); // (the style's models changed: it stays as it was switched)
                    lamp.Shade.Apply();
                    Assert.AreEqual(on, lamp.Glow.Picture.gameObject.activeInHierarchy, $"on {on}: after the style changed");
                    shade.GetPropertyBlock(block);
                    Assert.AreEqual(on ? own.maxColorComponent : 0f, block.GetColor(emission).maxColorComponent, 0.01f, $"on {on}: the shade's glow");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void FurnitureWithALampOfItsOwnLightsWhatIsUnderIt()
        {
            foreach (string name in new[] { "NightTable", "SideTable", "ReadingTable", "SleepPod" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");
                Assert.IsNotNull(prefab, name);
                var glow = prefab.GetComponent<GlowLamp>();
                Assert.IsNotNull(glow, $"{name}: its lamp glows and lights nothing (no GlowLamp)");
                Assert.IsNotNull(glow.Lamp, $"{name}: no light");
                Assert.IsNotEmpty(glow.Bulbs, $"{name}: nothing glows");
                Assert.IsNotNull(glow.Lamp.GetComponent<LightSource>(), $"{name}: robots must see a player in its light like in any lamp's");
                Assert.AreEqual(LightType.Spot, glow.Lamp.type, $"{name}: a point light shines up through the slab");
                Assert.Greater(Vector3.Dot(glow.Lamp.transform.forward, Vector3.down), 0.99f, $"{name}: the light shines down");
                Assert.Less(glow.Lamp.spotAngle, 170f, $"{name}: nothing of it goes sideways");
                var shade = glow.Bulbs[0].bounds;
                foreach (var b in glow.Bulbs) shade.Encapsulate(b.bounds);
                // the game's light hangs over the shade; a table lamp's light for the eye is in the shade itself (hung over
                // it, the shade's top and the wall above were lit from the air — play of 2026-12-11), dim enough for the
                // table right under it, and robots do not count it a second time
                Assert.Greater(glow.Lamp.transform.position.y, shade.max.y + 0.2f, $"{name}: from the shade itself the game's cone would miss whoever stands by the table");
                Assert.AreEqual(name is "NightTable" or "SideTable", glow.Picture != null, $"{name}: one shade — the eye's light in it");
                if (glow.Picture != null)
                {
                    Assert.IsTrue(shade.Contains(glow.Picture.transform.position), $"{name}: the eye's light is at {glow.Picture.transform.position}, its shade {shade}");
                    Assert.IsNull(glow.Picture.GetComponent<LightSource>(), $"{name}: robots would count the lamp twice");
                    Assert.LessOrEqual(glow.Picture.intensity, 0.5f, $"{name}: in the shade a bright light burns a white disc into the table");
                    Assert.AreNotEqual(LightShadows.None, glow.Picture.shadows, $"{name}: unshadowed it lies on the neighbour's floor");
                    Assert.LessOrEqual(glow.Picture.range, 3f, name);
                    Assert.Greater(Vector3.Dot(glow.Picture.transform.forward, Vector3.down), 0.99f, name);
                    foreach (var b in glow.Bulbs) Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, b.shadowCastingMode, $"{name}: the shade would shadow its own bulb");
                }
                // without shadows it stays small (LightLeakTests: it must not lie on the neighbour's floor); a bigger one is shadowed
                if (glow.Lamp.shadows == LightShadows.None) Assert.LessOrEqual(glow.Lamp.range, 2f, $"{name}: too long to stay in its room without shadows");
                else Assert.LessOrEqual(glow.Lamp.range, 3f, $"{name}: a little lamp, not a ceiling light");
                Assert.Less(glow.Lamp.intensity, 1.3f, $"{name}: dimmer than a desk lamp");
            }
        }
    }
}
