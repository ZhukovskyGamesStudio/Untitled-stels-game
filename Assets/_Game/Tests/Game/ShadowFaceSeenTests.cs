using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>
    /// A shadow-cache face is skipped only when the camera cannot see anything it covers (<see cref="ShadowCache.FaceSeen"/>):
    /// a face pointing behind the camera, or past a wall of its view, is not seen; one the camera looks into is.
    /// </summary>
    public class ShadowFaceSeenTests
    {
        static Matrix4x4 View(Vector3 at, Vector3 forward) =>
            Matrix4x4.TRS(at, Quaternion.LookRotation(forward), new Vector3(1f, 1f, -1f)).inverse;

        static Plane[] Camera(Vector3 at, Vector3 forward)
        {
            var planes = new Plane[6];
            GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(60f, 16f / 9f, 0.1f, 100f) * View(at, forward), planes);
            return planes;
        }

        [Test]
        public void AFaceIsSkippedOnlyWhenItsPyramidIsOutsideTheCameraView()
        {
            var light = new Vector3(0f, 3f, 0f);
            const float range = 6f;
            var proj = Matrix4x4.Perspective(90f, 1f, 0.05f, range);
            // the camera stands 10 m south of the lamp and looks north, at it
            var eye = Camera(new Vector3(0f, 1.7f, -10f), Vector3.forward);
            Assert.IsTrue(ShadowCache.FaceSeen(View(light, Vector3.forward), proj, light, range, eye), "the face toward the far side of the lamp");
            Assert.IsTrue(ShadowCache.FaceSeen(View(light, Vector3.down), proj, light, range, eye), "the face down to the floor in view");
            // the camera turned away, south: the lamp and everything its faces cover lie behind it
            var away = Camera(new Vector3(0f, 1.7f, -10f), Vector3.back);
            Assert.IsFalse(ShadowCache.FaceSeen(View(light, Vector3.forward), proj, light, range, away), "behind the camera");
            Assert.IsFalse(ShadowCache.FaceSeen(View(light, Vector3.down), proj, light, range, away), "behind the camera, down");
            // the lamp far off to the right of a camera looking north: past the side of its view
            var aside = Camera(new Vector3(-40f, 1.7f, -10f), Vector3.forward);
            Assert.IsFalse(ShadowCache.FaceSeen(View(light, Vector3.down), proj, light, range, aside), "beside the view");
            // a camera just past the lamp, looking back at it: seen
            var near = Camera(new Vector3(0f, 1.7f, 2f), Vector3.back);
            Assert.IsTrue(ShadowCache.FaceSeen(View(light, Vector3.down), proj, light, range, near), "the camera inside the lamp's reach");
        }
    }
}
