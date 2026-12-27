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
            /// <summary>How many stops over what it would be shown at from inside a lit room in sight may be shown.</summary>
            public float Glare;
            /// <summary>The same for a room seen across a distance, drawn darker by itself (<see cref="Held"/>).</summary>
            public float GlareFar;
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

        /// <summary>The share of the eye's all-round view a lit room begins to hold the eye back at, and the one it does in full from (4° and 14° of the circle).</summary>
        public const float GlareFrom = 0.01f, GlareFull = 0.04f;

        /// <summary>
        /// What the eye wants with another room in sight (pure): <paramref name="want"/> stops for the room it is in, but a
        /// room seen from there, which from inside would be shown at <paramref name="theirs"/> stops, is shown at most the
        /// policy's Glare over that — a lit room at the end of a dark corridor is bright, not a white hole. The less of the
        /// view it takes (<paramref name="share"/> of the full circle), the less it holds the eye back. Never brightens.
        /// </summary>
        public static float InSight(float want, float theirs, float share, in Policy p)
        {
            float most = theirs + Mathf.Max(0f, p.Glare);
            if (want <= most) return want;
            float k = Mathf.Clamp01((share - GlareFrom) / (GlareFull - GlareFrom));
            return Mathf.Lerp(want, most, k * k * (3f - 2f * k));
        }

        /// <summary>
        /// The share of the moon the picture draws for an eye in a room lit at <paramref name="level"/> (pure): all of it up
        /// to a tenth of the pivot, <paramref name="lit"/> from the pivot on.
        /// </summary>
        public static float MoonIn(float level, float pivot, float lit)
        {
            if (pivot <= 0f) return 1f;
            float k = Mathf.Clamp01((level / pivot - 0.1f) / 0.9f);
            return Mathf.Lerp(1f, lit, k * k * (3f - 2f * k));
        }

        /// <summary>From this far from the eye a brighter room is drawn darker by itself, metres, and from this far in full.</summary>
        public const float HeldFrom = 4f, HeldFull = 12f;

        /// <summary>
        /// The share of its light a room seen from another is drawn with (pure): the picture is brightened by
        /// <paramref name="lift"/> stops for the eye's own room, and a room which from inside would be shown at
        /// <paramref name="theirs"/> stops is shown at most <paramref name="glare"/> over that. The eye does the same: the
        /// far end of a dark corridor is dim and the lit hall behind it is a hall, not a white hole (2026-12-26). The eye's
        /// own room is never held once the eye is used to it.
        /// </summary>
        public static float Held(float lift, float theirs, float glare) => Mathf.Pow(2f, -Mathf.Max(0f, lift - theirs - Mathf.Max(0f, glare)));

        /// <summary>
        /// The same for the open air, lit at <paramref name="level"/>: the eye used to a dim room does not blow the daylight
        /// in its windows out to white; at most brightened, never drawn darker than the style's own exposure.
        /// </summary>
        public static float HeldOutdoors(float lift, float level, float glare, in Policy p) => Held(lift, Mathf.Max(0f, Target(level, p) + glare), 0f);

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
