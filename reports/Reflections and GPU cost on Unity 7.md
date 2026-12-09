# Reflections and GPU cost on Unity 7

Short answer. The room probes are a CPU problem, not a GPU one. Each face is a whole URP camera render, and it still runs SSAO and its DepthNormals prepass. Cut those first, then replace `RenderProbe` with our own cube draw of the room's merged meshes. SSR and probes are not redundant: URP SSR uses the probe as its fallback wherever a ray misses. The cheapest way from ~10 ms to 8.3 ms GPU is an upscaler: DLSS on RTX, FSR 2 elsewhere. Both work on our DX11 path. After that come depth priming, half-res SSAO, SSR tuning and Medium soft shadows on lamps. Forward+ stays.

This builds on `reports/Modern screen space effects.md` (depth priming, GTAO, SSR theory), `reports/Shadows for many indoor lamps.md` (lamp shadow plan), `Logs/render_features_u7.md` (what is new in URP 17.7) and Backlog P1, P9, P22, P29–P36. It does not repeat them.

Labels: **measured** = a number from this game or a vendor measurement on similar hardware. **Estimate** = scaled or reasoned, and must be benched.

## 1. Realtime reflection probes

### What a face really costs

- `RoomProbe.Take` calls `ReflectionProbe.RenderProbe()`. URP renders each face as a camera of type `Reflection` through the full `UniversalRenderer`. That means culling, building the render graph, Forward+ light clustering, the opaque and transparent passes, and every renderer feature that does not opt out.
- **Features that opt out on probe cameras (URP 17.7 source):** SSR (`ScreenSpaceReflectionRendererFeature.cs:51`), every `FullScreenPassRendererFeature` (`FullScreenPassRendererFeature.cs:101`, which covers ScreenBounce and GasFog), and our `ShadowCacheFeature`. Post-processing is off, because a probe camera has no additional camera data. Render scale and upscalers are off too (`UniversalRenderPipeline.cs:1923, 2177`).
- **Features that do not opt out:** **SSAO.** `ScreenSpaceAmbientOcclusion.AddRenderPasses` has no camera-type check (`ScreenSpaceAmbientOcclusion.cs:233-262`). Our volume uses DepthNormals as the source, so every probe face also runs a **DepthNormals prepass**, which draws every visible opaque a second time, plus SSAO and its blur at 128 px. The 16 `RenderObjects` outline and x-ray features also run (`RenderObjects.cs:249` skips only Preview cameras). Their layers are outside the probe culling mask, so they draw nothing, but each still adds a render-graph pass.
- **Measured:** priming the house took 102 rooms in 3.8 s, about 37 ms per probe, so **~6 ms per face** (`Logs/spikes6.log`). Earlier, before lamps were muted for probes, a face cost 13–20 ms (Backlog P9). The task brief gives ~8 ms of main thread per face. At 128 px the GPU part is negligible. The cost is CPU submission and setup.
- At 120 fps the frame budget is 8.3 ms. So **any probe face rendered during play is a visible hitch**, including the one-minute refresh of the camera's room.

### Ways to make it cheap, ranked

| # | Change | Expected gain | Basis / risk |
|---|---|---|---|
| 1 | **No SSAO on probe cameras.** In `LightBudget.BeforeCamera` (already hooked for Reflection cameras), call `SetActive(false)` on the SSAO feature and restore it in `AfterCamera`, the same pattern as the lamp muting. The DepthNormals prepass then goes as well, since nothing else asks for normals on a probe camera. | Roughly a third to half of each face's draw submission. **Estimate**; confirm in the Frame Debugger that a probe face shows a DepthNormals pass today. | Small code change. Cameras render one after another, so a per-camera toggle is safe. |
| 2 | **Drop the 60 s refresh** of the camera's room. Re-take a probe only when its room's lamps change (already tracked through `LampsThen`). | Removes a 6 × 6–8 ms burst every minute. | Look: a door that moved stays wrong in the reflection. That is barely visible at 128 px on glossy surfaces. |
| 3 | **Tighter culling mask.** Leave out players, robots, items and small clutter. Draw only the shell and the merged furniture (`PropBatches`). Unity's own advice is to put "insignificant objects" on a layer the probe skips ([Unity 7 ref-probe performance](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/reflections/ref-probe-performance); e-book p.68). | Fewer draws per face, and no frozen ghost of a robot in a mirror. **Estimate.** | Layers are scarce. The existing layer set may already cover this. |
| 4 | **Replace `RenderProbe` with our own cube draw.** For each probe, run one `CommandBuffer` with six faces into a 128 px cube `RenderTexture`. Draw the room's own merged renderers (`DrawRenderer` / `DrawMesh`) with a cheap "probe" pass in `Stealth/Surface`: albedo × RoomFill, plus emissive lamp panels, with no light loop and no shadows. Then generate mips, set the probe to `ReflectionProbeMode.Custom` with `customBakedTexture` = the RT, and call `Texture.IncrementUpdateCount()`. URP's probe atlas re-copies when `updateCount` changes (`ReflectionProbeManager.cs:323`). | No URP camera setup, no culling, no render graph. A whole probe could take **~0.2–0.5 ms of main thread instead of ~37 ms** (**estimate**), cheap enough for one frame. | 2–4 days. Unity's GGX convolution of realtime probes is not exposed, so rough mips come from box mips or a small prefilter compute pass. The look changes, but the probe picture is already "blurred, faint, of its own room" (`LightBudget.cs` comment). This gives exact control over what a probe sees. |
| 5 | Lower resolution (128 → 64) on Low. | GPU only, so close to zero for us. | Unity says resolution drives render time ([docs](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/reflections/ref-probe-performance)), but our faces are CPU-bound. |

**Spreading faces over frames and worker threads.** We already render one face per frame (`IndividualFaces`), and Unity documents that mode as the lowest frame impact ([docs](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/reflections/ref-probe-performance)). `RenderProbe` is a main-thread API. Native graphics jobs already move command recording to workers, but culling and render-graph setup stay on the main thread. No setting moves a probe face onto a worker. The only further spread is fewer faces per frame, which means slower updates. Option 4 makes spreading unnecessary.

**Adaptive Probe Volumes.** APV data is baked in the editor from Baking Sets. At runtime you can only switch or blend pre-baked Lighting Scenarios, or update sky occlusion. There is no runtime bake for a generated house ([APV concept](https://docs.unity3d.com/Manual/urp/probevolumes-concept.html); [baking scenarios](https://docs.unity3d.com/Manual/urp/probevolumes-bakedifferentlightingsetups)). The e-book praises APV (pp. 68–69), but it does not apply here. It is also diffuse only, so it cannot replace a reflection probe.

**Surface Cache GI.** It gives diffuse irradiance only (`_SCREEN_SPACE_IRRADIANCE` replaces SH), not glossy reflection, so it cannot replace probes. We tried it before and reverted it: light about 10× too weak, leaks into dark rooms, ~4 s warm-up (`Logs/render_features_u7.md`). Unity publishes no cost figures. Its cost comes from ray tracing the patches plus screen filtering, and it is hardware RT on DX12 only, with a slower compute fallback elsewhere, including our DX11 ([Surface Cache GI tuning](https://docs.unity.com/ja-jp/engine/6000.7/manual/lighting-overview/lighting/surface-cache-gi/tune); [preview thread](https://discussions.unity.com/t/surface-cache-gi-preview/1720494)). **Skip** (Backlog P8 stays open).

## 2. Unity 7 SSR and the other new screen-space features

### How URP 17.7 SSR spends its time

Read from `ScreenSpaceReflectionPass.cs` and `ComputeScreenSpaceReflection.hlsl`:
- **Fixed full-screen work every frame:** a min-depth pyramid (Hierarchical mode only), the half-res trace pass, a colour Gaussian pyramid (roughness filter = Gaussian), a bilateral upscale, and optionally a temporal pass. These run even when nothing glossy is on screen.
- **Per-pixel work:** a pixel below `minimumSmoothness` returns at once, before any march (`ComputeScreenSpaceReflection.hlsl:425`). Raising that threshold cuts trace time but not the fixed passes.
- **Lit shaders:** SSR is read inside `GlossyEnvironmentReflection`. Where SSR alpha reaches 1, the probe lookup is skipped. Elsewhere the probe fills in (`GlobalIllumination.hlsl:547-560`). Unity says rays that leave the screen or pass behind objects use "a fallback cubemap… from a nearby reflection probe or from the skybox" ([SSR preview thread](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)).
- **Our settings** (`VisualStyles.Reflect`): Half resolution, Hierarchical marching, Gaussian blur, bilateral upscale, minimum smoothness 0.2, fade start 0.45, thickness 0.004, no sky. That is Unity's "High Quality" preset with a lower smoothness cutoff.
- **Cost:** Unity publishes no ms figures, and neither does anyone else found. Shipped half-res SSR on 2013-era consoles costs 1.4–2.2 ms, which scales to **~0.5–1.5 ms on a 3070 at 1440p** (**estimate**, from the earlier report). It is part of the **measured ~2 ms** of screen-space passes in an empty frame.

### Settings that matter, cheapest first

1. **`minimumSmoothness` 0.2 → 0.35–0.45.** Fewer traced pixels. Satin floors and painted walls then use the probe only.
2. **`roughnessFilter` Gaussian → BoxBlur.** The box mips are generated by hardware, so there is no separate Gaussian pyramid pass.
3. **`upscalingMethod` Bilateral → Bilinear** on Medium. Users already find half and quarter resolution weak with the basic upscale ([thread](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)).
4. **Marching Linear** (no depth pyramid) with `maxRaySteps` 16–32. Unity's own Fast and Balanced presets do this. Our thin-object thickness fix (0.004) applies to Hierarchical only, so Linear needs its own look check.
5. **Leave `contactHardeningScale` at 0.** Above 0 it adds an extra render target and costs more (tooltip).
6. **Low preset: SSR off.** Together with SSAO and ScreenBounce off, this also removes the DepthNormals prepass (earlier report, rank 2).

### Is SSR plus probes redundant?

No. They are complementary in URP's design. SSR is sharp and correct for what is on screen. The probe covers off-screen content, content behind the camera, rough surfaces, and every SSR miss. We keep `reflectSky` off and the environment intensity at 0, so without probes **every SSR miss would go black**. The useful split is by preset:
- **Low:** probes only.
- **Medium:** probes plus cheap SSR (items 1–4).
- **High:** as now.

Option 4 in section 1 makes the probe nearly free, so it should stay on every preset.

### Other Unity 7 screen-space features

These follow from `Logs/render_features_u7.md`:
- **GTAO**: Unity says it costs "a little more than SSAO". An earlier estimate was ~0.6 ms at 1440p with XeGTAO-style settings. Test it on High only.
- **Volumetric fog**: a froxel march over every light. Not for the 120 fps or Low targets.
- **PCSS**: adds a blocker search per shadow sample, so it costs GPU. It is the opposite of what we need here.

## 3. Ranked GPU savings toward 120 fps (8.3 ms)

Start: a lit house at 1440p is GPU-bound at **~9.6–10 ms** (measured, `frame-cost-plan` 2026-12-02/03). Known parts: screen-space passes and post **~2 ms** (measured, empty frame), lamp shadows **~2.3 ms** (brief; all lamp shadows off saved 1.1–1.8 ms in one bench), lit opaques plus the prepass for the rest. The target needs **≥1.7 ms** of savings, more for headroom.

| Rank | Lever | Expected GPU gain at 1440p | Visual cost | Basis |
|---|---|---|---|---|
| 1 | **Upscaler at Quality (0.67 scale): DLSS 4 on RTX, FSR 2 elsewhere.** On our DX11 path the URP 17.7 attributes allow DLSS, FSR 2 and XeSS, while **FSR 3/4 need DX12** (`core/Runtime/Upscaling/DLSSIUpscaler.cs:87`, `FSR/FSR2IUpscaler.cs:103`, `FSR3IUpscaler.cs:104`). To enable, install the NVIDIA or AMD built-in package and add it to the URP asset's Upscaler Priority ([Unity 7 resolution table](https://docs.unity.com/en-us/engine/7000.0/manual/cameras/resolution-scale/introduction)). It replaces our TAA. | Pixel-bound work (~6–7 ms of opaques plus screen passes) falls to ~44%, saving ~3.5–4 ms, minus the upscaler: DLSS K **1.53 ms** on a 3070 at 1440p (NVIDIA, measured), FSR 2 **~0.9 ms** on a 3070-class RX 6700 XT ([AMD table](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)). **Net ~2–3 ms** (estimate). | Softer than native. SSR ghosts under upscalers. DLSS 4 may treat the B7 "grooves erased by TAA" issue better than URP TAA. DLAA (scale 1.0) is the quality option for the High preset. |
| 2 | **Depth priming Auto.** Measurement switch `DEPTHPRIMING=auto` already exists. | 0 to ~1 ms off Draw Opaques, minus a ~0.05–0.1 ms depth copy | None if depth parity holds. Check WorldText (layer 9 in the prepass mask). | Earlier report, estimate |
| 3 | **SSAO Downsample on** (now off, full res) and blur quality kept at Low. Unity rates Downsample "Very high" impact. | ~0.3–0.6 ms (estimate) | Slightly softer AO, smoothed by TAA | Earlier report; URP SSAO reference |
| 4 | **SSR tuning** (section 2, items 1–4) | ~0.2–0.6 ms (estimate) | Fewer satin reflections; mid-gloss uses the probe | URP source |
| 5 | **Soft shadow quality High → Medium on room lamps** (`UniversalAdditionalLightData.softShadowQuality` per light; asset is now High = 3). High samples 16 taps per shadowed lamp per pixel, Low 4. | ~0.2–0.6 ms of the lamp-shading cost (estimate; grows with shadowed lamps on screen) | Slightly harder, noisier penumbrae. TAA hides most of it. | Unity performance page: Soft Shadows "Disable, or set to Low" ([URP perf settings](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/graphics-performance-profiling/in-urp/optimize-for-better-performance.md)) |
| 6 | **Shadow resolution tiers.** Only the camera room's lamps at High (1024). Others at Medium or Low (512/256). Atlas 8192 → 4096 on Low. | ~0.2–0.5 ms of the ~2.3 ms (estimate: fewer raster texels per face) | Blurrier shadows from far lamps | Same Unity page: atlas and resolution "lowest you can accept" |
| 7 | **Low preset without SSAO, ScreenBounce and SSR**, so the prepass disappears | **~2 ms** (measured) plus one opaque draw (unmeasured) | Flatter picture. RoomFill and the probes carry it. | Earlier report, rank 2 |
| 8 | Render scale below 1 **without** a temporal upscaler | Scales like rank 1 with no upscaler cost | Blurry. Our STP test was jagged and crawling (B7). | Not recommended. Render scale 1.5 for sharpness cost 20–40 fps (B7, measured). |
| 9 | Forward+ → Deferred / Deferred+ | None expected | — | Rejected: `Stealth/Surface` stays forward, shadows cost the same, priming is lost (memory 2026-12-01; Unity recommends Forward+ when deferred is slow, [comparison](https://docs.unity3d.com/Manual/urp/rendering-paths-comparison.html)) |

Small and free, all from Unity's settings page: LUT 32 stays, HDR precision 32-bit is already set, Fast sRGB conversion is on. None of these is worth over 0.1 ms.

### Recommended order

1. **Measure per pass** with RenderDoc (`Tools/renderdoc_frame.sh`) in a lit house: prepass, SSAO, SSR passes, ScreenBounce, shadows, opaques, TAA. Every number above except the measured ones depends on this. Also record one probe face to confirm the SSAO prepass on probe cameras.
2. **Probe fixes 1 and 2**: SSAO off for Reflection cameras, no periodic refresh. Hours. Removes play-time hitches.
3. **Depth priming plus SSAO downsample plus SSR tuning.** Settings only. Together ~0.5–2 ms (estimate). This may already reach 8.3 ms without an upscaler.
4. **Soft shadows Medium and resolution tiers per lamp** in `LightBudget`. About a day.
5. **DLSS / FSR 2 as an option** on the High preset, with DLAA at scale 1.0 as the sharpness option. 1–2 days with the built-in packages. This is the lever that makes 120–144 fps robust.
6. **Custom probe cube draw** (probe option 4), when the probe picture is next touched.
7. Presets (P36): Low = rank 7 + probes 64 px + Medium/Low shadows; Medium = cheap SSR + half-res SSAO; High = current + GTAO test + DLAA option.

## What the user's sources say

- **Unity 6 e-book:**
  - Reflection probes "can be very costly in terms of batches". Use low-res cubemaps, culling masks, Via Scripting refresh and time slicing (p.68).
  - APV (pp. 68–69) needs a bake.
  - STP is "optimized for GPU performance" (p.66).
  - Forward+ culls lights spatially (p.57); deferred is a choice, "not an optimization per se" (p.59).
  - Profile post-processing and "allot your post effects a static portion" of the budget (p.93).
  - Dynamic resolution (p.88).
  - Avoid shadowed point lights (p.70).
  - No ms figures anywhere.
- **makaka.org:** nothing on probes, SSR or shadows. Its main render tip is to turn off the Depth and Opaque textures when unused. We need depth for TAA and SSR, so this only applies to the Low preset.
- **unity.com "project configuration and assets":** asset import and quality levels only. Nothing on reflections or GPU passes.

## Sources

- URP 17.7 source in `D:/GitHub/usg-u7/Library/PackageCache/com.unity.render-pipelines.universal@4bf4c16e9011/`: `Runtime/RendererFeatures/ScreenSpaceAmbientOcclusion.cs`, `FullScreenPassRendererFeature.cs`, `RenderObjects.cs`, `ScreenSpaceReflectionRendererFeature/*`, `ShaderLibrary/ComputeScreenSpaceReflection.hlsl`, `ShaderLibrary/GlobalIllumination.hlsl`, `Runtime/ReflectionProbeManager.cs`, `Runtime/UniversalRenderPipeline.cs`. Core `com.unity.render-pipelines.core@f4deb3ec82ba/Runtime/Upscaling/`.
- Project: `Assets/_Game/Scripts/Level/RoomProbe.cs`, `RoomProbeField.cs`, `LightBudget.cs`, `VisualStyles.cs`, `Settings/PC_RPAsset.asset`, `PC_Renderer.asset`, `DefaultVolumeProfile.asset`, `Logs/spikes6.log`.
- Unity 6 e-book, *Optimize your game performance for consoles and PCs*, pp. 57–59, 66, 68–70, 88, 93.
- [Unity 7 reflection probe performance](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/reflections/ref-probe-performance)
- [Unity 7 resolution scale and upscalers](https://docs.unity.com/en-us/engine/7000.0/manual/cameras/resolution-scale/introduction)
- [URP: adjust settings to improve performance](https://docs.unity.com/en-us/engine/6000.7/manual/analysis/graphics-performance-profiling/in-urp/optimize-for-better-performance.md)
- [Preview of SSR for URP](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- [Surface Cache GI preview](https://discussions.unity.com/t/surface-cache-gi-preview/1720494); [tuning](https://docs.unity.com/ja-jp/engine/6000.7/manual/lighting-overview/lighting/surface-cache-gi/tune)
- [APV concept](https://docs.unity3d.com/Manual/urp/probevolumes-concept.html); [APV lighting scenarios](https://docs.unity3d.com/Manual/urp/probevolumes-bakedifferentlightingsetups)
- [Rendering paths comparison](https://docs.unity3d.com/Manual/urp/rendering-paths-comparison.html)
- [AMD FSR 2 manual, performance table](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- [makaka.org optimization](https://makaka.org/unity-tutorials/optimization); [Unity project configuration and assets](https://unity.com/how-to/project-configuration-and-assets)
