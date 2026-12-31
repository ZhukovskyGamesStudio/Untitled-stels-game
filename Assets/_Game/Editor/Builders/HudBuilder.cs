using Stealth.Game;
using Stealth.Items;
using Stealth.UI;
using Stealth.Vehicles;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.CheatPanelBuilder;
using static Stealth.EditorTools.MinigameBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The HUD prefab (UI/HUD) in the paper look: small cards in the corners (the house and its fuel, the clock as a time
    /// card, the task list on a sticky note, the status card, the roster), the reticle and the markers straight over the
    /// world, the key hints as paper keys with a slip each, rubber stamps for the big moments.
    /// </summary>
    public static class HudBuilder
    {
        const string IconsDir = SpritesDir + "/Icons";

        /// <summary>The radios' pictures, one per <see cref="Audio.RadioKind"/>.</summary>
        internal static Sprite[] RadioIcons()
        {
            var icons = new Sprite[Audio.RadioRules.Count];
            for (int i = 0; i < icons.Length; i++) icons[i] = Icon("radio_" + ((Audio.RadioKind)i).ToString().ToLowerInvariant());
            return icons;
        }

        /// <summary>A PNG from <c>Art/Sprites/Icons</c> (drawn by Tools/Art/generate_icons.py) as a sprite.</summary>
        internal static Sprite Icon(string name, Vector4 border = default)
        {
            var path = $"{IconsDir}/{name}.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new System.IO.FileNotFoundException($"{path}: run python Tools/Art/generate_icons.py");
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Clamp
                || importer.spriteBorder != border || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static readonly string[] ReticleIconNames =
        {
            null, "ret_hand", "ret_lock", "ret_key", "ret_hack", "ret_revive", "ret_heal", "ret_search", "ret_seat",
            "ret_fuel", "ret_terminal", "ret_craft", "ret_lever", "ret_safe", "ret_crate", "ret_door", "ret_vent",
        };

        /// <summary>A key cap: a small raised steel key (9-sliced, grows with the key's name, etched in PT Mono), or a little mouse instead.</summary>
        static KeyCapView KeyCap(Transform parent, string name)
        {
            var root = R(parent, name, UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(24, 24));
            var view = root.gameObject.AddComponent<KeyCapView>();
            var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            var cap = R(root, "Cap", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(24, 24));
            view.Cap = MetalBuilder.KeyCapFace(cap);
            var ch = cap.gameObject.AddComponent<HorizontalLayoutGroup>();
            ch.padding = new RectOffset(7, 7, 1, 3);
            ch.childAlignment = TextAnchor.MiddleCenter;
            ch.childControlWidth = ch.childControlHeight = true;
            ch.childForceExpandWidth = ch.childForceExpandHeight = false; // or the cap reports itself flexible and stretches
            var cle = cap.gameObject.AddComponent<LayoutElement>();
            cle.minWidth = 24;
            cle.minHeight = cle.preferredHeight = 24;
            view.Key = MetalBuilder.Etched(R(cap, "Key", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero), "E", 13, TextAnchor.MiddleCenter, Face.Mono);
            view.Key.horizontalOverflow = HorizontalWrapMode.Overflow;

            var mouse = R(root, "Mouse", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(24, 24));
            view.Mouse = Img(mouse, Color.white, Icon("mouse_lmb"));
            var mle = mouse.gameObject.AddComponent<LayoutElement>();
            mle.minWidth = mle.preferredWidth = 24;
            mle.minHeight = mle.preferredHeight = 24;
            mouse.gameObject.SetActive(false);
            view.Lmb = Icon("mouse_lmb");
            view.Rmb = Icon("mouse_rmb");
            view.Mmb = Icon("mouse_mmb");
            view.Wheel = Icon("mouse_wheel");
            return view;
        }

        /// <summary>One line of the hint stack: [key][key] and the word on a dark steel slip, right-aligned.</summary>
        static GameObject BuildHintRow()
        {
            var root = R(null, "HintRow", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(200, 26));
            var view = root.gameObject.AddComponent<HintView>();
            view.Group = root.gameObject.AddComponent<CanvasGroup>();
            view.Group.blocksRaycasts = false;
            view.Group.interactable = false;
            var h = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4;
            h.childAlignment = TextAnchor.MiddleRight;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            // the row is as wide as the stack (the stack sizes it): its content sits at the right edge
            view.First = KeyCap(root, "Key1");
            view.Second = KeyCap(root, "Key2");
            var tag = R(root, "Tag", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            MetalBuilder.Well(tag).color = Color.white.A(0.9f);
            var th = tag.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.padding = new RectOffset(9, 9, 3, 3);
            th.childControlWidth = th.childControlHeight = true;
            th.childForceExpandWidth = th.childForceExpandHeight = false;
            view.Label = MetalBuilder.Etched(R(tag, "Label", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero), "—", 14, TextAnchor.MiddleLeft, Face.Sans);
            view.Label.horizontalOverflow = HorizontalWrapMode.Overflow;
            var lle = view.Label.gameObject.AddComponent<LayoutElement>();
            lle.minHeight = 19;
            return root.gameObject;
        }

        /// <summary>
        /// The house's clock plate under the fuel (HudClock): the time in the house, the time until the awareness is full (when
        /// armed guards come in) by a guard's picture, the awareness meter — a row of segments with marks where its stages
        /// begin, its percent over it; the plate reddens stage by stage (UiPalette.HeatSteel).
        /// </summary>
        static void BuildHouseClock(GameHUD hud, Transform column)
        {
            const float w = 300f;
            var panel = R(column, "HouseClock", TopLeft, TopLeft, Vector2.zero, new Vector2(w, 100));
            hud.ClockPanel = MetalBuilder.Plate(panel);
            // the time in the house on the left, the time until the awareness is full (the armed guards) on the right
            Img(R(panel, "ClockIcon", TopLeft, TopLeft, new Vector2(14, -11), new Vector2(24, 24)), UiPalette.Amber, Icon("hud_clock")).preserveAspect = true;
            hud.HouseTime = MetalBuilder.Etched(R(panel, "Time", TopLeft, TopLeft, new Vector2(46, -8), new Vector2(110, 30)), "0:00", 26, TextAnchor.MiddleLeft, Face.Mono);
            Img(R(panel, "Guard", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-86, -13), new Vector2(22, 22)), UiPalette.Alert, Icon("robot_guard")).preserveAspect = true;
            hud.ClockNext = MetalBuilder.Etched(R(panel, "Next", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16, -8), new Vector2(66, 30)), "3:00", 20, TextAnchor.MiddleRight, Face.Mono, UiPalette.Amber);
            MetalBuilder.Caption(R(panel, "Caption", TopLeft, TopLeft, new Vector2(16, -40), new Vector2(180, 20)), L("hud.awareness_caption"), 15);
            hud.ClockTime = MetalBuilder.Etched(R(panel, "Percent", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16, -40), new Vector2(80, 20)), "0%", 15, TextAnchor.MiddleRight, Face.Mono, UiPalette.Etch);
            // the danger zone the player stands in: an old filament bulb bolted on the plate's left edge, lit in the zone's
            // colour (HudClock tints and shows its light; outside the house the bulb is dark)
            var lamp = R(panel, "ZoneLamp", Left, Center, new Vector2(2, 12), new Vector2(37, 71)); // (its collar above the meter)
            Img(lamp, Color.white, MetalBuilder.MetalSprite("lamp", 0));
            hud.ZoneTab = Img(R(lamp, "Light", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(37, 71)), UiPalette.MarkGreen, MetalBuilder.MetalSprite("lamp_glow", 0));
            // the meter: red-rimmed segments, so the empty ones read too (the reference's hostility row)
            hud.AwarenessCells = MetalBuilder.Segments(panel, "Meter", BottomLeft, BottomLeft, new Vector2(14, 13), new Vector2(w - 28, 26), 12, UiPalette.Alert.A(0.8f));
            var meter = (RectTransform)hud.AwarenessCells[0].transform.parent;
            // its scale: where the awareness stages begin, a small amber notch on the meter's top and bottom edges in the
            // gap between two segments (HudClock places them, HouseClockRules.StageTicks snapped to the gaps; the rest hidden)
            hud.ClockTicks = Enumerable.Range(0, 8).Select(i =>
            {
                var tick = new GameObject($"Tick{i}", typeof(RectTransform)).GetComponent<RectTransform>();
                tick.SetParent(meter, false);
                tick.anchorMin = new Vector2((i + 1) / 9f, 0f);
                tick.anchorMax = new Vector2((i + 1) / 9f, 1f);
                tick.pivot = new Vector2(0.5f, 0.5f);
                tick.sizeDelta = new Vector2(3f, 8f);
                tick.anchoredPosition = Vector2.zero;
                Img(R(tick, "Top", UIBuilder.TopCenter, UIBuilder.TopCenter, Vector2.zero, new Vector2(3f, 6f)), UiPalette.Amber);
                Img(R(tick, "Bottom", UIBuilder.BottomCenter, UIBuilder.BottomCenter, Vector2.zero, new Vector2(3f, 6f)), UiPalette.Amber);
                return tick;
            }).ToArray();
            panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// The tablet's screen: a world-space canvas with a minimap (what the team has seen, following the player) that
        /// <see cref="GameHUD"/> lays on the screen of the tablet model in the hand (detached from the HUD on start). On the
        /// WorldText layer: drawn after the style filter, readable in every style.
        /// </summary>
        static void BuildTabletScreen(UiElements e, GameHUD hud, Transform root)
        {
            var screen = R(root, "TabletScreen", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(GameHUD.TabletScreenWidth, 260));
            // (its world-space mode is set by GameHUD once detached: a nested canvas's renderMode is its root's — set here, it
            // turned the whole HUD into a world-space canvas)
            screen.gameObject.AddComponent<Canvas>();
            screen.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var map = BuildMap(e, screen, "Map", true, UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(GameHUD.TabletScreenWidth, 260), 5f);
            var mr = (RectTransform)map.transform;
            mr.anchorMin = Vector2.zero;
            mr.anchorMax = Vector2.one;
            mr.offsetMin = mr.offsetMax = Vector2.zero;
            map.GetComponent<Image>().color = UiPalette.PaperDim;
            hud.TabletScreen = screen;
            hud.TabletMap = map;
            SetLayerRecursive(screen.gameObject, Stealth.Level.LevelMetrics.WorldTextLayer);
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// The terminals' monitors (<see cref="TerminalScreens"/>, detached into the world on start like the tablet's screen):
        /// a canvas per floor of a map terminal with its map (the whole house, north-up), and the hacking terminal's list —
        /// a form with the title and the charges and its rows (kind icon, name, state, the hold's highlighter fill), copies of a
        /// hidden row. Each is <see cref="TerminalScreens.ScreenWidth"/> units wide, the shape of a monitor's screen; on the
        /// WorldText layer: drawn after the style filter, readable in every style.
        /// </summary>
        static void BuildTerminalScreens(UiElements e, Transform root)
        {
            const float w = TerminalScreens.ScreenWidth, h = 314f; // (a console monitor's screen: 0.50 x 0.29 m)
            var holder = R(root, "TerminalScreens", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            var screens = holder.gameObject.AddComponent<TerminalScreens>();
            RectTransform Screen(string name)
            {
                var screen = R(holder, name, UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(w, h));
                // (its world-space mode is set once detached: a nested canvas's renderMode is its root's)
                screen.gameObject.AddComponent<Canvas>();
                screen.gameObject.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
                return screen;
            }
            screens.MapScreens = new RectTransform[Stealth.Level.MonitorRules.MaxMapFloors];
            screens.Maps = new MapView[Stealth.Level.MonitorRules.MaxMapFloors];
            for (int i = 0; i < screens.MapScreens.Length; i++)
            {
                var screen = Screen($"MapScreen{i}");
                var map = BuildMap(e, screen, "Map", false, UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(w, h), 1f);
                var mr = (RectTransform)map.transform;
                mr.anchorMin = Vector2.zero;
                mr.anchorMax = Vector2.one;
                mr.offsetMin = mr.offsetMax = Vector2.zero;
                screens.MapScreens[i] = screen;
                screens.Maps[i] = map;
                SetLayerRecursive(screen.gameObject, Stealth.Level.LevelMetrics.WorldTextLayer);
                screen.gameObject.SetActive(false);
            }
            ScreensBuilder.MapCameraFor(holder, screens); // (the maps are photographed into the screens' own textures, not laid on them)

            const float rowH = 26f, head = 42f;
            var hack = Screen("HackScreen");
            MetalBuilder.Well(hack);
            screens.HackTitle = MetalBuilder.Etched(R(hack, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -4), new Vector2(w - 28, 30)), "—", 19, TextAnchor.LowerCenter, Face.Caps);
            MetalBuilder.Rule(hack, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -head + 6), w - 28, UiPalette.Glow.A(0.6f));
            screens.HackRowsShown = Mathf.FloorToInt((h - head - 10f) / rowH);
            var rows = R(hack, "Rows", TopLeft, TopLeft, new Vector2(12, -head), new Vector2(w - 28, screens.HackRowsShown * rowH));
            var layout = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 2f;
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            screens.HackRows = rows;
            var row = R(rows, "Row", TopLeft, TopLeft, Vector2.zero, new Vector2(w - 28, rowH - 2));
            var view = row.gameObject.AddComponent<HackRowView>();
            view.Back = Sliced(Img(row, Color.clear, HighlightSprite));
            var fill = Stretch(row, "Fill");
            fill.anchorMax = new Vector2(0f, 1f);
            view.Fill = Sliced(Img(fill, UiPalette.Ready.A(0.3f), HighlightSprite));
            view.Icon = Img(R(row, "Icon", Left, Left, new Vector2(6, 0), new Vector2(20, 20)), Color.white);
            view.Icon.preserveAspect = true;
            view.Name = MetalBuilder.Etched(R(row, "Name", Left, Left, new Vector2(34, 0), new Vector2(330, rowH - 2)), "—", 15, TextAnchor.MiddleLeft, Face.Sans);
            view.State = MetalBuilder.Etched(R(row, "State", Right, Right, new Vector2(-8, 0), new Vector2(120, rowH - 2)), "", 14, TextAnchor.MiddleRight, Face.Mono);
            MetalBuilder.Rule(row, BottomLeft, BottomLeft, new Vector2(0, -1), w - 28, UiPalette.Seam, 1f);
            row.gameObject.SetActive(false);
            screens.HackRowTemplate = view;
            screens.HackKindPictures = RobotKindIcons();
            screens.HackScreen = hack;
            SetLayerRecursive(hack.gameObject, Stealth.Level.LevelMetrics.WorldTextLayer);
            hack.gameObject.SetActive(false);
        }

        /// <summary>The team is up in the house and its clock starts: a big red stencil badge on a steel plate across the screen (fades in and out).</summary>
        static void BuildEntryBanner(GameHUD hud, Transform root)
        {
            var band = R(root, "EntryBanner", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 110), new Vector2(880, 160));
            hud.EntryBanner = band.gameObject.AddComponent<CanvasGroup>();
            hud.EntryBanner.blocksRaycasts = false;
            hud.EntryBanner.interactable = false;
            var card = R(band, "Card", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(880, 160));
            MetalBuilder.Plate(card);
            hud.EntryTitle = MetalBuilder.Badge(card, "Stamp", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 0), new Vector2(800, 104), L("hud.entry.title"), 62, -1.5f);
            hud.EntrySub = MetalBuilder.Etched(R(card, "Sub", BottomCenter, BottomCenter, new Vector2(0, 6), new Vector2(800, 24)), "", 18, TextAnchor.MiddleCenter, Face.Sans, UiPalette.EtchSoft);
            hud.EntrySub.gameObject.SetActive(false); // the notice is the stamp alone
            band.gameObject.SetActive(false);
        }

        /// <summary>
        /// The drive's report (prefab UI/DriveReport): the last house's titles — a row per player with their title in amber
        /// capitals on a steel plate — on a world-space canvas the HUD lays on the car's windscreen from outside, one for the
        /// team. The van's own screens show the same (prefab UI/DriveScreen): dark glass instead of the plate, bigger letters.
        /// Its second page is the run's map (<see cref="BuildRouteBoard"/>).
        /// </summary>
        static void BuildStatsPanel(GameHUD hud, Transform root)
        {
            hud.DriveReportPrefab = Prefab(UiPrefabsDir + "/DriveReport.prefab", () => BuildDriveReport("DriveReport", false)).GetComponent<DriveReportView>();
            hud.DriveScreenPrefab = Prefab(UiPrefabsDir + "/DriveScreen.prefab", () => BuildDriveReport("DriveScreen", true)).GetComponent<DriveReportView>();
        }

        static GameObject BuildDriveReport(string name, bool screen)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            go.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(760, 446);
            rt.localScale = Vector3.one * 0.0015f; // ~1.15 x 0.68 m: it lies on the windscreen (the HUD sizes it: DriveReportView.PlaceBefore, PlaceOn)
            var report = go.AddComponent<DriveReportView>();
            var panel = R(go.transform, "HouseStats", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(760, 446));
            report.Panel = panel.gameObject;
            // (a screen is read from across the car, and the small one on the dash from the seats behind it: bigger letters)
            int S(int plate, int glass) => screen ? glass : plate;
            if (screen) Img(Stretch(panel, "Glass"), UiPalette.ScreenDark);
            else MetalBuilder.Plate(panel);
            var results = Stretch(panel, "Results");
            report.Results = results.gameObject;
            report.Header = MetalBuilder.Etched(R(results, "Header", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -16), new Vector2(720, 36)), "—", S(26, 30), TextAnchor.LowerCenter, Face.Caps);
            MetalBuilder.Rule(results, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -58), 712, UiPalette.Amber.A(0.7f));
            report.Rows = new StatsRowView[Stealth.Game.LobbyState.MaxPlayers];
            for (int i = 0; i < report.Rows.Length; i++)
            {
                var row = R(results, $"Row{i}", UIBuilder.TopCenter, UIBuilder.TopCenter, DriveReportView.RowAt(i), new Vector2(712, 86));
                var view = row.gameObject.AddComponent<StatsRowView>();
                view.Bar = Img(R(row, "Bar", Left, Left, new Vector2(0, 0), new Vector2(7, 70)), Color.white);
                view.Name = MetalBuilder.Etched(R(row, "Name", TopLeft, TopLeft, new Vector2(18, -6), new Vector2(230, 26)), "Name", S(18, 24), TextAnchor.MiddleLeft, Face.Bold);
                view.Numbers = MetalBuilder.Etched(R(row, "Numbers", BottomLeft, BottomLeft, new Vector2(18, 8), new Vector2(234, 44)), "—", S(13, 14), TextAnchor.LowerLeft, Face.Sans, UiPalette.EtchSoft);
                view.Title = MetalBuilder.Etched(R(row, "Title", TopLeft, TopLeft, new Vector2(262, 0), new Vector2(450, 44)), "—", S(30, 36), TextAnchor.MiddleLeft, Face.Caps, UiPalette.Amber);
                view.Title.horizontalOverflow = HorizontalWrapMode.Overflow;
                view.Did = MetalBuilder.Etched(R(row, "Did", BottomLeft, BottomLeft, new Vector2(262, 10), new Vector2(450, 26)), "—", S(15, 20), TextAnchor.MiddleLeft, Face.Sans, UiPalette.EtchSoft);
                if (i < report.Rows.Length - 1) MetalBuilder.Rule(row, BottomCenter, BottomCenter, new Vector2(0, -3), 712);
                report.Rows[i] = view;
            }
            report.Map = BuildRouteBoard(panel, S(26, 30));
            panel.gameObject.SetActive(false);
            SetLayerRecursive(go, Stealth.Level.LevelMetrics.WorldTextLayer); // drawn after the style filter: readable in every style
            return go;
        }

        /// <summary>The report's second page: the run's map (<see cref="RouteBoardView"/>), the place the car goes to over it.</summary>
        static RouteBoardView BuildRouteBoard(RectTransform panel, int title)
        {
            var page = Stretch(panel, "Map");
            var view = page.gameObject.AddComponent<RouteBoardView>();
            view.Title = MetalBuilder.Etched(R(page, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -16), new Vector2(720, 36)), "—", title, TextAnchor.LowerCenter, Face.Caps, UiPalette.Amber);
            MetalBuilder.Rule(page, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -58), 712, UiPalette.Amber.A(0.7f));
            view.Area = R(page, "Area", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -66), new Vector2(732, 368));
            view.Ways = Stretch(view.Area, "Ways");
            view.Stops = Stretch(view.Area, "Stops");
            Image Piece(RectTransform under, string name, Vector2 size, Color color, Sprite sprite)
            {
                var image = Img(R(under, name, TopLeft, UIBuilder.Center, Vector2.zero, size), color, sprite);
                image.preserveAspect = sprite != null;
                return image;
            }
            view.WayPrefab = Piece(view.Ways, "Way", new Vector2(10, 2.5f), UiPalette.EtchFaint, null);
            view.WayPrefab.gameObject.SetActive(false);
            view.StopPrefab = Piece(view.Stops, "Stop", new Vector2(27, 27), UiPalette.EtchSoft, Icon("house_office"));
            view.StopPrefab.gameObject.SetActive(false);
            var moving = Stretch(view.Area, "Moving");
            moving.gameObject.AddComponent<Canvas>(); // (what moves is drawn apart from the map: that is not put together anew every frame)
            view.Driven = Piece(moving, "Driven", new Vector2(10, 5), UiPalette.Amber, null).rectTransform;
            view.Car = Piece(moving, "Car", new Vector2(38, 38), UiPalette.Etch, Icon("route_car")).rectTransform;
            view.KindIcons = UIBuilder.HouseKindIcons();
            view.CampIcon = Icon("house_camp");
            page.gameObject.SetActive(false);
            return view;
        }

        /// <summary>
        /// The camp's start screen: a steel plate per player under their figure on its spot (name; the local player's own:
        /// the character they come as with arrows; a teammate's: «choosing…»), a title and the button into the camp. Outside
        /// the HUD's content (it fades out).
        /// </summary>
        static void BuildStartScreen(UiElements e, Transform root)
        {
            // the presenter sits on an always-active holder: it switches its child on and off (switching itself off, its
            // Update never ran again — the screen never showed)
            var holder = Stretch(root, "StartScreen");
            // its own canvas with a raycaster: the HUD's takes no clicks (like the cheat panel)
            holder.gameObject.AddComponent<Canvas>();
            holder.gameObject.AddComponent<GraphicRaycaster>();
            var view = holder.gameObject.AddComponent<StartScreen>();
            var screen = Stretch(holder, "Screen");
            view.Root = screen.gameObject;
            view.Canvas = (RectTransform)root;
            var title = MetalBuilder.Etched(R(screen, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -24), new Vector2(900, 40)), L("start.title"), 28, TextAnchor.MiddleCenter, Face.Caps);
            MetalBuilder.Slip(title, true, new Vector2(18, 6));
            var layer = R(screen, "Slots", BottomLeft, BottomLeft, Vector2.zero, Vector2.zero);
            view.Slots = new StartSlotView[Stealth.Game.LobbyState.MaxPlayers];
            for (int i = 0; i < view.Slots.Length; i++)
            {
                var col = R(layer, $"Slot{i}", BottomLeft, UIBuilder.TopCenter, new Vector2(110 + i * 212, 300), new Vector2(204, 96));
                var slot = col.gameObject.AddComponent<StartSlotView>();
                slot.Rect = col;
                MetalBuilder.Plate(col);
                slot.Name = MetalBuilder.Etched(R(col, "Name", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -12), new Vector2(170, 24)), "Player", 17, TextAnchor.MiddleCenter, Face.Bold);
                MetalBuilder.Rule(col, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -38), 160);
                // the character the local player comes as (their own card only): its name between arrows
                slot.LookName = MetalBuilder.Etched(R(col, "LookName", UIBuilder.TopCenter, UIBuilder.Center, new Vector2(-2, -62), new Vector2(124, 22)), "—", 15, TextAnchor.MiddleCenter, Face.Caps, UiPalette.Amber);
                slot.LookName.resizeTextForBestFit = true;
                slot.LookName.resizeTextMinSize = 10;
                slot.LookName.resizeTextMaxSize = 15;
                slot.LookPrev = Arrow(e, col, "LookPrev", new Vector2(-76, -62), "arrow_left");
                slot.LookNext = Arrow(e, col, "LookNext", new Vector2(72, -62), "arrow_right");
                // a teammate's card: still choosing
                slot.Status = MetalBuilder.Etched(R(col, "Status", UIBuilder.TopCenter, UIBuilder.Center, new Vector2(-2, -62), new Vector2(170, 22)), "—", 15, TextAnchor.MiddleCenter, Face.Caps, UiPalette.EtchFaint);
                view.Slots[i] = slot;
            }
            view.DoneButton = Instance<Button>(e.Button, screen, "Done");
            var rb = (RectTransform)view.DoneButton.transform;
            // bottom right, under the cards of the figures (PickingRules frames the feet above it)
            rb.anchorMin = rb.anchorMax = new Vector2(1, 0);
            rb.pivot = new Vector2(1, 0);
            rb.anchoredPosition = new Vector2(-16, 16);
            rb.sizeDelta = new Vector2(190, 42);
            var label = view.DoneButton.GetComponentInChildren<Text>();
            label.resizeTextMaxSize = 17;
            label.fontSize = 17;
            SetText(label, L("start.ready"));
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// The garage's car upgrade bench, open: a steel sheet with the title, a close button and a plate per upgrade
        /// (<see cref="CarUpgradeCardView"/>) — the three levelled ones on top, the unique ones under them. Outside the HUD's
        /// content, with its own canvas and raycaster (the HUD's takes no clicks).
        /// </summary>
        static void BuildUpgradeScreen(UiElements e, Transform root)
        {
            var holder = Stretch(root, "UpgradeScreen");
            var canvas = holder.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;   // over the backpack's bar (it peeks out under the sheet, never over it)
            canvas.sortingOrder = 20;
            holder.gameObject.AddComponent<GraphicRaycaster>();
            var view = holder.gameObject.AddComponent<CarUpgradeScreen>();
            var screen = Stretch(holder, "Screen");
            view.Root = screen.gameObject;
            view.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            view.Tick = PaperSprite("tick");
            view.Cross = PaperSprite("cross");
            // (up off the bottom: the backpack's bar stays in view under the sheet)
            var (sheet, _) = MetalBuilder.Sheet(screen, "Sheet", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 24), new Vector2(1180, 600));
            MetalBuilder.Etched(R(sheet, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -24), new Vector2(700, 40)), L("upgrade.title"), 30, TextAnchor.MiddleCenter, Face.Caps);
            MetalBuilder.Rule(sheet, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -66), 1100, UiPalette.Amber.A(0.7f));
            view.Close = Instance<Button>(e.Button, sheet, "Close");
            var cb = (RectTransform)view.Close.transform;
            cb.anchorMin = cb.anchorMax = new Vector2(1, 1);
            cb.pivot = new Vector2(1, 1);
            cb.anchoredPosition = new Vector2(-18, -18);
            cb.sizeDelta = new Vector2(40, 40);
            var ct = view.Close.GetComponentInChildren<Text>();
            if (ct != null) { ct.text = ""; ct.enabled = false; }
            Img(R(cb, "Glyph", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(22, 22)), UiPalette.Etch, PaperSprite("cross")).raycastTarget = false;
            string[] icons = { "upgrade_engine", "upgrade_trunk", "upgrade_backpack", "upgrade_teleport", "upgrade_radio", "upgrade_planned" };
            view.Cards = new CarUpgradeCardView[icons.Length];
            for (int i = 0; i < icons.Length; i++)
            {
                int col = i % 3, row = i / 3;
                // (the top row clear of the title and its rule: a card's tape stood on the title)
                var card = R(sheet, $"Card{i}", UIBuilder.Center, UIBuilder.Center, new Vector2(-376 + col * 376, 98 - row * 256), new Vector2(356, 240));
                var v = card.gameObject.AddComponent<CarUpgradeCardView>();
                MetalBuilder.Plate(card, light: row == 0);
                v.Icon = Img(R(card, "Icon", TopLeft, TopLeft, new Vector2(16, -18), new Vector2(62, 62)), UiPalette.Etch, Icon(icons[i]));
                v.Icon.preserveAspect = true;
                v.Name = MetalBuilder.Etched(R(card, "Name", TopLeft, TopLeft, new Vector2(90, -16), new Vector2(150, 28)), "—", 21, TextAnchor.MiddleLeft, Face.Bold);
                v.Name.resizeTextForBestFit = true;
                v.Name.resizeTextMinSize = 14;
                v.Name.resizeTextMaxSize = 21;
                // what it gives now, top right: a small caption over the value
                v.StatusLabel = MetalBuilder.Etched(R(card, "StatusLabel", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16, -16), new Vector2(104, 18)), "—", 12, TextAnchor.MiddleRight, Face.Sans, UiPalette.EtchSoft);
                v.Status = MetalBuilder.Etched(R(card, "Status", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16, -36), new Vector2(104, 40)), "—", 28, TextAnchor.MiddleRight, Face.Sans);
                v.Status.resizeTextForBestFit = true;
                v.Status.resizeTextMinSize = 12;
                v.Status.resizeTextMaxSize = 28;
                v.Boxes = new Image[CarUpgrades.MaxLevelled];
                v.Ticks = new Image[CarUpgrades.MaxLevelled];
                for (int b = 0; b < CarUpgrades.MaxLevelled; b++)
                {
                    v.Boxes[b] = MetalBuilder.Well(R(card, $"Box{b}", TopLeft, TopLeft, new Vector2(92 + b * 32, -50), new Vector2(26, 26)));
                    v.Ticks[b] = Img(R(v.Boxes[b].rectTransform, "Tick", UIBuilder.Center, UIBuilder.Center, new Vector2(1, 2), new Vector2(24, 24)), UiPalette.Ready, PaperSprite("tick"));
                }
                MetalBuilder.Rule(card, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -90), 316);
                v.What = MetalBuilder.Etched(R(card, "What", TopLeft, TopLeft, new Vector2(18, -98), new Vector2(320, 22)), "—", 15, TextAnchor.MiddleLeft, Face.Sans, UiPalette.EtchSoft);
                int things = CarUpgrades.MostThings;
                var recipe = R(card, "Recipe", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -130), new Vector2(things * 60 - 10, 52));
                v.Recipe = recipe.gameObject;
                v.Things = new Image[things];
                v.Marks = new Image[things];
                for (int k = 0; k < things; k++)
                {
                    var spot = R(recipe, $"Thing{k}", TopLeft, TopLeft, new Vector2(k * 60, 0), new Vector2(50, 50));
                    MetalBuilder.Well(spot);
                    v.Things[k] = Img(R(spot, "Picture", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(42, 42)), Color.white);
                    v.Things[k].preserveAspect = true;
                    v.Marks[k] = Img(R(spot, "Mark", BottomRight, UIBuilder.Center, new Vector2(-4, 6), new Vector2(22, 22)), UiPalette.Ready, PaperSprite("tick"));
                }
                v.Raise = Instance<Button>(e.Button, card, "Raise");
                var rb = (RectTransform)v.Raise.transform;
                rb.anchorMin = rb.anchorMax = BottomCenter;
                rb.pivot = BottomCenter;
                rb.anchoredPosition = new Vector2(0, 10);
                rb.sizeDelta = new Vector2(220, 34);
                v.RaiseLabel = v.Raise.GetComponentInChildren<Text>();
                v.RaiseLabel.resizeTextMaxSize = 16;
                v.RaiseLabel.fontSize = 16;
                SetText(v.RaiseLabel, L("upgrade.raise"));
                v.Done = MetalBuilder.Badge(card, "Done", BottomCenter, BottomCenter, new Vector2(0, 22), new Vector2(170, 52), L("upgrade.top"), 26, -4f, UiPalette.Ready).transform.parent.gameObject;
                v.Planned = MetalBuilder.Badge(card, "Planned", BottomCenter, BottomCenter, new Vector2(0, 22), new Vector2(190, 52), L("upgrade.planned"), 22, 2f, UiPalette.Amber).transform.parent.gameObject;
                view.Cards[i] = v;
            }
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// A camp stand's steel sheet (<see cref="CampPickScreen"/>): the building's name, a row of plates — one per class,
        /// start item or radio, each a button with its picture and name, a big «?» instead while the building has not opened it, a
        /// tick on the player's pick — and a close button. Outside the HUD's content, with its own canvas and raycaster.
        /// </summary>
        static void BuildCampPickScreen(UiElements e, Transform root)
        {
            var holder = Stretch(root, "CampPickScreen");
            var canvas = holder.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;   // over the backpack's bar
            canvas.sortingOrder = 20;
            holder.gameObject.AddComponent<GraphicRaycaster>();
            var view = holder.gameObject.AddComponent<CampPickScreen>();
            var screen = Stretch(holder, "Screen");
            view.Root = screen.gameObject;
            view.Visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>(DataDir + "/ItemVisuals.asset");
            view.RadioIcons = RadioIcons();
            int most = Mathf.Max(Audio.RadioRules.Count, ItemCatalog.ClassTools.Length, ItemCatalog.StartItems.Length);
            const float cw = 176f, gap = 16f;
            float width = most * cw + (most - 1) * gap + 80f;
            var (sheet, _) = MetalBuilder.Sheet(screen, "Sheet", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 24), new Vector2(width, 392));
            view.Title = MetalBuilder.Etched(R(sheet, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -24), new Vector2(600, 40)), "—", 30, TextAnchor.MiddleCenter, Face.Caps);
            MetalBuilder.Rule(sheet, UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -66), width - 80f, UiPalette.Amber.A(0.7f));
            view.Close = Instance<Button>(e.Button, sheet, "Close");
            var cb = (RectTransform)view.Close.transform;
            cb.anchorMin = cb.anchorMax = new Vector2(1, 1);
            cb.pivot = new Vector2(1, 1);
            cb.anchoredPosition = new Vector2(-18, -18);
            cb.sizeDelta = new Vector2(40, 40);
            var ct = view.Close.GetComponentInChildren<Text>();
            if (ct != null) { ct.text = ""; ct.enabled = false; }
            Img(R(cb, "Glyph", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(22, 22)), UiPalette.Etch, PaperSprite("cross")).raycastTarget = false;
            view.Effect = MetalBuilder.Etched(R(sheet, "Effect", BottomCenter, BottomCenter, new Vector2(0, 26), new Vector2(width - 80f, 32)), "", 16, TextAnchor.MiddleCenter, Face.Sans, UiPalette.EtchSoft);
            view.Effect.raycastTarget = false;
            view.Cards = new CampPickCardView[most];
            for (int i = 0; i < most; i++)
            {
                float x = -(most - 1) * (cw + gap) / 2f + i * (cw + gap);
                var card = R(sheet, $"Card{i}", UIBuilder.Center, UIBuilder.Center, new Vector2(x, -12), new Vector2(cw, 220));
                var v = card.gameObject.AddComponent<CampPickCardView>();
                var plate = MetalBuilder.Plate(card, light: true);
                plate.raycastTarget = true; // (the button's graphic: Img leaves it deaf, and the card took no click)
                v.Plate = plate;
                v.Button = card.gameObject.AddComponent<Button>();
                v.Button.targetGraphic = plate;
                v.Button.colors = MetalBuilder.ControlColors(Color.white);
                card.gameObject.AddComponent<UiHover>().HoverScale = 1.05f;
                var spot = R(card, "Spot", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -22), new Vector2(120, 120));
                MetalBuilder.Well(spot);
                v.Icon = Img(R(spot, "Picture", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(104, 104)), Color.white);
                v.Icon.preserveAspect = true;
                v.Icon.raycastTarget = false;
                v.Unknown = MetalBuilder.Etched(R(spot, "Unknown", UIBuilder.Center, UIBuilder.Center, new Vector2(0, -2), new Vector2(110, 110)), "?", 80, TextAnchor.MiddleCenter, Face.Bold, UiPalette.EtchFaint);
                v.Unknown.raycastTarget = false;
                v.Name = MetalBuilder.Etched(R(card, "Name", BottomCenter, BottomCenter, new Vector2(0, 24), new Vector2(cw - 28, 44)), "—", 17, TextAnchor.MiddleCenter, Face.Bold);
                v.Name.resizeTextForBestFit = true;
                v.Name.resizeTextMinSize = 11;
                v.Name.resizeTextMaxSize = 17;
                v.Name.raycastTarget = false;
                v.Picked = Img(R(card, "Picked", UIBuilder.TopRight, UIBuilder.Center, new Vector2(-20, -20), new Vector2(34, 34)), UiPalette.Ready, PaperSprite("tick"));
                v.Picked.raycastTarget = false;
                var stamp = MetalBuilder.Badge(card, "PickedStamp", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 8), new Vector2(150, 44), L("camp.picked"), 22, -8f, UiPalette.Ready);
                v.PickedStamp = stamp.transform.parent.gameObject;
                foreach (var g in v.PickedStamp.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                v.PickedStamp.SetActive(false);
                view.Cards[i] = v;
            }
            screen.gameObject.SetActive(false);
        }

        /// <summary>
        /// A small square arrow button of the start screen: a steel button with a drawn chevron (Tools/Art/generate_icons.py),
        /// lit amber and a little bigger under the mouse (<see cref="UiHover"/>).
        /// </summary>
        static Button Arrow(UiElements e, RectTransform parent, string name, Vector2 pos, string icon)
        {
            var b = Instance<Button>(e.Button, parent, name);
            var rt = (RectTransform)b.transform;
            rt.anchorMin = rt.anchorMax = UIBuilder.TopCenter;
            rt.pivot = UIBuilder.Center;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(32, 32);
            var t = b.GetComponentInChildren<Text>();
            if (t != null) { t.text = ""; t.enabled = false; } // (a nested prefab instance: its label cannot be removed)
            var glyph = Img(R(rt, "Glyph", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 1), new Vector2(20, 20)), Color.white, Icon(icon));
            glyph.raycastTarget = false;
            b.gameObject.AddComponent<UiHover>();
            return b;
        }

        internal static GameObject BuildHud(UiElements e)
        {
            var root = CanvasRoot("HUD", 0, false);
            var hud = root.AddComponent<GameHUD>();
            hud.Canvas = (RectTransform)root.transform;
            var content = Stretch(root.transform, "Content");
            hud.Content = content.gameObject;
            // fades out for the drive scene; it stays interactable: the cheat panel and other buttons live under it
            hud.ContentGroup = content.gameObject.AddComponent<CanvasGroup>();

            // Overlays (full screen, hidden until needed).
            var overlays = Stretch(content, "Overlays");
            hud.HitFlash = Img(Stretch(overlays, "HitFlash"), new Color(1, 0, 0, 0.2f));
            hud.AilmentVignette = Img(Stretch(overlays, "AilmentVignette"), Color.clear, S("Vignette"));
            hud.AilmentVignette.raycastTarget = false;
            hud.AilmentVignette.gameObject.SetActive(false);
            hud.GasVignette = Img(Stretch(overlays, "GasVignette"), new Color(0.4f, 0.95f, 0.3f, 0.5f), S("Vignette"));
            hud.GasTint = Img(Stretch(overlays, "GasTint"), new Color(0.5f, 0.9f, 0.3f, 0.1f));
            hud.SpeedLines = Img(Stretch(overlays, "SpeedLines"), new Color(1f, 0.95f, 0.85f, 0f), UiSprite("speed_lines"));
            hud.SpeedLines.raycastTarget = false;
            hud.SpeedLines.gameObject.SetActive(false);
            hud.LaughText = WorldTxt(R(overlays, "Laugh", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -216), new Vector2(400, 56)), "HA-HA", 44, TextAnchor.MiddleCenter, Face.Hand, UiPalette.MarkGreen);
            hud.GasText = WorldTxt(R(overlays, "GasTimer", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -262), new Vector2(120, 34)), "10", 28, TextAnchor.MiddleCenter, Face.Mono, UiPalette.MarkGreen);
            hud.DownedTint = Img(Stretch(overlays, "DownedTint"), new Color(0.25f, 0f, 0f, 0.55f));
            hud.DownedText = WorldTxt(R(overlays, "Downed", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -90), new Vector2(600, 30)), "—", 20, TextAnchor.MiddleCenter);
            // In the hatch: peeking out at floor level, the rim of the hatch dark around the view; the note on a slip.
            hud.HatchTint = Img(Stretch(overlays, "HatchTint"), new Color(0f, 0f, 0f, 1f), S("Vignette"));
            hud.HatchText = MetalBuilder.Etched(R(overlays, "HatchText", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -120), new Vector2(760, 30)), "—", 17, TextAnchor.MiddleCenter, Face.Sans);
            MetalBuilder.Slip(hud.HatchText, true, new Vector2(14, 4));
            hud.RouteCountdown = WorldTxt(R(overlays, "RouteCountdown", UIBuilder.Center, UIBuilder.Center, new Vector2(0, 120), new Vector2(300, 100)), "3", 84, TextAnchor.MiddleCenter, Face.Mono);
            var alarm = Stretch(overlays, "Alarm");
            hud.AlarmFrame = alarm.gameObject;
            var red = UiPalette.Danger.A(0.5f);
            hud.AlarmEdges = new[]
            {
                Img(R(alarm, "Top", UIBuilder.TopCenter, UIBuilder.TopCenter, Vector2.zero, new Vector2(8000, 5)), red),
                Img(R(alarm, "Bottom", BottomCenter, BottomCenter, Vector2.zero, new Vector2(8000, 5)), red),
                Img(R(alarm, "Left", Left, Left, Vector2.zero, new Vector2(5, 8000)), red),
                Img(R(alarm, "Right", Right, Right, Vector2.zero, new Vector2(5, 8000)), red),
            };
            var tag = R(alarm, "Tag", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -12), new Vector2(260, 44));
            MetalBuilder.Plate(tag);
            hud.AlarmLabel = MetalBuilder.Etched(Stretch(tag, "Label", 8f), "INTRUDER · FLOOR 6", 18, TextAnchor.MiddleCenter, Face.Caps, UiPalette.AlertText);

            // The reticle: a dot (with a faint ink shade: it shows on light walls too), or the glyph of what E would do;
            // a ring fills while E is held.
            hud.ArcLayer = R(content, "Arcs", UIBuilder.Center, UIBuilder.Center, Vector2.zero, Vector2.zero);
            hud.ArcPrefab = e.Arc;
            hud.HitArc = Instance<ArcView>(e.Arc.gameObject, hud.ArcLayer, "HitArc");
            var shade = R(content, "ReticleShade", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(10, 10));
            Img(shade, UiPalette.Rim.A(0.5f), S("Disc"));
            hud.ReticleGlyph = Img(R(content, "Reticle", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(5, 5)), UiPalette.OnWorld, S("Disc"));
            hud.ReticleGlyph.preserveAspect = true;
            hud.ReticleGlyph.gameObject.AddComponent<UiBacking>().Backing = shade;
            hud.ReticleRing = Img(R(content, "ReticleRing", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(44, 44)), UiPalette.OnWorld, S("Ring"));
            hud.ReticleRing.type = Image.Type.Filled;
            hud.ReticleRing.fillMethod = Image.FillMethod.Radial360;
            hud.ReticleRing.fillOrigin = (int)Image.Origin360.Top;
            hud.ReticleRing.fillClockwise = true;
            hud.ReticleSprites = ReticleIconNames.Select(n => n == null ? S("Disc") : Icon(n)).ToArray();
            hud.Stamina = Bar(content, "Stamina", UIBuilder.Center, UIBuilder.TopCenter, new Vector2(0, -34), new Vector2(110, 5), UiPalette.Rim.A(0.5f), UiPalette.OnWorld, 1f);

            // The hint stack, bottom right: the keys of the moment, one above the other, the most important at the bottom.
            hud.HintStack = R(content, "Hints", BottomRight, BottomRight, new Vector2(-16, 16), new Vector2(420, 0));
            var stack = hud.HintStack.gameObject.AddComponent<VerticalLayoutGroup>();
            stack.spacing = 4;
            stack.childAlignment = TextAnchor.LowerRight;
            stack.childControlWidth = stack.childControlHeight = true;
            stack.childForceExpandWidth = true;
            stack.childForceExpandHeight = false;
            hud.HintStack.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            hud.HintPrefab = Prefab(ElementsDir + "/HintRow.prefab", BuildHintRow).GetComponent<HintView>();

            // World markers.
            hud.IconLayer = Stretch(content, "RobotIcons");
            hud.SuspicionPrefab = e.SuspicionMarker;
            hud.MarkerLayer = Stretch(content, "TeamMarkers");
            hud.TeamMarkerPrefab = e.TeamMarker;
            hud.CalloutLayer = Stretch(content, "Callouts");
            hud.CalloutPrefab = e.Callout;
            hud.HatchMarker = R(content, "HatchMarker", BottomLeft, UIBuilder.Center, new Vector2(640, 360), Vector2.zero);
            var diamond = R(hud.HatchMarker, "Diamond", UIBuilder.Center, UIBuilder.Center, Vector2.zero, new Vector2(14, 14));
            diamond.localEulerAngles = new Vector3(0, 0, 45);
            hud.HatchDiamond = Img(diamond, UiPalette.Exit);
            diamond.gameObject.AddComponent<Outline>().effectColor = UiPalette.Rim;
            hud.HatchLabel = WorldTxt(R(hud.HatchMarker, "Label", UIBuilder.Center, UIBuilder.Center, new Vector2(0, -19), new Vector2(120, 18)), "12 m", 13, TextAnchor.MiddleCenter, Face.Bold, UiPalette.Exit);

            // Bottom left, on a riveted plate: three gauges — the eye (how lit = how visible), the ear (how loud), the
            // lightning (the team's free hack charges, in a house) — each a picture and a row of segments; the row of
            // conditions over the plate (HudStatus.ShowConditions). The hack slots with what is switched off are a plate of
            // their own beside it, there only with the keyboard in the hand.
            const float gw = 250f, gh = 112f;
            const int seg = 8;
            var status = R(content, "Status", BottomLeft, BottomLeft, new Vector2(12, 12), new Vector2(gw, gh));
            MetalBuilder.Plate(status, alpha: 0.96f);
            RectTransform Row(string name, float y) => R(status, name, TopLeft, TopLeft, new Vector2(0, y), new Vector2(gw, 30));
            var eyeRow = Row("EyeRow", -10);
            hud.Eye = Img(R(eyeRow, "Eye", Left, Left, new Vector2(14, 0), new Vector2(28, 28)), Color.white, Icon("eye_0"));
            hud.EyeSprites = Enumerable.Range(0, 8).Select(i => Icon($"eye_{i}")).ToArray();
            hud.EyeCells = MetalBuilder.Segments(eyeRow, "Gauge", Left, Left, new Vector2(50, 0), new Vector2(gw - 66, 18), seg, UiPalette.Glow.A(0.55f));
            var noiseRow = Row("NoiseRow", -41);
            hud.Speaker = Img(R(noiseRow, "Ear", Left, Left, new Vector2(14, 0), new Vector2(28, 28)), Color.white, Icon("noise_0"));
            hud.SpeakerSprites = Enumerable.Range(0, 4).Select(i => Icon($"noise_{i}")).ToArray();
            hud.NoiseCells = MetalBuilder.Segments(noiseRow, "Gauge", Left, Left, new Vector2(50, 0), new Vector2(gw - 66, 18), seg, UiPalette.Glow.A(0.55f));
            var hackRow = Row("HackRow", -72);
            hud.HackGauge = hackRow.gameObject;
            Img(R(hackRow, "Bolt", Left, Left, new Vector2(14, 0), new Vector2(28, 28)), UiPalette.Glow, Icon("ret_hack")).preserveAspect = true;
            hud.HackCells = MetalBuilder.Segments(hackRow, "Gauge", Left, Left, new Vector2(50, 0), new Vector2(gw - 66, 18), seg, UiPalette.Glow.A(0.55f));
            hackRow.gameObject.SetActive(false);
            // the row of conditions over the plate: an icon each (white with a dark rim, readable over the world)
            hud.StatusSprites = new Sprite[Stealth.Player.StatusRules.Kinds];
            for (int i = 0; i < Stealth.Player.StatusRules.Kinds; i++)
            {
                var c = (Stealth.Player.Condition)i;
                hud.StatusSprites[i] = Icon(c == Stealth.Player.Condition.TiredArms ? "tired_arms" : "status_" + c.ToString().ToLowerInvariant());
            }
            hud.StatusIcons = Enumerable.Range(0, Stealth.Player.StatusRules.Kinds).Select(i =>
            {
                var icon = Img(R(content, $"Condition{i}", BottomLeft, BottomLeft, new Vector2(14 + i * 32, 12 + gh + 6), new Vector2(28, 28)), UiPalette.Amber, hud.StatusSprites[0]);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                icon.gameObject.SetActive(false);
                return icon;
            }).ToArray();
            // The team's hack slots right of the gauges: a bolt when free, the picture of what is switched off when taken;
            // the leftmost is the next to go (HudStatus.ShowHackSlots)
            var hacks = R(content, "HackSlots", BottomLeft, BottomLeft, new Vector2(12 + gw + 6, 12), new Vector2(GameHUD.HackPad * 2f + 4 * GameHUD.HackStep, 44));
            MetalBuilder.Plate(hacks, alpha: 0.96f);
            hud.HackPanel = hacks;
            hud.HackSlots = Enumerable.Range(0, 4)
                .Select(i => Img(R(hacks, $"Hack{i}", BottomLeft, BottomLeft, new Vector2(GameHUD.HackPad + i * GameHUD.HackStep, 9), new Vector2(26, 26)), Color.white, Icon("ret_hack"))).ToArray();
            hacks.gameObject.SetActive(false);
            foreach (var slot in hud.HackSlots) slot.preserveAspect = true;
            hud.HackFree = Icon("ret_hack");
            hud.HackKindIcons = RobotKindIcons();

            // Top left, a column: the house's card (its name, the fuel: a drop, the tank / what the drive burns), the
            // clock's time card under it, the tasks on a sticky note under that (a hidden one leaves no gap).
            var column = R(content, "TopLeft", TopLeft, TopLeft, new Vector2(12, -12), new Vector2(320, 0));
            hud.TopLeftColumn = column; // out only while TAB is held (HudHouseCard.ShowTopLeft slides it in from the left)
            var cl = column.gameObject.AddComponent<VerticalLayoutGroup>();
            cl.spacing = -6; // the plates join into one riveted stack (the clock's frame over the card's), the note tucks under it
            cl.childAlignment = TextAnchor.UpperLeft;
            cl.childControlWidth = cl.childControlHeight = false;
            cl.childForceExpandWidth = cl.childForceExpandHeight = false;
            var quota = R(column, "Quota", TopLeft, TopLeft, Vector2.zero, new Vector2(300, 78));
            MetalBuilder.Plate(quota);
            hud.HouseLabel = MetalBuilder.Caption(R(quota, "House", TopLeft, TopLeft, new Vector2(16, -8), new Vector2(268, 20)), "House", 14);
            hud.HouseLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            Img(R(quota, "FuelIcon", TopLeft, TopLeft, new Vector2(14, -32), new Vector2(24, 24)), UiPalette.Amber, Icon("hud_pump")).preserveAspect = true;
            hud.QuotaLabel = MetalBuilder.Etched(R(quota, "Count", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-16, -30), new Vector2(110, 28)), "0 / 100", 22, TextAnchor.MiddleRight, Face.Mono, UiPalette.Amber);
            hud.QuotaLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            hud.QuotaBar = MetalBuilder.MetalBar(quota, "Bar", TopLeft, TopLeft, new Vector2(44, -36), new Vector2(124, 16), UiPalette.Amber);
            // a tick at what each way on costs (HudHouseCard.ShowFuelTicks places copies along the bar, over the fill)
            var tick = R(hud.QuotaBar.Fill.parent, "Tick", new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 0f));
            tick.anchorMax = new Vector2(0f, 1f);
            hud.FuelTick = Img(tick, UiPalette.Etch);
            hud.FuelTick.raycastTarget = false;
            tick.gameObject.SetActive(false);
            hud.GainRect = R(quota, "Gain", TopLeft, Left, new Vector2(GameHUD.GainX, GameHUD.GainY), new Vector2(120, 30));
            hud.GainLabel = WorldTxt(hud.GainRect, "+20", 24, TextAnchor.MiddleLeft, Face.Mono, UiPalette.Exit);
            BuildHouseClock(hud, column);
            var tasks = R(column, "Tasks", TopLeft, TopLeft, new Vector2(0, 0), new Vector2(276, 40));
            ScrapBack(tasks);
            tasks.localEulerAngles = new Vector3(0, 0, -1f);
            var tl = tasks.gameObject.AddComponent<VerticalLayoutGroup>();
            tl.padding = new RectOffset(20, 20, 18, 16);
            tl.spacing = 1;
            tl.childControlWidth = tl.childControlHeight = true;
            tl.childForceExpandWidth = true;
            tl.childForceExpandHeight = false;
            tasks.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            hud.ObjectiveNote = tasks.gameObject;
            hud.TaskRows = tasks;
            hud.TaskRowPrefab = e.TaskRow;
            tasks.gameObject.SetActive(false);
            // (a gap before the errand: the column's negative spacing is for the plates, two scraps must not overlap)
            R(column, "ErrandGap", TopLeft, TopLeft, Vector2.zero, new Vector2(276, 16));
            // the camp chief's errand on a blue note of its own under the tasks (HudHouseCard.ShowErrand)
            var errand = R(column, "Errand", TopLeft, TopLeft, new Vector2(0, 0), new Vector2(276, 40));
            ScrapBack(errand, UiPalette.NoteBlue);
            errand.localEulerAngles = new Vector3(0, 0, 1.2f);
            var el = errand.gameObject.AddComponent<VerticalLayoutGroup>();
            el.padding = new RectOffset(20, 20, 16, 14);
            el.childControlWidth = el.childControlHeight = true;
            el.childForceExpandWidth = true;
            el.childForceExpandHeight = false;
            errand.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            hud.ErrandNote = errand.gameObject;
            hud.ErrandRow = Nested(e.TaskRow.gameObject, errand, "Line").GetComponent<TaskRowView>();
            errand.gameObject.SetActive(false);


            // The roster top right: a card with a line per teammate (no minimap there: the map is a terminal's, TerminalKind.Map).
            hud.TeamList = R(content, "Team", UIBuilder.TopRight, UIBuilder.TopRight, new Vector2(-12, -12), new Vector2(240, 0));
            MetalBuilder.Plate(hud.TeamList, alpha: 0.96f);
            var team = hud.TeamList.gameObject.AddComponent<VerticalLayoutGroup>();
            team.padding = new RectOffset(22, 22, 14, 14);
            team.spacing = 2;
            team.childControlHeight = true;
            team.childControlWidth = true;
            team.childForceExpandHeight = false;
            team.childAlignment = TextAnchor.UpperRight;
            var fit = hud.TeamList.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize; // as wide as the longest line, growing left from the corner
            hud.TeamRowPrefab = e.TeamRow;
            hud.TeamList.gameObject.SetActive(false);

            // The banner: a typed slip taped across the top.
            hud.BannerRect = R(content, "Banner", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -GameHUD.BannerTop), new Vector2(700, 34));
            hud.Banner = hud.BannerRect.gameObject.AddComponent<CanvasGroup>();
            hud.Banner.blocksRaycasts = false;
            hud.BannerLabel = MetalBuilder.Etched(Stretch(hud.BannerRect, "Label"), "—", 17, TextAnchor.MiddleCenter, Face.Bold);
            MetalBuilder.Slip(hud.BannerLabel, true, new Vector2(18, 6)).MinWidth = 160f;

            // Run over: a sheet with a big stamp and the button of the next run (a canvas with a raycaster of its own: the HUD takes no clicks).
            var over = R(content, "RunOver", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -250), new Vector2(540, 186));
            over.gameObject.AddComponent<Canvas>();
            over.gameObject.AddComponent<GraphicRaycaster>();
            MetalBuilder.Plate(over);
            MetalBuilder.Etched(R(over, "Title", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -24), new Vector2(460, 64)), L("hud.run_over"), 38, TextAnchor.MiddleCenter, Face.Caps, UiPalette.AlertText);
            hud.RunOverTotal = MetalBuilder.Etched(R(over, "Total", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -98), new Vector2(500, 26)), "0", 17, TextAnchor.MiddleCenter, Face.Mono, UiPalette.Amber);
            hud.RunOverToCamp = Instance<Button>(e.Button, over, "ToCamp");
            var toCamp = (RectTransform)hud.RunOverToCamp.transform;
            toCamp.anchorMin = toCamp.anchorMax = toCamp.pivot = UIBuilder.TopCenter;
            toCamp.anchoredPosition = new Vector2(0, -132);
            toCamp.sizeDelta = new Vector2(240, 36);
            SetText(hud.RunOverToCamp.GetComponentInChildren<Text>(), L("hud.to_camp"));
            hud.RunOver = over.gameObject;

            // The whole building's map (the test hook's; a map terminal shows its floors on its monitors); the HUD has no minimap.
            hud.BigMap = BuildMap(e, content, "BigMap", false, UIBuilder.Center, UIBuilder.Center, new Vector2(0, 6), new Vector2(940, 660), 1f);
            hud.BigMap.gameObject.SetActive(false);
            BuildTabletScreen(e, hud, root.transform);
            BuildTerminalScreens(e, root.transform);
            BuildSafeCrack(e, content);
            BuildCheatPanel(e, content);
            BuildEntryBanner(hud, root.transform);
            BuildStatsPanel(hud, root.transform);
            BuildStartScreen(e, root.transform);
            BuildUpgradeScreen(e, root.transform);
            BuildCampPickScreen(e, root.transform);
            // the screen goes black between the drive to the next house and the house itself (HudLoadingFade.ShowLoadingFade):
            // over everything, outside Content (which fades out on its own while the drive scene plays)
            hud.LoadingFade = Img(Stretch(root.transform, "LoadingFade"), Color.black);
            hud.LoadingFade.raycastTarget = false;
            hud.LoadingScreen = LoadingBuilder.Build(e, root.transform);
            // the frame rate and the frame's time (Settings: off by default): top middle, over everything, outside Content too
            hud.FpsLabel = WorldTxt(R(root.transform, "Fps", UIBuilder.TopCenter, UIBuilder.TopCenter, new Vector2(0, -4), new Vector2(260, 18)), "", 13, TextAnchor.UpperCenter, Face.Mono);
            hud.FpsLabel.gameObject.SetActive(false);
            return root;
        }
    }
}
