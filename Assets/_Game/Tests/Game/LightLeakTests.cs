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
        static LevelArt Art => TestAssets.LevelArt;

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
            foreach (var name in new[] { "Environment/LampPanel", "Environment/ExitSign", "Props/PropScreen", "Props/LampBulb", "Robots/SensorGlow" })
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
            var prefabs = new List<GameObject> { art.RoomLight, art.BasementLight, art.DeskLamp, art.FloorLamp, art.VendingMachine, art.ExitSign };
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

        /// <summary>
        /// The equipment's working lights (the fume hood's, the film viewer's, the show case's) have no shadows, so they are
        /// short spots aimed down that stay in their piece; and they are a picture only — robots do not see by them.
        /// </summary>
        [Test]
        public void EquipmentLightsAreShortSpotsRobotsDoNotCount()
        {
            // (no lamp where none can be seen: play of 2026-12-11)
            foreach (string name in new[] { "ClinicBench", "MedFridge", "MedicineCabinet" })
                Assert.IsEmpty(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab").GetComponentsInChildren<Light>(true), $"{name}: lit from no source one can see");
            foreach (string name in new[] { "FumeHood", "XrayViewer", "DisplayCase" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");
                Assert.IsNotNull(prefab, name);
                var equipment = prefab.GetComponent<EquipmentLight>();
                Assert.IsNotNull(equipment, $"{name}: its working light");
                var lights = prefab.GetComponentsInChildren<Light>(true);
                CollectionAssert.AreEquivalent(lights, equipment.Lights, $"{name}: every light it has is switched with the room's view");
                Assert.IsNotEmpty(lights, name);
                var box = new Bounds(prefab.transform.position, Vector3.zero);
                foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) box.Encapsulate(r.bounds);
                foreach (var light in lights)
                {
                    Assert.IsNull(light.GetComponent<LightSource>(), $"{name}: robots would see by it");
                    Assert.AreEqual(LightShadows.None, light.shadows, name);
                    Assert.AreEqual(LightType.Spot, light.type, $"{name}: a point light without shadows shines through walls");
                    Assert.LessOrEqual(Vector3.Angle(Vector3.down, light.transform.forward) + light.spotAngle / 2f, 88f, $"{name}: its cone stays under the horizon");
                    Assert.LessOrEqual(light.range, 2f, $"{name}: too long to stay by its piece without shadows");
                    Assert.IsTrue(box.Contains(light.transform.position), $"{name}: the light hangs in the piece itself, at {light.transform.position} of {box}");
                }
            }
        }

        [Test]
        public void EquipmentLightsBurnOnlyForRoomsInViewNearTheEye()
        {
            Assert.IsTrue(EquipmentLight.Lit(true, 9f, false));
            Assert.IsFalse(EquipmentLight.Lit(false, 9f, false), "a room the camera does not see into");
            Assert.IsFalse(EquipmentLight.Lit(true, EquipmentLight.Far * EquipmentLight.Far + 1f, false), "too far to matter");
            Assert.IsFalse(EquipmentLight.Lit(true, 9f, true), "switched off for a comparison");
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
        /// <summary>Things that only decorate (desk monitors, the lamps that give no light, server lights, a vending machine's glass): a faint glow, below the bloom — they must not draw the eye away from what the player can use.</summary>
        public static readonly HashSet<string> DimDecor = new() { "PropScreen", "ScreenStatic", "ScreenNoSignal", "ScreenBoot", "LampBulb", "RackLights", "VendingGlass", "MachineLit", "MachineGlow", "Displays", "MedGlow", "CarGauges" };

        /// <summary>
        /// A see-through material stays out of the screen-space effects (AssetBuilder.NoScreenReflections): drawn into the
        /// depth-normals prepass it stood in for the surface behind it, and SSR/SSAO/bounce lit that surface as if it were
        /// glass; taking SSR it painted the reflection of what lies behind it (blotches through windows, 2026-12-04).
        /// </summary>
        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void SeeThroughMaterialsStayOutOfTheScreenEffects()
        {
            int checkedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Game" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null || mat.renderQueue < (int)RenderQueue.Transparent) continue;
                if (mat.shader.name is not (MaterialGloss.LitShader or MaterialGloss.GlassShader)) continue;
                checkedCount++;
                Assert.IsFalse(mat.GetShaderPassEnabled("DepthNormals"), $"{path} draws into the depth-normals prepass");
                Assert.IsTrue(mat.IsKeywordEnabled("_SCREENSPACEREFLECTIONS_OFF"), $"{path} takes screen-space reflections");
            }
            Assert.Greater(checkedCount, 5, "no see-through Lit materials found: did the shader name change?");
        }

        [Test, Category("Assets")] // (scans the built assets: runs when an asset changed)
        public void MaterialsEitherTakeLightOrReallyGlow()
        {
            var unlitAllowed = new HashSet<string> { "Laser", "LaserCore", "LaserGlow", "GunLaser", "GunDot", "GunFlash", "LampGlow", "Radio", "Stomp", "Window", "Tracer", "FireFlame", "FireSpark" }; // (fire: additive, HDR — it blooms)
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

        /// <summary>
        /// The light settings (play of P46/P47): Low → High as measured, High the budget the bench settled on; "Unlimited"
        /// is the whole atlas less a margin (never past it: the pipeline would shrink every map), and never past the
        /// pipeline's 256 faces or the shadow cache's cells; a light not allowed (too far, an unseen room's) gets nothing.
        /// </summary>
        [Test]
        public void TheLightSettingsShareTheAtlasSafely()
        {
            Assert.AreEqual(LightBudget.Budget, Stealth.Player.LightSettingsRules.Budget(Stealth.Player.LightBudgetLevel.High), 1e-4f, "High is the measured budget");
            Assert.Less(Stealth.Player.LightSettingsRules.Budget(Stealth.Player.LightBudgetLevel.Low), Stealth.Player.LightSettingsRules.Budget(Stealth.Player.LightBudgetLevel.Medium));
            float unlimited = Stealth.Player.LightSettingsRules.Budget(Stealth.Player.LightBudgetLevel.Unlimited);
            Assert.Greater(unlimited, LightBudget.Budget, "more than High");
            Assert.LessOrEqual(unlimited + LightBudget.SmallBudget + 1f, Stealth.Player.LightSettingsRules.AtlasUnits(Stealth.Player.LightSettingsRules.Atlas),
                "with the small share and the flashlight it still fits the atlas");
            Assert.IsTrue(float.IsPositiveInfinity(Stealth.Player.LightSettingsRules.Reach(Stealth.Player.LightReach.Unlimited)));
            Assert.Less(Stealth.Player.LightSettingsRules.Reach(Stealth.Player.LightReach.Near), Stealth.Player.LightSettingsRules.Reach(Stealth.Player.LightReach.Far));
            var on = new bool[10];
            var sharp = new bool[10];
            var costs = Enumerable.Repeat(1.5f, 10).ToList();
            var sharpable = Enumerable.Repeat(true, 10).ToList();

            // the worst case — a hundred room lamps in view: the pipeline's 256 faces and the shadow cache's cells are never
            // passed (past them lamps light through walls)
            var many = Enumerable.Repeat(1.5f, 100).ToList();
            var manySharp = Enumerable.Repeat(true, 100).ToList();
            var faces = Enumerable.Repeat(6, 100).ToList();
            var bigOn = new bool[100];
            var bigSharp = new bool[100];
            LightBudget.Plan(many, manySharp, unlimited, LightBudget.SharpLamps, bigOn, bigSharp, LightBudget.SmallBudget, null,
                faces, Stealth.Player.LightSettingsRules.MaxFaces, Stealth.Player.LightSettingsRules.MaxCacheCells);
            int drawnFaces = 0, cells = 0;
            for (int i = 0; i < 100; i++)
                if (bigOn[i]) { drawnFaces += 6; cells += bigSharp[i] ? 24 : 6; }
            Assert.LessOrEqual(drawnFaces, Stealth.Player.LightSettingsRules.MaxFaces);
            Assert.LessOrEqual(cells, Stealth.Player.LightSettingsRules.MaxCacheCells);
            Assert.LessOrEqual(Stealth.Player.LightSettingsRules.MaxFaces, 256, "URP's own cap (visible lights on PC)");
            Assert.Greater(bigOn.Count(x => x), 20, "still far more lamps than High's eight");
            var allowed = Enumerable.Range(0, 10).Select(i => i % 2 == 0).ToList();
            LightBudget.Plan(costs, sharpable, 100f, 0, on, sharp, 0f, allowed);
            for (int i = 0; i < 10; i++) Assert.AreEqual(allowed[i], on[i], $"lamp {i}: only the allowed ones");
        }

        /// <summary>
        /// A big hall's far lamps and a room seen through a door: the camera's room's first lamps take shadows, then each seen
        /// room's nearest (once in view a moment); what the budget leaves of the camera's room and the seen rooms is lit
        /// without shadows unless its light through a wall would show in a room in view; an unseen room's never.
        /// </summary>
        [Test]
        public void TheCamerasRoomAndTheRoomsItSeesStayLitPastTheBudget()
        {
            var O = LightBudget.Place.Own; var S = LightBudget.Place.Seen; var U = LightBudget.Place.Unseen;
            // in rank order: five of the hall's lamps, the booth's two, a corridor's, the rest of the hall
            var places = new List<LightBudget.Place> { O, O, O, O, O, S, S, U, O };
            var rooms = new List<int> { 1, 1, 1, 1, 1, 2, 2, 3, 1 };
            var lead = Enumerable.Repeat(true, 9).ToList();
            var order = new List<int>();
            LightBudget.Queue(places, rooms, lead, order, 3);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 5, 3, 4, 6, 7, 8 }, order, "three of the hall, the booth's nearest, then the rest as ranked");
            lead[5] = false;
            LightBudget.Queue(places, rooms, lead, order, 3);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 6, 3, 4, 5, 7, 8 }, order, "a lamp that may not lead yet gives way to its room's next");
            lead[6] = false;
            LightBudget.Queue(places, rooms, lead, order, 3);
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }, order, "a room just come into view: the rank as it was");
            LightBudget.Queue(new List<LightBudget.Place> { U, U, U }, new List<int> { -1, -1, -1 }, new List<bool> { true, true, true }, order, 3);
            CollectionAssert.AreEqual(new[] { 0, 1, 2 }, order, "no plan (the sewer), or not room lamps: the order as it was");
            LightBudget.Queue(new List<LightBudget.Place> { O, U, S }, new List<int> { 1, -1, 2 }, new List<bool> { true, true, true }, order, 3, 1);
            CollectionAssert.AreEqual(new[] { 1, 0, 2 }, order, "the player's own flashlight before every lamp");
            // a room at a doorway's edge, in and out of view: its lamp moves up only after a moment in view (LeadAfter), or if it had shadows
            Assert.IsFalse(LightBudget.CanLead(0.2f, false), "just come into view");
            Assert.IsTrue(LightBudget.CanLead(LightBudget.LeadAfter, false), "in view long enough");
            Assert.IsTrue(LightBudget.CanLead(-1f, true), "out of view a moment, its shadows kept");
            Assert.IsFalse(LightBudget.CanLead(-1f, false));

            var queued = new List<LightBudget.Place> { O, O, O, S, O, O, S, U, O }; // (the queue above)
            var clear = new List<bool> { false, false, false, false, false, false, true, true, false };
            var shadowed = new List<bool> { true, true, true, true, true, false, false, false, false };
            var bare = new bool[9];
            clear[5] = true; // (no room in view near it)
            LightBudget.Bare(queued, clear, shadowed, bare);
            CollectionAssert.AreEqual(new[] { false, false, false, false, false, true, true, false, false }, bare,
                "the hall's and the booth's clear lamps without shadows; the unseen room's dark, and a hall lamp by a wall in view");
            LightBudget.Bare(queued, clear, shadowed, bare, 1);
            Assert.AreEqual(1, bare.Count(b => b), "no more than the cap");

            // the light through a wall or a slab: a room in view, not the lamp's own, within reach (3D)
            Bounds Box(float x0, float y0, float z0, float x1, float y1, float z1) { var b = new Bounds(); b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1)); return b; }
            var inView = new List<(int, Bounds)> { (1, Box(0, 0, 0, 20, 6.85f, 12)), (2, Box(20, 0, 0, 26, 2.75f, 6)), (4, Box(0, 4.1f, 12, 6, 6.85f, 18)) };
            const float reach = 9.5f * LightBudget.LeakShare;
            Assert.IsTrue(LightBudget.Leaks(new Vector3(15f, 6.8f, 3f), 1, reach, inView), "a two-storey hall's lamp 5 m across (6.5 m away) from the booth seen through its door");
            Assert.IsFalse(LightBudget.Leaks(new Vector3(6f, 6.8f, 3f), 1, reach, inView), "one far from every other room in view");
            Assert.IsTrue(LightBudget.Leaks(new Vector3(3f, 2.7f, 7f), 1, reach, inView), "a lamp under a room in view a floor up: the slab does not stop it");
            Assert.IsFalse(LightBudget.Leaks(new Vector3(3f, 2.7f, 7f), 3, reach, new List<(int, Bounds)>()), "nothing in view");
            Assert.IsFalse(LightBudget.InView(0f), "drawn by the culling but not reached by the eye's rays: not in view");
            // the live mirror's picture, where no lamp has its shadow: only what cannot light the mirror's room through a wall
            var mirrorRoom = Box(0, 0, 0, 6, 2.75f, 4);
            Assert.IsTrue(LightBudget.LightsMirror(5, new Vector3(3f, 2.7f, 2f), 9.5f, 5, mirrorRoom), "the mirror's own room's lamp");
            Assert.IsFalse(LightBudget.LightsMirror(6, new Vector3(8f, 2.7f, 2f), 9.5f, 5, mirrorRoom), "the next room's lamp, 2 m beyond the wall: it would light the mirror's room through it");
            Assert.IsTrue(LightBudget.LightsMirror(7, new Vector3(20f, 2.7f, 2f), 9.5f, 5, mirrorRoom), "a lamp too far to reach the mirror's room: it lights what the mirror shows of its own");
            Assert.IsFalse(LightBudget.LightsMirror(8, new Vector3(3f, 6.8f, 2f), 9.5f, 5, mirrorRoom), "a lamp of the room a floor up: the slab does not stop it");
            Assert.IsTrue(LightBudget.LightsMirror(-1, new Vector3(8f, 2.7f, 2f), 9.5f, 5, mirrorRoom), "a light of no room (off the plan) is left as it was");
            Assert.IsTrue(LightBudget.InView(0.01f), "reached by the rays");
            Assert.AreEqual(LevelMetrics.WallHeight, LightBudget.BoxOf(new PlanRoom { Floor = 0, Levels = 1, Bounds = new Rect(0, 0, 4, 4) }).max.y, 1e-4f, "a room's box: to the top of its walls");
            Assert.AreEqual(LevelLayout.FloorY(1) + LevelMetrics.WallHeight, LightBudget.BoxOf(new PlanRoom { Floor = 0, Levels = 2, Bounds = new Rect(0, 0, 4, 4) }).max.y, 1e-4f, "a two-storey room's: to its upper walls' top");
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
