using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The room lamps' shadows of what never moves, drawn once and kept (2026-12-01, P31): the house's shadow meshes
    /// (<see cref="MeshBatcher.BakeShadows"/>) sit on their own layer (<see cref="Layer"/>) that the room lamps leave out
    /// of their culling mask, so the pipeline draws only what moves (players, robots, doors, drawers) into a lamp's shadow
    /// every frame; <see cref="ShadowCacheFeature"/> draws the shadow meshes into a cache tile per lamp face, once, with
    /// the pipeline's own matrices and bias, and each frame lays the tile over the pipeline's shadow map (the nearer depth
    /// wins). Every shader reads the shadow map as before. Rendering only, every peer.
    /// </summary>
    public static class ShadowCache
    {
        /// <summary>The layer of the static shadow meshes ("StaticShadow"): no lamp of a room sees it, the moon does.</summary>
        public const int Layer = 20;

        /// <summary>
        /// Lamps leave the static shadows of the house now standing to the cache: decided once a house, as it starts to be
        /// built (<see cref="Begin"/>) — its shadow meshes' layer and its lamps' masks are set then, so a change of the
        /// player's setting (<see cref="Stealth.Player.GameSettings.ShadowCache"/>) shows from the next house.
        /// </summary>
        public static bool Enabled { get; private set; }

        /// <summary>A house starts to be built: whether its lamps use the cache (the player's setting, the tuning, -noshadowcache).</summary>
        public static void Begin()
        {
            Enabled = Wanted;
            // (the pipeline's shadow pass not as the cache expects — an engine update: the lamps keep drawing the house's shadows)
            if (!ShadowCacheFeature.Supported && !s_Unsupported) { s_Unsupported = true; Debug.LogWarning("[ShadowCache] the pipeline's shadow pass is not as expected (an engine or URP update?): no cache, lamps draw every shadow"); }
        }

        static bool s_Unsupported;

        static bool Wanted => ShadowCacheFeature.Supported && !Stealth.Game.DevFlags.NoShadowCache && Stealth.Player.GameSettings.ShadowCache
            // (not before the game's content is in: the tuning read here would load it all before the boot screen is drawn)
            && Stealth.Game.Boot.Root != null && (Stealth.Configs.Tuning.Player?.Picture?.ShadowCache ?? true);

        /// <summary>The static shadow meshes of the house now standing: what a lamp's cache tile is drawn of.</summary>
        static readonly List<MeshRenderer> s_Casters = new();

        /// <summary>Grows whenever the static casters change (<see cref="StaleSince"/> tells which tiles that spoils).</summary>
        public static int Version { get; private set; }

        /// <summary>A change of the casters since a version: where it was (a caster put in or taken out), or everywhere.</summary>
        struct Change
        {
            public int Version;
            public Bounds Where;
        }

        /// <summary>The recent changes made somewhere (oldest first); one made everywhere empties the list.</summary>
        static readonly List<Change> s_Changes = new();

        /// <summary>Tiles drawn at this version or before are stale whatever they reach: what changed since is no longer listed.</summary>
        static int s_Forgotten;

        /// <summary>How many changes made somewhere are remembered (a door opening and shutting makes two).</summary>
        const int KeepChanges = 256;

        /// <summary>Casters changed in this box (a thing came to rest or moved again): only the tiles that reach it are stale.</summary>
        public static void Touch(Bounds where)
        {
            Version++;
            s_Changes.Add(new Change { Version = Version, Where = where });
            if (s_Changes.Count <= KeepChanges) return;
            s_Forgotten = s_Changes[0].Version;
            s_Changes.RemoveAt(0);
        }

        /// <summary>Casters changed all over (a house built or taken down): every tile is stale.</summary>
        static void TouchAll()
        {
            Version++;
            s_Changes.Clear();
            s_Forgotten = Version;
        }

        /// <summary>
        /// Whether a tile drawn at <paramref name="since"/> for a lamp at <paramref name="at"/> reaching <paramref name="reach"/>
        /// must be drawn anew: something changed since within its reach, or everywhere.
        /// </summary>
        public static bool StaleSince(int since, Vector3 at, float reach)
        {
            if (since == Version) return false;
            if (since < s_Forgotten) return true;
            foreach (var c in s_Changes)
                if (c.Version > since && c.Where.SqrDistance(at) <= reach * reach) return true;
            return false;
        }

        public static IReadOnlyList<MeshRenderer> Casters => s_Casters;

        /// <summary>A static shadow mesh put in the house (<see cref="MeshBatcher.SpawnShadows"/>).</summary>
        public static void Add(MeshRenderer r)
        {
            if (r == null) return;
            s_Casters.Add(r);
            TouchAll();
        }

        /// <summary>A thing come to rest casts from the cache (<see cref="ShadowRests"/>): the tiles that reach it are drawn anew with it.</summary>
        public static void Hold(MeshRenderer r)
        {
            if (r == null) return;
            s_Casters.Add(r);
            Touch(r.bounds);
        }

        /// <summary>A thing at rest moves again: out of the cache, the tiles that reached it where it was (<paramref name="was"/>) drawn anew.</summary>
        public static void Release(MeshRenderer r, Bounds was)
        {
            s_Casters.Remove(r);
            Touch(was);
        }

        /// <summary>A static shadow mesh taken down (its merge undone).</summary>
        public static void Remove(MeshRenderer r)
        {
            if (s_Casters.Remove(r)) TouchAll();
        }

        /// <summary>The static shadow meshes of a merge being undone (or a house taken down): the casters that are gone are dropped.</summary>
        public static void Prune()
        {
            int before = s_Casters.Count;
            s_Casters.RemoveAll(r => r == null);
            if (s_Casters.Count != before) TouchAll();
        }

        /// <summary>A house taken down: none of its casters stays (they are destroyed bit by bit after it).</summary>
        public static void Forget()
        {
            s_Casters.Clear();
            TouchAll();
        }

        /// <summary>The cache is no good any more (a new house, a merge undone): every tile is drawn anew when next needed.</summary>
        public static void Invalidate() => TouchAll();

        /// <summary>
        /// What still casts into the room lamps' shadows every frame (dev tooling, the cache's log): the house's renderers
        /// that cast, not on the cache's layer, by the kind of thing they belong to — what to cache next.
        /// </summary>
        public static string LiveCasters()
        {
            var root = ActiveLevel.Root;
            if (root == null) return "no house";
            var counts = new Dictionary<string, int>();
            int total = 0;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off || r.gameObject.layer == Layer) continue;
                string kind = r.GetComponentInParent<Items.Storage>() != null ? "storage" : r.GetComponentInParent<AutoDoor>() != null ? "door"
                    : r.GetComponentInParent<Interactable>() != null ? "interactable" : r.GetComponentInParent<KeepUnmerged>() != null ? "keep-unmerged" : null;
                if (kind == null)
                {
                    var t = r.transform;
                    while (t.parent != null && t.parent != root.transform) t = t.parent;
                    kind = t.name;
                    int cut = kind.IndexOfAny("_ (0123456789".ToCharArray());
                    if (cut > 0) kind = kind.Substring(0, cut);
                }
                counts[kind] = counts.TryGetValue(kind, out var c) ? c + 1 : 1;
                total++;
            }
            var list = new List<KeyValuePair<string, int>>(counts);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            var sb = new System.Text.StringBuilder($"{total} live casters:");
            for (int i = 0; i < list.Count && i < 14; i++) sb.Append($" {list[i].Key} {list[i].Value},");
            return sb.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            s_Casters.Clear();
            TouchAll();
        }

        /// <summary>
        /// Where tiles of a size go in the cache atlas (pure): a grid of <paramref name="cell"/>-sized cells, a tile of
        /// <paramref name="size"/> takes (size / cell)² of them, aligned; −1 when nothing is free.
        /// </summary>
        public sealed class Grid
        {
            readonly int m_Cells, m_Cell;
            readonly bool[] m_Used;

            public Grid(int atlas, int cell)
            {
                m_Cell = cell;
                m_Cells = atlas / cell;
                m_Used = new bool[m_Cells * m_Cells];
            }

            public int CellSize => m_Cell;

            /// <summary>A free place for a tile of <paramref name="size"/>: the index of its first cell, or −1.</summary>
            public int Take(int size)
            {
                int n = Mathf.Max(1, size / m_Cell);
                for (int y = 0; y + n <= m_Cells; y += n)
                for (int x = 0; x + n <= m_Cells; x += n)
                    if (Free(x, y, n))
                    {
                        Mark(x, y, n, true);
                        return y * m_Cells + x;
                    }
                return -1;
            }

            public void Give(int at, int size)
            {
                if (at < 0) return;
                int n = Mathf.Max(1, size / m_Cell);
                Mark(at % m_Cells, at / m_Cells, n, false);
            }

            public void Clear() => System.Array.Clear(m_Used, 0, m_Used.Length);

            /// <summary>The tile's place in pixels (x, y).</summary>
            public Vector2Int Pixels(int at) => new(at % m_Cells * m_Cell, at / m_Cells * m_Cell);

            bool Free(int x, int y, int n)
            {
                for (int j = y; j < y + n; j++)
                for (int i = x; i < x + n; i++)
                    if (m_Used[j * m_Cells + i]) return false;
                return true;
            }

            void Mark(int x, int y, int n, bool used)
            {
                for (int j = y; j < y + n; j++)
                for (int i = x; i < x + n; i++)
                    m_Used[j * m_Cells + i] = used;
            }
        }
    }
}
