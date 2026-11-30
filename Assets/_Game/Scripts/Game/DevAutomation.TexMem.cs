using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

namespace Stealth.Game
{
    public partial class DevAutomation
    {
        /// <summary>
        /// The scenario "texmem" (2026-11-30, the stalls at texture size Full): once the house is up, every texture in
        /// memory by kind (2D, arrays, render targets, cubes) and the biggest ones by name, with their size, format and
        /// whether they stream their mipmaps. What fills the card. Run with MYSETTINGS=1 for the player's own texture size.
        /// </summary>
        IEnumerator TexMemScenario()
        {
            yield return new WaitForSeconds(12f); // (the house built, its pictures taken)
            Log($"texmem: texture size {Stealth.Player.GameSettings.TextureSize}, mip limit {QualitySettings.globalTextureMipmapLimit}, streaming {QualitySettings.streamingMipmapsActive} (budget {QualitySettings.streamingMipmapsMemoryBudget} MB)");
            Log($"texmem: model map slices shown now {Stealth.Level.ShapeMaps.SlicesInUse()} of {(Shader.GetGlobalTexture("_ShapeNormals") is Texture2DArray arr ? arr.depth : 0)}");
            var all = Resources.FindObjectsOfTypeAll<Texture>().Select(t => (t, bytes: Profiler.GetRuntimeMemorySizeLong(t))).ToList();
            foreach (var g in all.GroupBy(x => x.t.GetType().Name).OrderByDescending(g => g.Sum(x => x.bytes)))
                Log($"texmem: {g.Key}: {g.Count()} textures, {g.Sum(x => x.bytes) / 1048576} MB");
            var t2 = all.Where(x => x.t is Texture2D).ToList();
            Log($"texmem: Texture2D streaming {t2.Count(x => ((Texture2D)x.t).streamingMipmaps)} of {t2.Count}, {t2.Where(x => ((Texture2D)x.t).streamingMipmaps).Sum(x => x.bytes) / 1048576} MB");
            foreach (var g in t2.GroupBy(x => $"{x.t.width}x{x.t.height} {((Texture2D)x.t).format}").OrderByDescending(g => g.Sum(x => x.bytes)).Take(12))
                Log($"texmem: size {g.Key}: {g.Count()} textures, {g.Sum(x => x.bytes) / 1048576} MB");
            foreach (var (t, bytes) in all.OrderByDescending(x => x.bytes).Take(40))
                Log($"texmem: {bytes / 1048576.0:0.0} MB {t.GetType().Name} '{t.name}' {t.width}x{t.height} mips {t.mipmapCount}{(t is Texture2D d && d.streamingMipmaps ? " streams" : "")}");
        }
    }
}
