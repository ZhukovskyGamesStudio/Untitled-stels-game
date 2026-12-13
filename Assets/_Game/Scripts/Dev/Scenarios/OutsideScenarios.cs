using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Loading;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Stealth.Game;
using static Stealth.Dev.DevAutomation;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): OutsideScenario.
    /// </summary>
    public sealed class OutsideScenarios : DevScenarioSet
    {
        internal OutsideScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "outside" (2026-12-01, a playtest's long frames outside the house): in the yard on every side of the
        /// house, looking at it, the frames with the look from outside (only the rooms behind the near walls drawn) and with
        /// room culling off (every room drawn, as before) — and how many rooms were hidden.
        /// </summary>
        internal IEnumerator OutsideScenario()
        {
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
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
