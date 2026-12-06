# Shadows on Unity 7

Research of 2026-12-04, for the lamp-shadow hitches after the move to Unity 7 alpha (7000.0.0a22, URP 17.7.0). It builds on `reports/Shadows for many indoor lamps.md`, `Logs/render_features_u7.md` and Backlog P29–P36 and does not repeat them.

## Short answer

- URP 17.7 did not change how additional-light shadows are packed, sized or drawn. The atlas layout code is the same as in 17.6. The trim to a power-of-two atlas was already there. The changes are around it: where the pass lives, how its constants are uploaded, and the bias.
- Nothing in URP's source, changelog or the public alpha notes explains 30–150 ms stalls on its own. Our own logs point to two things. The cache redraws many faces at once, and our light budget makes it do so often. Separately, some engine work spikes in this alpha (render-graph compile, shadow-caster culling).
- Unity 7 URP still has no cached or on-demand shadows for scene lights. The only reuse is for XR quad views. A new `URP_SHADOW_CACHING` debug panel shows that Unity is building caching, but it targets the **main light** first.
- The fix that every engine uses is to **cap cache updates per frame, keep old tiles, and stop churning the budget**. Unreal has exactly this as a setting. Our cache already holds the static part. It needs scheduling, not a rewrite.

## 1. Why the cache can stall on Unity 7 and not on 6.6

### What the logs show

Three runs of the `spikes` scenario (30 rooms, 1440p, RTX 3070), from `Logs/spikes4–6.out`:

| Run | Cache | Hitches > 33 ms | p99 | p99.9 | Frames > 18 ms |
|---|---|---|---|---|---|
| spikes4 | off | 7 | 17.4 ms | 26.9 ms | 90 |
| spikes5 | on | 46 | 26.6 ms | 59.7 ms | 488 |
| spikes6 | on, casters culled per face | 28 | 23.4 ms | 48.6 ms | 325 |

The medians are almost equal (11.2 / 12.1 / 11.5 ms). So the cache does not raise the steady cost. It adds **bursts**.

At that time the cache held only **365 static casters** (the per-room shadow meshes, "0 parts of things at rest"). The bursts therefore came from a few hundred DrawMesh calls per face, times 18–30 faces "drawn anew" in one frame (log: "30 faces of cached lamps this frame (30 drawn anew)"). They did not come from thousands of door draws. Culling to each face cut the burst by about 40%, which fits a cost that grows with draws × faces redrawn together.

The profiler lists of the spike frames in `spikes6.out` rarely show our pass. They show four other patterns:
- **Render thread starved** (`Gfx.WaitForGfxCommandsFromMainThread` 15–55 ms). The main thread's own work in those frames is only 6–10 ms. Time is lost in unmarked waits or in large jobs.
- **Render-graph compile** spikes: `Inl_CompileRenderGraph` 8.6 ms, `Inl_NRPRGComp_FindResourceUsageRanges` 8.5 ms, `BuildGraph` 7.8 ms. A render-graph compile normally runs only when the graph's structure changes from the previous frame. It is cached otherwise.
- **Shadow-caster culling** spikes in the engine: `Shadows.CombineLocalShadowCasterCullignIndexListsAndDestroy` 13.4 ms, `CullResults.CreateSharedRendererScene` 6.5 ms, `Shadows.PrepareDrawShadows` up to 6.4 ms. These are URP's own lamps culling 3,139 live casters.
- **Gameplay** spikes not related to shadows: `Instantiate` 78 ms in the 184 ms frame, `GameObject.Activate`, `CanvasUpdate` 12–21 ms, `Gfx.CreateTexture` 7 ms.

### What changed in URP 17.7 (local package source, 17.6 vs 17.7 diff)

1. **The pass moved.** It now sits in a `ShadowPassGroup`, one per stack camera, held in `UniversalShadowData.shadowPassGroup`. Our reflection already handles this.
2. **The empty flag became a mode.** `m_ShadowPassMode` is `Empty`, `DrawGeometry` or `ReuseCachedAtlas`. Empty cameras now record no pass at all and leave the previous camera's slice lists in place. This was the A111 bug: the terminal and map cameras read another camera's lists.
3. **Persistent constant buffer.** The shadow constants (`AdditionalLightShadows`) are packed into a `NativeArray` and uploaded with `GraphicsBuffer.SetData` inside the render function every frame (`AdditionalLightsShadowCasterPass.cs:1304`), instead of `SetGlobalVectorArray`. This is an immediate upload from the recording thread. It is per frame and does not depend on the cache.
4. **Bias.** Point-face FOV guard bands now grow with the receiver normal bias (`GetPointLightShadowFrustumFovBiasInDegrees(..., receiverBiasTexels)`). The slope bias comes from `ShadowUtils.GetSlopeScaleDepthBias` and is set together with `_ZClip` in `RenderShadowSlice`. **Our pass still hard-codes `SetGlobalDepthBias(1.0f, 2.5f)` and never sets `_ZClip`.** This is a correctness risk, not a stall.
5. **XR-only caching.** `shadowMapCachingEnabled` / `useCachedShadowMap` turn on only for XR `TwoPassQuadViews` (`UniversalRenderPipeline.cs:1294`). The new `URP_SHADOW_CACHING` debug states (Cached, RecentlyRefreshed, Live, Stale) paint "the main light's shadow distance". Unity is building main-light caching, not caching for local lights.
6. **Unchanged:** the slice layout (`AdditionalLightsShadowAtlasLayout.cs` differs only by the removed structured-buffer branch), the halving of all slices when the atlas overflows, the trim to `NextPowerOfTwo` (already in 17.6, lines 614–626), and the 16-bit depth atlas (`m_AdditionalLightsShadowmapDepthBits: 16`).

**Conclusion on the URP side:** our cache's inputs still mean the same thing on 17.7. No URP change makes a face redraw cost more. The difference from 6.6 lies elsewhere.

### Likely causes, ranked by evidence

1. **Our own redraw triggers fire often, and each fires a burst.** A face is drawn anew when its size or matrices change (`ShadowCacheFeature.cs`: `e.Size != res || !Same(...)`). `LightBudget` re-ranks every 0.2 s with **no hysteresis**. Each time, it moves the `SharpLamps = 2` lamps between the 1024 and 512 tiers. A tier switch changes the face size **and** the FOV guard band, which depends on resolution, so all 6 faces are redrawn. A sharp lamp also costs 4×, so a swap can push other lamps in or out of the budget. On 2026-12-04 the lamps of the camera's own room were moved to the front of the order, so every room crossing now reorders the budget. 30 rooms gave 28–46 hitches, about one per room crossing. *Check:* `FrameEvents` already records "sharp in/out" and "lamp in/out". Put them next to the hitch list.
2. **The engine work in this alpha costs more per draw or per graph change.** Two clues point that way. The render-graph compile spikes of 8 ms are unusual. Our pass changes the graph's structure from frame to frame: it is skipped when `count == 0`, and it is added when lamps enter. The other clue is the main-thread stall pattern under native graphics jobs. Unity's e-book says Split mode's main gain is "reducing unnecessary synchronization between the main thread … and native graphics job threads" (p. 96). Native mode still has those sync points, and a big burst of `CommandBuffer.DrawMesh` in an unsafe pass is the kind of work they hit. CommandBuffer.DrawMesh takes the generic path with a SetPass per draw, not the SRP Batcher ([Unity Discussions](https://discussions.unity.com/t/how-to-get-srp-batching-performance-while-using-command-buffer-drawmesh/859398)). The tracker also has open graphics-jobs bugs around custom-mesh constant buffers ([UUM issue 16979](https://issuetracker.unity.com/issues/16979/constant-buffer-is-not-properly-updated-for-the-depth-pass-when-rendering-a-custom-mesh-with-graphics-jobs)). **No public Unity 7 alpha note** names a shadow or DrawMesh regression ([alpha releases](https://unity.com/cn/releases/editor/alpha)). *Check:* run `spikes` with the cache on under `GFXJOBS=legacy` and `GFXJOBS=off`, then compare the hitch counts. If they fall, the burst is a graphics-jobs sync problem, not GPU work.
3. **Main-thread work inside Execute.** For each face drawn anew, Execute walks every caster and calls `r.bounds`, `activeInHierarchy`, `TryGetComponent`, `GetSharedMaterials`, `GetShaderPassEnabled` and `FindPass`. Today that is 2,325 doors and drawers at rest plus the room meshes. With 30 faces that is about 100k native calls in one frame, in a render function that runs while render jobs are live. This is cheap per call but large in a burst. On Unity 7 it is worth measuring under the pass's own sampler, which the spike lists never show by name. Add a sampler around the caster loop.
4. **Memory.** The cache adds an 8192² D16 texture (128 MB; gfx memory peak 2,113 → 2,251 MB). URP's atlas is also recreated whenever the trimmed size changes (for example 8192×4096 to 8192×8192). That is transient render-graph memory and happens without the cache too. It is unlikely to be the main cause on an 8 GB card at 2.3 GB, but `Gfx.CreateTexture` 7 ms spikes do appear.

The scenario `cacheredraw` (built today) measures one full redraw per room in isolation. Its results are not in `Logs/` yet. Run it first: it separates cause 1 (how often) from causes 2–3 (how much each redraw costs).

## 2. Many shadowed local lights without baking: what exists today

### Unity 7 URP itself

| Feature | Status in 17.7 | Use for us |
|---|---|---|
| Cached / on-demand local-light shadows | None. XR quad views only; debug scaffold for the main light (`URP_SHADOW_CACHING`) | Keep our cache |
| Per-light resolution tiers 256/512/1024, 8192 atlas, automatic halving on overflow | Yes | Our tier swaps are the churn source; see recommendations |
| Per-light update rate | None | Must be ours |
| GPU Resident Drawer in shadow views | Yes; 17.7 fixed GRD ignoring the light Culling Mask for casters (CHANGELOG) | Measured 1 ms slower here (P30); not now |
| GPU occlusion culling for shadow views | No, camera depth only | — |
| Shadow LOD | No dedicated shadow LOD ([Mesh LOD request](https://discussions.unity.com/t/mesh-lod-please-add-a-shadows-only-level-for-great-performance-gains/1558879)) | Use our shadow meshes |
| PCSS for lamps | New asset toggle | GPU cost only; see `render_features_u7.md` |
| Surface Cache GI | Present | Not a shadow tool; leaks light (skill notes) |

Unity's public roadmap still lists "Shadow Maps Caching" for URP as planned and "similar to HDRP's update modes" ([roadmap](https://activation.unity3d.com/roadmap/2152-shadow-maps-caching)). HDRP has Every Frame, On Enable and On Demand. Its cached lights get places in their own cached atlases, keep them when disabled, and can update one sub-shadow at a time with `RequestSubShadowMapRendering` ([HDRP shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)). Corgi Cached Shadows for URP renders additional-light shadows over several frames, but it was tested only up to 2022.3 ([Asset Store](https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936)).

### What engines do

- **Unreal (cached shadow maps for movable lights).** Static casters are cached per light, and only movable casters are redrawn. Three point lights went from 14.89 to 0.9 ms ([UE docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)). Two settings cap how many point and spot caches may update per frame: `r.Shadow.MaxNumPointShadowCacheUpdatesPerFrame` and `...Spot...`. They apply to updates caused by **resolution changes**, default to unlimited, and are set to 1 on mobile Vulkan ([cvar wiki, UE 5.4 source excerpts](https://indxzero.github.io/ue544cvarwiki/articles/r.shadow.maxnumpointshadowcacheupdatesperframe)). This is exactly our tier-swap case. Unreal also keeps a cache memory budget (`r.Shadow.WholeSceneShadowCacheMb`).
- **Unreal VSM.** It keeps static and dynamic page caches and limits distant-light updates per frame (`r.Shadow.Virtual.MaxDistantUpdatePerFrame`) ([VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)).
- **Godot 4.** One positional atlas is split into quadrants. The light size on screen and the distance pick a slot size. Each frame a light is re-rendered only "if any object affecting the shadow map has changed", otherwise "nothing is done". Shadows can fade out before the light (`distance_fade_shadow`) ([Godot lights and shadows](https://docs.godotengine.org/it/4.5/_sources/tutorials/3d/lights_and_shadows.rst.txt)).
- **DOOM 2016.** One 8k atlas holds all lights. A light over static geometry keeps its tile, and dynamic meshes are drawn over a copy of it (already in the prior report).
- **Unity's own advice.** Split heavy work over frames: "By doing 1/n of the work every frame… performance that is more stable" (e-book p. 38). Avoid shadowed point lights (p. 70). Time-slice reflection probes (p. 68). Read `Gfx.WaitForPresentOnGfxThread` and `Gfx.WaitForCommands` to tell GPU-bound from CPU-bound frames (p. 18). makaka.org and unity.com's configuration guide say nothing on shadows. makaka only says spikes come from "difficult operations performed during a single frame" ([makaka](https://makaka.org/unity-tutorials/optimization); [Unity PCA](https://unity.com/how-to/project-configuration-and-assets)).

## 3. Budget order without pops and churn

These techniques recur across the sources:

1. **Hysteresis on rank.** A lamp keeps its place (in the budget, sharp tier) until a challenger is clearly better, for example 25% nearer or 1.5 m. It also keeps it for a minimum time of 0.5–1 s. This is the standard fix for the "flip-flop at the boundary" that Godot's quadrant switching shows ([Godot forum](https://forum.godotengine.org/t/omnilight3ds-with-very-pixel-y-shadows/130977)).
2. **Rank by contribution, not distance alone.** Godot uses size on screen. Ours: the room the camera stands in first, rooms seen through openings next, unseen rooms never. Hysteresis must also cover the "room changed" step.
3. **Fade, do not switch.** Fade the light's intensity or shadow strength in and out over 0.2–0.4 s. Unity's `DynamicLightController` sample does this, and Godot fades shadows before the light. This hides a frame or two of missing cache. Shadow strength 0 makes URP skip the slice, so the fade must start above 0 to keep the slice. This is an untested detail.
4. **Keep tiles across changes.** HDRP keeps a light's place when it is disabled. Unreal keeps the old-resolution cache until its update budget allows a redraw. For us this means keying entries by (lamp, face, size) and evicting by least-recently-used. Swapping 512 ↔ 1024 and back then costs nothing after the first time. The 8192² cache fits 64 faces of 1024 plus many of 512.
5. **Update budget per frame.** Allow at most N faces (or N draws or triangles) redrawn per frame, nearest and visible first. A face without a valid tile must not leak light. Until it is cached, its lamp gets layer 20 back in its culling mask, so URP draws its static shadows live as before the cache. Show it with the old cost for a few frames, then switch to the tile.
6. **Prewarm.** Lamps just below the budget line, or in rooms next to the camera's room, are cached in spare frames before they enter. Room probes already do this ("one picture at a time").

## Ranked recommendations

| # | Change | Effort | Expected gain | Risk |
|---|---|---|---|---|
| 1 | **Measure the burst:** run `cacheredraw`, and run `spikes` with the cache on under `GFXJOBS=legacy` and `off`. Log `FrameEvents` beside each hitch. Add a sampler around Execute's caster loop | Hours | Tells which of causes 1–3 dominates; decides whether #4 is needed | None |
| 2 | **Hysteresis in `LightBudget`:** distance margin plus minimum hold for "in", "sharp" and the camera-room boost; sharp tier changes at most once per second per lamp | Hours | Removes most redraw triggers (about one burst per room crossing today); also fewer URP renderer-list and graph changes | Slightly later sharpening when entering a room |
| 3 | **Cache tiles keyed by (lamp, face, size), evicted by LRU;** keep a lamp's tiles when it leaves the budget | Hours | Tier swaps and re-entries become free after the first time | Atlas fills sooner; the LRU already exists |
| 4 | **Redraw budget per frame** (for example 2–4 faces or about 300 draws, nearest and visible first). A lamp whose faces are not all valid uses URP's live static shadows (layer 20 back in its mask) until its tiles are done | 1 day | Turns a 30-face burst into 8–15 frames of +1 ms; Unreal's `MaxNum…CacheUpdatesPerFrame` | One mask switch per lamp; test with the screenshot diff that no frame leaks light |
| 5 | **Stable render graph and cheaper Execute:** always record the pass; no early return. Build each face's caster list once when its tile is drawn; refresh it on `ShadowCache.Touch` only. No `GetComponent` or `bounds` per frame. Match URP's slope bias (`GetSlopeScaleDepthBias`) and set `_ZClip` | 1 day | Avoids render-graph recompiles (8 ms spikes seen) and about 100k native calls per burst; fixes a bias mismatch | Low |
| 6 | **Fade lamps and shadows in and out** (P32) over 0.3 s; lamps of unseen rooms get no budget | 1 day | No visible pop while #4 fills tiles | Strength 0 skips the slice: fade from a small value |
| 7 | **Prewarm** tiles for lamps ranked just below the budget and for neighbouring rooms, inside the per-frame budget | 1 day after #4 | Lamps enter already cached | Uses atlas space |
| 8 | **Fewer draws per tile:** at-rest doors and drawers merged per room into the shadow mesh, rebuilt when one moves (Mesh API, off the frame) | 2–3 days | 2,325 at-rest casters become about 1 draw per room per face | Rebuild cost when a door moves; use `Touch` per room |
| 9 | Fix gameplay spikes seen in the same run (`Instantiate` 78 ms, `GameObject.Activate` and `CanvasUpdate` 12–21 ms) | Separate task | Most of the >100 ms frames | — |
| 10 | Watch Unity: `URP_SHADOW_CACHING` (main light first) and the roadmap item; file a bug with a repro if #1 shows the graphics-jobs stall only on 7000.0 | — | — | — |

Rejected: waiting for native URP local-light caching (not in 17.7, and the scaffold targets the main light); GPU Resident Drawer for shadows (measured slower, P30); moving to HDRP (prior report).

## Sources

- Local URP 17.7.0 source: `Library/PackageCache/com.unity.render-pipelines.universal@4bf4c16e9011/Runtime/Passes/{AdditionalLightsShadowCasterPass,ShadowPassGroup,AdditionalLightsShadowAtlasLayout}.cs`, `ShadowUtils.cs`, `UniversalRenderPipeline.cs:1294`, `Debug/ShadowCachingDebugState.cs`, `CHANGELOG.md`; compared with 17.6.0 in `Untitled-stels-game/Library/PackageCache/...@8457e85b8184`.
- Project: `Assets/_Game/Scripts/Level/{ShadowCacheFeature,ShadowCache,LightBudget}.cs`, `Logs/spikes4–6.out`.
- Unity 6 optimization e-book, pp. 18, 38, 68, 70, 96.
- [HDRP shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html) · [URP shadow caching roadmap](https://activation.unity3d.com/roadmap/2152-shadow-maps-caching) · [Corgi Cached Shadows](https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936)
- [UE dynamic lights / cached shadows](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights) · [r.Shadow.MaxNumPointShadowCacheUpdatesPerFrame](https://indxzero.github.io/ue544cvarwiki/articles/r.shadow.maxnumpointshadowcacheupdatesperframe) · [UE VSM](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)
- [Godot lights and shadows](https://docs.godotengine.org/it/4.5/_sources/tutorials/3d/lights_and_shadows.rst.txt) · [Godot quadrant switching thread](https://forum.godotengine.org/t/omnilight3ds-with-very-pixel-y-shadows/130977)
- [CommandBuffer.DrawMesh vs SRP Batcher](https://discussions.unity.com/t/how-to-get-srp-batching-performance-while-using-command-buffer-drawmesh/859398) · [Graphics jobs constant buffer issue](https://issuetracker.unity.com/issues/16979/constant-buffer-is-not-properly-updated-for-the-depth-pass-when-rendering-a-custom-mesh-with-graphics-jobs) · [Unity alpha releases](https://unity.com/cn/releases/editor/alpha) · [Mesh LOD shadow request](https://discussions.unity.com/t/mesh-lod-please-add-a-shadows-only-level-for-great-performance-gains/1558879)
- [makaka.org optimization](https://makaka.org/unity-tutorials/optimization) · [Unity project configuration](https://unity.com/how-to/project-configuration-and-assets)
