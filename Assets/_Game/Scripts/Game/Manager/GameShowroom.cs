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
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static PlayerController LocalPlayer => PlayerController.Local;
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameShowroom(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>What this peer did about the showroom of the house it stands in: gone with the house.</summary>
        sealed class HouseShowroom
        {
            public int Seen = -1, Visit = -1;
            public IEnumerator<bool> Restyle;
        }

        readonly Scoped<HouseShowroom> m_House = new(Scope.House, () => new HouseShowroom());

        /// <summary>The latest visit to the showroom the keys speak of (−1: none).</summary>
        int ShowroomVisit()
        {
            int visit = -1;
            foreach (int key in m_Game.OpenedKeys.Of(OpenKind.Showroom)) visit = Mathf.Max(visit, OpenKeys.IndexOf(key));
            return visit;
        }

        /// <summary>Server, cheat: the showroom goes up by the house (if it does not stand yet) and everyone is sent onto it.</summary>
        public void ShowroomServer()
        {
            if (!m_Game.IsServerSide || m_Game.Phase != RunPhase.Playing || m_Game.DriveUntil > 0 || ActiveLevel.Layout == null || !ActiveLevel.Ready) return;
            TheCar?.ClearSeatsServer();
            foreach (var p in PlayerController.All) p.Callouts.LeaveHatchServer();
            m_Game.OpenedKeys.Add(OpenKeys.Showroom(ShowroomVisit() + 1));
        }

        /// <summary>Every peer, every frame: the showroom built once its key is here; the local player sent there on each new visit.</summary>
        internal void UpdateShowroom()
        {
            var h = m_House.Value;
            if (h.Restyle != null && !h.Restyle.MoveNext()) h.Restyle = null;
            var root = ActiveLevel.Root;
            var layout = ActiveLevel.Layout;
            if (!ActiveLevel.Ready || root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedKeys.VersionOf(OpenKind.Showroom) == h.Seen) return;
            bool first = h.Seen < 0; // the keys as this peer first sees them with this house (a reconnect: no trip)
            h.Seen = m_Game.OpenedKeys.VersionOf(OpenKind.Showroom);
            int visit = ShowroomVisit();
            if (first) h.Visit = visit;
            if (visit < 0) return;
            if (layout.Showroom.width <= 0f)
            {
                // every piece the game has: the themed ones are loaded now (a superset of the house's own: nothing of it is let go)
                var kinds = FurnitureShowroom.Kinds();
                foreach (var _ in m_Game.Art.LoadSteps(kinds, FurnitureShowroom.Looks(), false)) { }
                CheatPlatforms.AddShowroom(m_Game.Art, layout, root);
                h.Restyle = VisualStyles.ReapplySteps().GetEnumerator(); // the style on the new pieces
            }
            if (visit == h.Visit) return;
            h.Visit = visit;
            var me = LocalPlayer;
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
