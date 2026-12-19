using Stealth.Audio;
using Stealth.Game;
using Stealth.Items;
using Stealth.UI;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.MenuBuilder;
using static Stealth.EditorTools.CheatPanelBuilder;
using static Stealth.EditorTools.MinigameBuilder;
using static Stealth.EditorTools.InventoryScreenBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Interface prefabs: small element prefabs (UI/Elements) and the screens composed of them (UI/HUD, UI/Inventory,
    /// UI/Menu, UI/StashBoard in the world above the hatch), all in the paper look of <see cref="UiPalette"/>
    /// (AssetBuilder.Paper). Screens are uGUI canvases laid out for 1280 x 720 and scaled to keep all of that on any screen
    /// shape (CanvasScaler Expand: a 4:3 screen gets more height, an ultrawide more width). The scene holds linked
    /// instances of the screens.
    /// </summary>
    public static class UIBuilder
    {
        internal const string UiPrefabsDir = PrefabsDir + "/UI";

        internal const string ElementsDir = UiPrefabsDir + "/Elements";

        internal struct UiPrefabs
        {
            public GameObject[] Screens;
            /// <summary>The screen the game opens with (StartRoot); the others are made once the game is in.</summary>
            public GameObject Menu;
            public RouteSignView RouteSign;
        }

        internal struct UiElements
        {
            public GameObject Button, Slider, Toggle, InputField, Dropdown;
            public ArcView Arc;
            public TeamRowView TeamRow;
            public TaskRowView TaskRow;
            public SuspicionMarkerView SuspicionMarker;
            public TeamMarkerView TeamMarker;
            public InventoryBlockView InventoryBlock;
            public FriendLobbyRowView FriendRow;
            public Image CellHighlight;
            public ControlRowView ControlRow;
            public Text ControlGroup;
            public Image MapRect;
            public MapIconView MapIcon;
            public CalloutMarkerView Callout;
            public RouteSignView RouteSign;
            public Text DialNumber;
            public Image DialTick;
        }

        /// <summary>The body face (also for the few world texts built elsewhere, the door numbers).</summary>
        static Font UiFont => FontOf(Face.Sans);

        internal static readonly Vector2 TopLeft = new(0, 1), TopCenter = new(0.5f, 1), TopRight = new(1, 1), Center = new(0.5f, 0.5f),
            BottomLeft = new(0, 0), BottomCenter = new(0.5f, 0), BottomRight = new(1, 0), Left = new(0, 0.5f), Right = new(1, 0.5f);

        /// <summary>REBUILD_UI=1 rebuilds only the interface prefabs from code (same paths and GUIDs; the scene keeps its instances).</summary>
        internal static UiPrefabs BuildUi()
        {
            bool force = s_Force;
            if (System.Environment.GetEnvironmentVariable("REBUILD_UI") == "1") s_Force = true;
            try
            {
                var e = BuildUiElements();
                return new UiPrefabs
                {
                    RouteSign = e.RouteSign,
                    Screens = new[]
                    {
                        Prefab(UiPrefabsDir + "/HUD.prefab", () => HudBuilder.BuildHud(e)),
                        Prefab(UiPrefabsDir + "/Inventory.prefab", () => BuildInventoryScreen(e)),
                        Prefab(UiPrefabsDir + "/StashBoard.prefab", () => BuildStashBoard(e)),
                    },
                    Menu = Prefab(UiPrefabsDir + "/Menu.prefab", () => BuildMenu(e)),
                };
            }
            finally
            {
                s_Force = force;
            }
        }

        internal static RectTransform R(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        internal static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        internal static Image Img(RectTransform rt, Color color, Sprite sprite = null)
        {
            var i = rt.gameObject.AddComponent<Image>();
            i.color = color;
            i.sprite = sprite;
            i.raycastTarget = false;
            return i;
        }

        /// <summary>
        /// A text in the body face (bold: the heading face); <paramref name="shadow"/> gives it the ink rim of text over
        /// the world. New interface code uses <see cref="Ink"/> (on paper) and <see cref="WorldTxt"/> (over the world).
        /// </summary>
        internal static Text Txt(RectTransform rt, string text, int size, TextAnchor anchor, Color color, bool bold = false, bool shadow = true)
        {
            var t = Ink(rt, text, size, anchor, bold ? Face.Bold : Face.Sans, color);
            if (shadow)
            {
                var s = rt.gameObject.AddComponent<Outline>();
                s.effectColor = UiPalette.Rim;
                s.effectDistance = new Vector2(1, -1);
            }
            return t;
        }

        const char KeyMark = '\u0001';

        /// <summary>A fixed label from the string table: pass <c>L(key)</c> wherever a helper takes a text (it gets a <see cref="LocText"/>).</summary>
        internal static string L(string key) => KeyMark + key;

        /// <summary>Set a prefab label: a plain text as it is, an <see cref="L"/> key as its Russian text plus a <see cref="LocText"/> that follows the language.</summary>
        internal static void SetText(Text t, string text)
        {
            if (!string.IsNullOrEmpty(text) && text[0] == KeyMark)
            {
                string key = text.Substring(1);
                t.text = Loc.T(key, Language.Ru);
                var lt = t.GetComponent<LocText>() ?? t.gameObject.AddComponent<LocText>();
                lt.Key = key;
            }
            else t.text = text;
        }

        internal static GameObject CanvasRoot(string name, int order, bool raycasts)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.pixelPerfect = false;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            // Expand: the whole 1280 x 720 layout always fits (scaled by the tighter side); a taller or wider screen gets
            // the extra room at the edges, where the corner panels are anchored — nothing is cut off on 4:3 or 16:10.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
            if (raycasts) go.AddComponent<GraphicRaycaster>();
            return go;
        }

        internal static void Fixed(Component c, float height, float width = -1f)
        {
            var le = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            le.minHeight = le.preferredHeight = height;
            if (width > 0f) le.minWidth = le.preferredWidth = width;
        }

        internal static RectTransform Column(Transform parent, string name, Vector2 pos, float width, float spacing = 6f)
        {
            var rt = R(parent, name, TopCenter, TopCenter, pos, new Vector2(width, 0));
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            rt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        /// <summary>A line of a column (the menus): text etched on steel in the given face.</summary>
        internal static Text ColumnText(Transform column, string name, string text, int size, float height, Face face = Face.Sans, TextAnchor anchor = TextAnchor.MiddleLeft, Color? color = null)
        {
            var t = MetalBuilder.Etched(R(column, name, Center, Center, Vector2.zero, Vector2.zero), text, size, anchor, face, color);
            Fixed(t, height);
            return t;
        }

        /// <summary>A column's heading: capitals and an amber seam under them.</summary>
        internal static Text ColumnTitle(Transform column, string text, int size = 24)
        {
            var t = ColumnText(column, "Title", text, size, size + 18, Face.Caps, TextAnchor.LowerCenter);
            var line = R(column, "TitleRule", Center, Center, Vector2.zero, Vector2.zero);
            Img(line, UiPalette.Amber.A(0.8f));
            Fixed(line, 2);
            return t;
        }

        internal static void Spacer(Transform column, float height) => Fixed(R(column, "Space", Center, Center, Vector2.zero, Vector2.zero), height);

        internal static T Instance<T>(GameObject prefab, Transform parent, string name) where T : Component => Nested(prefab, parent, name).GetComponent<T>();

        internal static Button ButtonIn(UiElements e, Transform parent, string name, string label, float height)
        {
            var b = Instance<Button>(e.Button, parent, name);
            SetText(b.GetComponentInChildren<Text>(), label);
            Fixed(b, height);
            return b;
        }

        /// <summary>The smoothing list's lines (every choice fits without scrolling: SmoothingRules.Count) and their height.</summary>
        const int DropdownRows = Stealth.Player.SmoothingRules.Count;

        internal const float DropdownRow = 28f;

        static UiElements BuildUiElements()
        {
            var res = new DefaultControls.Resources
            {
                standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
                background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
                inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
                knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd"),
                checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
                dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
                mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd"),
            };
            Image Child(GameObject go, string name) => go.GetComponentsInChildren<Image>(true).First(i => i.name == name);

            var e = new UiElements();
            e.Button = Prefab(ElementsDir + "/Button.prefab", () =>
            {
                var go = DefaultControls.CreateButton(res);
                go.name = "Button";
                ((RectTransform)go.transform).sizeDelta = new Vector2(320, 36);
                var img = go.GetComponent<Image>();
                img.sprite = MetalBuilder.MetalSprite("button", 14);
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                var b = go.GetComponent<Button>();
                go.AddComponent<UiSound>().Control = b;
                b.colors = MetalBuilder.ControlColors(Color.white);
                var label = go.GetComponentInChildren<Text>();
                label.font = FontOf(Face.Bold);
                label.fontStyle = FontStyle.Normal;
                label.color = UiPalette.Etch;
                var drop = label.gameObject.AddComponent<Shadow>();
                drop.effectColor = new Color(0f, 0f, 0f, 0.8f);
                drop.effectDistance = new Vector2(1f, -1.5f);
                label.fontSize = 15;
                label.resizeTextForBestFit = true; // a long word in English or Russian shrinks rather than spills
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 15;
                var lrt = label.rectTransform;
                lrt.offsetMin = new Vector2(8, 2);
                lrt.offsetMax = new Vector2(-8, 0);
                return go;
            });
            e.Slider = Prefab(ElementsDir + "/Slider.prefab", () =>
            {
                // a recessed track, a lit amber bar along it up to the value, a screw head for the handle
                var go = DefaultControls.CreateSlider(res);
                go.name = "Slider";
                go.AddComponent<UiSound>().Control = go.GetComponent<Slider>();
                var back = Child(go, "Background");
                back.sprite = MetalBuilder.MetalSprite("well", 12);
                back.type = Image.Type.Sliced;
                back.color = Color.white;
                back.rectTransform.anchorMin = new Vector2(0f, 0.3f);
                back.rectTransform.anchorMax = new Vector2(1f, 0.7f);
                var fill = Child(go, "Fill");
                fill.sprite = MetalBuilder.MetalSprite("bar", 4);
                fill.type = Image.Type.Sliced;
                fill.color = UiPalette.Amber;
                fill.rectTransform.anchorMin = new Vector2(fill.rectTransform.anchorMin.x, 0.3f);
                fill.rectTransform.anchorMax = new Vector2(fill.rectTransform.anchorMax.x, 0.7f);
                var handle = Child(go, "Handle");
                handle.sprite = MetalBuilder.MetalSprite("screw");
                handle.color = Color.white;
                handle.preserveAspect = true;
                handle.rectTransform.sizeDelta = new Vector2(20, 4);
                return go;
            });
            e.Toggle = Prefab(ElementsDir + "/Toggle.prefab", () =>
            {
                // a recessed square with an amber tick
                var go = DefaultControls.CreateToggle(res);
                go.name = "Toggle";
                go.AddComponent<UiSound>().Control = go.GetComponent<Toggle>();
                go.GetComponent<Toggle>().colors = MetalBuilder.ControlColors(Color.white);
                var box = Child(go, "Background");
                box.sprite = MetalBuilder.MetalSprite("well", 12);
                box.type = Image.Type.Sliced;
                box.color = Color.white;
                var brt = box.rectTransform;
                brt.anchorMin = brt.anchorMax = new Vector2(0f, 0.5f);
                brt.pivot = new Vector2(0f, 0.5f);
                brt.anchoredPosition = new Vector2(0f, 0f);
                brt.sizeDelta = new Vector2(20, 20);
                var tick = Child(go, "Checkmark");
                tick.sprite = PaperSprite("tick");
                tick.color = UiPalette.Amber;
                var trt = tick.rectTransform;
                trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
                trt.anchoredPosition = new Vector2(3, 3);
                trt.sizeDelta = new Vector2(24, 24);
                var label = go.GetComponentInChildren<Text>();
                label.font = FontOf(Face.Sans);
                label.color = UiPalette.Etch;
                label.fontSize = 15;
                label.rectTransform.offsetMin = new Vector2(28, label.rectTransform.offsetMin.y);
                return go;
            });
            e.Dropdown = Prefab(ElementsDir + "/Dropdown.prefab", () =>
            {
                // a metal button with an etched arrow; its list — a dark well, each line a choice, the current one ticked
                // amber, the one under the mouse lit
                var go = DefaultControls.CreateDropdown(res);
                go.name = "Dropdown";
                ((RectTransform)go.transform).sizeDelta = new Vector2(320, 30);
                var img = go.GetComponent<Image>();
                img.sprite = MetalBuilder.MetalSprite("button", 14);
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                // (uGUI's Dropdown swapped for ChoiceList, which knows when its list is open: same fields)
                var plain = go.GetComponent<Dropdown>();
                var (plainTemplate, caption, itemText) = (plain.template, plain.captionText, plain.itemText);
                Object.DestroyImmediate(plain);
                var dd = go.AddComponent<ChoiceList>();
                dd.targetGraphic = img;
                dd.template = plainTemplate;
                dd.captionText = caption;
                dd.itemText = itemText;
                go.AddComponent<UiSound>().Control = dd;
                dd.colors = MetalBuilder.ControlColors(Color.white);
                var label = dd.captionText;
                label.font = FontOf(Face.Bold);
                label.color = UiPalette.Etch;
                label.fontSize = 15;
                label.alignment = TextAnchor.MiddleCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 15;
                label.rectTransform.offsetMin = new Vector2(28, 2);
                label.rectTransform.offsetMax = new Vector2(-28, 0);
                dd.captionText = null; // (the menu writes the header itself: "Anti-aliasing: TAA", not the bare name)
                Child(go, "Arrow").color = UiPalette.Etch;
                var template = dd.template;
                template.sizeDelta = new Vector2(0, DropdownRows * DropdownRow + 8);
                var sheet = template.GetComponent<Image>();
                sheet.sprite = MetalBuilder.MetalSprite("well", 12);
                sheet.type = Image.Type.Sliced;
                sheet.color = Color.white;
                var item = template.GetComponentInChildren<Toggle>(true);
                ((RectTransform)item.transform).sizeDelta = new Vector2(0, DropdownRow);
                var content = (RectTransform)item.transform.parent;
                content.sizeDelta = new Vector2(0, DropdownRow + 8);
                var back = Child(go, "Item Background");
                back.sprite = MetalBuilder.MetalSprite("bar", 4);
                back.type = Image.Type.Sliced;
                back.color = UiPalette.Amber.A(0.45f);
                var colors = MetalBuilder.ControlColors(new Color(1f, 1f, 1f, 0f)); // (only the line under the mouse is lit)
                colors.disabledColor = new Color(1f, 1f, 1f, 0f);
                // a list line under the mouse is *selected* (DropdownItem.OnPointerEnter selects it), and Selected wins over
                // Highlighted: with a clear selected colour no line was ever marked (play of P46, 2026-12-05)
                colors.selectedColor = colors.highlightedColor;
                item.colors = colors;
                var tick = Child(go, "Item Checkmark");
                tick.sprite = PaperSprite("tick");
                tick.color = UiPalette.Amber;
                tick.preserveAspect = true;
                tick.rectTransform.sizeDelta = new Vector2(22, 22);
                var itemLabel = dd.itemText;
                itemLabel.font = FontOf(Face.Sans);
                itemLabel.color = UiPalette.Etch;
                itemLabel.fontSize = 15;
                itemLabel.alignment = TextAnchor.MiddleLeft;
                // (no scrollbar: the sheet is tall enough for every choice)
                var scroll = template.GetComponent<ScrollRect>();
                if (scroll.verticalScrollbar != null) Object.DestroyImmediate(scroll.verticalScrollbar.gameObject);
                scroll.verticalScrollbar = null;
                var viewport = scroll.viewport;
                viewport.offsetMax = new Vector2(0, 0);
                viewport.GetComponent<Image>().sprite = null;
                return go;
            });
            e.InputField = Prefab(ElementsDir + "/InputField.prefab", () =>
            {
                // a typed-in field: a recessed well, typewriter letters etched in it
                var go = DefaultControls.CreateInputField(res);
                go.name = "InputField";
                var img = go.GetComponent<Image>();
                img.sprite = MetalBuilder.MetalSprite("well", 12);
                img.type = Image.Type.Sliced;
                img.color = Color.white;
                var field = go.GetComponent<InputField>();
                field.colors = MetalBuilder.ControlColors(Color.white);
                field.selectionColor = UiPalette.Amber.A(0.45f);
                field.caretColor = UiPalette.Amber;
                foreach (var t in go.GetComponentsInChildren<Text>(true))
                {
                    t.font = FontOf(Face.Mono);
                    t.fontSize = 15;
                    t.color = t.name == "Placeholder" ? UiPalette.EtchFaint : UiPalette.Etch;
                }
                return go;
            });

            e.Arc = Prefab(ElementsDir + "/Arc.prefab", () =>
            {
                // the arc's circle round the shape's pivot, the screen's middle (ArcShape draws it as a mesh)
                var root = R(null, "Arc", Center, Center, Vector2.zero, Vector2.zero);
                var arc = R(root, "Shape", Center, Center, Vector2.zero, Vector2.zero);
                var view = root.gameObject.AddComponent<ArcView>();
                view.Rotator = root;
                view.Shape = arc.gameObject.AddComponent<ArcShape>();
                view.Shape.raycastTarget = false;
                return root.gameObject;
            }).GetComponent<ArcView>();

            e.SuspicionMarker = Prefab(ElementsDir + "/SuspicionMarker.prefab", () =>
            {
                // Pivot at the bottom centre: the bar sits right over the robot, the "?" / "!" above the bar.
                var root = R(null, "SuspicionMarker", BottomLeft, BottomCenter, Vector2.zero, new Vector2(84, 48));
                var view = root.gameObject.AddComponent<SuspicionMarkerView>();
                view.Root = root;
                view.Bar = Bar(root, "Bar", BottomCenter, BottomCenter, Vector2.zero, new Vector2(70, 9), UiPalette.Rim.A(0.65f), UiPalette.MarkYellow, 2f);
                view.Icon = WorldTxt(R(root, "Icon", BottomCenter, BottomCenter, new Vector2(0, 10), new Vector2(40, 36)), "?", 30, TextAnchor.LowerCenter, Face.Caps, UiPalette.Caution);
                return root.gameObject;
            }).GetComponent<SuspicionMarkerView>();

            e.FriendRow = Prefab(ElementsDir + "/FriendLobbyRow.prefab", () =>
            {
                var root = R(null, "FriendLobbyRow", TopLeft, TopLeft, Vector2.zero, new Vector2(330, 34));
                MetalBuilder.Well(root);
                Fixed(root.GetComponent<Image>(), 34);
                var view = root.gameObject.AddComponent<FriendLobbyRowView>();
                view.Label = MetalBuilder.Etched(R(root, "Label", Left, Left, new Vector2(10, 0), new Vector2(200, 30)), "— · 1/4", 15, TextAnchor.MiddleLeft, Face.Bold);
                view.Join = Instance<Button>(e.Button, root, "Join");
                SetText(view.Join.GetComponentInChildren<Text>(), L("friends.join"));
                var jrt = (RectTransform)view.Join.transform;
                jrt.anchorMin = jrt.anchorMax = jrt.pivot = new Vector2(1, 0.5f);
                jrt.anchoredPosition = new Vector2(-4, 0);
                jrt.sizeDelta = new Vector2(100, 28);
                return root.gameObject;
            }).GetComponent<FriendLobbyRowView>();

            e.TeamRow = Prefab(ElementsDir + "/TeamRow.prefab", () =>
            {
                // a line of the roster plate: the name in the player's colour, then a state word or their traumas' icons
                var root = R(null, "TeamRow", TopRight, TopRight, Vector2.zero, new Vector2(230, 20));
                Fixed(root, 20);
                var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 6;
                h.childAlignment = TextAnchor.MiddleRight;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
                var view = root.gameObject.AddComponent<TeamRowView>();
                view.Name = MetalBuilder.Etched(R(root, "Name", Center, Center, Vector2.zero, Vector2.zero), "P1", 14, TextAnchor.MiddleRight, Face.Bold);
                view.Name.horizontalOverflow = HorizontalWrapMode.Overflow;
                view.State = MetalBuilder.Etched(R(root, "State", Center, Center, Vector2.zero, Vector2.zero), "", 13, TextAnchor.MiddleRight, Face.Sans, UiPalette.EtchSoft);
                view.State.horizontalOverflow = HorizontalWrapMode.Overflow;
                Image Mark(string name)
                {
                    var mark = Img(R(root, name, Center, Center, Vector2.zero, new Vector2(16, 16)), UiPalette.Alert, HudBuilder.Icon("status_" + name.ToLowerInvariant()));
                    mark.preserveAspect = true;
                    Fixed(mark, 16, 16);
                    mark.gameObject.SetActive(false);
                    return mark;
                }
                view.Legs = Mark("Legs");
                view.Lungs = Mark("Lungs");
                return root.gameObject;
            }).GetComponent<TeamRowView>();

            e.TaskRow = Prefab(ElementsDir + "/TaskRow.prefab", () =>
            {
                // a line of the task note: a checkbox in pen and the task in handwriting (a long one wraps, the row grows)
                var root = R(null, "TaskRow", TopLeft, TopLeft, Vector2.zero, new Vector2(240, 24));
                var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = 6;
                h.childAlignment = TextAnchor.UpperLeft;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = false;
                h.childForceExpandHeight = false;
                var view = root.gameObject.AddComponent<TaskRowView>();
                var boxHolder = R(root, "Check", Center, Center, Vector2.zero, new Vector2(20, 24));
                Fixed(boxHolder, 24, 20);
                view.Box = Img(R(boxHolder, "Box", Center, Center, new Vector2(0, 0), new Vector2(17, 17)), UiPalette.Pen, PaperSprite("checkbox"));
                view.Tick = Img(R(boxHolder, "Tick", Center, Center, new Vector2(3, 4), new Vector2(22, 22)), UiPalette.Pen, PaperSprite("tick"));
                view.Label = Ink(R(root, "Label", Center, Center, Vector2.zero, Vector2.zero), "—", 21, TextAnchor.MiddleLeft, Face.Hand, UiPalette.Pen);
                view.Label.lineSpacing = 0.85f;
                view.Label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                return root.gameObject;
            }).GetComponent<TaskRowView>();

            e.TeamMarker = Prefab(ElementsDir + "/TeamMarker.prefab", () =>
            {
                var root = R(null, "TeamMarker", BottomLeft, Center, Vector2.zero, Vector2.zero);
                var view = root.gameObject.AddComponent<TeamMarkerView>();
                view.Rect = root;
                var cross = R(root, "Cross", Center, Center, Vector2.zero, new Vector2(20, 20));
                view.Cross = cross.gameObject;
                view.CrossBars = new[]
                {
                    Img(R(cross, "Vertical", Center, Center, Vector2.zero, new Vector2(6, 20)), UiPalette.Danger),
                    Img(R(cross, "Horizontal", Center, Center, Vector2.zero, new Vector2(20, 6)), UiPalette.Danger),
                };
                foreach (var bar in view.CrossBars) bar.gameObject.AddComponent<Outline>().effectColor = UiPalette.Rim;
                view.Label = WorldTxt(R(root, "Label", Center, Center, new Vector2(0, -21), new Vector2(180, 18)), "P1", 13, TextAnchor.MiddleCenter);
                return root.gameObject;
            }).GetComponent<TeamMarkerView>();

            e.InventoryBlock = Prefab(ElementsDir + "/InventoryBlock.prefab", () =>
            {
                var root = R(null, "InventoryBlock", TopLeft, TopLeft, Vector2.zero, new Vector2(28, 28));
                var view = root.gameObject.AddComponent<InventoryBlockView>();
                view.Rect = root;
                view.Border = Img(root, Color.gray);
                view.Core = Img(Stretch(root, "Core", 3f), Color.white);
                return root.gameObject;
            }).GetComponent<InventoryBlockView>();

            e.CellHighlight = Prefab(ElementsDir + "/CellHighlight.prefab", () =>
                Img(R(null, "CellHighlight", TopLeft, TopLeft, Vector2.zero, new Vector2(InventoryUI.Cell - 2, InventoryUI.Cell - 2)), UiPalette.MarkGreen.A(0.45f)).gameObject)
                .GetComponent<Image>();

            e.ControlRow = Prefab(ElementsDir + "/ControlRow.prefab", () =>
            {
                // a line of the list: the action, a seam under it, the key on a metal key
                var root = R(null, "ControlRow", TopLeft, TopLeft, Vector2.zero, new Vector2(330, 26));
                Fixed(root, 26);
                var view = root.gameObject.AddComponent<ControlRowView>();
                view.Title = MetalBuilder.Etched(R(root, "Title", Left, Left, new Vector2(2, 0), new Vector2(218, 24)), "—", 14, TextAnchor.MiddleLeft, Face.Sans);
                view.Title.resizeTextForBestFit = true;
                view.Title.resizeTextMinSize = 10;
                view.Title.resizeTextMaxSize = 14;
                RuleLine(root, BottomLeft, BottomLeft, new Vector2(0, 0), 330, UiPalette.Seam);
                view.Key = Instance<Button>(e.Button, root, "Key");
                var krt = (RectTransform)view.Key.transform;
                krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(1, 0.5f);
                krt.anchoredPosition = new Vector2(0, 1);
                krt.sizeDelta = new Vector2(104, 22);
                view.KeyLabel = view.Key.GetComponentInChildren<Text>();
                view.KeyLabel.text = "E";
                view.KeyLabel.font = FontOf(Face.Mono);
                view.KeyLabel.resizeTextMaxSize = 13;
                view.KeyLabel.fontSize = 13;
                view.KeyBackground = view.Key.GetComponent<Image>();
                // The key's colour is set by the panel (normal / waiting / taken twice): the button only tints it.
                var colors = view.Key.colors;
                colors.normalColor = colors.selectedColor = Color.white;
                colors.highlightedColor = new Color(0.94f, 0.94f, 0.88f, 1f);
                colors.pressedColor = new Color(0.82f, 0.82f, 0.78f, 1f);
                colors.disabledColor = new Color(1f, 1f, 1f, 0.7f);
                view.Key.colors = colors;
                return root.gameObject;
            }).GetComponent<ControlRowView>();

            e.MapRect = Prefab(ElementsDir + "/MapRect.prefab", () =>
            {
                // Anchored at the map's origin, pivot bottom-left: position = corner, size = extent (set by MapView).
                var rt = R(null, "MapRect", Center, BottomLeft, Vector2.zero, new Vector2(10, 10));
                return Img(rt, Color.white).gameObject;
            }).GetComponent<Image>();

            e.MapIcon = Prefab(ElementsDir + "/MapIcon.prefab", () =>
            {
                var root = R(null, "MapIcon", Center, Center, Vector2.zero, Vector2.zero);
                var view = root.gameObject.AddComponent<MapIconView>();
                view.Rect = root;
                view.Arrow = Img(R(root, "Arrow", Center, Center, Vector2.zero, new Vector2(15, 15)), Color.white, S("MapArrow"));
                view.Dot = Img(R(root, "Dot", Center, Center, Vector2.zero, new Vector2(9, 9)), Color.white, S("Disc"));
                var diamond = R(root, "Diamond", Center, Center, Vector2.zero, new Vector2(9, 9));
                diamond.localEulerAngles = new Vector3(0, 0, 45);
                view.Diamond = Img(diamond, Color.white);
                // the marks are highlighter colours on paper: an ink rim keeps the pale ones (yellow, light blue) in sight
                foreach (var mark in new Graphic[] { view.Dot, view.Diamond })
                {
                    var rim = mark.gameObject.AddComponent<Outline>();
                    rim.effectColor = UiPalette.Ink.A(0.75f);
                    rim.effectDistance = new Vector2(1f, -1f);
                }
                // a robot or a device on the map terminal: the picture of its kind (MapView.KindIcons)
                view.Glyph = Img(R(root, "Glyph", Center, Center, Vector2.zero, new Vector2(18, 18)), Color.white, HudBuilder.Icon("robot_guard"));
                view.Glyph.preserveAspect = true;
                view.Label = MetalBuilder.Etched(R(root, "Label", Center, Center, new Vector2(0, -14), new Vector2(160, 16)), "P1", 12, TextAnchor.MiddleCenter, Face.Bold);
                view.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
                return root.gameObject;
            }).GetComponent<MapIconView>();

            e.Callout = Prefab(ElementsDir + "/CalloutMarker.prefab", () =>
            {
                var root = R(null, "CalloutMarker", BottomLeft, Center, Vector2.zero, Vector2.zero);
                var view = root.gameObject.AddComponent<CalloutMarkerView>();
                view.Rect = root;
                var diamond = R(root, "Diamond", Center, Center, Vector2.zero, new Vector2(13, 13));
                diamond.localEulerAngles = new Vector3(0, 0, 45);
                view.Diamond = Img(diamond, Color.white);
                diamond.gameObject.AddComponent<Outline>().effectColor = UiPalette.Rim;
                Img(R(diamond, "Hole", Center, Center, Vector2.zero, new Vector2(5, 5)), UiPalette.Rim.A(0.6f));
                view.Ring = Img(R(root, "Ring", Center, Center, Vector2.zero, new Vector2(30, 30)), Color.white, S("Ring"));
                view.Label = WorldTxt(R(root, "Label", Center, Center, new Vector2(0, 17), new Vector2(220, 18)), "12", 13, TextAnchor.MiddleCenter);
                return root.gameObject;
            }).GetComponent<CalloutMarkerView>();

            e.RouteSign = Prefab(ElementsDir + "/RouteSign.prefab", () =>
            {
                // A world-space notice by a sewer tunnel, on its stand (Level/Sewer/RouteSignStand): a typed sheet with a
                // coloured border the presenter sets (chosen, voted for, plain) and only what tells the ways apart at a glance
                // — the house kind's icon, the kind in big letters, the fuel the way costs with the fuel drop on the right;
                // a status line (countdown, everyone in, who stands there) under the name only while there is one.
                const float w = 360f, h = 66f;
                var go = new GameObject("RouteSign", typeof(RectTransform));
                var canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
                var rt = (RectTransform)go.transform;
                rt.sizeDelta = new Vector2(w, h);
                rt.localScale = Vector3.one * 0.0068f; // ~2.6 x 0.95 m: readable from the middle of the hall
                var view = go.AddComponent<RouteSignView>();
                view.Group = go.AddComponent<CanvasGroup>();
                view.Frame = Img(Stretch(go.transform, "Frame"), UiPalette.PaperShade);
                Img(Stretch(view.Frame.rectTransform, "Back", 4f), UiPalette.PaperDim, SheetSprite).type = Image.Type.Sliced;
                const float ix = 64f, fuelW = 96f;
                view.KindIcon = Img(R(go.transform, "KindIcon", Left, Left, new Vector2(10, 0), new Vector2(46, 46)), Color.white, HudBuilder.Icon("house_office"));
                view.KindIcon.preserveAspect = true;
                view.KindIcons = new[] { "house_office", "house_business", "house_datacenter", "house_warehouse", "house_hq", "house_hospital", "house_garage", "house_apartments", "house_abandoned", "house_testrooms" }
                    .Select(n => HudBuilder.Icon(n)).ToArray();
                if (view.KindIcons.Length != System.Enum.GetValues(typeof(Stealth.Level.HouseKind)).Length)
                    throw new System.InvalidOperationException("RouteSign: one icon per HouseKind");
                // the fuel on the right: the number, then the drop (as on the house card of the HUD)
                view.FuelIcon = Img(R(go.transform, "FuelIcon", Right, Right, new Vector2(-10, 0), new Vector2(28, 28)), UiPalette.MarkOrange, HudBuilder.Icon("ret_fuel"));
                view.FuelIcon.preserveAspect = true;
                view.Fuel = Ink(R(go.transform, "Fuel", Right, Right, new Vector2(-42, 0), new Vector2(fuelW - 36, 44)), "0", 34, TextAnchor.MiddleRight, Face.Mono);
                view.Fuel.horizontalOverflow = HorizontalWrapMode.Overflow;
                float tw = w - ix - fuelW - 8;
                view.TitleAlone = 0f;
                view.TitleOverStatus = 11f;
                view.Title = Ink(R(go.transform, "Title", Left, Left, new Vector2(ix, view.TitleAlone), new Vector2(tw, 36)), "—", 30, TextAnchor.MiddleLeft, Face.Bold);
                view.Title.horizontalOverflow = HorizontalWrapMode.Overflow; // one line: RouteSignView.Show shrinks a long name
                view.TitleSize = 30;
                view.Votes = Ink(R(go.transform, "Votes", BottomLeft, BottomLeft, new Vector2(ix, 4), new Vector2(tw, 20)), "", 15, TextAnchor.MiddleLeft, Face.Bold, UiPalette.Stamp);
                view.Votes.resizeTextForBestFit = true;
                view.Votes.resizeTextMinSize = 10;
                view.Votes.resizeTextMaxSize = 15;
                view.Votes.enabled = false;
                // over everything: as dark as the tunnel where it hangs (RouteSignView.Update)
                view.Shade = Img(Stretch(go.transform, "Shade"), new Color(0f, 0f, 0f, 0f));
                view.Shade.raycastTarget = false;
                SetLayerRecursive(go, Stealth.Level.LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
                return go;
            }).GetComponent<RouteSignView>();

            e.DialNumber = Prefab(ElementsDir + "/DialNumber.prefab", () =>
                MetalBuilder.Etched(R(null, "DialNumber", Center, Center, Vector2.zero, new Vector2(40, 22)), "0", 16, TextAnchor.MiddleCenter, Face.Mono).gameObject)
                .GetComponent<Text>();
            e.DialTick = Prefab(ElementsDir + "/DialTick.prefab", () =>
                Img(R(null, "DialTick", Center, Center, Vector2.zero, new Vector2(2, 10)), UiPalette.Etch).gameObject).GetComponent<Image>();

            e.ControlGroup = Prefab(ElementsDir + "/ControlGroup.prefab", () =>
            {
                var t = MetalBuilder.Etched(R(null, "ControlGroup", TopLeft, TopLeft, Vector2.zero, new Vector2(330, 26)), "—", 15, TextAnchor.LowerLeft, Face.Caps, UiPalette.Amber);
                Fixed(t, 30);
                return t.gameObject;
            }).GetComponent<Text>();
            return e;
        }

        /// <summary>
        /// A map: a blueprint (on a steel plate unless it follows the player on the tablet) with a clipped viewport; inside, a
        /// pivot and the content in metres with a layer of rectangles (the plan, drawn in white lines on the blue by MapView)
        /// and a layer of icons. Its own canvas: redrawing the map does not rebuild the HUD.
        /// </summary>
        internal static MapView BuildMap(UiElements e, Transform parent, string name, bool follow, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, float scale)
        {
            var root = R(parent, name, anchor, pivot, pos, size);
            root.gameObject.AddComponent<Canvas>();
            if (follow) Img(root, UiPalette.Blueprint);
            else
            {
                MetalBuilder.Plate(root);
                Img(Stretch(root, "Sheet", 11f), UiPalette.Blueprint).raycastTarget = false;
            }
            var view = root.gameObject.AddComponent<MapView>();
            view.FollowPlayer = follow;
            view.Scale = scale;
            float captionH = follow ? 0f : 36f;
            var viewport = Stretch(root, "Viewport", follow ? 4f : 10f);
            viewport.offsetMax = new Vector2(follow ? -4f : -14f, (follow ? -4f : -14f) - captionH);
            if (!follow) viewport.offsetMin = new Vector2(14f, 14f);
            viewport.gameObject.AddComponent<RectMask2D>();
            if (!follow)
            {
                var grid = Img(Stretch(viewport, "Graph"), UiPalette.Glow.A(0.22f), MetalBuilder.MetalSprite("grid"));
                grid.type = Image.Type.Tiled;
            }
            view.Viewport = viewport;
            view.Pivot = R(viewport, "Pivot", Center, Center, Vector2.zero, Vector2.zero);
            view.Content = R(view.Pivot, "Content", Center, Center, Vector2.zero, Vector2.zero);
            view.RectLayer = R(view.Content, "Rects", Center, Center, Vector2.zero, Vector2.zero);
            view.IconLayer = R(view.Content, "Icons", Center, Center, Vector2.zero, Vector2.zero);
            view.RectPrefab = e.MapRect;
            view.IconPrefab = e.MapIcon;
            view.KindIcons = RobotKindIcons();
            view.StairsUp = HudBuilder.Icon("stairs_up");
            view.StairsDown = HudBuilder.Icon("stairs_down");
            if (follow)
                view.Caption = MetalBuilder.Etched(R(root, "Caption", TopLeft, TopLeft, new Vector2(6, -2), new Vector2(120, 18)), "1", 12, TextAnchor.MiddleLeft, Face.Bold, UiPalette.EtchSoft);
            else
            {
                view.Caption = MetalBuilder.Etched(R(root, "Caption", TopLeft, TopLeft, new Vector2(18, -12), new Vector2(size.x - 40, 30)), "1", 18, TextAnchor.LowerLeft, Face.Caps);
                MetalBuilder.Rule(root, TopLeft, TopLeft, new Vector2(16, -44), size.x - 32, UiPalette.Glow.A(0.6f));
            }
            return view;
        }

        /// <summary>
        /// The pictures of the robots and devices by kind number (<see cref="Stealth.Level.RobotKind"/>, Tools/Art/generate_icons.py
        /// robot_*): <see cref="Stealth.Level.RobotRoster.KindCount"/> slots, the numbers no robot has any more empty — the
        /// readers index it by (int)kind.
        /// </summary>
        internal static Sprite[] RobotKindIcons()
        {
            var icons = new Sprite[Stealth.Level.RobotRoster.KindCount];
            foreach (var k in Stealth.Level.RobotRoster.Kinds) icons[(int)k] = HudBuilder.Icon("robot_" + k.ToString().ToLowerInvariant());
            return icons;
        }

        /// <summary>A plain bar over the world: a dark track, the fill (pivot left, stretched by anchorMax.x).</summary>
        internal static BarView Bar(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color background, Color fill, float inset)
        {
            var rt = R(parent, name, anchor, pivot, pos, size);
            Img(rt, background);
            var area = Stretch(rt, "Area", inset);
            var f = Stretch(area, "Fill");
            f.anchorMax = new Vector2(0.5f, 1f);
            var view = rt.gameObject.AddComponent<BarView>();
            view.Fill = f;
            view.FillImage = Img(f, fill);
            return view;
        }

        /// <summary>A UI picture from <c>Art/Sprites/UI</c> as a sprite.</summary>
        internal static Sprite UiSprite(string name)
        {
            var path = $"{SpritesDir}/UI/{name}.png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            {
                Debug.LogWarning($"[Builder] {path} missing");
                return null;
            }
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

    }
}
