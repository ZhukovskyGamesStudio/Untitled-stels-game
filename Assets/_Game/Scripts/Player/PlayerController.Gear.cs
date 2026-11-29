using System.Collections.Generic;
using Stealth.Configs;
using Stealth.Game;
using Stealth.Items;
using UnityEngine;

namespace Stealth.Player
{
    /// <summary>
    /// The player: the starting gear — the class and the extra item picked on the run's start screen (<see cref="Loadout"/>),
    /// the medkit and the instant coffee used from the hand, hard landings (the boots take them), the radio and the keyboard
    /// in the hand (see <see cref="PlayerController"/>).
    /// </summary>
    public partial class PlayerController
    {
        /// <summary>The class picked on the run's start screen (index in <see cref="ItemCatalog.ClassTools"/>), server-decided, replicated.</summary>
        public int LoadoutClass { get; private set; }
        /// <summary>The extra item picked on the start screen (index in <see cref="ItemCatalog.StartItems"/>), replicated.</summary>
        public int LoadoutItem { get; private set; }
        /// <summary>Ready on the start screen, replicated.</summary>
        public bool LoadoutReady { get; private set; }

        /// <summary>The loadout as one number for the wire: class | item &lt;&lt; 4 | ready &lt;&lt; 8.</summary>
        public ushort LoadoutPacked => (ushort)((LoadoutClass & 15) | (LoadoutItem & 15) << 4 | (LoadoutReady ? 1 << 8 : 0));

        /// <summary>Server time the instant coffee wears off (0: none), replicated: the owner runs and works faster until then.</summary>
        public double CoffeeUntil { get; private set; }

        /// <summary>The coffee is working now (every peer).</summary>
        public bool Caffeinated => CoffeeUntil > Session.ServerTime;

        static GadgetSettings Gear => Tuning.Items.Gadgets;

        /// <summary>Every peer but the server: the server's word on the gear.</summary>
        public void ApplyGear(double coffeeUntil, ushort loadout)
        {
            CoffeeUntil = coffeeUntil;
            LoadoutClass = loadout & 15;
            LoadoutItem = loadout >> 4 & 15;
            LoadoutReady = (loadout & 1 << 8) != 0;
        }

        /// <summary>Owner: pick a class / an extra item / say ready on the start screen (the server checks it is up).</summary>
        public void ChooseLoadout(int cls, int item, bool ready)
        {
            cls = (cls % ItemCatalog.ClassTools.Length + ItemCatalog.ClassTools.Length) % ItemCatalog.ClassTools.Length;
            item = (item % ItemCatalog.StartItems.Length + ItemCatalog.StartItems.Length) % ItemCatalog.StartItems.Length;
            Link.SendLoadout((byte)cls, (byte)item, ready);
        }

        /// <summary>Server: a loadout request (only while the start screen is up).</summary>
        public void OnLoadoutRequest(byte cls, byte item, bool ready)
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.Picking) return;
            LoadoutClass = Mathf.Clamp(cls, 0, ItemCatalog.ClassTools.Length - 1);
            LoadoutItem = Mathf.Clamp(item, 0, ItemCatalog.StartItems.Length - 1);
            LoadoutReady = ready;
        }

        /// <summary>Server: the start screen is over — forget "ready" for the next run (the picks stay as the default).</summary>
        public void ClearReadyServer() => LoadoutReady = false;

        /// <summary>Server: the class's tool and the extra item into the backpack (the tool in the hand when it is free).</summary>
        public void GiveLoadoutServer()
        {
            var inv = GetComponent<PlayerInventory>();
            if (inv == null) return;
            byte tool = ItemCatalog.ClassTools[Mathf.Clamp(LoadoutClass, 0, ItemCatalog.ClassTools.Length - 1)];
            byte extra = ItemCatalog.StartItems[Mathf.Clamp(LoadoutItem, 0, ItemCatalog.StartItems.Length - 1)];
            if (!inv.GiveToHandServer(tool, ItemCatalog.FreshColor(tool, 0))) inv.GiveServer(tool, ItemCatalog.FreshColor(tool, 0));
            inv.GiveServer(extra, ItemCatalog.FreshColor(extra, 0));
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

        bool m_PickingView;
        float m_BoardingSeen = -1f, m_BoardAskedAt = -10f;
        static readonly List<int> s_TeamSlots = new();

        /// <summary>
        /// Owner, the start screen's last moment (<see cref="GameManager.Boarding"/>): the figure runs by itself round the
        /// car's nose to its seat's door (<see cref="PickingRules.BoardingTarget"/>; the row's order — the seats' order, a
        /// moment after the one before it) and asks to get in there. False when it is not running (then the usual input).
        /// </summary>
        bool BoardingInput(out PlayerInputState input)
        {
            input = default;
            var gm = GameManager.Instance;
            var car = Vehicles.Car.Active;
            if (gm == null || !gm.Picking || !gm.Boarding || car == null || SeatIndex >= 0 || Downed)
            {
                m_BoardingSeen = -1f;
                return false;
            }
            if (m_BoardingSeen < 0f) m_BoardingSeen = Time.time;
            s_TeamSlots.Clear();
            foreach (var p in All) if (p.IsSpawned) s_TeamSlots.Add(PlayerLooks.SlotOf(p.ClientId));
            int index = PickingRules.RowIndex(PlayerLooks.SlotOf(ClientId), s_TeamSlots);
            if (Time.time - m_BoardingSeen < index * PickingRules.BoardingStagger) return true; // its turn comes a moment later
            int seat = PickingRules.SeatOf(index, s_TeamSlots.Count, PickingRules.SeatsOf(car));
            var door = car.ExitPoint(seat);
            var toDoor = door - transform.position;
            toDoor.y = 0f;
            if (toDoor.magnitude < PickingRules.DoorReach)
            {
                // at the door: in (asked again if the word got lost or the seat was taken a moment ago)
                if (Time.time - m_BoardAskedAt > 1f) { m_BoardAskedAt = Time.time; Link.SendUse(Stealth.Level.UseKind.CarSeat, seat); }
                return true;
            }
            var to = PickingRules.BoardingTarget(transform.position, car.transform.position, car.transform.rotation, door) - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * Time.deltaTime);
            input = new PlayerInputState { Move = Vector2.up, Sprint = true };
            return true;
        }

        /// <summary>Owner, on the start screen: the camera stands before the row of the team and looks at it.</summary>
        void ShowPickingView()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.PickingCamera(out var at, out var rotation)) return;
            m_PickingView = true;
            Camera.transform.SetPositionAndRotation(at, rotation);
            Camera.fieldOfView = PickingRules.Fov; // (the motor sets the player's own again once the screen is over)
        }

        /// <summary>Owner, every frame: the coffee and a hard landing scale the walk; running on coffee widens the view.</summary>
        void UpdateGearMotion()
        {
            float scale = GearRules.SlowNow(m_LandSlow, Time.time - m_LandedAt, Gear.FallSlowSeconds);
            if (Caffeinated) scale *= Gear.CoffeeMoveScale;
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
