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
    /// Markers in the world seen through walls: teammates' pings and calls for help, marked robots and things, Linus on his
    /// way to a call, and the exit hatch's diamond once the fuel is enough.
    /// </summary>
    public sealed class HudCallouts
    {
        // what it takes from the run (null with no game)
        static PingBoard Pings => Run.Pings;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static StorageBot Linus => StorageBot.Active;

        readonly GameHUD m_Hud;

        UiPool<CalloutMarkerView> m_Callouts;
        readonly WholeTexts m_Metres = new("hud.metres");
        readonly WholeTexts m_LinusMetres = new("hud.linus_metres");

        internal HudCallouts(GameHUD hud)
        {
            m_Hud = hud;
            m_Callouts = new UiPool<CalloutMarkerView>(m_Hud.CalloutPrefab, m_Hud.CalloutLayer);
        }

        /// <summary>
        /// Teammates' pings and marked robots: a diamond with the distance, seen through walls, kept on the screen edge
        /// when out of view. Marked robots are also drawn through walls by the renderer.
        /// </summary>
        public void ShowCallouts(IRunView gm, PlayerController me, float now)
        {
            m_Callouts.Begin();
            var cam = me.Camera;
            var size = m_Hud.Size;
            Detector.ShowMarks();
            foreach (var d in Detector.Marked)
            {
                if (d.IsHacked || cam == null) continue;
                var top = d.Position + Vector3.up * 0.7f;
                float left = d.MarkedUntil - Session.ServerTimeF;
                var red = UiPalette.Danger.A(left < 2f ? 0.5f + 0.5f * Mathf.Sin(now * 14f) : 1f);
                Callout(cam, size, top, red, m_Metres.Of(Vector3.Distance(me.transform.position, d.Position)), false, 0f);
            }
            // marked things: lit through walls (their layer) and a yellow-green marker over each
            if (m_ShownPings != (Pings, Pings.Version)) // (a mark came or went)
            {
                m_ShownPings = (Pings, Pings.Version);
                s_ThingMarks.Clear();
                foreach (var p in Pings.Active) if (p.Kind == PingKind.Thing) s_ThingMarks.Add(p.Position);
                MarkedThings.Show(s_ThingMarks);
            }
            foreach (var p in Pings.Active)
            {
                if (p.Kind != PingKind.Thing || cam == null) continue;
                float left = p.Until - now;
                var green = UiPalette.MarkYellow.A(left < 2f ? 0.5f + 0.5f * Mathf.Sin(now * 14f) : 1f);
                Callout(cam, size, p.Position + Vector3.up * 0.35f, green, m_Metres.Of(Vector3.Distance(me.transform.position, p.Position)), p.Age(now) < 0.6f, p.Age(now));
            }
            if (cam != null)
                foreach (var p in Pings.Active)
                {
                    if (p.Kind is not (PingKind.Here or PingKind.Help)) continue;
                    var color = PlayerLooks.TeamColor(PlayerController.SlotOf(p.Owner));
                    color.a = Mathf.Clamp01(p.Until - now);
                    // a call for help pulses its ring the whole time it lasts (a ping only as it appears)
                    float age = p.Kind == PingKind.Help ? Mathf.Repeat(p.Age(now), 1.2f) : p.Age(now);
                    Callout(cam, size, p.Position, color, m_Metres.Of(Vector3.Distance(me.transform.position, p.Position)), true, age);
                }
            ShowLinus(cam, size, me, now);
            m_Callouts.End();
        }

        /// <summary>How far over his feet Linus's mark hangs, metres (over his backpack).</summary>
        const float OverLinus = 0.8f;

        /// <summary>Linus called: a ping of his own that goes with him, in the green he is lit in through the walls, by name.</summary>
        void ShowLinus(Camera cam, Vector2 size, PlayerController me, float now)
        {
            var bot = Linus;
            bool pinged = Pings.LinusCalled(out var call);
            if (bot == null || cam == null || !StorageBotRules.Marked(bot.Mode, pinged)) return;
            float alpha = bot.Mode == BotMode.Coming ? 1f : Mathf.Clamp01(call.Until - now);
            var at = bot.transform.position;
            Callout(cam, size, at + Vector3.up * OverLinus, UiPalette.MarkGreen.A(alpha), m_LinusMetres.Of(Vector3.Distance(me.transform.position, at)), pinged, call.Age(now));
        }

        static readonly List<Vector3> s_ThingMarks = new();
        (PingBoard board, int version) m_ShownPings;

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

        /// <summary>Once the fuel is enough: a small diamond over the exit hatch (clamped to the screen edge) with the distance.</summary>
        public void ShowHatchMarker(IRunView gm, PlayerController me)
        {
            var layout = ActiveLevel.Layout;
            bool visible = layout != null && me.Camera != null && gm.Phase == RunPhase.Playing &&
                           gm.QuotaMet && !Hatch.IsNear(me.transform.position) && !me.InHatch;
            Ui.Show(m_Hud.HatchMarker, visible);
            if (!visible) return;
            var size = m_Hud.Size;
            var exit = layout.ExitHatchPosition;
            var vp = me.Camera.WorldToViewportPoint(exit + Vector3.up * 0.4f);
            var gui = UiMath.EdgeMarker(vp, size.x, size.y, 48f, out bool clamped);
            m_Hud.HatchMarker.anchoredPosition = new Vector2(gui.x, size.y - gui.y);
            var c = UiPalette.Exit.A(clamped ? 0.95f : 0.85f);
            m_Hud.HatchDiamond.color = c;
            Ui.Set(m_Hud.HatchLabel, m_Metres.Of(Vector3.Distance(me.transform.position, exit)), c);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_ThingMarks.Clear();
        }
    }
}
