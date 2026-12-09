using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The robot zoo of the cheat panel (<see cref="RobotZoo"/>): the server keeps a key with the opened things (the
    /// visit's number in it); every peer builds the platform and its pens by the standing house when the key arrives
    /// (<see cref="CheatPlatforms.AddZoo"/>) and sends its own player there on each new visit; the server bakes the navmesh
    /// again (the pens' floors are new) and then puts one robot of every kind into its pen. A new house takes it all away.
    /// </summary>
    public partial class GameManager
    {
        GameObject m_ZooRoot;
        int m_ZooSeen = -1, m_ZooVisit = -1;
        IEnumerator<bool> m_ZooRestyle, m_ZooBake;
        bool m_ZooPopulated;

        int ZooVisit()
        {
            int visit = -1;
            foreach (int key in m_Opened)
                if (OpenKeys.KindOf(key) == OpenKind.Zoo) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the zoo goes up by the house (if it does not stand yet) and everyone is sent to it.</summary>
        public void ZooServer()
        {
            if (!m_IsServer || Phase != RunPhase.Playing || DriveUntil > 0 || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            Vehicles.Car.Active?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Opened.Add(OpenKeys.Zoo(ZooVisit() + 1));
            OpenedVersion++;
        }

        /// <summary>Every peer, every frame: the zoo built once its key is here; the local player sent there on each new visit; the server fills the pens.</summary>
        void UpdateZoo()
        {
            if (m_ZooRestyle != null && !m_ZooRestyle.MoveNext()) m_ZooRestyle = null;
            if (m_ZooBake != null && !m_ZooBake.MoveNext())
            {
                m_ZooBake = null;
                PopulateZooServer();
            }
            if (ActiveLevel.Root != m_ZooRoot) { m_ZooRoot = ActiveLevel.Root; m_ZooSeen = -1; m_ZooRestyle = null; m_ZooBake = null; m_ZooPopulated = false; }
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || m_ZooRoot == null || layout == null || layout.Seed != Level.Seed || OpenedVersion == m_ZooSeen) return;
            bool first = m_ZooSeen < 0; // the keys as this peer first sees them with this house (a reconnect: no trip)
            m_ZooSeen = OpenedVersion;
            int visit = ZooVisit();
            if (first) m_ZooVisit = visit;
            if (visit < 0) return;
            if (layout.Pens.Count == 0)
            {
                CheatPlatforms.AddZoo(Art, layout, m_ZooRoot);
                m_ZooRestyle = VisualStyles.ReapplySteps().GetEnumerator();
                // the pens' floors into the navmesh (the server's alone), then the robots
                if (m_IsServer && m_ZooRoot.TryGetComponent<NavMeshSurface>(out var surface)) m_ZooBake = Rebake(surface);
            }
            if (visit == m_ZooVisit) return;
            m_ZooVisit = visit;
            var me = PlayerController.Local;
            if (me == null) return;
            int count = layout.Pens.Count;
            me.Placement.TeleportOwner(RobotZoo.Arrival(RobotZoo.Origin(layout.Floors, count), (int)(me.ClientId % 64), count), Quaternion.identity);
        }

        /// <summary>Server: one robot of every kind into its pen (once per house: a second visit finds them as they were left).</summary>
        void PopulateZooServer()
        {
            var layout = ActiveLevel.Layout;
            if (!m_IsServer || m_ZooPopulated || layout == null || layout.Pens.Count == 0) return;
            m_ZooPopulated = true;
            var kinds = RobotZoo.Kinds();
            for (int i = 0; i < kinds.Count && i < layout.Pens.Count; i++)
            {
                var pose = RobotZoo.Spot(kinds[i], layout.Pens[i]);
                var at = pose.position + Vector3.up * layout.PensY;
                bool hangs = pose.position.y > 0.01f;
                if (!hangs && NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
                SpawnRobotServer(kinds[i], at, pose.rotation);
            }
            Debug.Log($"[Game] Robot zoo: {Mathf.Min(kinds.Count, layout.Pens.Count)} pens filled");
        }
    }
}
