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
        /// the view shot (Builds/shots/leaks). What is lit there came through a doorway — or a wall. The corners are shot
        /// once more with the rooms' solved bounce light on ("…_gi"). Rendering only.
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
            // (each view twice: the lamps' own light alone, then with the rooms' solved bounce — it has walls of its own to leak through)
            float bounce = RoomGIField.GIStrength;
            RoomGIField.GIStrength = 0f;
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
                    if (bounce > 0f && name.Length == 2) // (the corners)
                    {
                        RoomGIField.GIStrength = bounce;
                        yield return new WaitForSeconds(0.25f);
                        var (maxGi, meanGi) = DarkBoxScenarios.MeasureFrame();
                        Log($"leaks: room {r.Id} {r.Type} floor {r.Floor} looking {name} with the bounce: max {maxGi:0.000} mean {meanGi:0.0000}");
                        yield return Shot(shot + "_gi");
                        RoomGIField.GIStrength = 0f;
                    }
                }
                foreach (var x in mine) { x.enabled = true; if (x.Lamp != null) x.Lamp.enabled = true; Glow(x, true); }
            }
            foreach (var (max, shot) in worst.OrderByDescending(w => w.max).Take(12)) Log($"leaks: brightest {max:0.000} {shot}");
            yield return ShortLamps(l);
            RoomGIField.GIStrength = bounce;
        }

        /// <summary>
        /// The second half of "leaks": the short lamps that have no shadows (desk lamps, equipment's working lights) —
        /// each alone, every other light out, seen from the room behind the wall it stands by, with the walls' rule off
        /// ("…_open": <see cref="RoomGIField.ShutShortLamps"/>) and on ("…_shut"), and from its own room, where the rule
        /// must change nothing. The frame's brightest pixel and mean are logged.
        /// </summary>
        IEnumerator ShortLamps(LevelLayout l)
        {
            int most = int.TryParse(Arg("-lamps"), out int n) ? n : 8;
            // as in a busy view, where the budget has no shadow map left for a table lamp: none has one
            bool hadShadows = DevFlags.NoLampShadows;
            DevFlags.NoLampShadows = true;
            yield return new WaitForSeconds(0.5f);
            var all = Object.FindObjectsByType<Light>();
            foreach (var light in all) light.enabled = false;
            foreach (var x in Object.FindObjectsByType<RoomLight>())
            {
                x.enabled = false;
                foreach (var p in x.Panels ?? new Renderer[0]) if (p != null) p.enabled = false;
                foreach (var p in x.Cores ?? new Renderer[0]) if (p != null) p.enabled = false;
                if (x.Halo != null) x.Halo.enabled = false;
            }
            // (the eye's adaptation and the lamps' fade settle: the first pair of pictures differed by that alone)
            yield return new WaitForSeconds(3f);
            var seen = new Dictionary<string, int>();
            int shot = 0;
            bool placed = false;
            foreach (var lamp in all.Where(x => x != null).OrderByDescending(x => x.range))
            {
                if (shot >= most) break;
                if (lamp == null || lamp.shadows != LightShadows.None || lamp.type == LightType.Directional || lamp.range > LightGrid.ShortLamp) continue;
                if (lamp.GetComponentInParent<RoomLight>() != null || lamp.GetComponentInParent<Detector>() != null) continue;
                var at = lamp.transform.position;
                var own = l.RoomAt(at);
                if (own == null) continue;
                // the nearest room behind a wall within the lamp's reach
                PlanRoom next = null;
                Vector3 into = default;
                foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    var p = at + d * Mathf.Min(1f, lamp.range * 0.6f);
                    var r = l.RoomAt(new Vector3(p.x, at.y, p.z));
                    if (r == null || r.Id == own.Id || r.Levels != 1 || r.Area < 6f) continue;
                    next = r;
                    into = d;
                    break;
                }
                if (next == null) continue;
                var piece = lamp.transform;
                while (piece.parent != null && !ActiveLevel.Props.Contains(piece.gameObject)) piece = piece.parent;
                string prop = piece.name.Replace("(Clone)", "");
                seen.TryGetValue(prop, out int had);
                if (had >= 2) continue;
                seen[prop] = had + 1;
                shot++;
                lamp.enabled = true;
                float floor = LevelLayout.FloorY(own.Floor);
                var wallBase = new Vector3(at.x, floor + 0.4f, at.z) + into * 0.5f;
                var eye = new Vector3(at.x, floor, at.z) + into * 2.2f;
                var b = next.Bounds;
                eye.x = Mathf.Clamp(eye.x, b.xMin + 0.4f, b.xMax - 0.4f);
                eye.z = Mathf.Clamp(eye.z, b.yMin + 0.4f, b.yMax - 0.4f);
                string name = $"short{shot}_{prop}";
                foreach (bool rule in new[] { false, true })
                {
                    RoomGIField.ShutShortLamps = rule;
                    LookFrom(eye, wallBase);
                    yield return new WaitForSeconds(0.35f);
                    lamp.enabled = true; // (what switches it by where the eye is)
                    lamp.shadows = LightShadows.None;
                    yield return null;
                    yield return null;
                    var (max, mean) = DarkBoxScenarios.MeasureFrame();
                    Log($"leaks: {prop} (range {lamp.range:0.0} m) in room {own.Id} {own.Type}, seen from room {next.Id} {next.Type} behind its wall, walls {(rule ? "shut" : "open")}: max {max:0.000} mean {mean:0.0000}");
                    yield return Shot($"{name}_behind_{(rule ? "shut" : "open")}");
                }
                // from its own room, looking at what it lights: the rule changes nothing
                var back = new Vector3(at.x, floor, at.z) - into * 1.6f;
                var ob = own.Bounds;
                back.x = Mathf.Clamp(back.x, ob.xMin + 0.4f, ob.xMax - 0.4f);
                back.z = Mathf.Clamp(back.z, ob.yMin + 0.4f, ob.yMax - 0.4f);
                foreach (bool rule in new[] { false, true })
                {
                    RoomGIField.ShutShortLamps = rule;
                    LookFrom(back, new Vector3(at.x, floor + 0.6f, at.z));
                    yield return new WaitForSeconds(0.35f);
                    lamp.enabled = true;
                    lamp.shadows = LightShadows.None;
                    yield return null;
                    yield return null;
                    var (max, mean) = DarkBoxScenarios.MeasureFrame();
                    Log($"leaks: {prop} from its own room, walls {(rule ? "shut" : "open")}: max {max:0.000} mean {mean:0.0000}");
                    yield return Shot($"{name}_own_{(rule ? "shut" : "open")}");
                }
                lamp.enabled = false;
                // the same lamp stood as a desk lamp would by that wall — 0.3 m off its line, a metre up, leaning at it —
                // whatever the house's own lamps happen to reach: the picture of the leak itself, and of the rule shutting it
                if (placed) continue;
                var side = at;
                for (int s = 0; s < 40 && l.RoomAt(side + into * 0.05f)?.Id == own.Id; s++) side += into * 0.05f;
                // (only where the plan has a wall there: an open passage or a breach lets the light through by right)
                if (!RoomGIField.WallBetween(new Vector3(side.x, floor, side.z) + into * 0.8f, Vector3.up, new Vector3(side.x, floor + 1f, side.z) - into * 0.3f)
                    || RoomGIField.WallBetween(new Vector3(side.x, floor, side.z) - into * 0.8f, Vector3.up, new Vector3(side.x, floor + 1f, side.z) - into * 0.3f)) continue;
                placed = true;
                var home = (lamp.transform.position, lamp.transform.rotation, lamp.range, lamp.spotAngle, lamp.type);
                lamp.transform.SetPositionAndRotation(new Vector3(side.x, floor + 1f, side.z) - into * 0.3f, Quaternion.LookRotation(into + Vector3.down * 0.6f));
                lamp.type = LightType.Spot;
                lamp.range = 3f;
                lamp.spotAngle = 110f;
                var seat = new Vector3(side.x, floor, side.z) + into * 2.6f + Vector3.Cross(Vector3.up, into) * 0.8f;
                seat.x = Mathf.Clamp(seat.x, b.xMin + 0.4f, b.xMax - 0.4f);
                seat.z = Mathf.Clamp(seat.z, b.yMin + 0.4f, b.yMax - 0.4f);
                foreach (bool rule in new[] { false, true })
                {
                    RoomGIField.ShutShortLamps = rule;
                    LookFrom(seat, new Vector3(side.x, floor + 0.5f, side.z) + into * 0.4f);
                    yield return new WaitForSeconds(0.35f);
                    lamp.enabled = true;
                    lamp.shadows = LightShadows.None;
                    yield return null;
                    yield return null;
                    var (max, mean) = DarkBoxScenarios.MeasureFrame();
                    Log($"leaks: a lamp placed by the wall of room {own.Id} {own.Type} (range {lamp.range:0.0} m), seen from room {next.Id} {next.Type} behind it, walls {(rule ? "shut" : "open")}: max {max:0.000} mean {mean:0.0000}");
                    yield return Shot($"placed_behind_{(rule ? "shut" : "open")}");
                }
                lamp.enabled = false;
                lamp.transform.SetPositionAndRotation(home.position, home.rotation);
                (lamp.range, lamp.spotAngle, lamp.type) = (home.range, home.spotAngle, home.type);
            }
            RoomGIField.ShutShortLamps = true;
            DevFlags.NoLampShadows = hadShadows;
            Log($"leaks: {shot} short lamps without shadows standing by another room's wall ({string.Join(", ", seen.Select(kv => kv.Key + " " + kv.Value))})");
        }
    }
}
