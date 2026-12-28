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
using static Stealth.EditorTools.LevelLightBuilder;
using static Stealth.EditorTools.PropSpotsBuilder;
using static Stealth.EditorTools.LevelPrefabBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's doors (see <see cref="LevelPrefabBuilder"/>): the sliding door with its locks and key panels, the hinged door of every kind (the clinic's own model and material), the lift's doors, the blocker in a doorway.
    /// </summary>
    public static class DoorBuilder
    {
        /// <summary>
        /// Sliding door: two panels, each with its collider (<see cref="DoorLeaf"/>). Ignored by the navmesh:
        /// robots plan through doorways and the door opens when they arrive.
        /// </summary>
        internal static GameObject BuildAutoDoor() => BuildAutoDoor("AutoDoor", LevelMetrics.DoorWidth, "DoorFrameAlu", accent: "DoorSeal");

        /// <summary>
        /// A sliding door <paramref name="width"/> wide (nominal; the leaves stretched to it) in <paramref name="paint"/>.
        /// <paramref name="leafModel"/>: the leaf (and <c>_b</c>, its twin); <paramref name="accent"/>: its Accent part's paint.
        /// <paramref name="sign"/>: instead of the small lock lamps, a big lit sign over the door on both sides and a lit band
        /// across each leaf on both faces — red while locked, green while open, readable across the room (the storage room).
        /// </summary>
        internal static GameObject BuildAutoDoor(string name, float width, string paint, string leafModel = "door_leaf", string accent = null, bool sign = false)
        {
            bool glass = name == "AutoDoor"; // (the vehicle door keeps the leaf's panes in its steel)
            var root = new GameObject(name);
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            float h = LevelMetrics.DoorHeight - 0.02f, w = width;
            float stretch = width / LevelMetrics.DoorWidth;
            var door = root.AddComponent<AutoDoor>();
            LockLooks(door);
            door.Width = w;
            // the two leaves: a model of their own (Tools/Blender/door_leaf.py), so a style can give them its own form
            // (the derelict riveted steel leaf); B is A turned round, its pull and seal on the meeting edge too
            Transform Leaf(string name, string file, float x, float turn)
            {
                var leaf = Model(file);
                leaf.name = name;
                leaf.transform.SetParent(root.transform, false);
                leaf.transform.localPosition = new Vector3(x, 0f, 0f);
                leaf.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
                leaf.transform.localScale = new Vector3(stretch, 1f, 1f);
                Paint(leaf, paint, accent ?? paint, paint);
                foreach (var r in leaf.GetComponentsInChildren<Renderer>())
                    if (glass && r.gameObject.name.StartsWith("Glass")) r.sharedMaterial = M("DoorGlass"); // the sliding glass door's satin panes
                    else if (r.gameObject.name.StartsWith("BodyDark")) r.sharedMaterial = M("DoorShadow"); // the storage door's chevrons
                BlocksLight(leaf);
                return leaf.transform;
            }
            door.PanelA = Leaf("PanelA", leafModel, -w / 4f, 0f);
            door.PanelB = Leaf("PanelB", leafModel + "_b", w / 4f, 180f); // its texture shifted: the halves do not mirror
            door.Leaf = LeafCollider(door.PanelA, new Vector3(0f, h / 2f, 0f), new Vector3(w / 2f, h, 0.06f));
            door.LeafB = LeafCollider(door.PanelB, new Vector3(0f, h / 2f, 0f), new Vector3(w / 2f, h, 0.06f));
            // Lock lamps above the door on both sides: red while locked, green once hacked (hidden on doors without a lock).
            if (!sign)
                door.LockLamps = OverDoorLamps(root, h);
            else
            {
                var lamps = new List<Renderer>();
                var pictures = new List<Renderer>();
                float face = LevelMetrics.WallThickness / 2f;
                var over = DoorPlacer.StorageSign; // between the door's trim and the ceiling
                foreach (float side in new[] { 1f, -1f })
                {
                    // the sign: a steel housing on the wall over the door, its whole face lit
                    ChamferBox(root.transform, side > 0 ? "SignHousingA" : "SignHousingB", new Vector3(0f, over.Center.y, side * (face + 0.035f)), new Vector3(2f * over.HalfWidth, 2f * over.HalfHeight, 0.07f), M("ShopSteel"));
                    foreach (float end in new[] { -1f, 1f })
                        lamps.Add(Cube(root.transform, $"SignLamp{(side > 0 ? "A" : "B")}{(end < 0f ? "L" : "R")}", new Vector3(end * 0.395f, over.Center.y, side * (face + 0.072f)), new Vector3(0.2f, 0.17f, 0.012f), M("LockLamp"), false).GetComponent<Renderer>());
                    // between the lamps: the picture its terminal shows (the shut doorway and padlock, or the open one)
                    var picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    picture.name = side > 0 ? "SignPictureA" : "SignPictureB";
                    Object.DestroyImmediate(picture.GetComponent<Collider>());
                    picture.transform.SetParent(root.transform, false);
                    picture.transform.localPosition = new Vector3(0f, over.Center.y, side * (face + 0.0745f));
                    picture.transform.localRotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
                    picture.transform.localScale = new Vector3(0.368f, 0.23f, 1f);
                    var pr = picture.GetComponent<MeshRenderer>();
                    pr.sharedMaterial = TerminalScreenMaterial();
                    pr.shadowCastingMode = ShadowCastingMode.Off;
                    pictures.Add(pr);
                    // a band across each leaf, on the leaf (it slides with it), in front of its frame
                    foreach (var panel in new[] { door.PanelA, door.PanelB })
                        lamps.Add(Cube(panel, $"Band{(side > 0 ? "A" : "B")}", new Vector3(0f, 1.9f, side * 0.04f), new Vector3(0.62f, 0.07f, 0.01f), M("LockLamp"), false).GetComponent<Renderer>());
                }
                door.LockLamps = lamps.ToArray();
                door.Pictures = pictures.ToArray();
                door.LockedPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_doors.png");
                door.OpenPicture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/screen_doors_open.png");
            }
            foreach (var lamp in door.LockLamps) lamp.shadowCastingMode = ShadowCastingMode.Off;
            // a locked (hackable) door: a hasp across the seam with a padlock hanging from it, on both faces
            door.Padlocks = new[] { 1f, -1f }.Select(side =>
            {
                var holder = Child(root.transform, side > 0 ? "PadlockA" : "PadlockB", new Vector3(0f, 1.2f, side * 0.032f)).transform;
                holder.localRotation = Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
                ChamferBox(holder, "Hasp", new Vector3(0f, 0f, 0.008f), new Vector3(0.2f, 0.05f, 0.016f), M("Metal"), 0.004f);
                var lockModel = Model("padlock");
                lockModel.transform.SetParent(holder, false);
                lockModel.transform.localPosition = new Vector3(0f, 0.01f, 0.035f);
                Paint(lockModel, "Gold", "Metal", "Metal");
                NoShadows(lockModel);
                holder.gameObject.SetActive(false);
                return holder;
            }).ToArray();
            // a key door: the lock panels beside the frame on both sides (shown only on doors of LevelLayout.KeyDoors)
            var keyLock = root.AddComponent<KeyLock>();
            keyLock.Door = door;
            // (on leaf A by the meeting edge, on both faces of the 6 cm leaf: it slides away with it)
            keyLock.Panels = KeyLockPanels(door.PanelA, root.transform.TransformPoint(new Vector3(-0.17f, KeyLockY, 0.035f)),
                root.transform.TransformPoint(new Vector3(-0.17f, KeyLockY, -0.035f)));
            if (sign) { door.LockUnits = new GameObject[0]; door.UnitLamps = new Renderer[0]; }
            else LockUnits(door, door.PanelA, root.transform.TransformPoint(new Vector3(-0.165f, KeyLockY, 0.03f)), root.transform.TransformPoint(new Vector3(-0.165f, KeyLockY, -0.03f)));
            var handle = root.AddComponent<DoorHandle>();
            handle.Door = door;
            handle.Bars = SlidingPalms(door, leafModel == "storage_leaf" ? 0.035f : 0.03f);
            Muffles(root, SoundMaterial.Door); // (only while shut: an open leaf is not in LevelMetrics.SolidMask)
            return root;
        }

        /// <summary>
        /// Where a palm leads a sliding door's panels aside: on the rail across each at hand height, towards the meeting edge,
        /// on both faces, <paramref name="face"/> metres off the panel's middle. (The second panel is the first turned round: its
        /// own back is the door's front.)
        /// </summary>
        static DoorBar[] SlidingPalms(AutoDoor door, float face)
        {
            var bars = new List<DoorBar>();
            foreach (var panel in new[] { door.PanelA, door.PanelB })
                foreach (float side in new[] { 1f, -1f })
                {
                    float way = panel == door.PanelB ? -side : side;
                    bars.Add(new DoorBar { On = PalmSpot(panel, side > 0f ? "PushA" : "PushB", new Vector3(0.12f, 0.99f, way * face), way) });
                }
            return bars.ToArray();
        }

        /// <summary>An empty spot on a leaf for a palm at <paramref name="palm"/> of it, on its face towards <paramref name="way"/>·Z (<see cref="DoorHandle.PalmOff"/>).</summary>
        internal static Transform PalmSpot(Transform leaf, string name, Vector3 palm, float way)
        {
            var at = Child(leaf, name, palm - DoorHandle.PalmOff(palm)).transform;
            at.localScale = new Vector3(1f, 1f, way);
            return at;
        }

        /// <summary>
        /// The robots' electronic lock (Tools/Blender/lock_unit.py) on both faces of a leaf: at the world points
        /// <paramref name="front"/> (+Z face) and <paramref name="back"/>, its bolt towards the leaf's free edge on +X. Shown on
        /// doors with such a lock (<see cref="AutoDoor.LockUnits"/>); it moves with the leaf.
        /// </summary>
        internal static void LockUnits(AutoDoor door, Transform leaf, Vector3 front, Vector3 back)
        {
            var lamps = new List<Renderer>();
            door.LockUnits = new[] { 1f, -1f }.Select(side =>
            {
                var unit = Model("lock_unit");
                unit.name = side > 0 ? "LockUnitA" : "LockUnitB";
                unit.transform.SetParent(leaf, false);
                unit.transform.position = side > 0 ? front : back;
                unit.transform.rotation = leaf.root.rotation * Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
                var ls = leaf.lossyScale;
                // the model's bolt is on its −X: on the +Z face mirrored, on the other turned round
                unit.transform.localScale = new Vector3((side > 0 ? -1f : 1f) / Mathf.Abs(ls.x), 1f / Mathf.Abs(ls.y), 1f / Mathf.Abs(ls.z));
                Paint(unit, "Metal", "PropAccent", "LockLamp");
                foreach (var r in unit.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (r.gameObject.name.StartsWith("Eye")) lamps.Add(r);
                }
                unit.SetActive(false);
                return unit;
            }).ToArray();
            door.UnitLamps = lamps.ToArray();
        }

        /// <summary>The height of a key lock's panel on a leaf: over the handle, at the hand.</summary>
        internal const float KeyLockY = 1.32f;

        /// <summary>
        /// A key door's lock panels (shown only on doors of LevelLayout.KeyDoors): on the door's leaf itself, one on each
        /// face (world points <paramref name="front"/> on its +Z face, <paramref name="back"/> on its −Z face), so they move
        /// with the leaf. They used to stand on the wall beside the frame.
        /// </summary>
        internal static GameObject[] KeyLockPanels(Transform leaf, Vector3 front, Vector3 back)
        {
            return new[] { 1f, -1f }.Select(side =>
            {
                var panel = Model("key_lock");
                panel.name = side > 0 ? "KeyLockA" : "KeyLockB";
                panel.transform.SetParent(leaf, false);
                panel.transform.position = side > 0 ? front : back;
                // facing out of its face (the model faces its +Z; the hinge of a +X leaf is mirrored: keep it the world's way)
                panel.transform.rotation = leaf.root.rotation * Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
                var ls = leaf.lossyScale;
                panel.transform.localScale = new Vector3(0.8f / Mathf.Abs(ls.x), 0.8f / Mathf.Abs(ls.y), 0.8f / Mathf.Abs(ls.z));
                Paint(panel, "Metal", "Metal", "LockLamp");
                foreach (var r in panel.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return panel;
            }).ToArray();
        }

        /// <summary>
        /// A hinged door of <paramref name="kind"/> (<see cref="DoorRules"/>) for a doorway <paramref name="nominal"/> wide. Its
        /// leaves open to its +Z (the level builder turns it to the side it opens to): the main leaf hinged on the −X jamb, the
        /// second on the +X jamb — a narrow one that opens only for robots (a door-and-a-half) or its twin (double doors;
        /// both ways: hinged in the wall's middle). The leaves (<paramref name="leaf"/>, <paramref name="second"/>: models of
        /// Tools/Blender/doors.py, 0.8 x 2.24 m, stretched to their span) hang under hinge pivots; the hinge pivot of a leaf
        /// on the +X jamb is mirrored (scale −1 on X), and <see cref="AutoDoor.HingeRight"/> mirrors both to hang them the
        /// other way. A frame lines the opening, flush with both faces (the style's trims cover them); a street door also has
        /// casings and a sill. Handles at the free edges (a lever on both faces; a pull on steel), barrel hinges, a closer and
        /// an intercom on the street door, push plates on swing doors; the lock lamps, padlocks and key panels of every door.
        /// </summary>
        /// <summary>The hospital's door made as one game asset (Tools/Blender/clinic_door.py): its pieces and its baked pictures.</summary>
        internal const string ClinicDoorModel = "clinic_door";

        internal const string BakedTextures = Root + "/Art/Textures/Baked";

        /// <summary>
        /// The one material of the baked hospital door: the colour, the metal and smoothness and the grain of all its
        /// materials (laminate, lipping, steel, powder coat, rubber, glass) baked over its unwrap, the wear of the hospital's
        /// laminate over it (the "Clean" set's numbers: the hospital's), its tiles turned from metres into the unwrap's units.
        /// </summary>
        internal static Material ClinicDoorMaterial()
        {
            foreach (var (file, type, srgb) in new[] { ("albedo", TextureImporterType.Default, true), ("mask", TextureImporterType.Default, false), ("normal", TextureImporterType.NormalMap, false) })
            {
                if (AssetImporter.GetAtPath($"{BakedTextures}/{ClinicDoorModel}_{file}.png") is not TextureImporter imp) continue;
                if (imp.textureType == type && imp.sRGBTexture == srgb && imp.wrapMode == TextureWrapMode.Clamp && imp.mipmapEnabled
                    && imp.filterMode == FilterMode.Trilinear && imp.anisoLevel == 4 && imp.maxTextureSize == 2048) continue;
                imp.textureType = type;
                imp.sRGBTexture = srgb;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.mipmapEnabled = true;
                imp.filterMode = FilterMode.Trilinear;
                imp.anisoLevel = 4;
                imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            var m = FamiliesBuilder.LitAsset($"{MaterialsDir}/Props/ClinicDoorBaked.mat");
            SurfacesBuilder.SetSurface(m, "laminate", new Color(0.72f, 0.82f, 0.86f), 1f, 0f, furniture: true); // (the wear: as the hospital's laminate doors — its "Clean" set)
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BaseMap", FamiliesBuilder.Tex($"{BakedTextures}/{ClinicDoorModel}_albedo.png"));
            var mask = FamiliesBuilder.Tex($"{BakedTextures}/{ClinicDoorModel}_mask.png");
            m.SetTexture("_MetallicGlossMap", mask);
            m.SetTexture("_OcclusionMap", mask);
            m.SetTexture("_BumpMap", FamiliesBuilder.Tex($"{BakedTextures}/{ClinicDoorModel}_normal.png"));
            foreach (var map in new[] { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_OcclusionMap" }) m.SetTextureScale(map, Vector2.one);
            m.SetTexture("_ParallaxMap", null);
            m.DisableKeyword("_PARALLAXMAP");
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 1f); // (the steel reflects; the laminate's mask keeps it dull)
            m.DisableKeyword(MaterialGloss.NoMirrorKeyword); // (OnlyGlossMirrors leaves it: OwnMirror)
            // the shader reads the wear in metres as the first set over the base map's tiling: here a unit of the unwrap
            // is metresPerUnit metres of the door
            float area3 = 0f, areaUv = 0f;
            var uvs = new List<Vector2>();
            foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(ModelPath(ClinicDoorModel)).OfType<Mesh>())
            {
                var v = mesh.vertices;
                var tri = mesh.triangles;
                mesh.GetUVs(0, uvs);
                if (uvs.Count != v.Length) continue;
                for (int i = 0; i < tri.Length; i += 3)
                {
                    area3 += Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).magnitude / 2f;
                    var a = uvs[tri[i + 1]] - uvs[tri[i]];
                    var b = uvs[tri[i + 2]] - uvs[tri[i]];
                    areaUv += Mathf.Abs(a.x * b.y - a.y * b.x) / 2f;
                }
            }
            float metresPerUnit = areaUv > 0f ? Mathf.Sqrt(area3 / areaUv) : 1f;
            m.SetFloat("_WearTile", m.GetFloat("_WearTile") / metresPerUnit);
            m.SetFloat("_ReliefTile", m.GetFloat("_ReliefTile") / metresPerUnit);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>How thick a lever and a pull bar are from their middle line, metres (doors.py door_lever, door_pull).</summary>
        const float LeverRadius = 0.0095f, PullRadius = 0.014f;

        internal static GameObject BuildHingedDoor(string name, DoorKind kind, float nominal, string leaf, string second, string paint, string accent, string frame,
            bool exterior = false)
        {
            var root = new GameObject(name);
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            float clear = LevelMetrics.ClearWidth(nominal), height = LevelMetrics.DoorHeight, wall = LevelMetrics.WallThickness, lining = DoorRules.Lining;
            float t = DoorRules.Thickness(kind);
            bool both = DoorRules.BothWays(kind), twin = DoorRules.Double(kind);
            var (mainW, secondW) = DoorRules.Leaves(kind, clear);
            var door = root.AddComponent<AutoDoor>();
            LockLooks(door);
            door.Width = clear;
            door.SecondForRobots = !twin;
            door.BothWays = both;
            door.SwingAngle = -90f; // the −X leaf's free edge out to +Z
            door.SwingTime = kind is DoorKind.Entrance or DoorKind.Entry ? 0.7f : 0.5f;
            door.Sound = kind is DoorKind.Steel or DoorKind.Entrance or DoorKind.Entry ? DoorSound.Heavy : DoorSound.Swing;

            // the hospital's door, three ways (2026-12-02, the user: "a door of fifteen parts is a wrong asset"; CLINIC_DOOR picks
            // one for the A/B bench): "baked" (the default) — one model made as a game asset (Tools/Blender/clinic_door.py): the
            // frame and each leaf one mesh at their real size, hardware and all, one material baked over one unwrap, the
            // glass apart (it casts no shadow); "merged" — the parts below merged into one mesh per piece at build time;
            // "original" — the parts as they are
            string clinicWay = kind == DoorKind.Clinic ? System.Environment.GetEnvironmentVariable("CLINIC_DOOR") ?? "baked" : "";
            bool baked = clinicWay == "baked";
            var bakedModel = baked ? Model(ClinicDoorModel) : null;
            var bakedMaterial = baked ? ClinicDoorMaterial() : null; // (made anew each build: the pictures may be new)
            void Adopt(Transform part, Transform parent, string name = null)
            {
                part.SetParent(parent, false);
                part.localPosition = Vector3.zero;
                part.localRotation = Quaternion.identity;
                part.localScale = Vector3.one;
                if (name != null) part.name = name;
                // (the glass keeps the glass of the door it was: a renderer of its own anyway, the style dresses it as before)
                part.GetComponent<MeshRenderer>().sharedMaterial = part.name.StartsWith("Eye") ? M("StairGlass") : bakedMaterial;
            }

            // the frame: jambs and head lining the opening, flush with the faces (+5 mm)
            var fm = M(frame);
            float depth = wall + 0.01f;
            if (baked) Adopt(bakedModel.transform.Find("Frame"), root.transform);
            else
            {
                foreach (float side in new[] { -1f, 1f })
                    ChamferBox(root.transform, "Jamb", new Vector3(side * (clear / 2f - lining / 2f), height / 2f, 0f), new Vector3(lining, height, depth), fm);
                ChamferBox(root.transform, "Head", new Vector3(0f, height - lining / 2f, 0f), new Vector3(clear, lining, depth), fm);
            }
            if (exterior)
            {
                const float casing = 0.12f, casingDepth = 0.03f;
                foreach (float side in new[] { -1f, 1f })
                    foreach (float face in new[] { -1f, 1f })
                        ChamferBox(root.transform, "Casing", new Vector3(side * (clear / 2f - lining + casing / 2f), (height + casing - lining) / 2f, face * (wall / 2f + casingDepth / 2f)),
                            new Vector3(casing, height + casing - lining, casingDepth), fm);
                foreach (float face in new[] { -1f, 1f })
                    ChamferBox(root.transform, "CasingHead", new Vector3(0f, height - lining + casing / 2f, face * (wall / 2f + casingDepth / 2f)),
                        new Vector3(clear + 2f * (casing - lining), casing, casingDepth), fm);
                ChamferBox(root.transform, "Sill", new Vector3(0f, 0.01f, 0f), new Vector3(clear, 0.02f, depth), M("Metal"));
            }
            BlocksLight(root); // (the jambs and head fill the wall's end between it and the leaf)
            // the hospital's door is built of few parts (2026-12-02, the user: "a door of fifteen parts is a wrong asset"):
            // the frame one mesh, each leaf one mesh of laminate and steel with its handles and hinges, its glass apart
            bool merge = clinicWay == "merged";
            if (merge)
                MergeBuilder.MergeInto(root.transform, root.transform, root.transform.Cast<Transform>().Where(c => c.name is "Jamb" or "Head")
                    .Select(c => c.GetComponent<MeshRenderer>()).ToList(), "Frame", $"{name}_Frame", ShadowCastingMode.TwoSided);

            // the leaves under their hinge pivots: the pivot on the leaf's opening face (both ways: in the wall's middle),
            // the leaf from the jamb towards the middle; a pivot on the +X jamb is mirrored, so one layout serves both
            float edge = clear / 2f - lining, gap = 0.003f;
            float hingeZ = both ? 0f : wall / 2f - 0.012f, leafZ = both ? 0f : -t / 2f;
            float leafH = height - lining - 0.012f;
            const float ModelW = 0.8f, ModelH = 2.24f;
            var mHw = M(accent);
            var bars = new List<DoorBar>(); // what a hand takes: each leaf's front, then its back (DoorHandle.Bars)
            Transform Leaf(string hingeName, float side, float w, string model, bool hardware)
            {
                var hinge = Child(root.transform, hingeName, new Vector3(side * (edge - (both ? t / 2f : 0f)), 0f, hingeZ)).transform;
                hinge.localScale = new Vector3(side < 0f ? 1f : -1f, 1f, 1f);
                if (baked)
                {
                    // the model's leaf as it is (made at this size: nothing stretched), its levers and hinges in it
                    var leafGo = Child(hinge, "Leaf", new Vector3(gap + (w - 2f * gap) / 2f, 0.008f, leafZ));
                    string n = hingeName == "HingeMain" ? "0" : "1";
                    foreach (var part in new[] { "BodyDoor", "EyeDoor" })
                        Adopt(bakedModel.transform.Find(part + n), leafGo.transform);
                    var mesh = leafGo.GetComponentInChildren<MeshFilter>().sharedMesh;
                    // (the free edge from the middle: the hinges' knuckles stand out of the other edge)
                    if (Mathf.Abs(mesh.bounds.max.x - (w - 2f * gap) / 2f) > 0.002f || Mathf.Abs(mesh.bounds.size.y - leafH) > 0.002f)
                        Debug.LogWarning($"[Builder] {name}: the baked leaf {n} reaches {mesh.bounds.max.x:0.000} x {mesh.bounds.size.y:0.000}, the door wants {(w - 2f * gap) / 2f:0.000} x {leafH:0.000} (clinic_door.py)");
                    BlocksLight(leafGo);
                    if (hardware)
                        // (where the levers are: DoorRulesTests finds the handle by them)
                        OwnLevers(leafGo.transform.Find("BodyDoor" + n).GetComponent<MeshRenderer>(), new Vector3(w - 0.075f, 1.0f, leafZ), t / 2f,
                            new Vector3(-0.075f, -0.0025f, 0.0953f - t / 2f));
                    return hinge;
                }
                var body = Model(model);
                body.name = "Leaf";
                body.transform.SetParent(hinge, false);
                body.transform.localPosition = new Vector3(gap + (w - 2f * gap) / 2f, 0.008f, leafZ);
                // flat_leaf (apartments.py) has its lock on Blender +X, Unity −X: turned round, the lock is at the free edge
                float flip = model == "flat_leaf" ? -1f : 1f;
                body.transform.localScale = new Vector3(flip * (w - 2f * gap) / ModelW, leafH / ModelH, 1f);
                Paint(body, paint, accent, "StairGlass");
                // (a leaf's own steel frame and its studs or trim are not its padding: flat_side_leaf's bars and studs came
                // out in the leather of the door)
                foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith("BodyFrame")) r.sharedMaterial = M("Metal");
                    else if (r.name.StartsWith("BodyDark")) r.sharedMaterial = M("DoorShadow");
                    else if (r.name.StartsWith("Trim")) r.sharedMaterial = M(accent);
                BlocksLight(body);
                float free = w - 0.075f; // the handle side, from the hinges
                float faceF = leafZ + t / 2f, faceB = leafZ - t / 2f;
                Transform Piece(string file, string partName, Vector3 at, bool back, Material mat)
                {
                    var go = Model(file);
                    go.name = partName;
                    go.transform.SetParent(hinge, false);
                    go.transform.localPosition = at;
                    go.transform.localScale = new Vector3(1f, 1f, back ? -1f : 1f); // the other face: mirrored through the leaf
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        r.sharedMaterial = r.gameObject.name.StartsWith("Eye") ? M("PropScreen") : r.gameObject.name.StartsWith("Body") ? M("Metal") : mat;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                    return go.transform;
                }
                // the levers modelled in one mesh with their leaf (their spindle at `spindle` of the hinge, the leaf's faces `half` off
                // it) become parts of their own: they turn under a hand
                void OwnLevers(MeshRenderer of, Vector3 spindle, float half, Vector3 middle)
                {
                    var on = new[] { ("LeverA", 1f), ("LeverB", -1f) }.Select(l =>
                    {
                        var at = Child(hinge, l.Item1, spindle + Vector3.forward * (l.Item2 * half)).transform;
                        at.localScale = new Vector3(1f, 1f, l.Item2);
                        bars.Add(new DoorBar { On = at, Middle = middle, Along = Vector3.left, Radius = LeverRadius, Turns = true });
                        return at;
                    }).ToArray();
                    // (off its rose: from a hair over the leaf's face, a lever's length towards the hinges)
                    var room = new Bounds();
                    room.SetMinMax(new Vector3(-0.2f, -0.03f, 0.0015f), new Vector3(0.04f, 0.03f, 0.12f));
                    MergeBuilder.TakeOut(of, $"{name}_{hingeName}_Rest", room, (on[0], $"{name}_{on[0].name}"), (on[1], $"{name}_{on[1].name}"));
                }
                void Levers(Material mat)
                {
                    foreach (bool back in new[] { false, true })
                        bars.Add(new DoorBar
                        {
                            On = Piece("door_lever", back ? "LeverB" : "LeverA", new Vector3(free, 1.0f, back ? faceB : faceF), back, mat),
                            Middle = new Vector3(-0.078f, -0.0015f, 0.0595f), Along = Vector3.left, Radius = LeverRadius, Turns = true,
                        });
                }
                if (hardware)
                {
                    switch (kind)
                    {
                        case DoorKind.Wood: case DoorKind.WoodDouble: case DoorKind.Clinic:
                            Levers(mHw);
                            break;
                        case DoorKind.Entry:
                        {
                            // (apartments.py model_flat_leaf: the lever's spindle at 0.35, 1.08 of the leaf, out of its padding)
                            var spindle = hinge.InverseTransformPoint(body.transform.TransformPoint(new Vector3(-0.35f, 1.08f, 0f)));
                            OwnLevers(body.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name.StartsWith("Accent")), spindle, 0.03f, new Vector3(-0.075f, -0.0025f, 0.054f));
                            break;
                        }
                        case DoorKind.Steel:
                            Levers(M("Metal"));
                            Piece("door_closer", "Closer", new Vector3(0.22f, leafH - 0.06f, faceF), false, M("Metal"));
                            break;
                        case DoorKind.Entrance:
                            foreach (bool back in new[] { false, true })
                                bars.Add(new DoorBar
                                {
                                    On = Piece("door_pull", back ? "PullB" : "PullA", new Vector3(free - 0.02f, 1.1f, back ? faceB : faceF), back, M("Metal")),
                                    Middle = new Vector3(0f, 0f, 0.07f), Along = Vector3.up, Radius = PullRadius,
                                });
                            Piece("door_closer", "Closer", new Vector3(0.22f, leafH - 0.06f, faceF), false, M("Metal"));
                            Piece("intercom", "Intercom", new Vector3(free - 0.2f, 1.42f, faceF), false, M("Metal"));
                            break;
                        case DoorKind.ClinicSwing:
                            foreach (float f in new[] { faceF + 0.003f, faceB - 0.003f })
                                ChamferBox(hinge, "PushPlate", new Vector3(w - 0.12f, 1.25f, f), new Vector3(0.1f, 0.3f, 0.006f), M("Metal"), 0.002f);
                            foreach (bool back in new[] { false, true })
                            {
                                // (nothing to take: the palm on the plate)
                                bars.Add(new DoorBar { On = PalmSpot(hinge, back ? "PushB" : "PushA", new Vector3(w - 0.12f, 1.25f, back ? faceB - 0.006f : faceF + 0.006f), back ? -1f : 1f) });
                            }
                            break;
                    }
                }
                // barrel hinges on the hinged edge (a swing door turns on floor and head pivots: none to see)
                if (!both)
                    foreach (float y in kind is DoorKind.Entrance or DoorKind.Entry ? new[] { 0.28f, leafH / 2f, leafH - 0.28f } : new[] { 0.25f, leafH - 0.25f })
                        Piece("door_hinge", "Hinge", new Vector3(0f, y, 0.0f), false, M("Metal"));
                if (merge)
                    // (the plain point of the leaf's maps: its face between the bed band and the vision slot; the handles'
                    // and hinges' empty holders stay — the code and the tests find the handle by them)
                    MergeBuilder.MergeInto(body.transform, hinge, hinge.GetComponentsInChildren<MeshRenderer>(true).Where(r => !r.name.StartsWith("Eye")).ToList(),
                        "Body", $"{name}_{hingeName}", ShadowCastingMode.TwoSided, model, new Vector3(0.25f, 1.0f, 0.03f), t => t.parent == hinge);
                return hinge;
            }
            door.Swing = Leaf("HingeMain", -1f, mainW, leaf, true);
            door.SwingB = Leaf("HingeSecond", 1f, secondW, second, twin);
            if (kind == DoorKind.Entry)
            {
                // the flat's number on the brass plate (flat_leaf's Trim at 1.72 m) of the face onto the landing (+Z): a small
                // world-space text drawn after the style filter, readable in every style; the builder writes the number
                const float pw = 90f, ph = 55f;
                var plate = new GameObject("Number", typeof(RectTransform));
                plate.transform.SetParent(door.Swing, false);
                var canvas = plate.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                plate.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 6f;
                var rt = (RectTransform)plate.transform;
                rt.sizeDelta = new Vector2(pw, ph);
                rt.localScale = Vector3.one * 0.001f; // 9 x 5.5 cm, the plate's size
                rt.localPosition = new Vector3(gap + (mainW - 2f * gap) / 2f, 0.008f + 1.72f * leafH / ModelH, leafZ + t / 2f + 0.0215f);
                rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // a canvas faces its −Z: turned to face the landing
                door.Number = Txt(rt, "", 40, TextAnchor.MiddleCenter, new Color(0.2f, 0.15f, 0.08f), true, false);
                SetLayerRecursive(plate, LevelMetrics.WorldTextLayer);
            }

            // the leaves' colliders: the leaf, and out under the lining at its jamb and its head (the frame has no collider: shut,
            // nothing is seen through a slit round the leaf)
            float seam = -edge + mainW, under = lining + (both ? t / 2f : 0f);
            BoxCollider Solid(Transform hinge, float w) =>
                LeafCollider(hinge, new Vector3((w - under) / 2f, height / 2f, leafZ), new Vector3(w + under, height, t));
            door.Leaf = Solid(door.Swing, mainW);
            door.LeafB = Solid(door.SwingB, secondW);
            // the key panel on the main leaf over its handle, on both faces (hinge-local: the free edge at mainW − 0.075)
            float keyX = mainW - 0.15f;
            DoorLocks(root, door, nominal, LevelMetrics.DoorHeight - 0.02f, twin ? 0f : seam, both ? t / 2f : hingeZ, both ? -t / 2f : hingeZ - t,
                door.Swing, door.Swing.TransformPoint(new Vector3(keyX, KeyLockY, leafZ + t / 2f + 0.002f)),
                door.Swing.TransformPoint(new Vector3(keyX, KeyLockY, leafZ - t / 2f - 0.002f)));
            float unitY = kind == DoorKind.ClinicSwing ? 0.86f : KeyLockY; // (under a swing door's push plate)
            LockUnits(door, door.Swing, door.Swing.TransformPoint(new Vector3(keyX, unitY, leafZ + t / 2f)), door.Swing.TransformPoint(new Vector3(keyX, unitY, leafZ - t / 2f)));
            if (bakedModel != null) Object.DestroyImmediate(bakedModel); // (the model's empty holder: its pieces are taken)
            var handle = root.AddComponent<DoorHandle>();
            handle.Door = door;
            handle.Bars = bars.ToArray();
            Muffles(root, SoundMaterial.Door); // (only while shut: an open leaf is not in LevelMetrics.SolidMask)
            return root;
        }

        /// <summary>
        /// The lift's doors on a landing (+Z out onto it): a steel portal lining the doorway with casings on the landing's face,
        /// a lamp over it (lit while the cab is here) between two arrows, two sliding panels that part into the wall, the
        /// call button on a plate beside the portal; a no-walk volume in the doorway keeps robots out of the shaft.
        /// </summary>
        internal static GameObject BuildLiftDoor()
        {
            var root = new GameObject("LiftDoor");
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            root.AddComponent<KeepUnmerged>(); // its panels slide and its lamps light: never batched
            float clear = LevelMetrics.ClearWidth(LevelMetrics.LiftDoorWidth), h = LevelMetrics.DoorHeight, wall = LevelMetrics.WallThickness;
            const float lining = 0.04f, casing = 0.1f, casingDepth = 0.025f;
            var door = root.AddComponent<LiftDoor>();
            door.Width = clear;
            var steel = M("LiftSteel");
            float face = wall / 2f;
            foreach (float side in new[] { -1f, 1f })
            {
                ChamferBox(root.transform, "Jamb", new Vector3(side * (clear / 2f - lining / 2f), h / 2f, 0f), new Vector3(lining, h, wall + 0.01f), steel);
                ChamferBox(root.transform, "Casing", new Vector3(side * (clear / 2f - lining + casing / 2f), (h + casing - lining) / 2f, face + casingDepth / 2f),
                    new Vector3(casing, h + casing - lining, casingDepth), steel);
            }
            ChamferBox(root.transform, "Head", new Vector3(0f, h - lining / 2f, 0f), new Vector3(clear, lining, wall + 0.01f), steel);
            ChamferBox(root.transform, "CasingHead", new Vector3(0f, h - lining + casing / 2f, face + casingDepth / 2f), new Vector3(clear + 2f * (casing - lining), casing, casingDepth), steel);
            // the indicator over the portal: a housing, the lamp in the middle and an arrow lamp either side
            float iy = h + casing + 0.12f;
            // (Tools/Blender/lift_parts.py lift_indicator: a bevelled housing with a dark glass face, real arrows)
            var indicator = Model("lift_indicator");
            indicator.transform.SetParent(root.transform, false);
            indicator.transform.localPosition = new Vector3(0f, iy, face);
            Renderer Lamp(string part, string mat)
            {
                var r = Parts(indicator, part).First();
                r.sharedMaterial = M(mat);
                return r;
            }
            Parts(indicator, "Body").First().sharedMaterial = steel;
            Parts(indicator, "Trim").First().sharedMaterial = M("Rack");
            door.HereLamp = Lamp("EyeHere", "LampBulb");
            door.UpLamp = Lamp("EyeUp", "LockLamp");
            door.DownLamp = Lamp("EyeDown", "LockLamp");
            BlocksLight(root); // (the portal; the indicator's lamps stay unshadowing)
            // the panels in the wall's plane, parting into it (LiftDoor slides them)
            Transform Panel(string name, float x)
            {
                var panel = Model("lift_panel");
                panel.name = name;
                panel.transform.SetParent(root.transform, false);
                panel.transform.localPosition = new Vector3(x, 0.005f, 0.02f);
                panel.transform.localScale = new Vector3((clear / 2f + 0.015f) / 0.6f, (h - lining - 0.01f) / 2.28f, 1f);
                Paint(panel, "LiftSteel", "Metal", "Metal");
                BlocksLight(panel);
                return panel.transform;
            }
            door.PanelA = Panel("PanelA", -clear / 4f);
            door.PanelB = Panel("PanelB", clear / 4f);
            foreach (float side in new[] { -1f, 1f })
            {
                var panel = side < 0f ? door.PanelA : door.PanelB;
                var box = LeafCollider(panel, new Vector3(0f, h / 2f, 0f), new Vector3(clear / 2f, h, 0.05f));
                if (side < 0f) door.LeafA = box; else door.LeafB = box;
            }
            // the call button on a plate on the landing's face, beside the portal
            float bx = clear / 2f + casing + 0.16f;
            var plate = Model("lift_callplate");
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(bx, 1.1f, face);
            Paint(plate, "LiftSteel", "Metal", "Metal");
            NoShadows(plate);
            var call = Model("lift_button");
            call.name = "CallButton";
            call.transform.SetParent(root.transform, false);
            call.transform.localPosition = new Vector3(bx, 1.1f, face + 0.012f);
            PaintLiftButton(call);
            var button = call.AddComponent<LiftButton>();
            button.InCab = false;
            button.Lamp = Parts(call, "Eye").FirstOrDefault();
            door.Call = button;
            var block = root.AddComponent<NavMeshModifierVolume>();
            block.center = new Vector3(0f, 1.2f, -0.55f);
            block.size = new Vector3(clear + 0.6f, 2.4f, 1.5f);
            block.area = 1; // Not Walkable: no robot into the shaft
            Muffles(root, SoundMaterial.Door);
            return root;
        }

        /// <summary>
        /// The locks every door has: lock lamps over it on both sides (red while locked, green once hacked; hidden on doors
        /// without a lock), a hasp with a padlock across the leaves' seam at <paramref name="seam"/> on both faces
        /// (<paramref name="front"/>, <paramref name="back"/>: the faces' z), and the key panels on the main leaf
        /// (<paramref name="keyLeaf"/>, at the world points <paramref name="keyFront"/> and <paramref name="keyBack"/>).
        /// </summary>
        internal static void DoorLocks(GameObject root, AutoDoor door, float w, float h, float seam, float front, float back,
            Transform keyLeaf = null, Vector3 keyFront = default, Vector3 keyBack = default)
        {
            door.LockLamps = OverDoorLamps(root, h);
            foreach (var lamp in door.LockLamps) lamp.shadowCastingMode = ShadowCastingMode.Off;
            door.Padlocks = new[] { 1f, -1f }.Select(side =>
            {
                var holder = Child(root.transform, side > 0 ? "PadlockA" : "PadlockB", new Vector3(seam, 1.2f, side > 0 ? front : back)).transform;
                holder.localRotation = Quaternion.Euler(0f, side > 0 ? 0f : 180f, 0f);
                ChamferBox(holder, "Hasp", new Vector3(0f, 0f, 0.008f), new Vector3(0.2f, 0.05f, 0.016f), M("Metal"), 0.004f);
                var lockModel = Model("padlock");
                lockModel.transform.SetParent(holder, false);
                lockModel.transform.localPosition = new Vector3(0f, 0.01f, 0.035f);
                Paint(lockModel, "Gold", "Metal", "Metal");
                NoShadows(lockModel);
                holder.gameObject.SetActive(false);
                return holder;
            }).ToArray();
            var keyLock = root.AddComponent<KeyLock>();
            keyLock.Door = door;
            if (keyLeaf != null) keyLock.Panels = KeyLockPanels(keyLeaf, keyFront, keyBack);
        }

        /// <summary>
        /// Ceiling panel at the ceiling surface (the pivot) with a wide spot light shining down: soft shadows, pools of light
        /// under it, darker corners. <see cref="RoomLight"/> sets colour / brightness per room and switches it off in dark rooms.
        /// </summary>
        /// <summary>A monitor's screen showing a picture that glows through itself (the picture is set per terminal, by kind).</summary>
        /// <summary>
        /// A door's lock lamps and sign pictures by the lock's state, as shared materials (2026-12-02): the door swaps them
        /// instead of tinting by a property block, which took every such renderer out of the SRP Batcher.
        /// </summary>
        internal static void LockLooks(AutoDoor door)
        {
            Material Lamp(string name, Color c) => Mat("Environment", name, c, c * AutoDoor.LampGlow);
            door.LampLocked = Lamp("LockLampLocked", AutoDoor.LockedColor);
            door.LampOpen = Lamp("LockLampOpen", AutoDoor.OpenColor);
            door.LampKey = Lamp("LockLampKey", AutoDoor.KeyColor);
            Material Picture(string name, string file, Color tint)
            {
                var m = Mat("Props", name, tint * 0.35f, tint * 1.3f, smoothness: 0.85f);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Textures/Screens/" + file);
                if (tex != null && m.GetTexture("_EmissionMap") != tex)
                {
                    m.SetTexture("_BaseMap", tex);
                    m.SetTexture("_EmissionMap", tex);
                    EditorUtility.SetDirty(m);
                }
                return m;
            }
            door.PictureLocked = Picture("DoorSignLocked", "screen_doors.png", SecurityTerminal.DoorsColor);
            door.PictureOpen = Picture("DoorSignOpen", "screen_doors_open.png", SecurityTerminal.DoorsOpenColor);
        }

        /// <summary>
        /// The collider of one leaf (<see cref="DoorLeaf"/>), a child of what moves it (<paramref name="mover"/>: the hinge, the
        /// panel): a box the size of the leaf at <paramref name="center"/> in the mover's space, metres. On an object of its own,
        /// for the shadow cache and the marks move renderers between layers; its scale undoes the mover's (a stretched panel, a
        /// mirrored hinge), for a box collider takes no negative one.
        /// </summary>
        internal static BoxCollider LeafCollider(Transform mover, Vector3 center, Vector3 size)
        {
            var s = mover.localScale;
            var go = Child(mover, "LeafCollider", new Vector3(center.x / Mathf.Abs(s.x), center.y / s.y, center.z / s.z));
            go.transform.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            var box = go.AddComponent<BoxCollider>();
            box.size = size;
            return box;
        }
    }
}
