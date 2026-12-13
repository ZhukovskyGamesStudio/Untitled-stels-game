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
    /// The scenario "threshold": what draws the jagged, swimming dark edge on the pavement just outside a street door
    /// (2026-12-04 play). The player stands inside the ground floor's first street door looking out and down at its sill;
    /// three shots a few centimetres apart (the edge changes as the camera moves) under each light's shadows taken away in
    /// turn — as it is, without the lamps' shadows, without the moon's — so the shots tell whose shadow it is. Rendering only.
    /// </summary>
    public sealed class ThresholdScenarios : DevScenarioSet
    {
        internal ThresholdScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator ThresholdScenario()
        {
            GameSettings.ShowFps = true;
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            var door = Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude)
                .Where(t => t.name.StartsWith("ExteriorDoor") && t.position.y < 1f)
                .OrderBy(t => t.position.sqrMagnitude).FirstOrDefault();
            if (door == null) { Log("threshold: FAIL — no street door on the ground floor"); yield break; }
            var moon = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude).FirstOrDefault(l => l.type == LightType.Directional);
            var outward = Flat(door.forward).normalized;
            var side = Vector3.Cross(Vector3.up, outward);
            Log($"threshold: door at {door.position}, out {outward}, moon {(moon != null ? moon.name : "none")} bias {(moon != null ? moon.shadowBias : 0f):0.###}/{(moon != null ? moon.shadowNormalBias : 0f):0.###}");
            yield return new WaitForSeconds(8f); // (the house's entry banner)
            var target = door.position + outward * 0.9f;
            var variants = new (string name, System.Action set, System.Action undo)[]
            {
                ("as_is", () => { }, () => { }),
                ("no_lamp_shadows", () => DevFlags.NoLampShadows = true, () => DevFlags.NoLampShadows = false),
                ("no_moon_shadows", () => { if (moon != null) moon.shadows = LightShadows.None; }, () => { if (moon != null) moon.shadows = LightShadows.Soft; }),
            };
            foreach (var (name, set, undo) in variants)
            {
                set();
                for (int k = 0; k < 3; k++)
                {
                    LookFrom(door.position - outward * 1.3f + side * (0.04f * k), target);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot($"threshold_{name}_{k}");
                }
                undo();
            }
            Log("threshold: done");
        }
    }
}
