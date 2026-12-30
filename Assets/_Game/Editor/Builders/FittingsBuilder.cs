using System.Linq;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's fittings (see <see cref="AssetBuilder"/>): BuildFittings.
    /// </summary>
    public static class FittingsBuilder
    {
        /// <summary>
        /// The house's fittings with a part to play (built with the level art): the light switch by a doorway, the grate in
        /// a ceiling (the way into the crawl ducts), the lid over the shaft to the basement with its ladder and the storage
        /// robot's link up it. <paramref name="util"/>: the services' materials by <see cref="UtilitySlot"/>; <paramref name="led"/>: the switch's glow.
        /// </summary>
        /// <summary>
        /// A floor hatch's model (Tools/Blender/hatches.py) under <paramref name="parent"/>, painted with the services'
        /// materials by part: the yellow frame and lifting bar, the dark bolts, ribs, knuckles and well, the steel lid,
        /// the lamps in the hatch's colour. No colliders of its own (the prefab sets them), no shadows from the thin frame.
        /// </summary>
        internal static GameObject HatchModel(string file, Transform parent, Material[] util, float yaw = 0f)
        {
            var model = Model(file);
            model.transform.SetParent(parent, false);
            model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                r.sharedMaterial = n.StartsWith("Frame") || n.StartsWith("Handle") || n.StartsWith("Rungs") ? util[(int)UtilitySlot.Warning]
                    : n.StartsWith("Lid") || n.StartsWith("Well") ? util[(int)UtilitySlot.Panel]
                    : n.StartsWith("EyeLamp") ? M("HatchRing")
                    : util[(int)UtilitySlot.Dark];
                if (n.StartsWith("Frame") || n.StartsWith("Bolts") || n.StartsWith("Pit") || n.StartsWith("EyeLamp"))
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return model;
        }

        /// <summary>
        /// The conspiracy theorist's room (<see cref="ConspiracyRoom"/>): his hatch — the shaft's lid and frame, and two code
        /// locks bolted on the lid by its free (+Z) edge, a keypad on each one's slope and a lamp over it (letters and
        /// digits, <see cref="Stealth.Items.HatchLock"/>); the steel ladder under it, a floor high; the planks over a boarded-up door (one side, with a
        /// carving navmesh obstacle); the clothes on a hook and hanger.
        /// </summary>
        /// <summary>The hatch code lock's slope (Tools/Blender/hatch_code_lock.py, in Unity's axes): its low edge at z FRONT, y LOW, its high one at z BACK, y HIGH.</summary>
        const float HatchLockSlopeFront = 0.10f, HatchLockSlopeBack = -0.17f, HatchLockSlopeLow = 0.045f, HatchLockSlopeHigh = 0.19f;
        /// <summary>The locks this far either side of the lid's middle, their slopes' low edges this far in from its free edge, metres.</summary>
        const float HatchLockAside = 0.3f, HatchLockFromEdge = 0.045f;
        /// <summary>The lid's top over its pivot (the model hatch_lid_shaft, its collider), metres; a keypad's size on a lock.</summary>
        const float LidTop = 0.035f, HatchPadScale = 0.7f;

        static void BuildSealedRoom(LevelArt art, Material[] util)
        {
            float half = Basement.ShaftHalf, lip = 0.03f;
            var hatch = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/SealedHatch.prefab", () =>
            {
                var go = new GameObject("SealedHatch");
                HatchModel("hatch_frame_shaft", go.transform, util);
                var lid = new GameObject("Lid").transform;
                lid.SetParent(go.transform, false);
                lid.localPosition = new Vector3(0f, 0.024f, -half - lip);
                float side = 2 * half + 2 * lip;
                HatchModel("hatch_lid_shaft", lid, util);
                var plate = lid.gameObject.AddComponent<BoxCollider>();
                plate.center = new Vector3(0f, 0.0175f, side / 2f);
                plate.size = new Vector3(side, 0.035f, side);
                go.AddComponent<KeepUnmerged>();
                var h = go.AddComponent<ShaftHatch>();
                h.Lid = lid;
                h.LidCollider = plate;
                h.Sealed = true;
                // the two code locks (Tools/Blender/hatch_code_lock.py) bolted on the lid by its free edge, their hasps over
                // it: they open with the lid; the keypads on their slopes face whoever stands beyond that edge, the letters
                // on his left (+X: he looks along −Z), the digits on his right
                float slope = Mathf.Atan2(HatchLockSlopeHigh - HatchLockSlopeLow, HatchLockSlopeFront - HatchLockSlopeBack);
                var up = new Vector3(0f, Mathf.Sin(slope), -Mathf.Cos(slope));           // up the slope, away from the edge
                var front = new Vector3(0f, HatchLockSlopeLow, HatchLockSlopeFront);
                for (int part = 0; part < 2; part++)
                {
                    var holder = new GameObject(part == 0 ? "HatchLockLetters" : "HatchLockDigits").transform;
                    holder.SetParent(lid, false);
                    holder.localPosition = new Vector3(part == 0 ? HatchLockAside : -HatchLockAside, LidTop, side - HatchLockFromEdge - HatchLockSlopeFront);
                    var model = Model("hatch_code_lock");
                    model.transform.SetParent(holder, false);
                    Paint(model, "PropAccent", "Metal", "LockLamp");
                    // (a box under the slope: one does not walk through the housing, and the keys over the slope stay clear)
                    var block = new GameObject("Block").transform;
                    block.SetParent(holder, false);
                    block.localRotation = Quaternion.Euler(slope * Mathf.Rad2Deg, 0f, 0f);
                    float length = (HatchLockSlopeFront - HatchLockSlopeBack) / Mathf.Cos(slope);
                    var normal = new Vector3(0f, Mathf.Cos(slope), Mathf.Sin(slope));
                    block.localPosition = front + up * (length / 2f) - normal * 0.06f;
                    block.gameObject.AddComponent<BoxCollider>().size = new Vector3(0.2f, 0.12f, length);
                    // the keypad lying on the slope, its foot 2 cm up from the low edge
                    var padAt = holder.TransformPoint(front + up * (0.02f - CodeSafesBuilder.KeyPlateBottom * HatchPadScale) + normal * 0.001f);
                    var pad = CodeSafesBuilder.BuildKeypad(padAt, holder.rotation * Quaternion.Euler(slope * Mathf.Rad2Deg - 90f, 0f, 0f), null);
                    pad.transform.SetParent(holder, true);
                    pad.transform.localScale = Vector3.one * HatchPadScale;
                    pad.gameObject.SetActive(false);
                    var lk = holder.gameObject.AddComponent<Stealth.Items.HatchLock>();
                    lk.Part = part;
                    lk.Pad = pad;
                    lk.Lamp = Parts(model, "Eye").FirstOrDefault();
                }
                var top = new GameObject("LadderTop");
                top.transform.SetParent(go.transform, false);
                top.AddComponent<ShaftLadder>().Top = true;
                return go;
            });
            var ladder = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/SealedLadder.prefab", () =>
            {
                var go = new GameObject("SealedLadder");
                float height = LevelMetrics.FloorHeight;
                foreach (float x in new[] { -0.22f, 0.22f })
                    ChamferBox(go.transform, "Rail", new Vector3(x, height / 2f, 0f), new Vector3(0.04f, height, 0.05f), M("Metal"), 0.008f);
                for (float y = 0.3f; y < height - 0.1f; y += 0.3f)
                    ChamferBox(go.transform, "Rung", new Vector3(0f, y, 0f), new Vector3(0.44f, 0.028f, 0.028f), M("Metal"), 0.006f);
                return go;
            });
            var boards = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/Boards.prefab", () =>
            {
                var go = new GameObject("Boards");
                // three rough planks across the doorway on its +Z face, the middle one askew; a fourth nailed on slant
                var wood = M("Wood");
                (float y, float tilt, float len)[] planks = { (0.55f, 4f, 1.15f), (1.2f, -7f, 1.2f), (1.85f, 3f, 1.12f), (1.05f, 38f, 1.35f) };
                for (int i = 0; i < planks.Length; i++)
                {
                    var p = ChamferBox(go.transform, $"Plank{i}", Vector3.zero, new Vector3(planks[i].len, 0.14f, 0.025f), wood, 0.006f);
                    p.transform.localPosition = new Vector3(0f, planks[i].y, LevelMetrics.WallThickness / 2f + 0.07f + i * 0.004f);
                    p.transform.localRotation = Quaternion.Euler(0f, 0f, planks[i].tilt);
                }
                var block = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                block.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                block.center = new Vector3(0f, 1f, 0f);
                block.size = new Vector3(1.0f, 2f, 0.4f);
                block.carving = true;
                return go;
            });
            var hanger = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/ClothesHanger.prefab", () =>
            {
                var go = new GameObject("ClothesHanger");
                var metal = M("Metal");
                ChamferBox(go.transform, "Hook", new Vector3(0f, 1.78f, 0.02f), new Vector3(0.03f, 0.08f, 0.04f), metal, 0.006f);
                ChamferBox(go.transform, "Hanger", new Vector3(0f, 1.66f, 0.06f), new Vector3(0.42f, 0.02f, 0.015f), metal, 0.005f);
                var cloth = M("Fabric");
                var topGo = new GameObject("Top");
                topGo.transform.SetParent(go.transform, false);
                var t = new[]
                {
                    ChamferBox(topGo.transform, "Body", new Vector3(0f, 1.32f, 0.07f), new Vector3(0.46f, 0.66f, 0.07f), cloth, 0.03f),
                    ChamferBox(topGo.transform, "SleeveL", new Vector3(-0.27f, 1.34f, 0.07f), new Vector3(0.13f, 0.58f, 0.06f), cloth, 0.025f),
                    ChamferBox(topGo.transform, "SleeveR", new Vector3(0.27f, 1.34f, 0.07f), new Vector3(0.13f, 0.58f, 0.06f), cloth, 0.025f),
                };
                t[1].transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
                t[2].transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
                var bottomGo = new GameObject("Bottom");
                bottomGo.transform.SetParent(go.transform, false);
                var b = new[]
                {
                    ChamferBox(bottomGo.transform, "Waist", new Vector3(0f, 1.6f, 0.07f), new Vector3(0.4f, 0.1f, 0.06f), cloth, 0.02f),
                    ChamferBox(bottomGo.transform, "LegL", new Vector3(-0.1f, 1.15f, 0.07f), new Vector3(0.19f, 0.82f, 0.05f), cloth, 0.02f),
                    ChamferBox(bottomGo.transform, "LegR", new Vector3(0.1f, 1.15f, 0.07f), new Vector3(0.19f, 0.82f, 0.05f), cloth, 0.02f),
                };
                var h = go.AddComponent<ClothesHanger>();
                h.Top = topGo;
                h.Bottom = bottomGo;
                var all = new System.Collections.Generic.List<Renderer>();
                foreach (var x in t) all.Add(x.GetComponent<Renderer>());
                foreach (var x in b) all.Add(x.GetComponent<Renderer>());
                h.Cloth = all.ToArray();
                go.AddComponent<KeepUnmerged>();
                return go;
            });
            Link(art, ref art.SealedHatch, hatch);
            Link(art, ref art.SealedLadder, ladder);
            Link(art, ref art.Boards, boards);
            Link(art, ref art.ClothesHanger, hanger);
            BuildTheoristFlat(art);
        }

        /// <summary>
        /// The apartment block's conspiracy theorist's flat (TheoristFlat): his papers (one prefab per kind, each its own
        /// texture from Tools/Art/generate_theorist_papers.py, a red pin at its top), the red thread between pins and the
        /// manila folder stamped secret (its stamp a world text in the language: prop.secret). Decor without colliders.
        /// </summary>
        static void BuildTheoristFlat(LevelArt art)
        {
            const string dir = "Assets/_Game/Art/Textures/Theorist";
            Material Printed(string name, string texture)
            {
                var m = Mat("Props", name, Color.white, smoothness: 0.05f);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{texture}.png");
                if (m.GetTexture("_BaseMap") != tex) { m.SetTexture("_BaseMap", tex); EditorUtility.SetDirty(m); }
                return m;
            }
            var pin = Mat("Props", "TheoristPin", new Color(0.75f, 0.1f, 0.08f), smoothness: 0.5f);
            var papers = new GameObject[Stealth.Level.TheoristFlat.PaperKinds];
            for (int i = 0; i < papers.Length; i++)
            {
                int k = i;
                papers[i] = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/TheoristPaper{k}.prefab", () =>
                {
                    var go = new GameObject($"TheoristPaper{k}");
                    var size = Stealth.Level.TheoristFlat.PaperSizes[k];
                    // the cube's −Z face shows the picture upright: that face looks into the room
                    Cube(go.transform, "Paper", Vector3.zero, new Vector3(size.x, size.y, 0.0006f), Printed($"TheoristPaper{k}", $"paper_{k}"), collider: false);
                    Cube(go.transform, "Pin", new Vector3(0f, size.y / 2f - 0.02f, -0.004f), new Vector3(0.011f, 0.011f, 0.008f), pin, collider: false);
                    return go;
                });
            }
            LinkAll(art, ref art.TheoristPapers, papers);
            Link(art, ref art.TheoristThread, Prefab($"{LevelPrefabBuilder.LevelPrefabs}/TheoristThread.prefab", () =>
            {
                var go = new GameObject("TheoristThread");
                Cube(go.transform, "Thread", new Vector3(0f, 0f, 0.5f), new Vector3(0.0022f, 0.0022f, 1f), Mat("Props", "TheoristThread", new Color(0.8f, 0.08f, 0.06f), smoothness: 0.2f), collider: false);
                return go;
            }));
            Link(art, ref art.SecretFolder, Prefab($"{LevelPrefabBuilder.LevelPrefabs}/SecretFolder.prefab", () =>
            {
                var go = new GameObject("SecretFolder");
                var size = Stealth.Level.TheoristFlat.FolderSize;
                const float thick = 0.01f;
                Cube(go.transform, "Folder", new Vector3(0f, thick / 2f, 0f), new Vector3(size.x, thick, size.y), Printed("SecretFolder", "folder"), collider: false);
                var face = new GameObject("Stamp", typeof(RectTransform));
                face.transform.SetParent(go.transform, false);
                face.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var rt = (RectTransform)face.transform;
                rt.sizeDelta = new Vector2(size.x * 1000f, 60f);
                rt.localScale = Vector3.one * 0.001f;
                rt.localPosition = new Vector3(0f, thick + 0.0005f, 0.05f);
                rt.localRotation = Quaternion.Euler(90f, 0f, -8f); // lying face up, stamped a little askew
                var text = PaperBuilder.Ink(UIBuilder.R(rt, "Text", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(size.x * 1000f, 60f)), UIBuilder.L("prop.secret"), 34, TextAnchor.MiddleCenter, PaperBuilder.Face.Sans, Stealth.UI.UiPalette.Stamp);
                text.fontStyle = FontStyle.Bold;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.raycastTarget = false;
                SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
                return go;
            }));
        }

        internal static void BuildFittings(LevelArt art, Material[] util, Material led)
        {
            // a light switch beside a doorway (LightSwitch): a plate on the wall, a rocker that tilts, a small green lamp in it
            // that glows while the room is dark; +Z out of the wall, the pivot in the plate's middle on the wall's face
            var lightSwitch = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/LightSwitch.prefab", () =>
            {
                var go = new GameObject("LightSwitch");
                // (Tools/Blender/fittings.py: the plate, the frame round the rocker, its screws; the rocker and its lens tilt)
                var model = Model("light_switch");
                model.transform.SetParent(go.transform, false);
                var rocker = new GameObject("Rocker").transform;
                rocker.SetParent(go.transform, false);
                rocker.localPosition = new Vector3(0f, 0f, 0.012f);
                MeshRenderer glow = null;
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.sharedMaterial = r.name.StartsWith("Eye") ? led : r.name.StartsWith("Accent") ? M("Metal") : util[(int)UtilitySlot.Plate];
                    if (r.name.StartsWith("Eye")) glow = r;
                    if (r.name.StartsWith("Eye") || r.name.StartsWith("BodyKey")) r.transform.SetParent(rocker, true);
                }
                var s = go.AddComponent<LightSwitch>();
                s.Rocker = rocker;
                s.Led = glow;
                return go;
            });
            Link(art, ref art.LightSwitch, lightSwitch);
            // the way out of the storage room (ExitButton): a steel box on the wall with a big lit push button; +Z out of the
            // wall, the pivot in the box's middle on the wall's face
            var exitButton = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/ExitButton.prefab", () =>
            {
                var go = new GameObject("ExitButton");
                ChamferBox(go.transform, "Box", new Vector3(0f, 0f, 0.02f), new Vector3(0.11f, 0.15f, 0.04f), util[(int)UtilitySlot.Panel], 0.004f);
                ChamferBox(go.transform, "Collar", new Vector3(0f, 0.01f, 0.043f), new Vector3(0.072f, 0.072f, 0.008f), util[(int)UtilitySlot.Dark], 0.003f);
                var cap = new GameObject("Cap").transform;
                cap.SetParent(go.transform, false);
                cap.localPosition = new Vector3(0f, 0.01f, 0.047f);
                ChamferBox(cap, "Button", new Vector3(0f, 0f, 0.006f), new Vector3(0.056f, 0.056f, 0.014f), util[(int)UtilitySlot.Plate], 0.004f);
                var glow = Cube(cap, "Lamp", new Vector3(0f, 0f, 0.0135f), new Vector3(0.036f, 0.036f, 0.002f), led, collider: false);
                var b = go.AddComponent<ExitButton>();
                b.Cap = cap;
                b.Lamp = glow.GetComponent<MeshRenderer>();
                return go;
            });
            Link(art, ref art.ExitButton, exitButton);
            // a code safe's note (CodeNote): a sticky note with the code written on it, lying on a desk, a table or a shelf
            Link(art, ref art.CodeNote, Prefab($"{LevelPrefabBuilder.LevelPrefabs}/CodeNote.prefab", CodeSafesBuilder.BuildCodeNote));
            // a grate in a room's ceiling (VentGrate, the way into the crawl ducts): a frame in the ceiling board and a grille
            // on a hinge along one edge that swings down while a player is near; the pivot in the frame's middle on the ceiling
            var ventGrate = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/VentGrate.prefab", () =>
            {
                var go = new GameObject("VentGrate");
                float size = VentPlan.Res, t = LevelMetrics.CeilingBoard;
                // the frame in the ceiling board and the louvred grate on its hinge (Tools/Blender/vent.py vent_grate_*)
                var frameModel = Model("vent_grate_frame");
                frameModel.transform.SetParent(go.transform, false);
                foreach (var r in frameModel.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = util[(int)UtilitySlot.Panel];
                var lid = new GameObject("Lid").transform;
                lid.SetParent(go.transform, false);
                lid.localPosition = new Vector3(0f, 0.01f, -size / 2f + 0.06f);
                var lidModel = Model("vent_grate_lid");
                lidModel.transform.SetParent(lid, false);
                foreach (var r in lidModel.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterial = util[(int)UtilitySlot.Dark];
                var floor = go.AddComponent<BoxCollider>(); // walked on in the duct; from below the grate is climbed with E
                floor.center = new Vector3(0f, t / 2f, 0f);
                floor.size = new Vector3(size - 0.04f, t, size - 0.04f);
                go.AddComponent<KeepUnmerged>(); // the grille swings open
                var g = go.AddComponent<VentGrate>();
                g.Lid = lid;
                return go;
            });
            Link(art, ref art.VentGrate, ventGrate);
            Link(art, ref art.DuctRiser, Prefab($"{LevelPrefabBuilder.LevelPrefabs}/DuctRiser.prefab", BuildDuctRiser));
            // the lid over the shaft to the basement (ShaftHatch): a steel frame in the floor, a ribbed lid on a hinge at −Z
            // with a yellow rim, and the ladder's top under it (ShaftLadder); the pivot on the floor in the shaft's middle
            var shaftHatch = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/ShaftHatch.prefab", () =>
            {
                var go = new GameObject("ShaftHatch");
                // the frame lies on the floor right round the hole (its inner edge at the hole's: 3 × 3 plan cells), the lid
                // rests on its inner lip; the hinge along the frame's −Z bar (models: Tools/Blender/hatches.py)
                float half = Basement.ShaftHalf, lip = 0.03f;
                HatchModel("hatch_frame_shaft", go.transform, util);
                var lid = new GameObject("Lid").transform;
                lid.SetParent(go.transform, false);
                lid.localPosition = new Vector3(0f, 0.024f, -half - lip);
                float side = 2 * half + 2 * lip;
                HatchModel("hatch_lid_shaft", lid, util);
                var plateCollider = lid.gameObject.AddComponent<BoxCollider>();
                plateCollider.center = new Vector3(0f, 0.0175f, side / 2f);
                plateCollider.size = new Vector3(side, 0.035f, side);
                go.AddComponent<KeepUnmerged>(); // the lid moves: never baked into the furniture's merged mesh (it would stay shut there)
                var h = go.AddComponent<ShaftHatch>();
                h.Lid = lid;
                h.LidCollider = plateCollider;
                var top = new GameObject("LadderTop");
                top.transform.SetParent(go.transform, false);
                top.AddComponent<ShaftLadder>().Top = true;
                return go;
            });
            var shaftLadder = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/ShaftLadder.prefab", () =>
            {
                var go = new GameObject("ShaftLadder");
                go.AddComponent<ShaftLadder>();
                return go;
            });
            // the storage robot's way up the shaft: a navmesh link (the builder sets its ends; the lid opens and shuts it), in
            // the Ladder area no other robot walks (RobotController's area mask)
            var shaftLink = Prefab($"{LevelPrefabBuilder.LevelPrefabs}/ShaftLink.prefab", () =>
            {
                var go = new GameObject("ShaftLink");
                var link = go.AddComponent<Unity.AI.Navigation.NavMeshLink>();
                link.width = 0.8f;
                link.bidirectional = true;
                link.autoUpdate = false;
                link.costModifier = 4;
                link.area = Stealth.Level.LevelMetrics.LadderArea;
                return go;
            });
            BuildSealedRoom(art, util);
            Link(art, ref art.ShaftHatch, shaftHatch);
            Link(art, ref art.ShaftLadder, shaftLadder);
            Link(art, ref art.ShaftLink, shaftLink);
        }

        /// <summary>
        /// A sloped duct from one storey's crawl void up to the next one's (<see cref="PlanRiser"/>): a floor and a ceiling
        /// <see cref="LevelMetrics.VoidHeight"/> apart (straight up) over <see cref="PlanRiser.Run"/> duct cells, a side wall
        /// either side; the pivot at the foot of the slope in the middle of the lower void's floor, +Z up the slope.
        /// </summary>
        static GameObject BuildDuctRiser()
        {
            var go = new GameObject("DuctRiser");
            float run = PlanRiser.Run * VentPlan.Res, rise = LevelMetrics.FloorHeight, width = VentPlan.Res, t = 0.1f;
            float slope = Mathf.Sqrt(run * run + rise * rise), angle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
            var tilt = Quaternion.Euler(-angle, 0f, 0f);
            var normal = tilt * Vector3.up; // (out of the floor, into the duct)
            var mid = new Vector3(0f, rise / 2f, run / 2f);
            float headroom = LevelMetrics.VoidHeight * Mathf.Cos(angle * Mathf.Deg2Rad); // the floor to the ceiling, square to them
            var floor = LevelPrefabBuilder.Muffles(Cube(go.transform, "Floor", mid - normal * (t / 2f), new Vector3(width + 2f * t, t, slope), M("Floor")), SoundMaterial.Slab);
            floor.transform.localRotation = tilt;
            var ceiling = Cube(go.transform, "Ceiling", mid + Vector3.up * LevelMetrics.VoidHeight + normal * (t / 2f), new Vector3(width + 2f * t, t, slope), M("Floor"));
            ceiling.transform.localRotation = tilt;
            foreach (float side in new[] { -1f, 1f })
            {
                var wall = Cube(go.transform, side < 0f ? "WallLeft" : "WallRight", mid + Vector3.right * side * (width + t) / 2f + normal * (headroom / 2f), new Vector3(t, headroom + 2f * t, slope), M("Floor"));
                wall.transform.localRotation = tilt;
            }
            return go;
        }
    }
}
