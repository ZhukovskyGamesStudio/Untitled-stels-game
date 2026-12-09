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
        readonly PlayerController m_Player;

        internal PlayerUpgradeBench(PlayerController owner)
        {
            m_Player = owner;
        }

        internal bool UpgradesOpenedNow;

        /// <summary>Owner: the bench's screen opens (its upgrades are asked of the server).</summary>
        internal void OpenUpgrades() => m_Player.AtUpgrades = true;

        /// <summary>Owner, every frame: the screen closes when it should.</summary>
        internal void UpdateUpgrades(bool menu)
        {
            if (!m_Player.AtUpgrades) { UpgradesOpenedNow = false; return; }
            var gm = GameManager.Instance;
            bool shut = menu || m_Player.Downed || gm == null || !gm.AtUpgradeBench(m_Player.transform.position) || m_Player.SeatIndex >= 0;
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (UpgradesOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            UpgradesOpenedNow = true;
            if (!shut) return;
            m_Player.CloseUpgrades();
            if (pressed) m_Player.UseActions.UseWaitRelease = true; // (the press that shut it does not open it again)
        }
    }
}
