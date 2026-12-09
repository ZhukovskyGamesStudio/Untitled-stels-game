using System.Collections.Generic;
using Stealth.Level;
using Stealth.Player;
using Stealth.Vehicles;
using UnityEngine;

namespace Stealth.Game
{
    /// <summary>The start screen's camera at the campfire (pure, unit tested): it stands at the fire and looks at the seat.</summary>
    public static class PickingRules
    {
        /// <summary>
        /// How far behind the fire's middle the camera stands (away from the seat: the neighbours' seats come into the frame,
        /// the flames under it), its height, and the height at the seat it looks at (low: the sitter in the upper half, the cards of the class and the item under them).
        /// </summary>
        public const float Back = 0.8f, CameraHeight = 1.3f, LookHeight = 0.3f;
        /// <summary>The camera's vertical field of view on the start screen (fixed: the player's own setting would reframe it).</summary>
        public const float Fov = 50f;

        /// <summary>The camera (sewer-local) for a seat the given way out from the fire.</summary>
        public static (Vector3 at, Quaternion rotation) Camera(Vector3 fire, Vector3 way)
        {
            var at = fire - way * Back + Vector3.up * CameraHeight;
            var target = fire + way * CampPlan.SeatRadius + Vector3.up * LookHeight;
            return (at, Quaternion.LookRotation(target - at));
        }
    }
}
