using System.Collections.Generic;
using Stealth.Level;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Items
{
    /// <summary>Tuning of loot in a house (LevelConfig).</summary>
    [System.Serializable]
    public class LootSettings
    {
        [Tooltip("Items in the first house.")]
        [SerializeField] internal int BaseItems = 6;
        [Tooltip("More items per house.")]
        [SerializeField] internal int ItemsPerHouse = 2;
        [Tooltip("One more item per this many hundreds of m² of rooms (corridors and halls not counted). At 3 a hospital of 5800 m² had a thing per 137 m² of floor, half as dense as the garage: the first quota was 27 rooms of searching.")]
        [SerializeField] internal float RoomsPerExtraItem = 1.5f;
        [Tooltip("How dense the loot lies by team size (1, 2, 3, 4… players; the last repeats).")]
        [SerializeField] internal float[] ByPlayers = { 1f, 1.15f, 1.3f, 1.45f, 1.6f, 1.75f };
        [Tooltip("Items never lie closer than this, meters.")]
        public float MinSpacing = 1.5f;
        [Tooltip("All of the above so many times over. With half of it hidden in the furniture (InStorageShare) at 1.4 as much lies in the open as when 0.3 of a house without it was hidden: what is more is all in drawers and cupboards. The quotas (RunConfig) grew by the same.")]
        [SerializeField] internal float Amount = 1.4f;
        [Tooltip("Share of the loot hidden in drawers and lockers (it appears when that part is opened); the rest lies in the open.")]
        [Range(0, 1)] public float InStorageShare = 0.5f;
        [Tooltip("Share of the loot lying on the floor (open floor of a room, clear of the furniture) instead of on desks and shelves: dropped, forgotten — and what the workers pick up first.")]
        [Range(0, 1)] [SerializeField] internal float FloorShare = 0.25f;
        [Tooltip("What the loot is (shape id and weight): shovel, flashlight, battery. Empty = shovels only.")]
        public ItemCatalog.LootWeight[] Table = { new() { Item = "shovel", Weight = 1 } };

        [Header("Value bonus (shifts colours towards valuable ones)")]
        public int BonusPerHouse = 2;
        [SerializeField] internal int BonusPerFloor = 4;
        [Tooltip("Dark rooms are riskier and richer.")]
        [SerializeField] internal int DarkRoomBonus = 6;

        [Header("Locations")]
        [Tooltip("An office has more things lying around (× this) and rarer ones (+ this colour bonus).")]
        [SerializeField] internal float OfficeItems = 1.5f;
        [SerializeField] internal int OfficeBonus = 6;
        [Tooltip("The hidden room: this many items in it first, and richer ones.")]
        [SerializeField] internal int HiddenRoomItems = 3;
        [SerializeField] internal int HiddenRoomBonus = 14;
        [Tooltip("Value bonus in the deepest room of the house (steps from the lobby), less on the way there: the best things lie deep inside.")]
        [SerializeField] internal int DepthBonus = 8;
        [Tooltip("Behind a key door (the key is a detour): this many items there first, and richer and bigger ones.")]
        [SerializeField] internal int KeyRoomItems = 3;
        [SerializeField] internal int KeyRoomBonus = 12;
        [Tooltip("A spot this rich (the sum of the bonuses above: deep, dark, high up, an office…) gets the more valuable of two draws of the loot table — things have a fixed rarity, a rich spot finds the rarer ones more often.")]
        [SerializeField] internal int RichBonus = 14;

        [Header("Furniture's own things")]
        [Tooltip("Books on bookcases, paper in toilet cubicles, junk in bins (PropDressing): on top of the loot above.")]
        public DressingSettings Dressing = new();
    }

    /// <summary>Server-side loot placement rules (pure, unit tested).</summary>
    public static class LootPlanner
    {
        public struct Loot
        {
            public Vector3 Position { get; init; }
            public int Shape;
            public int Color;
        }

        /// <summary>How many items a building gets: grows with the level and the number of rooms.</summary>
        public static int ItemCount(LevelLayout l, LootSettings s = null)
        {
            s ??= new LootSettings();
            int count = s.BaseItems + l.LevelIndex * s.ItemsPerHouse + Mathf.FloorToInt(l.RoomUnits / Mathf.Max(0.1f, s.RoomsPerExtraItem));
            if (l.Location == Location.Office) count = Mathf.RoundToInt(count * s.OfficeItems);
            count = Mathf.RoundToInt(count * s.Amount * TeamShare.Of(s.ByPlayers, l.Players));
            // the budget is the value the tetris loot had: fewer items when the table's are worth more, more when less
            return Mathf.RoundToInt(count * ItemCatalog.ItemsPerOldItem());
        }

        /// <summary>
        /// Picks loot positions: round-robin over floors (every floor gets loot), never closer than
        /// <see cref="LootSettings.MinSpacing"/> to each other. Value bonus: higher floors and dark rooms are richer.
        /// Never worth less than <paramref name="minValue"/> (the house holds its quota twice over): more things, then better ones.
        /// </summary>
        public static List<Loot> Plan(LevelLayout l, System.Random rng, LootSettings s = null, float minValue = 0f, DangerSettings danger = null)
        {
            s ??= new LootSettings();
            float spacing = s.MinSpacing;
            var byFloor = new List<List<Vector3>>();
            for (int f = 0; f < l.Floors; f++) byFloor.Add(new List<Vector3>());
            foreach (var spot in l.ItemSpots) byFloor[Mathf.Clamp(LevelLayout.FloorOf(spot.y), 0, l.Floors - 1)].Add(spot);

            int want = ItemCount(l, s);
            var result = new List<Loot>();
            var onFloor = FloorLoot(l, s, spacing);
            var behind = KeyRegions(l);
            int RegionOf(Vector3 p)
            {
                var room = l.Plan.RoomAt(p + Vector3.up * 0.3f);
                if (room == null) return -1;
                for (int k = 0; k < behind.Count; k++) if (behind[k].Contains(room.Id)) return k;
                return -1;
            }
            RoomRule RuleAt(Vector3 p) => RoomRules.For(l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Type ?? RoomType.Office, l.RoomRules);
            int Bonus(Vector3 p) => RuleAt(p).LootBonus + l.LevelIndex * s.BonusPerHouse + LevelLayout.FloorOf(p.y) * s.BonusPerFloor
                + (l.IsDarkAt(p + Vector3.up * 0.5f) ? s.DarkRoomBonus : 0)
                + (l.Location == Location.Office ? s.OfficeBonus : 0)
                + (InHidden(p) ? s.HiddenRoomBonus : 0)
                + Mathf.RoundToInt(s.DepthBonus * l.DepthShare(l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id ?? -1))
                + (RegionOf(p) >= 0 ? s.KeyRoomBonus : 0)
                + (danger != null ? danger.LootBonusOf(l.ZoneAt(p)) : 0);
            bool InHidden(Vector3 p) => l.HiddenRoom >= 0 && l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Id == l.HiddenRoom;
            // in a room worth the detour the shape is the bigger of two draws (bigger things are worth more)
            int Shape(Vector3 p)
            {
                // from the loot table (shovels, flashlights, batteries…; canned food only in kitchens, books mostly in libraries)
                var room = l.Plan.RoomAt(p + Vector3.up * 0.3f)?.Type;
                int a = ItemCatalog.LootShape(rng, room);
                // the room's type says how big a thing lies in it (a kitchen: small things)
                var rule = RuleAt(p);
                for (int k = 0; k < 6 && !RoomRules.LootFits(rule, ItemCatalog.Cells(a)); k++) a = ItemCatalog.LootShape(rng, room);
                // things have a fixed rarity now: a rich spot (deep, dark, high up…) gets the more valuable of two draws
                if (!InHidden(p) && RegionOf(p) < 0 && Bonus(p) < s.RichBonus) return a;
                int b = ItemCatalog.LootShape(rng, room);
                return ItemCatalog.Value(b, 0) > ItemCatalog.Value(a, 0) ? b : a;
            }
            // the hidden room and the parts behind key doors are worth finding: a few things there first
            void First(System.Func<Vector3, bool> inside, int count)
            {
                int placed = 0;
                foreach (var spots in byFloor)
                    for (int i = spots.Count - 1; i >= 0 && placed < count && result.Count < want; i--)
                    {
                        if (!inside(spots[i])) continue;
                        var p = spots[i];
                        spots.RemoveAt(i);
                        if (result.Exists(r => (r.Position - p).sqrMagnitude < spacing * spacing)) continue;
                        { int shape = Shape(p); result.Add(new Loot { Position = p, Shape = shape, Color = ItemCatalog.FreshColor(shape, ItemCatalog.RandomColor(rng, Bonus(p))) }); }
                        placed++;
                    }
            }
            if (l.HiddenRoom >= 0) First(InHidden, s.HiddenRoomItems);
            for (int k = 0; k < behind.Count; k++)
            {
                // behind a key door: things there first; a bare room gets them on its floor
                int region = k;
                int spots = 0;
                foreach (var list in byFloor) foreach (var q in list) if (RegionOf(q) == region) spots++;
                if (spots < s.KeyRoomItems)
                    foreach (var q in FloorSpots(l, behind[k], s.KeyRoomItems - spots, spacing))
                        byFloor[Mathf.Clamp(LevelLayout.FloorOf(q.y), 0, l.Floors - 1)].Add(q);
                First(p => RegionOf(p) == region, s.KeyRoomItems);
            }
            int floor = 0, misses = 0;
            while (result.Count < want && misses < l.Floors)
            {
                // now and then off the floor of a room instead of a desk or a shelf
                var spots = byFloor[floor];
                var loose = onFloor[floor];
                if (loose.Count > 0 && (spots.Count == 0 || rng.NextDouble() < s.FloorShare)) spots = loose;
                floor = (floor + 1) % l.Floors;
                bool placed = false;
                while (spots.Count > 0 && !placed)
                {
                    int i = rng.Next(spots.Count);
                    var p = spots[i];
                    spots.RemoveAt(i);
                    if (result.Exists(r => (r.Position - p).sqrMagnitude < spacing * spacing)) continue;
                    { int shape = Shape(p); result.Add(new Loot { Position = p, Shape = shape, Color = ItemCatalog.FreshColor(shape, ItemCatalog.RandomColor(rng, Bonus(p))) }); }
                    placed = true;
                }
                misses = placed ? 0 : misses + 1;
            }
            Enrich(l, rng, result, byFloor, onFloor, spacing, minValue, Shape);
            return result;
        }

        /// <summary>What these things burn for.</summary>
        public static int ValueOf(List<Loot> loot)
        {
            int total = 0;
            foreach (var t in loot) total += ItemCatalog.Value(t.Shape, t.Color);
            return total;
        }

        /// <summary>Brings the loot up to <paramref name="minValue"/>: more things on spots still free, then the cheapest ones exchanged for better.</summary>
        static void Enrich(LevelLayout l, System.Random rng, List<Loot> loot, List<List<Vector3>> byFloor, List<List<Vector3>> onFloor,
            float spacing, float minValue, System.Func<Vector3, int> shapeAt)
        {
            int total = ValueOf(loot);
            if (total >= minValue) return;
            var free = new List<Vector3>();
            foreach (var spots in byFloor) free.AddRange(spots);
            foreach (var spots in onFloor) free.AddRange(spots);
            void Fill()
            {
                while (total < minValue && free.Count > 0)
                {
                    int i = rng.Next(free.Count);
                    var p = free[i];
                    free.RemoveAt(i);
                    if (loot.Exists(r => (r.Position - p).sqrMagnitude < spacing * spacing)) continue;
                    int shape = shapeAt(p);
                    var thing = new Loot { Position = p, Shape = shape, Color = ItemCatalog.FreshColor(shape, 0) };
                    loot.Add(thing);
                    total += ItemCatalog.Value(thing.Shape, thing.Color);
                }
            }
            Fill();
            // no spot left: the best of a few draws in place of the cheapest, round after round
            for (int round = 0; round < 4 && total < minValue; round++)
            {
                var order = new List<int>();
                for (int i = 0; i < loot.Count; i++) order.Add(i);
                order.Sort((a, b) =>
                {
                    int by = ItemCatalog.Value(loot[a].Shape, loot[a].Color).CompareTo(ItemCatalog.Value(loot[b].Shape, loot[b].Color));
                    return by != 0 ? by : a.CompareTo(b);
                });
                foreach (int i in order)
                {
                    if (total >= minValue) break;
                    var t = loot[i];
                    int was = ItemCatalog.Value(t.Shape, t.Color), best = was;
                    var room = l.Plan.RoomAt(t.Position + Vector3.up * 0.3f)?.Type;
                    var rule = RoomRules.For(room ?? RoomType.Office, l.RoomRules);
                    for (int k = 0; k < 8; k++)
                    {
                        int shape = ItemCatalog.LootShape(rng, room);
                        if (!RoomRules.LootFits(rule, ItemCatalog.Cells(shape))) continue;
                        byte color = (byte)ItemCatalog.FreshColor(shape, 0);
                        int value = ItemCatalog.Value(shape, color);
                        if (value <= best) continue;
                        best = value;
                        t.Shape = shape;
                        t.Color = color;
                    }
                    if (best <= was) continue;
                    loot[i] = t;
                    total += best - was;
                }
            }
            if (total >= minValue || l.Plan == null) return;
            // a small house and a big team: more of the rooms' open floor
            foreach (var r in l.Plan.Rooms)
                if (r.Id != l.LobbyRoom && r.Id != l.StorageRoom && r.Id != l.VaultRoom && r.Area >= 6f)
                    free.AddRange(FloorSpots(l, new HashSet<int> { r.Id }, Mathf.CeilToInt(r.Area / 12f), spacing));
            Fill();
        }

        /// <summary>
        /// Spots for <paramref name="count"/> more things (the blueprints, the chess detector's pieces): loot spots no loot
        /// took, at least <paramref name="spacing"/> from the loot and from each other, spread over the floors (the same
        /// draw on every run of the house).
        /// </summary>
        public static List<Vector3> Extras(LevelLayout l, System.Random rng, int count, IReadOnlyList<Loot> loot, float spacing)
        {
            var result = new List<Vector3>();
            if (count <= 0 || l == null) return result;
            var free = new List<Vector3>();
            foreach (var p in l.ItemSpots)
            {
                bool near = false;
                if (loot != null) foreach (var t in loot) if ((t.Position - p).sqrMagnitude < spacing * spacing) { near = true; break; }
                if (!near) free.Add(p);
            }
            // first a spot per floor in turn, then any
            int floor = rng.Next(Mathf.Max(1, l.Floors)), misses = 0;
            while (result.Count < count && free.Count > 0 && misses <= l.Floors)
            {
                var onFloor = free.FindAll(p => LevelLayout.FloorOf(p.y) == floor);
                floor = (floor + 1) % Mathf.Max(1, l.Floors);
                if (onFloor.Count == 0) { misses++; continue; }
                misses = 0;
                var pick = onFloor[rng.Next(onFloor.Count)];
                free.Remove(pick);
                if (result.Exists(r => (r - pick).sqrMagnitude < spacing * spacing)) continue;
                result.Add(pick);
            }
            while (result.Count < count && free.Count > 0)
            {
                int i = rng.Next(free.Count);
                result.Add(free[i]);
                free.RemoveAt(i);
            }
            return result;
        }

        /// <summary>
        /// Spots on the open floor for <see cref="LootSettings.FloorShare"/>, by floor: one per room (not the lobby with its
        /// hatch, the storage room — the workers' — or the vault), not by a hatch.
        /// </summary>
        static List<List<Vector3>> FloorLoot(LevelLayout l, LootSettings s, float spacing)
        {
            var byFloor = new List<List<Vector3>>();
            for (int f = 0; f < l.Floors; f++) byFloor.Add(new List<Vector3>());
            if (s.FloorShare <= 0f || l.Plan == null) return byFloor;
            var one = new HashSet<int>();
            foreach (var r in l.Plan.Rooms)
            {
                if (r.Id == l.LobbyRoom || r.Id == l.StorageRoom || r.Id == l.VaultRoom || r.Area < 6f) continue;
                one.Clear();
                one.Add(r.Id);
                foreach (var p in FloorSpots(l, one, 1, spacing))
                {
                    if (FlatMath.Length(p - l.HatchPosition) < 2.5f || FlatMath.Length(p - l.ExitHatchPosition) < 2.5f) continue;
                    byFloor[Mathf.Clamp(r.Floor, 0, l.Floors - 1)].Add(p);
                }
            }
            return byFloor;
        }

        /// <summary>A point on the floor clear of every piece of furniture on it: outside its footprint grown by <paramref name="margin"/>.</summary>
        public static bool ClearOfFurniture(LevelLayout l, Vector3 p, int floor, float margin)
        {
            foreach (var prop in l.Props)
            {
                if (LevelLayout.FloorOf(prop.Position.y + 0.1f) != floor) continue;
                var d = p - prop.Position;
                if (d.x * d.x + d.z * d.z > 9f) continue; // nothing is 3 m from its middle to its edge
                var local = Quaternion.Euler(0f, -prop.RotationY, 0f) * new Vector3(d.x, 0f, d.z);
                var f = PropFootprints.FootprintOf(prop.Kind);
                if (local.x >= f.xMin - margin && local.x <= f.xMax + margin && local.z >= f.yMin - margin && local.z <= f.yMax + margin)
                    return false;
            }
            return true;
        }

        /// <summary>The parts of the house behind each key door (the key is a detour: things worth it lie there). One set of room ids per door.</summary>
        public static List<HashSet<int>> KeyRegions(LevelLayout l)
        {
            var list = new List<HashSet<int>>();
            foreach (var k in l.KeyDoors) list.Add(new HashSet<int>(k.Rooms));
            return list;
        }

        /// <summary>
        /// Up to <paramref name="count"/> spots on the floor of these rooms, clear of the furniture (0.35 m round any piece's
        /// footprint, 0.6 m from the walls) and apart from each other — for a room that has nothing to lay a thing on.
        /// </summary>
        public static List<Vector3> FloorSpots(LevelLayout l, HashSet<int> rooms, int count, float spacing)
        {
            var found = new List<Vector3>();
            var plan = l.Plan;
            foreach (int id in rooms)
            {
                if (id < 0 || id >= plan.Rooms.Count) continue;
                var r = plan.Rooms[id];
                float y = LevelLayout.FloorY(r.Floor);
                // from the room's middle outwards: the middle is the room, the edges are walls and furniture
                var c = new Vector2(r.Center.x, r.Center.z);
                var cells = new List<Vector2>();
                for (float x = r.Bounds.xMin + 0.75f; x < r.Bounds.xMax - 0.5f; x += 0.5f)
                    for (float z = r.Bounds.yMin + 0.75f; z < r.Bounds.yMax - 0.5f; z += 0.5f)
                        cells.Add(new Vector2(x, z));
                cells.Sort((a, b) => (a - c).sqrMagnitude.CompareTo((b - c).sqrMagnitude));
                foreach (var q in cells)
                {
                    if (found.Count >= count) return found;
                    bool inside = true;
                    foreach (var d in new[] { Vector2.zero, new Vector2(0.6f, 0), new Vector2(-0.6f, 0), new Vector2(0, 0.6f), new Vector2(0, -0.6f) })
                        if (plan.RoomAt(new Vector3(q.x + d.x, y + 0.3f, q.y + d.y))?.Id != id) { inside = false; break; }
                    if (!inside) continue;
                    var p = new Vector3(q.x, y + 0.02f, q.y);
                    if (!ClearOfFurniture(l, p, r.Floor, 0.35f) || found.Exists(o => (o - p).magnitude < spacing)) continue;
                    found.Add(p);
                }
            }
            return found;
        }
    }
}
