using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The throw of a drone's net in time (pure): it flies, so it catches who is there when it comes, not who was there when it
    /// was thrown. It is aimed ahead of a walking player; who turns or stops while it flies is missed.
    /// </summary>
    public static class NetThrow
    {
        /// <summary>How fast it flies, m/s, and the shortest flight that can still be seen, seconds.</summary>
        public const float Speed = 11f, Shortest = 0.16f;
        /// <summary>It is aimed no farther ahead of a player than this, metres.</summary>
        public const float MostAhead = 1.8f;
        /// <summary>It flies at the head, not at the chest it is aimed by: it comes down over it, metres higher.</summary>
        public const float Over = 0.7f;

        /// <summary>It opens this side of them, metres: its lower half stays before them, the upper goes over the head.</summary>
        public const float Short = 0.35f;

        /// <summary>Where the middle of the net flies when it is aimed at a chest.</summary>
        public static Vector3 Middle(Vector3 from, Vector3 aim)
        {
            var way = aim - from;
            way.y = 0f;
            return aim + Vector3.up * Over - Vector3.ClampMagnitude(way, Short);
        }

        public static float Flight(Vector3 from, Vector3 to) => Mathf.Max((to - from).magnitude / Speed, Shortest);

        /// <summary>Where to aim at a player at <paramref name="at"/> going at <paramref name="velocity"/>, thrown in <paramref name="wait"/> seconds.</summary>
        public static Vector3 Aim(Vector3 from, Vector3 at, Vector3 velocity, float wait)
        {
            velocity.y = 0f;
            return at + Vector3.ClampMagnitude(velocity * (Mathf.Max(wait, 0f) + Flight(from, at)), MostAhead);
        }
    }
}
