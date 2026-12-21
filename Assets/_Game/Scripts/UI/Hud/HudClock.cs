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
    /// The house's clock plate (the time in the house, the awareness meter, the time until it is full, the zone tab) and the
    /// frame-rate label.
    /// </summary>
    public sealed class HudClock
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        readonly GameHUD m_Hud;

        readonly List<float> m_Ticks = new();
        readonly FrameMeter m_Frames = new();

        internal HudClock(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>The frame rate and the frame's time, if the player asked for them: a fresh pair twice a second.</summary>
        public void ShowFps()
        {
            if (m_Hud.FpsLabel == null) return;
            bool on = GameSettings.ShowFps;
            Ui.Show(m_Hud.FpsLabel, on);
            if (!on) { m_Frames.Reset(); return; }
            if (!m_Frames.Add(Time.unscaledDeltaTime)) return;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            m_Hud.FpsLabel.text = Loc.F("hud.fps", m_Frames.Fps.ToString("0", inv), m_Frames.Milliseconds.ToString("0.0", inv));
        }

        /// <summary>
        /// The house's clock plate under the fuel: how long the team has been in, the time until the awareness fills by itself
        /// (when the armed guards come in, by a guard's picture), and the awareness meter — lit segments with marks where its
        /// stages begin, amber while calm, red from the search on; the plate reddens stage by stage
        /// (<see cref="HouseClockRules.Heat"/>, <see cref="UiPalette.HeatSteel"/>).
        /// </summary>
        public void ShowHouseClock(IRunView gm)
        {
            if (m_Hud.ClockPanel == null) return;
            bool on = gm.Phase == RunPhase.Playing && gm.HouseClockAt > 0;
            Ui.Show(m_Hud.ClockPanel, on);
            if (!on) return;
            var s = Tuning.Run.Rules.Awareness;
            float percent = gm.HouseAwareness;
            var stage = Awareness.Stage(percent, s);
            var color = UiPalette.HeatSteel(HouseClockRules.Heat((int)stage, (int)AwarenessStage.Full));
            if (m_Hud.ClockPanel.color != color) m_Hud.ClockPanel.color = color;
            int shown = Mathf.FloorToInt(percent);
            if (shown != m_Shown || m_ShownLoc != Loc.Version) { (m_Shown, m_ShownLoc) = (shown, Loc.Version); m_Hud.ClockTime.text = Loc.F("hud.awareness", shown); }
            if (m_Hud.HouseTime != null)
            {
                int secs = Mathf.FloorToInt(gm.HouseClock);
                if (secs != m_Secs) { m_Secs = secs; m_Hud.HouseTime.text = HouseClockRules.Format(secs); }
            }
            string left = "";
            if (stage < AwarenessStage.Full)
            {
                // (the plate shows whole seconds: made again only when they change)
                float toFull = HouseClockRules.TimeToFull(percent, gm.AwarenessTime);
                left = m_LeftText.Track(Mathf.Max(0, Mathf.FloorToInt(toFull))) ? m_LeftText.Keep(HouseClockRules.Format(toFull)) : m_LeftText.Text;
            }
            if (m_Hud.ClockNext.text != left) m_Hud.ClockNext.text = left;
            if (m_Hud.AwarenessCells != null)
            {
                int lit = HudRules.LitCells(percent / 100f, m_Hud.AwarenessCells.Length);
                var hot = stage >= AwarenessStage.Search ? UiPalette.Alert : UiPalette.Amber;
                for (int i = 0; i < m_Hud.AwarenessCells.Length; i++)
                {
                    var c = i < lit ? hot : UiPalette.SegmentOff;
                    if (m_Hud.AwarenessCells[i].color != c) m_Hud.AwarenessCells[i].color = c;
                }
            }
            if (m_Hud.ClockTicks != null)
            {
                HouseClockRules.StageTicks(s.PatrolAt, s.SearchAt, m_Ticks);
                for (int i = 0; i < m_Hud.ClockTicks.Length; i++)
                {
                    var tick = m_Hud.ClockTicks[i];
                    bool tickShown = i < m_Ticks.Count;
                    Ui.Show(tick, tickShown);
                    if (!tickShown) continue;
                    float x = GapAt(m_Ticks[i]);
                    var anchor = new Vector2(x, tick.anchorMin.y);
                    if (tick.anchorMin != anchor) { tick.anchorMin = anchor; tick.anchorMax = new Vector2(x, tick.anchorMax.y); }
                }
            }
            if (m_Hud.ZoneTab != null)
            {
                var me = LocalPlayer;
                var layout = Stealth.Level.ActiveLevel.Layout;
                bool inHouse = me != null && layout != null && layout.Zones != null && layout.RoomAt(me.transform.position + Vector3.up * 0.3f) != null;
                Ui.Show(m_Hud.ZoneTab, inHouse);
                if (inHouse)
                {
                    var zone = HudRules.ZoneColor(layout.ZoneAt(me.transform.position));
                    if (m_Hud.ZoneTab.color != zone) m_Hud.ZoneTab.color = zone;
                }
            }
        }

        int m_Shown = -1, m_ShownLoc = -1, m_Secs = -1;
        readonly LabelCache m_LeftText = new();

        /// <summary>
        /// A stage's share of the meter moved to the middle of the nearest gap between two segments (a notch never cuts a
        /// segment), as a share of the meter's width.
        /// </summary>
        float GapAt(float share)
        {
            var cells = m_Hud.AwarenessCells;
            int n = cells?.Length ?? 0;
            if (n < 2) return share;
            int k = Mathf.Clamp(Mathf.RoundToInt(share * n), 1, n - 1);
            var a = cells[k - 1].rectTransform;
            var b = cells[k].rectTransform;
            float width = ((RectTransform)a.parent).rect.width;
            if (width <= 0f) return share;
            // (the segments are anchored at the meter's left edge, pivot left: anchoredPosition.x is their left edge)
            return (a.anchoredPosition.x + a.rect.width + b.anchoredPosition.x) * 0.5f / width;
        }
    }
}
