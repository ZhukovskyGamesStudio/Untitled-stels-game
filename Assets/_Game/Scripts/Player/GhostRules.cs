using UnityEngine;
using UnityEngine.InputSystem;

namespace Stealth.Player
{
    /// <summary>Ghost mode's flight (pure): where the view looks, at the cheat's speed.</summary>
    public static class GhostRules
    {
        /// <summary>
        /// The ghost's velocity: <paramref name="move"/>.y along the look (its pitch too: looking up, forward climbs),
        /// .x sideways, straight up and down with the two keys; never faster than the speed, whatever is held together.
        /// </summary>
        public static Vector3 Velocity(float pitch, float yaw, Vector2 move, bool up, bool down, bool fast, float speed, float fastSpeed)
        {
            var look = Quaternion.Euler(pitch, yaw, 0f);
            var wish = look * Vector3.forward * move.y + look * Vector3.right * move.x + Vector3.up * ((up ? 1f : 0f) - (down ? 1f : 0f));
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            return wish * (fast ? fastSpeed : speed);
        }
    }
}
