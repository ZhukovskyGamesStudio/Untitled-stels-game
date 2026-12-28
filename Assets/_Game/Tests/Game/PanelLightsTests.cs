using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The ceiling lamp's panels as the picture's rectangles (<see cref="PanelLights"/>): the numbers the shader is given
    /// are the diffusers the lamp's prefab really has, and every fixture of the grid has one.
    /// </summary>
    public class PanelLightsTests
    {
        const float Near = 0.02f;

        [Test]
        public void TheRectanglesAreThePrefabsDiffusers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Level/RoomLight.prefab");
            var lamp = prefab.GetComponent<RoomLight>();
            Assert.NotNull(lamp.Panels, "RoomLight.Panels");
            Assert.AreEqual(2, lamp.Panels.Length, "a ceiling lamp has two diffusers");
            float zSum = 0f;
            foreach (var panel in lamp.Panels)
            {
                // the diffuser's box in the fixture's own space
                var mesh = panel.GetComponent<MeshFilter>().sharedMesh.bounds;
                var toFixture = prefab.transform.worldToLocalMatrix * panel.transform.localToWorldMatrix;
                var box = new Bounds(toFixture.MultiplyPoint3x4(mesh.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    box.Encapsulate(toFixture.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3((i & 1) * 2 - 1, ((i >> 1) & 1) * 2 - 1, ((i >> 2) & 1) * 2 - 1))));
                Assert.AreEqual(0f, box.center.x, Near, $"{panel.name}: across the fixture's middle");
                Assert.AreEqual(PanelLights.PanelOffset, Mathf.Abs(box.center.z), Near, $"{panel.name}: PanelOffset");
                Assert.AreEqual(PanelLights.HalfWidth, box.extents.x, Near, $"{panel.name}: HalfWidth");
                Assert.AreEqual(PanelLights.HalfDepth, box.extents.z, Near, $"{panel.name}: HalfDepth");
                Assert.That(-PanelLights.FaceDrop, Is.InRange(box.min.y - Near, box.max.y + Near), $"{panel.name}: FaceDrop lies on the diffuser");
                zSum += box.center.z;
            }
            Assert.AreEqual(0f, zSum, Near, "one diffuser on each side of the fixture's middle");
        }

        [Test]
        public void EveryFixtureOfTheGridHasAFlatDiffuser()
        {
            foreach (var name in new[] { "Troffer", "TrofferLouvre", "TrofferDisc", "TrofferBatten" })
            {
                var lamp = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Level/{name}.prefab").GetComponent<RoomLight>();
                Assert.That(lamp.Panels != null && lamp.Panels.Length > 0 && lamp.Panels[0] != null, $"{name}: a diffuser");
                Assert.AreEqual(0, lamp.Cores == null ? 0 : lamp.Cores.Length, $"{name}: no round glow on a flat diffuser");
            }
        }
    }
}
