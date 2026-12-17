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
    /// Who is noticing the player: arcs round the crosshair towards robots and sensors near by, and over the ones in sight a
    /// suspicion bar with a "?" / "!".
    /// </summary>
    public sealed class HudDetection
    {
        readonly GameHUD m_Hud;

        UiPool<ArcView> m_Arcs;
        UiPool<SuspicionMarkerView> m_Icons;

        internal HudDetection(GameHUD hud)
        {
            m_Hud = hud;
            m_Arcs = new UiPool<ArcView>(m_Hud.ArcPrefab, m_Hud.ArcLayer);
            m_Icons = new UiPool<SuspicionMarkerView>(m_Hud.SuspicionPrefab, m_Hud.IconLayer);
        }

        const float DetectionArcMin = 0.12f, DetectionArcRange = 15f;

        /// <summary>
        /// Arcs around the crosshair towards a robot or sensor near you that is noticing you (yellow while its meter fills, red
        /// once it has seen you): only those on your floor and close enough to matter — a seismic sensor two floors down
        /// feeling a step is no news, and an arc nobody can find reads as a bug.
        /// </summary>
        public void ShowDetection(PlayerController me, float now)
        {
            m_Arcs.Begin();
            if (me.Camera != null && !me.Downed)
            {
                var cam = me.Camera.transform;
                var at = me.transform.position;
                foreach (var d in Detector.All)
                {
                    float a = UiMath.ArcAwareness(d.AwarenessOf(me.ClientId), d.IsScanning);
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
        public void ShowRobotIcons(PlayerController me)
        {
            m_Icons.Begin();
            var cam = me.Camera;
            if (cam != null)
            {
                var camPos = cam.transform.position;
                var size = m_Hud.Size;
                float now = Time.time;
                foreach (var d in Detector.All)
                {
                    float mine = d.IsHacked ? 0f : d.AwarenessOf(me.ClientId);
                    bool bar = UiMath.ShowSuspicionBar(mine, d.IsChasing, d.IsScanning);
                    int icon = d.IsHacked ? 0 : UiMath.StateIcon(d.Awareness, d.IsInvestigating || d.IsScanning, d.IsChasing);
                    if (icon == 0 && !bar) continue;
                    var top = d.Position + Vector3.up * 0.6f;
                    var to = top - camPos;
                    float dist = to.magnitude;
                    if (dist > GameHUD.IconRange) continue;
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
                    m_Icons.Next().Show(Ui.FromViewport(vp, size), Mathf.Lerp(1.15f, 0.7f, dist / GameHUD.IconRange), bar, mine,
                        UiMath.SuspicionColor(mine, detected, now), text, color);
                }
            }
            m_Icons.End();
        }

        static bool Visible(Vector3 origin, Detector d, Vector3 to, float slack) =>
            !Physics.Raycast(origin, to.normalized, out var hit, to.magnitude - slack, Perception.SightMask, QueryTriggerInteraction.Ignore)
            || hit.collider.GetComponentInParent<Detector>() == d;
    }
}
