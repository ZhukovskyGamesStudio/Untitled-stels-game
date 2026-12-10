using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Vehicles;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The backpack at the garage's car upgrade bench: the request, the things a recipe uses up.
    /// </summary>
    public sealed class InventoryUpgrades
    {
        // what it takes from the run (null with no game)
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;

        readonly PlayerInventory m_Inv;

        internal InventoryUpgrades(PlayerInventory owner)
        {
            m_Inv = owner;
        }

        /// <summary>Owner: ask the server to raise a car upgrade one level (it checks the bench, the level and the recipe).</summary>
        public void RequestCarUpgrade(CarUpgrade upgrade) => m_Inv.Link.RequestCarUpgrade((byte)upgrade);

        /// <summary>Server: these things are used up (indices of the backpack, each once).</summary>
        public bool UseUpServer(List<int> indices)
        {
            if (indices == null || indices.Count == 0) return false;
            foreach (int i in indices)
                if (i < 0 || i >= m_Inv.Backpack.Entries.Count) return false;
            var sorted = new List<int>(indices);
            sorted.Sort();
            for (int k = sorted.Count - 1; k >= 0; k--) m_Inv.Backpack.Entries.RemoveAt(sorted[k]);
            m_Inv.Backpack.Changed();
            return true;
        }

        /// <summary>Server: the owner's request to raise a car upgrade.</summary>
        public void CarUpgradeServer(byte upgrade)
        {
            if (m_Inv.CanAct && upgrade < CarUpgrades.Count) UpgradeBench?.CarUpgradeServer(m_Inv.Player, (CarUpgrade)upgrade);
        }
    }
}
