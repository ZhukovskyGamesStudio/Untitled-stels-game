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
    /// Main menu (host / join), the in-game Esc menu with every control (rebindable) and the settings page (prefab UI/Menu).
    /// Buttons, sliders and toggles are pre-built in the prefab; this presenter wires them up and shows the right page.
    /// </summary>
    public class GameMenu : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }
        public static bool SettingsOpen { get; private set; }
        /// <summary>The controls page opened from the main menu (in a game they are on the pause page).</summary>
        public static bool ControlsOpen { get; private set; }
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
        public GameObject MainPage;
        public GameObject PausePage;
        public GameObject SettingsPage;

        [Header("Main")]
        public Text SteamStatus;
        public Button HostSteam;
        public Text LocalCaption;
        public Button HostLocal;
        public InputField Address;
        public Button Join;
        public Text NetStatus;
        public Button MainSettings;
        public Button MainControls;
        public Button Quit;

        [Header("Character editor")]
        [Tooltip("Opens the character editor from the main menu")]
        public Button MainLook;
        public GameObject LookPage;
        [Tooltip("The stage's picture (its camera's render texture); dragging over it turns the person")]
        public RawImage LookView;
        public UiDrag LookDrag;
        [Tooltip("One per HumanLookRules.EditorSliders, in its order")]
        public Slider[] LookSliders = new Slider[0];
        [Tooltip("The previous / the next of the player's characters (HumanRoster)")]
        public Button LookPrev;
        public Button LookNext;
        [Tooltip("Which of the characters is open: 2 / 3")]
        public Text LookNumber;
        [Tooltip("The open character's name (empty: shown by its number)")]
        public InputField LookName;
        [Tooltip("A new character (a random person, like the dice); the open one stays saved")]
        public Button LookNew;
        [Tooltip("Deletes the open character (the last one stays)")]
        public Button LookDelete;
        [Tooltip("One per HumanLookRules.WearSlots, in its order: cycles that slot's items (any with any: the class has no say)")]
        public Button[] LookWear = new Button[0];
        [Tooltip("Cycles the hairstyles (HumanLookRules.HairStyles)")]
        public Button LookHair;
        [Tooltip("Cycles the eye colours (HumanLookRules.EyeColours)")]
        public Button LookEyes;
        [Tooltip("Cycles the brows (HumanLookRules.BrowStyles)")]
        public Button LookBrow;
        [Tooltip("Cycles the hair colours (HumanLookRules.HairColours)")]
        public Button LookTone;
        [Tooltip("The camera on the face / on the whole person")]
        public Button LookZoom;
        public Button LookRandom;
        public Button LookReset;
        public Button LookDone;
        [Tooltip("The stage (prefab UI/LookStage): made while the editor is open, far from everything")]
        public HumanLookStage LookStagePrefab;
        public Vector3 LookStageAt = new(0f, -500f, 0f);

        [Header("Friends in game (Steam)")]
        public Text FriendsStatus;
        public RectTransform FriendList;
        public FriendLobbyRowView FriendRowPrefab;
        public Button RefreshFriends;
        [Tooltip("Seconds between automatic refreshes while the main menu is open.")]
        public float FriendsRefreshInterval = 5f;

        [Header("Pause")]
        public Text Role;
        public Button Invite;
        public Button Resume;
        [Tooltip("\"I'm stuck\": moves the local player to the nearest free spot.")]
        public Button Unstuck;
        public Button PauseSettings;
        public Button Leave;

        [Header("Controls")]
        [Tooltip("Every control, rebindable: next to the pause buttons in a game, its own page from the main menu.")]
        public ControlsPanel KeysPanel;
        public GameObject ControlsBackdrop;
        public Button ControlsDone;

        [Header("Settings")]
        public Text SensitivityLabel;
        public Slider Sensitivity;
        public Text FovLabel;
        public Slider Fov;
        public Toggle InvertY;
        public Toggle HeadBob;
        public Toggle CrouchToggle;
        public Text VolumeLabel;
        public Slider Volume;
        public Text MusicLabel;
        public Slider Music;
        [Tooltip("Cycles the languages of the texts (Loc.All); its label names the current one.")]
        public Button Language;
        [Tooltip("Cycles the ways edges are smoothed (SmoothingRules); its label names the current one.")]
        public Button Smoothing;
        [Tooltip("The style's light and colour, new or as before the rework (GameSettings.NewLighting); its label names the current one.")]
        public Button Lighting;
        [Tooltip("The models' baked maps and the 2K scans, new or old (GameSettings.NewTextures); its label names the current one.")]
        public Button Textures;
        [Tooltip("How big the textures are read: full, half or a quarter (GameSettings.TextureSize); its label names the current one.")]
        public Button TextureSize;
        public Toggle VSync;
        [Tooltip("The room lamps' shadows of walls and furniture drawn once and kept (GameSettings.ShadowCache; from the next house).")]
        public Toggle ShadowCache;
        [Tooltip("The frame rate and the frame's time on screen (GameHUD.FpsLabel)")]
        public Toggle ShowFps;
        public Button Defaults;
        [Tooltip("Start the camp of survivors from nothing (the host's progress: shown only to the host and in the main menu); asks once before.")]
        public Button CampReset;
        public Button Done;

        [Header("Voice chat")]
        [Tooltip("Cycles voice activation / push-to-talk / off.")]
        public Button VoiceMode;
        [Tooltip("Cycles the microphones (Microphone.devices); its label names the current one.")]
        public Button VoiceDevice;
        public Text MicSensitivityLabel;
        public Slider MicSensitivity;
        public Text MicLevelLabel;
        [Tooltip("Live level of the microphone (not interactive); its fill turns green above the voice activation threshold.")]
        public Slider MicLevel;
        public Toggle NoiseSuppression;
        public Text VoiceVolumeLabel;
        public Slider VoiceVolume;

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
            m_FriendRows = new UiPool<FriendLobbyRowView>(FriendRowPrefab, FriendList);
            RefreshFriends.onClick.AddListener(() => m_NextFriendsRefresh = 0f);
            HostSteam.onClick.AddListener(() => Session.Launcher.HostSteam());
            HostLocal.onClick.AddListener(() => Session.Launcher.HostLocal());
            Join.onClick.AddListener(() => Session.Launcher.JoinLocal(Address.text));
            MainSettings.onClick.AddListener(OpenSettings);
            MainControls.onClick.AddListener(() => ControlsOpen = true);
            ControlsDone.onClick.AddListener(() => ControlsOpen = false);
            Quit.onClick.AddListener(Application.Quit);
            WireLook();

            Invite.onClick.AddListener(() => Session.Launcher.InviteFriends());
            Resume.onClick.AddListener(() => IsOpen = false);
            if (Unstuck != null)
                Unstuck.onClick.AddListener(() =>
                {
                    IsOpen = false;
                    PlayerController.Local?.RequestUnstuck();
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
            Defaults.onClick.AddListener(() =>
            {
                GameSettings.ResetToDefaults();
                VoicePrefs.ResetToDefaults();
                SyncSettingsControls();
            });
            Done.onClick.AddListener(CloseSettings);
            if (CampReset != null)
                CampReset.onClick.AddListener(() =>
                {
                    // twice: the first click asks (the label), the second resets; leaving the settings calls it off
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
            if (Smoothing != null) Smoothing.onClick.AddListener(() => GameSettings.Smoothing = SmoothingRules.Next(GameSettings.Smoothing));
            if (VSync != null) VSync.onValueChanged.AddListener(v => GameSettings.VSync = v);
            if (ShadowCache != null) ShadowCache.onValueChanged.AddListener(v => GameSettings.ShadowCache = v);
            if (ShowFps != null) ShowFps.onValueChanged.AddListener(v => GameSettings.ShowFps = v);
            if (Lighting != null) Lighting.onClick.AddListener(() => GameSettings.NewLighting = !GameSettings.NewLighting);
            if (Textures != null) Textures.onClick.AddListener(() => GameSettings.NewTextures = !GameSettings.NewTextures);
            if (TextureSize != null) TextureSize.onClick.AddListener(() => GameSettings.TextureSize = TextureSizeRules.Next(GameSettings.TextureSize));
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
                LookWear[i].onClick.AddListener(() => { m_Look = HumanLookRules.NextWear(Own(), slot, m_Stage != null ? m_Stage.Template : null); ShowLook(true); });
            }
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
            if (!sliders) return;
            var shown = HumanLookRules.Resolve(m_Look, m_Stage != null ? m_Stage.Preset : default);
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
            Loc.Use(Loc.All[(i + 1) % Loc.All.Length]);
        }

        static void OpenSettings()
        {
            GameSettings.EnsureLoaded();
            SettingsOpen = true;
        }

        static void CloseSettings()
        {
            GameSettings.Save();
            SettingsOpen = false;
        }

        void Update()
        {
            var net = Session.Launcher;
            if (net == null) return;
            bool running = Session.IsRunning;
            if (!running) IsOpen = false;
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (ControlsPanel.Rebinding) KeysPanel.Cancel();
                else if (SettingsOpen) CloseSettings();
                else if (LookOpen && !running) CloseLook();
                else if (ControlsOpen && !running) ControlsOpen = false;
                // at a terminal, a safe or a vault console Esc leaves that first; the next one opens the menu
                else if (running && !IsOpen && Stealth.Player.PlayerController.Local != null && Stealth.Player.PlayerController.Local.LeaveModeOnEscape()) { }
                else if (running) IsOpen = !IsOpen;
            }
            if (running) ControlsOpen = false;
            if (running && LookOpen) CloseLook();

            bool settings = SettingsOpen && (IsOpen || !running);
            bool look = LookOpen && !settings && !running;
            bool main = !settings && !running && !look;
            bool pause = !settings && running && IsOpen;
            bool keys = pause || (main && ControlsOpen);
            if (settings && !SettingsPage.activeSelf) SyncSettingsControls();
            if (keys && !KeysPanel.gameObject.activeSelf) GameSettings.EnsureLoaded(); // the saved bindings
            Ui.Show(SettingsPage, settings);
            Ui.Show(MainPage, main);
            if (LookPage != null) Ui.Show(LookPage, look);
            Ui.Show(PausePage, pause);
            Ui.Show(KeysPanel, keys);
            Ui.Show(ControlsBackdrop, main && ControlsOpen);
            Ui.Show(ControlsDone, main && ControlsOpen);

            if (main) UpdateMain(net);
            if (pause) UpdatePause(net);
            if (settings) UpdateSettingsLabels();
            else if (m_CampResetAsked)
            {
                // (left the settings: the question and the «done» are called off)
                m_ConfirmCampReset = m_CampResetAsked = false;
                SetLabel(CampReset, Loc.T("menu.camp_reset"));
            }
            VoiceCapture.Testing = settings;
        }

        void LateUpdate()
        {
            // Menus always get a free cursor — also right after leaving a session, when the player that locked it is gone.
            if (Session.IsRunning && !IsOpen && !SettingsOpen) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void UpdateMain(ISessionLauncher net)
        {
            SteamStatus.text = net.SteamStatus; // only our words: the technical reason is in the log
            HostSteam.interactable = net.SteamAvailable;
            LocalCaption.text = Loc.F("menu.local", net.LocalPort);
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
            foreach (var lobby in lobbies) m_FriendRows.Next().Set(lobby, id => net.JoinFriendLobby(id));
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
            string mode = VoicePrefs.Mode switch
            {
                Stealth.Audio.VoiceMode.PushToTalk => Loc.F("menu.voice_ptt", Controls.Label(GameAction.PushToTalk)),
                Stealth.Audio.VoiceMode.Off => Loc.T("menu.voice_off"),
                _ => Loc.T("menu.voice_activity"),
            };
            SetLabel(VoiceMode, mode);
            string device = string.IsNullOrEmpty(VoicePrefs.Device) ? Loc.T("menu.voice_default_mic") : VoicePrefs.Device;
            SetLabel(VoiceDevice, Loc.F("menu.voice_device", device));
            MicSensitivityLabel.text = Loc.F("menu.voice_sensitivity", VoicePrefs.Sensitivity * 100f);
            VoiceVolumeLabel.text = Loc.F("menu.voice_volume", VoicePrefs.Volume * 100f);
            var cap = VoiceCapture.Instance;
            bool live = cap != null && cap.Running;
            MicLevelLabel.text = !VoiceNative.Available ? Loc.T("menu.voice_unavailable")
                : live ? Loc.T("menu.voice_level") : Loc.T("menu.voice_no_mic");
            float db = live ? cap.LevelDb : VoiceLevel.Silence;
            MicLevel.SetValueWithoutNotify(Mathf.InverseLerp(-70f, 0f, db));
            var fill = MicLevel.fillRect != null ? MicLevel.fillRect.GetComponent<Graphic>() : null;
            bool open = live && db >= VoiceGate.ThresholdDb(VoicePrefs.Sensitivity, Tuning.Audio.Voice);
            if (fill != null) fill.color = open ? UiPalette.MarkGreen : UiPalette.Rule;
        }

        static void SetLabel(Button button, string text)
        {
            var label = button.GetComponentInChildren<Text>();
            if (label != null && label.text != text) label.text = text;
        }

        /// <summary>The reset's label says something else than its name (the question, «done»).</summary>
        bool m_CampResetAsked;

        /// <summary>
        /// The camp from nothing: in a session the host's camp (the server saves it a moment later); in the main menu the
        /// save file on this machine, for the next session hosted here (Docs/Metaprogression.md, section 5).
        /// </summary>
        static void ResetCamp()
        {
            var gm = GameManager.Instance;
            if (Session.IsRunning)
            {
                if (Session.IsServer && gm != null) gm.ResetCampServer();
                return;
            }
            MetaSave.Save(MetaSave.DefaultPath, new MetaProgress());
        }

        void UpdateSettingsLabels()
        {
            if (CampReset != null) Ui.Show(CampReset, Session.IsServer);
            SensitivityLabel.text = Loc.F("menu.sensitivity", GameSettings.Sensitivity * 10f);
            FovLabel.text = Loc.F("menu.fov", GameSettings.Fov);
            VolumeLabel.text = Loc.F("menu.volume", GameSettings.MasterVolume * 100f);
            MusicLabel.text = Loc.F("menu.music", GameSettings.MusicVolume * 100f);
            UpdateVoiceLabels();
            if (Smoothing != null) SetLabel(Smoothing, Loc.F("menu.smoothing", Loc.T(SmoothingRules.Key(GameSettings.Smoothing))));
            if (Lighting != null) SetLabel(Lighting, Loc.T(GameSettings.NewLighting ? "menu.lighting_new" : "menu.lighting_old"));
            if (Textures != null) SetLabel(Textures, Loc.T(GameSettings.NewTextures ? "menu.textures_new" : "menu.textures_old"));
            if (TextureSize != null) SetLabel(TextureSize, Stealth.Level.ShapeLibrary.AfterRestart
                ? Loc.F("menu.texture_size_restart", GameSettings.TextureSize switch { Stealth.Player.TextureSize.Full => "2K", Stealth.Player.TextureSize.Half => "1K", _ => "512" }) // (the long name did not fit the row)
                : Loc.T(TextureSizeRules.Key(GameSettings.TextureSize)));
            if (Language != null)
            {
                var label = Language.GetComponentInChildren<Text>();
                string text = Loc.F("menu.language", Loc.NameOf(Loc.Language));
                if (label != null && label.text != text) label.text = text;
            }
        }
    }
}
