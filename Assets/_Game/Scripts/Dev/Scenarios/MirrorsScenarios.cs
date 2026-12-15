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
using System.IO;
using System.Linq;
using System;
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
using static Stealth.Dev.RoomExportScenarios;
using static Stealth.Dev.SheensScenarios;
using static Stealth.Dev.SkyScenarios;
using static Stealth.Dev.TonemapScenarios;
using static Stealth.Dev.WalkRecordScenarios;
using static Stealth.Dev.WeatherScenarios;

using Object = UnityEngine.Object;

namespace Stealth.Dev
{
    /// <summary>
    /// Autopilot scenarios of the picture's light and surfaces (see <see cref="DevAutomation"/>): MirrorsScenario.
    /// </summary>
    public sealed class MirrorsScenarios : DevScenarioSet
    {
        internal MirrorsScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "mirrors" (2026-12-13): the live mirror (<see cref="LiveMirror"/>) against the room probe's picture.
        /// A house of the kind given (-housekind, flats by default); before each of its first mirrors (-count, 4) the player
        /// stands 1.2 m out and looks at it: shot "live", then the live mirror off ("probe") with the frame time with it and
        /// without, then nearer and aside ("near"), then turned round to the room the mirror shows ("back": its brightness
        /// against the reflection's). Rendering only; robots frozen.
        /// </summary>
        internal IEnumerator MirrorsScenario()
        {
            DevFlags.FreezeRobots = true;
            Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
            var kind = System.Enum.TryParse<HouseKind>(Arg("-housekind"), out var k) ? k : HouseKind.Apartments;
            int count = int.TryParse(Arg("-count"), out int n) ? n : 4;
            yield return new WaitForSeconds(6f);
            var before = ActiveLevel.Layout;
            GameManager.Instance.StartHouseServer(kind);
            float t0 = Time.realtimeSinceStartup;
            while ((ActiveLevel.Layout == null || ActiveLevel.Layout == before) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            yield return new WaitForSeconds(8f);
            var live = Object.FindAnyObjectByType<LiveMirror>();
            Log($"mirrors: {LiveMirror.Mirrors.Count} mirrors, live mirror {(live != null ? "present" : "missing")}");
            int shots = 0;
            bool entered = false;
            for (int i = 0; i < LiveMirror.Mirrors.Count && shots < count; i++)
            {
                var glass = LiveMirror.Mirrors[i];
                if (glass == null || !glass.enabled || !glass.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null) continue;
                var room = ActiveLevel.Layout.RoomAt(glass.transform.position);
                // the face, seen from the room's middle (its glass side)
                var probe = room != null ? room.Center + Vector3.up * 1.5f : glass.transform.position + glass.transform.forward;
                var face = MirrorMath.FaceOf(mf.sharedMesh.bounds, glass.transform.localToWorldMatrix, probe);
                var side = Vector3.Cross(Vector3.up, face.Normal).normalized;
                float floor = LevelLayout.FloorY(room != null ? room.Floor : 0) + 0.05f;
                foreach (var (tag, outward, aside) in new[] { ("live", 1.2f, 0.05f), ("near", 0.7f, 0.15f) })
                {
                    var stand = face.Centre + face.Normal * outward + side * aside;
                    stand.y = floor;
                    LookAtFrom(new Pose(stand, Quaternion.LookRotation(Flat(face.Centre - stand))), face.Centre);
                    yield return new WaitForSeconds(entered ? 0.8f : 5f);
                    entered = true;
                    yield return Shot($"m{i}_{tag}");
                    if (tag != "live" || live == null) continue;
                    live.enabled = false;
                    live.Mirror.enabled = false;
                    live.View.GetComponent<MeshRenderer>().enabled = false;
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot($"m{i}_probe");
                    float off = 0f;
                    for (int f = 0; f < 120; f++) { yield return null; off += Time.unscaledDeltaTime; }
                    live.enabled = true;
                    yield return new WaitForSeconds(0.3f);
                    float on = 0f;
                    for (int f = 0; f < 120; f++) { yield return null; on += Time.unscaledDeltaTime; }
                    Log($"mirrors: frame {on / 120f * 1000f:F2} ms live, {off / 120f * 1000f:F2} ms without (mirror {i})");
                }
                // the room it faces, looked at straight from before the glass (against its reflection)
                var back = face.Centre + face.Normal * 0.35f;
                back.y = floor;
                LookAtFrom(new Pose(back, Quaternion.LookRotation(Flat(face.Normal))), back + face.Normal * 4f + Vector3.up * 1.4f);
                yield return new WaitForSeconds(0.8f);
                yield return Shot($"m{i}_back");
                shots++;
            }
            Log($"mirrors: {shots} mirrors shot");
        }
    }
}
