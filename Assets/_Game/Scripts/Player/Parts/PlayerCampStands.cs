using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>
    /// The camp's stands, the owner's side (Docs/Metaprogression.md, M4): E at a built crew room's rig or Supplies (the dispenser) opens its
    /// sheet here (UI.CampPickScreen) — the classes or the start items, the closed ones as question marks; a pick goes to
    /// the server (<see cref="IPlayerLink.SendLoadout"/>), which checks it (<see cref="GameManager.CampPickAllowed"/>). The
    /// picks stay with the player; the server puts them into the backpack when the car leaves the camp.
    /// </summary>
    public sealed class PlayerCampStands
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        readonly PlayerController m_Player;

        internal PlayerCampStands(PlayerController owner)
        {
            m_Player = owner;
        }

        bool m_CampOpenedNow;

        /// <summary>Owner: E at a stand — its sheet opens.</summary>
        internal void OpenCamp(CampStand stand) => m_Player.AtCamp = stand;

        /// <summary>Owner, every frame: the sheet closes on E or Tab again, the menu, a fall, a seat, or walking away from the stand.</summary>
        internal void UpdateCamp(bool menu)
        {
            if (m_Player.AtCamp == null) { m_CampOpenedNow = false; m_Player.AtCamp = null; return; }
            bool shut = menu || m_Player.Downed || !InRun || !View.InCamp || m_Player.SeatIndex >= 0
                        || !ServerReach.WithinFlat(m_Player.transform.position, m_Player.AtCamp.Point, m_Player.AtCamp.Reach + CampStand.PickSlack);
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (m_CampOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            m_CampOpenedNow = true;
            if (!shut) return;
            CloseCamp();
            if (pressed) m_Player.UseActions.UseWaitRelease = true; // (the press that shut it does not open it again)
        }

        /// <summary>Owner: the sheet's own close button, or the stand is gone.</summary>
        public void CloseCamp()
        {
            m_Player.AtCamp = null;
            m_CampOpenedNow = false;
        }

        /// <summary>The pick of <paramref name="building"/>'s kind this player has (a class at the crew room's rig, a start item at the storehouse).</summary>
        public int PickOf(CampBuilding building) => building == CampBuilding.Hr ? m_Player.LoadoutClass : building == CampBuilding.Storehouse ? m_Player.LoadoutItem : MetaRules.NoPick;

        /// <summary>Owner: pick <paramref name="pick"/> at the open stand (<see cref="MetaRules.NoPick"/>, or the one picked again: take nothing).</summary>
        public void RequestCampPick(CampBuilding building, int pick)
        {
            if (pick == PickOf(building)) pick = MetaRules.NoPick;
            int cls = building == CampBuilding.Hr ? pick : m_Player.LoadoutClass;
            int item = building == CampBuilding.Storehouse ? pick : m_Player.LoadoutItem;
            m_Player.Link.SendLoadout((byte)MetaRules.PackPick(cls), (byte)MetaRules.PackPick(item), false);
        }
    }
}
