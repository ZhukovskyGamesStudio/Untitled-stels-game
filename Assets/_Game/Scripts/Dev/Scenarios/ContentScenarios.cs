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

using Object = UnityEngine.Object;
using Stealth.Game;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): ContentScenario.
    /// </summary>
    public sealed class ContentScenarios : DevScenarioSet
    {
        internal ContentScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "content" (P27 step 1): the content pipeline end to end in a player — the probe catalogue found
        /// among the registered content, its picture loaded on demand (asynchronously), then released and unloaded; the
        /// texture memory at each step. PASS / FAIL lines.
        /// </summary>
        internal IEnumerator ContentScenario()
        {
            yield return new WaitForSeconds(2f);
            var probe = GameContent.Root<ContentProbe>();
            if (probe == null) { Log($"content: FAIL — no probe catalogue ({GameContent.Problem})"); yield break; }
            Log($"content: probe found, picture {probe.Picture} status {probe.Picture.Status}");
            long Textures() { long sum = 0; foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>()) sum += Profiler.GetRuntimeMemorySizeLong(t); return sum / 1024; }
            long before = Textures();
            float t0 = Time.realtimeSinceStartup;
            _ = probe.Picture.LoadAsync();
            while (probe.Picture.Status == LoadableStatus.Loading) yield return null;
            var picture = probe.Picture.Target;
            if (probe.Picture.Status != LoadableStatus.Loaded || picture == null) { Log($"content: FAIL — the picture did not load ({probe.Picture.Status})"); yield break; }
            long loaded = Textures();
            Log($"content: PASS load — '{picture.name}' {picture.width}x{picture.height} {picture.format} in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms; textures {before} → {loaded} KB");
            probe.Picture.Release();
            yield return Resources.UnloadUnusedAssets(); // (only to measure: the release itself is what frees it)
            yield return null;
            long after = Textures();
            Log($"content: release — status {probe.Picture.Status}, textures {loaded} → {after} KB{(after < loaded ? " (freed: PASS)" : " (not freed)")}");
        }
    }
}
