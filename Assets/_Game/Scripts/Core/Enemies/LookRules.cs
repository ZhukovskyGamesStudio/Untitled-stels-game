using System;
using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// Where a robot that stands looks about it (pure, unit tested): down the room, through a doorway, along a corridor —
    /// not at the wall it happened to stop before.
    /// </summary>
    public static class LookRules
    {
        /// <summary>Directions tried round it.</summary>
        const int Directions = 24;
        /// <summary>Further than this is as good as this, metres; nearer than <see cref="Wall"/> there is nothing to look at.</summary>
        public const float Far = 12f, Wall = 2.5f;
        /// <summary>What turning right round costs a look, in metres of its view: of two views as good it takes the nearer.</summary>
        const float TurnCost = 3f;
        /// <summary>The most looks of one pause.</summary>
        const int Most = 3;

        /// <summary>
        /// Up to three ways to look (flat, one metre long), the best first, at least <paramref name="apart"/> degrees between
        /// them. <paramref name="free"/>: how far its view goes in a direction, metres. Walled in — the furthest view alone.
        /// </summary>
        public static void Pick(Vector3 forward, Func<Vector3, float> free, float apart, List<Vector3> looks)
        {
            looks.Clear();
            Span<Vector3> way = stackalloc Vector3[Directions];
            Span<float> score = stackalloc float[Directions];
            for (int i = 0; i < Directions; i++)
            {
                float turn = i * 360f / Directions;
                way[i] = Quaternion.Euler(0f, turn, 0f) * forward;
                float view = Mathf.Min(free(way[i]), Far);
                score[i] = view - Mathf.Abs(Mathf.DeltaAngle(0f, turn)) / 180f * TurnCost;
                if (view < Wall) score[i] -= Far + TurnCost; // (a wall: only when there is nothing else)
            }
            while (looks.Count < Most)
            {
                int best = -1;
                for (int i = 0; i < Directions; i++)
                    if ((best < 0 || score[i] > score[best]) && Clear(looks, way[i], apart)) best = i;
                if (best < 0 || looks.Count > 0 && score[best] <= -TurnCost) return;
                looks.Add(way[best]);
            }
        }

        static bool Clear(List<Vector3> looks, Vector3 way, float apart)
        {
            foreach (var l in looks)
                if (Vector3.Angle(l, way) < apart) return false;
            return true;
        }

        /// <summary>A look takes at least this long, seconds (it has to turn there): a short pause has fewer of them.</summary>
        const float LookTime = 1.4f;

        /// <summary>The look <paramref name="t"/> seconds into a look-round of <paramref name="length"/>: each its share of the time.</summary>
        public static Vector3 At(List<Vector3> looks, float t, float length)
        {
            int count = Mathf.Clamp((int)(length / LookTime), 1, looks.Count);
            return looks[Mathf.Clamp((int)(t / Mathf.Max(length, 0.01f) * count), 0, count - 1)];
        }
    }
}
