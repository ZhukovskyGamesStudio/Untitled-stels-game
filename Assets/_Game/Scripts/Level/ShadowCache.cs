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
        /// Another of them, which the moon (the sun) does not see either: the furniture of rooms its light falls into nowhere
        /// (<see cref="PropBatches.TellSky"/>). What a lamp leaves to the cache or draws itself is always both (<see cref="Layers"/>).
        /// </summary>
        public const int NoSkyLayer = 21;

        /// <summary>The static shadow meshes' layers in a light's culling mask.</summary>
        public const int Layers = 1 << Layer | 1 << NoSkyLayer;

        /// <summary>An object on one of the static shadow meshes' layers.</summary>
        public static bool IsStatic(GameObject go) => go.layer == Layer || go.layer == NoSkyLayer;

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
            // (not before the game's content is in: there is no house to draw)
            && Stealth.Game.Boot.Root != null && (Stealth.Configs.Tuning.Player?.Picture?.ShadowCache ?? true);

        /// <summary>The static shadow meshes of the house now standing: what a lamp's cache tile is drawn of.</summary>
        static readonly List<MeshRenderer> s_Casters = new();

        /// <summary>Grows whenever the static casters change (<see cref="StaleSince"/> tells which tiles that spoils).</summary>
        public static int Version { get; private set; }

        /// <summary>A change of the casters since a version: where it was (a caster put in or taken out), or everywhere.</summary>
        struct Change
        {
            public int Version;
            public Bounds Where { get; init; }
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

        /// <summary>
        /// <see cref="StaleSince"/> for a tile in use: one found fresh is stamped with the current version — no change since
        /// reaches it, so it is good as of now. Without the stamp a tile checked fresh every frame kept its old version and,
        /// once <see cref="KeepChanges"/> changes anywhere had been forgotten, every tile in use went stale in one frame.
        /// </summary>
        public static bool CheckStale(ref int since, Vector3 at, float reach)
        {
            if (StaleSince(since, at, reach)) return true;
            since = Version;
            return false;
        }

        static readonly Vector3[] s_Pyramid = new Vector3[5];

        /// <summary>How far outside the camera's view a face must lie to be skipped: room for the receiver's normal
        /// offset, the temporal jitter and a pixel's tent of samples (Lossless optimization review, G4).</summary>
        public const float FaceMargin = 1f;

        /// <summary>
        /// Whether a pixel of this camera may read the face: the pyramid from the lamp through the face's own frustum
        /// (its projection, the guard band included), long enough to reach the lamp's range along every direction of
        /// it, is not wholly outside one of the camera's planes. False only when certain.
        /// </summary>
        public static bool FaceSeen(Matrix4x4 view, Matrix4x4 proj, Vector3 light, float range, Plane[] camera)
        {
            var inv = (proj * view).inverse;
            var far = inv.MultiplyPoint(new Vector3(0f, 0f, 1f));
            float along = Vector3.Distance(far, light);
            if (!(along > 1e-4f) || float.IsNaN(along)) return true;
            float stretch = Mathf.Max(1f, range * 1.01f / along);
            s_Pyramid[0] = light;
            int k = 1;
            for (int y = -1; y <= 1; y += 2)
                for (int x = -1; x <= 1; x += 2)
                {
                    var corner = inv.MultiplyPoint(new Vector3(x, y, 1f));
                    if (float.IsNaN(corner.x) || float.IsInfinity(corner.x)) return true;
                    s_Pyramid[k++] = light + (corner - light) * stretch;
                }
            foreach (var plane in camera)
            {
                bool allOut = true;
                foreach (var p in s_Pyramid)
                    if (plane.GetDistanceToPoint(p) >= -FaceMargin) { allOut = false; break; }
                if (allOut) return false;
            }
            return true;
        }

        public static IReadOnlyList<MeshRenderer> Casters => s_Casters;

        /// <summary>
        /// Each caster's bounds as it was put in (by index, with <see cref="Casters"/>): a cached caster does not move — a
        /// static shadow mesh never, a thing at rest leaves the cache at its first move — so a tile redraw tests these instead
        /// of asking every renderer for its bounds, once a lamp and not once a face (Lossless optimization review, H2).
        /// </summary>
        public static IReadOnlyList<Bounds> CasterBounds => s_Bounds;

        static readonly List<Bounds> s_Bounds = new();

        /// <summary>
        /// Each caster's mesh filter and its place as it was put in (by index, with <see cref="Casters"/>; a cached caster does
        /// not move): entering a room draws thousands of casters in one frame, and each asked the engine for both again for
        /// every face that sees it (Lossless optimization review, H-A).
        /// </summary>
        public static IReadOnlyList<MeshFilter> CasterFilters => s_Filters;
        public static IReadOnlyList<Matrix4x4> CasterPlaces => s_Places;

        static readonly List<MeshFilter> s_Filters = new();
        static readonly List<Matrix4x4> s_Places = new();
        static readonly Dictionary<MeshRenderer, int> s_Index = new();

        static void Put(MeshRenderer r)
        {
            if (s_Index.ContainsKey(r)) return;
            s_Index[r] = s_Casters.Count;
            s_Casters.Add(r);
            s_Bounds.Add(r.bounds);
            s_Filters.Add(r.TryGetComponent<MeshFilter>(out var mf) ? mf : null);
            s_Places.Add(r.localToWorldMatrix);
        }

        /// <summary>Takes a caster out by swapping the last into its place (no shifting of thousands): false if it was not in.</summary>
        static bool Take(MeshRenderer r)
        {
            if (!s_Index.TryGetValue(r, out int i)) return false;
            int last = s_Casters.Count - 1;
            if (i != last)
            {
                s_Casters[i] = s_Casters[last];
                s_Bounds[i] = s_Bounds[last];
                s_Filters[i] = s_Filters[last];
                s_Places[i] = s_Places[last];
                s_Index[s_Casters[i]] = i;
            }
            s_Casters.RemoveAt(last);
            s_Bounds.RemoveAt(last);
            s_Filters.RemoveAt(last);
            s_Places.RemoveAt(last);
            s_Index.Remove(r);
            return true;
        }

        /// <summary>A static shadow mesh put in the house (<see cref="MeshBatcher.SpawnShadows"/>).</summary>
        public static void Add(MeshRenderer r)
        {
            if (r == null) return;
            Put(r);
            TouchAll();
        }

        /// <summary>A thing come to rest casts from the cache (<see cref="ShadowRests"/>): the tiles that reach it are drawn anew with it.</summary>
        /// <remarks>With <paramref name="touch"/> false the caller touches once for all the parts of a thing (one change, not one a part).</remarks>
        public static void Hold(MeshRenderer r, bool touch = true)
        {
            if (r == null) return;
            Put(r);
            if (touch) Touch(r.bounds);
        }

        /// <summary>A thing at rest moves again: out of the cache, the tiles that reached it where it was (<paramref name="was"/>) drawn anew.</summary>
        public static void Release(MeshRenderer r, Bounds was, bool touch = true)
        {
            Take(r);
            if (touch) Touch(was);
        }

        /// <summary>A static shadow mesh taken down (its merge undone).</summary>
        public static void Remove(MeshRenderer r)
        {
            if (Take(r)) TouchAll();
        }

        /// <summary>The static shadow meshes of a merge being undone (or a house taken down): the casters that are gone are dropped.</summary>
        public static void Prune()
        {
            int before = s_Casters.Count;
            for (int i = s_Casters.Count - 1; i >= 0; i--)
                if (s_Casters[i] == null) Take(s_Casters[i]);
            if (s_Casters.Count != before) TouchAll();
        }

        /// <summary>A house taken down: none of its casters stays (they are destroyed bit by bit after it).</summary>
        public static void Forget()
        {
            s_Casters.Clear();
            s_Bounds.Clear();
            s_Filters.Clear();
            s_Places.Clear();
            s_Index.Clear();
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
                if (!r.enabled || r.forceRenderingOff || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off || IsStatic(r.gameObject)) continue;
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
            s_Bounds.Clear();
            s_Filters.Clear();
            s_Places.Clear();
            s_Index.Clear();
            TouchAll();
            Enabled = default;
            s_Unsupported = default;
            Version = default;
            s_Changes.Clear();
            s_Forgotten = default;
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
