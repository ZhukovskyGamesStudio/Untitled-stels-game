using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Stealth.Level;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Stealth.Tests
{
    /// <summary>The drive's navmesh sources, gathered a part of the house at a time (<see cref="NavBake"/>), are those one gathering of it takes.</summary>
    public class NavBakeTests
    {
        [TearDown]
        public void Clear() => ActiveLevel.Clear();

        [TestCase(12, 2)] // an apartment block: the stacked stairwell, the flats' furniture, the city round it
        public void GatheringAPartAtATimeTakesWhatOneGatheringTakes(int seed, int level)
        {
            var surface = ActiveLevel.Load(TestHouses.Get(seed, level), TestAssets.LevelArt).GetComponent<NavMeshSurface>();
            var parts = new List<NavMeshBuildSource>();
            foreach (var _ in NavBake.Gather(surface, parts)) { }
            var whole = new List<NavMeshBuildSource>();
            var markups = surface.GetComponentsInChildren<NavMeshModifier>()
                .Where(m => m.isActiveAndEnabled && (surface.layerMask & (1 << m.gameObject.layer)) != 0 && m.AffectsAgentType(surface.agentTypeID))
                .Select(m => new NavMeshBuildMarkup
                {
                    root = m.transform, overrideArea = m.overrideArea, area = m.area, ignoreFromBuild = m.ignoreFromBuild,
                    applyToChildren = m.applyToChildren, overrideGenerateLinks = m.overrideGenerateLinks, generateLinks = m.generateLinks,
                }).ToList();
            for (int i = 0; i < surface.transform.childCount; i++)
            {
                var part = new List<NavMeshBuildSource>();
                NavMeshBuilder.CollectSources(surface.transform.GetChild(i), surface.layerMask, surface.useGeometry, surface.defaultArea, false, markups, false, part);
                whole.AddRange(part);
            }
            var volumes = parts.Count(s => s.shape == NavMeshBuildSourceShape.ModifierBox && s.component == null);
            Assert.AreEqual(whole.Count, parts.Count - volumes, "the same number of sources");
            Assert.That(parts.Where(s => s.component != null).Select(Key), Is.EquivalentTo(whole.Select(Key)), "the same sources, the same areas");
        }

        static (Component, int, NavMeshBuildSourceShape, Matrix4x4) Key(NavMeshBuildSource s) => (s.component, s.area, s.shape, s.transform);
    }
}
