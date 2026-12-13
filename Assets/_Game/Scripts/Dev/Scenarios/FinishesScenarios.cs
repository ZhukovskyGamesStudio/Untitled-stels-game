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
    /// The scenario "finishes": the rooms' walls, floors and ceilings as they are made (tiles, papers, vinyl, carpet
    /// tiles, acoustic ceilings…). In the house of the run, then a block of flats and a hospital, every room type's
    /// different looks (StyleGeometry.RoomLookOf by the room's seed) are shot with their lights on: across the room and a
    /// close look at a wall's lower half and the floor. Rendering only.
    /// </summary>
    public sealed class FinishesScenarios : DevScenarioSet
    {
        internal FinishesScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator FinishesScenario()
        {
            GameSettings.ShowFps = false;
            var kinds = new Queue<HouseKind>(new[] { HouseKind.Office, HouseKind.Apartments, HouseKind.Hospital });
            for (int house = 0; house < 4; house++)
            {
                if (house > 0)
                {
                    if (kinds.Count == 0 || !Me.IsServer) break;
                    var before = ActiveLevel.Layout;
                    GameManager.Instance.StartHouseServer(kinds.Dequeue());
                    for (float until = Time.time + 90f; Time.time < until && (ActiveLevel.Layout == before || !ActiveLevel.Ready);) yield return null;
                    yield return new WaitForSeconds(3f);
                }
                Me.Cheats.RequestCheat(Cheat.KillRobots, true);
                Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
                yield return FinishShots(house == 0 ? "house" : house == 1 ? "office" : house == 2 ? "flats" : "hospital");
            }
            Log("finishes: done");
        }

        IEnumerator FinishShots(string tag)
        {
            var l = ActiveLevel.Layout;
            var g = StyleDecor.Laid;
            var shot = new HashSet<(RoomType, int)>();
            int count = 0;
            bool first = true;
            foreach (var r in l.Rooms.OrderBy(r => r.Type).ThenBy(r => r.Id))
            {
                if (r.Levels > 1 || r.Area < 6f) continue;
                int look = g != null ? g.RoomLookOf(DecorLooks.LookType(r, l), DecorLooks.LookPick(r, l)) : -1;
                if (!shot.Add((r.Type, look)) || count >= 40) continue;
                count++;
                // its lamps on (the switch toggles: only a room whose lamps are out)
                bool lit = RoomLight.All.Any(x => x != null && x.Output.maxColorComponent > 0.01f && l.RoomAt(x.transform.position + Vector3.down * 0.8f) == r);
                if (!lit && Me.IsServer) GameManager.Instance?.Features.SwitchLightsServer(r.Id);
                var (from, to) = FloorsScenarios.ViewAcross(l, r);
                LookAtFrom(new Pose(from, Quaternion.LookRotation(Flat(to - from))), to + Vector3.up * 0.4f);
                yield return new WaitForSeconds(first ? 8f : 0.8f); // (the entry banner first)
                first = false;
                string floorName = g != null && g.RoomFloors != null && g.RoomFloorOf(DecorLooks.LookType(r, l), DecorLooks.LookPick(r, l)) is int f && f >= 0 ? g.RoomFloors[f].Material?.name : "style";
                string wall = look >= 0 && g.RoomLooks[look].Wall != null ? g.RoomLooks[look].Wall.name : "style";
                string lower = look >= 0 && g.RoomLooks[look].Lower != null ? g.RoomLooks[look].Lower.name : "-";
                Log($"finishes: {tag} {r.Type} look {look}: wall {wall}, lower {lower}, floor {floorName}");
                yield return Shot($"{tag}_{r.Type}_{look}_room");
                // close: 1.6 m from the far wall, looking at its lower half and the floor before it
                var dir = Flat(to - from).normalized;
                var near = to - dir * 1.6f;
                if (l.RoomAt(near + Vector3.up * 0.3f) == r)
                {
                    near.y = from.y;
                    LookAtFrom(new Pose(near, Quaternion.LookRotation(dir)), near + dir * 1.6f + Vector3.up * 0.6f);
                    yield return new WaitForSeconds(0.6f);
                    yield return Shot($"{tag}_{r.Type}_{look}_close");
                }
            }
        }
    }
}
