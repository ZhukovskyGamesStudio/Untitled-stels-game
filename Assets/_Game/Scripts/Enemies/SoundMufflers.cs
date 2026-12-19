using Stealth.Configs;
using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// The thumpers' muffling fields as they stand now (<see cref="MuffleRules"/>), on every peer from the robots' replicated
    /// state: what the robots' ears (<see cref="RobotController"/>, <see cref="SecurityDevice"/>) and the players' (the sound
    /// director, voices) let through.
    /// </summary>
    public static class SoundMufflers
    {
        /// <summary>The field of this robot now, metres (0: it has none, or it is switched off).</summary>
        public static float RadiusOf(RobotController robot)
        {
            if (robot == null || robot.IsHacked || robot.Profile == null) return 0f;
            var senses = robot.Senses;
            return MuffleRules.Radius(senses.MuffleRadius, senses.MuffleAlertScale, robot.State is RobotState.Alerted or RobotState.Chase);
        }

        /// <summary>The share of a sound from <paramref name="source"/> that reaches <paramref name="ears"/> past every field (the field of <paramref name="except"/> left out).</summary>
        public static float Through(Vector3 source, Vector3 ears, Detector except = null)
        {
            float t = 1f;
            foreach (var d in Detector.All)
            {
                if (d == except || d is not RobotController robot) continue;
                float radius = RadiusOf(robot);
                if (radius > 0f) t *= MuffleRules.Through(source, ears, robot.transform.position, radius, Tuning.Perception.Hearing.MuffleField);
            }
            return t;
        }

        /// <summary>A sound made at <paramref name="source"/>: what is left of it to the ears outside the fields (the ears' own field — <see cref="Depth"/>).</summary>
        public static float Source(Vector3 source)
        {
            float t = 1f;
            foreach (var d in Detector.All)
            {
                if (d is not RobotController robot) continue;
                float radius = RadiusOf(robot);
                if (radius > 0f && MuffleRules.Inside(source, robot.transform.position, radius)) t *= Tuning.Perception.Hearing.MuffleField;
            }
            return t;
        }

        /// <summary>How deep in a field these ears are, 0..1 (the dullness at the ears).</summary>
        public static float Depth(Vector3 ears)
        {
            float deepest = 0f;
            foreach (var d in Detector.All)
                if (d is RobotController robot) deepest = Mathf.Max(deepest, MuffleRules.Depth(ears, robot.transform.position, RadiusOf(robot)));
            return deepest;
        }
    }
}
