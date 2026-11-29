# Why TAA blurs fine detail and the known in-algorithm fixes

Scope: real-time rasterised TAA (native resolution and temporal upscaling), with notes on which fixes are cheap to add to an existing resolve and which need it rewritten. Target context: thin ~1 px features such as furniture panel grooves and door gaps a few metres away, in Unity URP.

Source-quality note: the Yang/Liu/Salvi survey PDF (behindthepixels.io), Salvi's GDC 2016 deck (binary PDF, could not extract text), the Call of Duty v4 PDF (connection reset) and the Filmic SMAA PDF (404) could not be read this session. Claims attributed to Karis 2014, Salvi 2016, Jimenez 2016 and the survey are therefore taken from secondary sources that summarise them (Tardif, López, the TU Wien report, the Playdead source code), or are marked as unverified in Gaps/Inferences.

## Mechanisms: how TAA softens ~1 px detail

### Takeaway
Blur comes from four compounding sources. (1) Every frame the history is resampled at a sub-pixel position, and bilinear resampling acts as a low-pass filter whose blur builds up through the exponential feedback loop. (2) The current frame is reconstructed with a wide filter. (3) Neighbourhood clamping/clipping throws away valid sub-pixel detail that falls outside the current 3x3 colour box. (4) Jittered texture UVs average texels across frames and mip selection does not account for the extra samples. Jitter leaking into motion vectors makes it worse.

### Cited Findings
- **The reprojected sample almost never lands on a texel centre.** Because of this, history lookup is always a resample. Nearest sampling snaps; bilinear blurs. "The reconstruction error adds up across frames in the accumulation buffer." — [López / redorav, "Temporal AA and the Quest for the Holy Trail"](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **The resampling filter matters because of the reprojection.** Tardif: the shading point rarely lands on a pixel centre in the previous frame, so the reconstruction filter's sharpness matters, and "a sharper reconstruction will keep things from getting too blurry and smeary." — [Alex Tardif, "Temporal Antialiasing Starter Pack"](https://alextardif.com/TAA.html)
- **Typical blend factors.** Current-frame weight is 0.1 with 0.9 history (López), or 0.05 with 0.95 history ("decent default", Tardif). López notes the factor only sets convergence speed, not jitter magnitude. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/), [Tardif](https://alextardif.com/TAA.html)
- **Unity URP exposes the history blend as `baseBlendFactor` (0..1).** "Higher values improve anti-aliasing but increase ghosting." — [Unity URP TemporalAA.Settings API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.TemporalAA.Settings.html)
- **Reconstruction filter of the current frame.** Karis (UE4 2014) used Blackman-Harris. Stachowiak found "Mitchell-Netravali yields a bit more sharpness", and Tardif agrees from experience, so his sample uses a 3x3 Mitchell filter. — [Tardif](https://alextardif.com/TAA.html)
- **Neighbourhood clamping.** A 3x3 min/max colour box from the current frame is used to clamp history. When neighbourhood variance is high the box grows and trailing returns, so "extra information is needed". — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **URP `varianceClampScale` (0.001–10, "good values around 1.0").** "Lower values reduce ghosting but increase flicker, and higher values do the reverse." — [Unity URP API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.TemporalAA.Settings.html)
- **Texture-space blur.** Screen-space jitter also shifts texture UVs, so mip sampling loses detail. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **Godot's rationale.** TAA makes the image blurrier, "which can be counteracted to an extent by using a negative mipmap LOD bias". — [Godot engine commit (mirror)](https://git.muellers-software.org/Nixyri/godot/commit/4808d01b2bcda54db15e1e2649e0a38c37886ee1)
- **Jitter in motion vectors causes blur.** Jitter must be removed from velocity: `(currentPosNDC.xy - jitter) - (previousPosNDC.xy - previousJitter)`. Otherwise sampling falls outside the intended reconstruction area and blurs. — [Tardif](https://alextardif.com/TAA.html)
- **FSR2 says the same.** "Motion vectors should not have jitter applied." — [AMD FidelityFX FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Jitter range and sequence.**
  - Offsets are kept within ±½ pixel. 4–8 samples per cycle are recommended, and sequence quality matters more for static images. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
  - Tardif uses Halton(2,3) with 8 phases, mapped as `2*H-1` divided by resolution, and mentions R2 as an alternative. — [Tardif](https://alextardif.com/TAA.html)
  - FSR2 uses Halton(2,3) with phase count `ceil(8*n^2)` (n = per-axis upscale). That gives 18/23/32/72 phases for Quality/Balanced/Performance/Ultra Performance, and a custom sequence should never produce (0,0). — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **URP `jitterScale`.** "Lower values reduce flicker and jitter but produce more aliasing." — [Unity URP API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.TemporalAA.Settings.html)
- **Stability against sharpness.** Epic: how much history is weighted during movement "is a tradeoff between image stability and sharpness". — [Epic, TSR FAQ](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-frequently-asked-questions-for-unreal-engine)
- **Survey structure.** The survey splits TAA into sample accumulation and history validation, and analyses open image-quality problems, blur among them. — [Yang, Liu, Salvi 2020, CGF 39(2):607–621](https://diglib.eg.org:443/handle/10.1111/cgf14018); [NVIDIA page / PDF link](https://research.nvidia.com/labs/rtr/publication/yang2020survey)

### Inferences
- **Clamping hits a 1 px dark groove hardest.**
  - On a light furniture panel the groove often appears in only some jitter phases.
  - In a frame where the groove is missing from the 3x3 neighbourhood, the history's dark value lies outside the box and gets clamped to panel colour.
  - The groove then washes out, or flickers between clamped and unclamped.
  - This is the "clamping removes valid sub-pixel detail" mechanism. A 3x3 box can only keep features that some current-frame sample sees.
- **Bilinear blur compounds through feedback.**
  - With history weight 0.9–0.95, the effective accumulation is 10–20 frames.
  - Under slow camera motion each frame adds a fractional-offset bilinear blur.
  - So at a few metres, where grooves are ~1 px, steady motion blurs far more than a static camera does.
  - This explains "sharp when still, soft when walking".
- **Box vs Blackman-Harris/Mitchell.**
  - A box or unweighted current-frame filter is the blurriest option.
  - Gaussian or Blackman-Harris filters with radius ≥1 px also soften.
  - Mitchell or a narrower kernel is sharper.

### Gaps
- No primary-source numbers for the blur caused by each mechanism (e.g. MTF or PSNR loss from bilinear against bicubic history). The survey PDF and Salvi deck could not be read.
- Karis 2014 slide specifics were not verified this session: Blackman-Harris approximated by a Gaussian fit, YCoCg, clip-towards-centre, luminance weighting. Tardif's summary is the source used.
- Motion-vector precision (e.g. RG16F against RG32F velocity, and quantisation causing sub-pixel drift) was not found in the sources read.

## Fixes: what exists, how much it helps, what it costs

### Takeaway
- **Cheapest, add-on fixes:**
  - Post-TAA sharpening: CAS or RCAS, about one extra pass.
  - Negative texture mip bias: −0.5 to −1 at native, `log2(render/display) − 1` for upscalers. No resolve change, slight cost to texture bandwidth.
- **Moderate fixes inside the resolve:**
  - Catmull-Rom history sampling, 9 or 5 taps.
  - Variance clipping in YCoCg with clip-towards-centre.
  - A sharper current-frame filter.
  - Luminance and velocity-adaptive feedback.
- **Large rewrites:**
  - Thin-feature "locks", reactive/transparency masks, depth-based disocclusion, Lanczos resampling (the FSR2 class).
  - Each trades blur against ghosting or flicker.

### Cited Findings

**1. Post-TAA sharpening (cheap add-on)**
- **What CAS does.** AMD CAS adapts sharpening per pixel for an even result, sharpening already-sharp areas less. It "was designed to improve existing TAA solutions, which often blur images through temporal feedback". It can scale in the same pass. No ms cost is published on the overview page. — [AMD GPUOpen, FidelityFX CAS](https://gpuopen.com/fidelityfx-cas/)
- **URP has CAS built in.** `contrastAdaptiveSharpening` (0–1, 0 = off) "Enables high quality post sharpening to reduce TAA blur", and FSR upscaling overrides it. — [Unity URP API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.TemporalAA.Settings.html)
- **How FSR RCAS works.**
  - Samples a 5-tap cross.
  - Picks the maximum weight `w` that avoids clipping, limits it, then scales by `sharp`.
  - Runs at output resolution with no scaling.
  - — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Sharpening in other engines.**
  - The TU Wien TAA report says sharpening "can help to alleviate the subtle blurriness". It compares a 5-tap gradient sharpener with FidelityFX CAS. — [Cech 2023, TU Wien TAA report](https://www.cg.tuwien.ac.at/research/publications/2023/cech-2023-taa/cech-2023-taa-Report.pdf) (summary via search snippet; the PDF was too large to fetch)
  - Epic's TSR has no sharpening of its own, but the tonemapper after it has optional sharpening. — [Epic TSR FAQ](https://dev.epicgames.com/documentation/en-us/unreal-engine/temporal-super-resolution-frequently-asked-questions-for-unreal-engine)
- **Consumer guidance (weak source).** Use TAA plus in-game sharpening at 30–50% when DLAA is unavailable. — [mobilepixels blog](https://www.mobilepixels.us/blogs/blog/best-anti-aliasing-mode)

**2. Sharper history resampling (inside resolve, moderate)**
- **Catmull-Rom.** Catmull-Rom (B=0, C=0.5) has negative lobes that add a high-pass component, and C adjusts sharpness. Tap counts:
  - Full filter: 16 taps.
  - Bilinear-optimised: 9 taps (UE4).
  - Jimenez / Call of Duty: 5 taps, dropping the corners.
  - — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **Tardif's sample** uses Pettineo's optimised Catmull-Rom for history. — [Tardif](https://alextardif.com/TAA.html)
- **Bicubic against bilinear.** Bicubic history (B-spline 4 taps, Catmull-Rom 9 taps) leads to "much crispier results, especially when motion is involved". — [Cech 2023, TU Wien](https://www.cg.tuwien.ac.at/research/publications/2023/cech-2023-taa/cech-2023-taa-Report.pdf) (search snippet)
- **FSR2 uses Lanczos(x,2).** It applies the kernel to both the current-frame upsample (5x5 kernel, 4x4 actually sampled) and history reprojection. — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)

**3. Negative texture mip bias (cheap add-on, material/sampler side)**
- **FSR2 formula.** `mipBias = log2(renderResolution/displayResolution) − 1.0`, giving:

  | Mode | Mip bias |
  | --- | --- |
  | Quality | −1.58 |
  | Balanced | −1.76 |
  | Performance | −2.0 |
  | Ultra Performance | −2.58 |

  The formula gives −1.0 at native, but AMD does not state a native value. — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **BeamNG uses the same formula**, −1 at 100% scale: "one mip sharper so the upscaler has high frequency content". — [BeamNG docs, Temporal Upscaling](https://documentation.beamng.com/modding/postfx/upscaling/)
- **URP `mipBias` range is −1..0.** Lowering it "can slightly reduce texture blur at a performance cost" and needs mip maps. — [Unity URP API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@14.0/api/UnityEngine.Rendering.Universal.TemporalAA.Settings.html)
- **Godot** applies about −0.5 for TAA (and −0.25 for FXAA, though the snippet is ambiguous). — [Godot commit](https://git.muellers-software.org/Nixyri/godot/commit/4808d01b2bcda54db15e1e2649e0a38c37886ee1)
- **Risk.** A negative bias can bring aliasing back and costs performance. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **Alternative: UV unjittering (Martin Sobek).** Convert screen jitter to a UV offset with `ddx_fine`/`ddy_fine` so texture sampling matches the unjittered case. Described as inexpensive. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)

**4. Better history rectification (inside resolve)**
- **Tardif's variance clipping.**
  - 3x3 mean/σ with γ = 1.0, combined with a min/max clamp and Playdead's `clip_aabb`.
  - He suggests exposing clip strength as a player slider (ghosting against flicker/aliasing).
  - — [Tardif](https://alextardif.com/TAA.html)
- **Neighbourhood clipping is the core of modern TAA.** "Neighborhood clipping [MALAN 2012][KARIS 2014] is the main ingredient behind the success of recent temporal supersampling methods." — [Salvi, GDC 2016 "An Excursion in Temporal Supersampling"](https://developer.download.nvidia.com/gameworks/events/GDC2016/msalvi_temporal_supersampling.pdf) (search snippet; the deck body could not be extracted)
- **Playdead INSIDE TAA (MIT, Unity).**
  - **Clip towards the AABB centre:** "only clips towards aabb center (but fast!)".
  - **YCoCg:** chroma bounds are tightened around the current sample (`chroma_extent = 0.25*0.5*(cmax.r-cmin.r)`).
  - **Neighbourhood options:** 3x3 min/max, a "rounded" 3x3 blended 50/50 with a 5-tap cross, or 4 diagonal taps whose spread scales with sub-pixel motion (`_GatherBase 0.5`, `_GatherSubpixelMotion 0.1666`).
  - **Unjittered current-colour fetch** (`ss_txc - _JitterUV`).
  - — [Playdead TemporalReprojection.shader](https://raw.githubusercontent.com/playdeadgames/temporal/master/Assets/Shaders/TemporalReprojection.shader)
- **Credits in the Playdead repo.** Neighbourhood clamping comes from Sousa's SMAA 1tx, YCoCg clipping and neighbourhood rounding from Karis, unbiased luminance-difference weighting from Lottes. — [playdeadgames/temporal README](https://github.com/playdeadgames/temporal)

**5. Adaptive feedback: luminance, velocity, contrast (inside resolve, cheap once you have a resolve)**
- **Playdead's adaptive feedback.**
  - `k_feedback = lerp(_FeedbackMin, _FeedbackMax, unbiased_weight²)`.
  - The weight is the luminance difference between history and current, normalised by the brighter value (floor 0.2), then inverted and squared. Credited to Lottes.
  - Fast pixels fall back to motion blur. Trust is 1 at ≤2 px/frame and 0 at ≥15 px.
  - — [Playdead shader](https://raw.githubusercontent.com/playdeadgames/temporal/master/Assets/Shaders/TemporalReprojection.shader)
- **Anti-flicker luminance weighting.**
  - Tardif scales each weight by `1/(1+luma)` after a `rcp(max(r,g,b)+1)` compression, noting it does not eliminate flicker. — [Tardif](https://alextardif.com/TAA.html)
  - López compares `1/(1+L)` with log weighting and notes the weighting dims speculars. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)
- **Disocclusion by velocity difference.**
  - Use the length of current minus previous velocity, with ramp `saturate((len−0.001)*10)`.
  - Then lerp toward a blurred neighbourhood, or change the convergence factor.
  - Velocity dilation picks the nearest-depth or largest velocity in the 3x3.
  - — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)

**6. Thin-feature preservation, masks, depth rejection (FSR2-class, needs a rewrite)**
- **Thin-feature locks.** FSR2 compares 3x3 luminance against a threshold to "preserve thin features such as wires or chain-link fences".
  - Lock lifetime decays by the initial length divided by the jitter sequence length per frame.
  - A lock is dropped on a large luminance change.
  - — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Reactive mask (0..1).** Alpha-blended objects write their alpha to it. Clamp the maximum to about 0.9, since values near 1 rarely look good. The auto-reactive defaults are scale 5.0 and max 0.9. — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Transparency & composition mask.** 1 removes the lock and the luminance-instability factor. — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Depth disocclusion.**
  - Reproject depth into the previous view and compare the delta with the Akeley separation kSep.
  - Dilate depth over 3x3 (nearest depth plus its motion vector).
  - — [AMD FSR2 manual](https://gpuopen.com/manuals/fidelityfx_sdk/techniques/super-resolution-temporal/)
- **Hybrid Reconstruction AA (Drobot).** Estimates reconstruction error and compensates for it. — [López](https://www.elopezr.com/temporal-aa-and-the-quest-for-the-holy-trail/)

### Inferences
- **For URP specifically, the zero-code steps come first:**
  - Raise `contrastAdaptiveSharpening` (CAS, 0–1).
  - Set `mipBias` to −0.5…−1.
  - Lower `baseBlendFactor`, which shortens history: less blur and ghosting, but more aliasing.
  - Raise `varianceClampScale` a little, which keeps more sub-pixel history: less flicker loss on grooves, more ghosting.
  - Mip bias only affects textured detail (normal-map grooves, baked groove maps). It does nothing for geometric ~1 px gaps; those depend on the clamp and the history resampling.
- **Sharpening has limits.**
  - It restores apparent contrast of grooves that survived at reduced amplitude.
  - It cannot restore grooves that clamping removed or made flicker.
  - It also amplifies residual jitter shimmer and noise, which is why CAS/RCAS are contrast-limited.
- **Fixes in order of help for geometric 1 px grooves:**
  - Catmull-Rom history: removes the per-frame bilinear blur, the largest motion blur source.
  - Variance clipping γ≈1–1.25 in YCoCg instead of a tight min/max box: keeps more valid sub-pixel detail.
  - Sharper current-frame weights.
  - Then CAS.
- **Catmull-Rom costs** about 5–9 bilinear taps instead of 1. It can overshoot or ring, so the result should be clamped afterwards; the neighbourhood clip already does this.
- **The cost axis for each fix:**
  - Longer history or wider clip trades blur for ghosting.
  - Tighter clip trades it for flicker.
  - Sharpening and negative bias trade it for shimmer and aliasing.
  - Locks and masks trade it for code complexity.
- **Probable cause of residual blur in URP's own TAA.** I did not read the URP TAA source this session. Whether it already uses Catmull-Rom history and variance clipping is an open check (see Gaps).

### Gaps
- **No measured numbers per fix.** The sources read give no measured sharpness gain (PSNR, SSIM, FLIP, MTF) for each fix. The TU Wien report (Cech 2023) likely has comparisons but was over the fetch size limit. Read it locally for numbers.
- **Jimenez, Filmic SMAA / SMAA T2x (SIGGRAPH 2016).** Specifics not verified (the PDF URL 404'd). From prior knowledge only: 5-tap bicubic history and history sharpening. The Call of Duty v4 dynamic TAA/upsampling PDF failed to load (connection reset).
- **Salvi GDC 2016 variance clipping.** γ values and the comparison with min/max were not extracted. Tardif's γ=1.0 is the only sourced value.
- **Not researched this session:** Decima/Horizon (Drobot/de Carpentier), Lou Kramer (AMD) and Pedersen's GDC talk text. Pedersen's techniques are covered through the INSIDE shader source.
- **No published ms cost found** for CAS/RCAS on the pages read.
- **URP TAA internals not verified:** its history filter and clamp method, and its default values for `baseBlendFactor`/`varianceClampScale`/`mipBias`. The API page lists no defaults. Inspect the URP package shader `TemporalAA.hlsl` in the project's Library/PackageCache.
