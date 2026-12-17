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
            // (SurfaceLighting.hlsl, StealthFaces: a surface more than a metre past the light has no corner of them in front)
            var light = (prefab.transform.worldToLocalMatrix * lamp.Lamp.transform.localToWorldMatrix).MultiplyPoint3x4(Vector3.zero);
            var corner = new Vector3(PanelLights.HalfWidth, -PanelLights.FaceDrop, PanelLights.PanelOffset + PanelLights.HalfDepth);
            Assert.Less((corner - light).magnitude, 1f, "the diffusers lie within a metre of the lamp's light");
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
            [Test]
        public void AGridsFixtureIsARectangleFacingDownInItsOwnRoom()
        {
            var data = new Vector4[PanelLights.MaxRects * PanelLights.Stride];
            PanelLights.PackRect(data, 3, new Vector3(4f, 2.9f, 7f), 0.58f, 0.28f, 7.5f, 2.6f, new Color(1f, 0.9f, 0.8f), new Rect(1f, 5f, 6f, 4f));
            int at = 3 * PanelLights.Stride;
            Vector3 hx = data[at + 1], hy = data[at + 2];
            Assert.Less(Vector3.Dot(Vector3.Cross(hx, hy), Vector3.up), 0f, "wound to face down: the shader's integral is over the side the light leaves by");
            Assert.AreEqual(7.5f, data[at].w, 1e-5f, "its reach");
            Assert.AreEqual(2.6f, data[at + 1].w, 1e-5f, "the height of its light (the shader finds a light of its own by it)");
            // the room's rectangle, a hand over the walls' axes
            Assert.That(data[at + 4].x, Is.InRange(0.85f, 0.95f));
            Assert.That(data[at + 4].w, Is.InRange(9.05f, 9.15f));
            // every fixture prefab of the grid has a diffuser to take the rectangle from
            foreach (var name in new[] { "Troffer", "TrofferLouvre", "TrofferDisc", "TrofferBatten" })
            {
                var lamp = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Level/{name}.prefab").GetComponent<RoomLight>();
                Assert.That(lamp.Panels != null && lamp.Panels.Length > 0 && lamp.Panels[0] != null, $"{name}: a diffuser");
                Assert.AreEqual(0, lamp.Cores == null ? 0 : lamp.Cores.Length, $"{name}: no round glow on a flat diffuser");
            }
        }

        [Test]
        public void TheCarriedFixturesOfARoomStandTogetherAndKeepTheirOrder()
        {
            const int s = PanelLights.Stride;
            var data = new Vector4[PanelLights.MaxRects * s];
            var rooms = new[] { 9, 1, 2, 1, 3, 2, 1 }; // (the first is a light of its own: never moved)
            for (int k = 0; k < rooms.Length; k++)
                for (int j = 0; j < s; j++) data[k * s + j] = new Vector4(k, j, 0f, j == 3 ? 0f : 5f);
            for (int k = 0; k < rooms.Length; k++) data[k * s + 4] = new Vector4(rooms[k], 0f, rooms[k] + 1f, 1f);
            PanelLights.Group(data, 1, rooms.Length);
            var order = new[] { 0, 1, 3, 6, 2, 5, 4 };
            var runs = new[] { 0f, 3f, 0f, 0f, 2f, 0f, 1f };
            for (int k = 0; k < order.Length; k++)
            {
                for (int j = 0; j < 4; j++) Assert.AreEqual(order[k], data[k * s + j].x, $"place {k}, row {j}");
                Assert.AreEqual(rooms[order[k]], data[k * s + 4].x, $"place {k}: its room");
                Assert.AreEqual(runs[k], data[k * s + 3].w, $"place {k}: how many of its room from here on");
            }
            var full = new Vector4[PanelLights.MaxRects * s]; // (the whole array in use: nothing is written past its end)
            for (int k = 0; k < PanelLights.MaxRects; k++) full[k * s + 4] = new Vector4(k % 2, 0f, 0f, 0f);
            PanelLights.Group(full, 0, PanelLights.MaxRects);
            Assert.AreEqual(PanelLights.MaxRects / 2, full[3].w);
            Assert.AreEqual(1f, full[(PanelLights.MaxRects - 1) * s + 4].x);
        }
    }
}
