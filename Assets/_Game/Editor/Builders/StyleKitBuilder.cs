using Stealth.Configs;
using Stealth.Level;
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
    /// The asset builder's style kit (see <see cref="AssetBuilder"/>): BuildKitMaterials, BuildStyleKits, BuildStyleKit, BuildShadowCaster, BuildBatchHolder, BuildMeshVariants.
    /// </summary>
    public static class StyleKitBuilder
    {
        const string KitModelsDir = ModelsDir + "/StyleKit";

        internal const string KitPrefabsDir = PrefabsDir + "/StyleKit";

        internal const string KitMaterialsDir = StylesBuilder.StylesDir + "/Kit";

        const string FinishTexturesDir = Root + "/Art/Textures/Finishes";

        const string StyleModelsDir = ModelsDir + "/Styles";

        /// <summary>Materials of the style architecture by name (filled by <see cref="BuildKitMaterials"/>).</summary>
        internal static readonly Dictionary<string, Material> Kit = new();

        internal static Material K(string name) => Kit.TryGetValue(name, out var m) ? m : null;

        /// <summary>The derelict decals that exist (Art/Textures/Derelict/Decals: absent on a checkout without them).</summary>
        internal static Material[] KitDecals(params string[] names) => names.Select(K).Where(m => m != null).ToArray();

        /// <summary>
        /// Lit materials for the style architecture and the floor and wall finishes (textures from
        /// Tools/Art/generate_textures.py). Rebuilt every time: they are generated, not tuned by hand.
        /// </summary>
        internal static void BuildKitMaterials()
        {
            EnsureFolder(KitMaterialsDir);
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { FinishTexturesDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                bool glow = path.EndsWith("_glow.png");
                if (imp.wrapMode == TextureWrapMode.Repeat && imp.anisoLevel == 4 && imp.sRGBTexture == !glow) continue;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.anisoLevel = 4;
                imp.mipmapEnabled = true;
                imp.sRGBTexture = !glow;
                imp.SaveAndReimport();
            }

            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{FinishTexturesDir}/{n}.png");
            void Mat(string name, Color color, string tex = null, float smooth = 0.25f, float metal = 0f, string glowTex = null, Color? glow = null)
            {
                var path = $"{KitMaterialsDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                // what glows is a plain lit material (Stealth/Lit: it has emission); the rest is drawn like everything else, Stealth/Surface: the same
                // shading, wear and lamps' highlights on the floors, walls and ceilings as on the things in the room
                var shader = Shader.Find(glow.HasValue ? Stealth.Level.MaterialGloss.RoomLitShader : "Stealth/Surface");
                if (m == null)
                {
                    m = new Material(shader);
                    AssetDatabase.CreateAsset(m, path);
                }
                else if (m.shader != shader) m.shader = shader;
                m.SetColor("_BaseColor", color);
                m.SetTexture("_BaseMap", tex != null ? T(tex) : null);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                if (!glow.HasValue) KitWear(m, name);
                if (glow.HasValue)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", glow.Value);
                    m.SetTexture("_EmissionMap", glowTex != null ? T(glowTex) : null);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission | MaterialGlobalIlluminationFlags.RealtimeDirectEmission; // (URP 17.7: _EMISSION follows RealtimeDirectEmission)
                }
                else
                {
                    m.DisableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                EditorUtility.SetDirty(m);
                Kit[name] = m;
            }

            // floors
            Mat("Floor_Diamond", new Color(0.74f, 0.73f, 0.71f), "diamondplate", 0.45f, 1f); // (a metal is a metal: 0.6 of one at a dielectric's colour until 2026-12-12)
            Mat("Floor_Checker", new Color(0.86f, 0.8f, 0.7f), "checker", 0.55f);
            Mat("Floor_Marble", new Color(0.93f, 0.9f, 0.84f), "marble", 0.75f);
            Mat("Floor_Planks", new Color(0.5f, 0.36f, 0.24f), "planks", 0.3f);
            Mat("Floor_PlanksPale", new Color(0.78f, 0.76f, 0.7f), "planks", 0.2f);
            Mat("Floor_Parquet", new Color(0.62f, 0.46f, 0.3f), "parquet", 0.45f);
            Mat("Floor_ToonTiles", new Color(0.62f, 0.8f, 0.9f), "bigtiles", 0.3f);
            Mat("Floor_Concrete", new Color(0.72f, 0.72f, 0.7f), "concrete", 0.15f);
            Mat("Floor_ConcreteWhite", new Color(0.96f, 0.97f, 0.99f), "concrete", 0.3f);
            // the themed rooms' floors (StyleGeometry.RoomFloors)
            Mat("Floor_SmallTiles", new Color(0.9f, 0.93f, 0.95f), "smalltiles", 0.6f);
            Mat("Floor_Rubber", new Color(0.8f, 0.8f, 0.84f), "rubber", 0.15f);
            Mat("Floor_CarpetGreen", new Color(0.3f, 0.48f, 0.36f), "carpet", 0.05f);
            Mat("Floor_CarpetBlue", new Color(0.52f, 0.63f, 0.86f), "carpet", 0.05f);
            Mat("Floor_CarpetCharcoal", new Color(0.52f, 0.53f, 0.57f), "carpet", 0.05f);
            Mat("Floor_CarpetRed", new Color(0.62f, 0.24f, 0.22f), "carpet", 0.05f);
            Mat("Floor_Lino", new Color(0.72f, 0.84f, 0.8f), "bigtiles", 0.62f);   // sheet lino, polished: the lamps lie in it
            Mat("Floor_Grid", new Color(0.32f, 0.32f, 0.38f), "gridtiles", 0.6f, 0f, "gridtiles_glow", new Color(0.2f, 1.6f, 1.8f));
            // walls
            Mat("Wall_Corrugated", new Color(0.42f, 0.48f, 0.44f), "corrugated", 0.35f, 0f); // (painted sheet: the paint is no metal)
            Mat("Wall_Damask", new Color(0.5f, 0.14f, 0.13f), "damask", 0.2f);
            Mat("Wall_PlasterWarm", new Color(0.92f, 0.86f, 0.76f), "plaster", 0.15f);
            Mat("Wall_PlasterOld", new Color(0.74f, 0.7f, 0.58f), "plaster", 0.1f);
            Mat("Wall_PlasterPale", new Color(0.74f, 0.8f, 0.88f), "plaster", 0.15f);
            Mat("Wall_PlasterToon", new Color(0.98f, 0.72f, 0.5f), "plaster", 0.1f);
            Mat("Wall_Brick", new Color(0.66f, 0.38f, 0.3f), "brick", 0.1f);
            Mat("Wall_Boards", new Color(0.78f, 0.76f, 0.68f), "boards", 0.15f);
            Mat("Wall_Hatch", new Color(0.78f, 0.78f, 0.76f), "hatch", 0.1f);
            Mat("Wall_Panels", new Color(0.96f, 0.97f, 0.99f), "panels", 0.35f);
            Mat("Wall_Circuit", new Color(0.24f, 0.24f, 0.3f), "circuit", 0.5f, 0f, "circuit_glow", new Color(0.15f, 1.3f, 1.5f));
            // the themed rooms' walls and ceilings (StyleGeometry.RoomLooks): tiles, paint, padding, plain and acoustic ceilings
            Mat("Wall_TilesWhite", new Color(0.93f, 0.95f, 0.96f), "smalltiles", 0.65f);
            Mat("Wall_TilesMint", new Color(0.7f, 0.85f, 0.8f), "smalltiles", 0.6f);
            Mat("Wall_TilesCream", new Color(0.95f, 0.89f, 0.76f), "smalltiles", 0.6f);
            Mat("Wall_PaintWhite", new Color(0.9f, 0.91f, 0.9f), "plaster", 0.15f);
            Mat("Wall_Concrete", new Color(0.7f, 0.7f, 0.68f), "concrete", 0.1f);
            Mat("Wall_Padding", new Color(0.2f, 0.32f, 0.52f), "panels", 0.2f);
            Mat("Ceiling_Plain", new Color(1.06f, 1.06f, 1.04f), "plaster", 0.1f); // (with its picture: 0.8, a white ceiling)
            Mat("Ceiling_Acoustic", new Color(0.9f, 0.9f, 0.87f), "panels", 0.1f);
            Mat("Ceiling_Concrete", new Color(0.8f, 0.8f, 0.8f), "concrete", 0.1f);
            // trims and parts
            Mat("Trim_WoodDark", new Color(0.24f, 0.14f, 0.08f), null, 0.45f);
            Mat("Trim_WoodMid", new Color(0.46f, 0.3f, 0.18f), null, 0.35f);
            Mat("Trim_White", new Color(0.93f, 0.93f, 0.9f), null, 0.3f);
            Mat("Trim_PaleBlue", new Color(0.6f, 0.68f, 0.78f), null, 0.3f);
            Mat("Trim_Stone", new Color(0.84f, 0.82f, 0.76f), "marble", 0.55f);
            Mat("Trim_Metal", new Color(0.76f, 0.77f, 0.79f), null, 0.5f, 1f); // (steel: a metal at a metal's colour - 0.8 of one at a dielectric's grey until 2026-12-12)
            Mat("Trim_Rust", new Color(0.42f, 0.27f, 0.17f), null, 0.3f, 0f); // (rust is an oxide: no metal)
            Mat("Trim_Brass", new Color(0.95f, 0.87f, 0.62f), null, 0.6f, 1f); // (brass mirrors 0.91 / 0.78 / 0.42 of the light, linear)
            Mat("Threshold", new Color(0.3f, 0.29f, 0.27f), null, 0.12f); // a worn, dull strip: nobody looks at it
            Mat("Trim_Black", new Color(0.07f, 0.07f, 0.08f), null, 0.4f);
            Mat("Trim_Toon", new Color(0.98f, 0.55f, 0.22f), null, 0.2f);
            Mat("Trim_Olive", new Color(0.32f, 0.3f, 0.2f), null, 0.2f);
            Mat("Pipe_Green", new Color(0.24f, 0.36f, 0.28f), null, 0.4f, 0f); // (painted)
            Mat("Panel_WoodDark", new Color(0.3f, 0.18f, 0.1f), "boards", 0.4f);
            Mat("Panel_PaleBlue", new Color(0.66f, 0.74f, 0.84f), null, 0.3f);
            // the bank vault in every style: brushed steel panels, a clean steel floor plate
            Mat("Vault_Wall", new Color(0.74f, 0.76f, 0.8f), "vaultsteel", 0.6f, 0f); // (painted steel panels: 0.35 of a metal until 2026-12-12; all metal, the room would mirror only itself)
            Mat("Vault_Floor", new Color(0.76f, 0.77f, 0.79f), "diamondplate", 0.5f, 1f);
            // the auto repair shop (Data/Styles/Houses/Garage): painted block, a blue-grey band, epoxy, a metal deck; the paint booth
            Mat("Shop_Wall", new Color(0.86f, 0.87f, 0.85f), "blockwall", 0.2f);
            Mat("Shop_WallLower", new Color(0.32f, 0.37f, 0.44f), "blockwall", 0.3f);
            Mat("Shop_Floor", new Color(0.62f, 0.64f, 0.66f), "epoxy", 0.7f);
            Mat("Shop_Ceiling", new Color(0.78f, 0.8f, 0.82f), "corrugated", 0.4f, 1f); // (galvanized sheet)
            Mat("Booth_Wall", new Color(0.97f, 0.97f, 0.96f), "boothwall", 0.15f);
            Mat("Booth_Floor", new Color(0.76f, 0.77f, 0.79f), "grating", 0.45f, 1f);
            Mat("Booth_Ceiling", new Color(0.98f, 0.98f, 0.97f), "boothwall", 0.1f);
            // the hospital (Data/Styles/Houses/Hospital)
            Mat("Clinic_Wall", new Color(0.95f, 0.94f, 0.9f), "plaster", 0.38f);   // washable eggshell paint
            Mat("Clinic_WardWall", new Color(0.95f, 0.9f, 0.82f), "plaster", 0.38f);
            Mat("Clinic_Guard", new Color(0.6f, 0.71f, 0.78f), "panels", 0.6f);    // vinyl wall protection
            Mat("Clinic_Ceiling", new Color(0.95f, 0.95f, 0.93f), "panels", 0.1f);
            Mat("Clinic_Floor", new Color(0.74f, 0.78f, 0.8f), "vinyl", 0.72f);   // polished sheet vinyl: the lamps lie in it
            Mat("Theatre_Wall", new Color(0.94f, 0.96f, 0.95f), "panels", 0.45f);
            Mat("Theatre_Floor", new Color(0.54f, 0.64f, 0.61f), "vinyl", 0.75f);
            // the apartment block (Data/Styles/Houses/Apartments)
            // (the pictures are dark, so the colours go over 1: the papers reflect 0.33–0.45, the floors 0.09–0.25, as a flat's do)
            Mat("Home_Wallpaper", new Color(1.18f, 1.05f, 0.83f), "damask", 0.15f);
            Mat("Home_WallpaperBed", new Color(1.01f, 1.07f, 1.18f), "damask", 0.15f);
            Mat("Home_WallpaperHall", new Color(1.1f, 0.89f, 0.72f), "damask", 0.15f);
            Mat("Home_Parquet", new Color(0.86f, 0.64f, 0.44f), "parquet", 0.35f);
            Mat("Home_Ceiling", new Color(0.94f, 0.93f, 0.9f), "plaster", 0.05f);
            Mat("Home_KitchenWall", new Color(0.9f, 0.88f, 0.76f), "plaster", 0.25f);
            Mat("Home_KitchenTile", new Color(0.86f, 0.9f, 0.88f), "smalltiles", 0.6f);
            Mat("Home_KitchenFloor", new Color(0.92f, 0.79f, 0.64f), "checker", 0.4f);
            Mat("Home_BathTile", new Color(0.82f, 0.9f, 0.93f), "smalltiles", 0.65f);
            Mat("Home_BathFloor", new Color(0.55f, 0.6f, 0.62f), "smalltiles", 0.5f);
            Mat("Home_StairWall", new Color(0.9f, 0.9f, 0.86f), "plaster", 0.1f);
            Mat("Home_StairLower", new Color(0.32f, 0.5f, 0.45f), "plaster", 0.55f);
            Mat("Home_StairFloor", new Color(1.2f, 1.08f, 0.98f), "gridtiles", 0.35f);
            Mat("Glow_White", Color.white, null, 0.5f, 0f, null, new Color(2.4f, 2.6f, 2.8f));
            Mat("Glow_Cyan", new Color(0.2f, 1f, 1f), null, 0.5f, 0f, null, new Color(0.3f, 2.6f, 3f));
            Mat("Glow_DimCyan", new Color(0.1f, 0.5f, 0.5f), null, 0.5f, 0f, null, new Color(0.1f, 0.9f, 1.05f)); // dying electronics (S16_Derelict)
            AssetDatabase.SaveAssets();
        }

        internal enum KitPart { Floor, Wall, Ceiling, Trim }

        /// <summary>Which part of a room a kit material is (from its name).</summary>
        static KitPart KitPartOf(string name)
        {
            if (name.Contains("Ceiling")) return KitPart.Ceiling;
            if (name.Contains("Floor") || name.Contains("Parquet") || name.Contains("Threshold")) return KitPart.Floor;
            if (name.Contains("Wall") || name.Contains("Tile") || name.Contains("Guard") || name.StartsWith("Panel_") || name.Contains("StairLower") || name.Contains("Padding"))
                return KitPart.Wall;
            return KitPart.Trim;
        }

        /// <summary>
        /// A kit material on Stealth/Surface: the flat mask (its smoothness and metal are the material's own numbers, no
        /// normal map — the finishes are colour only) and the wear of where it is: a wall marked where hands, chairs and
        /// feet reach and darker into its corners, a floor scuffed with dirt in its corners, a ceiling clean.
        /// </summary>
        static void KitWear(Material m, string name)
        {
            var part = KitPartOf(name);
            // (without the mask the shader reads white: every wall and floor of the game would be metal)
            var flat = FamiliesBuilder.Tex($"{SurfacesBuilder.SurfaceTextures}/flat/mask.png");
            if (flat == null) throw new System.IO.FileNotFoundException($"{SurfacesBuilder.SurfaceTextures}/flat/mask.png is missing: run python Tools/Art/generate_surfaces.py flat");
            m.SetTexture("_MetallicGlossMap", flat);
            m.SetFloat("_Finish", 1f); // (its wear lies over the world, in metres, as much as the style gives: StyleWorld.FinishWear)
            m.SetTexture("_OcclusionMap", null);
            m.SetFloat("_OcclusionStrength", 1f);
            m.SetTexture("_BumpMap", null);
            m.SetFloat("_BumpScale", 1f);
            m.SetTexture("_WearMap", FamiliesBuilder.Tex($"{SurfacesBuilder.SurfaceTextures}/wear.png"));
            m.SetTexture("_ReliefMap", FamiliesBuilder.Tex($"{SurfacesBuilder.SurfaceTextures}/relief.png"));
            m.SetFloat("_ReliefTile", 1.6f);
            m.SetFloat("_WearTile", part == KitPart.Trim ? 0.6f : 1.7f);
            m.SetFloat("_FloorHeight", Stealth.Level.LevelMetrics.FloorHeight);
            m.SetFloat("_RoomHeight", Stealth.Level.LevelMetrics.WallHeight);
            // (a metal trim worn through is the same metal, not cream primer)
            bool bare = m.GetFloat("_Metallic") > 0.5f;
            m.SetColor("_WearColor", bare ? m.GetColor("_BaseColor") : new Color(0.86f, 0.84f, 0.8f));
            m.SetFloat("_WearMetal", bare ? 1f : 0f);
            m.SetFloat("_WearSmooth", 0.3f);
            m.SetColor("_DirtColor", new Color(0.4f, 0.36f, 0.31f));
            //                                      relief clouds smudge scratch stains runs  edges corners floor band contact
            var (relief, clouds, smudges, scratches, stains, runs, edges, corners, floorDirt, band, contact) = part switch
            {
                // (slow waves and clouds are all that is left of a wall or floor from across a room: as wallpaint's and the
                // floor finishes' in AssetBuilder.Surfaces, low — more read blotchy at a distance)
                KitPart.Wall => (0.3f, 0.012f, 0.22f, 0.25f, 0.02f, 0f, 0f, 0.3f, 0f, 1f, 0.16f),
                // (no floor dirt: all of a floor is at the floor; no corner dirt: it is found on the screen, and on a floor
                // it would follow whatever stands on it — a robot would drag a brown halo across the lamps' reflections)
                KitPart.Floor => (0.12f, 0.012f, 0.1f, 0.3f, 0.03f, 0f, 0f, 0f, 0f, 0f, 0f),
                KitPart.Ceiling => (0.2f, 0.015f, 0f, 0f, 0f, 0f, 0f, 0.15f, 0f, 0f, 0f),
                _ => (0.2f, 0.02f, 0.3f, 0.3f, 0.04f, 0f, 0.3f, 0.4f, 0f, 0f, 0f),
            };
            m.SetFloat("_Relief", relief);
            m.SetFloat("_Clouds", clouds);
            m.SetFloat("_Smudges", smudges);
            m.SetFloat("_SheenVary", part == KitPart.Ceiling ? 0.25f : 0.5f);
            m.SetFloat("_SmudgeSheen", 1f);
            m.SetFloat("_Scratches", scratches);
            m.SetFloat("_Stains", stains);
            m.SetFloat("_Streaks", runs);
            m.SetFloat("_EdgeWear", edges);
            m.SetFloat("_Corners", corners);
            m.SetFloat("_FloorDirt", floorDirt);
            m.SetFloat("_WallBand", band);
            m.SetFloat("_Contact", contact);
        }

        /// <summary>Architecture kits of every family (index = ModelFamily; None = the plain kit).</summary>
        internal static StyleKit[] BuildStyleKits()
        {
            var families = (ModelFamily[])System.Enum.GetValues(typeof(ModelFamily));
            var kits = new StyleKit[families.Length];
            foreach (var f in families) kits[(int)f] = BuildStyleKit(f);
            return kits;
        }

        /// <summary>Prefabs of the architecture pieces: the kit models, no colliders, no shadows (they must not change the light).</summary>
        static StyleKit BuildStyleKit(ModelFamily family)
        {
            bool plain = family == ModelFamily.None;
            string models = plain ? KitModelsDir : $"{KitModelsDir}/{family}";
            string prefabs = plain ? KitPrefabsDir : $"{KitPrefabsDir}/{family}";
            string asset = plain ? $"{StylesBuilder.StylesDir}/StyleKit.asset" : $"{StylesBuilder.StylesDir}/StyleKit_{family}.asset";
            if (!plain && !AssetDatabase.IsValidFolder(models)) return null;
            EnsureFolder(prefabs);
            var files = new Dictionary<DecorKind, string>
            {
                [DecorKind.Baseboard] = "kit_baseboard", [DecorKind.Crown] = "kit_crown", [DecorKind.Rail] = "kit_rail",
                [DecorKind.Wainscot] = "kit_wainscot", [DecorKind.Pipes] = "kit_pipes", [DecorKind.PipeClamp] = "kit_pipe_clamp",
                [DecorKind.Strip] = "kit_strip", [DecorKind.Pilaster] = "kit_pilaster", [DecorKind.Casing] = "kit_casing",
                [DecorKind.Arch] = "kit_arch", [DecorKind.Beam] = "kit_beam", [DecorKind.IBeam] = "kit_ibeam",
                [DecorKind.Coffer] = "kit_coffer", [DecorKind.Tray] = "kit_tray", [DecorKind.TrayHanger] = "kit_tray_hanger",
                [DecorKind.PipeBend] = "kit_pipe_bend", [DecorKind.CeilingEdge] = "kit_ceiling_edge", [DecorKind.CoveBase] = "kit_cove",
                [DecorKind.Handrail] = "kit_handrail", [DecorKind.HandrailEnd] = "kit_handrail_end",
                [DecorKind.FrameJamb] = "kit_frame_jamb", [DecorKind.FrameHead] = "kit_frame_head",
                [DecorKind.CornerGuard] = "kit_corner_guard",
            };
            var kit = AssetDatabase.LoadAssetAtPath<StyleKit>(asset);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<StyleKit>();
                AssetDatabase.CreateAsset(kit, asset);
            }
            kit.Family = family;
            kit.VaultWall = K("Vault_Wall");
            kit.VaultFloor = K("Vault_Floor");
            kit.VaultWallTile = 2f;
            kit.VaultFloorTile = 1f;
            kit.Threshold = K("Threshold");
            kit.CeilingEdge = K("Trim_White");
            kit.CeilingGap = K("Trim_Black");
            // the dead rooms' ruin and water (Docs/HouseZones.md), in every style
            kit.RuinFloor = KitDecals("Dc_floor_rubble", "Dc_floor_scorch", "Dc_floor_oil", "Dc_floor_rubble", "Dc_floor_rust");
            kit.RuinWall = KitDecals("Dc_wall_leak", "Dc_wall_mold", "Dc_wall_peel", "Dc_wall_scorch", "Dc_wall_mold");
            kit.Traces = FamiliesBuilder.TracesMaterial();
            var flood = Mat("FX", "FloodWater", new Color(0.1f, 0.13f, 0.11f, 0.62f), smoothness: 0.95f);
            flood.SetColor("_BaseColor", new Color(0.1f, 0.13f, 0.11f, 0.62f));
            Translucent(flood);
            EditorUtility.SetDirty(flood);
            kit.Flood = flood;
            int count = System.Enum.GetValues(typeof(DecorKind)).Length;
            kit.Pieces = new GameObject[count];
            foreach (var (kind, file) in files)
            {
                var path = $"{models}/{file}.fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning($"[Builder] {path} missing: run Tools/Blender/style_kit.py"); continue; }
                kit.Pieces[(int)kind] = Prefab($"{prefabs}/{kind}.prefab", () =>
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    go.name = kind.ToString();
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.sharedMaterial = K(r.gameObject.name.StartsWith("Eye") ? "Glow_White" : "Trim_White");
                    }
                    return go;
                });
            }
            kit.Things = BuildWallThings();
            kit.UnitBands = WayfindingBuilder.Bands(); // (a hospital corridor's stripe in its department's colour)
            kit.Finish = Prefab($"{KitPrefabsDir}/Finish.prefab", () =>
            {
                var go = new GameObject("Finish");
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterial = K("Floor_Concrete");
                return go;
            });
            EditorUtility.SetDirty(kit);
            return kit;
        }

        /// <summary>
        /// The object a merged mesh of the house is drawn with (MeshBatcher: style architecture, furniture); the batcher
        /// gives it the mesh, the materials and the shadow settings of what it merged.
        /// </summary>
        /// <summary>
        /// The material of the merged houses' shadow meshes (MeshBatcher.BakeShadows): plain URP Lit, front faces cast as the
        /// models' own (Stealth/Surface culls back faces; two-sided casters are not merged into it), never drawn on screen —
        /// only its shadow pass runs.
        /// </summary>
        internal static Material BuildShadowCaster(string name, float cull)
        {
            var m = FamiliesBuilder.LitAsset($"{StylesBuilder.StylesDir}/{name}.mat");
            m.name = name;
            if (m.HasProperty("_Cull") && m.GetFloat("_Cull") != cull) m.SetFloat("_Cull", cull);
            m.enableInstancing = false;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// The room lamps' shadow cache on the PC renderer (Level.ShadowCacheFeature, after the pipeline's shadows): its
        /// merge material (Art/Shaders/ShadowCacheMerge) and what it draws the static shadow meshes with.
        /// </summary>
        internal static void AddShadowCacheFeature(Material caster)
        {
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>(StylesBuilder.PcRendererPath);
            var shader = Shader.Find("Hidden/Stealth/ShadowCacheMerge");
            if (data == null || shader == null) { Debug.LogWarning("[Builder] no PC renderer or shadow cache shader: no shadow cache"); return; }
            string path = $"{StylesBuilder.StylesDir}/ShadowCacheMerge.mat";
            var merge = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (merge == null)
            {
                merge = new Material(shader) { name = "ShadowCacheMerge" };
                AssetDatabase.CreateAsset(merge, path);
            }
            else if (merge.shader != shader) { merge.shader = shader; EditorUtility.SetDirty(merge); }
            var feature = data.rendererFeatures.OfType<ShadowCacheFeature>().FirstOrDefault();
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<ShadowCacheFeature>();
                feature.name = "ShadowCache";
                AssetDatabase.AddObjectToAsset(feature, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long id);
                var so = new SerializedObject(data);
                var list = so.FindProperty("m_RendererFeatures");
                var map = so.FindProperty("m_RendererFeatureMap");
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedProperties();
            }
            feature.Merge = merge;
            feature.Caster = caster;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(data);
        }

        internal static GameObject BuildBatchHolder() => Prefab($"{KitPrefabsDir}/Batch.prefab", () =>
        {
            var go = new GameObject("Batch");
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        });

        /// <summary>Every model mesh and its variant per family (Art/Models/Styles/&lt;Family&gt;/…/&lt;name&gt;__&lt;family&gt;.fbx), matched by mesh name.</summary>
        internal static MeshVariants[] BuildMeshVariants()
        {
            var sets = new List<MeshVariants>();
            foreach (ModelFamily f in System.Enum.GetValues(typeof(ModelFamily)))
            {
                if (f == ModelFamily.None) continue;
                var dir = $"{StyleModelsDir}/{f}";
                if (!AssetDatabase.IsValidFolder(dir)) continue;
                var from = new List<Mesh>();
                var to = new List<Mesh>();
                foreach (var path in AssetDatabase.FindAssets("t:Model", new[] { dir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, System.StringComparer.Ordinal))
                {
                    var file = Path.GetFileNameWithoutExtension(path);
                    int cut = file.LastIndexOf("__", System.StringComparison.Ordinal);
                    if (cut < 0) continue;
                    if (Level.VisualStyles.Creature(file.Substring(0, cut))) continue; // the robots look the same in every style (VisualStyles.Invariant)
                    string original;
                    try { original = ModelPath(file.Substring(0, cut)); }
                    catch (FileNotFoundException) { continue; }
                    var originals = AssetDatabase.LoadAllAssetsAtPath(original).OfType<Mesh>().ToDictionary(m => m.name, m => m);
                    // (by name: Unity hands a file's meshes over in no fixed order, and the list was saved anew, reordered, by every build)
                    foreach (var variant in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().OrderBy(m => m.name, System.StringComparer.Ordinal))
                        if (originals.TryGetValue(variant.name, out var o))
                        {
                            from.Add(o);
                            to.Add(variant);
                        }
                }
                sets.Add(new MeshVariants { Family = f, From = from.ToArray(), To = to.ToArray() });
            }
            return sets.ToArray();
        }

        /// <summary>File names of the wall things (Tools/Blender/wall_things_atlas.THINGS), in <see cref="WallThing"/>'s order, and what frames each.</summary>
        static readonly (string file, string body)[] WallThingFiles =
        {
            ("landscape_a", "wood"), ("landscape_b", "black"), ("abstract_a", "black"), ("abstract_b", "metal"), ("photo_a", "black"), ("photo_b", "wood"),
            ("certificate", "wood"), ("calendar", "metal"), ("evac_plan", "metal"), ("first_aid", "metal"), ("tin_sign", "metal"), ("health", "metal"),
            ("family", "wood"), ("botanical", "metal"), ("no_smoking", "metal"), ("thermostat", "white"), ("vent_grille", "white"),
        };

        /// <summary>
        /// What hangs on walls (<see cref="WallThings"/>; Tools/Blender/wall_things.py → StyleKit/Things): one prefab each,
        /// the same in every family's kit — frames of dark wood, black or bare metal, the picture from wall_things.png. No
        /// colliders, no shadows; meshes readable (the style merges them into the house's decor).
        /// </summary>
        static GameObject[] BuildWallThings()
        {
            var things = new GameObject[WallThings.Count];
            EnsureFolder($"{KitPrefabsDir}/Things");
            for (int i = 0; i < things.Length; i++)
            {
                var (file, body) = WallThingFiles[i];
                var path = $"{KitModelsDir}/Things/thing_{file}.fbx";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning($"[Builder] {path} missing: run Tools/Blender/wall_things.py"); continue; }
                if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
                {
                    importer.isReadable = true;
                    importer.SaveAndReimport();
                }
                var kind = (WallThing)i;
                things[i] = Prefab($"{KitPrefabsDir}/Things/{kind}.prefab", () =>
                {
                    var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                    go.name = kind.ToString();
                    var frame = body == "wood" ? K("Real_DarkWood") : body == "black" ? K("Trim_Metal") : body == "white" ? K("Trim_White") : M("Metal");
                    bool device = body == "white";
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
                    {
                        string n = r.gameObject.name;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.sharedMaterial = n.StartsWith("Print") ? M("ThingPrint") : n.StartsWith("Accent") ? (device ? M("Rubber") : K("Trim_White")) : frame;
                    }
                    return go;
                });
            }
            return things;
        }
    }
}
