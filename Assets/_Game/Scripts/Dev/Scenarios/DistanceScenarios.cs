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
    /// The scenario "distance": why models lose their form far off. A wardrobe (baked maps) and the storage door's access
    /// kiosk (none) are shot head-on from 3, 6 and 10 m under one rendering variant after another — the smoothing, the
    /// baked maps, the texture size, the baked maps' far detail levels, the filtering, the grime. Houses of other kinds
    /// are started (the cheat's way) until both are found. Rendering only; every variant is put back after its shots.
    /// </summary>
    public sealed class DistanceScenarios : DevScenarioSet
    {
        internal DistanceScenarios(DevAutomation owner) : base(owner) { }

        internal IEnumerator DistanceScenario()
        {
            GameSettings.ShowFps = true;
            GameSettings.VSync = false;
            // (round one shot the kiosk too: every variant alike — it is the wardrobe that tells them apart)
            var wanted = new List<string> { "wardrobe" };
            var kinds = new Queue<HouseKind>(new[] { HouseKind.Apartments, HouseKind.Apartments, HouseKind.Apartments, HouseKind.Apartments, HouseKind.Apartments, HouseKind.Garage });
            for (int house = 0; house < 8 && wanted.Count > 0; house++)
            {
                if (house > 0)
                {
                    if (kinds.Count == 0 || !Me.IsServer) break;
                    var before = ActiveLevel.Layout;
                    var kind = kinds.Dequeue();
                    Log($"distance: starting a {kind} house for {string.Join(", ", wanted)}");
                    GameManager.Instance.StartHouseServer(kind);
                    // (the layout is there from the build's first step, the props only once it stands whole)
                    for (float until = Time.time + 90f; Time.time < until && (ActiveLevel.Layout == before || !ActiveLevel.Ready);) yield return null;
                    yield return new WaitForSeconds(4f);
                }
                Me.Cheats.RequestCheat(Cheat.KillRobots, true);
                Me.Cheats.RequestCheat(Cheat.Invulnerable, true);
                yield return new WaitForSeconds(1f);

                var targets = new List<(string name, Transform t, float height)>();
                if (wanted.Contains("wardrobe"))
                {
                    var w = ActiveLevel.Props.FirstOrDefault(p => p != null && p.name.Contains("Wardrobe"))?.transform
                        ?? Object.FindObjectsByType<Items.Storage>(FindObjectsSortMode.None).Select(s => s.transform).FirstOrDefault(s => s.name.Contains("Wardrobe"));
                    Log($"distance: {ActiveLevel.Props.Count} props ({string.Join(", ", ActiveLevel.Props.Where(p => p != null).Select(p => p.name.Replace("(Clone)", "")).Distinct().Take(40))})");
                    if (w != null) targets.Add(("wardrobe", w, 1.0f));
                }
                if (wanted.Contains("kiosk"))
                {
                    var k = Object.FindObjectsByType<SecurityTerminal>(FindObjectsSortMode.None).FirstOrDefault(s => s.Access != null && s.Access.activeInHierarchy);
                    if (k != null) targets.Add(("kiosk", k.transform, 0.9f));
                }
                if (targets.Count == 0) { Log("distance: none in this house"); continue; }
                foreach (var t in targets) wanted.Remove(t.name);
                yield return ShootDistances(targets);
            }
            if (wanted.Count > 0) Log($"distance: FAIL — not found: {string.Join(", ", wanted)}");
            Log("distance: done");
        }

        IEnumerator ShootDistances(List<(string name, Transform t, float height)> targets)
        {
            var l = ActiveLevel.Layout;
            var lit = new HashSet<int>();
            void Light(Vector3 at, float floorY)
            {
                var r = l.RoomAt(new Vector3(at.x, floorY + 0.3f, at.z));
                if (r != null && r.Dark && Me.IsServer && lit.Add(r.Id)) GameManager.Instance?.Features.SwitchLightsServer(r.Id);
            }
            var views = new List<(string name, Vector3 feet, Vector3 target)>();
            foreach (var (name, t, height) in targets)
            {
                var target = t.position + Vector3.up * height;
                Light(t.position, t.position.y);
                // back along its front until a wall or a piece stands in the way (the player's own body is no obstacle),
                // at knee and head height; of the directions within 60° of its front, the one open furthest
                float Clear(Vector3 dir, float d)
                {
                    float reach = d;
                    foreach (float y in new[] { 0.5f, 1.5f })
                        foreach (var hit in Physics.RaycastAll(t.position + Vector3.up * y + dir * 0.5f, dir, d, ~0, QueryTriggerInteraction.Ignore))
                            if (hit.collider.GetComponentInParent<PlayerController>() == null) reach = Mathf.Min(reach, hit.distance + 0.5f - 0.45f);
                    return reach;
                }
                var ahead = Flat(t.forward).normalized;
                var front = Enumerable.Range(-4, 9).Select(i => Quaternion.Euler(0f, i * 15f, 0f) * ahead)
                    .OrderByDescending(dir => Clear(dir, 10f)).ThenBy(dir => Vector3.Angle(dir, ahead)).First();
                Log($"distance: {name} shot {Vector3.SignedAngle(ahead, front, Vector3.up):0}° off its front");
                foreach (float d in new[] { 3f, 6f, 10f })
                {
                    float reach = Clear(front, d);
                    if (reach < 1.5f) { Log($"distance: {name} {d} m — blocked at {reach:0.0} m"); continue; }
                    var feet = t.position + front * reach;
                    feet.y = t.position.y + 0.05f;
                    Light(feet, t.position.y);
                    views.Add(($"{name}_{d:0}m", feet, target));
                    if (reach < d - 0.3f) Log($"distance: {name} {d} m only {reach:0.0} m (a wall)");
                }
            }
            foreach (var (name, feet, target) in views) Log($"distance: view {name} from {feet:0.00} to {target:0.00}");
            Log($"distance: settings — smoothing {GameSettings.Smoothing}, texture size {GameSettings.TextureSize}, aniso {QualitySettings.anisotropicFiltering}");
            // (the entry banner, shown when the player first stands in the house, goes first)
            if (views.Count > 0) LookAtFrom(new Pose(views[0].feet, Quaternion.LookRotation(Flat(views[0].target - views[0].feet))), views[0].target);
            yield return new WaitForSeconds(8f);

            // (a player strips STP's compute shaders unless the asset picks it when built: a test build picks it, and
            // every variant but STP's runs as the game does, without it)
            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var filter = urp != null ? urp.upscalingFilter : UpscalingFilterSelection.Auto;
            if (urp != null && filter == UpscalingFilterSelection.STP) urp.upscalingFilter = UpscalingFilterSelection.Auto;
            var variants = DistanceVariants().ToList();
            variants.Add((variants[0].Item1 + "_again", variants[0].Item2));
            foreach (var (label, apply) in variants)
            {
                var undo = apply();
                yield return new WaitForSeconds(0.6f);
                // the variant's cost: the mean frame over 3 s at the middle view (one frame's counter is noise)
                if (views.Count > 0)
                {
                    var (_, mf, mt) = views[views.Count / 2];
                    LookAtFrom(new Pose(mf, Quaternion.LookRotation(Flat(mt - mf))), mt);
                    yield return new WaitForSeconds(0.5f);
                    float sum = 0f, worst = 0f; int frames = 0;
                    for (float until = Time.realtimeSinceStartup + 3f; Time.realtimeSinceStartup < until;)
                    {
                        yield return null;
                        sum += Time.unscaledDeltaTime; worst = Mathf.Max(worst, Time.unscaledDeltaTime); frames++;
                    }
                    Log($"distance: frame {label}: mean {sum / Mathf.Max(1, frames) * 1000f:0.00} ms, worst {worst * 1000f:0.0} ms over {frames} frames");
                }
                foreach (var (name, feet, target) in views)
                {
                    LookAtFrom(new Pose(feet, Quaternion.LookRotation(Flat(target - feet))), target);
                    yield return new WaitForSeconds(0.8f);
                    yield return Shot($"{name}_{label}");
                    // and while strafing slowly (the temporal filters lose most in motion)
                    Drive(new Vector2(0.35f, 0f));
                    yield return new WaitForSeconds(0.4f);
                    yield return Shot($"{name}_{label}_move");
                    Release();
                    yield return new WaitForSeconds(0.2f);
                }
                undo?.Invoke();
                yield return null;
            }
            if (urp != null) urp.upscalingFilter = filter; // (in the editor the asset is the project's own)
        }

        /// <summary>The variants of the "distance" scenario: a name and what to change (it returns how to put it back).</summary>
        static IEnumerable<(string, System.Func<System.Action>)> DistanceVariants()
        {
            System.Action Smooth(Smoothing s)
            {
                var was = GameSettings.Smoothing;
                GameSettings.Smoothing = s;
                return () => GameSettings.Smoothing = was;
            }
            System.Action TexSize(TextureSize s)
            {
                var was = GameSettings.TextureSize;
                GameSettings.TextureSize = s;
                return () => GameSettings.TextureSize = was;
            }
            System.Action OldTextures()
            {
                bool was = DevFlags.OldTextures;
                DevFlags.OldTextures = true;
                return () => DevFlags.OldTextures = was;
            }
            // the baked maps read finer detail levels than the distance asks (their far levels, where islands mix, unused)
            System.Action ShapesSharp(float bias)
            {
                var arrays = new[] { "_ShapeNormals", "_ShapeMasks" }.Select(n => Shader.GetGlobalTexture(n)).Where(x => x != null).ToList();
                var was = arrays.Select(a => a.mipMapBias).ToList();
                foreach (var a in arrays) a.mipMapBias = bias;
                Debug.Log($"[AUTOTEST distance] shape arrays sharpened: {arrays.Count} ({string.Join(", ", arrays.Select(a => $"{a.name} {a.width} mips {a.mipmapCount}"))})");
                return () => { for (int i = 0; i < arrays.Count; i++) if (arrays[i] != null) arrays[i].mipMapBias = was[i]; };
            }
            System.Action Aniso()
            {
                var was = QualitySettings.anisotropicFiltering;
                QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
                Texture.SetGlobalAnisotropicFilteringLimits(16, 16);
                return () => { QualitySettings.anisotropicFiltering = was; Texture.SetGlobalAnisotropicFilteringLimits(9, 16); }; // (the project forces it on already: 9 is the engine's forced minimum)
            }
            System.Action NoGrime()
            {
                var was = new List<(Material, string, float)>();
                var seen = new HashSet<Material>();
                foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null || !seen.Add(m) || m.shader == null || m.shader.name != "Stealth/Surface") continue;
                        foreach (var p in new[] { "_EdgeWear", "_Smudges", "_Stains", "_Streaks", "_Scratches", "_Corners" })
                            if (m.HasProperty(p)) { was.Add((m, p, m.GetFloat(p))); m.SetFloat(p, 0f); }
                    }
                return () => { foreach (var (m, p, v) in was) if (m != null) m.SetFloat(p, v); };
            }
            // round one (2026-11-29): smoothing off was the only variant that kept the panels and the doors' gap crisp far
            // off — the baked maps, their far levels, the texture size, the filtering and the grime changed nothing. Kept
            // for later: 2_no_shapes OldTextures, 3_tex_full TexSize(Full), 4_shapes_sharp ShapesSharp(-3), 5_aniso16 Aniso, 6_no_grime NoGrime.
            // Round two: the temporal filter's own tuning (PlayerConfig.Picture, read every frame by ScreenSmoothing).
            System.Action Taa(float? history = null, float? clamp = null, float? sharpen = null, float? mip = null)
            {
                var t = Tuning.Player.Picture;
                var was = (t.History, t.Clamp, t.Sharpen, t.MipBias);
                if (history.HasValue) t.History = history.Value;
                if (clamp.HasValue) t.Clamp = clamp.Value;
                if (sharpen.HasValue) t.Sharpen = sharpen.Value;
                if (mip.HasValue) t.MipBias = mip.Value;
                Debug.Log($"[AUTOTEST distance] taa history {t.History} clamp {t.Clamp} sharpen {t.Sharpen} mip {t.MipBias}");
                return () => (t.History, t.Clamp, t.Sharpen, t.MipBias) = was;
            }
            _ = (System.Func<System.Action>)OldTextures; _ = (System.Func<float, System.Action>)ShapesSharp; _ = (System.Func<System.Action>)Aniso; _ = (System.Func<System.Action>)NoGrime; _ = (System.Func<TextureSize, System.Action>)TexSize;
            // Round three (after the research, Docs/Research/Antialiasing beyond Unity URP.md): the candidates side by side —
            // the temporal filter's quality 3 (no Gaussian centre filter), tuned, Unity's STP at render scale 1, MSAA 4x
            // (round two kept: 2_smaa, 3_mip_half, 4_mip_one, 6_history_08, 7_clamp_06 — little or nothing)
            System.Action Quality(int q)
            {
                var t = Tuning.Player.Picture;
                int was = t.Quality;
                t.Quality = q;
                return () => t.Quality = was;
            }
            UniversalRenderPipelineAsset Urp() => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            System.Action Stp()
            {
                var a = Urp();
                if (a == null) { Debug.Log("[AUTOTEST distance] stp: no URP asset"); return null; }
                var (filter, scale) = (a.upscalingFilter, a.renderScale);
                a.upscalingFilter = UpscalingFilterSelection.STP;
                a.renderScale = 1f;
                Debug.Log($"[AUTOTEST distance] stp on {a.name}: filter {a.upscalingFilter}, scale {a.renderScale}");
                return () => { a.upscalingFilter = filter; a.renderScale = scale; };
            }
            System.Action Msaa(int samples)
            {
                var a = Urp();
                if (a == null) return null;
                int was = a.msaaSampleCount;
                a.msaaSampleCount = samples;
                var smooth = Smooth(Smoothing.Off); // (the temporal filter does not run with MSAA)
                Debug.Log($"[AUTOTEST distance] msaa {a.msaaSampleCount} on {a.name}");
                return () => { a.msaaSampleCount = was; smooth(); };
            }
            _ = (System.Func<System.Action>)OldTextures; _ = (System.Func<float, System.Action>)ShapesSharp; _ = (System.Func<System.Action>)Aniso; _ = (System.Func<System.Action>)NoGrime; _ = (System.Func<TextureSize, System.Action>)TexSize;
            // Round four: the temporal filter over more pixels than the screen (render scale above 1: URP draws bigger and
            // shrinks to the screen). Round three's STP and MSAA kept as Stp, Msaa(4); quality 3 as Quality(3).
            System.Action Scale(float scale)
            {
                var a = Urp();
                if (a == null) return null;
                float was = a.renderScale;
                a.renderScale = scale;
                Debug.Log($"[AUTOTEST distance] render scale {a.renderScale} on {a.name}");
                return () => a.renderScale = was;
            }
            _ = (System.Func<System.Action>)Stp; _ = (System.Func<int, System.Action>)Msaa;
            yield return ("0_taa_now", () => null);
            yield return ("1_off", () => Smooth(Smoothing.Off));
            yield return ("2_taa_x125", () => Scale(1.25f));
            yield return ("3_taa_x15", () => Scale(1.5f));
            yield return ("4_taa_x2", () => Scale(2f));
            yield return ("5_taa_x15_q3", Together(() => Scale(1.5f), () => Quality(3)));
        }

        static System.Func<System.Action> Together(params System.Func<System.Action>[] parts) => () =>
        {
            var undo = parts.Select(p => p()).ToList();
            return () => { for (int i = undo.Count - 1; i >= 0; i--) undo[i]?.Invoke(); };
        };
    }
}
