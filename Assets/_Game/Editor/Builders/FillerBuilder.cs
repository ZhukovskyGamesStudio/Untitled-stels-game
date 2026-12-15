using Stealth.Items;
using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.PaperBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The furniture's filler (<see cref="PropFiller"/>): the books of a bookcase's boards and the magazines of a rack, in
    /// muted covers of one palette (<see cref="PropFiller.Tones"/>: browns and blacks) — no colliders, nothing to use, plainly not
    /// loot beside the real book's red cover. Every piece is a bare box of the size of what it stands for (copies of the
    /// items' own models read as things to take: the user's verdict, 02.12.2026); the models named below only give the
    /// sizes. A bookcase's boards get rows of books (the books of Tools/Blender/variants.py) with a gap where a real book
    /// may stand and a stand-in otherwise; a magazine rack's slots stand-in magazines. Nothing else is filled: grey things
    /// in drawers and cupboards misled the players (user, 2026-12-14). Every look is merged into one mesh
    /// (Art/Models/Generated/Filler): a renderer a look, in the furniture's merged mesh like the rest of it.
    /// </summary>
    public static class FillerBuilder
    {
        const string FillerDir = GeneratedDir + "/Filler";

        /// <summary>A piece of filler: a bare box the size of this model (x across, y up, z deep), in one of the <see cref="PropFiller.Tones"/>.</summary>
        internal readonly struct FillPiece
        {
            public readonly string File;
            public readonly string Tone;
            public FillPiece(string file, string tone) { File = file; Tone = tone; }
        }

        /// <summary>The level faces of a model's meshes (its piece's space): floors and boards facing up, undersides facing down.</summary>
        sealed class FlatFaces
        {
            readonly List<(Vector3 a, Vector3 b, Vector3 c, Vector3 n)> m_Tris = new();

            public FlatFaces(GameObject root, System.Func<MeshFilter, bool> take)
            {
                var toRoot = root.transform.worldToLocalMatrix;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || !take(mf)) continue;
                    var m = toRoot * mf.transform.localToWorldMatrix;
                    float sign = m.determinant < 0f ? -1f : 1f;
                    var v = mf.sharedMesh.vertices;
                    var t = mf.sharedMesh.triangles;
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(v[t[i]]), b = m.MultiplyPoint3x4(v[t[i + 1]]), c = m.MultiplyPoint3x4(v[t[i + 2]]);
                        var n = Vector3.Cross(b - a, c - a);
                        if (n.sqrMagnitude < 1e-12f) continue;
                        n = n.normalized * sign;
                        if (Mathf.Abs(n.y) < 0.55f) continue;
                        m_Tris.Add((a, b, c, n));
                    }
                }
            }

            /// <summary>The height of the triangle over (x, z), if it is over it.</summary>
            static bool Over((Vector3 a, Vector3 b, Vector3 c, Vector3 n) t, float x, float z, out float y)
            {
                y = 0f;
                float d = (t.b.z - t.c.z) * (t.a.x - t.c.x) + (t.c.x - t.b.x) * (t.a.z - t.c.z);
                if (Mathf.Abs(d) < 1e-9f) return false;
                float u = ((t.b.z - t.c.z) * (x - t.c.x) + (t.c.x - t.b.x) * (z - t.c.z)) / d;
                float v = ((t.c.z - t.a.z) * (x - t.c.x) + (t.a.x - t.c.x) * (z - t.c.z)) / d;
                float w = 1f - u - v;
                if (u < -1e-4f || v < -1e-4f || w < -1e-4f) return false;
                y = u * t.a.y + v * t.b.y + w * t.c.y;
                return true;
            }

            /// <summary>The highest face turned up (a board, a sloping tier) over (x, z) no higher than <paramref name="below"/>.</summary>
            public bool Surface(float x, float z, float below, out float y, out Vector3 normal)
            {
                y = float.MinValue;
                normal = Vector3.up;
                bool any = false;
                foreach (var t in m_Tris)
                    if (t.n.y > 0.55f && Over(t, x, z, out float h) && h <= below && h > y) { y = h; normal = t.n; any = true; }
                return any;
            }
        }

        /// <summary>Points of a transform's meshes (and its children's) in the piece's space.</summary>
        static Bounds PartBounds(GameObject root, IEnumerable<MeshFilter> filters)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = root.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>The meshes of a model (each with its place in the model and whether it is an Accent part: pages, a label).</summary>
        static readonly Dictionary<string, (Mesh mesh, Matrix4x4 local, bool accent)[]> s_FillModels = new();

        static (Mesh mesh, Matrix4x4 local, bool accent)[] FillModel(string file)
        {
            if (s_FillModels.TryGetValue(file, out var have)) return have;
            var go = Model(file);
            try
            {
                var list = go.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && !f.name.StartsWith("Loose"))
                    .Select(f => (f.sharedMesh, go.transform.worldToLocalMatrix * f.transform.localToWorldMatrix, f.name.StartsWith("Accent"))).ToArray();
                return s_FillModels[file] = list;
            }
            finally { Object.DestroyImmediate(go); }
        }

        static readonly Dictionary<string, Mesh> s_FillPrimitives = new();

        /// <summary>A plain box of this size round the origin (flat faces, eight corners shared by no face: hard edges) — in memory, merged into the look.</summary>
        static Mesh FillBox(Vector3 size)
        {
            string key = $"b{size.x:0.###}x{size.y:0.###}x{size.z:0.###}";
            if (s_FillPrimitives.TryGetValue(key, out var have) && have != null) return have;
            var h = Vector3.Max(size / 2f, Vector3.one * 0.002f);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                int i = verts.Count;
                var c = Vector3.Scale(n, h);
                var du = Vector3.Scale(u, h);
                var dv = Vector3.Scale(v, h);
                verts.Add(c - du - dv); verts.Add(c + du - dv); verts.Add(c + du + dv); verts.Add(c - du + dv);
                for (int k = 0; k < 4; k++) normals.Add(n);
                // wound to face along n (Unity: clockwise front)
                bool flip = Vector3.Dot(Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]), n) < 0f;
                if (flip) tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.forward);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.forward, Vector3.up);
            Face(Vector3.forward, Vector3.right, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            var mesh = new Mesh { name = key };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return s_FillPrimitives[key] = mesh;
        }

        /// <summary>The bounds of a piece in its own frame.</summary>
        static Bounds PieceBounds(FillPiece p)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var (mesh, local, _) in FillModel(p.File))
            {
                var mb = mesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    var c = local.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(c, Vector3.zero); any = true; }
                    else b.Encapsulate(c);
                }
            }
            return b;
        }

        /// <summary>A look under construction: the pieces placed so far (in the piece's space) by tone, merged by <see cref="Finish"/>.</summary>
        internal sealed class FillLook
        {
            public readonly SortedDictionary<string, List<CombineInstance>> Tones = new(System.StringComparer.Ordinal);
            public bool Empty => Tones.Count == 0;

            /// <summary>Adds a piece placed by <paramref name="place"/> (the piece's frame → the furniture's space): a bare box of its size.</summary>
            public void Add(FillPiece p, Matrix4x4 place)
            {
                var b = PieceBounds(p);
                if (!Tones.TryGetValue(p.Tone, out var list)) Tones[p.Tone] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = FillBox(b.size), subMeshIndex = 0, transform = place * Matrix4x4.Translate(b.center) });
            }
        }

        /// <summary>
        /// The look as one object under <paramref name="parent"/>: its pieces merged into one mesh (a submesh per tone), saved
        /// as <c>Generated/Filler/<paramref name="key"/></c>; hidden (<see cref="PropFiller.Fill"/> shows it). No collider.
        /// </summary>
        internal static GameObject Finish(FillLook look, Transform parent, GameObject root, string key)
        {
            var go = new GameObject("FillerLook");
            go.transform.SetParent(parent, false);
            go.SetActive(false);
            if (look.Empty) return go;
            // the pieces were placed in the furniture's space: into the look's own
            var toLook = go.transform.worldToLocalMatrix * root.transform.localToWorldMatrix;
            Mesh Merge(List<CombineInstance> parts)
            {
                if (parts.Count == 0) return null;
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(parts.Select(c => { c.transform = toLook * c.transform; return c; }).ToArray(), true, true);
                return m;
            }
            var tones = new List<(Mesh mesh, Material mat)>();
            foreach (var (tone, parts) in look.Tones) tones.Add((Merge(parts), M(tone)));
            var merged = new Mesh { indexFormat = IndexFormat.UInt32, name = key };
            merged.CombineMeshes(tones.Select(t => new CombineInstance { mesh = t.mesh, transform = Matrix4x4.identity }).ToArray(), false, true);
            merged.RecalculateBounds();
            foreach (var t in tones) Object.DestroyImmediate(t.mesh);
            go.AddComponent<MeshFilter>().sharedMesh = SaveFillerMesh(merged, key);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = tones.Select(t => t.mat).ToArray();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Saves a merged look (keeping the asset of an earlier build, so references stay).</summary>
        static Mesh SaveFillerMesh(Mesh mesh, string key)
        {
            EnsureFolder(FillerDir);
            string path = $"{FillerDir}/{key}.asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, have);
            have.name = key;
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(have);
            return have;
        }

        /// <summary>A hash of a name that is the same in every run of the editor (the filler of a prefab is laid out the same each build).</summary>
        static int StableHash(string s)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in s) h = h * 31 + ch;
                return h & 0x7fffffff;
            }
        }

        /// <summary>The prefab's filler component (added once).</summary>
        static PropFiller FillerOf(GameObject go) => go.GetComponent<PropFiller>() ?? go.AddComponent<PropFiller>();

        static void AddSet(PropFiller filler, Transform root, int spot = -1) =>
            filler.Sets = filler.Sets.Append(new PropFiller.Set { Root = root, Spot = spot }).ToArray();

        static Transform NewSet(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>
        /// A stand-in of a spot's real item in the very pose the real one would take (<see cref="PropDressing.Pose"/>), in a
        /// muted tone (<see cref="PropFiller.Tones"/>), shown while no real one lies there — for the spots of <paramref name="item"/>.
        /// </summary>
        internal static void SpotStandIns(GameObject go, string item)
        {
            var spots = go.GetComponent<PropSpots>();
            int shape = System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == item);
            string file = $"item_{item}_model";
            if (spots == null || shape < 0 || !RoomsBuilder.HasModel(file)) return;
            var filler = FillerOf(go);
            var rng = new System.Random(StableHash(go.name) ^ 0x7013);
            for (int k = 0; k < spots.Items.Length && k < spots.Points.Length; k++)
            {
                if (spots.Items[k] != item) continue;
                var pose = spots.PoseOf(k);
                var (rot, offset) = PropDressing.Pose(pose, spots.TiltOf(k), k < spots.Yaws.Length ? spots.Yaws[k] : 0f, ItemCatalog.ModelSize(shape));
                var at = spots.Points[k] + offset + Vector3.up * (pose == SpotPose.Flat ? 0.002f : 0.004f);
                var look = new FillLook();
                look.Add(new FillPiece(file, PropFiller.Tones[rng.Next(PropFiller.Tones.Length)]), Matrix4x4.TRS(at, rot, Vector3.one));
                var set = NewSet(go.transform, $"FillerSpot{k}");
                Finish(look, set, go, $"{go.name}_spot{k}");
                AddSet(filler, set, spot: k);
            }
        }

        /// <summary>
        /// Rows of grey books on every board of a bookcase (two looks a board): books of mixed sizes spines out, a gap now
        /// and then, a stack lying flat, one leaning at a row's end — and a gap where the board's spot is (a real book stands
        /// there now and then, a grey one otherwise: <see cref="SpotStandIns"/>).
        /// </summary>
        internal static GameObject ShelfFiller(GameObject root)
        {
            if (!VariantsBuilder.BookModels.All(RoomsBuilder.HasModel)) { Debug.LogWarning("[Builder] no book models yet (Tools/Blender/variants.py): the bookcase stays bare"); return root; }
            var shelves = VariantsBuilder.Shelves(root);
            if (shelves.Count == 0) return root;
            var books = VariantsBuilder.BookModels.Select(f => (file: f, b: PieceBounds(new FillPiece(f, PropFiller.Tones[0])))).ToList();
            var lean = RoomsBuilder.HasModel("book_lean") ? PieceBounds(new FillPiece("book_lean", PropFiller.Tones[0])) : default;
            var stack = RoomsBuilder.HasModel("book_stack") ? PieceBounds(new FillPiece("book_stack", PropFiller.Tones[0])) : default;
            var spots = root.GetComponent<PropSpots>();
            var filler = FillerOf(root);
            filler.Frame = root.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name.StartsWith("Body"));
            var rng = new System.Random(StableHash(root.name));
            for (int s = 0; s < shelves.Count; s++)
            {
                var (y, clear, x0, x1, z0, z1) = shelves[s];
                // the board's spot: no grey book there
                float gap0 = float.MaxValue, gap1 = float.MinValue;
                if (spots != null)
                    for (int k = 0; k < spots.Points.Length; k++)
                        if (spots.Items[k] == "book" && Mathf.Abs(spots.Points[k].y - y) < 0.02f && spots.Points[k].x > x0 && spots.Points[k].x < x1)
                        {
                            float half = spots.PoseOf(k) == SpotPose.Upright ? 0.03f : ItemCatalog.ModelSize(ItemCatalog.Book).x / 2f + 0.02f;
                            gap0 = Mathf.Min(gap0, spots.Points[k].x - half);
                            gap1 = Mathf.Max(gap1, spots.Points[k].x + half);
                        }
                var set = NewSet(root.transform, $"FillerBoard{s}");
                for (int row = 0; row < 2; row++)
                {
                    var look = new FillLook();
                    float x = x0 + (float)rng.NextDouble() * 0.04f;
                    void Put(string file, Bounds b)
                    {
                        // spine to the front: the book's front (+Z) a couple of centimetres in from the board's front edge
                        look.Add(new FillPiece(file, PropFiller.Tones[rng.Next(PropFiller.Tones.Length)]), Matrix4x4.Translate(new Vector3(x + b.size.x / 2f - b.center.x, y - b.min.y, z1 - 0.02f - b.max.z)));
                        x += b.size.x + 0.002f;
                    }
                    bool Clashes(float w) => x + w > gap0 && x < gap1;
                    while (x < x1 - 0.06f)
                    {
                        double roll = rng.NextDouble();
                        if (roll < 0.06 && stack.size.x > 0f && x + stack.size.x < x1 && stack.size.y < clear && !Clashes(stack.size.x)) { Put("book_stack", stack); x += 0.02f; continue; }
                        if (roll < 0.11) { x += 0.04f + (float)rng.NextDouble() * 0.08f; continue; } // a gap
                        var fits = books.Where(k => k.b.size.y < clear - 0.01f && k.b.size.z < z1 - z0 && x + k.b.size.x < x1).ToList();
                        if (fits.Count == 0) break;
                        var pick = fits[rng.Next(fits.Count)];
                        if (Clashes(pick.b.size.x)) { x = gap1 + 0.002f; continue; }
                        Put(pick.file, pick.b);
                    }
                    if (lean.size.x > 0f && rng.NextDouble() < 0.5 && lean.size.y < clear && x + lean.size.x < x1 && !Clashes(lean.size.x)) Put("book_lean", lean);
                    Finish(look, set, root, $"{root.name}_board{s}_{row}");
                }
                AddSet(filler, set);
            }
            SpotStandIns(root, "book");
            return root;
        }

        /// <summary>
        /// The shoe rack: the real plain boots stand on its top board now and then (two spots, toes to the front) — its tiers
        /// are too low for a real pair, which stood there on its side.
        /// </summary>
        internal static GameObject ShoeRackSpots(GameObject go)
        {
            var spots = go.GetComponent<PropSpots>();
            if (spots == null) return go;
            var surfaces = new FlatFaces(go, mf => !mf.name.StartsWith("Loose"));
            // the real boots: on the top board, a pair at each end (the house's loot lies in its middle: Furnisher)
            var all = PartBounds(go, go.GetComponentsInChildren<MeshFilter>(true));
            var items = new List<string>();
            var points = new List<Vector3>();
            float reach = Mathf.Max(0f, all.extents.x - ItemCatalog.ModelSize(ItemCatalog.Boots).z / 2f - 0.02f);
            foreach (float side in new[] { -1f, 1f })
            {
                float x = all.center.x + side * reach;
                if (!surfaces.Surface(x, all.center.z, all.max.y + 1f, out float top, out _)) continue;
                items.Add("boots");
                points.Add(new Vector3(x, top, all.center.z));
            }
            spots.Items = items.ToArray();
            spots.Points = points.ToArray();
            spots.Yaws = points.Select(_ => 90f).ToArray();
            spots.Poses = points.Select(_ => SpotPose.Flat).ToArray();
            spots.Tilts = points.Select(_ => 0f).ToArray();
            return go;
        }
    }
}
