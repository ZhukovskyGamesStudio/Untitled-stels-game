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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): FrameScenario.
    /// </summary>
    public sealed class FrameShotsScenarios : DevScenarioSet
    {
        internal FrameShotsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "frame" (2026-12-01, a frame capture with RenderDoc: Tools/renderdoc_frame.py): stands in the bench's
        /// first room (the biggest of the ground floor, lamps on) looking at its far corner and holds still for two minutes,
        /// after "frame: ready" — the capture tool takes its frame then. Rendering only.
        /// </summary>
        internal IEnumerator FrameScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(10f); // (the entry banner, the house's pictures taken at load)
            var l = ActiveLevel.Layout;
            var room = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).FirstOrDefault();
            if (room == null) { Log("frame: no room"); yield break; }
            var b = room.Bounds;
            LookFrom(room.Center, new Vector3(b.xMax - 0.5f, room.Center.y + 1.2f, b.yMax - 0.5f));
            yield return new WaitForSeconds(4f);
            yield return Shot("frame"); // (the picture, to compare two builds or settings pixel by pixel)
            Log($"frame: ready — room {room.Id} {room.Type}, {Screen.width}x{Screen.height}");
            yield return new WaitForSeconds(120f);
        }
    }
}
