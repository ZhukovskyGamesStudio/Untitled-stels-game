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
    /// The teammates: the roster plate top right, names over heads close by, a red marker through walls on a downed one.
    /// </summary>
    public sealed class HudTeam
    {
        readonly GameHUD m_Hud;

        UiPool<TeamMarkerView> m_Markers;
        UiPool<TeamRowView> m_TeamRows;
        readonly WholeTexts m_Metres = new("hud.metres");
        // a downed teammate's marker line, one per marker shown (made again only when the name or the metres change)
        readonly List<LabelCache> m_DownLines = new();

        internal HudTeam(GameHUD hud)
        {
            m_Hud = hud;
            m_Markers = new UiPool<TeamMarkerView>(m_Hud.TeamMarkerPrefab, m_Hud.MarkerLayer);
            m_TeamRows = new UiPool<TeamRowView>(m_Hud.TeamRowPrefab, m_Hud.TeamList);
        }

        /// <summary>
        /// Teammates: the roster plate top right (the name in their colour, then hurt legs and lungs, or a word: down / in the hatch); names
        /// over heads only when close and visible; a downed teammate gets a red marker through walls so the team can come and
        /// help.
        /// </summary>
        public void ShowTeam(PlayerController me, float now)
        {
            m_TeamRows.Begin();
            m_Markers.Begin();
            int downLines = 0;
            var cam = me.Camera;
            var size = m_Hud.Size;
            foreach (var p in PlayerController.All)
            {
                if (p == me) continue;
                bool down = p.Downed;
                var row = m_TeamRows.Next();
                Ui.Set(row.Name, p.Nick, UiPalette.EtchOf(PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.ClientId))));
                string state = down ? Loc.T("hud.team.down") : p.InHatch ? Loc.T("hud.team.hatch") : "";
                Ui.Show(row.State, state.Length > 0);
                if (state.Length > 0) Ui.Set(row.State, state, down ? UiPalette.AlertText : UiPalette.Ready);
                if (row.Legs != null) Ui.Show(row.Legs, !down && TraumaRules.Has(p.Traumas, Trauma.Legs));
                if (row.Lungs != null) Ui.Show(row.Lungs, !down && TraumaRules.Has(p.Traumas, Trauma.Lungs));
                if (cam == null) continue;

                var head = p.transform.position + Vector3.up * (down ? 0.6f : p.Height + 0.25f);
                var vp = cam.WorldToViewportPoint(head);
                float dist = Vector3.Distance(cam.transform.position, head);
                if (down)
                {
                    var gui = UiMath.EdgeMarker(vp, size.x, size.y, 48f, out _);
                    var m = m_Markers.Next();
                    m.Rect.anchoredPosition = new Vector2(gui.x, size.y - gui.y);
                    Ui.Show(m.Cross, true);
                    var red = UiPalette.Danger.A(0.7f + 0.3f * Mathf.Sin(now * 6f));
                    foreach (var bar in m.CrossBars) bar.color = red;
                    m.Label.rectTransform.anchoredPosition = new Vector2(0f, -21f);
                    if (downLines == m_DownLines.Count) m_DownLines.Add(new LabelCache());
                    var line = m_DownLines[downLines++];
                    string nick = p.Nick, metres = m_Metres.Of(dist);
                    Ui.Set(m.Label, line.Track(0, 0, nick, metres) ? line.Keep($"{nick} · {metres}") : line.Text, UiPalette.Danger);
                }
                else if (vp.z > 0f && dist < 14f && !Physics.Linecast(cam.transform.position, head, Perception.SightMask, QueryTriggerInteraction.Ignore))
                {
                    var m = m_Markers.Next();
                    m.Rect.anchoredPosition = Ui.FromViewport(vp, size);
                    Ui.Show(m.Cross, false);
                    m.Label.rectTransform.anchoredPosition = new Vector2(0f, 9f);
                    Ui.Set(m.Label, p.Nick, UiPalette.OnWorld.A(Mathf.Clamp01((14f - dist) / 4f) * 0.9f));
                }
            }
            Ui.Show(m_Hud.TeamList, m_TeamRows.Used > 0); // alone: no empty card
            m_TeamRows.End();
            m_Markers.End();
        }
    }
}
