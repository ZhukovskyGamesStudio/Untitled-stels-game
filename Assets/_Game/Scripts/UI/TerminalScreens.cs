using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// What the security terminals' monitors show live (prefab UI/HUD, detached into the world on start, like the tablet's
    /// screen): the map terminal's floors — a map per monitor, the whole building and everything in it (<see cref="MapView"/>,
    /// <see cref="SecurityTerminal.MapFloors"/>), drawn into the screens' own textures (render textures, twice a second) on
    /// the map terminal the local player sits at or stands near — and the hacking terminal's list on its one monitor while
    /// the local player sits at it (every robot and device but the cameras, by kind, hacked ones greyed, the pick
    /// highlighted, the hold of E filling it; a canvas laid on its screen, <see cref="SecurityTerminal.PictureFrame"/>).
    /// Nothing of a terminal is on the HUD any more; this only places, fills and photographs them.
    /// </summary>
    public class TerminalScreens : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static ExplorationMap Exploration => Run.Exploration;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [Tooltip("A world-space canvas per floor a map terminal shows (MonitorRules.MaxMapFloors), each with its map: drawn far below the house and photographed into MapFeeds.")]
        [SerializeField] internal RectTransform[] MapScreens;
        [SerializeField] internal MapView[] Maps;
        [Tooltip("Photographs the map canvases (WorldText layer only, orthographic) into the map terminal's screens, a floor a frame.")]
        [SerializeField] internal Camera MapCamera;
        [Tooltip("The live map terminal's pictures: one per floor monitor (on a kiosk the first holds all its floors).")]
        [SerializeField] internal RenderTexture[] MapFeeds;
        [Tooltip("The hacking terminal's list: a world-space canvas laid on its monitor.")]
        [SerializeField] internal RectTransform HackScreen;
        [SerializeField] internal Text HackTitle;
        [SerializeField] internal RectTransform HackRows;
        [Tooltip("A hidden row copied for each line of the list.")]
        [SerializeField] internal HackRowView HackRowTemplate;
        [Tooltip("The kinds' pictures (robot_*), one per RobotKind.")]
        [SerializeField] internal Sprite[] HackKindPictures;
        [Tooltip("Rows the list shows at once (it scrolls with the pick).")]
        [SerializeField] internal int HackRowsShown = 8;

        /// <summary>A screen canvas's width in its units (its height follows the screen's shape).</summary>
        public const float ScreenWidth = 540f;
        /// <summary>How often the live map terminal's floors are redrawn into its screens, seconds.</summary>
        const float MapPeriod = 0.5f;
        /// <summary>Where the map canvases are photographed: far below any house, out of every player's sight.</summary>
        static readonly Vector3 Offstage = new(0f, -2000f, 0f);

        UiPool<HackRowView> m_HackRows;
        // the hacking list's words, one pair per row shown (made again only when what they say changes)
        readonly LabelCache m_HackTitle = new();
        readonly List<(LabelCache name, LabelCache state)> m_HackTexts = new();
        float m_NextMaps;
        Canvas[] m_MapCanvases;

        void Awake()
        {
            // the screens live in the world (on the terminals' monitors), not under the HUD's overlay canvas
            m_MapCanvases = new Canvas[MapScreens.Length];
            for (int i = 0; i < MapScreens.Length; i++)
            {
                Detach(MapScreens[i]);
                m_MapCanvases[i] = MapScreens[i] != null ? MapScreens[i].GetComponent<Canvas>() : null;
                ShowMap(i, false);
                if (MapScreens[i] != null) MapScreens[i].gameObject.SetActive(true); // awake for good: only the canvas comes and goes
                if (i < Maps.Length) Clip(i, false);
            }
            Detach(HackScreen);
            if (HackScreen != null) HackScreen.gameObject.SetActive(false);
            if (MapCamera != null)
            {
                MapCamera.transform.SetParent(null, false);
                MapCamera.enabled = false;
            }
        }

        static void Detach(RectTransform screen)
        {
            if (screen == null) return;
            screen.SetParent(null, false);
            // a root canvas of its own now: in the world (set only here — on a nested canvas it would be the HUD's mode)
            if (screen.TryGetComponent<Canvas>(out var canvas)) canvas.renderMode = RenderMode.WorldSpace;
        }

        /// <summary>
        /// Floor <paramref name="i"/>'s map canvas drawn or not. Only its canvas is switched, its pieces stay awake: switched
        /// off whole, every one of the map's ~1,800 pieces woke again and the canvas was rebuilt from nothing each time the
        /// player came near a map terminal — 50–86 ms frames, and 27 ms ones going away (2026-12-21 play log).
        /// </summary>
        void ShowMap(int i, bool on)
        {
            var canvas = m_MapCanvases[i];
            if (canvas != null && canvas.enabled != on) canvas.enabled = on;
        }

        void OnDestroy()
        {
            if (MapScreens != null)
                foreach (var screen in MapScreens) if (screen != null) Destroy(screen.gameObject);
            if (HackScreen != null) Destroy(HackScreen.gameObject);
            if (MapCamera != null) Destroy(MapCamera.gameObject);
        }

        static readonly Unity.Profiling.ProfilerMarker s_LateUpdateMark = new("TerminalScreens.LateUpdate");
        void LateUpdate()
        {
            using var frameMark = s_LateUpdateMark.Auto();
            var me = LocalPlayer;
            var gm = View;
            bool on = me != null && InRun && View.Phase == RunPhase.Playing;
            ShowMaps(on ? gm : null, me);
            ShowHackList(on ? me : null);
        }

        /// <summary>A canvas laid on the <paramref name="i"/>-th picture of a terminal (a hair in front of its screen), or hidden.</summary>
        static bool Lay(RectTransform screen, SecurityTerminal t, int i)
        {
            if (screen == null) return false;
            bool on = t != null && t.PictureFrame(i, out var frame, out var centre, out var size) && size.x > 0.01f;
            if (screen.gameObject.activeSelf != on) screen.gameObject.SetActive(on);
            if (!on) return false;
            t.PictureFrame(i, out frame, out centre, out size);
            screen.SetPositionAndRotation(frame.TransformPoint(centre + new Vector3(0f, 0f, -0.002f)), frame.rotation);
            var shape = new Vector2(ScreenWidth, ScreenWidth * size.y / size.x);
            if (screen.sizeDelta != shape) screen.sizeDelta = shape;
            screen.localScale = Vector3.one * (size.x / ScreenWidth);
            return true;
        }

        /// <summary>The map terminal to show live: the one the local player sits at, else the nearest one their eyes are near.</summary>
        static SecurityTerminal MapTerminal(PlayerController me)
        {
            if (me.UsingTerminal != null) return null; // sitting: a map terminal's map is the HUD's big one, the monitors behind it need no picture
            var eye = SecurityTerminal.LocalEye();
            if (!eye.HasValue) return null;
            SecurityTerminal best = null;
            float bestD = float.MaxValue;
            foreach (var t in SecurityTerminal.All)
            {
                if (t.Kind != TerminalKind.Map || t.Index < 0 || !t.Live(eye.Value)) continue;
                float d = (t.transform.position - eye.Value).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        /// <summary>The house's map terminal drawn once ahead, and whether that is done (this house's: gone with it).</summary>
        readonly Scoped<(SecurityTerminal Terminal, bool Done)> m_Rehearsal = new(Scope.House);

        /// <summary>
        /// One redraw of a map terminal nobody is near yet, once a house as soon as it stands (under the loading's cover): its
        /// floors are sketched and their icons made then — on the first coming near they were a 40 ms frame in the middle of a walk.
        /// </summary>
        SecurityTerminal Rehearsal()
        {
            if (!ActiveLevel.Ready || ActiveLevel.Layout == null || ActiveLevel.Root == null) return null;
            if (m_Rehearsal.Value.Done) return null;
            if (m_Rehearsal.Value.Terminal == null)
                foreach (var t in SecurityTerminal.All)
                    // (this house's own: the one before may still be on its way out)
                    if (t.Kind == TerminalKind.Map && t.Index >= 0 && t.transform.IsChildOf(ActiveLevel.Root.transform)) { m_Rehearsal.Value = (t, false); break; }
            return m_Rehearsal.Value.Terminal;
        }

        /// <summary>The mask of floor <paramref name="i"/>'s map viewport on or off (off between the redraws' photographs).</summary>
        void Clip(int i, bool on)
        {
            if (Maps[i] == null || Maps[i].Viewport == null) return;
            m_Clips ??= new RectMask2D[Maps.Length];
            if (m_Clips[i] == null) m_Clips[i] = Maps[i].Viewport.GetComponent<RectMask2D>();
            if (m_Clips[i] != null && m_Clips[i].enabled != on) m_Clips[i].enabled = on;
        }

        RectMask2D[] m_Clips;

        SecurityTerminal m_MapOn;
        int m_MapStep = -1, m_MapShots;
        static readonly Unity.Profiling.ProfilerMarker s_ShowMark = new("Map.Show"), s_ClipMark = new("Map.Clip");
        int m_MapDrawn = -1; // the floors laid out so far in this redraw (−1: none is under way)

        /// <summary>
        /// The live map terminal's floors drawn into its screens' own pictures (<see cref="SecurityTerminal.SetLive"/>): twice a
        /// second each floor's map is redrawn on its canvas (a floor a frame: all at once were a 60–70 ms frame on coming near), far below the house (<see cref="Offstage"/>, where no other eye looks),
        /// and the map camera photographs it into the floor's render texture, a floor a frame — on a console a picture per
        /// monitor, on a kiosk the floors side by side in one. Only for the terminal the local player is at or near.
        /// </summary>
        void ShowMaps(IRunView gm, PlayerController me)
        {
            if (MapScreens == null || Maps == null) return;
            var t = gm != null && Exploration != null ? MapTerminal(me) : null;
            if (t == null && gm != null && Exploration != null && me.UsingTerminal == null) t = Rehearsal();
            if (t != m_MapOn)
            {
                if (m_MapOn != null) m_MapOn.ClearLive();
                m_MapOn = t;
                m_MapStep = m_MapDrawn = -1;
                m_NextMaps = 0f;
            }
            if (t == null || MapCamera == null || MapFeeds == null)
            {
                for (int i = 0; i < MapScreens.Length; i++)
                {
                    ShowMap(i, false);
                    if (i < Maps.Length) Clip(i, false); // (left in the middle of a redraw)
                }
                if (MapCamera != null && MapCamera.enabled) MapCamera.enabled = false;
                return;
            }
            int n = Mathf.Min(t.MapFloors.Count, Mathf.Min(MapScreens.Length, Maps.Length));
            if (m_MapStep < 0)
            {
                if (MapCamera.enabled) MapCamera.enabled = false;
                if (m_MapDrawn < 0)
                {
                    if (Time.unscaledTime < m_NextMaps) return;
                    m_NextMaps = Time.unscaledTime + MapPeriod;
                    m_MapDrawn = 0;
                    for (int past = n; past < MapScreens.Length; past++) ShowMap(past, false);
                }
                // the maps redrawn on their canvases below the house, as the screens are shaped: this frame's floor
                int floor = m_MapDrawn++;
                bool on = floor < n && t.PictureFrame(floor, out _, out _, out _);
                if (floor < n)
                    using (s_ShowMark.Auto()) ShowMap(floor, on);
                if (on && MapScreens[floor] != null)
                {
                    t.PictureFrame(floor, out _, out var centre, out var size);
                    // a console: each floor on its own spot (a picture each); a kiosk: as they lie on its one screen
                    var at = Offstage + (t.OnKiosk ? new Vector3(centre.x, centre.y, 0f) : Vector3.right * (floor * 2f));
                    MapScreens[floor].SetPositionAndRotation(at, Quaternion.identity);
                    var shape = new Vector2(ScreenWidth, ScreenWidth * size.y / Mathf.Max(0.01f, size.x));
                    if (MapScreens[floor].sizeDelta != shape) MapScreens[floor].sizeDelta = shape;
                    MapScreens[floor].localScale = Vector3.one * (size.x / ScreenWidth);
                    Maps[floor].WholeHouse = true;
                    Maps[floor].ViewFloor = t.MapFloors[floor];
                    using (s_ClipMark.Auto()) Clip(floor, true);
                    Maps[floor].Refresh(gm, me);
                }
                if (m_MapDrawn < n) return;
                m_MapDrawn = -1;
                m_MapShots = t.OnKiosk ? 1 : n;
                m_MapStep = 0;
            }
            if (m_MapStep >= m_MapShots || m_MapStep >= MapFeeds.Length)
            {
                MapCamera.enabled = false;
                m_MapStep = -1;
                // photographed: the viewports' masks off until the next redraw — left on, they clipped the ~1,800 map pieces
                // every frame (ClipperRegistry.Cull 0.74 ms, 2026-12-04 profile); switching the canvases off instead rebuilt
                // every piece on the way back on (44 ms frames twice a second)
                for (int i = 0; i < Maps.Length; i++) Clip(i, false);
                if (m_Rehearsal.Value.Terminal != null) m_Rehearsal.Value = (null, true);
                return;
            }
            // this frame's picture: the camera square in front of its canvas (or of the kiosk's board), as wide as the screen
            int k = m_MapStep++;
            Vector2 frameSize;
            Vector3 middle;
            if (t.OnKiosk)
            {
                frameSize = t.KioskSize;
                middle = Offstage;
            }
            else
            {
                t.PictureFrame(k, out _, out _, out frameSize);
                middle = Offstage + Vector3.right * (k * 2f);
            }
            if (frameSize.x < 0.01f || frameSize.y < 0.01f || MapFeeds[k] == null) return;
            MapCamera.transform.SetPositionAndRotation(middle - Vector3.forward * 1f, Quaternion.identity);
            MapCamera.orthographicSize = frameSize.y / 2f;
            MapCamera.targetTexture = MapFeeds[k];
            MapCamera.aspect = frameSize.x / frameSize.y; // (stretched into the texture, stretched back by the screen's UVs)
            MapCamera.enabled = true;
            t.SetLive(k, MapFeeds[k]);
        }

        /// <summary>
        /// The hacking terminal: every robot and device but the cameras, by kind (numbered when there are several of a kind),
        /// hacked ones greyed; the pick highlighted, the hold of E filling it. Where they are is not shown.
        /// </summary>
        void ShowHackList(PlayerController me)
        {
            var t = me != null ? me.UsingTerminal : null;
            if (t == null || t.Kind != TerminalKind.Hacking || !Lay(HackScreen, t, 0))
            {
                if (HackScreen != null && HackScreen.gameObject.activeSelf) HackScreen.gameObject.SetActive(false);
                return;
            }
            m_HackRows ??= new UiPool<HackRowView>(HackRowTemplate, HackRows);
            Ui.Set(HackTitle, m_HackTitle.Format("hud.hack.title", t.Charges), t.Charges > 0 ? UiPalette.Etch : UiPalette.AlertText);
            var list = me.TerminalTargets;
            int pick = list.Count > 0 ? Mathf.Clamp(me.TerminalIndex, 0, list.Count - 1) : -1;
            int rows = Mathf.Max(1, HackRowsShown);
            int start = HackListRules.FirstShown(pick, list.Count, rows);
            m_HackRows.Begin();
            int slot = 0;
            for (int i = start; i < Mathf.Min(list.Count, start + rows); i++)
            {
                var d = list[i];
                if (d == null) continue;
                var row = m_HackRows.Next();
                if (slot == m_HackTexts.Count) m_HackTexts.Add((new LabelCache(), new LabelCache()));
                var (nameText, stateText) = m_HackTexts[slot++];
                bool picked = i == pick;
                var icon = HackKindPictures != null && (int)d.Kind < HackKindPictures.Length ? HackKindPictures[(int)d.Kind] : null;
                if (row.Icon.sprite != icon) row.Icon.sprite = icon;
                row.Icon.color = d.IsHacked ? Color.white.A(0.4f) : Color.white;
                int number = HackListRules.Place(list, i, x => x.Kind, out int total);
                string name = nameText.Track((long)d.Kind, ((long)number << 32) | (uint)total) ? nameText.Keep(HackListRules.Label(d.DisplayName, number, total)) : nameText.Text;
                Ui.Set(row.Name, name, d.IsHacked ? UiPalette.EtchFaint : UiPalette.Etch);
                float share = picked && !d.IsHacked ? me.TerminalHackShare : 0f;
                int percent = Mathf.RoundToInt(share * 100f);
                string state = d.IsHacked ? Loc.T("hud.terminal.hacked") : share > 0f ? stateText.Track(percent) ? stateText.Keep($"{percent}%") : stateText.Text : "";
                Ui.Set(row.State, state, d.IsHacked ? UiPalette.EtchFaint : UiPalette.Ready);
                // the pick: a cyan glow over the line (the white text stays readable on it)
                var back = picked ? UiPalette.Glow.A(0.28f) : Color.clear;
                if (row.Back.color != back) row.Back.color = back;
                row.Fill.rectTransform.anchorMax = new Vector2(share, 1f);
                Ui.Show(row.Fill, share > 0f);
            }
            m_HackRows.End();
        }
    }
}
