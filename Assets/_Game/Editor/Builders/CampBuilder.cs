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
    /// The asset builder's camp (see <see cref="AssetBuilder"/>): BuildCampKit (the bunker's pieces and stations — <see cref="BunkerBuilder"/>), BuildCampSeat (the beds), BuildCampChief, BuildSewerStall, BuildCampBoard, BuildCampMaterials, BuildCordon.
    /// </summary>
    public static class CampBuilder
    {
        const string CampKitDir = SewerBuilder.SewerKit + "/Camp";

        /// <summary>
        /// The bunker's kit (Docs/BunkerCamp.md, models Tools/Blender/bunker_*.py): each building's station with a stage per
        /// level and the bunker's room pieces (<see cref="BunkerBuilder"/>), the ops room's board, the AI's terminal, the
        /// newcomers' seats, and a rescued person's body.
        /// </summary>
        internal static SewerLocation.CampKit BuildCampKit()
        {
            BuildCampMaterials();
            var kit = new SewerLocation.CampKit
            {
                Pieces = BunkerBuilder.BuildPieces(),
                Buildings = BunkerBuilder.BuildStations(),
            };
            kit.Probe = Prefab($"{BunkerBuilder.BunkerKitDir}/CampProbe.prefab", LevelLightBuilder.BuildCampProbe).GetComponent<ReflectionProbe>();
            kit.Board = Prefab($"{BunkerBuilder.BunkerKitDir}/BunkerBoard.prefab", BuildCampBoard).GetComponent<CampBoardView>();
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
                // a rescued person (M9): its body's capsule and its head's turn; the person (People.Make) goes under it
                var root = new GameObject("CampPerson");
                var body = root.AddComponent<CapsuleCollider>();
                body.center = new Vector3(0f, 0.85f, 0f);
                body.radius = 0.3f;
                body.height = 1.7f;
                root.AddComponent<Resident>().Pack = pack;
                return root;
            }).GetComponent<Resident>();
            kit.Chief = Prefab($"{BunkerBuilder.BunkerKitDir}/BunkerTerminal.prefab", BuildCampChief).GetComponent<CampChief>();
            kit.Seat = Prefab($"{BunkerBuilder.BunkerKitDir}/BunkerSeat.prefab", BuildCampSeat).GetComponent<CampSeat>();
            return kit;
        }

        /// <summary>
        /// A player's bed in the bunkroom (CampSeat): the steel bed with its collider (bunker_crew_bed), the made-up bedding
        /// under Body (bunker_crew_bedding) and the folded blanket (bunker_crew_bedding_folded), the player's name on a strip
        /// of duct tape on the front rail at the head end (world-space text in the hand face), its face out into the room (+Z).
        /// </summary>
        static GameObject BuildCampSeat()
        {
            var root = new GameObject("CampSeat");
            var seat = root.AddComponent<CampSeat>();
            var look = Child(root.transform, "Look0");
            var bed = SewerBuilder.SewerModel("bunker_crew_bed", look.transform, Vector3.zero, 0f, false, "bunker_crew_bed");
            BunkerBuilder.Dress(bed, "bunker_crew_bed");
            BunkerBuilder.SolidOf(bed, CampPlan.SeatTop); // (its top where one sits: a taller box would push the sitter off)
            var body = Child(root.transform, "Body");
            var made = SewerBuilder.SewerModel("bunker_crew_bedding", body.transform, Vector3.zero, 0f, false, "bunker_crew_bedding");
            BunkerBuilder.Dress(made, "bunker_crew_bedding");
            seat.Body = body;
            var folded = Child(root.transform, "Folded");
            var stack = SewerBuilder.SewerModel("bunker_crew_bedding_folded", folded.transform, Vector3.zero, 0f, false, "bunker_crew_bedding_folded");
            BunkerBuilder.Dress(stack, "bunker_crew_bedding_folded");
            seat.Folded = folded;
            var face = new GameObject("Name", typeof(RectTransform));
            face.transform.SetParent(look.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(300f, 64f);
            rt.localScale = Vector3.one * 0.0007f; // 0.21 x 0.045 m: the tape strip over the rail's web
            rt.localPosition = new Vector3(0.72f, 0.357f, 0.451f); // (bunker_quarters.py: the rail's outer face at the head end, clear of the blanket)
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // (a world-space canvas reads along its +Z: its face to the bed's front)
            var text = Ink(R(rt, "Text", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(290f, 60f)), "", 52, TextAnchor.MiddleCenter, Face.Hand, UiPalette.Ink);
            text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 18;
            text.resizeTextMaxSize = 52;
            text.raycastTarget = false;
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
            seat.Looks = new[] { look };
            seat.Names = new[] { text };
            return root;
        }

        /// <summary>
        /// The AI's terminal (CampChief: the errands): the ops console (bunker_ops_console) with its collider, the use point at
        /// its keyboard, and an exclamation mark icon over it — world-space UI that turns to the camera (the AI's lines are
        /// heard, not shown).
        /// </summary>
        static GameObject BuildCampChief()
        {
            var root = new GameObject("CampChief");
            var chief = root.AddComponent<CampChief>();
            var console = SewerBuilder.SewerModel("bunker_ops_console", root.transform, Vector3.zero, 0f, false, "Console");
            BunkerBuilder.Dress(console, "bunker_ops_console");
            BunkerBuilder.SolidOf(console);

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
            // the mark: a big yellow «!» icon with a dark rim, nothing behind it (0.6 m tall), over the console's screens
            var mark = WorldSheet("Mark", new Vector2(128, 128), 0.0047f, 2.0f);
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
        /// The progress board (<see cref="CampBoardView"/>): the ops room's plywood board on the wall (bunker_ops_board)
        /// with a paper sheet pinned to it, its face +Z — a title and a line per building (name and level, what is open, the next goal, its count and
        /// «?», a «new» sticker), readable from a few steps away.
        /// </summary>
        static GameObject BuildCampBoard()
        {
            var root = new GameObject("CampBoard");
            var view = root.AddComponent<CampBoardView>();
            var model = SewerBuilder.SewerModel("bunker_ops_board", root.transform, Vector3.zero, 0f, false, "bunker_ops_board");
            BunkerBuilder.Dress(model, "bunker_ops_board");

            var face = new GameObject("Sheet", typeof(RectTransform));
            face.transform.SetParent(root.transform, false);
            var canvas = face.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            face.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)face.transform;
            rt.sizeDelta = new Vector2(1000f, 660f);
            rt.localScale = Vector3.one * 0.0013f; // 1.3 x 0.86 m on the board
            rt.localPosition = new Vector3(0f, 1.45f, 0.07f);
            rt.localRotation = Quaternion.Euler(0f, 180f, 0f); // (a world-space canvas reads along its +Z: its face to the board's front)
            Card(rt, UiPalette.Paper);
            Tape(rt, TopLeft, new Vector2(40, -6), 120, -8f);
            Tape(rt, UIBuilder.TopRight, new Vector2(-40, -6), 120, 8f);
            Ink(R(rt, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -12), new Vector2(900, 70)), L("camp.board"), 54, TextAnchor.MiddleCenter, Face.Hand);
            var rows = new CampBoardRowView[MetaProgress.BuildingCount];
            const float pitch = 111f;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = R(rt, $"Row{i}", TopLeft, TopLeft, new Vector2(34, -88 - i * pitch), new Vector2(932, pitch - 8f));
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
                v.Name = T("Name", TopLeft, new Vector2(0, 0), new Vector2(440, 52), 44, TextAnchor.MiddleLeft, Face.Hand);
                v.Level = T("Level", TopLeft, new Vector2(446, -6), new Vector2(150, 44), 26, TextAnchor.MiddleLeft, Face.Mono);
                v.Open = T("Open", TopLeft, new Vector2(0, -53), new Vector2(590, 48), 22, TextAnchor.UpperLeft, Face.Sans);
                v.Goal = T("Goal", UIBuilder.TopRight, new Vector2(0, -2), new Vector2(340, 48), 28, TextAnchor.MiddleRight, Face.Bold);
                v.Count = T("Count", UIBuilder.TopRight, new Vector2(-64, -50), new Vector2(220, 50), 36, TextAnchor.MiddleRight, Face.Hand);
                v.Reward = T("Reward", UIBuilder.TopRight, new Vector2(0, -49), new Vector2(56, 52), 42, TextAnchor.MiddleCenter, Face.Hand);
                var note = Note(row, "New", TopLeft, UIBuilder.Center, new Vector2(384, -26), new Vector2(100, 42), UiPalette.NoteYellow, -9f);
                Ink(R(note, "Text", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(104, 40)), L("camp.new"), 26, TextAnchor.MiddleCenter, Face.Hand).raycastTarget = false;
                v.New = note.gameObject;
                if (i < rows.Length - 1) RuleLine(row, BottomLeft, BottomLeft, new Vector2(0, -4), 932f);
                rows[i] = v;
            }
            view.Rows = rows;
            Shaded(rt);
            SetLayerRecursive(face, LevelMetrics.WorldTextLayer);
            return root;
        }

        /// <summary>The dark sheet over a paper of world UI, as dark as the room it hangs in (<see cref="PaperShade"/>).</summary>
        internal static void Shaded(RectTransform paper)
        {
            var sheet = Img(R(paper, "Shade", UIBuilder.Center, UIBuilder.Center, Vector2.zero, paper.sizeDelta), new Color(0f, 0f, 0f, 0.5f));
            sheet.raycastTarget = false;
            paper.gameObject.AddComponent<PaperShade>().Shade = sheet;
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
            // the stalls' weathered tarp (and the rucksacks)
            Plain("CampCanvasBarracks", new Color(0.52f, 0.45f, 0.31f), 0.12f);
            Plain("CampPatch", new Color(0.58f, 0.53f, 0.4f), 0.12f);      // a lighter scrap sewn over a tear
            Plain("CampSack", new Color(0.5f, 0.42f, 0.29f), 0.08f);       // burlap
            Plain("CampBag", new Color(0.5f, 0.2f, 0.13f), 0.25f);         // a sleeping bag's nylon
            // the stores: the tins' paper labels, faded (red, cream, green), and the boxes' cardboard, handled for years
            void Kept(string name, string surface, Color color, float scale)
            {
                var m = FamiliesBuilder.LitAsset($"{SewerBuilder.SewerMaterials}/{name}.mat");
                SurfacesBuilder.SetSurface(m, surface, color, scale, wear: 0.5f, thing: true);
                UnityEditor.EditorUtility.SetDirty(m);
            }
            Kept("CampCans", "paper", new Color(0.55f, 0.25f, 0.18f), 0.4f);
            Kept("CampTins", "paper", new Color(0.72f, 0.66f, 0.5f), 0.4f);
            Kept("CampJars", "paper", new Color(0.3f, 0.4f, 0.3f), 0.4f);
            Kept("CampBox", "cardboard", new Color(0.56f, 0.43f, 0.28f), 0.6f);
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

        static void CampSacks(Transform parent, Vector3 pos, float yaw)
        {
            var s = CampModel("camp_sacks", parent, pos, yaw, null);
            CampSolid(s, new Vector3(0f, 0.36f, 0f), new Vector3(1.2f, 0.72f, 1.2f));
        }

        static void CampLight(Transform parent, Vector3 pos, Color color, float intensity, float range) =>
            LevelLightBuilder.Lamp(parent, "Light", pos, Quaternion.identity, LightType.Point, color, intensity, range);

        static readonly Color CampWarm = new(1f, 0.74f, 0.45f);

        static GameObject BuildFireBarrel(Transform parent, Vector3 pos)
        {
            var f = CampModel("camp_fire_barrel", parent, pos, 0f, null);
            CampSolid(f, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.9f, 0.62f));
            CampLight(f.transform, new Vector3(0f, 1.25f, 0f), new Color(1f, 0.55f, 0.22f), 2.6f, 7f);
            return f;
        }

        /// <summary>
        /// The cordon across the airlock before the car (<see cref="CampPieceKind.Cordon"/>): crates along X from the gap
        /// (<see cref="CampPlan.CordonGap"/>) out to the columns, some stacked, a barrel at each end — a person passes in the
        /// middle, the car does not.
        /// </summary>
        internal static void BuildCordon(Transform t)
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int n = 0; n < 4; n++)
                {
                    float x = side * (CampPlan.CordonGap + 0.36f + n * 0.68f);
                    CampCrate(t, new Vector3(x, 0f, 0.04f * ((n + side) % 3)), side * 7f * (n % 3 - 1));
                    if (n % 2 == (side > 0 ? 1 : 0)) CampCrate(t, new Vector3(x, 0.6f, 0f), 18f * side + n * 9f);
                }
                BunkerBuilder.Dress(CampBarrel(t, new Vector3(side * (CampPlan.CordonHalf - 0.3f), 0f, -0.6f)), "sewer_barrel"); // (on the room's side)
            }
        }
    }
}
