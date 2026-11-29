# Non-temporal and hybrid anti-aliasing for a Unity URP Forward+ renderer

Context: indoor first-person stealth game, dim lighting, mostly slow movement, Windows/Steam, Unity 6000.6 URP Forward+, custom HLSL surface shader and custom full-screen render features (room fill, screen bounce). Research date 2026-11-29. Claims from my own background knowledge, not re-verified in this session, are marked **[unverified]**.

## 1. MSAA in a modern forward renderer (cost, what breaks, how engines use it, specular AA)

### Takeaway
MSAA is the only option here that removes geometric edge aliasing at native sharpness with real sub-pixel coverage. Forward+ suits it, and Valve's VR renderer treats 4x as the minimum. The URP costs are integration costs: depth priming is force-disabled with MSAA in Unity 6, and depth-reading effects (SSAO, decals, custom full-screen passes) get a resolved single-sample depth, which causes edge artifacts. MSAA also does nothing for specular or shader aliasing, so it has to be paired with shader-level specular AA (section 5).

### Cited Findings
- Unity's URP docs describe MSAA as handling "spatial and triangle-edge aliasing" better than the other methods. It does not fix shader aliasing (specular, texture). It is generally more expensive than the post methods, except on tiled GPUs without post-processing. It can be combined with FXAA/SMAA but not with TAA. It is set in the URP Asset (Quality > Anti Aliasing). — [Unity 6.2 URP anti-aliasing manual](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/anti-aliasing.html)
- TAA in URP "cannot be used with MSAA, Camera Stacking, or Dynamic Resolution", so an MSAA + built-in-TAA hybrid is impossible without a custom resolve. — [Unity URP anti-aliasing manual](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/anti-aliasing.html)
- Unity 6 disables depth priming whenever MSAA is on. A Unity-side reply on the forum called the combination "a really bug prone configuration that didn't really provide any value". — [Unity Discussions: Depth Priming, MSAA, and Shader Artifacts](https://discussions.unity.com/t/depth-priming-msaa-and-shader-artifacts/1560911); related bug: [Unity issue tracker: artifacts with depth buffer projection, MSAA and depth priming](https://issuetracker.unity3d.com/issues/artifacts-are-visible-when-using-the-depth-buffer-projection-with-msaa-and-depth-priming)
- The artifact mechanism, from the same thread: with MSAA and a depth prepass, partly covered edge samples sample a non-MSAA depth texture, read the wrong depth and render wrongly (white halos on a water shader). Without a prepass, URP builds the depth texture from the MSAA depth buffer after opaques with a conservative resolve (the farthest sample). The poster saw the artifacts once SSAO or the Decal renderer feature was enabled with MSAA. — [Unity Discussions thread](https://discussions.unity.com/t/depth-priming-msaa-and-shader-artifacts/1560911)
- Older forum evidence: MSAA + SSAO forces a depth prepass (otherwise Copy Depth is used). One user measured the prepass at about 30% of frame time in a scene with many draw calls. — [Unity Discussions: Depth prepass expensive](https://discussions.unity.com/t/depth-prepass-expensive/825844)
- Unity XR guidance: URP SSAO needs a depth prepass, two blur passes and a blit. — [Unity 6000.6 XR untethered device optimization](https://docs.unity.com/en-us/engine/6000.6/manual/xr/graphics/untethered-device-optimization)
- Valve (Vlachos, GDC 2015): "4xMSAA Minimum Quality". "Forward renderers win for antialiasing because MSAA just works". "We use 8xMSAA if perf allows". Image-space AA "must be compared side-by-side with 4xMSAA and 8xMSAA". Customers call aliasing "sparkling". — [Valve, Advanced VR Rendering GDC 2015 (PDF)](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Valve also notes "MSAA center vs centroid interpolation: It's not perfect": over-interpolated vertex normals sparkle at silhouettes. Their fix is to interpolate the normal twice (with and without `centroid`) and use the centroid normal when `dot(n,n) >= 1.01`. — [Valve GDC 2015 PDF](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Measured cost (Intel CMAA2 article, Bistro scene, added ms). 2xMSAA: 1.12 ms GTX 1080 @4K, 1.23 ms Vega 64 @4K, 5.44 ms Iris Pro @1080p. 4xMSAA: 2.48 / 2.63 / 10.77 ms. 8xMSAA: 4.09 / 6.86 / 22.86 ms. — [Intel: CMAA 2.0 article](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html)
- Older data (SMAA paper, GTX 470, 1080p, forward scenes): overhead of 1.57 ms for MSAA 2x, 2.3 ms for 4x and 4.3 ms for 8x. MSAA 8x averages 5.4 ms in contemporary games (7.7 ms in bandwidth-heavy ones). Memory up to 126 MB forward vs 316 MB deferred. — [Jimenez et al., SMAA paper (Eurographics 2012)](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- Meta Quest (tiled mobile GPU): "you should almost always use MSAA … you should not go over 4x". Spend extra GPU time on resolution instead. 4x adds about 10–15% on a medium-complexity app (0.5–1.5 ms per frame). — [Meta: Mobile MSAA analysis](https://developers.meta.com/horizon/documentation/native/android/mobile-msaa-analysis/)
- The Arm VR guide also says MSAA addresses only geometric aliasing, not shader or specular aliasing. — [Arm VR developer guide (PDF)](https://developer.arm.com/-/media/developer/Graphics%20and%20Multimedia/VR%20Downloads/VR%20on%20Arm%20-%20Developer%20Guide%20Unreal.v2.pdf)
- Kaplanyan (NVIDIA, GDC 2016): even 16x MSAA does not fix specular sparkling. — [NVIDIA GDC 2016 specular AA slides](https://developer.download.nvidia.com/gameworks/events/GDC2016/akaplanyan_specular_aa.pdf)
- **[unverified]** URP Forward+ supports MSAA; URP Deferred does not (MSAA is ignored in Deferred). I did not re-fetch a doc page in this session.
- **[unverified]** Engine examples: Doom 2016/Eternal ship TAA (with optional sharpening). The Forza Horizon titles (ForzaTech forward+ renderer) offered MSAA on PC, and Forza Horizon 5 added TAA later. Half-Life: Alyx (Source 2 forward VR renderer) uses MSAA. These come from Digital Foundry and press coverage I did not re-fetch.

### Inferences
- Cost at 1080p/1440p on a modern desktop GPU: the GTX 1080 figure at 4K (8.3 Mpx) is 2.48 ms for 4xMSAA. Scaling by pixel count gives roughly 0.6 ms at 1080p and 1.1 ms at 1440p for 4x, and about half that for 2x, on a GTX 1080-class card. Real cost depends on triangle density, the HDR target format (R11G11B10 vs RGBA16F) and how many transparent or effect passes also run multisampled. Treat this as an order-of-magnitude estimate to measure.
- The bigger URP cost is losing depth priming. With MSAA on, Forward+ can overdraw expensive fragments (the custom surface shader, clustered light loops). In a dense indoor scene full of furniture, that may cost more than the MSAA bandwidth.
- What breaks in this project: any custom full-screen pass that reads `_CameraDepthTexture` or `_CameraNormalsTexture` (room fill, screen bounce, SSAO, fog, decals) sees one resolved sample per pixel. At MSAA edges it can draw halos or a 1-pixel outline of the wrong surface. Mitigations: an edge-aware or min/max depth fetch in those passes, applying them before resolve, or accepting soft-ish edges. Custom HLSL shaders also need `DepthOnly` and `DepthNormals` passes that match the MSAA forward pass. Alpha-tested materials should use alpha-to-coverage (section 5).
- For a dim, slow-moving indoor game, MSAA 4x plus geometric specular AA follows Valve's "no sparkle, no blur" recipe most closely.

### Gaps
- No authoritative published benchmark of URP Forward+ with MSAA 2x/4x on desktop GPUs at 1080p/1440p. This needs project profiling.
- No Unity documentation found on how URP's MSAA depth resolve (farthest sample) interacts with `_CameraNormalsTexture` for custom full-screen features.

## 2. CMAA2 (Intel): quality vs SMAA/FXAA, cost, compute availability, Unity ports

### Takeaway
CMAA2 is a cheap compute-shader morphological AA (about FXAA cost, a third of SMAA). It changes the source image least of the post-AA methods, so it is the sharpest spatial filter. It can run per MSAA sample plane, where 4xMSAA+CMAA2 beats 8xMSAA. It cannot fix sub-pixel shimmer on its own, and the Unity port is small and immature.

### Cited Findings
- Added cost in ms (Bistro, 4800-frame flythrough). GTX 1080 @1080p: FXAA 0.11, CMAA2 0.15, SMAA 0.30. @4K: 0.37 / 0.38 / 0.98. Vega 64 @1080p: 0.09 / 0.10 / 0.23. Iris Pro 580 @1080p: 0.94 / 0.73 / 2.20. SMAA averages about 3x the cost of FXAA or CMAA2. — [Intel CMAA 2.0 article](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html)
- Quality as PSNR against a 36-tap supersampled reference at 1080p: no AA 35.28, FXAA 36.75, SMAA 36.67, CMAA2 36.86, CMAA2 Extra Sharp 36.63, 2xMSAA 37.85. PSNR against the source (higher means less change): FXAA 37.84, SMAA 39.31, CMAA2 40.82, Extra Sharp 42.61. SMAA handles diagonals best. — [Intel CMAA 2.0 article](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html)
- MSAA combination: CMAA2 runs per MSAA sample plane before resolve. 2xMSAA+CMAA2 scores 38.49 PSNR, 4xMSAA+CMAA2 39.81, 8xMSAA 39.75. On Vega 64, 4xMSAA+CMAA2 costs 3.92 ms vs 6.86 ms for 8xMSAA at 4K, so it is better and cheaper there. A complexity map that skips identical samples saved 30–40%. With tone mapping, a custom per-sample tone-mapped resolve is "a major integration cost". — [Intel CMAA 2.0 article](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html)
- Implementation: three Compute Shader 5.0 kernels (EdgesColor2x2CS, ProcessCandidatesCS, DeferredColorApply2x2CS) plus an indirect-args kernel, using DispatchIndirect, groupshared memory and typed UAV stores (format and hardware dependent). Temporary memory is about W×H×5 bytes. Quality presets 0–3 (default 2), optional `CMAA2_EXTRA_SHARPNESS`. DX11 and DX12 samples only. Apache-2.0. The repo was archived on Jan 3, 2023 and is no longer maintained. — [GameTechDev/CMAA2 on GitHub](https://github.com/GameTechDev/CMAA2)
- Edge detection runs on sRGB/perceptual values, luma by default. A precomputed luma or 8-bit log-luma input cuts first-pass bandwidth about 4x. — [Intel CMAA 2.0 article](https://www.intel.com/content/www/us/en/developer/articles/technical/conservative-morphological-anti-aliasing-20.html)
- Unity port: [alexmalyutindev/unity-cmaa2](https://github.com/alexmalyutindev/unity-cmaa2) is an MIT URP port with Intel's modified `CMAA2.hlsl` under Apache-2.0. It has 13 commits, about 34 stars, an Installation section reading "TODO", no releases and no stated URP version. — [GitHub repo page](https://github.com/alexmalyutindev/unity-cmaa2)
- BeamNG ships a CMAA2 port with an optional temporal pass and RCAS sharpening, which shows the hybrid is practical. — [BeamNG modding docs: Compute Shader Example CMAA2](https://documentation.beamng.com/modding/postfx/compute_example/)
- Third-party summary: spatial methods (FXAA, SMAA 1x, MSAA, CMAA2) smooth edges but cannot eliminate temporal shimmer. — [faceofit comparison](https://www.faceofit.com/compare-fxaa-taa-dlaa-and-gpu-performance/) (low-authority aggregator)

### Inferences
- Effort in URP: moderate. Port the three kernels as a `.compute` asset and dispatch them from a `ScriptableRendererFeature` (RenderGraph compute pass) after tone mapping, on an LDR or R11G11B10 copy of the camera color. On a Windows-only DX11/DX12/Vulkan target, compute and typed UAVs are no problem. The CMAA2+MSAA pre-resolve variant is much harder in URP: URP owns the MSAA resolve, and post-processing runs on the resolved target.
- Realistic use: CMAA2 after MSAA resolve as a cheap clean-up, or CMAA2 as the spatial half of a light temporal hybrid (section 6). Expect about 0.15–0.3 ms at 1080p–1440p on a mid-range GPU (scaled from the GTX 1080 numbers).

### Gaps
- No independent temporal-stability measurement of CMAA2. Intel tested stills only, apart from a race-condition fix that caused sparkle.
- The Unity port's code (compute vs pixel shader, RenderGraph support) was not inspected.

## 3. SMAA presets, why URP's SMAA looks weak, availability of T2x/S2x for Unity

### Takeaway
URP ships only SMAA 1x: single-sample, no reprojection, no S2x subsample indices, and no Ultra preset in the camera UI. It cannot reconstruct sub-pixel geometry or stop shimmer, which is why it looks weak next to MSAA or TAA. The original paper's S2x, T2x and 4x modes are the sharp ones, but no maintained Unity implementation of them turned up.

### Cited Findings
- SMAA modes (Jimenez et al. 2012): 1x is improved MLAA (local contrast, diagonals, sharp corners). S2x adds spatial multisampling (MSAA 2x). T2x adds temporal supersampling (2 jittered frames with reprojection). 4x combines S2x with temporal jitter. — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- Timings (GTX 470, 1080p): 1x 1.02 ms, T2x 1.32 ms, S2x 2.04 ms, 4x 2.34 ms, including resolves. The S2x/4x figures exclude the about 1.57 ms cost of rendering at 2x MSAA. SMAA 4x adds as little as 2.09 ms on top of a 2x forward-rendered scene. In forward rendering, SMAA 4x and T2x are about 1.46x and 4.09x faster than MSAA 8x. — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- The authors say post-processing on 1x color inputs is "unable to reconstruct accurate subpixel features", producing spurious pixels, gaps and flicker. T2x preserves line connectivity close to SSAA 16x, and S2x/4x "provide real subpixel features". Naive MLAA or FXAA per MSAA sample blurs, because sample offsets must be accounted for. — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- Reference code: [iryoku/smaa](https://github.com/iryoku/smaa), latest version 2.8 (Aug 2013). The project page lists the version history (T2x in v2.5, S2x and 4x in v2.7). — [SMAA project page](https://www.iryoku.com/smaa/)
- URP's `SubpixelMorphologicalAntialiasing.hlsl` preset defines: LOW threshold 0.15, 4 search steps, no diagonal or corner detection. MEDIUM 0.1, 8 steps, no diagonal or corner detection. HIGH 0.1, 16 steps, 8 diagonal steps, corner rounding 25. ULTRA 0.05, 32 steps, 16 diagonal steps, also defined. `SMAA_PREDICATION 0` and `SMAA_REPROJECTION 0` by default; S2x `subsampleIndices` are not set ("pass zero for SMAA 1x"). — [Unity Graphics repo, URP SMAA HLSL](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/SubpixelMorphologicalAntialiasing.hlsl)
- The URP API exposes only Low/Medium/High for SMAA quality. — [URP AntialiasingQuality enum](https://docs.unity3d.com/kr/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.AntialiasingQuality.html)
- Known URP SMAA issues: degraded quality at default (half) sampler precision on mobile. A black output with render scale above 1.05 was also reported. — [Unity issue: SMAA wrong results with default sampler precision](https://issuetracker.unity3d.com/issues/urp-smaa-produces-wrong-results-on-mobile-when-using-default-sampler-precision); [Unity issue: SMAA + render scale >1.05 renders black](https://issuetracker.unity3d.com/issues/urp-using-smaa-on-camera-and-render-scale-above-1-dot-05-on-pipeline-asset-causes-camera-to-render-black)
- Filmic SMAA (Jimenez, SIGGRAPH 2016, Activision) is the production successor used in Call of Duty: a morphological component plus temporal supersampling plus temporal filtering. — [Activision Research: Filmic SMAA](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing); [Dynamic Temporal AA and Upsampling in CoD (2017)](https://www.activision.com/cdn/research/Dynamic_Temporal_Antialiasing_and_Upsampling_in_Call_of_Duty_v4.pdf)
- **[unverified]** The URP camera's SMAA uses luma-based edge detection. The HLSL library has luma, color and depth variants; which one URP's `SMAA.shader` selects was not checked.

### Inferences
- "URP SMAA looks weak" comes down to three things. It is 1x only, so there is no sub-pixel information and no temporal component, and shimmer remains on thin geometry (railings, cables, shelf edges). The High preset has a 0.1 threshold, while Ultra (0.05) exists in the HLSL but is not exposed. In a dim scene, low-contrast edges fall under a luma threshold, so many edges are simply not detected. That last point is my inference: dark images give small luma deltas.
- Cheap URP improvements: a custom SMAA feature with the Ultra preset or a lower threshold, and depth or normal predication (`SMAA_PREDICATION 1`) so dim edges are caught.
- S2x in URP is hard: it needs SMAA to read the unresolved MSAA color (Texture2DMS) before URP's resolve, so a custom MSAA path. T2x is feasible with a custom renderer feature: 2-frame jitter, URP motion vectors and the SMAA reprojection shader. It is close to "light TAA" but keeps morphological sharpness.

### Gaps
- No maintained open-source SMAA T2x/S2x implementation for Unity URP found (searched GitHub via web search). Older Post Processing Stack v2/HDRP SMAA are also 1x. **[unverified]**

## 4. Supersampling / render scale with a good downsample filter

### Takeaway
SSAA fixes everything (edges, specular, sub-pixel), but cost scales with pixel count: 1.5x scale is 2.25x the shading. It makes sense as an "ultra" option for strong GPUs, or as a 1.25–1.5x boost on top of MSAA. URP's render scale above 1.0 is poorly documented, uses only plain bilinear sampling and has had bugs. A custom downsample (box or Mitchell/Lanczos) as the final blit is needed for good results.

### Cited Findings
- URP's "Upscaling Filter" applies only when Render Scale is below 1.0. Bilinear uses the API's linear filtering. Nearest-Neighbor is the only filter active at 1.0. The docs describe no filter for scales above 1.0. — [Unity 6.6 URP Asset manual](https://docs.unity3d.com/Manual/urp/universalrp-asset.html)
- Bug reports and forum posts about render scale above 1: UI disappearing above 1.05, no visible effect in some versions, and inconsistent behavior. — [Unity issue: UI disappears when changing render scale](https://issuetracker.unity.com/issues/14007/ui-disappears-when-changing-the-render-scale-value); [Unity Discussions: Render Scale?](https://discussions.unity.com/t/render-scale/787485)
- Valve: "If you've got GPU cycles to burn, BURN THEM". Scale the render target up on faster GPUs and down on slower ones. 1.4x is only a per-HMD recommendation. — [Valve GDC 2015 PDF](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Meta: spend GPU time on higher-resolution targets rather than more than 4x MSAA. — [Meta Mobile MSAA analysis](https://developers.meta.com/horizon/documentation/native/android/mobile-msaa-analysis/)
- Brute-force SSAA overhead "grows linearly with the number of samples". — [SMAA paper, supplementary Table 1](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)

### Inferences
- Cost: render scale s multiplies shaded pixels by s². 1.25x gives 1.56x, 1.5x gives 2.25x, 2.0x gives 4x (4K-equivalent at 1080p). Forward+ cluster count and the cost of full-screen custom passes also scale with resolution, unless the passes run after the downsample.
- Downsample filter: at integer 2.0x, a 2×2 box is exact and alias-free enough. At non-integer scales (1.25, 1.5), bilinear point-sampling skips source texels and causes moiré and shimmer. A wider filter helps: a tent or box of footprint 1/s, a Mitchell-Netravali (B=C=1/3) or a Lanczos-2. Lanczos is sharper but can ring on high-contrast HDR edges, so filter after tone mapping or use a tone-mapped-weighted ("Karis") average to avoid fireflies. These are standard signal-processing results, not sourced in this session. **[unverified]**
- Effort in URP: medium. Set render scale above 1 (or render to a custom-sized target), disable URP's final bilinear, and add a final custom pass that downsamples to the backbuffer before UI. Watch for URP render-scale bugs with UI and SMAA.

### Gaps
- No published Unity-specific benchmark or quality comparison of box vs Mitchell vs Lanczos downsampling for SSAA.

## 5. Shader-level AA: specular AA, mip-filtered normals and roughness, alpha-to-coverage, texture filtering

### Takeaway
MSAA and post-AA do not touch shading aliasing. For a custom HLSL surface shader, the cheap, proven fixes are geometric specular AA (raise roughness from screen-space derivatives of the normal), normal-variance-to-roughness in mips ("Toksvig"/LEAN-style), anisotropic texture filtering, and alpha-to-coverage for alpha-tested cutouts under MSAA. They are cheap per pixel and remove much of the "sparkle" TAA would otherwise be needed for.

### Cited Findings
- Valve, geometric specular AA (derivatives of the interpolated vertex normal):
  `float3 dx = ddx(N); float3 dy = ddy(N); float geoRough = pow(saturate(max(dot(dx,dx), dot(dy,dy))), 0.333); roughness = max(roughness, geoRough);` — they call it "hacky math", needed because dense meshes without normal maps also alias and "roughness mips can't help you". — [Valve GDC 2015 PDF](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Valve, normal-map mips: "Any mip filter that just generates an averaged normal loses important roughness information". They store per-mip the standard deviation of tangent normals (isotropic or a 2D anisotropic ellipse) and add it to artist roughness at each mip. With anisotropic gloss maps, this is "FREE". — [Valve GDC 2015 PDF](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Valve, texture filtering: force anisotropic filtering on for color and normal maps (8x default), trilinear for the rest. It "may be 'free'" if bottlenecked elsewhere. — [Valve GDC 2015 PDF](https://media.steampowered.com/apps/valve/2015/Alex_Vlachos_Advanced_VR_Rendering_GDC2015.pdf)
- Kaplanyan et al. 2016 (NVIDIA) filter the NDF in slope space using the pixel footprint and note that 16x MSAA does not fix specular aliasing. Clamping roughness from below (Vlachos) reduces aliasing but often causes other artifacts. — [NVIDIA GDC 2016 slides](https://developer.download.nvidia.com/gameworks/events/GDC2016/akaplanyan_specular_aa.pdf); [NVIDIA Research: Filtering Distributions of Normals (2016)](https://research.nvidia.com/sites/default/files/pubs/2016-06_Filtering-Distributions-of/NDFFiltering.pdf)
- Tokuyoshi & Kaplanyan, "Improved Geometric Specular Antialiasing" (I3D 2019), evaluate derivatives in projected half-vector space instead of slope space to reduce error. The JCGT 2021 follow-up, "Stable Geometric Specular Antialiasing with Projected-Space NDF Filtering", addresses errors at grazing angles. — [JCGT 2021 paper (PDF)](https://www.jcgt.org/published/0010/02/02/paper-lowres.pdf)
- Meta guidance on texture aliasing: mipmaps plus trilinear filtering. — [Meta: Common Rendering Mistakes](https://developers.meta.com/vr/blog/common-rendering-mistakes-how-to-find-them-and-how-to-fix-them/)
- **[unverified]** Unity HDRP Lit has built-in "Geometric Specular AA" (screen-space variance and threshold, based on Tokuyoshi-Kaplanyan). URP Lit does not, so a custom shader must add it. Unity's texture importer has no built-in "normal-variance-to-smoothness" mip option; this needs a custom importer or bake step.
- **[unverified]** Alpha-to-coverage (`AlphaToMask On` in ShaderLab) converts alpha-tested cutouts into MSAA coverage, giving smooth edges on foliage, grilles and fences. It works only with MSAA on. A sharpened alpha (`(a - cutoff)/fwidth(a) + 0.5`) keeps edges crisp.

### Inferences
- For this project's custom `Stealth/Surface` shader: add Valve-style or Tokuyoshi-style geometric roughness widening. It costs a few ALU plus ddx/ddy on data already in registers. Bake normal-map variance into roughness or smoothness mips in the texture or shapebake pipeline (offline, zero runtime cost). Force aniso 8x on color and normal maps. Under MSAA, use Valve's centroid-normal trick at silhouettes.
- In dim lighting, specular highlights from small lamps on rounded furniture edges (beveled models with dark gaps and handles) are the likely remaining sparkle source once edges are fixed. Geometric specular AA targets exactly that.
- A small negative mip bias (-0.25 to -0.5) can restore texture crispness lost to blur, but under no-TAA it increases texture shimmer. Use it only with SSAA or TAA, not with pure MSAA. This is a common practice inference **[unverified]**.

### Gaps
- No Unity URP sample of Tokuyoshi-Kaplanyan specular AA found or inspected in this session.

## 6. TAA-plus-spatial hybrids and MSAA + lightweight temporal resolve

### Takeaway
Shipped hybrids show that a short-history temporal component plus a morphological or MSAA spatial component keeps more sharpness than full TAA: SMAA T2x (2-frame), SMAA 4x (S2x + temporal), Filmic SMAA in Call of Duty, and CMAA2 with an optional temporal pass and RCAS in BeamNG. In URP, all of these need a custom renderer feature, since built-in TAA is exclusive with MSAA.

### Cited Findings
- SMAA T2x costs about 1.32 ms at 1080p on a GTX 470, "on par with the fastest MLAA implementation", while reconstructing sub-pixel detail close to SSAA 16x. SMAA 4x is "the most robust mode": if reprojection fails on disocclusion, the morphological and MSAA parts still reduce aliasing. — [SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)
- Filmic SMAA (CoD) = morphological, temporal supersampling and temporal filtering components. It was later extended with dynamic upsampling. — [Activision Research](https://research.activision.com/publications/archives/filmic-smaasharp-morphological-and-temporal-antialiasing); [CoD 2017 talk PDF](https://www.activision.com/cdn/research/Dynamic_Temporal_Antialiasing_and_Upsampling_in_Call_of_Duty_v4.pdf)
- BeamNG CMAA2 port with an optional temporal pass and RCAS sharpening. — [BeamNG docs](https://documentation.beamng.com/modding/postfx/compute_example/)
- URP TAA cannot be combined with MSAA. — [Unity URP anti-aliasing manual](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/anti-aliasing.html)
- NVIDIA "Adaptive Temporal Antialiasing" (2018) is another hybrid: TAA with ray-traced supersampling where history fails. — [NVIDIA ATAA preprint](https://research.nvidia.com/sites/default/files/pubs/2018-08_Adaptive-Temporal-Antialiasing/adaptive-temporal-antialiasing-preprint.pdf) (not read in detail)

### Inferences
- Options, roughly by effort in URP:
  1. **MSAA 4x + CMAA2 or SMAA(Ultra) post-resolve + specular AA**: no temporal blur. Medium effort; mostly a renderer feature plus shader changes.
  2. **SMAA T2x-style**: two alternating sub-pixel jitters (±0.25 px), a reprojection blend with only one history frame, and a velocity-weighted rejection. This is "TAA with low history". It keeps about native sharpness and suits slow first-person movement. High effort: jitter injection into URP's camera matrices, motion vectors, a custom shader.
  3. **MSAA + light temporal resolve**: per-sample custom resolve with a 2–4-frame exponential history and neighborhood clamp. High effort and conflicts with URP's own resolve; only worth it if 1 or 2 still shimmers.
  4. **Ultra preset**: SSAA 1.5–2.0x with a box or Mitchell downsample plus option 1 or 2.
- With a slow camera, low contrast and dim lighting, reprojection is reliable, so a short-history (2-frame) temporal component would show little ghosting. That is my inference from the T2x/Filmic SMAA design rationale, not a measured result.

### Gaps
- No public Unity URP implementation of SMAA T2x, Filmic SMAA or MSAA+temporal resolve found.
- Digital Foundry analyses of specific games (Doom Eternal, Forza Horizon, Half-Life: Alyx) were not fetched; the engine examples in section 1 are **[unverified]**.
- No source compared analytic or geometric edge AA (GPAA/GBAA, conservative-raster coverage, barycentric edge distance) in a modern engine. The SMAA paper notes that DEAA/GPAA/GBAA give "almost perfect gradients with great temporal stability" but "cannot handle subpixel features" and need extra buffers or geometry passes ([SMAA paper](https://www.iryoku.com/smaa/downloads/SMAA-Enhanced-Subpixel-Morphological-Antialiasing.pdf)). In URP they would need a custom pass writing edge distances (`SV_Barycentrics` needs DX12 SM 6.1 **[unverified]**), so high effort for little gain over MSAA.

## Summary comparison table (synthesis; costs scaled from cited GTX 1080 / GTX 470 data, treat as estimates)

| Method | Removes | Keeps sharp | Est. cost 1080p / 1440p (GTX 1080-class) | URP effort |
| --- | --- | --- | --- | --- |
| MSAA 2x | Geometric edges (partial sub-pixel) | Yes, fully | ~0.3 / ~0.5 ms + lost depth priming | Low (toggle) + fix depth-reading passes |
| MSAA 4x | Geometric edges, sub-pixel geometry | Yes, fully | ~0.6 / ~1.1 ms + lost depth priming | Low + same fixes; A2C for cutouts |
| CMAA2 | Visible geometric edges; some shader edges | Most sharp of post-AA (least source change) | ~0.15 / ~0.25 ms | Medium (compute renderer feature; port exists, immature) |
| SMAA 1x (URP built-in, High) | Edges above luma threshold, good diagonals | Sharper than FXAA | ~0.3 / ~0.5 ms | None (built-in); Ultra or predication needs custom |
| SMAA T2x | Edges + sub-pixel + some shimmer | Near native (2-frame) | ~SMAA 1x + 0.3 ms | High (jitter, reprojection) |
| SMAA S2x / 4x | Edges + sub-pixel (+ temporal for 4x) | Yes | MSAA 2x + ~1 ms | Very high in URP (pre-resolve MSAA access) |
| SSAA 1.5x / 2x + good downsample | Everything incl. specular | Yes (filter-dependent) | 2.25x / 4x shading cost | Medium (custom downsample blit) |
| Geometric specular AA + roughness mips + aniso | Specular sparkle, normal-map shimmer | Slightly duller highlights | ~free (few ALU) | Low-medium (shader + bake) |
| Alpha-to-coverage | Alpha-test cutout edges (with MSAA) | Yes | ~free | Low (`AlphaToMask On`) |
