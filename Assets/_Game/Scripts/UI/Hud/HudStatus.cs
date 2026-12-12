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
    /// The status card bottom left: the eye (how lit), the speaker (how loud), the hearts, the stamina bar, the tired arms, and
    /// the team's hack slots on their own card beside it.
    /// </summary>
    public sealed class HudStatus
    {
        // what it takes from the run (null with no game)
        static GameHacks Hacks => Run.Hacks;

        readonly GameHUD m_Hud;

        internal HudStatus(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>Tired arms: this player swung a hammer in this house.</summary>
        public void ShowTiredArms(IRunView gm, PlayerController me)
        {
            if (m_Hud.TiredArms != null) Ui.Show(m_Hud.TiredArms, me.TiredArms && !me.Downed && gm.Phase == RunPhase.Playing);
        }

        // The status card's icons are outlined pictures on paper: their fill is the colour (a pale one is "nothing").
        static readonly Color[] NoiseColors = { UiPalette.PaperShade, UiPalette.NoteBlue, UiPalette.MarkOrange, UiPalette.Danger };

        public void ShowStamina(PlayerController me)
        {
            var stamina = me.Motor.Stamina;
            bool visible = stamina.Value < 0.999f && !me.Downed;
            Ui.Show(m_Hud.Stamina, visible);
            if (visible) m_Hud.Stamina.Set(stamina.Value, stamina.Exhausted ? UiPalette.Danger.A(0.9f) : UiPalette.OnWorld.A(0.8f));
        }

        float m_NextLight, m_Visibility;

        /// <summary>How lit you are (= how well eyes see you): an eye that opens as the light on you grows.</summary>
        public void ShowVisibility(PlayerController me, float now)
        {
            bool visible = !me.Downed;
            Ui.Show(m_Hud.Eye, visible);
            if (!visible) return;
            if (now >= m_NextLight)
            {
                m_NextLight = now + 0.1f;
                var s = Tuning.Perception.Illumination;
                float target = SensorMath.Visibility(SensorMath.LightFactor(Perception.IlluminationOf(me), s), s);
                m_Visibility = Mathf.Lerp(m_Visibility, target, 0.6f);
            }
            int frame = Mathf.Clamp(Mathf.RoundToInt(m_Visibility * (m_Hud.EyeSprites.Length - 1)), 0, m_Hud.EyeSprites.Length - 1);
            if (m_Hud.Eye.sprite != m_Hud.EyeSprites[frame]) m_Hud.Eye.sprite = m_Hud.EyeSprites[frame];
            // a pale eye in the dark, a highlighter-yellow one in full light (the picture itself opens too)
            var color = Color.Lerp(UiPalette.PaperShade, UiPalette.MarkYellow, m_Visibility);
            if (m_Hud.Eye.color != color) m_Hud.Eye.color = color;
        }

        /// <summary>How loud you are right now: a speaker with 0–3 waves, dim when silent.</summary>
        public void ShowNoise(PlayerController me, float now)
        {
            bool visible = !me.Downed;
            Ui.Show(m_Hud.Speaker, visible);
            if (!visible) return;
            float age = now - me.Noise.LastNoiseTime;
            bool fresh = age <= 0.9f;
            int level = fresh ? UiMath.NoiseBars(me.Noise.LastNoiseRadius) : 0;
            if (m_Hud.Speaker.sprite != m_Hud.SpeakerSprites[level]) m_Hud.Speaker.sprite = m_Hud.SpeakerSprites[level];
            var color = NoiseColors[level];
            if (level > 0) color = Color.Lerp(UiPalette.PaperShade, color, Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(1f - age / 0.9f))); // fading on paper: towards the pale fill, not see-through
            if (m_Hud.Speaker.color != color) m_Hud.Speaker.color = color;
        }

        /// <summary>Hearts: two as a rule, the third (gold) only while the med table's extra point is there.</summary>
        public void ShowHealth(PlayerController me)
        {
            for (int i = 0; i < m_Hud.Hearts.Length; i++)
            {
                bool shown = i < Mathf.Max(HealthState.MaxHp, me.Hp);
                Ui.Show(m_Hud.Hearts[i], shown);
                if (!shown) continue;
                bool full = i < me.Hp;
                var sprite = full ? m_Hud.HeartFull : m_Hud.HeartEmpty;
                if (m_Hud.Hearts[i].sprite != sprite) m_Hud.Hearts[i].sprite = sprite;
                var color = !full ? UiPalette.PaperShade : i >= HealthState.MaxHp ? UiPalette.MarkOrange : UiPalette.Danger;
                if (m_Hud.Hearts[i].color != color) m_Hud.Hearts[i].color = color;
            }
        }

        readonly List<int> m_HackedKinds = new();

        /// <summary>The team's hack slots: free ones (blue bolts) on the left, then what is switched off, oldest first, grey (HackSlotRules).</summary>
        public void ShowHackSlots(IRunView gm, PlayerController me)
        {
            if (m_Hud.HackSlots == null) return;
            bool house = HackSlotRules.Shown(gm != null && gm.Phase == RunPhase.Playing, me != null && me.HoldsKeyboard); // only with the keyboard in the hand
            int max = house ? gm.MaxHacked : 0;
            m_HackedKinds.Clear();
            if (house)
                for (int i = 0; i < 8; i++)
                {
                    int k = Hacks.HackedKind(i);
                    if (k < 0) break;
                    m_HackedKinds.Add(k);
                }
            var layout = HackSlotRules.Layout(Mathf.Min(max, m_Hud.HackSlots.Length), m_HackedKinds);
            if (m_Hud.HackPanel != null)
            {
                // no slots to show: no card at all (it used to hang there empty)
                bool any = layout.Length > 0;
                if (m_Hud.HackPanel.gameObject.activeSelf != any) m_Hud.HackPanel.gameObject.SetActive(any);
                float width = GameHUD.HackPad * 2f + layout.Length * GameHUD.HackStep;
                if (any && !Mathf.Approximately(m_Hud.HackPanel.sizeDelta.x, width)) m_Hud.HackPanel.sizeDelta = new Vector2(width, m_Hud.HackPanel.sizeDelta.y);
            }
            for (int i = 0; i < m_Hud.HackSlots.Length; i++)
            {
                bool shown = i < layout.Length;
                Ui.Show(m_Hud.HackSlots[i], shown);
                if (!shown) continue;
                int kind = layout[i];
                var sprite = kind < 0 || m_Hud.HackKindIcons == null || kind >= m_Hud.HackKindIcons.Length || m_Hud.HackKindIcons[kind] == null ? m_Hud.HackFree : m_Hud.HackKindIcons[kind];
                if (sprite != null && m_Hud.HackSlots[i].sprite != sprite) m_Hud.HackSlots[i].sprite = sprite;
                var color = kind < 0 ? UiPalette.MarkBlue : UiPalette.PaperShade;
                if (m_Hud.HackSlots[i].color != color) m_Hud.HackSlots[i].color = color;
            }
        }
    }
}
