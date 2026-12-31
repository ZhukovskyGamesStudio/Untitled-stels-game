using System.Collections.Generic;
using Stealth.Game;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.UI
{
    /// <summary>
    /// The ways on in the sewer (on the prefab Level/Sewer): opens as many tunnels as the route has ways from here and fills
    /// the panel over each one — short: the kind of house it leads to and the fuel the way costs, the countdown once the
    /// car stands in that tunnel. A panel comes up fully when you look at its tunnel. Presenter only: the vote itself is decided by the server from where players stand.
    /// </summary>
    public class SewerRoute : MonoBehaviour
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static RunMap Route => Run.Route;
        static IRunView View => Run.View;
        static RouteVotes Votes => Run.Votes;

        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;

        [Tooltip("Panels come up fully when the view is within this angle of them.")]
        [SerializeField] internal float LookAngle = 28f;

        SewerLocation m_Sewer;

        /// <summary>A tunnel's panel words as last made, with what they were made from: made again only when one of those changes.</summary>
        sealed class SignTexts
        {
            public readonly LabelCache Title = new(), Status = new();
            public readonly List<(ulong client, string nick)> Voters = new();
            public string VoterLine = "";
        }

        SignTexts[] m_Signs = System.Array.Empty<SignTexts>();
        readonly List<(ulong client, string nick)> m_Voters = new();

        void Awake() => m_Sewer = GetComponent<SewerLocation>();

        static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("SewerRoute.Update");
        void Update()
        {
            using var frameMark = s_UpdateMark.Auto();
            var gm = View;
            if (!InRun || Route == null || m_Sewer == null) return;
            var options = View.RouteOptions;
            m_Sewer.ShowWays(options.Count);
            var me = LocalPlayer;
            var cam = me != null && me.Camera != null ? me.Camera.transform : null;
            for (int tunnel = 0; tunnel < m_Sewer.Branches.Length; tunnel++)
            {
                int way = SewerBranches.WayOf(tunnel, options.Count);
                var sign = m_Sewer.Branches[tunnel].Sign as RouteSignView;
                if (way < 0 || sign == null) continue;
                int lane = options[way];
                var node = Route.Node(View.Level.Index + 1, lane);
                sign.ShowIcons(node.Kind);
                if (m_Signs.Length != m_Sewer.Branches.Length)
                {
                    m_Signs = new SignTexts[m_Sewer.Branches.Length];
                    for (int i = 0; i < m_Signs.Length; i++) m_Signs[i] = new SignTexts();
                }
                var texts = m_Signs[tunnel];

                // who stands in this way (their names in their colours): the line is made again only when they change
                m_Voters.Clear();
                foreach (var p in PlayerController.All)
                    if (Votes.All.TryGetValue(p.ClientId, out int l) && l == lane)
                        m_Voters.Add((p.ClientId, p.Nick));
                if (!SameVoters(m_Voters, texts.Voters))
                {
                    texts.Voters.Clear();
                    texts.Voters.AddRange(m_Voters);
                    string line = "";
                    foreach (var (client, nick) in m_Voters)
                        line += (line.Length > 0 ? ", " : "") +
                                $"<color=#{ColorUtility.ToHtmlStringRGB(UiPalette.InkOf(PlayerLooks.TeamColor(PlayerController.SlotOf(client))))}>{nick}</color>";
                    texts.VoterLine = line;
                    texts.Status.Track(-1); // (the line in the status changed)
                }
                string voters = texts.VoterLine;
                bool going = gm.GoAt > 0 && View.ChosenLane == lane;
                bool waiting = !going && View.ChosenLane == lane; // chosen: the car waits for everyone to get in
                int cost = waiting || View.Quota > 0 ? gm.CostOf(lane) : 0; // (worked out only where it is shown)
                string status;
                if (going)
                {
                    int seconds = Mathf.CeilToInt(Mathf.Max(0f, (float)(gm.GoAt - Session.ServerTime)));
                    status = texts.Status.Track(1, seconds) ? texts.Status.Keep(Loc.F("route.going", seconds)) : texts.Status.Text;
                }
                else if (waiting)
                {
                    int collected = View.Collected;
                    status = texts.Status.Track(2, ((long)collected << 32) | (uint)cost)
                        ? texts.Status.Keep(collected < cost ? Loc.F("banner.fuel_short", collected, cost) : Loc.T("route.board")) : texts.Status.Text;
                }
                else status = voters.Length > 0 ? texts.Status.Track(3) ? texts.Status.Keep(Loc.F("route.here", voters)) : texts.Status.Text : "";
                string title = texts.Title.Track((long)node.Kind) ? texts.Title.Keep(RouteNode.KindName(node.Kind)) : texts.Title.Text;
                sign.Show(title, View.Quota > 0 ? cost : 0, status); // every way costs its own fuel
                sign.Frame.color = going || waiting ? UiPalette.MarkOrange : voters.Length > 0 ? UiPalette.MarkBlue : UiPalette.PaperShade;

                // Fully visible when looked at, otherwise only a hint of it.
                float target = 0.6f;
                if (cam != null)
                {
                    var to = sign.transform.position - cam.position;
                    if (Vector3.Angle(cam.forward, to) < LookAngle && to.magnitude < 26f) target = 1f;
                }
                if (going || waiting || voters.Length > 0) target = 1f;
                sign.Group.alpha = Mathf.MoveTowards(sign.Group.alpha, target, Time.deltaTime * 3f);
            }
        }

        static bool SameVoters(List<(ulong client, string nick)> a, List<(ulong client, string nick)> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].client != b[i].client || !string.Equals(a[i].nick, b[i].nick)) return false;
            return true;
        }
    }
}
