using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.Level
{
    /// <summary>
    /// What moves only now and then — doors, drawers, cupboard doors — casts from the shadow cache while it stands still
    /// (2026-12-01, P31): a thing still for <see cref="SettleSeconds"/> puts its renderers on <see cref="ShadowCache.Layer"/>
    /// (the room lamps leave that layer to the cache) and among the cache's casters; its first move takes them back, and only
    /// the lamp faces that reach it are drawn anew (<see cref="ShadowCache.Touch"/>). The layer changes nothing else: in
    /// Forward+ a light's culling mask picks shadow casters only, never what it lights; every camera, probe, physics mask and
    /// the navmesh take the layer. Rendering only, every peer.
    /// <para>It follows what the merge left to cast for itself: gathered once the merge stands whole
    /// (<see cref="PropBatches.Complete"/>), let go as it is undone (<see cref="PropBatches.Clear"/>).</para>
    /// </summary>
    public static class ShadowRests
    {
        /// <summary>How long a thing stands still before it casts from the cache (a door a robot walks through stays live).</summary>
        public const float SettleSeconds = 1f;

        sealed class Thing
        {
            public Component Owner { get; init; }
            public MeshRenderer[] Parts { get; init; }
            public int[] Layers { get; init; } // each part's own layer (what it goes back to)
            public bool[] Shown { get; init; } // enabled and active, last frame
            public bool[] Held { get; init; } // in the cache now
            public Bounds[] Was { get; init; } // where a held part was when it was put in
            public Vector3[] Position { get; init; }
            public Quaternion[] Rotation { get; init; }
            public Mesh[] Mesh { get; init; } // (a part re-dressed with another mesh moved too)
            public MeshFilter[] Filters { get; init; }
            public Transform[] At { get; init; } // (each part's transform and object, kept)
            public GameObject[] Objects { get; init; }
            public bool Lone { get; init; } // a single piece of furniture: looked at every frame until it has settled
            internal bool Holding;
            internal int Moves;           // (a lone part that keeps moving — a clock hand — stops being followed)
            internal bool Stirred;        // its owner says something of it changed: look at its parts
            public float Still;         // when it last moved
        }

        static readonly List<Thing> s_Things = new();
        static readonly Dictionary<Component, Thing> s_Known = new();
        static int s_Merge = -1; // the merge what is followed was gathered from (PropBatches.Version)

        /// <summary>A lone furniture part that moved this often (or once after it settled) casts itself for good.</summary>
        const int RestlessMoves = 8;

        /// <summary>Parts casting from the cache now (the cache's log).</summary>
        public static int Holding { get; private set; }

        /// <summary>The things followed.</summary>
        internal static int Followed => s_Things.Count;

        /// <summary>
        /// Once a frame, after everything has moved and before the cameras cull (<see cref="LightBudget"/>'s LateUpdate):
        /// the house's doors, storage furniture and unmerged parts are put into the cache or taken out of it.
        /// </summary>
        public static void Settle(float now)
        {
            if (!ShadowCache.Enabled || !PropBatches.Complete) return;
            if (s_Merge != PropBatches.Version)
            {
                s_Merge = PropBatches.Version;
                Gather(ActiveLevel.Root.transform, now);
            }
            Step(now);
        }

        /// <summary>The house's doors and storage furniture as wholes, every other part of its furniture on its own.</summary>
        static void Gather(Transform root, float now)
        {
            foreach (var d in AutoDoor.All)
                if (d != null && d.transform.IsChildOf(root))
                {
                    Track(d, now);
                    TrackFrame(d, d.MovingParts(), now);
                }
            foreach (var s in Items.Storage.All) if (s != null && s.transform.IsChildOf(root)) Track(s, now);
            foreach (var prop in ActiveLevel.Props) if (prop != null) TrackParts(prop, now);
        }

        /// <summary>Whether a part casts for itself, one-sided (a two-sided one only as a door's frame, <see cref="TrackFrame"/>; a merged one casts through its batch).</summary>
        static bool Casts(MeshRenderer r) => Casts(r, false);

        static bool Casts(MeshRenderer r, bool twoSided) =>
            (twoSided ? r.shadowCastingMode == ShadowCastingMode.TwoSided : r.shadowCastingMode is ShadowCastingMode.On or ShadowCastingMode.ShadowsOnly)
            && !PropBatches.IsMerged(r)
            && r.name != StillLamps.AnchorName // (a lamp's own speck must stay live: it keeps the lamp its shadow map)
            && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null;

        /// <summary>Follow a thing: its parts that cast for themselves.</summary>
        public static void Track(Component owner, float now)
        {
            var parts = new List<MeshRenderer>();
            foreach (var r in owner.GetComponentsInChildren<MeshRenderer>(true))
                if (Casts(r)) parts.Add(r);
            Follow(owner, parts.ToArray(), false, now);
        }

        /// <summary>
        /// A door's frame: its two-sided parts (jambs, head, casings — they cast by both faces, ShadowCacheFeature draws both)
        /// that are under none of its <paramref name="moving"/> parts, as a thing of its own under the door's transform. It
        /// never moves, so it settles once and stays in the cache while the leaves swing — the door's stir looks at it too
        /// (<see cref="Stir"/>), and only a frame part that really changed takes it out. The two-sided leaves cast live as
        /// before: a leaf in the cache would draw its lamps' faces anew at every opening and closing.
        /// </summary>
        internal static void TrackFrame(Component door, Transform[] moving, float now)
        {
            var parts = new List<MeshRenderer>();
            foreach (var r in door.GetComponentsInChildren<MeshRenderer>(true))
                if (Casts(r, true) && !Under(r.transform, moving)) parts.Add(r);
            Follow(door.transform, parts.ToArray(), false, now);
        }

        static bool Under(Transform part, Transform[] moving)
        {
            if (moving != null)
                foreach (var m in moving)
                    if (m != null && part.IsChildOf(m)) return true;
            return false;
        }

        /// <summary>
        /// The rest of the furniture (C2): each of its casting parts is followed on its own. It is looked at every frame only
        /// until it has settled; then it casts from the cache like a door and nobody asks it anything — what moves, shows or
        /// hides a part of furniture says so (<see cref="StirParts"/>: a crate's lid, a clock's hands, a console's keys). A part
        /// that keeps moving is dropped and casts itself; people (a hostage) are never followed. Parts with mesh LODs (scans) stay
        /// live, as the cache would draw their first LOD and the camera another.
        /// </summary>
        static void TrackParts(GameObject prop, float now)
        {
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>(true))
                if (Casts(r) && r.GetComponent<MeshFilter>().sharedMesh.lodCount <= 1
                    && r.GetComponentInParent<Player.HumanRig>(true) == null && r.GetComponentInParent<AutoDoor>(true) == null && r.GetComponentInParent<Items.Storage>(true) == null)
                    TrackPart(r, now);
        }

        /// <summary>Follow one part on its own (<see cref="TrackParts"/>; a child mesh of it is followed on its own too).</summary>
        internal static void TrackPart(MeshRenderer part, float now) => Follow(part, new[] { part }, true, now);

        static void Follow(Component owner, MeshRenderer[] parts, bool lone, float now)
        {
            if (parts.Length == 0 || s_Known.ContainsKey(owner)) return;
            int n = parts.Length;
            var t = new Thing
            {
                Owner = owner, Parts = parts, Lone = lone, Layers = new int[n], Shown = new bool[n], Held = new bool[n], Was = new Bounds[n],
                Position = new Vector3[n], Rotation = new Quaternion[n], Mesh = new Mesh[n], Filters = new MeshFilter[n],
                At = new Transform[n], Objects = new GameObject[n], Still = now, Stirred = true,
            };
            for (int k = 0; k < n; k++)
            {
                var p = t.Parts[k];
                t.At[k] = p.transform;
                t.Objects[k] = p.gameObject;
                t.Layers[k] = p.gameObject.layer;
                t.Shown[k] = p.enabled && p.gameObject.activeInHierarchy;
                p.TryGetComponent(out t.Filters[k]);
                t.Mesh[k] = t.Filters[k].sharedMesh;
                p.transform.GetPositionAndRotation(out t.Position[k], out t.Rotation[k]);
            }
            s_Things.Add(t);
            s_Known[owner] = t;
        }

        /// <summary>
        /// Something of a thing changed this frame (a leaf or a drawer posed, a padlock shown or hidden): its parts are
        /// looked at once — the thing itself tells, so the parts of a house's doors and furniture are not polled every frame.
        /// </summary>
        public static void Stir(Component owner)
        {
            if (owner == null) return;
            if (s_Known.TryGetValue(owner, out var t)) t.Stirred = true;
            if (owner is not Transform && s_Known.TryGetValue(owner.transform, out var frame)) frame.Stirred = true; // (a door's frame, TrackFrame)
        }

        static readonly List<MeshRenderer> s_Told = new();

        /// <summary>The same for parts of furniture followed on their own: every one under <paramref name="root"/> (moved, shown, hidden).</summary>
        public static void StirParts(Component root)
        {
            if (root == null || s_Known.Count == 0) return;
            root.GetComponentsInChildren(true, s_Told);
            foreach (var r in s_Told) Stir(r);
            s_Told.Clear();
        }

        /// <summary>Each thing: moved (or a part shown or hidden) — out of the cache; still long enough — into it.</summary>
        public static void Step(float now)
        {
            for (int i = s_Things.Count - 1; i >= 0; i--)
            {
                var t = s_Things[i];
                if (t.Owner == null) { Drop(i); continue; }
                if (t.Stirred || (t.Lone && !t.Holding))
                {
                    t.Stirred = false;
                    if (Moved(t, out bool shifted))
                    {
                        bool held = t.Holding;
                        Wake(t);
                        t.Still = now;
                        if (t.Lone && shifted && (held || ++t.Moves >= RestlessMoves)) { Drop(i); continue; } // (casts itself for good)
                    }
                }
                if (!t.Holding && now - t.Still >= SettleSeconds) Hold(t);
            }
        }

        /// <summary>A thing is followed no more: it casts itself.</summary>
        static void Drop(int i)
        {
            Wake(s_Things[i]);
            s_Known.Remove(s_Things[i].Owner);
            s_Things.RemoveAt(i);
        }

        /// <summary>Stop following everything: what is held goes back to casting itself (a merge undone, a house taken down, a test).</summary>
        public static void Forget()
        {
            foreach (var t in s_Things) Wake(t);
            s_Things.Clear();
            s_Known.Clear();
            s_Merge = -1;
            s_SkyDark = null; // (told again with the next merge)
        }

        // (bit for bit: Unity's == lets a turn under ~0.16° or a move under 10 µm pass as still — a clock's hour hand)
        static bool Same(Vector3 a, Vector3 b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z);
        static bool Same(Quaternion a, Quaternion b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z) && a.w.Equals(b.w);

        /// <summary><paramref name="shifted"/>: a part moved or changed its mesh (not only shown or hidden — a switch).</summary>
        static bool Moved(Thing t, out bool shifted)
        {
            bool moved = false;
            shifted = false;
            for (int k = 0; k < t.Parts.Length; k++)
            {
                var p = t.Parts[k];
                if (p == null)
                {
                    moved |= t.Held[k]; // (a part destroyed in the cache: its tiles are drawn anew once; then the rest still settles)
                    continue;
                }
                // (a room's culling, which hides it only from the cameras for now, does not count: the cache draws it anyway,
                // as its shadow still falls into sight)
                bool shown = p.enabled && t.Objects[k].activeInHierarchy;
                var f = t.Filters[k];
                var mesh = f != null ? f.sharedMesh : null;
                t.At[k].GetPositionAndRotation(out var pos, out var rot);
                // (exact: a door poses its leaf every frame, with the same numbers while it stands)
                bool still = Same(pos, t.Position[k]) && Same(rot, t.Rotation[k]) && mesh == t.Mesh[k];
                if (still && shown == t.Shown[k]) continue;
                if (!still) shifted = true;
                t.Shown[k] = shown;
                t.Mesh[k] = mesh;
                t.Position[k] = pos;
                t.Rotation[k] = rot;
                moved = true;
            }
            return moved;
        }

        /// <summary>Whether a box lies whole in rooms the light in the sky falls into nowhere (null: not known, none does).</summary>
        static System.Func<Bounds, bool> s_SkyDark;

        static int LayerFor(Bounds where) => s_SkyDark != null && s_SkyDark(where) ? ShadowCache.NoSkyLayer : ShadowCache.Layer;

        /// <summary>
        /// Where the light in the sky falls nowhere (<see cref="PropBatches.TellSky"/>): what stands still there leaves its
        /// shadow map, like the rooms' merged furniture. What moves casts into it as ever.
        /// </summary>
        internal static void TellSky(System.Func<Bounds, bool> dark)
        {
            s_SkyDark = dark;
            foreach (var t in s_Things)
                if (t.Holding)
                    for (int k = 0; k < t.Parts.Length; k++)
                        if (t.Held[k] && t.Parts[k] != null) t.Objects[k].layer = LayerFor(t.Was[k]);
        }

        static void Hold(Thing t)
        {
            t.Holding = true;
            // (one change for the whole thing: a touch a part made a door or a cabinet 10–25 of the cache's remembered changes)
            Bounds all = default;
            bool any = false;
            for (int k = 0; k < t.Parts.Length; k++)
            {
                var p = t.Parts[k];
                if (p == null || !t.Shown[k]) continue;
                t.Held[k] = true;
                t.Was[k] = p.bounds;
                p.gameObject.layer = LayerFor(t.Was[k]);
                if (any) all.Encapsulate(t.Was[k]); else { all = t.Was[k]; any = true; }
                ShadowCache.Hold(p, touch: false);
                Holding++;
            }
            if (any) ShadowCache.Touch(all);
        }

        static void Wake(Thing t)
        {
            if (!t.Holding) return;
            t.Holding = false;
            Bounds all = default;
            bool any = false;
            for (int k = 0; k < t.Parts.Length; k++)
            {
                if (!t.Held[k]) continue;
                t.Held[k] = false;
                var p = t.Parts[k];
                if (p != null) p.gameObject.layer = t.Layers[k];
                if (any) all.Encapsulate(t.Was[k]); else { all = t.Was[k]; any = true; }
                ShadowCache.Release(p, t.Was[k], touch: false);
                Holding--;
            }
            if (any) ShadowCache.Touch(all);
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Things.Clear();
            s_Known.Clear();
            s_Told.Clear();
            s_SkyDark = default;
            s_Merge = -1;
            Holding = default;
        }
    }
}
