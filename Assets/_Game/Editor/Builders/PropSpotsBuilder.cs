using Stealth.Level;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static Stealth.EditorTools.AssetBuilder;
using static Stealth.EditorTools.MaterialsBuilder;
using static Stealth.EditorTools.UIBuilder;
using static Stealth.EditorTools.DoorBuilder;
using static Stealth.EditorTools.LevelLightBuilder;
using static Stealth.EditorTools.LevelPrefabBuilder;

namespace Stealth.EditorTools
{
    /// <summary>
    /// The asset builder's spots on the furniture (see <see cref="LevelPrefabBuilder"/>): where loose things and books stand on a prop's model, found from its faces.
    /// </summary>
    public static class PropSpotsBuilder
    {
        /// <summary>
        /// The loose things of a prop's model (<c>Loose&lt;Item&gt;{n}</c>: a keyboard, a book, shoes the model was made with)
        /// come off it, their places kept in <see cref="Stealth.Items.PropSpots"/> — the real item lies there now and then
        /// (<see cref="Stealth.Items.PropDressing"/>).
        /// </summary>
        internal static void LooseSpots(GameObject root, GameObject model)
        {
            var loose = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name.StartsWith("Loose")).ToArray();
            if (loose.Length == 0) return;
            var items = new List<string>();
            var points = new List<Vector3>();
            var yaws = new List<float>();
            var poses = new List<Stealth.Items.SpotPose>();
            var tilts = new List<float>();
            foreach (var f in loose)
            {
                string id = new string(f.name.Substring(5).TakeWhile(char.IsLetter).ToArray()).ToLowerInvariant();
                var pts = f.sharedMesh.vertices.Select(v => root.transform.InverseTransformPoint(f.transform.TransformPoint(v))).ToArray();
                var b = new Bounds(pts[0], Vector3.zero);
                foreach (var q in pts) b.Encapsulate(q);
                items.Add(id);
                points.Add(new Vector3(b.center.x, b.min.y, b.center.z));
                // a slab standing on edge (a magazine leaning on its rack's board): the real thing leans there too, its face
                // the way the slab's biggest face looks, tipped back as far
                var face = MainFace(pts, f.sharedMesh.triangles);
                if (Mathf.Abs(face.y) < 0.6f)
                {
                    if (face.z < 0f) face = -face;
                    float tilt = Mathf.Asin(Mathf.Abs(face.y)) * Mathf.Rad2Deg, yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
                    poses.Add(Stealth.Items.SpotPose.Leaning);
                    tilts.Add(tilt);
                    yaws.Add(yaw);
                    // the real thing is thicker than the slab: its back where the slab's was (against the board), not past it
                    int shape = System.Array.FindIndex(Stealth.Items.ItemCatalog.Shapes, x => x.Id == id);
                    if (shape >= 0)
                    {
                        var real = Stealth.Items.PropDressing.Turned(Quaternion.Euler(0f, yaw, 0f) * Stealth.Items.PropDressing.Stance(Stealth.Items.SpotPose.Leaning, tilt), Stealth.Items.ItemCatalog.ModelSize(shape));
                        var across = new Vector3(face.x, 0f, face.z).normalized;
                        float extra = (Mathf.Abs(Vector3.Dot(real.size, Abs3(across))) - Mathf.Abs(Vector3.Dot(b.size, Abs3(across)))) / 2f;
                        if (extra > 0f) points[^1] += across * extra;
                    }
                }
                else
                {
                    poses.Add(Stealth.Items.SpotPose.Flat);
                    tilts.Add(0f);
                    yaws.Add(b.size.x >= b.size.z ? 0f : 90f); // (an item's model lies along its X)
                }
                Object.DestroyImmediate(f.gameObject);
            }
            var spots = root.AddComponent<Stealth.Items.PropSpots>();
            spots.Items = items.ToArray();
            spots.Points = points.ToArray();
            spots.Yaws = yaws.ToArray();
            spots.Poses = poses.ToArray();
            spots.Tilts = tilts.ToArray();
        }

        internal static Vector3 Abs3(Vector3 v) => new(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>The way the biggest flat face of a mesh looks (its faces summed by direction, the largest area wins): up for a thing lying flat.</summary>
        internal static Vector3 MainFace(Vector3[] points, int[] tris)
        {
            var area = new Dictionary<Vector3Int, Vector3>();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                var n = Vector3.Cross(points[tris[i + 1]] - points[tris[i]], points[tris[i + 2]] - points[tris[i]]);
                if (n.sqrMagnitude < 1e-12f) continue;
                // (a face and its opposite count together: a slab's two big faces are one direction)
                var key = Vector3Int.RoundToInt(n.normalized * 4f);
                if (key.y < 0 || (key.y == 0 && (key.z < 0 || (key.z == 0 && key.x < 0)))) { key = -key; n = -n; }
                area[key] = area.TryGetValue(key, out var sum) ? sum + n : n;
            }
            var best = Vector3.up;
            float most = 0f;
            foreach (var v in area.Values)
                if (v.magnitude > most) { most = v.magnitude; best = v.normalized; }
            return best;
        }

        /// <summary>Where along each board of a bookcase its book's spot is (a share of the board): not the middle of every board, or the gaps in the grey rows would line up.</summary>
        internal static readonly float[] BookSpotAlong = { 0.5f, 0.32f, 0.68f, 0.42f, 0.58f, 0.26f, 0.74f };

        /// <summary>
        /// A spot for a book on every board of a bookcase (<see cref="Shelves"/>, <see cref="Stealth.Items.PropSpots"/>): the
        /// real book stands there upright among the grey ones, spine out a couple of centimetres in from the board's front
        /// edge, where the board is high and deep enough; else it lies flat in the board's middle.
        /// </summary>
        internal static GameObject BookSpots(GameObject go)
        {
            var book = Stealth.Items.ItemCatalog.ModelSize(Stealth.Items.ItemCatalog.Book);
            var boards = VariantsBuilder.Shelves(go);
            for (int s = 0; s < boards.Count; s++)
            {
                var (y, clear, x0, x1, z0, z1) = boards[s];
                bool upright = clear >= book.x + 0.02f && z1 - z0 >= book.z + 0.03f;
                float x = Mathf.Clamp(Mathf.Lerp(x0, x1, BookSpotAlong[s % BookSpotAlong.Length]), x0 + 0.06f, x1 - 0.06f);
                if (upright) AddSpot(go, "book", new Vector3(x, y, z1 - 0.02f - book.z / 2f), 0f, Stealth.Items.SpotPose.Upright);
                else AddSpot(go, "book", new Vector3((x0 + x1) / 2f, y, (z0 + z1) / 2f), 0f);
            }
            return go;
        }

        /// <summary>One more spot of a prop's own thing.</summary>
        internal static void AddSpot(GameObject go, string item, Vector3 point, float yaw, Stealth.Items.SpotPose pose = Stealth.Items.SpotPose.Flat, float tilt = 0f)
        {
            var spots = go.GetComponent<Stealth.Items.PropSpots>() ?? go.AddComponent<Stealth.Items.PropSpots>();
            // (the poses of the spots before: as long as the list of items; a prefab of older spots has none)
            spots.Poses = Enumerable.Range(0, spots.Items.Length).Select(k => spots.PoseOf(k)).Append(pose).ToArray();
            spots.Tilts = Enumerable.Range(0, spots.Items.Length).Select(k => spots.TiltOf(k)).Append(tilt).ToArray();
            spots.Items = spots.Items.Append(item).ToArray();
            spots.Points = spots.Points.Append(point).ToArray();
            spots.Yaws = spots.Yaws.Append(yaw).ToArray();
        }

        /// <summary>Takes the parts whose names begin with <paramref name="prefix"/> off a prop (and their colliders with them).</summary>
        internal static GameObject Strip(GameObject go, string prefix)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(prefix)).ToArray())
                if (t != null) Object.DestroyImmediate(t.gameObject);
            return go;
        }
    }
}
