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
    /// What lies over the view while something is happening: the low-health edge, a hit's flash and arc, the coffee's speed
    /// lines, laughing gas, knocked out, the alarm frame; the hatch's dark and its line, the countdown to the next house, the
    /// entry notice and the banner line.
    /// </summary>
    public sealed class HudOverlays
    {
        readonly GameHUD m_Hud;

        readonly BannerQueue m_Banners = new();
        float m_Rush;
        // the numbers and lines over the view, made again only when they change
        readonly LabelCache m_GasSeconds = new(), m_AlarmText = new(), m_HatchCount = new(), m_HatchText = new(), m_RouteCount = new();
        readonly List<string> m_Missing = new(), m_MissingShown = new();

        /// <summary>The banner line's queue (<see cref="GameHUD.ShowBanner"/>).</summary>
        public BannerQueue Banners => m_Banners;

        /// <summary>The drug's veil fades over its spell's last seconds.</summary>
        const float DrugFade = 4f;

        internal HudOverlays(GameHUD hud)
        {
            m_Hud = hud;
        }

        public void ShowOverlays(IRunView gm, PlayerController me, float now)
        {
            bool down = me.Downed;
            // A fresh hit: short flash + an arc towards the attacker.
            Ui.Show(m_Hud.HitFlash, m_Hud.Hit.Flash > 0.6f);
            if (m_Hud.Hit.Flash > 0.6f) m_Hud.HitFlash.color = new Color(1f, 0f, 0f, 0.5f * (m_Hud.Hit.Flash - 0.6f));
            float arcAlpha = m_Hud.Hit.ArcAlpha(now);
            Ui.Show(m_Hud.HitArc, arcAlpha > 0f && me.Camera != null);
            if (arcAlpha > 0f && me.Camera != null)
            {
                var cam = me.Camera.transform;
                m_Hud.HitArc.Set(UiMath.ScreenAngle(cam.position, cam.forward, cam.position + m_Hud.Hit.Direction), 70f, 60f, 4f, UiPalette.Danger.A(arcAlpha));
            }

            // Deaf from a shriek, drugged by the nurse, limping after a fall: a soft veil at the edges says the body is not itself
            if (m_Hud.AilmentVignette != null)
            {
                double t = Session.ServerTime;
                bool shown = !down && me.Watching == null;
                float deaf = shown ? me.Deafness : 0f;
                float Drug(double until) => shown ? UiMath.Lasting(t, until, DrugFade) : 0f;
                float drug = Mathf.Max(Drug(me.MuddledUntil), Mathf.Max(Drug(me.DizzyUntil), Mathf.Max(Drug(me.BackwardsUntil), Mathf.Max(Drug(me.HauntedUntil), Drug(me.ColoursUntil)))));
                float limp = shown ? me.Loadout.Limp : 0f;
                var veil = UiMath.AilmentVeil(deaf, drug, limp, now);
                Ui.Show(m_Hud.AilmentVignette, veil.a > 0.005f);
                if (veil.a > 0.005f)
                {
                    m_Hud.AilmentVignette.color = veil;
                    // the drug makes the edges swim a little
                    m_Hud.AilmentVignette.rectTransform.localScale = Vector3.one * (1f + 0.025f * drug * Mathf.Sin(now * 0.7f));
                }
            }

            // The coffee: running, streaks rush past the edges of the view (the motor widens the view too)
            if (m_Hud.SpeedLines != null)
            {
                float rush = me.Downed || me.SeatIndex >= 0 || me.Watching != null ? 0f : me.Rush;
                m_Rush = Mathf.MoveTowards(m_Rush, rush, Time.deltaTime * 3f);
                Ui.Show(m_Hud.SpeedLines, m_Rush > 0.01f);
                if (m_Rush > 0.01f)
                {
                    // a flicker and a slight pulse of the streaks: they rush, not stand
                    float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(now * 9f, 0.3f);
                    m_Hud.SpeedLines.color = new Color(1f, 0.95f, 0.85f, 0.55f * m_Rush * flicker);
                    m_Hud.SpeedLines.rectTransform.localScale = Vector3.one * (1.02f + 0.03f * Mathf.Sin(now * 23f));
                }
            }

            // Laughing gas outside: the green edge says what it is; only the seconds left are written.
            var gas = me.Gas;
            bool gassed = gas.Time > 0f && !me.Downed && me.Watching == null;
            Ui.Show(m_Hud.GasVignette, gassed);
            Ui.Show(m_Hud.GasTint, gassed);
            Ui.Show(m_Hud.GasText, gassed);
            Ui.Show(m_Hud.LaughText, gassed && gas.Laughing);
            if (gassed)
            {
                float g = gas.Share;
                m_Hud.GasVignette.color = new Color(0.4f, 0.95f, 0.3f, Mathf.Clamp01(g * 1.4f));
                m_Hud.GasTint.color = new Color(0.5f, 0.9f, 0.3f, g * 0.35f);
                string seconds = m_GasSeconds.Number(Mathf.CeilToInt(gas.SecondsLeft));
                if (m_Hud.GasText.text != seconds) m_Hud.GasText.text = seconds;
                if (gas.Laughing)
                {
                    if (m_Hud.LaughText.text != Loc.T("hud.laugh")) m_Hud.LaughText.text = Loc.T("hud.laugh");
                    m_Hud.LaughText.rectTransform.anchoredPosition = new Vector2(0f, -216f) + new Vector2(Mathf.Sin(now * 37f), -Mathf.Cos(now * 29f)) * 6f * g;
                }
            }

            Ui.Show(m_Hud.DownedTint, down && me.Watching == null); // (through a teammate's eyes: their clear view)
            // Out cold: whose eyes these are.
            string downed = !down || gm.Phase != RunPhase.Playing ? null
                : me.Watching != null ? me.Watching.Nick : Loc.T(DownedRules.Key(me.Captive, PlayerController.All.Count <= 1));
            Ui.Show(m_Hud.DownedText, downed != null);
            if (downed != null && m_Hud.DownedText.text != downed) m_Hud.DownedText.text = downed;

            // Alarm: thin pulsing frame + a small label with the intruder's floor: clear, but does not cover the view.
            bool alarm = gm.AlarmAround(me.transform.position); // (in the house, where the lamps are red)
            Ui.Show(m_Hud.AlarmFrame, alarm);
            if (!alarm) return;
            var red = UiPalette.Danger.A(0.35f + 0.25f * Mathf.Sin(now * 7f));
            foreach (var e in m_Hud.AlarmEdges) e.color = red;
            m_Hud.AlarmLabel.text = m_AlarmText.Format("hud.alarm", LevelLayout.FloorNumber(gm.AlarmFloor, ActiveLevel.Layout.Ground));
        }

        /// <summary>
        /// In a hatch the view goes dark and a short line says who is still missing (everyone must be in a hatch, either
        /// one), that somebody must sit in the exit's, or counts down to the sewer.
        /// </summary>
        public void ShowHatch(IRunView gm, PlayerController me)
        {
            bool inside = gm.Phase == RunPhase.Playing && me.InHatch;
            Ui.Show(m_Hud.HatchTint, inside);
            Ui.Show(m_Hud.HatchText, inside);
            if (!inside) return;
            float left = gm.LeaveAt > 0 ? Mathf.Max(0f, (float)(gm.LeaveAt - Session.ServerTime)) : -1f;
            string text;
            if (left >= 0f) text = m_HatchCount.Number(Mathf.CeilToInt(left));
            else
            {
                // who is missing and whether the exit's hatch is taken: the line is made again only when that changes
                m_Missing.Clear();
                bool exitTaken = false;
                foreach (var p in PlayerController.All)
                {
                    if (!p.InHatch && !p.Downed) m_Missing.Add(p.Nick);
                    if (p.InHatch && p.HatchIndex == 1) exitTaken = true;
                }
                bool sameMissing = m_Missing.Count == m_MissingShown.Count;
                for (int i = 0; sameMissing && i < m_Missing.Count; i++) sameMissing = string.Equals(m_Missing[i], m_MissingShown[i]);
                if (m_HatchText.Track(exitTaken ? 1 : 0) | !sameMissing)
                {
                    m_MissingShown.Clear();
                    m_MissingShown.AddRange(m_Missing);
                    string missing = string.Join(", ", m_Missing);
                    m_HatchText.Keep(missing.Length > 0 ? Loc.F("hud.hatch.waiting", missing) : !exitTaken ? Loc.T("hud.hatch.need_exit") : "");
                }
                text = m_HatchText.Text;
            }
            if (m_Hud.HatchText.text != text) m_Hud.HatchText.text = text;
        }

        /// <summary>The way is chosen: a big countdown in the middle of the screen until the team goes.</summary>
        public void ShowRouteCountdown(IRunView gm)
        {
            if (m_Hud.RouteCountdown == null) return;
            bool on = gm.GoAt > 0; // (in the sewer between houses or under the house)
            Ui.Show(m_Hud.RouteCountdown, on);
            if (!on) return;
            float left = Mathf.Max(0f, (float)(gm.GoAt - Session.ServerTime));
            string text = m_RouteCount.Number(Mathf.Max(1, Mathf.CeilToInt(left)));
            if (m_Hud.RouteCountdown.text != text) m_Hud.RouteCountdown.text = text;
            // each second starts big and settles
            float f = left - Mathf.Floor(left);
            m_Hud.RouteCountdown.rectTransform.localScale = Vector3.one * (1f + 0.15f * f);
        }

        double m_ClockSeen = double.NaN; // (NaN: none seen yet)
        float m_EntryAt = -100f;

        /// <summary>The moment the team first comes up into the house and its clock starts: a big notice across the screen for everyone.</summary>
        public void ShowEntryBanner(IRunView gm)
        {
            if (m_Hud.EntryBanner == null) return;
            if (gm.HouseClockAt != m_ClockSeen)
            {
                // (a player who joins a house already going sees no notice: the clock has run a while)
                if (!double.IsNaN(m_ClockSeen) && !Awareness.Runs(m_ClockSeen) && gm.HouseClockRuns && gm.HouseClock < 5f)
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
            Ui.Show(m_Hud.EntryBanner, a > 0.001f);
            if (a <= 0.001f) return;
            m_Hud.EntryBanner.alpha = a;
            m_Hud.EntryTitle.rectTransform.localScale = Vector3.one * (1f + 0.08f * Mathf.Exp(-age * 4f));
        }

        public void ShowBannerLine(float now)
        {
            float a = m_Banners.Alpha(now);
            Ui.Show(m_Hud.Banner, a > 0f);
            if (a <= 0f) return;
            m_Hud.Banner.alpha = a;
            m_Hud.BannerRect.anchoredPosition = new Vector2(0f, -GameHUD.BannerTop + (1f - a) * 10f);
            if (m_Hud.BannerLabel.text != m_Banners.Current) m_Hud.BannerLabel.text = m_Banners.Current;
        }
    }
}
