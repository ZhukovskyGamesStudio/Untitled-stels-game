# User links 3: five shadow papers/articles plus the transcribed r/GraphicsProgramming thread, read against a Unity 6.6 URP Forward+ indoor stealth game

Project context assumed in the inferences: about 5 shadowed room lamps. Each is a 9.5 m point light (6 cube faces) with a cookie that blocks all upward light. Buildings are generated at run time, so nothing is baked. Walls and furniture are static, and only players, robots and doors move. Each frame draws about 7000 shadow casters and 11–13M shadow triangles. The frame is CPU-bound in render preparation.

Fetch status:
- Sources 1, 3 and 5 were read in full.
- Source 2 (gamedev.net) returned a Cloudflare challenge or 403 to every fetch, and the mirror host does not resolve. It is covered only from search snippets.
- Source 4 (ResearchGate) was not fetched, and its official mirror (dspace5old.zcu.cz) no longer resolves. Its content was read instead from co-author Jozef Kobrtek's PhD thesis (Brno 2021), Chapter 4. The thesis says that chapter is the WSCG survey, and that his contribution was the test framework and evaluation.

---

## Q1. Which techniques cut the number of shadow views or caster draws for point lights, and by how much?

### Takeaway
The only measured gains come from culling, not from fewer projections.
- **Culling cube faces against the camera frustum, plus culling casters per face**, made cube maps the fastest omni method in the survey. Optimized cube maps took about 20% of the naive frame time, and in the heavy scene ran 127 fps against 19 fps naive.
- **Dual-paraboloid** has only 2 views, but it was slower than optimized cube maps and looked worse.
- **Tetrahedron mapping** has 4 views, but no source found gives a measured benchmark for it.
- **Receiver-aware caster culling** (Bittner, Mattausch, Silvennoinen, Wimmer) measured 3x–10x on city scenes and 1.5x–2x on a Left 4 Dead 2 scene. With a static shadow map plus incremental updates of only the movers, it came close to the cost of rendering with no shadows.

### Cited Findings

**Source 4: "A Survey on Methods for Omnidirectional Shadow Rendering"**

Who and where
- Authors are Jan Navrátil, Jozef Kobrtek and Pavel Zemčík (Brno University of Technology), in Journal of WSCG vol. 20 no. 2 (2012), pp. 89–96. It compares cube shadow maps with dual-paraboloid shadow maps (DPSM) and times each pass. — [search result / ZCU record](https://dspace.zcu.cz/items/841ce61c-2a7f-44f5-af5e-37c7e8f838eb/full); [Kobrtek PhD thesis, Ch. 4](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Cube face culling ("EFC", efficient frustum culling)
- The idea comes from King and Newhall. If the light is outside the camera frustum, at least one cube face can be skipped.
- The survey tests the camera frustum against each face frustum, in both directions. Each frustum is 8 corner points and 12 edges. The test is (a) is any corner of one frustum inside the other, then (b) does any edge of one cross the other's clip planes. A face that fails both directions is not rendered.
- The test runs on the CPU. — [Kobrtek thesis Ch. 4.1, 4.3.1](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Caster culling
- The survey points out a trap in both naive options.
  - Culling casters against the camera frustum loses shadows cast into view from outside it.
  - Culling against the face frustum alone draws shadows nobody can see.
- King's fix, as described there: wrap each caster in a bounding volume and build the frustum of its projected shadow from the point light. Then run the same frustum-frustum test against the camera frustum.
- In the actual implementation they culled objects per face with bounding spheres ("Optim"). — [Kobrtek thesis Ch. 4.1, 4.3.1](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Implementation details
- DirectX 11. All 6 faces were drawn in one pass by a geometry shader, with a bitmask of the active faces.
- For DPSM, both paraboloids were drawn by a geometry shader. A paraboloid was culled when the camera frustum did not cross the plane separating the two halves. — [Kobrtek thesis Ch. 4.3](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Test setup
- Hardware was a Core i5 661 and a GeForce GTX 560 Ti, at 1024×768.
- The flythrough scene was about 3M vertices with a 1024² shadow map. — [Kobrtek thesis Ch. 4.4](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Measured results
- Fully optimized cube mapping took about 20% of the naive frame time.
- Cube EFC sometimes needed only 1 face and rarely all 6, saving up to 83%. DPSM could cull at most one paraboloid, so it saved at most 50%. — [Kobrtek thesis Ch. 4.4.1, Fig. 4.7](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)
- Shadow-map creation time for the optimized variants was about 0.2–2.2 ms per frame on that GPU (read from a figure). — [Kobrtek thesis Fig. 4.6](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Average fps by shadow-map resolution — [Kobrtek thesis Tables 4.1–4.2](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

| Scene | Method | 1024² | 2048² | 4096² |
| --- | --- | --- | --- | --- |
| about 600k vertices | Cube6 | 75.7 | 70.0 | 47.9 |
| | Cube6 + object culling | 150.4 | 116.8 | 64.0 |
| | Cube6 + object culling + EFC | 188.7 | 151.7 | 89.7 |
| | DP | 168.0 | 146.6 | 97.5 |
| | DP + object culling | 207.2 | 178.7 | 109.4 |
| | DP + object culling + PC | 208.2 | 180.2 | 111.0 |
| about 3M vertices | Cube6 | 19.1 | 18.4 | 16.2 |
| | Cube6 + object culling | 57.2 | 51.2 | 36.5 |
| | Cube6 + object culling + EFC | **127.5** | 114.2 | 83.4 |
| | DP | 41.5 | 39.7 | 33.2 |
| | DP + object culling | 57.5 | 54.3 | 42.9 |
| | DP + object culling + PC | 90.6 | 86.1 | 69.6 |

The two scenes disagree. DPSM wins in the light scene and loses clearly in the heavy one, where culling matters more.

Memory and quality
- With 32-bit float maps, cube maps took 24 MB at 1024² and 384 MB at 4096². DPSM takes one third of that. — [Kobrtek thesis Ch. 4.4.1](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)
- DPSM's projection is non-linear while the rasterizer interpolates linearly. Large triangles therefore produce wrong shadows, so the scene must be finely tessellated, and there is a visible seam between the two halves.
- Cube maps looked better at every resolution. DPSM was still wrong at 4096². — [Kobrtek thesis Ch. 4.3.2, 4.4.2](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)

Conclusion and tetrahedron mapping
- Naive cube maps are the slowest, but cube maps with simple culling are the fastest and best-looking. DPSM is only worth it when memory matters more than quality. — [Kobrtek thesis Ch. 4.5](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)
- Tetrahedron mapping is Liao's method (GPU Pro, 2010). It covers the sphere with 4 tetrahedron faces and was later extended to many lights through a tiled atlas with a quadtree.
- The thesis says it needs less memory than cube maps but has "higher overhead". — [Kobrtek thesis Ch. 2.4.3](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf); [Liao chapter record](https://gameenginegems.com/gemsdb/article.php?id=1085)
- Liao's abstract suggests a stencil mask for quality and frustum culling per tetrahedron face. No measured tetrahedron-vs-cube timings were found. One student blog claims it is faster than cube maps, without numbers. — [Liao chapter](https://www.taylorfrancis.com/chapters/edit/10.1201/9781351208352-3/shadow-mapping-omnidirectional-light-using-tetrahedron-mapping-hung-chien-liao); [student blog](https://a-raven.github.io/PersonalWebpageCN/2019/12/21/10CS562Project5)

**Source 1: Kosmonaut blog, "Shadow filtering for pointlights" (2017)**
- **Dual-paraboloid drawbacks.** Texel density is uneven (dense in the centre, sparse at the edge), seams need covering, about 21.46% of the texture is unused, and filtering is awkward. — [Kosmonaut](https://kosmonautblog.wordpress.com/2017/03/25/shadow-filtering-for-pointlights/)
- **Cube maps.** These render the scene 6 times. — [Kosmonaut](https://kosmonautblog.wordpress.com/2017/03/25/shadow-filtering-for-pointlights/)

**Source 5: Bittner, Mattausch, Silvennoinen, Wimmer, "Shadow Caster Culling for Efficient Shadow Mapping"** (CTU Prague, TU Vienna, Umbra; I3D 2011 per the authors' page)

Pipeline
1. Do camera-view occlusion culling (CHC++) to find the visible receivers.
2. Build a receiver mask in light space, in the shadow map's stencil.
3. Render the shadow map with hierarchical occlusion queries. A caster is drawn only if it is visible from the light and its projected bounds touch the mask.
4. Shade.
- The method needs a camera depth pass before the shadow map. The authors note that deferred or depth-prepass renderers already have one. — [paper](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)

The four mask variants — [paper §4](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)
- **BVOL** rasterizes the bounding boxes of visible receivers into stencil. It is the coarsest.
- **GEOM** rasterizes the receivers' real geometry and writes their depth at the same time. Those objects are then already in the shadow map and are skipped later.
- **GEOM+BVOL** draws a receiver as geometry if it acted as a caster last frame (temporal coherence), and as a box otherwise.
- **FRAG** works per fragment and is a "reverse shadow test". Each receiver fragment rendered in light space is projected back into the camera view and tested against the camera depth buffer. Only fragments the camera can see are marked in the mask. The mask is nearly pixel-exact. Without shader stencil export it is stored as a texture plus a discard, which is slightly slower.

Measured results — [paper §6](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)
- Test setup was a GTX 480 and an i7-920, OpenGL, 800×600.
- Headline gains were 3x–10x on city scenes and 1.5x–2x on Left 4 Dead 2.
- In Figure 1, a Left 4 Dead 2 view drew 3x fewer casters and ran 1.5x faster overall.
- Table 4 frame times in ms, REF (CHC++ occlusion culling only) against FRAG:

| Scene | REF | FRAG |
| --- | --- | --- |
| Vienna, LiSPSM 1K | 21.6 | 2.9 |
| Manhattan, LiSPSM 1K | 36.6 | 4.5 |
| Pompeii, LiSPSM 1K | 34.8 | 9.7 |

- FRAG was consistently fastest at shadow-map sizes of 2K² or below. At 4K² it depends on the scene, and GEOM+BVOL (stencil-only cost) can be the better choice.
- Speedup tracks how many vertices are rendered.
- Left 4 Dead 2 had 4 cascades of 1K². Many objects inside houses were already culled by plain occlusion culling, and FRAG still gave a "significant speedup".

Incremental updates (§5.1, §6.5) — [paper](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)
- This applies when the shadow map is statically focused, meaning the light and its frustum do not move.
- The receiver mask is built only from moving objects, at both their old and new positions. Only that region is cleared and re-rendered. The selective clear uses a reversed depth test that writes depth 1.
- In Pompeii with a static 4K² map, REF was more than 10x slower than FRAG. Incremental updates (INCR) came close to the no-shadow (UNSHAD) frame time on a log-scale plot.
- **This is the paper's own version of "static casters drawn once, movers patched".** It fits fixed room lamps exactly.

Other findings
- **Visibility-aware focusing** fits the light frustum to the visible receivers. It can pop when distant objects appear. — [paper §5.2](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)
- **The CPU-stall lesson.** CHC++'s main cost in complex views was the CPU idling while it waited for occlusion-query results. The authors reordered which queries are issued first to fill that idle time. — [paper §5.3](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)
- **Point lights are not tested.** All experiments use directional lights (uniform, LiSPSM, cascades), and many lights are listed as future work. — [paper §7](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)

**Reddit thread** (r/GraphicsProgramming, "How to optimize shadows in your rendering engine"). The user transcribed it from screenshots, and the content could not be fetched independently.

Tips from the post's author
1. Don't render shadows every frame. Update every 2nd, 5th or 10th frame, accepting that moving shadows lag.
2. Don't re-render static objects' shadows. Draw them once, keep the depth and reuse it; only dynamic objects update. The lights must also be static.
3. Use a smaller depth format, 16-bit if it looks right.
4. Avoid high-resolution shadow maps. Soften low-resolution ones with VSM, EVSM or PCF instead.
5. Make the whole engine more efficient: a lighter G-buffer, and bloom and SSAO at lower resolution.
6. Skip shadow casters beyond a radius from the light.

Commenters
- **u/m_ninepoints:** A fixed radius falloff is most common. Many engines also use proxy geometry to conservatively cull shadows known not to be visible to the camera, and meshlet hierarchies allow tighter culling.
- **u/derMeusch:** Use fewer draw calls through tetrahedron or dual-paraboloid mapping for omni lights. Paraboloid is easier but has artifacts.
- **The survey's frustum idea:** Test whether the camera frustum intersects the light frustum, to skip shadows the camera can never see.
- **Another commenter, on sun cascades:**
  - Maximize early depth rejection by turning off depth clip ("pancaking").
  - Use depth-bounds testing.
  - Use "frustum punch-through": clear the cascade to near depth, then draw the frustum-section mesh at far depth, so only pixels inside the projected view frustum get rasterized.
  - With pancaking, 16-bit depth is usually enough.
  - Caveat: hierarchical-Z needs a depth bounds test.

Source for all of the above: user transcription, r/GraphicsProgramming, unverified.

### Inferences

**1. Fewer projections is the wrong lever here.**
- Tetrahedron (4 views) and dual-paraboloid (2 views) mainly save views and memory.
- In a CPU-bound URP frame, the cost is per caster per view (culling plus draw submission). Tetrahedron would cut that by at most about a third.
- Paraboloid adds tessellation artifacts. The game's walls and floors are large low-poly quads, which is exactly the failure case.
- Neither projection exists in URP. Both would need a custom atlas, custom shader projection and a custom sampling path in every lit shader, which effectively means forking how URP samples additional-light shadows.

**2. The cookie already makes one face (+Y) useless.**
- Every lamp's +Y face can be skipped outright, cutting 6 views to 5 with no quality loss.
- Whether URP lets the game drop one slice of a point light without a fork is unverified. URP builds the 6 slices internally in `AdditionalLightsShadowCasterPass`.

**3. Per-face camera-frustum culling (the survey's EFC) is the highest-value idea from source 4.**
- Indoors, a lamp in the player's room probably needs most faces. A lamp in another room, seen through a door, may need only 1–2.
- Unity's C++ shadow culling already culls casters per split against the split frustum, and (as long understood) against receivers in the camera view. Whether it skips whole point-light faces that miss the camera frustum is unverified; it needs a Frame Debugger check.

**4. Bittner's receiver mask is GPU-side culling with occlusion queries.**
- In Unity, the practical equivalent is the GPU Resident Drawer and GPU occlusion culling, or a CPU-side "room portal" visibility test. The latter suits generated buildings where rooms and doors are known: cull casters whose room cannot receive light that reaches a camera-visible room.
- The FRAG mask itself requires custom occlusion-query plumbing that URP does not expose.

**5. The incremental static-plus-movers update is the best match for fixed lamps and static furniture.**
- It maps onto the Reddit tip 2. In URP it needs a cached per-light depth texture: static casters drawn once (or when a door opens), then movers composited in each frame.
- That means a custom shadow pass writing into its own atlas, plus a way to make lit shaders read it.

### Gaps
- No measured tetrahedron-vs-cube timings, since the GPU Pro chapter is not freely available.
- The original WSCG PDF was not readable. Its numbers come from the co-author's thesis chapter, which states it is the same work.
- The receiver-mask paper has no point-light or multi-light measurements.

---

## Q2. Which techniques are GPU-only quality or filtering methods that will not help a CPU-bound frame?

### Takeaway
Three of the five sources (1, 2 and 3) are pure GPU filtering methods. They change how the shadow map is sampled or prefiltered, not how many casters are drawn or how many views are culled. They will not reduce CPU render-prep time.

Their only indirect value is the Reddit tip 4: a smaller map softened by filtering. That lowers GPU fill and memory, not CPU draw count. VSM-family methods even add GPU passes (blur, mips, SAT) and memory, because they need 2 or more float channels.

### Cited Findings

**Source 1: Kosmonaut, point-light filtering** — [Kosmonaut](https://kosmonautblog.wordpress.com/2017/03/25/shadow-filtering-for-pointlights/)
- **The problem.** Cube textures can only be addressed by a 3D direction, so PCF cannot reach a texel's neighbours directly.
- **Why the learnopengl approach fails.** It uses 20 direction offsets, `diskRadius` 0.05 and bias 0.15. Several taps land on the same texel, so the result is uneven and blocky.
- **The fix: a 2D strip atlas.** The 6 faces are stored in one 2D strip, each 1/6 of the height. A direction-to-UV function picks the dominant axis, projects onto that face, remaps to [0,1] and offsets by the face's slice. Normal 2D PCF with `Load`/offsets then works.
- **The remaining issue is at face edges.** Neighbour taps there cross into a face with a different orientation, which needs separate handling.
- **Edge-tap weighting.** Each 3×3 PCF border tap is weighted by how much of its texel the sample footprint covers, then the result is normalized.
- **No timings are given.** The author says cost rises sharply past a modest sample count, recommends VSM/ESM for softness, and calls PCSS "pretty expensive by default".
- **URP relevance.** URP already stores point-light faces as 6 tiles in its 2D additional-light shadow atlas, rather than a TextureCube, so this layout matches URP's native one.

**Source 2: "Contact-hardening Soft Shadows Made Fast", gamedev.net**
- Not read directly because of the Cloudflare block. From search snippets: it builds on PCSS and aims to improve on it.
- **Few samples.** Vogel-disk sample patterns are cheap to generate at run time. They are rotated per pixel by interleaved gradient noise, which gives decent large penumbrae with about 16 shadow-map samples. — [gamedev.net via search](https://gamedev.net/tutorials/programming/graphics/contact-hardening-soft-shadows-made-fast-r4906)
- **Contact hardening is then added "at a fraction" of extra GPU time.** It uses PCSS-style blocker search and a penumbra estimate. — [search snippet](https://ehe.gamedev.net/articles/programming/graphics/contact-hardening-soft-shadows-made-fast-r4906)
- **Vogel vs blue noise.** The article reports Vogel gave more accurate results than blue noise with less undersampling. — [search snippet](https://gamedev.net/tutorials/programming/graphics/contact-hardening-soft-shadows-made-fast-r4906)
- **Checkerboarding** is examined as an optimization (search summary only).
- **Unconfirmed details.** The author name, timings and point-light handling could not be confirmed.
- **Background (NVIDIA GDC08).** The PCSS blocker search typically needs 4×4 or 5×5 samples. — [NVIDIA GDC08 slides](https://developer.download.nvidia.com/presentations/2008/GDC/GDC08_SoftShadowMapping.pdf)

**Source 3: GPU Gems 3 Ch. 8, Summed-Area Variance Shadow Maps** — [GPU Gems 3 ch. 8](https://developer.nvidia.com/gpugems/gpugems3/part-ii-light-and-shadows/chapter-8-summed-area-variance-shadow-maps)

How VSM works
- VSM stores depth and depth². Because these values are linear, the map can be mipmapped, aniso-filtered, blurred or MSAA'd.
- At lookup, mean and variance give an upper bound on the lit fraction (Chebyshev's inequality). The bound is exact for one planar occluder over one planar receiver.
- A minimum-variance clamp removes most acne without per-scene bias tuning.

Light bleeding
- Where two occluders overlap, the penumbra of one shows through the other. This cannot be fully removed.
- The usual fix remaps the result with `linstep(amount, 1, p)`. It is cheap but darkens penumbrae and needs artist tuning.

Precision
- Needs fp32 and a linear depth metric. For point lights that is distance to the light, which the chapter says suits spot and point lights.
- **SAVSM (the summed-area-table version)** loses about log2(w·h) bits; a 512² SAT leaves about 5 of 23 mantissa bits. The remedies all cost something:
  - Offset the values by −0.5 or the mean.
  - Centre the table on the origin.
  - Split each value across two channels, which doubles memory and bandwidth.
  - Use 32-bit integer tables.
- Building a SAT takes width+height passes, or recursive doubling.

Measured performance
- **Only relative numbers.** With a fixed filter size, blurred VSM was fastest.
- **SAVSM.** It gives a per-pixel filter width at constant cost, while PCF cost grows with filter size.
- **PCSS test.** At 1600×1200 with 64 blocker samples, SAVSM-based PCSS ran 40 fps and PCF-based ran 25 fps, which the chapter calls preliminary. The hardware was GeForce 8 era.

Recommendation and point lights
- **The chapter's own advice.** For most uses, plain blurred VSM with light-bleeding reduction. SAVSM only when per-pixel filter width is needed.
- **No cube or point-light specific method.**

### Inferences

**1. None of sources 1–3 change caster count or view count, so none help CPU render prep.**
- For a 2D atlas tile per face (URP's layout), Kosmonaut's atlas-PCF idea is close to what URP's soft-shadow filtering already does. URP clamps to the tile, which causes the face-edge issue the post describes.
- VSM or EVSM in URP would mean replacing the shadow-map format (URP uses a depth texture) and the sampling code. That is a custom atlas plus shader changes, which is effectively a fork or a full custom shadow system. It also brings light bleeding, which is bad in rooms where furniture shadows overlap.

**2. CHSS/PCSS are pure fragment-shader cost and could be done in a custom shader library on top of URP's atlas.**
- They add GPU time per lit pixel per shadowed light. With 5 point lights in Forward+ that multiplies quickly, and it is irrelevant to the CPU bottleneck.

### Gaps
- No absolute ms costs for any filter in these sources.
- The CHSS article text was unreadable, so its exact sample counts, timings and author are unconfirmed.

---

## Q3. Can time-sliced shadow updates (every Nth frame, or round-robin per lamp or face) be done in URP?

### Takeaway
Not with a stock URP setting. URP renders every visible shadowed additional light's slices every frame in `AdditionalLightsShadowCasterPass`.

HDRP has per-light Update Mode (Every Frame, On Enable, On Demand with `RequestShadowMapRendering()`) and mixed cached shadows. URP has only a roadmap item for "shadow maps caching" with no confirmed ship date. A third-party URP asset (Corgi Cached Shadows) does time-sliced additional-light shadows inside the shared atlas, which proves it can be done, but via its own pass.

So in URP 17 / Unity 6.6, time-slicing or caching means one of:
- (a) a ScriptableRendererFeature that renders its own per-light cached shadow textures with RenderGraph, and custom lit shaders (or a patched shader include) that sample them; or
- (b) forking or embedding the URP package to change `AdditionalLightsShadowCasterPass` and its atlas allocation.

### Cited Findings
- **URP has no update-mode setting.** The URP roadmap lists "shadow maps caching" as a proposal "similar to HDRP's Shadow Update Mode and Mixed Cached Shadow Maps". The search found no confirmation that it has shipped. — [Unity roadmap](https://activation.unity3d.com/roadmap/2152-shadow-maps-caching)
- **HDRP's model.** A per-light Update Mode of Every Frame, On Enable or On Demand. On Demand is triggered by `HDAdditionalLightData.RequestShadowMapRendering()`. — [HDRP shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)
- **The Corgi Cached Shadows asset.** It states that URP additional-light shadows can be rendered over multiple frames within the same shadow map. A forum post says frames without shadow updates cost nearly nothing for shadows. It was verified only on Unity 2021.3 and 2022.3. — [Asset Store](https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936); [Unity discussions](https://discussions.unity.com/t/released-corgi-cached-shadows-for-urp-bake-your-real-time-shadows-for-mobile-games/914013)
- **What URP's pass does.** `AdditionalLightsShadowCasterPass` renders the additional-light shadow atlas. — [URP 17.5 API](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.5/api/UnityEngine.Rendering.Universal.Internal.AdditionalLightsShadowCasterPass.html)
- **Unity's own shadow optimization page (6000.4).** Its levers:
  - A point light costs about as much as six spot lights.
  - Turn shadowed lights off by distance through `Light.enabled`, and fade intensity to avoid popping.
  - Use cookies instead of real-time shadows in static areas.
  - Use Max Distance.
  - Use Cast Shadows Off, or a simplified proxy mesh set to "Shadows Only".
  - Shadowmask or baking, which needs offline baking and does not apply here.
  - The page mentions no caching or update-rate option. — [Unity 6000.4 manual](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)
- **Pitfalls others reported.** In HDRP, cached shadow and reflection-probe updates in the same frame misbehaved. In an Unreal thread, time-slicing cached shadow updates gave unsatisfactory visual results. Both were summarized by search and not read in full. — [search results](https://discussions.unity.com/t/light-textures-caching-unity-2d-renderer-optimization/927398)
- **Two papers support "static once, movers patched".** Bittner et al. show it approaches no-shadow cost for statically focused maps; Reddit tip 2 says the same. The Reddit tip 1 (every Nth frame) trades this for lagging moving shadows. — [Bittner et al. §6.5](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf); Reddit transcription

### Inferences

**1. The most practical design inside URP without a fork.** A ScriptableRendererFeature does the following:
- It owns a static shadow cube per lamp: 5 faces (the cookie removes +Y), in a custom 2D atlas.
- It renders static walls and furniture into it once at level load, and again when a door changes state.
- Each frame it copies the static depth into a dynamic atlas, then draws only movers (players, robots, door leaves) per face.
- It skips faces whose frustum misses the camera frustum (the survey's EFC) or whose lamp room is not portal-visible.
- Round-robin is possible on top of that: refresh a far lamp's dynamic layer every 2nd–4th frame, but always the near or visible lamps.
- The cost moves from about 7000 caster draws per frame to "movers × active faces". That attacks the CPU bottleneck directly.

**2. What the design costs.**
- The lamps must stop being URP shadow-casting lights, so their Shadow Type is None. Lit shaders (Stealth/Surface and others) then sample the custom atlas themselves.
- Forward+ per-light data would have to carry a custom shadow index.
- This is a project shader change, not a URP fork, but every lit shader variant must use it.

**3. The alternative is a URP fork.**
- Embed `com.unity.render-pipelines.universal` in Packages and modify `AdditionalLightsShadowCasterPass` so it skips re-rendering selected slices and keeps the atlas contents across frames.
- This keeps URP's sampling, but it couples the project to a patched package across Unity upgrades.

**4. Lowest-effort CPU wins inside stock URP, before either of the above.**
- Mark non-receiving or hidden static detail as Cast Shadows Off.
- Use merged proxy caster meshes per room with "Shadows Only". The project already batches props with MeshBatcher/PropBatches; merging per room per lamp cuts draw count.
- Toggle a lamp's shadows off (`light.shadows = None`) when its room is not portal-visible, which is the survey's frustum test done at room granularity.
- These match Unity's own guidance and the Reddit tips 6 and 7 on culling and proxies.

### Gaps
- It was not verified whether URP 17 / Unity 6.6 already skips point-light faces that miss the camera frustum, or culls casters by camera-visible receivers. This needs a Frame Debugger or profiler check in the project.
- It was not verified whether Corgi Cached Shadows works on Unity 6 / RenderGraph.
- No URP-side API was found for persisting atlas contents across frames.
- The URP shadow-caching roadmap status as of Unity 6.6 is unknown.
