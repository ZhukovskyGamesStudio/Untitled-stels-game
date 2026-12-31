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
    /// The car's workbench and what it makes (server-decided, replicated by the network twin): the bench's 4 x 4 grid
    /// (<see cref="Bench"/>), «combine» (<see cref="CombineServer"/>, <see cref="BenchRules"/>) and the recipes the team has
    /// made this run (<see cref="KnownRecipes"/>); the blueprints and chess pieces a house gets; the double espresso's ram,
    /// the robots and devices the upgraded screwdriver took apart, the hammer's holes, the robot sensors lying on the floor.
    /// </summary>
    public sealed class GameCrafting
    {
        // the scene's one-of-a-kind objects it uses (null when there is none)
        static Car TheCar => Car.Active;

        readonly GameManager m_Game;

        internal GameCrafting(GameManager owner)
        {
            m_Game = owner;
        }

        public void ApplyCrafting(int known, int lastCombine)
        {
            m_Game.KnownRecipes = known;
            m_Game.LastCombine = lastCombine;
        }

        /// <summary>Whether a player at <paramref name="position"/> can work at the car's bench.</summary>
        public bool AtBench(Vector3 position)
        {
            var bench = TheCar != null ? TheCar.Bench : null;
            return bench != null && ServerReach.WithinFlat(position, bench.Point, bench.Reach + 0.6f)
                   && Mathf.Abs(position.y - bench.Point.y) < 2.2f;
        }

        /// <summary>Server: «combine» — the bench's things become what their recipe makes, or (no recipe) one of them may break.</summary>
        public void CombineServer(PlayerController player)
        {
            if (player == null || player.Downed || !AtBench(player.transform.position) || !BenchRules.CanCombine(m_Game.Bench.Items.Count)) return;
            player.Noise.MadeServer(UseNoise.Radius(Audio.GameSound.Craft, Tuning.Player.Noise));
            var book = m_Game.Book;
            var rng = new System.Random(LevelRandom.Mix(m_Game.Level.RunSeed, Salt.CraftBreak, ++Combines));
            var o = BenchRules.Combine(m_Game.Bench.Items, book, rng, Tuning.Items.Crafting.BreakChance);
            int count = (m_Game.LastCombine >> 16) + 1;
            if (o.Recipe >= 0)
            {
                byte made = book.Get(o.Recipe).Result;
                m_Game.Bench.Clear();
                if (m_Game.Bench.FindSpot(made, out var x, out var y, out var rot)) m_Game.Bench.Add(made, ItemCatalog.FreshColor(made, 0), x, y, rot);
                m_Game.KnownRecipes |= 1 << o.Recipe;
                m_Game.LastCombine = count << 16 | made << 8 | (int)GameManager.BenchOutcome.Made;
                m_Game.Stats.NoteServer(player, StatKind.Pickups);
                return;
            }
            if (o.Broken >= 0)
            {
                var broken = m_Game.Bench.Items[o.Broken];
                m_Game.Bench.Take(broken);
                m_Game.LastCombine = count << 16 | broken.Shape << 8 | (int)GameManager.BenchOutcome.Broke;
                return;
            }
            m_Game.LastCombine = count << 16 | (int)GameManager.BenchOutcome.Failed;
        }

        /// <summary>Server: how many times something was put together this run (each has its own luck).</summary>
        internal int Combines;

        /// <summary>Server: a new run — the bench is empty, nothing is known yet.</summary>
        public void ClearCraftingServer()
        {
            m_Game.Bench.Clear();
            m_Game.KnownRecipes = 0;
            m_Game.LastCombine = 0;
        }

        /// <summary>The team's hack slots now: one more while anyone carries an upgraded keyboard (every peer: backpacks are replicated).</summary>
        internal int CraftedHackSlots()
        {
            bool upgraded = false;
            foreach (var p in PlayerController.All)
                if (p.TryGetComponent<PlayerInventory>(out var inv) && inv.Backpack.CarriesExactly(ItemCatalog.ProKeyboard)) { upgraded = true; break; }
            return CraftedRules.HackSlots(Tuning.Player.Interaction.MaxHacked, upgraded, Tuning.Items.Crafted);
        }

        internal readonly HashSet<Detector> Unscrewed = new();

        /// <summary>Server: a player under a double espresso ran into a robot — it is out for a while (no hack slot taken).</summary>
        public void RamServer(PlayerController player, Detector robot, float seconds)
        {
            robot.HackServer(seconds);
            NoiseSystem.EmitServer(robot.transform.position, 8f);
        }

        /// <summary>
        /// Server: the upgraded screwdriver took a robot or a device apart (not a hack) — it is off for good (it never wakes, it takes no slot) and
        /// its innards fall out (a circuit board, wires, a chip: fuel).
        /// </summary>
        public bool UnscrewServer(PlayerController player, Detector device)
        {
            if (device == null || Unscrewed.Contains(device)) return false;
            Unscrewed.Add(device);
            m_Game.Hacks.Hacked.Remove(device);
            device.HackServer(0f); // for good
            m_Game.Hacks.SyncHackSlots();
            var rng = new System.Random(LevelRandom.Mix(m_Game.Level.Seed, Salt.Unscrewed, Unscrewed.Count));
            var at = device.Position;
            foreach (var shape in CraftedRules.UnscrewDrops(rng, Tuning.Items.Crafted))
            {
                var p = at + new Vector3((float)rng.NextDouble() - 0.5f, -0.1f, (float)rng.NextDouble() - 0.5f) * 0.4f;
                m_Game.SpawnItemServer(shape, ItemCatalog.FreshColor(shape, 0), p, rng.Next(360));
            }
            m_Game.Stats.NoteHackServer(player);
            return true;
        }

        /// <summary>Server: the hammer hit the floor at <paramref name="point"/> — a hole there if one may be knocked (false if not).</summary>
        public bool BreakFloorServer(PlayerController player, Vector3 point)
        {
            var layout = ActiveLevel.Layout;
            if (m_Game.Phase != RunPhase.Playing || layout == null || !ActiveLevel.Ready) return false;
            int floor = FloorHoles.FloorAt(point.y);
            var cells = FloorHoles.CellsAt(point, Tuning.Items.Crafted.HoleSize);
            if (!FloorHoles.CanBreak(layout, floor, cells, HolesMade())) return false;
            // nothing standing over it (a desk, a shelf: the hole is in an open bit of floor)
            var r = FloorHoles.Metres(cells);
            var centre = new Vector3(r.center.x, LevelLayout.FloorY(floor) + 0.6f, r.center.y);
            foreach (var c in Physics.OverlapBox(centre, new Vector3(r.width / 2f - 0.05f, 0.5f, r.height / 2f - 0.05f), Quaternion.identity, LevelMetrics.SolidAndCeilingMask & ~(LevelMetrics.PlayersMask | LevelMetrics.LooseMask), QueryTriggerInteraction.Ignore))
                if (c.GetComponentInParent<PlayerController>() == null && c.GetComponentInParent<WorldItem>() == null && c.attachedRigidbody == null)
                    return false;
            m_Game.OpenedKeys.Add(OpenKeys.Hole(floor, cells.x, cells.y));
            NoiseSystem.EmitServer(point, Tuning.Items.Crafted.HoleNoise);
            return true;
        }

        /// <summary>The holes knocked in this house so far (every peer: keys of <see cref="Opened"/>).</summary>
        IEnumerable<(int floor, RectInt cells)> HolesMade()
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Tuning.Items.Crafted.HoleSize / HousePlan.Res));
            foreach (int key in m_Game.OpenedKeys.Of(OpenKind.Hole))
            {
                var (f, x, z) = OpenKeys.HoleOf(key);
                yield return (f, new RectInt(x, z, n, n));
            }
        }

        /// <summary>The floor holes this peer has cut in the house it stands in: gone with the house.</summary>
        sealed class HouseHoles
        {
            public readonly HashSet<int> Cut = new();
            public int Seen = -1;
        }

        readonly Scoped<HouseHoles> m_House = new(Scope.House, () => new HouseHoles());

        IEnumerator<bool> m_Restyle;

        /// <summary>Every peer, every frame: a new hole key cuts its hole into the built house, then the style is put on again over a few frames.</summary>
        internal void UpdateHoles()
        {
            if (m_Restyle != null && !FrameBudget.Run(m_Restyle)) m_Restyle = null;
            var h = m_House.Value;
            var layout = ActiveLevel.Layout;
            // (the keys are this house's only once it is the house being played: on the drive the old house's are still there)
            if (!ActiveLevel.Ready || ActiveLevel.Root == null || layout == null || layout.Seed != m_Game.Level.Seed || m_Game.OpenedKeys.VersionOf(OpenKind.Hole) == h.Seen) return;
            h.Seen = m_Game.OpenedKeys.VersionOf(OpenKind.Hole);
            bool cut = false;
            foreach (var (f, cells) in HolesMade())
            {
                if (!h.Cut.Add(OpenKeys.Hole(f, cells.x, cells.y)) || !FloorHoles.CanBreak(layout, f, cells)) continue;
                FloorHoles.Cut(f, cells);
                cut = true;
            }
            if (cut) m_Restyle = VisualStyles.ReapplySteps().GetEnumerator();
        }

        float m_SensorsAt;

        Dictionary<Detector, Vector3> m_SeenAt = new(), m_SeenNow = new(); // where the robots round the sensors stood last time, and stand now
        /// <summary>A sensor knows where the robots this much beyond its range stand too, metres: one that comes into range has a speed already.</summary>
        const float SensorMargin = 3f;

        /// <summary>
        /// Server, a few times a second: every robot sensor lying on a floor marks the moving robots it sees — as a press of
        /// the mark key does (seen through walls by the whole team).
        /// </summary>
        internal void UpdateRoboSensorsServer()
        {
            if (WorldItem.Sensors.Count == 0) { m_SeenAt.Clear(); return; }
            if (Time.time < m_SensorsAt) return;
            float dt = Time.time - m_SensorsAt + 0.25f;
            m_SensorsAt = Time.time + 0.25f;
            var s = Tuning.Items.Crafted;
            var team = Tuning.Player.Team;
            m_SeenNow.Clear();
            foreach (var item in WorldItem.Sensors)
            {
                if (item.Taking || (item.Body != null && !item.Body.IsSleeping() && item.Body.linearVelocity.sqrMagnitude > 0.01f)) continue;
                var eye = item.transform.position + Vector3.up * 0.15f;
                foreach (var d in Detector.Around(eye, s.SensorRange + SensorMargin))
                {
                    if (d is not RobotController || d.IsHacked) continue;
                    var at = d.transform.position;
                    float speed = m_SeenAt.TryGetValue(d, out var was) ? (at - was).magnitude / Mathf.Max(0.05f, dt) : 0f;
                    m_SeenNow[d] = at;
                    var target = d.Position;
                    if (d.IsMarked || !CraftedRules.SensorSees(target - eye, item.transform.forward, speed, s)) continue;
                    if (Physics.Linecast(eye, target, out var hit, LevelMetrics.SightMask, QueryTriggerInteraction.Ignore)
                        && hit.collider.GetComponentInParent<Detector>() != d && hit.collider.GetComponentInParent<WorldItem>() != item) continue;
                    d.MarkServer(Session.ServerTimeF + team.MarkDuration);
                    m_Game.Link.BroadcastPing(ulong.MaxValue, PingKind.Enemy, target, d.NetId);
                }
            }
            (m_SeenAt, m_SeenNow) = (m_SeenNow, m_SeenAt);
        }

        /// <summary>
        /// Server, a new house: its blueprints (a recipe each) and, for every chess detector the team has (on a player, in
        /// the bed, on the bench), its chess pieces — on spots the loot left free.
        /// </summary>
        internal int SpawnCraftingLoot(LevelLayout layout, int seed, List<LootPlanner.Loot> loot)
        {
            var s = Tuning.Items.Crafting;
            var rng = new System.Random(LevelRandom.Mix(seed, Salt.Blueprints, 0));
            var things = new List<(byte shape, byte color)>();
            int recipes = m_Game.Book.Recipes.Count;
            for (int i = 0; i < s.BlueprintsPerHouse && recipes > 0; i++) things.Add((ItemCatalog.Blueprint, (byte)rng.Next(recipes)));
            var chessRng = new System.Random(LevelRandom.Mix(seed, Salt.ChessPieces, 0));
            int detectors = ChessDetectors();
            for (int i = 0; i < detectors * s.ChessPerDetector; i++)
            {
                byte piece = CraftedRules.ChessPiece(chessRng, s.ChessWeights);
                things.Add((piece, ItemCatalog.FreshColor(piece, 0)));
            }
            int total = 0;
            var spots = LootPlanner.Extras(layout, rng, things.Count, loot, Tuning.Level.Loot.MinSpacing);
            for (int i = 0; i < things.Count && i < spots.Count; i++)
                total += m_Game.SpawnItemServer(things[i].shape, things[i].color, spots[i], rng.Next(360)).Value;
            // cassettes, each a random song (a stream of their own: the rest keeps its places) — before the radio is built
            // too: found first, they are a reason to build it
            {
                var tapes = new System.Random(LevelRandom.Mix(seed, Salt.Cassettes, 0));
                int n = Mathf.Max(0, GameUpgradeBench.UpgradeSettings.CassettesPerHouse);
                var at = LootPlanner.Extras(layout, tapes, n, loot, Tuning.Level.Loot.MinSpacing);
                for (int i = 0; i < n && i < at.Count; i++)
                    total += m_Game.SpawnItemServer(ItemCatalog.Cassette, (byte)tapes.Next(ItemCatalog.CassetteSongs), at[i], tapes.Next(360)).Value;
            }
            return total;
        }

        /// <summary>How many chess detectors the team has: on the players, in the car's bed, on the bench, its shelves and in the stash.</summary>
        int ChessDetectors()
        {
            int n = 0;
            foreach (var p in PlayerController.All)
                if (p.TryGetComponent<PlayerInventory>(out var inv)) n += inv.Items.Count(e => e.Shape == ItemCatalog.ChessDetector);
            n += m_Game.Cargo.Items.Count(e => e.Shape == ItemCatalog.ChessDetector);
            n += m_Game.Bench.Items.Count(e => e.Shape == ItemCatalog.ChessDetector);
            foreach (var crate in m_Game.Crates) n += crate.Items.Count(e => e.Shape == ItemCatalog.ChessDetector);
            n += m_Game.Stash.Items.Count(e => e.Shape == ItemCatalog.ChessDetector);
            return n;
        }
    }
}
