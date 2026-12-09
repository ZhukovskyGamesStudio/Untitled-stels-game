using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// HUD presenter (prefab UI/HUD). Principle: almost no text. The reticle changes its glyph when E would do something
    /// (<see cref="ReticleRules"/>), the keys of the moment sit quietly in the bottom right corner (<see cref="HintRules"/>),
    /// noise, light and health are icons in the bottom left; overlays only while something is happening (damage, gas, alarm).
    /// Every element is pre-built in the prefab; this component only shows, hides, moves and recolours them.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        public static GameHUD Instance { get; private set; }

        public const float IconRange = 25f;
        /// <summary>Where the "+N" of fuel starts, next to the fuel bar.</summary>
        public const float GainX = 310f, GainY = -47f;
        /// <summary>How opaque the hint stack is: there, but not calling for attention (its slips are paper: much less and they wash out).</summary>
        public const float HintAlpha = 0.88f;

        [Header("Root")]
        public RectTransform Canvas;
        public GameObject Content;
        [Tooltip("Fades the whole HUD out while the drive scene plays (the drive speaks for itself).")]
        public CanvasGroup ContentGroup;

        [Header("Overlays")]
        public Image LowHpVignette;
        public Image HitFlash;
        public Image GasVignette;
        [Tooltip("The coffee's speed lines round the edges (Tools/Art/generate_speed_lines.py): shown while running caffeinated.")]
        public Image SpeedLines;
        float m_Rush;
        public Image GasTint;
        public Text LaughText;
        [Tooltip("Seconds of laughing gas left before passing out.")]
        public Text GasText;
        public Image DownedTint;
        [Tooltip("Knocked out: whose eyes you look through (or that you are out).")]
        public Text DownedText;
        [Tooltip("Hiding in the hatch: the view goes dark.")]
        public Image HatchTint;
        [Tooltip("In the exit hatch: who is still missing, or the countdown.")]
        public Text HatchText;
        [Tooltip("In the sewer, once the car is in a tunnel: the countdown to the next house.")]
        public Text RouteCountdown;
        [Tooltip("Black over everything between the drive scene and the next house.")]
        public Image LoadingFade;
        public GameObject AlarmFrame;
        public Image[] AlarmEdges;
        public Text AlarmLabel;

        [Header("Reticle")]
        public RectTransform ArcLayer;
        public ArcView ArcPrefab;
        public ArcView HitArc;
        public Image ReticleGlyph;
        [Tooltip("The hold progress around the reticle (a radial fill).")]
        public Image ReticleRing;
        [Tooltip("One sprite per ReticleIcon, in its order (Dot first).")]
        public Sprite[] ReticleSprites;
        public BarView Stamina;

        [Header("Hints (bottom right)")]
        public RectTransform HintStack;
        public HintView HintPrefab;

        [Header("World markers")]
        public RectTransform IconLayer;
        [Tooltip("Suspicion bar + \"?\" / \"!\" over robots and devices.")]
        public SuspicionMarkerView SuspicionPrefab;
        public RectTransform MarkerLayer;
        public TeamMarkerView TeamMarkerPrefab;
        public RectTransform HatchMarker;
        public Image HatchDiamond;
        public Text HatchLabel;

        [Header("Status (bottom left)")]
        [Tooltip("How lit you are = how well eyes see you: a closed eye in the dark, wide open in full light.")]
        public Image Eye;
        public Sprite[] EyeSprites;
        [Tooltip("How loud you are: a speaker with 0–3 waves.")]
        public Image Speaker;
        public Sprite[] SpeakerSprites;
        public Image[] Hearts;
        public Sprite HeartFull, HeartEmpty;
        [Tooltip("The team's hack slots, bottom left: lit = a robot / device is switched off.")]
        public Image[] HackSlots;
        [Tooltip("The card the hack slots lie on, beside the status card: shown only while there are slots to show (the keyboard in the hand), as wide as they are.")]
        public RectTransform HackPanel;
        /// <summary>The hack card's layout: from one slot to the next, and its padding left and right.</summary>
        public const float HackStep = 28f, HackPad = 8f;
        [Tooltip("Tired arms: this player has swung a hammer in this house (it cannot again; a teammate can).")]
        public Image TiredArms;
        [Header("The house's clock")]
        [Tooltip("Its time card: from plain paper through the pink copy to a reddish sheet as extra robots come.")]
        public Image ClockPanel;
        [Tooltip("A small tab on the clock's card in the colour of the danger zone the player stands in (green, yellow, red).")]
        public Image ZoneTab;
        public Text ClockTime, ClockNext, ClockCount;
        [Tooltip("The frame rate and the frame's time (Settings: show FPS), top middle")]
        public Text FpsLabel;
        [Tooltip("From the last extra robot to the next.")]
        public BarView ClockBar;
        [Tooltip("The clock bar's scale: ticks laid over it (HouseClockRules.Ticks), the unused ones hidden.")]
        public RectTransform[] ClockTicks;
        readonly List<float> m_Ticks = new();
        [Header("The team comes up into the house")]
        public CanvasGroup EntryBanner;
        public Text EntryTitle, EntrySub;
        [Header("The drive: the last house's titles")]
        [Tooltip("The last house's report on the drive: a world-space sheet outside the car, before its windscreen (prefab UI/DriveReport)")]
        public DriveReportView DriveReportPrefab;
        DriveReportView m_Report;
        [Tooltip("A free hack slot: the bolt.")]
        public Sprite HackFree;
        [Tooltip("A taken hack slot: the picture of what is switched off (indexed by RobotKind).")]
        public Sprite[] HackKindIcons;

        [Header("Panels")]
        [Tooltip("The top-left column (the house's card, the clock, the tasks): slides in from the left while TAB is held (TabPanelRules).")]
        public RectTransform TopLeftColumn;
        float m_TopLeftShown, m_TopLeftX = float.NaN;
        public Text HouseLabel;
        public Text QuotaLabel;
        public BarView QuotaBar;
        [Tooltip("A tick on the fuel bar (a template, off): one at what each way on costs.")]
        public Image FuelTick;
        public RectTransform GainRect;
        public Text GainLabel;
        [Tooltip("The house's tasks on a sticky note under the house's card (hidden when there are none).")]
        public GameObject ObjectiveNote;
        [Tooltip("Where the task lines go (the note itself: it grows with them).")]
        public RectTransform TaskRows;
        public TaskRowView TaskRowPrefab;
        UiPool<TaskRowView> m_TaskRows;
        [Tooltip("The camp chief's errand on a note of its own under the tasks (hidden when there is none).")]
        public GameObject ErrandNote;
        public TaskRowView ErrandRow;
        int m_ErrandShown = -1, m_ErrandShownTarget, m_ErrandDone = -1;
        float m_NewsUntil = -1f;
        [Tooltip("The roster card top right (hidden while playing alone).")]
        public RectTransform TeamList;
        public TeamRowView TeamRowPrefab;
        public CanvasGroup Banner;
        public RectTransform BannerRect;
        public Text BannerLabel;
        public GameObject RunOver;
        public Text RunOverTotal;
        [Tooltip("The button 'back to camp' on the run-over sheet (any player takes the team back to the camp for a new run; the cursor is free while the run is over).")]
        public Button RunOverToCamp;

        [Header("Map and callouts")]
        [Tooltip("The whole building's map on the screen, north-up — only for the test hook (a map terminal shows its floors on its monitors: TerminalScreens).")]
        public MapView BigMap;
        [Tooltip("The tablet's screen (world-space canvas, laid on the screen of the tablet in the hand): its minimap of what the team has seen.")]
        public RectTransform TabletScreen;
        public MapView TabletMap;
        /// <summary>The tablet screen canvas's width in its units (its height follows the screen's shape).</summary>
        public const float TabletScreenWidth = 380f;
        [Tooltip("Pings and marked robots on screen, through walls.")]
        public RectTransform CalloutLayer;
        public CalloutMarkerView CalloutPrefab;

        // The status card's icons are outlined pictures on paper: their fill is the colour (a pale one is "nothing").
        static readonly Color[] NoiseColors = { UiPalette.PaperShade, UiPalette.NoteBlue, UiPalette.MarkOrange, UiPalette.Danger };

        readonly BannerQueue m_Banners = new();
        readonly GainTracker m_Gain = new();
        readonly HitFeedback m_Hit = new();
        readonly List<Hint> m_Hints = new();
        UiPool<ArcView> m_Arcs;
        UiPool<SuspicionMarkerView> m_Icons;
        UiPool<TeamMarkerView> m_Markers;
        UiPool<TeamRowView> m_TeamRows;
        UiPool<CalloutMarkerView> m_Callouts;
        UiPool<HintView> m_HintRows;
        bool m_ForceMap;
        GameManager m_Subscribed;

        /// <summary>The hint lines of this frame, joined (logs of the autopilot).</summary>
        public Prompt CurrentPrompt { get; private set; }
        public Reticle CurrentReticle { get; private set; }
        public IReadOnlyList<Hint> CurrentHints => m_Hints;
        public Vector3 LastHitDirection => m_Hit.Direction;
        public float LastHitTime => m_Hit.Time;

        Vector2 Size => Canvas.rect.size;

        void Awake()
        {
            Instance = this;
            Stealth.Player.PlayerController.LocalHit += FlashHit;
            m_Arcs = new UiPool<ArcView>(ArcPrefab, ArcLayer);
            m_Icons = new UiPool<SuspicionMarkerView>(SuspicionPrefab, IconLayer);
            m_Markers = new UiPool<TeamMarkerView>(TeamMarkerPrefab, MarkerLayer);
            m_TeamRows = new UiPool<TeamRowView>(TeamRowPrefab, TeamList);
            m_TaskRows = new UiPool<TaskRowView>(TaskRowPrefab, TaskRows);
            m_Callouts = new UiPool<CalloutMarkerView>(CalloutPrefab, CalloutLayer);
            m_HintRows = new UiPool<HintView>(HintPrefab, HintStack);
            if (RunOverToCamp != null) RunOverToCamp.onClick.AddListener(() => GameManager.Instance?.RequestRestart());
            // the tablet's screen lives in the world (on the tablet in the hand), not under the HUD's overlay canvas
            if (TabletScreen != null)
            {
                TabletScreen.SetParent(null, false);
                // a root canvas of its own now: in the world (set only here — on a nested canvas it would be the HUD's mode)
                if (TabletScreen.TryGetComponent<Canvas>(out var canvas)) canvas.renderMode = RenderMode.WorldSpace;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Stealth.Player.PlayerController.LocalHit -= FlashHit;
            Stealth.Game.UploadPace.Set(false); // (never left fast after the HUD is gone)
            if (TabletScreen != null) Destroy(TabletScreen.gameObject); // (detached into the world)
        }

        public void FlashHit(Vector3 awayFromSource) => m_Hit.Hit(awayFromSource, Time.time);

        public void ShowBanner(string text) => m_Banners.Push(text);

        // ------------------------------------------------------------------ frame

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm != m_Subscribed)
            {
                if (m_Subscribed != null) m_Subscribed.OnBanner -= ShowBanner;
                if (gm != null) gm.OnBanner += ShowBanner;
                m_Subscribed = gm;
            }
            ShowFps();
            var me = PlayerController.Local;
            bool active = gm != null && me != null;
            if (gm != null) ShowLoadingFade(gm, me); // black from the first frame of a session until the player stands in place
            else { Stealth.Game.UploadPace.Set(false); m_Fade = 1f; m_LoadingSince = -1f; m_LoadedFor = int.MinValue; if (LoadingFade != null) Ui.Show(LoadingFade, false); }
            Ui.Show(Content, active);
            if (!active) return;

            float now = Time.time;
            m_Hit.Update(Time.deltaTime);
            m_Banners.Update(now);
            m_Gain.Observe(gm.Collected, now);
            bool driveScene = gm.DriveUntil > 0; // the drive on to the next house speaks for itself
            bool hideHud = driveScene || me != null && me.Choosing; // (the start screen has its own)
            if (ContentGroup != null) ContentGroup.alpha = Mathf.MoveTowards(ContentGroup.alpha, hideHud ? 0f : 1f, Time.deltaTime * 2.5f);
            UnityEngine.Profiling.Profiler.BeginSample("HUD.ContextHints");
            var context = BuildContext(gm, me);
            CurrentReticle = driveScene ? Reticle.Hidden : ReticleRules.Choose(context);
            HintRules.Collect(context, m_Hints);
            UnityEngine.Profiling.Profiler.EndSample();
            if (driveScene) m_Hints.Clear();
            CurrentPrompt = m_Hints.Count > 0 ? new Prompt(1, "", string.Join(" · ", m_Hints)) : default;

            UnityEngine.Profiling.Profiler.BeginSample("HUD.Overlays");
            ShowOverlays(gm, me, now);
            ShowHatch(gm, me);
            ShowRouteCountdown(gm);
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("HUD.DetectionIcons");
            ShowDetection(me, now);
            ShowRobotIcons(me);
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("HUD.ReticleBars");
            ShowReticle();
            ShowHints();
            ShowStamina(me);
            ShowNoise(me, now);
            ShowVisibility(me, now);
            UnityEngine.Profiling.Profiler.EndSample();
            UnityEngine.Profiling.Profiler.BeginSample("HUD.QuotaHealthSlots");
            ShowQuota(gm, now);
            ShowHatchMarker(gm, me);
            ShowHealth(me);
            ShowHackSlots(gm, me);
            ShowTopLeft(gm, me);
            UnityEngine.Profiling.Profiler.EndSample();
            if (TiredArms != null) Ui.Show(TiredArms, me.TiredArms && !me.Downed && gm.Phase == RunPhase.Playing);
            UnityEngine.Profiling.Profiler.BeginSample("HUD.ClockTeamMaps");
            ShowHouseClock(gm);
            ShowEntryBanner(gm);
            ShowHouseStats(gm);
            ShowTeam(me, now);
            ShowCallouts(gm, me, now);
            ShowMaps(gm, me);
            ShowBannerLine(now);
            UnityEngine.Profiling.Profiler.EndSample();
            Ui.Show(RunOver, gm.Phase == RunPhase.Failed);
            if (gm.Phase == RunPhase.Failed) RunOverTotal.text = Loc.F("hud.run_total", gm.RunTotal);
        }

        // ------------------------------------------------------------------ the house's clock, its first moment, its titles

        /// <summary>
        /// The house's clock, a time card under the house's card: it counts up from when the team came up into the house,
        /// shows when the next extra robot comes (not a countdown: the clock's second it comes at) with a bar to it, and the
        /// card gets redder with every robot that has come (<see cref="HouseClockRules.Heat"/>, <see cref="UiPalette.HeatPaper"/>).
        /// </summary>
        readonly FrameMeter m_Frames = new();

        /// <summary>The frame rate and the frame's time, if the player asked for them: a fresh pair twice a second.</summary>
        void ShowFps()
        {
            if (FpsLabel == null) return;
            bool on = GameSettings.ShowFps;
            Ui.Show(FpsLabel, on);
            if (!on) { m_Frames.Reset(); return; }
            if (!m_Frames.Add(Time.unscaledDeltaTime)) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            FpsLabel.text = Loc.F("hud.fps", m_Frames.Fps.ToString("0", inv), m_Frames.Milliseconds.ToString("0.0", inv));
        }

        void ShowHouseClock(GameManager gm)
        {
            if (ClockPanel == null) return;
            bool on = gm.Phase == RunPhase.Playing && gm.HouseClockAt > 0;
            Ui.Show(ClockPanel, on);
            if (!on) return;
            float t = gm.HouseClock;
            var clock = Tuning.Run.Rules.ReinforcementsFor(FloorArea());
            float next = clock.NextAt(t), prev = clock.PreviousAt(t);
            int came = clock.Due(t);
            var color = UiPalette.HeatPaper(HouseClockRules.Heat(came));
            if (ClockPanel.color != color) ClockPanel.color = color;
            string time = HouseClockRules.Format(t), at = next < 0f ? "" : HouseClockRules.Format(next); // (no more of them: nothing)
            if (ClockTime.text != time) ClockTime.text = time;
            if (ClockNext.text != at) ClockNext.text = at;
            if (ClockBar != null) ClockBar.Set(next < 0f ? 1f : Mathf.InverseLerp(prev, next, t), came > 0 ? UiPalette.Stamp.A(0.75f) : UiPalette.MarkPink);
            if (ClockTicks != null)
            {
                HouseClockRules.Ticks(prev, next, ClockTicks.Length, m_Ticks);
                for (int i = 0; i < ClockTicks.Length; i++)
                {
                    var tick = ClockTicks[i];
                    bool shown = i < m_Ticks.Count;
                    Ui.Show(tick, shown);
                    if (!shown) continue;
                    var anchor = new Vector2(m_Ticks[i], tick.anchorMin.y);
                    if (tick.anchorMin != anchor) { tick.anchorMin = anchor; tick.anchorMax = new Vector2(m_Ticks[i], tick.anchorMax.y); }
                }
            }
            if (ZoneTab != null)
            {
                var me = PlayerController.Local;
                var layout = Stealth.Level.ActiveLevel.Layout;
                bool inHouse = me != null && layout != null && layout.Zones != null && layout.RoomAt(me.transform.position + Vector3.up * 0.3f) != null;
                Ui.Show(ZoneTab, inHouse);
                if (inHouse)
                {
                    var zone = HudRules.ZoneColor(layout.ZoneAt(me.transform.position));
                    if (ZoneTab.color != zone) ZoneTab.color = zone;
                }
            }
            if (ClockCount != null)
            {
                string n = came > 0 ? "+" + came : "";
                if (ClockCount.text != n) ClockCount.text = n;
            }
        }

        /// <summary>
        /// The top-left column slides in from the left while TAB is held or the crosshair is on the car's shredder, and back
        /// out after (<see cref="TabPanelRules"/>); hidden, it is off the screen's edge and switched off.
        /// </summary>
        void ShowTopLeft(GameManager gm, PlayerController me)
        {
            if (TopLeftColumn == null) return;
            if (float.IsNaN(m_TopLeftX)) m_TopLeftX = TopLeftColumn.anchoredPosition.x; // (where the builder put it: out)
            bool open = TabPanelRules.Open(Controls.Held(GameAction.Hands) || DevFlags.ForceHandsMode, GameMenu.IsOpen || CheatPanel.IsOpen,
                me != null && me.Choosing, gm.DriveUntil > 0, gm.Phase == RunPhase.Failed, me != null && me.UseTarget is Stealth.Vehicles.CarHopper,
                Time.unscaledTime < m_NewsUntil || gm.InCamp); // (in the camp the cards stay out: its name, the chief's errand)
            m_TopLeftShown = TabPanelRules.Step(m_TopLeftShown, open, Time.unscaledDeltaTime);
            float hidden = -(TopLeftColumn.rect.width + 24f); // past the edge, the zone tab and the shadows too
            var p = TopLeftColumn.anchoredPosition;
            float x = TabPanelRules.X(m_TopLeftShown, hidden, m_TopLeftX);
            if (!Mathf.Approximately(p.x, x)) TopLeftColumn.anchoredPosition = new Vector2(x, p.y);
            Ui.Show(TopLeftColumn, m_TopLeftShown > 0f);
        }

        LevelLayout m_AreaOf;
        float m_Area;

        /// <summary>The house's floor area (its rooms are summed once per house).</summary>
        float FloorArea()
        {
            var l = ActiveLevel.Layout;
            if (l == null) return 0f;
            if (m_AreaOf != l) (m_AreaOf, m_Area) = (l, l.FloorArea);
            return m_Area;
        }

        double m_ClockSeen = -1;
        float m_EntryAt = -100f;

        /// <summary>The moment the team first comes up into the house and its clock starts: a big notice across the screen for everyone.</summary>
        void ShowEntryBanner(GameManager gm)
        {
            if (EntryBanner == null) return;
            if (gm.HouseClockAt != m_ClockSeen)
            {
                // (a player who joins a house already going sees no notice: the clock has run a while)
                if (m_ClockSeen >= 0 && gm.HouseClockAt > 0 && gm.HouseClock < 5f)
                {
                    m_EntryAt = Time.unscaledTime;
                    Audio.Sfx.Ui(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Ping : null, 1f);
                }
                m_ClockSeen = gm.HouseClockAt;
            }
            float age = Time.unscaledTime - m_EntryAt;
            const float hold = 3.2f, fade = 0.6f;
            float a = age < 0.25f ? age / 0.25f : age < hold ? 1f : 1f - (age - hold) / fade;
            a = Mathf.Clamp01(a);
            Ui.Show(EntryBanner, a > 0.001f);
            if (a <= 0.001f) return;
            EntryBanner.alpha = a;
            EntryTitle.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Exp(-age * 4f));
        }

        /// <summary>
        /// The drive to the next house: who did what in the last one, and everyone's title — on a sheet lying on the car's
        /// windscreen from outside (the same for the whole team, in the world), not on each player's screen.
        /// </summary>
        void ShowHouseStats(GameManager gm)
        {
            if (DriveReportPrefab == null) return;
            var car = Vehicles.Car.Active;
            bool on = car != null && gm.DriveUntil > 0 && gm.LastTitles.Count > 0 && gm.LastTitlesAt >= 0f && Time.time - gm.LastTitlesAt < 240f;
            if (!on && m_Report == null) return;
            if (m_Report == null) m_Report = Instantiate(DriveReportPrefab);
            Ui.Show(m_Report.Panel, on);
            if (!on) return;
            // before the windscreen from outside, its lower edge a few centimetres off the glass: read through it from every seat (with the body: it sways on the road)
            var body = car.Body != null ? car.Body : car.transform;
            var (at, turn) = DriveReportView.Pose(m_Report.Windscreen, m_Report.Lean, m_Report.Tilt, m_Report.Gap, m_Report.Height);
            m_Report.transform.SetPositionAndRotation(body.TransformPoint(at), body.rotation * turn);
            var sheet = (RectTransform)m_Report.transform;
            if (sheet.rect.height > 0f) sheet.localScale = Vector3.one * (m_Report.Height / sheet.rect.height);
            var rows = m_Report.Rows;
            if (rows == null) return;
            Ui.Set(m_Report.Header, Loc.F("stats.header", gm.LastTitlesHouse), UiPalette.Ink);
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                bool shown = i < gm.LastTitles.Count;
                Ui.Show(row, shown);
                if (!shown) continue;
                var t = gm.LastTitles[i];
                var who = PlayerController.Find(t.Player);
                var team = PlayerLooks.TeamColor(PlayerLooks.SlotOf(t.Player));
                Ui.Set(row.Name, who != null ? who.Nick : "—", UiPalette.InkOf(team));
                Ui.Set(row.Title, Loc.T(HouseStats.TitleKey(t.Kind)), UiPalette.Pen);
                Ui.Set(row.Did, t.Kind == StatKind.None ? Loc.T(HouseStats.DidKey(t.Kind)) : string.Format(Loc.Plural(HouseStats.DidKey(t.Kind), Mathf.RoundToInt(t.Value)), Mathf.RoundToInt(t.Value)), UiPalette.InkSoft);
                Ui.Set(row.Numbers, Loc.F("stats.numbers", t.Fuel, t.Downs, t.Revives, t.Metres), UiPalette.InkFaint);
                if (row.Bar != null) row.Bar.color = team;
            }
        }

        float m_Fade = 1f, m_LoadingSince = -1f;
        int m_LoadedFor = int.MinValue; // the location (sewer instance / house seed) that already opened

        /// <summary>
        /// A location being set up (a new session, the sewer, a house started some other way) is black at once and opens
        /// only when the player stands in place (<see cref="LoadingRules"/>). The drive to the next house is never black:
        /// the house is built during the drive scene and its camera glides back into the player's eyes in the car
        /// (GameManager.Arrival) — the house counts as open once the player is in place there.
        /// </summary>
        void ShowLoadingFade(GameManager gm, PlayerController me)
        {
            if (LoadingFade == null) { Stealth.Game.UploadPace.Set(false); return; }
            var sewer = SewerLocation.Active;
            if (sewer != null && sewer.UnderHouse) sewer = null; // (a house's own sewer is part of the house: nothing to load)
            int here = sewer != null ? sewer.GetHashCode() : ActiveLevel.Layout != null ? ActiveLevel.Layout.Seed : 0;
            bool loading = false;
            bool driving = gm.DriveUntil > 0; // the drive is the show
            if (driving)
            {
                if (me != null && me.PlacedHere) m_LoadedFor = here;
                m_LoadingSince = -1f;
            }
            else if (here != m_LoadedFor)
            {
                if (m_LoadingSince < 0f) m_LoadingSince = Time.unscaledTime;
                loading = LoadingRules.StillLoading(me != null, me != null && me.PlacedHere, sewer != null, Vehicles.Car.Active != null,
                    Time.unscaledTime - m_LoadingSince);
                if (!loading) { m_LoadedFor = here; m_LoadingSince = -1f; }
            }
            Stealth.Game.UploadPace.Set(loading); // (textures go up faster while nothing is seen)
            if (loading) m_Fade = 1f; // no fade in: the jump must never be seen
            m_Fade = Mathf.MoveTowards(m_Fade, loading ? 1f : 0f, Time.unscaledDeltaTime / 0.9f);
            Ui.Show(LoadingFade, m_Fade > 0.001f);
            if (m_Fade > 0.001f) LoadingFade.color = new Color(0f, 0f, 0f, m_Fade);
        }

        /// <summary>
        /// In a hatch the view goes dark and a short line says who is still missing (everyone must be in a hatch, either
        /// one), that somebody must sit in the exit's, or counts down to the sewer.
        /// </summary>
        void ShowHatch(GameManager gm, PlayerController me)
        {
            bool inside = gm.Phase == RunPhase.Playing && me.InHatch;
            Ui.Show(HatchTint, inside);
            Ui.Show(HatchText, inside);
            if (!inside) return;
            float left = gm.LeaveAt > 0 ? Mathf.Max(0f, (float)(gm.LeaveAt - Session.ServerTime)) : -1f;
            string text;
            if (left >= 0f) text = Mathf.CeilToInt(left).ToString();
            else
            {
                string missing = string.Join(", ", PlayerController.All.Where(p => !p.InHatch && !p.KnockedOut).Select(p => p.Nick));
                text = missing.Length > 0 ? Loc.F("hud.hatch.waiting", missing)
                    : !PlayerController.All.Any(p => p.InHatch && p.HatchIndex == 1) ? Loc.T("hud.hatch.need_exit") : "";
            }
            if (HatchText.text != text) HatchText.text = text;
        }

        /// <summary>The way is chosen: a big countdown in the middle of the screen until the team goes.</summary>
        void ShowRouteCountdown(GameManager gm)
        {
            if (RouteCountdown == null) return;
            bool on = gm.GoAt > 0; // (in the sewer between houses or under the house)
            Ui.Show(RouteCountdown, on);
            if (!on) return;
            float left = Mathf.Max(0f, (float)(gm.GoAt - Session.ServerTime));
            string text = Mathf.Max(1, Mathf.CeilToInt(left)).ToString();
            if (RouteCountdown.text != text) RouteCountdown.text = text;
            // each second starts big and settles
            float f = left - Mathf.Floor(left);
            RouteCountdown.rectTransform.localScale = Vector3.one * (1f + 0.15f * f);
        }

        // ------------------------------------------------------------------ map and callouts

        /// <summary>Test hook: show the whole-house map as if sitting at a map terminal (on the player's floor).</summary>
        public void SetBigMap(bool open) => m_ForceMap = open;

        /// <summary>The test hook's whole-house map on the screen (a map terminal shows its floors on its own monitors: <see cref="TerminalScreens"/>).</summary>
        bool MapOpen(GameManager gm, PlayerController me)
        {
            if (GameMenu.IsOpen || gm.Exploration == null) return false;
            return m_ForceMap;
        }

        void ShowMaps(GameManager gm, PlayerController me)
        {
            ShowTabletScreen(gm, me);
            bool open = MapOpen(gm, me);
            Ui.Show(BigMap, open);
            if (!open) return;
            // the whole house and everything in it, on the player's floor
            BigMap.WholeHouse = true;
            BigMap.ViewFloor = -1;
            BigMap.Refresh(gm, me);
        }

        /// <summary>
        /// The tablet in the hand: its minimap (what the team has seen) on the screen of the model itself, wherever the hand
        /// holds it (<see cref="PlayerController.HeldScreen"/>; the hand key raises it to the eyes).
        /// </summary>
        void ShowTabletScreen(GameManager gm, PlayerController me)
        {
            if (TabletScreen == null || TabletMap == null) return;
            bool held = me.Hand.HeldScreen(out var parent, out var box);
            bool on = held && gm.Phase == RunPhase.Playing && gm.Exploration != null && !GameMenu.IsOpen;
            if (!on)
            {
                if (TabletScreen.gameObject.activeSelf) TabletScreen.gameObject.SetActive(false);
                if (TabletScreen.parent != null) TabletScreen.SetParent(null, false);
                return;
            }
            if (TabletScreen.parent != parent)
            {
                // face up on the screen face (the model lies along X, +Y up): the canvas's top towards the model's +Z
                TabletScreen.SetParent(parent, false);
                TabletScreen.localRotation = Quaternion.Euler(90f, 0f, 0f);
                TabletScreen.localPosition = new Vector3(box.center.x, box.max.y + 0.0008f, box.center.z);
                TabletScreen.sizeDelta = new Vector2(TabletScreenWidth, TabletScreenWidth * box.size.z / Mathf.Max(1e-4f, box.size.x));
                TabletScreen.localScale = Vector3.one * (box.size.x / TabletScreenWidth);
            }
            if (!TabletScreen.gameObject.activeSelf) TabletScreen.gameObject.SetActive(true);
            TabletMap.Upgraded = me.TryGetComponent<PlayerInventory>(out var tabletInv) && tabletInv.Backpack.HoldsExactly(ItemCatalog.ProTablet);
            TabletMap.Refresh(gm, me);
        }

        /// <summary>
        /// Teammates' pings and marked robots: a diamond with the distance, seen through walls, kept on the screen edge
        /// when out of view. Marked robots are also drawn through walls by the renderer.
        /// </summary>
        void ShowCallouts(GameManager gm, PlayerController me, float now)
        {
            m_Callouts.Begin();
            var cam = me.Camera;
            var size = Size;
            foreach (var d in Detector.All)
            {
                bool marked = d.IsMarked && !d.IsHacked;
                d.ShowThroughWalls(marked);
                if (!marked || cam == null) continue;
                var top = d.Position + Vector3.up * 0.7f;
                float left = d.MarkedUntil - Session.ServerTimeF;
                var red = UiPalette.Danger.A(left < 2f ? 0.5f + 0.5f * Mathf.Sin(now * 14f) : 1f);
                Callout(cam, size, top, red, Loc.F("hud.metres", Vector3.Distance(me.transform.position, d.Position)), false, 0f);
            }
            // marked things: lit through walls (their layer) and a yellow-green marker over each
            s_ThingMarks.Clear();
            foreach (var p in gm.Pings.Active)
            {
                if (p.Kind != PingKind.Thing) continue;
                s_ThingMarks.Add(p.Position);
                if (cam == null) continue;
                float left = p.Until - now;
                var green = UiPalette.MarkYellow.A(left < 2f ? 0.5f + 0.5f * Mathf.Sin(now * 14f) : 1f);
                Callout(cam, size, p.Position + Vector3.up * 0.35f, green, Loc.F("hud.metres", Vector3.Distance(me.transform.position, p.Position)), p.Age(now) < 0.6f, p.Age(now));
            }
            MarkedThings.Show(s_ThingMarks);
            if (cam != null)
                foreach (var p in gm.Pings.Active)
                {
                    if (p.Kind is not (PingKind.Here or PingKind.Help)) continue;
                    var color = PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.Owner));
                    color.a = Mathf.Clamp01(p.Until - now);
                    // a call for help pulses its ring the whole time it lasts (a ping only as it appears)
                    float age = p.Kind == PingKind.Help ? Mathf.Repeat(p.Age(now), 1.2f) : p.Age(now);
                    Callout(cam, size, p.Position, color, Loc.F("hud.metres", Vector3.Distance(me.transform.position, p.Position)), true, age);
                }
            m_Callouts.End();
        }

        static readonly List<Vector3> s_ThingMarks = new();

        void Callout(Camera cam, Vector2 size, Vector3 world, Color color, string label, bool ring, float age)
        {
            var vp = cam.WorldToViewportPoint(world);
            var gui = UiMath.EdgeMarker(vp, size.x, size.y, 40f, out bool clamped);
            var m = m_Callouts.Next();
            m.Rect.anchoredPosition = new Vector2(gui.x, size.y - gui.y);
            m.Diamond.color = color;
            // A ring that shrinks onto the spot when the ping appears: the eye finds it.
            bool showRing = ring && age < 0.6f;
            Ui.Show(m.Ring, showRing);
            if (showRing)
            {
                m.Ring.rectTransform.localScale = Vector3.one * Mathf.Lerp(3f, 1f, age / 0.6f);
                m.Ring.color = new Color(color.r, color.g, color.b, color.a * (1f - age / 0.6f));
            }
            Ui.Set(m.Label, label, new Color(color.r, color.g, color.b, color.a * (clamped ? 0.8f : 1f)));
        }

        /// <summary>The hint of the hand key (R: whatever the hand holds is used by it): switch the flashlight, put the battery in a flashlight, set off the stunner…</summary>
        static string HandUse(PlayerController me, PlayerInventory inventory)
        {
            int hand = inventory.Backpack.HandIndex();
            if (hand < 0) return null;
            var e = inventory.Items[hand];
            if (e.Shape == ItemCatalog.Flashlight) return e.Color > 0 || me.FlashlightOn ? Loc.T(me.FlashlightOn ? "hint.flashlight.off" : "hint.flashlight.on") : null;
            if (e.Shape == ItemCatalog.Battery)
                for (int i = 0; i < inventory.Items.Count; i++) if (inventory.Backpack.CanRecharge(i)) return Loc.T("hint.battery.use");
            if (e.Shape == ItemCatalog.Medkit) return me.Hp < HealthState.MaxHp ? Loc.T("hint.medkit") : null;
            if (e.Shape == ItemCatalog.Bandage) return me.Hp < HealthState.MaxHp ? Loc.T("hint.bandage") : null;
            if (e.Shape == ItemCatalog.Coffee) return Loc.T("hint.coffee");
            if (e.Shape == ItemCatalog.Espresso) return Loc.T("hint.espresso");
            if (e.Shape is ItemCatalog.Tablet or ItemCatalog.ProTablet) return Loc.T("hint.tablet");
            if (e.Shape == ItemCatalog.Hammer) return me.TiredArms ? null : Loc.T("hint.hammer");
            if (e.Shape == ItemCatalog.RoboSensor) return Loc.T("hint.robosensor");
            if (e.Shape == ItemCatalog.Stun) return Loc.T("hint.stun");
            return null;
        }

        PromptContext BuildContext(GameManager gm, PlayerController me)
        {
            var hover = InventoryUI.Instance != null ? InventoryUI.Instance.Hover : null;
            var inventory = me.Inventory;
            var terminal = me.UsingTerminal;
            var view = me.TerminalView;
            return new PromptContext
            {
                Downed = me.Downed,
                Netted = me.Netted && !me.Downed,
                StruggleProgress = me.StruggleShare,
                Hp = me.Hp,
                CanGetUp = me.CanGetUp,
                Watching = me.Watching != null,
                MenuOpen = GameMenu.IsOpen,
                CursorMode = me.CursorMode,
                CanRevive = me.ReviveTarget != null,
                ReviveProgress = me.ReviveShare,
                CanHack = me.HackTarget != null,
                SearchOnly = me.HackTarget is RobotController && !me.CanHackByHand && me.HackTarget.Cargo >= 0,
                TakeCargo = me.TakesCargo,
                Unscrew = me.Unscrewing,
                NeedsKeyboard = me.HackNeedsKeyboard,
                HackProgress = me.HackShare,
                Playing = gm.Phase == RunPhase.Playing,
                NearExit = Hatch.IndexNear(me.transform.position) == 1,
                NearTrade = gm.CanTradeAt(me.transform.position),
                AtCar = gm.Phase is RunPhase.Sewer or RunPhase.Playing && gm.Sewer.AtCar(me.transform.position),
                InHatch = me.InHatch,
                LockedDoor = me.DoorTarget != null,
                LockedByUnit = me.DoorTarget != null && me.DoorTarget.Lock == LockKind.Electronic,
                DoorProgress = me.DoorShare,
                SafeNear = me.SafeTarget != null && me.Cracking == null,
                Storage = me.StorageTarget != null
                    ? Loc.T((me.StorageTarget.IsDrawer(me.StoragePart) ? "hint.drawer." : "hint.locker.") + (me.StorageTarget.IsOpen(me.StoragePart) ? "close" : "open"))
                    : null,
                Cracking = me.Cracking != null || me.AtConsole != null,
                NearTerminal = me.TerminalTarget != null && terminal == null,
                TerminalUsable = me.TerminalTarget != null && !me.TerminalTarget.Spent,
                AtTerminal = terminal != null,
                SittingKind = terminal != null ? terminal.Kind : default,
                SittingCanHack = terminal != null && terminal.Charges > 0 && view != null && !view.IsHacked,
                CarriedItems = inventory.Items.Count,
                HasUse = me.UsePrompt != null,
                UseKind = me.UseTarget != null ? me.UseTarget.Kind : default,
                UseText = me.UsePrompt,
                UseAvailable = me.UseAvailable,
                UseProgress = me.UseProgress,
                Driving = me.SeatIndex == 0,
                Passenger = me.SeatIndex > 0,
                BedSeat = me.SeatIndex >= 2,
                HandUse = HandUse(me, inventory),
                HoverItem = hover != null,
                BigMap = MapOpen(gm, me),
            };
        }

        static bool Visible(Vector3 origin, Detector d, Vector3 to, float slack) =>
            !Physics.Raycast(origin, to.normalized, out var hit, to.magnitude - slack, Perception.SightMask, QueryTriggerInteraction.Ignore)
            || hit.collider.GetComponentInParent<Detector>() == d;

        // ------------------------------------------------------------------ sections

        void ShowOverlays(GameManager gm, PlayerController me, float now)
        {
            bool down = me.Downed;
            // Last hit point left: a light red edge, slow pulse.
            Ui.Show(LowHpVignette, me.Hp == 1 && !down);
            if (me.Hp == 1 && !down) LowHpVignette.color = new Color(0.8f, 0f, 0f, 0.32f + 0.1f * Mathf.Sin(now * 2.5f));
            // A fresh hit: short flash + an arc towards the attacker.
            Ui.Show(HitFlash, m_Hit.Flash > 0.6f);
            if (m_Hit.Flash > 0.6f) HitFlash.color = new Color(1f, 0f, 0f, 0.5f * (m_Hit.Flash - 0.6f));
            float arcAlpha = m_Hit.ArcAlpha(now);
            Ui.Show(HitArc, arcAlpha > 0f && me.Camera != null);
            if (arcAlpha > 0f && me.Camera != null)
            {
                var cam = me.Camera.transform;
                HitArc.Set(UiMath.ScreenAngle(cam.position, cam.forward, cam.position + m_Hit.Direction), 120f, UiPalette.Danger.A(arcAlpha));
            }

            // The coffee: running, streaks rush past the edges of the view (the motor widens the view too)
            if (SpeedLines != null)
            {
                float rush = me.Downed || me.SeatIndex >= 0 || me.Watching != null ? 0f : me.Rush;
                m_Rush = Mathf.MoveTowards(m_Rush, rush, Time.deltaTime * 3f);
                Ui.Show(SpeedLines, m_Rush > 0.01f);
                if (m_Rush > 0.01f)
                {
                    // a flicker and a slight pulse of the streaks: they rush, not stand
                    float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(now * 9f, 0.3f);
                    SpeedLines.color = new Color(1f, 0.95f, 0.85f, 0.55f * m_Rush * flicker);
                    SpeedLines.rectTransform.localScale = Vector3.one * (1.02f + 0.03f * Mathf.Sin(now * 23f));
                }
            }

            // Laughing gas outside: the green edge says what it is; only the seconds left are written.
            var gas = me.Gas;
            bool gassed = gas.Time > 0f && !me.Downed && me.Watching == null;
            Ui.Show(GasVignette, gassed);
            Ui.Show(GasTint, gassed);
            Ui.Show(GasText, gassed);
            Ui.Show(LaughText, gassed && gas.Laughing);
            if (gassed)
            {
                float g = gas.Share;
                GasVignette.color = new Color(0.4f, 0.95f, 0.3f, Mathf.Clamp01(g * 1.4f));
                GasTint.color = new Color(0.5f, 0.9f, 0.3f, g * 0.35f);
                string seconds = Mathf.CeilToInt(gas.SecondsLeft).ToString();
                if (GasText.text != seconds) GasText.text = seconds;
                if (gas.Laughing)
                {
                    if (LaughText.text != Loc.T("hud.laugh")) LaughText.text = Loc.T("hud.laugh");
                    LaughText.rectTransform.anchoredPosition = new Vector2(0f, -216f) + new Vector2(Mathf.Sin(now * 37f), -Mathf.Cos(now * 29f)) * 6f * g;
                }
            }

            Ui.Show(DownedTint, down);
            // Lying with health left needs no words (the hint names the key to get up); out cold — whose eyes these are.
            string downed = !down || gm.Phase != RunPhase.Playing || me.Hp > 0 ? null
                : me.Watching != null ? me.Watching.Nick : Loc.T(DownedRules.Key(me.Captive, PlayerController.All.Count <= 1));
            Ui.Show(DownedText, downed != null);
            if (downed != null && DownedText.text != downed) DownedText.text = downed;

            // Alarm: thin pulsing frame + a small label with the time left: clear, but does not cover the view.
            bool alarm = gm.AlarmActive;
            Ui.Show(AlarmFrame, alarm);
            if (!alarm) return;
            float left = (float)(gm.AlarmUntil - Session.ServerTime);
            var red = UiPalette.Danger.A(0.35f + 0.25f * Mathf.Sin(now * 7f));
            foreach (var e in AlarmEdges) e.color = red;
            AlarmLabel.text = Loc.F("hud.alarm", Mathf.Max(0, Mathf.CeilToInt(left)));
        }

        const float DetectionArcMin = 0.12f, DetectionArcRange = 15f;

        /// <summary>
        /// Arcs around the crosshair towards a robot or sensor near you that is noticing you (yellow while its meter fills, red
        /// once it has seen you): only those on your floor and close enough to matter — a seismic sensor two floors down
        /// feeling a step is no news, and an arc nobody can find reads as a bug.
        /// </summary>
        void ShowDetection(PlayerController me, float now)
        {
            m_Arcs.Begin();
            if (me.Camera != null && !me.Downed)
            {
                var cam = me.Camera.transform;
                var at = me.transform.position;
                foreach (var d in Detector.All)
                {
                    float a = d.AwarenessOf(me.ClientId);
                    if (a < DetectionArcMin) continue;
                    var to = d.Position - at;
                    if (Mathf.Abs(to.y) > 2.5f || new Vector2(to.x, to.z).magnitude > DetectionArcRange) continue;
                    bool detected = a >= 0.99f;
                    var color = detected
                        ? UiPalette.Danger.A(0.75f + 0.25f * Mathf.Sin(now * 12f))
                        : Color.Lerp(UiPalette.MarkYellow.A(0.35f), UiPalette.MarkOrange.A(0.95f), a);
                    m_Arcs.Next().Set(UiMath.ScreenAngle(cam.position, cam.forward, d.Position), 70f + (1f - a) * 25f, color);
                }
            }
            m_Arcs.End();
        }

        /// <summary>
        /// Over robots and devices you can see (within 25 m): a suspicion bar that fills while it notices you
        /// (red and blinking during the «Обнаружен нарушитель» moment) and a "?" / "!" for its state.
        /// </summary>
        void ShowRobotIcons(PlayerController me)
        {
            m_Icons.Begin();
            var cam = me.Camera;
            if (cam != null)
            {
                var camPos = cam.transform.position;
                var size = Size;
                float now = Time.time;
                foreach (var d in Detector.All)
                {
                    float mine = d.IsHacked ? 0f : d.AwarenessOf(me.ClientId);
                    bool bar = UiMath.ShowSuspicionBar(mine, d.IsChasing);
                    int icon = d.IsHacked ? 0 : UiMath.StateIcon(d.Awareness, d.IsInvestigating, d.IsChasing);
                    if (icon == 0 && !bar) continue;
                    var top = d.Position + Vector3.up * 0.6f;
                    var to = top - camPos;
                    float dist = to.magnitude;
                    if (dist > IconRange) continue;
                    var vp = cam.WorldToViewportPoint(top);
                    if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue;
                    if (!Visible(camPos, d, to, 0.8f)) continue;
                    var (text, color) = icon switch
                    {
                        0 => (null, Color.clear),
                        1 => ("?", UiPalette.Caution),
                        2 => ("?", UiPalette.MarkOrange),
                        _ => ("!", UiPalette.Danger),
                    };
                    bool detected = mine >= 0.99f;
                    m_Icons.Next().Show(Ui.FromViewport(vp, size), Mathf.Lerp(1.15f, 0.7f, dist / IconRange), bar, mine,
                        UiMath.SuspicionColor(mine, detected, now), text, color);
                }
            }
            m_Icons.End();
        }

        /// <summary>The reticle: a dot, or the glyph of what E would do (dimmed when it can't now), a ring while holding.</summary>
        void ShowReticle()
        {
            var r = CurrentReticle;
            Ui.Show(ReticleGlyph, r.Visible);
            Ui.Show(ReticleRing, r.Visible && r.Progress > 0f);
            if (!r.Visible) return;
            bool dot = r.Icon == ReticleIcon.Dot;
            int i = (int)r.Icon;
            var sprite = i < ReticleSprites.Length ? ReticleSprites[i] : null;
            if (ReticleGlyph.sprite != sprite) ReticleGlyph.sprite = sprite;
            float size = dot ? 5f : 30f;
            if (!Mathf.Approximately(ReticleGlyph.rectTransform.sizeDelta.x, size)) ReticleGlyph.rectTransform.sizeDelta = new Vector2(size, size);
            var color = dot ? UiPalette.OnWorld.A(0.85f) : r.Available ? UiPalette.OnWorld : UiPalette.OnWorld.A(0.4f);
            if (ReticleGlyph.color != color) ReticleGlyph.color = color;
            if (r.Progress > 0f) ReticleRing.fillAmount = Mathf.Clamp01(r.Progress);
        }

        void ShowHints()
        {
            m_HintRows.Begin();
            foreach (var h in m_Hints) m_HintRows.Next().Set(h, HintAlpha);
            m_HintRows.End();
        }

        void ShowStamina(PlayerController me)
        {
            var stamina = me.Motor.Stamina;
            bool visible = stamina.Value < 0.999f && !me.Downed;
            Ui.Show(Stamina, visible);
            if (visible) Stamina.Set(stamina.Value, stamina.Exhausted ? UiPalette.Danger.A(0.9f) : UiPalette.OnWorld.A(0.8f));
        }

        float m_NextLight, m_Visibility;

        /// <summary>How lit you are (= how well eyes see you): an eye that opens as the light on you grows.</summary>
        void ShowVisibility(PlayerController me, float now)
        {
            bool visible = !me.Downed;
            Ui.Show(Eye, visible);
            if (!visible) return;
            if (now >= m_NextLight)
            {
                m_NextLight = now + 0.1f;
                var s = Tuning.Perception.Illumination;
                float target = SensorMath.Visibility(SensorMath.LightFactor(Perception.IlluminationOf(me), s), s);
                m_Visibility = Mathf.Lerp(m_Visibility, target, 0.6f);
            }
            int frame = Mathf.Clamp(Mathf.RoundToInt(m_Visibility * (EyeSprites.Length - 1)), 0, EyeSprites.Length - 1);
            if (Eye.sprite != EyeSprites[frame]) Eye.sprite = EyeSprites[frame];
            // a pale eye in the dark, a highlighter-yellow one in full light (the picture itself opens too)
            var color = Color.Lerp(UiPalette.PaperShade, UiPalette.MarkYellow, m_Visibility);
            if (Eye.color != color) Eye.color = color;
        }

        /// <summary>How loud you are right now: a speaker with 0–3 waves, dim when silent.</summary>
        void ShowNoise(PlayerController me, float now)
        {
            bool visible = !me.Downed;
            Ui.Show(Speaker, visible);
            if (!visible) return;
            float age = now - me.LastNoiseTime;
            bool fresh = age <= 0.9f;
            int level = fresh ? UiMath.NoiseBars(me.LastNoiseRadius) : 0;
            if (Speaker.sprite != SpeakerSprites[level]) Speaker.sprite = SpeakerSprites[level];
            var color = NoiseColors[level];
            if (level > 0) color = Color.Lerp(UiPalette.PaperShade, color, Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(1f - age / 0.9f))); // fading on paper: towards the pale fill, not see-through
            if (Speaker.color != color) Speaker.color = color;
        }

        void ShowQuota(GameManager gm, float now)
        {
            int collected = gm.Collected, quota = gm.FuelNeeded; // (the way the car stands in, else the cheapest)
            bool met = collected >= quota;
            if (gm.Level.Index < 0)
            {
                // the start of the run: the car comes with a full tank and the first drive costs nothing — no quota yet
                string where = Loc.T(gm.InCamp ? "hud.camp" : "hud.sewer");
                if (HouseLabel.text != where) HouseLabel.text = where;
                m_TitleKey = int.MinValue; // (the house title is written again when it comes back)
                Ui.Show(QuotaLabel, false);
                QuotaBar.Set(1f, UiPalette.MarkGreen);
                m_FuelTicks.Clear();
                ShowFuelTicks();
                Ui.Show(GainLabel, false);
                ShowObjective(gm);
                return;
            }
            Ui.Show(QuotaLabel, true);
            var layout = ActiveLevel.Layout;
            // (the title and the count made anew only when they change: a made-up company's name — a generator, three
            // lists split, two formats — and the count's string were built every frame)
            bool sewer = InTheSewer(gm) || layout == null;
            int titleKey = System.HashCode.Combine(sewer, sewer ? 0 : gm.Level.Seed, sewer ? 0 : (int)layout.Kind, Loc.Version);
            if (titleKey != m_TitleKey)
            {
                m_TitleKey = titleKey;
                string house = sewer ? Loc.T("hud.sewer") : HouseKinds.Title(gm.Level.Seed, layout.Kind);
                if (HouseLabel.text != house) HouseLabel.text = house;
            }
            int countKey = System.HashCode.Combine(collected, quota);
            if (countKey != m_CountKey) { m_CountKey = countKey; m_CountText = $"{collected} / {quota}"; }
            Ui.Set(QuotaLabel, m_CountText, met ? UiPalette.Good : UiPalette.Ink);
            // (the ways' prices change only with the house, the lane and the engine: not worked out every frame)
            int costKey = System.HashCode.Combine(gm.Level.Index, gm.Level.Lane, gm.Level.RunSeed, quota, gm.Quota, gm.Upgrades.Level(Vehicles.CarUpgrade.Engine));
            if (costKey != m_CostKey) { m_CostKey = costKey; gm.RouteCosts(m_Costs); }
            float fill = FuelBarRules.Marks(collected, m_Costs, quota, m_FuelTicks);
            QuotaBar.Set(fill, met ? UiPalette.MarkGreen : UiPalette.MarkOrange);
            ShowFuelTicks();
            bool gain = m_Gain.Visible(now);
            Ui.Show(GainLabel, gain);
            if (gain)
            {
                float age = now - m_Gain.Time;
                GainRect.anchoredPosition = new Vector2(GainX, GainY + age * 8f);
                Ui.Set(GainLabel, $"+{m_Gain.Amount}", UiPalette.Exit.A(Mathf.Clamp01(2f - age)));
            }
            ShowObjective(gm);
        }

        readonly List<int> m_Costs = new();
        int m_TitleKey = int.MinValue, m_CountKey = int.MinValue;
        string m_CountText = "";
        int m_CostKey;
        readonly List<(float at, bool reached, bool target)> m_FuelTicks = new();
        UiPool<Image> m_TickPool;

        /// <summary>The fuel bar's ticks (<see cref="FuelBarRules"/>): ink where the fuel is short, faint once reached, the way
        /// the team is after a little taller.</summary>
        void ShowFuelTicks()
        {
            if (FuelTick == null) return;
            m_TickPool ??= new UiPool<Image>(FuelTick, FuelTick.transform.parent);
            m_TickPool.Begin();
            foreach (var (at, reached, target) in m_FuelTicks)
            {
                if (at >= 0.999f && !target) continue; // (the bar's end is its own mark)
                var tick = m_TickPool.Next();
                var rt = tick.rectTransform;
                rt.anchorMin = new Vector2(at, target ? -0.25f : 0f);
                rt.anchorMax = new Vector2(at, target ? 1.25f : 1f);
                var color = reached ? UiPalette.InkFaint : UiPalette.Ink;
                if (tick.color != color) tick.color = color;
            }
            m_TickPool.End();
        }

        /// <summary>
        /// The task list on a sticky note under the house's card: in a house find the exit, then the main job; in the sewer
        /// open the way, fuel the car, choose a tunnel. Done tasks stay, ticked and faded (<see cref="ObjectiveRules.Tasks"/>).
        /// </summary>
        void ShowObjective(GameManager gm)
        {
            ShowErrand(gm);
            if (ObjectiveNote == null) return;
            var l = ActiveLevel.Layout;
            bool sewer = InTheSewer(gm);
            if (!sewer && (gm.Phase != RunPhase.Playing || l == null)) { Ui.Show(ObjectiveNote, false); return; }
            bool exitSeen = !sewer && gm.Exploration != null && MapSketch.AnyRevealed(gm.Exploration, 0,
                new Rect(l.ExitHatchPosition.x - 0.8f, l.ExitHatchPosition.z - 0.8f, 1.6f, 1.6f));
            var tasks = ObjectiveRules.Tasks(sewer, exitSeen, sewer ? default : gm.ObjectiveStage, gm.GateOpen, gm.QuotaMet, sewer && gm.Level.Index < 0);
            Ui.Show(ObjectiveNote, tasks.Count > 0);
            m_TaskRows.Begin();
            foreach (var (line, done) in tasks)
            {
                var row = m_TaskRows.Next();
                Ui.Show(row.Tick, done);
                Ui.Set(row.Label, line, done ? UiPalette.InkFaint : UiPalette.Pen);
            }
            m_TaskRows.End();
        }

        /// <summary>
        /// The camp chief's errand on its note under the tasks, wherever the team is, until it is done; given or done, the
        /// cards come out by themselves for a moment (done: the line ticked, then gone).
        /// </summary>
        void ShowErrand(GameManager gm)
        {
            if (ErrandNote == null || ErrandRow == null) return;
            if (gm.Errand != m_ErrandShown)
            {
                if (gm.Errand >= 0) (m_ErrandDone, m_ErrandShown, m_ErrandShownTarget) = (-1, gm.Errand, gm.ErrandTarget);
                else (m_ErrandDone, m_ErrandShown) = (m_ErrandShown, -1); // (its target stays for the ticked line)
                m_NewsUntil = Time.unscaledTime + TabPanelRules.NewsSeconds;
            }
            bool flash = gm.Errand < 0 && m_ErrandDone >= 0 && Time.unscaledTime < m_NewsUntil;
            int building = gm.Errand >= 0 ? gm.Errand : flash ? m_ErrandDone : -1;
            string line = building < 0 ? null
                : ObjectiveRules.Errand(building, gm.Camp.Count((CampBuilding)building), gm.Errand >= 0 ? gm.ErrandTarget : m_ErrandShownTarget);
            Ui.Show(ErrandNote, line != null);
            if (line == null) return;
            Ui.Show(ErrandRow.Tick, flash);
            Ui.Set(ErrandRow.Label, line, flash ? UiPalette.InkFaint : UiPalette.Pen);
        }

        /// <summary>
        /// The local player is in the sewer: between houses, or under the house past the basement's gate (the basement the
        /// team arrives in still counts as the house: its tasks, its name).
        /// </summary>
        static bool InTheSewer(GameManager gm)
        {
            if (gm.Phase == RunPhase.Sewer) return true;
            var me = PlayerController.Local;
            var l = ActiveLevel.Layout;
            if (me == null || l == null || SewerLocation.Active == null) return false;
            var at = me.transform.position;
            return at.y < LevelLayout.Underground && !Basement.Contains(l.Cellar, at + Vector3.up * 0.5f);
        }

        /// <summary>Once the fuel is enough: a small diamond over the exit hatch (clamped to the screen edge) with the distance.</summary>
        void ShowHatchMarker(GameManager gm, PlayerController me)
        {
            var layout = ActiveLevel.Layout;
            bool visible = layout != null && me.Camera != null && gm.Phase == RunPhase.Playing &&
                           gm.QuotaMet && !Hatch.IsNear(me.transform.position) && !me.InHatch;
            Ui.Show(HatchMarker, visible);
            if (!visible) return;
            var size = Size;
            var exit = layout.ExitHatchPosition;
            var vp = me.Camera.WorldToViewportPoint(exit + Vector3.up * 0.4f);
            var gui = UiMath.EdgeMarker(vp, size.x, size.y, 48f, out bool clamped);
            HatchMarker.anchoredPosition = new Vector2(gui.x, size.y - gui.y);
            var c = UiPalette.Exit.A(clamped ? 0.95f : 0.85f);
            HatchDiamond.color = c;
            Ui.Set(HatchLabel, Loc.F("hud.metres", Vector3.Distance(me.transform.position, exit)), c);
        }

        readonly List<int> m_HackedKinds = new();

        /// <summary>The team's hack slots: free ones (blue bolts) on the left, then what is switched off, oldest first, grey (HackSlotRules).</summary>
        void ShowHackSlots(GameManager gm, PlayerController me)
        {
            if (HackSlots == null) return;
            bool house = HackSlotRules.Shown(gm != null && gm.Phase == RunPhase.Playing, me != null && me.HoldsKeyboard); // only with the keyboard in the hand
            int max = house ? gm.MaxHacked : 0;
            m_HackedKinds.Clear();
            if (house)
                for (int i = 0; i < 8; i++)
                {
                    int k = gm.Hacks.HackedKind(i);
                    if (k < 0) break;
                    m_HackedKinds.Add(k);
                }
            var layout = HackSlotRules.Layout(Mathf.Min(max, HackSlots.Length), m_HackedKinds);
            if (HackPanel != null)
            {
                // no slots to show: no card at all (it used to hang there empty)
                bool any = layout.Length > 0;
                if (HackPanel.gameObject.activeSelf != any) HackPanel.gameObject.SetActive(any);
                float width = HackPad * 2f + layout.Length * HackStep;
                if (any && !Mathf.Approximately(HackPanel.sizeDelta.x, width)) HackPanel.sizeDelta = new Vector2(width, HackPanel.sizeDelta.y);
            }
            for (int i = 0; i < HackSlots.Length; i++)
            {
                bool shown = i < layout.Length;
                Ui.Show(HackSlots[i], shown);
                if (!shown) continue;
                int kind = layout[i];
                var sprite = kind < 0 || HackKindIcons == null || kind >= HackKindIcons.Length || HackKindIcons[kind] == null ? HackFree : HackKindIcons[kind];
                if (sprite != null && HackSlots[i].sprite != sprite) HackSlots[i].sprite = sprite;
                var color = kind < 0 ? UiPalette.MarkBlue : UiPalette.PaperShade;
                if (HackSlots[i].color != color) HackSlots[i].color = color;
            }
        }

        /// <summary>Hearts: two as a rule, the third (gold) only while the med table's extra point is there.</summary>
        void ShowHealth(PlayerController me)
        {
            for (int i = 0; i < Hearts.Length; i++)
            {
                bool shown = i < Mathf.Max(HealthState.MaxHp, me.Hp);
                Ui.Show(Hearts[i], shown);
                if (!shown) continue;
                bool full = i < me.Hp;
                var sprite = full ? HeartFull : HeartEmpty;
                if (Hearts[i].sprite != sprite) Hearts[i].sprite = sprite;
                var color = !full ? UiPalette.PaperShade : i >= HealthState.MaxHp ? UiPalette.MarkOrange : UiPalette.Danger;
                if (Hearts[i].color != color) Hearts[i].color = color;
            }
        }

        /// <summary>
        /// Teammates: the roster card top right (the name in their ink, then hearts, or a word: down / in the hatch); names
        /// over heads only when close and visible; a downed teammate gets a red marker through walls so the team can come and help.
        /// </summary>
        void ShowTeam(PlayerController me, float now)
        {
            m_TeamRows.Begin();
            m_Markers.Begin();
            var cam = me.Camera;
            var size = Size;
            foreach (var p in PlayerController.All)
            {
                if (p == me) continue;
                bool down = p.Downed;
                var row = m_TeamRows.Next();
                Ui.Set(row.Name, p.Nick, UiPalette.InkOf(PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.ClientId))));
                string state = down ? Loc.T("hud.team.down") : p.InHatch ? Loc.T("hud.team.hatch") : "";
                Ui.Show(row.State, state.Length > 0);
                if (state.Length > 0) Ui.Set(row.State, state, down ? UiPalette.Stamp : UiPalette.Good);
                for (int i = 0; i < row.Hearts.Length; i++)
                {
                    bool shown = state.Length == 0 && i < Mathf.Max(HealthState.MaxHp, p.Hp);
                    Ui.Show(row.Hearts[i], shown);
                    if (!shown) continue;
                    bool full = i < p.Hp;
                    if (row.Hearts[i].sprite != (full ? HeartFull : HeartEmpty)) row.Hearts[i].sprite = full ? HeartFull : HeartEmpty;
                    row.Hearts[i].color = !full ? UiPalette.PaperShade : i >= HealthState.MaxHp ? UiPalette.MarkOrange : UiPalette.Danger;
                }
                if (cam == null) continue;

                var head = p.transform.position + Vector3.up * (down ? 0.6f : p.Height + 0.25f);
                var vp = cam.WorldToViewportPoint(head);
                float dist = Vector3.Distance(cam.transform.position, head);
                if (down)
                {
                    var gui = UiMath.EdgeMarker(vp, size.x, size.y, 48f, out _);
                    var m = m_Markers.Next();
                    m.Rect.anchoredPosition = new Vector2(gui.x, size.y - gui.y);
                    Ui.Show(m.Cross, true);
                    var red = UiPalette.Danger.A(0.7f + 0.3f * Mathf.Sin(now * 6f));
                    foreach (var bar in m.CrossBars) bar.color = red;
                    m.Label.rectTransform.anchoredPosition = new Vector2(0f, -21f);
                    Ui.Set(m.Label, $"{p.Nick} · {Loc.F("hud.metres", dist)}", UiPalette.Danger);
                }
                else if (vp.z > 0f && dist < 14f && !Physics.Linecast(cam.transform.position, head, Perception.SightMask, QueryTriggerInteraction.Ignore))
                {
                    var m = m_Markers.Next();
                    m.Rect.anchoredPosition = Ui.FromViewport(vp, size);
                    Ui.Show(m.Cross, false);
                    m.Label.rectTransform.anchoredPosition = new Vector2(0f, 9f);
                    Ui.Set(m.Label, p.Nick, UiPalette.OnWorld.A(Mathf.Clamp01((14f - dist) / 4f) * 0.9f));
                }
            }
            Ui.Show(TeamList, m_TeamRows.Used > 0); // alone: no empty card
            m_TeamRows.End();
            m_Markers.End();
        }

        /// <summary>The banner's gap under the screen's top edge, canvas units (it is anchored to the top, not to the middle: lower, it sat in the view).</summary>
        public const float BannerTop = 26f;

        void ShowBannerLine(float now)
        {
            float a = m_Banners.Alpha(now);
            Ui.Show(Banner, a > 0f);
            if (a <= 0f) return;
            Banner.alpha = a;
            BannerRect.anchoredPosition = new Vector2(0f, -BannerTop + (1f - a) * 10f);
            if (BannerLabel.text != m_Banners.Current) BannerLabel.text = m_Banners.Current;
        }
    }
}
