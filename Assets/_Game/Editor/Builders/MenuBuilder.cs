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
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.CheatPanelBuilder;
using static Stealth.EditorTools.MinigameBuilder;
using static Stealth.EditorTools.InventoryScreenBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's menus (see <see cref="UIBuilder"/>): the pause menu, the settings sheet and its pages (sound, controls, gameplay, graphics), the key rebinding panel, the studio's splash.
    /// </summary>
    public static class MenuBuilder
    {
        internal static GameObject BuildMenu(UiElements e)
        {
            var root = CanvasRoot("Menu", 100, true);
            var menu = root.AddComponent<GameMenu>();

            // Main menu: papers on a desk — the form with the ways to play on a clip, the friends on a sticky note.
            var main = Stretch(root.transform, "Main");
            menu.MainPage = main.gameObject;
            var bg = Img(main, UiPalette.Desk);
            bg.raycastTarget = true;
            Img(Stretch(main, "Vignette", -80f), UiPalette.DeskDeep.A(0.9f), S("Vignette"));
            var (sheet, _) = Sheet(main, "Sheet", TopCenter, TopCenter, new Vector2(-190, -54), new Vector2(480, 640));
            sheet.localEulerAngles = new Vector3(0, 0, 0.6f);
            Clip(sheet, new Vector2(0, 0));
            var col = Column(main, "Column", new Vector2(-190, -84), 420);
            ColumnTitle(col, L("menu.game_title"), 32);
            Spacer(col, 12);
            menu.SteamStatus = ColumnText(col, "SteamStatus", "Steam", 14, 22, Face.Caps, color: UiPalette.InkSoft);
            menu.HostSteam = ButtonIn(e, col, "HostSteam", L("menu.host_steam"), 44);
            Spacer(col, 10);
            menu.LocalCaption = ColumnText(col, "LocalCaption", "LAN", 14, 22, Face.Caps, color: UiPalette.InkSoft);
            menu.HostLocal = ButtonIn(e, col, "HostLocal", L("menu.host_local"), 36);
            var row = R(col, "JoinRow", Center, Center, Vector2.zero, Vector2.zero);
            Fixed(row, 34);
            var hr = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hr.spacing = 8;
            hr.childControlWidth = hr.childControlHeight = true;
            hr.childForceExpandWidth = false;
            hr.childForceExpandHeight = true;
            menu.Address = Instance<InputField>(e.InputField, row, "Address");
            menu.Address.text = "127.0.0.1";
            menu.Address.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            menu.Join = ButtonIn(e, row, "Join", L("menu.join_ip"), 34);
            menu.Join.GetComponent<LayoutElement>().preferredWidth = 190;
            Spacer(col, 8);
            menu.NetStatus = ColumnText(col, "NetStatus", "", 14, 22, Face.Bold, color: UiPalette.Stamp);
            menu.MainLook = ButtonIn(e, col, "Look", L("menu.look"), 30);
            menu.MainSettings = ButtonIn(e, col, "Settings", L("menu.settings"), 30);
            menu.Quit = ButtonIn(e, col, "Quit", L("menu.quit"), 30);

            // Friends playing right now (Steam): one click to join — a sticky note that grows with the list.
            var friends = R(main, "Friends", TopCenter, TopLeft, new Vector2(80, -150), new Vector2(360, 0));
            friends.localEulerAngles = new Vector3(0, 0, -1f);
            NoteBack(friends, UiPalette.NoteYellow);
            var fl = friends.gameObject.AddComponent<VerticalLayoutGroup>();
            fl.padding = new RectOffset(14, 14, 16, 18);
            fl.spacing = 6;
            fl.childControlWidth = fl.childControlHeight = true;
            fl.childForceExpandWidth = true;
            fl.childForceExpandHeight = false;
            friends.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            ColumnText(friends, "Caption", L("friends.caption"), 26, 30, Face.Hand, color: UiPalette.Pen);
            menu.FriendsStatus = ColumnText(friends, "Status", "", 14, 40, Face.Sans, color: UiPalette.InkSoft);
            menu.FriendList = R(friends, "List", Center, Center, Vector2.zero, Vector2.zero);
            var ll = menu.FriendList.gameObject.AddComponent<VerticalLayoutGroup>();
            ll.spacing = 4;
            ll.childControlWidth = ll.childControlHeight = true;
            ll.childForceExpandWidth = true;
            ll.childForceExpandHeight = false;
            menu.FriendRowPrefab = e.FriendRow;
            menu.RefreshFriends = ButtonIn(e, friends, "Refresh", L("friends.refresh"), 28);

            // Pause menu: the game dimmed, a short form on the left.
            var pause = Stretch(root.transform, "Pause");
            menu.PausePage = pause.gameObject;
            Img(pause, UiPalette.Veil).raycastTarget = true;
            var (pauseSheet, _) = Sheet(pause, "Sheet", TopCenter, TopCenter, new Vector2(-430, -110), new Vector2(340, 330));
            Clip(pauseSheet, new Vector2(0, 0));
            var pc = Column(pause, "Column", new Vector2(-430, -134), 290);
            ColumnTitle(pc, L("menu.pause"), 26);
            menu.Role = ColumnText(pc, "Role", "", 15, 26, Face.Sans, TextAnchor.MiddleCenter, UiPalette.InkSoft);
            menu.Invite = ButtonIn(e, pc, "Invite", L("menu.invite"), 34);
            menu.Resume = ButtonIn(e, pc, "Resume", L("menu.resume"), 34);
            menu.Unstuck = ButtonIn(e, pc, "Unstuck", L("menu.unstuck"), 34);
            menu.PauseSettings = ButtonIn(e, pc, "Settings", L("menu.settings"), 34);
            menu.Leave = ButtonIn(e, pc, "Leave", L("menu.leave"), 34);

            BuildSettings(e, menu, root.transform);

            pause.gameObject.SetActive(false);
            LookBuilder.BuildLookPage(e, menu, root.transform);
            BuildStudioSplash(root.transform);
            return root;
        }

        /// <summary>
        /// The settings (GameMenu): a menu of four pages — a button per page (Stealth.Player.SettingsRules.Tabs order) and Back — and the pages,
        /// each a sheet of its own choices with Default, Apply and Back at its foot. The controls page has the key list beside it.
        /// </summary>
        internal static void BuildSettings(UiElements e, GameMenu menu, Transform root)
        {
            var settings = Stretch(root, "Settings");
            menu.SettingsPage = settings.gameObject;
            Img(settings, UiPalette.Veil.A(0.9f)).raycastTarget = true;

            var list = Stretch(settings, "Menu");
            menu.SettingsMenu = list.gameObject;
            var (listSheet, _) = Sheet(list, "Sheet", TopCenter, TopCenter, new Vector2(0, -150), new Vector2(380, 392));
            Clip(listSheet, new Vector2(0, 0));
            var lc = Column(list, "Column", new Vector2(0, -174), 320, 10f);
            ColumnTitle(lc, L("menu.settings"), 26);
            Spacer(lc, 6);
            var tabs = Stealth.Player.SettingsRules.Tabs;
            menu.TabButtons = new Button[tabs.Length];
            for (int i = 0; i < tabs.Length; i++) menu.TabButtons[i] = ButtonIn(e, lc, tabs[i].ToString(), L(Stealth.Player.SettingsRules.TitleKey(tabs[i])), 40);
            Spacer(lc, 8);
            menu.SettingsBack = ButtonIn(e, lc, "Back", L("menu.back"), 34);

            menu.TabPages = new GameObject[tabs.Length];
            menu.TabDefault = new Button[tabs.Length];
            menu.TabApply = new Button[tabs.Length];
            menu.TabBack = new Button[tabs.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                var tab = tabs[i];
                var page = Stretch(settings, tab.ToString());
                menu.TabPages[i] = page.gameObject;
                var col = tab switch
                {
                    Stealth.Player.SettingsTab.Audio => AudioPage(e, menu, page),
                    Stealth.Player.SettingsTab.Controls => ControlsPage(e, menu, page),
                    Stealth.Player.SettingsTab.Gameplay => GameplayPage(e, menu, page),
                    _ => GraphicsPage(e, menu, page),
                };
                Spacer(col, 14);
                var buttons = R(col, "Buttons", Center, Center, Vector2.zero, Vector2.zero);
                Fixed(buttons, 34);
                var bh = buttons.gameObject.AddComponent<HorizontalLayoutGroup>();
                bh.spacing = 8;
                bh.childControlWidth = bh.childControlHeight = true;
                bh.childForceExpandWidth = bh.childForceExpandHeight = true;
                menu.TabDefault[i] = ButtonIn(e, buttons, "Default", L("menu.defaults"), 34);
                menu.TabApply[i] = ButtonIn(e, buttons, "Apply", L("menu.apply"), 34);
                menu.TabBack[i] = ButtonIn(e, buttons, "Back", L("menu.back"), 34);
                page.gameObject.SetActive(false);
            }
            settings.gameObject.SetActive(false);
        }

        /// <summary>A settings page's sheet and the column on it (the sheet is sized for the column it holds).</summary>
        internal static RectTransform SettingsSheet(RectTransform page, Stealth.Player.SettingsTab tab, Vector2 pos, Vector2 size, Color? paper = null)
        {
            var (sheet, _) = Sheet(page, "Sheet", TopCenter, TopCenter, pos, size, paper);
            Clip(sheet, new Vector2(0, 0));
            var col = Column(page, "Column", pos + new Vector2(0, -24), size.x - 60f);
            ColumnTitle(col, L(Stealth.Player.SettingsRules.TitleKey(tab)), 26);
            Spacer(col, 8);
            return col;
        }

        /// <summary>The audio page: the game's volumes and the voice chat (mode, microphone, sensitivity with a live meter, noise suppression, voices' volume).</summary>
        internal static RectTransform AudioPage(UiElements e, GameMenu menu, RectTransform page)
        {
            var col = SettingsSheet(page, Stealth.Player.SettingsTab.Audio, new Vector2(0, -16), new Vector2(520, 688), UiPalette.CarbonYellow);
            menu.VolumeLabel = ColumnText(col, "VolumeLabel", "", 15, 22);
            menu.Volume = SliderIn(e, col, "Volume", 0f, 1f, false);
            Spacer(col, 4);
            menu.MusicLabel = ColumnText(col, "MusicLabel", "", 15, 22);
            menu.Music = SliderIn(e, col, "Music", 0f, 1f, false);
            Spacer(col, 10);
            ColumnTitle(col, L("menu.voice_title"), 20);
            Spacer(col, 4);
            menu.VoiceMode = ButtonIn(e, col, "VoiceMode", "", 30); // the labels are set by GameMenu
            menu.VoiceDevice = ButtonIn(e, col, "VoiceDevice", "", 30);
            Spacer(col, 4);
            menu.MicSensitivityLabel = ColumnText(col, "MicSensitivityLabel", "", 15, 22);
            menu.MicSensitivity = SliderIn(e, col, "MicSensitivity", 0f, 1f, false);
            menu.MicLevelLabel = ColumnText(col, "MicLevelLabel", "", 15, 22);
            menu.MicLevel = SliderIn(e, col, "MicLevel", 0f, 1f, false);
            menu.MicLevel.interactable = false;
            Spacer(col, 4);
            menu.NoiseSuppression = ToggleIn(e, col, "NoiseSuppression", L("menu.voice_suppress"));
            Spacer(col, 4);
            menu.VoiceVolumeLabel = ColumnText(col, "VoiceVolumeLabel", "", 15, 22);
            menu.VoiceVolume = SliderIn(e, col, "VoiceVolume", 0f, 2f, false);
            return col;
        }

        /// <summary>The controls page: the mouse on its sheet, every key on the list beside it.</summary>
        internal static RectTransform ControlsPage(UiElements e, GameMenu menu, RectTransform page)
        {
            var col = SettingsSheet(page, Stealth.Player.SettingsTab.Controls, new Vector2(-420, -54), new Vector2(380, 360));
            menu.SensitivityLabel = ColumnText(col, "SensitivityLabel", "", 15, 22);
            menu.Sensitivity = SliderIn(e, col, "Sensitivity", 0.02f, 0.4f, false);
            Spacer(col, 8);
            menu.InvertY = ToggleIn(e, col, "InvertY", L("menu.invert_y"));
            menu.CrouchToggle = ToggleIn(e, col, "CrouchToggle", L("menu.crouch_toggle"));
            BuildControlsPanel(e, menu, page);
            return col;
        }

        /// <summary>The gameplay page: field of view, head bob, the language.</summary>
        internal static RectTransform GameplayPage(UiElements e, GameMenu menu, RectTransform page)
        {
            var col = SettingsSheet(page, Stealth.Player.SettingsTab.Gameplay, new Vector2(0, -150), new Vector2(480, 372));
            menu.FovLabel = ColumnText(col, "FovLabel", "", 15, 22);
            menu.Fov = SliderIn(e, col, "Fov", 60f, 100f, true);
            Spacer(col, 8);
            menu.HeadBob = ToggleIn(e, col, "HeadBob", L("menu.head_bob"));
            Spacer(col, 8);
            menu.Language = ButtonIn(e, col, "Language", "", 30); // the label names the language: set by GameMenu
            Spacer(col, 8);
            menu.CampReset = ButtonIn(e, col, "CampReset", L("menu.camp_reset"), 30); // (the host's camp from nothing: GameMenu asks once)
            return col;
        }

        /// <summary>The graphics page: every option of the picture (no presets yet).</summary>
        internal static RectTransform GraphicsPage(UiElements e, GameMenu menu, RectTransform page)
        {
            var col = SettingsSheet(page, Stealth.Player.SettingsTab.Graphics, new Vector2(0, -100), new Vector2(480, 480));
            menu.Smoothing = ListIn(e, col, "Smoothing", Stealth.Player.SmoothingRules.Count, out menu.SmoothingLabel);
            menu.TextureSize = ListIn(e, col, "TextureSize", 3, out menu.TextureSizeLabel);
            Spacer(col, 6);
            menu.LightBudget = ListIn(e, col, "LightBudget", Stealth.Player.LightSettingsRules.Count, out menu.LightBudgetLabel);
            // (the unlimited budget's own switch, under its list: greyed out under any other budget)
            menu.SeenRoomsOnly = ToggleIn(e, col, "SeenRoomsOnly", L("menu.seen_rooms_only"));
            menu.LightReach = ListIn(e, col, "LightReach", Stealth.Player.LightSettingsRules.Count, out menu.LightReachLabel);
            Spacer(col, 6);
            menu.VSync = ToggleIn(e, col, "VSync", L("menu.vsync"));
            menu.ShadowCache = ToggleIn(e, col, "ShadowCache", L("menu.shadow_cache"));
            menu.ShowFps = ToggleIn(e, col, "ShowFps", L("menu.show_fps"));
            return col;
        }

        /// <summary>A drop-down list of <paramref name="rows"/> choices (its list as tall as they need), and its header (the menu writes it: "Texture size: half").</summary>
        internal static ChoiceList ListIn(UiElements e, Transform col, string name, int rows, out Text header)
        {
            var list = Instance<ChoiceList>(e.Dropdown, col, name);
            Fixed(list, 30);
            list.template.sizeDelta = new Vector2(list.template.sizeDelta.x, rows * DropdownRow + 8);
            header = list.transform.Find("Label").GetComponent<Text>(); // the header names the choice: set by GameMenu
            return list;
        }

        /// <summary>
        /// The studio's splash over everything (its own canvas order): the navy veil, the 1920 x 1080 frame with the name
        /// behind its clip and the wing with its eye (shapes from code, StudioSplash), the sound. The studio's own look,
        /// not the game's paper.
        /// </summary>
        internal static void BuildStudioSplash(Transform parent)
        {
            var root = Stretch(parent, "StudioSplash");
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 1000;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var splash = root.gameObject.AddComponent<StudioSplash>();
            splash.Veil = Img(root, new Color(0.165f, 0.196f, 0.294f, 1f));
            splash.Veil.raycastTarget = true; // nothing under it is clicked while it plays
            splash.Group = root.gameObject.AddComponent<CanvasGroup>();
            var content = R(root, "Content", Center, Center, Vector2.zero, new Vector2(1920, 1080));
            splash.Content = content;
            const float s = 2.4f;
            var clip = R(content, "Clip", Center, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0, 240 * s));
            clip.gameObject.AddComponent<RectMask2D>();
            splash.Clip = clip;
            splash.WordGroup = clip.gameObject.AddComponent<CanvasGroup>();
            var word = R(clip, "Word", new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(-3.94f * s, (200 - (164 - 3.94f)) * s), new Vector2(900 * 0.394f * s, 212 * 0.394f * s));
            var image = word.gameObject.AddComponent<RawImage>();
            image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(SpritesDir + "/Splash/zg_word.png");
            image.raycastTarget = false;
            var wing = R(content, "Wing", Center, Center, new Vector2(700 * s, 0), Vector2.zero);
            splash.Wing = wing;
            Blob Shape(RectTransform at)
            {
                var b = at.gameObject.AddComponent<Blob>();
                b.raycastTarget = false;
                return b;
            }
            splash.Body = Shape(wing);
            splash.Pupil = Shape(R(wing, "Pupil", Center, Center, Vector2.zero, Vector2.zero));
            splash.Glint = Shape(R(wing, "Glint", Center, Center, Vector2.zero, Vector2.zero));
            var sound = root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioBuilder.AudioDir + "/UI/zg_splash.wav");
            splash.Sound = sound;
        }

        /// <summary>
        /// Every control of the game in two columns of a form (rows are added by <see cref="ControlsPanel"/> from
        /// Controls.All): on the controls page of the settings, right of its sheet.
        /// </summary>
        internal static void BuildControlsPanel(UiElements e, GameMenu menu, Transform root)
        {
            const float colW = 330f, gap = 24f, pad = 20f, height = 640f;
            var rt = R(root, "Controls", TopCenter, TopCenter, new Vector2(170, -40), new Vector2(pad * 2 + colW * 2 + gap, height));
            // (the shadow and the paper are children in that order: the panel's own Image would be drawn under its shadow)
            var shade = Stretch(rt, "Shadow", -16f);
            shade.anchoredPosition = new Vector2(3f, -5f);
            Sliced(Img(shade, new Color(0f, 0f, 0f, 0.55f), PaperSprite("shadow", B(24))));
            Sliced(Img(Stretch(rt, "Paper"), UiPalette.Paper, SheetSprite)).raycastTarget = true;
            var panel = rt.gameObject.AddComponent<ControlsPanel>();
            menu.KeysPanel = panel;
            Clip(rt, new Vector2(0, 0));
            Ink(R(rt, "Title", TopLeft, TopLeft, new Vector2(pad, -10), new Vector2(400, 34)), L("controls.title"), 24, TextAnchor.LowerLeft, Face.Caps);
            RuleLine(rt, TopLeft, TopLeft, new Vector2(pad, -46), colW * 2 + gap, UiPalette.Ink, 2f);
            // The two columns scroll (mouse wheel or the bar on the right) inside the sheet: there are more controls than fit.
            const float viewH = height - 54f - 50f;
            var view = R(rt, "Scroll", TopLeft, TopLeft, new Vector2(pad, -54), new Vector2(colW * 2 + gap + 6, viewH));
            Img(view, new Color(0, 0, 0, 0.01f)).raycastTarget = true; // the wheel scrolls anywhere over the list
            view.gameObject.AddComponent<RectMask2D>();
            var content = R(view, "Content", TopLeft, TopLeft, Vector2.zero, new Vector2(colW * 2 + gap, 0));
            var row2 = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row2.spacing = gap;
            row2.childControlWidth = row2.childControlHeight = true;
            row2.childForceExpandWidth = row2.childForceExpandHeight = false;
            row2.childAlignment = TextAnchor.UpperLeft;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            panel.Columns = new RectTransform[2];
            for (int i = 0; i < 2; i++)
            {
                var c = R(content, $"Column{i}", TopLeft, TopLeft, Vector2.zero, new Vector2(colW, 0));
                c.gameObject.AddComponent<LayoutElement>().preferredWidth = colW;
                var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 2;
                v.childControlWidth = v.childControlHeight = true;
                v.childForceExpandWidth = true;
                v.childForceExpandHeight = false;
                panel.Columns[i] = c;
            }
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var barRt = R(rt, "Scrollbar", TopRight, TopRight, new Vector2(-6, -54), new Vector2(8, viewH));
            Img(barRt, UiPalette.Rule.A(0.4f)).raycastTarget = true;
            var bar = barRt.gameObject.AddComponent<Scrollbar>();
            bar.direction = Scrollbar.Direction.BottomToTop;
            var handle = Stretch(Stretch(barRt, "Area"), "Handle");
            bar.handleRect = handle;
            bar.targetGraphic = Img(handle, UiPalette.InkSoft.A(0.7f));
            bar.targetGraphic.raycastTarget = true;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            panel.RowPrefab = e.ControlRow;
            panel.GroupPrefab = e.ControlGroup;
            panel.Hint = Ink(R(rt, "Hint", BottomLeft, BottomLeft, new Vector2(pad, 14), new Vector2(colW * 2 + gap, 24)),
                "", 14, TextAnchor.MiddleLeft, Face.Sans, UiPalette.InkSoft);
        }

        internal static Slider SliderIn(UiElements e, Transform parent, string name, float min, float max, bool whole)
        {
            var s = Instance<Slider>(e.Slider, parent, name);
            s.minValue = min;
            s.maxValue = max;
            s.wholeNumbers = whole;
            Fixed(s, 20);
            return s;
        }

        internal static Toggle ToggleIn(UiElements e, Transform parent, string name, string label)
        {
            var t = Instance<Toggle>(e.Toggle, parent, name);
            SetText(t.GetComponentInChildren<Text>(), label);
            Fixed(t, 24);
            return t;
        }
    }
}
