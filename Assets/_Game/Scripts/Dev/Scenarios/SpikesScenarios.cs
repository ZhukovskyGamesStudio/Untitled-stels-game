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
            using var profile = new PerfProfile(markers: !System.Environment.GetCommandLineArgs().Contains("-nomarkers")) { SpikeMs = 18f }; // (70 → 50 fps is felt: 33 ms missed it)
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
            Log($"spikes: events {Stealth.Level.FrameEvents.Totals()}");
            Log($"spikes: {profile.Spikes.Count} frames over {profile.SpikeMs:0} ms");
            foreach (var s in profile.Spikes) Log("spike " + s);
            foreach (var line in profile.Top(25)) Log("spikes top: " + line);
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
