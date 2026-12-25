using System.Collections;
using UnityEngine;
using Stealth.Game;

namespace Stealth.Dev
{
    /// <summary>
    /// A set of autopilot scenarios (one subject: floors, robots, the sewer…). What every set shares of the harness
    /// (<see cref="DevAutomation"/>): the log, screenshots and where the camera looks from; the harness's static helpers
    /// (the local player, the keys, the autopilot's input) come with <c>using static</c>.
    /// </summary>
    public abstract class DevScenarioSet
    {
        /// <summary>The harness that runs the scenarios.</summary>
        protected readonly DevAutomation Auto;

        protected DevScenarioSet(DevAutomation auto) => Auto = auto;

        protected void Log(string msg) => Auto.Log(msg);

        protected IEnumerator Shot(string label) => Auto.Shot(label);

        protected void LookFrom(Vector3 at, Vector3 target) => Auto.LookFrom(at, target);

        protected void LookAtFrom(Pose pose, Vector3 target) => Auto.LookAtFrom(pose, target);

        /// <summary>
        /// Clear air for a far view: the engine's fog thinned to nothing, kept so by the player's air
        /// (<see cref="DevFlags.ClearAir"/>). The fog is never switched off: the build holds no variants of the game's
        /// shaders without it (ShaderVariantRules). <see cref="RestoreAir"/> puts the density back.
        /// </summary>
        protected static void ClearAir()
        {
            if (!DevFlags.ClearAir) s_Air = RenderSettings.fogDensity; // (called again while clear: the first density is the one to put back)
            DevFlags.ClearAir = true;
            RenderSettings.fogDensity = 0f;
        }

        protected static void RestoreAir()
        {
            if (!DevFlags.ClearAir) return;
            DevFlags.ClearAir = false;
            RenderSettings.fogDensity = s_Air;
        }

        /// <summary>The fog's density before the air was cleared.</summary>
        static float s_Air;
    }
}
