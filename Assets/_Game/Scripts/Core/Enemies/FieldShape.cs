using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>The shapes of a detector's field (<see cref="FieldShape"/>): a lens's cone, a circle on the floor, a thin upright wedge of light.</summary>
    public enum FieldKind : byte { Cone, Floor, Wedge }

    /// <summary>One detector's field as it is now: what <see cref="FieldShape"/> draws the zone of.</summary>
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
        /// <summary>A wedge's half thickness a metre from its lens, metres.</summary>
        public float Thin;
        public Color Color;

        public static FieldView Cone(Vector3 lens, Vector3 axis, float angle, float range, Color color) =>
            new() { Kind = FieldKind.Cone, From = lens, Forward = axis, Angle = angle, Range = range, Color = color };

        public static FieldView Floor(Vector3 feet, Vector3 forward, float angle, float range, Color color) =>
            new() { Kind = FieldKind.Floor, From = feet, Forward = forward, Angle = angle, Range = range, Color = color };

        /// <summary>A flat pyramid of light straight down from <paramref name="lens"/>: <paramref name="angle"/> wide along the flat <paramref name="along"/>, <paramref name="thin"/> × the distance to either side of it.</summary>
        public static FieldView Wedge(Vector3 lens, Vector3 along, float angle, float range, float thin, Color color) =>
            new() { Kind = FieldKind.Wedge, From = lens, Forward = along, Angle = angle, Range = range, Thin = thin, Color = color };
    }

    /// <summary>
    /// Where a detector senses, as it is drawn over the surfaces (pure; the user 2026-12-17/18: a barely seen
    /// zone on the floor and the walls, its edge «as smooth as can be», no line round it). A shader tests every pixel of the view:
    /// is its surface inside the field (<see cref="Inside"/>), and is it seen from the field's lens (<see cref="Seen"/>) — the
    /// occlusion is a small map of what rays cast on the CPU met: for a cone a square grid over its opening (<see cref="ConeCell"/> /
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

        /// <summary>
        /// A ball the whole field lies in, small for a narrow cone (through its lens and its far rim): what the picture's
        /// frustum is asked about. The ball round the lens would keep every zone that looks away from the eye.
        /// </summary>
        public static void Ball(in FieldView f, out Vector3 middle, out float radius)
        {
            float half = f.Kind == FieldKind.Cone ? Mathf.Clamp(f.Angle * 0.5f, 0f, 90f) * Mathf.Deg2Rad : Mathf.PI / 2f;
            float ahead = half <= Mathf.PI / 4f ? f.Range / (2f * Mathf.Cos(half)) : f.Range * Mathf.Cos(half);
            radius = half <= Mathf.PI / 4f ? ahead : f.Range * Mathf.Sin(half);
            middle = f.From + f.Forward.normalized * ahead;
        }

        /// <summary>The tangent of half a cone's opening: half the side of its map's square, a metre from the lens.</summary>
        public static float TanHalf(in FieldView f) => Mathf.Tan(Mathf.Clamp(f.Angle * 0.5f, 1f, 80f) * Mathf.Deg2Rad);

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
        /// to the cone's surface) and its far end. The zone's edge is where it is 0.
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

        /// <summary>Ray <paramref name="i"/> of <paramref name="res"/> of a wedge's map: evenly across its opening, in its middle plane.</summary>
        public static Vector3 WedgeCell(Vector3 along, float halfAngle, int res, int i)
        {
            float a = ((i + 0.5f) / res * 2f - 1f) * halfAngle * Mathf.Deg2Rad;
            return along * Mathf.Sin(a) + Vector3.down * Mathf.Cos(a);
        }

        /// <summary>Where a direction falls on a wedge's map, 0..1 across its opening.</summary>
        public static float WedgeU(Vector3 along, float halfAngle, Vector3 dir) =>
            Mathf.Atan2(Vector3.Dot(dir, along), -dir.y) / (halfAngle * Mathf.Deg2Rad) * 0.5f + 0.5f;

        /// <summary>How far inside a wedge a point is, metres (negative outside): the nearest of its thin sides, its slanted ends and its reach.</summary>
        public static float InsideWedge(Vector3 lens, Vector3 along, float halfAngle, float range, float thin, Vector3 point)
        {
            var to = point - lens;
            float x = Vector3.Dot(to, along), across = Mathf.Abs(to.x * along.z - to.z * along.x);
            float dist = Mathf.Sqrt(x * x + to.y * to.y);
            float angle = Mathf.Atan2(Mathf.Abs(x), -to.y);
            float end = dist * Mathf.Sin(Mathf.Clamp(halfAngle * Mathf.Deg2Rad - angle, -Mathf.PI / 2f, Mathf.PI / 2f));
            return Mathf.Min(dist * thin - across, Mathf.Min(end, range - dist));
        }

        /// <summary>
        /// What a ray from the lens met, for a cone's map: the plane there — its normal turned to the lens and its offset from
        /// the lens along it. Nothing met, or only a length known (<paramref name="normal"/> zero): a plane across the ray.
        /// </summary>
        public static Vector4 Met(Vector3 dir, float length, Vector3 normal)
        {
            if (normal.sqrMagnitude < 0.5f) normal = -dir;
            else if (Vector3.Dot(normal, dir) > 0f) normal = -normal;
            return new Vector4(normal.x, normal.y, normal.z, Vector3.Dot(normal, dir) * length);
        }

        /// <summary>
        /// Whether a point <paramref name="to"/> from the lens is seen past what one ray met, 0..1: in front of its plane or on it
        /// (give or take <see cref="Slack"/>). The ray's length alone would not do: between a ray to the floor and one to the
        /// wall the corner itself lies farther than either's length, and every corner of a room stayed a dark hole in the zone.
        /// </summary>
        public static float Seen(Vector4 met, Vector3 to) =>
            Mathf.Clamp01((met.x * to.x + met.y * to.y + met.z * to.z - met.w + Slack) / (Slack * 0.5f));

        /// <summary>A surface this far behind the plane a ray met still counts as the same one (a skirting, a relief), metres.</summary>
        public const float Slack = 0.16f;

        /// <summary>A sector of a full circle has no edges back to its centre: the outline closes on itself.</summary>
        public static bool Round(float angle) => angle >= 359.9f;
    }
}
