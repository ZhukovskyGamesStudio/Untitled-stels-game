using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>The start screen's camera in the bunkroom (pure, unit tested): it stands out in the room before the player's bed and looks at them sitting on its edge.</summary>
    public static class PickingRules
    {
        /// <summary>
        /// How far out from the sitter the camera stands (across the room: the neighbours' beds come into the frame), its
        /// height, and the height at the seat it looks at (low: the sitter in the upper half, the cards of the class and the item under them).
        /// </summary>
        public const float Out = 2.5f, CameraHeight = 1.3f, LookHeight = 0.3f;
        /// <summary>The camera's vertical field of view on the start screen (fixed: the player's own setting would reframe it).</summary>
        public const float Fov = 50f;

        /// <summary>The camera (sewer-local) for one sitting at <paramref name="seat"/> (on the ground under the hips) facing <paramref name="front"/>.</summary>
        public static (Vector3 at, Quaternion rotation) Camera(Vector3 seat, Vector3 front)
        {
            var at = seat + front * Out + Vector3.up * CameraHeight;
            var target = seat + Vector3.up * LookHeight;
            return (at, Quaternion.LookRotation(target - at));
        }
    }
}
