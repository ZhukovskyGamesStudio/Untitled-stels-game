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
    /// The gauges bottom left (the reference's riveted plate): the eye (how lit you are), the ear (how loud), the lightning
    /// (the team's free hack charges), each a picture and a row of lit segments; the row of conditions over them
    /// (<see cref="StatusRules"/>); the stamina bar; the team's hack slots with what is switched off, on their own plate beside
    /// it with the keyboard in the hand.
    /// </summary>
    public sealed class HudStatus
    {
        // what it takes from the run (null with no game)
        static GameHacks Hacks => Run.Hacks;

        readonly GameHUD m_Hud;
        readonly List<Condition> m_Conditions = new();

        internal HudStatus(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>A gauge's segments: the first <paramref name="lit"/> in <paramref name="on"/>, the rest dark.</summary>
        static void Light(Image[] cells, int lit, Color on)
        {
            if (cells == null) return;
            for (int i = 0; i < cells.Length; i++)
            {
                var c = i < lit ? on : UiPalette.SegmentOff;
                if (cells[i].color != c) cells[i].color = c;
            }
        }

        /// <summary>The row of conditions over the gauges: traumas (red, until healed), then what wears off (amber).</summary>
        public void ShowConditions(IRunView gm, PlayerController me)
        {
            if (m_Hud.StatusIcons == null) return;
            var now = Session.ServerTime;
            var state = new ConditionState
            {
                Traumas = me.Traumas,
                Deaf = me.Deafness > 0.01f,
                Netted = me.Netted,
                Gas = me.GasShare > 0.01f,
                Coffee = me.Caffeinated,
                Espresso = me.Espresso,
                TiredArms = me.TiredArms && gm.Phase == RunPhase.Playing,
                Muddle = me.ActiveMuddle != Muddle.None,
                Dizzy = now < me.DizzyUntil,
                Backwards = me.HearsBackwards,
                Haunted = now < me.HauntedUntil,
                Colours = now < me.ColoursUntil,
            };
            StatusRules.Active(state, me.Downed, m_Conditions);
            for (int i = 0; i < m_Hud.StatusIcons.Length; i++)
            {
                var icon = m_Hud.StatusIcons[i];
                bool shown = i < m_Conditions.Count;
                Ui.Show(icon, shown);
                if (!shown) continue;
                var c = m_Conditions[i];
                var sprite = m_Hud.StatusSprites[(int)c];
                if (icon.sprite != sprite) icon.sprite = sprite;
                var color = StatusRules.Lasting(c) ? UiPalette.Alert : UiPalette.Amber;
                if (icon.color != color) icon.color = color;
            }
        }

        public void ShowStamina(PlayerController me)
        {
            var stamina = me.Motor.Stamina;
            bool visible = stamina.Value < 0.999f && !me.Downed;
            Ui.Show(m_Hud.Stamina, visible);
            if (visible) m_Hud.Stamina.Set(stamina.Value, stamina.Exhausted ? UiPalette.Danger.A(0.9f) : UiPalette.OnWorld.A(0.8f));
        }

        float m_NextLight, m_Visibility;

        /// <summary>How lit you are (= how well eyes see you): an eye that opens as the light on you grows, its segments lit as far.</summary>
        public void ShowVisibility(PlayerController me, float now)
        {
            if (now >= m_NextLight)
            {
                m_NextLight = now + 0.1f;
                var s = Tuning.Perception.Illumination;
                float target = me.Downed ? 0f : SensorMath.Visibility(SensorMath.LightFactor(Perception.IlluminationOf(me), s), s);
                m_Visibility = Mathf.Lerp(m_Visibility, target, 0.6f);
            }
            int frame = Mathf.Clamp(Mathf.RoundToInt(m_Visibility * (m_Hud.EyeSprites.Length - 1)), 0, m_Hud.EyeSprites.Length - 1);
            if (m_Hud.Eye.sprite != m_Hud.EyeSprites[frame]) m_Hud.Eye.sprite = m_Hud.EyeSprites[frame];
            var color = Color.Lerp(UiPalette.EtchFaint, UiPalette.Amber, m_Visibility);
            if (m_Hud.Eye.color != color) m_Hud.Eye.color = color;
            Light(m_Hud.EyeCells, HudRules.LitCells(m_Visibility, m_Hud.EyeCells?.Length ?? 0), UiPalette.Amber);
        }

        /// <summary>How loud you are right now: an ear (the speaker's 0–3 waves) and its segments, fading after a sound.</summary>
        public void ShowNoise(PlayerController me, float now)
        {
            float age = now - me.Noise.LastNoiseTime;
            bool fresh = age <= 0.9f && !me.Downed;
            int level = fresh ? UiMath.NoiseBars(me.Noise.LastNoiseRadius) : 0;
            if (m_Hud.Speaker.sprite != m_Hud.SpeakerSprites[level]) m_Hud.Speaker.sprite = m_Hud.SpeakerSprites[level];
            var color = level == 0 ? UiPalette.EtchFaint : level >= 3 ? UiPalette.Alert : UiPalette.Glow;
            if (m_Hud.Speaker.color != color) m_Hud.Speaker.color = color;
            float share = fresh ? (level / 3f) * Mathf.Lerp(1f, 0.5f, Mathf.Clamp01(age / 0.9f)) : 0f;
            Light(m_Hud.NoiseCells, HudRules.LitCells(share, m_Hud.NoiseCells?.Length ?? 0), color);
        }

        readonly List<int> m_HackedKinds = new();
        int[] m_HackLayout = System.Array.Empty<int>(); // (the slots' kinds, laid out again every frame into the same buffer)

        /// <summary>
        /// The team's hack charges: the lightning's gauge in a house (one segment per slot, lit while free), and with the
        /// keyboard in the hand the slots themselves on their plate — free ones (bolts) first, then what is switched off,
        /// oldest first (HackSlotRules).
        /// </summary>
        public void ShowHackSlots(IRunView gm, PlayerController me)
        {
            bool inHouse = gm != null && gm.Phase == RunPhase.Playing;
            int max = inHouse ? gm.MaxHacked : 0;
            m_HackedKinds.Clear();
            if (inHouse)
                for (int i = 0; i < 8; i++)
                {
                    int k = Hacks.HackedKind(i);
                    if (k < 0) break;
                    m_HackedKinds.Add(k);
                }
            if (m_Hud.HackGauge != null)
            {
                bool gauge = max > 0;
                if (m_Hud.HackGauge.activeSelf != gauge) m_Hud.HackGauge.SetActive(gauge);
                if (gauge && m_Hud.HackCells != null)
                {
                    for (int i = 0; i < m_Hud.HackCells.Length; i++) Ui.Show(m_Hud.HackCells[i], i < max);
                    Light(m_Hud.HackCells, Mathf.Max(0, max - m_HackedKinds.Count), UiPalette.Glow);
                }
            }
            if (m_Hud.HackSlots == null) return;
            bool slots = HackSlotRules.Shown(inHouse, me != null && me.HoldsKeyboard); // only with the keyboard in the hand
            if (m_HackLayout.Length != m_Hud.HackSlots.Length) m_HackLayout = new int[m_Hud.HackSlots.Length];
            var layout = m_HackLayout;
            int count = HackSlotRules.Layout(slots ? Mathf.Min(max, m_Hud.HackSlots.Length) : 0, m_HackedKinds, layout);
            if (m_Hud.HackPanel != null)
            {
                // no slots to show: no plate at all
                bool any = count > 0;
                if (m_Hud.HackPanel.gameObject.activeSelf != any) m_Hud.HackPanel.gameObject.SetActive(any);
                float width = GameHUD.HackPad * 2f + count * GameHUD.HackStep;
                if (any && !Mathf.Approximately(m_Hud.HackPanel.sizeDelta.x, width)) m_Hud.HackPanel.sizeDelta = new Vector2(width, m_Hud.HackPanel.sizeDelta.y);
            }
            for (int i = 0; i < m_Hud.HackSlots.Length; i++)
            {
                bool shown = i < count;
                Ui.Show(m_Hud.HackSlots[i], shown);
                if (!shown) continue;
                int kind = layout[i];
                var sprite = kind < 0 || m_Hud.HackKindIcons == null || kind >= m_Hud.HackKindIcons.Length || m_Hud.HackKindIcons[kind] == null ? m_Hud.HackFree : m_Hud.HackKindIcons[kind];
                if (sprite != null && m_Hud.HackSlots[i].sprite != sprite) m_Hud.HackSlots[i].sprite = sprite;
                var color = kind < 0 ? UiPalette.Glow : UiPalette.EtchFaint;
                if (m_Hud.HackSlots[i].color != color) m_Hud.HackSlots[i].color = color;
            }
        }
    }
}
