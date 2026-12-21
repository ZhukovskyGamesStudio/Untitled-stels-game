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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): TerminalsScenario.
    /// </summary>
    public sealed class TerminalsScenarios : DevScenarioSet
    {
        internal TerminalsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// Security terminals and "I'm stuck" (<c>LEVEL=3 Tools/dev.sh run terminals</c>): at each terminal the eyes go to its
        /// monitors (cameras, maps, the hacking list), the hacking terminal hacks the robot picked on its list (a charge is
        /// spent); then the player is put inside a wall and gets out with "I'm stuck".
        /// </summary>
        internal IEnumerator TerminalsScenario()
        {
            if (!Me.IsServer) yield break;
            DevFlags.Peaceful = true;
            DevFlags.FreezeRobots = true;
            yield return new WaitForSeconds(0.5f);
            var terminals = SecurityTerminal.All.ToList();
            Log($"terminals: {string.Join(", ", terminals.Select(t => $"{t.Kind} #{t.Index} at {t.transform.position}"))}");
            if (terminals.Count == 0) { Log("FAIL: no terminals in the house"); yield break; }
            foreach (var t in terminals)
            {
                var front = t.Front + t.transform.forward * 0.4f + Vector3.up * 0.05f;
                Me.Placement.TeleportOwner(front, Quaternion.LookRotation(-t.transform.forward));
                Me.Motor.SetPitch(20f);
                yield return new WaitForSeconds(0.5f);
                bool near = SecurityTerminal.Near(Me.transform.position, Me.Hands) == t;
                Log($"{t.Kind}: in reach {near}, prompt '{UI.GameHUD.Instance.CurrentPrompt.Text}'");
                yield return Shot($"{t.Kind}_desk");
                DevFlags.AutoInteract = t.Kind == TerminalKind.Hacking;
                Me.Terminals.StartTerminal(t, waitRelease: false);
                yield return new WaitForSeconds(0.5f);
                var first = Me.TerminalView;
                Log($"{t.Kind}: {t.Shown} monitor(s) lit, picked {(first != null ? first.DisplayName : "nothing")} ({Me.TerminalViewNumber}/{Me.TerminalViewCount}), camera at {Me.Camera.transform.position}");
                if (t.Kind == TerminalKind.Cameras) yield return new WaitForSeconds(SecurityTerminal.FeedPeriod + 0.2f); // (its pictures: once a second)
                yield return Shot($"{t.Kind}_view_1");
                if (t.Kind == TerminalKind.Hacking)
                {
                    int before = t.Charges;
                    yield return new WaitForSeconds(Configs.Tuning.Player.Interaction.TerminalHackTime + 0.6f);
                    Log($"Hacking: {(first != null ? first.DisplayName : "-")} hacked {first != null && first.IsHacked}, charges {before} -> {t.Charges}");
                    if (first == null || !first.IsHacked || t.Charges != before - 1) Log("FAIL: the hacking terminal did not hack");
                    yield return Shot($"{t.Kind}_view_hacked");
                }
                DevFlags.AutoInteract = false;
                Me.Terminals.StopTerminal();
                yield return new WaitForSeconds(0.3f);
            }

            // The stash board (world-space text, drawn after the style filter) is still hidden by the walls.
            var board = Object.FindFirstObjectByType<UI.StashBoard>();
            if (board != null)
            {
                var b = board.transform.position;
                var lay = ActiveLevel.Layout;
                foreach (var other in lay.Rooms.Where(r => r.Floor == 0 && r != lay.RoomAt(b)).OrderBy(r => Vector3.Distance(r.Center, b)).Take(6))
                {
                    var spot = other.Center;
                    if (!Physics.Linecast(spot + Vector3.up * 1.6f, b, Perception.SightMask, QueryTriggerInteraction.Ignore)) continue;
                    LookAtFrom(new Pose(spot + Vector3.up * 0.05f, Quaternion.LookRotation(Flat(b - spot))), b);
                    yield return new WaitForSeconds(0.4f);
                    Log("board behind a wall: shot taken (the board must not show through the wall)");
                    yield return Shot("board_behind_wall");
                    break;
                }
            }

            // "I'm stuck": inside a wall between two rooms, away from its middle (where a doorway could be).
            var layout = ActiveLevel.Layout;
            // a wall between two rooms of the ground floor, away from its openings
            var inner = layout.Plan.Walls.Where(w => w.Floor == 0 && w.RoomA >= 0 && w.RoomB >= 0 && !w.Railing && w.Length > 4f)
                .OrderByDescending(w => w.Length).First();
            var mid = inner.At(inner.Length * 0.25f);
            var wall = new Vector3(mid.x, LevelLayout.FloorY(0) + 0.05f, mid.y);
            Me.Placement.TeleportOwner(wall, Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            var stuckAt = Me.transform.position;
            Me.Placement.RequestUnstuck();
            yield return new WaitForSeconds(0.3f);
            var freed = Me.transform.position;
            bool clear = !Physics.CheckCapsule(freed + Vector3.up * 0.45f, freed + Vector3.up * 1.4f, 0.33f, Physics.DefaultRaycastLayers & ~(1 << 2), QueryTriggerInteraction.Ignore)
                         || Physics.OverlapCapsule(freed + Vector3.up * 0.45f, freed + Vector3.up * 1.4f, 0.33f, LevelMetrics.BodyMask, QueryTriggerInteraction.Ignore).All(c => c.GetComponentInParent<PlayerController>() != null);
            Log($"unstuck: from {stuckAt} to {freed} ({Vector3.Distance(stuckAt, freed):0.00} m), standing free {clear}");
            if (!clear) Log("FAIL: still stuck");
            yield return Shot("unstuck");
        }
    }
}
