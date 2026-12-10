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

        void Awake() => m_Sewer = GetComponent<SewerLocation>();

        void Update()
        {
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

                string voters = "";
                foreach (var p in PlayerController.All)
                    if (Votes.All.TryGetValue(p.ClientId, out int l) && l == lane)
                        voters += (voters.Length > 0 ? ", " : "") +
                                  $"<color=#{ColorUtility.ToHtmlStringRGB(UiPalette.InkOf(PlayerLooks.TeamColor(PlayerLooks.SlotOf(p.ClientId))))}>{p.Nick}</color>";
                bool going = gm.GoAt > 0 && View.ChosenLane == lane;
                bool waiting = !going && View.ChosenLane == lane; // chosen: the car waits for everyone to get in
                string status = going ? Loc.F("route.going", Mathf.CeilToInt(Mathf.Max(0f, (float)(gm.GoAt - Session.ServerTime))))
                    : waiting ? (View.Collected < gm.CostOf(lane) ? Loc.F("banner.fuel_short", View.Collected, gm.CostOf(lane)) : Loc.T("route.board"))
                    : voters.Length > 0 ? Loc.F("route.here", voters) : "";
                sign.Show(RouteNode.KindName(node.Kind), View.Quota > 0 ? gm.CostOf(lane) : 0, status); // every way costs its own fuel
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
    }
}
