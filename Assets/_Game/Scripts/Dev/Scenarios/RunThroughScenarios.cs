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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): RunThroughScenario.
    /// </summary>
    public sealed class RunThroughScenarios : DevScenarioSet
    {
        internal RunThroughScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "runthrough": the player runs through the house along the navmesh, room after room never seen before (the
        /// spikes on coming into new rooms, 2026-11-30), four times — everything on; the rooms' probes off; every light off;
        /// the room culling off — each time through rooms of its own, every frame sampled (<see cref="PerfProfile"/>). Which
        /// of them the long frames of entering new rooms belong to. Rendering and perf only.
        /// </summary>
        internal IEnumerator RunThroughScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            if (System.Enum.TryParse<TextureSize>(Arg("-texsize") ?? "", true, out var texSize)) GameSettings.TextureSize = texSize; // (as the player has it)
            Log($"runthrough: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, shadow budget {(DevFlags.ShadowBudget > 0f ? DevFlags.ShadowBudget : LightBudget.Budget)}, {SystemInfo.graphicsDeviceType}, texture size {GameSettings.TextureSize}");
            yield return new WaitForSeconds(10f);
            var l = ActiveLevel.Layout;
            float seconds = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 40f;
            const float speed = 4.5f; // (a run)
            var seen = new HashSet<int>();
            var at = Me.transform.position;
            using var profile = new PerfProfile { SpikeMs = 25f };
            var modes = new (string name, bool lights, bool probes, bool culling, bool torch)[]
            {
                ("everything on", true, true, true, false), ("flashlight on", true, true, true, true), ("probes off", true, false, true, false),
                ("lights off", false, true, true, false), ("room culling off", true, true, false, false),
            };
            foreach (var (name, lights, probes, culling, torch) in modes)
            {
                seen.Clear(); // (every mode through the house's rooms: each was culled again since)
                DevFlags.ForceFlashlight = torch;
                Auto.Bench.Lights(lights);
                DevFlags.NoRoomProbes = !probes;
                RoomCulling.Enabled = culling;
                yield return new WaitForSeconds(1f);
                profile.Begin();
                profile.Spikes.Clear();
                int rooms = 0;
                float spent = 0f;
                var path = new NavMeshPath();
                while (spent < seconds)
                {
                    // the nearest room not seen yet, on any floor the navmesh reaches
                    var next = l.Rooms.Where(r => !seen.Contains(r.Id) && r.Area >= 6f && r.Levels == 1)
                                      .OrderBy(r => (r.Center - at).sqrMagnitude + Mathf.Abs(r.Center.y - at.y) * 30f).FirstOrDefault();
                    if (next == null) break;
                    seen.Add(next.Id);
                    if (!NavMesh.SamplePosition(at, out var a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(next.Center, out var b, 2f, NavMesh.AllAreas)
                        || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.corners.Length < 2) continue;
                    rooms++;
                    profile.Tag = $"{name}: into {next.Type} {next.Id}";
                    var corners = path.corners;
                    for (int i = 1; i < corners.Length && spent < seconds; i++)
                    {
                        var from = corners[i - 1];
                        var to = corners[i];
                        float len = Vector3.Distance(from, to);
                        for (float d = 0f; d < len && spent < seconds; )
                        {
                            float dt = Time.unscaledDeltaTime;
                            d = Mathf.Min(len, d + speed * Mathf.Min(dt, 0.05f));
                            var pos = Vector3.Lerp(from, to, d / Mathf.Max(len, 1e-4f));
                            var look = Flat(to - from);
                            Me.Placement.TeleportOwner(pos, Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look : Vector3.forward));
                            profile.Sample();
                            spent += dt;
                            yield return null;
                        }
                    }
                    at = corners[corners.Length - 1];
                }
                Log($"runthrough: {name}: {rooms} new rooms in {spent:0} s; {profile.Spread()}");
                foreach (var s in profile.Spikes.Take(8)) Log("runthrough spike " + s);
            }
            Auto.Bench.Lights(true);
            DevFlags.NoRoomProbes = false;
            RoomCulling.Enabled = true;
            DevFlags.ForceFlashlight = false;
        }
    }
}
