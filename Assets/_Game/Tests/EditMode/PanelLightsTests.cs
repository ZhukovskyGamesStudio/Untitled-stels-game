using NUnit.Framework;
using Stealth.Level;
using UnityEditor;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// The ceiling lamp's panels as the picture's rectangles (<see cref="PanelLights"/>): the numbers the shader is given
    /// are the diffusers the lamp's prefab really has, and the rectangles face where the light goes however the fixture
    /// is turned.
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
            Assert.AreEqual(2, lamp.Panels.Length, "a ceiling lamp has two diffusers (PanelLights packs two)");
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

        [TestCase(0f, 0f, 0f, 1f)]
        [TestCase(0f, 37f, 0f, 1f)]
        [TestCase(0f, 90f, 0f, -1f)]   // mirrored across x
        [TestCase(12f, 200f, -8f, 1f)]
        [TestCase(180f, 0f, 0f, 1f)]   // upside down: its light goes up
        public void TheRectanglesFaceWhereTheLightGoes(float pitch, float yaw, float roll, float mirror)
        {
            var fixture = Matrix4x4.TRS(new Vector3(3f, 2.75f, -4f), Quaternion.Euler(pitch, yaw, roll), new Vector3(mirror, 1f, 1f));
            var light = fixture.MultiplyPoint3x4(new Vector3(0f, -0.1f, 0f));
            var data = new Vector4[PanelLights.Max * PanelLights.Stride];
            PanelLights.Pack(data, 2, fixture, light);
            int at = 2 * PanelLights.Stride;
            Vector3 a = data[at + 1], b = data[at + 2], hx = data[at + 3], hy = data[at + 4];
            var facing = new Vector3(data[at + 1].w, data[at + 2].w, data[at + 3].w);
            Assert.Less(((Vector3)data[at] - light).magnitude, 1e-5f, "the light's position");
            Assert.AreEqual(1f, facing.magnitude, 1e-4f);
            Assert.Less(Vector3.Dot(facing, fixture.MultiplyVector(Vector3.up).normalized), -0.999f, "faces away from the fixture's top");
            Assert.Greater(Vector3.Dot(Vector3.Cross(hx, hy), facing), 0f, "the winding faces where the light goes");
            Assert.AreEqual(PanelLights.HalfWidth, hx.magnitude, 1e-4f);
            Assert.AreEqual(PanelLights.HalfDepth, hy.magnitude, 1e-4f);
            Assert.AreEqual(2f * PanelLights.PanelOffset, (a - b).magnitude, 1e-4f, "the two panels' middles");
            Assert.AreEqual(PanelLights.FaceDrop, Vector3.Dot((a + b) * 0.5f - fixture.MultiplyPoint3x4(Vector3.zero), facing), 1e-4f, "under the fixture's origin");
        }
    }
}
