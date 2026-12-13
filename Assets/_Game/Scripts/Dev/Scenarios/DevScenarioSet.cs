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
    }
}
