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
    /// the medkit and the instant coffee used from the hand, hard landings (the boots take them), the keyboard
    /// in the hand (see <see cref="PlayerController"/>).
    /// </summary>
    public sealed class PlayerLoadout
    {
        // what it takes from the run (null with no game)
        static GameCamp CampSite => Run.CampSite;
        static GameChoosing Choosing => Run.Choosing;
        static GameFeatures Features => Run.Features;
        static bool InRun => Run.Active;
        static IRunView View => Run.View;
        static GameStats Stats => Run.Stats;

        readonly PlayerController m_Player;

        internal PlayerLoadout(PlayerController owner)
        {
            m_Player = owner;
        }

        internal static GadgetSettings Gear => Tuning.Items.Gadgets;

        /// <summary>Owner: the look is picked — into the camp (the start screen closes, the figure walks).</summary>
        public void FinishChoosing()
        {
            if (m_Player.Choosing) m_Player.Link.SendLoadout((byte)MetaRules.PackPick(m_Player.LoadoutClass), (byte)MetaRules.PackPick(m_Player.LoadoutItem), (byte)m_Player.LoadoutRadio, true);
        }

        /// <summary>
        /// Server: a loadout request — <paramref name="done"/>: the look is picked, into the camp; a class, a start item or a radio
        /// different from the one held: picked at its stand in the camp, if the server allows it there
        /// (<see cref="GameManager.CampPickAllowed"/>: in reach, the building's level has it open).
        /// </summary>
        public void OnLoadoutRequest(byte cls, byte item, byte radio, bool done)
        {
            if (done && m_Player.Choosing)
            {
                m_Player.Choosing = false;
                GameManager.StandUpServer(m_Player); // up from their bed in the bunkroom
                if (InRun && View != null && View.InCamp) CampItemsServer(); // (the picks kept from the last run: in the backpack at once)
            }
            if (!InRun) return;
            int c = MetaRules.UnpackPick(cls), i = MetaRules.UnpackPick(item);
            if (c != m_Player.LoadoutClass && CampSite.CampPickAllowed(m_Player, CampBuilding.Hr, c)) m_Player.LoadoutClass = c;
            if (i != m_Player.LoadoutItem && CampSite.CampPickAllowed(m_Player, CampBuilding.Storehouse, i)) m_Player.LoadoutItem = i;
            if (radio != (byte)m_Player.LoadoutRadio && CampSite.CampPickAllowed(m_Player, CampBuilding.Radio, radio)) m_Player.LoadoutRadio = (Audio.RadioKind)radio;
            if (!m_Player.Choosing && View != null && View.InCamp) CampItemsServer();
        }

        // what the camp has put into this player's backpack for their picks (None: nothing): taken back when a pick changes
        const byte None = byte.MaxValue;
        byte m_CampTool = None, m_CampItem = None;
        bool m_CampGiven; // the camp has put the picks in (even none): the car gives nothing more

        /// <summary>
        /// Server, in the camp: the backpack holds what is picked at the stands right away — the class's tool in the hand, the
        /// start item in the backpack; a new pick takes the old thing back and gives the new one. Nothing else is touched.
        /// </summary>
        public void CampItemsServer()
        {
            var inv = m_Player.Inventory;
            if (inv == null) return;
            m_CampGiven = true;
            byte tool = m_Player.LoadoutClass >= 0 && m_Player.LoadoutClass < ItemCatalog.ClassTools.Length ? ItemCatalog.ClassTools[m_Player.LoadoutClass] : None;
            byte item = m_Player.LoadoutItem >= 0 && m_Player.LoadoutItem < ItemCatalog.StartItems.Length ? ItemCatalog.StartItems[m_Player.LoadoutItem] : None;
            if (tool != m_CampTool)
            {
                if (m_CampTool != None) inv.TakeServer(m_CampTool);
                m_CampTool = tool;
                if (tool != None && !inv.GiveToHandServer(tool, ItemCatalog.FreshColor(tool, 0))) inv.GiveServer(tool, ItemCatalog.FreshColor(tool, 0));
            }
            if (item != m_CampItem)
            {
                if (m_CampItem != None) inv.TakeServer(m_CampItem);
                m_CampItem = item;
                if (item != None) inv.GiveServer(item, ItemCatalog.FreshColor(item, 0));
            }
        }

        /// <summary>
        /// Server, the car leaves the camp: the picks go along as they are in the backpack (one given in the camp is not given
        /// twice; a player the camp gave nothing yet — the skipped start screen — gets them now). From here they are theirs.
        /// </summary>
        public void LeaveCampServer()
        {
            if (!m_CampGiven) GiveLoadoutServer();
            m_CampTool = m_CampItem = None;
            m_CampGiven = false;
        }

        /// <summary>Server: a player new to the camp picks their look first (<see cref="GameManager"/> places them).</summary>
        public void BeginChoosingServer() => m_Player.Choosing = true;

        /// <summary>Server: the picked class's tool and start item into the backpack (the tool in the hand when it is free); nothing picked — nothing.</summary>
        public void GiveLoadoutServer()
        {
            var inv = m_Player.Inventory;
            if (inv == null) return;
            if (m_Player.LoadoutClass >= 0 && m_Player.LoadoutClass < ItemCatalog.ClassTools.Length)
            {
                byte tool = ItemCatalog.ClassTools[m_Player.LoadoutClass];
                if (!inv.GiveToHandServer(tool, ItemCatalog.FreshColor(tool, 0))) inv.GiveServer(tool, ItemCatalog.FreshColor(tool, 0));
            }
            if (m_Player.LoadoutItem >= 0 && m_Player.LoadoutItem < ItemCatalog.StartItems.Length)
            {
                byte extra = ItemCatalog.StartItems[m_Player.LoadoutItem];
                inv.GiveServer(extra, ItemCatalog.FreshColor(extra, 0));
            }
        }

        /// <summary>Server, the hand key on a medkit (cures every trauma, used up), a bandage (cures one) or the instant coffee (drunk: faster for a while).</summary>
        internal bool UseConsumableServer(PlayerInventory inv, InventoryEntry e)
        {
            if (e.Shape == ItemCatalog.Medkit)
            {
                if (m_Player.Traumas == Trauma.None || !inv.TakeHeldServer(ItemCatalog.Medkit)) return true;
                m_Player.UseActions.HealServer(Cure.All);
                Features?.SoundServer(Audio.GameSound.Heal, m_Player.Hands, m_Player);
                return true;
            }
            if (e.Shape == ItemCatalog.Bandage)
            {
                if (m_Player.Traumas == Trauma.None || !inv.TakeHeldServer(ItemCatalog.Bandage)) return true;
                m_Player.UseActions.HealServer(Cure.One);
                Features?.SoundServer(Audio.GameSound.Bandage, m_Player.Hands, m_Player);
                return true;
            }
            if (e.Shape == ItemCatalog.Espresso) return m_Player.CraftedGear.DrinkEspressoServer(inv);
            if (e.Shape == ItemCatalog.Coffee)
            {
                if (!inv.TakeHeldServer(ItemCatalog.Coffee)) return true;
                m_Player.CoffeeUntil = System.Math.Max(m_Player.CoffeeUntil, Session.ServerTime) + Gear.CoffeeSeconds;
                Features?.SoundServer(Audio.GameSound.Drink, m_Player.Hands + Vector3.up * 0.3f, m_Player);
                return true;
            }
            return false;
        }

        float m_LandSlow = 1f, m_LandedAt = -100f;

        /// <summary>Owner: a landing from high up slows (and from higher, hurts) — not with the boots on.</summary>
        internal void HardLanding(float impactSpeed)
        {
            if (!m_Player.IsOwner || m_Player.Downed || m_Player.SeatIndex >= 0 || m_Player.Climbing || m_Player.InHatch) return;
            float height = GearRules.FallHeight(impactSpeed, -Physics.gravity.y);
            var inv = m_Player.Inventory;
            bool boots = inv != null && inv.Backpack.Wears(ItemCatalog.Boots);
            var (slow, hurt) = GearRules.Landing(height, boots, Gear);
            if (slow >= 1f) return;
            m_LandSlow = slow;
            m_LandedAt = Time.time;
            m_Player.Motor.AddTrauma(hurt ? 0.6f : 0.3f);
            if (hurt) m_Player.Link.SendFallHurt();
        }

        /// <summary>Server: the owner fell from too high (movement is the owner's: its word is taken) — the legs are hurt, unless boots are on.</summary>
        public void OnFallHurtRequest()
        {
            var inv = m_Player.Inventory;
            bool boots = inv != null && inv.Backpack.Wears(ItemCatalog.Boots);
            if (boots || m_Player.Invulnerable) return;
            Stats?.NoteFallServer(m_Player);
            m_Player.Vitals.HurtServer(TraumaRules.AfterFall(m_Player.Traumas, boots));
        }

        internal bool ChoosingView;

        /// <summary>Owner, on the start screen: the camera stands behind the seats' ring's middle and looks at the figure on its seat.</summary>
        internal void ShowChoosingView()
        {
            if (!InRun || !Choosing.ChoosingCamera(m_Player, out var at, out var rotation)) return;
            ChoosingView = true;
            m_Player.Camera.transform.SetPositionAndRotation(at, rotation);
            m_Player.Camera.fieldOfView = PickingRules.Fov; // (the motor sets the player's own again once the screen is over)
        }

        /// <summary>Owner: how badly a hard landing still slows the walk, 0..1 (the HUD's limping veil).</summary>
        public float Limp => Mathf.Clamp01((1f - GearRules.SlowNow(m_LandSlow, Time.time - m_LandedAt, Gear.FallSlowSeconds)) * 2f);

        (int version, int count) m_ReactorFor = (-1, -1);
        bool m_Reactor;

        // every frame: the backpack is asked again only when it changed
        bool CarriesReactor()
        {
            var inv = m_Player.Inventory;
            if (inv == null) return false;
            var stamp = inv.Stamp;
            if (stamp != m_ReactorFor)
            {
                m_ReactorFor = stamp;
                m_Reactor = inv.Backpack.Carries(ItemCatalog.Reactor);
            }
            return m_Reactor;
        }

        /// <summary>Owner, every frame: the coffee and a hard landing scale the walk; running on coffee widens the view.</summary>
        internal void UpdateGearMotion()
        {
            float scale = GearRules.SlowNow(m_LandSlow, Time.time - m_LandedAt, Gear.FallSlowSeconds);
            if (m_Player.Caffeinated) scale *= Gear.CoffeeMoveScale;
            if (CarriesReactor()) scale *= GameManager.CampRules.PartCarrySpeed; // a reactor part is heavy
            scale *= TraumaRules.SpeedScale(m_Player.Traumas, m_Player.TraumaTuning); // hurt legs
            m_Player.Motor.SpeedScale = scale * m_Player.Ailments.AilmentSpeed;
            m_Player.Rush = UI.RushRules.Strength(m_Player.Caffeinated, m_Player.Motor.HorizontalSpeed, m_Player.Motor.WalkSpeed);
            m_Player.Motor.FovBoost = m_Player.Rush * UI.RushRules.FovKick;
        }

        /// <summary>The time a frame of held-E work counts for.</summary>
        internal float WorkDt => Time.deltaTime * m_Player.WorkScale;
    }
}
