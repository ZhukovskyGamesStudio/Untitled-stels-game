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
    /// The player: picking the look on joining the camp (<see cref="Choosing"/>), the starting gear — the class and the extra
    /// item (<see cref="GiveLoadoutServer"/>),
    /// the medkit and the instant coffee used from the hand, hard landings (the boots take them), the radio and the keyboard
    /// in the hand (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerLoadout
    {
        readonly PlayerController m_Player;

        internal PlayerLoadout(PlayerController owner)
        {
            m_Player = owner;
        }

        internal static GadgetSettings Gear => Tuning.Items.Gadgets;

        /// <summary>Server, the hand key on a medkit (heals to full, used up), a bandage (heals a little) or the instant coffee (drunk: faster for a while).</summary>
        internal bool UseConsumableServer(PlayerInventory inv, InventoryEntry e)
        {
            if (e.Shape == ItemCatalog.Medkit)
            {
                if (m_Player.Hp >= HealthState.MaxHp || !inv.TakeHeldServer(ItemCatalog.Medkit)) return true;
                m_Player.HealServer(HealthState.MaxHp - m_Player.Hp);
                GameManager.Instance?.SoundServer(Audio.GameSound.Heal, m_Player.Hands);
                return true;
            }
            if (e.Shape == ItemCatalog.Bandage)
            {
                if (m_Player.Hp >= HealthState.MaxHp || !inv.TakeHeldServer(ItemCatalog.Bandage)) return true;
                m_Player.HealServer(Mathf.Min(Gear.BandageHp, HealthState.MaxHp - m_Player.Hp));
                GameManager.Instance?.SoundServer(Audio.GameSound.Bandage, m_Player.Hands);
                return true;
            }
            if (e.Shape == ItemCatalog.Espresso) return m_Player.CraftedGear.DrinkEspressoServer(inv);
            if (e.Shape == ItemCatalog.Coffee)
            {
                if (!inv.TakeHeldServer(ItemCatalog.Coffee)) return true;
                m_Player.CoffeeUntil = System.Math.Max(m_Player.CoffeeUntil, Session.ServerTime) + Gear.CoffeeSeconds;
                GameManager.Instance?.SoundServer(Audio.GameSound.Drink, m_Player.Hands + Vector3.up * 0.3f);
                return true;
            }
            return false;
        }

        float m_LandSlow = 1f, m_LandedAt = -100f;

        /// <summary>Owner: a landing from high up slows (and from higher, hurts) — not with the boots in the backpack.</summary>
        internal void HardLanding(float impactSpeed)
        {
            if (!m_Player.IsOwner || m_Player.Downed || m_Player.SeatIndex >= 0 || m_Player.Climbing || m_Player.InHatch) return;
            float height = GearRules.FallHeight(impactSpeed, -Physics.gravity.y);
            var inv = m_Player.Inventory;
            bool boots = inv != null && inv.Backpack.Carries(ItemCatalog.Boots);
            var (slow, hurt) = GearRules.Landing(height, boots, Gear);
            if (slow >= 1f) return;
            m_LandSlow = slow;
            m_LandedAt = Time.time;
            m_Player.Motor.AddTrauma(hurt ? 0.6f : 0.3f);
            if (hurt) m_Player.Link.SendFallHurt();
        }

        internal bool ChoosingView;

        /// <summary>Owner, on the start screen: the camera stands at the campfire and looks at the figure on its seat.</summary>
        internal void ShowChoosingView()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.ChoosingCamera(m_Player, out var at, out var rotation)) return;
            ChoosingView = true;
            m_Player.Camera.transform.SetPositionAndRotation(at, rotation);
            m_Player.Camera.fieldOfView = PickingRules.Fov; // (the motor sets the player's own again once the screen is over)
        }

        /// <summary>Owner, every frame: the coffee and a hard landing scale the walk; running on coffee widens the view.</summary>
        internal void UpdateGearMotion()
        {
            float scale = GearRules.SlowNow(m_LandSlow, Time.time - m_LandedAt, Gear.FallSlowSeconds);
            if (m_Player.Caffeinated) scale *= Gear.CoffeeMoveScale;
            if (m_Player.Inventory != null && m_Player.Inventory.Backpack.Carries(ItemCatalog.Reactor)) scale *= GameManager.CampRules.PartCarrySpeed; // a reactor part is heavy
            m_Player.Motor.SpeedScale = scale * m_Player.Ailments.AilmentSpeed;
            m_Player.Rush = UI.RushRules.Strength(m_Player.Caffeinated, m_Player.Motor.HorizontalSpeed, m_Player.Motor.WalkSpeed);
            m_Player.Motor.FovBoost = m_Player.Rush * UI.RushRules.FovKick;
        }

        /// <summary>The time a frame of held-E work counts for.</summary>
        internal float WorkDt => Time.deltaTime * m_Player.WorkScale;
    }
}
