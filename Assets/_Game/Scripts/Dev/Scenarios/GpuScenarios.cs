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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): GpuScenario.
    /// </summary>
    public sealed class GpuScenarios : DevScenarioSet
    {
        internal GpuScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "gpu" (2026-12-04, step 2 of the frame plan: the lit house is bound by the graphics card): what each cut
        /// of the card's work buys, in one house, the same views. In the three biggest ground-floor rooms the player stands
        /// still looking along the room; each variant — softer lamp shadows, half-resolution SSAO, cheaper or no reflections,
        /// no normals passes, depth priming, the temporal upscalers (STP, DLSS, FSR 2) — is switched on, the views are measured
        /// (main, render thread, GPU) and the variant is switched back. "As now" runs first and last (drift). "-phase s" per
        /// view (4). Rendering and perf only; nothing is kept.
        /// </summary>
        internal IEnumerator GpuScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            Log($"gpu: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}");
            yield return new WaitForSeconds(10f);
            var l = ActiveLevel.Layout;
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 4f;
            var rooms = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).Take(3).ToList();
            var views = rooms.Select(r => (r.Center, new Vector3(r.Bounds.xMax - 0.5f, r.Center.y + 1.2f, r.Bounds.yMax - 0.5f))).ToList();
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var data = asset != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] as UniversalRendererData : null;
            ScriptableRendererFeature Feature(string name) => data != null ? data.rendererFeatures.FirstOrDefault(f => f != null && f.name == name) : null;
            var ssao = Feature("ScreenSpaceAmbientOcclusion");
            var ssr = Object.FindObjectsByType<Volume>().Select(v => v.sharedProfile).Where(pr => pr != null)
                .Select(pr => pr.TryGet<ScreenSpaceReflectionVolumeSettings>(out var s) ? s : null).FirstOrDefault(s => s != null);
            Log($"gpu: rooms {string.Join(", ", rooms.Select(r => $"{r.Id} {r.Type} {r.Area:0} m²"))}; ssao {(ssao != null ? "found" : "missing")}, ssr {(ssr != null ? "found" : "missing")}, depth priming {data?.depthPrimingMode}");
            DevFlags.PinnedPasses = true; // (the smoothing must not switch passes back while a variant runs)
            using var profile = new PerfProfile { SpikeMs = 30f };

            IEnumerator Measure(string name)
            {
                double gpu = 0, main = 0, render = 0;
                var parts = new List<string>();
                foreach (var (at, look) in views)
                {
                    LookFrom(at, look);
                    yield return new WaitForSeconds(1.5f);
                    profile.Begin();
                    for (float t = 0f; t < phase; t += Time.unscaledDeltaTime) { profile.Sample(); yield return null; }
                    parts.Add(profile.Summary());
                }
                Log($"gpu: [{name}] " + string.Join(" | ", parts.Select(s => s.Split(',').Take(3).Aggregate((a, b) => a + "," + b))));
            }

            // the variants: each switches itself on and returns how to switch back
            var variants = new List<(string name, Func<Action> on)>
            {
                ("as now", () => null),
                ("lamp soft shadows medium", () => Soft(SoftShadowQuality.Medium)),
                ("lamp soft shadows low", () => Soft(SoftShadowQuality.Low)),
                ("lamp shadows hard", () =>
                {
                    var changed = new List<Light>();
                    foreach (var x in Object.FindObjectsByType<Light>()) if (x.type != LightType.Directional && x.shadows == LightShadows.Soft) { changed.Add(x); x.shadows = LightShadows.Hard; }
                    return () => { foreach (var x in changed) if (x != null) x.shadows = LightShadows.Soft; };
                }),
                ("ssao half resolution", () => SsaoParam("Downsample", true)),
                ("ssao blur low", () => SsaoParam("BlurQuality", "Low")),
                ("ssao samples low", () => SsaoParam("SampleCount", "Low")),
                ("ssao off", () => Off(ssao)),
                ("ssr min smoothness 0.4", () => Param(ssr?.minimumSmoothness, 0.4f)),
                ("ssr box blur", () => Param(ssr?.roughnessFilter, ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.BoxBlur)),
                ("ssr bilinear upscale", () => Param(ssr?.upscalingMethod, ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilinear)),
                ("ssr off", () => Param(ssr?.mode, ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled)),
                ("screen bounce off", () => Off(Feature("ScreenBounce"))),
                ("normals passes off (ssao, ssr, bounce)", () =>
                {
                    var a = Off(ssao); var b = Off(Feature("ScreenBounce")); var c = Param(ssr?.mode, ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
                    return () => { a?.Invoke(); b?.Invoke(); c?.Invoke(); };
                }),
                ("depth priming forced", () =>
                {
                    if (data == null) return null;
                    var was = data.depthPrimingMode;
                    data.depthPrimingMode = DepthPrimingMode.Forced;
                    return () => data.depthPrimingMode = was;
                }),
                ("as now", () => null),
            };
            foreach (var (name, on) in variants)
            {
                Action undo = null;
                try { undo = on(); }
                catch (Exception e) { Log($"gpu: [{name}] could not be switched on: {e.Message}"); continue; }
                yield return Measure(name);
                undo?.Invoke();
                yield return null;
            }

            // the upscalers last: the pipeline is made again when scaling is switched on
            if (asset != null)
            {
                float scale = asset.renderScale;
                DevFlags.PinnedPicture = true; // (the smoothing setting must not put the scaling back while this runs)
                asset.scalingMode = ScalingMode.Upscaling;
                yield return null;
                yield return null;
                foreach (var (id, scaleOf, mode) in new (string, float, string)[]
                         {
                             ("nvidia.dlss4", 1f, "MaximumQuality"), ("nvidia.dlss4", 1f, "Balanced"),
                             ("nvidia.dlss4", 1f, "DLAA"), ("amd.fsr2", 1f, "Quality"),
                         })
                {
                    var pipe = RenderPipelineManager.currentPipeline as UniversalRenderPipeline;
                    if (pipe == null || !pipe.SetUpscaler(id)) { Log($"gpu: upscaler {id} not available (active: {pipe?.activeUpscalerName})"); continue; }
                    asset.renderScale = scaleOf;
                    string set = mode != null ? UpscalerMode(mode) : "";
                    yield return Measure($"{pipe.activeUpscalerName} {set} scale {scaleOf}");
                }
                asset.renderScale = scale;
                asset.scalingMode = ScalingMode.None;
                DevFlags.PinnedPicture = false;
                yield return null;
                yield return Measure("as now (after upscalers)");
            }
            DevFlags.PinnedPasses = false;
            Log("gpu: done");
        }

        internal static Action Soft(SoftShadowQuality q)
        {
            var changed = new List<(UniversalAdditionalLightData, SoftShadowQuality)>();
            foreach (var x in Object.FindObjectsByType<Light>())
                if (x.type != LightType.Directional && x.shadows != LightShadows.None && x.TryGetComponent<UniversalAdditionalLightData>(out var d))
                { changed.Add((d, d.softShadowQuality)); d.softShadowQuality = q; }
            return () => { foreach (var (d, was) in changed) if (d != null) d.softShadowQuality = was; };
        }

        static Action Off(ScriptableRendererFeature f)
        {
            if (f == null || !f.isActive) return null;
            f.SetActive(false);
            return () => f.SetActive(true);
        }

        static Action Param<T>(VolumeParameter<T> p, T value)
        {
            if (p == null) return null;
            bool was = p.overrideState;
            T old = p.value;
            p.Override(value);
            return () => { p.value = old; p.overrideState = was; };
        }

        /// <summary>
        /// One parameter of URP's SSAO, overridden in the scene's volume (Unity 7 reads SSAO from the volume stack, not from
        /// the renderer feature; the project's values live in the default profile, so an override here wins over them).
        /// <paramref name="value"/> is the enum's name or the bool.
        /// </summary>
        internal static Action SsaoParam(string field, object value)
        {
            var profile = Object.FindObjectsByType<Volume>().Where(v => v.isGlobal && v.sharedProfile != null).OrderByDescending(v => v.priority).Select(v => v.sharedProfile).FirstOrDefault();
            if (profile == null) return null;
            bool added = !profile.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var c);
            if (added) c = profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(false);
            c.active = true;
            var p = typeof(ScreenSpaceAmbientOcclusionVolumeOverride).GetField("m_" + field, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(c) as VolumeParameter;
            if (p == null) { if (added) profile.Remove<ScreenSpaceAmbientOcclusionVolumeOverride>(); return null; }
            var prop = p.GetType().GetProperty("value");
            object old = prop.GetValue(p);
            bool was = p.overrideState;
            prop.SetValue(p, value is string name ? (prop.PropertyType.IsEnum ? Enum.Parse(prop.PropertyType, name) : Convert.ChangeType(name, prop.PropertyType, System.Globalization.CultureInfo.InvariantCulture)) : value);
            p.overrideState = true;
            return () =>
            {
                prop.SetValue(p, old);
                p.overrideState = was;
                if (added) profile.Remove<ScreenSpaceAmbientOcclusionVolumeOverride>();
            };
        }

        /// <summary>The active upscaler's quality mode (DLSS / FSR 2 options, by the enum's name): what it was set to.</summary>
        static string UpscalerMode(string mode)
        {
            var upscaling = typeof(UniversalRenderPipeline).GetField("upscaling", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
            if (upscaling == null) return "(no upscaling)";
            var active = upscaling.GetType().GetProperty("activeUpscaler")?.GetValue(upscaling);
            var options = active != null ? upscaling.GetType().GetMethod("GetGlobalOptions")?.Invoke(upscaling, new[] { active }) : null;
            if (options == null) return "(no options)";
            var prop = options.GetType().GetProperties().FirstOrDefault(x => x.PropertyType.IsEnum && x.Name.EndsWith("QualityMode", StringComparison.Ordinal));
            if (prop == null) return "(no quality mode)";
            var names = Enum.GetNames(prop.PropertyType);
            string name = names.FirstOrDefault(n => n.Equals(mode, StringComparison.OrdinalIgnoreCase));
            if (name == null) return $"(no mode {mode}: {string.Join("/", names)})";
            prop.SetValue(options, Enum.Parse(prop.PropertyType, name));
            return name;
        }
    }
}
