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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): LeaksScenario.
    /// </summary>
    public sealed class LeaksScenarios : DevScenarioSet
    {
        internal LeaksScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "leaks": light must not come through the house's walls (B8: a bright line along a dark corridor's
        /// wall base, a line up a corner). Room by room the room's own lamps go out while every other room stays lit, and the
        /// player looks from its middle at its wall bases and corners, low: the brightest pixel of each view is logged and
        /// the view shot (Builds/shots/leaks). What is lit there came through a doorway — or a wall. Rendering only.
        /// </summary>
        internal IEnumerator LeaksScenario()
        {
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            DevFlags.NoEquipmentLights = true; // (they switch themselves back on when the eye comes into their room)
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            Me.Cheats.RequestCheat(Cheat.Invisible, true);
            yield return new WaitForSeconds(10f); // (the entry banner gone, the house's pictures taken)
            var l = ActiveLevel.Layout;
            int count = int.TryParse(Arg("-rooms"), out int n) ? n : 10;
            var rooms = l.Rooms.Where(r => r.Levels == 1 && r.Area >= 8f).OrderBy(r => r.Floor).ThenByDescending(r => r.Area).Take(count).ToList();
            var worst = new List<(float max, string shot)>();
            // only the room lamps light the house: the moon through the windows, the street, desk and floor lamps, the
            // robots' lights — off (what is lit in a dark room is then a doorway's light or a leak)
            foreach (var light in Object.FindObjectsByType<Light>())
                if (light.GetComponentInParent<RoomLight>() == null) light.enabled = false;
            RoomFillField.Strength = 0f;
            foreach (var r in rooms)
            {
                var mine = Object.FindObjectsByType<RoomLight>().Where(x => x.Room == r.Id).ToList();
                // its lamps out, and their glowing panels too (switched off, RoomLight stops: the panels would keep their lit glow)
                void Glow(RoomLight x, bool on)
                {
                    foreach (var p in x.Panels ?? new Renderer[0]) if (p != null) p.enabled = on;
                    foreach (var p in x.Cores ?? new Renderer[0]) if (p != null) p.enabled = on;
                    if (x.Halo != null) x.Halo.enabled = on;
                }
                foreach (var x in mine) { x.enabled = false; if (x.Lamp != null) x.Lamp.enabled = false; Glow(x, false); }
                var b = r.Bounds;
                float y = r.Center.y;
                // the wall bases' middles and the corners, a hand in from the walls
                var targets = new (string name, Vector3 at)[]
                {
                    ("n", new Vector3(b.center.x, y + 0.05f, b.yMax - 0.1f)), ("s", new Vector3(b.center.x, y + 0.05f, b.yMin + 0.1f)),
                    ("e", new Vector3(b.xMax - 0.1f, y + 0.05f, b.center.y)), ("w", new Vector3(b.xMin + 0.1f, y + 0.05f, b.center.y)),
                    ("ne", new Vector3(b.xMax - 0.1f, y + 1.2f, b.yMax - 0.1f)), ("sw", new Vector3(b.xMin + 0.1f, y + 1.2f, b.yMin + 0.1f)),
                    ("nw", new Vector3(b.xMin + 0.1f, y + 1.2f, b.yMax - 0.1f)), ("se", new Vector3(b.xMax - 0.1f, y + 1.2f, b.yMin + 0.1f)),
                };
                // (the lights that switch themselves back on — status lamps, the hand light — and robots' lights spawned since: off again)
                foreach (var light in Object.FindObjectsByType<Light>())
                    if (light.enabled && light.GetComponentInParent<RoomLight>() == null) light.enabled = false;
                yield return new WaitForSeconds(0.4f);
                foreach (var (name, at) in targets)
                {
                    LookFrom(r.Center, at);
                    yield return new WaitForSeconds(0.25f);
                    var (max, mean) = DarkBoxScenarios.MeasureFrame();
                    string shot = $"room{r.Id}_{r.Type}_{name}";
                    Log($"leaks: room {r.Id} {r.Type} floor {r.Floor} looking {name}: max {max:0.000} mean {mean:0.0000}");
                    worst.Add((max, shot));
                    yield return Shot(shot);
                }
                foreach (var x in mine) { x.enabled = true; if (x.Lamp != null) x.Lamp.enabled = true; Glow(x, true); }
            }
            foreach (var (max, shot) in worst.OrderByDescending(w => w.max).Take(12)) Log($"leaks: brightest {max:0.000} {shot}");
        }
    }
}
