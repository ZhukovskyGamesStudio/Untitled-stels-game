using Stealth.Game;
using Stealth.Level;
using System;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's bunker (see <see cref="AssetBuilder"/>, Docs/BunkerCamp.md; models Tools/Blender/bunker_*.py): its
    /// materials, a prefab per room piece (<see cref="CampPieceKind"/>, the first block, put by <see cref="SewerLocation"/>
    /// at <see cref="CampPlan.Pieces"/>) and each building's station with a stage per level, made of
    /// <see cref="CampPlan.StationParts"/> (<see cref="CampBuildingView"/>). Doors stand posed open, not used.
    /// </summary>
    public static class BunkerBuilder
    {
        internal const string BunkerKitDir = SewerBuilder.SewerKit + "/Bunker";
        const string Category = "Bunker";

        /// <summary>The AI's light (amber, Docs/BunkerCamp.md: the friendly glow is never blue, yellow or red).</summary>
        internal static readonly Color AiAmber = new(1f, 0.62f, 0.22f);
        static readonly Color Warm = new(1f, 0.74f, 0.45f);
        /// <summary>The rooms' ceiling lamps: an old bulb's warm white.</summary>
        static readonly Color LampWhite = new(1f, 0.88f, 0.72f);
        static readonly Color CaseWhite = new(0.86f, 0.94f, 1f);
        /// <summary>The outer walls' concrete behind their face (bunker_shell.py OUTER_T).</summary>
        const float OuterWallDepth = 0.4f;

        /// <summary>The room pieces: every kind before the stations' parts (<see cref="CampPieceKind.RigBare"/>).</summary>
        internal static int RoomKinds => (int)CampPieceKind.RigBare;

        /// <summary>The baked sheets of the furniture and the machines (Tools/Blender/bunker/bake.py): <c>&lt;name&gt;_base / _normal / _mask</c>.</summary>
        const string WornTextures = Root + "/Art/Textures/Bunker";

        internal static GameObject[] BuildPieces()
        {
            BuildMaterials();
            RiggedRobots.ConfigureMaps(WornTextures, "", whole: true, maskMax: 1024);
            var pieces = new GameObject[RoomKinds];
            for (int i = 0; i < pieces.Length; i++)
            {
                var k = (CampPieceKind)i;
                pieces[i] = Prefab($"{BunkerKitDir}/Bunker{k}.prefab", () => BuildPiece(k));
            }
            return pieces;
        }

        internal static CampBuildingView[] BuildStations()
        {
            var views = new CampBuildingView[MetaProgress.BuildingCount];
            for (int i = 0; i < views.Length; i++)
            {
                var b = (CampBuilding)i;
                views[i] = Prefab($"{BunkerKitDir}/Bunker{b}.prefab", () => BuildStation(b)).GetComponent<CampBuildingView>();
            }
            return views;
        }

        // ------------------------------------------------------------------ materials

        static void BuildMaterials()
        {
            // what the team built with, worn by daily hard use (box UVs in metres, as the car's cab)
            void Made(string name, string surface, Color color, float scale = 0.6f, float wear = 0.5f)
            {
                var m = Mat(Category, name, color);
                SurfacesBuilder.SetSurface(m, surface, color, scale, wear, thing: true);
                EditorUtility.SetDirty(m);
            }
            Made("BunkerPlywood", "wood", new Color(0.62f, 0.5f, 0.36f));
            Made("BunkerGalv", "galvanized", new Color(0.62f, 0.64f, 0.65f));
            Made("BunkerComposite", "plastic_satin", new Color(0.7f, 0.69f, 0.64f));   // pre-war housings: off-white
            Made("BunkerGraphite", "plastic_rough", new Color(0.13f, 0.13f, 0.14f));
            Made("BunkerCopper", "copper", new Color(0.72f, 0.45f, 0.3f));
            Made("BunkerRubber", "rubber", new Color(0.16f, 0.16f, 0.17f));
            Made("BunkerFabric", "fabric", new Color(0.34f, 0.35f, 0.3f));
            Made("BunkerTape", "plastic_rough", new Color(0.62f, 0.62f, 0.6f));          // duct tape: the seats' name strips
            Made("BunkerEnamel", "gloss", new Color(0.8f, 0.79f, 0.72f));
            Made("BunkerPaper", "paper", new Color(0.82f, 0.8f, 0.72f));
            // what is pinned up and trodden in, no word on any of it (Tools/Art/generate_bunker_papers.py; which one:
            // Tools/Blender/bunker_traces.py)
            var papers = Mat(Category, "BunkerPapers", Color.white, smoothness: 0.15f);
            papers.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Covers/bunker_papers.png"));
            EditorUtility.SetDirty(papers);
            FamiliesBuilder.DecalMaterial("Dc_floor_bunker_marks", Root + "/Art/Textures/Covers/bunker_marks.png", 0.2f, clip: false);
            Made("BunkerRust", "powdercoat_matt", new Color(0.44f, 0.27f, 0.19f), 0.8f, 1f); // salvaged sheet and drums, red-brown (the sewer's rust is a green paint so dark it read as a hole in the shade)
            Made("BunkerLocker", "powdercoat_matt", new Color(0.36f, 0.42f, 0.38f));
            Made("BunkerSteel", "steel", new Color(0.6f, 0.61f, 0.63f), 0.4f);
            Made("BunkerCanvas", "fabric", new Color(0.36f, 0.38f, 0.27f), 0.8f);        // tarps and covers: weathered olive
            // the old facility's shell: board-formed concrete gone pale (walls over the paint, ceilings), the grey-green
            // oil paint below, the worn floor slab; the team's breeze blocks are the same concrete, a little greyer. In
            // their own colours (Tools/Art/generate_concrete.py: under a tint the scans stayed brown, brown and black), a
            // repeat every few metres
            void Shell(string name, string surface, string texture, Color tint, float tiling)
            {
                var m = FamiliesBuilder.LitAsset($"{MaterialsDir}/{Category}/{name}.mat");
                SurfacesBuilder.SetSurface(m, surface, tint, 1f, wear: 0.5f, folder: $"{SurfacesBuilder.SurfaceTextures}/{texture}");
                foreach (string map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTextureScale(map, Vector2.one * tiling);
                // (what goes by the height over a storey's floor: the bunker's floors are at no storey's height)
                foreach (string p in new[] { "_FloorDirt", "_WallBand", "_Contact" }) m.SetFloat(p, 0f);
                EditorUtility.SetDirty(m);
            }
            Shell("BunkerBlocks", "scan_wall", "concrete_poured", new Color(0.93f, 0.94f, 0.95f), 0.3f);
            Shell("BunkerMortar", "scan_wall", "concrete_poured", new Color(0.55f, 0.54f, 0.52f), 0.35f); // the blocks' joints, the render over a hole: darker than the blocks, so the courses read
            Shell("BunkerPoured", "scan_wall", "concrete_poured", Color.white, 0.35f);
            Shell("BunkerPaint", "scan_wall", "oil_paint", Color.white, 0.5f);
            Shell("BunkerScreed", "scan_floor", "concrete_slab", Color.white, 0.3f);
            BunkerMat("BunkerScreed").SetFloat("_Smoothness", 0.75f); // (trodden and dusty: whole, the lamps lay on it as on a polished floor)
            Glass(FamiliesBuilder.LitAsset($"{MaterialsDir}/{Category}/BunkerGlass.mat"), new Color(0.75f, 0.8f, 0.78f), 0.18f);
            // the AI's screens and tell-tales: amber
            // (the AI's CRTs, a picture each — Tools/Art/generate_bunker_screens.py, which one: bunker_parts.py screen_uvs; its
            // lines bloom a little: LightLeakTests)
            var screen = Mat(Category, "BunkerScreen", new Color(0.18f, 0.1f, 0.03f), Color.black, smoothness: 0.85f);
            screen.SetColor("_EmissionColor", new Color(1.7f, 0.91f, 0.23f));
            screen.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_bunker.png"));
            EditorUtility.SetDirty(screen);
            Mat(Category, "BunkerAmber", new Color(1f, 0.6f, 0.2f), new Color(2.2f, 1.2f, 0.35f));
            AssetDatabase.SaveAssets();
        }

        static Material BunkerMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsDir}/{Category}/{name}.mat");

        static Material KitDecal(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{StyleKitBuilder.KitMaterialsDir}/{name}.mat");

        /// <summary>A model's own baked sheet, which everything on it wears but what glows, is glass or is printed already.</summary>
        static Material Sheet(string file)
        {
            string name = file.Substring("bunker_".Length);
            if (FamiliesBuilder.Tex($"{WornTextures}/{name}_base.png") == null)
                throw new System.IO.FileNotFoundException($"{WornTextures}/{name}_base.png missing: run Tools/Blender/bunker/bake.py");
            string pascal = Regex.Replace(name, "(?:^|_)([a-z])", m => m.Groups[1].Value.ToUpperInvariant());
            return RiggedRobots.Make($"{MaterialsDir}/{Category}/Worn{pascal}.mat", $"{WornTextures}/{name}");
        }

        /// <summary>A part's material by its name's prefix: <c>Worn…</c> the model's own sheet, the rest (the shell, the traces, what glows) the bunker's shared ones, then the camp's, then the sewer's.</summary>
        static Material PartMaterial(string part, string file)
        {
            string p = Regex.Match(part, "^[A-Z][a-z]+").Value;
            switch (p)
            {
                case "Worn": return Sheet(file);
                case "Blocks": return BunkerMat("BunkerBlocks");
                case "Concrete" when file.Contains("wall_blocks") || file.Contains("wall_washroom"): return BunkerMat("BunkerMortar");
                case "Rust" or "Cage": return BunkerMat("BunkerRust");
                case "Metal" when file == "bunker_wall_steel": return BunkerMat("BunkerLocker");     // painted sheet: bare, it was black
                case "Poured": return BunkerMat("BunkerPoured");
                case "Paint": return BunkerMat("BunkerPaint");
                case "Screed": return BunkerMat("BunkerScreed");
                case "Plywood": return BunkerMat("BunkerPlywood");
                case "Galv": return BunkerMat("BunkerGalv");
                case "Composite": return BunkerMat("BunkerComposite");
                case "Graphite": return BunkerMat("BunkerGraphite");
                case "Screen": return BunkerMat("BunkerScreen");
                case "Amber": return BunkerMat("BunkerAmber");
                case "Copper": return BunkerMat("BunkerCopper");
                case "Rubber": return BunkerMat("BunkerRubber");
                case "Fabric": return BunkerMat("BunkerFabric");
                case "Tape": return BunkerMat("BunkerTape");
                case "Enamel": return BunkerMat("BunkerEnamel");
                case "Glass": return BunkerMat("BunkerGlass");
                case "Paper": return BunkerMat("BunkerPaper");
                case "Canvas": return BunkerMat("BunkerCanvas");
                case "Accent": return BunkerMat("BunkerSteel"); // (the door handles)
                case "Print": return BunkerMat("BunkerPapers");
                case "Marks": return KitDecal("Dc_floor_bunker_marks");
                case "Oil": return KitDecal("Dc_floor_oil");
                case "Soot": return KitDecal("Dc_wall_scorch");
                case "Leak": return KitDecal("Dc_wall_leak");
                case "Bag": return SewerBuilder.SewerMat("CampBag");
                case "Box": return SewerBuilder.SewerMat("CampBox");
                case "Cans": return SewerBuilder.SewerMat("CampCans");
                case "Tins": return SewerBuilder.SewerMat("CampTins");
                case "Jars": return SewerBuilder.SewerMat("CampJars");
                case "Rope": return SewerBuilder.SewerMat("CampRope");
                case "Leather": return SewerBuilder.SewerMat("CampLeather");
                case "Body":
                    if (file.Contains("washroom") || file.Contains("toilet")) return BunkerMat("BunkerPlywood");
                    if (file.Contains("shower")) return BunkerMat("BunkerRust");
                    return SewerBuilder.SewerMat("SewerMetal");
            }
            return SewerBuilder.SewerPart(part);
        }

        /// <summary>A bunker model (no colliders: <see cref="SolidOf"/> adds boxes), its parts' materials by name.</summary>
        static GameObject Model(string file, Transform parent, Vector3 pos, float yaw, string name = null)
        {
            var m = AssetBuilder.Model(file);
            m.name = name ?? file;
            m.transform.SetParent(parent, false);
            m.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            Dress(m, file);
            return m;
        }

        /// <summary>A bunker model's parts' materials by their names; what glows or is glass casts no shadow.</summary>
        internal static void Dress(GameObject model, string file)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.GetComponent<MeshFilter>().sharedMesh.name; // (the part's: a model of one part comes in as its root, and that is called after the file)
                r.sharedMaterial = PartMaterial(n, file);
                bool light = n.StartsWith("Glow") || n.StartsWith("Screen") || n.StartsWith("Amber") || n.StartsWith("Glass")
                    || n.StartsWith("Print") || n.StartsWith("Marks") || n.StartsWith("Oil") || n.StartsWith("Soot") || n.StartsWith("Leak"); // (flat on a wall or the floor)
                r.shadowCastingMode = light ? ShadowCastingMode.Off : ShadowCastingMode.On;
            }
        }

        /// <summary>A box collider round what <paramref name="go"/> draws (in its parent's frame), up to <paramref name="top"/>.</summary>
        internal static void SolidOf(GameObject go, float top = 2.6f)
        {
            var root = go.transform.parent;
            Bounds? b = null;
            foreach (var f in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                var mb = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3(i % 2 == 0 ? mb.min.x : mb.max.x, i / 2 % 2 == 0 ? mb.min.y : mb.max.y, i / 4 == 0 ? mb.min.z : mb.max.z);
                    var p = root.InverseTransformPoint(f.transform.TransformPoint(c));
                    if (b == null) b = new Bounds(p, Vector3.zero);
                    else { var e = b.Value; e.Encapsulate(p); b = e; }
                }
            }
            if (b == null) return;
            var box = b.Value;
            float max = Mathf.Min(box.max.y, top);
            var c2 = root.gameObject.AddComponent<BoxCollider>();
            c2.center = new Vector3(box.center.x, (box.min.y + max) / 2f, box.center.z);
            c2.size = new Vector3(box.size.x, Mathf.Max(0.05f, max - box.min.y), box.size.z);
        }

        static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }

        /// <summary>
        /// Swings a model's door open (posed, not used): every part of door <paramref name="n"/> (<c>…Door{n}</c>) turned
        /// <paramref name="degrees"/> about the hinge at <paramref name="hinge"/> (the model's frame, Unity axes).
        /// </summary>
        static void PoseOpen(GameObject model, int n, Vector3 hinge, float degrees)
        {
            var pivot = model.transform.TransformPoint(hinge);
            var re = new Regex($"Door[LR]?{n}$");
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                if (re.IsMatch(r.gameObject.name)) r.transform.RotateAround(pivot, model.transform.up, degrees);
        }

        static void Light(Transform parent, Vector3 pos, Color color, float intensity, float range) =>
            LevelLightBuilder.Lamp(parent, "Light", pos, Quaternion.identity, LightType.Point, color, intensity, range);

        // ------------------------------------------------------------------ the pieces

        /// <summary>A partition 8 m along its X (0.26 thick, 3.2 high), its colliders leaving its opening (<paramref name="gap"/> wide, <paramref name="lintel"/> high) free.</summary>
        static void Partition(GameObject root, float gap, float lintel)
        {
            const float half = 4f, thick = 0.26f;
            float h = CampPlan.WallHeight;
            if (gap <= 0f) { Box(root, new Vector3(0f, h / 2f, 0f), new Vector3(2f * half, h, thick)); return; }
            float side = half - gap / 2f;
            foreach (int s in new[] { -1, 1 }) Box(root, new Vector3(s * (gap / 2f + side / 2f), h / 2f, 0f), new Vector3(side, h, thick));
            Box(root, new Vector3(0f, (lintel + h) / 2f, 0f), new Vector3(gap, h - lintel, thick));
        }

        /// <summary>The model a piece or part is, by its kind (most are bunker_&lt;kind in snake case&gt;).</summary>
        internal static string FileOf(CampPieceKind kind) => kind switch
        {
            CampPieceKind.WallBlocks => "bunker_wall_blocks",
            CampPieceKind.WallSolid => "bunker_wall_blocks_solid",
            CampPieceKind.WallPlywood => "bunker_wall_plywood",
            CampPieceKind.WallSteel => "bunker_wall_steel",
            CampPieceKind.WallWashroom or CampPieceKind.WallWashroomOpen => "bunker_wall_washroom",
            CampPieceKind.Camera => "bunker_ai_camera",
            CampPieceKind.Speaker => "bunker_ai_speaker",
            CampPieceKind.AiRackLeft => "bunker_ai_rack",
            CampPieceKind.ToiletCubicle => "bunker_cubicle_toilet",
            CampPieceKind.ShowerCubicle => "bunker_cubicle_shower",
            CampPieceKind.ReactorPart => "camp_reactor_part",
            CampPieceKind.Bulb => "sewer_lamp",
            _ => "bunker_" + Regex.Replace(kind.ToString(), "(?<=[a-z])([A-Z])", "_$1").ToLowerInvariant(),
        };

        /// <summary>A room piece (<see cref="CampPlan.Pieces"/>), its front +Z.</summary>
        static GameObject BuildPiece(CampPieceKind kind)
        {
            var root = new GameObject($"Bunker{kind}");
            var t = root.transform;
            switch (kind)
            {
                case CampPieceKind.Cordon:
                    CampBuilder.BuildCordon(t);
                    return root;
                case CampPieceKind.Bulb:
                    // a caged bulb on the wall, its light out along +X into the room
                    SewerBuilder.SewerLamp(t, new Vector3(0f, 2.7f, 0f), 0f, false, 4.5f, 9f);
                    return root;
            }
            var m = Model(FileOf(kind), t, Vector3.zero, 0f, "Model");
            switch (kind)
            {
                case CampPieceKind.WallBlocks:
                case CampPieceKind.WallPlywood:
                case CampPieceKind.WallSteel:
                    Partition(root, CampPlan.OpeningWidth, CampPlan.OpeningHeight);
                    break;
                case CampPieceKind.WallSolid:
                    Partition(root, 0f, 0f);
                    break;
                case CampPieceKind.WallWashroom:
                    Partition(root, 0f, 0f); // (its door shut: the washroom not open yet)
                    break;
                case CampPieceKind.WallWashroomOpen:
                    // the door (hinge at its far edge from the handle) swung into the washroom, the piece's +Z
                    PoseOpen(m, 0, new Vector3(-0.447f, 0f, 0.086f), -100f);
                    Partition(root, CampPlan.DoorWidth, 2.05f);
                    break;
                case CampPieceKind.BlastGate:
                    // the two leaves swung open toward the garage (the piece's −Z), against the bay's walls
                    PoseOpen(m, 0, new Vector3(-1.84f, 0f, -0.305f), 95f);
                    PoseOpen(m, 1, new Vector3(1.84f, 0f, -0.305f), -95f);
                    // the frame round the opening (3.45 × 3.0 clear): its posts and the lintel
                    foreach (int s in new[] { -1, 1 }) Box(root, new Vector3(s * 2.9f, 1.6f, 0f), new Vector3(2.2f, 3.2f, 0.6f));
                    Box(root, new Vector3(0f, 3.1f, 0f), new Vector3(3.6f, 0.2f, 0.6f));
                    break;
                case CampPieceKind.Floor:
                    Box(root, new Vector3(0f, -0.1f, 0f), new Vector3(8f, 0.2f, 8f));
                    break;
                case CampPieceKind.Ceiling:
                    Box(root, new Vector3(0f, CampPlan.WallHeight + 0.125f, 0f), new Vector3(8f, 0.25f, 8f));
                    break;
                case CampPieceKind.Lamp:
                    // under its shade: down over the room, shadowed (the partitions hold it) — the ceiling has only what comes
                    // back up from the room (CampLight) — and the inside of the shade lit by its bulb
                    var lamp = LevelLightBuilder.Lamp(t, "Light", new Vector3(0f, 2.425f, 0f), Quaternion.Euler(90f, 0f, 0f), LightType.Spot,
                        LampWhite, 2.3f, 8.5f, LightShadows.Soft);
                    lamp.spotAngle = 150f;
                    lamp.innerSpotAngle = 70f;
                    Light(t, new Vector3(0f, 2.42f, 0f), LampWhite, 0.05f, 0.4f);
                    break;
                case CampPieceKind.OuterWall:
                    Box(root, new Vector3(0f, CampPlan.WallHeight / 2f, -OuterWallDepth / 2f), new Vector3(8f, CampPlan.WallHeight, OuterWallDepth));
                    break;
                case CampPieceKind.Front:
                    break; // (over the gates, out of reach)
                case CampPieceKind.Stove:
                    Box(root, new Vector3(0f, 0.55f, 0f), new Vector3(0.62f, 1.1f, 0.62f)); // (the drum; its flue overhead)
                    Light(t, new Vector3(0f, 0.75f, 0.6f), new Color(1f, 0.55f, 0.22f), 1.0f, 4.2f); // (the coals behind a small door: it lights the floor before it, not the rooms round)
                    break;
                case CampPieceKind.StringLights:
                    foreach (float x in new[] { -1.4f, 1.4f }) Light(t, new Vector3(x, 2.25f, 0f), Warm, 0.6f, 4f);
                    break;
                case CampPieceKind.Rug:
                case CampPieceKind.Camera:
                case CampPieceKind.Speaker:
                case CampPieceKind.WallShelf:
                case CampPieceKind.AiTray:
                case CampPieceKind.AiMonitors:
                    break; // (flat on the floor, or on a wall over heads)
                case CampPieceKind.AiCore:
                case CampPieceKind.AiCabinet:
                    SolidOf(m);
                    Light(t, new Vector3(0.3f, 1.4f, 0.9f), AiAmber, 1.3f, 5f); // the AI's glow on its room
                    break;
                case CampPieceKind.AiRackLeft:
                    m.transform.localScale = new Vector3(-1f, 1f, 1f); // (its trunk to the other side)
                    SolidOf(m);
                    break;
                case CampPieceKind.ToiletCubicle:
                    SolidOf(m); // (round the shut cubicle: the open door swings over the floor before it)
                    PoseOpen(m, 0, new Vector3(-0.336f, 0f, 0.806f), -100f);
                    break;
                case CampPieceKind.ShowerCubicle:
                    SolidOf(m);
                    PoseOpen(m, 0, new Vector3(-0.305f, 0f, 0.556f), -100f);
                    break;
                case >= CampPieceKind.TracesOperations and <= CampPieceKind.TracesQuarters:
                    foreach (var (ground, height) in CampPlan.TraceSolids((CampRoom)(kind - CampPieceKind.TracesOperations)))
                        Box(root, new Vector3(ground.center.x, height / 2f, ground.center.y), new Vector3(ground.width, height, ground.height));
                    break; // (the rest hangs on walls or lies flat)
                default:
                    SolidOf(m);
                    break;
            }
            return root;
        }

        // ------------------------------------------------------------------ the stations

        /// <summary>A building's station: Stage{level} each with its parts (<see cref="CampPlan.StationParts"/>), front +Z into its room.</summary>
        static GameObject BuildStation(CampBuilding b)
        {
            var root = new GameObject($"Bunker{b}");
            var view = root.AddComponent<CampBuildingView>();
            view.Building = b;
            int levels = MetaRules.MaxLevel(b);
            var stages = new GameObject[levels + 1];
            for (int level = 0; level <= levels; level++)
            {
                var s = Child(root.transform, $"Stage{level}").transform;
                stages[level] = s.gameObject;
                int n = 0;
                foreach (var part in CampPlan.StationParts(b, level))
                {
                    var m = Model(FileOf(part.Kind), s, part.At, part.Yaw, $"{part.Kind}{n++}");
                    switch (part.Kind)
                    {
                        case CampPieceKind.BunkCurtain:
                        case CampPieceKind.ReactorPart:
                        case CampPieceKind.DispenserCoffee:
                        case CampPieceKind.DispenserTester:
                        case CampPieceKind.ReactorCooling:
                        case CampPieceKind.ReactorHood:
                            break; // (on another part: inside its collider)
                        default:
                            SolidIn(m, s);
                            break;
                    }
                }
                if (b == CampBuilding.Reactor && level >= levels)
                    Light(s, new Vector3(0f, 1.6f, -0.6f), new Color(0.86f, 0.93f, 1f), 0.4f, 4.5f); // whole, it runs: a cold white glow among the warm bulbs
                if (b == CampBuilding.Storehouse && level >= 1)
                {
                    // the tubes in the dispenser's case, cold white: they light what is on its shelves, short of the
                    // wall behind it (0.65 m; the camp's lights reach a quarter further than set here)
                    Light(s, new Vector3(-0.12f, 1.62f, -1.95f), CaseWhite, 0.2f, 0.5f);
                    Light(s, new Vector3(-0.12f, 1.05f, -1.95f), CaseWhite, 0.14f, 0.5f);
                }
            }
            view.Stages = stages;
            return root;
        }

        /// <summary><see cref="SolidOf"/> for a part under a stage: the box on its own object (the stage turns it on and off).</summary>
        static void SolidIn(GameObject part, Transform stage)
        {
            var holder = Child(stage, part.name + "Solid");
            holder.transform.SetLocalPositionAndRotation(part.transform.localPosition, part.transform.localRotation);
            part.transform.SetParent(holder.transform, true);
            SolidOf(part);
        }
    }
}
