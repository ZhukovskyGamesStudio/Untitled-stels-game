using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's camp (see <see cref="AssetBuilder"/>): BuildCampSeat, BuildCampChief, BuildSewerStall, BuildCampBoard, BuildCampMaterials, BuildCampBuilding.
    /// </summary>
    public static class CampBuilder
    {
        const string CampKitDir = SewerBuilder.SewerKit + "/Camp";

        /// <summary>
        /// The camp of survivors' pieces (Docs/Metaprogression.md, M5, models M8: Tools/Blender/camp.py): each building on its plot with a stage per level (<see cref="CampBuildingView"/>) and the camp's
        /// other pieces in <see cref="CampPieceKind"/>'s order. Every building's tarp has its own colour.
        /// </summary>
        internal static SewerLocation.CampKit BuildCampKit()
        {
            BuildCampMaterials();
            var kit = new SewerLocation.CampKit
            {
                Buildings = new CampBuildingView[MetaProgress.BuildingCount],
                Pieces = new GameObject[Enum.GetValues(typeof(CampPieceKind)).Length],
            };
            for (int i = 0; i < kit.Buildings.Length; i++)
            {
                var b = (CampBuilding)i;
                kit.Buildings[i] = Prefab($"{CampKitDir}/Camp{b}.prefab", () => BuildCampBuilding(b)).GetComponent<CampBuildingView>();
            }
            for (int i = 0; i < kit.Pieces.Length; i++)
            {
                var k = (CampPieceKind)i;
                kit.Pieces[i] = Prefab($"{CampKitDir}/Camp{k}.prefab", () => BuildCampPiece(k));
            }
            kit.Board = Prefab($"{CampKitDir}/CampBoard.prefab", BuildCampBoard).GetComponent<CampBoardView>();
            var pack = Prefab($"{CampKitDir}/Backpack.prefab", () =>
            {
                // a camp person's rucksack (Resident.Pack): its back at z 0 against the wearer (+Z the wearer's front), bottom at y 0
                var root = new GameObject("Backpack");
                var m = CampModel("camp_backpack", root.transform, Vector3.zero, 0f, CampCanvas("Barracks"));
                foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.On;
                return root;
            });
            kit.Person = Prefab($"{CampKitDir}/CampPerson.prefab", () =>
            {
                // a person living down here (M9): its body's capsule and its head's turn; the person (People.Make) goes under it
                var root = new GameObject("CampPerson");
                var body = root.AddComponent<CapsuleCollider>();
                body.center = new Vector3(0f, 0.85f, 0f);
                body.radius = 0.3f;
                body.height = 1.7f;
                root.AddComponent<Resident>().Pack = pack;
                return root;
            }).GetComponent<Resident>();
            kit.Chief = Prefab($"{CampKitDir}/CampChief.prefab", BuildCampChief).GetComponent<CampChief>();
            kit.Seat = Prefab($"{CampKitDir}/CampSeat.prefab", BuildCampSeat).GetComponent<CampSeat>();
            return kit;
        }

        /// <summary>
        /// A newcomer's seat by the campfire (CampSeat): the keg (camp_seat) and its collider under Body, the player's name
        /// painted on its side toward the fire (+Z) — world-space text in the hand face.
        /// </summary>
        static GameObject BuildCampSeat()
        {
            var root = new GameObject("CampSeat");
            var seat = root.AddComponent<CampSeat>();
            var body = Child(root.transform, "Body");
            seat.Body = body;
            var m = CampModel("camp_seat", body.transform, Vector3.zero, 0f, null);
            CampSolid(m, new Vector3(0f, 0.25f, 0f), new Vector3(0.52f, 0.5f, 0.52f));
            var face = new GameObject("Name", typeof(RectTransform));
            face.transform.SetParent(body.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(300f, 110f);
            rt.localScale = Vector3.one * 0.0016f; // 0.48 x 0.18 m on the staves
            rt.localPosition = new Vector3(0f, 0.25f, 0.272f);
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // its face to the fire (+Z)
            var text = Ink(R(rt, "Text", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(290f, 105f)), "", 90, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Paper);
            text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 24;
            text.resizeTextMaxSize = 90;
            text.raycastTarget = false;
            seat.Name = text;
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
            return root;
        }

        /// <summary>
        /// The camp's chief (CampChief): the use point on the root, the person (a capsule and its head's turn) under it, and an
        /// exclamation mark icon over his head — world-space UI that turns to the camera (his lines are heard, not shown).
        /// </summary>
        static GameObject BuildCampChief()
        {
            var root = new GameObject("CampChief");
            var chief = root.AddComponent<CampChief>();
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            var capsule = body.AddComponent<CapsuleCollider>();
            capsule.center = new Vector3(0f, 0.85f, 0f);
            capsule.radius = 0.3f;
            capsule.height = 1.7f;
            chief.Body = body.AddComponent<Resident>();

            RectTransform WorldSheet(string name, Vector2 size, float scale, float height)
            {
                var go = new GameObject(name, typeof(RectTransform));
                go.transform.SetParent(root.transform, false);
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                go.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = size;
                rt.localScale = Vector3.one * scale;
                rt.localPosition = new Vector3(0f, height, 0f);
                return rt;
            }
            // the mark: a big yellow «!» icon with a dark rim, nothing behind it (0.6 m tall), over his head
            var mark = WorldSheet("Mark", new Vector2(128, 128), 0.0047f, 2.5f);
            var bang = Img(R(mark, "Bang", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(128, 128)), UiPalette.MarkYellow, HudBuilder.Icon("exclaim"));
            bang.preserveAspect = true;
            bang.raycastTarget = false;
            chief.Mark = mark;
            SetLayerRecursive(mark.gameObject, LevelMetrics.WorldTextLayer);
            return root;
        }

        /// <summary>
        /// A stall of the camp's barracks in a sewer under a house (<see cref="SewerStallView"/>, M10): its back to the hall's
        /// wall at z 0, +Z into the hall — a tarp on four poles over a counter of three crates (z 2.2), the keeper behind it
        /// (z 1.1), the offers on the counter (the draftsman's two blueprints, the collector's trade in the middle, the
        /// stranger), and what each kind shows: the draftsman a rack of rolled plans, the collector sacks and barrels, the
        /// stranger a fire barrel.
        /// </summary>
        internal static GameObject BuildSewerStall(Resident person)
        {
            var root = new GameObject("Stall");
            var view = root.AddComponent<SewerStallView>();
            var body = new GameObject("Body");
            body.transform.SetParent(root.transform, false);
            view.Body = body;
            var t = body.transform;
            CampCanopy(t, new Vector3(0f, 0f, 1.5f), 0f, CampCanvas("Barracks"));
            foreach (float x in new[] { -0.65f, 0f, 0.65f })
                CampCrate(t, new Vector3(x, 0f, 2.2f), x * 7f);
            CampLight(t, new Vector3(0f, 2.0f, 1.6f), CampWarm, 2.2f, 6f);
            var keeper = new GameObject("Keeper");
            keeper.transform.SetParent(t, false);
            keeper.transform.localPosition = new Vector3(0f, 0f, 1.1f);
            view.KeeperSpot = keeper.transform;
            view.Person = person;
            view.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            // the offers, on the counter's top (0.6), in SewerStallRules' slots
            var spots = new[] { new Vector3(-0.62f, 0.61f, 2.2f), new Vector3(0.62f, 0.61f, 2.2f), new Vector3(0f, 0.61f, 2.2f), new Vector3(0f, 0.61f, 2.2f) };
            view.Offers = new SewerStallOffer[SewerStallRules.Slots];
            for (int i = 0; i < spots.Length; i++)
            {
                var o = new GameObject($"Offer{i}");
                o.transform.SetParent(t, false);
                o.transform.SetLocalPositionAndRotation(spots[i], Quaternion.Euler(0f, i == 0 ? 8f : -6f, 0f));
                view.Offers[i] = o.AddComponent<SewerStallOffer>();
            }
            var kinds = new GameObject[Enum.GetValues(typeof(SewerStall)).Length];
            for (int k = 0; k < kinds.Length; k++)
            {
                var g = new GameObject(((SewerStall)k).ToString());
                g.transform.SetParent(t, false);
                kinds[k] = g;
            }
            CampRack(kinds[(int)SewerStall.Draftsman].transform, new Vector3(0f, 0f, 0.35f), 0f);
            CampSacks(kinds[(int)SewerStall.Collector].transform, new Vector3(-0.8f, 0f, 0.6f), 20f);
            CampBarrel(kinds[(int)SewerStall.Collector].transform, new Vector3(1.0f, 0f, 0.45f));
            CampBarrel(kinds[(int)SewerStall.Collector].transform, new Vector3(1.55f, 0f, 0.7f));
            BuildFireBarrel(kinds[(int)SewerStall.Third].transform, new Vector3(1.3f, 0f, 0.6f));
            view.Kinds = kinds;
            return root;
        }

        /// <summary>
        /// The camp's progress board (<see cref="CampBoardView"/>): a plywood board on two posts under a tin roof
        /// (camp_board) with a paper sheet pinned to it, its face +Z — a title and a line per building (name and level, what is open, the next goal, its count and
        /// «?», a «new» sticker), readable from a few steps away.
        /// </summary>
        static GameObject BuildCampBoard()
        {
            var root = new GameObject("CampBoard");
            var view = root.AddComponent<CampBoardView>();
            var model = CampModel("camp_board", root.transform, Vector3.zero, 0f, null);
            CampSolid(model, new Vector3(0f, 1.2f, -0.02f), new Vector3(2.2f, 2.4f, 0.16f));

            var face = new GameObject("Sheet", typeof(RectTransform));
            face.transform.SetParent(root.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(1000f, 660f);
            rt.localScale = Vector3.one * 0.002f; // 2 x 1.32 m
            rt.localPosition = new Vector3(0f, 1.5f, 0.025f);
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // (a world-space canvas reads along its +Z: its face to the board's front)
            Card(rt, UiPalette.Paper);
            Tape(rt, TopLeft, new Vector2(40, -6), 120, -8f);
            Tape(rt, UIBuilder.TopRight, new Vector2(-40, -6), 120, 8f);
            Ink(R(rt, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -12), new Vector2(900, 70)), L("camp.board"), 54, TextAnchor.MiddleCenter, Face.Hand);
            var rows = new CampBoardRowView[MetaProgress.BuildingCount];
            for (int i = 0; i < rows.Length; i++)
            {
                var row = R(rt, $"Row{i}", TopLeft, TopLeft, new Vector2(34, -96 - i * 138), new Vector2(932, 128));
                var v = row.gameObject.AddComponent<CampBoardRowView>();
                Text T(string name, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, Face f)
                {
                    var t = Ink(R(row, name, anchor, anchor, pos, size), "", fontSize, align, f);
                    t.raycastTarget = false;
                    t.resizeTextForBestFit = true; // («Продовольственный склад», five start items: smaller, never cut)
                    t.resizeTextMinSize = fontSize * 3 / 5;
                    t.resizeTextMaxSize = fontSize;
                    return t;
                }
                v.Name = T("Name", TopLeft, new Vector2(0, 0), new Vector2(440, 60), 46, TextAnchor.MiddleLeft, Face.Hand);
                v.Level = T("Level", TopLeft, new Vector2(446, -10), new Vector2(150, 44), 26, TextAnchor.MiddleLeft, Face.Mono);
                v.Open = T("Open", TopLeft, new Vector2(0, -62), new Vector2(590, 60), 24, TextAnchor.UpperLeft, Face.Sans);
                v.Goal = T("Goal", UIBuilder.TopRight, new Vector2(0, -4), new Vector2(340, 52), 28, TextAnchor.MiddleRight, Face.Bold);
                v.Count = T("Count", UIBuilder.TopRight, new Vector2(-64, -60), new Vector2(220, 56), 38, TextAnchor.MiddleRight, Face.Hand);
                v.Reward = T("Reward", UIBuilder.TopRight, new Vector2(0, -58), new Vector2(56, 60), 46, TextAnchor.MiddleCenter, Face.Hand);
                var note = Note(row, "New", TopLeft, UIBuilder.Center, new Vector2(-12, 6), new Vector2(112, 44), UiPalette.NoteYellow, -9f);
                Ink(R(note, "Text", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(104, 40)), L("camp.new"), 26, TextAnchor.MiddleCenter, Face.Hand).raycastTarget = false;
                v.New = note.gameObject;
                if (i < rows.Length - 1) RuleLine(row, BottomLeft, BottomLeft, new Vector2(0, -4), 932f);
                rows[i] = v;
            }
            view.Rows = rows;
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
            return root;
        }

        static void BuildCampMaterials()
        {
            void Plain(string name, Color color, float smooth)
            {
                var m = FamiliesBuilder.LitAsset($"{SewerBuilder.SewerMaterials}/{name}.mat");
                m.SetColor("_BaseColor", color);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", 0f);
                UnityEditor.EditorUtility.SetDirty(m);
            }
            // weathered tarps: muted, a different one per building, two for the residents' tents
            Plain("CampCanvasHr", new Color(0.33f, 0.37f, 0.24f), 0.12f);
            Plain("CampCanvasStorehouse", new Color(0.19f, 0.3f, 0.45f), 0.18f);
            Plain("CampCanvasBarracks", new Color(0.52f, 0.45f, 0.31f), 0.12f);
            Plain("CampCanvasReactor", new Color(0.3f, 0.3f, 0.3f), 0.15f);
            Plain("CampCanvasA", new Color(0.5f, 0.3f, 0.17f), 0.12f);
            Plain("CampCanvasB", new Color(0.38f, 0.42f, 0.37f), 0.12f);
            Plain("CampLeaf", new Color(0.22f, 0.45f, 0.16f), 0.3f);
            Plain("CampSoil", new Color(0.16f, 0.11f, 0.07f), 0.05f);
            Plain("CampPatch", new Color(0.58f, 0.53f, 0.4f), 0.12f);      // a lighter scrap sewn over a tear
            Plain("CampSack", new Color(0.5f, 0.42f, 0.29f), 0.08f);       // burlap
            Plain("CampBag", new Color(0.5f, 0.2f, 0.13f), 0.25f);         // a sleeping bag's nylon
            Plain("CampCans", new Color(0.6f, 0.27f, 0.18f), 0.45f);       // tins and jars with faded labels
            Plain("CampBox", new Color(0.56f, 0.43f, 0.28f), 0.1f);        // cardboard
            Plain("CampRope", new Color(0.66f, 0.62f, 0.52f), 0.1f);
            Plain("CampLeather", new Color(0.28f, 0.17f, 0.1f), 0.3f);     // straps
        }

        static Material CampCanvas(string which) => SewerBuilder.SewerMat($"CampCanvas{which}");

        /// <summary>A camp model (no colliders: <see cref="CampSolid"/> adds simple ones), its tarp in <paramref name="canvas"/>.</summary>
        static GameObject CampModel(string file, Transform parent, Vector3 pos, float yaw, Material canvas)
        {
            var m = SewerBuilder.SewerModel(file, parent, pos, yaw, false, file);
            foreach (var r in m.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                if (n.StartsWith("Canvas")) r.sharedMaterial = canvas;
                else if (n.StartsWith("Leaf")) r.sharedMaterial = SewerBuilder.SewerMat("CampLeaf");
                else if (n.StartsWith("Soil")) r.sharedMaterial = SewerBuilder.SewerMat("CampSoil");
                else if (n.StartsWith("Patch")) r.sharedMaterial = SewerBuilder.SewerMat("CampPatch");
                else if (n.StartsWith("Sack")) r.sharedMaterial = SewerBuilder.SewerMat("CampSack");
                else if (n.StartsWith("Bag")) r.sharedMaterial = SewerBuilder.SewerMat("CampBag");
                else if (n.StartsWith("Cans")) r.sharedMaterial = SewerBuilder.SewerMat("CampCans");
                else if (n.StartsWith("Box")) r.sharedMaterial = SewerBuilder.SewerMat("CampBox");
                else if (n.StartsWith("Leather")) r.sharedMaterial = SewerBuilder.SewerMat("CampLeather");
                else if (n.StartsWith("Rope")) { r.sharedMaterial = SewerBuilder.SewerMat("CampRope"); r.shadowCastingMode = ShadowCastingMode.Off; } // (guy lines)
            }
            return m;
        }

        /// <summary>A box collider on <paramref name="go"/> (its local frame).</summary>
        static void CampSolid(GameObject go, Vector3 center, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = center;
            c.size = size;
        }

        static GameObject CampCrate(Transform parent, Vector3 pos, float yaw)
        {
            var c = SewerBuilder.SewerModel("sewer_crate", parent, pos, yaw, false, "Crate");
            CampSolid(c, new Vector3(0f, 0.3f, 0f), new Vector3(0.62f, 0.6f, 0.62f));
            return c;
        }

        static GameObject CampBarrel(Transform parent, Vector3 pos)
        {
            var b = SewerBuilder.SewerModel("sewer_barrel", parent, pos, pos.x * 53f, false, "Barrel");
            CampSolid(b, new Vector3(0f, 0.44f, 0f), new Vector3(0.6f, 0.88f, 0.6f));
            return b;
        }

        static void CampTentSmall(Transform parent, Vector3 pos, float yaw, Material canvas)
        {
            var t = CampModel("camp_tent_small", parent, pos, yaw, canvas);
            CampSolid(t, new Vector3(0f, 0.6f, 0f), new Vector3(1.8f, 1.2f, 2.2f));
        }

        static void CampTentBig(Transform parent, Vector3 pos, float yaw, Material canvas)
        {
            var t = CampModel("camp_tent_big", parent, pos, yaw, canvas);
            CampSolid(t, new Vector3(0f, 1.25f, 0f), new Vector3(3.6f, 2.5f, 4.1f));
        }

        static void CampCanopy(Transform parent, Vector3 pos, float yaw, Material canvas)
        {
            var c = CampModel("camp_canopy", parent, pos, yaw, canvas);
            foreach (float x in new[] { -1.6f, 1.6f })
                foreach (float z in new[] { -1.5f, 1.5f })
                    CampSolid(c, new Vector3(x, 1.1f, z), new Vector3(0.1f, 2.2f, 0.1f));
        }

        static void CampRack(Transform parent, Vector3 pos, float yaw)
        {
            var r = CampModel("camp_rack", parent, pos, yaw, null);
            CampSolid(r, new Vector3(0f, 0.95f, 0f), new Vector3(2.06f, 1.9f, 0.66f));
        }

        static void CampDeck(Transform parent, Vector3 pos, float yaw) => CampModel("camp_deck", parent, pos, yaw, null);

        static void CampSacks(Transform parent, Vector3 pos, float yaw)
        {
            var s = CampModel("camp_sacks", parent, pos, yaw, null);
            CampSolid(s, new Vector3(0f, 0.36f, 0f), new Vector3(1.2f, 0.72f, 1.2f));
        }

        static void CampLight(Transform parent, Vector3 pos, Color color, float intensity, float range) =>
            LevelPrefabBuilder.Lamp(parent, "Light", pos, Quaternion.identity, LightType.Point, color, intensity, range);

        static readonly Color CampWarm = new(1f, 0.74f, 0.45f);

        /// <summary>Where a building's big tent stands on its plot: back a little, so its sandbags leave the front for what stands there.</summary>
        const float TentZ = -0.6f;

        /// <summary>A building's plot and its stages: Stage0 the marked empty plot, then one per level (front +Z: to the hall).</summary>
        static GameObject BuildCampBuilding(CampBuilding b)
        {
            var root = new GameObject($"Camp{b}");
            var view = root.AddComponent<CampBuildingView>();
            view.Building = b;
            int levels = MetaRules.MaxLevel(b);
            var stages = new GameObject[levels + 1];
            var canvas = CampCanvas(b.ToString());
            for (int level = 0; level <= levels; level++)
            {
                var s = Child(root.transform, $"Stage{level}").transform;
                stages[level] = s.gameObject;
                if (level == 0) { CampModel("camp_plot", s, Vector3.zero, 0f, canvas); continue; }
                switch (b)
                {
                    case CampBuilding.Hr:
                        // a small tent with a crate for a desk → a big tent → with crates and a rack of files → a deck and a lamp
                        if (level == 1)
                        {
                            CampTentSmall(s, new Vector3(0f, 0f, -0.7f), 0f, canvas);
                            CampCrate(s, new Vector3(1.0f, 0f, 1.1f), 10f);
                            CampBarrel(s, new Vector3(1.75f, 0f, 1.0f));
                            break;
                        }
                        if (level >= 4) CampDeck(s, new Vector3(0f, 0f, TentZ), 0f);
                        CampTentBig(s, new Vector3(0f, level >= 4 ? 0.08f : 0f, TentZ), 0f, canvas);
                        if (level >= 3)
                        {
                            CampCrate(s, new Vector3(1.4f, 0f, 2.0f), 5f);
                            CampCrate(s, new Vector3(2.05f, 0f, 1.95f), -8f);
                            CampCrate(s, new Vector3(1.7f, 0.6f, 1.98f), 24f);
                            CampBarrel(s, new Vector3(-1.6f, 0f, 1.9f));
                        }
                        if (level >= 4) CampLight(s, new Vector3(0f, 2.2f, 2.0f), CampWarm, 1.6f, 6f);
                        break;
                    case CampBuilding.Storehouse:
                        // a tarp over crates and sacks → a rack of tins behind it → a big tent with a rack and sacks in front →
                        // more crates, a barrel and a lamp
                        if (level <= 2)
                        {
                            CampCanopy(s, new Vector3(0f, 0f, 0.4f), 0f, canvas);
                            CampCrate(s, new Vector3(-0.7f, 0f, 0.5f), 4f);
                            CampCrate(s, new Vector3(0.0f, 0f, 0.6f), -6f);
                            CampCrate(s, new Vector3(-0.4f, 0.6f, 0.5f), 20f);
                            CampSacks(s, new Vector3(0.85f, 0f, 0.3f), 8f);
                            if (level == 2) CampRack(s, new Vector3(0f, 0f, -1.75f), 0f);
                            break;
                        }
                        CampTentBig(s, new Vector3(0f, 0f, TentZ), 0f, canvas);
                        CampRack(s, new Vector3(-1.3f, 0f, 1.95f), 0f);
                        CampSacks(s, new Vector3(1.15f, 0f, 2.0f), -4f);
                        if (level >= 4)
                        {
                            CampCrate(s, new Vector3(0.12f, 0f, 1.95f), 6f);
                            CampCrate(s, new Vector3(0.12f, 0.6f, 1.92f), -14f);
                            CampBarrel(s, new Vector3(2.15f, 0f, 0.9f));
                            CampLight(s, new Vector3(0f, 2.2f, 2.0f), CampWarm, 1.6f, 6f);
                        }
                        break;
                    case CampBuilding.Barracks:
                        // two small tents → a big tent → on a deck with a fire in front
                        if (level == 1)
                        {
                            CampTentSmall(s, new Vector3(-1.1f, 0f, -0.6f), 8f, canvas);
                            CampTentSmall(s, new Vector3(1.1f, 0f, -0.9f), -6f, canvas);
                            break;
                        }
                        if (level >= 3) CampDeck(s, new Vector3(0f, 0f, TentZ), 0f);
                        CampTentBig(s, new Vector3(0f, level >= 3 ? 0.08f : 0f, TentZ), 0f, canvas);
                        CampCrate(s, new Vector3(-1.9f, 0f, 2.0f), 14f);
                        if (level >= 3) BuildFireBarrel(s, new Vector3(1.6f, 0f, 2.1f));
                        break;
                    default:
                        // the reactor's frame with as many parts in their cradles as were handed over; whole, it glows
                        CampModel("camp_reactor_frame", s, Vector3.zero, 0f, canvas);
                        CampSolid(s.GetChild(0).gameObject, new Vector3(0f, 1.15f, 0f), new Vector3(2.7f, 2.3f, 2.3f));
                        float[] cradles = { 0.85f, 0f, -0.85f }; // (Blender x mirrored)
                        for (int k = 0; k < Mathf.Min(level, cradles.Length); k++)
                            CampModel("camp_reactor_part", s, new Vector3(cradles[k], 0.25f, 0f), 0f, canvas);
                        if (level >= levels) CampLight(s, new Vector3(0f, 1.4f, 1.6f), new Color(0.55f, 0.85f, 1f), 2.2f, 6f);
                        break;
                }
            }
            view.Stages = stages;
            return root;
        }

        static GameObject BuildFireBarrel(Transform parent, Vector3 pos)
        {
            var f = CampModel("camp_fire_barrel", parent, pos, 0f, null);
            CampSolid(f, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.9f, 0.62f));
            CampLight(f.transform, new Vector3(0f, 1.25f, 0f), new Color(1f, 0.55f, 0.22f), 2.6f, 7f);
            return f;
        }

        /// <summary>A piece of the camp's life (<see cref="CampPlan.Pieces"/>), its front +Z.</summary>
        static GameObject BuildCampPiece(CampPieceKind kind)
        {
            var root = new GameObject($"Camp{kind}");
            var t = root.transform;
            switch (kind)
            {
                case CampPieceKind.TentSmall: CampTentSmall(t, Vector3.zero, 0f, CampCanvas("A")); break;
                case CampPieceKind.TentBig: CampTentBig(t, new Vector3(0f, 0.08f, 0f), 0f, CampCanvas("B")); break;
                case CampPieceKind.Canopy:
                    CampCanopy(t, Vector3.zero, 0f, CampCanvas("B"));
                    CampCrate(t, new Vector3(-0.8f, 0f, 0.3f), 8f);
                    CampCrate(t, new Vector3(-0.15f, 0f, 0.4f), -5f);
                    CampBarrel(t, new Vector3(0.9f, 0f, -0.3f));
                    break;
                case CampPieceKind.FireBarrel: BuildFireBarrel(t, Vector3.zero); break;
                case CampPieceKind.Garland:
                {
                    var g = CampModel("camp_garland", t, Vector3.zero, 0f, null);
                    foreach (float x in new[] { -3f, 3f }) CampSolid(g, new Vector3(x, 1.4f, 0f), new Vector3(0.12f, 2.8f, 0.12f));
                    foreach (float x in new[] { -1.5f, 1.5f }) CampLight(t, new Vector3(x, 2.15f, 0f), CampWarm, 1.1f, 5.5f);
                    break;
                }
                case CampPieceKind.Table:
                {
                    var g = CampModel("camp_table", t, Vector3.zero, 0f, null);
                    CampSolid(g, new Vector3(0f, 0.4f, 0f), new Vector3(2.4f, 0.8f, 1.8f));
                    break;
                }
                case CampPieceKind.Deck: CampDeck(t, Vector3.zero, 0f); break;
                case CampPieceKind.Garden:
                {
                    var g = CampModel("camp_garden", t, Vector3.zero, 0f, null);
                    CampSolid(g, new Vector3(0f, 0.2f, 0f), new Vector3(2.06f, 0.4f, 0.96f));
                    CampLight(t, new Vector3(0f, 1.45f, 0f), new Color(0.95f, 0.6f, 1f), 1.2f, 3.5f);
                    break;
                }
                case CampPieceKind.Crates:
                    CampCrate(t, new Vector3(-0.32f, 0f, 0f), 6f);
                    CampCrate(t, new Vector3(0.33f, 0f, 0.05f), -9f);
                    CampCrate(t, new Vector3(0f, 0.6f, 0f), 30f);
                    break;
                case CampPieceKind.Barrels:
                    CampBarrel(t, new Vector3(-0.3f, 0f, 0f));
                    CampBarrel(t, new Vector3(0.32f, 0f, 0.1f));
                    CampBarrel(t, new Vector3(0f, 0f, 0.5f));
                    break;
                case CampPieceKind.Cordon:
                    // crates along X from the gap (CampPlan.CordonGap) out to the columns, some stacked, a barrel at each end:
                    // a person passes in the middle, the car does not
                    foreach (int side in new[] { -1, 1 })
                    {
                        for (int n = 0; n < 4; n++)
                        {
                            float x = side * (CampPlan.CordonGap + 0.36f + n * 0.68f);
                            CampCrate(t, new Vector3(x, 0f, 0.04f * ((n + side) % 3)), side * 7f * (n % 3 - 1));
                            if (n % 2 == (side > 0 ? 1 : 0)) CampCrate(t, new Vector3(x, 0.6f, 0f), 18f * side + n * 9f);
                        }
                        CampBarrel(t, new Vector3(side * (CampPlan.CordonHalf - 0.3f), 0f, -0.6f)); // (on the room's side)
                    }
                    break;
                case CampPieceKind.Campfire:
                {
                    var g = CampModel("camp_campfire", t, Vector3.zero, 0f, null);
                    CampSolid(g, new Vector3(0f, 0.25f, 0f), new Vector3(1.2f, 0.5f, 1.2f));
                    CampLight(t, new Vector3(0f, 0.95f, 0f), new Color(1f, 0.55f, 0.22f), 3.2f, 9f);
                    break;
                }
                case CampPieceKind.Chair:
                {
                    var g = CampModel("camp_chair", t, Vector3.zero, 0f, null);
                    CampSolid(g, new Vector3(0f, 0.46f, 0f), new Vector3(0.46f, 0.92f, 0.48f));
                    break;
                }
                case CampPieceKind.Rack: CampRack(t, Vector3.zero, 0f); break;
            }
            return root;
        }
    }
}
