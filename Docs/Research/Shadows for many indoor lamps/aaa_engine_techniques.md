# How AAA and custom engines make many shadowed local lights cheap

Scope: rasterized shadow maps for spot and point lights indoors, mostly static scenes. Target context: Unity 6.6 URP Forward+, procedurally built buildings, 10–30 shadowed lamps visible, about 7000 shadow-caster draws per frame, CPU-bound (about 10 ms preparing rendering).

Research budget note: about 16 tool calls. Primary sources reached: Epic VSM docs (UE5, current), Epic UE4 Movable-light cached shadow docs (4.26), Unity HDRP docs (12–17), Adrian Courrèges' DOOM 2016 study (2016), Aaltonen/Haar SIGGRAPH 2015 slides (full text extracted), Unity URP/GPU Resident Drawer docs (6.x). **Not reached:** id's own SIGGRAPH 2016/2020 slides, any Call of Duty/IW, Frostbite, Decima, Northlight, Naughty Dog, Snowdrop/Anvil shadow-caching talk, the Fortnite VSM blog (403), the MegaLights 2025 slides (too big to fetch). Those are listed under Gaps rather than filled in from memory.

## 1. Cached static shadow maps with a dynamic-only overlay

### Takeaway
Every shipped approach found works the same way: render static casters once into a cache, then each frame either reuse the cache as-is (nothing dynamic in range) or copy/merge it into the working map and draw only the dynamic casters on top. Invalidation is by light movement or by a static caster moving, being added or removed (redraw the whole map, or in UE5 VSM only the pages overlapping its bounds). The memory cost is roughly 2x the shadow storage (one cached copy plus one working copy). Epic's UE4 numbers show the scale of the win: shadow-depth time for 3 point lights fell from 14.89 ms to 0.9 ms.

### Cited Findings
**Unreal Engine 4: cached shadow maps for Movable point/spot lights (docs 4.26, feature since about 2015)**
- Conditions: the light must be a Point or Spot light, Mobility Movable, shadow casting on, and it must stay in one place. By default only primitives with Static or Stationary mobility are cached. Materials with World Position Offset are not cached, and animated tessellation or pixel depth offset can cause artifacts. — [UE4 Movable lights docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)
- Epic's example: 3 shadow-casting point lights took **14.89 ms** of Shadow Depths uncached and **0.9 ms** with cached shadow maps. The toggle is `r.Shadow.WholeSceneShadows`, the memory budget `r.Shadow.WholeSceneShadowCacheMb`. — [UE4 Movable lights docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)

**Unreal Engine 5: Virtual Shadow Maps (VSM; UE 5.0, 2022, still the default)**
- Virtual resolution is 16k x 16k, split into 128x128 pages that are rendered only when on-screen pixels need them and are cached between frames. A spot light uses one 16k VSM with mips. A point light uses a cube of six 16k VSMs. — [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- VSMs store **two copies of depth, one for static geometry and one for dynamic**, so moving dynamic objects do not force static geometry to re-render. Static-ness is decided at runtime: Static-mobility meshes go to the static cache, and Movable meshes that have not been updated can migrate into it. The goal is "invalidated static pages near 0". — [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- The CVar `r.Shadow.Virtual.Cache.StaticSeparate` keeps static objects on separate pages from dynamic ones. This helps largely static scenes but **doubles the memory of the physical page pool**. — [UE CVar wiki (third-party)](https://indxzero.github.io/ue544cvarwiki/articles/r.shadow.virtual.cache.staticseparate)
- Invalidation rules:
  - Moving or rotating a light invalidates all of that light's cached pages.
  - A caster that moves, or is added or removed, invalidates only the pages overlapping its bounds as seen from the light. Inflated bounds plus low light angles cause many unnecessary invalidations.
  - Skeletal animation, WPO and PDO invalidate every frame.
  - Per-primitive "Shadow Cache Invalidation Behavior" can be Auto, Always, Rigid or Static.
  - Stats report Cached, Invalidated and Merged pages ("Merged" means static and dynamic pages were merged because one wasn't cached).
  - Source: [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- Per-light update budgets and throttling did not exist when the docs were written; "better controls for throttling updates may come in the future". Moving lights get a separate, coarser resolution bias (`r.Shadow.Virtual.ResolutionLodBiasLocalMoving`), which relaxes back once the light stops. — [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- "Non-Nanite geometry is much more expensive to render into VSMs than Nanite geometry." — [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)

**Unity HDRP: shadow Update Mode and mixed cached shadows (HDRP 10+, 2020 onward)**
- Update Mode is Every Frame, On Enable or On Demand. On Enable and On Demand lights have their shadow maps cached. On Demand redraws only when `HDAdditionalLightData.RequestShadowMapRendering()` is called. `RequestSubShadowMapRendering(index)` redraws one sub-map, such as one cascade or presumably one cube face. — [HDRP 16 shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)
- Cached punctual and cached area lights have **separate cached atlases**. If the cached atlas is full, the light does not cast shadows. Cached maps cannot be rescaled dynamically, so the atlas has to be planned. — [HDRP shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)
- "Update on light movement" re-renders the cache when the light moves past `cachedShadowTranslationUpdateThreshold` or `cachedShadowAngleUpdateThreshold`. Point lights ignore the angle threshold. — [HDRP 16 shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)
- **Mixed cached shadow maps:** Renderers flagged "Static Shadow Caster" are cached, and with "Always draw dynamic" on the light the dynamic casters are drawn every frame. HDRP **blits the cached map into the dynamic atlas** and draws the dynamic casters on top, so the map takes space in both atlases. The default atlas is 4096x4096, which fits sixteen 1024 maps. Map sizes should be multiples of 64. — [HDRP shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)
- Unity's docs say mixed cached shadows "greatly improve performance both on the CPU and GPU". This is quoted via a search summary of the HDRP docs; no numbers are given. — [HDRP shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/Shadows-in-HDRP)
- Known pitfall: calling `RequestShadowMapRendering` on 8 spot lights in the same frame produced wrong shadows in a user report. An On Demand plus GPU Resident Drawer issue is also logged. — [Unity discussions](https://discussions.unity.com/t/shadows-acting-weird/837016); [Unity issue tracker](https://issuetracker.unity3d.com/issues/shadows-are-not-rendering-when-using-the-on-demand-shadow-update-mode-with-gpu-resident-drawer-and-additional-camera-render-texture)

**id Tech 6: DOOM 2016**
- Every shadow-casting light's depth map is a tile in one **8k x 8k atlas**. Static lights that shadow only static geometry keep their tile unchanged across frames. DOOM also caches the static part of a map, renders only the dynamic meshes and composites the two. A moving enemy under a light forces that light's map to regenerate. Tile size varies with the light's distance from the camera, and a regenerated map may move to a different tile. The whole frame was 1331 draw calls. — [Courrèges, DOOM 2016 graphics study (2016)](https://www.adriancourreges.com/blog/2016/09/09/doom-2016-graphics-study)
- One wiki gives the atlas as 8000x8000 at 32 bits on PC, and says the engine caches aggressively using results from previous frames. — [Doom Wiki, id Tech 6](https://www.doomwiki.org/wiki/Id_Tech_6)
- id Tech 7 (DOOM Eternal), from secondary sources only:
  - The static part of the map is cached. When something dynamic moves, the cached map is copied into the live map and the dynamic geometry is drawn on top.
  - Tile size comes from light importance, screen area and distance to the camera.
  - All lights are dynamic, with hundreds visible.
  - Sources attribute this to Sousa and Geffroy's "The Devil is in the Details" (SIGGRAPH 2016). I did not reach the primary slides. — [80.lv on id Tech 6](https://80.lv/articles/idtech-666-the-secret-of-dooms-render/?amp=1)

**Other engines (documentation only)**
- Flax Engine docs describe the same scheme: copy the cached static shadow, then render only dynamic objects. — [Flax docs](https://docs.flaxengine.com/manual/graphics/lighting/shadows.html)

**Indie and hobby implementations (not authoritative, but useful as data points)**
- Several open engines use a static/dynamic split per atlas tile. One caches a hash of what each tile depends on: light parameters, tile allocation, and every caster in range. It reports caching as roughly break-even at small scale: it saved about 0.04 ms of GPU but cost about 0.2 ms of CPU for hashing. — [GitHub search results, multiple repos](https://github.com/edvn0/lathe/pull/75)

### Inferences
- **Two composition variants exist in shipped engines.** Both are confirmed by the sources above.
  - (a) Copy or blit, then overdraw: id Tech and HDRP mixed cached. This is simple, costs one blit per light per frame (or only when a dynamic caster is in range), and stores two copies.
  - (b) Two maps kept separately, merged by min depth or sampled separately: UE5 VSM.
  - Variant (a) maps directly onto a custom URP render pass. Variant (b) needs a custom sampling shader.
- **Doors** are the hard case for "static" in this project. Engines handle them in one of two ways: treat a door as dynamic (UE: Movable, or "migrates to dynamic while moving"), or invalidate the light's static cache when the door starts or stops moving. Either is cheap here because doors move rarely and only nearby lamps are affected. Only lights whose cone or sphere intersects the door's bounds need invalidating. This mirrors UE's "invalidate pages overlapping bounds" at per-light granularity.
- Memory with a 4096² 32-bit atlas is 64 MB. A second cached copy doubles that. 16-bit depth halves it. This is the arithmetic of the formats; no source gives numbers for URP.

### Gaps
- No primary id Software slides were read. Atlas sizes and update policies for DOOM Eternal are secondary.
- I found no primary source for Call of Duty/IW, Frostbite, Decima, Northlight, Naughty Dog, or Ubisoft Snowdrop/Anvil shadow caching. Search returned nothing usable, so don't attribute specifics to them.
- No millisecond numbers for HDRP mixed cached shadows or for the VSM cache hit rate.
- URP (Unity 6.6) has **no** built-in cached or On Demand shadow mode in any doc found. The URP docs list a single additional-light atlas, rebuilt per frame. — [URP shadow resolution, Unity 6.6](https://docs.unity3d.com/Manual/urp/shadow-resolution-urp.html)

## 2. Shadow atlas update scheduling (frequency, time-slicing, budgets, resolution by screen size)

### Takeaway
Shipped engines pick a resolution per light from distance, screen size and importance (DOOM, HDRP dynamic rescale, UE5 VSM page mips plus a coarser bias for moving lights). They put a hard cap on maps per frame and drop the extras (HDRP "Max Shadows on Screen"). Explicit "N lights per frame" time-slicing is exposed as an API (HDRP On Demand, RequestSubShadowMapRendering), and the game schedules it. No engine doc found ships a turnkey per-frame light-update budget; Epic lists it as future work.

### Cited Findings
- DOOM 2016: tile resolution depends on the light's distance from the camera, and only maps that need it are regenerated each frame. — [Courrèges (2016)](https://www.adriancourreges.com/blog/2016/09/09/doom-2016-graphics-study)
- HDRP "Dynamic rescale" lowers a light's shadow resolution when it covers a small part of the screen. "Max Shadows on Screen" caps rendered maps, and any beyond the cap are not rendered. — [HDRP shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)
- HDRP On Demand plus `RequestSubShadowMapRendering(shadowIndex)` updates one sub-shadow at a time, the building block for spreading cascades or faces across frames. — [HDRP 16 shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)
- UE5 VSM has no update budget yet. Epic says caching "should improve by adding a priority system and per-frame update budgets" in a future release. Moving local lights use a separate LOD bias. — [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine); [search summary of the same docs](https://forums.unrealengine.com/t/ways-to-dynamically-scale-vsm-for-flatter-performance/2670416)
- In URP the atlas size caps per-light resolution. For example, a 1024 atlas holds four 512 maps or sixteen 256 maps, and URP shrinks maps when they don't fit. A point light needs 6 tiles. — [URP shadow resolution, Unity 6.6](https://docs.unity3d.com/Manual/urp/shadow-resolution-urp.html)

### Inferences
- A practical scheduler for this project would:
  - Redraw a light's dynamic overlay only when a dynamic caster (player, robot, moving door) overlaps its range. Otherwise reuse last frame's map untouched; DOOM's "static lights keep their tile as-is" is exactly this.
  - Rebuild the static cache only on invalidation.
  - Time-slice point-light faces, e.g. 1–2 of 6 faces per frame for distant lights.
  - Choose tile size by projected screen size of the light's range.
- Rate-reduced updates (e.g. every 2nd–4th frame for far lights) are a common pattern. I did not find a primary AAA source with numbers, so treat this as design judgement.

### Gaps
- No public per-engine numbers like "N lights per frame" or "update every K frames" from a primary AAA source.

## 3. Reducing caster cost: proxies, shadow LODs, small-object culling, frustum/occlusion culling, GPU-driven shadow rendering

### Takeaway
The largest documented caster-side wins come from GPU-driven rendering, with instance and cluster culling against the light frustum and against reprojected camera depth (Assassin's Creed Unity: 30–80% of shadow triangles culled, draw calls cut by 1–2 orders of magnitude). Next are engine rules that make shadow passes skip work: cheap geometry (UE: Nanite far cheaper than non-Nanite in VSM) and cached static content. In Unity URP the analogues are the GPU Resident Drawer (Forward+ only), which batches the draws, and per-renderer shadow-casting settings and LODs.

### Cited Findings
- **Assassin's Creed Unity and Trials (Ubisoft/RedLynx), SIGGRAPH 2015, Aaltonen and Haar "GPU-Driven Rendering Pipelines"** (all from the extracted slide text):
  - Motivation for Trials: "No baked lighting. Lots of draw calls from shadow maps."
  - Shadow occlusion depth per cascade takes about 70 µs for camera depth reprojection, 10 µs to combine with shadow depth reprojection, and 30 µs for the depth hierarchy for GPU culling. It uses 64x64 reprojection.
  - Results:
    - "1-2 orders of magnitude less drawcalls"
    - "~10x objects"
    - "20-40% triangles culled (backface + cluster bounds)"
    - "30-80% shadow triangles culled"
  - The RedLynx virtual shadow map is 128k² virtual with 256² pages. It identifies the needed pages from the z-buffer, culls pages with the GPU-driven pipeline and renders all pages at once. It is "up to 3.5x faster than SDSM in complex sparse scenes" and slightly slower in simple scenes.
  - Source: [Aaltonen & Haar, SIGGRAPH 2015 slides](https://advances.realtimerendering.com/s2015/aaltonenhaar_siggraph2015_combined_final_footer_220dpi.pdf)
- **UE5:**
  - Non-Nanite geometry is much more expensive in VSMs.
  - Nanite casters occlude non-Nanite ones, which avoids spurious invalidations.
  - Non-Nanite stats show HZB-culled, page-mask-culled, empty-rect-culled and frustum-culled instance counts. This is caster culling against the receiver pages actually needed.
  - Source: [Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- **Unity 6 URP:**
  - The GPU Resident Drawer requires Forward+ and compute-capable APIs. It has its own GPU occlusion culling: depth from the camera, tests against bounding spheres, conservative. — [Unity 6.3 GPU Resident Drawer](https://docs.unity3d.com/6000.3/Documentation/Manual/urp/gpu-resident-drawer.html); [Unity 6.6 GPU culling](https://docs.unity3d.com/Manual/urp/gpu-culling.html)
  - I found no Unity doc saying GPU occlusion culling applies to shadow-caster passes. — [Unity 6.6 GPU culling](https://docs.unity3d.com/Manual/urp/gpu-culling.html)
  - A bug where URP lights ignored the Culling Mask for shadow casters under the GPU Resident Drawer was fixed in 6.0.x/6.1.x. — [Unity issue tracker](https://issuetracker.unity.com/issues/9149/shadows-are-not-cast-when-the-lights-cullingmask-and-the-gameobjects-layer-do-not-match)
- **Unity's own advice** for mostly static areas: use spot or point lights with **cookies** instead of real-time shadows. — [Unity shadows optimization (6000.x)](https://docs.unity.cn/Manual/shadows-optimization.html)
- **UE4 cached shadow maps** already exclude WPO materials from the cache, a rule-based cut of the caster set. — [UE4 Movable lights docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)

### Inferences
- Applying these to the CPU-bound case:
  - **Merge static casters per room or per light** into a few combined shadow-only meshes, i.e. shadow proxies. The project already has MeshBatcher/PropBatches for rendering, and the same idea can be applied to shadow-only combined meshes. This attacks draw count directly: 7000 draws could become tens.
  - Use **ShadowCastingMode.Off on small props** (cups, books, debris) and **ShadowsOnly proxy meshes** for large furniture. Use a lower LOD in shadow passes where the engine allows it.
  - Restrict each lamp's casters to its own room or rooms. Walls block light, so casters outside the lamp's room or the room seen through the doorway can't matter. This is a game-specific, very strong cull for procedurally generated buildings.
- With caching, static caster cost moves from every frame to on invalidation. That likely removes most of the ~7000 per-frame draws regardless of batching, but only with a custom URP pass, since URP has no cache.

### Gaps
- No primary figures found for shadow-LOD or proxy savings in AAA titles.
- It is unconfirmed whether URP's GPU Resident Drawer culls per shadow-light frustum on the GPU, or whether it is the CPU still culling per light.

## 4. Alternatives and complements: contact shadows, ray-traced local-light shadows, budgets with unshadowed fallback, filtering

### Takeaway
Screen-space or contact shadows (Bend Studio, Days Gone, GDC 2018) add small-scale detail cheaply, so shadow maps can drop small casters and resolution. Budgets with unshadowed fallback are standard: HDRP drops maps beyond Max Shadows on Screen, and Unity suggests cookies for static areas. Ray-traced local-light shadows (UE5 MegaLights, 2025) are the AAA direction for "many shadowed lights", but they need hardware ray tracing and are not available in URP. Filtering choice matters little for CPU cost; static caches favour plain PCF because prefiltered maps (VSM/ESM/MSM) need a blur pass after every overlay update.

### Cited Findings
- Bend Studio's screen-space shadows, from Graham Aldridge (rendering lead), were a headline feature of Days Gone (GDC 2018). They "greatly improv[e] distant shadow detail" and complement shadow maps by catching small details hard to capture with non-ray-traced methods. Bend published the implementation. — [Bend Studio blog](https://www.bendstudio.com/blog/inside-bend-screen-space-shadows/)
- UE has a Contact Shadows feature for lights. — [Epic contact shadows docs](https://dev.epicgames.com/documentation/unreal-engine/contact-shadows-in-unreal-engine)
- UE5 MegLights (SIGGRAPH 2025 Advances): stochastic direct lighting with ray-traced shadows for many lights. I could not fetch the slides (over 10 MB), so I have no numbers. — [MegaLights SIGGRAPH 2025 slides](https://www.advances.realtimerendering.com/s2025/content/MegaLights_Stochastic_Direct_Lighting_2025.pdf)
- HDRP offers three filter-quality presets, with higher quality costing GPU time. The page gives no tap counts. — [HDRP shadows docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)
- On budgets and fallbacks:
  - URP limits visible lights per camera; on mobile that is 1 main light plus 32 additional lights. — [Unity 6.3 shadows in URP](https://docs.unity3d.com/Manual/urp/Shadows-in-URP.html)
  - HDRP drops shadows beyond Max Shadows on Screen. — [HDRP docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)
  - Unity recommends cookies as a substitute in static areas. — [Unity shadows optimization](https://docs.unity.cn/Manual/shadows-optimization.html)

### Inferences
- For a stealth game, shadows are gameplay-relevant: the "light on player" perception already treats walls as blocking. An unshadowed fallback is therefore safest for distant or occluded lamps, with full shadows near the players.
- **Baked cookie per lamp** is an option because walls and furniture are static after generation. Render each lamp's static shadow once at level load, store it as a depth cache, and only overlay dynamic casters. This is essentially a "run-time bake" of the cached-static approach and fits procedural generation, since nothing is baked offline.
- Prefiltered shadow maps (ESM/VSM/MSM) make a cached map re-usable but require re-blurring after the dynamic overlay. PCF on the composited depth avoids that cost. This is reasoning, not sourced.

### Gaps
- No primary cost numbers for contact shadows, PCSS or moment shadow maps were gathered in this pass.
- MegaLights numbers are missing because the fetch failed on size.

## 5. Which techniques give the biggest CPU win in a mostly static scene

### Takeaway
By documented evidence, **caching static shadow content and drawing only dynamic casters per frame** is the top win: UE4 went from 14.89 to 0.9 ms for 3 point lights, and DOOM and HDRP mixed cached use the same approach. Next is **cutting draw calls on the remaining passes** with GPU-driven or batched rendering plus caster culling (AC Unity: 1–2 orders of magnitude fewer draw calls, 30–80% of shadow triangles culled). After that come per-light resolution by screen size, caps with fallback, and skipping small casters.

### Cited Findings
- UE4 cached shadow maps: 14.89 ms → 0.9 ms shadow depths, 3 point lights. — [UE4 docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)
- HDRP says mixed cached shadows improve CPU and GPU performance. — [HDRP docs](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/Shadows-in-HDRP)
- DOOM 2016 regenerates only the maps that need it and composites dynamic casters onto cached static depth. — [Courrèges (2016)](https://www.adriancourreges.com/blog/2016/09/09/doom-2016-graphics-study)
- GPU-driven rendering gave 1–2 orders of magnitude fewer draw calls and culled 30–80% of shadow triangles. — [Aaltonen & Haar 2015](https://advances.realtimerendering.com/s2015/aaltonenhaar_siggraph2015_combined_final_footer_220dpi.pdf)

### Inferences
- Ranked by CPU win for this project, which is URP with no built-in cache:
  1. **Custom cached shadow atlas pass.** Render each lamp's static casters into a cache tile only on level build, door move or lamp change. Per frame, copy the tile and draw only dynamic casters within the light's range. Lamps with no dynamic caster in range reuse last frame's tile untouched. This removes nearly all of the ~7000 static caster draws per frame.
  2. **Per-lamp caster sets limited by room topology.** This is cheap to compute from the generator's room graph.
  3. **Shadow-only merged meshes** per room for the cache build and **no shadows from small props**.
  4. **Resolution and face time-slicing by screen size**, a hard cap on updates per frame, and an unshadowed or cookie fallback for distant lamps.
  5. **Contact shadows** to restore small-object detail.
- Caveat: implementing (1) in URP means a custom ScriptableRenderPass or modifying the AdditionalLightsShadowCasterPass. The shading side must also read the custom atlas, because URP rebuilds its atlas layout every frame. That is engineering risk, but the sources show it is the core of every shipped solution.

### Gaps
- No URP-specific benchmark of a cached-atlas implementation was found.
- No AAA primary source quantifies the CPU (not GPU) share of the savings separately.
