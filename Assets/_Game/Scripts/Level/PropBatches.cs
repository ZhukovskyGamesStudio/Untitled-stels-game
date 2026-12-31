using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The furniture of the built house drawn merged (<see cref="MeshBatcher"/>, one mesh per room cell): every prop keeps
    /// its own object, colliders and lights, only its renderers stop drawing (<see cref="Renderer.forceRenderingOff"/>)
    /// while the merged copy draws for them. The house's own pieces that never change once built — walls, posts, slabs,
    /// the roof, window frames, vent and slot frames, exit signs, the bodies of the ceiling lamps (<see cref="IsShell"/>) —
    /// are merged the same way: thousands of renderers cost the frame far more in culling, sorting and shadow culling
    /// than their triangles do (static batching keeps every renderer). Styles swap the furniture's meshes and materials, so the merge is undone
    /// before a style is put on and made again after (<see cref="VisualStyles"/>). Rendering only, on every peer.
    /// </summary>
    public static class PropBatches
    {
        /// <summary>The originals the merge hid (their batch draws and casts for them).</summary>
        static readonly HashSet<Renderer> s_Hidden = new();
        static readonly List<GameObject> s_Batches = new();
        static readonly List<Mesh> s_Meshes = new();

        /// <summary>
        /// The merged furniture by the room it stands in (<see cref="RoomCulling"/> stops drawing a room nobody sees into):
        /// one group a room, not a 10 m square as the shell has; the mark of such a group in its key.
        /// </summary>
        const int RoomGroup = int.MinValue;
        static readonly List<(int room, Renderer renderer)> s_RoomBatches = new();
        public static IReadOnlyList<(int room, Renderer renderer)> RoomBatches => s_RoomBatches;
        /// <summary>Every merged renderer, the rooms' groups among them (<see cref="RoomCulling"/> takes the others by what they stand in).</summary>
        public static IReadOnlyList<GameObject> Batches => s_Batches;

        /// <summary>The merge of the house now standing is whole (not being made or undone) / grows with every merge made or undone.</summary>
        public static bool Complete => s_Whole.Value;
        public static int Version { get; private set; }

        internal static readonly Scoped<bool> s_Whole = new(Scope.House);

        /// <summary>Renderers drawn merged / merged renderers drawing them.</summary>
        public static int Merged => s_Hidden.Count;

        /// <summary>Whether the merge took this renderer's place (it neither draws nor casts itself).</summary>
        public static bool IsMerged(Renderer r) => s_Hidden.Contains(r);

        /// <summary>A batch draws and casts for this renderer from now on.</summary>
        internal static void TakePlaceOf(Renderer r)
        {
            r.forceRenderingOff = true;
            s_Hidden.Add(r);
        }
        public static int Renderers => s_Batches.Count;

        /// <summary>Names of the house's pieces (children of the level root, <see cref="LevelBuilder"/>) that never change once built.</summary>
        static readonly string[] ShellNames = { "Wall", "Floor", "Slab", "Deck", "CeilingBoard", "Roof", "Fence", "OutsideGround", "Window", "VentFrame", "SqueezeFrame", "ExitSign", "WaySign", "StairNumber", "RoomPlate", "Light_", "ElectricPanel", "Breach", "Hole" };

        /// <summary>The floor slabs and the roof: merged in groups of their own (this added to the storey of the key).</summary>
        const int SlabGroup = 1000;

        static bool IsSlabName(string name) =>
            name.StartsWith("Floor", System.StringComparison.Ordinal) || name.StartsWith("Slab", System.StringComparison.Ordinal)
            || name.StartsWith("Deck", System.StringComparison.Ordinal) || name.StartsWith("CeilingBoard", System.StringComparison.Ordinal) // (over the ducts: 2026-12-01, ≈200 pieces drew and cast one by one)
            || name.StartsWith("Roof", System.StringComparison.Ordinal);

        static bool IsShellName(string name)
        {
            foreach (var n in ShellNames)
                if (name.StartsWith(n, System.StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// A renderer of the house's unchanging shell (merged here rather than static-batched by the level builder): a
        /// lamp's glowing panels flicker by a property block and draw themselves.
        /// </summary>
        public static bool IsShell(Renderer r, Transform root)
        {
            if (r == null || root == null || r.GetComponentInParent<KeepUnmerged>(true) != null) return false; // (a vent's grille comes off)
            var top = r.transform;
            while (top.parent != null && top.parent != root) top = top.parent;
            if (top.parent != root || !IsShellName(top.name)) return false;
            var lamp = top.GetComponent<RoomLight>();
            if (lamp == null) return true;
            if (lamp.Panels != null)
                foreach (var p in lamp.Panels)
                    if (p == r) return false;
            if (lamp.Louvres != null)
                foreach (var p in lamp.Louvres)
                    if (p == r) return false;
            // (its soft glow — the diffusers' hot middle, the light on the ceiling — follows the lamp too)
            if (lamp.Halo == r) return false;
            if (lamp.Cores != null)
                foreach (var c in lamp.Cores)
                    if (c == r) return false;
            return true;
        }

        /// <summary>Bumped by every clear: a merge going on over several frames gives up when it is not the latest.</summary>
        static int s_Run;

        /// <summary>The props draw themselves again (before their meshes or materials change).</summary>
        public static void Clear()
        {
            s_Run++;
            s_Whole.Value = false;
            Version++;
            ShadowRests.Forget(); // (every part casts for itself, from its own layer, until merged again)
            s_RoomBatches.Clear();
            ShapeMaps.Prune();                                 // (the parts of a house taken down)
            ShadowCache.Prune();
            MeshBatcher.PruneApart();
            foreach (var r in s_Hidden)
                if (r != null) r.forceRenderingOff = false;
            foreach (var go in s_Batches)
                if (go != null)
                {
                    if (ShadowCache.IsStatic(go) && go.TryGetComponent<MeshRenderer>(out var shadow)) ShadowCache.Remove(shadow);
                    if (Application.isPlaying) Object.Destroy(go);
                    else Object.DestroyImmediate(go); // (a test's: as ActiveLevel does)
                }
            foreach (var m in s_Meshes)
                if (m != null)
                {
                    if (Application.isPlaying) Object.Destroy(m);
                    else Object.DestroyImmediate(m);
                }
            s_Hidden.Clear();
            s_Batches.Clear();
            s_Meshes.Clear();
        }

        /// <summary>Merges the furniture as it looks now; <paramref name="holder"/> is the prefab a merged mesh is drawn with.</summary>
        public static void Rebuild(GameObject holder)
        {
            foreach (var _ in RebuildSteps(holder)) { }
        }

        /// <summary>A part of a piece merges with the room round it: not what is used or can be marked (it draws itself), and only what can merge.</summary>
        static bool Mergeable(MeshRenderer r) =>
            r.GetComponentInParent<KeepUnmerged>() == null && r.GetComponentInParent<Interactable>() == null
            && r.GetComponentInParent<Items.SafeBox>() == null && r.GetComponentInParent<SecurityTerminal>() == null
            && r.GetComponentInParent<DeskChair>() is not { Console: >= 0 } // (a chair at a console rolls)
            && MeshBatcher.CanMerge(r, out _);

        /// <summary>The same a piece of the frame at a time (<see cref="FrameBudget"/>): the house put up on the drive.</summary>
        public static IEnumerable<bool> RebuildSteps(GameObject holder)
        {
            Clear();
            int run = s_Run;
            if (holder == null || ActiveLevel.Root == null || !Application.isPlaying) yield break;
            var levelRoot = ActiveLevel.Root;
            var root = levelRoot.transform;
            bool Stale() => run != s_Run || ActiveLevel.Root != levelRoot || root == null;
            var batcher = new MeshBatcher(root.worldToLocalMatrix);
            var merged = new HashSet<Renderer>(); // (a set: a wall clock is a prop and, by its name, a piece of the shell — merged once)
            var plan = ActiveLevel.Layout?.Plan;
            foreach (var prop in ActiveLevel.Props)
            {
                if (FrameBudget.Over)
                {
                    yield return true;
                    if (Stale()) yield break;
                }
                if (prop == null) continue;
                var room = plan?.RoomAt(prop.transform.position + Vector3.up * 0.3f);
                // one shade for the whole piece: none at all where a part of it draws itself (a door, a drawer, a lamp's shade —
                // those carry no shade of their own, and the body must not differ from them)
                var renderers = prop.GetComponentsInChildren<MeshRenderer>();
                float hue = PieceHue.Of(prop.transform.position);
                foreach (var r in renderers)
                    if (r.enabled && !r.forceRenderingOff && !Mergeable(r) && r.name != StillLamps.AnchorName) { hue = 0f; break; }
                foreach (var r in renderers)
                {
                    // things that are used (and can be marked) draw themselves
                    if (!Mergeable(r) || !MeshBatcher.CanMerge(r, out var mesh) || !merged.Add(r)) continue;
                    if (room != null) batcher.Add(r, mesh, new Vector3Int(room.Id, room.Floor, RoomGroup), hue);
                    else batcher.Add(r, mesh, MeshBatcher.ChunkOf(r.bounds.center), hue);
                }
            }
            for (int i = 0; i < root.childCount; i++)
            {
                if (FrameBudget.Over)
                {
                    yield return true;
                    if (Stale()) yield break;
                }
                var piece = root.GetChild(i);
                if (!IsShellName(piece.name)) continue;
                // a slab is the ceiling of one storey and the floor of the next: merged apart from the walls, or every wall of
                // the storey over a room would be drawn with its ceiling (RoomCulling)
                bool slab = IsSlabName(piece.name);
                foreach (var r in piece.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!IsShell(r, root) || !MeshBatcher.CanMerge(r, out var mesh) || !merged.Add(r)) continue;
                    var chunk = MeshBatcher.ChunkOf(r.bounds.center);
                    if (slab) chunk.y += SlabGroup;
                    batcher.Add(r, mesh, chunk);
                }
            }
            if (FrameBudget.Over)
            {
                yield return true;
                if (Stale()) yield break;
            }
            // (the meshes are the level's from the first: one left half-made by a cleared house goes with it — Clear)
            var baked = new List<BakedBatch>();
            int kept = 0;
            foreach (var _ in batcher.BakeSteps(baked))
            {
                for (; kept < baked.Count; kept++) s_Meshes.Add(baked[kept].Mesh);
                yield return true;
                if (Stale()) yield break;
            }
            for (; kept < baked.Count; kept++) s_Meshes.Add(baked[kept].Mesh);
            // their shadows: one mesh a group, one draw in a lamp's shadow view instead of one a material (MeshBatcher.BakeShadows)
            var absorbed = new bool[baked.Count];
            var shadows = new List<(Vector3Int chunk, Mesh mesh, bool twoSided)>();
            int keptShadows = 0;
            if (VisualStyles.Config != null && VisualStyles.Config.ShadowCaster != null && !Stealth.Game.DevFlags.NoShadowProxies)
                foreach (var _ in MeshBatcher.BakeShadowsSteps(baked, absorbed, shadows))
                {
                    for (; keptShadows < shadows.Count; keptShadows++) s_Meshes.Add(shadows[keptShadows].mesh);
                    yield return true;
                    if (Stale()) yield break;
                }
            for (; keptShadows < shadows.Count; keptShadows++) s_Meshes.Add(shadows[keptShadows].mesh);
            int first = s_Batches.Count;
            foreach (var _ in MeshBatcher.Spawn(baked, holder, root, "Props", s_Batches))
            {
                yield return true;
                if (Stale()) yield break;
            }
            for (int i = 0; i < baked.Count; i++)
                if (baked[i].Chunk.z == RoomGroup && s_Batches[first + i].TryGetComponent<MeshRenderer>(out var drawn)) s_RoomBatches.Add((baked[i].Chunk.x, drawn));
            var made = new List<(Vector3Int chunk, MeshRenderer renderer)>();
            foreach (var _ in MeshBatcher.SpawnShadows(shadows, baked, absorbed, s_Batches.GetRange(first, baked.Count), holder, VisualStyles.Config?.ShadowCaster, VisualStyles.Config?.ShadowCasterTwoSided, root, "Props", s_Batches, made))
            {
                yield return true;
                if (Stale()) yield break;
            }
            foreach (var (chunk, r) in made)
                if (chunk.z == RoomGroup) s_RoomBatches.Add((chunk.x, r)); // (hidden with its room: RoomCulling)
            foreach (var r in merged)
            {
                if (FrameBudget.Over)
                {
                    yield return true;
                    if (Stale()) yield break;
                }
                if (r != null) TakePlaceOf(r);
            }
            Version++;
            s_Whole.Value = true;
        }

        /// <summary>The rooms' furniture shadow meshes the light in the sky is not asked to draw, of all (the "perf" line, the tests).</summary>
        public static (int unseen, int all) SkyShadows { get; private set; }

        /// <summary>
        /// The furniture of the rooms <paramref name="sky"/>'s light falls into nowhere (<paramref name="dark"/>, by room; null: not
        /// known) leaves its shadow map: it lies in the house's own shadow whole, so it adds nothing to it. The lamps, the
        /// flashlights and the cache draw it as before (<see cref="ShadowCache.NoSkyLayer"/>).
        /// </summary>
        public static void TellSky(bool[] dark, Light sky)
        {
            sky.cullingMask &= ~(1 << ShadowCache.NoSkyLayer);
            int unseen = 0, all = 0;
            foreach (var (room, r) in s_RoomBatches)
            {
                if (r == null || !ShadowCache.IsStatic(r.gameObject)) continue;
                all++;
                bool no = dark != null && room >= 0 && room < dark.Length && dark[room];
                if (no) unseen++;
                int layer = no ? ShadowCache.NoSkyLayer : ShadowCache.Layer;
                if (r.gameObject.layer != layer) r.gameObject.layer = layer;
            }
            SkyShadows = (unseen, all);
            var plan = ActiveLevel.Layout?.Plan;
            ShadowRests.TellSky(dark == null || plan == null ? null : where => SkyRooms.AllDark(plan, dark, where));
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Hidden.Clear();
            s_Batches.Clear();
            s_Meshes.Clear();
            s_RoomBatches.Clear();
            s_Whole.Value = false;
            Version = default;
            SkyShadows = default;
            s_Run = default;
        }
    }
}
