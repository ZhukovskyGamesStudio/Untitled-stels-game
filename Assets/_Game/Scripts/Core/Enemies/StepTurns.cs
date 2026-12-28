using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Whose turn it is to step, for legs that walk on a floor in two groups (pure, unit tested; asked once a frame, before any
    /// leg moves). A group steps together: a leg joins only while the step has just begun, and after it the other group goes first.
    /// Without that a group whose legs fell out of step (a robot walking an arc: its inner feet fall behind later) always had one
    /// foot in the air, and the other group stayed planted until its legs were stretched far past their length.
    /// </summary>
    public static class StepTurns
    {
        /// <summary>A step under way can be joined by its group till this share of it.</summary>
        public const float JoinTill = 0.35f;

        /// <summary>No group may begin a step now.</summary>
        public const int None = -1;

        /// <summary>
        /// The group (0 or 1) that may begin a step in this frame, or <see cref="None"/>: <paramref name="stepping"/> — the group in a
        /// step or <see cref="None"/>, <paramref name="furthest"/> — the largest share any of its legs has gone, <paramref name="last"/> —
        /// the group that stepped last, <paramref name="due0"/> and <paramref name="due1"/> — a foot of that group has fallen behind.
        /// </summary>
        public static int May(int stepping, float furthest, int last, bool due0, bool due1)
        {
            if (stepping != None) return furthest <= JoinTill ? stepping : None;
            int other = last == 0 ? 1 : 0;
            if (other == 0 ? due0 : due1) return other;
            return (other == 0 ? due1 : due0) ? 1 - other : None;
        }
    }
}
