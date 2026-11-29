# Modern temporal AA and reconstruction (2022-2026) and community TAA-blur hacks, for a Unity 6 URP indoor stealth game

Research date: 2026-11-29. About 17 tool calls. Several primary pages could not be read: TechSpot returned 403, the Guerrilla page returned 504, and the Activision CoD PDF timed out. Where a finding comes from search-result snippets and not a full read, it says "(snippet)". Each item is tagged **[vendor]** for a vendor or engine-maker claim, **[independent]** for third-party measurement or review, or **[community]** for forum or Reddit opinion.

## Q1. Modern reconstruction: what engines and vendors ship, native-resolution AA modes, and sharpness compared with classic TAA

### Takeaway
Every major vendor and engine reconstructor now has a native-resolution mode: DLAA, FSR Native AA, XeSS Native AA (1.0x), Unreal TSR at 100% screen percentage, and Unity STP at Render Scale 1.0. These modes beat classic TAA because of how they handle history: a learned or heuristic blend, history kept at or above display resolution, more precise reprojection, and recovery of old history. They do not get there by sharpening the result afterwards. In independent reviews, DLSS 4 (transformer) has "practically eliminated TAA blur in motion" and FSR 4 sits between DLSS 3 and DLSS 4. Of these, only STP is built into Unity URP. DLSS and FSR in URP need third-party plugins.

### Cited Findings

**Unreal TSR (how it avoids blur)** — all from Epic's documentation, so these are **[vendor]**
- TSR accumulates detail "in the history at display resolution", not at render resolution. Epic says blur comes mainly from reprojection, because moving pixels rarely land on the pixel grid — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- On the Epic and Cinematic scalability groups, `r.TSR.History.ScreenPercentage=200` keeps history at 2x display resolution with a Mitchell-Netravali downsample. The history update then costs "4x more", and the default on other groups is 100 — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- `r.TSR.ReprojectionField` stores a per-pixel 2x2 Jacobian for more precise reprojection. It is on at High, Epic and Cinematic — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- History resurrection keeps persistent older frames in a Texture2DArray (defaults: 2 frames, interval 31), so details that come back into view do not have to re-converge — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- A spatial anti-aliaser, an FXAA-like pass set by `r.TSR.RejectionAntiAliasingQuality` and on at Medium and above, hides under-accumulated (rejected) areas. Epic notes that it "cannot create information it doesn't have" — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Two settings trade sharpness against stability:
  - `r.TSR.Velocity.WeightClampingSampleCount` defaults to 4. Epic suggests lowering it to 2 for sharper motion, at some cost to stability.
  - `r.TSR.History.SampleCount` defaults to 16 (range 8-32). Higher values are more stable but can ghost.
  - Source: [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Other components: parallax heuristics using depth and velocity for disocclusion, shading rejection, and a flickering temporal analysis for moiré. The history update is the most expensive pass — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- Sharpening (`r.Tonemapper.Sharpen`) is a separate tonemapper pass, not part of TSR — [Epic TSR FAQ](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-frequently-asked-questions-for-unreal-engine) (snippet)

**Unity STP** — **[vendor]**
- STP "uses spatial and temporal upsampling techniques to produce a high quality, anti-aliased image" and is software-based. It needs compute (SM 5.0), does not support OpenGL ES, and "requires TAA pre-processing" (it turns TAA on implicitly) — [Unity STP upscaler docs](https://docs.unity.com/en-us/engine/current/manual/cameras/urp/change-resolution-scale-urp/stp-upscaler)
- At Render Scale 1.0, "STP remains active ... as it applies temporal anti-aliasing (TAA) to the final rendered output". STP therefore works as a native-resolution AA mode — [Unity 6.1 STP enable docs](https://docs.unity3d.com/6000.1/Documentation/Manual/urp/stp/stp-enable.html) (snippet)
- To enable it: URP Asset > Quality > Upscaling Filter = Spatial-Temporal Post-Processing. It works only with Render Scale, not with URP Dynamic Resolution — [Unity STP enable docs](https://docs.unity3d.com/Manual/urp/stp/stp-enable.html) (snippet)
- On PC and console it uses "higher quality image filtering logic and additional deringing logic". Mobile gets a cheaper filter — [Unity STP upscaler docs](https://docs.unity.com/en-us/engine/current/manual/cameras/urp/change-resolution-scale-urp/stp-upscaler)
- Unity's design target, which is a goal and not a measurement, was quality "comparable to DLSS2, FSR2, XeSS, with a lower performance cost", designed with mobile in mind — [Unity roadmap: STP](https://activation.unity3d.com/roadmap/2615-spatial-temporal-upscaling-stp) (snippet)

**DLSS 4 / 4.5 and DLAA**
- The transformer model is used for Ray Reconstruction, Super Resolution and DLAA **[vendor]** — [NVIDIA DLSS 4 research page](https://research.nvidia.com/labs/adlr/DLSS4) (snippet)
- DLSS 4 Quality in Cyberpunk 2077 is "clearly sharper when stationary" than DLSS 3 and "preserves this sharpness when movement starts" **[independent]** — [TechSpot DLSS 4 vs DLSS 3](https://www.techspot.com/article/2957-nvidia-dlss-4-vs-dlss-3/) (snippet; full page returned 403)
- DLSS 4 "practically eliminated TAA blur in motion, even down to the Performance mode at 1440p" **[independent]** — [TechSpot FSR 4 at 1440p](https://www.techspot.com/article/2964-amd-fsr4-1440p/) (snippet)
- GamersNexus found some cases where the transformer looked worse in motion, and thin objects (wire, branches) that sometimes looked better than with the CNN model **[independent]** — [GamersNexus](https://gamersnexus.net/index%2Ephp/gpus/fake-frame-image-quality-dlss-4-mfg-4x-nvidia-transformer-model-comparison) (snippet)
- DLSS 4.5, the second-generation transformer, uses about 5x the compute of the first transformer **[vendor]** ([NVIDIA DLSS 4.5](https://www.nvidia.com/en-gb/geforce/news/dlss-4-5-dynamic-multi-frame-gen-6x-2nd-gen-transformer-super-res/)). Notebookcheck reports better sharpness in Battlefield 6 and a "hidden performance penalty", and lists Preset M as NVIDIA's pick for Performance mode and above, including DLAA **[independent]** ([Notebookcheck](https://www.notebookcheck.net/DLSS-4-5-image-quality-and-performance-analysis-2nd-gen-Transformer-brings-improved-visual-fidelity-with-hidden-performance-penalty.1194908.0.html)) (snippets)
- In a ComputerBase blind test, as reported by Tom's Hardware, DLSS 4.5 was preferred over FSR and over native rendering in all six titles **[independent, preference test]** — [Tom's Hardware](https://www.tomshardware.com/pc-components/gpus/nearly-half-of-pc-gamers-prefer-dlss-4-5-over-amds-fsr-and-even-native-rendering-nvidia-scores-clean-sweep-in-blind-test-of-six-titles) (snippet)

**FSR 3.1 / FSR 4**
- FSR 4 has "significantly better clarity in motion than DLSS 3, but not quite reaching the level of DLSS 4" **[independent]** — [TechSpot FSR 4 at 1440p](https://www.techspot.com/article/2964-amd-fsr4-1440p/) (snippet)
- Compared with DLSS 4.5, FSR 4 has more stability problems but in most scenes fewer disocclusion artifacts than DLSS 4 **[independent]** — [TechSpot DLSS 4.5 vs FSR 4](https://techspot.com/article/3084-nvidia-dlss-45-vs-amd-fsr-4) (snippet)
- FSR 3 and 3.1 have a Native AA mode. TechPowerUp measured about a 10% fps cost compared with the game's TAA **[independent]** — [TechPowerUp FSR 3.1 review](https://techpowerup.com/review/amd-fidelity-fx-fsr-3-1) (snippet)
- FSR 4 is ML-based and the official release targets RDNA4. FSR 4.1 on RDNA3 and RDNA2 was tested by PCGH and NoobFeed **[independent]** — [PCGH FSR 4.1 RDNA3](https://www.pcgameshardware.de/FidelityFX-Super-Resolution-Software-277617/Specials/FSR-4-RDNA-3-Release-Test-Benchmarks-1546566/4/about:blank), [NoobFeed FSR 4.1 RX 6700](https://www.noobfeed.com/hardware/fsr-4-1-performance-rx-6700) (snippets; details not read)

**XeSS**
- XeSS 1.3 added a Native AA mode, described as improving image quality "via anti-aliasing and sharpening without any upscaling". XeSS 2 lists Native AA as a 1.0x preset **[vendor]** — [Tom's Hardware on XeSS 1.3](https://www.tomshardware.com/pc-components/gpus/xess-13-improves-performance-by-up-to-28-with-refined-image-quality-adds-ultra-quality-plus-and-native-aa-modes), [Intel XeSS 2 dev page](https://www.intel.com/content/www/us/en/developer/topic-technology/gamedev/xess2.html)
- On non-Intel GPUs XeSS runs a DP4a path (SM 6.4) with "slightly lower performance and image quality" than on Arc **[independent / vendor]** — [Intel XeSS 2 dev page](https://www.intel.com/content/www/us/en/developer/topic-technology/gamedev/xess2.html), [TechPowerUp AC Mirage](https://techpowerup.com/review/assassin-s-creed-mirage-dlss-vs-fsr-vs-xess-comparison) (snippets)

**Call of Duty (Activision)**
- Filmic SMAA, "Sharp Morphological and Temporal Antialiasing" (Jorge Jimenez, SIGGRAPH 2016), combines morphological AA, temporal supersampling and temporal filtering **[vendor/research]** — [Activision Research](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing)
- Its successor, "Dynamic Temporal Antialiasing and Upsampling in Call of Duty" (SIGGRAPH 2017), varies AA quality instead of resolution, with output always at 1080p on that platform **[vendor/research]** — [Activision PDF](https://www.activision.com/cdn/research/Dynamic_Temporal_Antialiasing_and_Upsampling_in_Call_of_Duty_v4.pdf) (snippet; the full PDF timed out)
- SMAA T2x dates from SMAA v2.5 (2011), made with Crytek. The SMAA paper reports 1.3 ms for T2x against 2.6 ms for SMAA 4x at 1080p on a GTX 470 **[research]** — [iryoku SMAA](https://www.iryoku.com/smaa/), [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf) (snippet)

**id Tech, Decima, Frostbite**
- In id Tech 7 (Doom Eternal), some techniques rely on temporal accumulation to spread cost over frames, so turning temporal AA off leaves surfaces noisy and aliased (Tiago Sousa, as reported) **[vendor via press]** — [DSOGaming](https://www.dsogaming.com/?p=136950) (snippet)
- Digital Foundry, via GamingBolt, called Doom Eternal's TAA "excellent" **[independent]** — [GamingBolt](https://gamingbolt.com/doom-eternal-graphics-analysis-ps4-pro-vs-xbox-one-x-vs-pc-comparison) (snippet)
- A headline says Doom Eternal's AA uses up to 32 temporal subsamples. Only the headline was seen, so this is unverified — [JikGuard](https://www.jikguard.com/news/doom-eternal-does-not-have-a-main-or-render-thread-anti-aliasing-uses-up-to-32-temporal-subsamples)
- Decima's SIGGRAPH 2017 talk "Advances in Lighting and AA" covers Horizon Zero Dawn's AA and 2160p checkerboard rendering **[vendor]** — [Decima SIGGRAPH 2017 PDF](https://www.advances.realtimerendering.com/s2017/DecimaSiggraph2017.pdf). Not read in full.
- DICE presented 4K checkerboard rendering for Battlefield 1 and Mass Effect Andromeda (Frostbite) — [DICE slides](https://es.slideshare.net/DICEStudio/4k-checkerboard-in-battlefield-1-and-mass-effect-andromeda). Not read.

### Inferences
- Across shipped solutions, sharpness at native resolution comes from three things: (a) better history rejection and weighting, learned in DLSS and FSR 4, heuristic in TSR and STP; (b) history at or above display resolution with careful resampling, such as TSR's 200% history and the Mitchell downsample; (c) precise reprojection that does not blur on every bilinear history fetch, such as TSR's reprojection field. Post-sharpening is an add-on in every engine, not the main fix.
- For Unity URP, STP at Render Scale 1.0 is the zero-integration "modern TAA" option. It is still a heuristic TAA, so expect results closer to TSR than to DLSS 4. No independent measurement was found.
- DLAA (via the transformer model) is the strongest native AA mode independent reviewers have assessed, but it is RTX-only and needs a third-party URP plugin. Unity's 6.0 docs list DLSS and FSR2 as HDRP-only, with URP unsupported — [Unity resolution scale docs](https://docs.unity3d.com/6/Documentation/Manual/resolution-scale-introduction.html) (snippet). Asset Store packages provide DLSS 310.x and FSR 3.1.3 for URP — [Upscaler asset](https://assetstore.unity.com/packages/tools/utilities/upscaler-280084) (snippet).

### Gaps
- No Digital Foundry or Hardware Unboxed video measured DLAA, FSR Native AA, XeSS NAA and classic TAA side by side at native resolution. The TechSpot (HUB) pages were blocked (403), so their exact verdicts are snippet-level only.
- The Filmic SMAA T2x internals were not read: the PPTX was not fetched and the CoD PDF timed out. The source does not confirm whether T2x keeps only two samples, what history weighting it uses, or what its sharpening does.
- No primary source was read for Frostbite TAA (2022-2026) or Decima's current TAA.
- No independent STP quality or cost measurement was found.
- Whether Unity 6.6 (the project's version) has built-in DLSS/FSR in URP or a public upscaler plugin interface was not confirmed. The search found only 6.0 docs saying URP is unsupported, plus forum posts.

## Q2. The "TAA blur" debate and user-side hacks, and which can be adopted inside a game

### Takeaway
The r/FuckTAA community, a community perspective rather than measurement, documents mainly the "circus method": render at a high internal resolution (DSR/DLDSR 2.25x-4x), then use TAA or DLSS at a lower ratio so the output is downsampled. Users report this removes most motion blur at a similar cost. Other hacks are sharpening, negative LOD bias, per-game cvars and TAA-disable mods. Two of these can be built into a game: an internal render scale above 1 (supersampling plus TAA), and tunable history weight and sharpening. Simply disabling TAA breaks modern engines that depend on temporal accumulation.

### Cited Findings
- The circus method, as described by users: DLDSR 2.25x with the in-game resolution scale set back to 1440p "removed almost all" TAA motion blur in Halo Infinite at nearly the same performance. 4x DSR at 0% smoothness with DLSS Performance reportedly reduces blur that DLAA still shows in motion. Users say 100% DLDSR smoothness means no sharpening and usually pick 80-85 **[community]** — [r/FuckTAA thread (mirror)](https://reddit.birdcat.cafe/r/FuckTAA/comments/1jt2y96/how_to_exploit_dsr_for_tlou_2), [community doc](https://docs.google.com/document/d/19kAOrmPU5bne-u9YC7UNLWe6QA6q1_ThuYzmH4HL8pg/export?format=pdf) (snippets)
- Caveats from users: the method responds worse with FSR2. Some report DLDSR downscaling is "still blurry" with little gain over DLAA. DLDSR needs an RTX 20-series card or newer. "Modern engines break when TAA is disabled" **[community]** — [same threads](https://red.bismuth.it/r/FuckTAA/comments/1fs88e7/using_a_modified_version_of_tsr_in_talos) (snippets)
- A modified TSR setup in Talos Principle 2 was reported to give "almost zero blur" with minor shimmer. Users say the shading-rejection and history-sample-count cvars are the key to removing unneeded blur **[community]** — [r/FuckTAA: modified TSR in Talos](https://red.bismuth.it/r/FuckTAA/comments/1fs88e7/using_a_modified_version_of_tsr_in_talos) (snippet). This matches Epic's documented sharpness-versus-stability cvars (Q1).
- Per-game fixes are collected on PCGamingWiki. TAA-disable mods exist, for example a NoTAA .asi for Indiana Jones and the Great Circle **[community]** — [community doc](https://docs.google.com/document/d/19kAOrmPU5bne-u9YC7UNLWe6QA6q1_ThuYzmH4HL8pg/export?format=pdf) (snippet)
- Digital Foundry made a video, "Tech Focus: TAA - Blessing Or Curse?". Forum commenters called it even-handed. Opinions in those threads: TAA "really shows its downsides on a lower resolution scale"; it costs only about 3-5% of the GPU compared with much more for other AA; detail lost to softening is often recoverable with sharpening **[community commentary on independent video]** — [NeoGAF thread](https://www.neogaf.com/threads/digital-foundry-tech-focus-taa-blessing-or-curse-temporal-anti-aliasing-deep-dive.1667094/), [r/FuckTAA thread](https://red.bismuth.it/r/FuckTAA/comments/1ao9vdm/digital_foundry_tech_focus_taa_blessing_or_curse) (snippets)
- At 1080p, TechSpot's 10-game DLSS Quality vs native TAA test (pre-DLSS 4) found native had more detail and less ghosting, with stability mixed. At 4K, DLSS was often more stable than the built-in TAA **[independent]** — [TechSpot DLSS vs native 1080p](https://www.techspot.com/article/2803-dlss-vs-native-1080p), [TechSpot DLSS vs native](https://www.techspot.com/article/2665-dlss-vs-native-rendering/) (snippets)

### Inferences
- Several user-side hacks can be built into a URP game:
  - **Render scale above 1 with TAA or STP.** This is the in-engine version of the circus method. URP's Render Scale slider allows values above 1. Its cost scales with pixel count: 1.5x is about 2.25x the pixels.
  - **A "TAA sharpness" or "history weight" option.** URP TAA already exposes quality, base blend factor, variance clamp, sharpening and mip bias settings on the camera.
  - **Negative mip/LOD bias** while jitter is on.
  - **A spatial-only fallback (SMAA) for users who dislike any blur.**
- Users' finding that blur is worst at low internal resolution suggests 1080p players would benefit most from a supersampling option, if GPU headroom allows. That fits a slow-moving, indoor first-person game, where a lower frame rate is tolerable.
- An off switch for TAA is only safe if no effect relies on temporal accumulation. The id Tech comment above shows that dithered or stochastic effects become noisy without it.

### Gaps
- The r/FuckTAA wiki page itself was not found or read. All community items come from threads and mirrors.
- No independent measurement (MTF or sharpness metrics) of the circus method against DLAA was found.
- Digital Foundry's actual conclusions from "TAA - Blessing or Curse?" could not be checked. Only forum reactions were seen.

## Q3. Hybrid approaches: TAA + SMAA, MSAA + TAA, low blend factor plus spatial AA, adaptive history by motion

### Takeaway
Shipped hybrids are SMAA T2x (morphological edges plus a two-sample temporal reconstruction), Activision's Filmic SMAA (morphological, temporal supersampling and temporal filtering), and TSR's built-in spatial anti-aliaser on rejected pixels. Adaptive, motion-dependent history weighting is standard. TSR exposes it directly as a stability-versus-sharpness trade in motion. Sources found here gave no 2022-2026 shipped example of MSAA + TAA.

### Cited Findings
- SMAA T2x combines SMAA's morphological edge AA with temporal supersampling and was integrated into CryEngine 3. It cost 1.3 ms at 1080p on a GTX 470 in the original paper **[research]** — [iryoku SMAA](https://www.iryoku.com/smaa/), [SMAA paper](https://graphics.unizar.es/papers/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf) (snippets)
- Filmic SMAA has morphological, temporal supersampling and temporal filtering components **[research]** — [Activision Research](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing)
- TSR runs a spatial AA pass where history is rejected, because the reconstructor "cannot create information it doesn't have". Its history weight in motion is an explicit stability-versus-sharpness trade (`WeightClampingSampleCount` 4 by default, 2 for sharper motion) **[vendor]** — [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- NVIDIA's Adaptive Temporal Antialiasing (2018) and its 2020 TAA survey are the research basis for adaptive and selective temporal AA — [NVIDIA ATAA preprint](https://research.nvidia.com/sites/default/files/pubs/2018-08_Adaptive-Temporal-Antialiasing/adaptive-temporal-antialiasing-preprint.pdf), [Yang et al. TAA survey](https://research.nvidia.com/labs/rtr/publication/yang2020survey). Search listing only, not read.
- Intel CMAA 2.0 is a cheaper morphological AA. Intel notes that SMAA T2x-style methods use previous frame buffers — [Intel CMAA 2.0](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html) (snippet)

### Inferences
- For URP: SMAA is already built in as a camera post AA option. Running SMAA before a TAA resolve, or as a fallback where TAA rejects history, would mimic both TSR's spatial AA on rejected pixels and the T2x idea. Doing this requires a custom renderer feature, because URP has no built-in SMAA + TAA stack.
- A slow first-person game with mostly static, dim interiors is the best case for TAA: history stays valid for long stretches. That supports a higher history weight when the camera is still and a lower one (sharper, more spatial AA) when it moves, which is the "adaptive by motion" idea.
- In URP, MSAA works only with Forward/Forward+ and cannot cover shader aliasing such as specular or alpha-test. It could pair with a light TAA, but no 2022-2026 shipped reference was found.

### Gaps
- No 2022-2026 shipped game was confirmed to use MSAA + TAA.
- No source was found on a "TAA-lite for static scenes" in shipped titles.

## Q4. Costs at 1080p/1440p on a mid-range GPU, and quality rankings

### Takeaway
Cost data are scattered and mostly vendor-supplied:
- FSR 3 Native AA at 1440p: about 0.8 ms on an RX 5700 XT-class card (AMD table)
- FSR 3.1 Native AA: about 10% fps cost against TAA (TechPowerUp)
- XeSS Native AA: about 5-11% against TAA or TSR, depending on the game (TechPowerUp)
- Unreal TSR: about 0.8 ms at 100% screen percentage in one Epic demo
- SMAA T2x: 1.3 ms at 1080p on 2010 hardware
- Unity STP: no published numbers found

Quality ranking from independent reviews: DLSS 4.5 ≥ DLSS 4 > FSR 4 > DLSS 3 (CNN) > FSR 3.1 / classic TAA. Classic TAA often beat old DLSS Quality at 1080p on detail.

### Cited Findings
- FSR 3 timings at 1440p Native AA: about 0.8 ms upscale and about 1.0 ms with frame generation on the RX 5700 XT column. Other columns range from about 1.2 to 3.3 ms, but their headers could not be confirmed **[vendor]** — [AMD GPUOpen FSR 3](https://gpuopen.com/fidelityfx-superresolution-3/) (snippet; verify the table)
- FSR 3.1 Native AA costs about 10% fps against the game's TAA **[independent]** — [TechPowerUp FSR 3.1](https://techpowerup.com/review/amd-fidelity-fx-fsr-3-1) (snippet)
- PCGH found FSR 3.1 Native mode "almost just as expensive" as FSR 4.1 Native. One game-specific measurement put native AA at about 2.75 ms extra at 1440p in Crimson Desert **[independent]** — [PCGH FSR 4.1](https://www.pcgameshardware.de/FidelityFX-Super-Resolution-Software-277617/Specials/FSR-4-RDNA-3-Release-Test-Benchmarks-1546566/4/about:blank) (snippet)
- XeSS Native AA cost about 11% against TAA in Assassin's Creed Mirage and about 5% against native TSR in Hellblade II **[independent]** — [TechPowerUp AC Mirage](https://techpowerup.com/review/assassin-s-creed-mirage-dlss-vs-fsr-vs-xess-comparison), [TechPowerUp Hellblade II](https://techpowerup.com/review/senua-s-saga-hellblade-ii-dlss-vs-fsr-vs-xess-comparison) (snippets)
- Unreal TSR timings **[vendor]**:
  - Valley of the Ancient demo: about 0.79 ms at `r.ScreenPercentage=100` and about 0.43 ms at 50%. The output resolution and GPU were not stated in the extract; the context is 4K.
  - Fortnite on PS5 and Series X: about 1.5 ms effective, 1.1 ms on the critical path with async compute.
  - Source: [Epic TSR docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-in-unreal-engine)
- DLSS 4.5 has a "hidden performance penalty" compared with DLSS 4 **[independent]** ([Notebookcheck](https://www.notebookcheck.net/DLSS-4-5-image-quality-and-performance-analysis-2nd-gen-Transformer-brings-improved-visual-fidelity-with-hidden-performance-penalty.1194908.0.html)). The model uses 5x the compute **[vendor]** ([NVIDIA](https://www.nvidia.com/en-gb/geforce/news/dlss-4-5-dynamic-multi-frame-gen-6x-2nd-gen-transformer-super-res/)) (snippets)
- Ranking evidence:
  - FSR 4 is between DLSS 3 and DLSS 4 in motion clarity **[independent]** — [TechSpot](https://www.techspot.com/article/2964-amd-fsr4-1440p/)
  - DLSS 4.5 has the fewest stability issues **[independent]** — [TechSpot](https://techspot.com/article/3084-nvidia-dlss-45-vs-amd-fsr-4)
  - Hardware Unboxed found DLSS 4 Performance about 6% ahead of FSR 4 at 4K **[independent, via secondary source]** — [SlashGear](https://www.slashgear.com/1895618/nvidia-dlss-4-vs-amd-fsr-4/)
  - ComputerBase blind test: DLSS 4.5 preferred in all six titles **[independent]** — [Tom's Hardware](https://www.tomshardware.com/pc-components/gpus/nearly-half-of-pc-gamers-prefer-dlss-4-5-over-amds-fsr-and-even-native-rendering-nvidia-scores-clean-sweep-in-blind-test-of-six-titles)
- SMAA T2x cost 1.3 ms at 1080p on a GTX 470 (2012 paper) **[research]** — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf) (snippet)
- The commonly quoted classic TAA cost is about 3-5% of GPU time **[community claim]** — [NeoGAF thread](https://www.neogaf.com/threads/digital-foundry-tech-focus-taa-blessing-or-curse-temporal-anti-aliasing-deep-dive.1667094/)

### Inferences
- On a mid-range GPU at 1080p-1440p, heuristic native reconstructors (TSR, STP, FSR 3.1 NAA) probably cost about 0.5-1.5 ms. This is an extrapolation from the vendor figures above, not a measurement. ML ones (DLAA transformer, FSR 4, XeSS on DP4a) cost about 5-11% fps or more. A supersampled TAA pass at render scale 1.5 costs far more than any of these, because the whole frame is rendered at 2.25x the pixels.
- For a small team on URP, the practical order by integration effort is:
  1. Tune URP TAA (blend, variance clamp, sharpening, mip bias).
  2. Switch to STP at scale 1.0, which needs only a setting.
  3. Offer render scale above 1 as a "supersampling" quality option.
  4. Add SMAA as a spatial-only option.
  5. Add a DLSS/FSR plugin (third-party, vendor SDK licensing, RTX- or RDNA-specific).

  The Steam audience's GPU mix decides whether step 5 is worth doing.

### Gaps
- No independent ms costs of DLAA (transformer) at 1080p or 1440p on a mid-range card such as an RTX 4060 or 5060 were found.
- No STP cost numbers were found.
- The GPUOpen table column headers were not verified.
- No unified, independent quality ranking that includes STP or TSR against DLAA at native resolution was found.
