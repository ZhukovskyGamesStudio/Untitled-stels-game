using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.EditorTools
{
    /// <summary>
    /// Pictures of the interface without running the game: the UI prefabs filled with sample states (a house in
    /// progress, a terminal, the big moments, the minigames, the start screen, the backpack, the menus, the world signs)
    /// over a game screenshot, at several screen shapes — Logs/ui/&lt;shot&gt;_&lt;w&gt;x&lt;h&gt;.png. Menu Stealth → UI Sheet, or
    /// batchmode (with graphics): <c>-executeMethod Stealth.EditorTools.UiSheet.RenderBatch</c>.
    /// </summary>
    public static class UiSheet
    {
        const string Out = "Logs/ui";
        const string Ui = "Assets/_Game/Prefabs/UI";

        static readonly Vector2Int[] Sizes = { new(1280, 720), new(1024, 768), new(2560, 1080), new(1920, 1080) };

        [MenuItem("Stealth/UI Sheet")]
        public static void Render()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var path = EditorSceneManager.GetActiveScene().path;
            RenderAll();
            if (!string.IsNullOrEmpty(path)) EditorSceneManager.OpenScene(path);
            EditorUtility.RevealInFinder(Out);
        }

        public static void RenderBatch()
        {
            int code = 0;
            try { RenderAll(); }
            catch (Exception e) { Debug.LogException(e); code = 1; }
            BatchExit.Quit(code);
        }

        static Camera s_Camera;
        static RawImage s_Back;
        static readonly Dictionary<string, Texture2D> s_Backs = new();

        static void RenderAll()
        {
            Directory.CreateDirectory(Out);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            s_Camera = new GameObject("SheetCamera").AddComponent<Camera>();
            s_Camera.clearFlags = CameraClearFlags.SolidColor;
            s_Camera.backgroundColor = new Color(0.09f, 0.09f, 0.1f);
            s_Camera.nearClipPlane = 0.05f;
            var back = new GameObject("Backdrop", typeof(RectTransform)).AddComponent<Canvas>();
            back.renderMode = RenderMode.ScreenSpaceCamera;
            back.worldCamera = s_Camera;
            back.planeDistance = 50f;
            back.sortingOrder = -100;
            s_Back = new GameObject("Shot", typeof(RectTransform)).AddComponent<RawImage>();
            s_Back.transform.SetParent(back.transform, false);
            var brt = s_Back.rectTransform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = brt.offsetMax = Vector2.zero;

            Shot("hud_play", "Builds/shots/tour_5_5/tour_05_f0_Kitchen_33_54m.png", HudPlay);
            Shot("hud_light", "Builds/shots/tour_5_5/tour_01_f0_Restroom_9_19m.png", HudPlay);
            Shot("hud_terminal", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", HudTerminal);
            Shot("hud_map", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", HudMap);
            Shot("hud_moments", "Builds/shots/tour_5_5/tour_06_f1_Library_40_36m.png", HudMoments);
            Shot("hud_stats", "Builds/shots/tour_5_5/tour_06_f1_Library_40_36m.png", () => HudStats("DriveReport"));
            Shot("car_screen", null, () => HudStats("DriveScreen"));
            Shot("car_map", null, () => DriveMap("DriveScreen", 4, 0.45f));
            Shot("car_map_camp", null, () => DriveMap("DriveScreen", 0, 0.1f));
            Shot("car_map_late", null, () => DriveMap("DriveReport", 17, 0.9f));
            foreach (int houses in new[] { 5, 8, 12 }) // (a shorter run: one strip, its places larger)
                Shot($"car_map_{houses}", null, () => DriveMap("DriveScreen", houses / 2, 0.45f, houses));
            Shot("safe", "Builds/shots/tour_5_5/tour_04_f0_Kitchen_27_16m.png", Safe);
            Shot("start", "Builds/shots/tour_5_5/tour_03_f0_Restroom_24_20m.png", Start);
            Shot("upgrades", "Builds/shots/tour_5_5/tour_03_f0_Restroom_24_20m.png", Upgrades);
            Shot("radios", "Builds/shots/tour_5_5/tour_03_f0_Restroom_24_20m.png", Radios);
            Shot("inventory", "Builds/shots/tour_5_5/tour_05_f0_Kitchen_33_54m.png", Inventory);
            Shot("menu_main", null, MenuMain);
            Shot("menu_lobby", null, MenuLobby);
            Shot("loading", null, () => Loading("USG", 0.62f));
            Shot("loading_failed", null, () => Loading("USG", 0.1f, true));
            Shot("loading_house", null, () => Loading("Больница", 0.35f));
            Shot("menu_saves", null, MenuSaves);
            Shot("menu_pause", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", MenuPause);
            Shot("menu_settings", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", MenuSettings);
            foreach (var tab in Stealth.Player.SettingsRules.Tabs)
                Shot("menu_settings_" + tab.ToString().ToLowerInvariant(), "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", () => MenuSettingsPage(tab));
            Shot("menu_look", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", MenuLook);
            Shot("cheats", "Builds/shots/tour_5_5/tour_02_f0_Meeting_21_16m.png", Cheats);
            WorldShot();
            Debug.Log($"[UiSheet] pictures in {Path.GetFullPath(Out)}");
        }

        // ------------------------------------------------------------------ rendering

        static void Shot(string name, string background, Func<List<GameObject>> fill)
        {
            List<GameObject> made = null;
            try
            {
                s_Back.texture = Back(background);
                s_Back.enabled = s_Back.texture != null;
                made = fill();
                foreach (var go in made)
                    if (go.TryGetComponent<Canvas>(out var c) && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                    {
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = s_Camera;
                        c.planeDistance = 10f - c.sortingOrder * 0.01f;
                    }
                foreach (var size in Sizes) Capture(name, size, made);
            }
            catch (Exception e)
            {
                Debug.LogError($"[UiSheet] {name}: {e}");
            }
            finally
            {
                if (made != null) foreach (var go in made) if (go != null) UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static void Capture(string name, Vector2Int size, List<GameObject> made)
        {
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            s_Camera.targetTexture = rt;
            s_Camera.aspect = size.x / (float)size.y;
            // CanvasScaler Expand by hand (it scales in the player loop): the tighter side fits the 1280 x 720 layout
            float scale = Mathf.Min(size.x / 1280f, size.y / 720f);
            foreach (var go in made)
                foreach (var canvas in go.GetComponentsInChildren<Canvas>(true))
                    if (canvas.isRootCanvas && canvas.renderMode != RenderMode.WorldSpace) canvas.scaleFactor = scale;
            for (int pass = 0; pass < 3; pass++)
            {
                Canvas.ForceUpdateCanvases();
                foreach (var go in made)
                {
                    foreach (var r in go.GetComponentsInChildren<RectTransform>(false).Where(r => r.GetComponent<LayoutGroup>() != null).Reverse())
                        LayoutRebuilder.ForceRebuildLayoutImmediate(r);
                    foreach (var b in go.GetComponentsInChildren<UiBacking>(false)) b.Refit();
                }
            }
            Canvas.ForceUpdateCanvases();
            s_Camera.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes($"{Out}/{name}_{size.x}x{size.y}.png", tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            s_Camera.targetTexture = null;
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }

        static Texture2D Back(string path)
        {
            if (path == null || !File.Exists(path)) return null;
            if (s_Backs.TryGetValue(path, out var t)) return t;
            t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(path));
            return s_Backs[path] = t;
        }

        static GameObject Make(string prefab) => (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/{prefab}.prefab"));

        static object Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, args);

        static void On(Component c, bool on = true) { if (c != null) c.gameObject.SetActive(on); }
        static void On(GameObject g, bool on = true) { if (g != null) g.SetActive(on); }

        static T Add<T>(T prefab, Transform parent) where T : Component
        {
            var t = UnityEngine.Object.Instantiate(prefab, parent, false);
            t.gameObject.SetActive(true);
            return t;
        }

        static Sprite ItemIcon(byte shape)
        {
            var visuals = AssetDatabase.LoadAssetAtPath<ItemVisuals>("Assets/_Game/Data/ItemVisuals.asset");
            return visuals != null && visuals.Icons != null && shape < visuals.Icons.Length ? visuals.Icons[shape] : null;
        }

        // ------------------------------------------------------------------ HUD

        static GameHUD Hud(out GameObject go)
        {
            go = Make("HUD");
            var hud = go.GetComponent<GameHUD>();
            On(hud.Content);
            On(hud.TabletScreen, false);
            On(hud.LoadingFade, false);
            On(hud.RunOver, false);
            foreach (var g in new Component[] { hud.HitFlash, hud.GasVignette, hud.GasTint, hud.LaughText, hud.GasText, hud.DownedTint,
                         hud.DownedText, hud.HatchTint, hud.HatchText, hud.RouteCountdown, hud.HatchMarker, hud.HitArc, hud.ReticleRing })
                On(g, false);
            On(hud.AlarmFrame, false);
            On(hud.Banner, false);
            On(hud.GainLabel, false);
            hud.ReticleGlyph.rectTransform.sizeDelta = new Vector2(5, 5);
            return hud;
        }

        static void Hint(GameHUD hud, string key, string key2, string text, bool dim = false)
        {
            var row = Add(hud.HintPrefab, hud.HintStack);
            row.First.Key.text = key;
            On(row.First.Cap);
            On(row.First.Mouse, false);
            On(row.Second, key2 != null);
            if (key2 != null) row.Second.Key.text = key2;
            row.Label.text = text;
            row.Group.alpha = dim ? GameHUD.HintAlpha * 0.55f : GameHUD.HintAlpha;
        }

        static List<GameObject> HudPlay()
        {
            var hud = Hud(out var go);
            hud.HouseLabel.text = "Больница «Мега-Лаб»";
            hud.QuotaLabel.text = "42 / 120";
            hud.QuotaBar.Set(0.35f, UiPalette.MarkOrange);
            On(hud.GainLabel);
            hud.GainLabel.text = "+20";
            On(hud.ClockPanel);
            hud.ClockPanel.color = UiPalette.HeatSteel(0.33f);
            hud.HouseTime.text = "1:24";
            hud.ClockTime.text = "41%";
            hud.ClockNext.text = "3:00";
            for (int i = 0; i < hud.AwarenessCells.Length; i++) hud.AwarenessCells[i].color = i < 5 ? UiPalette.Amber : UiPalette.SegmentOff;
            // two stage notches, as HudClock leaves them (patrol, search), in the gaps after the 6th and the 9th segment
            for (int i = 0; i < hud.ClockTicks.Length; i++)
            {
                On(hud.ClockTicks[i], i < 2);
                if (i >= 2) continue;
                var a = hud.AwarenessCells[i == 0 ? 5 : 8].rectTransform;
                var b = hud.AwarenessCells[i == 0 ? 6 : 9].rectTransform;
                float x = (a.anchoredPosition.x + a.rect.width + b.anchoredPosition.x) * 0.5f / ((RectTransform)a.parent).rect.width;
                hud.ClockTicks[i].anchorMin = new Vector2(x, 0f);
                hud.ClockTicks[i].anchorMax = new Vector2(x, 1f);
            }
            On(hud.ObjectiveNote);
            foreach (var (line, done) in new[] { ("Найдите выход", true), ("<b>Найдите заложника</b>", false), ("Наберите топливо на поездку", false) })
            {
                var row = Add(hud.TaskRowPrefab, hud.TaskRows);
                On(row.Tick, done);
                row.Label.text = line;
                row.Label.color = done ? UiPalette.InkFaint : UiPalette.Pen;
            }
            if (hud.ErrandNote != null)
            {
                On(hud.ErrandNote);
                On(hud.ErrandRow.Tick, false);
                hud.ErrandRow.Label.text = "Исследовать район 0/1";
            }
            On(hud.TeamList);
            foreach (var (nick, slot, legs, state) in new[] { ("Саша", 1, true, ""), ("Лёша", 2, false, ""), ("Петя", 3, false, "лежит") })
            {
                var row = Add(hud.TeamRowPrefab, hud.TeamList);
                row.Name.text = nick;
                row.Name.color = UiPalette.EtchOf(Stealth.Player.PlayerLooks.TeamColor(slot));
                On(row.State, state.Length > 0);
                row.State.text = state;
                row.State.color = UiPalette.Alert;
                On(row.Legs, legs);
                On(row.Lungs, false);
            }
            hud.Eye.sprite = hud.EyeSprites[3];
            hud.Eye.color = Color.Lerp(UiPalette.EtchFaint, UiPalette.Amber, 0.45f);
            hud.Speaker.sprite = hud.SpeakerSprites[2];
            hud.Speaker.color = UiPalette.Glow;
            for (int i = 0; i < hud.EyeCells.Length; i++) hud.EyeCells[i].color = i < 3 ? UiPalette.Amber : UiPalette.SegmentOff;
            for (int i = 0; i < hud.NoiseCells.Length; i++) hud.NoiseCells[i].color = i < 5 ? UiPalette.Glow : UiPalette.SegmentOff;
            On(hud.HackGauge);
            for (int i = 0; i < hud.HackCells.Length; i++) { On(hud.HackCells[i], i < 3); hud.HackCells[i].color = i < 2 ? UiPalette.Glow : UiPalette.SegmentOff; }
            var conditions = new[] { Stealth.Player.Condition.Legs, Stealth.Player.Condition.Coffee, Stealth.Player.Condition.Dizzy };
            for (int i = 0; i < hud.StatusIcons.Length; i++)
            {
                On(hud.StatusIcons[i], i < conditions.Length);
                if (i >= conditions.Length) continue;
                hud.StatusIcons[i].sprite = hud.StatusSprites[(int)conditions[i]];
                hud.StatusIcons[i].color = Stealth.Player.StatusRules.Lasting(conditions[i]) ? UiPalette.Alert : UiPalette.Amber;
            }
            for (int i = 0; i < hud.HackSlots.Length; i++)
            {
                On(hud.HackSlots[i], i < 3);
                bool taken = i == 2;
                hud.HackSlots[i].sprite = taken ? hud.HackKindIcons[0] : hud.HackFree;
                hud.HackSlots[i].color = taken ? UiPalette.PaperShade : UiPalette.MarkBlue;
            }
            Hint(hud, "Tab", null, "Рюкзак", true);
            Hint(hud, "Q", null, "Пометить");
            Hint(hud, "E", null, "Взломать");
            hud.ReticleGlyph.sprite = hud.ReticleSprites[4];
            hud.ReticleGlyph.rectTransform.sizeDelta = new Vector2(30, 30);
            On(hud.ReticleRing);
            hud.ReticleRing.fillAmount = 0.4f;
            On(hud.Banner);
            hud.Banner.alpha = 1f;
            hud.BannerLabel.text = "Сейф открыт: +60 топлива";
            On(hud.AlarmFrame);
            hud.AlarmLabel.text = "НАРУШИТЕЛЬ · ЭТАЖ 2";
            foreach (var e in hud.AlarmEdges) e.color = UiPalette.Danger.A(0.5f);
            var marker = Add(hud.SuspicionPrefab, hud.IconLayer);
            marker.Show(new Vector2(820, 420), 1f, true, 0.6f, UiMath.SuspicionColor(0.6f, false, 0f), "?", UiPalette.Caution);
            var marker2 = Add(hud.SuspicionPrefab, hud.IconLayer);
            marker2.Show(new Vector2(470, 400), 0.9f, false, 0f, Color.clear, "!", UiPalette.Danger);
            var callout = Add(hud.CalloutPrefab, hud.CalloutLayer);
            callout.Rect.anchoredPosition = new Vector2(1000, 380);
            callout.Diamond.color = Stealth.Player.PlayerLooks.TeamColor(1);
            callout.Label.text = "14 м";
            callout.Label.color = Stealth.Player.PlayerLooks.TeamColor(1);
            var mate = Add(hud.TeamMarkerPrefab, hud.MarkerLayer);
            mate.Rect.anchoredPosition = new Vector2(330, 330);
            On(mate.Cross);
            mate.Label.text = "Петя · 9 м";
            mate.Label.color = UiPalette.Danger;
            On(hud.HatchMarker);
            hud.HatchMarker.anchoredPosition = new Vector2(1150, 300);
            hud.HatchLabel.text = "18 м";
            hud.Stamina.Set(0.6f, UiPalette.OnWorld.A(0.8f));
            On(hud.Stamina);
            var arc = Add(hud.ArcPrefab, hud.ArcLayer);
            arc.Set(40f, 44f, 34f, 2.6f, UiPalette.MarkOrange.A(0.8f));
            var inv = Make("Inventory");
            InventoryCompact(inv.GetComponent<InventoryUI>());
            return new List<GameObject> { go, inv };
        }

        static void InventoryCompact(InventoryUI ui)
        {
            ui.Panel.localScale = Vector3.one * InventoryUI.CompactScale;
            On(ui.BenchPanel, false);
            On(ui.BeltPanel, false);
            On(ui.Tooltip, false);
            ui.ValueLabel.text = "34 очк.";
            Items(ui, false);
        }

        static void Items(InventoryUI ui, bool hand)
        {
            void Item(RectTransform layer, Vector2Int at, Vector2Int cells, byte shape)
            {
                var all = new List<Vector2Int>();
                for (int x = 0; x < cells.x; x++) for (int y = 0; y < cells.y; y++) all.Add(new Vector2Int(x, y));
                foreach (var cell in all) Add(ui.BlockPrefab, layer).Set(cell, at, InventoryUI.Cell, all, ItemTypes.ColorOf(shape), 1f);
                var icon = ItemIcon(shape);
                if (icon == null) return;
                var img = new GameObject("Icon", typeof(RectTransform)).AddComponent<Image>();
                img.transform.SetParent(layer, false);
                img.sprite = icon;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0, 1);
                img.rectTransform.sizeDelta = new Vector2(cells.x * InventoryUI.Cell - 2, cells.y * InventoryUI.Cell - 2);
                img.rectTransform.anchoredPosition = new Vector2((at.x + cells.x / 2f) * InventoryUI.Cell, -(at.y + cells.y / 2f) * InventoryUI.Cell);
            }
            Item(ui.ItemLayer, new Vector2Int(0, 0), new Vector2Int(2, 1), ItemCatalog.Flashlight);
            Item(ui.ItemLayer, new Vector2Int(3, 0), new Vector2Int(1, 2), ItemCatalog.Battery);
            Item(ui.ItemLayer, new Vector2Int(4, 1), new Vector2Int(2, 2), ItemCatalog.Medkit);
            // (one of every type: loot, a thing for the hand, a worn one, a special one)
            Item(ui.ItemLayer, new Vector2Int(0, 1), new Vector2Int(2, 2), ItemCatalog.Book);
            Item(ui.ItemLayer, new Vector2Int(2, 2), new Vector2Int(2, 2), ItemCatalog.Boots);
            Item(ui.ItemLayer, new Vector2Int(4, 0), new Vector2Int(1, 1), ItemCatalog.Key);
            if (!hand) return;
            // (in the middle of its slot, as InventorySlotsView puts it)
            void Middle(ItemSlot slot, int w, int h) => slot.Items.anchoredPosition = new Vector2(-w, h) * (InventoryUI.Cell / 2f);
            foreach (var slot in ui.Slots)
                if (slot.X == Stealth.Player.Backpack.HandX) { Middle(slot, 1, 2); Item(slot.Items, new Vector2Int(0, 0), new Vector2Int(1, 2), ItemCatalog.Coffee); }
                else if (slot.X == Stealth.Player.Backpack.QuickX0) { Middle(slot, 1, 1); Item(slot.Items, new Vector2Int(0, 0), new Vector2Int(1, 1), ItemCatalog.Bandage); }
        }

        static List<GameObject> HudTerminal()
        {
            var hud = Hud(out var go);
            hud.HouseLabel.text = "Офис «Ромашка»";
            hud.QuotaLabel.text = "120 / 120";
            hud.QuotaLabel.color = UiPalette.Good;
            hud.QuotaBar.Set(1f, UiPalette.MarkGreen);
            // (the list lies on the hacking terminal's monitor in the game: here it is shown where the canvas sits in the HUD)
            var screens = go.GetComponentInChildren<TerminalScreens>(true);
            On(screens.HackScreen);
            screens.HackTitle.text = "Взлом · зарядов: 2";
            var names = new[] { ("Охранник", 0, false, 0f), ("Охранник 2", 0, true, 0f), ("Камера", 7, false, 0.55f), ("Паук", 5, false, 0f), ("Датчик движения", 9, false, 0f), ("Лазер", 10, false, 0f) };
            for (int i = 0; i < names.Length; i++)
            {
                var (n, kind, hacked, share) = names[i];
                var row = Add(screens.HackRowTemplate, screens.HackRows);
                row.Icon.sprite = screens.HackKindPictures[Mathf.Min(kind, screens.HackKindPictures.Length - 1)];
                row.Icon.color = hacked ? Color.white.A(0.4f) : Color.white;
                row.Name.text = n;
                row.Name.color = hacked ? UiPalette.EtchFaint : UiPalette.Etch;
                row.State.text = hacked ? "выключен" : share > 0 ? "55%" : "";
                row.State.color = hacked ? UiPalette.EtchFaint : UiPalette.Ready;
                row.Back.color = i == 2 ? UiPalette.MarkYellow.A(0.75f) : Color.clear;
                row.Fill.rectTransform.anchorMax = new Vector2(share, 1f);
                On(row.Fill, share > 0f);
            }
            Hint(hud, "W", "S", "Выбрать");
            Hint(hud, "E", null, "Взломать");
            return new List<GameObject> { go };
        }

        static List<GameObject> HudMap()
        {
            var hud = Hud(out var go);
            On(hud.BigMap);
            var map = hud.BigMap;
            Call(map, "Awake");
            var layout = LevelGenerator.Generate(7, 3);
            var full = new ExplorationMap(layout);
            full.RevealAll();
            var size = map.Viewport.rect.size;
            float scale = Mathf.Min(size.x / layout.SizeX, size.y / layout.SizeZ) * 0.92f;
            Call(map, "Draw", full, 0, scale);
            map.Content.anchoredPosition = -new Vector2(layout.SizeX, layout.SizeZ) / 2f * scale;
            map.Caption.text = "Этаж 1 из " + full.Floors;
            var sketch = new System.Collections.Generic.List<MapRect>();
            MapSketch.Build(full, 0, null, sketch);
            var walls = new System.Collections.Generic.List<Rect>();
            MapView.InkOf(sketch, scale, walls);
            void Icon(Vector2 at, Color c, string label, int shape)
            {
                var icon = Add(map.IconPrefab, map.IconLayer);
                icon.Rect.anchoredPosition = at * scale;
                On(icon.Arrow, shape == 0);
                On(icon.Dot, shape == 1);
                On(icon.Diamond, shape == 2);
                On(icon.Glyph, shape == 3);
                (shape switch { 0 => icon.Arrow, 1 => icon.Dot, 2 => icon.Diamond, _ => icon.Glyph }).color = c;
                On(icon.Label, label != null);
                if (label != null)
                {
                    icon.Label.text = label; icon.Label.color = UiPalette.Etch;
                    MapView.PlaceLabel(icon, MapView.LabelPlace(at * scale, new Vector2(layout.SizeX, layout.SizeZ) * scale, icon.Label.preferredWidth / 2f, 1f, walls));
                }
            }
            Icon(new Vector2(layout.HatchPosition.x, layout.HatchPosition.z), UiPalette.MarkBlue, "вход", 2);
            Icon(new Vector2(layout.ExitHatchPosition.x, layout.ExitHatchPosition.z), UiPalette.MarkGreen, "выход", 2);
            Icon(new Vector2(layout.SizeX * 0.4f, layout.SizeZ * 0.5f), UiPalette.Etch, null, 0);
            Icon(new Vector2(layout.SizeX * 0.6f, layout.SizeZ * 0.3f), UiPalette.Stamp, null, 3);
            Icon(new Vector2(layout.SizeX * 0.3f, layout.SizeZ * 0.7f), UiPalette.MarkOrange, null, 1);
            Hint(hud, "A", "D", "Этаж");
            return new List<GameObject> { go };
        }

        static List<GameObject> HudMoments()
        {
            var hud = Hud(out var go);
            hud.HouseLabel.text = "Склад «Север»";
            hud.QuotaLabel.text = "0 / 80";
            hud.QuotaBar.Set(0f, UiPalette.MarkOrange);
            On(hud.EntryBanner);
            hud.EntryBanner.alpha = 1f;
            On(hud.RunOver);
            hud.RunOverTotal.text = "Итого за забег: 412";
            On(hud.HatchText);
            hud.HatchText.text = "Ждём: Саша, Лёша";
            On(hud.HatchTint);
            return new List<GameObject> { go };
        }

        /// <summary>The report's second page: the map of a run on the drive into the first house of a column.</summary>
        static List<GameObject> DriveMap(string prefab, int depth, float progress, int houses = Stealth.Game.RunMap.Planned)
        {
            var shown = HudStats(prefab);
            var report = shown[0].GetComponent<DriveReportView>();
            On(report.Results, false);
            On(report.Map);
            var map = new Stealth.Game.RunMap(622765233, houses: houses);
            int from = Stealth.Game.RouteBoard.FromLane(map, depth, 0, -1);
            Canvas.ForceUpdateCanvases();
            do report.Map.Show(map, from, depth, 0, progress);
            while (!report.Map.Whole);
            return shown;
        }

        static List<GameObject> HudStats(string prefab)
        {
            // the report stands in the world (before the car's windscreen, on the van's own screens); for the sheet it is put on the screen
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/{prefab}.prefab"));
            var report = go.GetComponent<DriveReportView>();
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = s_Camera;
            canvas.planeDistance = 1f;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
            On(report.Panel);
            report.Header.text = "Итоги: Больница «Мега-Лаб»";
            var rows = new[] { ("Саша", 1, "Кормилец команды", "принёс 140 топлива"), ("Лёша", 2, "Любитель полежать", "падал 3 раза"), ("Петя", 3, "Самый многословный", "говорил 4 минуты"),
                ("Жора", 0, "Кормилец команды", "принёс 90 топлива"), ("Коля", 4, "Любитель полежать", "падал 2 раза"), ("Аня", 5, "Самый многословный", "говорила 3 минуты") };
            report.Fit(rows.Length);
            for (int i = 0; i < report.Rows.Length; i++)
            {
                var row = report.Rows[i];
                On(row, i < rows.Length);
                if (i >= rows.Length) continue;
                var (nick, slot, title, did) = rows[i];
                var team = Stealth.Player.PlayerLooks.TeamColor(slot);
                row.Name.text = nick;
                row.Name.color = UiPalette.EtchOf(team);
                row.Bar.color = team;
                row.Title.text = title;
                row.Did.text = did;
                row.Numbers.text = "топливо 40 · падений 1 · поднял 2 · 312 м";
            }
            return new List<GameObject> { go };
        }

        static List<GameObject> Safe()
        {
            var hud = Hud(out var go);
            On(hud.Content);
            var view = go.GetComponentInChildren<SafeCrackView>(true);
            On(view.Root);
            Call(view, "Build", 60);
            view.Dial.localRotation = Quaternion.Euler(0, 0, 37f / 60f * 360f);
            view.Readout.text = "37";
            string[] digits = { "37", "--", "" };
            for (int i = 0; i < 3; i++)
            {
                view.SlotTexts[i].text = digits[i];
                view.SlotTexts[i].color = i == 0 ? UiPalette.Good : UiPalette.Pen;
                view.SlotGlows[i].color = i == 0 ? UiPalette.MarkGreen.A(0.6f) : i == 1 ? UiPalette.MarkYellow.A(0.55f) : Color.clear;
                view.SlotLeds[i].color = i == 0 ? UiPalette.MarkGreen : i == 1 ? UiPalette.MarkYellow : UiPalette.PaperShade;
            }
            On(view.Flash, false);
            On(view.FaceFlash, false);
            On(view.Ring, false);
            Call(view, "DrawScope", 0f, 0.7f, view.Trace, view.TraceLine, view.TraceGlow);
            view.Hint.text = "Мышь — крутить · ЛКМ — попробовать · Пробел — уйти";
            return new List<GameObject> { go };
        }

        static List<GameObject> Start()
        {
            var hud = Hud(out var go);
            On(hud.Content, false);
            var view = go.GetComponentInChildren<StartScreen>(true);
            On(view.Root);
            var players = new[] { ("Жора", 0, true), ("Саша", 1, false) };
            for (int i = 0; i < view.Slots.Length; i++)
            {
                var v = view.Slots[i];
                On(v, i < players.Length);
                if (i >= players.Length) continue;
                var (nick, slot, mine) = players[i];
                v.Rect.anchoredPosition = new Vector2(400 + i * 240, 330);
                v.Name.text = nick;
                v.Name.color = UiPalette.InkOf(Stealth.Player.PlayerLooks.TeamColor(slot));
                On(v.LookName, mine);
                On(v.LookPrev, mine);
                On(v.LookNext, mine);
                v.LookName.text = "Ночная смена";
                On(v.Status, !mine);
                v.Status.text = "выбирает…";
            }
            return new List<GameObject> { go };
        }

        /// <summary>The car upgrade bench: the engine half way, the trunk at its top, Linus's backpack (5 x 3) short of things, the teleport, the planned two.</summary>
        /// <summary>The radio station's sheet: three radios open, the jamming one picked.</summary>
        static List<GameObject> Radios()
        {
            const int open = 3, picked = 1;
            var hud = Hud(out var go);
            On(hud.Content, false);
            var view = go.GetComponentInChildren<CampPickScreen>(true);
            On(view.Root);
            view.Title.text = Loc.T("camp.radio");
            On(view.Effect);
            view.Effect.text = Loc.T(Audio.RadioRules.EffectKey((Audio.RadioKind)picked));
            for (int i = 0; i < view.Cards.Length; i++)
            {
                var v = view.Cards[i];
                On(v.Icon, i < open);
                On(v.Unknown, i >= open);
                On(v.Name, i < open);
                v.Icon.sprite = view.RadioIcons[i];
                v.Name.text = Loc.T(Audio.RadioRules.NameKey((Audio.RadioKind)i));
                On(v.Picked, i == picked);
                On(v.PickedStamp, i == picked);
                v.Plate.color = i == picked ? UiPalette.PickedSteel : i < open ? Color.white : UiPalette.ClosedSteel;
            }
            return new List<GameObject> { go };
        }

        static List<GameObject> Upgrades()
        {
            var hud = Hud(out var go);
            On(hud.Content, false);
            var view = go.GetComponentInChildren<CarUpgradeScreen>(true);
            On(view.Root);
            var book = new Vehicles.CarUpgradeBook(7, null, null);
            int[] levels = { 1, 3, 0, 0, 0, 0 };
            for (int i = 0; i < view.Cards.Length; i++)
            {
                var v = view.Cards[i];
                var u = (Vehicles.CarUpgrade)i;
                int max = Vehicles.CarUpgrades.MaxLevel(u), level = levels[i];
                bool planned = max == 0, top = !planned && level >= max;
                v.Name.text = Loc.T(Game.GameManager.UpgradeKey(u));
                v.What.text = Loc.T(Game.GameManager.UpgradeKey(u) + ".what");
                string status = i switch { 0 => "10%", 1 => "3", 2 => "5 × 3", _ => "" };
                On(v.StatusLabel, status.Length > 0);
                On(v.Status, status.Length > 0);
                if (status.Length > 0) { v.StatusLabel.text = Loc.T(Game.GameManager.UpgradeKey(u) + ".status"); v.Status.text = status; }
                for (int b = 0; b < v.Boxes.Length; b++) { On(v.Boxes[b], b < max); On(v.Ticks[b], b < level); }
                On(v.Planned, planned);
                On(v.Done, top);
                var recipe = planned || top ? null : book.Recipe(u, level + 1);
                On(v.Recipe, recipe != null);
                On(v.Raise, recipe != null);
                if (recipe == null) continue;
                bool all = i != 2;
                for (int k = 0; k < v.Things.Length; k++)
                {
                    On(v.Things[k], k < recipe.Length);
                    On(v.Marks[k], k < recipe.Length);
                    if (k >= recipe.Length) continue;
                    v.Things[k].sprite = ItemIcon(recipe[k]);
                    bool got = all || k == 0;
                    v.Marks[k].sprite = got ? view.Tick : view.Cross;
                    v.Marks[k].color = got ? UiPalette.Good : UiPalette.Stamp;
                }
                v.Raise.interactable = all;
                v.RaiseLabel.text = Loc.T(all ? "upgrade.raise" : "upgrade.missing");
            }
            return new List<GameObject> { go };
        }

        static List<GameObject> Inventory()
        {
            var inv = Make("Inventory");
            var ui = inv.GetComponent<InventoryUI>();
            ui.Panel.localScale = Vector3.one;
            On(ui.Header);
            ui.ValueLabel.text = "34 очк.";
            On(ui.BenchPanel);
            On(ui.CratesPanel);
            var bench = (RectTransform)ui.BenchPanel.transform;
            ((RectTransform)ui.CratesPanel.transform).anchoredPosition = new Vector2(0f, bench.anchoredPosition.y + bench.sizeDelta.y + InventoryCratesView.OverBench);
            On(ui.BeltPanel);
            if (ui.BodyPanel != null) ui.BodyPanel.alpha = 1f;
            On(ui.LegsMark);
            Items(ui, true);
            ui.RadioIcon.sprite = ui.RadioIcons[(int)Audio.RadioKind.Drift];
            ui.RadioName.text = Loc.T(Audio.RadioRules.NameKey(Audio.RadioKind.Drift));
            On(ui.Tooltip);
            ui.Tooltip.text = Loc.T(Audio.RadioRules.EffectKey(Audio.RadioKind.Drift));
            ui.Tooltip.rectTransform.sizeDelta = new Vector2(420, 42);
            ui.Tooltip.rectTransform.anchoredPosition = new Vector2(760, 330);
            ui.ResultLabel.text = "Результат неизвестен";
            return new List<GameObject> { inv };
        }

        // ------------------------------------------------------------------ menus and panels

        static List<GameObject> Loading(string title, float share, bool failed = false)
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            var view = menu.Loading;
            On(view);
            On(view.Quit, failed);
            view.Title.text = title;
            view.Word.text = Loc.T(failed ? "loading.failed" : "boot.loading");
            view.Bar.Set(share, UiPalette.Amber);
            view.Percent.text = $"{share * 100f:0}%";
            return new List<GameObject> { go };
        }

        static List<GameObject> MenuMain()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            menu.Version.text = Stealth.Game.GameVersion.Text;
            menu.SteamStatus.text = "Steam: Жора";
            menu.LocalCaption.text = "По локальной сети";
            menu.FriendsStatus.text = "Друзья в игре:";
            foreach (var (n, p) in new[] { ("Саша", "2/6"), ("Лёша", "1/6") })
            {
                var row = Add(menu.FriendRowPrefab, menu.FriendList);
                row.Label.text = $"{n} · {p}";
            }
            return new List<GameObject> { go };
        }

        /// <summary>The lobby as its host sees it: four of six in, a hard run without spiders.</summary>
        static List<GameObject> MenuLobby()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.Lobby);
            string[] names = { "Жора · хост", "Саша", "Лёша", "Коля" };
            for (int i = 0; i < menu.Lobby.Places.Length; i++)
            {
                bool taken = i < names.Length;
                menu.Lobby.Places[i].text = taken ? names[i] : Loc.T("lobby.free");
                menu.Lobby.Places[i].color = taken ? UiPalette.EtchOf(Stealth.Player.PlayerLooks.TeamColor(i)) : UiPalette.EtchFaint;
            }
            menu.Lobby.Difficulty.GetComponentInChildren<Text>().text = Loc.F("lobby.difficulty", Loc.T("lobby.difficulty_hard"));
            menu.Lobby.Length.GetComponentInChildren<Text>().text = Loc.F("lobby.length", 12);
            menu.Lobby.NoSpiders.isOn = true;
            menu.Lobby.Status.text = Loc.F("lobby.from_house", 4); // (every line the page can have)
            On(menu.Lobby.Status);
            return new List<GameObject> { go };
        }

        /// <summary>The saved runs: enough for a second page, one of them with a full team.</summary>
        static List<GameObject> MenuSaves()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.SavedRuns);
            string[] names = { "Жора", "Саша", "Лёша", "Коля", "Константинопольский", "Петя" };
            var runs = new List<Stealth.Game.RunSave>();
            for (int i = 0; i < 8; i++)
            {
                var run = new Stealth.Game.RunSave { Id = $"r{i}", RunSeed = 1, HouseSeed = 101 + i * 37, House = i, SavedAt = 1798700000 - i * 90000, Steam = i != 3 };
                run.Terms = new Stealth.Game.RunTerms { Difficulty = Stealth.Game.RunTerms.Difficulties[i % 3], Length = Stealth.Game.RunTerms.Lengths[(i + 1) % 3], NoSpiders = i == 0 };
                for (int p = 0; p < (i == 0 ? 6 : 1 + i % 4); p++) run.Team.Add(new Stealth.Game.SavedMember { Slot = p, Name = names[p] });
                runs.Add(run);
            }
            menu.SavedRuns.ShowSample(runs);
            return new List<GameObject> { go };
        }

        static List<GameObject> MenuPause()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.PausePage);
            menu.Role.text = "Хост · 3 игрока";
            return new List<GameObject> { go };
        }

        /// <summary>The character editor's page; the picture is the stage's last render (Stealth → Human Look Pictures draws one).</summary>
        static List<GameObject> MenuLook()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.LookPage);
            menu.LookHair.GetComponentInChildren<Text>().text = "Причёска: короткое афро";
            menu.LookTone.GetComponentInChildren<Text>().text = "Цвет волос: каштановый";
            menu.LookBrow.GetComponentInChildren<Text>().text = "Брови: прямые";
            menu.LookEyes.GetComponentInChildren<Text>().text = "Глаза: карие";
            menu.LookZoom.GetComponentInChildren<Text>().text = "Лицо";
            menu.LookDelete.GetComponentInChildren<Text>().text = "Удалить";
            menu.LookNumber.text = "2 / 3";
            menu.LookName.text = "Ночной админ";
            string[] wear = { "Верх: жилет", "Брюки: джинсы", "Обувь: красные кеды", "На голове: берет", "Очки: нет", "Борода: щетина" };
            for (int i = 0; i < menu.LookWear.Length && i < wear.Length; i++) menu.LookWear[i].GetComponentInChildren<Text>().text = wear[i];
            float[] values = { 0f, 0.3f, -0.4f, 0.2f, 0.5f };
            for (int i = 0; i < menu.LookSliders.Length && i < values.Length; i++) menu.LookSliders[i].value = values[i];
            return new List<GameObject> { go };
        }

        /// <summary>The settings' menu of pages.</summary>
        static List<GameObject> MenuSettings()
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.SettingsPage);
            On(menu.SettingsMenu);
            return new List<GameObject> { go };
        }

        /// <summary>One page of the settings, with sample values.</summary>
        static List<GameObject> MenuSettingsPage(Stealth.Player.SettingsTab tab)
        {
            var go = Make("Menu");
            var menu = go.GetComponent<GameMenu>();
            On(go.GetComponentInChildren<StudioSplash>(true), false);
            On(menu.MainPage, false);
            On(menu.SettingsPage);
            On(menu.SettingsMenu, false);
            On(menu.TabPages[System.Array.IndexOf(Stealth.Player.SettingsRules.Tabs, tab)]);
            menu.SensitivityLabel.text = "Чувствительность мыши: 0.12";
            menu.FovLabel.text = "Поле зрения: 80°";
            menu.VolumeLabel.text = "Громкость: 80%";
            menu.MusicLabel.text = "Музыка: 50%";
            menu.Sensitivity.value = 0.12f;
            menu.Fov.value = 80;
            menu.Volume.value = 0.8f;
            menu.Music.value = 0.5f;
            menu.InvertY.isOn = false;
            menu.HeadBob.isOn = true;
            menu.Language.GetComponentInChildren<Text>().text = "Язык: русский";
            menu.VoiceMode.GetComponentInChildren<Text>().text = "Голос: по нажатию V";
            menu.VoiceDevice.GetComponentInChildren<Text>().text = "Микрофон: по умолчанию";
            menu.MicSensitivityLabel.text = "Чувствительность: 40%";
            menu.MicLevelLabel.text = "Уровень микрофона";
            menu.MicLevel.value = 0.55f;
            menu.VoiceVolumeLabel.text = "Громкость голосов: 100%";
            menu.VoiceVolume.value = 1f;
            menu.SmoothingLabel.text = "Сглаживание: TAA";
            menu.TextureSizeLabel.text = "Размер текстур: половина (1K)";
            menu.LightBudgetLabel.text = "Тени ламп: много";
            menu.LightReachLabel.text = "Дальность света: без ограничения";
            if (tab == Stealth.Player.SettingsTab.Controls)
            {
                try { Call(menu.KeysPanel, "Build"); } catch (Exception e) { Debug.LogWarning("[UiSheet] controls: " + e.Message); }
                menu.KeysPanel.Hint.text = "Нажмите на клавишу, чтобы переназначить";
            }
            return new List<GameObject> { go };
        }

        static List<GameObject> Cheats()
        {
            Hud(out var go);
            var cheats = go.GetComponentInChildren<CheatPanel>(true);
            On(cheats.Root);
            cheats.Invulnerable.GetComponentInChildren<Text>().text = "Неуязвимость: выкл";
            cheats.Invisible.GetComponentInChildren<Text>().text = "Невидимость: вкл";
            return new List<GameObject> { go };
        }

        // ------------------------------------------------------------------ the world's signs

        static void WorldShot()
        {
            GameObject board = null, sign = null, sign2 = null;
            try
            {
                s_Back.enabled = false;
                board = Make("StashBoard");
                board.transform.position = new Vector3(-1.4f, 1.6f, 4f);
                sign = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/Elements/RouteSign.prefab"));
                sign.transform.position = new Vector3(1.6f, 1.8f, 4f);
                var view = sign.GetComponent<RouteSignView>();
                view.ShowIcons(Stealth.Level.HouseKind.Hospital);
                view.Show("Больница", 240, "");
                view.Frame.color = UiPalette.PaperShade;
                // and one with a status under the name, a long name and a free way
                sign2 = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Ui}/Elements/RouteSign.prefab"));
                sign2.transform.position = new Vector3(1.6f, 0.9f, 4f);
                var view2 = sign2.GetComponent<RouteSignView>();
                view2.ShowIcons(Stealth.Level.HouseKind.Abandoned);
                view2.Show("Заброшенный комплекс", 0, "Едем через 4…");
                view2.Frame.color = UiPalette.MarkOrange;
                var b = board.GetComponent<StashBoard>();
                b.ValueLabel.text = "Склад: 86 очк.";
                foreach (var c in new[] { board.GetComponent<Canvas>(), sign.GetComponent<Canvas>(), sign2.GetComponent<Canvas>() }) c.worldCamera = s_Camera;
                s_Camera.transform.position = Vector3.zero;
                s_Camera.transform.rotation = Quaternion.identity;
                s_Camera.fieldOfView = 60f;
                s_Camera.cullingMask = ~0;
                Capture("world", new Vector2Int(1600, 900), new List<GameObject> { board, sign, sign2 });
            }
            catch (Exception e)
            {
                Debug.LogError($"[UiSheet] world: {e}");
            }
            finally
            {
                if (board != null) UnityEngine.Object.DestroyImmediate(board);
                if (sign != null) UnityEngine.Object.DestroyImmediate(sign);
                if (sign2 != null) UnityEngine.Object.DestroyImmediate(sign2);
            }
        }
    }
}
