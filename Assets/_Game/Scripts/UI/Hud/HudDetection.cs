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

        /// <summary>Over a robot, its mark sits this far above the top of its body, metres.</summary>
        const float OverBody = 0.22f;

        readonly Dictionary<Detector, Renderer[]> m_Bodies = new();

        /// <summary>
        /// Where a detector's "?"/"!" and bar hang: just over the top of a robot's body as it stands now (the play of
        /// 2026-12-18: 0.6 m over its HUD point left them far above the small robots); a device keeps its point.
        /// </summary>
        Vector3 MarkAt(Detector d)
        {
            if (d is not RobotController) return d.Position + Vector3.up * 0.6f;
            if (!m_Bodies.TryGetValue(d, out var parts) || parts == null)
            {
                parts = d.GetComponentsInChildren<Renderer>(true).Where(r => r is MeshRenderer or SkinnedMeshRenderer).ToArray();
                m_Bodies[d] = parts;
                if (m_Bodies.Count > Detector.All.Count * 2) m_Bodies.Clear(); // (robots gone)
            }
            float top = float.NegativeInfinity;
            foreach (var r in parts)
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) top = Mathf.Max(top, r.bounds.max.y);
            var at = d.transform.position;
            return float.IsInfinity(top) ? d.Position + Vector3.up * 0.6f : new Vector3(at.x, top + OverBody, at.z);
        }

        internal HudDetection(GameHUD hud)
        {
            m_Hud = hud;
            m_Arcs = new UiPool<ArcView>(m_Hud.ArcPrefab, m_Hud.ArcLayer);
            m_Icons = new UiPool<SuspicionMarkerView>(m_Hud.SuspicionPrefab, m_Hud.IconLayer);
        }

        const float DetectionArcMin = 0.12f, DetectionArcRange = 15f;
        /// <summary>The icons' range with a margin over rounding: past it on the floor a mark is surely past <see cref="GameHUD.IconRange"/>.</summary>
        const float CullRange = GameHUD.IconRange + 0.5f;

        /// <summary>
        /// The arcs' size, reference pixels (a 1280 × 720 canvas): close round the crosshair, thin, a short stretch of the
        /// circle that grows as the meter fills (the user, 2026-12-18: the old arcs took too much of the screen).
        /// </summary>
        const float ArcRadius = 40f, ArcRadiusLow = 8f, ArcSpan = 26f, ArcSpanFull = 40f, ArcThickness = 2.6f;
        /// <summary>How fast an arc turns after its robot and fades in or out, per second (the arcs glide, they do not jump).</summary>
        const float ArcFollow = 12f, ArcFade = 6f;

        /// <summary>An arc as shown: where it points, how far in it has faded, how full its meter, whether it has seen the player.</summary>
        struct Shown
        {
            public float Angle, Alpha, Level;
            public bool Detected;
        }

        readonly Dictionary<Detector, Shown> m_Shown = new();
        readonly List<Detector> m_Gone = new();

        /// <summary>
        /// Arcs around the crosshair towards a robot or sensor near you that is noticing you (yellow while its meter fills, red
        /// once it has seen you): only those on your floor and close enough to matter — a seismic sensor two floors down
        /// feeling a step is no news, and an arc nobody can find reads as a bug. Each glides after its robot and fades in and out.
        /// </summary>
        public void ShowDetection(PlayerController me, float now)
        {
            float dt = Time.unscaledDeltaTime;
            m_Arcs.Begin();
            bool sees = me.Camera != null && !me.Downed;
            var cam = sees ? me.Camera.transform : null;
            var at = me.transform.position;
            foreach (var d in Detector.Stirred)
            {
                if (!sees) break;
                float a = UiMath.ArcAwareness(d.AwarenessOf(me.ClientId), d.IsScanning);
                if (a < DetectionArcMin) continue;
                var to = d.Position - at;
                if (Mathf.Abs(to.y) > 2.5f || new Vector2(to.x, to.z).magnitude > DetectionArcRange) continue;
                float angle = UiMath.ScreenAngle(cam.position, cam.forward, d.Position);
                var was = m_Shown.TryGetValue(d, out var s) ? s : new Shown { Angle = angle };
                was.Angle = Mathf.LerpAngle(was.Angle, angle, 1f - Mathf.Exp(-ArcFollow * dt));
                was.Alpha = Mathf.MoveTowards(was.Alpha, 1f, ArcFade * dt);
                was.Level = Mathf.MoveTowards(was.Level, a, 2f * dt);
                was.Detected = a >= 0.99f;
                m_Shown[d] = was;
            }
            // those that stopped noticing (or the player who went down) fade out where they were
            m_Gone.Clear();
            foreach (var pair in m_Shown)
            {
                var s = pair.Value;
                bool live = sees && pair.Key != null && pair.Key.IsSpawned
                    && UiMath.ArcAwareness(pair.Key.AwarenessOf(me.ClientId), pair.Key.IsScanning) >= DetectionArcMin;
                if (!live) s.Alpha = Mathf.MoveTowards(s.Alpha, 0f, ArcFade * dt);
                if (s.Alpha <= 0f) { m_Gone.Add(pair.Key); continue; }
                m_Shown[pair.Key] = s;
                var color = s.Detected
                    ? UiPalette.Danger.A(0.8f + 0.15f * Mathf.Sin(now * 6f))
                    : Color.Lerp(UiPalette.MarkYellow.A(0.45f), UiPalette.MarkOrange.A(0.9f), s.Level);
                color.a *= s.Alpha;
                float span = Mathf.Lerp(ArcSpan, ArcSpanFull, s.Level);
                m_Arcs.Next().Set(s.Angle, ArcRadius + (1f - s.Level) * ArcRadiusLow, span, ArcThickness, color);
            }
            foreach (var d in m_Gone) m_Shown.Remove(d);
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
                foreach (var d in Detector.Stirred)
                {
                    float mine = d.IsHacked ? 0f : d.AwarenessOf(me.ClientId);
                    bool bar = UiMath.ShowSuspicionBar(mine, d.IsChasing, d.IsScanning);
                    int icon = d.IsHacked ? 0 : UiMath.StateIcon(d.Awareness, d.IsInvestigating || d.IsScanning, d.IsChasing);
                    if (icon == 0 && !bar) continue;
                    // the mark hangs straight over the robot (or its point): farther than the range on the floor, it is out of
                    // range whatever its height — its body's renderers are not walked for it
                    if (FlatMath.SqrDistance(d.Position, camPos) > CullRange * CullRange
                        && (d is not RobotController || FlatMath.SqrDistance(d.transform.position, camPos) > CullRange * CullRange)) continue;
                    var top = MarkAt(d);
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
