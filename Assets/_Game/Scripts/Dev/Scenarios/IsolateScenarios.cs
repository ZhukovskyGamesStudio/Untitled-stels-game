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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): IsolateScenario.
    /// </summary>
    public sealed class IsolateScenarios : DevScenarioSet
    {
        internal IsolateScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "isolate" (user, 2026-12-02: "a lone door should take 1–2 ms to prepare"): what a frame costs as the
        /// scene is put back piece by piece — nothing drawn; one clinic door; the door and one shadowed lamp; the room it is
        /// in; the whole house with every light off; the whole house lit. Each phase logs the main thread, render thread and
        /// GPU, the renderer's counters and its own top markers; in a development player it also writes a profiler capture
        /// of a few hundred frames (Logs/profile/&lt;phase&gt;.raw, read by the editor's ProfileReport). Rendering and perf only.
        /// Two last phases measure the floor under "nothing" (user, 2026-12-03): the game stopped — every component off but the
        /// camera's and the network's, physics not stepped — with the pipeline's passes still on; then a bare camera — its
        /// renderer features, post-processing, shadows, smoothing and depth/colour copies off too: what Unity alone costs.
        /// The game is not put back after them: they come last.
        /// </summary>
        internal IEnumerator IsolateScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            Log($"isolate: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}, development {Debug.isDebugBuild}");
            yield return new WaitForSeconds(10f); // (the entry banner, the house's pictures taken at load)
            var l = ActiveLevel.Layout;
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 10f;
            var room = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log("isolate: no room"); yield break; }
            var doors = Object.FindObjectsByType<AutoDoor>().Where(d => d.name.Contains("Clinic") || d.name.Contains("Door")).ToList();
            var door = doors.OrderBy(d => Vector3.Distance(d.transform.position, room.Center)).FirstOrDefault();
            if (door == null) { Log("isolate: no door"); yield break; }
            var dp = door.transform.position;
            var side = Vector3.Dot(room.Center - dp, door.transform.forward) >= 0f ? door.transform.forward : -door.transform.forward;
            var stand = dp + Flat(side).normalized * 2.5f;
            stand.y = dp.y;
            LookFrom(stand, dp + Vector3.up * 1.1f);
            Log($"isolate: room {room.Id} {room.Type}, door {door.name} at {dp}");

            // what was on, to put back as it was
            var renderers = Object.FindObjectsByType<Renderer>().Where(r => r.enabled).ToList();
            var lights = Object.FindObjectsByType<Light>().Where(x => x.enabled).ToList();
            var lamps = Object.FindObjectsByType<RoomLight>().Where(x => x.enabled).ToList();
            var doorParts = new HashSet<Renderer>(door.GetComponentsInChildren<Renderer>().Where(r => r.enabled));
            var b = room.Bounds;
            var inRoom = new Bounds(new Vector3(b.center.x, room.Center.y + 1.5f, b.center.y), new Vector3(b.width + 0.6f, 3.4f, b.height + 0.6f));
            var roomParts = new HashSet<Renderer>(renderers.Where(r => inRoom.Intersects(r.bounds) && r.bounds.size.magnitude < 40f));
            var lamp = lights.Where(x => x.type != LightType.Directional && x.shadows != LightShadows.None)
                .OrderBy(x => Vector3.Distance(x.transform.position, dp)).FirstOrDefault();
            Log($"isolate: {renderers.Count} renderers on, door {doorParts.Count}, room {roomParts.Count}, lights {lights.Count}, lamp {(lamp != null ? lamp.name : "none")}");

            void Show(System.Func<Renderer, bool> which)
            {
                foreach (var r in renderers) if (r != null) r.enabled = which(r);
            }
            void Lit(System.Func<Light, bool> which)
            {
                foreach (var x in lamps) if (x != null) x.enabled = false; // (they would light their lamps again)
                foreach (var x in lights) if (x != null) x.enabled = which(x);
            }

            bool frozen = false;
            // (the player's camera: the one drawing to the screen — it is not tagged MainCamera, Camera.main is null)
            var view = Object.FindObjectsByType<Camera>().Where(c => c.enabled && c.targetTexture == null).OrderByDescending(c => c.depth).FirstOrDefault();
            void Freeze()
            {
                Show(_ => false);
                Lit(_ => false);
                var keep = view != null ? view.gameObject : null;
                int off = 0;
                foreach (var bh in Object.FindObjectsByType<Behaviour>())
                {
                    if (bh == null || !bh.enabled || bh == Auto || bh.gameObject == keep) continue;
                    string ns = bh.GetType().Namespace ?? "";
                    if (ns.StartsWith("Unity.Netcode") || ns.StartsWith("Steamworks")) continue; // (the session stays up)
                    bh.enabled = false;
                    off++;
                }
                Physics.simulationMode = SimulationMode.Script;
                frozen = true;
                Log($"isolate: game stopped: {off} components off, camera {(keep != null ? keep.name + " [" + string.Join(", ", keep.GetComponents<Behaviour>().Where(c => c != null && c.enabled).Select(c => c.GetType().Name)) + "]" : "none")}");
            }
            void Bare()
            {
                var cam = view;
                if (cam == null) { Log("isolate: bare: no camera"); return; }
                DevFlags.PinnedPicture = true; // (else the smoothing would put TAA back on the next frame)
                foreach (var bh in cam.GetComponents<Behaviour>())
                    if (bh != cam && bh is not UnityEngine.Rendering.Universal.UniversalAdditionalCameraData && bh.enabled) bh.enabled = false;
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data != null)
                {
                    data.renderPostProcessing = false;
                    data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
                    data.renderShadows = false;
                    data.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
                    data.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
                }
                cam.allowMSAA = false;
                var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
                var field = typeof(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset).GetField("m_RendererDataList",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var list = asset != null && field != null ? field.GetValue(asset) as UnityEngine.Rendering.Universal.ScriptableRendererData[] : null;
                var names = new List<string>();
                if (list != null)
                    foreach (var rd in list)
                        if (rd != null)
                            foreach (var f in rd.rendererFeatures)
                                if (f != null && f.isActive) { f.SetActive(false); names.Add(f.name); }
                Log($"isolate: bare camera: features off [{string.Join(", ", names)}]");
            }

            var phases = new (string name, System.Action set)[]
            {
                ("nothing", () => { Show(_ => false); Lit(_ => false); }),
                ("one door", () => { Show(doorParts.Contains); Lit(_ => false); }),
                ("one door, one lamp", () => { Show(doorParts.Contains); Lit(x => x == lamp); }),
                ("its room, one lamp", () => { Show(roomParts.Contains); Lit(x => x == lamp); }),
                ("whole house, lights off", () => { Show(_ => true); Lit(_ => false); }),
                ("whole house, lights on", () => { Show(_ => true); Lit(_ => true); foreach (var x in lamps) if (x != null) x.enabled = true; }),
                ("game stopped, nothing drawn", Freeze),
                ("bare camera", Bare),
            };
            string dir = Path.Combine(Application.dataPath, "..", "..", "..", "Logs", "profile");
            bool capture = Debug.isDebugBuild && Profiler.supported && Arg("-noprofile") == null;
            if (capture) Directory.CreateDirectory(dir);
            using var profile = new PerfProfile { SpikeMs = 30f };
            foreach (var (name, set) in phases)
            {
                set();
                if (!frozen) LookFrom(stand, dp + Vector3.up * 1.1f); // (stopped, the player's components are off: the camera stays)
                yield return new WaitForSeconds(2f); // (settle)
                profile.Begin();
                profile.ClearTop();
                profile.Tag = name;
                profile.Spikes.Clear();
                for (float t = 0f; t < phase; t += Time.unscaledDeltaTime)
                {
                    profile.Sample();
                    yield return null;
                }
                Log($"isolate: {name}: {profile.Spread()}");
                foreach (var m in Object.FindObjectsByType<UnityEngine.UI.RectMask2D>(FindObjectsInactive.Exclude))
                    if (m.isActiveAndEnabled)
                        Log($"isolate mask [{name}]: {MaskPath(m.transform)}: {m.GetComponentsInChildren<UnityEngine.UI.MaskableGraphic>(false).Length} graphics");
                Log($"isolate: {name}: {profile.Summary()}; {profile.Counts()}");
                foreach (var line in profile.Top(45)) Log($"isolate top [{name}]: {line}");
                if (name == "whole house, lights on") LogBlocks();
                if (capture)
                {
                    string file = Path.GetFullPath(Path.Combine(dir, name.Replace(", ", "_").Replace(' ', '_') + ".raw"));
                    Profiler.logFile = file;
                    Profiler.enableBinaryLog = true;
                    Profiler.enabled = true;
                    for (int i = 0; i < 300; i++) yield return null;
                    Profiler.enabled = false;
                    Profiler.enableBinaryLog = false;
                    Profiler.logFile = "";
                    Log($"isolate: {name}: profile {file}");
                }
            }
            if (frozen)
            {
                Physics.simulationMode = SimulationMode.FixedUpdate;
                Log("isolate: done (the game stays stopped)");
                yield break;
            }
            Show(_ => true);
            foreach (var x in lights) if (x != null) x.enabled = true;
            foreach (var x in lamps) if (x != null) x.enabled = true;
            Log("isolate: done");
        }

        /// <summary>
        /// The renderers drawn last frame that the SRP Batcher cannot take (2026-12-02: ~155 draws a frame went the slow way,
        /// ~0.7 ms main + 0.8 ms render thread): those with a property block, by the script that owns the block's object
        /// (nearest parent with a component of ours), and those whose material's shader is not batcher-compatible.
        /// </summary>
        void LogBlocks()
        {
            var byOwner = new Dictionary<string, int>();
            var byShader = new Dictionary<string, int>();
            int drawn = 0, blocked = 0, odd = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                if (!r.enabled || r.forceRenderingOff || !r.isVisible) continue;
                drawn++;
                if (r.HasPropertyBlock())
                {
                    blocked++;
                    string owner = "(none)";
                    for (var t = r.transform; t != null; t = t.parent)
                    {
                        var mb = t.GetComponents<MonoBehaviour>().FirstOrDefault(c => c != null && c.GetType().Namespace != null && c.GetType().Namespace.StartsWith("Stealth"));
                        if (mb != null) { owner = mb.GetType().Name; break; }
                    }
                    byOwner[owner] = byOwner.TryGetValue(owner, out int c) ? c + 1 : 1;
                }
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null) continue;
                    if (m.shader.name.StartsWith("Stealth/Surface") || m.shader.name.StartsWith("Universal Render Pipeline/Lit")) continue;
                    odd++;
                    byShader[m.shader.name] = byShader.TryGetValue(m.shader.name, out int c) ? c + 1 : 1;
                }
            }
            Log($"isolate blocks: {drawn} renderers drawn, {blocked} with a property block: {string.Join(", ", byOwner.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value}"))}");
            // the room lamps' glowing parts as the style dressed them: which shader, and whether it glows by emission
            var lampLooks = new Dictionary<string, int>();
            foreach (var lamp in RoomLight.All)
            {
                if (lamp == null) continue;
                void Add(string part, Renderer r)
                {
                    if (r == null || r.sharedMaterial == null) return;
                    var m = r.sharedMaterial;
                    string k = $"{part}: {m.name} / {m.shader.name}{(m.IsKeywordEnabled("_EMISSION") ? " +emission" : "")}{(r.enabled ? "" : " (hidden)")}";
                    lampLooks[k] = lampLooks.TryGetValue(k, out int c) ? c + 1 : 1;
                }
                if (lamp.Panels != null) foreach (var p in lamp.Panels) Add("panel", p);
                if (lamp.Cores != null) foreach (var p in lamp.Cores) Add("core", p);
                Add("halo", lamp.Halo);
            }
            Log($"isolate lamps: {string.Join("; ", lampLooks.OrderByDescending(k => k.Value).Select(k => $"{k.Key} ×{k.Value}"))}");
            Log($"isolate shaders: {odd} materials on other shaders: {string.Join(", ", byShader.OrderByDescending(k => k.Value).Take(20).Select(k => $"{k.Key} {k.Value}"))}");
        }

        // (dev: which UI masks are live — ClipperRegistry.Cull cost 0.74 ms in every phase, 2026-12-04)
        static string MaskPath(Transform x) { var s = x.name; while (x.parent != null) { x = x.parent; s = x.name + "/" + s; } return s; }
    }
}
