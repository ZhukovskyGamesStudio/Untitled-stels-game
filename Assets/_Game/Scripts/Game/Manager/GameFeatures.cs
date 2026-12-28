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
    /// The special places of a house on the server (<see cref="HouseFeatures"/>): crates, key doors, the med table, the
    /// workbench, the stun cubes of the robot programming console, lure speakers and the wardens' posts.
    /// </summary>
    public sealed class GameFeatures
    {
        readonly GameManager m_Game;

        internal GameFeatures(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>Server: the hand dryers running and until when (server time).</summary>
        readonly Dictionary<int, double> m_Dryers = new();

        public void ApplyStun(double until) => m_Game.StunnedUntil = until;

        internal GadgetSettings Gadgets => Tuning.Items.Gadgets;

        /// <summary>Server: the tools of the house at the start — keys, the stun cubes (one per player).
        /// Returns the value hidden in crates (it counts towards the house's loot).</summary>
        internal int SpawnFeatures(LevelLayout l)
        {
            foreach (var k in l.KeyDoors) m_Game.SpawnItemServer(ItemCatalog.Key, 4, k.Key + Vector3.up * 0.02f, 0f);
            bool gadgets = GameManager.HouseLevel.Features.Gadgets;
            if (gadgets && l.PointOfInterest >= 0 && l.Props[l.PointOfInterest].Kind == PropKind.Programmer)
            {
                var p = l.Props[l.PointOfInterest];
                var rot = Quaternion.Euler(0f, p.RotationY, 0f);
                int cubes = Mathf.Clamp(GameManager.TeamSize, 1, 4);
                for (int i = 0; i < cubes; i++)
                {
                    // the console's shelf (Tools/Blender/poi.py): four slots in a row along its X
                    var slot = new Vector3((i - 1.5f) * 0.47f, 1.0f, -0.215f);
                    m_Game.SpawnItemServer(ItemCatalog.Stun, 2, p.Position + rot * slot, p.RotationY);
                }
            }
            int value = 0;
            foreach (int c in l.Crates)
                foreach (var (shape, color) in GameManager.CrateContents(l, c, Gadgets, GameManager.HouseLevel.Loot)) value += ItemCatalog.Value(shape, color);
            return value;
        }

        /// <summary>Server: a player used something with E (checked again here: in reach, allowed now).</summary>
        public void UseServer(PlayerController player, UseKind kind, int index)
        {
            if (player == null || player.Downed) return;
            int keys = m_Game.OpenedKeys.Version;
            DispatchUseServer(player, kind, index);
            // it opened, shut or switched something: robots with ears hear it (what changes no key makes its noise where it is done)
            if (m_Game.OpenedKeys.Version != keys) player.Noise.MadeServer(UseNoise.Radius(kind, Tuning.Player.Noise));
        }

        void DispatchUseServer(PlayerController player, UseKind kind, int index)
        {
            switch (kind)
            {
                // worked at with the hands, but not Interactables: their handlers check reach themselves
                case UseKind.DoorLock: m_Game.Locks.UnlockDoorServer(player, index); return;
                case UseKind.Safe: m_Game.Locks.OpenSafeServer(player, index); return;
                case UseKind.Overload: OverloadServer(player, index); return;
                case UseKind.StoragePart:
                    var (prop, part) = OpenKeys.StoragePartOf(index);
                    m_Game.Locks.ToggleStorageServer(player, prop, part);
                    return;
                case UseKind.FurnitureHit: m_Game.Locks.HitOpenServer(player, index); return;
            }
            var thing = Interactable.Find(kind, index);
            if (thing == null) return;
            if (!ServerReach.WithinFlat(player.transform.position, thing.Point, thing.Reach)) return;
            if (!Perception.ReachClear(player.Hands, thing.Point, thing.ReachRoot)) return; // not through a wall
            switch (kind)
            {
                case UseKind.Crate: SearchCrateServer(index, thing.transform); break;
                case UseKind.MedTable: HealServer(player); break;
                case UseKind.KeyDoor: UnlockWithKeyServer(player, index); break;
                case UseKind.VaultConsole: m_Game.Objective.SolveConsoleServer(player, index); break;
                case UseKind.VaultDoor: m_Game.Objective.OpenVaultServer(index); break;
                case UseKind.Cage: m_Game.Objective.FreeHostageServer(player, index); break;
                case UseKind.HandDryer: RunDryerServer(player, index, thing.Point); break;
                case UseKind.LightSwitch: if (thing is LightSwitch s) SwitchLightsServer(s.Room); break;
                case UseKind.Lamp: SwitchServer(OpenKeys.Lamp(index)); break;
                case UseKind.ExitButton: if (thing is ExitButton b) m_Game.Locks.EscapeStorageServer(player, b.Door); break;
                case UseKind.LiftCall: m_Game.Lifts.LiftServer(player, LiftRules.LiftOf(index), LiftRules.FloorOf(index), false); break;
                case UseKind.LiftFloor: m_Game.Lifts.LiftServer(player, LiftRules.LiftOf(index), LiftRules.FloorOf(index), true); break;
                case UseKind.SafeKey: m_Game.CodeSafes.SafeKeyServer(player, index); break;
                case UseKind.Clothes: TakeClothesServer(player); break;
                case UseKind.Stall: m_Game.CampSite.StallServer(player, index); break;
                case UseKind.Courier: m_Game.CampSite.CourierServer(player, index); break;
                case UseKind.Chief or UseKind.CarTerminal: m_Game.CampSite.ChiefServer(kind == UseKind.CarTerminal); break;
                case UseKind.VentGrille:
                    // the grille is screwed on: a screwdriver in hand
                    if (m_Game.Phase == RunPhase.Playing && player.GetComponent<PlayerInventory>() is { } grilleInv && grilleInv.Backpack.Holds(ItemCatalog.Screwdriver))
                        m_Game.OpenedKeys.Add(OpenKeys.Crawl(index));
                    break;
                case UseKind.ShaftHatch: if (thing is ShaftHatch hatch) ToggleShaftServer(hatch); break;
                case UseKind.VentGrate: UnscrewServer(player, index); break;
                case UseKind.Door: if (thing is DoorHandle handle) m_Game.Doors.ToggleDoorServer(player, handle.Door); break;
                case UseKind.Mimic: m_Game.Roles.UseMimicServer(player, thing); break;
                case UseKind.PetBot: if (thing is StorageBotPet pet && pet.TryGetComponent<StorageBot>(out var bot)) bot.PetServer(); break;
                default: m_Game.Sewer.UseSewerServer(player, kind, index); break;
            }
        }

        /// <summary>
        /// Server: a player at a charging room's overload terminal turned its power dial (<paramref name="packed"/>:
        /// <see cref="ChargePower.Pack"/> — the terminal's prop and the setting). The docks charge at the new rate (the
        /// robots read it: <see cref="ChargePower.RateAt"/>); turned to the top it overflows, once: every robot resting on
        /// that room's docks burns out for good (no slot, no drops), the docks and the terminal are dead. No alarm: the
        /// robots there never knew what hit them.
        /// </summary>
        void OverloadServer(PlayerController player, int packed)
        {
            var (terminal, level) = ChargePower.Unpack(packed);
            var layout = ActiveLevel.Layout;
            var t = SecurityTerminal.Find(terminal);
            if (m_Game.Phase != RunPhase.Playing || layout == null || t == null || t.Kind != TerminalKind.Overload || m_Game.IsOpened(OpenKeys.Overload(terminal))) return;
            if (!layout.OverloadRooms.TryGetValue(terminal, out int room)) return;
            if (!ServerReach.WithinFlat(player.transform.position, t.transform.position, SecurityTerminal.Reach)) return;
            if (!Perception.ReachClear(player.Hands, t.transform.position + Vector3.up * 0.9f, t.transform)) return; // (its panel, not its foot on the floor)
            int was = ChargePower.LevelOf(m_Game.Opened, terminal);
            level = Mathf.Clamp(level, 0, ChargePower.Steps);
            if (level == was) return;
            if (!ChargePower.Overflows(level)) m_Game.Danger.ComputerUsedServer(GameDanger.TerminalKey(terminal)); // (the dial turned: the house notices; an overflow counts as a hack)
            m_Game.OpenedKeys.Remove(OpenKeys.Power(terminal, was));
            if (!ChargePower.Overflows(level))
            {
                if (level != ChargePower.Default) m_Game.OpenedKeys.Add(OpenKeys.Power(terminal, level));
                return;
            }
            foreach (var robot in RobotController.Robots.ToList())
            {
                if (robot == null || m_Game.Crafting.Unscrewed.Contains(robot)) continue;
                if (!ChargingRooms.Burns(layout, room, robot.Resting, robot.DockSpot)) continue;
                m_Game.Crafting.Unscrewed.Add(robot); // off for good, like one taken apart
                m_Game.Hacks.Hacked.Remove(robot);
                robot.HackServer(0f);
            }
            m_Game.Hacks.SyncHackSlots();
            m_Game.OpenedKeys.Add(OpenKeys.Overload(terminal));
            player.Noise.MadeServer(UseNoise.Radius(Audio.GameSound.Stun, Tuning.Player.Noise)); // (the room blows out)
            m_Game.Stats.NoteHackServer(player);
        }

        /// <summary>Server: a player with a screwdriver in hand takes the lid off a shut vent grate (for good, for everyone).</summary>
        void UnscrewServer(PlayerController player, int grate)
        {
            if (m_Game.Phase != RunPhase.Playing || grate < 0 || m_Game.IsOpened(OpenKeys.Vent(grate))) return;
            var inv = player.GetComponent<PlayerInventory>();
            if (inv == null || !inv.Backpack.Holds(ItemCatalog.Screwdriver)) return;
            m_Game.OpenedKeys.Add(OpenKeys.Vent(grate));
        }

        /// <summary>Server: the lid over the shaft to the basement opens (or shuts) for everyone.</summary>
        /// <summary>Server: the lid over a shaft opens or shuts for everyone — the entry's (down to the basement) or the exit's (down to the passage in the sewer).</summary>
        void ToggleShaftServer(ShaftHatch hatch)
        {
            if (m_Game.Phase != RunPhase.Playing) return;
            int key = hatch.Key;
            if (hatch.Sealed && !HatchLock.BothOpen()) return; // the conspiracy theorist's hatch: both its codes first
            if (m_Game.OpenedKeys.Contains(key) && ShaftLadder.Busy(key)) return; // never shut on somebody in the shaft
            m_Game.OpenedKeys.Flip(key);
        }

        /// <summary>Server: the clothes in the conspiracy theorist's room taken off their hanger (every peer of the team unlocks them: <see cref="ClothesHanger"/>).</summary>
        void TakeClothesServer(PlayerController player)
        {
            int key = OpenKeys.Stage(JobStage.ClothesTaken);
            if (m_Game.Phase != RunPhase.Playing || m_Game.OpenedKeys.Contains(key)) return;
            m_Game.OpenedKeys.Add(key);
            var item = ClothesUnlocks.ItemOf(ActiveLevel.Layout);
            if (item != null) m_Game.Banner(Loc.Pack("banner.clothes_unlocked", Loc.T(HumanLookRules.WearItemKey(item))));
        }

        /// <summary>Server: a room's ceiling lights go off (or on, in a room that started dark) for everyone.</summary>
        public void SwitchLightsServer(int room)
        {
            if (room >= 0) SwitchServer(OpenKeys.Lights(room));
        }

        /// <summary>Server: a light (a room's, a lamp's on a table) goes over to its other state for everyone.</summary>
        void SwitchServer(int key)
        {
            if (m_Game.Phase != RunPhase.Playing) return;
            m_Game.OpenedKeys.Flip(key);
        }

        /// <summary>Server: a hand dryer roars for a few seconds — robots with ears around come to check (a lure on the wall).</summary>
        void RunDryerServer(PlayerController player, int prop, Vector3 at)
        {
            if (m_Game.Phase != RunPhase.Playing || m_Game.IsOpened(OpenKeys.Dryer(prop))) return;
            m_Game.OpenedKeys.Add(OpenKeys.Dryer(prop));
            m_Dryers[prop] = Session.ServerTime + Gadgets.DryerTime;
            NoiseSystem.EmitServer(at, Gadgets.DryerNoise, NoiseSystem.NoSource); // the dryer's noise, not the player's
        }

        /// <summary>Server: dryers whose time is up go quiet (and can be switched on again).</summary>
        static readonly List<int> s_DryersDone = new(); // survives Play: a scratch list, cleared before each use (asked every frame while a dryer runs: no copy each time)

        internal void UpdateDryers()
        {
            if (m_Dryers.Count == 0) return;
            s_DryersDone.Clear();
            foreach (var (prop, until) in m_Dryers)
                if (Session.ServerTime >= until) s_DryersDone.Add(prop);
            foreach (int prop in s_DryersDone)
            {
                m_Dryers.Remove(prop);
                m_Game.OpenedKeys.Remove(OpenKeys.Dryer(prop));
            }
        }

        void SearchCrateServer(int prop, Transform crate)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null || m_Game.IsOpened(OpenKeys.Crate(prop))) return;
            m_Game.OpenedKeys.Add(OpenKeys.Crate(prop));
            var items = GameManager.CrateContents(l, prop, Gadgets, GameManager.HouseLevel.Loot);
            // inside the crate, on its floor: rows front to back, layers up (lengthwise, along the crate)
            for (int i = 0; i < items.Count; i++)
            {
                var local = SearchCrate.SlotInside(i);
                var at = crate.TransformPoint(local);
                m_Game.SpawnItemServer(items[i].shape, items[i].color, at, crate.eulerAngles.y);
            }
        }

        void HealServer(PlayerController player)
        {
            if (m_Game.Phase != RunPhase.Playing || m_Game.IsOpened(OpenKeys.Med(player.ClientId)) || player.Traumas == Trauma.None) return;
            m_Game.OpenedKeys.Add(OpenKeys.Med(player.ClientId));
            player.UseActions.HealServer(Cure.All);
            SoundServer(Audio.GameSound.Heal, player.transform.position + Vector3.up, player);
            m_Game.Banner(Loc.Pack("banner.healed", player.Nick));
        }

        void UnlockWithKeyServer(PlayerController player, int door)
        {
            var l = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || l == null || m_Game.IsOpened(OpenKeys.Door(door)) || !l.KeyDoors.Any(k => k.Door == door)) return;
            var inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null || !inventory.TakeHeldServer(ItemCatalog.Key)) return;
            m_Game.OpenedKeys.Add(OpenKeys.Door(door));
        }

        /// <summary>Server: everyone hears it there, and robots with ears hear <paramref name="by"/> make it.</summary>
        public void SoundServer(Audio.GameSound sound, Vector3 at, PlayerController by)
        {
            m_Game.Link.BroadcastSound(sound, at);
            by.Noise.MadeServer(UseNoise.Radius(sound, Tuning.Player.Noise));
        }

        /// <summary>Every peer: something the server told of is heard.</summary>
        public void ReceiveSound(Audio.GameSound sound, Vector3 at) =>
            Audio.Sfx.At(Audio.Sfx.Bank != null ? Audio.Sfx.Bank.Of(sound) : null, at, 1f, Audio.Sfx.Group.Items);

        /// <summary>Server: a player sets off the stun cube in the hand — every robot and camera of the house freezes.</summary>
        public void GadgetServer(PlayerController player)
        {
            if (player == null || player.Downed || m_Game.Phase != RunPhase.Playing) return;
            var inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null || !inventory.TakeHeldServer(ItemCatalog.Stun)) return;
            float seconds = Gadgets.StunDuration;
            foreach (var d in Detector.All.ToArray()) d.HackServer(seconds);
            m_Game.StunnedUntil = Session.ServerTime + seconds;
            SoundServer(Audio.GameSound.Stun, player.Hands, player);
            m_Game.Banner(Loc.Pack("banner.stun", player.Nick, Mathf.RoundToInt(seconds)));
        }

        readonly Dictionary<WorldItem, RobotController> m_LureResponders = new();

        float m_NextLureCall;

        /// <summary>
        /// Server: a playing lure speaker draws the nearest robot within reach on its floor (it goes to switch it off and
        /// then looks around); the first robot to come close enough switches it off.
        /// </summary>
        internal void UpdateLures()
        {
            var g = Gadgets;
            bool call = Time.time >= m_NextLureCall;
            if (call) m_NextLureCall = Time.time + 1.5f;
            for (int i = WorldItem.Speaking.Count - 1; i >= 0; i--) // (backwards: one switched off leaves the list)
            {
                var item = WorldItem.Speaking[i];
                if (item == null || !item.IsPlaying) continue;
                var at = item.transform.position;
                RobotController nearest = null;
                float best = g.LureRange;
                foreach (var r in RobotController.Robots)
                {
                    if (r.IsHacked || !Perception.SameFloor(r.transform.position, at)) continue;
                    float d = Vector3.Distance(r.transform.position, at);
                    if (d <= g.LureSwitchOffDistance)
                    {
                        item.StopPlayingServer();
                        nearest = null;
                        break;
                    }
                    if (d < best && !r.Hauling && r.State is not (RobotState.Chase or RobotState.Alerted)) { best = d; nearest = r; }
                }
                if (!item.IsPlaying) { m_LureResponders.Remove(item); continue; }
                if (nearest == null || !call) continue;
                if (!m_LureResponders.TryGetValue(item, out var responder) || responder == null || responder.IsHacked) m_LureResponders[item] = responder = nearest;
                responder.InvestigateServer(at, false);
            }
        }
    }
}
