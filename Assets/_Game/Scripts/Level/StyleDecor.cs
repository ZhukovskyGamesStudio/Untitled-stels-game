using System.Collections.Generic;
using Stealth.Configs;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The architecture of the current visual style in the built house: the kit pieces planned by
    /// <see cref="ArchitecturePlanner"/>, painted with the style's materials (each child of a piece by its role: Body,
    /// Accent, Eye), merged by <see cref="MeshBatcher"/> into one mesh per room cell (a house has tens of thousands of
    /// pieces; one renderer each was the bulk of the frame) and hung under the level root. Rebuilt whenever the style or
    /// the level changes; destroyed with the level.
    /// </summary>
    public static class StyleDecor
    {
        static readonly List<GameObject> s_Batches = new();
        static readonly List<Mesh> s_Meshes = new();
        static readonly Dictionary<GameObject, List<(Mesh mesh, Matrix4x4 local, string name, Material[] materials, BatchLook look)>> s_Parts = new();

        static StyleGeometry s_Look;   // the house's look as last laid (its floors)

        /// <summary>The house's look as last laid: the style with the house kind's own rooms over it.</summary>
        public static StyleGeometry Laid => s_Look;
        static StyleKit s_LookKit;

        /// <summary>The floor finish of a room as the house's look has it (null: the bare slab): what steps sound like there.</summary>
        public static Material FloorMaterial(LevelLayout l, PlanRoom room)
        {
            if (s_Look == null || l == null || room == null) return null;
            if (room.Id == l.VaultRoom) return s_LookKit != null && s_LookKit.VaultFloor != null ? s_LookKit.VaultFloor : s_Look.Floor;
            int k = s_Look.RoomFloorOf(DecorLooks.LookType(room, l), DecorLooks.LookPick(room, l));
            return k >= 0 ? s_Look.RoomFloors[k].Material : s_Look.Floor;
        }

        /// <summary>
        /// The finish quads laid in the house now — floors, walls, ceilings — with their material and the box they fill in
        /// the world (what the room's solved bounce light reads its surfaces' colours from, <see cref="RoomRadiosity"/>).
        /// </summary>
        public static IReadOnlyList<(DecorKind kind, Bounds box, Material material)> Finishes => s_Finishes;
        static readonly List<(DecorKind, Bounds, Material)> s_Finishes = new();
        /// <summary>Bumped when a rebuild is done (and by every clear): whoever read the finishes knows to read them again.</summary>
        public static int Version { get; private set; }

        /// <summary>Pieces in the house now.</summary>
        public static int Count { get; private set; }
        /// <summary>Renderers they are drawn with.</summary>
        public static int Renderers => s_Batches.Count;
        /// <summary>The merged decor and the pieces drawn one by one (<see cref="RoomCulling"/> stops drawing what stands in rooms nobody sees into).</summary>
        public static IReadOnlyList<GameObject> Batches => s_Batches;

        /// <summary>Bumped by every clear: a rebuild going on over several frames gives up when it is not the latest.</summary>
        static int s_Run;

        public static void Clear()
        {
            s_Run++;
            Version++;
            s_Finishes.Clear();
            foreach (var go in s_Batches)
                if (go != null)
                {
                    if (ShadowCache.IsStatic(go) && go.TryGetComponent<MeshRenderer>(out var shadow)) ShadowCache.Remove(shadow);
                    Object.Destroy(go);
                }
            foreach (var m in s_Meshes)
                if (m != null) Object.Destroy(m);
            s_Batches.Clear();
            s_Meshes.Clear();
            Count = 0;
        }

        public static void Rebuild(StyleGeometry g, StyleKit kit, GameObject holder)
        {
            foreach (var _ in RebuildSteps(g, kit, holder)) { }
        }

        /// <summary>The same a piece of the frame at a time (<see cref="FrameBudget"/>): the house put up on the drive.</summary>
        public static IEnumerable<bool> RebuildSteps(StyleGeometry g, StyleKit kit, GameObject holder)
        {
            Clear();
            int run = s_Run;
            var wallParts = ActiveLevel.Shell?.WallParts;
            if (wallParts != null)
                foreach (var r in wallParts)
                    if (r != null) r.forceRenderingOff = false; // the bare wall's look until the finish takes over
            bool vault = ActiveLevel.Layout != null && ActiveLevel.Layout.VaultRoom >= 0; // dressed in steel in every style
            var look = VisualStyles.Look;
            if (look != null) g = look.Dress(g, ActiveLevel.Layout); // the kind of house dresses over the style (Data/Styles/Houses)
            s_Look = g;
            s_LookKit = kit;
            if (g == null || kit == null || holder == null || !(g.HasArchitecture || vault) || ActiveLevel.Root == null || ActiveLevel.Shell == null) yield break;
            s_Kit = kit;
            var root = ActiveLevel.Root.transform;
            var levelRoot = ActiveLevel.Root;
            var batcher = new MeshBatcher(root.worldToLocalMatrix);
            AddWallParts(batcher, wallParts, g, kit);
            var planned = new List<DecorPiece>();
            foreach (var _ in ArchitecturePlanner.PlanSteps(ActiveLevel.Shell, ActiveLevel.Layout, g, planned))
            {
                if (!FrameBudget.Over) continue;
                yield return true;
                if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
            }
            foreach (var p in planned)
            {
                if (FrameBudget.Over)
                {
                    yield return true;
                    if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break; // cleared, or another house meanwhile
                }
                bool finish = p.IsQuad;
                bool thing = p.Kind == DecorKind.WallThing; // its own model with its own materials, whatever the style's trim
                var prefab = finish ? kit.Finish
                    : thing ? (kit.Things != null && p.Variant >= 0 && p.Variant < kit.Things.Length ? kit.Things[p.Variant] : null)
                    : (int)p.Kind < kit.Pieces.Length ? kit.Pieces[(int)p.Kind] : null;
                if (prefab == null) continue;
                Count++;
                if (!Mergeable(prefab)) { Place(prefab, p, g, root, finish); continue; }
                // as if instantiated at the piece's place under the level root and scaled to p.Scale
                var at = root.localToWorldMatrix * Matrix4x4.TRS(root.InverseTransformPoint(p.Position), Quaternion.Inverse(root.rotation) * p.Rotation, p.Scale);
                var chunk = MeshBatcher.ChunkOf(p.Position);
                foreach (var part in PartsOf(prefab))
                {
                    if (IsDecal(p.Kind))
                    {
                        // decay and posters: the whole image on the quad, the material picked from the style's list
                        batcher.Add(chunk, part.look, DecalOf(p, g), part.mesh, 0, at * part.local, CellOf(p));
                        continue;
                    }
                    if (finish)
                    {
                        var mat = FinishOf(p, g, out var tiling);
                        batcher.Add(chunk, part.look, mat, part.mesh, 0, at * part.local, tiling);
                        if (mat != null && p.Kind is DecorKind.FloorFinish or DecorKind.WallFinish or DecorKind.CeilingFinish)
                            s_Finishes.Add((p.Kind, BoundsOf(part.mesh.bounds, at * part.local), mat));
                        continue;
                    }
                    if (IsWallPart(p.Kind, part.name, g))
                    {
                        // an arch's spandrels are the wall itself: its finish, its texture continuing over the opening
                        var n = p.Rotation * Vector3.forward;
                        var right = Vector3.Cross(Vector3.up, -n);
                        var (paper, tile) = WallOf(p.Variant, g); // the finish of the room on the arch's side
                        var wall = new WallProjection
                        {
                            Right = right, Normal = n, Across = DecorGeometry.Across(right), Tile = tile, FloorY = p.Position.y,
                        };
                        // in the plane of the finish quads around the opening (6 mm off the wall), or the outline filters draw the step
                        batcher.Add(chunk, part.look, paper ?? g.Wall, part.mesh, 0, Matrix4x4.Translate(n * DecorGeometry.FinishLift) * at * part.local, null, wall);
                        continue;
                    }
                    var style = thing ? null : MaterialFor(p.Kind, part.name, g, p.Variant);
                    // no wall finish to continue: the spandrels with their lap stand just proud of the wall (no z-fighting with it)
                    var place = p.Kind == DecorKind.Arch && part.name.StartsWith("Body")
                        ? Matrix4x4.Translate(p.Rotation * Vector3.forward * DecorGeometry.FinishLift) * at * part.local
                        : at * part.local;
                    // (a cove of the room's floor: its pattern at the floor's own size — the kit's map is in metres)
                    Vector4? coveTile = null;
                    if (p.Kind == DecorKind.CoveBase && p.Variant > 0 && g.RoomFloors != null && p.Variant <= g.RoomFloors.Length && style == g.RoomFloors[p.Variant - 1].Material)
                    {
                        float tile = Mathf.Max(0.05f, g.RoomFloors[p.Variant - 1].Tile);
                        // (the 1 m piece is stretched to its run: along it the map is scaled by the run's length, and
                        // starts where the wall puts it, so the pattern runs on from piece to piece)
                        float along = Vector3.Dot(p.Position, p.Rotation * Vector3.right);
                        coveTile = new Vector4(p.Scale.x / tile, 1f / tile, along / tile, 0f);
                    }
                    for (int i = 0; i < (style != null ? 1 : part.materials.Length); i++)
                        batcher.Add(chunk, part.look, style != null ? style : part.materials[i], part.mesh, i, place, coveTile);
                }
            }
            if (FrameBudget.Over)
            {
                yield return true;
                if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
            }
            // (a group at a time; the meshes are the level's from the first: one left half-made by a cleared house goes with it)
            var baked = new List<BakedBatch>();
            int kept = 0;
            foreach (var _ in batcher.BakeSteps(baked))
            {
                for (; kept < baked.Count; kept++) s_Meshes.Add(baked[kept].Mesh);
                yield return true;
                if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
            }
            for (; kept < baked.Count; kept++) s_Meshes.Add(baked[kept].Mesh);
            var absorbed = new bool[baked.Count];
            var shadows = new List<(Vector3Int chunk, Mesh mesh, bool twoSided)>();
            int keptShadows = 0;
            if (VisualStyles.Config != null && VisualStyles.Config.ShadowCaster != null && !Stealth.Game.DevFlags.NoShadowProxies)
                foreach (var _ in MeshBatcher.BakeShadowsSteps(baked, absorbed, shadows))
                {
                    for (; keptShadows < shadows.Count; keptShadows++) s_Meshes.Add(shadows[keptShadows].mesh);
                    yield return true;
                    if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
                }
            for (; keptShadows < shadows.Count; keptShadows++) s_Meshes.Add(shadows[keptShadows].mesh);
            int first = s_Batches.Count;
            foreach (var _ in MeshBatcher.Spawn(baked, holder, root, "Decor", s_Batches))
            {
                yield return true;
                if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
            }
            foreach (var _ in MeshBatcher.SpawnShadows(shadows, baked, absorbed, s_Batches.GetRange(first, baked.Count), holder, VisualStyles.Config?.ShadowCaster, VisualStyles.Config?.ShadowCasterTwoSided, root, "Decor", s_Batches))
            {
                yield return true;
                if (run != s_Run || ActiveLevel.Root != levelRoot || root == null) yield break;
            }
            Version++;
        }

        /// <summary>
        /// Parts of doors that are the wall itself (the corners round the vault's round door, <see cref="AutoDoor.WallParts"/>):
        /// the wall finish with the wall's own texture layout, in the plane of the finish quads round the opening — the
        /// door sits in the wall without a seam. Their own renderers (the bare wall's look) step aside.
        /// </summary>
        static void AddWallParts(MeshBatcher batcher, List<MeshRenderer> parts, StyleGeometry g, StyleKit kit)
        {
            if (parts == null) return;
            foreach (var r in parts)
            {
                if (r == null || !r.TryGetComponent<MeshFilter>(out var mf) || !MeshBatcher.CanMerge(mf.sharedMesh)) continue;
                // the vault's side of its door wall is the vault's steel, the corridor's side the style's wall
                bool inside = r.gameObject.name == "WallBack" && kit.VaultWall != null;
                var t = r.transform;
                var n = t.forward; // the face looks out of the wall along the part's +Z
                // the finish of the room it faces: its wall, and the lower band up to its height
                var (upper, lower, split) = WallFaceDecor.FinishInto(t.position - n * (LevelMetrics.WallThickness / 2f), n * (1f + LevelMetrics.WallThickness), g, ActiveLevel.Layout);
                var (mat, tile) = inside ? (kit.VaultWall, kit.VaultWallTile) : upper >= 0 ? WallOf(upper, g) : (null, 1f);
                var (band, bandTile) = !inside && lower >= 0 ? WallOf(lower, g) : (null, 1f);
                if (mat == null && band == null) continue;
                void Put(Mesh mesh, Material m, float size)
                {
                    if (mesh == null || m == null) return;
                    var wall = new WallProjection
                    {
                        Right = Vector3.Cross(Vector3.up, -n), Normal = n, Across = DecorGeometry.Across(Vector3.Cross(Vector3.up, -n)),
                        Tile = size, FloorY = t.position.y,
                    };
                    batcher.Add(MeshBatcher.ChunkOf(t.position), BatchLook.Of(r), m, mesh, 0,
                        Matrix4x4.Translate(n * DecorGeometry.FinishLift) * t.localToWorldMatrix, null, wall);
                }
                if (band == null) Put(mf.sharedMesh, mat, tile);
                else
                {
                    var (under, over) = MeshSplit.AtHeight(mf.sharedMesh, split);
                    if (under != null) s_Meshes.Add(under);
                    if (over != null) s_Meshes.Add(over);
                    Put(under, band, bandTile);
                    Put(over, mat, tile);
                }
                r.forceRenderingOff = true;
            }
        }

        static readonly Dictionary<GameObject, bool> s_Mergeable = new();
        /// <summary>The kit of the last rebuild (its vault finishes).</summary>
        static StyleKit s_Kit;
        /// <summary>Metres one repeat of a department stripe's paint covers.</summary>
        const float UnitBandTile = 2f;
        static MaterialPropertyBlock s_Block;
        static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        static bool Mergeable(GameObject prefab)
        {
            if (s_Mergeable.TryGetValue(prefab, out var ok)) return ok;
            ok = true;
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && (!r.TryGetComponent<MeshFilter>(out var mf) || !MeshBatcher.CanMerge(mf.sharedMesh))) ok = false;
            s_Mergeable[prefab] = ok;
            if (!ok) Debug.LogWarning($"[StyleDecor] {prefab.name}: mesh not readable, drawn piece by piece");
            return ok;
        }

        /// <summary>A piece whose mesh cannot be merged (not readable): its own instance, as before merging.</summary>
        static void Place(GameObject prefab, DecorPiece p, StyleGeometry g, Transform root, bool finish)
        {
            var go = Object.Instantiate(prefab, p.Position, p.Rotation, root);
            go.transform.localScale = p.Scale;
            s_Batches.Add(go);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                if (p.Kind == DecorKind.WallThing) continue;
                if (!finish)
                {
                    var m = MaterialFor(p.Kind, r.gameObject.name, g, p.Variant);
                    if (m != null) r.sharedMaterial = m;
                    continue;
                }
                if (IsDecal(p.Kind)) 
                {
                    r.sharedMaterial = DecalOf(p, g);
                    s_Block ??= new MaterialPropertyBlock();
                    s_Block.Clear();
                    s_Block.SetVector(BaseMapSt, CellOf(p));
                    r.SetPropertyBlock(p.Kind == DecorKind.Trace ? s_Block : null);
                    continue;
                }
                r.sharedMaterial = FinishOf(p, g, out var tiling);
                s_Block ??= new MaterialPropertyBlock();
                s_Block.Clear();
                s_Block.SetVector(BaseMapSt, tiling);
                r.SetPropertyBlock(s_Block);
            }
        }

        static bool IsDecal(DecorKind k) => k is DecorKind.FloorDecal or DecorKind.WallDecal or DecorKind.Poster or DecorKind.Trace;

        /// <summary>Which part of its picture a decal shows: all of it, but for a mark on the marks' sheet.</summary>
        static Vector4 CellOf(DecorPiece p) => p.Kind == DecorKind.Trace ? TraceAtlas.Tiling(p.Variant, p.Mirrored) : new Vector4(1f, 1f, 0f, 0f);

        /// <summary>
        /// A wall finish by its variant (<see cref="DecorPiece.Variant"/>): 0 the style's wall, 1 + 2k the k-th room look's
        /// wall, 2 + 2k its lower band; and the metres one repeat of its texture covers.
        /// </summary>
        static (Material, float) WallOf(int variant, StyleGeometry g)
        {
            int k = (variant - 1) / 2;
            if (variant <= 0 || g.RoomLooks == null || k >= g.RoomLooks.Length) return (g.Wall, g.WallTile);
            var look = g.RoomLooks[k];
            return variant % 2 == 1 ? (look.Wall ?? g.Wall, look.Wall != null ? look.WallTile : g.WallTile) : (look.Lower, look.LowerTile);
        }

        /// <summary>A mesh's box carried by a matrix (the box round its eight corners).</summary>
        static Bounds BoundsOf(Bounds local, Matrix4x4 m)
        {
            var b = new Bounds(m.MultiplyPoint3x4(local.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
                b.Encapsulate(m.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
            return b;
        }

        /// <summary>The material of a decal: its variant in the style's decay or poster list.</summary>
        static Material DecalOf(DecorPiece p, StyleGeometry g)
        {
            if (p.Kind == DecorKind.Trace) return s_Kit != null ? s_Kit.Traces : null;
            if (p.Ruin)
            {
                var ruin = s_Kit == null ? null : p.Kind == DecorKind.FloorDecal ? s_Kit.RuinFloor : s_Kit.RuinWall;
                return ruin == null || ruin.Length == 0 ? null : ruin[Mathf.Max(0, p.Variant) % ruin.Length];
            }
            var list = p.Kind switch { DecorKind.FloorDecal => g.FloorDecay, DecorKind.WallDecal => g.WallDecay, _ => g.Posters };
            return list != null && p.Variant >= 0 && p.Variant < list.Length ? list[p.Variant] : null;
        }

        /// <summary>The material of a finish quad and its texture tiling (as a _BaseMap_ST: the texture follows the world).</summary>
        static Material FinishOf(DecorPiece p, StyleGeometry g, out Vector4 tiling)
        {
            var (mat, tileSize) = p.Kind switch
            {
                DecorKind.FloorFinish when p.Flood && s_Kit != null && s_Kit.Flood != null => (s_Kit.Flood, 2f),
                DecorKind.FloorFinish when p.Threshold => (g.Threshold != null ? g.Threshold : s_Kit != null && s_Kit.Threshold != null ? s_Kit.Threshold : g.Trim, 1f),
                DecorKind.FloorFinish when p.Vault && s_Kit != null && s_Kit.VaultFloor != null => (s_Kit.VaultFloor, s_Kit.VaultFloorTile),
                DecorKind.WallFinish when p.Vault && s_Kit != null && s_Kit.VaultWall != null => (s_Kit.VaultWall, s_Kit.VaultWallTile),
                DecorKind.WallFinish when p.Unit != HospitalUnit.None && s_Kit != null && s_Kit.UnitBands != null && (int)p.Unit < s_Kit.UnitBands.Length
                    && s_Kit.UnitBands[(int)p.Unit] != null => (s_Kit.UnitBands[(int)p.Unit], UnitBandTile),
                DecorKind.WallFinish when p.Variant > 0 => WallOf(p.Variant, g),
                DecorKind.CeilingFinish when p.Variant > 0 && g.RoomLooks != null && p.Variant <= g.RoomLooks.Length
                    => (g.RoomLooks[p.Variant - 1].Ceiling, g.RoomLooks[p.Variant - 1].CeilingTile),
                DecorKind.FloorFinish when p.Variant > 0 && g.RoomFloors != null && p.Variant <= g.RoomFloors.Length
                    => (g.RoomFloors[p.Variant - 1].Material, g.RoomFloors[p.Variant - 1].Tile),
                DecorKind.FloorFinish => (g.Floor, g.FloorTile),
                DecorKind.CeilingFinish => (g.CeilingFinish, g.CeilingTile),
                _ => (g.Wall, g.WallTile),
            };
            float tile = Mathf.Max(0.05f, tileSize);
            tiling = new Vector4(p.Surface.x / tile, p.Surface.y / tile, p.Surface.z / tile, p.Surface.w / tile);
            return mat;
        }

        /// <summary>The drawn parts of a kit prefab, relative to its root (cached: prefabs are assets).</summary>
        static List<(Mesh mesh, Matrix4x4 local, string name, Material[] materials, BatchLook look)> PartsOf(GameObject prefab)
        {
            if (s_Parts.TryGetValue(prefab, out var parts)) return parts;
            parts = new List<(Mesh, Matrix4x4, string, Material[], BatchLook)>();
            var toRoot = prefab.transform.worldToLocalMatrix;
            foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var mf) || !MeshBatcher.CanMerge(mf.sharedMesh)) continue;
                parts.Add((mf.sharedMesh, toRoot * r.transform.localToWorldMatrix, r.gameObject.name, r.sharedMaterials, BatchLook.Of(r)));
            }
            s_Parts[prefab] = parts;
            return parts;
        }

        /// <summary>
        /// A child of a kit piece that is part of the wall it stands in — the spandrels (Body) of an arch, flush with the
        /// wall face — so it takes the style's wall finish with the wall's own texture layout instead of a trim colour:
        /// otherwise the joint with the wall over the opening shows as a line.
        /// </summary>
        public static bool IsWallPart(DecorKind kind, string child, StyleGeometry g) =>
            kind == DecorKind.Arch && g.Wall != null && child.StartsWith("Body");

        /// <summary>
        /// The style material for a child of a kit piece (pure). <paramref name="variant"/>: a coved skirting's room floor
        /// (k + 1: <see cref="StyleGeometry.RoomFloors"/>[k]) — the floor's own sheet or tile turned up the wall, as an
        /// integral flash cove or a sanitary cove tile is; 0: the house's cove.
        /// </summary>
        public static Material MaterialFor(DecorKind kind, string child, StyleGeometry g, int variant = 0)
        {
            if (kind == DecorKind.CoveBase && !child.StartsWith("Eye") && variant > 0 && g.RoomFloors != null && variant <= g.RoomFloors.Length
                && g.RoomFloors[variant - 1].Material != null)
                return g.RoomFloors[variant - 1].Material;
            if (child.StartsWith("Eye")) return g.Glow ?? g.Trim;
            bool accent = child.StartsWith("Accent");
            Material m = kind switch
            {
                DecorKind.Wainscot => accent ? g.Panel : g.Trim,
                DecorKind.Pipes or DecorKind.PipeClamp or DecorKind.PipeBend => g.Pipe,
                DecorKind.Pilaster or DecorKind.Arch => accent ? g.Trim : g.Column,
                DecorKind.Beam => g.Beam,
                DecorKind.IBeam => accent ? g.Pipe : g.Beam,
                DecorKind.Coffer => accent ? g.Trim : g.Beam,
                DecorKind.Tray or DecorKind.TrayHanger => accent ? g.Trim : g.Pipe,
                DecorKind.CeilingEdge => s_Kit == null ? null : accent ? s_Kit.CeilingGap : s_Kit.CeilingEdge,
                DecorKind.CoveBase => g.Cove,
                DecorKind.Rail or DecorKind.Handrail or DecorKind.HandrailEnd or DecorKind.CornerGuard => accent ? g.Trim : g.Rail,
                _ => g.Trim,
            };
            return m != null ? m : g.Trim; // (an empty field of a saved asset is not a plain null in the editor)
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Batches.Clear();
            s_Meshes.Clear();
            s_Parts.Clear();
            s_Look = default;
            s_LookKit = default;
            Count = default;
            s_Run = default;
            s_Mergeable.Clear();
            s_Kit = default;
            s_Block = default;
        }
    }
}
