using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The eye's exposure policy, pure: how many stops the picture moves for the light of the room the eye is in. The room's
    /// light is metered by what falls in it (its solved light, never the pixels: a black-walled room is not lifted to grey),
    /// the eye follows only part of a change (a dark room still renders darker, a bright one brighter — a compression of
    /// scene stops into picture stops), within a narrow clamp, quickly into a brighter room and slowly into a darker one.
    /// The picture only: robots count lamps.
    /// </summary>
    public static class EyeExposure
    {
        /// <summary>The policy's numbers (from the style's <see cref="Stealth.Configs.StyleGrade"/>).</summary>
        public struct Policy
        {
            /// <summary>The room light shown as the style's own exposure (no change).</summary>
            public float Pivot;
            /// <summary>Scene stops per picture stop: 1 — the eye cancels nothing, ∞ — every room the same brightness.</summary>
            public float Compression;
            /// <summary>The most the picture brightens in a dark room and darkens in a bright one, stops.</summary>
            public float Up, Down;
            /// <summary>How fast the eye follows, per second of the remaining way: into a brighter room, into a darker one.</summary>
            public float ToBright, ToDark;
        }

        /// <summary>The lightest room the policy tells apart from black (a room with nothing burning is this dark).</summary>
        public const float Floor = 1e-4f;

        /// <summary>
        /// Stops the picture wants in a room lit at <paramref name="level"/> (the room's mean solved light): +
        /// brightens, − darkens; 0 at the pivot.
        /// </summary>
        public static float Target(float level, in Policy p)
        {
            if (p.Pivot <= 0f || p.Compression <= 1f) return 0f;
            float scene = Mathf.Log(Mathf.Max(level, Floor) / p.Pivot, 2f); // (stops the room stands over the pivot)
            float follow = 1f - 1f / p.Compression;
            return Mathf.Clamp(-scene * follow, -Mathf.Max(0f, p.Down), Mathf.Max(0f, p.Up));
        }

        /// <summary>
        /// How far the eye may brighten in a room: a room whose own lamps burn is lit as it was designed — pools and the
        /// dark between them — and brightens by at most <paramref name="lit"/>; a room without (switched off, dead, lit
        /// only through a door) by up to <paramref name="adapt"/>, the way an eye gets used to the dark.
        /// </summary>
        public static float UpFor(bool lampsOn, float adapt, float lit) => lampsOn ? Mathf.Min(adapt, lit) : adapt;

        /// <summary>
        /// One frame of the eye's way from <paramref name="current"/> to <paramref name="target"/> stops: an exponential
        /// approach (with a small floor speed, so it arrives), fast when the picture darkens (a brighter room), slow when it
        /// brightens (a darker room).
        /// </summary>
        public static float Step(float current, float target, float dt, in Policy p)
        {
            float rate = target < current ? p.ToBright : p.ToDark;
            if (rate <= 0f) return target;
            float gap = Mathf.Abs(target - current);
            return Mathf.MoveTowards(current, target, Mathf.Max(0.05f, gap) * rate * dt);
        }
    }
}
