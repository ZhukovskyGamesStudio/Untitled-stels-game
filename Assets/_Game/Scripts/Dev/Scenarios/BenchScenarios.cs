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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): BenchScenario.
    /// </summary>
    public sealed class BenchScenarios : DevScenarioSet
    {
        internal BenchScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "bench" (the user's benchmark, 2026-11-30): in a few rooms of one house the player stands still, then
        /// turns the camera round, each three ways — every light off; the lights on, the rooms' reflection probes off; both on
        /// — 12 s a phase, every frame sampled (<see cref="PerfProfile"/>): each phase's spread and the markers of its long
        /// frames are logged. What a spike is made of, phase by phase. Rendering and perf only.
        /// </summary>
        /// <summary>
        /// How many things a frame really has (user, 2026-12-02: "dozens at most"): every renderer of the scene, those that
        /// may draw (on, active, not hidden by room culling), those of them in the camera's view, and those the engine drew
        /// last frame for any camera or shadow (<see cref="Renderer.isVisible"/>); and the split of the drawn ones by kind.
        /// </summary>
        void LogObjects(string tag)
        {
            var cam = Me != null && Me.Camera != null ? Me.Camera : Camera.main;
            if (cam == null) return;
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            int all = 0, on = 0, inView = 0, drawn = 0, drawnInView = 0, skinned = 0, merged = 0;
            var kinds = new Dictionary<string, int>();
            foreach (var r in Object.FindObjectsByType<Renderer>())
            {
                all++;
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) continue;
                on++;
                bool seen = GeometryUtility.TestPlanesAABB(planes, r.bounds);
                if (seen) inView++;
                if (!r.isVisible) continue;
                drawn++;
                if (!seen) continue;
                drawnInView++;
                if (r is SkinnedMeshRenderer) skinned++;
                if (r.name.StartsWith("Batch")) merged++;
                var t = r.transform;
                while (t.parent != null && t.parent.parent != null && t.parent.name != "LevelRoot") t = t.parent;
                string kind = t.name;
                int cut = kind.IndexOfAny("_ (0123456789".ToCharArray());
                if (cut > 0) kind = kind.Substring(0, cut);
                kinds[kind] = kinds.TryGetValue(kind, out int c) ? c + 1 : 1;
            }
            Log($"bench objects: {tag}: {all} renderers in the scene, {on} may draw, {inView} of them in the camera's view, {drawn} drawn last frame ({drawnInView} in view: {skinned} skinned, {merged} merged batches)");
            Log($"bench objects by kind: {string.Join(", ", kinds.OrderByDescending(k => k.Value).Take(20).Select(k => $"{k.Key} {k.Value}"))}");
            // the doors in view, by prefab: how many renderers each draws and how many draws that is (a renderer draws once per submesh)
            var doors = new Dictionary<string, (int doors, int renderers, int draws, int casters)>();
            foreach (var d in Object.FindObjectsByType<AutoDoor>())
            {
                int rs = 0, ds = 0, cs = 0;
                bool seen = false;
                foreach (var r in d.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.forceRenderingOff) continue;
                    rs++;
                    int subs = r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh != null ? f.sharedMesh.subMeshCount : 1;
                    ds += subs;
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) cs += subs;
                    seen |= GeometryUtility.TestPlanesAABB(planes, r.bounds);
                }
                if (!seen) continue;
                string kind = d.name;
                int cut = kind.IndexOfAny("_ (0123456789".ToCharArray());
                if (cut > 0) kind = kind.Substring(0, cut);
                var e = doors.TryGetValue(kind, out var had) ? had : default;
                doors[kind] = (e.doors + 1, e.renderers + rs, e.draws + ds, e.casters + cs);
            }
            Log($"bench doors in view: {string.Join(", ", doors.OrderByDescending(k => k.Value.renderers).Select(k => $"{k.Key} {k.Value.doors} doors: {k.Value.renderers} renderers, {k.Value.draws} draws, {k.Value.casters} shadow draws"))}");
        }

        internal IEnumerator BenchScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            Log($"bench: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}, shadow budget {(DevFlags.ShadowBudget > 0f ? DevFlags.ShadowBudget : LightBudget.Budget)}, texture size {GameSettings.TextureSize}");
            yield return new WaitForSeconds(10f); // (the entry banner, the house's pictures taken at load)
            var l = ActiveLevel.Layout;
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 12f;
            var rooms = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).Take(3).ToList();
            // and the biggest room two floors high, last (a workshop: many lamps a floor up — 2026-12-05)
            var tallRoom = l.Rooms.Where(r => r.Floor == 0 && r.Levels > 1).OrderByDescending(r => r.Area).FirstOrDefault();
            if (tallRoom != null) rooms.Add(tallRoom);
            // -perfoff plants (P39): without the potted plants — the 80-thousand-triangle scan, 47 in the hospital — what they cost
            if ((Arg("-perfoff") ?? "").Contains("plants"))
            {
                int hidden = 0;
                foreach (var r in Object.FindObjectsByType<Renderer>())
                    for (var t = r.transform; t != null; t = t.parent)
                        if (t.name == "Plant" || t.name.StartsWith("Plant(", System.StringComparison.Ordinal)) { r.enabled = false; hidden++; break; }
                Log($"bench: plants hidden ({hidden} renderers)");
            }
            using var profile = new PerfProfile { SpikeMs = 18f };
            var modes = new (string name, bool lights, bool probes)[] { ("lights off", false, false), ("lights on, probes off", true, false), ("lights on, probes on", true, true) };
            foreach (var r in rooms)
            {
                var b = r.Bounds;
                var far = new Vector3(b.xMax - 0.5f, r.Center.y + 1.2f, b.yMax - 0.5f);
                foreach (bool turning in new[] { false, true })
                    foreach (var (name, lights, probes) in modes)
                    {
                        Lights(lights);
                        DevFlags.NoRoomProbes = !probes;
                        LookFrom(r.Center, far);
                        yield return new WaitForSeconds(1.5f); // (settle: the change itself is not what is measured)
                        string tag = $"room {r.Id} {r.Type}, {(turning ? "turning" : "still")}, {name}";
                        profile.Begin();
                        profile.Tag = tag;
                        profile.Spikes.Clear();
                        for (float t = 0f; t < phase; t += Time.unscaledDeltaTime)
                        {
                            if (turning) Drive(Vector2.zero, look: new Vector2(3f, 0f));
                            profile.Sample();
                            yield return null;
                        }
                        Release();
                        if (!turning && lights && probes) LogObjects(tag);
                        Log($"bench: {tag}: {profile.Spread()}");
                        Log($"bench: {tag}: {profile.Summary()}; {profile.Counts()}");
                        foreach (var s in profile.Spikes.Take(6)) Log("bench spike " + s);
                    }
            }
            Lights(true);
            DevFlags.NoRoomProbes = false;
            foreach (var line in profile.Top(80)) Log("bench top: " + line);
        }

        readonly List<(Behaviour what, bool was)> m_BenchOff = new();

        /// <summary>Every light of the house off (and the room lamps' own scripts, which would light them again), or back as it was.</summary>
        internal void Lights(bool on)
        {
            if (on)
            {
                foreach (var (what, was) in m_BenchOff) if (what != null) what.enabled = was;
                m_BenchOff.Clear();
                DevFlags.NoEquipmentLights = false;
                return;
            }
            DevFlags.NoEquipmentLights = true; // (they switch themselves back on)
            foreach (var x in Object.FindObjectsByType<RoomLight>()) { m_BenchOff.Add((x, x.enabled)); x.enabled = false; }
            foreach (var x in Object.FindObjectsByType<Light>()) { m_BenchOff.Add((x, x.enabled)); x.enabled = false; }
        }
    }
}
