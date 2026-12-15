using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The nurse's ward of the cheat panel (<see cref="NurseWard"/>), kept the way the robot zoo is (<see cref="GameZoo"/>):
    /// the server keeps a key with the opened things (the visit's number in it); every peer builds the platform and its
    /// room by the standing house when the key arrives (<see cref="CheatPlatforms.AddWard"/>) and sends its own player to
    /// the walk on each new visit; the server bakes the navmesh again (the room's floor is new) and then puts a nurse
    /// into the room. A new house takes it all away.
    /// </summary>
    public sealed class GameWard
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameWard(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>What this peer did about the ward of the house it stands in: gone with the house.</summary>
        sealed class HouseWard
        {
            public int Seen = -1, Visit = -1;
            public IEnumerator<bool> Restyle, Bake;
            public bool Populated;
        }

        readonly Scoped<HouseWard> m_House = new(Scope.House, () => new HouseWard());

        int WardVisit()
        {
            int visit = -1;
            foreach (int key in m_Game.OpenedKeys)
                if (OpenKeys.KindOf(key) == OpenKind.Ward) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the ward goes up by the house (if it does not stand yet) and everyone is sent to its walk.</summary>
        public void WardServer()
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            TheCar?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Game.OpenedKeys.Add(OpenKeys.Ward(WardVisit() + 1));
            m_Game.OpenedVersion++;
        }

        /// <summary>Every peer, every frame: the ward built once its key is here; the local player sent there on each new visit; the server puts the nurse in.</summary>
        internal void UpdateWard()
        {
            var h = m_House.Value;
            if (h.Restyle != null && !h.Restyle.MoveNext()) h.Restyle = null;
            if (h.Bake != null && !h.Bake.MoveNext())
            {
                h.Bake = null;
                PopulateWardServer();
            }
            var root = ActiveLevel.Root;
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedVersion == h.Seen) return;
            bool first = h.Seen < 0; // the keys as this peer first sees them with this house (a reconnect: no trip)
            h.Seen = m_Game.OpenedVersion;
            int visit = WardVisit();
            if (first) h.Visit = visit;
            if (visit < 0) return;
            if (layout.Ward.width <= 0f)
            {
                // the bed is a themed piece: loaded now if this house has none, with the house's own list (LoadSteps
                // replaces what is wanted: the bed alone would let the house's pieces go at the next release)
                var kinds = new HashSet<PropKind>(HouseManifest.PropKinds(layout));
                kinds.UnionWith(NurseWard.Furniture);
                foreach (var _ in m_Game.Art.LoadSteps(kinds, false)) { }
                CheatPlatforms.AddWard(m_Game.Art, layout, root);
                h.Restyle = VisualStyles.ReapplySteps().GetEnumerator(); // the style on the new pieces
                // the room's floor into the navmesh (the server's alone), then the nurse
                if (m_Game.IsServerSide && root.TryGetComponent<NavMeshSurface>(out var surface)) h.Bake = GameWalls.Rebake(surface);
            }
            if (visit == h.Visit) return;
            h.Visit = visit;
            var me = LocalPlayer;
            if (me == null) return;
            me.Placement.TeleportOwner(NurseWard.Arrival(NurseWard.Origin(layout.Floors), (int)(me.ClientId % 64)), Quaternion.identity);
        }

        /// <summary>Server: the nurse into her room (once per house: a second visit finds her as she was left).</summary>
        void PopulateWardServer()
        {
            var layout = ActiveLevel.Layout;
            if (!m_Game.IsServerSide || m_House.Value.Populated || layout == null || layout.Ward.width <= 0f) return;
            m_House.Value.Populated = true;
            var pose = NurseWard.Nurse(layout.Ward, layout.WardY);
            var at = pose.position;
            if (NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
            m_Game.SpawnRobotServer(RobotKind.Nurse, at, pose.rotation);
            Debug.Log("[Game] Nurse's ward: the nurse is in");
        }
    }
}
