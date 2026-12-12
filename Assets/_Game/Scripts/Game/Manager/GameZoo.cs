using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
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
    public sealed class GameZoo
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameZoo(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>What this peer did about the zoo of the house it stands in: gone with the house.</summary>
        sealed class HouseZoo
        {
            public int Seen = -1, Visit = -1;
            public IEnumerator<bool> Restyle, Bake;
            public bool Populated;
        }

        readonly Scoped<HouseZoo> m_House = new(Scope.House, () => new HouseZoo());

        int ZooVisit()
        {
            int visit = -1;
            foreach (int key in m_Game.OpenedKeys)
                if (OpenKeys.KindOf(key) == OpenKind.Zoo) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the zoo goes up by the house (if it does not stand yet) and everyone is sent to it.</summary>
        public void ZooServer()
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            TheCar?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Game.OpenedKeys.Add(OpenKeys.Zoo(ZooVisit() + 1));
            m_Game.OpenedVersion++;
        }

        /// <summary>Every peer, every frame: the zoo built once its key is here; the local player sent there on each new visit; the server fills the pens.</summary>
        internal void UpdateZoo()
        {
            var h = m_House.Value;
            if (h.Restyle != null && !h.Restyle.MoveNext()) h.Restyle = null;
            if (h.Bake != null && !h.Bake.MoveNext())
            {
                h.Bake = null;
                PopulateZooServer();
            }
            var root = ActiveLevel.Root;
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedVersion == h.Seen) return;
            bool first = h.Seen < 0; // the keys as this peer first sees them with this house (a reconnect: no trip)
            h.Seen = m_Game.OpenedVersion;
            int visit = ZooVisit();
            if (first) h.Visit = visit;
            if (visit < 0) return;
            if (layout.Pens.Count == 0)
            {
                CheatPlatforms.AddZoo(m_Game.Art, layout, root);
                h.Restyle = VisualStyles.ReapplySteps().GetEnumerator();
                // the pens' floors into the navmesh (the server's alone), then the robots
                if (m_Game.IsServerSide && root.TryGetComponent<NavMeshSurface>(out var surface)) h.Bake = GameWalls.Rebake(surface);
            }
            if (visit == h.Visit) return;
            h.Visit = visit;
            var me = LocalPlayer;
            if (me == null) return;
            int count = layout.Pens.Count;
            me.Placement.TeleportOwner(RobotZoo.Arrival(RobotZoo.Origin(layout.Floors, count), (int)(me.ClientId % 64), count), Quaternion.identity);
        }

        /// <summary>Server: one robot of every kind into its pen (once per house: a second visit finds them as they were left).</summary>
        void PopulateZooServer()
        {
            var layout = ActiveLevel.Layout;
            if (!m_Game.IsServerSide || m_House.Value.Populated || layout == null || layout.Pens.Count == 0) return;
            m_House.Value.Populated = true;
            var kinds = RobotZoo.Kinds();
            for (int i = 0; i < kinds.Count && i < layout.Pens.Count; i++)
            {
                var pose = RobotZoo.Spot(kinds[i], layout.Pens[i]);
                var at = pose.position + Vector3.up * layout.PensY;
                bool hangs = pose.position.y > 0.01f;
                if (!hangs && NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas)) at = hit.position;
                m_Game.SpawnRobotServer(kinds[i], at, pose.rotation);
            }
            Debug.Log($"[Game] Robot zoo: {Mathf.Min(kinds.Count, layout.Pens.Count)} pens filled");
        }
    }
}
