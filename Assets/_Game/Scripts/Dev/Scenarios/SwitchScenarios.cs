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
    /// Leaving a game one hosted and joining another (the co-op desync of 2026-12-03: the player who had hosted the run
    /// before joined the other's game — to the host he stood still, to him nothing could be used).
    /// window A: -host-local -autotest watch -autotest-linger                (logs where the other players are, 60 s)
    /// window B: -host-local -port 7790 -autotest switch [-switch-to 127.0.0.1:7777]
    /// B hosts its own house, leaves, joins A, walks and picks something up; A's log says whether it saw B move.
    /// </summary>
    public sealed class SwitchScenarios : DevScenarioSet
    {
        internal SwitchScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator SwitchScenario()
        {
            // started as a client (-join-local): the control — the same walk and pickup without hosting first
            if (!Session.IsServer)
            {
                float wait = Time.time + 40f;
                while (Me == null && Time.time < wait) yield return null;
                Log($"direct client: local={(Me != null ? $"{Me.name} id {Me.ClientId}" : "none")} players={PlayerController.All.Count}");
                if (Me == null) { Log("FAIL: no local player"); yield break; }
                yield return WalkAndPick();
                yield break;
            }
            Log($"hosting: server={Session.IsServer} players={PlayerController.All.Count} level={ActiveLevel.Layout?.Seed}");
            yield return new WaitForSeconds(3f);
            Session.Launcher.Leave();
            yield return new WaitForSeconds(2f);
            Log($"left: running={Session.IsRunning} local={(Me != null ? Me.name : "none")} players={PlayerController.All.Count} " +
                $"controllers={Object.FindObjectsByType<PlayerController>().Length} house={(ActiveLevel.Layout != null)}");
            Session.Launcher.JoinLocal(Arg("-switch-to") ?? "127.0.0.1:7777");
            float until = Time.time + 40f;
            while ((Me == null || !Session.IsRunning || Session.IsServer || ActiveLevel.Layout == null) && Time.time < until) yield return null;
            Log($"joined: running={Session.IsRunning} server={Session.IsServer} local={(Me != null ? $"{Me.name} id {Me.ClientId}" : "none")} " +
                $"players={PlayerController.All.Count} controllers={Object.FindObjectsByType<PlayerController>().Length} level={ActiveLevel.Layout?.Seed}");
            if (Me == null || Session.IsServer) { Log("FAIL: not a client of the other game"); yield break; }
            yield return WalkAndPick();
        }

        IEnumerator WalkAndPick()
        {
            yield return new WaitForSeconds(4f);
            Log($"state: hatch={Me.InHatch} seat={Me.SeatIndex} downed={Me.Downed} terminal={Me.AtTerminal} choosing={Me.Choosing} cursor={Cursor.lockState} cam={(Camera.main != null ? Camera.main.name : "none")}");
            if (Me.InHatch) { Me.UseActions.SetHatch(false); yield return new WaitForSeconds(0.5f); }
            var from = Me.transform.position;
            Log($"walk from {from}");
            Drive(Vector2.up);
            yield return new WaitForSeconds(2.5f);
            Release();
            yield return new WaitForSeconds(0.5f);
            Log($"walked {Vector3.Distance(Flat(from), Flat(Me.transform.position)):0.00} m to {Me.transform.position}");
            var inv = Me.GetComponent<PlayerInventory>();
            var item = WorldItem.All.OrderBy(i => Vector3.Distance(i.transform.position, Me.transform.position)).FirstOrDefault();
            if (item != null)
            {
                var itemPos = item.transform.position;
                var stand = itemPos + Flat(Me.transform.position - itemPos).normalized * 1.4f;
                stand.y = Mathf.Floor(itemPos.y / LevelMetrics.FloorHeight) * LevelMetrics.FloorHeight + 0.05f;
                Me.Placement.TeleportOwner(stand, Quaternion.LookRotation(Flat(itemPos - stand)));
                yield return new WaitForSeconds(1.5f);
                int before = inv.Items.Count;
                if (inv.Backpack.FindSpot(item.Shape, out var x, out var y, out var rot)) inv.RequestPickup(item, x, y, rot);
                yield return new WaitForSeconds(1.5f);
                Log($"pickup: inventory {before} -> {inv.Items.Count} itemStillInWorld={item != null && item.isActiveAndEnabled}");
            }
            yield return new WaitForSeconds(10f); // (the host keeps watching)
        }

        internal IEnumerator WatchScenario()
        {
            float until = Time.time + 90f;
            while (PlayerController.All.Count < 2 && Time.time < until) yield return null;
            Log($"players={PlayerController.All.Count}");
            for (int k = 0; k < 30; k++)
            {
                foreach (var p in PlayerController.All)
                    if (p != Me) Log($"other {p.name} id {p.ClientId} at {p.transform.position} hatch={p.InHatch}");
                yield return new WaitForSeconds(2f);
            }
        }
    }
}
