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
    /// The scenario "cacheredraw": what one redraw of the lamps' cached shadows costs (2026-12-04, the hitches on Unity 7).
    /// In each of a few rooms, standing still: the frame as it is, then the cache told everything moved
    /// (<see cref="ShadowCache.Invalidate"/>) so every cached face is drawn anew next frame — the frames after that are
    /// written down with what happened in them (<see cref="FrameEvents"/>). Rendering only.
    /// </summary>
    public sealed class CacheRedrawScenarios : DevScenarioSet
    {
        internal CacheRedrawScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator CacheRedrawScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var l = ActiveLevel.Layout;
            Log($"cacheredraw: {Application.unityVersion}, cache {(ShadowCache.Enabled ? "on" : "off")}, {Screen.width}x{Screen.height}");
            yield return new WaitForSeconds(8f);
            var rooms = l.Rooms.Where(r => r.Area >= 12f && r.Levels == 1)
                .OrderBy(r => (r.Center - l.HatchPosition).sqrMagnitude + Mathf.Abs(r.Center.y - l.HatchPosition.y) * 50f).Take(4).ToList();
            var dts = new float[8];
            foreach (var r in rooms)
            {
                var (from, to) = FloorsScenarios.ViewAcross(l, r);
                LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to);
                yield return new WaitForSeconds(3f);
                float sum = 0f;
                int n = 0;
                for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime) { yield return null; sum += Time.unscaledDeltaTime * 1000f; n++; }
                Log($"cacheredraw: {r.Type} {r.Id} steady {sum / Mathf.Max(1, n):0.0} ms");
                for (int k = 0; k < 5; k++)
                {
                    FrameEvents.ClearTotals();
                    ShadowCache.Invalidate();
                    for (int f = 0; f < dts.Length; f++) { yield return null; dts[f] = Time.unscaledDeltaTime * 1000f; }
                    Log($"cacheredraw: {r.Type} {r.Id} redraw {k}: frames {string.Join(" ", dts.Select(x => x.ToString("0.0")))} ms; {FrameEvents.Totals()}");
                    yield return new WaitForSeconds(0.7f);
                }
            }
            Log("cacheredraw: done");
        }
    }
}
