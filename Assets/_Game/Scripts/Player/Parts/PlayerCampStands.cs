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
    /// The camp's stands, the owner's side (Docs/Metaprogression.md, M4): E at a built HR tent or food storehouse opens its
    /// sheet here (UI.CampPickScreen) — the classes or the start items, the closed ones as question marks; a pick goes to
    /// the server (<see cref="IPlayerLink.SendLoadout"/>), which checks it (<see cref="GameManager.CampPickAllowed"/>). The
    /// picks stay with the player; the server puts them into the backpack when the car leaves the camp.
    /// </summary>
    public sealed class PlayerCampStands
    {
        readonly PlayerController m_Player;

        internal PlayerCampStands(PlayerController owner)
        {
            m_Player = owner;
        }

        internal bool CampOpenedNow;

        /// <summary>Owner: E at a stand — its sheet opens.</summary>
        internal void OpenCamp(CampStand stand) => m_Player.AtCamp = stand;

        /// <summary>Owner, every frame: the sheet closes on E or Tab again, the menu, a fall, a seat, or walking away from the stand.</summary>
        internal void UpdateCamp(bool menu)
        {
            if (m_Player.AtCamp == null) { CampOpenedNow = false; m_Player.AtCamp = null; return; }
            var gm = GameManager.Instance;
            bool shut = menu || m_Player.Downed || gm == null || !gm.InCamp || m_Player.SeatIndex >= 0
                        || !ServerReach.WithinFlat(m_Player.transform.position, m_Player.AtCamp.Point, m_Player.AtCamp.Reach + 0.6f);
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (CampOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            CampOpenedNow = true;
            if (!shut) return;
            m_Player.CloseCamp();
            if (pressed) m_Player.UseActions.UseWaitRelease = true; // (the press that shut it does not open it again)
        }
    }
}
