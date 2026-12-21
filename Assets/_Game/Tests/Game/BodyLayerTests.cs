using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// Who a collider belongs to is its layer (<see cref="LevelMetrics.PlayerLayer"/>…), and what a player's body goes through
    /// (a desk's screens, a terminal's monitors, the van's chassis) is <see cref="LevelMetrics.PlayersPassLayer"/>.
    /// </summary>
    public class BodyLayerTests
    {
        static GameObject PropPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Props/{name}.prefab");

        static Collider[] Passed(GameObject prefab) =>
            prefab.GetComponentsInChildren<Collider>(true).Where(c => c.gameObject.layer == LevelMetrics.PlayersPassLayer).ToArray();

        [Test]
        public void TheLayersAreNamedAndOnlyThePlayersGoThroughTheirs()
        {
            Assert.AreEqual("Player", LayerMask.LayerToName(LevelMetrics.PlayerLayer));
            Assert.AreEqual("Robot", LayerMask.LayerToName(LevelMetrics.RobotLayer));
            Assert.AreEqual("LooseThing", LayerMask.LayerToName(LevelMetrics.LooseLayer));
            Assert.AreEqual("PlayersPass", LayerMask.LayerToName(LevelMetrics.PlayersPassLayer));
            foreach (int layer in new[] { 0, LevelMetrics.PlayerLayer, LevelMetrics.RobotLayer, LevelMetrics.LooseLayer, LevelMetrics.PlayersPassLayer })
            {
                Assert.AreEqual(layer == LevelMetrics.PlayerLayer, Physics.GetIgnoreLayerCollision(LevelMetrics.PlayersPassLayer, layer), $"what players pass and layer {layer}");
                if (layer != LevelMetrics.PlayersPassLayer) Assert.IsFalse(Physics.GetIgnoreLayerCollision(LevelMetrics.PlayerLayer, layer), $"players and layer {layer}");
            }
        }

        [Test]
        public void EveryBodyIsOnItsLayer()
        {
            var wrong = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" })
                .Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)))
                .SelectMany(p => p.GetComponentsInChildren<Collider>(true).Select(c => (p, c)))
                .Where(x => x.c.gameObject.layer != LayerOf(x.c))
                .Select(x => $"{x.p.name}/{x.c.name}: {LayerMask.LayerToName(x.c.gameObject.layer)}").ToArray();
            Assert.IsEmpty(wrong, "a player's, a robot's, a device's and a lying thing's colliders are on their own layers, nothing else is");

            static int LayerOf(Collider c) =>
                c.GetComponent<AimShape>() != null ? LevelMetrics.AimLayer
                : c.GetComponentInParent<PlayerController>(true) != null ? LevelMetrics.PlayerLayer
                : c.GetComponentInParent<Detector>(true) != null ? LevelMetrics.RobotLayer
                : c.GetComponentInParent<WorldItem>(true) != null ? LevelMetrics.LooseLayer
                : (1 << c.gameObject.layer & LevelMetrics.MovingMask) != 0 ? 0 : c.gameObject.layer;
        }

        [Test]
        public void WhatPlayersPassIsNeverARenderersOwnObject()
        {
            // (a renderer's layer says how it is drawn, merged and held by the shadow cache: it changes while the house is played)
            foreach (var prefab in new[] { PropPrefab("Desk"), PropPrefab("Terminal") })
                foreach (var c in Passed(prefab))
                    Assert.IsNull(c.GetComponent<Renderer>(), $"{prefab.name}/{c.transform.parent.name}");
        }

        [Test]
        public void APlayersBodyGoesThroughADesksScreens([Values("Desk", "SupervisorDesk")] string name)
        {
            var prefab = PropPrefab(name);
            var passed = Passed(prefab);
            Assert.IsNotEmpty(passed);
            Assert.IsTrue(passed.All(c => c.transform.parent.name.StartsWith("Eye") || c.transform.parent.name.StartsWith("AccentMonitor")), "only the screens (and a designed desk's monitor case and stand)");
            Assert.IsTrue(prefab.GetComponentsInChildren<Collider>(true).Any(c => c.gameObject.layer == 0), "the desk itself is solid");
        }

        [Test]
        public void APlayersProbesSkipADesksScreen()
        {
            // the body's own probes (headroom to stand up, the ground under it) do not meet what the body goes through
            var desk = Object.Instantiate(PropPrefab("Desk"), new Vector3(300f, 50f, 300f), Quaternion.identity);
            try
            {
                Physics.SyncTransforms();
                var screen = Passed(desk)[0];
                var over = new Vector3(screen.bounds.center.x, screen.bounds.max.y + 0.5f, screen.bounds.center.z);
                Assert.IsTrue(Physics.Raycast(over, Vector3.down, out var plain, 3f, LevelMetrics.SolidMask) && plain.collider == screen, "the screen is solid to everything else");
                Assert.IsTrue(Physics.Raycast(over, Vector3.down, out var hit, 3f, LevelMetrics.BodyMask), "the desk under the screen");
                Assert.AreEqual(0, hit.collider.gameObject.layer, $"met {hit.collider.name}");
                Assert.Greater(hit.distance, plain.distance + 0.2f);
            }
            finally { Object.DestroyImmediate(desk); }
        }

        [Test]
        public void APlayersBodyGoesThroughATerminalsMonitors()
        {
            var prefab = PropPrefab("Terminal");
            // the cases, the stands and the screens of the console's monitors: everything over the desk's top but the low panel
            // (the monitors are split into their own pieces now — a case, a stand and a screen each, up to six monitors)
            Assert.GreaterOrEqual(Passed(prefab).Length, 3, "the monitors' cases, their stands and their screens");
            var console = prefab.transform.Find("Console");
            foreach (var c in console.GetComponentsInChildren<MeshCollider>(true))
                if (c.gameObject.layer == 0) Assert.Less(c.sharedMesh.bounds.max.y, 0.95f, $"{c.name} stands solid over the desk: in the way into the duct");
            Assert.IsTrue(console.GetComponentsInChildren<Collider>(true).Any(c => c.gameObject.layer == 0), "the desk itself is solid");
        }

        [Test]
        public void ABodyIsNoWallToTheLidarTheLightOrTheSound()
        {
            var made = new System.Collections.Generic.List<GameObject>();
            GameObject Box(float z, int layer)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.transform.position = new Vector3(400f, 50f, z);
                c.transform.localScale = new Vector3(1f, 1f, 0.2f);
                c.layer = layer;
                made.Add(c);
                return c;
            }
            try
            {
                var from = new Vector3(400f, 50f, 0f);
                for (int i = 0; i < 20; i++) Box(1f + i * 0.05f, LevelMetrics.PlayerLayer);
                var robot = Box(3f, LevelMetrics.RobotLayer);
                Box(5f, 0);
                Physics.SyncTransforms();
                Assert.AreEqual(2.9f, Perception.BeamLength(from, Vector3.forward, 10f, null), 0.01f, "past the players, stopped by another robot");
                Assert.AreEqual(4.9f, Perception.BeamLength(from, Vector3.forward, 10f, robot.transform), 0.01f, "past itself, stopped by the wall");
                Assert.AreEqual(1f, Perception.SoundTransmission(from, from + Vector3.forward * 4f, new HearingSettings()), 1e-4f, "bodies do not muffle");
                Assert.IsTrue(Physics.Raycast(from, Vector3.forward, out var hit, 10f, Perception.FieldMask) && Mathf.Abs(hit.distance - 4.9f) < 0.01f, "a field lies on the wall behind them");
            }
            finally { foreach (var go in made) Object.DestroyImmediate(go); }
        }
    }
}
