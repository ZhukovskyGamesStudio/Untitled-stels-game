# Runtime "baked" lamp light for procedural houses — research (2026-12-05)

Read-only research. "GUESS" marks numbers not measured anywhere.

## 1. What Unity itself can bake in a player build

| API | Player build? | Notes |
|---|---|---|
| Progressive / Compute Light Baker, `Lightmapping.Bake*` | No | Editor. Unity docs: lightmap data "cannot change at runtime"; realtime lights can only be added on top. |
| APV + Lighting Scenarios | Bake: no. Switch/blend: yes | Scenarios are baked in the editor; at runtime you only pick/blend (`ProbeReferenceVolume`, `BlendLightingScenario`), and only *indirect* probe light changes. Probe positions must match. Useless for houses generated at runtime. |
| `UnityEngine.LightTransport.IProbeIntegrator` | Interface is in `UnityEngine.CoreModule`, but the only documented implementation `RadeonRaysProbeIntegrator` (OpenCL) is in **`UnityEditor.CoreModule`** | No shipped player-side integrator. |
| SRP Core `Runtime/PathTracing` (`BakeLightmap`, `BakeLightmapDriver`, `UnityComputeProbeIntegrator`, `UnityComputeWorld`) — the new Compute Light Baker's code | asmdef `Unity.PathTracing.Runtime` *does* compile for `WindowsStandalone64` | All classes are `internal`; `InternalsVisibleTo` lists only Unity assemblies and test names (`Assembly-CSharp-testable`, `Unity.PathTracing.Runtime.Tests`…). Reachable only by naming our asmdef like a Unity test assembly — unsupported hack, scene-input extraction is editor-side, churns every alpha. Checked locally in `Library/PackageCache/com.unity.render-pipelines.core@2d66c71e606e/Runtime/PathTracing/AssemblyInfo.cs`. |
| SRP Core `Runtime/UnifiedRayTracing` (`RayTracingContext`, `IRayTracingAccelStruct`, `IRayTracingShader`) | **Yes, public** | `RayTracingBackend.Compute` needs only `SystemInfo.supportsComputeShaders` → DX11/DX12 without RT cores. A supported way to write our *own* ray-traced bake (`.urtshader`). |
| URP Surface Cache GI (`SurfaceCacheGIRendererFeature`, behind `SURFACE_CACHE`) | Yes (preview, target 6.7 LTS) | Indirect diffuse only, built on URT, compute fallback. Already tried and rolled back here (Backlog P8). Does not remove the cost of direct-light shadows. Reports: shimmer for interior key lights, temporal lag. |

**Conclusion 1:** there is no supported Unity runtime lightmapper. Runtime baking means writing our own, which is simple for *direct* lamp light because we already have the main ingredient: a per-lamp static shadow (depth) cache.

## 2. Alternatives

### (a) APV with Lighting Scenarios — ruled out
Editor bake only, indirect only, fixed probe layout.

### (b) Per-room SH probe grids from our own compute shader
Feasible (URT compute backend, or ray-march a voxelised house). But SH is low-frequency: no furniture shadows, soft "ambient" look. Good for *indirect* light / for robots and players. Does not replace direct shadows. We already have RoomFill for fill light.

### (c) Lamp-separable lightmaps (rasterise in lightmap UV, shade each texel against the lamp's cached cube shadow map)
- Works, cheap to bake: about 60 lamps × 6 cube faces of depth at load, then one compute/raster pass per room. GUESS: under 1 s of GPU on a 3070, can be spread over frames during the drive. A bake can afford 32–64 PCF/Poisson taps, which gives soft, "baked-looking" shadows.
- Runtime cost: one lightmap fetch for all of a room's lamps (re-sum the combined map only when a lamp changes; flicker in its own channel).
- Weak points:
  1. **Lightmap UVs.** UV1 (`mesh.uv2`) is already used by the model shape maps (`MeshBatcher.cs:229`), so lightmap UVs need a third channel (TEXCOORD2). Prefab FBX can get them in the editor (`Unwrapping.GenerateSecondaryUVSet` / import "Generate Lightmap UVs"; editor-only). Scaled wall cubes need world-space box projection. Per-room chart packing happens at runtime. MeshBatcher has to carry and remap the UVs. Seams and bleeding need dilation.
  2. **Diffuse only:** the lamp's specular highlight is lost unless the realtime light still shades.
  3. **Dynamic receivers** (robots, players) need a separate path (probes).
- Memory: a house of about 40 rooms × about 250 m² = about 10k m². At 10 texels/m that is about 1 M texels; at 20 texels/m about 4 M. Irradiance RGBA16F per 4-lamp channel = 8–32 MB; a scalar per lamp is less. Cheap.
- Prior art: sugi-cho/unity-runtime-lightmap (URP, Render Graph). It renders URP lighting with realtime shadows into UV2 at runtime. Small project, no licence shown, no numbers. Use it as a reference only.

### (d) Static shadow cache, scaled up (what we have)
Static casters are already rendered once. The remaining 0.35 ms/lamp is per-pixel shadow sampling (cube/atlas PCF), the light's shading and dynamic casters. Pushing to 30+ cached lamps runs into memory (e.g. 30 × 6 × 512² × 2 B ≈ 94 MB) and still pays per-pixel PCF per lamp. Small further wins: fewer PCF taps or lower resolution for far lamps, dynamic casters only for the nearest 2–3 lamps. GUESS: at most 1.5× more lamps for the same cost.

### (e) Shadowmask-style hybrid — RECOMMENDED shape
Keep every lamp a realtime Forward+ light (on, off, alarm colour and flicker stay free and exact, specular kept). Remove its shadow map and multiply by a **baked per-lamp visibility** (0–1), made at load from the lamp's cached cube depth. Unity's own Mixed/Shadowmask mode works this way (up to 4 overlapping lights per texel, RGBA8), only baked in the editor. We have our own shader (`Stealth/Surface`), so we can add the lookup.
Where to store the visibility:
- **e1. Room-bounded 3D volumes (no UVs).** Each room gets a 3D texture (≈10 cm voxels, 4 lamp channels RGBA8; 6×6×3 m room ≈ 430 KB; house ≈ 15–20 MB). A pixel samples the volume of the room it belongs to. A wall therefore can never leak, because a room's volume only knows lamps that reach it. The same lookup serves robots and players, with no UV work and no MeshBatcher changes. Downsides: 10 cm blur, so thin legs give soft, vague shadows (ContactShadows helps). Needs a normal offset of about 1 voxel against self-shadowing.
- **e2. UV-space mask:** sharper, but has all the UV problems of (c).
- **Doors:** bake with doors open and store which doorway a neighbour-room voxel sees the lamp through. The shader multiplies by that door's openness (a per-door value in a buffer). The door leaf's own swinging shadow only comes from the few real shadow maps.
- **Dynamic casters** (robots, players, open door leaves): real shadow maps only for the N = 2–3 nearest or most important lamps, like now. Beyond that, dynamic objects cast no lamp shadow (acceptable in most games of this kind).

## 3. Third-party
- **Bakery, Magic Light Probes:** editor-only bakers. Not usable for runtime houses. (From memory; not re-checked.)
- **glim** (GitHub): Vulkan GPU baker run from an editor menu. Not runtime.
- **sugi-cho/unity-runtime-lightmap:** the only runtime URP lightmap baker found (see (c)).
- **Radiant GI** (screen-space), **Lumina GI** (voxel, SEGI-derived, geometry shaders), **H-Trace WSGI** (world-space, mainly HDRP; anecdotally about 800 MB VRAM for a 40 m range), **SEGI** (old), **DDGI** ports: all add *indirect* GI and still need shadowed direct lights to stop leaks. They cost GPU rather than saving it. They don't fit the problem. A DiGRA paper on URP GI found SSGI the slowest, with radiance cascades and realtime lightmaps far faster.

## 4. Ranked recommendation

1. **(e1) Baked per-lamp visibility volumes + unshadowed Forward+ lamps + 2–3 real shadowed lamps for dynamic casters.** Effort: about 1.5–3 weeks (bake compute from the existing cube cache, room volume atlas, shader lookup in Stealth/Surface and the character shaders, door factors, LightBudget change). Risks: voxel blur, self-shadow bias tuning, doorway bookkeeping, Forward+ light count per tile (fine at 30–60 lights). GPU win, GUESS: shadowed lamps go from about 0.35 ms each to about 0.05–0.1 ms each (unshadowed shading + 1 fetch). So 20–30 visible lit lamps cost about what 5 cost now, or the 5-lamp scene frees about 1–1.5 ms. Memory about 20 MB/house; load under 1 s GPU (GUESS). Measure it with `PERFOFF=shadows` (11.1 → 7.6 ms median) as the upper bound.
2. **(e2/c) UV-space mask or lamp-separable lightmaps.** Best quality and cheapest per frame, but 3–6 weeks because of UV channel 3, runtime packing, MeshBatcher and seams. Do it later if e1's blur is not good enough.
3. **(d) Tune the existing shadow cache** (tap count and resolution by distance, dynamic casters only for near lamps). Days, but a small win. Worth doing anyway.
4. **Own ray-traced bake via public `UnifiedRayTracing` (compute backend).** Only needed to add soft area shadows or one bounce beyond the shadow-map bake. 2+ weeks extra.
5. **Not recommended:** APV scenarios, `LightTransport`/PathTracing internals (editor-only or internal hacks), GI assets, Surface Cache GI (indirect only, preview, rolled back).

## Sources
- Unity, APV lighting scenarios: https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.0/manual/probevolumes-bakedifferentlightingsetups.html ; https://docs.unity3d.com/Manual/urp/probe-volumes-change-lighting-at-runtime.html
- Unity, IProbeIntegrator (CoreModule): https://docs.unity.com/en-us/engine/7000.0/script-reference/unityengine/lighttransport/iprobeintegrator
- Unity, RadeonRaysProbeIntegrator (UnityEditor.CoreModule): https://docs.unity.com/en-us/engine/current/script-reference/unityengine/lighttransport/radeonraysprobeintegrator
- Unity, Compute Light Baker (URT, compute emulation, editor workflow): https://docs.unity.com/en-us/engine/current/manual/lighting-overview/direct-and-indirect-lighting/lightmapping/baking-before-runtime/configure/unity-compute-light-baker
- Unity, Lightmappers (baked data can't change at runtime): https://docs.unity3d.com/Manual/Lightmappers.html
- Surface Cache GI preview thread: https://discussions.unity.com/t/surface-cache-gi-preview/1720494
- Dynamic GI roadmap thread: https://discussions.unity.com/t/feedback-request-changes-to-unitys-dynamic-gi-roadmap/1660897
- sugi-cho runtime lightmap: https://github.com/sugi-cho/unity-runtime-lightmap
- Lumina GI / H-Trace / Radiant listings via the Unity forums and asset store (see the search results); DiGRA URP GI paper: https://dl.digra.org/index.php/dl/article/download/2775/2759/2819
- Local code: `Library/PackageCache/com.unity.render-pipelines.core@2d66c71e606e/Runtime/{PathTracing,UnifiedRayTracing,Lighting/SurfaceCache}`, URP `Runtime/RendererFeatures/SurfaceCacheGIRendererFeature`, `Assets/_Game/Scripts/Level/MeshBatcher.cs:229`, `Docs/Backlog.md` P8/P9.
