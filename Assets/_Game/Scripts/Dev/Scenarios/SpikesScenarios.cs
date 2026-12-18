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
    /// The scenario "spikes": where the long frames come from as a player goes through a house. Room by room (the rooms
    /// in the order of a walk: each the nearest not yet seen), the player stands in its doorway side, then turns round
    /// slowly and walks across it, every frame sampled (<see cref="PerfProfile"/>): each frame over 33 ms is written down
    /// with the engine's and the scripts' markers that took the most in it, and the step it happened in (arrive, turn,
    /// walk). A development player gives the markers. Rendering and perf only.
    /// </summary>
    public sealed class SpikesScenarios : DevScenarioSet
    {
        internal SpikesScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// What each script's Update and LateUpdate cost (-mainmarkers, after the walk): the profiler has no marker per script
        /// method that a recorder can read (2026-12-18: the scripts' phases took 4.8 ms of a hospital frame, in one piece). So
        /// for some frames every enabled behaviour's method is called once more, type by type, under a stopwatch — from the
        /// player loop, right before the engine calls them: the measured call does the frame's work (what is done once a
        /// frame, a timer that has come) and the engine's own call after it finds it done. The engine's cost of making each
        /// call is not in the numbers (see the calls a frame). The game runs its scripts twice meanwhile, so nothing is
        /// measured after this.
        /// </summary>
        IEnumerator ScriptTimes()
        {
            const int Frames = 120, WarmUp = 5;
            const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            string[] names = { "Update", "LateUpdate" };
            var groups = new Dictionary<(Type type, string name), List<(MonoBehaviour b, Action call)>>();
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                foreach (var name in names)
                {
                    // (as the engine finds it: the most derived class that declares it, private ones too)
                    MethodInfo m = null;
                    for (var t = b.GetType(); t != null && t != typeof(MonoBehaviour) && m == null; t = t.BaseType)
                        m = t.GetMethod(name, Declared, null, Type.EmptyTypes, null);
                    if (m == null || m.ReturnType != typeof(void) || m.IsAbstract || m.ContainsGenericParameters) continue;
                    var key = (b.GetType(), name);
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<(MonoBehaviour, Action)>();
                    try { list.Add((b, (Action)Delegate.CreateDelegate(typeof(Action), b, m))); }
                    catch (Exception e) { Log($"spikes script: {key.Item1.Name}.{name} cannot be called ({e.GetType().Name})"); }
                }
            var ticks = groups.Keys.ToDictionary(k => k, _ => 0L);
            var calls = groups.Keys.ToDictionary(k => k, _ => 0L);
            var steps = names.ToDictionary(n => n, _ => 0);
            var failed = new HashSet<(Type, string)>();
            var live = new List<Action>();
            var watch = new System.Diagnostics.Stopwatch();
            bool on = true;
            void Step(string phase)
            {
                if (!on) return;
                bool counted = ++steps[phase] > WarmUp;
                foreach (var kv in groups)
                {
                    var key = kv.Key;
                    if (key.name != phase || failed.Contains(key)) continue;
                    live.Clear();
                    foreach (var (b, call) in kv.Value)
                        if (b != null && b.isActiveAndEnabled) live.Add(call);
                    watch.Restart();
                    try
                    {
                        foreach (var call in live) call();
                    }
                    catch (Exception e)
                    {
                        failed.Add(key);
                        Debug.Log($"[AUTOTEST spikes] spikes script: {key.type.Name}.{key.name} failed ({e.GetType().Name}), left out");
                        continue;
                    }
                    watch.Stop();
                    if (!counted) continue;
                    ticks[key] += watch.ElapsedTicks;
                    calls[key] += live.Count;
                }
            }
            var was = UnityEngine.LowLevel.PlayerLoop.GetCurrentPlayerLoop();
            var loop = was;
            bool placed = PlaceBefore(ref loop, typeof(UnityEngine.PlayerLoop.Update), typeof(UnityEngine.PlayerLoop.Update.ScriptRunBehaviourUpdate), () => Step("Update"));
            placed &= PlaceBefore(ref loop, typeof(UnityEngine.PlayerLoop.PreLateUpdate), typeof(UnityEngine.PlayerLoop.PreLateUpdate.ScriptRunBehaviourLateUpdate), () => Step("LateUpdate"));
            if (!placed) { Log("spikes scripts: the player loop has no script phases to step in before, not measured"); yield break; }
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(loop);
            for (int f = 0; f < Frames + WarmUp + 1; f++)
            {
                Drive(Vector2.zero, look: new Vector2(4f, 0f));
                yield return null;
            }
            on = false;
            UnityEngine.LowLevel.PlayerLoop.SetPlayerLoop(was);
            Release();
            double Ms(long t, string phase) => t * 1000.0 / System.Diagnostics.Stopwatch.Frequency / Mathf.Max(1, steps[phase] - WarmUp);
            foreach (var name in names)
            {
                var of = ticks.Keys.Where(k => k.name == name && !failed.Contains(k)).ToList();
                int frames = Mathf.Max(1, steps[name] - WarmUp);
                Log($"spikes scripts: {name} {Ms(of.Sum(k => ticks[k]), name):0.00} ms a frame over {frames} frames, {of.Sum(k => calls[k]) / frames} calls a frame of {of.Count(k => calls[k] > 0)} types (the engine's cost of each call not counted)");
            }
            foreach (var key in ticks.Keys.Where(k => !failed.Contains(k)).OrderByDescending(k => Ms(ticks[k], k.name)).Take(60))
                Log($"spikes script: {Ms(ticks[key], key.name):0.000} ms  {key.type.FullName}.{key.name}  x{calls[key] / (float)Mathf.Max(1, steps[key.name] - WarmUp):0}");
        }

        /// <summary>Puts a step into the player loop right before one of its systems; false when the loop has no such system.</summary>
        static bool PlaceBefore(ref UnityEngine.LowLevel.PlayerLoopSystem loop, Type phase, Type system, UnityEngine.LowLevel.PlayerLoopSystem.UpdateFunction step)
        {
            if (loop.subSystemList == null) return false;
            var phases = (UnityEngine.LowLevel.PlayerLoopSystem[])loop.subSystemList.Clone();
            bool placed = false;
            for (int i = 0; i < phases.Length && !placed; i++)
            {
                if (phases[i].type != phase || phases[i].subSystemList == null) continue;
                var systems = new List<UnityEngine.LowLevel.PlayerLoopSystem>(phases[i].subSystemList);
                int at = systems.FindIndex(s => s.type == system);
                if (at < 0) continue;
                systems.Insert(at, new UnityEngine.LowLevel.PlayerLoopSystem { type = typeof(SpikesScenarios), updateDelegate = step });
                phases[i].subSystemList = systems.ToArray();
                placed = true;
            }
            loop.subSystemList = phases;
            return placed;
        }

        internal IEnumerator SpikesScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            GameSettings.ShowFps = true;
            // -texsize Quarter: the walk at another texture size (put back at the end: the player's own setting)
            var texWas = GameSettings.TextureSize;
            if (System.Enum.TryParse<TextureSize>(Arg("-texsize") ?? "", true, out var texSize)) GameSettings.TextureSize = texSize;
            // -perfoff probes,shadows,moon: the walk without the rooms' reflection pictures, the lamps' or the moon's shadow maps (what each costs)
            var off = Arg("-perfoff") ?? "";
            DevFlags.NoRoomProbes = off.Contains("probes");
            DevFlags.NoLampShadows = off.Contains("shadows");
            DevFlags.LiveStillLamps = off.Contains("still"); // (the standing lamps draw their static shadows themselves, as before the cache took them)
            if (off.Length > 0) Log($"spikes: off — {off}");
            Log($"spikes: texture size {GameSettings.TextureSize}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsMemorySize} MB");
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            var l = ActiveLevel.Layout;
            yield return new WaitForSeconds(8f); // (the entry banner, the first frames of the house)
            // (-perfoff moon: its shadow map is drawn anew every frame, also deep in the house)
            if (off.Contains("moon"))
                foreach (var light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (light.type == LightType.Directional) light.shadows = LightShadows.None;
            // -nomarkers: the threads and the GPU alone, without the cost of reading every marker (the fairer number; no list of spikes' causes)
            // -mainmarkers: the list counts the main thread alone, takes every marker there is (scripts and the player loop's phases too) and is longer
            bool mainMarkers = System.Environment.GetCommandLineArgs().Contains("-mainmarkers");
            using var profile = new PerfProfile(markers: !System.Environment.GetCommandLineArgs().Contains("-nomarkers"), mainThread: mainMarkers) { SpikeMs = 18f }; // (70 → 50 fps is felt: 33 ms missed it)
            // the walk: from the lobby, each time the nearest room not yet visited (by its middle, the same floor first)
            var left = l.Rooms.Where(r => r.Area >= 6f && r.Levels == 1).ToList();
            var at = l.HatchPosition;
            int rooms = 0;
            float started = Time.realtimeSinceStartup;
            profile.Begin();
            Stealth.Level.FrameEvents.ClearTotals();
            while (left.Count > 0 && rooms < 30)
            {
                var r = left.OrderBy(x => (x.Center - at).sqrMagnitude + Mathf.Abs(x.Center.y - at.y) * 50f).First();
                left.Remove(r);
                rooms++;
                var (from, to) = FloorsScenarios.ViewAcross(l, r);
                profile.Tag = $"{rooms} {r.Type} arrive";
                LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to);
                for (int f = 0; f < 20; f++) { profile.Sample(); yield return null; }
                // turn round once (about 2 s), then walk towards the far side for 2 s
                profile.Tag = $"{rooms} {r.Type} turn";
                for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime)
                {
                    Drive(Vector2.zero, look: new Vector2(4f, 0f));
                    profile.Sample();
                    yield return null;
                }
                Release();
                LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to);
                profile.Tag = $"{rooms} {r.Type} walk";
                for (float t = 0f; t < 2f; t += Time.unscaledDeltaTime)
                {
                    Drive(new Vector2(0f, 1f), look: new Vector2(Mathf.Sin(t * 3f) * 1.5f, 0f));
                    profile.Sample();
                    yield return null;
                }
                Release();
                at = r.Center;
            }
            Log($"spikes: {rooms} rooms in {Time.realtimeSinceStartup - started:0} s; {profile.Summary()}");
            Log($"spikes: {profile.Spread()}");
            Log($"spikes: {profile.Counts()}");
            Log($"spikes: events {Stealth.Level.FrameEvents.Totals()}");
            Log($"spikes: {profile.Spikes.Count} frames over {profile.SpikeMs:0} ms");
            foreach (var s in profile.Spikes) Log("spike " + s);
            if (mainMarkers)
            {
                Log($"spikes: {profile.Recorded()}");
                foreach (var line in profile.Phases()) Log("spikes phase: " + line);
            }
            foreach (var line in profile.Top(mainMarkers ? 160 : 25)) Log("spikes top: " + line);
            if (mainMarkers) yield return ScriptTimes();
            // what fills the video memory: the textures loaded now, biggest first, and their sum by the first word of the name
            var textures = Resources.FindObjectsOfTypeAll<Texture>().Select(t => (t, mb: UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t) / 1048576f)).OrderByDescending(x => x.mb).ToList();
            Log($"spikes: {textures.Count} textures loaded, {textures.Sum(x => x.mb):0} MB");
            foreach (var (t, mb) in textures.Take(20)) Log($"spikes texture: {mb:0.0} MB {t.name} {t.width}x{t.height} {t.graphicsFormat}");
            foreach (var g in textures.GroupBy(x => x.t.name.Split('_', ' ')[0]).OrderByDescending(g => g.Sum(x => x.mb)).Take(15))
                Log($"spikes textures: {g.Sum(x => x.mb):0} MB in {g.Count()} named {g.Key}*");
            GameSettings.TextureSize = texWas;
        }
    }
}
