using Stealth.Audio;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// Main menu (host / join), the in-game Esc menu and the settings (prefab UI/Menu): a menu of four pages — audio, controls
    /// (with every key, rebindable), gameplay, graphics — each with Default, Apply and Back (<see cref="SettingsRules"/>).
    /// Buttons, sliders and toggles are pre-built in the prefab; this presenter wires them up and shows the right page.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static GameCamp CampSite => Run.CampSite;
        static bool InRun => Run.Active;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static VoiceCapture TheVoiceCapture => VoiceCapture.Instance;

        public static bool IsOpen { get => Game.UiFocus.PauseMenu; private set => Game.UiFocus.PauseMenu = value; }
        public static bool SettingsOpen { get; private set; }
        /// <summary>The settings page open in the settings menu (null: the menu of pages).</summary>
        public static SettingsTab? Tab => s_Tab;
        /// <summary>The character editor opened from the main menu (<see cref="HumanRoster"/>, <see cref="HumanLook"/>).</summary>
        public static bool LookOpen { get; private set; }

        /// <summary>Test hook: opens the pause menu.</summary>
        public static void OpenPauseForTest() => IsOpen = true;

        /// <summary>Test hook: closes the pause menu.</summary>
        public static void ClosePauseForTest() => IsOpen = false;

        /// <summary>Test hook: opens the pause menu with the settings page.</summary>
        public static void OpenSettingsForTest()
        {
            IsOpen = true;
            OpenSettings();
        }

        [Header("Pages")]
        [SerializeField] internal GameObject MainPage;
        [SerializeField] internal GameObject PausePage;
        [SerializeField] internal GameObject SettingsPage;
        [Tooltip("Before the run: who is in, the run's settings, start")]
        [SerializeField] internal LobbyView Lobby;
        [Tooltip("The saved runs: opened from the main menu")]
        [SerializeField] internal SavedRunsView SavedRuns;

        [Tooltip("Instead of every page until the game is in (Boot)")]
        [SerializeField] internal LoadingScreen Loading;

        [Header("Main")]
        [Tooltip("Opens the saved runs; hidden while there are none")]
        [SerializeField] internal Button ContinueRun;
        [SerializeField] internal Text SteamStatus;
        [SerializeField] internal Button HostSteam;
        [SerializeField] internal Text LocalCaption;
        [SerializeField] internal Button HostLocal;
        [SerializeField] internal InputField Address;
        [SerializeField] internal Button Join;
        [SerializeField] internal Text NetStatus;
        [SerializeField] internal Button MainSettings;
        [SerializeField] internal Button Quit;
        [Tooltip("The game's version in the corner: GameVersion")]
        [SerializeField] internal Text Version;

        [Header("Character editor")]
        [Tooltip("Opens the character editor from the main menu")]
        [SerializeField] internal Button MainLook;
        [SerializeField] internal GameObject LookPage;
        [Tooltip("The stage's picture (its camera's render texture); dragging over it turns the person")]
        [SerializeField] internal RawImage LookView;
        [SerializeField] internal UiDrag LookDrag;
        [Tooltip("One per HumanLookRules.EditorSliders, in its order")]
        [SerializeField] internal Slider[] LookSliders = new Slider[0];
        [Tooltip("The previous / the next of the player's characters (HumanRoster)")]
        [SerializeField] internal Button LookPrev;
        [SerializeField] internal Button LookNext;
        [Tooltip("Which of the characters is open: 2 / 3")]
        [SerializeField] internal Text LookNumber;
        [Tooltip("The open character's name (empty: shown by its number)")]
        [SerializeField] internal InputField LookName;
        [Tooltip("A new character (a random person, like the dice); the open one stays saved")]
        [SerializeField] internal Button LookNew;
        [Tooltip("Deletes the open character (the last one stays)")]
        [SerializeField] internal Button LookDelete;
        [Tooltip("One per HumanLookRules.WearSlots, in its order: cycles that slot's items (any with any: the class has no say)")]
        [SerializeField] internal Button[] LookWear = new Button[0];
        [Tooltip("Make the person a man / a woman (HumanFaces.Make); the one they are is lit")]
        [SerializeField] internal Button LookMan;
        [SerializeField] internal Button LookWoman;
        [Tooltip("The ready faces of the person's form (HumanFaces): the one before, the next; which of them it is")]
        [SerializeField] internal Button LookFacePrev;
        [SerializeField] internal Button LookFace;
        [Tooltip("Cycles the hairstyles (HumanLookRules.HairStyles)")]
        [SerializeField] internal Button LookHair;
        [Tooltip("The hairstyle before")]
        [SerializeField] internal Button LookHairPrev;
        [Tooltip("Cycles the eye colours (HumanLookRules.EyeColours)")]
        [SerializeField] internal Button LookEyes;
        [Tooltip("Cycles the brows (HumanLookRules.BrowStyles)")]
        [SerializeField] internal Button LookBrow;
        [Tooltip("Cycles the hair colours (HumanLookRules.HairColours)")]
        [SerializeField] internal Button LookTone;
        [Tooltip("The camera on the face / on the whole person")]
        [SerializeField] internal Button LookZoom;
        [SerializeField] internal Button LookRandom;
        [SerializeField] internal Button LookReset;
        [SerializeField] internal Button LookDone;
        [Tooltip("The stage (prefab UI/LookStage): made while the editor is open, far from everything")]
        [SerializeField] internal HumanLookStage LookStagePrefab;
        [SerializeField] internal Vector3 LookStageAt = new(0f, -500f, 0f);

        [Header("Friends in game (Steam)")]
        [SerializeField] internal Text FriendsStatus;
        [SerializeField] internal RectTransform FriendList;
        [SerializeField] internal FriendLobbyRowView FriendRowPrefab;
        [SerializeField] internal Button RefreshFriends;
        [Tooltip("Seconds between automatic refreshes while the main menu is open.")]
        [SerializeField] internal float FriendsRefreshInterval = 5f;

        [Header("Pause")]
        [SerializeField] internal Text Role;
        [SerializeField] internal Button Invite;
        [SerializeField] internal Button Resume;
        [Tooltip("\"I'm stuck\": moves the local player to the nearest free spot.")]
        [SerializeField] internal Button Unstuck;
        [SerializeField] internal Button PauseSettings;
        [SerializeField] internal Button Leave;

        [Header("Settings")]
        [Tooltip("The menu of the settings pages (a button per page, in SettingsRules.Tabs order, and Back).")]
        [SerializeField] internal GameObject SettingsMenu;
        [SerializeField] internal Button[] TabButtons = new Button[0];
        [SerializeField] internal Button SettingsBack;
        [Tooltip("One per page, in SettingsRules.Tabs order: the page, its Default, Apply and Back.")]
        [SerializeField] internal GameObject[] TabPages = new GameObject[0];
        [SerializeField] internal Button[] TabDefault = new Button[0];
        [SerializeField] internal Button[] TabApply = new Button[0];
        [SerializeField] internal Button[] TabBack = new Button[0];
        [Tooltip("Every control, rebindable (the controls page).")]
        [SerializeField] internal ControlsPanel KeysPanel;
        [SerializeField] internal Text SensitivityLabel;
        [SerializeField] internal Slider Sensitivity;
        [SerializeField] internal Text FovLabel;
        [SerializeField] internal Slider Fov;
        [SerializeField] internal Toggle InvertY;
        [SerializeField] internal Toggle HeadBob;
        [SerializeField] internal Toggle CrouchToggle;
        [SerializeField] internal Text VolumeLabel;
        [SerializeField] internal Slider Volume;
        [SerializeField] internal Text MusicLabel;
        [SerializeField] internal Slider Music;
        [Tooltip("Cycles the languages of the texts (Loc.All); its label names the current one.")]
        [SerializeField] internal Button Language;
        [Tooltip("The list of the ways edges are smoothed (SmoothingRules.Choices: those this machine can run); its header names the current one.")]
        [SerializeField] internal ChoiceList Smoothing;
        [Tooltip("The header of Smoothing (\"Anti-aliasing: TAA\"): set here, not by the dropdown, which would show the bare name.")]
        [SerializeField] internal Text SmoothingLabel;
        [Tooltip("How big the textures are read: full, half or a quarter (GameSettings.TextureSize); its header names the current one.")]
        [SerializeField] internal ChoiceList TextureSize;
        [SerializeField] internal Text TextureSizeLabel;
        [Tooltip("How many room lamps have shadows at once: low, medium, high, unlimited (GameSettings.LightBudget).")]
        [SerializeField] internal ChoiceList LightBudget;
        [SerializeField] internal Text LightBudgetLabel;
        [Tooltip("Under an unlimited light budget only (greyed out otherwise): only the lamps of rooms in view are lit (GameSettings.SeenRoomsOnly).")]
        [SerializeField] internal Toggle SeenRoomsOnly;
        [Tooltip("How far from the camera lamps are lit at all (GameSettings.LightReach).")]
        [SerializeField] internal ChoiceList LightReach;
        [SerializeField] internal Text LightReachLabel;
        [SerializeField] internal Toggle VSync;
        [Tooltip("The room lamps' shadows of walls and furniture drawn once and kept (GameSettings.ShadowCache; from the next house).")]
        [SerializeField] internal Toggle ShadowCache;
        [Tooltip("The frame rate and the frame's time on screen (GameHUD.FpsLabel)")]
        [SerializeField] internal Toggle ShowFps;
        [Tooltip("Start the camp of survivors from nothing (the host's progress: shown only to the host and in the main menu); asks once before (on the gameplay page).")]
        [SerializeField] internal Button CampReset;

        [Header("Voice chat")]
        [Tooltip("Cycles voice activation / push-to-talk / off.")]
        [SerializeField] internal Button VoiceMode;
        [Tooltip("Cycles the microphones (Microphone.devices); its label names the current one.")]
        [SerializeField] internal Button VoiceDevice;
        [SerializeField] internal Text MicSensitivityLabel;
        [SerializeField] internal Slider MicSensitivity;
        [SerializeField] internal Text MicLevelLabel;
        [Tooltip("Live level of the microphone (not interactive); its fill turns green above the voice activation threshold.")]
        [SerializeField] internal Slider MicLevel;
        [SerializeField] internal Toggle NoiseSuppression;
        [SerializeField] internal Text VoiceVolumeLabel;
        [SerializeField] internal Slider VoiceVolume;

        UiPool<FriendLobbyRowView> m_FriendRows;
        HumanLookStage m_Stage;
        HumanRoster m_Roster;
        /// <summary>The open character's look as it is being edited (written back to the roster on switching and closing).</summary>
        HumanLook m_Look;
        /// <summary>The open character as it was opened ("as made" goes back to it).</summary>
        HumanLook m_Opened;
        Department m_LookDepartment;
        /// <summary>The delete button was clicked once: the next click deletes the open character.</summary>
        bool m_ConfirmDelete;
        /// <summary>The camp's reset was clicked once: the next click resets it.</summary>
        bool m_ConfirmCampReset;
        // (the editor's dice: one player's own choice in the main menu, before any run — no seed to keep in step)
        readonly System.Random m_Dice = new(System.Environment.TickCount);
        float m_NextFriendsRefresh;

        void Awake()
        {
            GameSettings.EnsureLoaded();
            Version.text = GameVersion.Text;
            m_FriendRows = new UiPool<FriendLobbyRowView>(FriendRowPrefab, FriendList);
            RefreshFriends.onClick.AddListener(() => m_NextFriendsRefresh = 0f);
            SavedRuns.Read();
            ContinueRun.onClick.AddListener(SavedRuns.Open);
            HostSteam.onClick.AddListener(() => Session.Launcher.HostSteam());
            HostLocal.onClick.AddListener(() => Session.Launcher.HostLocal());
            Join.onClick.AddListener(() => Session.Launcher.JoinLocal(Address.text));
            MainSettings.onClick.AddListener(OpenSettings);
            Quit.onClick.AddListener(Application.Quit);
            WireLook();

            Lobby.Settings.onClick.AddListener(OpenSettings);
            Invite.onClick.AddListener(() => Session.Launcher.InviteFriends());
            Resume.onClick.AddListener(() => IsOpen = false);
            if (Unstuck != null)
                Unstuck.onClick.AddListener(() =>
                {
                    IsOpen = false;
                    LocalPlayer?.Placement.RequestUnstuck();
                });
            PauseSettings.onClick.AddListener(OpenSettings);
            Leave.onClick.AddListener(() =>
            {
                IsOpen = false;
                Session.Launcher.Leave();
            });

            Sensitivity.onValueChanged.AddListener(v => GameSettings.Sensitivity = v);
            Fov.onValueChanged.AddListener(v => GameSettings.Fov = Mathf.Round(v));
            InvertY.onValueChanged.AddListener(v => GameSettings.InvertY = v);
            HeadBob.onValueChanged.AddListener(v => GameSettings.HeadBob = v);
            CrouchToggle.onValueChanged.AddListener(v => GameSettings.CrouchToggle = v);
            Volume.onValueChanged.AddListener(v => GameSettings.MasterVolume = v);
            Music.onValueChanged.AddListener(v => GameSettings.MusicVolume = v);
            WireSettingsPages();
            if (CampReset != null)
                CampReset.onClick.AddListener(() =>
                {
                    // twice: the first click asks (the label), the second resets; leaving the page calls it off
                    if (!m_ConfirmCampReset)
                    {
                        m_ConfirmCampReset = m_CampResetAsked = true;
                        SetLabel(CampReset, Loc.T("menu.camp_reset_sure"));
                        return;
                    }
                    m_ConfirmCampReset = false;
                    ResetCamp();
                    SetLabel(CampReset, Loc.T("menu.camp_reset_done"));
                });
            WireVoice();
            if (Language != null) Language.onClick.AddListener(NextLanguage);
            if (Smoothing != null) Smoothing.onValueChanged.AddListener(i => { if (m_SmoothingChoices != null && i >= 0 && i < m_SmoothingChoices.Count) GameSettings.Smoothing = m_SmoothingChoices[i]; });
            if (VSync != null) VSync.onValueChanged.AddListener(v => GameSettings.VSync = v);
            if (ShadowCache != null) ShadowCache.onValueChanged.AddListener(v => GameSettings.ShadowCache = v);
            if (ShowFps != null) ShowFps.onValueChanged.AddListener(v => GameSettings.ShowFps = v);
            if (TextureSize != null) TextureSize.onValueChanged.AddListener(i => GameSettings.TextureSize = TextureSizeRules.Clamp(i));
            if (LightBudget != null) LightBudget.onValueChanged.AddListener(i => GameSettings.LightBudget = LightSettingsRules.ClampBudget(i));
            if (LightReach != null) LightReach.onValueChanged.AddListener(i => GameSettings.LightReach = LightSettingsRules.ClampReach(i));
            if (SeenRoomsOnly != null) SeenRoomsOnly.onValueChanged.AddListener(v => GameSettings.SeenRoomsOnly = v);

        }

        void WireLook()
        {
            if (MainLook == null) return; // an old prefab without the character editor
            MainLook.onClick.AddListener(OpenLook);
            LookDone.onClick.AddListener(CloseLook);
            LookRandom.onClick.AddListener(() =>
            {
                m_Look = Dice();
                ShowLook(true);
            });
            LookReset.onClick.AddListener(() =>
            {
                m_Look = m_Opened;
                ShowLook(true);
            });
            if (LookPrev != null) LookPrev.onClick.AddListener(() => StepCharacter(-1));
            if (LookNext != null) LookNext.onClick.AddListener(() => StepCharacter(1));
            if (LookNew != null)
                LookNew.onClick.AddListener(() =>
                {
                    StoreLook();
                    if (m_Roster.Add(Dice())) OpenCharacter();
                });
            if (LookDelete != null)
                LookDelete.onClick.AddListener(() =>
                {
                    // twice: the first click asks (the label), the second deletes; anything else in between calls it off
                    if (!m_ConfirmDelete)
                    {
                        m_ConfirmDelete = true;
                        SetLabel(LookDelete, Loc.T("look.delete_sure"));
                        return;
                    }
                    if (m_Roster.RemoveCurrent()) OpenCharacter();
                });
            if (LookName != null) LookName.onValueChanged.AddListener(name => m_Roster?.SetCurrentName(name));
            for (int i = 0; i < LookWear.Length && i < HumanLookRules.WearSlots.Length; i++)
            {
                int slot = i;
                LookWear[i].onClick.AddListener(() => { m_Look = HumanLookRules.NextWear(Own(), slot, m_Stage != null ? m_Stage.Template : null, ClothesUnlocks.Wearable); ShowLook(true); });
            }
            if (LookMan != null) LookMan.onClick.AddListener(() => MakeLook(HumanFaces.Make(Own(), false)));
            if (LookWoman != null) LookWoman.onClick.AddListener(() => MakeLook(HumanFaces.Make(Own(), true)));
            if (LookFacePrev != null) LookFacePrev.onClick.AddListener(() => MakeFace(-1));
            if (LookFace != null) LookFace.onClick.AddListener(() => MakeFace(1));
            if (LookHairPrev != null) LookHairPrev.onClick.AddListener(() => { m_Look = HumanLookRules.NextHair(Own(), -1); ShowLook(true); });
            if (LookHair != null) LookHair.onClick.AddListener(() => { m_Look = HumanLookRules.NextHair(Own()); ShowLook(true); });
            if (LookEyes != null) LookEyes.onClick.AddListener(() => { m_Look = HumanLookRules.NextEyeTone(Own()); ShowLook(true); });
            if (LookBrow != null) LookBrow.onClick.AddListener(() => { m_Look = HumanLookRules.NextBrow(Own()); ShowLook(true); });
            if (LookTone != null) LookTone.onClick.AddListener(() => { m_Look = HumanLookRules.NextHairTone(Own()); ShowLook(true); });
            if (LookZoom != null)
                LookZoom.onClick.AddListener(() =>
                {
                    if (m_Stage != null) m_Stage.Frame(!m_Stage.Close);
                    ShowLook(true);
                });
            for (int i = 0; i < LookSliders.Length && i < HumanLookRules.EditorSliders.Length; i++)
            {
                int param = HumanLookRules.EditorSliders[i];
                LookSliders[i].onValueChanged.AddListener(v =>
                {
                    m_Look = HumanLookRules.Set(Own(), param, v);
                    ShowLook(false);
                });
            }
            if (LookDrag != null) LookDrag.Dragged += d => { if (m_Stage != null) m_Stage.Turn(d.x); };
        }

        /// <summary>The look made anew by a button: every slider and label follows it.</summary>
        void MakeLook(HumanLook look)
        {
            m_Look = look;
            ShowLook(true);
        }

        /// <summary>The next ready face, or the one before; the camera comes to the face.</summary>
        void MakeFace(int step)
        {
            if (m_Stage != null && !m_Stage.Close) m_Stage.Frame(true);
            MakeLook(HumanFaces.Step(Own(), step));
        }

        /// <summary>A random person (the dice), made on the person on the stage.</summary>
        HumanLook Dice()
        {
            var look = HumanLookRules.Random(() => (float)m_Dice.NextDouble());
            look.Person = (byte)((int)m_LookDepartment + 1);
            return look;
        }

        /// <summary>
        /// The look with every choice written out — no "the preset's" left (the editor has no such choices): an untouched
        /// look becomes a copy of the person on the stage, its outfit, hair and eye colours included.
        /// </summary>
        HumanLook Own()
        {
            var own = m_Look;
            var template = m_Stage != null ? m_Stage.Template : null;
            if (!own.Custom)
            {
                own = HumanLookRules.Resolve(m_Look, m_Stage != null ? m_Stage.Preset : default);
                own.Custom = true;
                own.Wear = m_Look.Wear;
                if (own.Values == null) own.Values = new sbyte[HumanLookRules.Params.Length];
            }
            else own = HumanLookRules.Resolve(own, m_Stage != null ? m_Stage.Preset : default); // (hair and brows: the preset's written out)
            own = HumanLookRules.FillWear(own, template);
            if (own.HairTone == 0 && m_Stage != null) own.HairTone = HumanLookRules.Nearest(HumanLookRules.HairColours, (m_Stage.PresetHair.r, m_Stage.PresetHair.g, m_Stage.PresetHair.b));
            if (own.EyeTone == 0 && m_Stage != null) own.EyeTone = HumanLookRules.Nearest(HumanLookRules.EyeColours, (m_Stage.PresetIris.r, m_Stage.PresetIris.g, m_Stage.PresetIris.b));
            if (own.Hair == 0) own.Hair = 1;
            if (own.Brow == 0) own.Brow = 1;
            own.Person = (byte)((int)m_LookDepartment + 1);
            return own;
        }

        void OpenLook()
        {
            m_Roster = HumanLookPrefs.LoadRoster();
            if (m_Roster.Count == 0) m_Roster.Add(default); // (the first: the slot's person until touched)
            if (m_Stage == null && LookStagePrefab != null) m_Stage = Instantiate(LookStagePrefab, LookStageAt, Quaternion.identity);
            if (m_Stage != null && LookView != null) LookView.texture = m_Stage.Camera.targetTexture;
            if (m_Stage != null) m_Stage.Frame(false);
            LookOpen = true;
            OpenCharacter();
        }

        /// <summary>The roster's current character into the editor (its template person on the stage).</summary>
        void OpenCharacter()
        {
            m_Look = m_Roster.CurrentLook;
            m_LookDepartment = HumanLookRules.PersonOf(m_Look, 0);
            ShowLook(false);                   // (the person on the stage first: its preset writes the choices out)
            m_Look = m_Opened = Own();
            ShowLook(true);
        }

        /// <summary>The look being edited back into the roster.</summary>
        void StoreLook() => m_Roster?.SetCurrentLook(m_Look);

        void StepCharacter(int by)
        {
            StoreLook();
            m_Roster.Step(by);
            OpenCharacter();
        }

        void CloseLook()
        {
            StoreLook();
            if (m_Roster != null) HumanLookPrefs.Save(m_Roster);
            LookOpen = false;
            if (m_Stage != null) Destroy(m_Stage.gameObject);
            m_Stage = null;
        }

        /// <summary>The look on the stage; the sliders and labels follow it when it changed other than by a slider.</summary>
        void ShowLook(bool sliders)
        {
            m_ConfirmDelete = false;
            if (LookDelete != null) SetLabel(LookDelete, Loc.T("look.delete"));
            if (m_Stage != null) m_Stage.Show(m_LookDepartment, m_Look);
            // (the sliders too can make a man a woman: which of them it is, and the nearest ready face, always say the truth)
            var shown = HumanLookRules.Resolve(m_Look, m_Stage != null ? m_Stage.Preset : default);
            bool woman = HumanFaces.IsWoman(shown);
            if (LookMan != null) LabelOf(LookMan).color = woman ? UiPalette.Etch : UiPalette.Amber;
            if (LookWoman != null) LabelOf(LookWoman).color = woman ? UiPalette.Amber : UiPalette.Etch;
            if (LookFace != null) SetLabel(LookFace, Loc.F("look.ready_face", HumanFaces.Nearest(shown) + 1, HumanFaces.Of(woman).Count));
            if (!sliders) return;
            for (int i = 0; i < LookSliders.Length && i < HumanLookRules.EditorSliders.Length; i++)
                LookSliders[i].SetValueWithoutNotify(HumanLookRules.Get(shown, HumanLookRules.EditorSliders[i]));
            static string Pick(string[] keys, byte chosen) => Loc.T(keys[System.Math.Clamp(chosen - 1, 0, keys.Length - 1)]);
            if (LookHair != null) SetLabel(LookHair, Loc.F("look.hair", Pick(HumanLookRules.HairKeys, m_Look.Hair)));
            if (LookEyes != null) SetLabel(LookEyes, Loc.F("look.eyes", Pick(HumanLookRules.EyeToneKeys, m_Look.EyeTone)));
            if (LookBrow != null) SetLabel(LookBrow, Loc.F("look.brow", Pick(HumanLookRules.BrowKeys, m_Look.Brow)));
            if (LookTone != null) SetLabel(LookTone, Loc.F("look.tone", Pick(HumanLookRules.HairToneKeys, m_Look.HairTone)));
            if (LookZoom != null) SetLabel(LookZoom, Loc.T(m_Stage != null && m_Stage.Close ? "look.whole" : "look.face"));
            var template = m_Stage != null ? m_Stage.Template : null;
            for (int i = 0; i < LookWear.Length && i < HumanLookRules.WearSlots.Length; i++)
                SetLabel(LookWear[i], Loc.F(HumanLookRules.WearSlotKey(i), Loc.T(HumanLookRules.WearItemKey(HumanLookRules.WornIn(m_Look, i, template)))));
            if (m_Roster != null)
            {
                int at = Mathf.Max(0, m_Roster.Current);
                if (LookNumber != null) LookNumber.text = Loc.F("look.number", at + 1, m_Roster.Count);
                if (LookName != null)
                {
                    LookName.SetTextWithoutNotify(m_Roster.Count > 0 ? m_Roster.Characters[at].Name : "");
                    if (LookName.placeholder is Text hint) hint.text = Loc.F("look.char_n", at + 1);
                }
                if (LookDelete != null) LookDelete.interactable = m_Roster.Count > 1;
                if (LookNew != null) LookNew.interactable = m_Roster.Count < HumanRoster.Most;
                if (LookPrev != null) LookPrev.interactable = m_Roster.Count > 1;
                if (LookNext != null) LookNext.interactable = m_Roster.Count > 1;
            }
        }

        /// <summary>The next language of <see cref="Loc.All"/> (saved at once; every label follows it).</summary>
        static void NextLanguage()
        {
            int i = System.Array.IndexOf(Loc.All, Loc.Language);
            Loc.Use(Loc.All[(i + 1) % Loc.All.Length], save: false); // (kept by Apply)
        }

        static void OpenSettings()
        {
            GameSettings.EnsureLoaded();
            SettingsOpen = true;
            s_Tab = null;
        }

        static void CloseSettings()
        {
            if (s_Tab != null) LeaveTab();
            SettingsOpen = false;
        }

        static SettingsTab? s_Tab;
        /// <summary>The choices as last applied (Back puts them back; Apply is active while the page differs from them).</summary>
        static SettingsValues s_Applied;

        void WireSettingsPages()
        {
            for (int i = 0; i < TabButtons.Length && i < SettingsRules.Tabs.Length; i++)
            {
                var tab = SettingsRules.Tabs[i];
                TabButtons[i].onClick.AddListener(() => OpenTab(tab));
            }
            SettingsBack.onClick.AddListener(CloseSettings);
            for (int i = 0; i < SettingsRules.Tabs.Length; i++)
            {
                var tab = SettingsRules.Tabs[i];
                if (i < TabDefault.Length) TabDefault[i].onClick.AddListener(() =>
                {
                    KeysPanel.Cancel();
                    SettingsStore.Use(SettingsRules.Reset(tab, SettingsStore.Capture(), SettingsStore.Defaults()));
                    SyncSettingsControls();
                });
                if (i < TabApply.Length) TabApply[i].onClick.AddListener(() =>
                {
                    KeysPanel.Cancel();
                    SettingsStore.Save();
                    s_Applied = SettingsStore.Capture();
                });
                if (i < TabBack.Length) TabBack[i].onClick.AddListener(LeaveTab);
            }
        }

        void OpenTab(SettingsTab tab)
        {
            GameSettings.EnsureLoaded();
            s_Applied = SettingsStore.Capture();
            s_Tab = tab;
            SyncSettingsControls();
        }

        /// <summary>Back from a page: what was not applied is put back, the menu of pages shows.</summary>
        static void LeaveTab()
        {
            if (s_Tab is { } tab && SettingsRules.Changed(tab, s_Applied, SettingsStore.Capture())) SettingsStore.Use(s_Applied);
            s_Tab = null;
        }

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("GameMenu.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            Loading.Show(Boot.Loading, Loc.T("menu.game_title"), Boot.Progress, Boot.Failed);
            if (Boot.Loading)
            {
                Ui.Show(MainPage, false);
                return;
            }
            var net = Session.Launcher;
            if (net == null) return;
            bool running = Session.IsRunning;
            bool waiting = running && net.Lobby is not { Started: true }; // (in the lobby, or not told of it yet: no game under the menu)
            if (!running || waiting) IsOpen = false;
            if (running && !waiting && !IsOpen && SettingsOpen) CloseSettings(); // (the run began under the open settings)
            if (Controls.KeyPressed(Key.Escape))
            {
                if (ControlsPanel.Rebinding) KeysPanel.Cancel();
                else if (AnyListOpen() || m_ListWasOpen) HideLists(); // (an open list closes first — the UI's own Cancel may have closed it a moment ago this frame)
                else if (SettingsOpen && s_Tab != null) LeaveTab();
                else if (SettingsOpen) CloseSettings();
                else if (LookOpen && !running) CloseLook();
                else if (SavedRuns.IsOpen) SavedRuns.Close();
                // at a terminal, a safe or a vault console Esc leaves that first; the next one opens the menu
                else if (running && !IsOpen && LocalPlayer != null && LocalPlayer.Terminals.LeaveModeOnEscape()) { }
                else if (running && !waiting) IsOpen = !IsOpen;
            }
            if (running && LookOpen) CloseLook();
            if (running) SavedRuns.Close();

            bool settings = SettingsOpen && (IsOpen || !running || waiting);
            if (AnyListOpen() && !(settings && s_Tab == SettingsTab.Graphics)) HideLists(); // (its page left under it)
            m_ListWasOpen = AnyListOpen();
            bool look = LookOpen && !settings && !running;
            bool saves = SavedRuns.IsOpen && !settings && !look;
            bool main = !settings && !running && !look && !saves;
            bool pause = !settings && running && IsOpen;
            if (!settings && s_Tab != null) LeaveTab(); // (the settings went away under a page: a game ended, the pause menu shut)
            if (settings && !SettingsPage.activeSelf) SyncSettingsControls();
            Ui.Show(SettingsPage, settings);
            Ui.Show(SettingsMenu, settings && s_Tab == null);
            for (int i = 0; i < TabPages.Length && i < SettingsRules.Tabs.Length; i++) Ui.Show(TabPages[i], settings && s_Tab == SettingsRules.Tabs[i]);
            if (main && !MainPage.activeSelf) SavedRuns.Read();
            Ui.Show(MainPage, main);
            Ui.Show(SavedRuns, saves);
            Ui.Show(Lobby, waiting && !settings);
            if (LookPage != null) Ui.Show(LookPage, look);
            Ui.Show(PausePage, pause);

            if (main) UpdateMain(net);
            if (saves) SavedRuns.Show(net.SteamAvailable);
            if (waiting && !settings) Lobby.Show(net);
            if (pause) UpdatePause(net);
            if (settings) UpdateSettingsLabels();
            if (settings && s_Tab is { } open)
            {
                int i = System.Array.IndexOf(SettingsRules.Tabs, open);
                if (i >= 0 && i < TabApply.Length) TabApply[i].interactable = SettingsRules.Changed(open, s_Applied, SettingsStore.Capture());
            }
            VoiceCapture.Testing = settings && s_Tab == SettingsTab.Audio;
            if (m_CampResetAsked && !(settings && s_Tab == SettingsTab.Gameplay))
            {
                // (left the page: the question and the «done» are called off)
                m_ConfirmCampReset = m_CampResetAsked = false;
                SetLabel(CampReset, Loc.T("menu.camp_reset"));
            }
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("GameMenu.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            // Menus always get a free cursor — also right after leaving a session, when the player that locked it is gone.
            if (Session.IsRunning && Session.Launcher?.Lobby is { Started: true } && !IsOpen && !SettingsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void UpdateMain(ISessionLauncher net)
        {
            SteamStatus.text = net.SteamStatus; // only our words: the technical reason is in the log
            HostSteam.interactable = net.SteamAvailable;
            Ui.Show(ContinueRun, SavedRuns.Any);
            LocalCaption.text = m_LocalCaption.Format("menu.local", net.LocalPort);
            Ui.Show(NetStatus, !string.IsNullOrEmpty(net.Status));
            NetStatus.text = net.Status;
            UpdateFriends(net);
        }

        /// <summary>Friends hosting a session: refreshed every few seconds, one click to join.</summary>
        void UpdateFriends(ISessionLauncher net)
        {
            if (net.SteamAvailable && Time.unscaledTime >= m_NextFriendsRefresh)
            {
                m_NextFriendsRefresh = Time.unscaledTime + FriendsRefreshInterval;
                net.RefreshFriendLobbies();
            }
            var lobbies = DevFlags.FriendLobbiesOverride ?? net.FriendLobbies;
            RefreshFriends.interactable = net.SteamAvailable;
            m_FriendRows.Begin();
            m_FriendsNet = net;
            m_JoinFriend ??= id => m_FriendsNet.JoinFriendLobby(id); // (made once: a lambda over the parameter was a new closure every frame)
            foreach (var lobby in lobbies) m_FriendRows.Next().Set(lobby, m_JoinFriend);
            m_FriendRows.End();
            string status = lobbies.Count > 0 ? null
                : !net.SteamAvailable && DevFlags.FriendLobbiesOverride == null ? Loc.T("friends.no_steam")
                : Loc.T("friends.none");
            Ui.Show(FriendsStatus, status != null);
            if (status != null) FriendsStatus.text = status;
        }

        void UpdatePause(ISessionLauncher net)
        {
            Role.text = Loc.T(net.IsHost ? "menu.role_host" : "menu.role_client");
            Ui.Show(Invite, net.CanInviteFriends);
        }

        void SyncSettingsControls()
        {
            Sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
            Fov.SetValueWithoutNotify(GameSettings.Fov);
            InvertY.SetIsOnWithoutNotify(GameSettings.InvertY);
            HeadBob.SetIsOnWithoutNotify(GameSettings.HeadBob);
            CrouchToggle.SetIsOnWithoutNotify(GameSettings.CrouchToggle);
            if (VSync != null) VSync.SetIsOnWithoutNotify(GameSettings.VSync);
            if (ShadowCache != null) ShadowCache.SetIsOnWithoutNotify(GameSettings.ShadowCache);
            if (ShowFps != null) ShowFps.SetIsOnWithoutNotify(GameSettings.ShowFps);
            if (SeenRoomsOnly != null) SeenRoomsOnly.SetIsOnWithoutNotify(GameSettings.SeenRoomsOnly);
            Volume.SetValueWithoutNotify(GameSettings.MasterVolume);
            Music.SetValueWithoutNotify(GameSettings.MusicVolume);
            if (MicSensitivity != null) MicSensitivity.SetValueWithoutNotify(VoicePrefs.Sensitivity);
            if (NoiseSuppression != null) NoiseSuppression.SetIsOnWithoutNotify(VoicePrefs.NoiseSuppression);
            if (VoiceVolume != null) VoiceVolume.SetValueWithoutNotify(VoicePrefs.Volume);
        }

        void WireVoice()
        {
            if (VoiceMode == null) return; // an old prefab without the voice column
            VoiceMode.onClick.AddListener(() => VoicePrefs.Mode = VoicePrefs.Next(VoicePrefs.Mode));
            VoiceDevice.onClick.AddListener(() =>
            {
                var devices = Microphone.devices;
                int i = System.Array.IndexOf(devices, VoicePrefs.Device); // -1 = the default → the first device
                VoicePrefs.Device = i + 1 < devices.Length ? devices[i + 1] : ""; // past the last: back to the default
            });
            MicSensitivity.onValueChanged.AddListener(v => VoicePrefs.Sensitivity = v);
            NoiseSuppression.onValueChanged.AddListener(v => VoicePrefs.NoiseSuppression = v);
            VoiceVolume.onValueChanged.AddListener(v => VoicePrefs.Volume = v);
        }

        void UpdateVoiceLabels()
        {
            if (VoiceMode == null) return;
            var voiceMode = VoicePrefs.Mode;
            string ptt = voiceMode == Stealth.Audio.VoiceMode.PushToTalk ? Controls.Label(GameAction.PushToTalk) : null;
            string mode = !m_VoiceModeText.Track((long)voiceMode, 0, ptt) ? m_VoiceModeText.Text : m_VoiceModeText.Keep(voiceMode switch
            {
                Stealth.Audio.VoiceMode.PushToTalk => Loc.F("menu.voice_ptt", ptt),
                Stealth.Audio.VoiceMode.Off => Loc.T("menu.voice_off"),
                _ => Loc.T("menu.voice_activity"),
            });
            SetLabel(VoiceMode, mode);
            string chosen = VoicePrefs.Device;
            if (m_VoiceDeviceText.Track(0, 0, chosen))
            {
                string device = string.IsNullOrEmpty(chosen) ? Loc.T("menu.voice_default_mic") : chosen;
                m_VoiceDeviceText.Keep(Loc.F("menu.voice_device", device));
            }
            SetLabel(VoiceDevice, m_VoiceDeviceText.Text);
            MicSensitivityLabel.text = m_MicSensitivityText.Format("menu.voice_sensitivity", VoicePrefs.Sensitivity * 100f);
            VoiceVolumeLabel.text = m_VoiceVolumeText.Format("menu.voice_volume", VoicePrefs.Volume * 100f);
            var cap = TheVoiceCapture;
            bool live = cap != null && cap.Running;
            MicLevelLabel.text = !VoiceNative.Available ? Loc.T("menu.voice_unavailable")
                : live ? Loc.T("menu.voice_level") : Loc.T("menu.voice_no_mic");
            float db = live ? cap.LevelDb : VoiceLevel.Silence;
            MicLevel.SetValueWithoutNotify(Mathf.InverseLerp(-70f, 0f, db));
            if (m_MicFillOf != MicLevel.fillRect) (m_MicFillOf, m_MicFill) = (MicLevel.fillRect, MicLevel.fillRect != null ? MicLevel.fillRect.GetComponent<Graphic>() : null);
            var fill = m_MicFill;
            bool open = live && db >= VoiceGate.ThresholdDb(VoicePrefs.Sensitivity, Tuning.Audio.Voice);
            if (fill != null) fill.color = open ? UiPalette.Ready : UiPalette.EtchFaint;
        }

        // the menu's labels, made again only when what they show (or the language) changes
        readonly LabelCache m_LocalCaption = new(), m_VoiceModeText = new(), m_VoiceDeviceText = new(), m_MicSensitivityText = new(),
            m_VoiceVolumeText = new(), m_SmoothingText = new(), m_SizeHeader = new(), m_BudgetHeader = new(), m_ReachHeader = new(),
            m_SensitivityText = new(), m_FovText = new(), m_VolumeText = new(), m_MusicText = new(), m_LanguageText = new();
        ISessionLauncher m_FriendsNet;
        System.Action<ulong> m_JoinFriend;
        RectTransform m_MicFillOf;
        Graphic m_MicFill;

        System.Collections.Generic.List<Stealth.Player.Smoothing> m_SmoothingChoices;
        int m_SmoothingLoc = -1;
        bool m_ListWasOpen;

        /// <summary>The smoothing list: its choices (named in the current language, filled again when it changes), the current one ticked, the header.</summary>
        void UpdateSmoothingList()
        {
            if (Smoothing == null) return;
            bool dlss = Upscalers.Has(UpscalerKind.Dlss), fsr2 = Upscalers.Has(UpscalerKind.Fsr2);
            int key = Loc.Version * 4 + (dlss ? 2 : 0) + (fsr2 ? 1 : 0); // (filled again when the language or the upscalers this machine has change)
            if (m_SmoothingChoices == null || m_SmoothingLoc != key)
            {
                m_SmoothingLoc = key;
                m_SmoothingChoices = SmoothingRules.Choices(dlss, fsr2);
                Smoothing.ClearOptions();
                var names = new System.Collections.Generic.List<string>(m_SmoothingChoices.Count);
                foreach (var c in m_SmoothingChoices) names.Add(Loc.T(SmoothingRules.Key(c)));
                Smoothing.AddOptions(names);
            }
            var now = SmoothingRules.Effective(GameSettings.Smoothing, dlss, fsr2);
            int at = m_SmoothingChoices.IndexOf(now);
            if (at >= 0 && Smoothing.value != at) Smoothing.SetValueWithoutNotify(at);
            if (SmoothingLabel != null)
            {
                string text = m_SmoothingText.Track((long)now) ? m_SmoothingText.Keep(Loc.F("menu.smoothing", Loc.T(SmoothingRules.Key(now)))) : m_SmoothingText.Text;
                if (SmoothingLabel.text != text) SmoothingLabel.text = text;
            }
        }

        ChoiceList[] m_Lists;

        /// <summary>The graphics page's drop-down lists (made once: asked a few times a frame; a missing one is null).</summary>
        ChoiceList[] Lists => m_Lists ??= new[] { Smoothing, TextureSize, LightBudget, LightReach };

        bool AnyListOpen()
        {
            foreach (var l in Lists) if (l != null && l.Open) return true;
            return false;
        }

        void HideLists()
        {
            foreach (var l in Lists) if (l != null && l.Open) l.Hide();
        }

        int m_ListsLoc = -1;

        /// <summary>The texture and lamp lists (named in the current language, filled again when it changes), their headers, and the unlimited budget's switch — live only under it.</summary>
        void UpdateChoiceLists()
        {
            bool refill = m_ListsLoc != Loc.Version;
            m_ListsLoc = Loc.Version;
            var size = GameSettings.TextureSize;
            bool restart = Stealth.Level.ShapeLibrary.AfterRestart;
            string sizeHeader = !m_SizeHeader.Track((long)size, restart ? 1 : 0) ? m_SizeHeader.Text : m_SizeHeader.Keep(restart
                ? Loc.F("menu.texture_size_restart", size switch { Stealth.Player.TextureSize.Full => "2K", Stealth.Player.TextureSize.Half => "1K", _ => "512" }) // (the long name did not fit the row)
                : Loc.F("menu.texture_size", Loc.T(TextureSizeRules.Key(size))));
            ShowList(TextureSize, TextureSizeLabel, 3, i => TextureSizeRules.Key((Stealth.Player.TextureSize)i), (int)size, sizeHeader, refill);
            var budget = GameSettings.LightBudget;
            ShowList(LightBudget, LightBudgetLabel, LightSettingsRules.Count, i => LightSettingsRules.Key((LightBudgetLevel)i), (int)budget,
                m_BudgetHeader.Track((long)budget) ? m_BudgetHeader.Keep(Loc.F("menu.light_budget", Loc.T(LightSettingsRules.Key(budget)))) : m_BudgetHeader.Text, refill);
            var reach = GameSettings.LightReach;
            ShowList(LightReach, LightReachLabel, LightSettingsRules.Count, i => LightSettingsRules.Key((Stealth.Player.LightReach)i), (int)reach,
                m_ReachHeader.Track((long)reach) ? m_ReachHeader.Keep(Loc.F("menu.light_reach", Loc.T(LightSettingsRules.Key(reach)))) : m_ReachHeader.Text, refill);
            bool live = LightSettingsRules.SwitchesApply(budget);
            if (SeenRoomsOnly != null && SeenRoomsOnly.interactable != live) SeenRoomsOnly.interactable = live;
        }

        static void ShowList(ChoiceList list, Text label, int count, System.Func<int, string> key, int current, string header, bool refill)
        {
            if (list == null) return;
            if (refill || list.options.Count != count)
            {
                list.ClearOptions();
                var names = new System.Collections.Generic.List<string>(count);
                for (int i = 0; i < count; i++) names.Add(Loc.T(key(i)));
                list.AddOptions(names);
            }
            if (list.value != current) list.SetValueWithoutNotify(current);
            if (label != null && label.text != header) label.text = header;
        }

        readonly System.Collections.Generic.Dictionary<Button, Text> m_ButtonLabels = new();

        /// <summary>A button's own label (looked up once per button: the settings write some every frame).</summary>
        Text LabelOf(Button button)
        {
            if (!m_ButtonLabels.TryGetValue(button, out var label) || label == null)
            {
                label = button.GetComponentInChildren<Text>();
                if (label != null) m_ButtonLabels[button] = label;
            }
            return label;
        }

        void SetLabel(Button button, string text)
        {
            var label = LabelOf(button);
            if (label != null && label.text != text) label.text = text;
        }

        /// <summary>The reset's label says something else than its name (the question, «done»).</summary>
        bool m_CampResetAsked;

        /// <summary>
        /// The camp from nothing: in a run the host's camp (the server saves it a moment later); in the main menu
        /// and the lobby the save file on this machine, for the next session hosted here (Docs/Metaprogression.md, section 5).
        /// </summary>
        static void ResetCamp()
        {
            if (InRun)
            {
                if (Session.IsServer) CampSite.ResetCampServer();
                return;
            }
            MetaSave.Save(MetaSave.DefaultPath, new MetaProgress());
        }

        void UpdateSettingsLabels()
        {
            if (CampReset != null) Ui.Show(CampReset, Session.IsServer);
            SensitivityLabel.text = m_SensitivityText.Format("menu.sensitivity", GameSettings.Sensitivity * 10f);
            FovLabel.text = m_FovText.Format("menu.fov", GameSettings.Fov);
            VolumeLabel.text = m_VolumeText.Format("menu.volume", GameSettings.MasterVolume * 100f);
            MusicLabel.text = m_MusicText.Format("menu.music", GameSettings.MusicVolume * 100f);
            UpdateVoiceLabels();
            UpdateSmoothingList();
            UpdateChoiceLists();
            if (Language != null)
            {
                var label = LabelOf(Language);
                string text = m_LanguageText.Track(0) ? m_LanguageText.Keep(Loc.F("menu.language", Loc.NameOf(Loc.Language))) : m_LanguageText.Text;
                if (label != null && label.text != text) label.text = text;
            }
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            SettingsOpen = default;
            LookOpen = default;
            s_Tab = default;
            s_Applied = default;
        }
    }
}
