using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Stealth.Level;
using Stealth.Player;
using UnityEngine;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "bench" (the user's benchmark, 2026-11-30): in a few rooms of one house the player stands still, then
        /// turns the camera round, each three ways — every light off; the lights on, the rooms' reflection probes off; both on
        /// — 12 s a phase, every frame sampled (<see cref="PerfProfile"/>): each phase's spread and the markers of its long
        /// frames are logged. What a spike is made of, phase by phase. Rendering and perf only.
        /// </summary>
        IEnumerator BenchScenario()
        {
            Application.targetFrameRate = -1;
            QualitySettings.vSyncCount = 0;
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            Me.RequestCheat(Cheat.Invulnerable, true);
            Me.RequestCheat(Cheat.Invisible, true);
            Log($"bench: {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, shadow budget {(DevFlags.ShadowBudget > 0f ? DevFlags.ShadowBudget : LightBudget.Budget)}, texture size {GameSettings.TextureSize}");
            yield return new WaitForSeconds(10f); // (the entry banner, the house's pictures taken at load)
            var l = ActiveLevel.Layout;
            float phase = float.TryParse(Arg("-phase"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float p) ? p : 12f;
            var rooms = l.Rooms.Where(r => r.Floor == 0 && r.Levels == 1 && r.Area >= 12f).OrderByDescending(r => r.Area).Take(3).ToList();
            using var profile = new PerfProfile { SpikeMs = 18f };
            var modes = new (string name, bool lights, bool probes)[] { ("lights off", false, false), ("lights on, probes off", true, false), ("lights on, probes on", true, true) };
            foreach (var r in rooms)
            {
                var b = r.Bounds;
                var far = new Vector3(b.xMax - 0.5f, r.Center.y + 1.2f, b.yMax - 0.5f);
                foreach (bool turning in new[] { false, true })
                    foreach (var (name, lights, probes) in modes)
                    {
                        Lights(lights);
                        DevFlags.NoRoomProbes = !probes;
                        LookFrom(r.Center, far);
                        yield return new WaitForSeconds(1.5f); // (settle: the change itself is not what is measured)
                        string tag = $"room {r.Id} {r.Type}, {(turning ? "turning" : "still")}, {name}";
                        profile.Begin();
                        profile.Tag = tag;
                        profile.Spikes.Clear();
                        for (float t = 0f; t < phase; t += Time.unscaledDeltaTime)
                        {
                            if (turning) Drive(Vector2.zero, look: new Vector2(3f, 0f));
                            profile.Sample();
                            yield return null;
                        }
                        Release();
                        Log($"bench: {tag}: {profile.Spread()}");
                        foreach (var s in profile.Spikes.Take(6)) Log("bench spike " + s);
                    }
            }
            Lights(true);
            DevFlags.NoRoomProbes = false;
            foreach (var line in profile.Top(25)) Log("bench top: " + line);
        }

        readonly List<(Behaviour what, bool was)> m_BenchOff = new();

        /// <summary>Every light of the house off (and the room lamps' own scripts, which would light them again), or back as it was.</summary>
        void Lights(bool on)
        {
            if (on)
            {
                foreach (var (what, was) in m_BenchOff) if (what != null) what.enabled = was;
                m_BenchOff.Clear();
                return;
            }
            foreach (var x in Object.FindObjectsByType<RoomLight>()) { m_BenchOff.Add((x, x.enabled)); x.enabled = false; }
            foreach (var x in Object.FindObjectsByType<Light>()) { m_BenchOff.Add((x, x.enabled)); x.enabled = false; }
        }
    }
}
