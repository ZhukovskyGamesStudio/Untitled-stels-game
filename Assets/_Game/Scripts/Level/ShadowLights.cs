using System.Collections.Generic;
using UnityEngine;

namespace Stealth.Level
{
    /// <summary>
    /// The lights that may cast shadows, for the house's shadow budget (<see cref="LightBudget"/>): whoever owns such a light
    /// says so when it comes into the world (<see cref="Meet"/>: a lamp and a flashlight by their <see cref="LightSource"/>, a
    /// robot, a camera, a table lamp's picture) — nobody searches the scene for it. A light nobody named would shine outside
    /// the budget: ShadowLightsTests looks through every prefab for one.
    /// </summary>
    public static class ShadowLights
    {
        static readonly List<Light> s_All = new();
        static readonly HashSet<Light> s_Known = new();

        /// <summary>Every light named so far, in the order they came (some may be gone by now).</summary>
        public static readonly Registry<Light> All = new(s_All);

        /// <summary>Counts the times the gone ones were dropped from <see cref="All"/>: whoever reads it by place begins anew.</summary>
        public static int Round { get; private set; }

        /// <summary>This light is in the world (again: once is enough). One that casts no shadows, and the moon, are no business of the budget.</summary>
        public static void Meet(Light light)
        {
            if (light == null || light.shadows == LightShadows.None || light.type == LightType.Directional) return;
            if (s_Known.Add(light)) s_All.Add(light);
        }

        /// <summary>A new house's budget begins: the last house's lamps are gone, what outlived it stays.</summary>
        internal static void DropGone()
        {
            s_All.RemoveAll(l => l == null);
            s_Known.Clear();
            s_Known.UnionWith(s_All);
            Round++;
        }

        /// <summary>Entering Play, which does not reload the code: every static as a fresh start has it.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_All.Clear();
            s_Known.Clear();
            Round = default;
        }
    }
}
