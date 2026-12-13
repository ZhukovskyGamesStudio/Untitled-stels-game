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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): DarkBoxScenario, FogScenario.
    /// </summary>
    public sealed class DarkBoxScenarios : DevScenarioSet
    {
        internal DarkBoxScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// Light must not leak: a closed box (wall and slab prefabs, no windows) in the lit lobby, a plant inside, a plant and
        /// a lit desk lamp on its roof, a floor lamp right outside. Inside the frame must be black; outside — not.
        /// </summary>
        internal IEnumerator DarkBoxScenario()
        {
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            var art = GameManager.Instance.Art;
            var c = ActiveLevel.Layout.HatchPosition + new Vector3(0f, 0f, 2.6f);
            const float inner = 1.6f, height = 2.3f, t = LevelMetrics.WallThickness;
            var parts = new List<GameObject>();
            GameObject Piece(GameObject prefab, Vector3 center, Vector3 size)
            {
                var go = Object.Instantiate(prefab, center, Quaternion.identity);
                go.transform.localScale = size;
                parts.Add(go);
                return go;
            }
            float h = inner / 2f + t / 2f;
            Piece(art.WallBlock, c + new Vector3(0, height / 2f, h), new Vector3(inner + 2 * t, height, t));
            Piece(art.WallBlock, c + new Vector3(0, height / 2f, -h), new Vector3(inner + 2 * t, height, t));
            Piece(art.WallBlock, c + new Vector3(h, height / 2f, 0), new Vector3(t, height, inner));
            Piece(art.WallBlock, c + new Vector3(-h, height / 2f, 0), new Vector3(t, height, inner));
            Piece(art.FloorSlab, c + new Vector3(0, -0.05f, 0), new Vector3(inner + 2 * t, 0.2f, inner + 2 * t));
            Piece(art.FloorSlab, c + new Vector3(0, height + t / 2f, 0), new Vector3(inner + 2 * t, t, inner + 2 * t));
            parts.Add(Object.Instantiate(art.Plant, c + new Vector3(0.45f, 0.05f, 0.45f), Quaternion.identity));             // inside
            parts.Add(Object.Instantiate(art.Plant, c + new Vector3(-0.4f, height + t, 0f), Quaternion.identity));           // on the roof
            parts.Add(Object.Instantiate(art.DeskLamp, c + new Vector3(0.4f, height + t, 0f), Quaternion.Euler(0, 180f, 0))); // lit lamp on the roof
            parts.Add(Object.Instantiate(art.FloorLamp, c + new Vector3(h + 0.45f, 0f, 0f), Quaternion.identity));           // right outside
            Physics.SyncTransforms();

            // The lobby's ceiling lamp from below: the panels must glow.
            var lampPos = ActiveLevel.Layout.HatchPosition + Vector3.up * LevelMetrics.WallHeight;
            LookAtFrom(new Pose(ActiveLevel.Layout.HatchPosition + new Vector3(-2.2f, 0.05f, -1.2f), Quaternion.LookRotation(Vector3.forward)), lampPos);
            yield return new WaitForSeconds(0.5f);
            yield return Shot("lamp_from_below");
            foreach (var rl in Object.FindObjectsByType<RoomLight>())
            {
                if (Vector3.Distance(rl.transform.position, lampPos) > 1f) continue;
                var block = new MaterialPropertyBlock();
                foreach (var p in rl.Panels)
                {
                    p.GetPropertyBlock(block);
                    Log($"lamp panel {p.name}: enabled={p.enabled} visible={p.isVisible} mat={p.sharedMaterial?.name} emission(block)={block.GetColor("_EmissionColor")} " +
                        $"emission(mat)={p.sharedMaterial?.GetColor("_EmissionColor")} keyword={p.sharedMaterial?.IsKeywordEnabled("_EMISSION")} pos={p.bounds.center}");
                }
                Log($"lamp light: enabled={rl.Lamp.enabled} intensity={rl.Lamp.intensity:0.00} mask={rl.Lamp.cullingMask} shadows={rl.Lamp.shadows}");
            }

            // Inside, looking at the plant in the corner.
            var inside = c + new Vector3(-0.35f, 0.05f, -0.35f);
            LookAtFrom(new Pose(inside, Quaternion.LookRotation(Flat(new Vector3(0.8f, 0, 0.8f)))), c + new Vector3(0.45f, 0.6f, 0.45f));
            yield return new WaitForSeconds(1.5f); // fog settles to the indoor colour
            var (maxIn, meanIn) = MeasureFrame();
            float lightIn = Perception.IlluminationOf(Me);
            yield return Shot("inside");

            // Which light leaks? Switch the suspects off one group at a time.
            var moon = Object.FindObjectsByType<Light>();
            void Only(System.Func<Light, bool> off, bool on)
            {
                foreach (var l in moon) if (off(l)) l.enabled = on;
                foreach (var r in Object.FindObjectsByType<RoomLight>()) if (off(r.Lamp)) r.enabled = on;
            }
            var groups = new (string name, System.Func<Light, bool> pick)[]
            {
                ("moon", l => l.type == LightType.Directional),
                ("room lamps", l => l.GetComponentInParent<RoomLight>() != null),
                ("floor/desk lamps", l => l.transform.parent != null && (l.transform.parent.name.Contains("FloorLamp") || l.transform.parent.name.Contains("DeskLamp"))),
                ("everything else", l => l.type != LightType.Directional && l.GetComponentInParent<RoomLight>() == null),
            };
            foreach (var (name, pick) in groups)
            {
                Only(pick, false);
                yield return null;
                var (mx, mn) = MeasureFrame();
                Log($"darkbox: without {name}: max {mx:0.000} mean {mn:0.0000}");
                Only(pick, true);
            }
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            yield return null;
            var (fx, fm) = MeasureFrame();
            Log($"darkbox: without fog: max {fx:0.000} mean {fm:0.0000}");
            RenderSettings.fog = fog;

            // Control: outside the box, looking at it.
            var outside = c + new Vector3(-2.2f, 0.05f, -2.2f);
            LookAtFrom(new Pose(outside, Quaternion.LookRotation(Flat(c - outside))), c + Vector3.up * 1.2f);
            yield return new WaitForSeconds(0.5f);
            var (maxOut, meanOut) = MeasureFrame();
            yield return Shot("outside");

            bool black = maxIn < 0.02f;
            Log($"darkbox: inside max {maxIn:0.000} mean {meanIn:0.0000} light on player {lightIn:0.000} → {(black ? "BLACK" : "LIGHT LEAKS")}; " +
                $"outside max {maxOut:0.000} mean {meanOut:0.000}");
            foreach (var p in parts) Object.Destroy(p);
        }

        /// <summary>The gas outside: a few steps from the house it must be gone in the fog.</summary>
        internal IEnumerator FogScenario()
        {
            DevFlags.SkipGracePeriod = true;
            DevFlags.Peaceful = true;
            var layout = ActiveLevel.Layout;
            // The middle of the south facade (z = 0), looking at it from outside.
            var facade = new Vector3(layout.SizeX / 2f, 0f, 0f);
            foreach (float d in new[] { 1f, 2f, 4f, 8f })
            {
                var at = facade + new Vector3(0.7f, 0.05f, -d);
                LookAtFrom(new Pose(at, Quaternion.LookRotation(Vector3.forward)), facade + Vector3.up * 1.5f);
                yield return new WaitForSeconds(1.5f);
                float fog = FogShare();
                Log($"fog: {d:0} m from the house — {fog * 100f:0}% of the view is gas (density {RenderSettings.fogDensity:0.00})");
                yield return Shot($"fog_{d:0}m");
            }
        }

        /// <summary>
        /// Share of the camera's frame that is the same flat colour as its middle — fog swallows everything into one tone
        /// (compared after post-processing, so no need to know the exact fog colour on screen).
        /// </summary>
        static float FogShare()
        {
            var cam = Me.Camera;
            var rt = RenderTexture.GetTemporary(160, 90, 24);
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = null;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            // The middle half of the frame (the vignette darkens the edges).
            var mid = tex.GetPixel(rt.width / 2, rt.height / 2);
            int same = 0, all = 0;
            for (int y = rt.height / 4; y < rt.height * 3 / 4; y++)
                for (int x = rt.width / 4; x < rt.width * 3 / 4; x++)
                {
                    var p = tex.GetPixel(x, y);
                    all++;
                    if (Mathf.Abs(p.r - mid.r) + Mathf.Abs(p.g - mid.g) + Mathf.Abs(p.b - mid.b) < 0.08f) same++;
                }
            Object.Destroy(tex);
            return same / (float)all;
        }

        /// <summary>Renders the player's camera (no UI) and returns the brightest pixel and the mean brightness, 0..1.</summary>
        internal static (float max, float mean) MeasureFrame()
        {
            var cam = Me.Camera;
            var rt = RenderTexture.GetTemporary(320, 180, 24);
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = old;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            float max = 0f, sum = 0f;
            var px = tex.GetPixels();
            foreach (var p in px)
            {
                float l = 0.2126f * p.r + 0.7152f * p.g + 0.0722f * p.b;
                max = Mathf.Max(max, l);
                sum += l;
            }
            Object.Destroy(tex);
            return (max, sum / px.Length);
        }
    }
}
