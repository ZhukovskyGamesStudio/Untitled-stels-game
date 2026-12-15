using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The geometry of a live mirror (pure; <see cref="LiveMirror"/> drives the camera): which mirror is worth a live
    /// picture, where its face is, and where the camera that films the reflection stands.
    /// </summary>
    public static class MirrorMath
    {
        /// <summary>A mirror's face in the world: its centre, the way it looks (into the room), its half width and height.</summary>
        public struct Face
        {
            public Vector3 Centre, Normal;
            public float Radius;
        }

        /// <summary>
        /// The face of a flat mirror part from its mesh's box: the thinnest axis is the one it looks along, and of its two
        /// sides the one towards the eye is the glass (the other is against the wall).
        /// </summary>
        public static Face FaceOf(Bounds local, Matrix4x4 toWorld, Vector3 eye)
        {
            var e = local.extents;
            int axis = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2;
            var dir = Vector3.zero;
            dir[axis] = 1f;
            var n = toWorld.MultiplyVector(dir).normalized;
            var centre = toWorld.MultiplyPoint3x4(local.center);
            float sign = Vector3.Dot(eye - centre, n) >= 0f ? 1f : -1f;
            n *= sign;
            var front = toWorld.MultiplyPoint3x4(local.center + sign * e[axis] * dir);
            var other = e; other[axis] = 0f;
            float radius = toWorld.MultiplyVector(other).magnitude;
            return new Face { Centre = front, Normal = n, Radius = radius };
        }

        /// <summary>A point seen in the mirror's plane.</summary>
        public static Vector3 Reflect(Vector3 p, Vector3 planePoint, Vector3 normal) => p - 2f * Vector3.Dot(p - planePoint, normal) * normal;

        /// <summary>A direction seen in the mirror.</summary>
        public static Vector3 ReflectDir(Vector3 d, Vector3 normal) => d - 2f * Vector3.Dot(d, normal) * normal;

        /// <summary>
        /// Where the reflection's camera stands and how it turns: at the eye's mirror image, looking along the mirrored
        /// view, its up mirrored. A mirror image is left-handed, a camera is not: this camera's picture is the reflection
        /// flipped left to right, so whoever shows it reads it with the horizontal screen coordinate turned (1 − x).
        /// </summary>
        public static (Vector3 position, Quaternion rotation) Camera(Vector3 eye, Quaternion look, Vector3 planePoint, Vector3 normal)
        {
            var forward = ReflectDir(look * Vector3.forward, normal);
            var up = ReflectDir(look * Vector3.up, normal);
            return (Reflect(eye, planePoint, normal), Quaternion.LookRotation(forward, up));
        }

        /// <summary>
        /// The mirror worth the live picture: in front of the eye (the eye on its glass side, at least
        /// <paramref name="minFront"/> from its plane), nearer than <paramref name="reach"/>, inside the view cone
        /// (<paramref name="halfFov"/> degrees, widened by the mirror's size), the nearest one; −1 when none.
        /// </summary>
        public static int Pick(IReadOnlyList<Face> faces, Vector3 eye, Vector3 forward, float halfFov, float reach, float minFront = 0.05f)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < faces.Count; i++)
            {
                var f = faces[i];
                var to = f.Centre - eye;
                float distance = to.magnitude;
                if (distance > reach || distance >= bestDistance) continue;
                if (Vector3.Dot(eye - f.Centre, f.Normal) < minFront) continue; // behind it or edge-on
                if (distance > f.Radius)
                {
                    float angle = Vector3.Angle(forward, to);
                    float widen = Mathf.Asin(Mathf.Clamp01(f.Radius / distance)) * Mathf.Rad2Deg;
                    if (angle > halfFov + widen) continue;
                }
                best = i;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>
        /// The mirror's plane in a camera's space, for an oblique near plane (<c>Camera.CalculateObliqueMatrix</c>): what
        /// lies behind the glass (the wall, the next room) is cut away, <paramref name="offset"/> metres short of the face.
        /// </summary>
        public static Vector4 ClipPlane(Matrix4x4 worldToCamera, Vector3 planePoint, Vector3 normal, float offset)
        {
            var p = worldToCamera.MultiplyPoint3x4(planePoint + normal * offset);
            var n = worldToCamera.MultiplyVector(normal).normalized;
            return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
        }

        /// <summary>
        /// <paramref name="projection"/> with its near plane moved onto <paramref name="clipPlane"/> (camera space, from
        /// <see cref="ClipPlane"/>; Lengyel's oblique near plane). Its far plane tilts: it still passes through the original
        /// frustum's far corner away from the plane, so a long lens keeps it beyond the room.
        /// </summary>
        public static Matrix4x4 Oblique(Matrix4x4 projection, Vector4 clipPlane)
        {
            var q = projection.inverse * new Vector4(Mathf.Sign(clipPlane.x), Mathf.Sign(clipPlane.y), 1f, 1f);
            var c = clipPlane * (2f / Vector4.Dot(clipPlane, q));
            projection[2, 0] = c.x - projection[3, 0];
            projection[2, 1] = c.y - projection[3, 1];
            projection[2, 2] = c.z - projection[3, 2];
            projection[2, 3] = c.w - projection[3, 3];
            return projection;
        }
    }
}
