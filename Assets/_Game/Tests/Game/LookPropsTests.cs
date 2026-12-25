using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The containers' other models as built (<see cref="LevelArt.LookProps"/>): all of the table's, nothing to open or take on them, in their kind's own place.</summary>
    [Category("Assets")] // (goes through the built prefabs: runs when an asset changed)
    public class LookPropsTests
    {
        static LevelArt Art => TestAssets.LevelArt;

        static IEnumerable<(PropKind kind, byte look, GameObject prefab)> All()
        {
            foreach (var kind in PropLooks.Kinds())
                foreach (byte look in PropLooks.Of(kind))
                    yield return (kind, look, Art.Prop(kind, look));
        }

        static Bounds BoundsOf(GameObject prefab, System.Func<MeshRenderer, bool> which = null)
        {
            var parts = prefab.GetComponentsInChildren<MeshRenderer>(true).Where(r => which == null || which(r)).ToArray();
            var b = parts[0].bounds;
            foreach (var r in parts) b.Encapsulate(r.bounds);
            return b;
        }

        [Test]
        public void EveryModelOfTheTableIsBuiltAndIsNotTheKindsOwn()
        {
            foreach (var (kind, look, prefab) in All())
            {
                string name = kind + PropLooks.Suffix(look);
                Assert.IsNotNull(prefab, name);
                Assert.AreEqual(name, prefab.name, "the kind's own stands in for a model that is not there");
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    Assert.IsTrue(r.sharedMaterial != null && r.GetComponent<MeshFilter>().sharedMesh != null, $"{name}: {r.name}");
            }
        }

        [Test]
        public void NothingOnThemOpensOrLooksLikeAThingToTake()
        {
            string[] goods = { "Loose", "AccentGoods", "AccentLinen", "AccentGloves" };
            foreach (var (kind, look, prefab) in All())
            {
                string name = prefab.name;
                Assert.IsNull(prefab.GetComponentInChildren<Stealth.Items.Storage>(true), name);
                Assert.IsNull(prefab.GetComponentInChildren<Interactable>(true), name);
                Assert.IsNull(prefab.GetComponentInChildren<Stealth.Items.PropSpots>(true), name);
                if (PropLooks.IsBroken(look))
                    Assert.IsEmpty(prefab.GetComponentsInChildren<Transform>(true).Where(t => goods.Any(g => t.name.StartsWith(g))).Select(t => t.name), $"{name}: whoever broke it took them");
                else // (whole and shut: a front with nothing behind it would be tried)
                    Assert.IsEmpty(prefab.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("BodyDoor") || t.name.StartsWith("BodyDrawer")).Select(t => t.name), $"{name}: a door that does not open");
            }
        }

        [Test]
        public void ABrokenPieceIsDark()
        {
            foreach (var (_, look, prefab) in All())
            {
                if (!PropLooks.IsBroken(look)) continue;
                Assert.IsEmpty(prefab.GetComponentsInChildren<Light>(true), prefab.name);
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    Assert.IsFalse(r.sharedMaterial.IsKeywordEnabled("_EMISSION") && r.sharedMaterial.GetColor("_EmissionColor").maxColorComponent > 0.05f, $"{prefab.name}: {r.name} glows ({r.sharedMaterial.name})");
            }
        }

        [Test]
        public void TheyStandInTheirKindsPlace()
        {
            // the furnisher knows only the kind: its width, its depth (what leans on the front may reach out a hand's width), its height
            var wrong = new List<string>();
            foreach (var (kind, look, prefab) in All())
            {
                Bounds own = BoundsOf(Art.Prop(kind)), now = BoundsOf(prefab);
                if (now.min.x < own.min.x - 0.05f || now.max.x > own.max.x + 0.05f) wrong.Add($"{prefab.name}: {now.min.x:0.00}..{now.max.x:0.00} across, its kind {own.min.x:0.00}..{own.max.x:0.00}");
                if (now.min.z < own.min.z - 0.03f || now.max.z > own.max.z + 0.14f) wrong.Add($"{prefab.name}: {now.min.z:0.00}..{now.max.z:0.00} deep, its kind {own.min.z:0.00}..{own.max.z:0.00}");
                if (now.min.y < -0.02f && own.min.y > -0.02f || now.max.y > own.max.y + 0.12f) wrong.Add($"{prefab.name}: {now.min.y:0.00}..{now.max.y:0.00} high, its kind {own.min.y:0.00}..{own.max.y:0.00}");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void AThingLiesOnThemWhereItLiesOnTheirKind()
        {
            // where the houses put things on each kind, in its own frame
            var spots = new Dictionary<PropKind, HashSet<Vector3>>();
            foreach (var l in TestHouses.Corpus(24))
                foreach (var p in l.Props)
                {
                    if (PropLooks.BrokenOf(p.Kind) + PropLooks.PlainOf(p.Kind) == 0) continue;
                    foreach (var s in l.ItemSpots)
                    {
                        if (!ContainerLooks.LiesOn(p, s, out var at)) continue;
                        if (!spots.TryGetValue(p.Kind, out var of)) spots[p.Kind] = of = new HashSet<Vector3>();
                        of.Add(new Vector3(Mathf.Round(at.x * 20f) / 20f, Mathf.Round(at.y * 50f) / 50f, Mathf.Round(at.z * 20f) / 20f));
                    }
                }
            Assert.Greater(spots.Count, 8, "kinds with things on them");
            var wrong = new List<string>();
            foreach (var (kind, of) in spots)
            {
                var own = Heights(Art.Prop(kind), of);
                foreach (byte look in PropLooks.Of(kind))
                {
                    if (!PropLooks.HasRoom(kind, look)) continue;
                    var now = Heights(Art.Prop(kind, look), of);
                    foreach (var s in of)
                        // (a thing falls a hand's width onto a tray; it does not start inside a shelf or miss the piece)
                        if (Mathf.Abs(own[s]) < 0.06f && (now[s] > 0.06f || now[s] < -0.14f)) wrong.Add($"{kind}{PropLooks.Suffix(look)} at {s}: the surface {now[s]:0.00} m from where it lies");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>How far above each spot the piece's surface is (below: less than 0), looked for from a hand above it down to the floor.</summary>
        static Dictionary<Vector3, float> Heights(GameObject prefab, IEnumerable<Vector3> spots)
        {
            var go = Object.Instantiate(prefab, new Vector3(0f, 500f, 0f), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                var found = new Dictionary<Vector3, float>();
                foreach (var s in spots)
                {
                    float top = -s.y;
                    var ray = new Ray(go.transform.TransformPoint(s + Vector3.up * 0.2f), Vector3.down);
                    foreach (var c in go.GetComponentsInChildren<Collider>())
                        if (!c.isTrigger && c.Raycast(ray, out var hit, s.y + 0.2f)) top = Mathf.Max(top, 0.2f - hit.distance);
                    found[s] = top;
                }
                return found;
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void ScreensOnThemLetAPlayerThroughAsOnTheirKind()
        {
            foreach (byte look in PropLooks.Of(PropKind.Desk))
                foreach (var c in Art.Prop(PropKind.Desk, look).GetComponentsInChildren<MeshCollider>(true))
                    Assert.IsFalse(c.name.StartsWith("Eye") || c.name.StartsWith("AccentMonitor"), $"{PropLooks.Suffix(look)}: {c.name} stops a player on the way into a duct");
        }
    }
}
