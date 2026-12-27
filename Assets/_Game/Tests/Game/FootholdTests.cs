using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Where a person can stand on a piece of furniture, measured on the prefabs' colliders: the largest flat rectangle of its
    /// top within a jump's height. The rules read it from a table (<see cref="Footholds"/>): the report writes it, the test
    /// holds it to the prefabs.
    /// </summary>
    public class FootholdTests
    {
        const float Cell = 0.05f, Same = 0.05f;

        internal static bool Measure(GameObject prefab, out Rect top, out float height)
        {
            top = default;
            height = 0f;
            var at = new Vector3(500f, 100f, 500f);
            var go = Object.Instantiate(prefab, at, Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                var colliders = go.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToArray();
                if (colliders.Length == 0) return false;
                var b = colliders[0].bounds;
                foreach (var c in colliders) b.Encapsulate(c.bounds);
                int nx = Mathf.Clamp(Mathf.CeilToInt(b.size.x / Cell), 1, 200), nz = Mathf.Clamp(Mathf.CeilToInt(b.size.z / Cell), 1, 200);
                var y = new float[nx, nz];
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        var from = new Vector3(b.min.x + (i + 0.5f) * Cell, at.y + 3f, b.min.z + (j + 0.5f) * Cell);
                        float best = -1f, up = 0f;
                        foreach (var c in colliders)
                            if (c.Raycast(new Ray(from, Vector3.down), out var hit, 3.2f) && hit.point.y - at.y > best) { best = hit.point.y - at.y; up = hit.normal.y; }
                        y[i, j] = up > 0.8f && best >= Footholds.Lowest && best <= Footholds.Highest ? best : -1f;
                    }
                float most = 0f;
                for (int i = 0; i < nx; i++)
                    for (int j = 0; j < nz; j++)
                    {
                        if (y[i, j] < 0f) continue;
                        // the largest rectangle that begins in this cell, at its height
                        int depth = nz;
                        for (int w = 0; i + w < nx; w++)
                        {
                            int d = 0;
                            while (d < depth && j + d < nz && y[i + w, j + d] >= 0f && Mathf.Abs(y[i + w, j + d] - y[i, j]) < Same) d++;
                            depth = d;
                            if (depth == 0) break;
                            float a = (w + 1) * Cell, c = depth * Cell;
                            if (Mathf.Min(a, c) < Footholds.Narrowest || a * c <= most) continue;
                            most = a * c;
                            top = new Rect(b.min.x + i * Cell - at.x, b.min.z + j * Cell - at.z, a, c);
                            height = y[i, j];
                        }
                    }
                return most > 0f;
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test, Category("Assets")]
        public void TheTableIsWhatThePrefabsAre()
        {
            var art = TestAssets.LevelArt;
            var wrong = new List<string>();
            foreach (var (kind, top) in Footholds.Tops)
            {
                var prefab = art.Prop(kind);
                if (prefab == null || !Measure(prefab, out var r, out float h)) { wrong.Add($"{kind}: nothing to stand on"); continue; }
                if (Mathf.Abs(h - top.Height) > 0.06f || (r.center - top.Area.center).magnitude > 0.15f) wrong.Add($"{kind}: {r} at {h:0.00}, the table says {top.Area} at {top.Height:0.00}");
            }
            Assert.IsEmpty(wrong, "measure again (WriteTheTable): " + string.Join("; ", wrong));
        }

        [Test, Explicit("writes a report: Logs/footholds.txt"), Category("Report")]
        public void WriteTheTable()
        {
            var art = TestAssets.LevelArt;
            var text = new StringBuilder();
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null || !Measure(prefab, out var r, out float h)) continue;
                text.AppendLine(string.Format(CultureInfo.InvariantCulture, "            [PropKind.{0}] = new({1:0.00}f, {2:0.00}f, {3:0.00}f, {4:0.00}f, {5:0.00}f),", kind, r.x, r.y, r.width, r.height, h));
            }
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "Logs", "footholds.txt"), text.ToString());
        }
    }
}
