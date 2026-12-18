using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>The two shapes of a detector's field (<see cref="FieldShape"/>).</summary>
    public enum FieldKind : byte { Cone, Floor }

    /// <summary>One detector's field as it is now: what <see cref="FieldShape"/> draws the contour of.</summary>
    public struct FieldView
    {
        public FieldKind Kind;
        /// <summary>The lens (a cone), or the feet (a floor field).</summary>
        public Vector3 From;
        /// <summary>The cone's axis, or the middle of the sector.</summary>
        public Vector3 Forward;
        /// <summary>The whole opening, degrees (a cone's, or the sector's: 360 — a circle).</summary>
        public float Angle;
        /// <summary>How far it reaches, metres.</summary>
        public float Range;
        public Color Color;

        public static FieldView Cone(Vector3 lens, Vector3 axis, float angle, float range, Color color) =>
            new() { Kind = FieldKind.Cone, From = lens, Forward = axis, Angle = angle, Range = range, Color = color };

        public static FieldView Floor(Vector3 feet, Vector3 forward, float angle, float range, Color color) =>
            new() { Kind = FieldKind.Floor, From = feet, Forward = forward, Angle = angle, Range = range, Color = color };
    }

    /// <summary>
    /// Where a detector senses, as it is drawn over the surfaces (pure; the user 2026-12-17/18: the contour where a field meets
    /// the floor and the walls, «as smooth as can be», the zone inside barely seen). A shader tests every pixel of the view:
    /// is its surface inside the field (<see cref="Inside"/>), and is it seen from the field's lens — the occlusion is a small
    /// map of ray lengths cast on the CPU: for a cone a square grid over its opening (<see cref="ConeCell"/> /
    /// <see cref="ConeUv"/>, like a spot light's shadow map), for a floor field (the thumper's cylinder) a ring of flat rays
    /// (<see cref="FloorCell"/> / <see cref="FloorU"/>). <c>Art/Shaders/FieldContour.shader</c> is the same arithmetic.
    /// </summary>
    public static class FieldShape
    {
        /// <summary>The grid's two axes across a cone round <paramref name="axis"/> (the shader builds them the same way).</summary>
        public static void Basis(Vector3 axis, out Vector3 side, out Vector3 up)
        {
            side = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.95f ? Vector3.forward : Vector3.up).normalized;
            up = Vector3.Cross(side, axis);
        }

        /// <summary>The ray through the middle of cell (<paramref name="i"/>, <paramref name="j"/>) of a cone's <paramref name="res"/>² grid.</summary>
        public static Vector3 ConeCell(Vector3 axis, float tanHalf, int res, int i, int j)
        {
            Basis(axis, out var side, out var up);
            float x = ((i + 0.5f) / res * 2f - 1f) * tanHalf, y = ((j + 0.5f) / res * 2f - 1f) * tanHalf;
            return (axis + side * x + up * y).normalized;
        }

        /// <summary>Where a direction falls on a cone's grid, 0..1 each way (outside the square past its opening; behind it — NaN-free, far off).</summary>
        public static Vector2 ConeUv(Vector3 axis, float tanHalf, Vector3 dir)
        {
            Basis(axis, out var side, out var up);
            float z = Mathf.Max(Vector3.Dot(dir, axis), 1e-4f);
            return new Vector2(Vector3.Dot(dir, side) / z / tanHalf * 0.5f + 0.5f, Vector3.Dot(dir, up) / z / tanHalf * 0.5f + 0.5f);
        }

        /// <summary>The flat ray <paramref name="i"/> of a floor field's ring of <paramref name="res"/>.</summary>
        public static Vector3 FloorCell(int res, int i)
        {
            float a = (i + 0.5f) / res * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        }

        /// <summary>Where a flat direction falls on the ring, 0..1 round.</summary>
        public static float FloorU(Vector3 dir)
        {
            float a = Mathf.Atan2(dir.z, dir.x) / (Mathf.PI * 2f);
            return a < 0f ? a + 1f : a;
        }

        /// <summary>
        /// How far inside a cone a point is, metres (negative outside): the nearer of its side (the perpendicular distance
        /// to the cone's surface) and its far end. The contour is where it is 0.
        /// </summary>
        public static float Inside(Vector3 apex, Vector3 axis, float halfAngle, float range, Vector3 point)
        {
            var to = point - apex;
            float dist = to.magnitude;
            if (dist < 1e-4f) return 0f;
            float angle = Mathf.Acos(Mathf.Clamp(Vector3.Dot(to / dist, axis), -1f, 1f));
            float side = dist * Mathf.Sin(Mathf.Clamp(halfAngle * Mathf.Deg2Rad - angle, -Mathf.PI / 2f, Mathf.PI / 2f));
            return Mathf.Min(side, range - dist);
        }

        /// <summary>A sector of a full circle has no edges back to its centre: the outline closes on itself.</summary>
        public static bool Round(float angle) => angle >= 359.9f;
    }
}
