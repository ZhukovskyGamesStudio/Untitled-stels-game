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
    /// The garage's car upgrade bench, the owner's side: E opens its screen here (UI.CarUpgradeScreen), the server raises the upgrades.
    /// </summary>
    public sealed class PlayerUpgradeBench
    {
        // what it takes from the run (null with no game)
        static bool InRun => Run.Active;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;

        readonly PlayerController m_Player;

        internal PlayerUpgradeBench(PlayerController owner)
        {
            m_Player = owner;
        }

        bool m_UpgradesOpenedNow;

        /// <summary>Owner: the bench's screen opens (its upgrades are asked of the server).</summary>
        internal void OpenUpgrades() => m_Player.AtUpgrades = true;

        /// <summary>Owner, every frame: the screen closes when it should.</summary>
        internal void UpdateUpgrades(bool menu)
        {
            if (!m_Player.AtUpgrades) { m_UpgradesOpenedNow = false; return; }
            bool shut = menu || m_Player.Downed || !InRun || !UpgradeBench.AtUpgradeBench(m_Player.transform.position) || m_Player.SeatIndex >= 0;
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (m_UpgradesOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            m_UpgradesOpenedNow = true;
            if (!shut) return;
            CloseUpgrades();
            if (pressed) m_Player.UseActions.UseWaitRelease = true; // (the press that shut it does not open it again)
        }

        /// <summary>Owner: the screen's own close button, or the bench is gone.</summary>
        public void CloseUpgrades()
        {
            m_Player.AtUpgrades = false;
            m_UpgradesOpenedNow = false;
        }
    }
}
