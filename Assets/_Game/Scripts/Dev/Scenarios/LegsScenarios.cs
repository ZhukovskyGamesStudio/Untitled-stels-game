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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): LegsScenario.
    /// </summary>
    public sealed class LegsScenarios : DevScenarioSet
    {
        internal LegsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// Walking legs (<c>Tools/dev.sh run legs</c>): a guard and a hound walk past the camera (feet planted, knees bent),
        /// the spider crawls on its wall. A few frames of each, side on.
        /// </summary>
        internal IEnumerator LegsScenario()
        {
            if (!Me.IsServer) yield break;
            var gm = GameManager.Instance;
            DevFlags.Peaceful = true;
            foreach (var d in Detector.All.ToArray()) Session.Despawn(d.gameObject);
            foreach (var gate in Object.FindObjectsByType<LaserGate>()) Session.Despawn(gate.gameObject);
            yield return new WaitForSeconds(0.5f);
            var layout = ActiveLevel.Layout;
            var room = layout.Lobby.Center;

            foreach (var kind in new[] { RobotKind.Guard })
            {
                var from = room + new Vector3(-3.5f, 0f, 1.5f);
                var obj = gm.SpawnRobotServer(kind, from, Quaternion.LookRotation(Vector3.right));
                var robot = obj.GetComponent<RobotController>();
                yield return new WaitForSeconds(0.8f);
                LookAtFrom(new Pose(room + new Vector3(0f, 0.05f, -2.8f), Quaternion.LookRotation(Vector3.forward)), room + new Vector3(0f, 0.6f, 1.5f));
                robot.InvestigateServer(room + new Vector3(4f, 0f, 1.5f), false);
                for (int i = 0; i < 4; i++)
                {
                    yield return new WaitForSeconds(0.45f);
                    yield return Shot($"{kind}_walk_{i}");
                }
                var takes = obj.GetComponentInChildren<RobotTakes>(true);
                Log($"{kind}: {(takes != null ? takes.Take.ToString() : "no takes")}, speed {obj.GetComponent<RobotAnimator>().Speed:0.0}");
                Session.Despawn(obj);
                yield return new WaitForSeconds(0.3f);
            }

            var spider = gm.SpawnRobotServer(RobotKind.Spider, room + Vector3.up, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            for (int i = 0; i < 3; i++)
            {
                var p = spider.transform.position;
                var toRoom = Flat(room - p).normalized;
                LookAtFrom(new Pose(new Vector3(p.x, room.y + 0.05f, p.z) + toRoom * 2.2f, Quaternion.LookRotation(-toRoom)), p);
                yield return new WaitForSeconds(0.1f);
                yield return Shot($"Spider_wall_{i}");
                yield return new WaitForSeconds(0.6f);
            }
            Log($"spider: legs {spider.GetComponent<ProceduralLegs>()?.Legs.Length}");
        }
    }
}
