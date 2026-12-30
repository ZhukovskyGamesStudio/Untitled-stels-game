using Stealth.Configs;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Model families of the visual styles: the CC0 textures and models (Tools/Art/fetch_cc0.py, Tools/Blender/import_cc0.py),
    /// the family versions of every material of the world, and the furniture the realistic family swaps for scanned models.
    /// </summary>
    public static class FamiliesBuilder
    {
        internal const string ExternalDir = Root + "/Art/External";

        internal const string ExternalTextures = ExternalDir + "/Textures";

        const string ExternalModels = ExternalDir + "/Models";

        const string PixelTextures = ExternalDir + "/Pixel";

        internal const string FamilyMaterialsDir = StylesBuilder.StylesDir + "/Families";

        /// <summary>Self-made surfaces of the derelict family (Tools/Blender/derelict_textures.py), same layout as the scans.</summary>
        const string DerelictTextures = Root + "/Art/Textures/Derelict";

        /// <summary>Decay decals and posters of the derelict style (Tools/Blender/derelict_decals.py): RGBA, colour + coverage.</summary>
        const string DerelictDecals = DerelictTextures + "/Decals";

        /// <summary>Self-made furniture of the derelict family (Tools/Blender/derelict_props.py): Art/Models/StyleProps/Derelict/&lt;our model&gt;.fbx.</summary>
        const string DerelictPropsDir = ModelsDir + "/StyleProps/Derelict";

        /// <summary>Scanned CC0 model → our model it replaces in the realistic family (see Tools/Art/fetch_cc0.py).</summary>
        /// (Not the dining table: it wears a checked tablecloth, in a meeting room.)
        static readonly Dictionary<string, string> RealisticProps = new()
        {
            // (not the office chair: the scan is a wooden armchair, and a desk's chair is a swivel chair — our own designed
            // one, Tools/Blender/office_seating.py. The desk, sofa and armchair scans stay; designed versions of them are in
            // upholstery.py / office_desks.py for when they should go)
            ["metal_office_desk"] = "desk", ["drawer_cabinet"] = "cabinet",
            ["potted_plant_02"] = "plant", ["steel_frame_shelves_01"] = "shelf",
            ["cardboard_box_01"] = "boxes", ["sofa_02"] = "sofa", ["ArmChair_01"] = "armchair",
            ["modern_coffee_table_01"] = "coffee_table", ["round_wooden_table_01"] = "round_table",
            // (2026-11-29, skill designed-model "scan or our own": static pieces — a modern office clock, a warehouse hand truck.
            // Fetched but not used: metal_stool_01 — bar stools repeat, they are designed; side_table_01 — ours carries a
            // lamp; barrel_03 — the drums stand in groups; ceramic_vase_01 — ours is tinted per shelf)
            ["hand_truck"] = "hand_truck", // (not the clock any more: its hands were baked in — ours go, ClockHands)
            // (not the street's rusted trash can, the chipped desk lamp and the scuffed bookshelf: the style's own stand there)
        };

        /// <summary>Import settings of the downloaded textures: normal maps, linear masks, point-filtered pixel art.</summary>
        internal static void ConfigureExternalTextures()
        {
            var roots = new[] { ExternalDir, DerelictTextures, SurfacesBuilder.SurfaceTextures }.Where(AssetDatabase.IsValidFolder).ToArray();
            if (roots.Length == 0) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", roots))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                var file = Path.GetFileNameWithoutExtension(path);
                bool pixel = path.StartsWith(PixelTextures);
                var type = file == "normal" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                // (wear.png holds four masks and is still read as sRGB: every wear number of every material was set by eye against
                // what that gives - read as drawn, edge wear bares four times the edges and scratches come out sixfold
                // (tried and reviewed 2026-12-12). The shader's uneven sheen is centred on the means as they are read.)
                bool srgb = file != "mask" && file != "normal" && file != "relief" && file != "height";
                if (file == "relief" && imp.textureCompression != TextureImporterCompression.Uncompressed) // slopes of a degree or two: no blocks
                {
                    imp.textureCompression = TextureImporterCompression.Uncompressed;
                    imp.SaveAndReimport();
                }
                var filter = pixel ? FilterMode.Point : FilterMode.Trilinear;
                bool decal = path.StartsWith(DerelictDecals);            // single images with edges: never repeat
                var wrap = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                int maxSize = 2048;                                      // the scans come at 2K (what is smaller stays as it is)
                if (imp.textureType == type && imp.sRGBTexture == srgb && imp.filterMode == filter && imp.wrapMode == wrap &&
                    imp.mipmapEnabled == !pixel && imp.maxTextureSize == maxSize && imp.alphaIsTransparency == decal) continue;
                imp.textureType = type;
                imp.sRGBTexture = srgb;
                imp.filterMode = filter;
                imp.wrapMode = wrap;
                imp.alphaIsTransparency = decal;
                imp.mipmapEnabled = !pixel;
                imp.anisoLevel = pixel ? 0 : 4;
                imp.maxTextureSize = maxSize;
                imp.SaveAndReimport();
            }
        }

        internal static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        /// <summary>URP Lit with albedo, normal and the packed mask (metal R, occlusion G, smoothness A) of a texture folder.</summary>
        internal static void SetPbr(Material m, string folder, Color tint, float smoothness = 0.9f, float tiling = 1f)
        {
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", Tex($"{folder}/albedo.jpg"));
            m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            var normal = Tex($"{folder}/normal.jpg");
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            var mask = Tex($"{folder}/mask.png");
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetFloat("_OcclusionStrength", 1f);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (mask != null) { m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_OCCLUSIONMAP"); }
            else { m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.DisableKeyword("_OCCLUSIONMAP"); }
            // depth where the surface has some (brick joints, panelling, plank gaps): the height worked out of the normal map
            float depth = ParallaxOf(folder);
            var height = depth > 0f ? Tex($"{folder}/height.png") : null;
            m.SetTexture("_ParallaxMap", height);
            m.SetFloat("_Parallax", height != null ? depth : 0.005f); // (a share of one repeat of the texture)
            if (height != null) m.EnableKeyword("_PARALLAXMAP"); else m.DisableKeyword("_PARALLAXMAP");
        }

        internal static readonly Dictionary<string, Dictionary<string, float>> Heights = new();

        /// <summary>
        /// A decal: URP Lit with the decal's colour and coverage. Stains blend softly (transparent, no depth write); posters
        /// are cut out where the paper is torn (alpha clip) so they stay opaque and sorted like the wall.
        /// </summary>
        internal static Material DecalMaterial(string name, string texture, float smoothness, bool clip)
        {
            var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", Tex(texture));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_ReceiveShadows", 1f);
            if (clip)
            {
                m.SetFloat("_Surface", 0f);
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.5f);
                m.EnableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "TransparentCutout");
                m.renderQueue = (int)RenderQueue.AlphaTest;
                m.SetFloat("_ZWrite", 1f);
            }
            else
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_AlphaClip", 0f);
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.renderQueue = (int)RenderQueue.Transparent;
                NoScreenReflections(m); // (see-through: nothing of it in the screen's depth and normals)
            }
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The marks of use (<see cref="HouseTraces"/>): one material over the sheet Tools/Art/generate_traces.py draws, with
        /// the relief of its cracks and flakes and the gloss of rubber, tape and paper.
        /// </summary>
        internal static Material TracesMaterial()
        {
            const string dir = Root + "/Art/Textures/Traces";
            foreach (var (file, type, srgb, size) in new[]
                { ("traces", TextureImporterType.Default, true, 8192), ("traces_n", TextureImporterType.NormalMap, false, 4096), ("traces_m", TextureImporterType.Default, false, 2048) })
            {
                if (AssetImporter.GetAtPath($"{dir}/{file}.png") is not TextureImporter imp) continue;
                if (imp.textureType == type && imp.sRGBTexture == srgb && imp.maxTextureSize == size && imp.wrapMode == TextureWrapMode.Clamp && imp.anisoLevel == 8
                    && imp.filterMode == FilterMode.Trilinear && imp.textureCompression == TextureImporterCompression.CompressedHQ && imp.ignoreMipmapLimit) continue;
                imp.textureType = type;
                imp.sRGBTexture = srgb;
                imp.maxTextureSize = size;
                imp.ignoreMipmapLimit = true;                        // (one sheet holds a whole house's marks, 550 to 1300 pixels a metre: at the texture size Half they were a blur)
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.anisoLevel = 8;                                  // (the floor's marks are seen along the floor)
                imp.filterMode = FilterMode.Trilinear;
                imp.mipmapEnabled = true;
                imp.textureCompression = TextureImporterCompression.CompressedHQ;
                imp.SaveAndReimport();
            }
            var m = DecalMaterial("Dc_wall_traces", $"{dir}/traces.png", 1f, clip: false);
            m.SetTexture("_BumpMap", Tex($"{dir}/traces_n.png"));
            m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_MetallicGlossMap", Tex($"{dir}/traces_m.png"));
            m.EnableKeyword("_NORMALMAP");
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Clear glass (a scan's cover glass: the clock's face), the game's own glass recipe.</summary>
        static void ScanGlass(Material m)
        {
            Glass(m, new Color(0.1f, 0.11f, 0.11f), 0.08f);
            m.SetShaderPassEnabled("ShadowCaster", false);
        }

        static void SetPixel(Material m, string id, Color tint, float smoothness = 0.08f)
        {
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BaseMap", Tex($"{PixelTextures}/{id}.png"));
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
        }

        internal static Material LitAsset(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                EnsureFolder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        /// <summary>Architecture and finish materials made of the scanned and the pixel textures.</summary>
        internal static void BuildExternalKitMaterials()
        {
            ConfigureExternalTextures();
            void Pbr(string name, string id, Color tint, float smooth = 0.9f, float tiling = 1f)
            {
                var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
                SetPbr(m, $"{ExternalTextures}/{id}", tint, smooth, tiling);
                EditorUtility.SetDirty(m);
                StyleKitBuilder.Kit[name] = m;
            }
            void Px(string name, string id, Color tint)
            {
                var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
                SetPixel(m, id, tint);
                EditorUtility.SetDirty(m);
                StyleKitBuilder.Kit[name] = m;
            }
            // realistic office / bank (PAYDAY)
            Scan("Real_Marble", "marble_01", Color.white, StyleKitBuilder.KitPart.Floor);
            // (painted walls and ceilings, skirting and door casings, pipes and trays: surfaces of the game's own — the scans were
            // a flat colour (beige_wall_001), lumpy brown plaster (ceiling_interior) and orange stripes (dark_wood))
            // (how glossy: PhysicalMaterials.Sheen — a wall is a low-sheen paint, 0.51–0.57, not the flat ceiling paint it
            // was at 0.23–0.32; a dado band is a satin. Over 0.6 a wall mirrors its room, and its smudges and clouds show
            // as greasy blotches under the lamp: the scenario "sheens", 2026-12-10)
            // (as bright as real rooms: the lighting standard counts on walls that reflect 0.5–0.8, ceilings 0.7–0.9, floors
            // 0.2–0.4, and the lamps are sized for that. The office set was half of it — walls 0.27, ceiling 0.47, carpet 0.04 —
            // so its rooms had next to no bounce light and read as night under the same lamps that light a ward; lifted
            // 2026-12-12, RoomFinishTests holds the range)
            SurfacesBuilder.WallPaint("Real_BeigeWall", "D3C3B2", 0.1f);
            SurfacesBuilder.WallPaint("Real_Plaster", "D1CBC2", 0.05f);
            SurfacesBuilder.WallPaint("Real_Plaster2", "D6CEBF", 0.05f);
            SurfacesBuilder.WallPaint("Paint_White", "DEE0DD", 0.1f);
            SurfacesBuilder.WallPaint("Paint_Band", "9A9582", 0.8f);
            WayfindingBuilder.BuildPaints(); // (a hospital's departments' stripes)
            // (rooms of one kind are not all one beige: a sage and a slate-blue wall among them, RealisticRoomLooks)
            SurfacesBuilder.WallPaint("Paint_Sage", "ABB7A1", 0.1f);
            SurfacesBuilder.WallPaint("Paint_Slate", "9DABB9", 0.1f);
            SurfacesBuilder.WallPaint("Real_CeilingTiles", "EAE7E0", 0.2f, true);
            // the house looks' own walls, floors and ceilings on the scanned surfaces too (2K, normal and mask maps): they were
            // plain 512 px pictures without relief (BuildKitMaterials) — at any texture size the hospital's walls were blurred
            // blotches and its floors and ceilings flat (play of P46, 2026-12-05)
            // (as bright as real ones — painted walls reflect about 0.55, a vinyl floor a third: they were 0.8 and 0.66, and
            // every lit room of the hospital an even white box; KitFinishTests holds the floors to it)
            // (the clinic's paint a warm off-white and the theatres' panels a neutral white, as bright as they were: both were
            // mint — B7C9C4, C4D1CA — over a blue-grey and a mint floor, so a room was one hue from floor to ceiling and its
            // white furniture had nothing to stand against; the lighting design test of 2026-12-22)
            SurfacesBuilder.WallPaint("Clinic_Wall", "CFCDC3", 0.12f);
            SurfacesBuilder.WallPaint("Clinic_WardWall", "CFC4B2", 0.12f);
            SurfacesBuilder.WallPaint("Theatre_Wall", "CDD1CF", 0.25f);
            SurfacesBuilder.Finish("Clinic_Guard", "vinyl", "99B5C7", StyleKitBuilder.KitPart.Wall, gloss: 0.1f);
            // a hospital's sheet vinyl is polished: the ceiling panels lie in it as long soft streaks (smoothness 0.78: a
            // satin to semi-gloss floor finish, as it was at the texture's 0.52 × 1.5) — at 1.2 the floor read as matt and nothing of the lamps showed in it (rendering report,
            // step 7). The streak is all but even: with the relief's slow waves at 0.25 and the texture's sheen swinging
            // 0.46–0.58 the floor read as wet with dark patches (play of 2026-12-10)
            SurfacesBuilder.Finish("Clinic_Floor", "vinyl", "8A9195", StyleKitBuilder.KitPart.Floor, gloss: 0.75f);
            SurfacesBuilder.Finish("Theatre_Floor", "vinyl", "8AA39B", StyleKitBuilder.KitPart.Floor, gloss: 0.6f); // (greyer than its 8CB3A6: that mint tinted the whole room through its bounce, white walls and ceiling too)
            // (the hospital's other floors as polished as its first: the shared Fin_ ones are an office's satin, and no lamp lay in them)
            SurfacesBuilder.Finish("Clinic_VinylGrey", "vinyl", "88928F", StyleKitBuilder.KitPart.Floor, gloss: 0.75f);
            SurfacesBuilder.Finish("Clinic_VinylBeige", "vinyl", "918A79", StyleKitBuilder.KitPart.Floor, gloss: 0.75f);
            SurfacesBuilder.Finish("Clinic_Terrazzo", "terrazzo", "9C9991", StyleKitBuilder.KitPart.Floor, gloss: 0.85f);
            SurfacesBuilder.Finish("Clinic_TerrazzoWarm", "terrazzo", "A39681", StyleKitBuilder.KitPart.Floor, gloss: 0.85f);
            // the bands of the houses whose accent is not the blue guard (HouseLook.Accents)
            SurfacesBuilder.Finish("Clinic_GuardSand", "vinyl", "B5A88F", StyleKitBuilder.KitPart.Wall, gloss: 0.1f);
            SurfacesBuilder.Finish("Clinic_GuardSage", "vinyl", "A3B196", StyleKitBuilder.KitPart.Wall, gloss: 0.1f);
            SurfacesBuilder.Finish("Clinic_GuardStone", "vinyl", "B0ADA7", StyleKitBuilder.KitPart.Wall, gloss: 0.1f);
            SurfacesBuilder.Finish("Clinic_GuardTeal", "vinyl", "8FB0AA", StyleKitBuilder.KitPart.Wall, gloss: 0.1f);
            foreach (var n in new[] { "Clinic_Floor", "Theatre_Floor", "Clinic_VinylGrey", "Clinic_VinylBeige", "Clinic_Terrazzo", "Clinic_TerrazzoWarm" })
                {
                var polished = AssetDatabase.LoadAssetAtPath<Material>($"{StyleKitBuilder.KitMaterialsDir}/{n}.mat");
                polished.SetFloat("_Relief", 0.08f);
                polished.SetFloat("_SheenVary", 0.15f); // (as its relief: a polished floor uneven in its sheen reads as wet patches)
            }
            SurfacesBuilder.Finish("Clinic_Ceiling", "acoustic", "F2F2ED", StyleKitBuilder.KitPart.Ceiling);
            SurfacesBuilder.Finish("Clinic_CeilingMetal", "metal_ceiling", "ECEEEE", StyleKitBuilder.KitPart.Ceiling); // (clip-in perforated pans: corridors, wet rooms, theatres)
            SurfacesBuilder.Finish("Shop_Wall", "block_painted", "DBDDD9", StyleKitBuilder.KitPart.Wall);
            SurfacesBuilder.Finish("Shop_WallLower", "block_painted", "525E70", StyleKitBuilder.KitPart.Wall, gloss: 0.2f);
            SurfacesBuilder.WallPaint("Home_KitchenWall", "E6E0C2", 0.2f);
            SurfacesBuilder.WallPaint("Home_StairWall", "E6E6DB", 0.1f);
            SurfacesBuilder.WallPaint("Home_StairLower", "66948E", 0.3f);
            SurfacesBuilder.WallPaint("Home_Ceiling", "F0EDE6", 0.2f, true);
            foreach (var n in new[] { "Clinic_Wall", "Clinic_WardWall", "Theatre_Wall", "Clinic_Guard", "Clinic_Floor", "Theatre_Floor", "Clinic_Ceiling", "Clinic_CeilingMetal",
                                      "Shop_Wall", "Shop_WallLower", "Home_KitchenWall", "Home_StairWall", "Home_StairLower", "Home_Ceiling" })
                StyleKitBuilder.Kit[n] = AssetDatabase.LoadAssetAtPath<Material>($"{StyleKitBuilder.KitMaterialsDir}/{n}.mat");
            void Made(string name, string surface, string hex)
            {
                var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
                SurfacesBuilder.SetSurface(m, surface, SurfacesBuilder.Hex(hex));
                EditorUtility.SetDirty(m);
                StyleKitBuilder.Kit[name] = m;
            }
            Made("Real_DarkWood", "wood", "6D472C");
            Made("Trim_Metal", "powdercoat", "62666B");
            // a hospital's pressed-steel door frames, and its handrails: rigid vinyl in the house's accent, or satin steel
            Made("Clinic_Frame", "powdercoat", "8D9394");
            Made("Clinic_Threshold", "rubber", "8B8D8A"); // (the kit's dark strip read as a wooden sill under them)
            Made("Clinic_RailBlue", "plastic_satin", "4A6E8C");
            Made("Clinic_RailSage", "plastic_satin", "66805F");
            Made("Clinic_RailClaret", "plastic_satin", "7E4245");
            Made("Clinic_RailSteel", "steel_matt", "B8BBBC");
            // (the trims the style kit puts everywhere — ceiling edges and gaps, lamp housings, door sills — were flat colours)
            Made("Trim_White", "powdercoat", "EDEDE5");
            Made("Trim_Black", "powdercoat", "121214");
            Made("Threshold", "rubber", "4C4A45");
            // the scanned floors and walls of rooms on Stealth/Surface (they were URP's Lit: no wear, no corner and contact
            // shading, no lamps' highlights of our own — a floor of a different material than the things standing on it)
            void Scan(string name, string id, Color tint, StyleKitBuilder.KitPart part, float sheen = 0.9f, string wear = null)
            {
                SurfacesBuilder.Finish(name, wear ?? (part == StyleKitBuilder.KitPart.Floor ? "scan_floor" : "scan_wall"), null, part, sheen, $"{ExternalTextures}/{id}");
                StyleKitBuilder.Kit[name].SetColor("_BaseColor", tint);
            }
            // (the scans below are far darker than the things they are of — the carpet 0.04, the hangar floor 0.03, the panelling
            // 0.011, the concrete wall 0.09: their tints bring them to a worn carpet's 0.12–0.14, a concrete floor's 0.18–0.24, dark
            // panelling's 0.06, a concrete wall's 0.28)
            Scan("Real_Carpet", "dirty_carpet", new Color(1.84f, 1.93f, 2.09f), StyleKitBuilder.KitPart.Floor, wear: "scan_carpet");
            Scan("Real_Laminate", "laminate_floor_02", Color.white, StyleKitBuilder.KitPart.Floor);
            Pbr("Real_MetalPlate", "metal_plate", Color.white);
            // realistic old English house (Sir, You Are Being Hunted)
            Pbr("Real_OldFloor", "old_wooden_floor_01", Color.white);
            Pbr("Real_Peeling", "peeling_painted_wall", Color.white);
            Scan("Real_Brick", "large_red_bricks", Color.white, StyleKitBuilder.KitPart.Wall);
            Pbr("Real_DarkPlanks", "dark_planks", Color.white);
            // the mansion of R.E.P.O.
            Pbr("Real_Wallpaper", "decrepit_wallpaper", Color.white);
            Scan("Real_PaneledWood", "dark_paneled_wood", new Color(2.2f, 2.2f, 2.2f), StyleKitBuilder.KitPart.Wall);
            Scan("Real_CheckerTiles", "checkered_pavement_tiles", new Color(1.48f, 1.48f, 1.48f), StyleKitBuilder.KitPart.Floor);
            // ship planks (Obra Dinn), parquet (Blue Prince), concrete (Content Warning)
            Scan("Real_PlankFloor", "plank_flooring", new Color(1.28f, 1.28f, 1.28f), StyleKitBuilder.KitPart.Floor);
            Scan("Real_RawPlanks", "raw_plank_wall", Color.white, StyleKitBuilder.KitPart.Wall);
            Scan("Real_Herringbone", "herringbone_parquet", new Color(1.16f, 1.1f, 1.04f), StyleKitBuilder.KitPart.Floor);
            Scan("Real_HangarConcrete", "hangar_concrete_floor", new Color(2.25f, 2.25f, 2.25f), StyleKitBuilder.KitPart.Floor);
            Scan("Real_ConcreteWall", "concrete_wall_006", new Color(1.71f, 1.71f, 1.71f), StyleKitBuilder.KitPart.Wall);
            Scan("Real_ConcreteClean", "concrete_floor_01", new Color(1.21f, 1.22f, 1.23f), StyleKitBuilder.KitPart.Floor);
            // the old kit's finishes the house looks still use, made of what they are (2026-12-13): they were 512 px pictures
            // on the flat mask — one gloss all over, no relief, and with the shader's gloss patterns gone (_ShaderSheenOn)
            // nothing varied them at all. Each keeps the reflectance it had (RoomFinishTests); its texture is drawn at the
            // size its room looks already give it (the looks are hand-editable assets the builder does not rewrite).
            var W = StyleKitBuilder.KitPart.Wall; var F = StyleKitBuilder.KitPart.Floor; var C = StyleKitBuilder.KitPart.Ceiling;
            SurfacesBuilder.Finish("Ceiling_Plain", "plaster_ceiling", "E8E8E3", C);
            Scan("Ceiling_Concrete", "concrete_wall_006", new Color(1.56f, 1.74f, 1.98f), C, 0.8f); // (the scan's warm grey made the cool grey it was)
            SurfacesBuilder.Finish("Floor_CarpetBlue", "carpet_tile", "53658C", F);
            SurfacesBuilder.Finish("Floor_CarpetCharcoal", "carpet_tile", "53545B", F);
            SurfacesBuilder.Finish("Floor_Lino", "vinyl", "9FBAB1", F, gloss: 0.6f);              // (sheet lino, polished: the lamps lie in it)
            SurfacesBuilder.Finish("Floor_Rubber", "rubber_floor", "3C3C3F", F);
            SurfacesBuilder.Finish("Home_BathTile", "tile_small", "B8CAD1", W);
            SurfacesBuilder.Finish("Home_KitchenTile", "tile_small", "C1CAC6", W);
            SurfacesBuilder.Finish("Wall_TilesWhite", "tile_small", "D1D6D8", W);
            SurfacesBuilder.Finish("Home_BathFloor", "tile_small", "7B868B", F, 0.8f);              // (floor tiles: a satin glaze, not a wall's mirror)
            SurfacesBuilder.Finish("Home_KitchenFloor", "tile_checker", "CDB08E", F);
            Scan("Home_Parquet", "herringbone_parquet", new Color(1.12f, 1.09f, 1.07f), F);
            SurfacesBuilder.Finish("Home_StairFloor", "tile_floor", "5E544B", F);
            SurfacesBuilder.Finish("Home_Wallpaper", "wallpaper_damask", "C9B38C", W);
            SurfacesBuilder.Finish("Home_WallpaperBed", "wallpaper_damask", "ACB6C9", W);
            SurfacesBuilder.Finish("Home_WallpaperHall", "wallpaper_damask", "BC9779", W);
            SurfacesBuilder.Finish("Shop_Floor", "epoxy", "7E8286", F);
            SurfacesBuilder.Finish("Wall_Panels", "wall_panel", "E1E3E8", W);
            SurfacesBuilder.Finish("Wall_Padding", "padding", "2D4978", W);
            SurfacesBuilder.Finish("Booth_Wall", "wall_panel", "E3E3E1", W);
            SurfacesBuilder.Finish("Booth_Ceiling", "wall_panel", "E5E5E3", C);
            SurfacesBuilder.Finish("Vault_Wall", "wall_panel", "979BA3", W);
            // bare metals (the texture's mask says metal): galvanized zinc and steel at their own reflectances
            SurfacesBuilder.Finish("Shop_Ceiling", "corrugated", "D5D8DA", C);
            SurfacesBuilder.Finish("Booth_Floor", "grating", "D5D8DA", F);
            SurfacesBuilder.Finish("Vault_Floor", "diamond_plate", "C4C5C7", F);
            // bare grimy plate of the derelict props (Steel parts)
            Pbr("Real_GrimePlate", "metal_plate", new Color(0.45f, 0.5f, 0.5f), 0.85f);
            // the derelict family's own surfaces (self-made, Tools/Blender/derelict_textures.py)
            void Dr(string name, string id, Color tint, float smooth = 1f)
            {
                var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
                SetPbr(m, $"{DerelictTextures}/{id}", tint, smooth);
                EditorUtility.SetDirty(m);
                StyleKitBuilder.Kit[name] = m;
            }
            Dr("Dr_SteelPanels", "dr_steel_panels", Color.white);
            Dr("Dr_FloorPlate", "dr_floor_plate", Color.white);
            Dr("Dr_CeilingVents", "dr_ceiling_vents", Color.white);
            Dr("Dr_PaintedMetal", "dr_painted_metal", Color.white);
            Dr("Dr_Rust", "dr_rust", Color.white);
            Dr("Dr_Composite", "dr_composite", Color.white);
            Dr("Dr_Vinyl", "dr_vinyl", Color.white);
            var screen = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/Dr_Screen.mat");          // dead terminals: a faint sick-green glow
            screen.SetColor("_BaseColor", new Color(0.02f, 0.04f, 0.035f));
            screen.SetFloat("_Smoothness", 0.85f);
            screen.EnableKeyword("_EMISSION");
            screen.SetColor("_EmissionColor", new Color(0.25f, 1f, 0.75f) * 0.36f); // decor: a faint glow, never drawing the eye
            screen.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission | MaterialGlobalIlluminationFlags.RealtimeDirectEmission; // (URP 17.7: _EMISSION follows RealtimeDirectEmission)
            EditorUtility.SetDirty(screen);
            StyleKitBuilder.Kit["Dr_Screen"] = screen;
            // decay decals (soft transparent stains) and posters (torn paper: alpha clipped)
            foreach (var id in new[] { "floor_rust", "floor_oil", "floor_scorch", "floor_rubble", "wall_leak", "wall_mold", "wall_peel", "wall_scorch", "wall_rust" })
                StyleKitBuilder.Kit[$"Dc_{id}"] = DecalMaterial($"Dc_{id}", $"{DerelictDecals}/{id}.png", id == "floor_oil" ? 0.85f : 0.2f, clip: false);
            for (int i = 0; i < 6; i++)
                StyleKitBuilder.Kit[$"Dc_poster_{i}"] = DecalMaterial($"Dc_poster_{i}", $"{DerelictDecals}/poster_{i}.png", 0.15f, clip: true);
            // computer screens: the terminal's last report and CCTV snow, glowing through their image; dead dark glass
            Material ScreenImage(string name, string image, float glow)
            {
                var m = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");
                m.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.03f));
                m.SetTexture("_BaseMap", Tex($"{DerelictDecals}/{image}.png"));
                m.SetFloat("_Smoothness", 0.9f);
                m.SetFloat("_Metallic", 0f);
                m.EnableKeyword("_EMISSION");
                m.SetTexture("_EmissionMap", Tex($"{DerelictDecals}/{image}.png"));
                m.SetColor("_EmissionColor", Color.white * glow);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission | MaterialGlobalIlluminationFlags.RealtimeDirectEmission; // (URP 17.7: _EMISSION follows RealtimeDirectEmission)
                EditorUtility.SetDirty(m);
                StyleKitBuilder.Kit[name] = m;
                return m;
            }
            ScreenImage("Dr_ScreenText", "screen_terminal", 0.45f);
            ScreenImage("Dr_ScreenStatic", "screen_static", 0.33f);
            var glass = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/Dr_Glass.mat");
            glass.SetColor("_BaseColor", new Color(0.015f, 0.018f, 0.02f));
            glass.SetFloat("_Smoothness", 0.92f);
            EditorUtility.SetDirty(glass);
            StyleKitBuilder.Kit["Dr_Glass"] = glass;
            var rubber = LitAsset($"{StyleKitBuilder.KitMaterialsDir}/Dr_Rubber.mat");          // cables, hoses, rubber feet
            rubber.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.035f));
            rubber.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(rubber);
            StyleKitBuilder.Kit["Dr_Rubber"] = rubber;
            // PS1 / Lethal Company: tiny pixel textures, tinted
            Px("Px_Plate", "metal_plate", new Color(0.75f, 0.72f, 0.65f));
            Px("Px_Corrugated", "corrugated_iron_02", new Color(0.62f, 0.7f, 0.64f));
            Px("Px_Rust", "green_metal_rust", new Color(0.85f, 0.65f, 0.45f));
            Px("Px_Concrete", "concrete_wall_006", new Color(0.7f, 0.7f, 0.68f));
            Px("Px_Pipe", "painted_metal_shutter", new Color(0.45f, 0.62f, 0.5f));
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Every lit, non-glowing material of the world in every family: matte flat colours (low-poly), glossy saturated
        /// plastic (toy), tiny pixel textures (lo-fi), matte (clean), scanned PBR surfaces (realistic). Walls, floors and
        /// ceilings (stretched cubes) only change their finish — the style finishes cover them.
        /// </summary>
        internal static MaterialVariants[] BuildMaterialVariants()
        {
            static bool Plain(Material m) => Stealth.Level.MaterialGloss.Plain(m.shader) && !m.IsKeywordEnabled("_EMISSION");
            var originals = new[] { "Environment", "Props", "Robots" }.SelectMany(StylesBuilder.MaterialsIn).Where(Plain).ToArray();
            var items = StylesBuilder.MaterialsIn("Items").Where(m => Plain(m) && SurfacesBuilder.ItemSurfaces.ContainsKey(m.name)).ToArray();
            var sets = new List<MaterialVariants>();
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily)))
            {
                if (!ModelFamilies.InUse(f) || f == ModelFamily.None) continue;
                var to = new List<Material>();
                // the items are made of something only among scanned surfaces; elsewhere they stay as painted
                var here = f == ModelFamily.Realistic ? originals.Concat(items).ToArray() : originals;
                foreach (var o in here)
                {
                    var m = LitAsset($"{FamilyMaterialsDir}/{f}/{o.name}.mat");
                    m.CopyPropertiesFromMaterial(o);
                    m.shaderKeywords = o.shaderKeywords;
                    if (SurfacesBuilder.ItemSurfaces.TryGetValue(o.name, out var item) && items.Contains(o))
                    {
                        if (AssetDatabase.IsValidFolder($"{SurfacesBuilder.SurfaceTextures}/{item.surface}")) SurfacesBuilder.SetSurface(m, item.surface, o.GetColor("_BaseColor"), item.scale, thing: true);
                    }
                    else if (f == ModelFamily.Realistic && SurfacesBuilder.FamilySurfaces.TryGetValue(o.name, out var made))
                    {
                        SurfacesBuilder.SetSurface(m, made.surface, o.GetColor("_BaseColor"), made.scale, thing: made.scale < 1f); // (its _Metallic reset: no half-metal)
                    }
                    else FamilyLook(m, o, f);
                    EditorUtility.SetDirty(m);
                    to.Add(m);
                }
                var from = here.ToList();
                // the derelict complex has no power: every screen is dead dark glass, not a glowing panel
                var screen = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/Props/PropScreen.mat");
                if (f == ModelFamily.Derelict && screen != null && StyleKitBuilder.K("Dr_Glass") != null) { from.Add(screen); to.Add(StyleKitBuilder.K("Dr_Glass")); }
                // (and the film viewer's lit front, its own material since 2026-12-15: dark there too)
                var viewer = AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Art/Materials/Props/ViewerLit.mat");
                if (f == ModelFamily.Derelict && viewer != null && StyleKitBuilder.K("Dr_Glass") != null) { from.Add(viewer); to.Add(StyleKitBuilder.K("Dr_Glass")); }
                sets.Add(new MaterialVariants { Family = f, From = from.ToArray(), To = to.ToArray() });
            }
            AssetDatabase.SaveAssets();
            return sets.ToArray();
        }

        /// <summary>How each wear level tiles (UVs are metres): one tile per ~2 m, so rust patches never repeat on one piece.</summary>
        static readonly float[] WearTiling = { 0.5f, 0.5f, 0.45f, 0.45f, 0.4f };

        /// <summary>
        /// Wear levels of the derelict painted metal (Art/Textures/Derelict/dr_painted_metal_w0..w4, clean to rotten): a copy
        /// of every material that wears that paint — the family versions and the kit's Dr_PaintedMetal — per level.
        /// </summary>
        internal static WearVariants[] BuildWearVariants(MaterialVariants[] sets)
        {
            var paint = Tex($"{DerelictTextures}/dr_painted_metal/albedo.jpg");
            if (paint == null || Tex($"{DerelictTextures}/dr_painted_metal_w0/albedo.jpg") == null) return new WearVariants[0];
            var bases = sets.Where(s => s.Family == ModelFamily.Derelict).SelectMany(s => s.To)
                .Append(StyleKitBuilder.K("Dr_PaintedMetal"))
                .Where(m => m != null && m.GetTexture("_BaseMap") == paint).Distinct().ToList();
            string dir = $"{FamilyMaterialsDir}/Derelict/Wear";
            EnsureFolder(dir);
            var list = new List<WearVariants>();
            foreach (var b in bases)
            {
                var to = new Material[WearTiling.Length];
                for (int k = 0; k < to.Length; k++)
                {
                    var m = LitAsset($"{dir}/{b.name}_W{k}.mat");
                    m.CopyPropertiesFromMaterial(b);
                    m.shaderKeywords = b.shaderKeywords;
                    string folder = $"{DerelictTextures}/dr_painted_metal_w{k}";
                    m.SetTexture("_BaseMap", Tex($"{folder}/albedo.jpg"));
                    m.SetTexture("_BumpMap", Tex($"{folder}/normal.jpg"));
                    var mask = Tex($"{folder}/mask.png");
                    m.SetTexture("_MetallicGlossMap", mask);
                    m.SetTexture("_OcclusionMap", mask);
                    // one tile of paint and rust covers ~2 m (its patches do not repeat across a door or a cabinet);
                    // the fine grain is the detail map, ~3 tiles a metre
                    m.SetTextureScale("_BaseMap", Vector2.one * WearTiling[k]);
                    var detail = $"{DerelictTextures}/dr_paint_detail";
                    m.SetTexture("_DetailAlbedoMap", Tex($"{detail}/albedo.jpg"));
                    m.SetTextureScale("_DetailAlbedoMap", Vector2.one * 3f);
                    m.SetFloat("_DetailAlbedoMapScale", 1f);
                    m.SetTexture("_DetailNormalMap", Tex($"{detail}/normal.jpg"));
                    m.SetFloat("_DetailNormalMapScale", 0.8f);
                    m.EnableKeyword("_DETAIL_MULX2");
                    EditorUtility.SetDirty(m);
                    to[k] = m;
                }
                list.Add(new WearVariants { From = b, To = to });
            }
            AssetDatabase.SaveAssets();
            return list.ToArray();
        }

        internal static Color Saturate(Color c, float k, float bright = 1f)
        {
            float grey = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            var o = Color.LerpUnclamped(new Color(grey, grey, grey), c, k) * bright;
            o.a = c.a;
            return o;
        }

        /// <summary>What a material becomes in a family, judged by its name (Wood, Fabric, Metal, …Body).</summary>
        static void FamilyLook(Material m, Material o, ModelFamily f)
        {
            if (o.GetTexture("_BaseMap") != null) return; // printed (covers, spines): the picture is the thing
            // see-through (glass, water, webs): a family's opaque scan would make the glass a textured film that mirrors
            // nothing (the derelict family's composite did — reflections off, nothing to see); it stays as the game made it
            if (o.renderQueue >= (int)RenderQueue.Transparent) return;
            string n = o.name;
            bool structure = n is "Wall" or "Floor" or "Ceiling" or "OutsideGround" or "Blinds" or "WindowFrame";
            bool wood = n.Contains("Wood") || n == "DoorFrame" || n == "PingPong";
            bool fabric = n.Contains("Fabric") || n.Contains("BeanBag");
            bool metal = n.Contains("Metal") || n.Contains("Rack") || n.Contains("Stall") || n.Contains("Housing") ||
                         n.Contains("Hatch") || n.Contains("LaserPost") || n.Contains("Accent") || n.Contains("Keypad");
            bool painted = n.EndsWith("Body") || n.Contains("Vending") || n.Contains("Arcade") || n.Contains("Locker") || n == "Door";
            bool pot = n.Contains("Pot");
            var c = o.GetColor("_BaseColor");
            switch (f)
            {
                case ModelFamily.Realistic:
                    if (structure) break;
                    if (wood) SetPbr(m, $"{ExternalTextures}/dark_wood", Color.white);
                    else if (fabric) SetPbr(m, $"{ExternalTextures}/dirty_carpet", Saturate(c, 1f, 1.5f));
                    else if (pot) SetPbr(m, $"{ExternalTextures}/concrete_floor_01", c * 1.3f);
                    // Bare metal and painted furniture keep their own colour, smooth: no scan fits them. The ones tried
                    // read as something else on every piece — tread plate on each handle, post, vault door and terminal
                    // (rusty flooring), a roller shutter's slats across each cabinet, desk and locker.
                    // Metal parts are bare steel or painted steel, each on its own surface, never half of each (_Metallic
                    // 0.35, flat: neither). Houses put their own on most of them (MaterialSurfaces); this is what the rest
                    // wear: the hatch and props outside houses (the car bench has its own, FamilySurfaces).
                    else if (metal) SurfacesBuilder.SetSurface(m, n == "Metal" ? "steel" : "powdercoat", c, 0.6f, thing: true);
                    else if (painted) { m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.38f); }
                    break;
                case ModelFamily.Derelict:
                    // everything is industrial now: wood becomes painted steel, fabric cracked vinyl, plastic yellowed composite
                    // the bare wall (posts at the joints of bent walls, where no finish goes), window frames and blinds:
                    // dark painted steel, not the plain look's white
                    if (n is "Wall" or "WindowFrame") { SetPbr(m, $"{DerelictTextures}/dr_painted_metal", new Color(0.75f, 0.75f, 0.75f), 1f, 1.5f); break; }
                    if (n == "Blinds") { SetPbr(m, $"{DerelictTextures}/dr_painted_metal", new Color(0.6f, 0.6f, 0.58f), 1f, 2f); break; }
                    // the ground outside: dark mud with gravel and broken concrete (the yard and the land to the horizon)
                    if (n == "OutsideGround") { SetPbr(m, $"{DerelictTextures}/dr_earth", Color.white, 1f, 0.25f); break; }
                    if (structure) break;
                    if (fabric) SetPbr(m, $"{DerelictTextures}/dr_vinyl", Saturate(c, 0.4f, 1.6f), 1f, 2f);
                    else if (pot) SetPbr(m, $"{DerelictTextures}/dr_composite", Color.white, 1f, 2f);
                    else if (metal) SetPbr(m, $"{DerelictTextures}/dr_painted_metal", Saturate(c, 0.3f, 1.8f), 1f, 1.5f);
                    else if (wood) SetPbr(m, $"{DerelictTextures}/dr_painted_metal", Color.white, 1f, 1.5f);
                    else if (painted) SetPbr(m, $"{DerelictTextures}/dr_painted_metal", Saturate(c, 0.35f, 1.7f), 1f, n == "Door" ? 1.4f : 0.6f); // doors: the paint as fine as on the walls
                    else SetPbr(m, $"{DerelictTextures}/dr_composite", Saturate(c, 0.3f, 1.5f), 1f, 2f);
                    break;
            }
        }

        /// <summary>Scans that stand for a piece of ours with a screen: they get a computer of their own (our screen is hidden with the rest).</summary>
        static readonly HashSet<string> ScannedMonitors = new() { "metal_office_desk" };

        /// <summary>A screen, keyboard and mouse (Tools/Blender/desk_monitor.py) on a scanned desk's top, kept in shape whatever the desk is stretched by.</summary>
        static void AddMonitor(GameObject desk, Bounds bounds, Vector3 stretch)
        {
            var m = Model("desk_monitor");
            m.name = "Monitor";
            m.transform.SetParent(desk.transform, false);
            m.transform.localScale = new Vector3(1f / stretch.x, 1f / stretch.y, 1f / stretch.z);
            m.transform.localPosition = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z - 0.12f / stretch.z);
            var plastic = LitAsset($"{FamilyMaterialsDir}/Scanned/desk_monitor.mat");
            plastic.SetColor("_BaseColor", new Color(0.035f, 0.036f, 0.038f));
            plastic.SetFloat("_Smoothness", 0.42f);
            EditorUtility.SetDirty(plastic);
            foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = r.name.StartsWith("Eye") ? M("PropScreen") : LevelPrefabBuilder.MachineMaterial(r.name) is { } made ? M(made) : plastic;
                r.shadowCastingMode = r.name.StartsWith("Eye") ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
            foreach (var c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        }

        /// <summary>
        /// Prefabs of the scanned CC0 furniture (Art/External/Models, materials from their texture folders) and where each
        /// goes: stretched into the bounds of our model (never larger, at most 25 % out of proportion), standing on its floor.
        /// </summary>
        internal static PropReplacement[] BuildPropReplacements()
        {
            var list = new List<PropReplacement>();
            list.AddRange(BuildDerelictProps());
            if (!AssetDatabase.IsValidFolder(ExternalModels)) return list.ToArray();
            EnsureFolder($"{StyleKitBuilder.KitPrefabsDir}/Scanned");
            // the scans are heavy (the potted plant 70 thousand triangles, a box 17): the importer makes their lower
            // levels of detail, the renderer picks one by the size on screen — a room of plants was a third of a frame's triangles
            foreach (var path in Directory.GetFiles(ExternalModels, "*.fbx"))
                if (AssetImporter.GetAtPath(path.Replace('\\', '/')) is ModelImporter scan && !scan.generateMeshLods)
                {
                    scan.generateMeshLods = true;
                    scan.SaveAndReimport();
                }
            foreach (var (id, ours) in RealisticProps)
            {
                var fbx = $"{ExternalModels}/{id}.fbx";
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (imp == null) continue;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.SaveAndReimport(); }
                string ourPath;
                try { ourPath = ModelPath(ours); }
                catch (FileNotFoundException) { continue; }
                var ob = BoundsOf(AssetDatabase.LoadAssetAtPath<GameObject>(ourPath), skipGlow: true);
                var nb = BoundsOf(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                var s = new Vector3(ob.size.x / nb.size.x, ob.size.y / nb.size.y, ob.size.z / nb.size.z);
                float mean = Mathf.Pow(s.x * s.y * s.z, 1f / 3f);
                s = new Vector3(Mathf.Min(s.x, mean * 1.25f), Mathf.Min(s.y, mean * 1.25f), Mathf.Min(s.z, mean * 1.25f));
                bool ownScreen = ScannedMonitors.Contains(id);
                Material Fill(int i)
                {
                    var folder = $"{ExternalModels}/{id}/{id}_{i}";
                    var m = LitAsset($"{FamilyMaterialsDir}/Scanned/{id}_{i}.mat");
                    if (i > 0 && !AssetDatabase.IsValidFolder(folder)) ScanGlass(m); // (a second material with no pictures of its own: the scan's glass — the clock's face cover)
                    else SetPbr(m, AssetDatabase.IsValidFolder(folder) ? folder : $"{ExternalModels}/{id}/{id}_0", Color.white);
                    EditorUtility.SetDirty(m);
                    return m;
                }
                var prefab = Prefab($"{StyleKitBuilder.KitPrefabsDir}/Scanned/{id}.prefab", () =>
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                    go.name = id;
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        var mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = Fill(i);
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = ShadowCastingMode.On;
                        // (the importer measures a leaf's simplifying by its thin edge: the engine drew all 80 thousand triangles of
                        // the plant down to 57 pixels of height, in every shadow map too; the third level looks the same from a step away,
                        // from the fourth on its pot falls in to a wedge: always the third)
                        if (id == "potted_plant_02") r.forceMeshLod = 2;
                    }
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    if (ownScreen) AddMonitor(go, nb, s);
                    return go;
                });
                // (the materials on every pass, not only when the prefab is first made: the clock's glass, added later, never
                // reached its kept prefab and stayed an opaque copy of the face's picture — a chrome disc in the game)
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    for (int i = 0; i < r.sharedMaterials.Length; i++) Fill(i);
                var ourMeshes = AssetDatabase.LoadAllAssetsAtPath(ourPath).OfType<Mesh>().ToArray();
                var key = ourMeshes.FirstOrDefault(m => m.name == "Body") ?? ourMeshes.FirstOrDefault();
                if (key == null) continue;
                var pos = new Vector3(ob.center.x - nb.center.x * s.x, ob.min.y - nb.min.y * s.y, ob.center.z - nb.center.z * s.z);
                list.Add(new PropReplacement { Family = ModelFamily.Realistic, Key = key, Prefab = FamilyContentBuilder.LoadableOf(prefab), Position = pos, Scale = s, HideGlow = ownScreen });
            }
            AssetDatabase.SaveAssets();
            return list.ToArray();
        }

        /// <summary>
        /// The derelict family's furniture (self-made, Tools/Blender/derelict_props.py): one FBX per our model, its parts named
        /// by surface (Paint, Composite, Rust, Vinyl, Rubber, Screen, Steel). Fitted into our model's bounds like the scans.
        /// </summary>
        static List<PropReplacement> BuildDerelictProps()
        {
            var list = new List<PropReplacement>();
            if (!AssetDatabase.IsValidFolder(DerelictPropsDir)) return list;
            EnsureFolder($"{StyleKitBuilder.KitPrefabsDir}/Derelict/Props");
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { DerelictPropsDir }))
            {
                var fbx = AssetDatabase.GUIDToAssetPath(guid);
                var ours = Path.GetFileNameWithoutExtension(fbx);
                var imp = AssetImporter.GetAtPath(fbx) as ModelImporter;
                if (imp == null) continue;
                if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.SaveAndReimport(); }
                var prefab = Prefab($"{StyleKitBuilder.KitPrefabsDir}/Derelict/Props/{ours}.prefab", () =>
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
                    go.name = $"{ours}_derelict";
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.sharedMaterial = DerelictSurface(r.gameObject.name);
                        r.shadowCastingMode = ShadowCastingMode.On;
                    }
                    foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                    return go;
                });
                string ourPath;
                try { ourPath = ModelPath(ours); }
                catch (FileNotFoundException) { continue; }
                var ourMeshes = AssetDatabase.LoadAllAssetsAtPath(ourPath).OfType<Mesh>().ToArray();
                var key = ourMeshes.FirstOrDefault(m => m.name == "Body") ?? ourMeshes.FirstOrDefault();
                if (key == null) continue;
                var ob = BoundsOf(AssetDatabase.LoadAssetAtPath<GameObject>(ourPath), skipGlow: true);
                var nb = BoundsOf(prefab);
                // modelled to our model's size: only a small correction, never noticeably larger than the original
                // ...but never squashed in height: a derelict desk or table is taller than ours only by what stands on it
                // (a CRT, binders), and it is built to the game's heights (derelict_props.DESK_TOP_NEW) — squashing it
                // lowered the desk top to 0.6 m and flattened the monitor
                float sy = nb.size.y > ob.size.y * 1.05f ? 1f : Mathf.Min(1.05f, ob.size.y / nb.size.y);
                var s = new Vector3(Mathf.Min(1.05f, ob.size.x / nb.size.x), sy, Mathf.Min(1.05f, ob.size.z / nb.size.z));
                var pos = new Vector3(ob.center.x - nb.center.x * s.x, ob.min.y - nb.min.y * s.y, ob.center.z - nb.center.z * s.z);
                bool ownScreens = prefab.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.name.StartsWith("Screen") || r.name.StartsWith("Glass"));
                list.Add(new PropReplacement { Family = ModelFamily.Derelict, Key = key, Prefab = FamilyContentBuilder.LoadableOf(prefab), Position = pos, Scale = s, HideGlow = ownScreens });
            }
            AssetDatabase.SaveAssets();
            return list;
        }

        /// <summary>The material of a derelict prop part by its name prefix.</summary>
        static Material DerelictSurface(string part)
        {
            if (part.StartsWith("ScreenText")) return StyleKitBuilder.K("Dr_ScreenText");
            if (part.StartsWith("ScreenStatic")) return StyleKitBuilder.K("Dr_ScreenStatic");
            if (part.StartsWith("Glass")) return StyleKitBuilder.K("Dr_Glass");
            if (part.StartsWith("Screen")) return StyleKitBuilder.K("Dr_Screen");
            if (part.StartsWith("Composite")) return StyleKitBuilder.K("Dr_Composite");
            if (part.StartsWith("Rust")) return StyleKitBuilder.K("Dr_Rust");
            if (part.StartsWith("Vinyl")) return StyleKitBuilder.K("Dr_Vinyl");
            if (part.StartsWith("Rubber")) return StyleKitBuilder.K("Dr_Rubber");
            if (part.StartsWith("Steel")) return StyleKitBuilder.K("Real_GrimePlate");
            return StyleKitBuilder.K("Dr_PaintedMetal");
        }

        /// <summary>Bounds of all renderers of a model asset in its own space (without the glowing Eye parts if asked).</summary>
        static Bounds BoundsOf(GameObject asset, bool skipGlow = false)
        {
            var go = (GameObject)Object.Instantiate(asset);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            Bounds b = default;
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (skipGlow && r.gameObject.name.StartsWith("Eye")) continue;
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            Object.DestroyImmediate(go);
            return b;
        }
    }
}
