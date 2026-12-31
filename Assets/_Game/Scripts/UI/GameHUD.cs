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
    /// light, noise and hack charges are gauges bottom left with the row of conditions over them (traumas, the nurse's
    /// after-effects…); overlays only while something is happening (damage, gas, alarm).
    /// Every element is pre-built in the prefab; this component only shows, hides, moves and recolours them.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        static readonly Unity.Profiling.ProfilerMarker s_HudContextHints = new("HUD.ContextHints");
        static readonly Unity.Profiling.ProfilerMarker s_HudOverlays = new("HUD.Overlays");
        static readonly Unity.Profiling.ProfilerMarker s_HudDetectionIcons = new("HUD.DetectionIcons");
        static readonly Unity.Profiling.ProfilerMarker s_HudReticleBars = new("HUD.ReticleBars");
        static readonly Unity.Profiling.ProfilerMarker s_HudQuotaStatusSlots = new("HUD.QuotaStatusSlots");
        static readonly Unity.Profiling.ProfilerMarker s_HudClockTeamMaps = new("HUD.ClockTeamMaps");
        // what it takes from the run (null with no game)
        static IRunCommands Commands => Run.Commands;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        public static GameHUD Instance { get; private set; }

        public const float IconRange = 25f;
        /// <summary>Where the "+N" of fuel starts, next to the fuel bar.</summary>
        public const float GainX = 310f, GainY = -47f;
        /// <summary>How opaque the hint stack is: there, but not calling for attention (its slips are paper: much less and they wash out).</summary>
        public const float HintAlpha = 0.88f;

        [Header("Root")]
        [SerializeField] internal RectTransform Canvas;
        [SerializeField] internal GameObject Content;
        [Tooltip("Fades the whole HUD out while the drive scene plays (the drive speaks for itself).")]
        [SerializeField] internal CanvasGroup ContentGroup;

        [Header("Overlays")]
        [SerializeField] internal Image HitFlash;
        [SerializeField] internal Image GasVignette;
        [Tooltip("The veil at the view's edges while deaf, drugged or limping (UiMath.AilmentVeil).")]
        [SerializeField] internal Image AilmentVignette;
        [Tooltip("The coffee's speed lines round the edges (Tools/Art/generate_speed_lines.py): shown while running caffeinated.")]
        [SerializeField] internal Image SpeedLines;
        [SerializeField] internal Image GasTint;
        [SerializeField] internal Text LaughText;
        [Tooltip("Seconds of laughing gas left before passing out.")]
        [SerializeField] internal Text GasText;
        [SerializeField] internal Image DownedTint;
        [Tooltip("Knocked out: whose eyes you look through (or that you are out).")]
        [SerializeField] internal Text DownedText;
        [Tooltip("Hiding in the hatch: the view goes dark.")]
        [SerializeField] internal Image HatchTint;
        [Tooltip("In the exit hatch: who is still missing, or the countdown.")]
        [SerializeField] internal Text HatchText;
        [Tooltip("In the sewer, once the car is in a tunnel: the countdown to the next house.")]
        [SerializeField] internal Text RouteCountdown;
        [Tooltip("Black over everything between the drive scene and the next house.")]
        [SerializeField] internal Image LoadingFade;
        [Tooltip("Over the black while the team is taken to another place (the cheat panel's houses)")]
        [SerializeField] internal LoadingScreen LoadingScreen;
        [SerializeField] internal GameObject AlarmFrame;
        [SerializeField] internal Image[] AlarmEdges;
        [SerializeField] internal Text AlarmLabel;

        [Header("Reticle")]
        [SerializeField] internal RectTransform ArcLayer;
        [SerializeField] internal ArcView ArcPrefab;
        [SerializeField] internal ArcView HitArc;
        [SerializeField] internal Image ReticleGlyph;
        [Tooltip("The hold progress around the reticle (a radial fill).")]
        [SerializeField] internal Image ReticleRing;
        [Tooltip("One sprite per ReticleIcon, in its order (Dot first).")]
        [SerializeField] internal Sprite[] ReticleSprites;
        public BarView Stamina;

        [Header("Hints (bottom right)")]
        [SerializeField] internal RectTransform HintStack;
        [SerializeField] internal HintView HintPrefab;

        [Header("World markers")]
        [SerializeField] internal RectTransform IconLayer;
        [Tooltip("Suspicion bar + \"?\" / \"!\" over robots and devices.")]
        [SerializeField] internal SuspicionMarkerView SuspicionPrefab;
        [SerializeField] internal RectTransform MarkerLayer;
        [SerializeField] internal TeamMarkerView TeamMarkerPrefab;
        [SerializeField] internal RectTransform HatchMarker;
        [SerializeField] internal Image HatchDiamond;
        [SerializeField] internal Text HatchLabel;

        [Header("Status (bottom left)")]
        [Tooltip("How lit you are = how well eyes see you: a closed eye in the dark, wide open in full light.")]
        [SerializeField] internal Image Eye;
        [SerializeField] internal Sprite[] EyeSprites;
        [Tooltip("How loud you are: a speaker with 0–3 waves.")]
        [SerializeField] internal Image Speaker;
        [SerializeField] internal Sprite[] SpeakerSprites;
        [Tooltip("The eye's gauge: segments lit by how lit you are.")]
        [SerializeField] internal Image[] EyeCells;
        [Tooltip("The ear's gauge: segments lit by how loud you are.")]
        [SerializeField] internal Image[] NoiseCells;
        [Tooltip("The charges' gauge (the lightning): one segment per hack slot of the team, lit while free (shown in a house).")]
        [SerializeField] internal Image[] HackCells;
        [SerializeField] internal GameObject HackGauge;
        [Tooltip("The row of conditions over the gauges (StatusRules): icons in order, the unused ones hidden.")]
        [SerializeField] internal Image[] StatusIcons;
        [Tooltip("Each condition's icon, indexed by Condition.")]
        [SerializeField] internal Sprite[] StatusSprites;
        [Tooltip("The team's hack slots, bottom left: lit = a robot / device is switched off.")]
        [SerializeField] internal Image[] HackSlots;
        [Tooltip("The card the hack slots lie on, beside the status card: shown only while there are slots to show (the keyboard in the hand), as wide as they are.")]
        [SerializeField] internal RectTransform HackPanel;
        /// <summary>The hack card's layout: from one slot to the next, and its padding left and right.</summary>
        public const float HackStep = 28f, HackPad = 8f;
        [Header("The house's clock")]
        [Tooltip("Its plate: the steel reddens stage by stage of the house's awareness.")]
        [SerializeField] internal Image ClockPanel;
        [Tooltip("How long the team has been in this house.")]
        [SerializeField] internal Text HouseTime;
        [Tooltip("The light of the filament bulb on the clock's card, tinted the colour of the danger zone the player stands in (green, yellow, red); hidden outside the house, the bulb dark.")]
        [SerializeField] internal Image ZoneTab;
        [SerializeField] internal Text ClockTime, ClockNext;
        [Tooltip("The frame rate and the frame's time (Settings: show FPS), top middle")]
        [SerializeField] internal Text FpsLabel;
        [Tooltip("The awareness meter: segments lit as the house grows aware of the team.")]
        [SerializeField] internal Image[] AwarenessCells;
        [Tooltip("The awareness bar's marks where its stages begin (HouseClockRules.StageTicks), the unused ones hidden.")]
        [SerializeField] internal RectTransform[] ClockTicks;
        [Header("The team comes up into the house")]
        [SerializeField] internal CanvasGroup EntryBanner;
        [SerializeField] internal Text EntryTitle, EntrySub;
        [Header("The drive: the last house's titles")]
        [Tooltip("The last house's report on the drive, then the run's map: a world-space sheet outside the car, before its windscreen (prefab UI/DriveReport)")]
        [SerializeField] internal DriveReportView DriveReportPrefab;
        [Tooltip("The same report as a car's own screens show it (prefab UI/DriveScreen, one on each screen of the van)")]
        [SerializeField] internal DriveReportView DriveScreenPrefab;
        [Tooltip("A free hack slot: the bolt.")]
        [SerializeField] internal Sprite HackFree;
        [Tooltip("A taken hack slot: the picture of what is switched off (indexed by RobotKind).")]
        [SerializeField] internal Sprite[] HackKindIcons;

        [Header("Panels")]
        [Tooltip("The top-left column (the house's card, the clock, the tasks): slides in from the left while TAB is held (TabPanelRules).")]
        [SerializeField] internal RectTransform TopLeftColumn;
        [SerializeField] internal Text HouseLabel;
        [SerializeField] internal Text QuotaLabel;
        [SerializeField] internal BarView QuotaBar;
        [Tooltip("A tick on the fuel bar (a template, off): one at what each way on costs.")]
        [SerializeField] internal Image FuelTick;
        [SerializeField] internal RectTransform GainRect;
        [SerializeField] internal Text GainLabel;
        [Tooltip("The house's tasks on a sticky note under the house's card (hidden when there are none).")]
        [SerializeField] internal GameObject ObjectiveNote;
        [Tooltip("Where the task lines go (the note itself: it grows with them).")]
        [SerializeField] internal RectTransform TaskRows;
        [SerializeField] internal TaskRowView TaskRowPrefab;
        [Tooltip("The camp chief's errand on a note of its own under the tasks (hidden when there is none).")]
        [SerializeField] internal GameObject ErrandNote;
        [SerializeField] internal TaskRowView ErrandRow;
        [Tooltip("The roster card top right (hidden while playing alone).")]
        [SerializeField] internal RectTransform TeamList;
        [SerializeField] internal TeamRowView TeamRowPrefab;
        [SerializeField] internal CanvasGroup Banner;
        [SerializeField] internal RectTransform BannerRect;
        [SerializeField] internal Text BannerLabel;
        [SerializeField] internal GameObject RunOver;
        [SerializeField] internal Text RunOverTotal;
        [Tooltip("The button 'back to camp' on the run-over sheet (any player takes the team back to the camp for a new run; the cursor is free while the run is over).")]
        [SerializeField] internal Button RunOverToCamp;

        [Header("Map and callouts")]
        [Tooltip("The whole building's map on the screen, north-up, one floor at a time: sitting at a map terminal (the wheel, A/D or the mouse buttons flip the floors), and the test hook.")]
        [SerializeField] internal MapView BigMap;
        [Tooltip("The tablet's screen (world-space canvas, laid on the screen of the tablet in the hand): its minimap of what the team has seen.")]
        [SerializeField] internal RectTransform TabletScreen;
        [SerializeField] internal MapView TabletMap;
        /// <summary>The tablet screen canvas's width in its units (its height follows the screen's shape).</summary>
        public const float TabletScreenWidth = 380f;
        [Tooltip("Pings and marked robots on screen, through walls.")]
        [SerializeField] internal RectTransform CalloutLayer;
        [SerializeField] internal CalloutMarkerView CalloutPrefab;

        readonly HitFeedback m_Hit = new();

        HudPrompts m_PromptsPart;
        HudOverlays m_OverlaysPart;
        HudLoadingFade m_LoadingPart;
        HudDetection m_DetectionPart;
        HudStatus m_StatusPart;
        HudHouseCard m_HouseCardPart;
        HudClock m_ClockPart;
        HudMaps m_MapsPart;
        HudCallouts m_CalloutsPart;
        HudTeam m_TeamPart;
        HudDriveReport m_DriveReportPart;

        // the parts of the HUD, one area of the screen each (Scripts/UI/Hud); the prefab's references stay here
        internal HudPrompts Prompts => m_PromptsPart ??= new HudPrompts(this);
        internal HudOverlays Overlays => m_OverlaysPart ??= new HudOverlays(this);
        internal HudLoadingFade Loading => m_LoadingPart ??= new HudLoadingFade(this);
        internal HudDetection Detection => m_DetectionPart ??= new HudDetection(this);
        internal HudStatus Status => m_StatusPart ??= new HudStatus(this);
        internal HudHouseCard HouseCard => m_HouseCardPart ??= new HudHouseCard(this);
        internal HudClock Clock => m_ClockPart ??= new HudClock(this);
        internal HudMaps Maps => m_MapsPart ??= new HudMaps(this);
        internal HudCallouts Callouts => m_CalloutsPart ??= new HudCallouts(this);
        internal HudTeam Team => m_TeamPart ??= new HudTeam(this);
        internal HudDriveReport DriveReport => m_DriveReportPart ??= new HudDriveReport(this);

        /// <summary>The hint lines of this frame, joined (logs of the autopilot).</summary>
        public Prompt CurrentPrompt => Prompts.CurrentPrompt;
        public Reticle CurrentReticle => Prompts.CurrentReticle;
        public IReadOnlyList<Hint> CurrentHints => Prompts.Hints;
        public Vector3 LastHitDirection => m_Hit.Direction;
        public float LastHitTime => m_Hit.Time;

        internal HitFeedback Hit => m_Hit;
        internal Vector2 Size => Canvas.rect.size;

        /// <summary>The banner's gap under the screen's top edge, canvas units (it is anchored to the top, not to the middle: lower, it sat in the view).</summary>
        public const float BannerTop = 26f;

        void Awake()
        {
            Instance = this;
            Stealth.Player.PlayerController.LocalHit.Listen(FlashHit);
            GameManager.BannerShown.Listen(ShowBanner);
            if (RunOverToCamp != null) RunOverToCamp.onClick.AddListener(() => Commands?.RequestRestart());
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
            Stealth.Player.PlayerController.LocalHit.Unlisten(FlashHit);
            GameManager.BannerShown.Unlisten(ShowBanner);
            Stealth.Game.UploadPace.Set(false); // (never left fast after the HUD is gone)
            if (TabletScreen != null) Destroy(TabletScreen.gameObject); // (detached into the world)
        }

        public void FlashHit(Vector3 awayFromSource) => m_Hit.Hit(awayFromSource, Time.time);

        public void ShowBanner(string text) => Overlays.Banners.Push(text);

        /// <summary>Test hook: show the whole-house map as if sitting at a map terminal (on the player's floor).</summary>
        public void SetBigMap(bool open) => Maps.Forced = open;

        // ------------------------------------------------------------------ frame

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("GameHUD.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var gm = View;
            Clock.ShowFps();
            var me = LocalPlayer;
            bool active = InRun && me != null;
            if (InRun) Loading.ShowLoadingFade(gm, me); // black from the first frame of a session until the player stands in place
            else Loading.Reset();
            Ui.Show(Content, active);
            if (!active) return;

            float now = Time.time;
            m_Hit.Update(Time.deltaTime);
            Overlays.Banners.Update(now);
            HouseCard.ObserveFuel(View.Collected, now);
            bool driveScene = View.DriveUntil > 0; // the drive on to the next house speaks for itself
            bool hideHud = driveScene || me != null && me.Choosing; // (the start screen has its own)
            if (ContentGroup != null) ContentGroup.alpha = Mathf.MoveTowards(ContentGroup.alpha, hideHud ? 0f : 1f, Time.deltaTime * 2.5f);
            var hudContextHintsMark = s_HudContextHints.Auto();
            Prompts.Collect(gm, me, driveScene);
            hudContextHintsMark.Dispose();

            var hudOverlaysMark = s_HudOverlays.Auto();
            Overlays.ShowOverlays(gm, me, now);
            Overlays.ShowHatch(gm, me);
            Overlays.ShowRouteCountdown(gm);
            hudOverlaysMark.Dispose();
            var hudDetectionIconsMark = s_HudDetectionIcons.Auto();
            Detection.ShowDetection(me, now);
            Detection.ShowRobotIcons(me);
            hudDetectionIconsMark.Dispose();
            var hudReticleBarsMark = s_HudReticleBars.Auto();
            Prompts.ShowReticle();
            Prompts.ShowHints();
            Status.ShowStamina(me);
            Status.ShowNoise(me, now);
            Status.ShowVisibility(me, now);
            hudReticleBarsMark.Dispose();
            var hudQuotaStatusSlotsMark = s_HudQuotaStatusSlots.Auto();
            bool cards = HouseCard.ShowTopLeft(gm, me);
            if (cards) HouseCard.ShowQuota(gm, now);
            Callouts.ShowHatchMarker(gm, me);
            Status.ShowConditions(gm, me);
            Status.ShowHackSlots(gm, me);
            hudQuotaStatusSlotsMark.Dispose();
            var hudClockTeamMapsMark = s_HudClockTeamMaps.Auto();
            if (cards) Clock.ShowHouseClock(gm);
            Overlays.ShowEntryBanner(gm);
            DriveReport.ShowHouseStats(gm);
            Team.ShowTeam(me, now);
            Callouts.ShowCallouts(gm, me, now);
            Maps.ShowMaps(gm, me);
            Overlays.ShowBannerLine(now);
            hudClockTeamMapsMark.Dispose();
            Ui.Show(RunOver, View.Phase == RunPhase.Failed);
            if (View.Phase == RunPhase.Failed) RunOverTotal.text = m_RunTotalText.Format("hud.run_total", View.RunTotal);
        }

        readonly LabelCache m_RunTotalText = new();

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Instance = default;
        }
    }
}
