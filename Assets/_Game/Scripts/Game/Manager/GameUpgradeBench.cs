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
    /// The car's upgrades (server-decided, replicated by the network twin): the garage's upgrade bench
    /// (<see cref="Workbench"/>) raises them one level at a time for the things of the run's recipe
    /// (<see cref="CarUpgradeServer"/>, <see cref="UpgradeBook"/>); the engine cuts every drive's fuel (<see cref="CostOf"/>),
    /// Linus's backpack grows his box (<see cref="TeamStash.SetSize"/>), the trunk's shelves
    /// and the kennel show on the car (Vehicles.CarUpgradeLook). A new run: all back to nothing.
    /// </summary>
    public sealed class GameUpgradeBench
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;
        static Workbench TheWorkbench => Workbench.Active;

        readonly GameManager m_Game;

        internal GameUpgradeBench(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>The crate of this number, or null (no such crate).</summary>
        public TeamStash Crate(int crate) => crate >= 0 && crate < m_Game.Crates.Length ? m_Game.Crates[crate] : null;

        /// <summary>The crate of this number stands in the car's stack (the trunk's level).</summary>
        public bool CrateFitted(int crate) => CarCrates.Fitted(crate, m_Game.Upgrades.Level(CarUpgrade.Trunk));

        /// <summary>
        /// Whether a player at <paramref name="position"/> can reach the car's crate <paramref name="crate"/> (and it stands in
        /// the stack): at the stack or at the workbench, whose panel shows the crates too.
        /// </summary>
        public bool AtCrate(Vector3 position, int crate)
        {
            var car = TheCar;
            if (!CrateFitted(crate) || car == null) return false;
            bool Near(Interactable at) => at != null && ServerReach.WithinFlat(position, at.Point, at.Reach + 0.6f) && Mathf.Abs(position.y - at.Point.y) < 2.4f;
            return Near(car.Crates) || Near(car.Bench);
        }

        internal static CarUpgradeSettings UpgradeSettings => Tuning.Run.Upgrades;

        /// <summary>This run's upgrade recipes (every peer makes the same from the run's seed).</summary>
        public CarUpgradeBook UpgradeBook => CarUpgradeBook.Use(m_Game.Level.RunSeed, UpgradeSettings, Tuning.Items.Crafting);

        /// <summary>Peers: the server's levels; the storage robot's box follows the kennel.</summary>
        public void ApplyUpgrades(uint packed)
        {
            m_Game.Upgrades.Apply(packed);
            FitStash();
        }

        /// <summary>The storage robot's box: as big as its backpack's level gives.</summary>
        internal void FitStash()
        {
            var size = CarUpgrades.StashSize(m_Game.Upgrades.Level(CarUpgrade.Kennel), UpgradeSettings);
            m_Game.Stash.SetSize(size.x, size.y);
        }

        /// <summary>Whether a player at <paramref name="position"/> can work at the garage's upgrade bench.</summary>
        public bool AtUpgradeBench(Vector3 position)
        {
            var bench = TheWorkbench;
            return bench != null && m_Game.Phase == RunPhase.Playing && ServerReach.WithinFlat(position, bench.Point, bench.Reach + 0.6f)
                   && Mathf.Abs(position.y - bench.Point.y) < 2.2f;
        }

        readonly List<int> m_Carried = new(), m_Take = new();

        /// <summary>
        /// Server: a player at the upgrade bench raises an upgrade one level — if it has one more, and their backpack holds
        /// every thing of its recipe (those are taken).
        /// </summary>
        public void CarUpgradeServer(PlayerController player, CarUpgrade upgrade)
        {
            if (player == null || player.Downed || !AtUpgradeBench(player.transform.position) || !m_Game.Upgrades.CanRaise(upgrade)) return;
            var inv = player.GetComponent<PlayerInventory>();
            int next = m_Game.Upgrades.Level(upgrade) + 1;
            var recipe = UpgradeBook.Recipe(upgrade, next);
            if (inv == null || recipe == null) return;
            inv.Backpack.CarriedForRecipe(m_Carried);
            if (!CarUpgrades.Gather(m_Carried, recipe, m_Take) || !inv.Upgrades.UseUpServer(m_Take)) return;
            m_Game.Upgrades.Raise(upgrade);
            FitStash();
            if (upgrade == CarUpgrade.Teleport) m_Game.CarExtras.FillTeleport(); // (it comes charged)
            m_Game.Stats.NoteServer(player, StatKind.Pickups);
            m_Game.Banner(Loc.Pack("banner.car_upgraded", player.Nick, "@" + GameManager.UpgradeKey(upgrade), next));
            m_Game.Features.SoundServer(Audio.GameSound.Craft, player.transform.position + Vector3.up, player); // (every peer hears it)
        }

        /// <summary>Server: a new run — no upgrades, the storage robot's box back to its own size.</summary>
        internal void ClearUpgradesServer()
        {
            m_Game.Upgrades.Clear();
            foreach (var crate in m_Game.Crates) crate.Clear(); // (the crates went with the trunk)
            FitStash();
            m_Game.CarExtras.FillTeleport();
            m_Game.CarExtras.ClearRadioServer();
        }

        /// <summary>Server: Linus rides in the arriving car — he is spawned asleep in its trunk once it stops (<see cref="ReleaseMuleServer"/>).</summary>
        internal bool MuleInKennel;

        /// <summary>Server: the car stopped in the basement — Linus, asleep in its trunk, is there.</summary>
        internal void ReleaseMuleServer()
        {
            if (!MuleInKennel) return;
            MuleInKennel = false;
            var layout = ActiveLevel.Layout;
            if (layout != null) m_Game.Sewer.SpawnStorageBotServer(layout);
        }
    }
}
