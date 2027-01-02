using Stealth.Player;
using Stealth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.MenuBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The character editor in the main menu (GameMenu's look page, <see cref="HumanLook"/>): a form with the outfit and
    /// the sliders on the desk, the person's picture beside it under a strip with the player's characters
    /// (<see cref="HumanRoster"/>: previous / next, the name, new, delete), and the stage that draws the picture (prefab
    /// UI/LookStage: a spot, a camera into a render texture, three lights).
    /// </summary>
    public static class LookBuilder
    {
        const string LookTexturePath = Root + "/Art/Textures/UI/LookStage.renderTexture";

        /// <summary>The picture the stage's camera draws into (a portrait: the whole person, standing).</summary>
        static RenderTexture LookTexture()
        {
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(LookTexturePath);
            if (rt != null) return rt;
            EnsureFolder(System.IO.Path.GetDirectoryName(LookTexturePath)!.Replace('\\', '/'));
            rt = new RenderTexture(768, 960, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4, name = "LookStage" };
            AssetDatabase.CreateAsset(rt, LookTexturePath);
            return rt;
        }

        /// <summary>A row in a column whose children keep their own widths (a LayoutElement's flexible width takes the rest).</summary>
        static RectTransform FreeRow(Transform column, string name, float height)
        {
            var row = R(column, name, UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            Fixed(row, height);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            return row;
        }

        /// <summary>A row of equal buttons in a column.</summary>
        static RectTransform Row(Transform column, string name)
        {
            var row = R(column, name, UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            Fixed(row, 32);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = true;
            return row;
        }

        static GameObject BuildLookStage()
        {
            var go = new GameObject("LookStage");
            var stage = go.AddComponent<HumanLookStage>();
            stage.Spot = new GameObject("Spot").transform;
            stage.Spot.SetParent(go.transform, false);
            // the person faces +Z: the camera stands before them looking back, the whole figure in a portrait frame
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(go.transform, false);
            cam.transform.SetLocalPositionAndRotation(stage.WholeAt, Quaternion.Euler(2f, 180f, 0f));
            cam.fieldOfView = stage.WholeFov;
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 12f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiPalette.PaperShade;
            cam.targetTexture = LookTexture();
            stage.Camera = cam;
            // key, fill and rim, near the person only (nothing else is within their range)
            foreach (var (name, pos, intensity, colour) in new[]
                     {
                         ("Key", new Vector3(1.6f, 2.3f, 2.6f), 4.0f, new Color(1f, 0.96f, 0.9f)),
                         ("Fill", new Vector3(-2.2f, 1.4f, 2.2f), 1.6f, new Color(0.85f, 0.9f, 1f)),
                         ("Rim", new Vector3(0.6f, 2.6f, -2.2f), 3.0f, Color.white),
                     })
            {
                var light = new GameObject(name).AddComponent<Light>();
                light.transform.SetParent(go.transform, false);
                light.transform.localPosition = pos;
                light.type = LightType.Point;
                light.range = 8f;
                light.intensity = intensity;
                light.color = colour;
                light.shadows = name == "Key" ? LightShadows.Soft : LightShadows.None;
            }
            return go;
        }

        /// <summary>The look page: the desk, the form (whose person, the sliders, dice / as made / done) and the picture.</summary>
        internal static void BuildLookPage(UiElements e, GameMenu menu, Transform root)
        {
            menu.LookStagePrefab = Prefab(UiPrefabsDir + "/LookStage.prefab", BuildLookStage).GetComponent<HumanLookStage>();
            var page = Stretch(root, "Look");
            menu.LookPage = page.gameObject;
            Img(page, UiPalette.SteelDeep).raycastTarget = true;
            Img(Stretch(page, "Vignette", -80f), Color.black.A(0.8f), S("Vignette"));

            // the form: the title with man / woman / the ready faces, hair / hair colour / brows / eyes, the outfit, the sliders in three columns, then the camera, dice,
            // as made, done
            MetalBuilder.Sheet(page, "Sheet", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(-230, -30), new Vector2(720, 664));
            var head = Column(page, "Head", new Vector2(-230, -52), 660);
            var who = FreeRow(head, "Who", 36);
            var title = MetalBuilder.Etched(R(who, "Title", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero), L("look.title"), 26, TextAnchor.MiddleLeft, Face.Caps);
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            menu.LookMan = ButtonIn(e, who, "Man", L("look.man"), 36);
            menu.LookWoman = ButtonIn(e, who, "Woman", L("look.woman"), 36);
            menu.LookFacePrev = ButtonIn(e, who, "FacePrev", L("look.prev"), 36);
            menu.LookFace = ButtonIn(e, who, "Face", "", 36); // the label is set by GameMenu
            foreach (var (button, width) in new[] { (menu.LookMan, 104), (menu.LookWoman, 104), (menu.LookFacePrev, 34), (menu.LookFace, 140) })
                button.GetComponent<LayoutElement>().preferredWidth = width;
            var rule = R(head, "TitleRule", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            Img(rule, UiPalette.Amber.A(0.8f));
            Fixed(rule, 2);
            Spacer(head, 4);
            var picks = FreeRow(head, "Picks", 32);
            menu.LookHairPrev = ButtonIn(e, picks, "HairPrev", L("look.prev"), 32);   // (there are too many to go round them all)
            menu.LookHair = ButtonIn(e, picks, "Hair", "", 32); // the labels are set by GameMenu
            menu.LookTone = ButtonIn(e, picks, "Tone", "", 32);
            menu.LookBrow = ButtonIn(e, picks, "Brow", "", 32);
            menu.LookEyes = ButtonIn(e, picks, "Eyes", "", 32);
            menu.LookHairPrev.GetComponent<LayoutElement>().preferredWidth = 34;
            foreach (var (pick, share) in new[] { (menu.LookHair, 1.4f), (menu.LookTone, 1.35f), (menu.LookBrow, 1f), (menu.LookEyes, 1f) })   // (by the length of their words)
            {
                var size = pick.GetComponent<LayoutElement>();
                size.preferredWidth = 0;
                size.flexibleWidth = share;
            }
            // the outfit: any top with any trousers, shoes and headwear (the class has no say), three a row
            int slots = HumanLookRules.WearSlots.Length;
            menu.LookWear = new Button[slots];
            RectTransform wear = null;
            for (int i = 0; i < slots; i++)
            {
                if (i % 3 == 0) wear = Row(head, "Wear" + (i / 3 + 1));
                menu.LookWear[i] = ButtonIn(e, wear, "Wear_" + HumanLookRules.WearSlots[i], "", 32); // the labels are set by GameMenu
            }
            int n = HumanLookRules.EditorSliders.Length, rows = (n + 2) / 3;
            menu.LookSliders = new Slider[n];
            const float top = -236f; // (under the outfit's rows; eight sliders a column end at the foot)
            var cols = new[] { Column(page, "Sliders1", new Vector2(-455, top), 205, 2f), Column(page, "Sliders2", new Vector2(-230, top), 205, 2f), Column(page, "Sliders3", new Vector2(-5, top), 205, 2f) };
            for (int i = 0; i < n; i++)
            {
                var col = cols[i / rows];
                var (min, max) = HumanLookRules.Range(HumanLookRules.EditorSliders[i]);
                ColumnText(col, "Label" + i, L(HumanLookRules.EditorKeys[i]), 14, 18);
                menu.LookSliders[i] = SliderIn(e, col, "Slider" + i, min, max, false);
            }
            var foot = Column(page, "Foot", new Vector2(-230, -576), 660);
            var row = Row(foot, "Buttons");
            menu.LookZoom = ButtonIn(e, row, "Zoom", "", 32); // "face" / "whole": set by GameMenu
            menu.LookRandom = ButtonIn(e, row, "Random", L("look.random"), 32);
            menu.LookReset = ButtonIn(e, row, "Reset", L("look.reset"), 32);
            Spacer(foot, 8);
            menu.LookDone = ButtonIn(e, foot, "Done", L("menu.done"), 36);

            // the player's characters: a strip above the picture — previous, which of them, next; the name, new, delete
            MetalBuilder.Sheet(page, "Characters", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(372, -12), new Vector2(420, 90));
            var roster = Column(page, "Roster", new Vector2(372, -22), 392);
            var which = FreeRow(roster, "Which", 30);
            menu.LookPrev = ButtonIn(e, which, "Prev", L("look.prev"), 30);
            menu.LookPrev.GetComponent<LayoutElement>().preferredWidth = 56;
            menu.LookNumber = MetalBuilder.Etched(R(which, "Number", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero), "", 16, TextAnchor.MiddleCenter, Face.Mono, UiPalette.Amber);
            menu.LookNumber.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            menu.LookNext = ButtonIn(e, which, "Next", L("look.next"), 30);
            menu.LookNext.GetComponent<LayoutElement>().preferredWidth = 56;
            var name = FreeRow(roster, "Name", 30);
            menu.LookName = Instance<InputField>(e.InputField, name, "Name");
            menu.LookName.characterLimit = HumanRoster.NameLength;
            menu.LookName.lineType = InputField.LineType.SingleLine;
            menu.LookName.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            menu.LookNew = ButtonIn(e, name, "New", L("look.new"), 30);
            menu.LookNew.GetComponent<LayoutElement>().preferredWidth = 92;
            menu.LookDelete = ButtonIn(e, name, "Delete", L("look.delete"), 30);
            menu.LookDelete.GetComponent<LayoutElement>().preferredWidth = 112;

            // the picture: a photo pinned beside the form, under the strip; dragging over it turns the person
            var (photo, _) = MetalBuilder.Sheet(page, "Photo", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(372, -110), new Vector2(420, 540));
            var view = R(photo, "View", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 10), new Vector2(372, 465));
            var raw = view.gameObject.AddComponent<RawImage>();
            raw.texture = LookTexture();
            raw.raycastTarget = true;
            menu.LookView = raw;
            menu.LookDrag = view.gameObject.AddComponent<UiDrag>();
            MetalBuilder.Caption(R(photo, "Hint", BottomCenter, BottomCenter, new Vector2(0, 10), new Vector2(380, 24)), L("look.drag"), 13, TextAnchor.MiddleCenter);
            page.gameObject.SetActive(false);
        }
    }
}
