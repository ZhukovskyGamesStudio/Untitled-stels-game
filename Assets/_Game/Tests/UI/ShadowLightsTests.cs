using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Enemies;
using Stealth.Level;
using Stealth.UI;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The house's shadow budget hears of every light that casts shadows from whoever owns it (ShadowLights); nobody searches the scene.</summary>
    public class ShadowLightsTests
    {
        [Test]
        public void EveryLightWithShadowsIsNamedToTheBudgetByItsOwner()
        {
            var unnamed = new List<string>();
            int seen = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Game/Prefabs" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var lights = root.GetComponentsInChildren<Light>(true).Where(l => l.shadows != LightShadows.None && l.type != LightType.Directional).ToArray();
                if (lights.Length == 0) continue;
                var named = new HashSet<Light>();
                foreach (var s in root.GetComponentsInChildren<LightSource>(true)) named.Add(s.Light != null ? s.Light : s.GetComponent<Light>());
                foreach (var g in root.GetComponentsInChildren<GlowLamp>(true)) named.Add(g.Picture);
                foreach (var d in root.GetComponentsInChildren<Detector>(true)) named.Add(d.Beam);
                foreach (var b in root.GetComponentsInChildren<RobotBody>(true)) named.Add(b.StatusLight); // (a robot's body comes in apart: its detector takes the light)
                foreach (var s in root.GetComponentsInChildren<HumanLookStage>(true)) named.UnionWith(s.GetComponentsInChildren<Light>(true));
                seen += lights.Length;
                unnamed.AddRange(lights.Where(l => !named.Contains(l)).Select(l => $"{path}: {l.name}"));
            }
            Assert.Greater(seen, 10, "the lamps were looked at");
            Assert.IsEmpty(unnamed, "its owner calls ShadowLights.Meet as it comes into the world, or the light shines past the budget");
        }

        [Test]
        public void ALightIsMetOnceAndOneWithoutShadowsNotAtAll()
        {
            var a = new GameObject("a").AddComponent<Light>();
            var b = new GameObject("b").AddComponent<Light>();
            try
            {
                a.type = b.type = LightType.Point;
                a.shadows = LightShadows.Soft;
                b.shadows = LightShadows.None;
                int before = ShadowLights.All.Count;
                ShadowLights.Meet(a);
                ShadowLights.Meet(a);
                ShadowLights.Meet(b);
                Assert.AreEqual(before + 1, ShadowLights.All.Count);
                int round = ShadowLights.Round;
                Object.DestroyImmediate(a.gameObject);
                ShadowLights.DropGone();
                Assert.IsFalse(ShadowLights.All.Any(l => l == null), "the gone are dropped as a new house begins");
                Assert.AreEqual(round + 1, ShadowLights.Round);
            }
            finally
            {
                if (a != null) Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}
