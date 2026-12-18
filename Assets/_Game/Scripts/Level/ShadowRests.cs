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
            public Transform[] At { get; init; } // (each part's transform and object, kept: asked every frame of a lone part)
            public GameObject[] Objects { get; init; }
            public bool Holding;
            internal bool Lone;           // one part of a piece of furniture nobody tells about: looked at every frame
            internal int Moves;           // (a lone part that keeps moving — a clock hand — stops being followed)
            internal bool Restless;       // never put in the cache again; still looked at when stirred (a mark taken off)
            internal bool Stirred;        // its owner says something of it changed: look at its parts
            internal bool Resting;        // in s_Resting, not in the list walked every frame
            public float Still;         // when it last moved
        }

        static readonly List<Thing> s_Things = new();
        /// <summary>
        /// The lone parts their batch draws (<see cref="PropBatches.IsMerged"/>), none of them in the cache: nothing of such
        /// a part is looked at until it is stirred, and what could change it — a merge undone, a mark put on or taken off —
        /// stirs all. Out of the list walked every frame (2026-12-18: most of a hospital's furniture, 1.1 ms a frame).
        /// </summary>
        static readonly List<Thing> s_Resting = new();
        // the last step's time and whether the cache was on: what a resting thing's Holding would be had it been walked
        static float s_SteppedAt;
        static bool s_SteppedOn;
        static readonly Dictionary<Component, Thing> s_Known = new();
        static GameObject s_Root;
        static int s_Seen = -1;
        static int s_PropsSeen;

        /// <summary>A lone furniture part that moved this often (or once after it settled) casts itself for good.</summary>
        const int RestlessMoves = 8;

        /// <summary>Parts casting from the cache now (the cache's log).</summary>
        public static int Holding { get; private set; }

        /// <summary>The things looked at every frame (the others rest until stirred).</summary>
        internal static int Followed => s_Things.Count;

        /// <summary>
        /// Once a frame, after everything has moved and before the cameras cull (<see cref="LightBudget"/>'s LateUpdate):
        /// the house's doors and storage furniture are followed, and each is put into the cache or taken out of it.
        /// </summary>
        public static void Settle(float now)
        {
            var root = ActiveLevel.Root;
            if (root != s_Root)
            {
                Forget();
                s_Root = root;
            }
            if (root == null) return;
            bool on = ShadowCache.Enabled;
            int count = AutoDoor.All.Count + Items.Storage.All.Count;
            if (on && count != s_Seen)
            {
                s_Seen = count;
                foreach (var d in AutoDoor.All) if (d != null && d.transform.IsChildOf(root.transform)) Track(d, now);
                foreach (var s in Items.Storage.All) if (s != null && s.transform.IsChildOf(root.transform)) Track(s, now);
            }
            var props = ActiveLevel.Props;
            if (on && props.Count != s_PropsSeen)
            {
                if (props.Count < s_PropsSeen) s_PropsSeen = 0;
                for (int i = s_PropsSeen; i < props.Count; i++) TrackParts(props[i], now);
                s_PropsSeen = props.Count;
            }
            Step(now, on);
        }

        /// <summary>Follow a thing (its renderers that cast one-sided: a two-sided caster keeps casting itself).</summary>
        public static void Track(Component owner, float now) => Track(owner, now, false);

        static void Track(Component owner, float now, bool alone)
        {
            if (owner == null || s_Known.ContainsKey(owner)) return;
            s_Known[owner] = null; // (known, even with nothing to follow)
            var parts = new List<MeshRenderer>();
            var found = alone && owner is MeshRenderer self ? new[] { self } : owner.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var r in found)
                if (r.name != StillLamps.AnchorName // (a lamp's own speck must stay live: it keeps the lamp its shadow map)
                    && r.shadowCastingMode is ShadowCastingMode.On or ShadowCastingMode.ShadowsOnly && r.gameObject.layer != ShadowCache.Layer
                    && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    parts.Add(r);
            if (parts.Count == 0) return;
            int n = parts.Count;
            var t = new Thing
            {
                Owner = owner, Parts = parts.ToArray(), Layers = new int[n], Shown = new bool[n], Held = new bool[n], Was = new Bounds[n],
                Position = new Vector3[n], Rotation = new Quaternion[n], Mesh = new Mesh[n], Filters = new MeshFilter[n],
                At = new Transform[n], Objects = new GameObject[n], Still = now, Stirred = true,
            };
            for (int k = 0; k < n; k++)
            {
                var p = t.Parts[k];
                t.At[k] = p.transform;
                t.Objects[k] = p.gameObject;
                // (a part marked by a player right now has the default layer of its own: MarkedThings gives it back later)
                t.Layers[k] = p.gameObject.layer == MarkedThings.XrayLayer ? 0 : p.gameObject.layer;
                t.Shown[k] = Shows(p);
                p.TryGetComponent(out t.Filters[k]);
                t.Mesh[k] = t.Filters[k] != null ? t.Filters[k].sharedMesh : null;
                p.transform.GetPositionAndRotation(out t.Position[k], out t.Rotation[k]);
            }
            s_Things.Add(t);
            s_Known[owner] = t;
        }

        /// <summary>
        /// The furniture nobody tells about when it changes (C2): each of its casting parts is followed on its own and looked
        /// at every frame — still, it casts from the cache like a door; a part that keeps moving (a clock's hands) is dropped
        /// and casts itself. Doors and storage furniture are followed as wholes (<see cref="Track"/>); parts with mesh LODs
        /// (scans) stay live, as the cache would draw their first LOD and the camera another.
        /// </summary>
        static void TrackParts(GameObject prop, float now)
        {
            if (prop == null) return;
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (s_Known.ContainsKey(r) || r.GetComponentInParent<AutoDoor>(true) != null || r.GetComponentInParent<Items.Storage>(true) != null) continue;
                if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.lodCount > 1) { s_Known[r] = null; continue; }
                TrackPart(r, now);
            }
        }

        /// <summary>Follow one part on its own (<see cref="TrackParts"/>; a child mesh of it is followed on its own too).</summary>
        internal static void TrackPart(MeshRenderer part, float now)
        {
            Track(part, now, alone: true);
            if (s_Known.TryGetValue(part, out var t) && t != null) t.Lone = true;
        }

        /// <summary>
        /// Something of a thing changed this frame (a leaf or a drawer posed, a padlock shown or hidden): its parts are
        /// looked at once — the thing itself tells, so the parts of a house's doors and furniture are not polled every frame.
        /// </summary>
        public static void Stir(Component owner)
        {
            if (owner == null || !s_Known.TryGetValue(owner, out var t) || t == null) return;
            t.Stirred = true;
            if (t.Resting && s_Resting.Remove(t)) Rouse(t);
        }

        /// <summary>
        /// A resting thing is walked again, in the state the walk would have left it in: with nothing in the cache it still
        /// counts as holding once it has stood a while with the cache on (a part that moved in that state casts itself for
        /// good — <see cref="Step"/>).
        /// </summary>
        static void Rouse(Thing t)
        {
            t.Resting = false;
            t.Holding = s_SteppedOn && !t.Restless && s_SteppedAt - t.Still >= SettleSeconds;
            s_Things.Add(t);
        }

        /// <summary>Every thing is looked at once (a merge done or undone, a mark put on or taken off).</summary>
        public static void StirAll()
        {
            foreach (var t in s_Resting) Rouse(t);
            s_Resting.Clear();
            foreach (var t in s_Things) t.Stirred = true;
        }

        /// <summary>Each thing: moved (or a part shown or hidden) — out of the cache; still long enough — into it.</summary>
        public static void Step(float now, bool on)
        {
            s_SteppedAt = now;
            s_SteppedOn = on;
            for (int i = s_Things.Count - 1; i >= 0; i--)
            {
                var t = s_Things[i];
                if (t.Owner == null)
                {
                    Wake(t);
                    s_Known.Remove(t.Owner);
                    s_Things.RemoveAt(i);
                    continue;
                }
                bool merged = t.Lone && PropBatches.IsMerged((Renderer)t.Owner);
                if (t.Stirred || (t.Lone && !merged)) // (merged: casts through its batch; a merge undone stirs all)
                {
                    t.Stirred = false;
                    if (Moved(t, out bool shifted))
                    {
                        bool held = t.Holding;
                        Wake(t);
                        t.Still = now;
                        if (t.Lone && shifted && (held || ++t.Moves >= RestlessMoves)) // (merged, unmerged, hidden: not restless)
                        {
                            // (casts itself for good; kept in the list so a mark taken off still gets its layer put right)
                            t.Lone = false;
                            t.Restless = true;
                        }
                    }
                }
                if (!on) Wake(t);
                else if (!t.Holding && !t.Restless && now - t.Still >= SettleSeconds) Hold(t);
                // (its batch draws it and the cache has nothing of it: it rests until stirred — s_Resting; the last thing of
                // the list, already looked at this frame, takes its place)
                if (merged && !t.Stirred && !t.Held[0])
                {
                    t.Resting = true;
                    s_Resting.Add(t);
                    s_Things[i] = s_Things[^1];
                    s_Things.RemoveAt(s_Things.Count - 1);
                }
            }
        }

        /// <summary>Stop following everything: what is held goes back to casting itself (a house taken down, a test).</summary>
        public static void Forget()
        {
            foreach (var t in s_Things) Wake(t);
            s_Things.Clear();
            s_Resting.Clear(); // (nothing of a resting thing is in the cache)
            s_SteppedAt = 0f;
            s_SteppedOn = false;
            s_Known.Clear();
            s_Root = null;
            s_Seen = -1;
            s_PropsSeen = 0;
        }

        // (merged into a batch — PropBatches — it casts through the batch: not from the cache; a room's culling, which hides it
        // only from the cameras for now, does not count: the cache draws it anyway, as its shadow still falls into sight)
        static bool Shows(MeshRenderer r) => r.enabled && r.gameObject.activeInHierarchy && !PropBatches.IsMerged(r);

        // (bit for bit: Unity's == lets a turn under ~0.16° or a move under 10 µm pass as still — a clock's hour hand)
        static bool Same(Vector3 a, Vector3 b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z);
        static bool Same(Quaternion a, Quaternion b) => a.x.Equals(b.x) && a.y.Equals(b.y) && a.z.Equals(b.z) && a.w.Equals(b.w);

        /// <summary><paramref name="shifted"/>: a part moved or changed its mesh (not only shown or hidden — a merge, a switch).</summary>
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
                // (a mark taken off a part after it woke puts back the layer it had when marked: the cache's)
                var go = t.Objects[k];
                if (!t.Held[k] && go.layer == ShadowCache.Layer) go.layer = t.Layers[k];
                bool shown = p.enabled && go.activeInHierarchy && !PropBatches.IsMerged(p); // (Shows, with the object kept)
                var f = t.Filters[k];
                var mesh = f != null ? f.sharedMesh : null;
                t.At[k].GetPositionAndRotation(out var pos, out var rot);
                // (exact: a door poses its leaf every frame, with the same numbers while it stands)
                if (shown == t.Shown[k] && Same(pos, t.Position[k]) && Same(rot, t.Rotation[k]) && mesh == t.Mesh[k]) continue;
                if (!Same(pos, t.Position[k]) || !Same(rot, t.Rotation[k]) || mesh != t.Mesh[k]) shifted = true;
                t.Shown[k] = shown;
                t.Mesh[k] = mesh;
                t.Position[k] = pos;
                t.Rotation[k] = rot;
                moved = true;
            }
            return moved;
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
                // (hidden, or on another layer for now — a thing a player marked — it keeps casting itself)
                if (p == null || !t.Shown[k] || p.gameObject.layer != t.Layers[k]) continue;
                p.gameObject.layer = ShadowCache.Layer;
                t.Held[k] = true;
                t.Was[k] = p.bounds;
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
                if (p != null && p.gameObject.layer == ShadowCache.Layer) p.gameObject.layer = t.Layers[k];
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
            s_Resting.Clear();
            s_SteppedAt = default;
            s_SteppedOn = default;
            s_Known.Clear();
            s_Root = default;
            s_Seen = -1;
            s_PropsSeen = default;
            Holding = default;
        }
    }
}
