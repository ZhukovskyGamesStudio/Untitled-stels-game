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
    /// The player: what the things made at the car's workbench do (<see cref="CraftedRules"/>) — the jump boots and the gas
    /// mask while carried, the double espresso's ram, the upgraded screwdriver at a device, the hammer's hole in the floor and
    /// its tired arms, the robot sensor put down on the floor (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerCraftedGear
    {
        // what it takes from the run (null with no game)
        static GameCrafting Crafting => Run.Crafting;
        static GameUpgradeBench UpgradeBench => Run.UpgradeBench;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;

        readonly PlayerController m_Player;

        internal PlayerCraftedGear(PlayerController owner)
        {
            m_Player = owner;
        }

        /// <summary>The house (its seed) this player used a hammer in — their arms are tired there.</summary>
        internal int HammeredIn = int.MinValue;

        internal bool TiredReplicated;

        static CraftedSettings Crafted => Tuning.Items.Crafted;

        bool m_BenchOpenedNow;

        /// <summary>Owner, every frame: the bench (or the crates' stack) closes when it should.</summary>
        internal void UpdateBench(bool menu)
        {
            if (!m_Player.AtBench && !m_Player.AtCrates) { m_BenchOpenedNow = false; return; }
            var at = m_Player.transform.position;
            bool inReach = InRun && (m_Player.AtBench ? Crafting.AtBench(at) : UpgradeBench.AtCrate(at, 0));
            bool shut = menu || m_Player.Downed || !inReach || m_Player.SeatIndex >= 0 || m_Player.UsingTerminal != null;
            // (the press that opened it is not the press that shuts it)
            bool pressed = Controls.Pressed(GameAction.Interact);
            if (m_BenchOpenedNow && (pressed || Controls.Pressed(GameAction.Hands))) shut = true;
            m_BenchOpenedNow = true;
            if (!shut) return;
            m_Player.AtBench = m_Player.AtCrates = false;
            m_BenchOpenedNow = false;
            if (pressed) m_Player.UseActions.UseWaitRelease = true; // (the press that shut it does not open it again)
        }

        /// <summary>Server, the hand key on a double espresso: the coffee's speed, and robots fall when run into.</summary>
        internal bool DrinkEspressoServer(PlayerInventory inv)
        {
            if (!inv.TakeHeldServer(ItemCatalog.Espresso)) return true;
            double now = Session.ServerTime;
            m_Player.CoffeeUntil = System.Math.Max(m_Player.CoffeeUntil, now) + PlayerLoadout.Gear.CoffeeSeconds;
            m_Player.RamUntil = System.Math.Max(m_Player.RamUntil, now) + PlayerLoadout.Gear.CoffeeSeconds;
            return true;
        }

        (int version, int count) m_WornFor = (-1, -1);
        bool m_JumpBoots, m_GasMask;

        /// <summary>Owner, every frame: the jump boots and the gas mask work while they are worn (the feet's and the head's slots).</summary>
        internal void UpdateCrafted()
        {
            var inv = m_Player.Inventory;
            if (inv != null && inv.Stamp != m_WornFor)
            {
                // (every frame: the backpack is asked again only when it changed)
                m_WornFor = inv.Stamp;
                m_JumpBoots = inv.Backpack.WearsExactly(ItemCatalog.JumpBoots);
                m_GasMask = inv.Backpack.WearsExactly(ItemCatalog.GasMask);
            }
            bool boots = inv != null && m_JumpBoots;
            m_Player.Motor.JumpHeightOverride = boots ? CraftedRules.JumpHeight(0f, true, Crafted) : 0f;
            bool mask = inv != null && m_GasMask;
            m_Player.Gas.SetLimit(mask ? CraftedRules.GasLimit(m_Player.Gas.Settings.Limit, true, Crafted) : 0f);
            UpdateRam();
        }

        float m_RamSentAt = -10f;

        /// <summary>Owner: running under a double espresso into a robot — ask the server to knock it out.</summary>
        void UpdateRam()
        {
            if (!m_Player.Espresso || m_Player.Downed || m_Player.SeatIndex >= 0 || !m_Player.IsSprinting || Time.time < m_RamSentAt + 0.3f) return;
            var me = m_Player.transform.position;
            foreach (var d in Detector.Around(me + Vector3.up, Crafted.RamReach + 1f))
            {
                if (d is not RobotController || d.IsHacked) continue;
                var v = d.transform.position - me;
                if (Mathf.Abs(v.y) > 1.5f) continue;
                v.y = 0f;
                if (!CraftedRules.Rams(true, true, v.magnitude, Crafted)) continue;
                m_RamSentAt = Time.time;
                m_Player.Link.SendGear(GearAction.Ram, d, d.transform.position);
                return;
            }
        }

        /// <summary>
        /// Owner, the hand key: the hammer breaks the floor under the aim, the robot sensor is put down before the feet.
        /// False when the hand holds neither (the key does what it usually does).
        /// </summary>
        internal bool UseCraftedInHand(PlayerInventory inv)
        {
            if (inv == null) return false;
            if (inv.Backpack.HoldsExactly(ItemCatalog.Hammer))
            {
                if (!m_Player.TiredArms && FloorUnderAim(out var point)) m_Player.Link.SendGear(GearAction.Hammer, null, point);
                return true;
            }
            if (inv.Backpack.HoldsExactly(ItemCatalog.RoboSensor))
            {
                var at = m_Player.transform.position + m_Player.transform.forward * 0.6f + Vector3.up * 0.5f;
                const int mask = LevelMetrics.SolidMask;
                if (Physics.Raycast(at, Vector3.down, out var hit, 2f, mask, QueryTriggerInteraction.Ignore)) at = hit.point + Vector3.up * 0.01f;
                else at = m_Player.transform.position;
                inv.RequestDrop(inv.Backpack.HandIndex(), at, m_Player.transform.eulerAngles.y);
                return true;
            }
            return false;
        }

        /// <summary>Owner: the floor the view points at (in the hammer's reach), false if it points at none.</summary>
        bool FloorUnderAim(out Vector3 point)
        {
            point = default;
            const int mask = LevelMetrics.SolidMask;
            var ray = new Ray(m_Player.Camera.transform.position, m_Player.Camera.transform.forward);
            if (!Physics.Raycast(ray, out var hit, Crafted.HoleReach, mask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.7f) return false;
            point = hit.point;
            return true;
        }

        /// <summary>Server: a request of a thing made at the workbench — every condition is checked again here.</summary>
        public void OnGearRequest(GearAction action, Detector target, Vector3 point)
        {
            var inv = m_Player.Inventory;
            if (!InRun || inv == null || m_Player.Downed) return;
            switch (action)
            {
                case GearAction.Ram:
                    if (!m_Player.Espresso || target is not RobotController || target.IsHacked) return;
                    if (!ServerReach.WithinFlat(m_Player.transform.position, target.transform.position, Crafted.RamReach)) return;
                    if (Mathf.Abs(target.transform.position.y - m_Player.transform.position.y) > 1.5f) return;
                    Crafting.RamServer(m_Player, target, Crafted.RamStun);
                    break;
                case GearAction.Unscrew:
                    if (target == null || !CanUnscrew(inv)) return; // a robot or a device
                    if (!target.CanBeHackedFrom(m_Player.transform.position, m_Player.Interaction.HackReach + 0.5f)) return;
                    if (!target.ReachableFrom(m_Player.Hands)) return;
                    if (!Crafting.UnscrewServer(m_Player, target)) return;
                    inv.SetHeldColorServer(CraftedRules.UsedIn(View.Level.Seed));
                    break;
                case GearAction.Hammer:
                    if (m_Player.TiredArms || !inv.Backpack.HoldsExactly(ItemCatalog.Hammer)) return;
                    if (!ServerReach.Within(m_Player.Head != null ? m_Player.Head.position : m_Player.transform.position + Vector3.up * 1.6f, point, Crafted.HoleReach)) return;
                    if (!Crafting.BreakFloorServer(m_Player, point)) return;
                    HammeredIn = View.Level.Seed;
                    break;
            }
        }

        /// <summary>The upgraded screwdriver in the hand, not yet used in this house: it can take a robot or a device apart.</summary>
        public bool CanUnscrew(PlayerInventory inv)
        {
            if (inv == null || !InRun || !inv.Backpack.HoldsExactly(ItemCatalog.ProScrewdriver)) return false;
            return !CraftedRules.IsUsedIn(inv.Items[inv.Backpack.HandIndex()].Color, View.Level.Seed);
        }
    }
}
