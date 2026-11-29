# Content- and shader-side techniques that keep fine surface detail readable under minification and TAA

Context for the writer: the project uses a custom HLSL surface shader (Stealth/Surface, URP Forward+) and an offline Blender/Cycles bake that writes per-model normal + mask maps (R occlusion, G edge, B cavity) into 2048 px texture arrays with a 16 px island margin. "Feasible here" notes in the Inferences sections refer to that setup.

## Why normal-map detail vanishes at distance, and the fixes (Toksvig, LEAN/CLEAN, variance-to-roughness baking, geometric specular AA)

### Takeaway
When a normal map is mipmapped, its grooves and bevels average toward a flat normal while roughness/gloss averages on its own. A bumpy, glossy surface therefore turns smooth and mirror-like at distance, and its highlights shimmer. The standard fix is to move the lost normal variance into roughness per mip, either offline (baked Toksvig/variance roughness, as in UE Composite Texture and CoD WWII) or at runtime from the averaged normal's length. A second, independent term adds roughness from screen-space normal derivatives (geometric specular AA: Kaplanyan 2016, Tokuyoshi-Kaplanyan 2019/2021). Both fit in a custom HLSL shader plus an offline bake.

### Cited Findings
**The mechanism**
- CoD: WWII notes: "If we mipmap our normal and gloss map independently, … normal maps tend towards flat surfaces as they mip, while gloss averages out." A very bumpy but glossy surface "turns more and more mirror-like" in the distance. Pushing normal variation into gloss avoids this. — [Chan, Material Advances in Call of Duty: WWII, SIGGRAPH 2018 course notes](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- The same notes say normal maps and gloss maps describe geometry at different scales: "Normals become microfacet orientations when viewed from afar." — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- Self Shadow's survey makes three points:
  - Flattening normal maps in the distance is the wrong fix, because it makes surfaces look glossier.
  - Lowering specular power by distance needs manual tuning and fails on maps that mix bumpy and flat areas.
  - MSAA, post-AA and TAA do not fix specular shimmer. Post-AA cannot stop highlights popping in and out, and TAA depends on frame coherency.

  — [Self Shadow, "Specular Showdown in the Wild West" (2011)](https://blog.selfshadow.com/2011/07/22/specular-showdown/)
- Kaplanyan et al. 2016: small, high-energy highlights alias when there are few shading samples per pixel. Even 16x MSAA does not solve it, because highlights are usually smaller than geometric details. — [Kaplanyan, Hill, Patney, Lefohn, "Filtering Distributions of Normals for Shading Antialiasing", HPG 2016](https://research.nvidia.com/sites/default/files/pubs/2016-06_Filtering-Distributions-of/NDFFiltering.pdf)

**Toksvig (2004/2005)**
- Toksvig estimates bump variance from the shortening of the averaged normal in the mip chain, and uses that to scale down the specular exponent. — [Toksvig, "Mipmapping Normal Maps", NVIDIA whitepaper](https://developer.download.nvidia.com/whitepapers/2006/Mipmapping_Normal_Maps.pdf)
- Runtime Toksvig has pitfalls:
  - It cannot work with two-channel normals (BC5/3Dc/DXT5nm), because the shader reconstructs a unit vector and the length is lost.
  - DXT1 compression and renormalization distort the length.
  - Bilinear magnification shows blockiness.
- Self Shadow therefore recommends a baked "Toksvig map": compute the factor offline from high-precision, Gaussian-prefiltered normals per mip and store it as an auto-generated gloss/roughness map. It compresses well, avoids the precision problems, and can sit in the import pipeline. A baked CLEAN-variance variant removes more shimmer at the cost of slightly more highlight blooming. Hand-painting over the baked map can bring aliasing back.

  — [Self Shadow 2011](https://blog.selfshadow.com/2011/07/22/specular-showdown/)

**LEAN / CLEAN (Olano & Baker 2010)**
- LEAN stores two mipmapped textures (first and second moments) instead of one normal map. It filters highlights correctly at every scale and supports anisotropy. Self Shadow estimates its storage at 8x or more of DXT, with high precision needs, and it needs an extra tangent in deferred. CLEAN drops anisotropy and roughly halves the storage. It shipped in Civilization V (water). — [Olano & Baker, LEAN Mapping (I3D 2010)](https://userpages.cs.umbc.edu/olano/papers/lean/); [Self Shadow 2011](https://blog.selfshadow.com/2011/07/22/specular-showdown/)
- Olano & Baker report that Toksvig is less accurate than LEAN at far distances. — [LEAN Mapping paper](https://www.cse.chalmers.se/edu/year/2011/course/TDA361/Advanced%20Computer%20Graphics/LEANMapping.pdf)

**Shipped variance-to-roughness bakes**
- Unreal's Composite Texture modifies roughness from the normal map's variation "mostly from mip levels". The normal map needs at least as many mips as the roughness texture and the same UV layout. Its stated aim is to reduce aliasing and shimmering of normal maps in the distance. — [UE 4.26 Composite Texture docs](https://docs.unrealengine.com/4.26/en-US/RenderingAndGraphics/Textures/Composite)
- An Epic forum reply explains that it measures the detail lost when the normal map's mips are generated, converts that into a roughness change, and adds it to the matching roughness mip. It is not a full normal-to-roughness conversion. — [UE forums](https://forums.unrealengine.com/t/composite-texture-mode-normal-roughness-explained/149549)
- CoD: WWII algorithm (no extra channels, GGX-specific):
  1. Turn each texel's gloss into a "shortened normal" whose length encodes the NDF width.
  2. Mipmap the shortened normals. Averaging them equals averaging their NDFs.
  3. At each mip, read gloss back from the vector length through a table and renormalize.
  4. Store normals as BC5S and gloss in one channel of a composite texture with metalness and occlusion. Lower mips come out darker, meaning lower gloss.

  The method credits Toksvig. The authors treated MIP 0 normals as facets so that artist-authored MIP 0 is not altered. Detail normal maps need a separate gloss-combining step. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- Ready at Dawn (The Order: 1886) used Han et al.'s frequency-domain normal map filtering. It fits a vMF lobe per texel and convolves it with the BRDF. The Order sample compares LEAN, Toksvig, precomputed Toksvig and in-shader vMF. — [Neubelt & Pettineo, SIGGRAPH 2013 notes](https://blog.selfshadow.com/publications/s2013-shading-course/rad/s2013_pbs_rad_notes.pdf); [MJP, SIGGRAPH follow-up](https://therealmjp.github.io/posts/siggraph-follow-up)

**Unity's ready-made HLSL (core ShaderLibrary `CommonMaterial.hlsl`)**
- `TextureNormalVariance(avgNormalLength)` is "based on The Order : 1886 … Basically Toksvig with an intermediate single vMF lobe". It computes `kappa = (3r − r³)/(1 − r²)` from the average normal length r, then `variance = 0.25 / kappa`. It only applies when r < 1. — [Unity Graphics repo, CommonMaterial.hlsl](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl)
- `NormalFiltering(perceptualSmoothness, variance, threshold)` returns `roughness² = saturate(roughness² + min(2·variance, threshold²))`. It cites Pixar's "Geometry into Shading" eq. 3. — [CommonMaterial.hlsl](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl)
- `GeometricNormalVariance(geometricNormalWS, screenSpaceVariance)` returns `screenSpaceVariance · (|ddx N|² + |ddy N|²)`, credited to "Tokuyoshi / Kaplanyan et al.". The comment says screenSpaceVariance should be at most 0.5² = 0.25. There is also a `ProjectedSpaceNormalFiltering` variant, from "Stable Geometric Specular Antialiasing with Projected-Space NDF Filtering". HDRP's baked-variance path decodes with `NORMALMAP_HIGHEST_VARIANCE 0.03125`. — [CommonMaterial.hlsl](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonMaterial.hlsl)
- HDRP exposes geometric specular AA as "Screen Space Variance" (strength) plus "Threshold", the maximum smoothness reduction. The effect "modifies the smoothness values on surfaces of curved geometry". — [Unity HDRP manual: Geometric Specular AA](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Geometric-Specular-Anti-Aliasing.html)
- An HDRP commit notes that hardware filtering of the normal map used for variance should be trilinear to stay conservative, and that anisotropic filtering risks under-filtering. A forum report says derivative-based geometric AA can look blocky on polygons seen edge-on. — [Unity HDRP search summary / forum thread](https://forum.unity.com/threads/geometric-specular-aa.514270/)

**Geometric specular AA papers**
- Kaplanyan et al. 2016 project the pixel footprint into slope space and filter the NDF there (Beckmann with an anisotropic Gaussian kernel). The method is GPU-friendly, temporally stable, and compatible with deferred shading and normal maps. It won HPG 2016 best paper. — [NVIDIA publication page](https://research.nvidia.com/publication/2016-06_filtering-distributions-normals-shading-antialiasing.md); [GDC 2016 slides](https://developer.download.nvidia.com/gameworks/events/GDC2016/akaplanyan_specular_aa.pdf)
- Tokuyoshi & Kaplanyan, "Improved Geometric Specular Antialiasing" (I3D 2019), cut estimation error by evaluating derivatives in projected half-vector space instead of slope space (as described by Chermain et al.). The 2021 JCGT follow-up, "Stable Geometric Specular Antialiasing with Projected-Space NDF Filtering", adds a filtering space that stays stable and analyzes derivative error at grazing angles. The 2021 paper says earlier work used σ² = 0.25. — [Tokuyoshi & Kaplanyan JCGT 2021](https://www.jcgt.org/published/0010/02/02/paper-lowres.pdf); [Chermain et al. 2021](https://publis.icube.unistra.fr/docs/15022/Chermain2021RealTime.pdf)

### Inferences
- Feasible here, in order of value:
  - **(a) Offline variance-to-roughness bake.** In the Blender/Python bake step, compute each mip of the normal map from the high-precision normal, measure the shortened length r per texel, convert it with the Unity/Order formula (`variance = 0.25/kappa`), and add `2·variance` to roughness² of the same mip. Mips must then be authored offline and not generated by Unity, or the variance must be stored in a spare channel. The mask array's R/G/B channels are all taken, so this needs a roughness channel elsewhere or a fourth (A) channel.
  - **(b) Runtime geometric specular AA.** Copy `GeometricNormalVariance` and `NormalFiltering` into the surface shader. This is a few ALU ops plus ddx/ddy of the interpolated world normal, and it handles curved silhouettes and bevels the textures cannot.
  - **(c) Runtime Toksvig from the sampled normal's length** is not viable if the normals are BC5 / two-channel, because z is reconstructed and the length is lost.
- These techniques fix shimmer and the "flat-and-glossy at distance" look. They do not make a groove *visible*: they trade highlight sparkle for broader, duller specular. Visibility of grooves at distance has to come from the occlusion/cavity terms in the next section.
- Removing specular shimmer at the shader level directly cuts the history-rejection and flicker work TAA must do, so TAA can run with less aggressive clamping and less blur.

### Gaps
- I could not open the Tokuyoshi 2019 I3D paper itself. Its exact derivative formulation is reported second-hand (Chermain et al.).
- I found no source on whether Unity 6 URP (as opposed to HDRP) ships geometric specular AA or the normal-variance import postprocessor. The URP Lit shader is believed not to have it, but I did not verify this.
- The CoD: Advanced Warfare 2015 notes were not read. Whether Advanced Warfare already used the normal-into-gloss mip bake is unconfirmed.

## Encoding cavities and grooves so they survive mips (AO/cavity maps, mip filters, geometry vs normal map, widening grooves)

### Takeaway
Shading from a normal map is a *direction*, and averaging directions cancels it out. Occlusion and cavity are *scalar darkening*, and averaging keeps that as a grey that persists. So the robust way to keep a seam readable far away is a scalar term (AO/cavity) applied to lighting, not the normal map. Feature size still has to be set against the expected pixel footprint: shipped-art guidance is to keep a consistent minimum bevel size and to exaggerate bevels and seams for objects seen from a distance. Sharpening mip filters (Kaiser) help a little but add their own aliasing.

### Cited Findings
- CoD: WWII auto-generates "material surface occlusion" for every normal-mapped surface:
  1. Integrate the normal map into a height map by relaxation, refined coarse-to-fine through the mip chain.
  2. Compute occlusion from the height map with GTAO.
  3. Store it in the composite texture.

  They note that cavities and bumps defined by the normal map should occlude light but were not doing so with SSAO, MDAO or vertex bent normals alone. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- With material occlusion auto-generated, WWII asks that diffuse/albedo textures be strictly albedo, with no occlusion baked in. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- Marmoset's bake guidance:
  - "Details smaller than 1 pixel will not be recorded properly."
  - Keep "a consistent minimum size for bevels and other fine structures".
  - If the model is seen from a distance, "it can be a good idea to exaggerate bevels to ensure readability".
  - Consider "the size of your object, viewing distance, and resolution of your texture".

  — [Marmoset Toolbag baking docs](https://docs.marmoset.co/?p=1383)
- Polycount practitioners say chunkier bevels read better at distance and hold up better at lower texture resolutions. A 0.1 cm bevel was judged invisible in game, with the advice to model it if it really matters, or drop it. — [Polycount discussion](https://polycount.com/discussion/comment/2789350) (forum anecdote)
- Trim-sheet practice: a good trim sheet is designed for the project's texel density. A very low density (2.56 px/cm, isometric camera) produced odd shading on fake bevels. — [Trim-sheet write-up (Patreon)](https://www.patreon.com/posts/lets-talk-about-94999921); [Polycount](https://polycount.com/discussion/234963/src) (anecdotal)
- Unity's texture importer has two relevant mip options:
  - Mipmap Filtering "Kaiser" runs a sharpening algorithm on mip levels as they shrink, for textures that are too blurry far away. The default is Box.
  - "Preserve Coverage" keeps alpha-test coverage stable across mips, using a reference threshold.

  — [Unity 6000.6 manual, Default texture import settings](https://docs.unity.com/en-us/engine/6000.6/manual/materials-and-shaders/textures/textures-reference/texture-type-default)
- Self Shadow recommends Gaussian prefiltering of each mip before computing Toksvig factors, so the baked result also behaves under magnification. — [Self Shadow 2011](https://blog.selfshadow.com/2011/07/22/specular-showdown/)

### Inferences
- **Mip generation for the mask array.** Box-averaging a 1–2 texel dark cavity line gives a grey line at mip 1–2 that fades into the base value by mip 4–5. That is acceptable, and much better than the normal map, which goes flat. A custom offline mip chain for the mask maps can keep lines readable further out:
  - Option 1: per mip, take a min-biased or contrast-preserving downsample of the cavity/edge channels, for example a lerp between average and min.
  - Option 2: renormalize contrast per mip, rescaling each mip's histogram toward the mip-0 range.

  Both are inferences, with no shipped source found. The risk is that over-darkened distant lines can shimmer under TAA jitter. Moderate sharpening (Kaiser-like) is a safer default.
- **Island margins.** With texture arrays at 2048 px and a 16 px island margin, padding survives about 4 mip levels (16 → 8 → 4 → 2 → 1). Beyond mip 4, neighbouring islands bleed into each other. Cavity lines along UV seams can pick up a wrong value at far distance. Edge padding by dilation, not background colour, limits the damage.
- **Size rule of thumb.** Combine Marmoset's under-1-pixel rule with Nyquist: a groove needs at least about 2 texels at mip 0 to bake, and at least about 1–2 *screen* pixels at the far viewing distance to be stable under TAA jitter. Below 1 pixel, TAA averages it into a tint. So for a typical room-scale camera, compute pixels per cm at the far distance (screen height px ÷ (2·d·tan(fov/2))) and size door gaps and panel grooves against it. Widening grooves in geometry or in the bake beyond real-world size is the shipped-art norm ("exaggerate bevels").
- **Geometry vs map.** Silhouette-defining bevels on large furniture edges are better as real geometry with a smoothed normal. Geometry bevels feed geometric specular AA and SSAO and survive any mip. Seams, gaps and panel lines narrower than about 2 screen px at mid distance belong in the cavity/AO channels.
- **Edge (G) channel.** Brightening edges is the opposite of a cavity and also survives averaging as a tint. It works well for wear and highlights at mid distance. Like any thin bright line it is shimmer-prone if it drives specular directly, so it should drive albedo/roughness modestly rather than add raw specular.

### Gaps
- I found no published guideline giving a numeric minimum feature width in screen pixels for TAA stability. The 1–2 px figure above is an inference from sampling theory and the Marmoset sub-pixel note.
- I found no shipped-title source describing contrast-preserving or min-biased mip chains for AO/cavity maps specifically.
- I found no source quantifying how much Kaiser mip filtering helps or hurts under TAA.

## Lighting side: flat light erases form; cavity on direct and indirect light; micro-shadowing; SSAO with TAA

### Takeaway
Baked AO/cavity applied only to ambient light does nothing in strongly directly-lit areas, and nothing at all under flat lighting. Shipped games apply the baked occlusion to *direct* light as well through "micro-shadowing", and use it for specular occlusion. That keeps grooves dark regardless of the lighting and of AA. For a dark stealth game lit by lamps and fill light, applying the cavity channel to direct, indirect and specular terms is probably the biggest single lever for groove readability.

### Cited Findings
- Naughty Dog (Uncharted 4) wanted baked AO to affect all lights. They made this "physically plausible" as **Micro Shadowing**: a soft gradient rather than a hard shadow, since AO represents the fraction of a pixel in shadow. It does not apply to probe-lit characters. — [Brinck & Maximov, "The Technical Art of Uncharted 4", SIGGRAPH 2016](https://www.advances.realtimerendering.com/other/2016/naughty_dog/index.html); slide summary via [SlideShare translation](https://www2.slideshare.net/DaeHyekKIM/4-3-microshadowbrdf-term)
- Unity's implementation, referenced to Brinck & Maximov 2016: `aperture = 2·AO²; microshadow = saturate(NdotL + aperture − 1); return lerp(1, microshadow, opacity)`. — [Unity Graphics, CommonLighting.hlsl](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonLighting.hlsl). HDRP's Micro Shadows override is "inspired by" that talk and works only with directional lights. — [HDRP Micro Shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@7.7/manual/Override-Micro-Shadows.html)
- CoD: WWII converts its material-occlusion visibility V into an equivalent cone: `cos θ = √(1 − V)`. It shadows direct light with an ad-hoc falloff, `clamp(n·l / cos θ, 0, 1)²`, because a hard cone test made dark splotches. The same cone drives indirect *specular* occlusion through a 3D environment-BRDF LUT whose third axis is cone angle. They bias the cone toward unoccluded as gloss rises and at grazing view, because glossy surfaces got over-occluded. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- WWII applies an albedo-aware AO adjustment, `A′ = A / (1 − ρ(1 − A))` (Eq. 49 as extracted; the exact form should be checked against the PDF). Bright surfaces get less pronounced AO because of interreflection, while black albedo leaves AO unchanged. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- For SSAO plus material occlusion, WWII takes `min(GTAO, material occlusion)` and admits this is not ideal because the two represent different scales. — [Chan 2018](https://realtimerendering.com/advances/s2018/MaterialAdvancesInWWII-course_notes.pdf)
- GTAO (Jimenez et al., Activision) adds a multi-bounce fit from albedo, so cavities are not over-darkened, and specular occlusion from bent normal + AO. Unity ships `GTAOMultiBounce` and `GetSpecularOcclusionFromAmbientOcclusion`, the latter from Lagarde's "Moving Frostbite to PBR". — [Jimenez et al., Practical Realtime Strategies for Accurate Indirect Occlusion](https://www.activision.com/cdn/research/Practical_Real_Time_Strategies_for_Accurate_Indirect_Occlusion_NEW%20VERSION_COLOR.pdf); [XeGTAO](https://github.com/GameTechDev/XeGTAO); [CommonLighting.hlsl](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.core/ShaderLibrary/CommonLighting.hlsl)

### Inferences
- **Feasible here, cheap.**
  - In the surface shader, multiply each punctual/lamp light's diffuse and specular by `ComputeMicroShadowing(min(R_occlusion, B_cavity), NdotL, k)`, with k tuned around 0.7–1. Unity's HDRP version is only used for the sun; applying it to point and spot lights is an extension, which UE-style "AO on direct light" options also do.
  - Use the cavity channel for specular occlusion of the reflection/fill terms, via Frostbite's `GetSpecularOcclusionFromAmbientOcclusion` or the WWII cone.

  This makes grooves read even where a lamp hits head-on, which is where plain AO fails.
- The project's per-room fill light is the flattest term. Flat ambient-like fill × cavity is what makes seams visible in shadowed areas. If the cavity multiplier is applied only to SSAO/ambient, or only to indirect light, door gaps vanish under lamps.
- SSAO and TAA: noisy SSAO relies on TAA to denoise it, and thin seams in SSAO flicker. Baked cavity in the texture is temporally stable and does not need TAA accumulation, which reduces the dependence on TAA.
- Avoid double-darkening when combining baked AO with SSAO: use min() as WWII did, or apply SSAO only at larger scales.

### Gaps
- I could not open the original Naughty Dog PDF (over 10 MB). The micro-shadow formula is verified only through Unity's code, which cites that talk.
- I found no source evaluating micro-shadowing on point and spot lights specifically.
- I found no source on "rim/edge darkening" as a deliberate readability device in PBR games, beyond toon and NPR shading. Not researched further.

## Minimum feature widths and TAA: what survives, and what shipped games do

### Takeaway
TAA reconstructs at most what its jittered samples hit over time. Features thinner than a pixel can slip between samples, and they are either averaged into a faint tint or flicker when history clamping rejects them. Vendors add special cases (thin-geometry detection, subpixel thresholds), but each trades flicker against ghosting and blur. The content-side answer is to make important lines at least about 1–2 px wide at their usual viewing distance, which shipped art does by exaggerating bevels and seams, and to remove high-frequency specular in the shader.

### Cited Findings
- Sub-pixel features such as wires and fine material details "can slip between consecutive offset samples". When a high-contrast thin edge is sampled on in one frame and off in the next, history clamping can make it flicker. — [US patent 11113790 (TAA)](https://image-ppubs.uspto.gov/dirsearch-public/print/downloadPdf/11113790)
- Epic's TSR rejection is "overly aggressive on sub-pixel geometry, such as foliage, hair, and fine mesh edges". Thin Geometry Detection estimates a per-pixel coverage map, relaxes rejection there and decays more slowly. It costs performance and can smear translucency over thin geometry. — [UE docs: Thin Geometry Detection with TSR](https://dev.epicgames.com/documentation/unreal-engine/thin-geometry-detection-with-temporal-super-resolution)
- CRYENGINE's TSAA exposes a subpixel detection threshold, where higher means "less flickering, but more ghosting". — [CRYENGINE docs](https://www.cryengine.com/docs/static/engines/cryengine-5/categories/23756816/pages/26872518)
- Developer reports say a low blend factor stops the flicker but makes the whole image too blurry, and that combining MSAA with TAA keeps small features present in the frame buffer. — [gamedev.net TAA flickering thread](https://gamedev.net/forums/topic/683064-temporal-aa-flickering/5315102/) (forum)
- Bake-side: details under 1 px are not recorded, and bevels should be exaggerated for distance. — [Marmoset docs](https://docs.marmoset.co/?p=1383)
- MSAA, post-AA and TAA do not solve specular aliasing. It has to be fixed in shading. — [Self Shadow 2011](https://blog.selfshadow.com/2011/07/22/specular-showdown/); [Kaplanyan et al. 2016](https://research.nvidia.com/sites/default/files/pubs/2016-06_Filtering-Distributions-of/NDFFiltering.pdf)

### Inferences
- **Practical rule:**
  - Lines that should read (door gaps, drawer seams, panel grooves) should be at least about 2 screen px wide, as dark cavity, at the typical play distance.
  - They should be at least about 1 px at the far distance where they still matter.
  - Below that, accept that they become a tint, which a cavity map does gracefully, and make sure they never drive specular at full strength, which shimmers.
- Converting to world size: at 1080p and 60° vertical FOV, one pixel at distance d covers about 2·d·tan(30°)/1080 ≈ d·0.00107. That is about 3 mm at 3 m and about 5 mm at 5 m, so a 2 px seam needs about 6–10 mm of visual width. Real furniture gaps (2–4 mm) are below this, so exaggerate to about 6–10 mm in the cavity bake, or widen the geometric gap. This is arithmetic, not a sourced figure.
- In texture terms: with 2048 px arrays, a model of about 2 m largest dimension unwrapped near 1:1 gives about 10 px/cm, so a 6 mm seam is about 6 texels at mip 0. It is still a visible grey at mip 2 (1.5 texels) and gone by mip 3–4. That matches the screen-space limit at mid distances, so texture resolution is not the bottleneck: groove width is.
- What less dependence on AA buys: with specular variance filtering, geometric spec AA and stable baked cavity, TAA can use stronger history (less clamping) without visible shimmer, or lighter TAA/sharpening with less ghosting.

### Gaps
- I found no authoritative, sourced number from a shipped game for minimum seam width in pixels or millimetres "for readability". Shipped guidance found is qualitative: exaggerate, keep a consistent minimum.
- I found no benchmark comparing how TAA treats a 1 px vs 2 px dark line. This could be tested in the project's look-dev stand.
