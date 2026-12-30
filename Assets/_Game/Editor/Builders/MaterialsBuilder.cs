using Stealth.Items;
using Stealth.Level;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Stealth.EditorTools.AssetBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's materials (see <see cref="AssetBuilder"/>): BuildMaterials, BuildSprites.
    /// </summary>
    public static class MaterialsBuilder
    {
        internal static readonly Dictionary<string, Material> Mats = new();

        /// <summary>A hospital's accents on its wards' furniture (AccentParts), in the order of its finishes (HospitalProfile.FinishOf).</summary>
        internal static readonly string[] HouseAccentNames = { "Blue", "Sand", "Sage", "Claret", "Teal" };
        static readonly Color[] AccentCloth = { new(0.52f, 0.64f, 0.75f), new(0.76f, 0.69f, 0.57f), new(0.62f, 0.7f, 0.58f), new(0.7f, 0.5f, 0.5f), new(0.5f, 0.69f, 0.69f) };
        static readonly Color[] AccentPlastic = { new(0.25f, 0.42f, 0.6f), new(0.66f, 0.55f, 0.38f), new(0.42f, 0.54f, 0.4f), new(0.52f, 0.25f, 0.27f), new(0.22f, 0.5f, 0.51f) };
        static readonly Color[] AccentVinyl = { new(0.22f, 0.35f, 0.5f), new(0.55f, 0.44f, 0.3f), new(0.35f, 0.45f, 0.34f), new(0.44f, 0.21f, 0.23f), new(0.18f, 0.41f, 0.42f) };

        internal static Material M(string name) =>
            Mats.TryGetValue(name, out var m) ? m : throw new KeyNotFoundException($"Material {name} is not registered in BuildMaterials");

        internal static Material Mat(string category, string name, Color color, Color? emission = null, bool unlit = false, float smoothness = 0.25f)
        {
            var dir = $"{MaterialsDir}/{category}";
            var path = $"{dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Mats[name] = mat;
            if (mat != null && !s_Force) return mat;

            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (mat == null)
            {
                EnsureFolder(dir);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", color);
            if (!unlit) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                mat.SetColor("_EmissionColor", emission.Value);
                // Not "None": URP's material validation reads None as "emission is black" and switches _EMISSION off on import —
                // nothing ever glowed. Baked-emissive keeps the keyword (there is no lightmap baking, so it costs nothing).
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission | MaterialGlobalIlluminationFlags.RealtimeDirectEmission; // (URP 17.7: _EMISSION follows RealtimeDirectEmission)
                mat.EnableKeyword("_EMISSION");
            }
            else
            {
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                mat.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(mat);
            Mats[name] = mat;
            return mat;
        }

        /// <summary>A see-through glow (laser sheets): transparent, additive, both sides, no depth write.</summary>
        internal static void Additive(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 2f); // additive
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            NoScreenReflections(mat);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>The colour of every laser: as red as the picture can show it (Stealth/Beam says how bright that is).</summary>
        internal static Color LaserRed(float brightness, float alpha) => new(brightness, 0f, 0.02f * brightness, alpha);

        /// <summary>A laser's material (Stealth/Beam); <paramref name="solid"/>: a thread or a lens, not a haze or a sheet.</summary>
        internal static Material Beam(Material mat, string sprite = null, bool solid = false)
        {
            mat.shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Art/Shaders/Beam.shader");
            if (sprite != null) mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpritesDir}/{sprite}.png"));
            mat.SetFloat("_ZWrite", solid ? 1f : 0f);
            mat.SetFloat("_Cull", (float)(solid ? UnityEngine.Rendering.CullMode.Back : UnityEngine.Rendering.CullMode.Off));
            mat.renderQueue = -1; // (the shader's: transparent)
            mat.shaderKeywords = System.Array.Empty<string>();
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Real glass on URP Lit (2026-12-13). Clear float glass has no colour of its own: what one sees on it is the room it
        /// mirrors — about 4 % head-on per face, rising towards a mirror at grazing angles — and what lies behind it,
        /// ~8 % darker. So: premultiplied blending ("preserve specular": the reflection is kept whole, only the tiny diffuse
        /// share is faded), a near-black colour, alpha = what it takes from the view behind (reflection loss plus dust),
        /// perfectly smooth, the room's probe reflection on. No point highlights: on a flat mirror a lamp is a small image of
        /// the fixture, which the room's probe carries; URP's point highlight drew a hot pin the bloom blew into a sphere
        /// (playtest). At night a window is a dark mirror of its room, as it is.
        /// </summary>
        /// <param name="tint">The glass's own colour in what it scatters (dust, haze, the edge's green).</param>
        /// <param name="alpha">How much of the view behind it it takes: 0.08 clean float glass, more for dirty or tinted.</param>
        internal static void Glass(Material m, Color tint, float alpha, float smoothness = 0.97f, bool highlights = false)
        {
            m.shader = Shader.Find("Universal Render Pipeline/Lit");
            foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap", "_EmissionMap" }) if (m.HasProperty(map)) m.SetTexture(map, null);
            foreach (var k in new[] { "_NORMALMAP", "_METALLICSPECGLOSSMAP", "_OCCLUSIONMAP", "_EMISSION", "_ALPHATEST_ON" }) m.DisableKeyword(k);
            m.SetColor("_EmissionColor", Color.black);
            m.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, alpha));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_AlphaClip", 0f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetFloat("_EnvironmentReflections", 1f);
            m.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetFloat("_SpecularHighlights", highlights ? 1f : 0f);
            if (highlights) m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); else m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            NoScreenReflections(m);
            // (no shadow and no depth of its own, as URP's validation sets for a transparent — said here, since a material
            // made in code is validated while it is still opaque)
            m.SetShaderPassEnabled("ShadowCaster", false);
            m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// Glass's shine from a map (alpha: smoothness, red: metallic 0) laid once over a pane: UV in metres (the models' box
        /// projection) times <paramref name="st"/> xy plus zw. Missing map: the glass stays evenly smooth.
        /// </summary>
        static void Smudged(Material m, string path, Vector4 st)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (map == null) { Debug.LogWarning($"[Builder] no {path}: the glass stays clean"); return; }
            m.SetTexture("_MetallicGlossMap", map);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetFloat("_Smoothness", 1f);                       // (URP multiplies the map's alpha by it)
            m.SetTextureScale("_BaseMap", new Vector2(st.x, st.y));
            m.SetTextureOffset("_BaseMap", new Vector2(st.z, st.w));
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// What lies on a pane that is used and wiped (alpha: what it takes of the view behind, colour: what it throws back
        /// of that; Tools/Art/generate_surfaces.py film), a tile <paramref name="metres"/> wide (the models' UVs are metres).
        /// Clean glass is seen only by what it mirrors: from a standing eye a cabinet's door mirrors the far wall's foot and
        /// the floor, and looked like no glass at all (a playtest, 2026-12-27). Missing picture: the glass stays clean.
        /// </summary>
        static void Film(Material m, string path, float metres)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (map == null) { Debug.LogWarning($"[Builder] no {path}: the glass stays clean"); return; }
            m.SetTexture("_BaseMap", map);
            m.SetTextureScale("_BaseMap", Vector2.one / metres);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
        }

        /// <summary>Lit glass you see through (balustrades): transparent, alpha-blended, both sides, no depth write.</summary>
        internal static void Translucent(Material mat)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f); // alpha
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            NoScreenReflections(mat);
            EditorUtility.SetDirty(mat);
        }

        internal static void BuildMaterials()
        {
            const string env = "Environment", props = "Props", robots = "Robots", fx = "FX";
            Mat(env, "Wall", new Color(0.78f, 0.77f, 0.72f));
            WayfindingBuilder.BuildMaterials();
            Mat(env, "Floor", new Color(0.30f, 0.32f, 0.35f), smoothness: 0.45f);
            Mat(env, "Ceiling", new Color(0.86f, 0.86f, 0.84f));
            Mat(env, "OutsideGround", new Color(0.24f, 0.29f, 0.22f));
            Mat(env, "DoorFrame", new Color(0.45f, 0.38f, 0.30f));
            Mat(env, "Door", new Color(0.55f, 0.68f, 0.75f), smoothness: 0.85f);
            // The glass shows the gas pressed against it (like the fog itself it is not lit by anything).
            Mat(env, "Window", LightMath.GasFog * 0.45f, unlit: true);
            Mat(env, "WindowFrame", new Color(0.88f, 0.88f, 0.86f), smoothness: 0.5f);
            Mat(env, "Blinds", new Color(0.82f, 0.8f, 0.72f), smoothness: 0.3f);
            Mat(env, "Hatch", new Color(0.32f, 0.32f, 0.33f), smoothness: 0.6f);
            Mat(env, "HatchRing", new Color(1f, 0.8f, 0.1f), new Color(2.4f, 1.8f, 0.15f));
            Mat(env, "PlateSeam", new Color(0.05f, 0.05f, 0.055f), smoothness: 0.1f); // the joints of a pressure plate in the floor
            Mat(env, "LockLamp", new Color(1f, 0.15f, 0.1f), new Color(2.4f, 0.3f, 0.2f));

            Mat(env, "LampHousing", new Color(0.82f, 0.83f, 0.85f), smoothness: 0.5f);
            Mat(env, "LampPanel", new Color(0.78f, 0.77f, 0.74f), new Color(2.2f, 2.1f, 1.9f), smoothness: 0.5f); // (0.62 until 2026-12-12: unlit panels read as dark stickers on the ceiling) // (an opal diffuser with nothing lit behind it is grey: a dead panel is not a white tile)
            Mat(env, "ExitSign", new Color(0.1f, 0.75f, 0.3f), new Color(0.15f, 2.2f, 0.55f));
            Mat(env, "ExitSignMark", new Color(0.95f, 1f, 0.95f), new Color(1.3f, 1.4f, 1.3f));
            // A lamp that gives light is as bright as that light needs (2026-12-12): a cloth shade over a bulb shows some
            // 300-400 cd/m² (1.5-2 here: 1 is about 200). The lamp's own Light already puts about 0.9 on the cloth, so
            // the glow adds 0.8 in its middle and more by the bulb. It was 0.3, dim decor; at 1.9 the shade burnt out
            // to a flat white shape with no form (shots of 2026-12-12).
            var shadeGlow = new Color(1.05f, 0.82f, 0.44f);
            Mat(props, "LampShade", new Color(0.9f, 0.84f, 0.7f), shadeGlow, smoothness: 0.1f);
            // lit from inside: the glow falls off from the bulb (Art/Shaders/Shade.shader, ShadeGlow on the lamps)
            var shadeShader = Shader.Find("Stealth/Shade");
            if (shadeShader != null && (Mats["LampShade"].shader != shadeShader || Mats["LampShade"].GetFloat("_InnerPeak") != 2f || Mats["LampShade"].GetFloat("_InnerFloor") != 0.3f || Mats["LampShade"].GetColor("_EmissionColor") != shadeGlow))
            {
                var shade = Mats["LampShade"];
                shade.shader = shadeShader;
                // the cloth itself is darker than its glow: lit by the room alone it must not look as bright as by its bulb
                shade.SetColor("_BaseColor", new Color(0.55f, 0.5f, 0.4f));
                shade.SetColor("_EmissionColor", shadeGlow);
                shade.SetFloat("_InnerPeak", 2f); // (3 until 2026-12-12: every shade clipped to flat white)
                shade.SetFloat("_InnerFloor", 0.3f);
                EditorUtility.SetDirty(shade);
            }
            // (a lamp of the decor that gives no light: a door's lamp, a lift's, a jukebox's — dim, LightLeakTests.DimDecor)
            Mat(props, "LampBulb", new Color(1f, 0.9f, 0.7f), new Color(0.9f, 0.75f, 0.48f));
            // the bulb or the strip of a lamp that does give light: a frosted bulb is thousands of cd/m²
            Mat(props, "LampLit", new Color(1f, 0.9f, 0.7f), new Color(13f, 11f, 7.5f));
            // a parked car's headlamp and a lift post's switched-off lamp: clear glass over a reflector, not lit (they wore
            // LampBulb and every car in the shop had its lights on — play of P47, 2026-12-05)
            Mat(props, "CarLens", new Color(0.78f, 0.78f, 0.74f), smoothness: 0.92f);

            Mat(props, "PingPong", new Color(0.08f, 0.35f, 0.25f), smoothness: 0.4f);
            Mat(props, "BeanBag", new Color(0.85f, 0.42f, 0.15f), smoothness: 0.05f);
            Mat(props, "Arcade", new Color(0.18f, 0.12f, 0.35f), smoothness: 0.5f);
            Mat(props, "SafeMetal", new Color(0.22f, 0.24f, 0.27f), smoothness: 0.65f);
            Mat(props, "Keypad", new Color(0.2f, 0.9f, 0.4f), new Color(0.3f, 1.8f, 0.6f));

            Mat(props, "PropBody", new Color(0.62f, 0.60f, 0.56f));
            Mat(props, "PropAccent", new Color(0.22f, 0.23f, 0.26f));
            // Monitors are on: about 90 cd/m² (0.47 linear, 1 ≈ 200 nits), a desk monitor's average picture — and about what
            // StyleGrade.ScreenGlow lights its room with (0.40 at the screen); it was a third of that (light-output audit, 2026-12-15)
            Mat(props, "PropScreen", new Color(0.05f, 0.08f, 0.1f), new Color(0.18f, 0.51f, 0.9f), smoothness: 0.8f);
            // an X-ray film viewer's opal front, lit from behind: as bright as the light its box gives (π × I / area of the
            // WorkLight of the viewer, ≈ 1.2: a dimmed viewer of ~250 cd/m²), white, not a monitor's blue
            Mat(props, "ViewerLit", new Color(0.92f, 0.95f, 1f), new Color(1.12f, 1.22f, 1.32f), smoothness: 0.7f);
            Mat(props, "Plant", new Color(0.25f, 0.55f, 0.25f));
            Mat(props, "PlantPot", new Color(0.55f, 0.35f, 0.25f));
            Mat(props, "Rack", new Color(0.12f, 0.13f, 0.15f), smoothness: 0.5f);
            Mat(props, "RackLights", new Color(0.2f, 1f, 0.4f), new Color(0.06f, 0.48f, 0.15f));
            // a status lamp or a printed sign on a piece of decor (the defibrillator's heart, a hand dryer's or a shredder's LED):
            // painted, not lit — glowing, they drew the eye in every dark room as if they mattered
            Mat(props, "IndicatorOff", new Color(0.62f, 0.66f, 0.62f), smoothness: 0.6f);
            // an appliance's small display (the coffee machine's): a dull green glass, not lit — RackLights made it a green lamp
            // across the kitchen (and a dim glow is neither: LightLeakTests)
            Mat(props, "ApplianceDisplay", new Color(0.1f, 0.24f, 0.14f), smoothness: 0.8f);
            Mat(props, "Cardboard", new Color(0.62f, 0.47f, 0.3f));
            // a cooler's bottle: pale and see-through (it was a solid bright blue: a toy's)
            var water = Mat(props, "Water", new Color(0.62f, 0.8f, 0.92f, 0.42f), smoothness: 0.92f);
            water.SetColor("_BaseColor", new Color(0.62f, 0.8f, 0.92f, 0.42f));
            Translucent(water);
            EditorUtility.SetDirty(water);
            Mat(props, "Fabric", new Color(0.35f, 0.25f, 0.45f), smoothness: 0.05f);
            Mat(props, "Stall", new Color(0.55f, 0.65f, 0.6f), smoothness: 0.5f);
            Mat(props, "Wood", new Color(0.58f, 0.42f, 0.28f), smoothness: 0.35f);
            Mat(props, "Metal", new Color(0.55f, 0.57f, 0.6f), smoothness: 0.75f);
            Mat(props, "Folders", new Color(0.25f, 0.4f, 0.65f), smoothness: 0.2f);
            Mat(props, "Lockers", new Color(0.35f, 0.5f, 0.62f), smoothness: 0.55f);
            // a mirror is silver behind glass: metal, nearly white, so it shows its room's picture and not a grey of its own
            // (a non-metal 0.98 reflected 4 % and read as polished grey stone)
            // what is dark on a door (a steel door's louvre back plate, a storage door's chevrons): a leaf's BodyDark parts
            Mat(props, "DoorShadow", new Color(0.075f, 0.075f, 0.08f), smoothness: 0.35f);
            // (silver reflects ~0.95 of the light, the glass over it takes a little and greens it: ~0.9, sRGB 0.95)
            var mirror = Mat(props, "Mirror", new Color(0.94f, 0.95f, 0.94f), smoothness: 0.98f);
            mirror.SetColor("_BaseColor", new Color(0.94f, 0.95f, 0.94f)); // (Mat keeps an existing asset as it is)
            mirror.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(mirror);
            Mat(props, "Vending", new Color(0.75f, 0.12f, 0.12f), smoothness: 0.6f);
            Mat(props, "VendingGlass", new Color(0.6f, 0.85f, 1f), new Color(0.33f, 0.45f, 0.57f), smoothness: 0.9f); // lit display, dim
            // the medical table's cross and scan band: the green of a pharmacy sign, dim (decor)
            Mat(props, "MedGlow", new Color(0.25f, 0.8f, 0.45f), new Color(0.2f, 0.62f, 0.33f), smoothness: 0.6f);
            // the programming console's monitors: one picture three screens wide (generate_screens.py screen_program), really lit — it is used
            var program = Mat(props, "ProgrammerScreen", new Color(0.3f, 0.3f, 0.3f), Color.white * 1.1f, smoothness: 0.85f);
            var programPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_program.png");
            if (program.GetTexture("_BaseMap") != programPicture || program.GetTexture("_EmissionMap") != programPicture)
            {
                program.SetTexture("_BaseMap", programPicture);
                program.SetTexture("_EmissionMap", programPicture);
                EditorUtility.SetDirty(program);
            }
            // the themed rooms' furniture (AssetBuilder.Rooms)
            Mat(props, "Rubber", new Color(0.1f, 0.1f, 0.11f), smoothness: 0.15f);
            Mat(props, "Felt", new Color(0.1f, 0.4f, 0.28f), smoothness: 0.05f);
            Mat(props, "Gold", new Color(1f, 0.76f, 0.22f), smoothness: 0.8f); // the vault's bars, the padlocks
            // the auto repair shop: customers' cars in glossy paint, tinted glass, the shop's red tools and yellow safety paint
            Mat(props, "CarRed", new Color(0.55f, 0.06f, 0.05f), smoothness: 0.82f);
            Mat(props, "CarBlue", new Color(0.1f, 0.22f, 0.48f), smoothness: 0.82f);
            Mat(props, "CarSilver", new Color(0.62f, 0.64f, 0.67f), smoothness: 0.86f);
            Mat(props, "CarGlass", new Color(0.05f, 0.07f, 0.09f), smoothness: 0.95f);
            // a car's windows: tinted, and one sees the seats through them (CarGlass stays solid: the shop doors' panes)
            // (tinted glass: it takes half the view; its tint is dark, so it adds next to nothing of its own)
            Glass(Mat(props, "CarWindow", new Color(0.05f, 0.08f, 0.09f, 0.5f), smoothness: 0.95f), new Color(0.03f, 0.045f, 0.05f), 0.5f);
            Mat(props, "DoorGlass", new Color(0.58f, 0.68f, 0.72f), smoothness: 0.9f);      // satin glass of the sliding doors (opaque)
            Mat(props, "DoorFrameAlu", new Color(0.7f, 0.72f, 0.74f), smoothness: 0.6f);    // their anodised frames
            Mat(props, "DoorSeal", new Color(0.08f, 0.08f, 0.09f), smoothness: 0.2f);       // the rubber on the meeting edge
            Mat(props, "ToolRed", new Color(0.72f, 0.08f, 0.06f), smoothness: 0.6f);
            Mat(props, "ShopYellow", new Color(0.95f, 0.74f, 0.08f), smoothness: 0.4f);
            Mat(props, "ShopSteel", new Color(0.46f, 0.5f, 0.54f), smoothness: 0.55f); // the shop's steel doors
            Mat(props, "ClinicDoor", new Color(0.72f, 0.82f, 0.86f), smoothness: 0.5f); // the hospital's washable laminate doors
            Mat(props, "FlatDoor", new Color(0.36f, 0.24f, 0.18f), smoothness: 0.35f); // a flat's entry door: brown padding / steel
            Mat(props, "FlatDoorTrim", new Color(0.72f, 0.6f, 0.34f), smoothness: 0.65f); // its brass number, peephole and handle
            Mat(props, "WoodDoor", new Color(0.62f, 0.45f, 0.3f), smoothness: 0.45f);     // the thin wooden doors between rooms: lacquered oak
            Mat(props, "EntranceSteel", new Color(0.2f, 0.27f, 0.24f), smoothness: 0.4f); // the apartment block's street door: hammered green paint
            Mat(props, "ClinicLipping", new Color(0.78f, 0.64f, 0.47f), smoothness: 0.4f); // the beech edges of their leaves
            Mat(props, "ClinicFrame", new Color(0.55f, 0.58f, 0.58f), smoothness: 0.45f); // the hospital's painted steel door frames
            Mat(props, "LiftSteel", new Color(0.6f, 0.62f, 0.64f), smoothness: 0.72f);    // the lift: brushed steel doors, portal and cab walls
            Mat(props, "LiftFloor", new Color(0.16f, 0.15f, 0.15f), smoothness: 0.3f);    // the cab's floor
            // the variants (PropVariants): book covers and their pages, garments
            Mat(props, "BookRed", new Color(0.55f, 0.12f, 0.1f), smoothness: 0.3f);
            Mat(props, "BookBlue", new Color(0.14f, 0.24f, 0.48f), smoothness: 0.3f);
            Mat(props, "BookGreen", new Color(0.16f, 0.36f, 0.2f), smoothness: 0.3f);
            Mat(props, "BookOchre", new Color(0.72f, 0.55f, 0.18f), smoothness: 0.3f);
            Mat(props, "BookBrown", new Color(0.38f, 0.24f, 0.14f), smoothness: 0.3f);
            Mat(props, "BookBlack", new Color(0.1f, 0.1f, 0.11f), smoothness: 0.35f);
            Mat(props, "BookCream", new Color(0.86f, 0.82f, 0.7f), smoothness: 0.25f);
            Mat(props, "BookTeal", new Color(0.12f, 0.42f, 0.44f), smoothness: 0.3f);
            Mat(props, "BookPages", Color.white, smoothness: 0.1f);
            // the furniture's filler (PropFiller, PropFiller.Tones): the muted covers of the boards' books and the racks'
            // magazines — browns and blacks close to one another, matt; the real book's red cover stands out among them
            Mat(props, "FillerBrown", new Color(0.3f, 0.19f, 0.11f), smoothness: 0.12f);
            Mat(props, "FillerDarkBrown", new Color(0.18f, 0.11f, 0.07f), smoothness: 0.12f);
            Mat(props, "FillerBlack", new Color(0.07f, 0.07f, 0.075f), smoothness: 0.15f);
            Mat(props, "FillerTan", new Color(0.42f, 0.31f, 0.19f), smoothness: 0.1f);
            Mat(props, "FillerUmber", new Color(0.24f, 0.2f, 0.15f), smoothness: 0.12f);
            // machines (Tools/Blender/machines.py, keyboard.py; pictures: Tools/Art/generate_machines.py, set by PrintCovers)
            Mat(props, "KeyCaps", Color.white, smoothness: 0.4f);
            Mat(props, "MachinePrint", Color.white, smoothness: 0.5f);
            Mat(props, "MachineLit", Color.white, new Color(0.1f, 0.103f, 0.107f), smoothness: 0.45f).SetColor("_EmissionColor", new Color(0.1f, 0.103f, 0.107f));   // a lit case and what is in it: what the white bay throws back about itself (its LED strip is a light of its own, BayLight)
            Mat(props, "MachineGlow", new Color(0.25f, 0.25f, 0.25f), new Color(0.72f, 0.72f, 0.72f), smoothness: 0.7f); // screens, marquees, light tubes: dim, decor
            Mat(props, "Displays", new Color(0.2f, 0.2f, 0.2f), new Color(0.7f, 0.7f, 0.7f), smoothness: 0.75f);         // the small displays of appliances
            // (diffuse share = tint × alpha: ~1 %; the lamp's glint on it, and the hands' marks only in its shine, as on
            // real glass: Tools/Art/generate_surfaces.py pane, mapped once over the snack machine's pane, 0.619 × 1.234 m from x −0.4115, z 0.468: machines.WIN is x0, x1, z0, z1)
            var pane = Mat(props, "MachinePane", new Color(0.8f, 0.88f, 0.92f, 0.07f), smoothness: 0.95f);
            Glass(pane, new Color(0.1f, 0.11f, 0.11f), 0.09f, highlights: true);
            Smudged(pane, SurfacesBuilder.SurfaceTextures + "/pane/mask.png", new Vector4(1f / 0.619f, 1f / 1.234f, 0.4115f / 0.619f, -0.468f / 1.234f));
            Mat(props, "VaseGreen", new Color(0.16f, 0.27f, 0.22f), smoothness: 0.8f);
            Mat(props, "VaseCream", new Color(0.78f, 0.72f, 0.6f), smoothness: 0.75f);
            Mat(props, "VaseBlue", new Color(0.14f, 0.2f, 0.36f), smoothness: 0.8f);
            Mat(props, "Wicker", new Color(0.46f, 0.32f, 0.18f), smoothness: 0.2f);
            // what differs from piece to piece (Level.PropPictures; pictures: Tools/Art/generate_boards.py, set by PrintCovers)
            Mat(props, "BoardSheet", Color.white, smoothness: 0.62f);
            Mat(props, "DirectorySheet", Color.white, smoothness: 0.55f); // the list on the lobby's directory board
            Mat(props, "ThingPrint", Color.white, smoothness: 0.4f); // what hangs on walls: prints, signs (wall_things.png)
            var glass = Mat(props, "MirrorGlass", Color.white, smoothness: 0.94f);
            // (a mirror is metal under glass: its state picture — fog, a wiped arch, specks — only tints what it mirrors; at
            // 0.55 half of it was paint, and the mirror read as mottled grey stone)
            glass.SetFloat("_Metallic", 1f);
            EditorUtility.SetDirty(glass);
            var cloth = Mat(props, "ProjectorCloth", Color.white, smoothness: 0.08f);
            cloth.SetFloat("_AlphaClip", 1f);
            cloth.SetFloat("_Cutoff", 0.5f);
            cloth.EnableKeyword("_ALPHATEST_ON");
            cloth.SetOverrideTag("RenderType", "TransparentCutout");
            cloth.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            cloth.SetFloat("_Cull", 0f); // seen from behind through its tears
            EditorUtility.SetDirty(cloth);
            Mat(props, "GlobeMap", Color.white, smoothness: 0.5f);
            Mat(props, "BookCharred", new Color(0.045f, 0.04f, 0.038f), smoothness: 0.12f);
            Mat(props, "Sheets", Color.white, smoothness: 0.15f); // what is pinned to a notice board (PrintCovers)
            Mat(props, "Printed", Color.white, smoothness: 0.35f); // magazines, book fronts, open pages (PrintCovers)
            Mat(props, "ClothNavy", new Color(0.12f, 0.15f, 0.28f), smoothness: 0.08f);
            Mat(props, "ClothGrey", new Color(0.42f, 0.43f, 0.45f), smoothness: 0.08f);
            Mat(props, "ClothBeige", new Color(0.7f, 0.62f, 0.48f), smoothness: 0.08f);
            Mat(props, "ClothBlack", new Color(0.09f, 0.09f, 0.1f), smoothness: 0.1f);
            Mat(props, "ClothRed", new Color(0.5f, 0.1f, 0.1f), smoothness: 0.08f);
            Mat(props, "ClothOlive", new Color(0.32f, 0.34f, 0.18f), smoothness: 0.08f);
            Mat(props, "ClothBrown", new Color(0.36f, 0.22f, 0.13f), smoothness: 0.12f);
            Mat(props, "ClothDenim", new Color(0.24f, 0.34f, 0.5f), smoothness: 0.08f);
            Mat(props, "MedicalBlue", new Color(0.22f, 0.45f, 0.66f), smoothness: 0.4f);   // mattresses, carts, seats
            Mat(props, "SurgicalGreen", new Color(0.2f, 0.46f, 0.4f), smoothness: 0.15f);  // drapes
            Mat(props, "Curtain", new Color(0.62f, 0.78f, 0.8f), smoothness: 0.05f);       // the beds' privacy curtains
            // a hospital's one accent on its wards' furniture, a colour a finish (AccentParts): pale cloth, moulded plastic, seat vinyl
            for (int i = 0; i < HouseAccentNames.Length; i++)
            {
                Mat(props, "WardCloth" + HouseAccentNames[i], AccentCloth[i], smoothness: 0.05f);
                Mat(props, "WardPlastic" + HouseAccentNames[i], AccentPlastic[i], smoothness: 0.45f);
                Mat(props, "WardVinyl" + HouseAccentNames[i], AccentVinyl[i], smoothness: 0.4f);
            }
            // what the robots built themselves (the charging room): a dark glossy shell, a ribbed flesh-like sheath, an acid glow
            Mat(props, "RobotShell", new Color(0.08f, 0.09f, 0.12f), smoothness: 0.85f);
            Mat(props, "RobotFlesh", new Color(0.42f, 0.2f, 0.3f), smoothness: 0.55f);
            Mat(props, "RobotGlow", new Color(0.3f, 1f, 0.6f), new Color(0.6f, 2.6f, 1.3f));

            // The robots and devices on Stealth/Surface with a surface each (a moulded service shell, powder-coated steel, a
            // robot vacuum's glossy lid): they were URP Lit flat colours, one even sheen end to end. Their own colour stays (it
            // tells the kinds apart). These are the materials the robots wear in every style — most kinds are Invariant
            // (VisualStyles): no family version ever reaches them. Made again from these colours on every build.
            void Robot(string name, Color color, float smoothness, string surface, float scale)
            {
                var m = Mat(robots, name, color, smoothness: smoothness);
                SurfacesBuilder.SetSurface(m, surface, color, scale, thing: true);
                EditorUtility.SetDirty(m);
            }
            Robot("RobotBody", new Color(0.86f, 0.87f, 0.9f), 0.6f, "plastic_satin", 0.6f);
            Robot("RobotAccent", new Color(0.18f, 0.19f, 0.22f), 0.5f, "powdercoat", 0.5f);   // limbs, joints, arms, wheels: black-painted steel
            // the ceiling motion sensor, a nest of mechanical vipers (ActorsBuilder.MotionSensorPaint: a part's material by the tag at the end
            // of its name): a dark gunmetal hub darker than any ceiling, ochre-and-black banded snakes, brass fittings, pale belly plates
            Mat(robots, "MotionShell", new Color(0.17f, 0.18f, 0.2f), smoothness: 0.62f);
            Mat(robots, "MotionBand", new Color(0.8f, 0.55f, 0.16f), smoothness: 0.55f);
            Mat(robots, "MotionDark", new Color(0.09f, 0.09f, 0.1f), smoothness: 0.35f);
            Mat(robots, "MotionBrass", new Color(0.7f, 0.54f, 0.3f), smoothness: 0.75f);
            Mat(robots, "MotionPale", new Color(0.74f, 0.7f, 0.6f), smoothness: 0.4f);
            Robot("ListenerBody", new Color(0.95f, 0.55f, 0.15f), 0.5f, "plastic_satin", 0.6f);
            Robot("DroneBody", new Color(0.25f, 0.27f, 0.32f), 0.7f, "plastic_satin", 0.5f);
            Robot("ThumperBody", new Color(0.55f, 0.5f, 0.2f), 0.3f, "powdercoat", 0.7f);
            Robot("SorterBody", new Color(0.9f, 0.9f, 0.85f), 0.8f, "plastic_gloss", 0.6f); // (the colour sorter is gone; kept: the style families list it)
            Robot("WorkerBody", new Color(0.95f, 0.8f, 0.1f), 0.4f, "powdercoat", 0.7f);
            Robot("TurretBody", new Color(0.3f, 0.35f, 0.3f), 0.6f, "powdercoat_matt", 0.6f);
            Robot("SpiderBody", new Color(0.15f, 0.12f, 0.12f), 0.7f, "powdercoat", 0.5f);
            Robot("VacuumBody", new Color(0.2f, 0.2f, 0.22f), 0.8f, "plastic_gloss", 0.5f);
            Robot("SweeperBody", new Color(0.3f, 0.62f, 0.78f), 0.6f, "plastic_satin", 0.6f);
            Mat(robots, "SensorGlow", new Color(0.2f, 0.85f, 1f), new Color(0.4f, 1.7f, 2.4f));
            Robot("LaserPost", new Color(0.15f, 0.15f, 0.17f), 0.6f, "powdercoat", 0.5f);

            Beam(Mat(fx, "Laser", LaserRed(0.4f, 1f), unlit: true), solid: true);
            // every prop's glass (cabinet doors, the shower, display cases, fume hoods) and the stairs' balustrades: thicker
            // than a window, so a little greener and a little more taken from the view (the colour was a blue film)
            var pieces = Mat(props, "StairGlass", new Color(0.72f, 0.86f, 0.95f, 0.22f), smoothness: 0.92f);
            Glass(pieces, new Color(0.11f, 0.14f, 0.13f), 0.12f);
            Film(pieces, SurfacesBuilder.SurfaceTextures + "/pane/film.png", 1.1f);
            Translucent(Mat(props, "AquariumWater", new Color(0.45f, 0.72f, 0.80f, 0.3f), smoothness: 0.95f)); // a fish tank's water: the fish and plants show through
            Mat(fx, "Radio", new Color(1f, 0.6f, 0.2f), unlit: true);
            Mat(fx, "Stomp", new Color(1f, 0.75f, 0.25f), unlit: true);
            DangerBuilder.DangerMaterials();
        }

        static readonly Dictionary<string, Sprite> s_Sprites = new();

        internal static Sprite S(string name) =>
            s_Sprites.TryGetValue(name, out var s) ? s : throw new KeyNotFoundException($"Sprite {name} is not registered in BuildSprites");

        /// <summary>Procedural UI textures saved as PNG sprites (vignette, soft disc…; the direction arcs are a mesh, <see cref="Stealth.UI.ArcShape"/>).</summary>
        internal static void BuildSprites()
        {
            Sprite("Vignette", 128, 128, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, d));
            });
            Sprite("Disc", 64, 64, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                return Mathf.Clamp01((1f - d) * 8f);
            });
            // A rounded panel for 9-slicing (corner radius 14 of 64 px).
            Sprite("RoundPanel", 64, 64, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 64f, y = Mathf.Abs(v - 0.5f) * 64f;
                float dx = Mathf.Max(0f, x - 18f), dy = Mathf.Max(0f, y - 18f);
                return Mathf.Clamp01((14f - new Vector2(dx, dy).magnitude) * 1.5f);
            }, new Vector4(20, 20, 20, 20));
            // The face of a combination dial: dark at the rim, a soft sheen in the middle.
            Sprite("DialFace", 256, 256, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                if (d > 1f) return 0f;
                return Mathf.Clamp01((1f - d) * 60f) * Mathf.Lerp(0.95f, 0.72f, d * d);
            });
            // The metal bezel: a ring lit from the top left (white × alpha, tinted by the image colour).
            Sprite("DialBezel", 256, 256, (u, v) =>
            {
                var p = new Vector2(u - 0.5f, v - 0.5f) * 2f;
                float d = p.magnitude;
                float ring = Mathf.Clamp01((d - 0.84f) * 60f) * Mathf.Clamp01((1f - d) * 60f);
                float light = 0.55f + 0.45f * Vector2.Dot(p.normalized, new Vector2(-0.7f, 0.7f));
                float knurl = 0.85f + 0.15f * Mathf.Sign(Mathf.Sin(Mathf.Atan2(p.y, p.x) * 72f));
                return ring * light * knurl;
            });
            Sprite("SoftGlow", 64, 64, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                return Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
            });
            Sprite("Ring", 64, 64, (u, v) =>
            {
                float d = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
                return Mathf.Clamp01((1f - Mathf.Abs(d - 0.85f) / 0.12f) * 2f);
            });
            // A map arrow pointing up (+v): a chevron with a notch at the back.
            Sprite("MapArrow", 64, 64, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 2f;   // 0 centre .. 1 edge
                float tip = 0.95f, back = 0.08f;
                float edge = tip - (tip - back) * x;      // outer edge of the triangle at this x
                float notch = back + 0.32f * (1f - x);    // the notch cut into the back
                float inside = Mathf.Min(edge - v, v - notch) * 40f;
                return Mathf.Clamp01(inside);
            });
            // A sign's arrow pointing up (+v): a shaft and a head (WaySign turns it left or right).
            Sprite("WayArrow", 64, 64, (u, v) =>
            {
                float x = Mathf.Abs(u - 0.5f) * 2f; // 0 centre .. 1 edge
                float head = Mathf.Min(v - 0.5f, (0.96f - v) - x * 0.46f) * 50f; // the triangle: base at v = 0.5 (the whole width), tip at the top
                float shaft = Mathf.Min(Mathf.Min(0.27f - x, v - 0.06f), 0.56f - v) * 50f;
                return Mathf.Clamp01(Mathf.Max(head, shaft));
            });
            // A laser beam's glow, across the beam (v): brightest on its line, gone at the sheet's edges; along it (u) even,
            // fading out just at the ends.
            Sprite("BeamGlow", 16, 64, (u, v) =>
            {
                float across = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f);
                float ends = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 12f);
                return Mathf.Pow(across, 2.6f) * ends;
            });
            GlowMaterials();
        }

        /// <summary>
        /// Glow drawn over the picture (additive, unlit, textured with a soft sprite): the ceiling lamps' hot middle and the
        /// pool of light round them on the ceiling (RoomLight sets the colour), a laser beam's core and its halo. They need
        /// the sprites, so they are made after them.
        /// </summary>
        static void GlowMaterials()
        {
            Material Soft(Material m, string sprite)
            {
                m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{SpritesDir}/{sprite}.png"));
                Additive(m);
                return m;
            }
            Soft(Mat("Environment", "LampGlow", Color.white, unlit: true), "SoftGlow");
            // a laser: a red thread, and the deeper red haze round it
            Beam(Mat("FX", "LaserCore", LaserRed(0.48f, 1f), unlit: true), solid: true);
            Beam(Mat("FX", "LaserGlow", LaserRed(0.32f, 0.7f), unlit: true), "BeamGlow");
            // furniture screens with nothing to show (Level.ScreenLooks; pictures: Tools/Art/generate_screens.py): dark glass
            // switched off, static (dim: decor), cracked glass
            Mat("Props", "ScreenOff", new Color(0.02f, 0.022f, 0.026f), smoothness: 0.9f);
            var noise = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_static.png");
            var snow = Mat("Props", "ScreenStatic", new Color(0.05f, 0.05f, 0.055f), new Color(0.6f, 0.62f, 0.66f), smoothness: 0.8f);
            snow.SetTexture("_BaseMap", noise);
            snow.SetTexture("_EmissionMap", noise);
            snow.SetTextureScale("_BaseMap", Vector2.one * Stealth.Level.LiveScreens.Tiling);
            EditorUtility.SetDirty(snow);
            var cracked = Mat("Props", "ScreenCracked", Color.white, smoothness: 0.85f);
            cracked.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_cracked.png"));
            cracked.SetTextureScale("_BaseMap", Vector2.one);
            EditorUtility.SetDirty(cracked);
            // a computer with nothing to show: the monitor's box and the boot menu, whole on each screen (ScreenFaces)
            foreach (var (name, picture, glow) in new[] { ("ScreenNoSignal", "screen_nosignal", 0.75f), ("ScreenBoot", "screen_boot", 0.7f) })
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Art/Textures/Screens/{picture}.png");
                if (tex != null && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) is TextureImporter ti && ti.wrapMode != TextureWrapMode.Clamp)
                {
                    ti.wrapMode = TextureWrapMode.Clamp; // (the box moves about: its picture's dark edge goes on past it)
                    ti.SaveAndReimport();
                }
                var m = Mat("Props", name, new Color(0.04f, 0.042f, 0.046f), new Color(glow, glow, glow), smoothness: 0.85f);
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
            }
        }

        internal static void Sprite(string name, int w, int h, System.Func<float, float, float> alpha, Vector4 border = default)
        {
            var path = $"{SpritesDir}/{name}.png";
            if (s_Force || !File.Exists(path))
            {
                EnsureFolder(SpritesDir);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        tex.SetPixel(x, y, new Color(1, 1, 1, alpha(x / (w - 1f), y / (h - 1f))));
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp
                || importer.spriteBorder != border)
            {
                importer.spriteBorder = border;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            s_Sprites[name] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
