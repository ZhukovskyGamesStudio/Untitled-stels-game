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
    /// The furniture showroom of the cheat panel (<see cref="FurnitureShowroom"/>): the server keeps a key with the opened
    /// things (the visit's number in it); every peer builds the platform by the standing house when the key arrives
    /// (<see cref="CheatPlatforms.AddShowroom"/>), and every peer's own player goes there when a new visit's key comes. A new
    /// house takes it away with everything else.
    /// </summary>
    public sealed class GameShowroom
    {
        readonly GameManager m_Game;

        internal GameShowroom(GameManager owner)
        {
            m_Game = owner;
        }

        GameObject m_ShowroomRoot;

        int m_ShowroomSeen = -1, m_ShowroomVisit = -1;

        IEnumerator<bool> m_ShowroomRestyle;

        /// <summary>The latest visit to the showroom the keys speak of (−1: none).</summary>
        int ShowroomVisit()
        {
            int visit = -1;
            foreach (int key in m_Game.OpenedKeys)
                if (OpenKeys.KindOf(key) == OpenKind.Showroom) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the showroom goes up by the house (if it does not stand yet) and everyone is sent onto it.</summary>
        public void ShowroomServer()
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            Vehicles.Car.Active?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Game.OpenedKeys.Add(OpenKeys.Showroom(ShowroomVisit() + 1));
            m_Game.OpenedVersion++;
        }

        /// <summary>Every peer, every frame: the showroom built once its key is here; the local player sent there on each new visit.</summary>
        internal void UpdateShowroom()
        {
            if (m_ShowroomRestyle != null && !m_ShowroomRestyle.MoveNext()) m_ShowroomRestyle = null;
            bool fresh = ActiveLevel.Root != m_ShowroomRoot;
            if (fresh) { m_ShowroomRoot = ActiveLevel.Root; m_ShowroomSeen = -1; m_ShowroomRestyle = null; }
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || m_ShowroomRoot == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedVersion == m_ShowroomSeen) return;
            bool first = m_ShowroomSeen < 0; // the keys as this peer first sees them with this house (a reconnect: no trip)
            m_ShowroomSeen = m_Game.OpenedVersion;
            int visit = ShowroomVisit();
            if (first) m_ShowroomVisit = visit;
            if (visit < 0) return;
            if (layout.Showroom.width <= 0f)
            {
                // every piece the game has: the themed ones are loaded now (a superset of the house's own: nothing of it is let go)
                var kinds = FurnitureShowroom.Kinds();
                foreach (var _ in m_Game.Art.LoadSteps(kinds, false)) { }
                CheatPlatforms.AddShowroom(m_Game.Art, layout, m_ShowroomRoot);
                m_ShowroomRestyle = VisualStyles.ReapplySteps().GetEnumerator(); // the style on the new pieces
            }
            if (visit == m_ShowroomVisit) return;
            m_ShowroomVisit = visit;
            var me = PlayerController.Local;
            if (me == null) return;
            int count = ShowroomPieces(layout);
            var origin = FurnitureShowroom.Origin(layout.SizeX, layout.Floors);
            me.Placement.TeleportOwner(FurnitureShowroom.Arrival(origin, (int)(me.ClientId % 64), count), Quaternion.identity);
        }

        /// <summary>How many pieces stand in the showroom (from its platform's size: the same count every peer placed).</summary>
        static int ShowroomPieces(LevelLayout layout)
        {
            int columns = Mathf.RoundToInt((layout.Showroom.width - 2f * FurnitureShowroom.Border) / FurnitureShowroom.Step) + 1;
            int rows = Mathf.RoundToInt((layout.Showroom.height - 2f * FurnitureShowroom.Border) / FurnitureShowroom.Step) + 1;
            return columns * rows;
        }
    }
}
