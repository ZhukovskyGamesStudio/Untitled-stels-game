using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>What a player's body goes through (a desk's screens, a terminal's monitors) while everything else still meets it.</summary>
    public class PassableForPlayersTests
    {
        static GameObject PropPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");

        [Test]
        public void APlayersBodyGoesThroughADesksScreens([Values("Desk", "SupervisorDesk")] string name)
        {
            var prefab = PropPrefab(name);
            var passable = prefab.GetComponent<PassableForPlayers>();
            Assert.IsNotNull(passable, "no PassableForPlayers");
            Assert.IsNotEmpty(passable.Parts);
            Assert.IsTrue(passable.Parts.All(c => c != null && (c.name.StartsWith("Eye") || c.name.StartsWith("AccentMonitor"))), "only the screens (and a designed desk's monitor case and stand)");
            Assert.IsTrue(prefab.GetComponentsInChildren<Collider>(true).Any(c => !passable.Has(c)), "the desk itself is solid");
            // (that a body really passes is physics at play: Physics.IgnoreCollision keeps no state in an edit mode test)
        }

        [Test]
        public void APlayersProbesSkipADesksScreen()
        {
            // the body's own probes (headroom to stand up, the ground under it) do not meet what the body goes through
            var desk = Object.Instantiate(PropPrefab("Desk"), new Vector3(300f, 50f, 300f), Quaternion.identity);
            try
            {
                var passable = desk.GetComponent<PassableForPlayers>();
                passable.Track(true);
                Physics.SyncTransforms();
                var screen = passable.Parts[0];
                var over = new Vector3(screen.bounds.center.x, screen.bounds.max.y + 0.5f, screen.bounds.center.z);
                Assert.IsTrue(Physics.Raycast(over, Vector3.down, out var plain, 3f) && plain.collider == screen, "the screen is solid to everything else");
                Assert.IsTrue(PassableForPlayers.IsPart(screen));
                Assert.IsTrue(PassableForPlayers.Raycast(over, Vector3.down, out var hit, 3f, ~0), "the desk under the screen");
                Assert.IsFalse(passable.Has(hit.collider), $"met {hit.collider.name}");
                Assert.Greater(hit.distance, plain.distance + 0.2f);
                passable.Track(false);
                Assert.IsFalse(PassableForPlayers.IsPart(screen));
            }
            finally { Object.DestroyImmediate(desk); }
        }

        [Test]
        public void APlayersBodyGoesThroughATerminalsMonitors()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Props/Terminal.prefab");
            var passable = prefab.GetComponent<PassableForPlayers>();
            Assert.IsNotNull(passable, "no PassableForPlayers");
            // the cases, the stands and the screens of the console's monitors: everything over the desk's top but the low panel
            // (the monitors are split into their own pieces now — a case, a stand and a screen each, up to six monitors)
            Assert.GreaterOrEqual(passable.Parts.Length, 3, "the monitors' cases, their stands and their screens");
            Assert.IsTrue(passable.Parts.All(c => c != null));
            var console = prefab.transform.Find("Console");
            foreach (var c in console.GetComponentsInChildren<MeshCollider>(true))
                if (!passable.Has(c)) Assert.Less(c.sharedMesh.bounds.max.y, 0.95f, $"{c.name} stands solid over the desk: in the way into the duct");
            Assert.IsTrue(console.GetComponentsInChildren<Collider>(true).Any(c => !passable.Has(c)), "the desk itself is solid");
        }
    }
}
