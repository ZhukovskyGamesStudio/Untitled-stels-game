using Stealth.Items;
using Stealth.Level;
using Stealth.Net;
using Stealth.UI;
using Stealth.Vehicles;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's sewer (see <see cref="AssetBuilder"/>): BuildSewerPrefab, BuildSewerMaterials, BuildSewerGate, BuildSewerBranch, BuildCarMaterials.
    /// </summary>
    public static class SewerBuilder
    {
        internal const string SewerMaterials = MaterialsDir + "/Sewer";

        internal const string SewerKit = PrefabsDir + "/Level/Sewer";

        const string CarMaterials = MaterialsDir + "/Car";

        /// <summary>
        /// The sewer: the kit pieces (Tools/Blender/sewer.py, `kit`), the Sewer prefab that assembles them by a
        /// <see cref="SewerPlan"/>, the drive's tunnel (Level.DriveTunnel) and the team's car. Returns the car (a network prefab).
        /// </summary>
        internal static GameObject BuildSewerPrefab(LevelArt art, RouteSignView sign, out GameObject van)
        {
            BuildSewerMaterials();
            BuildCarMaterials();
            var segments = Enumerable.Range(0, SewerPlan.Variants).Select(i => Prefab($"{SewerKit}/Segment{i}.prefab", () => KitPiece($"sewer_seg_{i}", true, KitYaw))).ToArray();
            var cuts = Enumerable.Range(0, SewerPlan.Variants).Select(i => Prefab($"{SewerKit}/Segment{i}Cut.prefab", () => KitPiece($"sewer_seg_{i}_cut", false))).ToArray();
            var cap = Prefab($"{SewerKit}/Cap.prefab", () => KitPiece("sewer_cap", true, KitYaw));
            // the hall's tiles (sewer.py kit_hall): SewerHall lays them out, different every time
            var hallFloor = Prefab($"{SewerKit}/HallFloor.prefab", () => KitPiece("sewer_hall_floor", true, KitYaw));
            var hallKits = Enumerable.Range(0, SewerHall.Heights).Select(h => new SewerLocation.HallKit
            {
                Vault = Prefab($"{SewerKit}/HallVault{h}.prefab", () => KitPiece($"sewer_hall_vault_{h}", true, KitYaw)),
                Wall = Prefab($"{SewerKit}/HallWall{h}.prefab", () => KitPiece($"sewer_hall_wall_{h}", true, KitYaw)),
                Mouth = Prefab($"{SewerKit}/HallMouth{h}.prefab", () => KitPiece($"sewer_hall_mouth_{h}", true, KitYaw)),
                Entry = Prefab($"{SewerKit}/HallEntry{h}.prefab", () => KitPiece($"sewer_hall_entry_{h}", true, KitYaw)),
                Column = Prefab($"{SewerKit}/HallColumn{h}.prefab", () => KitPiece($"sewer_hall_column_{h}", true, KitYaw)),
                Arch = Prefab($"{SewerKit}/HallArch{h}.prefab", () => KitPiece($"sewer_hall_arch_{h}", false, KitYaw)),
            }).ToArray();
            var plug = Prefab($"{SewerKit}/Plug.prefab", () => KitPiece("sewer_plug", true, KitYaw));
            var lamp = Prefab($"{SewerKit}/Lamp.prefab", () =>
            {
                var root = new GameObject("SewerLamp");
                var set = root.AddComponent<Stealth.Level.SewerLamp>();
                set.Beam = SewerLamp(root.transform, Vector3.zero, 0f, false);
                set.Halo = root.transform.Find("Halo").GetComponent<Light>();
                return root;
            });
            var barrel = Prefab($"{SewerKit}/Barrel.prefab", () =>
            {
                var b = KitPiece("sewer_barrel", false);
                var c = b.AddComponent<CapsuleCollider>();
                c.center = new Vector3(0f, 0.44f, 0f);
                c.radius = 0.3f;
                c.height = 0.88f;
                return b;
            });
            var crate = Prefab($"{SewerKit}/Crate.prefab", () =>
            {
                var b = KitPiece("sewer_crate", false);
                var c = b.AddComponent<BoxCollider>();
                c.center = new Vector3(0f, 0.3f, 0f);
                c.size = new Vector3(0.62f, 0.6f, 0.62f);
                return b;
            });
            var ladder = Prefab($"{SewerKit}/Ladder.prefab", () => KitPiece("sewer_ladder", true));
            // the segment with the alcove beside the parked car (sewer.py kit_alcove): the shaft up to the house, its ladder,
            // a caged bulb lighting the shaft (shadowed: it never lights the tunnel through the alcove's walls), one half way
            // up lighting the shaft's walls both ways, and one under the lid, shining up at it: whoever climbs the ladder
            // sees the shaft all its length and the lid above
            var alcove = Prefab($"{SewerKit}/Alcove.prefab", () =>
            {
                var a = KitPiece("sewer_seg_alcove", true, KitYaw);
                var light = LevelLightBuilder.Lamp(a.transform, "ShaftLight", new Vector3(2.45f, 3.72f, 4.1f), Quaternion.LookRotation(new Vector3(0.3f, -1f, 0.3f)), LightType.Spot,
                    new Color(1f, 0.8f, 0.55f), 3.5f, 6f, LightShadows.Soft, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
                light.spotAngle = 130f;
                light.innerSpotAngle = 70f;
                ShaftFill(a.transform, new Vector3(2.45f, Basement.Depth - ShaftMidLamp, 4.1f), new Vector3(0.45f, 0f, 0.2f), true, true);
                LidLight(a.transform, new Vector3(2.45f, Basement.Depth - ShaftLidLamp, 4.1f), new Vector3(0.45f, 1f, 0.2f));
                return a;
            });
            // the way to the house's exit hatch (SewerPlan.Passage, sewer.py kit_passage*): a doorway segment, the narrow
            // passage, its turn, and the shaft's foot with the ladder up to the hatch (ShaftLadder, set up by SewerLocation) and a
            // caged bulb low and high in the shaft (shadowed: they never light anything through its walls)
            var doorSegment = Prefab($"{SewerKit}/SegmentDoor.prefab", () =>
            {
                // a dim lamp on the wall beside the doorway (the model's is in its left wall, x 2.25..3.75): the way up to the
                // house is found from along the tunnel
                var d = KitPiece("sewer_seg_door", true, KitYaw);
                SewerLamp(d.transform, new Vector3(4.3f, 2.2f, 3.55f), 90f, false, EntranceLamp, 7f).name = "DoorLight";
                return d;
            });
            var passage = Prefab($"{SewerKit}/Passage.prefab", () => KitPiece("sewer_passage", true, KitYaw));
            var passageCorner = Prefab($"{SewerKit}/PassageCorner.prefab", () => KitPiece("sewer_passage_corner", true, KitYaw));
            var passageEnd = Prefab($"{SewerKit}/PassageEnd.prefab", () =>
            {
                var e = KitPiece("sewer_passage_end", true, KitYaw);
                e.AddComponent<ShaftLadder>();
                foreach (var (y, dir) in new[] { (2.0f, new Vector3(0.4f, -1f, 0.6f)), (5.6f, new Vector3(0.4f, -0.6f, 0.6f)) }) // (sewer.py PASSAGE_LAMPS)
                {
                    var light = LevelLightBuilder.Lamp(e.transform, "ShaftLight", new Vector3(0.45f, y, -0.62f), Quaternion.LookRotation(dir), LightType.Spot,
                        new Color(1f, 0.8f, 0.55f), 3f, 6f, LightShadows.Soft, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
                    light.spotAngle = 130f;
                    light.innerSpotAngle = 70f;
                }
                // (its two bulbs shine down the shaft; between and over them the walls are lit by fills)
                ShaftFill(e.transform, new Vector3(0.45f, 3.8f, -0.62f), new Vector3(0.3f, 0f, 0.6f), true, false);
                ShaftFill(e.transform, new Vector3(0.45f, 5.6f, -0.62f), new Vector3(0.3f, 0f, 0.6f), true, false, 2.2f); // (ends under the lid)
                LidLight(e.transform, new Vector3(0.45f, Basement.Depth - ShaftLidLamp, -0.62f), new Vector3(0.3f, 1f, 0.6f));
                return e;
            });
            // the drive on to the next house (Level.DrivePath): a branch opens into the wide tunnel again, which runs on round the car
            var reducer = Prefab($"{SewerKit}/Reducer.prefab", () => KitPiece("sewer_reducer", false, KitYaw));
            var tunnel = Prefab($"{SewerKit}/DriveTunnel.prefab", () =>
            {
                var t = new GameObject("DriveTunnel").AddComponent<DriveTunnel>();
                t.Segments = new[] { segments[0], segments[1] };
                t.Lamp = lamp;
                return t.gameObject;
            });
            var backWall = Prefab($"{SewerKit}/BackWall.prefab", () =>
            {
                // invisible: across the whole tunnel where the sewer starts, the way back beyond it is only for the eyes
                var w = new GameObject("BackWall");
                var c = w.AddComponent<BoxCollider>();
                c.center = new Vector3(-0.15f, 3f, 0f);
                c.size = new Vector3(0.3f, 6f, 8.4f); // the tunnel's width only: the passage to the exit hatch may run past it
                return w;
            });
            var manhole = Prefab($"{SewerKit}/Manhole.prefab", () => KitPiece("sewer_manhole", false));
            var gate = Prefab($"{SewerKit}/Gate.prefab", BuildSewerGate);
            var branch = Prefab($"{SewerKit}/Branch.prefab", BuildSewerBranch);
            var flood = Prefab($"{SewerKit}/FloodWater.prefab", () =>
            {
                var w = Cube(null, "FloodWater", Vector3.zero, new Vector3(1f, 0.05f, 1f), SewerMat("SewerWater"), false);
                w.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return w;
            });

            // the route sign's stand: a road sign's board on two galvanised posts (Tools/Blender/road_sign.py), no colliders
            var stand = Prefab($"{SewerKit}/RouteSignStand.prefab", () =>
            {
                var root = new GameObject("RouteSignStand");
                var model = Model("route_sign_stand");
                model.transform.SetParent(root.transform, false);
                Paint(model, "Metal", "Metal", "Metal");
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                return root;
            });
            // a building's place at its station in the bunker (CampStand, Docs/Metaprogression.md): the use point on the root
            // before the station and a paper notice the stand tapes on the wall beside it (CampStand.Hang) — «?» until the
            // building is built, its name after
            var campStand = Prefab($"{SewerKit}/CampStand.prefab", () =>
            {
                var root = new GameObject("CampStand");
                var stand = root.AddComponent<CampStand>();
                var face = new GameObject("Notice", typeof(RectTransform));
                face.transform.SetParent(root.transform, false);
                var canvas = face.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var rt = (RectTransform)face.transform;
                rt.sizeDelta = new Vector2(560f, 300f);
                rt.localScale = Vector3.one * 0.002f; // 1.1 x 0.6 m
                rt.localPosition = new Vector3(0f, 1.55f, 0f);
                rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // its face along the root's +Z (CampStand.Hang moves it onto the wall)
                stand.Notice = rt;
                Card(rt, UiPalette.Paper);
                Tape(rt, UIBuilder.TopCenter, new Vector2(0, -4), 120, 3f);
                var text = Ink(R(rt, "Title", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 22), new Vector2(520f, 190f)), "?", 110, TextAnchor.MiddleCenter, Face.Hand);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 30;
                text.resizeTextMaxSize = 110;
                text.raycastTarget = false;
                stand.Title = text;
                // under the «?» of a building not built yet: what builds it («Исследуйте 1 дом»)
                var goal = Ink(R(rt, "Goal", UIBuilder.Center, UIBuilder.Center, new Vector2(0, -100), new Vector2(520f, 80f)), "", 46, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Pen);
                goal.resizeTextForBestFit = true;
                goal.resizeTextMinSize = 26;
                goal.resizeTextMaxSize = 46;
                goal.raycastTarget = false;
                stand.Goal = goal;
                CampBuilder.Shaded(rt);
                SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
                return root;
            });
            var campKit = CampBuilder.BuildCampKit();
            var stallPrefab = Prefab($"{SewerKit}/Stall.prefab", () => CampBuilder.BuildSewerStall(campKit.Person)).GetComponent<SewerStallView>();
            var courierPrefab = Prefab($"{SewerKit}/Courier.prefab", () =>
            {
                // the reactor's courier (M11): the use point on the root, the person (a capsule and its head's turn) under it, hidden until it waits
                var root = new GameObject("Courier");
                var courier = root.AddComponent<ReactorCourier>();
                var body = new GameObject("Body");
                body.transform.SetParent(root.transform, false);
                var capsule = body.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.85f, 0f);
                capsule.radius = 0.3f;
                capsule.height = 1.7f;
                courier.Body = body.AddComponent<Resident>();
                body.SetActive(false);
                return root;
            }).GetComponent<ReactorCourier>();
            var sewer = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/Sewer.prefab", () =>
            {
                var root = new GameObject("Sewer");
                var loc = root.AddComponent<SewerLocation>();
                root.AddComponent<SewerRoute>();
                loc.Segments = segments;
                loc.Cap = cap;
                loc.BackWall = backWall;
                loc.Reducer = reducer;
                loc.Tunnel = tunnel.GetComponent<DriveTunnel>();
                loc.HallFloor = hallFloor;
                loc.HallKits = hallKits;
                loc.Plug = plug;
                loc.Lamp = lamp;
                loc.Barrel = barrel;
                loc.Crate = crate;
                loc.Ladder = ladder;
                loc.Alcove = alcove;
                loc.DoorSegment = doorSegment;
                loc.PassageStraight = passage;
                loc.PassageCorner = passageCorner;
                loc.PassageEnd = passageEnd;
                loc.Manhole = manhole;
                loc.GatePrefab = gate.GetComponent<SewerGate>();
                loc.BranchPrefab = branch.GetComponent<SewerBranch>();
                loc.Flooding = flood;
                loc.SignPrefab = sign;
                loc.SignStandPrefab = stand;
                loc.CampStandPrefab = campStand.GetComponent<CampStand>();
                loc.Camp = campKit;
                loc.StallPrefab = stallPrefab;
                loc.CourierPrefab = courierPrefab;
                return root;
            });

            var piece = Prefab($"{PrefabsDir}/Vehicles/CargoPiece.prefab", () =>
            {
                var go = new GameObject("CargoPiece");
                go.AddComponent<CargoPiece>();
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true; // something to aim at, nothing to stumble over
                box.center = new Vector3(0f, 0.11f, 0f);
                box.size = new Vector3(0.3f, 0.24f, 0.3f);
                return go;
            });
            var car = Prefab($"{PrefabsDir}/Vehicles/Car.prefab", () => BuildCar(piece.GetComponent<CargoPiece>()));
            van = Prefab($"{PrefabsDir}/Vehicles/Van.prefab", () => VanBuilder.BuildVan(piece.GetComponent<CargoPiece>()));

            Link(art, ref art.Sewer, sewer);
            return car;
        }

        internal static Material SewerMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{SewerMaterials}/{name}.mat");

        static void BuildSewerMaterials()
        {
            FamiliesBuilder.ConfigureExternalTextures();
            void Pbr(string name, string id, Color tint, float smooth, float tiling)
            {
                var m = FamiliesBuilder.LitAsset($"{SewerMaterials}/{name}.mat");
                FamiliesBuilder.SetPbr(m, $"{FamiliesBuilder.ExternalTextures}/{id}", tint, smooth, tiling);
                EditorUtility.SetDirty(m);
            }
            void Plain(string name, Color color, float smooth, float metal)
            {
                var m = FamiliesBuilder.LitAsset($"{SewerMaterials}/{name}.mat");
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                EditorUtility.SetDirty(m);
            }
            Pbr("SewerBrick", "large_red_bricks", new Color(0.62f, 0.52f, 0.46f), 0.55f, 0.5f);
            Pbr("SewerStone", "concrete_wall_006", new Color(0.62f, 0.6f, 0.56f), 0.4f, 0.5f);
            Pbr("SewerConcrete", "concrete_floor_worn_001", new Color(0.7f, 0.69f, 0.64f), 0.5f, 0.5f);
            Pbr("SewerRust", "green_metal_rust", new Color(0.85f, 0.8f, 0.75f), 0.45f, 1f);
            Pbr("SewerWood", "dark_planks", new Color(0.95f, 0.85f, 0.75f), 0.35f, 1f);
            Plain("SewerWater", new Color(0.06f, 0.12f, 0.1f), 0.96f, 0f); // (water is a dielectric: no metal share)
            Plain("SewerDark", new Color(0.01f, 0.01f, 0.012f), 0f, 0f);
            // rails, pipes and the stripe paint: years without care, on real surfaces (box UVs in metres), no half-metal
            void Made(string name, Color color, string surface)
            {
                var m = FamiliesBuilder.LitAsset($"{SewerMaterials}/{name}.mat");
                SurfacesBuilder.SetSurface(m, surface, color, 0.7f, 1f, thing: true);
                EditorUtility.SetDirty(m);
            }
            Made("SewerMetal", new Color(0.22f, 0.23f, 0.24f), "steel");
            Made("SewerStripe", new Color(0.95f, 0.72f, 0.08f), "powdercoat");
            Mat("Sewer", "SewerGlow", new Color(1f, 0.82f, 0.55f), new Color(3.2f, 2.4f, 1.3f));
            Mat("Sewer", "SewerZone", new Color(0.35f, 1f, 0.55f), new Color(0.5f, 2.2f, 0.9f));
            // the road: a steel grate the water shows through (alpha-clipped texture, 0.5 m per tile)
            var grate = FamiliesBuilder.LitAsset($"{SewerMaterials}/SewerGrate.mat");
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Sewer/grate.png");
            grate.SetTexture("_BaseMap", tex);
            grate.SetTextureScale("_BaseMap", new Vector2(2f, 2f));
            grate.SetColor("_BaseColor", new Color(0.42f, 0.43f, 0.44f));
            grate.SetFloat("_Metallic", 1f); // galvanised steel: all metal (0.75 was half of something)
            grate.SetFloat("_Smoothness", 0.5f);
            grate.SetFloat("_AlphaClip", 1f);
            grate.SetFloat("_Cutoff", 0.5f);
            grate.EnableKeyword("_ALPHATEST_ON");
            grate.SetFloat("_Cull", (float)CullMode.Off);
            grate.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(grate);
            AssetDatabase.SaveAssets();
        }

        internal static Material SewerPart(string n)
        {
            if (n.StartsWith("Grate")) return SewerMat("SewerGrate");
            if (n.StartsWith("Stripe") || n.StartsWith("AccentHandle")) return SewerMat("SewerStripe");
            if (n.StartsWith("Brick")) return SewerMat("SewerBrick");
            if (n.StartsWith("Stone") || n.StartsWith("Frame") || n.StartsWith("Curbs") || n.StartsWith("BasinRim")) return SewerMat("SewerStone");
            if (n.StartsWith("Concrete") || n.StartsWith("BasinBed") || n.StartsWith("TrenchBed")) return SewerMat("SewerConcrete");
            if (n.StartsWith("Water")) return SewerMat("SewerWater");
            if (n.StartsWith("Rust") || n.StartsWith("Cage")) return SewerMat("SewerRust");
            if (n.StartsWith("Wood")) return SewerMat("SewerWood");
            if (n.StartsWith("Dark") || n.StartsWith("Gutter")) return SewerMat("SewerDark");
            if (n.StartsWith("Glow")) return SewerMat("SewerGlow");
            return SewerMat("SewerMetal");
        }

        internal static GameObject SewerModel(string file, Transform parent, Vector3 pos, float yaw = 0f, bool solid = true, string name = null)
        {
            var m = Model(file);
            m.name = name ?? file;
            m.transform.SetParent(parent, false);
            m.transform.localPosition = pos;
            m.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = SewerPart(n);
                bool water = n.StartsWith("Water"), glow = n.StartsWith("Glow");
                r.shadowCastingMode = water || glow ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
                bool trim = n.StartsWith("Stone") || n.StartsWith("Curbs") || n.StartsWith("Frames") || n.StartsWith("Plates") || n.StartsWith("MetalFrame");
                if (solid && !water && !glow && !trim) r.gameObject.AddComponent<MeshCollider>().sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            }
            return m;
        }

        /// <summary>
        /// The drivable kit is modelled along Blender +X, and the FBX import turns Blender +X into Unity −X (and +Y into −Z).
        /// Turned half round, a piece runs along Unity +X from its origin — where <see cref="SewerLocation"/> puts the next one
        /// (Blender +Y becomes Unity +Z). The cut-away segments of the drive scene stay as imported: their open side faces its camera.
        /// </summary>
        const float KitYaw = 180f;

        /// <summary>A kit piece as a prefab of its own (the model at its origin).</summary>
        static GameObject KitPiece(string file, bool solid, float yaw = 0f)
        {
            var root = new GameObject(file);
            SewerModel(file, root.transform, Vector3.zero, yaw, solid, "Model");
            return root;
        }

        /// <summary>
        /// A caged lamp on a wall (its model, turned to the wall): the beam — a wide spot off the wall and down — which is
        /// returned, and the halo beside it ("Halo": a short point light a step off the wall, no shadows) that lights the
        /// wall round the lamp, the vault and the floor under it (<see cref="Stealth.Level.SewerLamp"/>).
        /// </summary>
        internal static Light SewerLamp(Transform parent, Vector3 pos, float wallYaw, bool shadows, float intensity = 5.5f, float range = 11f, Color? color = null)
        {
            SewerModel("sewer_lamp", parent, pos, wallYaw, false);
            var away = Quaternion.Euler(0f, wallYaw, 0f) * Vector3.right;
            var tint = color ?? new Color(1f, 0.78f, 0.5f);
            var light = LevelLightBuilder.Lamp(parent, "Light", pos + away * 0.25f, Quaternion.LookRotation(away + Vector3.down * 0.7f), LightType.Spot,
                tint, intensity, range, shadows ? LightShadows.Soft : LightShadows.None);
            light.spotAngle = 150f;
            light.innerSpotAngle = 80f;
            var (haloIntensity, haloRange) = Stealth.Level.SewerLamp.HaloFor(intensity, range);
            LevelLightBuilder.Lamp(parent, "Halo", pos + away * 0.6f, Quaternion.identity, LightType.Point, tint, haloIntensity, haloRange);
            return light;
        }

        /// <summary>A shaft's lid lamp hangs this far under the lid, the one half way up this far (Tools/Blender/sewer.py LID_LAMP, MID_LAMP: their caged bulbs).</summary>
        const float ShaftLidLamp = 1.3f, ShaftMidLamp = 2.8f;

        /// <summary>The dim lamps that mark a way into a level (a tunnel's mouth in the hall, the doorway to the exit's passage).</summary>
        const float EntranceLamp = 3f;

        /// <summary>
        /// A dim shadowed bulb near the top of a shaft, shining up at the hatch's lid (its walls keep the light in: nothing
        /// in the house over it is lit through the floor).
        /// </summary>
        static Light LidLight(Transform parent, Vector3 pos, Vector3 up)
        {
            var light = LevelLightBuilder.Lamp(parent, "LidLight", pos, Quaternion.LookRotation(up), LightType.Spot, new Color(1f, 0.8f, 0.55f), 5f, 3.6f,
                LightShadows.Soft, UnityEngine.Rendering.Universal.UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow);
            light.spotAngle = 150f;
            light.innerSpotAngle = 90f;
            return light;
        }

        /// <summary>
        /// A bulb part way up a shaft lighting its walls up and / or down from it: wide spots without shadows, short enough
        /// to end inside the shaft (never up to the house's floor), so they cost no shadow map and light nothing else.
        /// <paramref name="lean"/>: off the wall the bulb hangs on, towards the shaft's middle.
        /// </summary>
        static void ShaftFill(Transform parent, Vector3 pos, Vector3 lean, bool up, bool down, float range = ShaftFillRange)
        {
            foreach (float way in new[] { 1f, -1f })
            {
                if (way > 0f ? !up : !down) continue;
                var light = LevelLightBuilder.Lamp(parent, way > 0f ? "ShaftFillUp" : "ShaftFillDown", pos + lean.normalized * 0.12f,
                    Quaternion.LookRotation(lean * 0.35f + Vector3.up * way), LightType.Spot, new Color(1f, 0.8f, 0.55f), 3f, range);
                light.spotAngle = 150f;
                light.innerSpotAngle = 90f;
            }
        }

        /// <summary>How far a shaft's fill light reaches, metres (under 3: LightLeakTests; the highest ends below the lid).</summary>
        const float ShaftFillRange = 2.4f;

        /// <summary>Where the lever's mounting plate sits on the portal's jamb (gate space: the exit's face, beside the opening).</summary>
        static readonly Vector3 LeverOnJamb = new(0.362f, 1.25f, 3.17f);

        /// <summary>The gate: the frame, the shutter (a collider while it is down) and the lever on the exit's side.</summary>
        static GameObject BuildSewerGate()
        {
            var root = new GameObject("SewerGate");
            var gate = root.AddComponent<SewerGate>();
            SewerModel("sewer_gate_frame", root.transform, Vector3.zero, KitYaw, true, "Frame");
            var door = SewerModel("sewer_gate_door", root.transform, Vector3.zero, KitYaw, false, "Door");
            var box = door.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 1.65f, 0f);
            box.size = new Vector3(0.3f, 3.3f, 5.8f);
            gate.Door = door.transform;
            gate.DoorCollider = box;
            // the lever on the portal's jamb beside the opening, on the exit's face (facing +X), not on the tunnel's wall
            var lever = SewerModel("sewer_lever", root.transform, LeverOnJamb, 90f, false, "Lever");
            lever.AddComponent<GateLever>().Gate = gate;
            gate.Handle = Find(lever, "AccentHandle");
            var grip = Child(gate.Handle, "Grip").transform; // (sewer.py: the bar across the handle's end)
            grip.SetPositionAndRotation(lever.transform.TransformPoint(new Vector3(0f, 0.31f, 0.21f)), lever.transform.rotation);
            gate.Grip = grip;
            var bulb = Find(lever, "GlowBulb");
            gate.LeverBulb = bulb != null ? bulb.GetComponent<Renderer>() : null;
            // its light comes from its caged bulb over the box: red while the way is shut, so it is found in the dark
            gate.LeverLight = LevelLightBuilder.Lamp(lever.transform, "LeverLight", new Vector3(0f, 0.4f, 0.12f), Quaternion.Euler(55f, 0f, 0f), LightType.Spot, new Color(1f, 0.25f, 0.15f), 4f, 3.2f);
            gate.LeverLight.spotAngle = 70f;
            gate.HazardLights = new[]
            {
                LevelLightBuilder.Lamp(root.transform, "HazardA", new Vector3(-0.7f, 3.6f, 2.6f), Quaternion.Euler(60f, 0f, 0f), LightType.Spot, new Color(1f, 0.55f, 0.1f), 0f, 8f),
                LevelLightBuilder.Lamp(root.transform, "HazardB", new Vector3(-0.7f, 3.6f, -2.6f), Quaternion.Euler(60f, 0f, 0f), LightType.Spot, new Color(1f, 0.55f, 0.1f), 0f, 8f),
            };
            return root;
        }

        /// <summary>A mouth's two lamps this far off its middle: between its stone frame (0.22 round the opening) and the column in the wall's end.</summary>
        const float MouthLampZ = SewerLocation.BranchHalf + 0.44f;

        /// <summary>A tunnel leading on: its bars, the zone and lights inside (shown while the way is open), the invisible wall.</summary>
        static GameObject BuildSewerBranch()
        {
            var root = new GameObject("SewerBranch");
            var b = root.AddComponent<SewerBranch>();
            SewerModel("sewer_branch", root.transform, Vector3.zero, KitYaw, true, "Tunnel");
            b.Plug = SewerModel("sewer_plug", root.transform, Vector3.zero, KitYaw, true, "Plug");
            b.Plug.SetActive(false);
            var bars = new GameObject("Bars");
            bars.transform.SetParent(root.transform, false);
            // round rusty bars (they were square cubes) through a chamfered rail and a foot rail
            const float wide = SewerLocation.BranchHalf * 2f;
            const int rods = 15;
            for (int i = 0; i < rods; i++)
            {
                var rod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rod.name = $"Bar{i}";
                Object.DestroyImmediate(rod.GetComponent<Collider>());
                rod.transform.SetParent(bars.transform, false);
                rod.transform.localPosition = new Vector3(0.35f, 1.9f, (i - (rods - 1) / 2f) * 0.4f);
                rod.transform.localScale = new Vector3(0.07f, 1.9f, 0.07f); // (the primitive is 2 m tall)
                var rr = rod.GetComponent<MeshRenderer>();
                rr.sharedMaterial = SewerMat("SewerRust");
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ChamferBox(bars.transform, "Rail", new Vector3(0.35f, 3.3f, 0f), new Vector3(0.1f, 0.12f, wide), SewerMat("SewerRust"), 0.015f);
            ChamferBox(bars.transform, "FootRail", new Vector3(0.35f, 0.25f, 0f), new Vector3(0.1f, 0.1f, wide), SewerMat("SewerRust"), 0.015f);
            var stop = bars.AddComponent<BoxCollider>();
            stop.center = new Vector3(0.35f, 1.9f, 0f);
            stop.size = new Vector3(0.2f, 3.8f, wide);
            b.Bars = bars;
            var open = new GameObject("WhenOpen");
            open.transform.SetParent(root.transform, false);
            b.WhenOpen = open;
            var zone = SewerMat("SewerZone");
            float x0 = SewerLocation.VoteFrom, x1 = SewerLocation.VoteTo, hw = SewerLocation.VoteHalfWidth;
            void Strip(string name, Vector3 c, Vector3 size, float yaw = 0f)
            {
                var go = Cube(open.transform, name, c, size, zone, false);
                go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
            const float y = 0.02f, line = 0.09f;
            Strip("ZoneNear", new Vector3(x0, y, 0f), new Vector3(line, 0.01f, hw * 2f));
            Strip("ZoneFar", new Vector3(x1, y, 0f), new Vector3(line, 0.01f, hw * 2f));
            Strip("ZoneLeft", new Vector3((x0 + x1) / 2f, y, -hw), new Vector3(x1 - x0, 0.01f, line));
            Strip("ZoneRight", new Vector3((x0 + x1) / 2f, y, hw), new Vector3(x1 - x0, 0.01f, line));
            for (int k = 0; k < 3; k++)
            {
                float x = x0 + 1.6f + k * 2.2f;
                Strip($"Chevron{k}L", new Vector3(x, y, -0.4f), new Vector3(1.1f, 0.01f, line * 1.6f), -40f); // the tips point into the tunnel
                Strip($"Chevron{k}R", new Vector3(x, y, 0.4f), new Vector3(1.1f, 0.01f, line * 1.6f), 40f);
            }
            foreach (var (x, power) in new[] { (5f, 3.5f), (17f, 2.8f), (30f, 2.4f), (44f, 2.2f), (58f, 2f), (72f, 1.8f), (86f, 1.6f) })
            {
                var l = LevelLightBuilder.Lamp(open.transform, "TunnelLight", new Vector3(x, 3.3f, 0f), Quaternion.Euler(90f, 0f, 0f), LightType.Spot, new Color(0.65f, 0.85f, 1f), power, 9f);
                l.spotAngle = 150f;
            }
            // a dim cold lamp on the hall's wall either side of the mouth (its brick: x -0.6..0; between the mouth's stone frame and the column at the wall's end): the
            // ways on are seen from anywhere in the hall, each a pool of the tunnels' own light in the hall's warm one
            var marks = new System.Collections.Generic.List<Light>();
            for (int k = 0; k < 2; k++)
            {
                var lamp = Child(open.transform, $"MouthLamp{k}", new Vector3(-0.65f, 2.4f, k == 0 ? -MouthLampZ : MouthLampZ));
                SewerLamp(lamp.transform, Vector3.zero, 180f, false, EntranceLamp, 8f, new Color(0.65f, 0.85f, 1f)).name = "MouthLight";
                marks.AddRange(lamp.GetComponentsInChildren<Light>(true)); // the beam and its halo
            }
            b.MouthLights = marks.ToArray();
            var wall = Child(root.transform, "StopWall", new Vector3(SewerLocation.StopAt, 1.8f, 0f)).AddComponent<BoxCollider>(); // invisible: the tunnel goes on as far as the eye sees
            wall.size = new Vector3(0.4f, 3.6f, wide + 0.2f);
            return root;
        }

        internal static Material CarMat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{CarMaterials}/{name}.mat");

        /// <summary>
        /// The cab's materials (car.py interior(): a part Cab&lt;X&gt; wears Car&lt;X&gt;; the seats and the steering wheel too):
        /// one of our tiled surfaces (<see cref="SurfacesBuilder.SetSurface"/>), its colour, how small the surface is drawn.
        /// </summary>
        static readonly (string name, string surface, Color color, float scale)[] CarCab =
        {
            ("CarDash", "leatherette", new Color(0.24f, 0.235f, 0.23f), 0.3f),          // the dash, the stack, the shroud: dark grained vinyl
            ("CarPanel", "leatherette", new Color(0.5f, 0.45f, 0.37f), 0.35f),          // the door cards and the kick panels: beige vinyl
            ("CarWall", "wallpaint", new Color(0.47f, 0.5f, 0.43f), 0.8f),          // the van's walls: plywood painted with what was left of a grey-green
            ("CarCarpet", "felt", new Color(0.31f, 0.285f, 0.26f), 0.6f),             // the floor pan, the toe board, the tunnel
            ("CarFloor", "rubber", new Color(0.3f, 0.295f, 0.285f), 0.4f),              // the mats, the pedals' pads, the gear lever's boot
            ("CarSteel", "steel", new Color(0.55f, 0.56f, 0.58f), 0.3f),            // the pedals' arms, the levers, the visors' rods
            ("CarChrome", "chrome", new Color(0.82f, 0.82f, 0.84f), 0.2f),           // bezels, knobs, handles, cranks
            ("CarLiner", "felt", new Color(0.68f, 0.65f, 0.58f), 0.6f),             // the headliner and the sun visors
            ("CarSeat", "leatherette", new Color(0.32f, 0.22f, 0.15f), 0.5f),           // the seats and the door cards' inserts: brown vinyl
            ("CarGrip", "plastic", new Color(0.18f, 0.18f, 0.19f), 0.3f),           // the steering wheel
            ("CarWood", "oak", new Color(0.62f, 0.45f, 0.28f), 0.5f),               // the van's worktop and shelf board
            ("CarPaint", "powdercoat", new Color(0.36f, 0.42f, 0.48f), 0.4f),       // the van's workbench cabinet: blue-grey enamel
            ("CarAmber", "plastic", new Color(0.95f, 0.55f, 0.1f), 0.2f),           // the indicators' lenses (unlit)
            ("CarAccent", "plastic_rough", new Color(0.2f, 0.21f, 0.22f), 0.35f),   // outside: the bumpers, the arches' flares, the mirrors, the handles
            ("CarDark", "rubber", new Color(0.06f, 0.06f, 0.065f), 0.5f),           // the underbody, the windows' rubbers, the wipers
            ("CarTyre", "rubber", new Color(0.09f, 0.09f, 0.095f), 0.4f),
            ("CarHazard", "powdercoat", new Color(0.66f, 0.52f, 0.15f), 0.4f),      // the van's hazard bands and lips: worn yellow enamel
            // what stands in the van (van_interior.py, van_upgrades.py): things off other things, screwed to its floor and walls
            ("CarBlanket", "felt", new Color(0.45f, 0.17f, 0.14f), 0.5f),           // Linus's blanket
            ("CarCanvas", "cloth", new Color(0.4f, 0.39f, 0.27f), 0.5f),            // the luggage net, bags, rolls
            ("CarStrap", "cloth", new Color(0.55f, 0.3f, 0.12f), 0.3f),             // orange webbing: belts, the nets of the empty bays
            ("CarTape", "plastic", new Color(0.52f, 0.53f, 0.53f), 0.3f),           // duct tape
            ("CarPly", "timber", new Color(0.62f, 0.47f, 0.3f), 0.5f),              // plywood: the crates, the boards, the shelves
            ("CarPaper", "paper", new Color(0.82f, 0.78f, 0.66f), 0.5f),            // notes, the printer's strip
            ("CarHandle", "wood", new Color(0.56f, 0.29f, 0.13f), 0.3f),            // the tools' grips
            ("CarSpeaker", "wood", new Color(0.42f, 0.27f, 0.15f), 0.4f),           // the loudspeaker's veneered case, the paper cones
            ("CarOrange", "powdercoat_gloss", new Color(0.7f, 0.27f, 0.06f), 0.4f), // the engine's second level: the added motor, its guards, its cabinet
            ("CarGold", "gold", new Color(0.8f, 0.56f, 0.2f), 0.2f),               // its third level: the coated caps on the drums' teeth
            ("CarRust", "iron", new Color(0.38f, 0.25f, 0.17f), 0.4f),              // angle iron left out in the rain
            ("CarGalv", "galvanized", new Color(0.6f, 0.61f, 0.61f), 0.4f),         // zinc-coated rails and brackets
            ("CarTin", "steel_matt", new Color(0.58f, 0.6f, 0.6f), 0.3f),           // bare sheet: frames, cans, the crew's odd fittings
            ("CarCopper", "copper", new Color(0.55f, 0.3f, 0.18f), 0.3f),           // coils and cable ends
            ("CarChequer", "diamond_plate", new Color(0.44f, 0.45f, 0.47f), 0.5f),  // the loot's floor
            ("CarGrey", "powdercoat", new Color(0.36f, 0.365f, 0.35f), 0.4f),       // the racks' slotted angle, the loudspeakers' box
            ("CarGraphite", "powdercoat", new Color(0.13f, 0.135f, 0.14f), 0.35f),  // cast housings and bezels, the screens' frames
            ("CarVice", "powdercoat", new Color(0.17f, 0.215f, 0.235f), 0.35f),     // the vice, the switch box
            ("CarEnamel", "powdercoat_gloss", new Color(0.8f, 0.78f, 0.7f), 0.3f),  // number plates, the big dial's ticks
            ("CarBlue", "powdercoat", new Color(0.18f, 0.28f, 0.45f), 0.35f),       // a jerrycan, a toolbox
            ("CarRed", "plastic_satin", new Color(0.66f, 0.1f, 0.07f), 0.3f),       // the teleport's button, the dial's red end, an extinguisher
            ("CarBinRed", "plastic", new Color(0.42f, 0.15f, 0.11f), 0.3f),         // the bench's bins
            ("CarBinBlue", "plastic", new Color(0.19f, 0.25f, 0.33f), 0.3f),
            ("CarBinOchre", "plastic", new Color(0.5f, 0.33f, 0.16f), 0.3f),
            ("CarBoard", "powdercoat", new Color(0.42f, 0.46f, 0.44f), 0.4f),       // the pegboard
            ("CarComposite", "plastic_rough", new Color(0.7f, 0.68f, 0.61f), 0.35f), // the terminal's yellowed computer cases
            ("CarCircuit", "plastic", new Color(0.1f, 0.24f, 0.15f), 0.3f),         // a bare circuit board
            ("CarScreen", "plastic_gloss", new Color(0.03f, 0.035f, 0.035f), 0.3f), // a dark screen's glass
            ("CarHole", "plastic_rough", new Color(0.05f, 0.05f, 0.05f), 0.4f),     // the dark inside of holes, slots, keys' gaps
            ("CarDial", "plastic_rough", new Color(0.07f, 0.07f, 0.072f), 0.3f),    // the big dial's face
        };

        /// <summary>A cab part's material: Cab&lt;X&gt; wears Car&lt;X&gt;, whatever follows X (a door it rides on, …_Driver).</summary>
        static string CabMaterial(string part)
        {
            string car = "Car" + part.Substring(3);
            return CarCab.Select(c => c.name).Where(car.StartsWith).OrderByDescending(c => c.Length).FirstOrDefault() ?? car;
        }

        const string VanPaintDir = Root + "/Art/Textures/Car/van";

        /// <summary>
        /// The minibus's baked maps (Tools/Blender/minibus). Its outside's (build.py bakes them, export.py puts them here): the sheet metal's, every
        /// fitting's and the wheels', the headlamps' dark and lit, the dusty glass's; its inside's (inside.py): the cab's, the couch's with the luggage.
        /// </summary>
        static readonly (string file, TextureImporterType type, bool srgb)[] VanMaps =
        {
            ("albedo.jpg", TextureImporterType.Default, true), ("mask.png", TextureImporterType.Default, false), ("normal.png", TextureImporterType.NormalMap, false),
            ("trim_base.png", TextureImporterType.Default, true), ("trim_mask.png", TextureImporterType.Default, false), ("trim_normal.png", TextureImporterType.NormalMap, false),
            ("cab_base.png", TextureImporterType.Default, true), ("cab_mask.png", TextureImporterType.Default, false), ("cab_normal.png", TextureImporterType.NormalMap, false),
            ("saloon_base.png", TextureImporterType.Default, true), ("saloon_mask.png", TextureImporterType.Default, false), ("saloon_normal.png", TextureImporterType.NormalMap, false),
            ("custom_base.png", TextureImporterType.Default, true), ("custom_mask.png", TextureImporterType.Default, false), ("custom_normal.png", TextureImporterType.NormalMap, false),
            ("lamp_base.png", TextureImporterType.Default, true), ("lamp_lit.png", TextureImporterType.Default, true), ("glass.png", TextureImporterType.Default, true),
        };

        /// <summary>
        /// The minibus's own materials. Its outside's (VanBuilder.PaintOutside) — VanBody: its sheet's baked paint (the green enamel, its dust, mud and rust, the
        /// pressings' round edges) over UVs in metres, 7.1 a tile (minibus/shell.py SHEET); over it the enamel's own prints, scratches and
        /// slow waves. VanTrim: the fittings and the wheels, one sheet; VanTail: the red lamps of that sheet, lit; VanLamp: a headlamp's
        /// picture, its bulb lit; VanGlass: the panes under road dust, the wipers' arcs kept clear. And the sheets of
        /// what is baked apart (VanBuilder.OwnSheets): VanCab and VanSaloon inside, VanCustom for the crew's own work outside. The big sheets are 4K: the default quality reads them a level down (TextureSizeRules).
        /// </summary>
        static void VanPaint()
        {
            foreach (var (file, type, srgb) in VanMaps)
            {
                if (AssetImporter.GetAtPath($"{VanPaintDir}/{file}") is not TextureImporter imp) { Debug.LogError($"[Builder] the van has no map {file} (Tools/Blender/minibus: export.py, inside.py)"); continue; }
                if (imp.textureType == type && imp.sRGBTexture == srgb && imp.mipmapEnabled && imp.filterMode == FilterMode.Trilinear && imp.anisoLevel == 4 && imp.maxTextureSize == 4096) continue;
                imp.textureType = type;
                imp.sRGBTexture = srgb;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 4;
                imp.maxTextureSize = 4096;
                imp.SaveAndReimport();
            }
            var m = Mat("Car", "VanBody", Color.white);
            SurfacesBuilder.SetSurface(m, "gloss", Color.white, scale: 7.1f, wear: 0.3f, folder: VanPaintDir); // (gloss: a tile a metre)
            // (the sheet has its own dirt, runs and floor grime, where the body gathers them)
            m.SetFloat("_Stains", 0f);
            m.SetFloat("_Streaks", 0f);
            m.SetFloat("_FloorDirt", 0f);
            m.SetTexture("_BumpMap", FamiliesBuilder.Tex($"{VanPaintDir}/normal.png")); // (the surfaces' own are normal.jpg: a baked one bears no blocks)
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
            string dir = $"{MaterialsDir}/Car";
            RiggedRobots.Make($"{dir}/VanTrim.mat", $"{VanPaintDir}/trim");
            RiggedRobots.Make($"{dir}/VanCab.mat", $"{VanPaintDir}/cab");
            RiggedRobots.Make($"{dir}/VanSaloon.mat", $"{VanPaintDir}/saloon");
            RiggedRobots.Make($"{dir}/VanCustom.mat", $"{VanPaintDir}/custom");
            Lit(RiggedRobots.Make($"{dir}/VanTail.mat", $"{VanPaintDir}/trim"), "trim_base.png", 2.5f);
            var lamp = FamiliesBuilder.LitAsset($"{dir}/VanLamp.mat");
            lamp.SetColor("_BaseColor", Color.white);
            lamp.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{VanPaintDir}/lamp_base.png"));
            lamp.SetFloat("_Smoothness", 0.88f);
            Lit(lamp, "lamp_lit.png", 4f);
            var glass = FamiliesBuilder.LitAsset($"{dir}/VanGlass.mat");
            glass.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{VanPaintDir}/glass.png"));
            CarPane(glass, Color.white);
        }

        /// <summary>A lamp of the van's own: its picture gives light back, this many times as bright as it is painted.</summary>
        static void Lit(Material m, string picture, float bright)
        {
            m.SetTexture("_EmissionMap", FamiliesBuilder.Tex($"{VanPaintDir}/{picture}"));
            m.SetColor("_EmissionColor", Color.white * bright);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmission | MaterialGlobalIlluminationFlags.RealtimeDirectEmission; // (as Mat's)
            m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// A car's glass: it darkens what is behind it and catches the lamps in a soft, broad sheen.
        /// - No sky: the sky mirrors nothing down there (RenderSettings.reflectionIntensity 0); a room's probe (RoomProbes) does.
        /// - Not smoothness 0.95: its lamp highlight was a pin of HDR light the bloom blew into a blob in the middle of the
        ///   view (play of P46), and with the highlights turned off the glass showed nothing at all (play of P48c,
        ///   2026-12-06: "car glass is completely missing"). A broad sheen at 0.7 is many times dimmer at its peak.
        /// </summary>
        static void CarPane(Material glass, Color colour)
        {
            glass.SetColor("_BaseColor", colour); // (Mat keeps an existing material's values)
            glass.SetFloat("_Smoothness", 0.7f);
            Translucent(glass);
            // (premultiplied, as URP keeps it for a preserve-specular transparent: left at SrcAlpha, URP's own check put it
            // back to One later in the build, and the material changed on disk every cycle — a full player build each time)
            if (glass.GetFloat("_BlendModePreserveSpecular") > 0.5f)
            {
                glass.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                glass.EnableKeyword("_ALPHAPREMULTIPLY_ON"); // (the shader multiplies what the blend no longer does)
            }
            glass.SetFloat("_EnvironmentReflections", 1f);
            glass.DisableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            glass.SetFloat("_SpecularHighlights", 1f);
            glass.DisableKeyword("_SPECULARHIGHLIGHTS_OFF");
        }

        static void BuildCarMaterials()
        {
            // The pickup's body on a real surface (its parts have box UVs in metres): glossy paint worn by daily use; the rest of
            // both cars is CarCab. The colour is fixed here, and the
            // surface is laid on every build (Mat keeps an existing material, so a colour read back from it would drift).
            void Made(string name, Color color, float smoothness, string surface, float wear)
            {
                var m = Mat("Car", name, color, smoothness: smoothness);
                SurfacesBuilder.SetSurface(m, surface, color, 0.7f, wear, thing: true);
                EditorUtility.SetDirty(m);
            }
            // (the body's wear kept low: wear also takes the finish's gloss down, and at 0.5 the gloss paint was plain powder coat)
            Made("CarBody", new Color(0.78f, 0.36f, 0.12f), 0.55f, "powdercoat_gloss", 0.2f);
            VanPaint();
            Mat("Car", "CarHead", new Color(1f, 0.96f, 0.85f), new Color(4f, 3.7f, 3f));
            Mat("Car", "CarTail", new Color(1f, 0.15f, 0.1f), new Color(3f, 0.3f, 0.2f));
            Mat("Car", "CarSpot", new Color(1f, 0.85f, 0.5f), new Color(2.5f, 2.1f, 1.2f));
            // the cab's lamps behind their yellowed lenses: dim enough that the picture's exposure does not burn them white
            var dome = Mat("Car", "CarDome", new Color(0.9f, 0.7f, 0.4f), new Color(1.1f, 0.62f, 0.18f));
            dome.SetColor("_BaseColor", new Color(0.9f, 0.7f, 0.4f)); // (Mat keeps an existing material's values)
            dome.SetColor("_EmissionColor", new Color(1.1f, 0.62f, 0.18f));
            EditorUtility.SetDirty(dome);
            Mat("Car", "CarGlowAmber", new Color(1f, 0.55f, 0.12f), new Color(2.6f, 1.2f, 0.2f)); // the bunker's AI: its eye, its terminal's lamps
            Mat("Car", "CarGlowGreen", new Color(0.25f, 1f, 0.45f), new Color(0.5f, 2.2f, 0.9f)); // little lamps that say "ready"
            // the cab inside (car.py interior()): what each part is made of, worn by daily hard use
            foreach (var (name, surface, color, scale) in CarCab)
            {
                var m = Mat("Car", name, color);
                SurfacesBuilder.SetSurface(m, surface, color, scale, wear: 0.5f, thing: true);
                EditorUtility.SetDirty(m);
            }
            Mat("Car", "CarMirror", new Color(0.34f, 0.37f, 0.4f), smoothness: 0.93f); // the van's inside mirror: plain dusty glass (nothing to mirror down there)
            // the printed dials (Tools/Art/generate_car_dials.py), backlit dimly: the figures and needles glow, the black stays black
            var dials = FamiliesBuilder.Tex($"{Root}/Art/Textures/Covers/car_dials.png");
            var gauges = Mat("Car", "CarGauges", Color.white, new Color(0.45f, 0.45f, 0.45f), smoothness: 0.6f);
            gauges.SetTexture("_BaseMap", dials);
            gauges.SetTexture("_EmissionMap", dials);
            gauges.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(gauges);
            Mat("Car", "CarTell", new Color(0.3f, 0.5f, 1f), new Color(0.9f, 1.5f, 4f)); // the high-beam tell-tale: the beams are always on high
            Mat("Car", "CarNeedle", new Color(0.95f, 0.22f, 0.08f), new Color(1.1f, 0.2f, 0.06f)); // the dials' needles: lit red paint
            var tint = new Color(0.04f, 0.05f, 0.06f, 0.5f);
            CarPane(Mat("Car", "CarGlass", tint, smoothness: 0.7f), tint);
        }

        /// <summary>The car's windscreen for what stands before it (Car.Windscreen): the middle of its outer face, how far it leans back from upright, degrees.</summary>
        internal static Transform Windscreen(GameObject body, Vector3 middle, float lean)
        {
            var glass = Child(body.transform, "Windscreen", middle).transform;
            glass.localRotation = Quaternion.Euler(-lean, 0f, 0f);
            return glass;
        }

        /// <summary>A car model's parts their materials by name; what has no other is the pickup's paint (the van's outside: VanBuilder.PaintOutside).</summary>
        internal static void PaintCar(GameObject model)
        {
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = n.StartsWith("AccentWheel") ? CarMat("CarTyre")
                    : n.StartsWith("AccentSteering") ? CarMat("CarGrip")
                    : n.StartsWith("Cab") ? CarMat(CabMaterial(n))
                    : n.StartsWith("PrintGauges") ? CarMat("CarGauges")
                    : n.StartsWith("EyeHead") ? CarMat("CarHead")
                    : n.StartsWith("EyeTail") ? CarMat("CarTail")
                    : n.StartsWith("EyeDome") ? CarMat("CarDome")
                    : n.StartsWith("EyeTell") ? CarMat("CarTell")
                    : n.StartsWith("EyeNeedle") ? CarMat("CarNeedle")
                    : n.StartsWith("EyeAmber") ? CarMat("CarGlowAmber")
                    : n.StartsWith("EyeGreen") ? CarMat("CarGlowGreen")
                    : n.StartsWith("Eye") ? CarMat("CarSpot")
                    : n.StartsWith("Glass") ? CarMat("CarGlass")
                    : n.StartsWith("Seat") ? CarMat("CarSeat")
                    : n.StartsWith("Dark") ? CarMat("CarDark")
                    : n.StartsWith("Accent") ? CarMat("CarAccent")
                    : CarMat("CarBody");
                if (n.StartsWith("Eye") || n.StartsWith("Glass")) r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.sharedMaterial == null) Debug.LogError($"[Builder] the car's part {n} has no material (SewerBuilder.CarCab)");
            }
        }

        /// <summary>
        /// The dash alive (<see cref="CarDash"/>): the model's needles found by name. They go under the printed dials' part, so
        /// a mirrored car carries them over with it as they lie (CarLook.DriverPart), not each to its own other side.
        /// </summary>
        internal static CarDash Dash(Car car, GameObject model)
        {
            var dash = car.gameObject.AddComponent<CarDash>();
            dash.Car = car;
            var dials = Find(model, "PrintGauges" + CarLook.DriverPart);
            Transform Needle(string name)
            {
                var needle = Find(model, "EyeNeedle" + name + CarLook.DriverPart);
                if (needle == null || dials == null) Debug.LogError($"[Builder] the car {model.name} has no needle {name} or no dials (car.py needles())");
                else needle.SetParent(dials, true);
                return needle;
            }
            dash.Fuel = Needle("Fuel");
            dash.Revs = Needle("Revs");
            dash.Speed = Needle("Speed");
            dash.Heat = Needle("Heat");
            return dash;
        }

        /// <summary>Chips spat up out of the shredder's mouth while it chews (no emission until then: CarShredder turns it on).</summary>
        internal static ParticleSystem ShredderChips(Transform mouth)
        {
            var go = Child(mouth, "Chips", Vector3.up * 0.05f);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f); // the cone up out of the mouth
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.5f, 0.42f), new Color(0.25f, 0.24f, 0.22f));
            main.gravityModifier = 2.2f;
            main.maxParticles = 200;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.playOnAwake = true;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 0.08f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-8f, 8f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            var mat = FamiliesBuilder.LitAsset($"{CarMaterials}/ShredderChip.mat");
            var particles = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (particles != null) mat.shader = particles;
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        /// <summary>Where the workbench's top is in the car's frame (Tools/Blender/car_bench.py): the hands go there.</summary>
        static readonly Vector3 CarBenchTop = new(0f, 1.2f, -0.585f);

        /// <summary>The bench's paint by part (car_bench.py): a green steel frame, a wooden top, the pegboard, steel tools, red grips, the lamp.</summary>
        internal static readonly (string part, Color color, float smooth, bool glow)[] CarBenchLooks =
        {
            ("Body", new Color(0.18f, 0.3f, 0.24f), 0.45f, false), ("Accent", new Color(0.7f, 0.5f, 0.3f), 0.3f, false),
            ("AccentBoard", new Color(0.75f, 0.74f, 0.7f), 0.2f, false), ("Trim", new Color(0.65f, 0.67f, 0.7f), 0.7f, false),
            ("TrimHandle", new Color(0.8f, 0.15f, 0.1f), 0.5f, false), ("EyeLamp", new Color(1f, 0.85f, 0.6f), 0.5f, true),
            ("TrimChrome", new Color(0.85f, 0.87f, 0.9f), 0.92f, false), ("Hazard", new Color(0.95f, 0.75f, 0.1f), 0.4f, false),
            ("Dark", new Color(0.08f, 0.08f, 0.09f), 0.35f, false), ("EyeBeacon", new Color(1f, 0.5f, 0.1f), 0.6f, true),
            ("AccentWindow", new Color(0.12f, 0.1f, 0.09f), 0.9f, false), ("EyeRadio", new Color(0.35f, 1f, 0.45f), 0.7f, true),
            ("BluePaint", new Color(0.15f, 0.3f, 0.58f), 0.45f, false),
        };

        /// <summary>
        /// The workbench at the cab's end of the bed (Tools/Blender/car_bench.py, modelled in the car's frame): its model on
        /// the car's body (it sways with it), the place E opens it (<see cref="CarWorkbench"/>) at its top.
        /// </summary>
        static void BuildCarBench(Transform root, Transform body)
        {
            if (BenchModel(body) == null) Debug.LogWarning("[Builder] car_workbench.fbx missing: run Tools/Blender/car_bench.py");
            Child(root, "BenchUse", CarBenchTop).AddComponent<CarWorkbench>();
        }

        /// <summary>The bed's workbench model (Tools/Blender/car_bench.py) under <paramref name="parent"/>, its parts painted; null if not built.</summary>
        internal static GameObject BenchModel(Transform parent)
        {
            if (AssetDatabase.FindAssets("car_workbench t:Model", new[] { ModelsDir }).Length > 0)
            {
                var model = Model("car_workbench");
                model.name = "Workbench";
                model.transform.SetParent(parent, false);
                foreach (var (part, color, smooth, glow) in CarBenchLooks)
                    Mat("Props", $"CarBench_{part}", color, glow ? color * 1.4f : (Color?)null, smoothness: smooth);
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = r.gameObject.name;
                    string part = CarBenchLooks.Where(x => n.StartsWith(x.part)).OrderByDescending(x => x.part.Length).Select(x => x.part).FirstOrDefault() ?? "Body";
                    r.sharedMaterial = M($"CarBench_{part}");
                    if (n.StartsWith("Eye")) r.shadowCastingMode = ShadowCastingMode.Off;
                }
                return model;
            }
            return null;
        }

        /// <summary>
        /// Linus asleep in the trunk, in the car's frame: where the real one sleeps (StorageBot.TrunkSpot: the bed's
        /// tailgate end + (0.45, 0.02, 0.4)), facing the tailgate.
        /// </summary>
        static readonly Vector3 KennelMuleAt = new(0.45f, 0.88f, -1.95f);

        /// <summary>The pickup's bed floor where things may lie (cm, the bed's frame): its width, up to the workbench, but Linus's corner.</summary>
        static readonly CargoArea[] PickupFloor = { new(Rect.MinMaxRect(-75f, 2f, 22f, 133f)), new(Rect.MinMaxRect(22f, 68f, 75f, 133f)) };

        /// <summary>
        /// The car's upgrades as they look (Tools/Blender/car_upgrades.py, modelled in the car's frame like the bench): the
        /// engine's shredder levels and the kennel on the car's body (its crates are the van's only: the pickup's open at its
        /// workbench, GameUpgradeBench.AtCrate), the teleport's panic button on
        /// the pickup's own model (it moves to the other side with the steering wheel: CarLook.Mirror), and Linus curled up
        /// asleep in the trunk, all shown by <see cref="CarUpgradeLook"/> from the replicated levels.
        /// </summary>
        static void BuildCarUpgrades(Transform root, Transform body, Transform pickup)
        {
            var look = root.gameObject.AddComponent<CarUpgradeLook>();
            var shredder = UpgradeModel("car_shredder", body);
            if (shredder != null)
            {
                shredder.name = "ShredderLevels";
                look.Shredder = UpgradeLevels(shredder, "Engine");
            }
            var car = root.GetComponent<Car>();
            look.PanicButton = PanicButton(UpgradeModel("car_panic", pickup), car);
            look.Radio = Radio(UpgradeModel("car_radio", body));
            // the front doors from inside: E at the door gets one out (E anywhere else does not)
            for (int seat = 0; seat < 2; seat++)
            {
                var door = Child(root, $"Door{seat}").AddComponent<CarDoor>();
                door.Car = car;
                door.Seat = seat;
            }
            look.KennelMule = SleepingMule(body, KennelMuleAt);
        }

        /// <summary>
        /// An upgrade's model (Tools/Blender/car_upgrades.py, van_upgrades.py: modelled in its car's frame) under
        /// <paramref name="parent"/>, no colliders; painted with the bench's looks (by name prefix), or as the car's own parts
        /// (<see cref="PaintCar"/>) with <paramref name="carPaint"/>; null if not built.
        /// </summary>
        internal static GameObject UpgradeModel(string file, Transform parent, bool carPaint = false)
        {
            if (AssetDatabase.FindAssets($"{file} t:Model", new[] { ModelsDir }).Length == 0)
            {
                Debug.LogWarning($"[Builder] {file}.fbx missing: run its script in Tools/Blender (car_upgrades.py, van_upgrades.py)");
                return null;
            }
            var model = Model(file);
            model.transform.SetParent(parent, false);
            if (carPaint) PaintCar(model);
            else
            {
                foreach (var (part, color, smooth, glow) in CarBenchLooks)
                    Mat("Props", $"CarBench_{part}", color, glow ? color * 1.4f : (Color?)null, smoothness: smooth);
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = r.gameObject.name;
                    string part = CarBenchLooks.Where(x => n.StartsWith(x.part)).OrderByDescending(x => x.part.Length).Select(x => x.part).FirstOrDefault() ?? "Body";
                    r.sharedMaterial = M($"CarBench_{part}");
                    if (n.StartsWith("Eye")) r.shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return model;
        }

        /// <summary>
        /// A holder per level of an upgrade's model: the objects named …&lt;tag&gt;1…, …&lt;tag&gt;2…, … under its own, hidden;
        /// the holders by level from 1 (a level the model has no objects of is an empty holder).
        /// </summary>
        internal static GameObject[] UpgradeLevels(GameObject model, string tag, int count = 3, int first = 1)
        {
            var levels = new GameObject[count];
            var parts = model.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.transform).ToArray();
            for (int i = 0; i < count; i++)
            {
                var holder = new GameObject($"{tag}{i + first}").transform;
                holder.SetParent(model.transform, false);
                foreach (var t in parts.Where(t => t.name.Contains($"{tag}{i + first}"))) t.SetParent(holder, true);
                holder.gameObject.SetActive(false);
                levels[i] = holder.gameObject;
            }
            return levels;
        }

        /// <summary>
        /// A teleport's button (its model, hidden): pressed by looking at its red mushroom (CarPanicButton). <paramref name="number"/>:
        /// 0 the glovebox's, 1 the one over the van's windscreen, with its little lamps that light up as the teleport charges.
        /// </summary>
        internal static GameObject PanicButton(GameObject panic, Car car, int number = 0)
        {
            if (panic == null) return null;
            panic.name = "PanicButton";
            var dome = panic.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("TrimHandle") || r.name.StartsWith("CabRed"));
            var press = new GameObject("Press");
            press.transform.SetParent(panic.transform, false);
            press.transform.position = dome != null ? dome.bounds.center : panic.transform.position;
            // (its forward out of the housing under the mushroom, or of the disc it stands on: the way a palm comes down on it)
            var under = panic.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name.StartsWith("Hazard_Panic") || r.name.StartsWith("CabTin"));
            if (dome != null) press.transform.rotation = Quaternion.LookRotation(under != null ? dome.bounds.center - under.bounds.center : panic.transform.up, panic.transform.forward);
            var button = press.AddComponent<CarPanicButton>();
            button.Car = car;
            button.Number = number;
            button.Charge = panic.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("EyeGreenCharge")).OrderBy(r => r.name).ToArray<Renderer>();
            panic.SetActive(false);
            return panic;
        }

        /// <summary>The radio (its model, hidden): its songs from the dash (CarRadio), the front a cassette is let go on (a trigger: nothing bumps into it).</summary>
        internal static GameObject Radio(GameObject radio)
        {
            if (radio == null) return null;
            radio.name = "Radio";
            var all = radio.GetComponentsInChildren<MeshRenderer>(true).Select(r => r.bounds).ToArray();
            var b = all.Length > 0 ? all[0] : new Bounds(radio.transform.position, Vector3.one * 0.2f);
            foreach (var x in all) b.Encapsulate(x);
            var slot = radio.AddComponent<BoxCollider>();
            slot.isTrigger = true;
            slot.center = radio.transform.InverseTransformPoint(b.center);
            slot.size = b.size + new Vector3(0.04f, 0.04f, 0.04f);
            var source = radio.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            var player = radio.AddComponent<CarRadio>();
            player.Source = source;
            player.Slot = slot;
            radio.SetActive(false);
            return radio;
        }

        /// <summary>
        /// Linus asleep in the car (hidden): curled up, his eyes shut (a still pose, no animator), his own size and pack, at
        /// <paramref name="at"/> under <paramref name="parent"/> facing <paramref name="yaw"/> (180: out at the back of the car); he snores.
        /// </summary>
        internal static GameObject SleepingMule(Transform parent, Vector3 at, float yaw = 180f)
        {
            var mule = RaccoonBuilder.RaccoonModel(out var muleAnimator, out _);
            var curl = AssetDatabase.LoadAllAssetsAtPath(RaccoonBuilder.RaccoonFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Curl");
            if (curl != null) curl.SampleAnimation(muleAnimator.gameObject, 0f);
            RaccoonBuilder.SetLids(RaccoonBuilder.Lids(mule), new Stealth.Game.MuleLids(1f, 0f, 0f));
            Object.DestroyImmediate(muleAnimator);
            mule.name = "KennelMule";
            mule.transform.SetParent(parent, false);
            mule.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f) * mule.transform.localRotation);
            foreach (var c in mule.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            mule.AddComponent<Stealth.Game.StorageBotSounds>().Asleep = true; // (it snores)
            mule.SetActive(false);
            return mule;
        }

        /// <summary>
        /// The team's pickup (network prefab): the painted model under a Body pivot that bounces, the wheels and the
        /// steering wheel found by name, four seats, the hopper on the hood, the bed, colliders for the chassis and the cab,
        /// headlights, the engine's loop.
        /// </summary>
        static GameObject BuildCar(CargoPiece piece)
        {
            var root = new GameObject("Car");
            root.AddComponent<NetworkObject>();
            var nt = root.AddComponent<CarTransform>();
            nt.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            nt.UseUnreliableDeltas = true; // (a lost delta is outdated by the next: reliable ones queued up on a lossy link and the client fell tens of seconds behind)
            nt.SyncRotAngleX = false;
            nt.SyncRotAngleZ = false;
            nt.SyncScaleX = nt.SyncScaleY = nt.SyncScaleZ = false;
            var car = root.AddComponent<Car>();
            root.AddComponent<CarNet>();
            var body = Child(root.transform, "Body");
            var model = Model("pickup");
            model.transform.SetParent(body.transform, false);
            PaintCar(model);
            car.Body = body.transform;
            car.Model = model.transform;
            car.Windscreen = Windscreen(body, new Vector3(0f, 1.519f, 0.526f), 38.66f); // (car.py glass(): its outer face)
            car.Wheels = new[] { "AccentWheelFL", "AccentWheelFR", "AccentWheelRL", "AccentWheelRR" }.Select(n => Find(model, n)).ToArray();
            car.Steering = Find(model, "AccentSteering");
            car.Grinder = Find(model, "AccentHopperGrinder");
            car.LightGlow = Parts(model, "EyeHead");
            Dash(car, model);
            car.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            car.CargoPrefab = piece;

            // the driver sits behind the model's steering wheel, the passenger beside (a left-hand car swaps them at runtime: CarLook)
            float driverX = car.Steering != null ? root.transform.InverseTransformPoint(car.Steering.position).x : -0.42f;
            var seatPoints = new[]
            {
                new Vector3(driverX, 0.75f, -0.05f), new Vector3(-driverX, 0.75f, -0.05f),
                new Vector3(-0.5f, 1.12f, -1.95f), new Vector3(0.5f, 1.12f, -1.95f),
            };
            car.Seats = new Transform[seatPoints.Length];
            for (int i = 0; i < seatPoints.Length; i++)
            {
                var s = Child(body.transform, $"Seat{i}", seatPoints[i]);
                var use = s.AddComponent<CarSeat>();
                use.Car = car;
                use.Seat = i;
                use.Height = i < 2 ? 0.43f : seatPoints[i].y - 0.85f; // (the bed's floor; in the cab the legs stay as the Sit take has them)
                car.Seats[i] = s.transform;
            }
            var hopperAt = car.Grinder != null ? root.transform.InverseTransformPoint(car.Grinder.position) + Vector3.up * 0.15f : new Vector3(0f, 1.56f, 1.55f);
            var hopper = Child(root.transform, "Hopper", hopperAt);
            hopper.AddComponent<CarHopper>();
            // the shredder: the things thrown in heap up in the mouth and go under the blades, chips flying (CarShredder)
            var shredder = root.AddComponent<CarShredder>();
            shredder.Mouth = hopper.transform;
            shredder.PiecePrefab = piece;
            shredder.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            shredder.Car = car;
            shredder.Chips = ShredderChips(hopper.transform);
            // the bed's floor (things lie on it loose: Cargo), under the body so they ride its bounce: its frame at the
            // tailgate's middle, +Z to the cab; the floor clear of Linus's corner by the tailgate and of the workbench
            car.Bed = Child(body.transform, "Bed", new Vector3(0f, 0.86f, -2.35f)).transform;
            car.FloorAreas = PickupFloor;
            BuildCarBench(root.transform, body.transform);
            BuildCarUpgrades(root.transform, body.transform, model.transform);
            car.CargoRoot = Child(body.transform, "Cargo").transform;

            // solid: the chassis with the bed walls and the cab; the hull (for the walls ahead) is not a collider of its own
            var chassis = Child(root.transform, "Chassis").AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.6f, 0f);
            chassis.size = new Vector3(1.95f, 0.75f, 4.85f);
            car.Chassis = chassis;
            var cab = Child(root.transform, "Cab").AddComponent<BoxCollider>();
            cab.center = new Vector3(0f, 1.45f, 0.7f);
            cab.size = new Vector3(1.8f, 0.95f, 1.9f);
            var hull = Child(root.transform, "Hull").AddComponent<BoxCollider>();
            hull.center = new Vector3(0f, 0.95f, 0f);
            hull.size = new Vector3(2.0f, 1.5f, 4.95f);
            hull.enabled = false;
            car.Hull = hull;

            car.Headlights = new[]
            {
                // at the model's head lamps (car.py head_lights: x ±0.70, 0.92 up, nose at z 2.35), just ahead of the bumper
                // high beams, always on: a wide bright throw down the tunnel — walls and vault lit well ahead
                LevelLightBuilder.Lamp(root.transform, "HeadlightL", new Vector3(-0.7f, 0.92f, 2.55f), Quaternion.Euler(2f, -4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
                LevelLightBuilder.Lamp(root.transform, "HeadlightR", new Vector3(0.7f, 0.92f, 2.55f), Quaternion.Euler(2f, 4f, 0f), LightType.Spot, new Color(1f, 0.95f, 0.85f), 45f, 65f),
            };
            foreach (var l in car.Headlights) { l.spotAngle = 72f; l.innerSpotAngle = 10f; } // (a soft beam: bright in its middle, fading all the way out — a wide inner cone drew a hard-edged disc on a wall)
            // the dome light in the cab (car.py dome_light: under the roof over the seats' middle, Unity z = −Blender y): a warm
            // glow over the seats and the dashboard (dim: it must not light the whole cab up), always on like the beams; no shadows, too weak to matter outside the cab
            car.DomeLight = LevelLightBuilder.Lamp(car.Body, "DomeLight", new Vector3(0f, 1.69f, 0.14f) - car.Body.localPosition, Quaternion.identity, LightType.Point, new Color(1f, 0.86f, 0.62f), 0.7f, 2.4f);
            var engine = root.AddComponent<AudioSource>();
            engine.clip = AudioBuilder.Bank != null ? AudioBuilder.Bank.CarEngine : null;
            engine.loop = true;
            engine.playOnAwake = false;
            engine.spatialBlend = 1f;
            engine.rolloffMode = AudioRolloffMode.Linear;
            engine.minDistance = 3f;
            engine.maxDistance = 35f;
            engine.dopplerLevel = 0f;
            car.Engine = engine;
            return root;
        }
    }
}
