using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Game
{
    /// <summary>
    /// The server stocks a house it has built: the loot (lying about or hidden in drawers and lockers), what belongs to the furniture, the features, the crafting loot, the reactor part, the main job, the robots at their spawns and docks, the cameras and the lasers — a piece of a frame at a time on the drive.
    /// </summary>
    public sealed class GameStocking
    {
        readonly GameManager m_Game;

        internal GameStocking(GameManager owner)
        {
            m_Game = owner;
        }

        /// <summary>
        /// Server: the house's loot, features, main job, robots, cameras and lasers, a piece of a frame at a time
        /// (<see cref="FrameBudget"/>: on the drive); the loot's value into <paramref name="counted"/>[0].
        /// </summary>
        internal IEnumerable<bool> SpawnContentSteps(LevelLayout layout, int seed, int[] counted)
        {
            var rng = LevelRandom.Stream(RandomChannel.Loot);
            var hideRng = LevelRandom.Stream(RandomChannel.Storage);
            var free = new List<int>();
            var parts = new Dictionary<int, (Items.Storage storage, int part)>();
            foreach (var s in Items.Storage.All)
                if (s.Index >= 0 && !s.NoLoot)
                    for (int part = 0; part < s.PartCount; part++)
                    {
                        free.Add(OpenKeys.Storage(s.Index, part));
                        parts[OpenKeys.Storage(s.Index, part)] = (s, part);
                    }
            free.Sort(); // the same order on every run of the same house
            m_Game.Hidden.Clear();
            HideShelterMap(layout, free, parts, hideRng);
            int total = 0;
            var lootSettings = GameManager.HouseLevel.Loot;
            List<LootPlanner.Loot> planned = null;
            var (worth, danger) = (m_Game.Run.LootFor(layout.LevelIndex, layout.Players), GameManager.HouseLevel.Security.Danger);
            foreach (var step in FrameBudget.Await(System.Threading.Tasks.Task.Run(() => planned = LootPlanner.Plan(layout, rng, lootSettings, worth, danger)))) yield return step;
            int toHide = Mathf.RoundToInt(planned.Count * lootSettings.InStorageShare), hidden = 0, left = planned.Count;
            var holding = new HashSet<int>(); // the pieces with something in them (the others first)
            foreach (var loot in planned)
            {
                float yaw = rng.Next(4) * 90f + (float)rng.NextDouble() * 20f;
                // a part it fits in: a shovel only stands in a tall compartment, small things go in drawers and cupboards too
                int key = Items.StorageMath.Hide(free, hideRng, Items.StorageMath.HideChance(toHide, hidden, left--),
                    k => parts[k].storage.Fits(parts[k].part, loot.Shape), k => parts[k].storage.Index, holding);
                if (key >= 0)
                {
                    // hidden in a drawer or a locker: it appears when that part is first opened (it still counts)
                    m_Game.Hidden[key] = ((byte)loot.Shape, (byte)loot.Color);
                    hidden++;
                    total += ItemCatalog.Value(loot.Shape, loot.Color);
                    continue;
                }
                total += m_Game.SpawnItemServer((byte)loot.Shape, (byte)loot.Color, loot.Position, yaw).Value;
                if (FrameBudget.Over) yield return true;
            }
            // what belongs to the furniture: books on a bookcase, a roll in a cubicle, junk in a bin (now and then)
            SpotSet SpotsOf(PropKind kind) => m_Game.Art != null && m_Game.Art.Prop(kind) is { } prefab ? prefab.GetComponent<PropSpots>()?.Set : null;
            // (in the spot's pose: a book upright among the grey ones, a magazine leaning in its slot; every peer hid the grey stand-in there — LevelBuilder)
            foreach (var thing in PropDressing.Plan(layout, PropDressing.Stream(layout), lootSettings.Dressing, SpotsOf))
            {
                if (FrameBudget.Over) yield return true;
                total += m_Game.SpawnItemServer(thing.Shape, ItemCatalog.FreshColor(thing.Shape, 0), thing.Position, thing.Rotation).Value;
            }
            if (FrameBudget.Over) yield return true;
            total += m_Game.Features.SpawnFeatures(layout);
            if (FrameBudget.Over) yield return true;
            total += m_Game.Crafting.SpawnCraftingLoot(layout, seed, planned);
            m_Game.CampSite.SpawnReactorPartServer(layout, seed, planned); // not in the total: not fuel worth carrying
            yield return true;
            m_Game.Objective.SpawnObjective(layout); // not in the total: the main job is optional
            counted[0] = total;
            yield return true;

            for (int si = 0; si < layout.RobotSpawns.Count; si++)
            {
                var spawn = layout.RobotSpawns[si];
                var pos = spawn.Position;
                bool onFloor = !RobotRoster.IsDevice(spawn.Kind) || spawn.Kind is RobotKind.Lidar or RobotKind.Relay;
                if (onFloor && NavMesh.SamplePosition(spawn.Position, out var hit, 2f, NavMesh.AllAreas)) pos = hit.position;
                var robot = m_Game.SpawnRobotServer(spawn.Kind, pos, spawn.Rotation);
                // (its exact spot at the dock, not the navmesh's nearest: the dock's own carving would push it aside)
                if (spawn.Docked && robot != null && robot.TryGetComponent<RobotController>(out var docked)) docked.DockServer(spawn.Position, spawn.Rotation * Vector3.forward);
                m_Game.Objective.GiveCageKey(layout, si, robot);
                if (FrameBudget.Over) yield return true;
            }

            foreach (var pose in layout.CameraSpots)
            {
                m_Game.SpawnRobotServer(RobotKind.Camera, pose.position, pose.rotation);
                if (FrameBudget.Over) yield return true;
            }

            foreach (var spot in layout.LaserSpots)
            {
                var doorway = layout.Doorways[spot.Doorway];
                if (FrameBudget.Over) yield return true;
                m_Game.Spawned.Add(Session.Spawn(m_Game.LaserPrefab, doorway.Position, doorway.Rotation,
                    go => go.GetComponent<LaserGate>().Configure(spot.Kind, LevelMetrics.ClearWidth(LevelMetrics.DoorWidth))));
            }
        }

        /// <summary>
        /// Server, an apartment block: the shelter map into a cupboard of its flat (a wardrobe, a chest of drawers, the hall's
        /// shoe cabinet…; the planned room's first) — it appears when that part is opened — or onto the room's floor.
        /// </summary>
        void HideShelterMap(LevelLayout layout, List<int> free, Dictionary<int, (Items.Storage storage, int part)> parts, System.Random rng)
        {
            if (layout.MapFlat < 0) return;
            // the map is drawn for good from this house (its colour byte: where it was found, RouteSheet.Stamp)
            byte found = RouteSheet.Stamp(m_Game.Level.Index, m_Game.Level.Lane);
            int best = -1, bestRank = -1;
            foreach (int key in free)
            {
                var (storage, part) = parts[key];
                if (storage.Index < 0 || storage.Index >= layout.Props.Count || !storage.Fits(part, ItemCatalog.ShelterMap)) continue;
                var at = layout.Props[storage.Index].Position;
                if (HouseFeatures.FlatAt(layout, at) != layout.MapFlat) continue;
                var room = layout.Plan.RoomAt(at + Vector3.up * 0.3f);
                int rank = (room != null && room.Id == layout.MapRoom ? 100 : 0) + rng.Next(50);
                if (rank > bestRank) { bestRank = rank; best = key; }
            }
            if (best >= 0)
            {
                m_Game.Hidden[best] = (ItemCatalog.ShelterMap, found);
                free.Remove(best);
                return;
            }
            m_Game.SpawnItemServer(ItemCatalog.ShelterMap, found, layout.MapSpot + Vector3.up * 0.1f, rng.Next(360));
        }
    }
}
