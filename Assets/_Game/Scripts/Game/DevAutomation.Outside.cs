using System.Collections;
using Stealth.Level;
using UnityEngine;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "outside" (2026-12-01, a playtest's long frames outside the house): in the yard on every side of the
        /// house, looking at it, the frames with the look from outside (only the rooms behind the near walls drawn) and with
        /// room culling off (every room drawn, as before) — and how many rooms were hidden.
        /// </summary>
        IEnumerator OutsideScenario()
        {
            Me.RequestCheat(Cheat.KillRobots, true);
            Me.RequestCheat(Cheat.Invulnerable, true);
            yield return new WaitForSeconds(8f);
            var plan = ActiveLevel.Layout.Plan;
            var mid = new Vector3(plan.SizeX * 0.5f, 0f, plan.SizeZ * 0.5f);
            using var profile = new PerfProfile { SpikeMs = 25f };
            var sides = new[] { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
            foreach (bool culling in new[] { true, false })
            {
                RoomCulling.Enabled = culling;
                foreach (var side in sides)
                {
                    float half = Mathf.Abs(side.x) > 0 ? plan.SizeX * 0.5f : plan.SizeZ * 0.5f;
                    var at = mid + side * (half + 9f);
                    LookFrom(at, mid + Vector3.up * 4f);
                    yield return new WaitForSeconds(1.5f);
                    profile.Begin();
                    for (float t = 0f; t < 6f; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    Log($"outside: {(culling ? "culling" : "everything")}, side {side}: {profile.Spread()} | rooms hidden {RoomCulling.Hidden} of {RoomCulling.Rooms}, eye {Me.transform.position}, plan {plan.SizeX:0}x{plan.SizeZ:0}, inside {ActiveLevel.Layout.IsInside(Me.transform.position)}");
                    yield return Shot($"{(culling ? "cull" : "all")}_{side.x:0}_{side.z:0}");
                }
            }
            RoomCulling.Enabled = true;
        }
    }
}
