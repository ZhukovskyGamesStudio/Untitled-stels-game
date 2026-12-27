using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// What of the world round the house an eye can see (pure, unit tested; rendering only — <see cref="RoomCulling"/>):
    /// the city round it, the underground (the basement under the lobby, the sewer under the house) and, from down there,
    /// which of the house's shafts it looks up. From the house the underground shows only down an open shaft in a room that is
    /// seen, however far the eye is from it (what is not drawn casts no shadow: hidden by distance, the shaft's lamps shone
    /// through its walls); from underground the city never shows and the house only through the shaft the eye stands at. The city shows from the
    /// house only when a look saw out of it (<see cref="RoomSight.YardSeen"/>).
    /// </summary>
    public static class ViewZones
    {
        /// <summary>The eye stands at a shaft this near its mouth (horizontally), metres.</summary>
        public const float ShaftView = 4f;

        /// <summary>What an eye sees of the zones.</summary>
        public struct View
        {
            /// <summary>The eye is under the ground: in the basement, the sewer, the drive's tunnel or deep in a shaft.</summary>
            public bool Underground { get; init; }
            /// <summary>The city round the yard draws.</summary>
            public bool City { get; init; }
            /// <summary>The basement and the sewer draw.</summary>
            public bool Below { get; init; }
            /// <summary>From underground: the shaft (index in the layout's shaft holes) the eye looks up, −1: none — nothing of the house shows.</summary>
            public int Shaft { get; init; }
        }

        /// <param name="eye">Where the camera is (world).</param>
        /// <param name="inHouse">The eye is inside the house's plan (<see cref="RoomSight.See"/> said so).</param>
        /// <param name="sawOut">The house look saw out of the house.</param>
        /// <param name="shafts">The shafts down from the ground floor (<see cref="LevelLayout.ShaftHoles"/>).</param>
        /// <param name="openShaftSeen">A shaft whose lid is not shut is in a room that is drawn.</param>
        public static View Of(Vector3 eye, bool inHouse, bool sawOut, IReadOnlyList<Rect> shafts, bool openShaftSeen)
        {
            int near = NearestShaft(eye, shafts);
            bool under = eye.y < LevelLayout.Underground;
            return new View
            {
                Underground = under,
                City = !under && (!inHouse || sawOut),
                Below = under || openShaftSeen || (near >= 0 && eye.y < 0f),
                Shaft = under ? near : -1,
            };
        }

        /// <summary>The shaft whose mouth is within <see cref="ShaftView"/> of the eye (horizontally), −1: none.</summary>
        public static int NearestShaft(Vector3 eye, IReadOnlyList<Rect> shafts)
        {
            if (shafts == null) return -1;
            int best = -1;
            float bestD = ShaftView;
            var p = new Vector2(eye.x, eye.z);
            for (int i = 0; i < shafts.Count; i++)
            {
                var r = shafts[i];
                float dx = Mathf.Max(0f, Mathf.Max(r.xMin - p.x, p.x - r.xMax));
                float dz = Mathf.Max(0f, Mathf.Max(r.yMin - p.y, p.y - r.yMax));
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d <= bestD) { bestD = d; best = i; }
            }
            return best;
        }
    }
}
