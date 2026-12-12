using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Every piece of furniture stays inside the footprint the furnisher plans it by (<see cref="PropFootprints.FootAt"/>): a
    /// model reaching past it stands in a walkway or in the next piece.
    /// </summary>
    public class FootprintTests
    {
        /// <summary>Pieces that reach past their footprint on purpose.</summary>
        static readonly HashSet<PropKind> Allowed = new()
        {
            PropKind.BayLines,   // floor paint: may run under what stands at the bay's ends
            PropKind.HallHooks,  // coats on the end hooks hang out past the rail, off the wall
        };

        [Test]
        public void EveryModelStaysInsideItsFootprint()
        {
            var art = AssetDatabase.LoadAssetAtPath<LevelArt>("Assets/_Game/Data/LevelArt.asset");
            var over = new List<string>();
            foreach (PropKind kind in System.Enum.GetValues(typeof(PropKind)))
            {
                var prefab = art.Prop(kind);
                if (prefab == null || Allowed.Contains(kind)) continue;
                var go = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                try
                {
                    bool any = false;
                    var b = new Bounds();
                    foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                    if (!any) continue;
                    var foot = PropFootprints.FootAt(kind, Vector3.zero, 0f);
                    float reach = Mathf.Max(Mathf.Max(foot.xMin - b.min.x, b.max.x - foot.xMax), Mathf.Max(foot.yMin - b.min.z, b.max.z - foot.yMax));
                    if (reach > Tolerance)
                        over.Add($"{kind}: {reach * 100f:0} cm past (model x {b.min.x:0.00}..{b.max.x:0.00} z {b.min.z:0.00}..{b.max.z:0.00})");
                }
                finally { Object.DestroyImmediate(go); }
            }
            Assert.IsEmpty(over, string.Join("\n", over));
        }

        /// <summary>How far a model may reach past its footprint (a bevel, a handle's tip).</summary>
        const float Tolerance = 0.03f;
    }
}
