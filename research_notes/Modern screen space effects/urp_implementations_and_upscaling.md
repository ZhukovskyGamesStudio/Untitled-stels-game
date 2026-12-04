# URP implementations of GTAO / SSR / SSGI and screen-space effects under TAA and upscalers (Unity 6.x, URP 17)

Context: Unity 6.6 URP Forward+, indoor buildings, TAA on, DLSS/FSR planned, RTX 3070 @ 1440p, ~10 ms GPU frame. Current stack: URP SSAO + custom SSR + custom screen-space bounce passes. Research date 2026-12-03.

## 1. Usable URP GTAO / SSR / SSGI implementations (technique, license, Render Graph, Forward+, cost, status)

### Takeaway
The biggest 2026 finding is that Unity itself is shipping all three in URP for **Unity 6.7**: GTAO (as a new mode of the SSAO feature, compute, with temporal accumulation), native URP SSR (screen-space ray march with temporal filtering, half/quarter res, probe fallback), and Surface Cache GI (diffuse dynamic GI, not screen-space). None publishes ms numbers yet. Open-source options (jiaozi158 SSGI/SSR, MIT) exist but are thinly maintained and have no published costs; paid options (HTrace AO, Kronnect Radiant GI / Shiny SSR) support Render Graph but also publish no ms figures.

### Cited Findings

**Unity URP GTAO (official, Unity 6.7)**
- Preview thread posted June 25, 2026 by a Unity engineer; GTAO is a new URP AO mode next to the existing SSAO (Alchemy); picked per Volume (None / SSAO / GTAO); integrates horizon angles from the depth buffer — [Unity Discussions: Preview of URP GTAO](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061)
- Targets Unity 6.7; preview needs 6000.7.0a1+ and the `MODERN_SSAO` scripting define in alpha — [same](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061)
- Spatial denoisers Bilateral and Box (optionally reduced resolution); optional temporal accumulation reprojecting with motion vectors; compute path with step/direction count control plus raster fallback; compute required for temporal filtering and advanced spatial filters — [same](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061)
- Cost stated only qualitatively: "costs a little more than SSAO"; no ms or GPU figures given. A user reported results "nearly identical to H-Trace" at 2 directions / 8 steps but did not measure perf — [same](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061)
- Known issues reported: over-darkening of back sides of double-sided Lit; URP Lit doesn't flip backface normals (unlike HDRP); compute mode texture-size errors in single-pass instanced VR; URP GTAO lives in `EvaluateGTAO` in `SSAOCommon.hlsl`. A community CORTAO package for URP was released Nov 27, 2026 — [same](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061)

**Unity URP SSR (official, Unity 6.7)**
- Announced May 29, 2026; targeted for Unity 6.7; testing needs 6000.6.0a7+ — [Unity Discussions: Preview of SSR for URP](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- Technique: screen-space ray marching over camera color + depth; no HW/SW ray tracing; glossiness from material roughness; has a "Temporal Filtering" setting; depth/distance-based blur planned, stochastic accumulation under consideration — [same](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- Can render at reduced resolution (half/quarter mentioned), upsampled bilinear or bilateral (normal-weighted); developers say the difference is subtle — [same](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- Falls back to reflection probes when rays leave screen / hit occluded areas, skybox if no probe; applied additively on top of baked lighting; designed to sum with Surface Cache GI (diffuse) — [same](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- Shader integration via `SampleScreenSpaceReflection(screenPos, positionWS, smoothness)` and `_SCREEN_SPACE_REFLECTION` keyword (GlobalIllumination.hlsl) — i.e. sampled inside the lit shader, not composited as a post effect — [same](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)
- Limitations: per-scene thickness tuning (too low → holes, too high → stretching); scene view lacks motion vectors (artifacts); mirror-like reflections hard to upscale; "Reflect Sky" black trails reported. No perf numbers, rendering-path list, or TAA/STP notes published — [same](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494)

**Unity Surface Cache GI (official preview, target 6.7 LTS)**
- Dynamic diffuse GI announced May 20, 2026; built on UnifiedRayTracing; HW RT when available, compute fallback; inspired by Frostbite GIBS, Kajiya irradiance cache, NVIDIA SHARC; traces per surface-cache patch, not per pixel; diffuse only — use reflection probes and/or SSR for specular — [Unity Discussions: Surface Cache GI Preview](https://discussions.unity.com/t/surface-cache-gi-preview/1720494)
- No perf numbers/GPU requirements/rendering-path list published; reported issues: screen-space noise, reaction lag, disocclusion around thin objects, a D3D12 device-removed crash in a ~15M-vertex scene; DLSS/FSR ray reconstruction not expected to help because there are no screen-space path-traced samples — [same](https://discussions.unity.com/t/surface-cache-gi-preview/1720494)

**jiaozi158 / UnitySSGIURP (open source, MIT)**
- MIT; requires Unity 2022.3.35f1 (URP 14)+; older versions show motion-vector ghosting; SM 3.5+; README calls it "an initial release" with unresolved issues expected; 20 commits, 20 open issues, no releases; no perf numbers in README — [GitHub jiaozi158/UnitySSGIURP](https://github.com/jiaozi158/UnitySSGIURP)
- Author (forum, July 2024): Render Graph compatible "starting from Unity 6000.0f1"; SSGI uses direct lighting + emission as input; infinite bounces added July 2024; reflection probes used as fallback for off-screen; per-object GI only on/off; no perf numbers ("tests later"); rendering-path question left unanswered — [Unity Discussions: Open Source SSGI for URP](https://discussions.unity.com/t/open-source-screen-space-global-illumination-for-urp/952599)

**jiaozi158 / UnitySSReflectionURP (open source, MIT)**
- MIT; Unity 2022.2 / URP 14+; modes Approximation and PBR Accumulation (single bounce); "any rendering path", but inaccurate blending for ForwardOnly (Complex Lit) objects in Deferred; no transparent reflections; PBR Accumulation breaks with distortion post effects; 11 commits, 3 open issues, no releases; no perf numbers; Render Graph not mentioned in README — [GitHub jiaozi158/UnitySSReflectionURP](https://github.com/jiaozi158/UnitySSReflectionURP)
- The author said in Aug 2024 the SSR repo had been last updated ~a year earlier and they had no time for it — [Unity Discussions thread](https://discussions.unity.com/t/open-source-screen-space-global-illumination-for-urp/952599)

**XeGTAO ports**
- No dedicated XeGTAO→URP port found on GitHub. XeGTAO itself is an MIT DX12/HLSL reference (SM 6_3); "VividRP" (custom URP fork) lists XeGTAO among features (unverified); a paid asset claims a port of HDRP GTAO to URP — [search results summary incl. Unity GTAO thread](https://discussions.unity.com/t/preview-of-urp-ground-truth-ambient-occlusion-gtao/1724061/1), [VividRP mirror](https://gh.r-mj.com/af8a2a/VividRP)

**HTrace AO V2 (Asset Store, paid)**
- Modes SSAO, GTAO (with "Visibility Bitmasks" tracing option), RTAO (HW RT); HDRP and URP versions; v1.1.0 (Feb 13, 2025) added Render Graph support for URP — [Unity Discussions: HTrace AO V2](https://discussions.unity.com/t/htrace-ambient-occlusion-v2-released/1593331)
- Normals: native buffer or reconstructed from depth on demand; denoise relies on motion vectors; Full/Half/Quarter res said to cut cost "by a factor of 2 or even 4"; Forward/Forward+ "can work" but not guaranteed on every platform; specular occlusion works in URP because output goes through the native AO buffer; no ms figures published — [same](https://discussions.unity.com/t/htrace-ambient-occlusion-v2-released/1593331)
- HTrace SSGI has a released thread and Asset Store URP version, but no confirmation of URP Render Graph support was found — [HTrace SSGI thread](https://discussions.unity.com/t/htrace-screen-space-global-illumination-released/874485)

**Kronnect Radiant GI (Asset Store, paid)**
- URP package works with forward or deferred, "strongly encouraged" to use deferred for more realistic results; forward requires ticking "Forward Rendering" on the render feature; later option "Both" for mixed materials (README from an unofficial mirror) — [Fab listing](https://www.fab.com/listings/06153662-bae2-481a-8a6e-a229488c7cfe), [mirror README](https://kindnick-git.duckdns.org/kindnick/Streamingle_URP/src/branch/main/Assets/External/RadiantGI/README.txt)
- Docs have sections Fallbacks, Virtual Emitters, Performance Tips; no ms numbers found — [Kronnect docs](https://kronnect.com/docs/radiant-gi-urp/)

**Kronnect Shiny SSR 2 (Asset Store, paid)**
- Changelog (mirror) says v20.0 added Render Graph support (Unity 2023.3); "dark reflections" mode ignores source color and is cheaper; Asset Store snippet shows compatibility table only for 2022.3.24f1 — [mirror](https://kindnick-git.duckdns.org/kindnick/Streamingle_URP/src/branch/main/Assets/External/ShinySSRR/README.txt), [Asset Store](https://assetstore.unity.com/packages/package/188638)

### Inferences
- For this project, Unity 6.7's native GTAO + SSR are the most strategic replacement targets: they will be maintained, Render-Graph-native and integrated with URP's lit shader (SSR via `SampleScreenSpaceReflection`, AO via the native AO buffer → specular occlusion). Upgrading 6.6 → 6.7 might retire custom SSR code. But no published costs exist, so measure on the 3070 before switching.
- Surface Cache GI is a candidate replacement for custom screen-space bounce (covers off-screen/behind-wall light, which SSGI can't), but it is preview-quality and has unknown cost.
- No third-party option publishes ms numbers; every cost claim must be measured locally.
- jiaozi158 projects are fine as reading material (MIT) but not as dependencies (low maintenance, no releases).

### Gaps
- No measured GPU ms for any of: Unity GTAO, Unity URP SSR, Surface Cache GI, HTrace AO, Radiant GI, Shiny SSR, jiaozi158 SSGI/SSR.
- Forward+ support and DepthNormals requirement of Unity's GTAO/SSR not stated (GTAO thread mentions only depth + motion vectors; SSR needs normals+smoothness, source not stated).
- "Stylized Screen Space Reflections", "Pixel Perfect", "URP Screen Space Global Illumination" (demonixis/SSGI-URP exists on GitHub but was not examined) — not researched.

## 2. Normals reconstructed from depth (dropping the DepthNormals prepass)

### Takeaway
URP's own SSAO already supports depth-only normals (1/5/9 taps); higher-accuracy methods (Turánszki "Improved" 5-tap, atyuwen "Accurate" 9-tap) remove most edge artifacts at ~5–9 texture fetches per pixel, but all give geometric (flat/face) normals — no normal-map detail.

### Cited Findings
- URP SSAO "Source": Depth Normals (default, uses `_CameraNormalsTexture` from DepthNormals pass) or Depth (reconstructs normals, no DepthNormals pass); Normal Quality Low/Medium/High = 1/5/9 depth samples — [Unity 6 manual: SSAO](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao)
- Unity: "In most cases, Depth Normals produce a better visual look"; perf of Source "depends on the application"; Normal Quality impact "Medium" — [SSAO reference](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao-renderer-feature-reference)
- bgolus gist (Built-in RP shader): 3-tap (3 tex, 41 math; artifacts on depth disparities), 4-tap (worse), Improved/Turánszki (5 tex, 62 math; worse convex edges), Accurate/atyuwen (9 tex, 66 math; no disparity/edge artifacts, but artifacts on triangles <3 px across). No license stated — [bgolus gist](https://gist.github.com/bgolus/a07ed65602c009d5e2f753826e8078a0)
- atyuwen: based on Persson's second-depth AA idea; 5 taps per direction on linearized depth; more accurate but more expensive than Turánszki; motivated by decals — [atyuwen blog](https://atyuwen.github.io/posts/normal-reconstruction), [Wicked Engine: improved normal reconstruction](https://wickedengine.net/2019/09/22/improved-normal-reconstruction-from-depth)
- HTrace AO offers "reconstruct normals from depth on demand" as an alternative to the native normals buffer — [HTrace AO thread](https://discussions.unity.com/t/htrace-ambient-occlusion-v2-released/1593331)

### Inferences
- In Forward+, the DepthNormals prepass re-renders all opaque geometry; if every consumer (SSAO, SSR, bounce) can live with geometric normals, switching all to depth reconstruction removes a geometry pass, trading for ~5–9 extra depth fetches per pixel per effect (cheaper if reconstructed once into a shared texture). SSR off normal-mapped glossy surfaces (tiles, metal) will lose bump detail — the main quality cost. Measure; the URP SSAO docs refuse to promise a direction.
- SSR also needs smoothness, which depth can't provide — dropping DepthNormals for SSR requires another smoothness source (e.g. MRT or constant).

### Gaps
- No published ms comparison of URP DepthNormals prepass vs depth reconstruction on desktop GPUs.

## 3. Temporal reuse with TAA / upscalers (DLSS, FSR) — ordering, jitter, noise

### Takeaway
Run AO/SSR/SSGI at **render (pre-upscale) resolution, before the upscaler**, on jittered inputs; put the upscaler at the start of post-processing before tonemapping/bloom/grain. Effects should use their own temporal accumulation with blue/STBN noise, and use upscaler masks (FSR transparency & composition mask) for reflections that don't follow surface motion. DLSS on a 3070 at 1440p costs ~1.5 ms (presets J/K) to ~3–4 ms (M/L) — a large slice of a 10 ms budget.

### Cited Findings
- FSR2 docs: before FSR2 at render resolution — screen-space reflections, SSAO, denoisers (shadow, reflection), optionally exposure; after FSR2 at presentation res — film grain, chromatic aberration, vignette, tonemapping, bloom, DoF, motion blur; grain/noise before upscaler may be amplified — [AMD GPUOpen FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- FSR2 inputs: color, depth, reactive mask at render res; all render-res inputs jittered except motion vectors (unless jitter-cancellation flag); inverted infinite depth recommended; scale modes Quality 1.5x, Balanced 1.7x, Performance 2.0x, Ultra 3.0x — [same](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- FSR2 reactive mask (R8, 0–1, max ~0.9): write alpha of alpha-blended objects (particles); transparency & composition mask removes history lock/luminance instability — examples include raytraced reflections and animated textures — [same](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- FSR2 jitter: Halton[2,3]; phase counts Quality 18, Balanced 23, Performance 32, Ultra 72 (custom ceil(8·n²)); never a zero vector; mip bias = log2(render/display) − 1 (Quality −1.58 … Performance −2.0) — [same](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- FSR2 cost at 1440p DX12: RX 6700 XT 0.8–0.9 ms, RX 7900 XTX 0.3 ms (excludes sharpening) — [same](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- DLSS guide (18 Dec 2025): evaluate "during the post-processing phase ... before tone mapping", "as close to the start of post processing as possible"; "should only replace the primary upscale pass on the main render target and should not be used on secondary buffers like shadows, reflections" — [NVIDIA DLSS Programming Guide (copy)](https://primebuild-pc.github.io/guida-completa-nvidia-dlss-4.5/DLSS_Programming_Guide_Release.pdf)
- DLSS cost, Performance mode (1440p output from 1280x720), RTX 3070: preset J/K 1.53 ms, L 4.01 ms, M 3.03 ms; at 1080p 0.93/2.43/1.74 ms. RTX 3060 1440p: 2.39/6.53/5.05 ms. VRAM at 1440p RTX 30: J/K ~144 MB, L ~279 MB, M ~283 MB — [same](https://primebuild-pc.github.io/guida-completa-nvidia-dlss-4.5/DLSS_Programming_Guide_Release.pdf)
- DLSS presets: K default for DLAA/Balanced/Quality, cheaper than L; M default for Performance; L/M "peak performant on RTX 40 series and above" — [same](https://primebuild-pc.github.io/guida-completa-nvidia-dlss-4.5/DLSS_Programming_Guide_Release.pdf)
- DLSS jitter: Halton recommended (training data uses Halton); ≥16 phases, 32+ preferred; mip bias = native + log2(renderX/displayX) − 1 + epsilon; "Bias Current Color" mask (for ghosting particles/scrolling textures) "has not been introduced for use with latest models and should not be used" — only preset F — [same](https://primebuild-pc.github.io/guida-completa-nvidia-dlss-4.5/DLSS_Programming_Guide_Release.pdf)
- DLSS Ray Reconstruction parameters include "motion vector for reflections" (mirrored surfaces) and RT hit distance; RR replaces other denoisers — [same](https://primebuild-pc.github.io/guida-completa-nvidia-dlss-4.5/DLSS_Programming_Guide_Release.pdf); [Streamline/DLSS 4 blog](https://developer.nvidia.com/blog/how-to-integrate-nvidia-dlss-4-into-your-game-with-nvidia-streamline)
- STBN (Wolfe et al., EGSR 2022): 2D blue noise becomes white noise over time; STBN keeps blue-noise structure along time so TAA-filtered results are more stable at same cost; tested on AO, dithering, stochastic transparency, volumetrics; masks on GitHub NVIDIAGameWorks/SpatiotemporalBlueNoiseSDK; caveat: under motion with TAA, benefit degrades to purely spatial blue noise — [NVIDIA Research STBN](https://research.nvidia.com/publication/2022-07_spatiotemporal-blue-noise-masks), [NVIDIA blog part 1](https://developer.nvidia.com/blog/rendering-in-real-time-with-spatiotemporal-blue-noise-textures-part-1)
- URP SSAO "Blue Noise" method is animated per frame (subtler in motion), IGN is static; perf impact of method "Insignificant" — [URP SSAO reference](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao-renderer-feature-reference)

### Inferences
- With DLSS Performance at 1440p, internal res is 1280x720 → screen-space effects cost ~¼ of native; that saving (several ms) is what pays for DLSS's ~1.5 ms (preset K) on a 3070. Presets L/M (3–4 ms) are likely too costly for a 10 ms budget on Ampere.
- SSR is the effect most likely to ghost under DLSS/FSR because reflections move differently than surface motion vectors; for FSR use the transparency & composition mask on glossy SSR pixels; DLSS SR has no equivalent usable mask in current presets.
- Effects that already accumulate temporally (custom bounce, GTAO temporal) should resolve their own noise before the upscaler; feeding raw per-pixel noise into DLSS/FSR is discouraged (FSR's note on grain amplification).

### Gaps
- DLSS guide text extracted had no explicit SSR/AO placement statement beyond "start of post-processing" and "not on secondary buffers".
- Interleaved gradient noise vs STBN comparison under DLSS specifically: no source found.

## 4. Unity STP and built-in URP options relevant to AO/SSR/GI cost

### Takeaway
STP is Unity's built-in compute temporal upscaler; it requires/forces TAA and Unity calls its cost "not significant" on PC/console but gives no number. URP (as of 6.3 docs/forums) has no official DLSS/FSR2+; third-party assets (Conifer "Upscaler", open-source UnityDLSSNR) fill that gap. URP SSAO's biggest knobs are Downsample and Blur Quality ("Very high" impact).

### Cited Findings
- STP: spatial + temporal upsampling, software, compute (SM 5.0), no GLES; requires TAA and enables it implicitly; on PC/console uses higher-quality filtering + deringing with "not significant" perf impact; no ms figure — [Unity 6.3 manual: STP](https://docs.unity.com/en-us/engine/6000.3/manual/cameras/urp/change-resolution-scale-urp/stp-upscaler)
- URP upscaling documented as STP and FSR 1; forum reports URP still lacks DLSS/FSR2+; Unity dev said URP TAA work is the baseline for future temporal upscalers; third-party "Upscaler" (Conifer) lists DLSS 310.1.0 + FSR 3.1.3 (URP only, paid); open-source UnityDLSSNR has prebuilt Windows x64 package for Unity 6.3 URP (NVIDIA DLL not included) — [Unity resolution scale intro](https://docs.unity3d.com/Manual/resolution-scale-introduction.html), [Upscaler asset](https://assetstore.unity.com/packages/tools/utilities/upscaler-280084), [UnityDLSSNR releases](https://github.com/Kuan-Mi/UnityDLSSNR/releases), [forum: DLSS future in Unity 6](https://discussions.unity.com/t/a-question-about-dlss-future-in-unity-6/1541623)
- URP SSAO perf table: Downsample "Very high" (¼ pixels), Blur Quality "Very high" (Bilateral 3 passes / Gaussian 2 / Kawase 1), Samples "High" (4→8 doubles GPU load), Radius "High", After Opaque "Medium" (can increase performance with Depth source; risk of over-darkening with baked occlusion), Method "Insignificant" — [URP SSAO reference](https://docs.unity.com/en-us/engine/6000.0/manual/lighting-overview/lighting/shadows-in-urp/post-processing-ssao/ssao-renderer-feature-reference)
- Render Graph is default in Unity 6.3 for all projects; Compatibility Mode slated for removal — [Render Graph updates in 6.3](https://discussions.unity.com/t/render-graph-updates-in-unity-6-3/1668122)
- Unity's 6.7 SSR falls back to reflection probes; Surface Cache GI suggests reflection probes and/or SSR for specular — [SSR preview](https://discussions.unity.com/t/preview-of-screen-space-reflections-for-urp/1721494), [SCGI preview](https://discussions.unity.com/t/surface-cache-gi-preview/1720494)

### Inferences
- In URP the render-scale/upscale step happens in post-processing, so SSAO and custom passes injected before post (e.g. AfterRenderingOpaques/BeforeRenderingPostProcessing) already run at internal resolution when render scale < 1 — consistent with the FSR/DLSS ordering above. (Not directly confirmed by a fetched Unity page — verify in Frame Debugger.)
- Cheapest SSAO configuration for this project: Downsample on, Low/Medium blur, 4–8 samples, Blue Noise (to let TAA resolve it).

### Gaps
- No measured STP ms cost found; no Unity doc fetched describing exact STP placement relative to SSAO/custom passes.
- Adaptive Probe Volumes as GI fallback and reflection-probe box projection/blending costs not researched in this pass.
