using System.Collections.Generic;
using NUnit.Framework;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Tests
{
    /// <summary>The live mirror's geometry (<see cref="MirrorMath"/>): its face, the reflection's camera, which mirror is picked.</summary>
    public class MirrorMathTests
    {
        // a mirror on the wall x = 0, looking along +x into the room, its centre 1.5 m up
        static readonly Vector3 Glass = new(0f, 1.5f, 0f);
        static readonly Vector3 Out = Vector3.right;

        [Test]
        public void TheFaceIsTheThinSideTowardsTheEye()
        {
            var box = new Bounds(new Vector3(0.01f, 0f, 0f), new Vector3(0.02f, 0.8f, 0.6f)); // 2 cm thick along local x
            var toWorld = Matrix4x4.TRS(new Vector3(0f, 1.5f, 0f), Quaternion.identity, Vector3.one);
            var face = MirrorMath.FaceOf(box, toWorld, new Vector3(2f, 1.6f, 0.3f));
            Assert.AreEqual(1f, Vector3.Dot(face.Normal, Vector3.right), 1e-4f, "it looks along its thin axis, towards the eye");
            Assert.AreEqual(0.02f, face.Centre.x, 1e-4f, "the glass is the box's side towards the eye, not its middle");
            Assert.AreEqual(0.5f, face.Radius, 1e-3f, "half its diagonal: 0.8 × 0.6 m");
            var behind = MirrorMath.FaceOf(box, toWorld, new Vector3(-2f, 1.6f, 0f));
            Assert.AreEqual(-1f, Vector3.Dot(behind.Normal, Vector3.right), 1e-4f, "seen from the other side, that side is the glass");
        }

        [Test]
        public void TheCameraStandsAtTheEyesMirrorImageAndSeesWhatTheMirrorShows()
        {
            var eye = new Vector3(2f, 1.7f, 0.5f);
            var look = Quaternion.LookRotation(new Vector3(-1f, -0.1f, 0.2f));
            var (position, rotation) = MirrorMath.Camera(eye, look, Glass, Out);
            Assert.AreEqual(-2f, position.x, 1e-4f, "as far behind the glass as the eye stands before it");
            Assert.AreEqual(1.7f, position.y, 1e-4f);
            Assert.AreEqual(0.5f, position.z, 1e-4f);
            // a thing in the room at T is seen in the mirror where the line from the eye to T's mirror image crosses the
            // glass; the camera, standing at the eye's image, sees T itself along that same line
            var thing = new Vector3(1.2f, 1.1f, -0.7f);
            var seen = MirrorMath.Reflect(thing, Glass, Out);
            var fromEye = (seen - eye).normalized;
            var fromCamera = (thing - position).normalized;
            Assert.AreEqual(1f, Vector3.Dot(MirrorMath.ReflectDir(fromEye, Out), fromCamera), 1e-4f, "the camera's line to the thing is the eye's line to its image, mirrored");
            // the camera looks along the eye's view mirrored: what is ahead of the eye in the mirror is ahead of the camera
            Assert.AreEqual(1f, Vector3.Dot(rotation * Vector3.forward, MirrorMath.ReflectDir(look * Vector3.forward, Out)), 1e-4f);
            // and its picture is the reflection flipped left to right: the eye's right is the camera's left
            Assert.AreEqual(-1f, Vector3.Dot(rotation * Vector3.right, MirrorMath.ReflectDir(look * Vector3.right, Out)), 1e-4f, "read at 1 − x");
        }

        [Test]
        public void TheNearestMirrorInViewIsPicked()
        {
            var faces = new List<MirrorMath.Face>
            {
                new() { Centre = Glass, Normal = Out, Radius = 0.4f },                                  // ahead, 2 m
                new() { Centre = new Vector3(0f, 1.5f, 3f), Normal = Out, Radius = 0.4f },             // ahead and aside, farther
                new() { Centre = new Vector3(4f, 1.5f, 0f), Normal = Vector3.left, Radius = 0.4f },     // behind the eye
            };
            var eye = new Vector3(2f, 1.6f, 0f);
            Assert.AreEqual(0, MirrorMath.Pick(faces, eye, Vector3.left, 45f, 5f), "the nearest one ahead");
            Assert.AreEqual(2, MirrorMath.Pick(faces, eye, Vector3.right, 45f, 5f), "turned round: the one behind is ahead now");
            Assert.AreEqual(-1, MirrorMath.Pick(faces, eye, Vector3.left, 45f, 1.5f), "none near enough");
            Assert.AreEqual(-1, MirrorMath.Pick(faces, eye, Vector3.forward, 20f, 5f), "none in a narrow view looking along the wall");
            // behind its glass (the eye on the wall's other side) a mirror is never picked
            Assert.AreEqual(-1, MirrorMath.Pick(new List<MirrorMath.Face> { faces[0] }, new Vector3(-1f, 1.6f, 0f), Vector3.right, 45f, 5f));
        }

        [Test]
        public void AMirrorFacingAwayIsNotPickedWhenItsSideComesFromItsRoom()
        {
            // the mirror on the far side of the wall x = 0 (its room at x < 0); the eye in the room at x > 0, facing it
            var box = new Bounds(Vector3.zero, new Vector3(0.02f, 0.8f, 0.6f));
            var toWorld = Matrix4x4.TRS(Glass, Quaternion.identity, Vector3.one);
            var face = MirrorMath.FaceOf(box, toWorld, new Vector3(-2f, 1.5f, 0f));
            var eye = new Vector3(2f, 1.6f, 0f);
            Assert.AreEqual(-1, MirrorMath.Pick(new List<MirrorMath.Face> { face }, eye, Vector3.left, 45f, 5f), "its glass faces the other room");
            var ours = MirrorMath.FaceOf(box, toWorld, new Vector3(2f, 1.5f, 0f));
            Assert.AreEqual(0, MirrorMath.Pick(new List<MirrorMath.Face> { ours }, eye, Vector3.left, 45f, 5f), "the same mirror, its glass on our side");
        }

        [Test]
        public void TheClipPlaneKeepsTheRoomAndCutsTheWall()
        {
            var (position, rotation) = MirrorMath.Camera(new Vector3(2f, 1.6f, 0f), Quaternion.LookRotation(Vector3.left), Glass, Out);
            var worldToCamera = Matrix4x4.TRS(position, rotation, new Vector3(1f, 1f, -1f)).inverse; // (Unity's camera space looks along −z)
            var plane = MirrorMath.ClipPlane(worldToCamera, Glass, Out, -0.003f);
            float Side(Vector3 world)
            {
                var p = worldToCamera.MultiplyPoint3x4(world);
                return plane.x * p.x + plane.y * p.y + plane.z * p.z + plane.w;
            }
            Assert.Greater(Side(new Vector3(1f, 1.5f, 0f)), 0f, "the room before the mirror is kept");
            Assert.Less(Side(new Vector3(-0.1f, 1.5f, 0f)), 0f, "the wall behind it is cut");
        }

        [Test]
        public void TheObliqueLensKeepsTheWholeRoomInItsDepthRange()
        {
            // the eye 1.2 m before the glass, a little aside and turned: everything of the room in view up to 18 m must keep a
            // depth inside the range (a far plane tilted in close threw the far side of the room out: dark, the ceiling gone)
            var eye = new Vector3(1.2f, 1.65f, 0.3f);
            var look = Quaternion.LookRotation(new Vector3(-1f, 0.15f, -0.25f));
            var (position, rotation) = MirrorMath.Camera(eye, look, Glass, Out);
            var worldToCamera = Matrix4x4.TRS(position, rotation, new Vector3(1f, 1f, -1f)).inverse;
            var lens = MirrorMath.Oblique(Matrix4x4.Perspective(75f, 16f / 9f, 0.03f, 18f * 20f), MirrorMath.ClipPlane(worldToCamera, Glass, Out, -0.003f));
            int seen = 0;
            for (float x = 0.05f; x < 8f; x += 0.37f)
            for (float y = 0.05f; y < 3f; y += 0.29f)
            for (float z = -4f; z < 4f; z += 0.41f)
            {
                var p = lens * worldToCamera * new Vector4(x, y, z, 1f);
                if (p.w <= 0f || Mathf.Abs(p.x) > p.w || Mathf.Abs(p.y) > p.w) continue; // (out of the picture)
                if (Vector3.Distance(new Vector3(x, y, z), position) > 18f) continue;
                seen++;
                Assert.That(p.z / p.w, Is.InRange(-1f, 1f), $"a point of the room at ({x:F2}, {y:F2}, {z:F2}) is cut by the lens");
            }
            Assert.Greater(seen, 100, "the test saw the room");
            var wall = lens * worldToCamera * new Vector4(-0.1f, 1.5f, 0f, 1f);
            Assert.Less(wall.z / wall.w, -1f, "the wall behind the glass is cut");
        }
    }
}
