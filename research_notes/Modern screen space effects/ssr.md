# Screen-Space Reflections (SSR): modern techniques and GPU cost

Context for the reader: Unity 6.6 URP Forward+, indoor procedural buildings (glossy tiles, linoleum, metal furniture), TAA always on, RTX 3070 at 1440p, ~10 ms GPU frame. They currently run a custom SSR pass that needs a DepthNormals prepass, plus reflection probes.

Overall caveat: absolute per-pass SSR costs on named desktop GPUs at 1080p/1440p are rarely published. The best primary numbers are console figures (Frostbite PS4 2015, The Surge Xbox One 2016) and an NVIDIA research figure (McGuire/Mara 2014). Treat conversions to an RTX 3070 as estimates.

## Hi-Z tracing vs linear ray marching

### Takeaway
Linear (fixed-step or screen-space DDA) marching is simple and cheap per step but needs many steps and misses thin objects. Hi-Z traversal walks a min-depth mip pyramid, skipping empty space, and finds exact hits in few iterations. Frostbite (2015) uses both: Hi-Z for smooth pixels and a cheap linear march for rough pixels whose result gets blurred anyway. Deck13 (The Surge, 2016) skipped Hi-Z because it judged the overhead too high and still shipped in 1.39 ms on Xbox One.

### Cited Findings
- **McGuire & Mara, JCGT 2014.** Perspective-correct screen-space DDA marches one pixel (or stride) at a time in 2D, not in 3D view space, so it avoids over- and under-sampling.
  - The paper's figure caption gives ripply-water reflections in about 2 ms at 1080p on a GeForce 650M — [JCGT paper PDF](https://jcgt.org/published/0003/04/04/paper.pdf).
  - The authors' Aug 2014 blog: "25 iterations for every pixel ... at 1920x1080 in less than 1 ms" on a GeForce Titan, about 5 ms on a 650M — [Casual Effects blog](https://casual-effects.blogspot.com/2014/08/screen-space-ray-tracing.html).
- **Hi-Z cone tracing (Uludag, GPU Pro 5, 2014)** is the origin of the Hi-Z SSR approach.
  - Frostbite criticises its cone part: cones fit anisotropic lobes poorly at grazing angles and over-blur — [Stachowiak SIGGRAPH 2015 slides](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375).
  - HDRP's shared ray-marching library cites Uludag's chapter. It starts the march at a minimum mip and steps between depth-pyramid cells using per-cell distances. It intersects in inverse depth so values interpolate correctly in screen space, and jitters the ray origin to hide banding — [HDRP ScreenSpaceTracing.hlsl mirror](https://plastichub.unity.cn/unity-tech-cn/ScriptableRenderPipeline/commit/f781f1f8-23d3-4145-be78-870163a07821).
  - Building a Hi-Z pyramid on non-power-of-two resolutions is a known pitfall: the edge texels must be handled when downsampling — [gamedev.net thread](https://gamedev.net/forums/topic/658702-help-with-gpu-pro-5-hi-z-screen-space-reflections/5191196/).
- **Frostbite (2015)** uses two tracers:
  - "HQ" Hi-Z tracing with exact intersections for smooth pixels (Disney roughness < 20% in their tests).
  - A "cheap" low-quality linear march for rough pixels. It may skip thin objects, which is acceptable because those results are heavily filtered.
  - On PS4 at 1600x900 the Hi-Z trace costs 0.37 ms and the linear trace 0.20 ms (1 ray per half-res pixel config) — [Stachowiak 2015](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375).
- **AMD FidelityFX SSSR** builds its depth hierarchy with the Single Pass Downsampler (SPD).
  - The pyramid has 7 mip levels; one compute dispatch builds the whole chain.
  - Traversal stops when the most detailed mip is reached. Traversal rate runs from "full-rate" for mirror reflections to "quarter-rate" for glossy ones — [GPUOpen FidelityFX SSSR 1.5 manual](https://gpuopen.com/manuals/fidelityfx_sdk/fidelityfx_sdk-page_techniques_stochastic-screen-space-reflections/).
- **The Surge (Deck13, 2016)** did not use Hi-Z ("Hi-Z is sexy but might have too much overhead").
  - It uses a fixed step count with line-segment intersection, jittered ray start, and a low-res depth buffer.
  - It reads 4 depth values at a time to hide GCN memory latency.
  - Ray marching itself costs 0.21 ms on Xbox One at 720p — [Screen Space Reflections in The Surge](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467).
- **Unreal Engine.** Its Hierarchical Z-Buffer (HZB) is used by "screen-space techniques for ambient occlusion and reflections". Classic SSR cost is driven by resolution and `r.SSR.Quality` (0–4) — [Unreal Art Optimization: rendering passes](https://unrealartoptimization.github.io/book/profiling/passes).
- **Godot 4.6 (Jan 2026)** reportedly rewrote SSR around Hi-Z tracing with full- and half-resolution modes, reducing temporal instability and grazing-angle artefacts — [CG Channel, Jan 27 2026](https://www.cgchannel.com/2026/01/discover-5-key-features-for-cg-artists-in-godot-4-6/).
  - A third-party blog claims half-res is 3–4x faster than the old full-res path and costs about 0.3 ms on mid-range hardware. These numbers are unverified and have no primary source — [StraySpark blog](https://www.strayspark.studio/blog/godot-46-rendering-deep-dive-ssr-lightmapper-performance).
  - An earlier Godot PR discussion noted that Hi-Z is a drop-in replacement for the march loop, and that the depth mips already built for SSAO/SSIL can be shared — [godot PR #66756](https://github.com/godotengine/godot/pull/66756).

### Inferences
- Hi-Z pays off most for long rays on smooth surfaces, which matches glossy floors seeing walls and furniture across a room. For rough pixels a short linear march with a large stride plus blur is enough (Frostbite's split).
- If the project already builds a depth mip chain (for SSAO/GTAO or occlusion), the SSR Hi-Z pyramid comes nearly free. Otherwise an SPD-style single dispatch for a 1440p min-depth pyramid should cost well under 0.1 ms on a 3070. That figure is an estimate; no source gives a desktop number.
- Scaling: The Surge's 1.39 ms total at 720p on Xbox One (~1.3 TFLOPS) suggests the same pipeline would be well under 1 ms at 1440p half-res on an RTX 3070 (~20 TFLOPS). This is a rough FLOP-ratio inference, not a measurement.

### Gaps
- No primary source gave a measured Hi-Z vs linear cost on the same desktop GPU at 1080p/1440p.
- I could not read the McGuire paper's full timing tables: the JCGT HTML landing page returned empty.

## Stochastic SSR (Frostbite 2015, Stachowiak and Uludag)

### Takeaway
Stochastic SSR traces about one GGX importance-sampled ray per half-res pixel (biased toward the mirror direction). Each full-res pixel then reuses its neighbours' hits, weighted by the ratio of its own BRDF to the hit's PDF. A reprojection temporal filter follows. On PS4 at 1600x900 this costs 2.19 ms total in the cheapest configuration, and gives contact-hardening, roughness-correct glossy reflections.

### Cited Findings
All findings below come from [Stachowiak & Uludag, SIGGRAPH 2015 Advances course slides](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375) unless another source is named.

- **Goals:** sharp and blurry reflections that sharpen near contact points (contact hardening), vertical elongation of specular highlights, and per-pixel normal and roughness variation.
- **Earlier methods it criticises:**
  - Killzone Shadow Fall's roughness-based blur pyramid has no contact hardening, and normals disappear on rough surfaces.
  - Plain filtered importance sampling needs many rays to avoid noise.
- **Pipeline:**
  1. Tile classification traces rays at 1/8 resolution, estimates variance and whether any ray hits, and sets a per-tile ray count between a min and a max. Tiles with no hits are skipped.
  2. Ray allocation assigns each pixel a tracing method.
  3. Tracing uses Hi-Z for smooth pixels and the linear march for rough ones.
  4. Colour resolve reuses rays across neighbouring pixels.
  5. A temporal filter blends with the reprojected previous frame.
- **Sampling:**
  - GGX directions come from a Halton sequence; samples that fall below the surface are regenerated.
  - Bias toward the mirror direction: `u.x = lerp(u.x, 1.0, bias)`, with bias 0.7 in the tests. This truncates the BRDF tail to cut noise, and the renormalisation accounts for the changed constant.
  - The slides cite Heitz 2014 visible-normal sampling as a possible improvement.
- **Ray reuse uses a ratio estimator.** Each neighbour's hit colour is weighted by local BRDF / hit PDF, and the sum is divided by the sum of weights. The slides note that naive reuse without this normalisation was worse than no reuse.
  - Reuse works over 2x2 quads.
  - The resolve pattern is shifted every frame so 2x2 block artefacts do not upset TAA.
- **Filtered importance sampling.** Rays fetch from a pre-filtered colour pyramid. The mip level is a fitted log function of roughness, hit distance and elongation; there is no real cone trace.
  - Grazing-angle elongation fix: `specularConeTangent *= lerp(saturate(NdotV*2.0), 1.0, sqrt(roughness))`.
- **Temporal filter.**
  - Reprojecting with the G-buffer (surface) depth smears reflections, so they reproject with the reflected hit depth (averaged from local rays) to get correct parallax.
  - History uses neighbourhood colour-box clamping.
  - Pre-integrated FG is multiplied in after the temporal pass, which reduces smearing.
  - Reflected colour comes from the previous frame, so some lag remains.
- **PS4 cost at 1600x900.** Conditions: every pixel reflective, HQ (Hi-Z) rays for roughness < 20%, bias 0.7, all passes on compute.

| Config | Tile classify | Ray alloc | Linear trace | Hi-Z trace | Resolve | Temporal | Total |
|---|---|---|---|---|---|---|---|
| 1 ray per half-res pixel, 4 resolve samples (4 spp effective) | 0.16 | 0.24 | 0.20 | 0.37 | 0.81 | 0.30 | **2.19 ms** |
| 2 rays per half-res pixel, 4 resolve samples (8 spp) | 0.16 | 0.34 | 0.34 | 0.65 | 1.46 | 0.30 | **3.34 ms** |
| 4 rays per half-res pixel, 1 resolve sample (4 spp) | 0.16 | 1.06 | 0.61 | 0.91 | 0.91 | 0.33 | **4.41 ms** |

- **Open issue noted by the authors:** tiny bright highlights still produce noise.
- **The Surge (2016)** is a lighter stochastic variant.
  - Rays are GGX importance-sampled. The cone angle is derived from roughness and fitted to match their IBL. The scene colour is convolved into a mip chain, and roughness weights the accumulation.
  - Temporal reprojection clamps history to a 3x3 neighbourhood AABB, and a reversible tonemap suppresses fireflies.
  - Pass costs on Xbox One at 720p: tile classification 0.07 ms, ray march 0.21 ms, convolve scene 0.43 ms, resolve 0.41 ms, deinterleave and reproject 0.27 ms; **1.39 ms total**, against a "< 2 ms worst case" budget.
  - Tracing is checkerboarded: each frame traces only half the texels (even/odd), in 16x16 tiles with 64 rays each. Empty tiles are dropped, and the rest run through a DispatchIndirect job queue.
  - Hits are stored in R10G10B10A2_UNORM.
  - Source: [The Surge SSR slides](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467).

### Inferences
- The largest Frostbite cost is the resolve (0.8 ms of 2.19 ms), not the trace. A cheap modern version should therefore keep the trace at half res with 1 ray per pixel, and use a small resolve kernel (4 samples) whose pattern rotates every frame.
- With TAA always on, a Frostbite-style SSR-specific temporal pass is still recommended rather than leaning only on the main TAA. Reprojecting reflections with the surface's motion vectors smears them; reflection parallax needs the hit depth.
- Scaled from PS4 (~1.84 TFLOPS, 1600x900) to an RTX 3070 at 1440p (2.56x the pixels, ~10x the FLOPS), the 2.19 ms configuration lands roughly in 0.5–1 ms. This is an estimate, not a measurement.

### Gaps
- I found no published desktop-GPU timing of a Frostbite-style SSSR.

## AMD FidelityFX SSSR

### Takeaway
SSSR is AMD's open-source (MIT) productisation of stochastic SSR: SPD-built Hi-Z (7 mips), tile classification with a roughness threshold and environment-map fallback, per-frame blue noise, indirect dispatch of the hierarchical intersection pass, and the FidelityFX reflection denoiser. AMD publishes no ms figures in the docs I could reach.

### Cited Findings
- **Passes**, from [GPUOpen FidelityFX SSSR 1.5 manual](https://gpuopen.com/manuals/fidelityfx_sdk/fidelityfx_sdk-page_techniques_stochastic-screen-space-reflections/):
  1. Hi-Z pyramid built by SPD.
  2. Tile classification. It decides which pixels trace and which get denoised, and extracts roughness. Rough pixels are shaded from the fallback environment map.
  3. 128x128 blue noise texture generated per frame from the frame index (from a 256x256 Sobol buffer and a 512x256 scrambling tile).
  4. Indirect-argument generation.
  5. Hierarchical intersection.
  6. Denoising: every pixel except mirror-like ones.
- **Parameters** (same source):
  - `roughnessThreshold`: above it no ray is stored and the env map is used.
  - `samplesPerQuad`: minimum rays per 2x2 quad. Values below 4 let neighbouring pixels copy results.
  - `temporalVarianceGuidedTracingEnabled` with `varianceThreshold`: raises rays per quad up to 4 where last frame's luminance variance was high.
  - `isRoughnessPerceptual` and roughness channel; normal unpack and motion-vector scale.
- **Reflection denoiser:** spatial resolve, then temporal resolve, then Gaussian blur — [AMD FidelityFX Denoiser](https://gpuopen.com/?p=14851).
- **Original repo:** "highly optimized hierarchical screen space traversal kernel", with jittered glossy rays and denoised output. Its submodules are ffx-spd and ffx-dnsr; license MIT — [GitHub FidelityFX-SSSR](https://github.com/GPUOpen-Effects/FidelityFX-SSSR).
- AMD markets SSSR as high-fidelity reflections "without a hefty performance price tag" and gives no number. Its demo (Godfall at 4K Epic on an RX 6800 XT) also has no published SSSR ms in the pages found — [AMD FidelityFX page](https://www.amd.com/en/products/graphics/technologies/fidelityfx.html).

### Inferences
- The DX12/Vulkan SSSR code is a practical reference for a URP port. The ideas map onto URP compute passes: SPD Hi-Z, roughness-threshold classification into an append buffer plus indirect dispatch, `samplesPerQuad` = 1 with variance-guided extra rays, and a 3-pass denoiser.
- It is designed for full-res input with 1 ray per quad. That is roughly equivalent to "half-res" tracing while still writing full-res output.

### Gaps
- No official SSSR timing on any GPU or resolution was found. The 4K RX 6800 XT numbers in search results were for FSR, not SSSR.

## Half-res, checkerboard, temporal reuse, roughness cutoffs, edge fade, probe blending

### Takeaway
Every shipped implementation found limits cost the same ways:
- trace at reduced resolution (half, quarter, or checkerboard);
- skip pixels above a roughness (below a smoothness) threshold and use probes instead, with a fade band;
- fade by screen-edge distance;
- accumulate temporally;
- fall back to probes or sky where rays miss or leave the screen.

### Cited Findings
- **Unity HDRP SSR** — [HDRP SSR reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/reference-screen-space-reflection.html):
  - **Approximation** (fast, less precise on rough surfaces) and **PBR Accumulation** (accumulates frames for accuracy). PBR Accumulation costs more and ghosts more, controlled by Accumulation Factor 0–1, and rougher surfaces need more accumulation.
  - Other controls: Minimum Smoothness (below it the next reflection method is used), Smoothness Fade Start (fade band), Screen Edge Fade Distance, a single global Object Thickness, Max Ray Steps (too low truncates reflections), Quality presets, and Reflect Sky.
  - Ray-traced mode: Full Resolution = 1 ray per pixel, off = 1 ray per 4 pixels.
- HDRP's PBR Accumulation has speed-rejection controls (from reflecting and reflected surfaces) and a debug view (green accumulated, red rejected). Mixed mode, which ray-marches on-screen and ray-traces off-screen, works only with deferred Lit — [HDRP SSR override](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Override-Screen-Space-Reflection.html).
- HDRP SSR uses the screen's depth and colour buffers and is computed before transparents write depth — [HDRP SSR docs 15.0](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@15.0/manual/Override-Screen-Space-Reflection).
- **Unreal classic SSR:** `r.SSR.MaxRoughness` (0–1) limits SSR to surfaces below a roughness. Rougher surfaces spread rays wider and cost more, so lowering it saves time — [Unreal rendering passes](https://unrealartoptimization.github.io/book/profiling/passes).
- **Unreal Lumen reflections** — [Lumen Technical Details](https://dev.epicgames.com/documentation/en-us/unreal-engine/lumen-technical-details-in-unreal-engine):
  - Pixels below **Max Roughness To Trace** get dedicated reflection rays. Screen traces run first; on a miss or a ray behind a surface, Lumen falls back to software (distance fields) or hardware RT.
  - On next-gen consoles, GI plus reflections at Epic cost about 8 ms at 1080p internal.
- **Lumen reflection cost on an RTX 3060 at 1440p** (forum, anecdotal) — [UE forum Lumen feedback thread](https://forums.unrealengine.com/t/lumen-gi-and-reflections-feedback-thread/501108/1658):
  - `r.Lumen.Reflections.DownsampleFactor 4` removes about 49–50% of reflection cost.
  - Disabling `ScreenSpaceReconstruction` removes 5.6% (UE 5.3) or 22.3% (UE 5.4).
  - 5.4 reflections were about 1 ms faster than 5.3.
  - A search summary of another post in the same thread quoted ~4.3 ms → ~1.5 ms → ~1.04 ms at reduced resolution. I did not verify this in the page itself — [thread post 1669](https://forums.unrealengine.com/t/lumen-gi-and-reflections-feedback-thread/501108/1669?u=thekj).
- **The Surge** checkerboards (even/odd texels per frame) at 720p/900p, then deinterleaves and reprojects (0.27 ms on Xbox One) — [The Surge slides](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467).
- **Blender EEVEE** half-res trace "drastically" reduces VRAM use and raises performance at a quality cost — [Blender EEVEE SSR docs](https://docs.blender.org/manual/en/2.82/render/eevee/render_settings/screen_space_reflections.html).
- **Unity URP SSR (in preview, targeted for Unity 6.7)** — [Unity Discussions: Preview of SSR for URP, May 29 2026](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494):
  - Available in alphas from 6000.6.0a7. It marches rays in screen space over camera colour and depth.
  - Rays that leave the screen or pass behind objects fall back to nearby reflection probes, or the skybox if there is no probe.
  - Half- and quarter-resolution modes, with bilinear or bilateral (normal-aware) upscale.
  - Settings: temporal filtering, Reflect Sky, object thickness (too low leaves holes, too high stretches).
  - Custom shaders opt in with the `_SCREEN_SPACE_REFLECTION` keyword and `SampleScreenSpaceReflection(screenPos, positionWS, smoothness)`.
  - Staff say depth-aware blur would cost an extra pass, and stochastic accumulation is "considered" for higher-end platforms.
  - The post gives no ms numbers.

### Inferences
- For the reader's indoor scenes, a sensible cutoff band is SSR only where smoothness is above roughly 0.5–0.6 (Frostbite's Hi-Z cutoff was roughness < 0.2). Fade toward probes in the band above that, and let box-projected probes handle the rest.
  - Bounded rooms suit box projection well, so probes are a good fallback for rough linoleum.
  - The exact numbers are a tuning choice, not from a source.
- Composition order used by engines: SSR result × confidence (hit found, not near a screen edge, roughness inside the band, ray not behind a surface), lerped over the probe/sky result. This is HDRP's "next level of the reflection hierarchy", URP preview's probe fallback, and SSSR's env-map fallback.
- Unity's own URP SSR is coming (6.7). Because the project is on 6.6, it can be tested on the 6.6 alphas. It may make maintaining the custom pass unnecessary, though its Forward+ support and cost are not documented yet.

### Gaps
- HDRP's per-preset Max Ray Steps values and measured HDRP SSR ms on desktop GPUs were not found.
- The URP preview's requirements (DepthNormals prepass, Forward+ support) are not stated in the thread.

## Shipped implementations and frame-breakdown costs (summary table)

### Takeaway
Published SSR costs cluster around 1.4–2.2 ms on 2013-era consoles at 720p–900p, and under 1 ms for a 25-step full-screen march at 1080p on a 2013 high-end desktop GPU. A modern half-res stochastic SSR at 1440p on an RTX 3070 is plausibly 0.5–1.5 ms; this range is inferred, not measured.

### Cited Findings
| Implementation | Platform / res | Cost | Source |
|---|---|---|---|
| Frostbite stochastic SSR, 1 ray per half-res pixel | PS4, 1600x900 | 2.19 ms (up to 4.41 ms in heavier configs) | [Stachowiak 2015](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375) |
| The Surge SSR (checkerboard, tile classification, no Hi-Z) | Xbox One, 720p | 1.39 ms | [Deck13 2016](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467) |
| McGuire/Mara DDA, 25 iterations/pixel | GeForce Titan, 1080p | < 1 ms (about 5 ms on GeForce 650M) | [Casual Effects 2014](https://casual-effects.blogspot.com/2014/08/screen-space-ray-tracing.html) |
| McGuire/Mara water reflections | GeForce 650M, 1080p | about 2 ms | [JCGT 2014](https://jcgt.org/published/0003/04/04/paper.pdf) |
| Lumen GI + reflections, Epic | next-gen console, 1080p internal | about 8 ms (GI and reflections together) | [Epic docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/lumen-technical-details-in-unreal-engine) |
| Remedy Northlight RT reflections (for contrast, not SSR) | RTX 2080 Ti, 1080p | 4.4 ms, plus 2.5 ms denoise | [Wccftech](https://wccftech.com/nvidia-rtx-9-2-ms-remedy-northlight/) |

- Game-level evidence: in Project CARS 3, dropping reflections to low gained 10% on NVIDIA and 20% on AMD at 1080p. The setting is not SSR-only — [Tom's Hardware](https://tomshardware.com/features/project-cars-3-pc-benchmarks-performance-system-requirements).

### Inferences
- For a 10 ms budget, a 1 ms SSR budget is reasonable. Half-res, 1 ray per pixel, roughness cutoff, plus a Hi-Z and resolve/temporal pass should fit. Full-res linear marching with many steps would not fit comfortably.

### Gaps
- No Adrian Courrèges-style frame breakdown with SSR ms on PC was retrieved in this session.
- No Cyberpunk, Control or other PC capture with SSR-only ms was found.

## Indoor specifics: thin objects, glossy floors, which surfaces need SSR

### Takeaway
Thin objects (chair legs, table edges, railings) are SSR's weak spot, because depth buffers have no thickness. Engines use a global thickness constant, accepting holes or stretching. Restricting SSR to smooth surfaces and fading out rough ones is standard. Flagging only certain materials is supported in Unity's URP preview through a shader keyword.

### Cited Findings
- **Thickness:**
  - HDRP applies one Object Thickness to all objects, which lets rays pass behind them — [HDRP reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/reference-screen-space-reflection.html).
  - Unity staff (URP preview) say thickness is scene-dependent: too low leaves holes, too high stretches — [URP SSR preview](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494).
- **Rough pixels:** Frostbite's cheap linear tracer may skip thin objects, which is acceptable on rough surfaces that are heavily filtered. Exact Hi-Z hits are reserved for smooth pixels — [Stachowiak 2015](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375).
- **Per-material opt-in:** in the URP preview only shaders with `_SCREEN_SPACE_REFLECTION` (or Unity's Lit BRDF) sample SSR — [URP SSR preview](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494).
- **Tile-based skipping:** The Surge drops tiles with no reflective pixels before tracing (DispatchIndirect job queue) — [The Surge](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467). SSSR's tile classification does the same by roughness threshold — [GPUOpen SSSR](https://gpuopen.com/manuals/fidelityfx_sdk/fidelityfx_sdk-page_techniques_stochastic-screen-space-reflections/).
- **Mirror surfaces:** a mirror-like surface such as still water is hard to upscale from low resolution — [URP SSR preview](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494). SSSR traces at "full-rate" for mirror reflections — [GPUOpen SSSR](https://gpuopen.com/manuals/fidelityfx_sdk/fidelityfx_sdk-page_techniques_stochastic-screen-space-reflections/).

### Inferences
- In indoor scenes, glossy floor tiles and polished metal are where SSR is visible. Their reflections are mostly short-range: wall bases, furniture legs, contact with props.
  - Linoleum and most painted surfaces at moderate roughness are well served by box-projected probes plus specular occlusion.
- Cheap trick: write an "SSR mask" bit (or use smoothness > threshold) in the normals/G-buffer target. Tile-classify on it so only floor and metal tiles dispatch rays.
  - Indoor views often have 20–40% of pixels as floor, so cost scales down accordingly. This is an inference.
- Because floors are near-horizontal and rays go mostly up into walls and furniture, rays are short and many hit within a few Hi-Z steps. Max steps can be modest (e.g. 32–64 Hi-Z iterations). This is an inference, not a measured figure.

### Gaps
- No source measured SSR coverage or cost specifically for indoor scenes.

## Can SSR use the previous frame's colour and depth to avoid a prepass?

### Takeaway
Using last frame's lit colour is standard practice; Frostbite explicitly reflects previous-frame colour. Using last frame's depth for the trace is uncommon in the sources found. Engines trace against the current frame's depth/HZB and need current normals and roughness to generate rays, which in a Forward renderer means some normals source (a prepass or MRT output).

### Cited Findings
- Basic SSR "reuses last frame's lighting", and Frostbite's reflected colour comes from the previous frame, giving slight lag — [Stachowiak 2015](https://www.slideshare.net/slideshow/stochastic-screenspace-reflections/51840375).
- The Surge reprojects samples from the previous frame and uses the previous frame buffer as source colour — [The Surge](https://www.slideshare.net/slideshow/screen-space-reflections-in-the-surge/63239467).
- HDRP uses depth and colour buffers; PBR Accumulation uses history with motion-vector-based speed rejection — [HDRP docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Override-Screen-Space-Reflection.html).
- Unreal SSR relies on the HZB built from current depth — [Unreal rendering passes](https://unrealartoptimization.github.io/book/profiling/passes).

### Inferences
- For URP Forward+, the trace needs current-frame normals and smoothness for ray direction. Options:
  - a. keep the DepthNormals prepass, which also feeds SSAO and decals;
  - b. output normals and smoothness as an extra MRT from the opaque forward pass, then trace after opaques using the previous frame's colour. This removes the prepass but needs shader changes, and URP's Lit forward pass does not do it by default;
  - c. trace against reprojected previous-frame depth. This is possible but adds disocclusion errors on fast motion, and no shipped engine documenting it was found.
- Tracing after the opaque pass with this frame's depth and last frame's colour (reprojected by hit position) is the common and safest compromise. The added lag is hidden by TAA.

### Gaps
- No source documented an engine that traces SSR against the previous frame's depth to avoid a current-frame depth/normals pass.
- Whether Unity's URP SSR preview requires the DepthNormals prepass in Forward+ is not stated.
