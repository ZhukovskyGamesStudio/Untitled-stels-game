# Screen-space AO and screen-space indirect light: techniques and GPU cost (research notes, 2026-12-03)

Context for the reader: Unity 6.6 URP Forward+, indoor procedural buildings, many small point lamps, TAA on, RTX 3070 at 1440p, ~10 ms GPU per frame. The current stack is URP SSAO, a custom one-pass "ScreenBounce" and SSR, all fed by a DepthNormals prepass. SSR and the prepass are out of scope here.

Pixel counts used for the scaling inferences below: 1080p = 2.07 MP, 1440p = 3.69 MP (1.78x 1080p), 4K = 8.29 MP (2.25x 1440p).

## GTAO (Jimenez et al. 2016) and Intel XeGTAO: algorithm, slices/steps, resolution, denoise, cost

### Takeaway
GTAO is horizon-based AO with an analytic arc integral and a binary visibility term. It is memory-bound: the extra ALU is nearly free. The original runs at half resolution with 1 slice/pixel and gets ~96 effective directions through a 4x4 bilateral filter and 6 temporal rotations. It costs 0.5 ms on a PS4 at 1080p. XeGTAO runs at full resolution with 3 slices x 6 steps (High), costs 1.4 ms at 4K on an RTX 3070, and leans on TAA for temporal accumulation. Scaled by pixel count, that suggests roughly 0.6 ms at 1440p on the same card.

### Cited Findings
**Original GTAO (Activision, SIGGRAPH 2016, tech report ATVI-TR-16-01)**
- Formulation: horizon-based, with a binary visibility term (unlike HBAO's distance attenuation). For each direction, the inner integral is solved analytically as the arc between the two maximum horizon angles. After optimization the shader uses only "2 cos and 1 sin, plus three additional acos". It is "memory bounded, so the ALU operations required make almost no difference in terms of performance" — [Jimenez et al., GTAO tech report PDF](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- Budget and implementation: about 0.5 ms for 60 fps games. AO is computed at **half resolution** and upsampled. There is **one direction per pixel**, reconstructed from a **4x4 neighbourhood with a bilateral filter**, and **6 alternating rotations** are reprojected through an exponential accumulation buffer, giving "4 × 4 × 6 = 96 effective sampled directions per pixel". Result: "0.5 ms per frame (on a Sony Playstation 4, for a game running at 1080p)" — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- XeGTAO's README restates the original setup as "half-resolution, one slice per pixel, 12 samples per hemisphere slice (6 per side)" — [XeGTAO README](https://github.com/GameTechDev/XeGTAO)
- Thickness heuristic: a depth buffer cannot give thickness, so thin occluders over-occlude. GTAO assumes an object's thickness is similar to its screen-space width and corrects the horizon update during the search — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- Multi-bounce: a cubic fit maps (AO, albedo) to three-bounce GI. It was fitted on simulations with albedos 0.1–0.9, and its coefficients are linear in albedo. It recovers the darkening lost by one-bounce AO and costs almost nothing — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- The paper's authors are Jorge Jimenez, Xian-Chun Wu, Angelo Pesce and Adrian Jarabo — [Activision Research](https://research.activision.com/publications/archives/practical-real-time-strategies-for-accurate-indirect-occlusion)

**XeGTAO (Intel, MIT licence, 2021; the repository was archived on 22 Apr 2024)**
- Three compute passes: PrefilterDepths (view-space depth plus a MIP chain, FP16), MainPass (AO, plus optional bent normals), and Denoise (a single 5x5 depth-aware spatial filter). Input is depth plus *optional* normals; a built-in depth→normal generator exists. Output is single-channel AO, or R8G8B8A8 holding the bent normal and AO — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Presets: **High** = full resolution, 3 slices/pixel x 6 samples/slice (3 per side) = 18 spp. A lower preset uses 2 slices x 4 samples = 8 spp. Medium costs about 2/3 of High, and Low about 2/3 of Medium — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- **Measured costs (High unless noted):**
  - ~**1.4 ms at 3840x2160 on an RTX 3070**
  - ~**0.56 ms at 1920x1080 on an RTX 2060**
  - ~2.39 ms at 1080p on an i7-1195G7 iGPU
  - GTX 1050 at 1080p: Medium ~1.5 ms vs High ~2.2 ms
  - Same RTX 2060 at 1080p: **ASSAO Medium ~0.72 ms vs XeGTAO High ~0.56 ms**
  - **Bent normals add ~25%**

  Source: [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Noise: a 64x64 Hilbert-curve index drives an R2 quasi-random sequence. 2D and 3D blue noise were tried and rejected because they caused temporal artifacts or filtered poorly spatially. The temporal offset is 288*(frameIndex%64). Computing the Hilbert index in the shader costs ~7%, so there is a lookup-texture option. The sample distribution is x=pow(x,2) — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Temporal: with TAA, temporal noise is enabled and TAA does the accumulation; temporal variance must stay low or TAA treats it as features. Without TAA, only the spatial filter applies — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Thin objects: the paper's thickness heuristic is replaced by more slices with fewer steps. An optional "thin occluder compensation" (default 0, example 0.7) is off by default for cost. Near-field falloff goes toward the hemisphere horizon, not -1. The depth-MIP filter weights the most distant sample as a thin-occluder bias. Depth MIP choice: mipLevel = max(0, log2(offsetLength) - 3.15) — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- FP16 math is optional and gives 5–20% speed-up. Heuristics were auto-tuned against a 512 spp diffuse ray-traced reference — [XeGTAO](https://github.com/GameTechDev/XeGTAO)

### Inferences
- Scaling the RTX 3070 4K figure by pixel count gives XeGTAO High ≈ **0.6 ms at 1440p**, ≈1.0 ms on Medium-equivalent settings with bent normals, and roughly 0.4 ms on Medium. This is a linear-in-pixels estimate, not a measurement.
- Because XeGTAO can build normals from depth, AO alone does not need the DepthNormals prepass. The prepass is only removable if the other consumers (ScreenBounce, SSR) also stop needing it.
- The original GTAO recipe (half-res, 1 slice, temporal accumulation) is the cheapest high-quality form. With TAA always on, XeGTAO's "noise per frame + let TAA integrate" mode fits directly.

### Gaps
- No published XeGTAO number at exactly 1440p on a 3070. The paper gives no per-pass breakdown of the 0.5 ms PS4 figure.

## HBAO+, ASSAO / CACAO, and how URP SSAO compares

### Takeaway
URP SSAO (Unity 6.6) is an Alchemy-style hemisphere-sampling SSAO with 4/8/12 samples, an optional half-res pass and 1–3 blur passes. Its quality is worse than GTAO at equal cost. A third-party test measured URP SSAO and HTrace GTAO both at ~1.4 ms at 1080p on a laptop RTX 3060, with GTAO visibly better. Unity is shipping GTAO in URP 6.7 (alpha since June 2026) with compute, spatial and temporal denoising. ASSAO is slower than XeGTAO in Intel's own test. I found no current controlled ms comparison against HBAO+.

### Cited Findings
- URP SSAO properties in Unity 6.6:
  - Method: Interleaved Gradient (static) or **Blue Noise** (changes every frame, animated).
  - Samples: **High 12 / Medium 8 / Low 4**; "Increasing from 4 to 8 samples doubles the GPU computational load".
  - **Downsample**: half resolution, ¼ of the pixels, rated "Very high" impact.
  - Blur Quality: High = Bilateral, 3 passes; Medium = Gaussian, 2 passes; Low = Kawase, 1 pass; also "Very high" impact.
  - Radius: a lower value is cheaper through cache locality.
  - Source: Depth Normals or Depth (normals rebuilt from 1, 5 or 9 depth taps).
  - After Opaque: skips the prepass when Source is Depth.

  Source: [Unity 6.6 SSAO renderer feature reference](https://docs.unity.com/en-us/engine/current/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao-renderer-feature-reference)
- Unity's docs say the existing SSAO algorithm is "Alchemy SSAO", and GTAO is added beside it in URP for **Unity 6.7**. Posted 25 June 2026, it needs 6000.7.0a1+ and the `MODERN_SSAO` define. It has a compute path with direction and step counts, spatial filters (Bilateral, Box, optionally at reduced resolution), and **temporal accumulation via motion vectors** (compute only). A raster fallback exists, and it is driven by Volume overrides. It "costs a little more than SSAO", with no ms given. One user reported it over-darkens double-sided materials, and said results at 2 directions x 8 steps were "nearly identical to H-Trace" — [Unity Discussions: Preview of URP GTAO](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1)
- HTrace (Asset Store) measured URP SSAO ~1.4 ms vs HTrace GTAO ~1.4 ms at **1920x1080 native on a laptop RTX 3060 6GB**, tuned to look similar. At that matched cost URP SSAO "lacks small and medium detail", shows halos and stripes, and does not scale up well even on High. HTrace offers full, half and quarter res with a sharp upscaler, temporal denoising, and a visibility-bitmask mode. Note this is a vendor comparison — [HTrace GTAO vs URP SSAO](https://ipgames.gitbook.io/htrace-ao/comparisons-with-unitys-ao/htrace-gtao-vs.-urp-ssao)
- HTrace docs: visibility bitmasks are "significantly more accurate — particularly at larger radii" than horizon search, but at "substantial performance cost" (their implementation) — [HTrace AO docs via search](https://ipgames.gitbook.io/htrace-ao/v2/setup-and-best-practices)
- ASSAO Medium ~0.72 ms vs XeGTAO High ~0.56 ms on an RTX 2060 at 1080p — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- AMD FidelityFX CACAO is "a highly optimised adaptation of Intel ASSAO", has 5 quality levels and an optional reduced-resolution mode. World of Warcraft found the reduced-res mode "nearly as good" with a substantial speed-up — [GPUOpen CACAO](https://gpuopen.com/fidelityfx-cacao/); [CACAO SDK manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/combined-adaptive-compute-ambient-occlusion/). The only CACAO-vs-ASSAO frame-rate data is anecdotal (one WoW player: 107 vs 128 fps) — [Blizzard forum](https://us.forums.blizzard.com/en/wow/t/ambient-occlusion-recommendations/1898586)
- AMD's own 2020 announcement said the comparison with HBAO+ was unclear — [ComputerBase](https://www.computerbase.de/2020-05/amd-fidelityfx-neue-effekte/)

### Inferences
- The user's URP SSAO at 1440p probably costs about 1.4 ms x 1.78 ≈ 2–2.5 ms on a 3070 at High settings with bilateral blur. This is very rough: the HTrace 1.4 ms was on a laptop 3060 (slower than a 3070) at 1080p. A full-res XeGTAO-class GTAO (~0.6 ms estimated) would likely be both cheaper and better. The user should profile their own SSAO pass before deciding.
- Cheap URP SSAO knobs, if they stay with it: Downsample, Low (Kawase) blur, Blue Noise + TAA, and a smaller radius.

### Gaps
- No modern measured ms for HBAO+ on RTX 30-series. No Unity-published ms for URP SSAO or for the 6.7 GTAO.

## Visibility bitmask (Therrien, Levesque, Gilet 2023): AO + GI in one pass, open implementations, cost

### Takeaway
The visibility bitmask replaces GTAO's two horizon angles with a 32-bit mask of hemisphere-slice sectors, given an assumed constant thickness. Light can then pass behind thin surfaces, and occlusion and indirect diffuse come out of the same march. On AO alone it costs only +0.01–0.02 ms over GTAO. Full indirect diffuse costs 1.1–4.3 ms at 1080p depending on samples and radius, or ~1.07 ms at half-res. The method is bandwidth-bound and leaks light at depth discontinuities.

### Cited Findings
- Each slice keeps 32 sectors in one uint. Each sample marks the sectors covered between its front depth and front depth + thickness t. Sample radiance is added only for sectors not already set, so AO, indirect diffuse and an ambient term (sky through unoccluded sectors, "more accurate … than bent normal") come from one loop — [arXiv 2301.11376](https://arxiv.org/abs/2301.11376); [HTML full text](https://arxiv.org/html/2301.11376)
- Benchmarks use **one slice per pixel jittered over frames**, with 8/12/16 samples per side — [paper](https://arxiv.org/html/2301.11376)
- Table 1, **RTX 2080, 1920x1080**, sampling pass only, GTAO vs bitmask:
  - r0.8 / 8 samples: 0.49 vs 0.51 ms
  - r1 / 12: 0.75 vs 0.77 ms
  - r1 / 16: 0.95 vs 0.97 ms
  - r2–3 / 16: 1.12 vs 1.13 ms

  Denoise is a constant **0.3 ms** at 1080p. The bitmask overhead is ~15 instructions per sample, and 128 sectors cost 5–10% more than 32 — [paper](https://arxiv.org/html/2301.11376)
- Table 2, indirect diffuse at 1080p (GPU not named in the table), sampling + denoise = total:
  - 8 samples r1: 0.9 + 0.33 = **1.23 ms**
  - 8 samples r4: 2.03 ms
  - 16 samples r4: 2.63 ms
  - 16 samples exponential steps: 2.93 ms
  - 32 samples exponential steps: 4.33 ms
  - **16 samples half-res: 0.97 + 0.1 = 1.07 ms** (~4x faster than full res, but can flicker and blur)

  Source: [paper](https://arxiv.org/html/2301.11376)
- Input and data: samples read the current frame's HDR direct-light buffer (direct light with shadows) and the normals. For multi-bounce, the result is injected into the light buffer for the next frame, which risks runaway accumulation if not balanced. Default thickness t = 0.2, optionally growing with distance — [paper](https://arxiv.org/html/2301.11376)
- Limitations stated in the paper:
  - Indirect light vanishes when its source is off-screen.
  - Constant thickness "causes light leaks at depth discontinuities".
  - It is bandwidth-heavy, with cache-unfriendly sample locations.

  Source: [paper](https://arxiv.org/html/2301.11376)
- Unity implementations: HTrace AO offers a visibility-bitmask tracing mode (no ms published). Godot docs say SSIL is "not a full GI solution" and complements VoxelGI, SDFGI or LightmapGI, and does not name its algorithm — [HTrace AO](https://ipgames.gitbook.io/htrace-ao); [Godot environment docs](https://docs.godotengine.org/en/stable/tutorials/3d/environment_and_post_processing.html)

### Inferences
- This is the closest published match to the user's custom "ScreenBounce + SSAO" pair. One bitmask pass can replace both, with roughly one GTAO-sized march plus colour fetches. At 1440p on a 3070, by pixel and GPU scaling from the 2080 numbers, half-res GI+AO would plausibly cost ~1–1.5 ms, and full res with 8 samples ~1.5–2 ms. These are estimates.
- In URP Forward+, the "direct light buffer" would be the opaque colour (`_CameraOpaqueTexture`) or the previous frame's colour reprojected. Either one already contains ambient and emissive light, so it needs care to avoid double-counting.

### Gaps
- No public, measured URP implementation of a bitmask SSGI with numbers. The GPU for the paper's Table 2 is not named.

## Bent normals, specular occlusion, and combining AO with diffuse GI

### Takeaway
GTAO naturally produces a bent normal along with AO (+~25% in XeGTAO). Bent normal plus AO defines a visibility cone. GTSO intersects that cone with the specular lobe through a precomputed 3D or 4D LUT to give specular occlusion for probe lighting. The bitmask method goes further by integrating ambient per sector.

### Cited Findings
- GTSO: visibility is a cone around the bent normal, with an aperture derived from AO (assuming homogeneous visibility). The specular lobe is a cone around the reflection vector. Specular occlusion is the ratio of the intersecting solid angle, baked into a 4D LUT, or a 3D LUT if normal = bent normal, at small error — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- XeGTAO 1.30 added bent normals ("Algorithm 2" of the paper), packed RGB with AO in A, at about +25% cost. The sample applies AO to probe diffuse and specular with multi-bounce + GTSO, and applies "micro-shadowing" (from CoD: WWII and Uncharted) to direct light, which it calls "somewhat ad hoc" — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Bitmask: ambient sampled over several unoccluded sectors is "more accurate … than bent normal" (one cone) — [arXiv 2301.11376](https://arxiv.org/abs/2301.11376)

### Inferences
- For a forward renderer with probe or ambient lighting, a bent-normal GTAO pass replaces SSAO and also gives specular occlusion for reflection probes. Leaks in indoor reflection probes are a classic artifact. The custom bounce could then stay or be folded into a bitmask pass.

### Gaps
- No measured cost for applying GTSO in the shading pass (it is a LUT lookup per pixel and expected to be negligible, but unmeasured).

## Temporal accumulation, reduced resolution, per-frame noise, samples per pixel

### Takeaway
The modern pattern is 1 slice per pixel per frame (or 2–3 at full res) with per-frame rotated low-discrepancy noise. A small depth-aware spatial filter (4x4 or 5x5) follows, then temporal accumulation through TAA or an own history. That gives ~100 effective directions for the cost of a handful.

### Cited Findings
- GTAO: 1 direction per pixel per frame at half res, x 16 (4x4 bilateral) x 6 (temporal rotations) = 96 effective — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf)
- XeGTAO: full res, 3x6 = 18 spp per frame, 5x5 spatial denoise, temporal accumulation delegated to TAA (R2 + Hilbert noise, 64-frame cycle) — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- Bitmask paper: 1 slice per pixel jittered over frames; half res is ~4x cheaper but flickers — [paper](https://arxiv.org/html/2301.11376)
- HDRP SSGI: Full Resolution off means "one ray per four pixels per frame", on means one ray per pixel. A spatio-temporal denoiser (optional half-res, optional second pass) and depth tolerance for thin objects — [HDRP SSGI reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/reference-screen-space-global-illumination.html)
- URP 6.7 GTAO adds optional temporal accumulation with motion-vector reprojection — [Unity Discussions](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1)
- URP SSAO Blue Noise mode changes the noise every frame, relying on TAA to smooth it — [Unity 6.6 SSAO reference](https://docs.unity.com/en-us/engine/current/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao-renderer-feature-reference)

### Inferences
- With TAA always on, a GTAO or bitmask pass at **half res, 1 slice, 6–8 steps, rotated per frame** plus a cheap bilateral upsample is the lowest-cost credible configuration. TAA can be the temporal filter, at the price of some ghosting.
- A separate AO history is better when TAA's clamping rejects the noise.

### Gaps
- No public survey of exact spp counts in recent shipped PC games.

## SSGI in shipped engines and fallbacks when the screen has no data

### Takeaway
Every shipped "SSGI" pairs screen traces with a world-space fallback:
- Lumen: distance fields or hardware RT plus a surface cache.
- HDRP: reflection probes or sky (or RT in Mixed mode).
- Brixelizer GI: an SDF bricks radiance cache.
- Unity 6.7 URP Surface Cache GI: ray-traced patches.
- Godot SSIL: meant to sit on VoxelGI, SDFGI or lightmaps.

Lumen's whole GI + reflections budget is ~8 ms on consoles at 1080p (Epic) or less (High, 60 fps). Few vendors publish SSGI-alone ms figures.

### Cited Findings
- **Lumen:**
  - Traces the screen first, then falls back to distance fields or hardware RT and the surface cache.
  - Epic scalability ≈ **8 ms on current consoles** for GI+reflections at 1080p internal with TSR. High targets 60 fps.
  - The primary target is open worlds at 60 fps; indoor at 30 fps is secondary.
  - Software-RT walls "should be no thinner than 10 cm to avoid light leaking". Walls, floors and ceilings should be separate meshes, and a whole furnished room as one mesh is not expected to work.
  - Beyond the Lumen scene distance, only screen traces remain.

  Source: [Lumen Technical Details](https://dev.epicgames.com/documentation/en-us/unreal-engine/lumen-technical-details-in-unreal-engine)
- **HDRP SSGI:**
  - Ray-marched on depth + colour.
  - Ray Miss options: Reflection probes / Sky / Both / Nothing.
  - Mixed mode uses RT for off-screen geometry (deferred only).
  - When enabled, SSGI replaces light probes and the ambient probe for affected objects.
  - The docs note SSGI "is not compatible with Reflection Probes".

  Sources: [HDRP SSGI override](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.0/manual/Override-Screen-Space-GI.html); [HDRP SSGI reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/reference-screen-space-global-illumination.html)
- **AMD Brixelizer GI 1.0.1** (a simplified AMD GI-1.0):
  - Screen probes (8x8 octahedral) are spawned on the depth buffer and trace into Brixelizer's SDF bricks (up to 24 cascades).
  - A radiance cache fed from the previous frame's lighting gives multi-bounce "effectively for free". Irradiance is stored as L2 SH per brick.
  - Specular uses a quarter-res pre-trace plus a full-res march.
  - Configurable internal resolution. Needs SM 6.6. No timings on the page.

  Source: [GPUOpen Brixelizer GI](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/brixelizer-gi/)
- **Unity 6.7 URP Surface Cache GI:**
  - Ray-traced patch lighting in cascades, then a screen-filtering pass that scales with resolution (Lookup Count, Denoising Pass Count).
  - A single real-time probe serves as distance fallback.
  - Spatial filtering can increase light leaking. Hardware requirements are not stated on the tuning page.

  Source: [Unity 6.7 Surface Cache GI tuning](https://docs.unity.com/ja-jp/engine/6000.7/manual/lighting-overview/lighting/surface-cache-gi/tune)
- **Godot SSIL** (Forward+):
  - Has a normal-rejection option against leaks, plus Half Size, Blur Passes and Adaptive Target (at 1.0 the cost scales with scene complexity).
  - Large radius gives "long spikes" around lights from under-sampling.
  - Explicitly a complement to VoxelGI, SDFGI or LightmapGI, not full GI.

  Source: [Godot environment & post-processing](https://docs.godotengine.org/en/stable/tutorials/3d/environment_and_post_processing.html)
- HTrace SSGI for URP uses software screen-space tracing. In Forward/Forward+ it renders its own GBuffer, which adds cost — [HTrace SSGI FAQ](https://ipgames.gitbook.io/htrace-ssgi/frequently-asked-questions)

### Inferences
- For indoor rooms lit by many small lamps, most bounce comes from lit floor and wall patches that are usually on screen. That makes screen-space bounce reasonably effective, but it pops when the lit patch leaves the view.
- A cheap per-room ambient or probe fallback (the project already has "RoomFill") is the analogue of HDRP's "Ray Miss" and Lumen's off-screen fallback.

### Gaps
- No published per-pass ms numbers for Lumen screen probe gather, UE4 SSGI, HDRP SSGI or Brixelizer GI on named PC GPUs were found in this pass.

## Indoor-specific notes: thin walls, off-screen occluders, light leaking

### Takeaway
Single-layer depth cannot know thickness. Horizon-based AO over-occludes thin objects behind which there is space, and bitmask GI leaks light at depth discontinuities. Off-screen occluders and emitters are simply absent. Mitigations are thickness heuristics, normal rejection, distance falloff, and a world-space fallback tied to room structure.

### Cited Findings
- GTAO thickness heuristic (thickness ≈ screen width) — [GTAO tech report](https://www.iryoku.com/downloads/Practical-Realtime-Strategies-for-Accurate-Indirect-Occlusion.pdf). XeGTAO uses more slices with fewer steps instead, and optional thin-occluder compensation — [XeGTAO](https://github.com/GameTechDev/XeGTAO)
- The bitmask's constant thickness leaks at depth discontinuities, and the indirect light disappears when the source is off-screen — [paper](https://arxiv.org/html/2301.11376)
- HDRP depth tolerance lets rays pass behind thin objects, applied uniformly — [HDRP SSGI reference](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/reference-screen-space-global-illumination.html)
- Godot SSIL normal rejection reduces leaking — [Godot docs](https://docs.godotengine.org/en/stable/tutorials/3d/environment_and_post_processing.html)
- Lumen asks for walls of 10 cm or more and separate wall, floor and ceiling meshes — [Lumen Technical Details](https://dev.epicgames.com/documentation/en-us/unreal-engine/lumen-technical-details-in-unreal-engine)
- URP GTAO preview: double-sided materials get over-darkened on back faces (URP Lit has no backface-normal flip) — [Unity Discussions](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1)

### Inferences
- For procedurally generated rooms, the generator knows room boundaries. Gating screen-space bounce by a room ID (or comparing depths against the known wall planes) is a cheap leak guard that generic engines lack.

### Gaps
- No published indoor-specific benchmark comparing these methods on thin walls.
