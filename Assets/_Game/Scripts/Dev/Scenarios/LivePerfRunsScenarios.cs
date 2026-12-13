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
        /// once a minute the minute's spread. Player.log, lines "[Perf]". Not in a release build, not under the autopilot,
        /// not with -noperflog.
        /// </summary>
        IEnumerator LivePerf()
        {
            yield return new WaitForSeconds(3f);
            using var profile = new PerfProfile { SpikeMs = 25f };
            profile.Begin();
            float minute = Time.unscaledTime + 60f, tagAt = 0f;
            int robots = -1;
            while (true)
            {
                if (Time.unscaledTime >= tagAt)
                {
                    tagAt = Time.unscaledTime + 0.5f;
                    var gm = GameManager.Instance;
                    var me = Stealth.Player.PlayerController.Local;
                    string room = "-";
                    if (me != null && ActiveLevel.Layout?.Plan != null)
                    {
                        var r = ActiveLevel.Layout.Plan.RoomAt(me.transform.position + Vector3.up * 0.3f);
                        if (r != null) room = $"{r.Type} {r.Id} floor {r.Floor}";
                    }
                    int now = Detector.All.Count;
                    profile.Tag = $"{(gm != null ? gm.Phase.ToString() : "-")}, {room}, robots {now}{(robots >= 0 && now != robots ? $" (was {robots})" : "")}";
                    robots = now;
                }
                profile.Sample();
                if (profile.Spikes.Count > 0)
                {
                    foreach (var s in profile.Spikes) Debug.Log("[Perf] spike " + s);
                    profile.Spikes.Clear();
                }
                if (Time.unscaledTime >= minute)
                {
                    minute = Time.unscaledTime + 60f;
                    Debug.Log($"[Perf] minute: {profile.Spread()}");
                    profile.Begin();
                }
                yield return null;
            }
        }

        internal void StartLivePerf()
        {
            if (!Debug.isDebugBuild || Application.isEditor || Arg("-autotest") != null || Arg("-noperflog") != null) return;
            Auto.StartCoroutine(LivePerf());
        }
    }
}
