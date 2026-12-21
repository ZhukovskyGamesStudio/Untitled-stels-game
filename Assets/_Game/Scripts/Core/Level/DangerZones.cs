using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// How far the machines have made a part of the house their own (Docs/HouseZones.md). Saved in layouts: append only —
    /// so the order of the values is not the order of danger: compare with <see cref="DangerZones.Rank"/>.
    /// </summary>
    public enum DangerZone : byte
    {
        /// <summary>Living: as the people left it, the robots have hardly begun. Service staff only (they snitch, they do not fight), next to no traps.</summary>
        Green,
        /// <summary>Workshop: half taken apart and sorted, the robots at work. Guards, traps.</summary>
        Yellow,
        /// <summary>Core: what the machines took the house for. The worst of it and the best loot.</summary>
        Red,
        /// <summary>Dead: ruined or flooded, not worth the machines' while. No servant goes there but on a hunt; renegades live there.</summary>
        Dead,
    }

    /// <summary>A set of danger zones (where a thing may stand): one bit per <see cref="DangerZone"/> value.</summary>
    [System.Flags]
    public enum ZoneMask : byte
    {
        None = 0,
        Green = 1 << (int)DangerZone.Green,
        Yellow = 1 << (int)DangerZone.Yellow,
        Red = 1 << (int)DangerZone.Red,
        Dead = 1 << (int)DangerZone.Dead,
        Any = Green | Yellow | Red | Dead,
    }

    /// <summary>Tuning of the danger zones of a house (LevelConfig → Security → Danger).</summary>
    [System.Serializable]
    public class DangerSettings
    {
        [Tooltip("Zones at all: off = the whole house is yellow (the rules before the zones).")]
        public bool Enabled = true;
        [Tooltip("Share of the house's floor that is the core, red (never the way from the entry to the exit, never a corridor or a stair hall).")]
        [Range(0f, 1f)] [SerializeField] internal float RedShare = 0.2f;
        [Tooltip("Share of the house's floor that is the workshop, yellow: the rooms round the core.")]
        [Range(0f, 1f)] [SerializeField] internal float YellowShare = 0.4f;
        [Tooltip("First house (0-based) with red rooms.")]
        [SerializeField] internal int RedFromHouse = 0;
        [Tooltip("How much chance moves a room up or down the order (0: the core grows from the deepest room).")]
        [SerializeField] internal float Jitter = 0.3f;
        [Tooltip("Chance that a trap, a device or a camera picked for a green room stays there (the rest move deeper).")]
        [Range(0f, 1f)] [SerializeField] internal float GreenTraps = 0.15f;
        [Tooltip("Loot value bonus in a green, a yellow and a red room.")]
        [SerializeField] internal int[] LootBonus = { 0, 6, 14 };
        [Tooltip("How much likelier a robot is to stand in a room of its own zone than in a more dangerous one.")]
        [SerializeField] internal float OwnZoneWeight = 2.5f;

        [Header("Dead zone")]
        [Tooltip("Chance that a house has dead parts (ruined or flooded rooms the machines leave alone).")]
        [Range(0f, 1f)] [SerializeField] internal float DeadChance = 0.8f;
        [Tooltip("First house (0-based) with dead parts.")]
        [SerializeField] internal int DeadFromHouse = 0;
        [Tooltip("Share of the house's floor that may be dead, at most.")]
        [Range(0f, 1f)] [SerializeField] internal float DeadShare = 0.1f;
        [Tooltip("Dead parts of a house, at most (each a few rooms that hang together).")]
        [SerializeField] internal int DeadParts = 2;
        [Tooltip("Rooms of one dead part, at most.")]
        [SerializeField] internal int DeadPartRooms = 3;
        [Tooltip("Chance that a dead part on the ground floor is flooded rather than ruined.")]
        [Range(0f, 1f)] [SerializeField] internal float FloodChance = 0.6f;
        [Tooltip("Loot value bonus in a dead room (between the living and the workshop: the robots never cleared it).")]
        [SerializeField] internal int DeadLootBonus = 4;
        [Tooltip("Chance that a dead part without a renegade gets one (the renegades live where the servants do not go).")]
        [Range(0f, 1f)] [SerializeField] internal float DeadRenegadeChance = 0.75f;
        [Tooltip("For so long after an alarm a servant searches the dead rooms too, s.")]
        public float DeadSearchTime = 60f;

        [Tooltip("How the zones lie in most houses: one core, green is what the core and the workshop leave.")]
        public DangerSpread Spread = new();
        [Tooltip("How the zones lie in a hospital: several small cores on different floors, a small living part round the entry, the workshop between.")]
        [SerializeField] internal DangerSpread HospitalSpread = new() { GreenShare = 0.2f, Hearts = 3, CoreReach = 14f };

        /// <summary>How the zones lie in a house of this kind.</summary>
        public DangerSpread SpreadOf(HouseKind kind) => kind == HouseKind.Hospital && HospitalSpread != null ? HospitalSpread : Spread ?? new DangerSpread();

        public int LootBonusOf(DangerZone z) => z == DangerZone.Dead ? DeadLootBonus
            : LootBonus == null || LootBonus.Length == 0 ? 0 : LootBonus[Mathf.Min((int)z, LootBonus.Length - 1)];
    }

    /// <summary>How the zones of a house lie: how many cores, how far each reaches, how big the living part is.</summary>
    [System.Serializable]
    public class DangerSpread
    {
        [Tooltip("Share of the house's floor that is living, green, the rooms nearest the entry (0: green is whatever the core and the workshop leave — then the workshop is YellowShare). Above 0 every other room is the workshop.")]
        [Range(0f, 1f)] [SerializeField] internal float GreenShare;
        [Tooltip("Cores of a house, each grown from its own heart, on different floors where it can; the red share is split between them.")]
        [Min(1)] [SerializeField] internal int Hearts = 1;
        [Tooltip("A core room lies on its heart's floor, at most so far from the heart, m (0: anywhere, through the corridors).")]
        [Min(0f)] [SerializeField] internal float CoreReach;
    }

    /// <summary>
    /// The danger zones of a house (pure, from the seed), as regions: the core (red) is the rooms round the house's heart —
    /// what the machines took it for (the vault, or the deepest room of the kind they use: the hospital's theatres, the
    /// offices' servers…); the workshop (yellow) is the rooms nearest the core; the living part (green) is the rest, the
    /// entry and its neighbours always. The rooms of the shortest way from the entry to the exit are never red. Then a few
    /// out-of-the-way rooms far from the core turn dead (ruined or flooded, <see cref="LevelLayout.Flooded"/>). Last, a gallery
    /// over a workshop's hall takes the hall's zone (<see cref="Galleries"/>). A hospital laid out program first has them from
    /// its brief instead (<see cref="FromBrief"/>): a department's zone is its rooms'.
    /// </summary>
    public static class DangerZones
    {
        /// <summary>The zone is one of the set.</summary>
        public static bool In(ZoneMask mask, DangerZone z) => (mask & (ZoneMask)(1 << (int)z)) != 0;

        /// <summary>The room a point on the floor (a prop's position) lies in is in one of the zones (outside every room: <see cref="LevelLayout.ZoneOf"/> of −1).</summary>
        public static bool In(LevelLayout l, ZoneMask mask, Vector3 at) => In(mask, l.ZoneAt(at));

        /// <summary>Order of danger: living and dead 0, workshop 1, core 2.</summary>
        public static int Rank(DangerZone z) => z switch { DangerZone.Yellow => 1, DangerZone.Red => 2, _ => 0 };

        /// <summary>Assigns <see cref="LevelLayout.Zones"/> and <see cref="LevelLayout.Flooded"/>.</summary>
        public static void Assign(LevelLayout l, DangerSettings s)
        {
            s ??= new DangerSettings();
            int n = l.Plan.Rooms.Count;
            var zones = new DangerZone[n];
            l.Zones = zones;
            l.Flooded = new bool[n];
            if (!s.Enabled)
            {
                for (int i = 0; i < n; i++) zones[i] = DangerZone.Yellow;
                return;
            }
            int entry = l.EntryRoom >= 0 ? l.EntryRoom : l.LobbyRoom;
            var graph = new RoomGraph(l.Plan, l.Stairs, Passage.Robots);
            var steps = graph.Steps(entry);
            var safe = WayOut(l, graph, steps, entry);
            var calm = new HashSet<int> { entry };
            foreach (int r in graph.Neighbours(entry)) calm.Add(r);
            if (l.Plan.FromBrief)
            {
                FromBrief(l, s, safe, calm);
                Galleries(l, safe, calm);
                return;
            }

            int deepest = 1;
            foreach (int d in steps) deepest = Mathf.Max(deepest, d);
            float total = 0f;
            var jitter = new float[n];
            for (int i = 0; i < n; i++)
            {
                total += l.Plan.Rooms[i].Area;
                var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.DangerZones, i));
                jitter[i] = s.Jitter * ((float)rng.NextDouble() - 0.5f);
            }
            float Depth(int i) => steps[i] < 0 ? 1f : steps[i] / (float)deepest;

            var spread = s.SpreadOf(l.PlanKind);
            int hearts = Mathf.Max(1, spread.Hearts);

            // the cores: each from its heart, the nearest rooms that may be red, by walk (through corridors too)
            var core = new HashSet<int>();
            bool CoreMay(int i) => !safe.Contains(i) && !calm.Contains(i) && !RoomTraits.Circulation(l.Plan.Rooms[i].Type) && steps[i] >= 0 && !core.Contains(i);
            if (l.LevelIndex >= s.RedFromHouse)
            {
                var floors = new HashSet<int>();
                for (int h = 0; h < hearts; h++)
                {
                    int heart = -1;
                    float best = float.MinValue;
                    for (int i = 0; i < n; i++)
                    {
                        if (!CoreMay(i)) continue;
                        // (the next heart on another floor where there is one, and away from the cores it would join)
                        float score = Depth(i) + jitter[i] + (HeartType(l.PlanKind, l.Plan.Rooms[i].Type) ? 0.6f : 0f) + (i == l.VaultRoom ? 10f : 0f)
                            - (floors.Contains(l.Plan.Rooms[i].Floor) ? 2f : 0f) - (Touches(i) ? 3f : 0f);
                        if (score > best) { best = score; heart = i; }
                    }
                    if (heart < 0) break;
                    floors.Add(l.Plan.Rooms[heart].Floor);
                    Grow(heart, s.RedShare * total / hearts);
                }
            }

            // a room next to a core, or one corridor away from it
            bool Touches(int i)
            {
                foreach (int o in graph.Neighbours(i))
                {
                    if (core.Contains(o)) return true;
                    if (RoomTraits.Circulation(l.Plan.Rooms[o].Type))
                        foreach (int o2 in graph.Neighbours(o)) if (core.Contains(o2)) return true;
                }
                return false;
            }

            // grown room by room: a room joins when it opens onto this core or onto a corridor next to it (one corridor
            // between at most), within its reach; the likeliest first — the house's heart type, then the deeper one
            void Grow(int heart, float budget)
            {
                var own = new List<int> { heart };
                var at = l.Plan.Rooms[heart];
                bool Reach(int i) => spread.CoreReach <= 0f || l.Plan.Rooms[i].Floor == at.Floor
                    && new Vector2(l.Plan.Rooms[i].Center.x - at.Center.x, l.Plan.Rooms[i].Center.z - at.Center.z).magnitude <= spread.CoreReach;
                float Pull(int i) => (HeartType(l.PlanKind, l.Plan.Rooms[i].Type) ? 1f : 0f) + Depth(i) + jitter[i];
                int Better(int a, int b) => a < 0 || Pull(b) > Pull(a) || (Pull(b) == Pull(a) && b < a) ? b : a;
                core.Add(heart);
                zones[heart] = DangerZone.Red;
                float red = at.Area;
                while (red < budget)
                {
                    int next = -1;
                    foreach (int c in own)
                        foreach (int o in graph.Neighbours(c))
                        {
                            if (CoreMay(o) && Reach(o)) next = Better(next, o);
                            else if (RoomTraits.Circulation(l.Plan.Rooms[o].Type))
                                foreach (int o2 in graph.Neighbours(o))
                                    if (CoreMay(o2) && Reach(o2)) next = Better(next, o2);
                        }
                    if (next < 0) break;
                    own.Add(next);
                    core.Add(next);
                    zones[next] = DangerZone.Red;
                    red += l.Plan.Rooms[next].Area;
                }
            }

            // the workshop: the rooms nearest the core (with the corridors that serve it); the vault and the charging room at least
            var fromCore = Steps(graph, n, core.Count > 0 ? core : new HashSet<int> { DeepestOf(steps) });
            var rest = new List<int>();
            for (int i = 0; i < n; i++) if (!core.Contains(i) && !calm.Contains(i)) rest.Add(i);
            float Near(int i) => (fromCore[i] < 0 ? 99f : fromCore[i]) - Depth(i) * 0.5f + jitter[i];
            rest.Sort((a, b) => Near(a) != Near(b) ? Near(a).CompareTo(Near(b)) : a.CompareTo(b));
            if (spread.GreenShare > 0f)
            {
                // a living part round the entry, the nearest rooms by walk up to its share; the rest is the workshop
                float green = 0f;
                foreach (int i in calm) green += l.Plan.Rooms[i].Area;
                float FromEntry(int i) => (steps[i] < 0 ? 99f : steps[i]) + jitter[i];
                rest.Sort((a, b) => FromEntry(a) != FromEntry(b) ? FromEntry(a).CompareTo(FromEntry(b)) : a.CompareTo(b));
                foreach (int i in rest)
                {
                    if (green < spread.GreenShare * total && i != l.VaultRoom && !l.IsChargingRoom(i)) green += l.Plan.Rooms[i].Area;
                    else zones[i] = DangerZone.Yellow;
                }
            }
            else
            {
                float yellow = 0f;
                foreach (int i in rest)
                    if (yellow < s.YellowShare * total || i == l.VaultRoom || l.IsChargingRoom(i))
                    {
                        zones[i] = DangerZone.Yellow;
                        yellow += l.Plan.Rooms[i].Area;
                    }
            }

            DeadParts(l, s, graph, safe, calm, fromCore, total);
            Galleries(l, safe, calm);
        }

        /// <summary>
        /// The zones of a hospital's brief: each room its department's — the lobby and the living department green, the
        /// workshop departments yellow, a core's inner rooms red (its claimed rooms, then the ones farthest from the floor's
        /// other departments and from its stairs' halls, up to its share of its floor area: a core is entered through a workshop edge) — the
        /// corridors and stair halls yellow but the ones by the entry; the brief's dead rooms dead, a department's part on the ground
        /// floor flooded by chance. The house's number still decides whether it has a core and dead rooms at all; the way out is
        /// never red nor dead.
        /// </summary>
        static void FromBrief(LevelLayout l, DangerSettings s, HashSet<int> safe, HashSet<int> calm)
        {
            var rooms = l.Plan.Rooms;
            var cores = new List<BriefDepartment>();
            foreach (var r in rooms)
            {
                var d = r.Department;
                l.Zones[r.Id] = calm.Contains(r.Id) || r.Id == l.LobbyRoom || d is { Danger: DangerZone.Green } ? DangerZone.Green : DangerZone.Yellow;
                if (d is { Core: true } && !cores.Contains(d)) cores.Add(d);
            }
            if (l.LevelIndex >= s.RedFromHouse)
                foreach (var d in cores)
                {
                    var own = rooms.FindAll(r => r.Department == d && r.Landmark == Landmark.None && !safe.Contains(r.Id) && !calm.Contains(r.Id));
                    float total = 0f, red = 0f;
                    foreach (var r in rooms) if (r.Department == d) total += r.Area;
                    var inner = new Dictionary<int, float>();
                    foreach (var r in own)
                    {
                        float edge = float.MaxValue; // to the nearest room that is not the core's: another department's, a stair hall
                        foreach (var o in rooms)
                            if (o.Floor == r.Floor && o.Department != d && o.Type != RoomType.Corridor) edge = Mathf.Min(edge, (o.Center - r.Center).magnitude);
                        inner[r.Id] = (Needed(r) ? 1000f : 0f) + edge;
                    }
                    own.Sort((a, b) => inner[a.Id] != inner[b.Id] ? inner[b.Id].CompareTo(inner[a.Id]) : a.Id.CompareTo(b.Id));
                    foreach (var r in own)
                    {
                        if (!Needed(r) && red + r.Area * 0.5f > d.CoreShare * total) break;
                        l.Zones[r.Id] = DangerZone.Red;
                        red += r.Area;
                    }
                }
            // (the storage room and a main job that found no place in the brief's room stay where they are: never dead)
            if (l.LevelIndex < s.DeadFromHouse) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.DeadZones, 0));
            var flooded = new Dictionary<BriefDepartment, bool>();
            foreach (var r in rooms)
            {
                if (!r.BriefDead || safe.Contains(r.Id) || calm.Contains(r.Id) || r.Id == l.EntryRoom || r.Id == l.ExitRoom || r.Id == l.VaultRoom
                    || r.Id == l.StorageRoom || r.Id == l.HiddenRoom || r.Id == l.SealedRoom || l.HoldsCage(r.Id)) continue;
                if (!flooded.TryGetValue(r.Department, out bool wet)) flooded[r.Department] = wet = r.Floor == 0 && rng.NextDouble() < s.FloodChance;
                l.Zones[r.Id] = DangerZone.Dead;
                l.Flooded[r.Id] = wet;
            }

            static bool Needed(PlanRoom r) => r.Claim is BriefClaim.MainJob or BriefClaim.Charging or BriefClaim.ControlRoom;
        }

        /// <summary>
        /// A gallery over a workshop's hall is part of the hall (it burns its light, <see cref="RoomLighting.LitBy"/>): it
        /// takes the hall's zone — lamps, map, robots and traps agree. Never into the core when it is a corridor or lies on
        /// the way out (then the workshop), nor into a dead hall's ruin (it keeps its own); the entry and its neighbours, the
        /// vault, the charging and the storage room keep theirs.
        /// </summary>
        static void Galleries(LevelLayout l, HashSet<int> safe, HashSet<int> calm)
        {
            for (int i = 0; i < l.Zones.Length; i++)
            {
                int hall = RoomLighting.LitBy(l.Plan, l.Plan.Rooms[i]);
                if (hall == i || i == l.VaultRoom || i == l.EntryRoom || i == l.LobbyRoom || l.IsChargingRoom(i) || i == l.StorageRoom || calm.Contains(i)) continue;
                var z = l.Zones[hall];
                if (z == DangerZone.Dead || l.Zones[i] == DangerZone.Dead) continue;
                if (z == DangerZone.Red && (safe.Contains(i) || RoomTraits.Circulation(l.Plan.Rooms[i].Type))) z = DangerZone.Yellow;
                l.Zones[i] = z;
            }
        }

        /// <summary>A room of the kind the machines took this house for: where its core grows from.</summary>
        public static bool HeartType(HouseKind kind, RoomType t) => kind switch
        {
            HouseKind.Hospital => t is RoomType.Operating or RoomType.Imaging or RoomType.Lab or RoomType.Pharmacy or RoomType.IntensiveCare,
            HouseKind.Garage => t is RoomType.Workshop or RoomType.PaintBooth,
            HouseKind.Warehouse => t is RoomType.Storage or RoomType.Server,
            HouseKind.Abandoned => t is RoomType.Server or RoomType.Lab or RoomType.ControlRoom,
            HouseKind.Apartments => false,
            _ => t is RoomType.Server or RoomType.ControlRoom,
        };

        /// <summary>
        /// The dead parts: a few rooms that hang together, far from the core, off the way out, of no use to anyone (not the
        /// entry, the exit, the main job (the vault, the hostage's cage), the storage, the charging, the control or the hidden room), out of the way (dead
        /// ends first). A part on the ground floor is flooded by chance, the rest ruined.
        /// </summary>
        static void DeadParts(LevelLayout l, DangerSettings s, RoomGraph graph, HashSet<int> safe, HashSet<int> calm, int[] fromCore, float total)
        {
            if (l.LevelIndex < s.DeadFromHouse || s.DeadShare <= 0f || s.DeadParts <= 0) return;
            var rng = new System.Random(LevelRandom.Mix(l.Seed, Salt.DeadZones, 0));
            if (rng.NextDouble() >= s.DeadChance) return;
            int n = l.Zones.Length;
            bool May(int i)
            {
                var r = l.Plan.Rooms[i];
                return l.Zones[i] != DangerZone.Red && !safe.Contains(i) && !calm.Contains(i) && !RoomTraits.Circulation(r.Type)
                    && r.Type is not (RoomType.Utility or RoomType.ChargingStation or RoomType.ControlRoom)
                    && i != l.EntryRoom && i != l.ExitRoom && i != l.VaultRoom && !l.HoldsCage(i) && i != l.StorageRoom && !l.IsChargingRoom(i) && i != l.HiddenRoom;
            }
            int farthest = 1;
            foreach (int f in fromCore) farthest = Mathf.Max(farthest, f);
            float dead = 0f;
            for (int part = 0; part < s.DeadParts; part++)
            {
                int seed = -1;
                float best = float.MinValue;
                for (int i = 0; i < n; i++)
                {
                    if (!May(i) || l.Zones[i] == DangerZone.Dead) continue;
                    int ways = 0;
                    foreach (int _ in graph.Neighbours(i)) ways++;
                    float score = (fromCore[i] < 0 ? 1f : fromCore[i] / (float)farthest) + (ways <= 1 ? 0.4f : 0f) + 0.3f * (float)rng.NextDouble();
                    if (score > best) { best = score; seed = i; }
                }
                if (seed < 0 || dead + l.Plan.Rooms[seed].Area > s.DeadShare * total) return;
                bool flooded = l.Plan.Rooms[seed].Floor == 0 && rng.NextDouble() < s.FloodChance;
                var grown = new List<int> { seed };
                for (int k = 0; k < grown.Count && grown.Count < s.DeadPartRooms; k++)
                    foreach (int o in graph.Neighbours(grown[k]))
                        if (grown.Count < s.DeadPartRooms && May(o) && l.Zones[o] != DangerZone.Dead && !grown.Contains(o)
                            && l.Plan.Rooms[o].Floor == l.Plan.Rooms[seed].Floor && dead + Area(l, grown) + l.Plan.Rooms[o].Area <= s.DeadShare * total)
                            grown.Add(o);
                foreach (int i in grown)
                {
                    l.Zones[i] = DangerZone.Dead;
                    l.Flooded[i] = flooded;
                    dead += l.Plan.Rooms[i].Area;
                }
            }
        }

        static float Area(LevelLayout l, List<int> rooms)
        {
            float a = 0f;
            foreach (int i in rooms) a += l.Plan.Rooms[i].Area;
            return a;
        }

        static int DeepestOf(int[] steps)
        {
            int best = 0;
            for (int i = 0; i < steps.Length; i++) if (steps[i] > steps[best]) best = i;
            return best;
        }

        /// <summary>Steps from the nearest of <paramref name="from"/> per room (−1: not reached).</summary>
        static int[] Steps(RoomGraph graph, int n, HashSet<int> from)
        {
            var steps = new int[n];
            for (int i = 0; i < n; i++) steps[i] = -1;
            var q = new Queue<int>();
            foreach (int f in from) if (f >= 0 && f < n) { steps[f] = 0; q.Enqueue(f); }
            while (q.Count > 0)
            {
                int r = q.Dequeue();
                foreach (int o in graph.Neighbours(r))
                    if (steps[o] < 0) { steps[o] = steps[r] + 1; q.Enqueue(o); }
            }
            return steps;
        }

        /// <summary>The rooms of the shortest way from the entry to the exit (both ends with it); the walked ways first, then any way a player has.</summary>
        static HashSet<int> WayOut(LevelLayout l, RoomGraph graph, int[] steps, int entry)
        {
            var way = new HashSet<int> { entry };
            int exit = l.ExitRoom;
            if (exit < 0 || exit >= steps.Length) return way;
            if (steps[exit] < 0)
            {
                graph = new RoomGraph(l.Plan, l.Stairs, Passage.Players);
                steps = graph.Steps(entry);
                if (steps[exit] < 0) { way.Add(exit); return way; }
            }
            for (int at = exit; at != entry;)
            {
                way.Add(at);
                int next = -1;
                foreach (int o in graph.Neighbours(at))
                    if (steps[o] == steps[at] - 1 && (next < 0 || o < next)) next = o;
                if (next < 0) break;
                at = next;
            }
            return way;
        }

        /// <summary>The exit can be walked to from the entry without entering a red room (what <see cref="Assign"/> promises).</summary>
        public static bool WayOutAvoidsRed(LevelLayout l)
        {
            int entry = l.EntryRoom >= 0 ? l.EntryRoom : l.LobbyRoom, exit = l.ExitRoom;
            if (exit < 0 || l.Zones == null) return true;
            var closed = new HashSet<int>();
            for (int i = 0; i < l.Zones.Length; i++) if (l.Zones[i] == DangerZone.Red) closed.Add(i);
            if (closed.Contains(entry) || closed.Contains(exit)) return false;
            if (new RoomGraph(l.Plan, l.Stairs, Passage.Robots).Steps(entry, -1, closed)[exit] >= 0) return true;
            // (an exit only a player's ways lead to: those ways, then)
            return new RoomGraph(l.Plan, l.Stairs, Passage.Robots).Steps(entry)[exit] < 0
                && new RoomGraph(l.Plan, l.Stairs, Passage.Players).Steps(entry, -1, closed)[exit] >= 0;
        }

        /// <summary>
        /// A servant of zone <paramref name="own"/> makes its rounds in a room of zone <paramref name="room"/>: never in a
        /// calmer one than its own, never in a dead one — unless it is hunting intruders (<paramref name="hunting"/>).
        /// </summary>
        public static bool Patrols(DangerZone own, DangerZone room, bool hunting = false)
            => room == DangerZone.Dead ? hunting : Rank(room) >= Rank(own);

        /// <summary>The zone of the more dangerous side of a doorway (a trap in it guards that side); dead counts as calm.</summary>
        public static DangerZone Of(LevelLayout l, Doorway d)
        {
            var a = l.ZoneOf(d.RoomA);
            var b = l.ZoneOf(d.RoomB);
            return Rank(a) != Rank(b) ? (Rank(a) > Rank(b) ? a : b) : a == DangerZone.Dead || b == DangerZone.Dead ? DangerZone.Dead : a;
        }

        /// <summary>No trap, device or camera belongs here: a dead room, or a doorway with nothing but dead and living on its sides.</summary>
        public static bool Untouched(DangerZone z) => z == DangerZone.Dead;
    }
}
