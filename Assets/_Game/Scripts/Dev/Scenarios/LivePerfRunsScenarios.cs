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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>).
    /// </summary>
    public sealed class LivePerfRunsScenarios : DevScenarioSet
    {
        internal LivePerfRunsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// A development build played by hand writes its own long frames to the log (2026-11-30: the spikes the player feels
        /// on coming into new rooms did not show in any scenario — robots chasing, reinforcements arriving, real movement…):
        /// every frame over 25 ms with the markers that took it and where the player was, what happened (robots, phase), and
        /// once a minute the minute's spread, what the main thread worked (<see cref="PerfProfile.Work"/>) and on what. Only
        /// while the game has the focus: behind other windows Windows holds its frames back. Player.log, lines "[Perf]". Not in
        /// a release build, not under the autopilot, not with -noperflog; -perfunfocused — behind other windows too.
        /// </summary>
        IEnumerator LivePerf()
        {
            yield return new WaitForSeconds(3f);
            MarkEarly();
            bool always = Arg("-perfunfocused") != null;
            // (only what the main thread spent: summed over every thread the list names the waits of the job threads)
            using var profile = new PerfProfile(mainThread: true) { SpikeMs = 25f };
            profile.Begin();
            Say($"machine: {SystemInfo.processorType}, {SystemInfo.processorCount} threads; {SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, {SystemInfo.renderingThreadingMode}");
            float minute = Time.unscaledTime + 60f, tagAt = 0f;
            int robots = -1, skip = 0;
            while (true)
            {
                if (!always && !Application.isFocused) { skip = 10; minute += Time.unscaledDeltaTime; yield return null; continue; }
                if (skip > 0) { skip--; minute += Time.unscaledDeltaTime; yield return null; continue; } // (back in front: the timings come a few frames late)
                if (Time.unscaledTime >= tagAt)
                {
                    tagAt = Time.unscaledTime + 0.5f;
                    var gm = GameManager.Instance;
                    var me = Stealth.Player.PlayerController.Local;
                    string room = "-", kind = "-";
                    if (me != null && ActiveLevel.Layout?.Plan != null)
                    {
                        var r = ActiveLevel.Layout.Plan.RoomAt(me.transform.position + Vector3.up * 0.3f);
                        if (r != null) (room, kind) = ($"{r.Type} {r.Id} floor {r.Floor}", r.Type.ToString());
                    }
                    int now = Detector.All.Count;
                    profile.Tag = $"{(gm != null ? gm.Phase.ToString() : "-")}, {room}, robots {now}{(robots >= 0 && now != robots ? $" (was {robots})" : "")}";
                    robots = now;
                    profile.Where = gm == null ? "menu" : gm.DriveUntil > 0 ? "drive" : kind != "-" ? kind : me != null && me.transform.position.y < LevelLayout.Underground ? "underground" : "outside";
                }
                profile.Sample();
                if (profile.Spikes.Count > 0)
                {
                    foreach (var s in profile.Spikes) Say("spike " + s);
                    profile.Spikes.Clear();
                }
                if (Time.unscaledTime >= minute)
                {
                    minute = Time.unscaledTime + 60f;
                    var layout = ActiveLevel.Layout;
                    Say($"minute: {profile.Spread()}");
                    Say($"cpu: {profile.Work()}");
                    Say($"house: {(layout != null ? $"{layout.Kind}, seed {layout.Seed}, {layout.Plan?.Rooms.Count} rooms" : "none")}, {Detector.All.Count} robots and devices, {PlayerController.All.Count} players; " +
                        $"{Screen.width}x{Screen.height}, vsync {QualitySettings.vSyncCount}, frame limit {Application.targetFrameRate}; {profile.Counts()}");
                    Say($"phases: {string.Join("; ", profile.Phases().Take(20))}");
                    Say($"top: {string.Join("; ", profile.Top(70))}");
                    Say($"scripts: {string.Join("; ", profile.Scripts(0.005f))}");
                    Say($"moving a frame (WhileMoving steps): {WhileMoving.TakeSteps(profile.Frames)}");
                    profile.Begin();
                    profile.ClearTop();
                }
                yield return null;
            }
        }

        /// <summary>
        /// Every marker of the game made now, not at its class's first use: a marker is read from the frame after it exists, and
        /// a robot's Update first runs in the very frame a house begins — the long one whose name is wanted.
        /// </summary>
        static void MarkEarly()
        {
            int made = 0;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!assembly.GetName().Name.StartsWith("Stealth")) continue;
                Type[] types;
                try { types = assembly.GetTypes(); } catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types; }
                foreach (var type in types)
                {
                    if (type == null || type.ContainsGenericParameters) continue;
                    foreach (var field in type.GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public))
                    {
                        if (field.FieldType != typeof(Unity.Profiling.ProfilerMarker)) continue;
                        try { System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(type.TypeHandle); made++; }
                        catch (Exception e) { Say($"markers of {type.Name} not made early: {e.GetType().Name}"); }
                        break;
                    }
                }
            }
            Say($"markers made early in {made} classes");
        }

        /// <summary>A line of the log with no call stack under it (gathering one is a millisecond of the frame measured).</summary>
        static void Say(string line) => Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "[Perf] {0}", line);

        internal void StartLivePerf()
        {
            if (!Debug.isDebugBuild || Application.isEditor || Arg("-autotest") != null || Arg("-noperflog") != null) return;
            Auto.StartCoroutine(LivePerf());
        }
    }
}
