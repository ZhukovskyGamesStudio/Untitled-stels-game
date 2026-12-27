using UnityEngine;

namespace Stealth.Enemies
{
    /// <summary>
    /// What the worker's arm does with nothing to do (pure: a pose from the time and the robot's own seed, the same whenever
    /// asked): mostly it hangs still over the bed; now and then the gripper clacks twice, or the arm stretches and settles.
    /// Startled or after someone it clacks and clacks.
    /// </summary>
    public static class ArmHabits
    {
        /// <summary>A habit may come once in this many seconds, and takes this long.</summary>
        public const float Every = 7f, ClackTime = 0.6f, StretchTime = 2.6f;
        /// <summary>Alarmed, two clacks come this often, seconds.</summary>
        public const float AlarmedEvery = 1.1f;
        /// <summary>How far the wrist goes in a stretch (tried on the model: Tools/Blender/workers/build.py check).</summary>
        public static readonly Vector3 Stretch = new(0f, 0.30f, 0.12f);

        /// <summary>The arm's pose at <paramref name="time"/>; false: it is at rest.</summary>
        public static bool At(float time, float seed, bool alarmed, out CargoMotion.Pose pose)
        {
            pose = CargoMotion.AtRest;
            if (time < 0f) return false;
            if (alarmed) return Clack(Mathf.Repeat(time, AlarmedEvery), ref pose);
            int turn = Mathf.FloorToInt(time / Every);
            float into = time - turn * Every;
            var rng = new System.Random(unchecked(turn * 486187739 + Mathf.RoundToInt(seed * 1000f)));
            double what = rng.NextDouble();
            into -= (float)rng.NextDouble() * (Every - StretchTime); // (never on the beat)
            if (into < 0f || what < 0.5) return false;
            if (what < 0.85) return Clack(into, ref pose);
            if (into >= StretchTime) return false;
            float u = into / StretchTime;
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Min(u / 0.35f, (1f - u) / 0.4f));
            pose = CargoMotion.Empty(CargoMotion.Rest + Stretch * up, up * 0.5f);
            return true;
        }

        /// <summary>Two quick closings.</summary>
        static bool Clack(float t, ref CargoMotion.Pose pose)
        {
            if (t >= ClackTime) return false;
            pose = CargoMotion.Empty(CargoMotion.Rest, Mathf.Abs(Mathf.Sin(t / ClackTime * 2f * Mathf.PI)));
            return true;
        }
    }
}
