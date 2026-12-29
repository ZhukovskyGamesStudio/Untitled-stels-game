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
                Log($"gpu: [{name}] " + string.Join(" | ", parts.Select(s => string.Join(", ", s.Split(", ").Take(3)))));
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
                ("ssao samples medium", () => SsaoParam("SampleCount", "Medium")),
                ("ssao off", () => Off(ssao)),
                ("ssr min smoothness 0.4", () => Param(ssr?.minimumSmoothness, 0.4f)),
                ("ssr box blur", () => Param(ssr?.roughnessFilter, ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.BoxBlur)),
                ("ssr bilinear upscale", () => Param(ssr?.upscalingMethod, ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilinear)),
                ("ssr off", () => Param(ssr?.mode, ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled)),
                ("contact shadows off", () => Off(Feature("ContactShadows"))),
                ("normals passes off (ssao, ssr, contact)", () =>
                {
                    var a = Off(ssao); var b = Off(Feature("ContactShadows")); var c = Param(ssr?.mode, ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled);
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

        /// <summary>What is drawn now (in sight of a camera or a shadow map), by the kind of thing under the level's root: its renderers and their triangles, once each.</summary>
        internal static Dictionary<string, (long tris, List<Renderer> all)> DrawnByKind()
        {
            var drawn = new Dictionary<string, (long tris, List<Renderer> all)>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                // (a lamp's shadow anchor is no picture, and a lamp without it loses its shadow map)
                if (!r.enabled || r.forceRenderingOff || !r.isVisible || r.name == StillLamps.AnchorName) continue;
                var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                long tris = 0;
                for (int i = 0; i < mesh.subMeshCount; i++) tris += mesh.GetIndexCount(i) / 3;
                string kind = KindOf(r);
                if (!drawn.TryGetValue(kind, out var was)) was = (0, new List<Renderer>());
                was.all.Add(r);
                drawn[kind] = (was.tris + tris, was.all);
            }
            return drawn;
        }

        /// <summary>
        /// The scenario "geometry": what the things in sight cost the card, their triangles and their pixels less those they
        /// uncover. In the ground floor's three biggest rooms and the biggest upstairs, the kinds of thing with the most
        /// triangles are hidden one at a time, several times each, every time held against the moments before and after: the slow
        /// drift that hides a cut of half a millisecond in "gpu" falls out. Live mirrors are off. Nothing is kept.
        /// </summary>
        internal IEnumerator GeometryScenario() => PairsScenario(null, "geometry");

        /// <summary>
        /// The scenario "passes": what each full-screen pass and each part of the surface shader costs the card
        /// (<see cref="FloorsScenarios.PerfToggles"/>, the outlines through walls as one, the temporal filter), switched off in
        /// turn the way "geometry" hides things, in the ground floor's biggest and third biggest room.
        /// </summary>
        internal IEnumerator PassesScenario() => PairsScenario(PassToggles, "passes", 0, 2);

        /// <summary>
        /// The scenario "seen": how much of a still frame goes into things that end with no pixel on screen, into things whose
        /// triangles are tiny there, and into the surfaces' shader (<see cref="SeenThings"/>): each switched off in turn the
        /// way "passes" does it, for the card and for both CPU threads. What it saves is the most a real cut could.
        /// </summary>
        internal IEnumerator SeenScenario() => PairsScenario(SeenToggles, "seen", 0, 1, 2, 3);

        /// <summary>The scenario "steps": what each step of the reflections costs, and the furniture's shade of the room's light.</summary>
        internal IEnumerator StepsScenario() => PairsScenario(StepToggles, "steps", 0, 2);

        /// <summary>
        /// The scenario "trials": changes that show in the picture, each timed the way "steps" does it and shot beside the
        /// picture as it is: the scans' coarser levels sooner, the last smoothing pass off.
        /// </summary>
        internal IEnumerator TrialsScenario()
        {
            Log($"trials: {SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsDeviceName}");
            m_ShootToggles = true;
            yield return PairsScenario(TrialToggles, "trials", 0, 1, 2, 3);
            m_ShootToggles = false;
        }

        /// <summary>Each toggle's picture is taken beside its timing.</summary>
        bool m_ShootToggles;

        static List<(string name, Func<Action> off)> TrialToggles()
        {
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var data = asset != null && asset.rendererDataList.Length > 0 ? asset.rendererDataList[0] as UniversalRendererData : null;
            Action Levels(float threshold)
            {
                float was = QualitySettings.meshLodThreshold;
                QualitySettings.meshLodThreshold = threshold;
                return () => QualitySettings.meshLodThreshold = was;
            }
            var all = new List<(string name, Func<Action> off)>
            {
                ("the last smoothing pass", () => Off(data != null ? data.rendererFeatures.FirstOrDefault(f => f != null && f.name == "ScreenFxaa") : null)),
                ("the scans' finest levels (twice sooner)", () => Levels(2f)),
                ("the scans' finest levels (four times sooner)", () => Levels(4f)),
            };
            Action Ao(params (string field, object value)[] set)
            {
                var back = set.Select(x => SsaoParam(x.field, x.value)).ToList();
                return () => { for (int i = back.Count - 1; i >= 0; i--) back[i]?.Invoke(); };
            }
            all.Add(("the occlusion's fine blur (compute with a box instead)", () => Ao(("UseComputeShader", true), ("SpatialFilter", "Box"))));
            all.Add(("the occlusion's fewer looks (four times as many: a saving reads as a loss)", () => Ao(("SampleCount", "Medium"))));
            all.Add(("the occlusion on the pixel shader (on compute)", () => Ao(("UseComputeShader", true))));
            all.Add(("the occlusion of one frame alone (compute with one way and three steps kept over frames)", () => Ao(("UseComputeShader", true), ("DirectionCount", 1), ("StepCount", 3), ("SpatialFilter", "Box"), ("TemporalFilter", true))));
            all.Add(("the occlusion of one frame (compute with two ways and three steps over frames)", () => Ao(("UseComputeShader", true), ("DirectionCount", 2), ("StepCount", 3), ("SpatialFilter", "Box"), ("TemporalFilter", true))));
            all.Add(("nothing (the noise)", () => null));
            return all;
        }

        static List<(string name, Func<Action> off)> StepToggles()
        {
            var ssr = Object.FindObjectsByType<Volume>().Select(v => v.sharedProfile).Where(p => p != null)
                .Select(p => p.TryGet<ScreenSpaceReflectionVolumeSettings>(out var s) ? s : null).FirstOrDefault(s => s != null);
            // (only a value nothing sets every frame)
            static Action Global(string name, Vector4 to)
            {
                var was = Shader.GetGlobalVector(name);
                Shader.SetGlobalVector(name, to);
                return () => Shader.SetGlobalVector(name, was);
            }
            Action Untraced()
            {
                var a = Param(ssr?.minimumSmoothness, 1f);
                var b = Param(ssr?.smoothnessFadeStart, 1f);
                return () => { b?.Invoke(); a?.Invoke(); };
            }
            return new()
            {
                ("reflections", () => Param(ssr?.mode, ScreenSpaceReflectionVolumeSettings.ReflectionMode.Disabled)),
                ("a single reflected ray (their fixed steps stay)", Untraced),
                ("their blur by roughness", () => Param(ssr?.roughnessFilter, ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.Disabled)),
                ("their fine blur (a box instead)", () => Param(ssr?.roughnessFilter, ScreenSpaceReflectionVolumeSettings.RoughReflectionsQuality.BoxBlur)),
                ("their edge-keeping upscale (a plain one instead)", () => Param(ssr?.upscalingMethod, ScreenSpaceReflectionVolumeSettings.UpscalingMethod.Bilinear)),
                ("the furniture's shade of the room's light (walked by every pixel)", () => Global("_RoomHeightScale", Vector4.zero)),
                ("nothing (the noise)", () => null),
            };
        }

        /// <summary>What the "seen" scenario switches off in the view the eye has now.</summary>
        List<(string name, Func<Action> off)> SeenToggles()
        {
            var eye = SceneQuery.ViewCamera();
            if (eye == null) return new();
            var seen = new SeenThings(eye, true);
            if (seen.Failed)
            {
                Log("seen: the picture could not be read back");
                return new();
            }
            // (flat surfaces have no gloss, so their reflections go too: each is held against the reflections alone off)
            Func<Action> reflections = FloorsScenarios.PerfToggles().Where(t => t.Item1 == "ScreenSpaceReflection").Select(t => t.Item2).FirstOrDefault() ?? (() => null);
            Action FlatWithout(List<SeenThings.Thing> things)
            {
                var mirrors = reflections();
                var flat = SeenThings.Flat(things);
                return () => { flat(); mirrors?.Invoke(); };
            }
            string Count(List<SeenThings.Thing> things) => $"{things.Count} things, {things.Sum(t => t.Triangles) / 1000} k triangles, {100.0 * things.Sum(t => (long)t.Pixels) / ((long)eye.pixelWidth * eye.pixelHeight):0.0} % of the picture";
            var hidden = seen.Hidden;
            var tiny = seen.Tiny;
            Log($"seen: solid {Count(seen.All)}; hidden {Count(hidden)}; tiny {Count(tiny)}; every square of 2 x 2 pixels is shaded {seen.TimesShaded:0.00} times for the triangles in it");
            foreach (var kind in hidden.GroupBy(t => KindOf(t.Renderer)).OrderByDescending(g => g.Sum(t => t.Triangles)).Take(8))
                Log($"seen: hidden {kind.Key}: {Count(kind.ToList())}");
            foreach (var kind in tiny.GroupBy(t => KindOf(t.Renderer)).OrderByDescending(g => g.Sum(t => t.Triangles)).Take(8))
                Log($"seen: tiny {kind.Key}: {Count(kind.ToList())}");
            return new()
            {
                ("the hidden things", () => SeenThings.Hide(hidden)),
                ("the hidden city", () => SeenThings.Hide(hidden.Where(t => KindOf(t.Renderer) == "City").ToList())),
                ("the tiny things and their pixels", () => SeenThings.Hide(tiny)),
                ("reflections", reflections),
                ("reflections and the tiny things' shader", () => FlatWithout(tiny)),
                ("reflections and every seen thing's shader", () => FlatWithout(seen.Seen)),
                ("nothing (the noise)", () => null),
            };
        }

        /// <summary>The kind of thing under the level's root a renderer belongs to: its topmost parent's name less its number.</summary>
        static string KindOf(Renderer r)
        {
            var top = r.transform;
            while (top.parent != null && top.parent != ActiveLevel.Root.transform) top = top.parent;
            return r is SkinnedMeshRenderer ? "skinned" : System.Text.RegularExpressions.Regex.Replace(top.name, @"[_\-\d]+$|\(Clone\)", "");
        }

        /// <summary>What the "passes" scenario switches off: a name, and what switches it off and returns how to switch it back.</summary>
        static List<(string name, Func<Action> off)> PassToggles()
        {
            var all = FloorsScenarios.PerfToggles().Where(t => t.Item1 is not ("nothing" or "lamps" or "new pictures of the rooms' probes")
                && !t.Item1.StartsWith("room culling") && !t.Item1.StartsWith("robots")
                && t.Item1 is not ("ShadowCache" or "TaaDisocclusion" or "GasFog" or "WorldText")).ToList();
            static bool Outline(string name) => name.StartsWith("Mule") || name.StartsWith("Marked") || name.StartsWith("Haunt") || name == "FieldContours";
            var outlines = all.Where(t => Outline(t.Item1)).Select(t => t.Item2).ToList();
            all.RemoveAll(t => Outline(t.Item1));
            all.Add(("every outline through walls, haunting and field contours", () =>
            {
                var back = outlines.Select(o => o()).ToList();
                return () => { foreach (var b in back) b?.Invoke(); };
            }));
            all.Add(("temporal filter", () =>
            {
                var eye = SceneQuery.ViewCamera();
                var cam = eye != null ? eye.GetComponent<UniversalAdditionalCameraData>() : null;
                if (cam == null) return null;
                var was = cam.antialiasing;
                cam.antialiasing = AntialiasingMode.None;
                return () => cam.antialiasing = was;
            }));
            // (the other way round: what the game leaves out, put back — a saving reads as a loss here)
            all.Add(("the occlusion's reads of the depth's coarser copies (the full depth again)", () => SsaoParam("DepthSampling", "CameraDepth")));
            all.Add(("the gas marched for no view inside the house's box", () => GasPockets(1e6f)));
            all.Add(("the gas marched for every view (a pocket over the whole house)", () => GasPockets(-1e6f)));
            foreach (int level in new[] { -1, 0, 1, 3 }) // (2: their prefab's; -1: the engine picks)
                all.Add(($"the potted plants' own level of detail (level {level} instead)", () => PlantDetail(level)));
            all.Add(("nothing (the noise)", () => null));
            return all;
        }

        /// <summary>The gas pass's pockets of open air (OpenAir.Pockets) all over the whole house, from this height up.</summary>
        static Action GasPockets(float from)
        {
            int areas = Shader.PropertyToID("_GasPockets"), froms = Shader.PropertyToID("_GasPocketFrom");
            var (areasWere, fromsWere) = (Shader.GetGlobalVectorArray(areas), Shader.GetGlobalFloatArray(froms));
            if (areasWere == null || fromsWere == null) return null;
            Shader.SetGlobalVectorArray(areas, areasWere.Select(_ => new Vector4(-1e4f, -1e4f, 1e4f, 1e4f)).ToArray());
            Shader.SetGlobalFloatArray(froms, fromsWere.Select(_ => from).ToArray());
            return () =>
            {
                Shader.SetGlobalVectorArray(areas, areasWere);
                Shader.SetGlobalFloatArray(froms, fromsWere);
            };
        }

        /// <summary>The potted plants (scans of 80 thousand triangles) drawn at this level of detail (0 the finest, -1: as the engine picks).</summary>
        static Action PlantDetail(int level)
        {
            var was = Plants().Select(r => (r, r.forceMeshLod)).ToList();
            foreach (var (r, _) in was) r.forceMeshLod = (short)level;
            return () => { foreach (var (r, forced) in was) if (r != null) r.forceMeshLod = forced; };
        }

        static List<MeshRenderer> Plants() => Object.FindObjectsByType<MeshRenderer>()
            .Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null && f.sharedMesh.lodCount > 10 && f.sharedMesh.GetIndexCount(0, 0) + f.sharedMesh.GetIndexCount(f.sharedMesh.subMeshCount - 1, 0) > 200000).ToList();

        /// <summary>
        /// The scenario "plants": a few potted plants in lit rooms from a step, three steps and a room's width away, each at
        /// the finest level and the four after it: how coarse nobody sees (the level the scan's prefab is held at).
        /// </summary>
        internal IEnumerator PlantsScenario()
        {
            DevFlags.SkipGracePeriod = DevFlags.Peaceful = DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(12f);
            var plan = ActiveLevel.Layout.Plan;
            var all = Plants();
            Log($"plants: {all.Count} in the house, {all.Count(r => r.forceMeshLod >= 0)} held at a level");
            int done = 0;
            var rooms = new HashSet<int>();
            foreach (var plant in all)
            {
                var room = plan.RoomAt(plant.bounds.center);
                if (room == null || rooms.Contains(room.Id) || !RoomLight.All.Any(l => l != null && l.Output.maxColorComponent > 0.1f && plan.RoomAt(l.transform.position) == room)) continue;
                var at = plant.bounds.center;
                // (the way along which one can step back the farthest)
                Vector3 best = Vector3.zero;
                float far = 0f;
                for (int k = 0; k < 16; k++)
                {
                    var way = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.forward;
                    // (from the plant's middle; the plant's own collider does not count)
                    float free = 8f;
                    foreach (var hit in Physics.SphereCastAll(at, 0.12f, way, 8f, ~0, QueryTriggerInteraction.Ignore))
                        if (!hit.collider.bounds.Contains(at)) free = Mathf.Min(free, hit.distance);
                    if (free > far) { far = free; best = way; }
                }
                far -= 0.35f;
                if (far < 3f) continue;
                rooms.Add(room.Id);
                foreach (float off in new[] { 1.1f, 2.6f, Mathf.Min(far, 6f) })
                {
                    var foot = at + best * off;
                    if (plan.RoomAt(new Vector3(foot.x, room.Center.y + 0.3f, foot.z)) != room) continue;
                    LookFrom(new Vector3(foot.x, room.Center.y, foot.z), at);
                    yield return new WaitForSeconds(1.5f);
                    for (int level = 0; level <= 4; level++)
                    {
                        var back = PlantDetail(level);
                        yield return new WaitForSeconds(0.7f);
                        yield return Shot($"r{room.Id}_{off:0.0}m_lod{level}");
                        back();
                    }
                }
                if (++done >= 3) break;
            }
            Log($"plants: done, {done} plants shot");
        }

        /// <summary>The frames of "geometry" (no toggles: the kinds of thing), "passes" and "seen": pairs of moments, with and without. <paramref name="which"/> of the four rooms (none: all).</summary>
        IEnumerator PairsScenario(Func<List<(string name, Func<Action> off)>> toggles, string title, params int[] which)
        {
            bool passes = toggles != null;
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(12f);
            var big = ActiveLevel.Layout.Rooms.Where(r => r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).ToList();
            var rooms = big.Where(r => r.Floor == 0).Take(3).Concat(big.Where(r => r.Floor == 1).Take(1)).ToList();
            foreach (var mirror in Object.FindObjectsByType<LiveMirror>()) // (a hidden glass would save a whole second view)
            {
                mirror.enabled = false;
                if (mirror.Mirror != null) mirror.Mirror.enabled = false;
            }
            var timing = new FrameTiming[1];
            double mean = 0, mainMean = 0, renderMean = 0;
            // (every reading and when it was taken: the card changes its clock as it likes, and nvidia-smi logs it beside the run)
            var cards = new List<string>();
            IEnumerator Card(float seconds)
            {
                yield return new WaitForSecondsRealtime(0.6f); // (the timings come a few frames late, the lamps' budget sorts five times a second)
                double gpu = 0, main = 0, render = 0;
                int n = 0;
                for (float end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0) { gpu += timing[0].gpuFrameTime; main += timing[0].cpuMainThreadFrameTime; render += timing[0].cpuRenderThreadFrameTime; n++; }
                    yield return null;
                }
                mean = n > 0 ? gpu / n : double.NaN;
                mainMean = n > 0 ? main / n : double.NaN;
                renderMean = n > 0 ? render / n : double.NaN;
                cards.Add($"{DateTime.Now.AddSeconds(-seconds / 2):HH:mm:ss.fff}={mean.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)}");
            }
            // (the middle difference and each time's)
            var saved = new List<double>();
            var savedMain = new List<double>();
            var savedRender = new List<double>();
            long left = 0;
            Unity.Profiling.ProfilerRecorder triangles = default;
            IEnumerator Pairs(int times, Func<Action> off)
            {
                saved.Clear();
                savedMain.Clear();
                savedRender.Clear();
                cards.Clear();
                yield return Card(0.8f);
                for (int k = 0; k < times; k++)
                {
                    double before = mean, mainBefore = mainMean, renderBefore = renderMean;
                    var back = off();
                    if (back == null && k == 0) Log($"{title}: the next has nothing to switch off");
                    yield return Card(0.8f);
                    left = triangles.LastValue;
                    double without = mean, mainWithout = mainMean, renderWithout = renderMean;
                    back?.Invoke();
                    yield return Card(0.8f);
                    saved.Add((before + mean) / 2 - without);
                    savedMain.Add((mainBefore + mainMean) / 2 - mainWithout);
                    savedRender.Add((renderBefore + renderMean) / 2 - renderWithout);
                }
            }
            static double Middle(List<double> all) => all.OrderBy(x => x).ElementAt(all.Count / 2);
            string Saved() => $"{Middle(saved):0.00} ms less ({string.Join(" ", saved.Select(x => x.ToString("0.00")))}); main thread {Middle(savedMain):0.00}, render thread {Middle(savedRender):0.00} less";
            if (which.Length > 0)
                rooms = rooms.Where((_, i) => which.Contains(i)).ToList();
            triangles = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Triangles Count");
            foreach (var r in rooms)
            {
                LookFrom(r.Center, new Vector3(r.Bounds.xMax - 0.5f, r.Center.y + 1.2f, r.Bounds.yMax - 0.5f));
                yield return new WaitForSeconds(3f);
                DevFlags.PinnedPasses = DevFlags.PinnedPicture = passes; // (the passes this room needs, held so while one is off)
                yield return Card(1.5f);
                var drawn = DrawnByKind().OrderByDescending(kv => kv.Value.tris).ToList();
                Log($"geometry: room {r.Id} {r.Type} floor {r.Floor}: gpu {mean:0.00} ms, main thread {mainMean:0.00}, render thread {renderMean:0.00}, {triangles.LastValue / 1000} k triangles in all passes, city {(RoomCulling.CityShown ? "drawn" : "not drawn")}, furniture shadow meshes the moon leaves out: {PropBatches.SkyShadows.unseen} of {PropBatches.SkyShadows.all}; once each: " +
                    string.Join(", ", drawn.Take(14).Select(kv => $"{kv.Key} {kv.Value.tris / 1000} k in {kv.Value.all.Count}")));
                if (passes)
                    foreach (var (name, off) in toggles())
                    {
                        yield return Pairs(7, off);
                        Log($"{title}: room {r.Id} without {name}: {Saved()}; cards {string.Join(" ", cards)}");
                        if (!m_ShootToggles) continue;
                        var back = off();
                        yield return new WaitForSeconds(1f); // (the temporal filter settles)
                        yield return Shot($"room{r.Id}_{string.Concat(name.TakeWhile(ch => ch != '(').Where(ch => char.IsLetterOrDigit(ch) || ch == ' ')).Trim().Replace(' ', '_')}_{name.Length}");
                        yield return new WaitForSeconds(0.5f);
                        back?.Invoke();
                    }
                else
                    foreach (var (kind, (tris, all)) in drawn.Where((kv, i) => i < 6 || kv.Key == "skinned"))
                    {
                        void Show(bool on) { foreach (var x in all) if (x != null) x.enabled = on; }
                        yield return Pairs(5, () => { Show(false); return () => Show(true); });
                        Log($"geometry: room {r.Id} without {kind} ({tris / 1000} k), its triangles and pixels: {Saved()}, {left / 1000} k triangles left; cards {string.Join(" ", cards)}");
                    }
                DevFlags.PinnedPasses = DevFlags.PinnedPicture = false;
            }
            triangles.Dispose();
            Log("geometry: done");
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
