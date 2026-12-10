using System.Collections.Generic;
using System.Linq;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The furniture's dull grey filler (<see cref="PropFiller"/>): one flat grey material (two tones, <c>Filler</c> and
    /// <c>FillerPale</c>), no colliders, nothing to use — scenery that plainly is not loot. Every piece is a bare primitive —
    /// a box, or an eight-sided cylinder for what is round (a bottle, a can, a roll) — of the size of what it stands for:
    /// grey copies of the items' own models still read as things to take (the user's verdict, 02.12.2026); the models
    /// named below only give the sizes. A bookcase's boards get rows of
    /// grey books (the books of Tools/Blender/variants.py) with a gap where a real book may stand and a grey one standing in
    /// it otherwise; a magazine rack's slots grey magazines; a shoe rack's tiers grey shoes (its real boots stand on its
    /// top); every compartment of what opens (a cupboard behind its door, a drawer) one or two looks of grey boxes,
    /// binders, jars, folded cloth along its sides — its middle is where hidden loot appears. Every look is merged into
    /// one mesh (Art/Models/Generated/Filler): a renderer a look, in the furniture's merged mesh like the rest of it (a
    /// drawer's look rides with the drawer).
    /// </summary>
    public static partial class AssetBuilder
    {
        const string FillerDir = GeneratedDir + "/Filler";

        /// <summary>Furniture that opens but gets no filler: appliances (nothing grey goes in an oven or a washing machine), what holds no loot.</summary>
        static readonly HashSet<PropKind> NoFiller = new()
        {
            PropKind.Stove, PropKind.Microwave, PropKind.WashingMachine, PropKind.Dishwasher, PropKind.FumeHood, PropKind.Safe,
            PropKind.ToiletStall, PropKind.MedWorkstation, PropKind.DrugDispenser,
        };

        enum FillTheme { Office, Kitchen, Bath, Clothes, Shoes, Media, Clinic }

        static FillTheme ThemeOf(PropKind k) => k switch
        {
            PropKind.Fridge or PropKind.KitchenCounter or PropKind.KitchenSink or PropKind.PantryCabinet or PropKind.WallCabinet or PropKind.KitchenIsland => FillTheme.Kitchen,
            PropKind.BathVanity or PropKind.MirrorSink or PropKind.DoubleSink or PropKind.MedicineCabinet => FillTheme.Bath,
            PropKind.Wardrobe or PropKind.Dresser or PropKind.NightTable or PropKind.Lockers => FillTheme.Clothes,
            PropKind.ShoeCabinet => FillTheme.Shoes,
            PropKind.TvStand or PropKind.AvCredenza or PropKind.GamingCorner => FillTheme.Media,
            PropKind.MedicationCart or PropKind.AnesthesiaMachine or PropKind.IcuCrashCart => FillTheme.Clinic,
            _ => FillTheme.Office,
        };

        /// <summary>A piece of filler: a model painted grey, or a chamfered grey box (x across, y up, z deep); up to <see cref="Stack"/> on one another.</summary>
        readonly struct FillPiece
        {
            public readonly string File;
            public readonly Vector3 Box;
            public readonly int Stack;
            public readonly bool Pale;
            public FillPiece(string file, int stack = 1, bool pale = false) { File = file; Box = default; Stack = stack; Pale = pale; }
            public FillPiece(Vector3 box, int stack = 1, bool pale = false) { File = null; Box = box; Stack = stack; Pale = pale; }
        }

        static FillPiece Grey(string file, int stack = 1, bool pale = false) => new(file, stack, pale);
        static FillPiece Block(float x, float y, float z, int stack = 1, bool pale = false) => new(new Vector3(x, y, z), stack, pale);

        /// <summary>What stands in a compartment behind a door, by the piece's theme.</summary>
        static FillPiece[] DoorPieces(FillTheme t) => t switch
        {
            FillTheme.Kitchen => new[] { Grey("vend_bottle_0"), Grey("vend_bottle_2"), Grey("vend_can_1"), Grey("vend_can_3", 2), Grey("item_cans_model", 2), Block(0.07f, 0.2f, 0.07f), Block(0.1f, 0.24f, 0.07f, 1, true) },
            FillTheme.Bath => new[] { Grey("item_toiletpaper_model", 3, true), Grey("vend_bottle_1"), Grey("cube_towels"), Block(0.12f, 0.07f, 0.08f, 2), Block(0.06f, 0.16f, 0.06f, 1, true) },
            FillTheme.Clothes => new[] { Block(0.3f, 0.06f, 0.25f, 5), Block(0.2f, 0.12f, 0.32f, 3, true), Grey("cube_towels"), Grey("cube_basket"), Grey("item_boots_model") },
            FillTheme.Shoes => new[] { Grey("item_boots_model"), Grey("item_boots_model"), Block(0.2f, 0.12f, 0.32f, 3, true) },
            FillTheme.Media => new[] { Grey("book_1"), Grey("book_3"), Grey("item_magazine_model", 6, true), Block(0.3f, 0.08f, 0.22f, 2), Grey("cube_box_1") },
            FillTheme.Clinic => new[] { Block(0.12f, 0.06f, 0.18f, 3, true), Grey("vend_bottle_0"), Block(0.08f, 0.1f, 0.08f, 2) },
            _ => new[] { Block(0.06f, 0.3f, 0.27f), Block(0.06f, 0.3f, 0.27f, 1, true), Grey("cube_box_0"), Grey("cube_box_1"), Block(0.21f, 0.05f, 0.297f, 4, true), Grey("book_0"), Grey("book_2") },
        };

        /// <summary>What lies in a drawer (flat things), by the piece's theme.</summary>
        static FillPiece[] DrawerPieces(FillTheme t) => t switch
        {
            FillTheme.Kitchen => new[] { Block(0.26f, 0.045f, 0.32f), Block(0.25f, 0.03f, 0.2f, 3, true), Block(0.1f, 0.04f, 0.15f, 2) },
            FillTheme.Bath => new[] { Grey("item_soap_model", 2), Grey("item_toothpaste_model"), Block(0.25f, 0.03f, 0.2f, 3, true) },
            FillTheme.Clothes or FillTheme.Shoes => new[] { Block(0.28f, 0.05f, 0.24f, 2), Grey("item_socks_model", 2), Grey("item_gloves_model"), Block(0.25f, 0.03f, 0.2f, 2, true) },
            FillTheme.Media => new[] { Grey("item_magazine_model", 3, true), Block(0.2f, 0.05f, 0.14f, 2) },
            FillTheme.Clinic => new[] { Grey("item_pills_model", 2), Block(0.1f, 0.04f, 0.15f, 3, true), Grey("item_bandage_model") },
            _ => new[] { Block(0.235f, 0.012f, 0.31f, 4, true), Block(0.21f, 0.05f, 0.297f, 1, true), Grey("item_tape_model"), Block(0.1f, 0.04f, 0.15f, 2), Block(0.2f, 0.03f, 0.06f), Grey("item_matches_model") },
        };

        // ------------------------------------------------------------------ the surfaces of a model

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

            /// <summary>The heights of the floors facing up over (x, z) between <paramref name="lo"/> and <paramref name="hi"/>, lowest first (one a level).</summary>
            public List<float> Floors(float x, float z, float lo, float hi)
            {
                var ys = new List<float>();
                foreach (var t in m_Tris)
                    if (t.n.y > 0.8f && Over(t, x, z, out float y) && y >= lo && y <= hi) ys.Add(y);
                ys.Sort();
                var levels = new List<float>();
                foreach (float y in ys)
                    if (levels.Count == 0 || y - levels[^1] > 0.03f) levels.Add(y);
                    else levels[^1] = Mathf.Max(levels[^1], y);
                return levels;
            }

            /// <summary>The lowest underside over (x, z) above <paramref name="above"/>, or <paramref name="none"/>.</summary>
            public float Ceiling(float x, float z, float above, float none)
            {
                float best = none;
                foreach (var t in m_Tris)
                    if (t.n.y < -0.8f && Over(t, x, z, out float y) && y > above && y < best) best = y;
                return best;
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

        // ------------------------------------------------------------------ a look: pieces merged into one mesh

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

        /// <summary>The models whose stand-in is a cylinder standing on its end (round things); every other is a box.</summary>
        static bool RoundPiece(string file) =>
            file.Contains("bottle") || file.Contains("can") || file.Contains("toiletpaper") || file.Contains("pills") || file.Contains("tape") || file.Contains("basket");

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

        /// <summary>An eight-sided cylinder of this size round the origin (its axis up, its width x and depth z): sides shaded flat, two caps.</summary>
        static Mesh FillCylinder(Vector3 size)
        {
            string key = $"c{size.x:0.###}x{size.y:0.###}x{size.z:0.###}";
            if (s_FillPrimitives.TryGetValue(key, out var have) && have != null) return have;
            const int sides = 8;
            float rx = Mathf.Max(0.002f, size.x / 2f), rz = Mathf.Max(0.002f, size.z / 2f), hy = Mathf.Max(0.002f, size.y / 2f);
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            Vector3 Rim(int k, float y)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / sides;
                return new Vector3(Mathf.Cos(a) * rx, y, Mathf.Sin(a) * rz);
            }
            void Tri(int a, int b, int c, Vector3 n)
            {
                bool flip = Vector3.Dot(Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]), n) < 0f;
                if (flip) tris.AddRange(new[] { a, c, b }); else tris.AddRange(new[] { a, b, c });
            }
            for (int k = 0; k < sides; k++)
            {
                // a flat side: four corners of its own
                var a0 = Rim(k, -hy); var a1 = Rim(k + 1, -hy); var b1 = Rim(k + 1, hy); var b0 = Rim(k, hy);
                var n = Vector3.Cross(b0 - a0, a1 - a0).normalized;
                var mid = (a0 + a1) / 2f;
                if (Vector3.Dot(n, new Vector3(mid.x, 0f, mid.z)) < 0f) n = -n;
                int i = verts.Count;
                verts.Add(a0); verts.Add(a1); verts.Add(b1); verts.Add(b0);
                for (int m = 0; m < 4; m++) normals.Add(n);
                Tri(i, i + 1, i + 2, n);
                Tri(i, i + 2, i + 3, n);
            }
            foreach (float y in new[] { hy, -hy })
            {
                var n = y > 0f ? Vector3.up : Vector3.down;
                int c = verts.Count;
                verts.Add(new Vector3(0f, y, 0f));
                normals.Add(n);
                for (int k = 0; k < sides; k++) { verts.Add(Rim(k, y)); normals.Add(n); }
                for (int k = 0; k < sides; k++) Tri(c, c + 1 + k, c + 1 + (k + 1) % sides, n);
            }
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
            if (p.File == null) return new Bounds(Vector3.zero, p.Box);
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

        /// <summary>A look under construction: the grey pieces placed so far (in the piece's space), merged by <see cref="Finish"/>.</summary>
        sealed class FillLook
        {
            public readonly List<CombineInstance> Grey = new(), Pale = new();
            public bool Empty => Grey.Count == 0 && Pale.Count == 0;
            public float Top = float.MinValue; // the highest point placed

            /// <summary>Adds a piece placed by <paramref name="place"/> (the piece's frame → the furniture's space): a bare box or cylinder of its size.</summary>
            public void Add(FillPiece p, Matrix4x4 place)
            {
                var b = PieceBounds(p);
                var mesh = p.File != null && RoundPiece(p.File) ? FillCylinder(b.size) : FillBox(b.size);
                (p.Pale ? Pale : Grey).Add(new CombineInstance { mesh = mesh, subMeshIndex = 0, transform = place * Matrix4x4.Translate(b.center) });
                for (int k = 0; k < 8; k++)
                    Top = Mathf.Max(Top, place.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))).y);
            }
        }

        /// <summary>
        /// The look as one object under <paramref name="parent"/>: its pieces merged into one mesh (a submesh per tone), saved
        /// as <c>Generated/Filler/<paramref name="key"/></c>; hidden (<see cref="PropFiller.Fill"/> shows it). No collider.
        /// </summary>
        static GameObject Finish(FillLook look, Transform parent, GameObject root, string key)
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
            var grey = Merge(look.Grey);
            if (grey != null) tones.Add((grey, M("Filler")));
            var pale = Merge(look.Pale);
            if (pale != null) tones.Add((pale, M("FillerPale")));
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

        static void AddSet(PropFiller filler, Transform root, int part = -1, int spot = -1, List<Bounds> zones = null, List<int> zoneLook = null)
        {
            filler.Sets = filler.Sets.Append(new PropFiller.Set
            {
                Root = root, Part = part, Spot = spot,
                Zones = zones?.ToArray() ?? new Bounds[0], ZoneLook = zoneLook?.ToArray() ?? new int[0],
            }).ToArray();
        }

        static Transform NewSet(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ------------------------------------------------------------------ spots: stand-ins, books upright

        /// <summary>
        /// A grey copy of a spot's real item in the very pose the real one would take (<see cref="PropDressing.Pose"/>),
        /// shown while no real one lies there — for the spots of <paramref name="item"/>.
        /// </summary>
        static void SpotStandIns(GameObject go, string item)
        {
            var spots = go.GetComponent<PropSpots>();
            int shape = System.Array.FindIndex(ItemCatalog.Shapes, s => s.Id == item);
            string file = $"item_{item}_model";
            if (spots == null || shape < 0 || !HasModel(file)) return;
            var filler = FillerOf(go);
            for (int k = 0; k < spots.Items.Length && k < spots.Points.Length; k++)
            {
                if (spots.Items[k] != item) continue;
                var pose = spots.PoseOf(k);
                var (rot, offset) = PropDressing.Pose(pose, spots.TiltOf(k), k < spots.Yaws.Length ? spots.Yaws[k] : 0f, ItemCatalog.ModelSize(shape));
                var at = spots.Points[k] + offset + Vector3.up * (pose == SpotPose.Flat ? 0.002f : 0.004f);
                var look = new FillLook();
                look.Add(Grey(file), Matrix4x4.TRS(at, rot, Vector3.one));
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
        static GameObject ShelfFiller(GameObject root)
        {
            if (!BookModels.All(HasModel)) { Debug.LogWarning("[Builder] no book models yet (Tools/Blender/variants.py): the bookcase stays bare"); return root; }
            var shelves = Shelves(root);
            if (shelves.Count == 0) return root;
            var books = BookModels.Select(f => (file: f, b: PieceBounds(Grey(f)))).ToList();
            var lean = HasModel("book_lean") ? PieceBounds(Grey("book_lean")) : default;
            var stack = HasModel("book_stack") ? PieceBounds(Grey("book_stack")) : default;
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
                        look.Add(Grey(file, 1), Matrix4x4.Translate(new Vector3(x + b.size.x / 2f - b.center.x, y - b.min.y, z1 - 0.02f - b.max.z)));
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
        /// The shoe rack: grey shoes (the boots' model, made to fit under the tier above) stand on its sloping tiers where its
        /// model had pairs; the real plain boots stand on its top board now and then (two spots, toes to the front) — the
        /// tiers are too low for a real pair, which stood there on its side.
        /// </summary>
        static GameObject ShoeRackFiller(GameObject go)
        {
            var spots = go.GetComponent<PropSpots>();
            if (spots == null || !HasModel("item_boots_model")) return go;
            var surfaces = new FlatFaces(go, mf => !mf.name.StartsWith("Loose"));
            var boots = PieceBounds(Grey("item_boots_model"));
            var filler = FillerOf(go);
            for (int k = 0; k < spots.Points.Length; k++)
            {
                var p = spots.Points[k];
                if (!surfaces.Surface(p.x, p.z, p.y + 0.05f, out float floor, out var normal)) continue;
                float ceiling = surfaces.Ceiling(p.x, p.z, floor + 0.02f, floor + 1f);
                float slope = Vector3.Angle(Vector3.up, normal);
                // toes to the front (the model's toes at −X: turned a quarter), the soles flat on the slats
                float scale = Mathf.Min(1f, ((ceiling - floor) * Mathf.Cos(slope * Mathf.Deg2Rad) - 0.015f) / boots.size.y, 0.3f / boots.size.x);
                if (scale < 0.6f) continue;
                var set = NewSet(go.transform, $"FillerTier{k}");
                for (int v = 0; v < 3; v++)
                {
                    var look = new FillLook();
                    if (v < 2)
                    {
                        var rot = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, 90f + (v == 1 ? 9f : 0f), 0f);
                        var pivot = new Vector3(p.x, floor, p.z) - rot * (new Vector3(boots.center.x, boots.min.y, boots.center.z) * scale) + normal * 0.003f;
                        look.Add(Grey("item_boots_model"), Matrix4x4.TRS(pivot, rot, Vector3.one * scale));
                    }
                    Finish(look, set, go, $"{go.name}_tier{k}_{v}");
                }
                AddSet(filler, set);
            }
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

        // ------------------------------------------------------------------ compartments

        /// <summary>
        /// Grey filler in every compartment of a piece that opens (<see cref="Stealth.Items.Storage"/>; doors and drawers):
        /// two looks each — filler along both sides, or along one — standing on the compartment's own floors (and on a
        /// shelf inside it), behind the door, never in its middle (where hidden loot appears: <see cref="FillerRules.Strips"/>),
        /// never higher than a drawer lets it shut. A drawer's filler rides on it.
        /// </summary>
        static GameObject Filler(GameObject go, PropKind kind)
        {
            var storage = go.GetComponent<Stealth.Items.Storage>();
            if (storage == null || storage.NoLoot || NoFiller.Contains(kind)) return go;
            float front = storage.OpensBack ? -1f : 1f;
            // the parts in the order Storage numbers them (by their number in the model; the first of a number)
            var found = new SortedDictionary<int, (Transform t, PartMotion motion)>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                if (StorageMath.ParsePart(t.name, out var motion, out int n, out _) && !found.ContainsKey(n)) found[n] = (t, motion);
            if (found.Count == 0) return go;
            var moving = new HashSet<Transform>(found.Values.Select(v => v.t));
            bool Moves(Transform t)
            {
                for (; t != null && t != go.transform; t = t.parent)
                    if (moving.Contains(t) || StorageMath.RiderOf(t.name, out _) || t.name.StartsWith("Filler")) return true;
                return false;
            }
            var fixedFaces = new FlatFaces(go, mf => !Moves(mf.transform));
            var body = PartBounds(go, go.GetComponentsInChildren<MeshFilter>(true).Where(mf => !mf.name.StartsWith("Filler")));
            var theme = ThemeOf(kind);
            var doorPieces = DoorPieces(theme).Where(p => p.File == null || HasModel(p.File)).ToArray();
            var drawerPieces = DrawerPieces(theme).Where(p => p.File == null || HasModel(p.File)).ToArray();
            var filler = FillerOf(go);
            var rng = new System.Random(StableHash(go.name) ^ 0x5F11);
            int index = 0;
            foreach (var (n, (t, motion)) in found)
            {
                int part = index++;
                if (motion is not (PartMotion.Door or PartMotion.Drawer)) continue;
                // the part with what rides on it (a fridge door's bins)
                var filters = t.GetComponentsInChildren<MeshFilter>(true).ToList();
                filters.AddRange(go.GetComponentsInChildren<MeshFilter>(true).Where(mf => StorageMath.RiderOf(mf.name, out int k) && k == n && !mf.transform.IsChildOf(t)));
                var b = PartBounds(go, filters);
                if (b.size == Vector3.zero) continue;
                var zones = new List<Bounds>();
                var zoneLook = new List<int>();
                var set = NewSet(motion == PartMotion.Drawer ? t : go.transform, $"FillerSet{part}");
                int side = rng.Next(2) == 0 ? 1 : 2;
                for (int look = 0; look < 2; look++)
                {
                    var fill = new FillLook();
                    var placed = motion == PartMotion.Drawer
                        ? FillDrawer(fill, go, t, b, front, look == 0 ? 0 : side, drawerPieces, rng)
                        : FillCompartment(fill, fixedFaces, b, body, front, look == 0 ? 0 : side, doorPieces, rng);
                    foreach (var z in placed) { zones.Add(z); zoneLook.Add(look); }
                    Finish(fill, set, go, $"{go.name}_part{part}_{look}");
                }
                if (zones.Count == 0) { Object.DestroyImmediate(set.gameObject); continue; }
                AddSet(filler, set, part, -1, zones, zoneLook);
            }
            if (filler.Sets.Length == 0) Object.DestroyImmediate(filler);
            return go;
        }

        /// <summary>
        /// A compartment behind door bounds <paramref name="door"/>: its strips (<paramref name="look"/>, see
        /// <see cref="FillerRules.Strips"/>) filled on each floor found inside; the zones filled (the piece's space).
        /// </summary>
        static List<Bounds> FillCompartment(FillLook fill, FlatFaces faces, Bounds door, Bounds body, float front, int look, FillPiece[] pieces, System.Random rng)
        {
            var zones = new List<Bounds>();
            if (pieces.Length == 0) return zones;
            // inside: behind the door's back face, short of the carcass's back
            float zA = front > 0f ? body.min.z + 0.04f : door.max.z + 0.015f;
            float zB = front > 0f ? door.min.z - 0.015f : body.max.z - 0.04f;
            if (zB - zA < 0.12f) return zones;
            float x0 = door.min.x + 0.03f, x1 = door.max.x - 0.03f;
            foreach (var (a, c) in FillerRules.Strips(x0, x1, look))
            {
                float sx = (a + c) / 2f, sz = (zA + zB) / 2f;
                foreach (float floor in faces.Floors(sx, sz, door.min.y - 0.12f, door.max.y - 0.12f))
                {
                    float ceiling = Mathf.Min(faces.Ceiling(sx, sz, floor + 0.03f, door.max.y), door.max.y) - 0.02f;
                    float room = Mathf.Min(ceiling - floor, 0.62f);
                    if (room < 0.08f) continue;
                    float top = FillStrip(fill, a, c, floor, room, zA, zB, front, a <= x0 + 0.001f, pieces, rng, true);
                    if (top > floor) zones.Add(Box(a, c, floor, top, zA, zB));
                }
            }
            return zones;
        }

        /// <summary>A drawer (<paramref name="drawer"/>: its bounds, the piece's space): its ends filled on its floor, flat and low enough to shut.</summary>
        static List<Bounds> FillDrawer(FillLook fill, GameObject root, Transform drawer, Bounds b, float front, int look, FillPiece[] pieces, System.Random rng)
        {
            var zones = new List<Bounds>();
            if (pieces.Length == 0 || b.size.y > StorageMath.TallFront) return zones;
            // the tray: what lies well behind the front (the front and its handle are wider and stand before it)
            bool Filler(Transform t) { for (; t != null && t != drawer; t = t.parent) if (t.name.StartsWith("Filler")) return true; return false; }
            var points = drawer.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && !Filler(f.transform))
                .SelectMany(f => f.sharedMesh.vertices.Select(v => root.transform.InverseTransformPoint(f.transform.TransformPoint(v))))
                .Where(q => front > 0f ? q.z < b.max.z - 0.08f : q.z > b.min.z + 0.08f).ToArray();
            if (points.Length == 0) return zones;
            float x0 = points.Min(q => q.x) + 0.025f, x1 = points.Max(q => q.x) - 0.025f;
            float zA = front > 0f ? points.Min(q => q.z) + 0.02f : b.min.z + 0.08f;
            float zB = front > 0f ? b.max.z - 0.08f : points.Max(q => q.z) - 0.02f;
            if (x1 - x0 < 0.15f || zB - zA < 0.1f) return zones;
            var own = new FlatFaces(root, mf => mf.transform.IsChildOf(drawer) && !Filler(mf.transform));
            foreach (var (a, c) in FillerRules.Strips(x0, x1, look, true))
            {
                float sx = (a + c) / 2f, sz = (zA + zB) / 2f;
                float floor = StorageMath.DrawerFloor(b, 0f);
                if (own.Surface(sx, sz, b.max.y - 0.04f, out float y, out _) && y > b.min.y - 0.01f) floor = y;
                float room = Mathf.Min(b.max.y - 0.02f - floor - 0.01f, 0.07f);
                if (room < 0.02f) continue;
                float top = FillStrip(fill, a, c, floor, room, zA, zB, front, a <= x0 + 0.001f, pieces, rng, false);
                if (top > floor) zones.Add(Box(a, c, floor, top, zA, zB));
            }
            return zones;
        }

        static Bounds Box(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            var b = new Bounds();
            b.SetMinMax(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
            return b;
        }

        /// <summary>
        /// Fills a strip (<paramref name="a"/>..<paramref name="c"/> across, <paramref name="room"/> high over
        /// <paramref name="floor"/>, <paramref name="zA"/>..<paramref name="zB"/> deep) with pieces side by side from its
        /// outer wall, each made smaller to fit if need be (not below 55 %), stacked where they stack; toward the back of a
        /// cupboard, in the middle of a drawer. Returns the top of what it put (≤ floor: nothing).
        /// </summary>
        static float FillStrip(FillLook fill, float a, float c, float floor, float room, float zA, float zB, float front, bool fromLeft, FillPiece[] pieces, System.Random rng, bool toBack)
        {
            float top = floor;
            float cursor = fromLeft ? a : c;
            float left = c - a;
            float depth = zB - zA;
            for (int tries = 0; tries < 10 && left > 0.035f; tries++)
            {
                var p = pieces[rng.Next(pieces.Length)];
                // a long thing lies with its length into the compartment (turned a quarter when it is longer across than deep)
                var raw = PieceBounds(p);
                float yaw = raw.size.x > raw.size.z && raw.size.x > depth ? 90f : 0f;
                if (front < 0f) yaw += 180f;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                var rb = Turn(raw, rot);
                float scale = Mathf.Min(1f, room / rb.size.y, depth / rb.size.z, left / rb.size.x);
                if (scale < 0.55f) continue;
                float w = rb.size.x * scale, h = rb.size.y * scale, d = rb.size.z * scale;
                float cx = fromLeft ? cursor + w / 2f : cursor - w / 2f;
                float cz = toBack ? (front > 0f ? zA + d / 2f : zB - d / 2f) : (zA + zB) / 2f;
                int count = Mathf.Max(1, Mathf.Min(p.Stack, Mathf.FloorToInt((room + 0.001f) / (h + 0.002f))));
                if (p.Stack > 1) count = Mathf.Max(1, count - rng.Next(Mathf.Max(1, count)));
                for (int k = 0; k < count; k++)
                {
                    float y = floor + k * (h + 0.002f);
                    // (a stacked one a touch askew: a pile, not one block)
                    var turn = k == 0 ? rot : Quaternion.Euler(0f, yaw + (float)(rng.NextDouble() * 4 - 2), 0f);
                    var pivot = new Vector3(cx, y, cz) - turn * new Vector3(raw.center.x, raw.min.y, raw.center.z) * scale;
                    fill.Add(p, Matrix4x4.TRS(pivot, turn, Vector3.one * scale));
                    top = Mathf.Max(top, y + h);
                }
                cursor += fromLeft ? w + 0.008f : -(w + 0.008f);
                left -= w + 0.008f;
            }
            return Mathf.Min(top, floor + room);
        }

        /// <summary>Bounds turned about up (a quarter turn swaps x and z).</summary>
        static Bounds Turn(Bounds b, Quaternion rot)
        {
            var r = new Bounds(rot * b.min, Vector3.zero);
            for (int k = 1; k < 8; k++)
                r.Encapsulate(rot * (b.center + Vector3.Scale(b.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return r;
        }
    }
}
