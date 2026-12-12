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
    /// The house's clock on its time card (counting up from the team's coming up, the next extra robot, the zone tab) and the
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
        /// The house's clock, a time card under the house's card: it counts up from when the team came up into the house,
        /// shows when the next extra robot comes (not a countdown: the clock's second it comes at) with a bar to it, and the
        /// card gets redder with every robot that has come (<see cref="HouseClockRules.Heat"/>, <see
        /// cref="UiPalette.HeatPaper"/>).
        /// </summary>
        public void ShowHouseClock(IRunView gm)
        {
            if (m_Hud.ClockPanel == null) return;
            bool on = gm.Phase == RunPhase.Playing && gm.HouseClockAt > 0;
            Ui.Show(m_Hud.ClockPanel, on);
            if (!on) return;
            float t = gm.HouseClock;
            var clock = Tuning.Run.Rules.ReinforcementsFor(FloorArea());
            float next = clock.NextAt(t), prev = clock.PreviousAt(t);
            int came = clock.Due(t);
            var color = UiPalette.HeatPaper(HouseClockRules.Heat(came));
            if (m_Hud.ClockPanel.color != color) m_Hud.ClockPanel.color = color;
            string time = HouseClockRules.Format(t), at = next < 0f ? "" : HouseClockRules.Format(next); // (no more of them: nothing)
            if (m_Hud.ClockTime.text != time) m_Hud.ClockTime.text = time;
            if (m_Hud.ClockNext.text != at) m_Hud.ClockNext.text = at;
            if (m_Hud.ClockBar != null) m_Hud.ClockBar.Set(next < 0f ? 1f : Mathf.InverseLerp(prev, next, t), came > 0 ? UiPalette.Stamp.A(0.75f) : UiPalette.MarkPink);
            if (m_Hud.ClockTicks != null)
            {
                HouseClockRules.Ticks(prev, next, m_Hud.ClockTicks.Length, m_Ticks);
                for (int i = 0; i < m_Hud.ClockTicks.Length; i++)
                {
                    var tick = m_Hud.ClockTicks[i];
                    bool shown = i < m_Ticks.Count;
                    Ui.Show(tick, shown);
                    if (!shown) continue;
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
            if (m_Hud.ClockCount != null)
            {
                string n = came > 0 ? "+" + came : "";
                if (m_Hud.ClockCount.text != n) m_Hud.ClockCount.text = n;
            }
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
    }
}
