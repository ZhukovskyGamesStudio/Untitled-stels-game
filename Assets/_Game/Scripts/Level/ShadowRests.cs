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
            public Component Owner;
            public MeshRenderer[] Parts;
            public int[] Layers;        // each part's own layer (what it goes back to)
            public bool[] Shown;        // enabled and active, last frame
            public bool[] Held;         // in the cache now
            public Bounds[] Was;        // where a held part was when it was put in
            public Vector3[] Position;
            public Quaternion[] Rotation;
            public Mesh[] Mesh;         // (a part re-dressed with another mesh moved too)
            public bool Holding;
            public bool Stirred;        // its owner says something of it changed: look at its parts
            public float Still;         // when it last moved
        }

        static readonly List<Thing> s_Things = new();
        static readonly Dictionary<Component, Thing> s_Known = new();
        static GameObject s_Root;
        static int s_Seen = -1;

        /// <summary>Parts casting from the cache now (the cache's log).</summary>
        public static int Holding { get; private set; }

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
            Step(now, on);
        }

        /// <summary>Follow a thing (its renderers that cast one-sided: a two-sided caster keeps casting itself).</summary>
        public static void Track(Component owner, float now)
        {
            if (owner == null || s_Known.ContainsKey(owner)) return;
            s_Known[owner] = null; // (known, even with nothing to follow)
            var parts = new List<MeshRenderer>();
            foreach (var r in owner.GetComponentsInChildren<MeshRenderer>(true))
                if (r.shadowCastingMode is ShadowCastingMode.On or ShadowCastingMode.ShadowsOnly && r.gameObject.layer != ShadowCache.Layer
                    && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                    parts.Add(r);
            if (parts.Count == 0) return;
            int n = parts.Count;
            var t = new Thing
            {
                Owner = owner, Parts = parts.ToArray(), Layers = new int[n], Shown = new bool[n], Held = new bool[n], Was = new Bounds[n],
                Position = new Vector3[n], Rotation = new Quaternion[n], Mesh = new Mesh[n], Still = now, Stirred = true,
            };
            for (int k = 0; k < n; k++)
            {
                var p = t.Parts[k];
                // (a part marked by a player right now has the default layer of its own: MarkedThings gives it back later)
                t.Layers[k] = p.gameObject.layer == MarkedThings.XrayLayer ? 0 : p.gameObject.layer;
                t.Shown[k] = Shows(p);
                t.Mesh[k] = MeshOf(p);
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
            if (owner != null && s_Known.TryGetValue(owner, out var t) && t != null) t.Stirred = true;
        }

        /// <summary>Every thing is looked at once (a merge done or undone, a mark put on or taken off).</summary>
        public static void StirAll()
        {
            foreach (var t in s_Things) t.Stirred = true;
        }

        /// <summary>Each thing: moved (or a part shown or hidden) — out of the cache; still long enough — into it.</summary>
        public static void Step(float now, bool on)
        {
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
                if (t.Stirred)
                {
                    t.Stirred = false;
                    if (Moved(t))
                    {
                        Wake(t);
                        t.Still = now;
                    }
                }
                if (!on) Wake(t);
                else if (!t.Holding && now - t.Still >= SettleSeconds) Hold(t);
            }
        }

        /// <summary>Stop following everything: what is held goes back to casting itself (a house taken down, a test).</summary>
        public static void Forget()
        {
            foreach (var t in s_Things) Wake(t);
            s_Things.Clear();
            s_Known.Clear();
            s_Root = null;
            s_Seen = -1;
        }

        // (merged into a batch — PropBatches — it casts through the batch: not from the cache; a room's culling, which hides it
        // only from the cameras for now, does not count: the cache draws it anyway, as its shadow still falls into sight)
        static bool Shows(MeshRenderer r) => r.enabled && r.gameObject.activeInHierarchy && !PropBatches.IsMerged(r);

        static Mesh MeshOf(MeshRenderer r) => r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;

        static bool Moved(Thing t)
        {
            bool moved = false;
            for (int k = 0; k < t.Parts.Length; k++)
            {
                var p = t.Parts[k];
                if (p == null)
                {
                    moved |= t.Held[k]; // (a part destroyed in the cache: its tiles are drawn anew once; then the rest still settles)
                    continue;
                }
                // (a mark taken off a part after it woke puts back the layer it had when marked: the cache's)
                if (!t.Held[k] && p.gameObject.layer == ShadowCache.Layer) p.gameObject.layer = t.Layers[k];
                bool shown = Shows(p);
                var mesh = MeshOf(p);
                p.transform.GetPositionAndRotation(out var pos, out var rot);
                // (exact: a door poses its leaf every frame, with the same numbers while it stands)
                if (shown == t.Shown[k] && pos == t.Position[k] && rot == t.Rotation[k] && mesh == t.Mesh[k]) continue;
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
            for (int k = 0; k < t.Parts.Length; k++)
            {
                var p = t.Parts[k];
                // (hidden, or on another layer for now — a thing a player marked — it keeps casting itself)
                if (p == null || !t.Shown[k] || p.gameObject.layer != t.Layers[k]) continue;
                p.gameObject.layer = ShadowCache.Layer;
                t.Held[k] = true;
                t.Was[k] = p.bounds;
                ShadowCache.Hold(p);
                Holding++;
            }
        }

        static void Wake(Thing t)
        {
            if (!t.Holding) return;
            t.Holding = false;
            for (int k = 0; k < t.Parts.Length; k++)
            {
                if (!t.Held[k]) continue;
                t.Held[k] = false;
                var p = t.Parts[k];
                if (p != null && p.gameObject.layer == ShadowCache.Layer) p.gameObject.layer = t.Layers[k];
                ShadowCache.Release(p, t.Was[k]);
                Holding--;
            }
        }
    }
}
