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
    /// The house's awareness on its time card (the meter, the time until it is full, the zone tab) and the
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
        /// The house's awareness of the team on the time card under the house's card: the meter in percent, the time until it
        /// is full (when the armed guards come in, with a guard's picture) and a bar with marks where its stages begin; the
        /// card gets redder stage by stage (<see cref="HouseClockRules.Heat"/>, <see cref="UiPalette.HeatPaper"/>).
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
            var color = UiPalette.HeatPaper(HouseClockRules.Heat((int)stage, (int)AwarenessStage.Full));
            if (m_Hud.ClockPanel.color != color) m_Hud.ClockPanel.color = color;
            int shown = Mathf.FloorToInt(percent);
            if (shown != m_Shown) { m_Shown = shown; m_Hud.ClockTime.text = Loc.F("hud.awareness", shown); }
            string left = stage >= AwarenessStage.Full ? "" : HouseClockRules.Format(HouseClockRules.TimeToFull(percent, gm.AwarenessTime));
            if (m_Hud.ClockNext.text != left) m_Hud.ClockNext.text = left;
            if (m_Hud.ClockBar != null) m_Hud.ClockBar.Set(percent / 100f, stage >= AwarenessStage.Search ? UiPalette.Stamp.A(0.75f) : UiPalette.MarkPink);
            if (m_Hud.ClockTicks != null)
            {
                HouseClockRules.StageTicks(s.PatrolAt, s.SearchAt, m_Ticks);
                for (int i = 0; i < m_Hud.ClockTicks.Length; i++)
                {
                    var tick = m_Hud.ClockTicks[i];
                    bool tickShown = i < m_Ticks.Count;
                    Ui.Show(tick, tickShown);
                    if (!tickShown) continue;
                    var anchor = new Vector2(m_Ticks[i], tick.anchorMin.y);
                    if (tick.anchorMin != anchor) { tick.anchorMin = anchor; tick.anchorMax = new Vector2(m_Ticks[i], tick.anchorMax.y); }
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
            if (m_Hud.ClockCount != null && m_Hud.ClockCount.text != "") m_Hud.ClockCount.text = ""; // (no count of extra robots any more)
        }

        int m_Shown = -1;
    }
}
