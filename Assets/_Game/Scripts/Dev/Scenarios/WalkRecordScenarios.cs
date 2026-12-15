using Stealth.Audio;
using Stealth.Configs;
using Stealth.Enemies;
using Stealth.Game;
using Stealth.Items;
using Stealth.Level;
using Stealth.Player;
using Stealth.UI;
using Stealth.Vehicles;
using System.Collections.Generic;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System;
using UnityEngine.AI;
using UnityEngine;
using static Stealth.Dev.DevAutomation;
using static Stealth.Dev.GpuScenarios;
using static Stealth.Dev.ThemedScenarios;
using static Stealth.Dev.AlbedoScenarios;
using static Stealth.Dev.BigSurfacesScenarios;
using static Stealth.Dev.CeilingScenarios;
using static Stealth.Dev.FixtureScenarios;
using static Stealth.Dev.GiScenarios;
using static Stealth.Dev.GlossScenarios;
using static Stealth.Dev.GridScenarios;
using static Stealth.Dev.LayoutsScenarios;
using static Stealth.Dev.MirrorsScenarios;
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): WalkRecordScenario.
    /// </summary>
    public sealed class WalkRecordScenarios : DevScenarioSet
    {
        internal WalkRecordScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "walkrec": a short walk through a few lit rooms at walking pace, every frame saved as a picture
        /// (30 a second of game time) — the frames of a video. The path is written to the file named by the environment
        /// variable WALKFILE; when that file exists already the walk follows it, so two builds walk the very same way
        /// (a before/after video). Mobile robots are hidden and frozen. WALKSECONDS: its length (30).
        /// </summary>
        internal IEnumerator WalkRecordScenario()
        {
            var l = ActiveLevel.Layout;
            DevFlags.FreezeRobots = true;
            // STANDING=0: the standing lamps' bounce off (the A/B of 2026-12-14)
            RoomFillField.NoStandingBounce = Environment.GetEnvironmentVariable("STANDING") == "0";
            Log($"walkrec: standing lamps' bounce {(RoomFillField.NoStandingBounce ? "off" : "on")}");
            foreach (var d in Detector.All)
            {
                if (d is not RobotController) continue;
                foreach (var r in d.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                foreach (var x in d.GetComponentsInChildren<Light>(true)) x.enabled = false;
            }
            const float speed = 1.4f, step = 0.1f;
            float seconds = float.TryParse(Environment.GetEnvironmentVariable("WALKSECONDS"), NumberStyles.Float, CultureInfo.InvariantCulture, out float s) ? s : 30f;
            string file = Environment.GetEnvironmentVariable("WALKFILE");
            List<Vector3> way;
            if (!string.IsNullOrEmpty(file) && File.Exists(file))
                way = File.ReadAllLines(file).Where(t => t.Length > 0).Select(t => t.Split(' ')).Select(p => new Vector3(
                    float.Parse(p[0], CultureInfo.InvariantCulture), float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture))).ToList();
            else
            {
                way = WalkWay(l, speed * seconds + 4f, step);
                if (!string.IsNullOrEmpty(file))
                    File.WriteAllLines(file, way.Select(p => string.Format(CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###}", p.x, p.y, p.z)));
            }
            if (way.Count < 20) { Log($"walkrec: no way ({way.Count} points)"); yield break; }
            Log($"walkrec: {way.Count * step:0} m of way, {seconds:0} s");
            Vector3 At(float m)
            {
                float i = Mathf.Clamp(m / step, 0f, way.Count - 1.001f);
                return Vector3.Lerp(way[(int)i], way[(int)i + 1], i - (int)i);
            }
            var pos = At(0f);
            float yaw = Quaternion.LookRotation(Flat(At(2.5f) - pos)).eulerAngles.y;
            Me.Placement.TeleportOwner(pos, Quaternion.Euler(0f, yaw, 0f));
            Me.Motor.SetPitch(4f);
            yield return new WaitForSeconds(6f); // the room's light settles
            // and the house's bounce is solved (a hospital's takes ~8 s from the start: the walk of 2026-12-12 recorded its
            // lobby before it — "the lobby stays dark" — and the light came on 2 s into the walk)
            float giBy = Time.time + 40f;
            while ((!RoomFillField.GIReady || RoomFillField.GIBusy) && Time.time < giBy) yield return null;
            Log($"walkrec: bounce {(RoomFillField.GIReady && !RoomFillField.GIBusy ? "solved" : "not solved in 40 s")} ({RoomFillField.LastSolveMs:0} ms; {RoomFillField.LastSolveInfo})");
            yield return new WaitForSeconds(0.5f); // (combined on the next look)
            Time.captureFramerate = 30;
            int frames = Mathf.RoundToInt(seconds * 30f);
            for (int f = 0; f < frames; f++)
            {
                float m = f / 30f * speed;
                pos = At(m);
                var ahead = Flat(At(m + 2.5f) - pos);
                if (ahead.sqrMagnitude > 0.01f)
                    yaw = Mathf.LerpAngle(yaw, Quaternion.LookRotation(ahead).eulerAngles.y, 0.12f);
                Me.Placement.TeleportOwner(pos, Quaternion.Euler(0f, yaw, 0f));
                Me.Motor.SetPitch(4f);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(Auto.ShotDir, $"walk_{f:0000}.png"));
            }
            yield return null;
            Time.captureFramerate = 0;
            Log($"walkrec: {frames} frames");
        }

        /// <summary>A way from the first lit big room through its nearest lit neighbours, over the navmesh, smoothed, a point every <paramref name="step"/> m.</summary>
        internal static List<Vector3> WalkWay(LevelLayout l, float length, float step)
        {
            var rooms = l.Rooms.Where(r => r.Floor == 0 && !r.Dark && r.Area >= 12f && r.Id != l.HiddenRoom && r.Type != RoomType.Corridor).ToList();
            var raw = new List<Vector3>();
            if (rooms.Count == 0) return raw;
            var at = rooms.OrderByDescending(r => r.Type == RoomType.Lobby ? 1 : 0).ThenBy(r => r.Id).First();
            var seen = new HashSet<int> { at.Id };
            if (!NavMesh.SamplePosition(at.Center, out var from, 3f, NavMesh.AllAreas)) return raw;
            raw.Add(from.position);
            float total = 0f;
            var path = new NavMeshPath();
            for (int n = 0; n < 8 && total < length; n++)
            {
                PlanRoom next = null;
                Vector3[] best = null;
                float bestLength = float.MaxValue;
                foreach (var r in rooms)
                {
                    if (seen.Contains(r.Id) || !NavMesh.SamplePosition(r.Center, out var to, 3f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.CalculatePath(raw[^1], to.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    float len = 0f;
                    for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                    if (len < 5f || len >= bestLength) continue;
                    bestLength = len; best = path.corners; next = r;
                }
                if (next == null) break;
                seen.Add(next.Id);
                for (int i = 1; i < best.Length; i++) raw.Add(best[i]);
                total += bestLength;
            }
            // a point every step, then rounded corners (a walker does not turn on the spot)
            var way = new List<Vector3>();
            for (int i = 1; i < raw.Count; i++)
            {
                float d = Vector3.Distance(raw[i - 1], raw[i]);
                for (float t = 0f; t < d; t += step) way.Add(Vector3.Lerp(raw[i - 1], raw[i], t / d));
            }
            for (int pass = 0; pass < 3; pass++)
            {
                var smooth = new List<Vector3>(way);
                for (int i = 0; i < way.Count; i++)
                {
                    var sum = Vector3.zero;
                    int count = 0;
                    for (int k = Mathf.Max(0, i - 4); k <= Mathf.Min(way.Count - 1, i + 4); k++) { sum += way[k]; count++; }
                    smooth[i] = sum / count;
                }
                way = smooth;
            }
            int keep = Mathf.Min(way.Count, Mathf.RoundToInt(length / step));
            return way.GetRange(0, keep);
        }
    }
}
