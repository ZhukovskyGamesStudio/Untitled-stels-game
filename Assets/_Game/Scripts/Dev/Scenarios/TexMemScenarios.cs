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
    /// Autopilot scenarios (see <see cref="DevAutomation"/>): TexMemScenario.
    /// </summary>
    public sealed class TexMemScenarios : DevScenarioSet
    {
        internal TexMemScenarios(DevAutomation owner) : base(owner) { }

        /// <summary>
        /// The scenario "texmem" (2026-11-30, the stalls at texture size Full): once the house is up, every texture in
        /// memory by kind (2D, arrays, render targets, cubes) and the biggest ones by name, with their size, format and
        /// whether they stream their mipmaps. What fills the card. Run with MYSETTINGS=1 for the player's own texture size.
        /// </summary>
        internal IEnumerator TexMemScenario()
        {
            float readyAt = Time.realtimeSinceStartup; // (the scenario starts once the house stands: the start up to here)
            // -texsize Full: at that texture size (the player's own setting put back at the end)
            var ownSize = Stealth.Player.GameSettings.TextureSize;
            if (System.Enum.TryParse<Stealth.Player.TextureSize>(Arg("-texsize") ?? "", true, out var texSize)) Stealth.Player.GameSettings.TextureSize = texSize;
            yield return new WaitForSeconds(12f); // (the house built, its pictures taken)
            // the baseline of per-house loading (P27): what the game holds besides textures, and how long the start took
            using (var gfx = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "Gfx Used Memory"))
            {
                yield return null;
                long Sum<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Sum(o => Profiler.GetRuntimeMemorySizeLong(o));
                int Count<T>() where T : Object => Resources.FindObjectsOfTypeAll<T>().Length;
                Log($"texmem: baseline house {Stealth.Level.ActiveLevel.Layout?.Kind} — ready {readyAt:0.0} s after start; memory reserved {Profiler.GetTotalReservedMemoryLong() / 1048576} MB, " +
                    $"allocated {Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB, mono {Profiler.GetMonoUsedSizeLong() / 1048576} MB, gfx {(gfx.Valid ? gfx.LastValue / 1048576 : -1)} MB; " +
                    $"textures {Sum<Texture>() / 1048576} MB ({Count<Texture>()}), meshes {Sum<Mesh>() / 1048576} MB ({Count<Mesh>()}), audio {Sum<AudioClip>() / 1048576} MB ({Count<AudioClip>()}), " +
                    $"materials {Count<Material>()}, shaders {Count<Shader>()}, game objects {Count<GameObject>()}");
            }
            Log($"texmem: texture size {Stealth.Player.GameSettings.TextureSize}, mip limit {QualitySettings.globalTextureMipmapLimit}, streaming {QualitySettings.streamingMipmapsActive} (budget {QualitySettings.streamingMipmapsMemoryBudget} MB)");
            Log($"texmem: streaming (P12): {Texture.streamingTextureCount} textures stream, {Texture.streamingTextureLoadingCount} loading; texture memory now {Texture.currentTextureMemory / 1048576} MB, " +
                $"desired {Texture.desiredTextureMemory / 1048576} MB, target {Texture.targetTextureMemory / 1048576} MB, total (every level) {Texture.totalTextureMemory / 1048576} MB, not streaming {Texture.nonStreamingTextureMemory / 1048576} MB");
            var (used, ready, capacity) = Stealth.Level.ShapeLibrary.SlotStats();
            Log($"texmem: model map slices shown now {Stealth.Level.ShapeMaps.SlicesInUse()}; slots {used} used, {ready} loaded, arrays of {capacity} (library {(Shader.GetGlobalTexture("_ShapeNormals") is Texture2DArray arr ? arr.depth : 0)} deep)");
            var all = Resources.FindObjectsOfTypeAll<Texture>().Select(t => (t, bytes: Profiler.GetRuntimeMemorySizeLong(t))).ToList();
            foreach (var g in all.GroupBy(x => x.t.GetType().Name).OrderByDescending(g => g.Sum(x => x.bytes)))
                Log($"texmem: {g.Key}: {g.Count()} textures, {g.Sum(x => x.bytes) / 1048576} MB");
            var t2 = all.Where(x => x.t is Texture2D).ToList();
            Log($"texmem: Texture2D streaming {t2.Count(x => ((Texture2D)x.t).streamingMipmaps)} of {t2.Count}, {t2.Where(x => ((Texture2D)x.t).streamingMipmaps).Sum(x => x.bytes) / 1048576} MB");
            foreach (var g in t2.GroupBy(x => $"{x.t.width}x{x.t.height} {((Texture2D)x.t).format}").OrderByDescending(g => g.Sum(x => x.bytes)).Take(12))
                Log($"texmem: size {g.Key}: {g.Count()} textures, {g.Sum(x => x.bytes) / 1048576} MB");
            // meshes (P27 step 4): made here (merged per house, city, generated) or loaded; readable (a copy in system memory too) or not
            var meshes = Resources.FindObjectsOfTypeAll<Mesh>().Select(m => (m, bytes: Profiler.GetRuntimeMemorySizeLong(m))).ToList();
            foreach (var g in meshes.GroupBy(x => (made: x.m.hideFlags != HideFlags.None || string.IsNullOrEmpty(x.m.name), x.m.isReadable)).OrderByDescending(g => g.Sum(x => x.bytes)))
                Log($"texmem: meshes {(g.Key.made ? "made at run time" : "loaded")}, {(g.Key.isReadable ? "readable" : "not readable")}: {g.Count()}, {g.Sum(x => x.bytes) / 1048576} MB");
            foreach (var (m, bytes) in meshes.OrderByDescending(x => x.bytes).Take(25))
                Log($"texmem: mesh {bytes / 1048576.0:0.0} MB '{m.name}' {m.vertexCount} verts{(m.isReadable ? " readable" : "")}{(m.hideFlags != HideFlags.None ? " flags " + m.hideFlags : "")}");
            foreach (var (t, bytes) in all.OrderByDescending(x => x.bytes).Take(40))
                Log($"texmem: {bytes / 1048576.0:0.0} MB {t.GetType().Name} '{t.name}' {t.width}x{t.height} mips {t.mipmapCount}{(t is Texture2D d && d.streamingMipmaps ? $" streams, level {d.loadedMipmapLevel} loaded" : "")}");
            // the triangles of the house by model (P39: which models a mesh LOD would pay for): copies placed × triangles each,
            // the merged room meshes apart; and the textures by the size of what wears them
            var filters = Object.FindObjectsByType<MeshFilter>().Where(f => f.sharedMesh != null && f.TryGetComponent<MeshRenderer>(out var r) && r.enabled
                && r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                && !Stealth.Level.PropBatches.IsMerged(r)).ToList(); // (a piece merged into its room's batch is drawn by the batch, not itself) // (the per-room shadow meshes apart: the same walls again)
            // (the object a part belongs to: two levels up at most, the prefab's name without "(Clone)")
            string Owner(Transform t) => string.Join("/", new[] { t.parent?.parent?.name, t.parent?.name }.Where(x => x != null).Select(x => x.Replace("(Clone)", "")));
            long Tris(Mesh m) { long t = 0; for (int s = 0; s < m.subMeshCount; s++) t += m.GetIndexCount(s) / 3; return t; }
            var byMesh = filters.GroupBy(f => f.sharedMesh).Select(g => (mesh: g.Key, copies: g.Count(), tris: Tris(g.Key), owner: Owner(g.First().transform))).ToList();
            long all3 = byMesh.Sum(x => x.copies * x.tris);
            // (made at run time: the batcher's "Batch N", the city, the utilities — named, without hide flags)
            var madeMeshes = byMesh.Where(x => x.mesh.hideFlags != HideFlags.None || string.IsNullOrEmpty(x.mesh.name)
                || x.mesh.name.StartsWith("Batch ") || x.mesh.name == "City" || x.mesh.name == "Utilities").ToList();
            Log($"texmem: triangles placed {all3 / 1000} k in {filters.Count} renderers; merged/made at run time {madeMeshes.Sum(x => x.copies * x.tris) / 1000} k in {madeMeshes.Sum(x => x.copies)}");
            foreach (var x in byMesh.Except(madeMeshes).OrderByDescending(x => x.copies * x.tris).Take(30))
                Log($"texmem: tris {x.copies * x.tris / 1000} k = {x.copies} × {x.tris} '{x.owner}/{x.mesh.name}' {x.mesh.bounds.size.x:0.00}x{x.mesh.bounds.size.y:0.00}x{x.mesh.bounds.size.z:0.00} m");
            Stealth.Player.GameSettings.TextureSize = ownSize;
        }
    }
}
