using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player: picking the look on joining the camp (<see cref="Choosing"/>), the starting gear — the class and the extra
    /// item (<see cref="GiveLoadoutServer"/>),
    /// the medkit and the instant coffee used from the hand, hard landings (the boots take them), the radio and the keyboard
    /// in the hand (see <see cref="PlayerController"/>).
    /// </summary>
    public partial class PlayerController
    {
        /// <summary>The class picked at the camp's HR tent (index in <see cref="ItemCatalog.ClassTools"/>; <see cref="MetaRules.NoPick"/>: none), server-decided, replicated.</summary>
        public int LoadoutClass { get; private set; } = MetaRules.NoPick;
        /// <summary>The start item picked at the camp's food storehouse (index in <see cref="ItemCatalog.StartItems"/>; <see cref="MetaRules.NoPick"/>: none), replicated.</summary>
        public int LoadoutItem { get; private set; } = MetaRules.NoPick;
        /// <summary>
        /// Just joined the camp and picking the look on the start screen (server-decided, replicated): the figure stands on its
        /// spot before the car, nobody else waits; the car cannot leave until this player is out and sitting in it.
        /// </summary>
        public bool Choosing { get; private set; }

        /// <summary>The loadout as one number for the wire: class | item &lt;&lt; 4 | choosing &lt;&lt; 8 (no pick: 15, <see cref="MetaRules.PackPick"/>).</summary>
        public ushort LoadoutPacked => (ushort)(MetaRules.PackPick(LoadoutClass) | MetaRules.PackPick(LoadoutItem) << 4 | (Choosing ? 1 << 8 : 0));

        /// <summary>Server time the instant coffee wears off (0: none), replicated: the owner runs and works faster until then.</summary>
        public double CoffeeUntil { get; private set; }

        /// <summary>The coffee is working now (every peer).</summary>
        public bool Caffeinated => CoffeeUntil > Session.ServerTime;

        static GadgetSettings Gear => Tuning.Items.Gadgets;

        /// <summary>Every peer but the server: the server's word on the gear.</summary>
        public void ApplyGear(double coffeeUntil, ushort loadout)
        {
            CoffeeUntil = coffeeUntil;
            LoadoutClass = MetaRules.UnpackPick(loadout);
            LoadoutItem = MetaRules.UnpackPick(loadout >> 4);
            Choosing = (loadout & 1 << 8) != 0;
        }

        /// <summary>Owner: the look is picked — into the camp (the start screen closes, the figure walks).</summary>
        public void FinishChoosing()
        {
            if (Choosing) Link.SendLoadout((byte)MetaRules.PackPick(LoadoutClass), (byte)MetaRules.PackPick(LoadoutItem), true);
        }

        /// <summary>
        /// Server: a loadout request — <paramref name="done"/>: the look is picked, into the camp; a class or a start item
        /// different from the one held: picked at its stand in the camp, if the server allows it there
        /// (<see cref="GameManager.CampPickAllowed"/>: in reach, the building's level has it open).
        /// </summary>
        public void OnLoadoutRequest(byte cls, byte item, bool done)
        {
            var gm = GameManager.Instance;
            if (done && Choosing)
            {
                Choosing = false;
                GameManager.StandUpServer(this); // up from the seat by the campfire
            }
            if (gm == null) return;
            int c = MetaRules.UnpackPick(cls), i = MetaRules.UnpackPick(item);
            if (c != LoadoutClass && gm.CampPickAllowed(this, CampBuilding.Hr, c)) LoadoutClass = c;
            if (i != LoadoutItem && gm.CampPickAllowed(this, CampBuilding.Storehouse, i)) LoadoutItem = i;
        }

        /// <summary>Server: a player new to the camp picks their look first (<see cref="GameManager"/> places them).</summary>
        public void BeginChoosingServer() => Choosing = true;

        /// <summary>Server: the picked class's tool and start item into the backpack (the tool in the hand when it is free); nothing picked — nothing.</summary>
        public void GiveLoadoutServer()
        {
            var inv = GetComponent<PlayerInventory>();
            if (inv == null) return;
            if (LoadoutClass >= 0 && LoadoutClass < ItemCatalog.ClassTools.Length)
            {
                byte tool = ItemCatalog.ClassTools[LoadoutClass];
                if (!inv.GiveToHandServer(tool, ItemCatalog.FreshColor(tool, 0))) inv.GiveServer(tool, ItemCatalog.FreshColor(tool, 0));
            }
            if (LoadoutItem >= 0 && LoadoutItem < ItemCatalog.StartItems.Length)
            {
                byte extra = ItemCatalog.StartItems[LoadoutItem];
                inv.GiveServer(extra, ItemCatalog.FreshColor(extra, 0));
            }
        }

        /// <summary>Server, the hand key on a medkit (heals to full, used up), a bandage (heals a little) or the instant coffee (drunk: faster for a while).</summary>
        bool UseConsumableServer(PlayerInventory inv, InventoryEntry e)
        {
            if (e.Shape == ItemCatalog.Medkit)
            {
                if (Hp >= HealthState.MaxHp || !inv.TakeHeldServer(ItemCatalog.Medkit)) return true;
                HealServer(HealthState.MaxHp - Hp);
                GameManager.Instance?.SoundServer(Audio.GameSound.Heal, Hands);
                return true;
            }
            if (e.Shape == ItemCatalog.Bandage)
            {
                if (Hp >= HealthState.MaxHp || !inv.TakeHeldServer(ItemCatalog.Bandage)) return true;
                HealServer(Mathf.Min(Gear.BandageHp, HealthState.MaxHp - Hp));
                GameManager.Instance?.SoundServer(Audio.GameSound.Bandage, Hands);
                return true;
            }
            if (e.Shape == ItemCatalog.Espresso) return DrinkEspressoServer(inv);
            if (e.Shape == ItemCatalog.Coffee)
            {
                if (!inv.TakeHeldServer(ItemCatalog.Coffee)) return true;
                CoffeeUntil = System.Math.Max(CoffeeUntil, Session.ServerTime) + Gear.CoffeeSeconds;
                GameManager.Instance?.SoundServer(Audio.GameSound.Drink, Hands + Vector3.up * 0.3f);
                return true;
            }
            return false;
        }

        float m_LandSlow = 1f, m_LandedAt = -100f;

        /// <summary>Owner: a landing from high up slows (and from higher, hurts) — not with the boots in the backpack.</summary>
        void HardLanding(float impactSpeed)
        {
            if (!IsOwner || Downed || SeatIndex >= 0 || Climbing || InHatch) return;
            float height = GearRules.FallHeight(impactSpeed, -Physics.gravity.y);
            var inv = GetComponent<PlayerInventory>();
            bool boots = inv != null && inv.Carries(ItemCatalog.Boots);
            var (slow, hurt) = GearRules.Landing(height, boots, Gear);
            if (slow >= 1f) return;
            m_LandSlow = slow;
            m_LandedAt = Time.time;
            Motor.AddTrauma(hurt ? 0.6f : 0.3f);
            if (hurt) Link.SendFallHurt();
        }

        /// <summary>Server: the owner fell from too high (movement is the owner's: its word is taken).</summary>
        public void OnFallHurtRequest()
        {
            var inv = GetComponent<PlayerInventory>();
            if (inv != null && inv.Carries(ItemCatalog.Boots)) return;
            GameManager.Instance?.NoteFallServer(this);
            HitServer(transform.position + Vector3.down, DownCause.Self);
        }

        bool m_ChoosingView;

        /// <summary>Owner, on the start screen: the camera stands at the campfire and looks at the figure on its seat.</summary>
        void ShowChoosingView()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.ChoosingCamera(this, out var at, out var rotation)) return;
            m_ChoosingView = true;
            Camera.transform.SetPositionAndRotation(at, rotation);
            Camera.fieldOfView = PickingRules.Fov; // (the motor sets the player's own again once the screen is over)
        }

        /// <summary>Owner, every frame: the coffee and a hard landing scale the walk; running on coffee widens the view.</summary>
        void UpdateGearMotion()
        {
            float scale = GearRules.SlowNow(m_LandSlow, Time.time - m_LandedAt, Gear.FallSlowSeconds);
            if (Caffeinated) scale *= Gear.CoffeeMoveScale;
            if (m_Inventory != null && m_Inventory.Carries(ItemCatalog.Reactor)) scale *= GameManager.CampRules.PartCarrySpeed; // a reactor part is heavy
            Motor.SpeedScale = scale * AilmentSpeed;
            Rush = UI.RushRules.Strength(Caffeinated, Motor.HorizontalSpeed, Motor.WalkSpeed);
            Motor.FovBoost = Rush * UI.RushRules.FovKick;
        }

        /// <summary>Owner: 0..1, how fast it feels running on coffee now (the HUD's speed lines, the wider view).</summary>
        public float Rush { get; private set; }

        /// <summary>Held-E work (hacking, unscrewing, picking, searching) runs this many times faster now: the coffee.</summary>
        public float WorkScale => Caffeinated ? Gear.CoffeeWorkScale : 1f;

        /// <summary>The time a frame of held-E work counts for.</summary>
        float WorkDt => Time.deltaTime * WorkScale;

        /// <summary>The radio is in this player's hand: they hear the team from anywhere, and the radio sounds when they talk.</summary>
        public bool HoldsRadio => GetComponent<PlayerInventory>() is { } inv && inv.Holds(ItemCatalog.Radio);

        /// <summary>The keyboard is in this player's hand: robots can be hacked (devices need none).</summary>
        public bool HoldsKeyboard => GetComponent<PlayerInventory>() is { } inv && inv.Holds(ItemCatalog.Keyboard);
        /// <summary>Robots and sensors are hacked by hand only with the keyboard in it (the autopilot of the scenarios hacks as it always did).</summary>
        public bool CanHackByHand => HoldsKeyboard || DevFlags.AutoInteract;
        /// <summary>Looking at a robot or a sensor one cannot hack now for want of the keyboard (and it carries nothing to search it for).</summary>
        public bool HackNeedsKeyboard => HackTarget != null && !CanHackByHand && !Unscrewing && !(HackTarget is Enemies.RobotController && HackTarget.Cargo >= 0);
    }
}
