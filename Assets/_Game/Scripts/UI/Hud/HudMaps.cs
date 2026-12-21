using System.Collections.Generic;
using System.Linq;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Stealth.UI
{
    /// <summary>
    /// The maps: the tablet's minimap on the screen of the tablet in the hand, and the big whole-house map of a map terminal
    /// (one floor at a time: <see cref="PlayerController.TerminalFloor"/>) and of the test hook.
    /// </summary>
    public sealed class HudMaps
    {
        // what it takes from the run (null with no game)
        static ExplorationMap Exploration => Run.Exploration;

        readonly GameHUD m_Hud;

        /// <summary>Test hook: the whole-house map as if sitting at a map terminal (<see cref="GameHUD.SetBigMap"/>).</summary>
        internal bool Forced;

        internal HudMaps(GameHUD hud)
        {
            m_Hud = hud;
        }

        /// <summary>The whole-house map on the screen: sitting at a map terminal, or the test hook.</summary>
        public bool MapOpen(IRunView gm, PlayerController me)
        {
            if (GameMenu.IsOpen || Exploration == null) return false;
            return Forced || AtMap(me);
        }

        static bool AtMap(PlayerController me) => me != null && me.UsingTerminal != null && me.UsingTerminal.Kind == TerminalKind.Map;

        public void ShowMaps(IRunView gm, PlayerController me)
        {
            ShowTabletScreen(gm, me);
            bool open = MapOpen(gm, me);
            Ui.Show(m_Hud.BigMap, open);
            if (!open) return;
            // the whole house and everything in it: at a terminal on the floor it is flipped to, else on the player's floor
            m_Hud.BigMap.WholeHouse = true;
            m_Hud.BigMap.ViewFloor = AtMap(me) ? me.TerminalFloor : -1;
            m_Hud.BigMap.Refresh(gm, me);
        }

        /// <summary>
        /// The tablet in the hand: its minimap (what the team has seen) on the screen of the model itself, wherever the hand
        /// holds it (<see cref="PlayerController.HeldScreen"/>; the hand key raises it to the eyes).
        /// </summary>
        void ShowTabletScreen(IRunView gm, PlayerController me)
        {
            if (m_Hud.TabletScreen == null || m_Hud.TabletMap == null) return;
            bool held = me.Hand.HeldScreen(out var parent, out var box);
            bool on = held && gm.Phase == RunPhase.Playing && Exploration != null && !GameMenu.IsOpen;
            if (!on)
            {
                if (m_Hud.TabletScreen.gameObject.activeSelf) m_Hud.TabletScreen.gameObject.SetActive(false);
                if (m_Hud.TabletScreen.parent != null) m_Hud.TabletScreen.SetParent(null, false);
                return;
            }
            if (m_Hud.TabletScreen.parent != parent)
            {
                // face up on the screen face (the model lies along X, +Y up): the canvas's top towards the model's +Z
                m_Hud.TabletScreen.SetParent(parent, false);
                m_Hud.TabletScreen.localRotation = Quaternion.Euler(90f, 0f, 0f);
                m_Hud.TabletScreen.localPosition = new Vector3(box.center.x, box.max.y + 0.0008f, box.center.z);
                m_Hud.TabletScreen.sizeDelta = new Vector2(GameHUD.TabletScreenWidth, GameHUD.TabletScreenWidth * box.size.z / Mathf.Max(1e-4f, box.size.x));
                m_Hud.TabletScreen.localScale = Vector3.one * (box.size.x / GameHUD.TabletScreenWidth);
            }
            if (!m_Hud.TabletScreen.gameObject.activeSelf) m_Hud.TabletScreen.gameObject.SetActive(true);
            var tabletInv = me.Inventory;
            m_Hud.TabletMap.Upgraded = tabletInv != null && tabletInv.Backpack.HoldsExactly(ItemCatalog.ProTablet);
            m_Hud.TabletMap.Refresh(gm, me);
        }
    }
}
