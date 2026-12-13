# User links 2: Unity forum thread on many shadow casters + Unity 7 URP shadow-optimization manual page

Context used for "applies?" notes: Unity 6.6 URP Forward+, run-time-generated buildings (no lightmap baking), ~10-30 shadowed spot lights visible, static walls/furniture, ~7000 shadow-caster draws, 15-17M tris/frame, CPU-bound in render preparation, GPU Resident Drawer off, many renderers with MaterialPropertyBlocks.

Sources:
- Thread (post 13 link): https://discussions.unity.com/t/optimizing-large-amount-of-shadow-casters/647550/13 ; full thread read via the Discourse raw export https://discussions.unity.com/raw/647550 (13 posts, one page).
- Unity 7 page: https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization
- Unity 6.4 counterpart for comparison: https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html

## What concrete techniques do the two pages recommend?

### Takeaway
The forum thread (2016-2024, all community users, no Unity staff identified) boils down to: combine many small static casters into a few "Shadows Only" meshes, keep the visible copies with Cast Shadows Off, cull shadow casters by distance with a separate layer, and use low-poly shadow proxies (watch skinned meshes and self-shadowing). The Unity 7 manual page is a general checklist: fewer casters, fewer shadowed lights (toggle/fade lights by distance via script), cookies instead of shadows for static areas, avoid point-light shadows (= 6 spot lights), soft shadows at lower resolution, Shadowmask baking, and Shadows Only proxy meshes. The most applicable items for this game are caster merging / proxy meshes, per-light distance toggling, and cookies; the baking-based items do not apply.

### Cited Findings

Forum thread (posts in order; none flagged as Unity staff in the export):
- #1 gian-reto-alig (Dec 2016): wanted small static details (stones, fungi) to cast realtime shadows up close; notes caster count strongly drives realtime-shadow cost. Was already putting them on a separate layer with a short per-layer cull distance plus static batching. Proposed (1) combining nearby instances into bigger meshes so they count as one caster, (2) low-poly shadow proxies (~12 tris instead of ~100), possibly on an earlier-culled layer and chunked; worried about self-shadowing artifacts. — [Thread raw](https://discussions.unity.com/raw/647550)
- #2 same author (Dec 2016), own test: combining many meshes into one big mesh "drastically" cut the shadow-caster count; static batching does NOT apply to shadow casting (he says the docs state this — in Built-in RP of 2016). Working setup: duplicate the meshes; visible copy = Cast Shadows Off (static-batched), shadow copy = "Shadows Only", and the shadow copies combined into one mesh. Polycount reduction (strategy 2) was not tested. Separate-layer cull distance for the shadow copies "works like a charm". No numbers given. — [Thread raw](https://discussions.unity.com/raw/647550)
- #4 kmithun9 asked how the meshes were combined; never answered. — [Thread raw](https://discussions.unity.com/raw/647550)
- #5 FranFndz (Jun 2019), mobile: renders shadows manually and packs several cascaded shadow maps into the RGBA channels of one texture (~256 KB for 4 shadows), soft, good CPU/GPU/memory; caveats: no depth texture (fixed camera), non-skinned meshes drawn directly to GPU bypassing the camera. A fully custom pipeline, no code shared. — [Thread raw](https://discussions.unity.com/raw/647550)
- #7 joshcamas (Dec 2019) asked whether merging casters really raises FPS; #8 Opeth001 answered that merging lowered draw calls but the project then became GPU-bound (i.e. the CPU win shifts the bottleneck). — [Thread raw](https://discussions.unity.com/raw/647550)
- #9 sas67uss / #10 Mehrdad995 (2020): baked shadow sprites (PNG with alpha from Blender) under trees for mobile forests; caveat: only works on perfectly flat ground. — [Thread raw](https://discussions.unity.com/raw/647550)
- #11 Mehrdad995 (Jun 2020): car of ~100k polys casts shadow from a single invisible ~1k-poly proxy; problem: the proxy also shadows the car itself (self-shadow mismatch). Asked whether this is worth it at scale; no answer. — [Thread raw](https://discussions.unity.com/raw/647550)
- #12 (anonymous user, 2024): low-poly casters are good practice; points out Mesh Renderer has had a built-in "Shadows Only" mode since Unity 5 (and recommended a paid asset, which #13 disputes). — [Thread raw](https://discussions.unity.com/raw/647550)
- #13 c0d3_m0nk3y (Apr 2024): no plugin needed, shadow-only rendering is built in; caveat: for skinned meshes, a duplicate shadow mesh doubles animation/skinning on CPU and GPU, and since GPUs handle high poly counts well, the extra polygons are often cheaper than a second skinned mesh. — [Post 13](https://discussions.unity.com/t/optimizing-large-amount-of-shadow-casters/647550/13)

Unity 7 manual page (7000.0 alpha):
- Cost factors: number of visible shadow casters (governed by **Max Distance**), number of shadow receivers, number of shadow-casting lights, **Cascade Count** and split sizes, main and additional light shadow resolution, **Soft Shadows**. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Main light: cascades raise fidelity without raising resolution but cost performance (more cascades = more shadow draws, per the linked cascade page); Soft Shadows let you use lower resolution — example image 4096 px vs 1024 px + Soft Shadows; caveat: soft shadows can be costly on tile-based GPUs (mobile, standalone XR). — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Point-light shadows render the scene in six directions, cost comparable to six spot-light shadows; reduce/avoid on mobile. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Turn shadow-casting realtime lights off/on by script (`Light.enabled`) based on camera distance or other conditions; fade `intensity` to avoid popping; reference script `DynamicLightController.cs` on lantern point lights in the Garden scene of the Universal 3D sample. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Light cookies on point/spot lights can replace realtime-shadowed lights where the surroundings are mostly static. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Light Explorer window to find lights by property. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Reduce casters: Mesh Renderer > Lighting > **Cast Shadows = Off**. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Shadowmask mode (baked + realtime): only Mixed lights with shadows on static objects; max 4 overlapping mixed lights (RGBA channels), extra ones fall back from Mixed to Baked; check overlap with Rendering Debugger "Lighting Complexity"; Shadowmask for mid/low mobile, Distance Shadowmask for high-end mobile/PC/console; static objects casting baked shadows need Quality > Shadowmask Mode = Shadowmask, Cast Shadows On, Contribute Global Illumination on, then Generate Lighting. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Simplified shadow mesh: make a low-poly copy (any material, it is not drawn), set original Cast Shadows Off, place the copy at the same transform, set it to **Shadows Only**. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Profiling tools listed: Rendering Debugger, Frame Debugger, Render Graph Viewer, Unity Profiler, plus platform profilers. — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)

### Inferences (applicability to this game)
- **Merge static casters into a few Shadows-Only meshes per room/chunk** (thread #2, manual "simplified mesh"): highly applicable and the strongest lever against ~7000 shadow-caster draws while CPU-bound. Can be done at runtime after generation (Mesh.CombineMeshes or our existing MeshBatcher), visible renderers set to Cast Shadows Off. Caveat from #8: the bottleneck may move to GPU. Caveat from #11: proxy geometry must match the visible geometry closely or self-shadowing/acne mismatches appear; for walls and boxy furniture, the original geometry merged (not simplified) avoids this. MaterialPropertyBlocks are irrelevant for shadow-only proxies (one material, no per-object properties), so merging also sidesteps MPB batching breakage in the shadow pass.
- **Shadow-caster distance culling on a separate layer** (thread #1/#2): in URP, per-layer cull distances (`Camera.layerCullDistances`) affect the camera's culling, but URP shadow casters are culled per light; whether layer cull distances apply to additional-light shadow casting in URP is not stated in either source (gap). Per-light toggling by distance (manual) is the URP-documented equivalent.
- **Toggle/fade shadowed lights by distance or visibility** (manual): applicable; e.g. keep only the N nearest/visible lamps with shadows (switch `shadows` to None rather than disabling the light, an inference not from the page), fading to hide pops.
- **Cookies instead of realtime shadows** (manual): partially applicable — lamps in static rooms could use cookies, but furniture is placed at runtime so a hand-authored cookie won't match; would need run-time cookie generation (not covered).
- **Avoid point-light shadows** (manual): applicable if any lamps are point lights — each costs ~6 spot shadows.
- **Soft Shadows + lower resolution, cascades** (manual): GPU-side; minor relevance to a CPU-bound render-prep problem; cascades only matter for the main/directional light.
- **Shadowmask / baked shadows** (manual): NOT applicable — requires offline lightmap baking of static objects, impossible with run-time-generated buildings.
- **Static batching does not help shadow casting** (thread #2, Built-in RP 2016): may be outdated for URP/SRP Batcher; not verified by either source for Unity 6.6.
- **Skinned-mesh caveat** (#13): relevant only to robots/humans, not to walls/furniture.
- **Custom packed shadow maps** (#5) and **shadow sprites** (#9/#10): not applicable (fixed camera / flat ground only).

### Gaps
- Neither source gives measured frame-time numbers for caster merging (only "drastically" reduced caster count, and #8's "became GPU-bound").
- Neither source mentions GPU Resident Drawer, SRP Batcher, BatchRendererGroup, or GPU occlusion culling in relation to the shadow pass.
- No forum post is from identifiable Unity staff in the raw export; the raw export does not show staff badges, so this could not be confirmed. Several post dates (#4, #6, #8, #12, all "2024-07-23") look like re-index timestamps rather than real posting dates.
- Whether `Camera.layerCullDistances` limits URP additional-light shadow casters is not covered.

## Any numbers or measurements?

### Takeaway
Very few: the only numbers are proxy polycounts (12 vs 100 tris; 1k vs 100k), a 256 KB packed shadow texture for 4 shadows, point light = 6 spot shadow renders, Shadowmask max 4 overlapping lights, and the 4096 vs 1024 soft-shadow example. No frame-time measurements at all.

### Cited Findings
- Proxy ~12 tris vs ~100 tris (proposed, untested) — [Thread raw](https://discussions.unity.com/raw/647550)
- Car: ~100k-poly visible mesh, ~1k-poly invisible shadow caster — [Thread raw](https://discussions.unity.com/raw/647550)
- Packed shadows: ~256 KB texture holding 4 shadow maps (mobile, custom) — [Thread raw](https://discussions.unity.com/raw/647550)
- Point light shadow ≈ six spot-light shadow renders — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Shadowmask: at most 4 overlapping Mixed lights — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Soft Shadows illustration: 4096 px sharp vs 1024 px with Soft Shadows — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)

### Inferences
- For our scale (7000 caster draws), the thread's qualitative claim that merging "drastically" reduces caster count is the relevant signal, but any gain must be measured in our own profiler.

### Gaps
- No CPU ms, draw-call counts, or before/after FPS in either source.

## Does the Unity 7 page describe features (cached/static shadows, update modes, per-light settings) that URP 6.6 lacks?

### Takeaway
No. The Unity 7 (7000.0 alpha) page contains no cached shadows, no shadow update modes (EveryFrame/OnEnable/OnDemand) and no new per-light shadow settings; its content matches the Unity 6.4 page section for section (same 4096/1024 example, same DynamicLightController reference, same cookies/Light Explorer/Shadowmask/proxy-mesh sections). Shadow caching with update modes remains an HDRP feature; nothing found shows it in URP 6.x.

### Cited Findings
- Unity 7 page has no mention of cached shadows or update modes; only runtime control is `Light.enabled` and fading `intensity` — [Unity 7 page](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)
- Unity 6.4 page has the same headings and content (main light cascades/soft shadows; additional lights: point lights, script toggling with DynamicLightController, cookies, Light Explorer; general: Cast Shadows Off, Shadowmask, Distance Shadowmask, simplified Shadows Only mesh; profiling) and likewise no cached shadows/update modes — [Unity 6.4 page](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)
- HDRP has a per-light shadow Update Mode (Every Frame, On Enable, On Demand) with cached shadow maps and `HDAdditionalLightData.RequestShadowMapRendering()` — [HDRP 16 shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)

### Inferences
- In Unity 6.6 URP, caching static-geometry shadows would have to be custom (e.g. a ScriptableRendererFeature rendering shadow maps for static lights only when the room changes) — not offered by either page.
- Since the Unity 7 page is the same as 6.x, everything it recommends exists in 6.6.

### Gaps
- I did not fetch the 6.6-specific copy of the page or the 6.6 URP Light component reference; equivalence is inferred from the 6.4 and 7.0 pages being identical. A search did not surface any URP shadow update-mode feature (search-based, not exhaustive).

## What does Unity's "Performance optimization for high-end graphics on PC and console" guide add (shadows, many lights, CPU draw cost, settings)?

Source: https://unity.com/how-to/performance-optimization-high-end-graphics (Unity best-practices article series; no explicit date, references Unity 6 / URP 17 / HDRP 17 manuals and a 2022 LTS e-book; footer "Copyright 2026").

### Takeaway
A broad, shallow best-practices article. For shadows and many lights it offers: Forward+ for many lights, Light Layers / culling masks, disabling shadow casting per renderer and per light, fake/blob shadows, replacing shadowed point lights with spot lights (point = 6 shadow passes) or cubemap cookies, and "substitute a shader effect" (fake a light in a shader instead of adding one). It does not cover SRP Batcher, GPU instancing, GPU Resident Drawer, occlusion culling, or shadow distance/cascade/resolution settings, so it says nothing directly about CPU render-prep cost of thousands of shadow casters. Most of its lighting advice relies on baking, which does not apply to run-time-generated houses.

### Cited Findings
- Forward rendering cost scales with light count; URP culls lights per object and shades in one pass (fewer draws than Built-in forward); **Forward+** culls lights spatially instead of per object, allowing more lights per frame. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Deferred: adding lights that do not cast shadows is cheaper than in forward; Forward+/deferred supports the Native RenderPass API to merge G-buffer and lighting passes. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Many lights: use **Light Layers** — put objects on layers and restrict each light via its culling mask. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Disable shadows per MeshRenderer and per light to cut draw calls; fake shadows with a blurred texture on a quad or custom "blob" shadow shaders. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Point light with shadows = six shadow-map passes vs one for a spot light; use spot lights where dynamic shadows are needed, otherwise a cubemap **Light.cookie** on the point light. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- "Substitute a shader effect": instead of adding a light (example: a light aimed at the camera for rim highlights) simulate the effect in a shader, e.g. a rim-lighting shader; no numbers. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Baking: mark static geometry Contribute GI and bake; claims baked lighting is "2-3 times faster for two-per-pixel lights"; GPU Lightmapper production-ready in Unity 6, min GPU 2 GB, Progressive GPU Lightmapper up to ~10x faster in some cases; runtime API to move light probe positions (for procedural content). — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Adaptive Probe Volumes (Unity 6): per-vertex sampling option in URP, streaming, lighting scenarios with blending, sky occlusion, C# baking API independent of lightmaps. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Reflection probes: low-res cubemaps, culling masks, compression; prefer Baked; URP realtime probes: avoid Every Frame, use Refresh Mode / Time Slicing or Via Scripting; HDRP: On Demand. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Settings: MSAA expensive (set on the pipeline asset in URP/HDRP); FXAA cheapest, SMAA sharper, TAA needs motion vectors and may ghost; STP via URP Asset > Quality > Upscaling Filter > Spatial-Temporal Post-Processing. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Shader Graph: if CPU-bound, shader optimization will not raise frame rate; GPU-side tips (remove unused nodes, half precision, bake to textures). — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)
- Variant stripping example: one shader at 482 variants ≈ 0.61 MB compressed, 2.56 MB uncompressed Metal; trim Always Included shaders, use Project Auditor with Editor/Player logs. — [High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)

### Inferences (applicability to this game)
- **Forward+**: already in use; it solves per-object light limits for shading but not the shadow-caster cost, which scales with shadowed lights x casters.
- **Light Layers / culling masks**: applicable in principle — in URP, a light's rendering layers also filter which renderers it shadows (shadow-layer filtering is URP behaviour, not stated on this page); restricting each lamp to its own room's geometry would cut per-light caster lists. Needs verification against 6.6 docs.
- **Disable shadows per renderer**: directly applicable — small props (books, cups, clutter) are prime candidates for Cast Shadows Off; matches the manual page.
- **Spot instead of point for shadowed lamps / cookies for the rest**: applicable; check whether any shadowed lamps are point lights (6x cost).
- **Substitute a shader effect / fake shadows**: applicable for minor lamps — fake their falloff/contact darkening in shaders (our RoomFill / Stealth/Surface work) instead of real shadowed lights; but stealth gameplay that depends on light/shadow on the player must stay consistent with the visual (inference).
- **Shader Graph tip "CPU-bound → shader work won't help"**: relevant warning, since our frame is CPU-bound in render prep.
- **Baking, APV, GPU Lightmapper, baked reflection probes**: not applicable to run-time generated buildings (no offline bake); the runtime light-probe-position API and APV runtime baking are not described in enough detail to judge.
- **AA/STP/MSAA/variants**: GPU or build-size concerns, unrelated to the shadow-caster CPU cost.

### Gaps
- The page has no section on SRP Batcher, GPU instancing, GPU Resident Drawer, BatchRendererGroup, occlusion culling, or URP shadow Max Distance / cascades / resolution / atlas settings, despite the topic.
- No measured numbers for shadow cost or light count.
- Whether URP 6.6 light rendering layers cull shadow casters per light is not stated on this page.

## What does the r/GraphicsProgramming thread "How to optimize shadows in your rendering engine" suggest?

Source requested: https://www.reddit.com/r/GraphicsProgramming/comments/lf7yes/how_to_optimize_shadows_in_your_rendering_engine/

### Takeaway
Could not be read: the fetch tool refuses reddit.com, old.reddit.com and the .json variant, and a web search did not index the thread or quote its comments. No content from it is included; the user should paste the thread text (or a saved copy) if its comments are needed.

### Cited Findings
- None from the thread itself (fetch blocked for www.reddit.com and old.reddit.com; search returned no copy).

### Inferences
- None drawn; nothing in these notes should be attributed to that thread.

### Gaps
- Entire thread content (post, commenters, suggested techniques) is unavailable to this researcher.
