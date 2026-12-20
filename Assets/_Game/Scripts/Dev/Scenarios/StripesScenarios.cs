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
    /// The scenario "stripes": which light draws the horizontal stripes across locker fronts and walls (seen once the
    /// temporal filter stopped smearing them). Lockers (the house's, else another house's) are shot with the smoothing off
    /// from two places under one change at a time: each kind of light's shadows off, a bigger bias, finer shadow maps,
    /// hard shadows. Every light near them is logged with its type, bias and map size. Rendering only; put back after.
    /// </summary>
    public sealed class StripesScenarios : DevScenarioSet
    {
        internal StripesScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator StripesScenario()
        {
            GameSettings.ShowFps = true;
            GameSettings.VSync = false;
            var smoothing = GameSettings.Smoothing;
            GameSettings.Smoothing = Smoothing.Off; // (the stripes are what the temporal filter hid)
            try { yield return StripesShots(); }
            finally { GameSettings.Smoothing = smoothing; }
        }

        IEnumerator StripesShots()
        {
            var kinds = new Queue<HouseKind>(new[] { HouseKind.Office, HouseKind.Hospital, HouseKind.Office });
            GameObject lockers = null;
            for (int house = 0; house < 4; house++)
            {
                if (house > 0)
                {
                    if (kinds.Count == 0 || !Me.IsServer) break;
                    var before = ActiveLevel.Layout;
                    GameManager.Instance.StartHouseServer(kinds.Dequeue());
                    for (float until = Time.time + 90f; Time.time < until && (ActiveLevel.Layout == before || !ActiveLevel.Ready);) yield return null;
                    yield return new WaitForSeconds(4f);
                }
                // lockers with a lamp near them first (the user's were by a floor lamp)
                var all = ActiveLevel.Props.Where(p => p != null && p.name.StartsWith("Lockers")).ToList();
                lockers = all.OrderBy(p => Lit(p.transform.position) ? 0 : 1)
                    .ThenBy(p => ActiveLevel.Props.Any(q => q != null && q.name.StartsWith("FloorLamp") && (q.transform.position - p.transform.position).sqrMagnitude < 16f) ? 0 : 1).FirstOrDefault();
                if (lockers != null) break;
                Log("stripes: no lockers in this house");
            }
            if (lockers == null) { Log("stripes: FAIL — no lockers"); yield break; }
            Me.Cheats.RequestCheat(Cheat.KillRobots, true);
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            var l = ActiveLevel.Layout;
            var t = lockers.transform;
            var room = l.RoomAt(t.position + Vector3.up * 0.3f);
            Log($"stripes: its room lit: {Lit(t.position)}");
            if (room != null && !Lit(t.position) && Me.IsServer)
                GameManager.Instance?.Features.SwitchLightsServer(room.Id);
            var front = Flat(t.forward).normalized;
            var side = Vector3.Cross(Vector3.up, front);
            var target = t.position + Vector3.up * 1.1f;
            var views = new List<(string name, Vector3 feet)>
            {
                ("front", t.position + front * 2.6f),
                ("angle", t.position + front * 3.2f + side * 2.2f),
            };
            for (int i = 0; i < views.Count; i++)
            {
                var feet = views[i].feet;
                for (int k = 0; k < 10 && l.RoomAt(feet + Vector3.up * 0.3f) != room; k++) feet = Vector3.Lerp(feet, t.position + front * 1.2f, 0.25f);
                views[i] = (views[i].name, new Vector3(feet.x, t.position.y + 0.05f, feet.z));
            }
            Log($"stripes: lockers at {t.position:0.0} in room {room?.Id} {room?.Type}");
            LookAtFrom(new Pose(views[0].feet, Quaternion.LookRotation(Flat(target - views[0].feet))), target);
            yield return new WaitForSeconds(8f); // (the entry banner; the shadow budget settles on the lamps near the camera)
            foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.isActiveAndEnabled || light.type == LightType.Directional || (light.transform.position - t.position).sqrMagnitude > 12f * 12f) continue;
                var d = light.GetComponent<UniversalAdditionalLightData>();
                Log($"stripes: light {light.name} ({light.transform.parent?.name}) {light.type} at {Vector3.Distance(light.transform.position, t.position):0.0} m, intensity {light.intensity:0.00}, range {light.range:0.0}, shadows {light.shadows}, bias {light.shadowBias} / {light.shadowNormalBias}, tier {(d != null ? d.additionalLightsShadowResolutionTier : -9)}");
            }

            var variants = StripeVariants(t.position).ToList();
            variants.Add((variants[0].Item1 + "_again", variants[0].Item2));
            foreach (var (label, apply) in variants)
            {
                var undo = apply();
                yield return new WaitForSeconds(0.6f);
                foreach (var (name, feet) in views)
                {
                    LookAtFrom(new Pose(feet, Quaternion.LookRotation(Flat(target - feet))), target);
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot($"{name}_{label}");
                }
                undo?.Invoke();
                yield return null;
            }
            yield return GrateShots();
            Log("stripes: done");
        }

        /// <summary>
        /// Round two: the stripes were an open vent grate's louvres in a ceiling lamp's light. Along the line from a lamp
        /// through an open grate, the grille's shadow as the game has it (kept: the bands are a real shadow) and without it.
        /// </summary>
        IEnumerator GrateShots()
        {
            var l = ActiveLevel.Layout;
            var lamps = RoomLight.All.Where(r => r != null && r.Output.maxColorComponent > 0.01f).ToList();
            VentGrate grate = null;
            RoomLight lamp = null;
            foreach (var g in Interactable.All.OfType<VentGrate>())
            {
                if (g == null || !g.Open || g.Lid == null) continue;
                lamp = lamps.Where(r => Mathf.Abs(r.transform.position.y - g.transform.position.y) < 1f && Flat(r.transform.position - g.transform.position).magnitude is > 0.8f and < 3f).OrderBy(r => (r.transform.position - g.transform.position).sqrMagnitude).FirstOrDefault();
                if (lamp != null) { grate = g; break; }
            }
            if (grate == null) { Log("stripes: no open grate by a burning lamp in this house"); yield break; }
            var d = Flat(grate.transform.position - lamp.transform.position).normalized;
            float floor = grate.transform.position.y - LevelMetrics.WallHeight;
            var feet = lamp.transform.position - d * 1.2f;
            feet.y = floor + 0.05f;
            var target = grate.transform.position + d * 3f;
            target.y = floor + 1.6f;
            Log($"stripes: grate {grate.Index} at {grate.transform.position:0.0}, lamp {Vector3.Distance(lamp.transform.position, grate.transform.position):0.0} m from it");
            LookAtFrom(new Pose(feet, Quaternion.LookRotation(Flat(target - feet))), target);
            yield return new WaitForSeconds(2f);
            // (kept as the game has it — the grille's shadow is wanted, 2026-11-29 — and once without it, to compare)
            var parts = grate.Lid.GetComponentsInChildren<MeshRenderer>(true);
            var modes = parts.Select(r => r.shadowCastingMode).ToArray();
            yield return Shot("grate_now");
            foreach (var r in parts) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            yield return new WaitForSeconds(0.6f);
            yield return Shot("grate_no_shadow");
            for (int i = 0; i < parts.Length; i++) if (parts[i] != null) parts[i].shadowCastingMode = modes[i];
        }

        /// <summary>A ceiling lamp of the room at <paramref name="at"/> burns.</summary>
        internal static bool Lit(Vector3 at)
        {
            var l = ActiveLevel.Layout;
            var room = l.RoomAt(at + Vector3.up * 0.3f);
            return room != null && RoomLight.All.Any(r => r != null && r.Output.maxColorComponent > 0.01f && l.RoomAt(r.transform.position + Vector3.down * 0.8f) == room);
        }

        /// <summary>The variants of the "stripes" scenario: a name and what to change near <paramref name="at"/> (returns how to put it back).</summary>
        static IEnumerable<(string, System.Func<System.Action>)> StripeVariants(Vector3 at)
        {
            List<Light> Near(System.Func<Light, bool> which) => Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                .Where(x => x.isActiveAndEnabled && x.type != LightType.Directional && x.shadows != LightShadows.None && (x.transform.position - at).sqrMagnitude < 15f * 15f && which(x)).ToList();
            System.Func<System.Action> Change(System.Func<Light, bool> which, System.Action<Light> change) => () =>
            {
                var lights = Near(which);
                var was = lights.Select(x => (x, x.shadows, x.shadowBias, x.shadowNormalBias)).ToList();
                var tiers = lights.Select(x => x.GetComponent<UniversalAdditionalLightData>()).Where(d => d != null).Select(d => (d, d.additionalLightsShadowResolutionTier, d.softShadowQuality)).ToList();
                foreach (var x in lights) change(x);
                Debug.Log($"[AUTOTEST stripes] changed {lights.Count} lights");
                return () =>
                {
                    foreach (var (x, s, b, n) in was) if (x != null) { x.shadows = s; x.shadowBias = b; x.shadowNormalBias = n; }
                    foreach (var (d, tier, q) in tiers) if (d != null) { d.additionalLightsShadowResolutionTier = tier; d.softShadowQuality = q; }
                };
            };
            bool Point(Light x) => x.type == LightType.Point;
            bool Spot(Light x) => x.type == LightType.Spot;
            bool Any(Light x) => true;
            void Tier(Light x, int tier) { var d = x.GetComponent<UniversalAdditionalLightData>(); if (d != null) d.additionalLightsShadowResolutionTier = tier; }
            yield return ("0_now", () => null);
            yield return ("1_point_noshadow", Change(Point, x => x.shadows = LightShadows.None));
            yield return ("2_spot_noshadow", Change(Spot, x => x.shadows = LightShadows.None));
            yield return ("3_point_bias06", Change(Point, x => x.shadowBias = 0.6f));
            yield return ("4_point_bias15", Change(Point, x => x.shadowBias = 1.5f));
            yield return ("5_spot_bias", Change(Spot, x => { x.shadowBias = 0.2f; x.shadowNormalBias = 0.6f; }));
            yield return ("6_maps_high", Change(Any, x => Tier(x, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh)));
            yield return ("7_hard", Change(Any, x => x.shadows = LightShadows.Hard));
        }
    }
}
