using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.DoorBuilder;
using static Stealth.EditorTools.PropSpotsBuilder;
using static Stealth.EditorTools.LevelPrefabBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's lights of the house (see <see cref="LevelPrefabBuilder"/>): the room lamp with its cookie and shadow, the lamps over doors, the room's reflection probe, what blocks light and what is lit from inside.
    /// </summary>
    public static class LevelLightBuilder
    {
        /// <summary>
        /// A lock lamp over a door on either face of its wall, on the head of the style's casing and proud of it (walls grew
        /// from 20 to 30 cm: at the old depth the lamps were inside the lintel).
        /// </summary>
        internal static Renderer[] OverDoorLamps(GameObject root, float h)
        {
            const float proud = 0.07f; // past the casing's keystone and cornice (4-5 cm)
            return new[] { 1f, -1f }.Select(side => ChamferBox(root.transform, side > 0f ? "LockLampA" : "LockLampB",
                new Vector3(0f, h + 0.1f, side * (LevelMetrics.WallThickness / 2f + proud / 2f)), new Vector3(0.22f, 0.07f, proud), M("LockLamp")).GetComponent<Renderer>()).ToArray();
        }

        /// <summary>
        /// A light that robots take into account (<see cref="LightSource"/>): robots see a player standing in it better.
        /// </summary>
        internal static Light Lamp(Transform parent, string name, Vector3 position, Quaternion rotation, LightType type, Color color, float intensity, float range,
            LightShadows shadows = LightShadows.None, int shadowTier = -1)
        {
            var go = Child(parent, name, position);
            go.transform.localRotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            if (shadows != LightShadows.None)
                ShadowedLight(light, shadowTier >= 0 ? shadowTier : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium);
            go.AddComponent<LightSource>();
            return light;
        }

        /// <summary>
        /// Full-strength soft shadows with a small bias (a larger one for point lights): 30 cm walls and slabs must not let any
        /// light through or under them.
        /// </summary>
        internal static void ShadowedLight(Light light, int tier)
        {
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            // A point light's cube faces see a cabinet front at a grazing angle: with the spots' depth bias its own shadow lay
            // in horizontal bands across every front (look-dev LAMPBIAS: 0.2 keeps all of the light on a locker door). For a
            // 512 px face of a room lamp that is about 1 cm of shift (0.03 was 1.4 mm), far inside 30 cm walls and slabs.
            // URP drops the normal bias of point lights (ShadowUtils.GetShadowBias), so theirs is left at 0.
            bool point = light.type == LightType.Point;
            light.shadowBias = point ? 0.2f : 0.03f;
            light.shadowNormalBias = point ? 0f : 0.2f;
            light.shadowNearPlane = 0.1f;
            // The property setters are play-mode only; the serialized fields are what the asset keeps anyway.
            var data = new SerializedObject(light.GetUniversalAdditionalLightData());
            data.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = tier;
            data.FindProperty("m_UsePipelineSettings").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>The model's renderers do not shadow the lamp inside them.</summary>
        internal static void NoShadows(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// A door's leaf or frame shuts the next room's lamp out like the wall it stands in (both sides): with its shadows off
        /// a closed door let the whole pool of light through. Glass (Eye* parts, a glass material) and lamps stay see-through.
        /// </summary>
        internal static void BlocksLight(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                // (a Glass* part is see-through only in glass: the vehicle door's panes keep its steel)
                bool clear = r.gameObject.name.StartsWith("Eye") || (r.sharedMaterial != null && r.sharedMaterial.name.Contains("Glass"));
                r.shadowCastingMode = clear ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            }
        }

        /// <summary>A room's reflection probe (RoomProbes): the engine takes its cube picture when asked, a face a frame.</summary>
        internal static GameObject BuildRoomProbe()
        {
            var root = new GameObject("RoomProbe");
            var probe = root.AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.boxProjection = true;
            probe.blendDistance = 0f;
            probe.resolution = 128;
            probe.hdr = true;
            probe.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor = Color.black;
            probe.nearClipPlane = 0.05f;
            // (a face of it is a whole render of the house round it: with the lamps' shadows each face cost 25–45 ms —
            // the long frames on entering a room, scenario "spikes". Without shadows a lamp's light reaches past a wall in
            // the reflection only, which is blurred and faint; nearer than 15 m is all a room's reflection shows anyway)
            probe.farClipPlane = 15f;
            probe.shadowDistance = 0f;
            // not the player's own body, the X-ray silhouettes and world-space text
            probe.cullingMask = ~LayerMask.GetMask("OwnBody", "Marked", "MarkedThing", "WorldText", "UI", "TransparentFX");
            root.AddComponent<RoomProbe>().Probe = probe;
            return root;
        }

        internal static GameObject BuildRoomLight()
        {
            var root = new GameObject("RoomLight");
            var panels = new List<Renderer>();
            // A square fixture of two panels in the middle of the ceiling; the light comes out of it.
            foreach (float z in new[] { -0.32f, 0.32f })
            {
                var model = Model("ceiling_lamp");
                model.name = z < 0 ? "PanelA" : "PanelB";
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = new Vector3(0f, 0f, z);
                Paint(model, "LampHousing", "LampHousing", "LampPanel");
                NoShadows(model);
                panels.AddRange(Parts(model, "Eye"));
            }
            // A point light just under the fixture: precise shadows in every direction keep it inside the room.
            // Its cookie lets no light upwards — a recessed panel shines down, so the ceiling around it does not light up
            // as if by nothing. (No invisible geometry: a shadow-only shade still writes depth and hides the panels.)
            var light = Lamp(root.transform, "Lamp", new Vector3(0f, -0.3f, 0f), Quaternion.identity, LightType.Point,
                Color.white, LightMath.RoomIntensity, 9.5f, LightShadows.Soft);
            light.cookie = LampCookie(LampCookiePath, 0f);
            // a speck that only casts, inside the slab over the fixture (2026-12-01, ShadowCache): the pipeline gives a lamp
            // no shadow at all when nothing in its reach casts, and the walls and furniture are the cache's — this keeps
            // the lamp's own shadow map, where what moves is drawn (and the cookie lets nothing up: it shades nothing)
            var anchor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            anchor.name = "ShadowAnchor";
            Object.DestroyImmediate(anchor.GetComponent<Collider>());
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            anchor.transform.localScale = Vector3.one * 0.04f;
            var speck = anchor.GetComponent<MeshRenderer>();
            speck.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{StylesBuilder.StylesDir}/ShadowCaster.mat");
            speck.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            speck.receiveShadows = false;
            anchor.AddComponent<KeepUnmerged>();
            var rl = root.AddComponent<RoomLight>();
            rl.Lamp = light;
            rl.Cookie = light.cookie;
            rl.SoftCookie = LampCookie(SoftLampCookiePath, LightMath.SoftCeilingShare);
            rl.PoolCookie = LampCookie(PoolLampCookiePath, LightMath.SoftCeilingShare, true);
            rl.Panels = panels.ToArray();
            // The soft look (where the style asks: LightSource.CeilingGlow; hidden otherwise): a hot middle just under
            // each diffuser, fading to its edges, and the light the fixture throws on the ceiling round it — glow over
            // the picture, no light cast (the cookie keeps the real light off the ceiling: nothing leaks upstairs).
            Renderer Glow(string name, Vector3 at, Vector2 size)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = name;
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = at;
                q.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // facing down
                q.transform.localScale = new Vector3(size.x, size.y, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = M("LampGlow");
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;
                return r;
            }
            rl.Cores = new[] { Glow("CoreA", new Vector3(0f, -0.082f, -0.32f), new Vector2(1.5f, 0.74f)), Glow("CoreB", new Vector3(0f, -0.082f, 0.32f), new Vector2(1.5f, 0.74f)) };
            rl.Halo = Glow("Halo", new Vector3(0f, -0.012f, 0f), new Vector2(4.4f, 4.4f));
            return root;
        }

        internal const string LampCookiePath = SpritesDir + "/LampCookie.cubemap", SoftLampCookiePath = SpritesDir + "/LampCookieSoft.cubemap",
            PoolLampCookiePath = SpritesDir + "/LampCookiePool.cubemap";

        /// <summary>
        /// Cube cookie of the ceiling lamps: full light downwards and sideways, fading out above the horizon (no light onto
        /// the ceiling it hangs from).
        /// </summary>
        internal static Cubemap LampCookie(string path, float up, bool pool = false)
        {
            var cookie = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (cookie != null && !s_Force) return cookie;
            const int size = 32;
            var cube = new Cubemap(size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            foreach (var face in faces)
            {
                var px = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float dirY = CubeDirection(face, (x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f).normalized.y;
                        float v = pool ? LightMath.PoolCookie(dirY, up) : LightMath.Cookie(dirY, up);
                        px[y * size + x] = new Color(v, v, v, v);
                    }
                cube.SetPixels(px, face);
            }
            cube.Apply();
            if (cookie != null) AssetDatabase.DeleteAsset(path);
            EnsureFolder(SpritesDir);
            AssetDatabase.CreateAsset(cube, path);
            return cube;
        }

        /// <summary>Direction of a cubemap texel (face, s/t in -1..1, t growing down the face — Unity's layout).</summary>
        internal static Vector3 CubeDirection(CubemapFace face, float s, float t) => (face switch
        {
            CubemapFace.PositiveX => new Vector3(1f, -t, -s),
            CubemapFace.NegativeX => new Vector3(-1f, -t, s),
            CubemapFace.PositiveY => new Vector3(s, 1f, t),
            CubemapFace.NegativeY => new Vector3(s, -1f, -t),
            CubemapFace.PositiveZ => new Vector3(s, -t, 1f),
            _ => new Vector3(-s, -t, -1f),
        }).normalized;

        /// <summary>A lamp's shade (its Accent parts) glows by its bulb (the Eye parts): ShadeGlow.</summary>
        internal static void LitFromInside(GameObject lamp)
        {
            var glow = lamp.AddComponent<ShadeGlow>();
            var all = lamp.GetComponentsInChildren<Renderer>();
            glow.Shades = all.Where(r => r.name.StartsWith("Accent")).ToArray();
            glow.Bulbs = all.Where(r => r.name.StartsWith("Eye")).ToArray();
        }
    }
}
