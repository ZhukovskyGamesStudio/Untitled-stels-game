using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Tests
{
    /// <summary>
    /// Light must not get where it cannot: through walls, slabs and the roof. A closed box without windows is pitch black
    /// inside, whatever shines outside (the moon, a lamp next to it, a lamp on its roof).
    /// </summary>
    public class LightLeakTests
    {
        static LevelArt Art => AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");

        [Test]
        public void WallsSlabsAndTheRoofCastShadows()
        {
            var art = Art;
            foreach (var prefab in new[] { art.WallBlock, art.TrimBlock, art.FloorSlab, art.Roof })
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true))
                    Assert.AreEqual(ShadowCastingMode.TwoSided, r.shadowCastingMode, $"{prefab.name}/{r.name} must block light from both sides");
        }

        [Test]
        public void ClosedDoorsBlockTheNextRoomsLamp()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Level" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var door = prefab.GetComponent<AutoDoor>();
                if (door == null) continue;
                // the leaves (and a hinged door's jambs and head) cast shadows (the builder's own: from both sides, as the wall does)
                var parts = new List<Transform> { door.PanelA, door.PanelB, door.Swing, door.SwingB };
                foreach (var t in prefab.transform) if (((Transform)t).name is "Jamb" or "Head" or "Frame") parts.Add((Transform)t);
                int blocking = 0;
                foreach (var part in parts)
                    if (part != null)
                        foreach (var r in part.GetComponentsInChildren<Renderer>(true))
                            if (r.shadowCastingMode != ShadowCastingMode.Off) blocking++;
                Assert.Greater(blocking, 0, $"{prefab.name}: a closed door lets the next room's lamp through");
                // the leaf model's own body (not the lock panels riding on it, which stay unshadowing): a sliding leaf is the
                // model itself, a hinged one the "Leaf" under its hinge
                Transform LeafOf(Transform hinge) => hinge != null ? hinge.Find("Leaf") : null; // (a Unity null: no ?.)
                foreach (var leaf in new[] { door.PanelA, door.PanelB, LeafOf(door.Swing), LeafOf(door.SwingB) })
                    if (leaf != null)
                        foreach (Transform part in leaf)
                            if (part.name.StartsWith("Body") && part.TryGetComponent<Renderer>(out var r))
                                Assert.AreNotEqual(ShadowCastingMode.Off, r.shadowCastingMode, $"{prefab.name}/{leaf.name}/{part.name} must shut the next room's lamp out");
            }
        }

        [Test]
        public void GlowingThingsReallyGlow()
        {
            foreach (var name in new[] { "Environment/LampPanel", "Environment/ExitSign", "Props/PropScreen", "Props/LampBulb", "Robots/SensorGlow", "Items/Item_0" })
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Game/Art/Materials/{name}.mat");
                Assert.IsTrue(mat.IsKeywordEnabled("_EMISSION"), $"{name}: emission is switched off");
            }
        }

        [Test]
        public void CeilingLampsShineDownAndHaveNoHiddenGeometry()
        {
            var lamp = Art.RoomLight;
            Assert.IsNotNull(lamp.GetComponentInChildren<Light>().cookie, "the cookie keeps the light off the ceiling");
            Assert.AreEqual(1f, LightMath.CookieUpFade(-0.5f), 1e-4f, "down: full light");
            Assert.AreEqual(0f, LightMath.CookieUpFade(0.9f), 1e-4f, "up: none");
            // a soft lamp (a style's choice) sends a share up, onto its own ceiling — with the lamp's shadows, so it stays in the room
            Assert.AreEqual(1f, LightMath.Cookie(-0.5f, LightMath.SoftCeilingShare), 1e-4f);
            Assert.AreEqual(LightMath.SoftCeilingShare, LightMath.Cookie(0.9f, LightMath.SoftCeilingShare), 1e-4f);
            Assert.AreEqual(0f, LightMath.Cookie(0.9f, 0f), 1e-4f);
            var room = lamp.GetComponent<RoomLight>();
            Assert.IsNotNull(room.Cookie, "the plain cookie");
            Assert.IsNotNull(room.SoftCookie, "the soft one");
            Assert.AreNotEqual(LightShadows.None, room.Lamp.shadows, "light sent up must be shadowed: it would cross the slab");
            // A shadow-only renderer still writes depth in Forward+: it hid the glowing panels and the ceiling.
            foreach (var r in lamp.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name == "ShadowAnchor")
                {
                    // (the lamp's own speck for the shadow cache: inside the slab, wholly above the ceiling — it hides nothing seen from the room)
                    float low = r.transform.localPosition.y - r.transform.localScale.y * 0.5f;
                    Assert.Greater(low, 0.005f, "the shadow anchor pokes out of the ceiling");
                    continue;
                }
                Assert.AreNotEqual(ShadowCastingMode.ShadowsOnly, r.shadowCastingMode, $"{r.name}: invisible geometry hides what is behind it");
            }
        }

        [Test]
        public void LampsThatCouldShineThroughAWallCastShadows()
        {
            var art = Art;
            var prefabs = new List<GameObject> { art.RoomLight, art.DeskLamp, art.FloorLamp, art.VendingMachine, art.ExitSign };
            foreach (var prefab in prefabs)
                foreach (var light in prefab.GetComponentsInChildren<Light>(true))
                {
                    if (light.shadows != LightShadows.None) continue;
                    // Unshadowed lights are allowed only as small spots that cannot reach up to the floor above.
                    Assert.AreEqual(LightType.Spot, light.type, $"{prefab.name}: a point light without shadows shines through walls");
                    float upward = 90f - Vector3.Angle(Vector3.down, light.transform.forward) - light.spotAngle / 2f; // < 0: the cone reaches above the horizon
                    float reachUp = upward >= 0f ? 0f : light.range * Mathf.Sin(-upward * Mathf.Deg2Rad);
                    Assert.Less(light.transform.position.y + reachUp, LevelMetrics.FloorHeight, $"{prefab.name}: {light.name} reaches the floor above");
                    Assert.LessOrEqual(light.range, 3f, $"{prefab.name}: {light.name} is too long to stay in its room without shadows");
                }
        }

        [Test]
        public void RobotAndDeviceLightsCastShadows()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs/Robots", "Assets/_Game/Prefabs/Sensors" }))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var light in prefab.GetComponentsInChildren<Light>(true))
                    Assert.AreNotEqual(LightShadows.None, light.shadows, $"{prefab.name}/{light.name} would glow through floors and walls");
            }
        }

        /// <summary>
        /// Every material reacts to light. One that glows must glow for real (HDR emission above the bloom threshold) —
        /// a dim emission just looks like a material that ignores the lamps. Unlit only for effects and the gas behind windows.
        /// </summary>
        /// <summary>Things that only decorate (desk monitors, lamp shades and bulbs, server lights, a vending machine's glass): a faint glow, below the bloom — they must not draw the eye away from what the player can use.</summary>
        public static readonly HashSet<string> DimDecor = new() { "PropScreen", "ScreenStatic", "ScreenNoSignal", "ScreenBoot", "LampShade", "LampBulb", "RackLights", "VendingGlass", "MachineLit", "MachineGlow", "Displays", "MedGlow" };

        /// <summary>
        /// A see-through material stays out of the screen-space effects (AssetBuilder.NoScreenReflections): drawn into the
        /// depth-normals prepass it stood in for the surface behind it, and SSR/SSAO/bounce lit that surface as if it were
        /// glass; taking SSR it painted the reflection of what lies behind it (blotches through windows, 2026-12-04).
        /// </summary>
        [Test]
        public void SeeThroughMaterialsStayOutOfTheScreenEffects()
        {
            int checkedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null || mat.renderQueue < (int)RenderQueue.Transparent) continue;
                if (mat.shader.name != "Universal Render Pipeline/Lit") continue;
                checkedCount++;
                Assert.IsFalse(mat.GetShaderPassEnabled("DepthNormals"), $"{path} draws into the depth-normals prepass");
                Assert.IsTrue(mat.IsKeywordEnabled("_SCREENSPACEREFLECTIONS_OFF"), $"{path} takes screen-space reflections");
            }
            Assert.Greater(checkedCount, 5, "no see-through Lit materials found: did the shader name change?");
        }

        [Test]
        public void MaterialsEitherTakeLightOrReallyGlow()
        {
            var unlitAllowed = new HashSet<string> { "Laser", "LaserSheet", "LaserCore", "LaserGlow", "LampGlow", "Radio", "Stomp", "Window", "Tracer" };
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game/Art/Materials" }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat.shader.name == "Stealth/MarkedXray") continue; // the renderer's see-through-walls overlay, not a surface
                if (mat.shader.name.Contains("Unlit"))
                {
                    Assert.IsTrue(unlitAllowed.Contains(mat.name), $"{mat.name} is unlit: it ignores the lamps");
                    continue;
                }
                if (!mat.HasProperty("_EmissionColor")) continue; // (a shader without emission — Stealth/Surface — cannot glow)
                var e = mat.GetColor("_EmissionColor");
                float glow = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
                bool keyword = mat.IsKeywordEnabled("_EMISSION");
                if (glow <= 0f && !keyword) continue; // takes light, does not glow
                Assert.IsTrue(keyword, $"{mat.name} has an emission colour but _EMISSION is off: it does not glow at all");
                if (DimDecor.Contains(mat.name)) { Assert.Less(glow, 1f, $"{mat.name}: decor glows dimly, never draws the eye"); continue; }
                Assert.GreaterOrEqual(glow, 1f, $"{mat.name} glows dimly: make it bloom or not glow");
            }
        }

        [Test]
        public void OnlyTheNearestLampsThatFitTheShadowAtlasAreDrawn()
        {
            // The camera's own room comes first, however near the lamps seen through its doorways are; unseen rooms last.
            float own = LightBudget.Rank(8f * 8f, true, true), seen = LightBudget.Rank(2f * 2f, true, false), unseen = LightBudget.Rank(1f, false, false);
            Assert.Less(own, seen, "the lamp of the room the camera stands in before a nearer one seen through a doorway");
            Assert.Less(seen, unseen, "a seen room's lamp before an unseen room's");
            Assert.Less(LightBudget.Rank(4f, true, true), LightBudget.Rank(9f, true, true), "within the camera's room: nearest first");
            // by the share of the view: a big room seen whole before a nearer one glimpsed through a door's edge
            Assert.Less(LightBudget.Rank(8f * 8f, true, false, 0.3f), LightBudget.Rank(5f * 5f, true, false, 0.02f), "a room taking much of the view before a nearer sliver");
            Assert.Less(LightBudget.Rank(5f * 5f, true, false, 0.1f), LightBudget.Rank(6f * 6f, true, false, 0.1f), "same share: nearest first");
            Assert.Less(LightBudget.Rank(20f * 20f, false, false, 0.01f), LightBudget.Rank(1f, false, false, 0f), "light through a shut glazed door counts, though the room is not drawn");
            Assert.Less(LightBudget.Rank(30f * 30f, true, false, 0f), LightBudget.Rank(1f, false, false, 0f), "any seen room before an unseen one");
            Assert.Less(LightBudget.Rank(9f * 9f, true, true, 1f), LightBudget.Rank(2f * 2f, true, false, 0.9f), "the camera's own room first, whatever the shares");
            // the queue holds on to what it gave: a shadowed lamp a bit farther stays before a newcomer, a much farther one not
            Assert.Less(LightBudget.Sticky(5.4f * 5.4f, true, false), LightBudget.Sticky(5f * 5f, false, false), "a shadowed lamp keeps its place against one a little nearer");
            Assert.Greater(LightBudget.Sticky(7f * 7f, true, false), LightBudget.Sticky(5f * 5f, false, false), "but not against one much nearer");
            Assert.Less(LightBudget.Sticky(6f * 6f, true, true), LightBudget.Sticky(5f * 5f, true, false), "sharp maps stay with their lamp against one a little nearer");
            // Small lamps must really use low maps, or the budget underestimates them and the atlas overflows.
            var desk = Art.DeskLamp.GetComponentInChildren<Light>();
            var data = new SerializedObject(desk.GetComponent("UniversalAdditionalLightData"));
            Assert.AreEqual(0, data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue, "desk lamp: low shadow tier");
            Assert.AreEqual(1.5f, LightBudget.Cost(LightType.Point, 9.5f), 1e-4f, "a room lamp: six medium maps");
            Assert.Less(LightBudget.Cost(LightType.Spot, 3f), LightBudget.Cost(LightType.Spot, 14f), "a small lamp is cheap");
            var costs = new List<float> { 1.5f, 1.5f, 1.5f, 1.5f, 0.0625f, 1.5f };
            var on = new bool[costs.Count];
            LightBudget.Choose(costs, 5f, on);
            CollectionAssert.AreEqual(new[] { true, true, true, false, true, false }, on, "nearest first; a small one still fits");
            // small lights have their own share: a far robot spot is drawn though the room lamps took the whole budget
            LightBudget.Choose(new List<float> { 1.5f, 1.5f, 1.5f, 0.0625f, 0.25f, 0.25f }, 4.5f, on, small: 0.35f);
            CollectionAssert.AreEqual(new[] { true, true, true, true, true, false }, on.Take(6), "the small share, then nothing left");
            Assert.Less(LightBudget.Budget + LightBudget.SmallBudget, 64f, "spare room in the 8192² atlas (64 maps of 1024²)");
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            Assert.AreEqual(8192, asset.additionalLightsShadowmapResolution, "the atlas the budget is counted in");
        }

        /// <summary>
        /// The room lamps nearest to the camera get sharp shadow maps (a handle's shadow on a cabinet front was a banded
        /// smear at 512²) as long as the atlas has room for them; the rest of the budget goes on as before.
        /// </summary>
        [Test]
        public void TheNearestRoomLampsGetSharpShadowMaps()
        {
            var costs = new List<float> { 0.0625f, 1.5f, 1.5f, 1.5f, 1.5f };
            var sharpable = new List<bool> { false, true, true, true, true };
            var on = new bool[costs.Count];
            var sharp = new bool[costs.Count];
            LightBudget.Plan(costs, sharpable, 44f, 2, on, sharp);
            CollectionAssert.AreEqual(new[] { false, true, true, false, false }, sharp, "the two nearest room lamps, not a small lamp");
            CollectionAssert.AreEqual(new[] { true, true, true, true, true }, on, "everything still drawn");
            // a tight atlas: no sharp map that would push a lamp out — it stays medium
            LightBudget.Plan(costs, sharpable, 8f, 2, on, sharp);
            Assert.IsFalse(sharp[2], "no room for a second sharp one");
            Assert.IsTrue(on[2], "…but it is still drawn, on its medium maps");
            Assert.IsTrue(on[1] && sharp[1], "the nearest: sharp");
        }

        readonly List<GameObject> m_Objects = new();
        List<LightSource> m_Disabled;

        [SetUp]
        public void SetUp()
        {
            m_Disabled = new List<LightSource>(LightSource.All);
            foreach (var o in m_Disabled) o.enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in m_Objects) Object.DestroyImmediate(go);
            m_Objects.Clear();
            foreach (var o in m_Disabled) if (o != null) o.enabled = true;
        }

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            m_Objects.Add(go);
            return go;
        }

        void Wall(Vector3 center, Vector3 size)
        {
            var go = Make("Wall");
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        Light AddLight(Vector3 at, LightType type, Quaternion rotation)
        {
            var go = Make("Light");
            go.transform.SetPositionAndRotation(at, rotation);
            var l = go.AddComponent<Light>();
            l.type = type;
            l.intensity = 3f;
            l.range = 10f;
            l.spotAngle = 150f;
            go.AddComponent<LightSource>();
            return l;
        }

        [Test]
        public void AClosedBoxIsPitchBlackInside()
        {
            // 2 x 2.4 x 2 m box of 20 cm walls on a slab, roof on top.
            Wall(new Vector3(0, 1.2f, 1.1f), new Vector3(2.4f, 2.6f, 0.2f));
            Wall(new Vector3(0, 1.2f, -1.1f), new Vector3(2.4f, 2.6f, 0.2f));
            Wall(new Vector3(1.1f, 1.2f, 0), new Vector3(0.2f, 2.6f, 2.4f));
            Wall(new Vector3(-1.1f, 1.2f, 0), new Vector3(0.2f, 2.6f, 2.4f));
            Wall(new Vector3(0, -0.1f, 0), new Vector3(2.4f, 0.2f, 2.4f));
            Wall(new Vector3(0, 2.5f, 0), new Vector3(2.4f, 0.2f, 2.4f));
            AddLight(new Vector3(0, 10f, 0), LightType.Directional, Quaternion.Euler(50f, 30f, 0f)); // the moon
            AddLight(new Vector3(2f, 1.5f, 0f), LightType.Point, Quaternion.identity);               // a lamp next to the box
            AddLight(new Vector3(0f, 3.2f, 0f), LightType.Spot, Quaternion.Euler(90f, 0f, 0f));      // a lamp on the roof, shining down
            Physics.SyncTransforms();
            var s = new IlluminationSettings { AmbientWeight = 0f }; // the game's ambient is black (checked below); the test scene's is not

            Assert.AreEqual(Color.black, LightMath.NightAmbient, "no light from nowhere");
            foreach (var p in new[] { new Vector3(0, 1.3f, 0), new Vector3(0.8f, 0.2f, 0.8f), new Vector3(-0.8f, 2.2f, -0.8f) })
                Assert.AreEqual(0f, Perception.Illumination(p, s), 1e-5f, $"light inside the box at {p}");
            Assert.Greater(Perception.Illumination(new Vector3(3f, 1.5f, 0f), s), 0.1f, "outside, next to the lamp, it is lit");
        }
    }
}
