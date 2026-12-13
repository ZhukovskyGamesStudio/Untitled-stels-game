# Unity 6.x URP: levers for cheap many-light shadows and draw submission

Scope: URP 17.x in Unity 6.0–6.6 (Forward+). Source code citations point at the `6000.6/staging` branch of
Unity-Technologies/Graphics (the branch matching Unity 6.6) unless stated otherwise. Things that apply only to HDRP or
older URP are marked.

Source code links used below (branch 6000.6/staging):
- AdditionalLightsShadowCasterPass.cs — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs
- ShadowUtils.cs — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowUtils.cs
- ShadowCulling.cs — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowCulling.cs
- UniversalRenderPipelineAsset.cs — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs
- UniversalShadowData.cs — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/FrameData/UniversalShadowData.cs
- Shadows.hlsl — https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl
- GPU Resident Drawer (core) — https://github.com/Unity-Technologies/Graphics/tree/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven

## 1. URP additional-light shadows: atlas, tiers, limits, point-light cost, caching, per-light culling

### Takeaway
URP renders all spot/point shadows every frame into one shared atlas; each spot is 1 slice and each point light is 6
slices (6 separate culls + draw lists). There is no shadow update mode / caching for desktop URP in any Unity 6.x
release: the only "cached shadow map" code path in URP is for XR Quad Views, and the Static Shadow Caster flag does
nothing in URP. The real CPU levers are: fewer shadowed lights (especially point lights), fewer casters per light
(shadow-casting mode, layers, smaller light range), and cheaper submission (GRD/BRG).

### Cited Findings
- All spot and point light real-time shadows share one common shadow atlas; directional has a separate one. Example: 4 spots + 1 point at 256² need 10 maps, which a 512² atlas (4 maps) can't hold, so a 1024² atlas (16 maps) is needed — [Unity 6.2 Manual: Shadow resolution in URP](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/shadow-resolution-urp.html)
- Slice count per light is hard-coded: `GetPunctualLightShadowSlicesCount`: Spot → 1, Point → 6 — [ShadowUtils.cs, 6000.6](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowUtils.cs)
- Each point-light face gets its own `cullResults.ComputePointShadowMatricesAndCullingPrimitives(..., cubemapFace, fovBias, ...)` (spot: `ComputeSpotShadowMatricesAndCullingPrimitives`), i.e. its own culling split and draw list. A resolution-dependent FOV bias (e.g. 43° at ≤16 px down to 0.25° at 2048 px) widens each face's frustum to hide seams, so faces overlap — [ShadowUtils.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowUtils.cs); [AdditionalLightsShadowCasterPass.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)
- Unity's own guidance: "Point light shadows render six directions", costing about as much as six spot lights; disable distant/unneeded lights with `Light.enabled` and fade intensity; in mostly static areas use cookies instead of real-time shadows; use Shadows Only simplified meshes; turn off Cast Shadows where not needed — [Unity 6.4 Manual: Shadows optimization](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)
- Atlas resolution setting `m_AdditionalLightsShadowmapResolution` defaults to 2048; enum goes up to 8192 (8192 added in URP 17 / Unity 6.0) — [UniversalRenderPipelineAsset.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs); [URP 17 What's new](https://docs.unity.com/en-us/engine/current/manual/render-pipelines/universal-render-pipeline/urp-whats-new)
- Per-light resolution tiers: Low/Medium/High defaults 256/512/1024 px (asset fields `additionalLightsShadowResolutionTierLow/Medium/High`); a light picks tier 0/1/2 (or a custom resolution) on `UniversalAdditionalLightData` — [UniversalRenderPipelineAsset.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs)
- Shadow distance default 50 m (`m_ShadowDistance = 50.0f`) — [UniversalRenderPipelineAsset.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs)
- No hard cap on number of shadowed lights; the limit is atlas slices and `maxVisibleAdditionalLights`. When requests don't fit, URP first scales all slice resolutions down (`shadowSlicesScaleFactor`, logs a warning once) and skips lights with no room (`!atlasLayout.HasSpaceForLight`); lights with ~0 shadow strength or no casters (`GetShadowCasterBounds` false) are skipped; no valid casters → pass goes `Empty` — [AdditionalLightsShadowCasterPass.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)
- Soft shadow quality: Low = 4 PCF taps, Medium (default) = 5×5 tent (9 taps), High = 7×7 tent (16 taps); settable per light ("Use Pipeline Settings"/Low/Medium/High). This is GPU cost, not CPU — [UniversalRenderPipelineAsset.cs `SoftShadowQuality` enum](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs); [Shadows.hlsl](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl); [Unity Manual: Light component](https://docs.unity.com/en-us/engine/current/manual/lighting-overview/lighting/light-component)
- Per-light shadow near plane (0.1–10, default 0.2, clamped to ≤1% of Range) and per-light custom depth/normal bias exist on the URP Light. "Custom Shadow Layers" (separate layer for shadows) is available only for Mixed/Baked lights — [Unity Manual: Light component](https://docs.unity.com/en-us/engine/current/manual/lighting-overview/lighting/light-component)
- Caster culling per light goes through the native `context.CullShadowCasters(cullResults, ShadowCastersCullingInfos)` with one `ShadowSplitData` per slice (up to 6 per point light) and `LightShadowCasterCullingInfo` per light — [ShadowCulling.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowCulling.cs)
- Light Culling Mask applies to shadow casters; a bug where it was ignored for shadow casters with GPU Resident Drawer was fixed in 6000.0.35f1 — [Unity Issue Tracker: shadows not cast when Light CullingMask and layer don't match](https://issuetracker.unity.com/issues/9149/shadows-are-not-cast-when-the-lights-cullingmask-and-the-gameobjects-layer-do-not-match)
- Caching: URP frame data has `useCachedShadowMap` / `supportShadowMapCaching`, but the code comments and `#if ENABLE_VR && ENABLE_XR_MODULE` guard show it is only for XR Quad Views ("reuse the shadow map rendered in the previous XR pass"). On master (post-6.6) it is set only when `xrLayoutType == TwoPassQuadViews` — [UniversalShadowData.cs 6000.6](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/FrameData/UniversalShadowData.cs); [UniversalRenderPipeline.cs master](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Runtime/UniversalRenderPipeline.cs)
- Issue UUM-59785 "Static Shadow Caster (from HDRP) flag does nothing": in URP the flag has no effect, works only in custom SRPs, "URP did not support cached shadow maps"; closed Won't Fix; affected versions listed include 6.1.X and 6.2.X — [Unity Issue Tracker UUM-59785](https://issuetracker.unity.com/issues/16654/static-shadow-caster-from-hdrp-flag-does-nothing)
- Unity's public roadmap had a "Shadow Maps Caching" item for URP (update light shadow maps only when needed, modeled on HDRP Shadow Update Mode / mixed cached shadows); the roadmap URL now returns 404, status unknown — [roadmap item (404 at time of research)](https://activation.unity3d.com/roadmap/2152-shadow-maps-caching), described in search snippet only
- HDRP only (for comparison): Light Shadow Update Mode Every Frame / On Enable / On Demand (`RequestShadowMapRendering()`), separate cached atlases for point/area lights, movement thresholds, `preserveCachedShadow`; "Mixed cached shadow maps" (static casters cached, dynamic casters rendered every frame) via the Static Shadow Caster flag — [HDRP 17.1 Shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/shadow-update-mode.html); [Graphics PR #1559 Mixed cached shadow maps](https://github.com/Unity-Technologies/Graphics/pull/1559)
- Recent URP master commits (Aug–Nov 2026, i.e. after 6.6 branch-off) are a "Shadow Improvement" series: ShadowPassGroup (#1), slope-scale bias (#2), receiver-side normal bias (#3), hardware depth clamp (#4), 16/32-bit shadow map precision (#6), plus PCSS soft shadows for additional lights — none is caching — GitHub commit history of AdditionalLightsShadowCasterPass.cs (via `gh api repos/Unity-Technologies/Graphics/commits?path=...`) — [commit log](https://github.com/Unity-Technologies/Graphics/commits/master/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)

### Inferences
- With 10–30 shadowed lamps, if several are point lights the culling+draw work multiplies by 6 per lamp; converting ceiling lamps to downward spot lights (1 slice, one cull) is likely the single biggest built-in CPU lever; a 120°+ spot covers what a hanging lamp lights in most rooms.
- AdditionalLightsShadow ~2.7 ms is mostly per-slice culling + draw-list building; it scales with (slices × casters inside each frustum). Short light ranges (tighter frusta), Cast Shadows Off on small props, and shadow-only proxy meshes for complex furniture cut it directly.
- Because Unity 6.6 URP has no shadow cache, any caching must be custom (render feature) or third-party.

### Gaps
- No official statement of a maximum count of shadowed additional lights in Forward+ beyond `maxVisibleAdditionalLights` (desktop Forward+ default 256 visible lights; I did not re-verify this number in 6.6 source).
- Current status of the URP shadow-caching roadmap item could not be checked (page 404).

## 2. GPU Resident Drawer (BRG) in URP 6: requirements, exclusions, shadows, gains, GPU occlusion

### Takeaway
GRD (Unity 6.0+) draws eligible MeshRenderers through BatchRendererGroup instanced draws for camera AND shadow views,
so it does cut shadow-caster submission CPU; it also does small-mesh culling per shadow split. But renderers that use
MaterialPropertyBlocks are excluded (fall back to normal SRP path), and GPU occlusion culling is only for camera
views. Gains are scene-dependent; Unity claims "up to 50%" CPU frame-time reduction for GameObject rendering.

### Cited Findings
- Requirements: Forward+ (or Deferred+ in later versions) rendering path; compute-capable API (not GLES); MeshRenderer components; BatchRendererGroup Variants = Keep All in shader stripping; SRP Batcher enabled; GPU Resident Drawer = Instanced Drawing. Otherwise objects draw without GPU instancing. Build times grow because all BRG variants are compiled — [Unity 6.2 Manual: GPU Resident Drawer](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/gpu-resident-drawer.html)
- Per-object compatibility: MeshRenderer; Light Probes not "Use Proxy Volume"; static GI only (no realtime GI); shader supports DOTS instancing; must not move between cameras; "doesn't use the MaterialPropertyBlock API"; no per-instance callbacks like `OnRenderObject`. Exclude with "Disallow GPU Driven Rendering" component (optionally recursive) — [Unity Manual: Make objects compatible with GPU rendering](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/make-object-compatible-gpu-rendering.html)
- Performance: improves CPU, slightly increases GPU; can increase overdraw (use Depth Priming Auto/Forced in Forward+); best when many objects share mesh + material shader variant; disable static batching; draws show as "Hybrid Batch Group" in Frame Debugger — [Unity 6.6 Manual: GPU Resident Drawer performance](https://docs.unity.com/en-us/engine/current/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer-performance)
- Unity Graphics team forum post: "up to 50% CPU frame-time reduction for GameObject rendering of complex scenes" (best case) — [Unity Discussions: Boost rendering performance…](https://discussions.unity.com/t/boost-rendering-performance-and-achieve-more-engaging-visuals/1529800) (figure taken from search snippet; page not fetched)
- User reports of no gain/regression: Medieval demo RD on 6.1 ms CPU vs 5.8 off, FPS 120 vs 125; another user 150 → 120 FPS on five copied high-poly models. Unity staff (oliverschnabel): test in builds; gains depend on device/view; the demo toggle also enables GPU occlusion which needs an extra visibility buffer — [Unity Discussions: Resident Drawer performance](https://discussions.unity.com/t/resident-drawer-performance/1554861)
- Shadows: GRD's `InstanceCuller` handles `BatchCullingViewType.Light` (shadow views): skips `ShadowCastingMode.Off` renderers for light views, skips `ShadowsOnly` for camera views, has `staticShadowCaster` in its batch key, honors `CullLightmappedShadowCasters`, and does per-split small-mesh culling for shadows (`shadowSmallMeshScreenPercentages`, applied only to renderers without LODGroup) — [InstanceCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceCuller.cs); [GPUResidentContext.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/GPUResidentContext.cs)
- GRD tracks LODGroups itself (`LODGroupDataSystem`, dithering cross-fade support flag) — [GPUResidentDrawer.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/GPUResidentDrawer.cs)
- GPU occlusion culling: requires GRD + "GPU Occlusion" on the Universal Renderer; bounding-sphere tests against current+previous frame depth; best with shared meshes, heavy occlusion, small screen radius; may increase rendering time otherwise. The page does not mention shadows — [Unity 6.6 Manual: GPU occlusion culling](https://docs.unity.com/en-us/engine/current/manual/analysis/graphics-performance-profiling/in-urp/gpu-culling)
- `InstanceOcclusionCuller.cs` (6.6) contains no light/shadow-view handling; occlusion is driven from camera depth pyramids — [InstanceOcclusionCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceOcclusionCuller.cs)
- Known GRD issue: `Light.shadowMatrixOverride` ignored with GRD (open) — [Unity Issue Tracker](https://issuetracker.unity.com/issues/21504/lightshadowmatrixoverride-is-ignored-when-using-gpu-resident-drawer)

### Inferences
- Shadow casters do NOT get GPU occlusion culling in URP 6.6 (camera-only), but they do get BRG instanced submission and per-split frustum/small-mesh culling in Burst jobs — that addresses exactly the RenderLoop.ScheduleDraw / AdditionalLightsShadow CPU cost.
- The project's per-material MaterialPropertyBlocks (texture-array slice index) disqualify those renderers from both GRD and the SRP Batcher. Moving the slice index into the material (one material per slice, or a per-instance value via a DOTS-instanced property / vertex data / UV channel) is a prerequisite to gaining from GRD.
- Run-time combined meshes reduce instancing opportunity (unique meshes), so GRD gains on merged furniture will be from cheaper per-draw submission and culling rather than instancing; the trade-off between merging and GRD instancing should be measured.
- GRD skips SkinnedMeshRenderers (only MeshRenderer is listed as supported); robots/players with skinning stay on the classic path.

### Gaps
- No Unity-published measurement specifically isolating shadow-pass CPU gains with GRD.
- Not verified whether `ShadowsOnly` proxy renderers combined with GRD have any special-case cost.

## 3. Render Graph / ScriptableRendererFeature for a persistent static shadow atlas

### Takeaway
Technically feasible but entirely custom in 6.6: URP's shading reads shadows from global shader resources
(`_AdditionalLightsShadowmapTexture`, `_AdditionalLightsWorldToShadow`, `_AdditionalShadowParams`, or their SSBO
variants), so a renderer feature can render static casters once into a persistent imported RTHandle, copy it into the
frame's atlas (or rebind the globals), then draw dynamic casters on top. No official sample exists; one commercial asset
(Corgi Cached Shadows) does a version of this but "all or nothing" (no static+dynamic mix as of 2024).

### Cited Findings
- URP shader globals for additional-light shadows: `TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture)`, `_AdditionalShadowParams[MAX_VISIBLE_LIGHTS]` (strength, soft, light type, first slice index), `_AdditionalLightsWorldToShadow[...]` per slice, with `_SSBO` StructuredBuffer variants; sampling in `AdditionalLightRealtimeShadow(...)` — [Shadows.hlsl 6000.6](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl)
- URP's pass already supports a persistent imported RTHandle atlas and a `ReuseCachedAtlas` mode that "only re-broadcasts globals" — but it is enabled only for XR Quad Views (see section 1) — [AdditionalLightsShadowCasterPass.cs master](https://github.com/Unity-Technologies/Graphics/blob/master/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)
- Shadow draw lists are built with `ShadowDrawingSettings(cullResults, visibleLightIndex)` + `renderGraph.CreateShadowRendererList`; slice rendering via `ShadowUtils.RenderShadowSlice` — [AdditionalLightsShadowCasterPass.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)
- Render Graph (Unity 6.0, URP 17) allocates only used resources, has a viewer; Camera history API gives custom passes per-camera previous-frame textures — [URP 17 What's new](https://docs.unity.com/en-us/engine/current/manual/render-pipelines/universal-render-pipeline/urp-whats-new)
- Corgi Cached Shadows for URP (Wandering Corgi / funkyCoty): render feature; v1.2.0 (Feb 2024) added cached additional-light shadows and multi-frame rendering of them; author: shadow-drawing CPU cost "nearly 0" on non-update frames; July 2024: mixing static and dynamic casters "not currently possible… all or nothing", suggests blob shadows for dynamic objects — [Unity Discussions thread](https://discussions.unity.com/t/released-corgi-cached-shadows-for-urp-bake-your-real-time-shadows-for-mobile-games/914013)
- Corgi Asset Store listing: v2.2.1 (16 Dec 2025), €64.40, URP only, listed compatible with 6000.2.10f1, 6000.1.13f1, 2022.3, 2021.3; tags include "rendergraph" — [Asset Store](https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936)
- Open source: LogicalError/CachedShadowMaps and aivclab/CachedShadowMaps — described as caching shadow maps for Unity's Built-in lighting, not URP — [LogicalError/CachedShadowMaps](https://github.com/LogicalError/CachedShadowMaps); [aivclab fork](https://github.com/aivclab/CachedShadowMaps)
- A forum thread (Unity 6) reports a bug accessing additional light shadow data in custom shaders — [Unity Discussions](https://discussions.unity.com/t/access-to-additional-light-shadow-data-in-custom-shader/1622805/2) (search snippet only)

### Inferences
- Practical custom design for 6.6: keep URP's pass for dynamic casters only (put static geometry on a layer excluded from lights' shadow culling mask — but culling mask also affects lighting, so a dedicated renderer layer/rendering-layer filter in a custom pass is cleaner), render static casters per lamp into a persistent atlas once (lamps don't move, buildings are static after generation), and in a pass after URP's shadow pass, either min-composite static depth into the frame atlas (cheap full-screen/tiles copy with `min` depth) or bind a second texture and modify the Lit shader's shadow sampling. Compositing into the existing atlas avoids touching shaders but requires that the atlas layout (slice rects) is stable frame-to-frame — URP re-packs slices when the visible light set changes, so the custom feature would need to own the layout or recompute per layout change.
- Because URP's dynamic pass still culls/sorts all casters unless they're filtered out, the CPU win only appears if static casters are excluded from URP's per-frame shadow culling.

### Gaps
- No public GitHub repo found implementing static+dynamic cached shadows for URP 17 / Render Graph.
- Corgi's internals (whether it supports point lights and how it binds into URP's sampling) are undocumented publicly.

## 4. ShadowCastingMode, shadow proxies, Mesh LOD and LOD for shadows

### Takeaway
ShadowCastingMode Off / On / TwoSided / ShadowsOnly are fully respected by URP and GRD; ShadowsOnly proxies are Unity's
own recommended trick. Unity 6.2 Mesh LOD has no shadow-specific LOD or shadow LOD bias; users have requested it.

### Cited Findings
- Unity recommendation: "Use a simplified mesh with Shadows Only enabled to cast cheap shadows from a complex mesh. Turn off Cast Shadows on the original mesh." — [Unity 6.4 Manual: Shadows optimization](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)
- GRD culler: ShadowsOnly renderers excluded from camera views; Off renderers excluded from light views — [InstanceCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceCuller.cs)
- Mesh LOD released in Unity 6.2 alpha 8: all LODs inside one Mesh, selection by `Mesh.lodSelectionCurve` on screen size, adjustable per renderer; cross-fade for Mesh LOD only with GRD enabled; not with Entities Graphics; triangle topology only; some systems "always select LOD0" (list not captured) — [Unity Discussions: Mesh LOD 2025](https://discussions.unity.com/t/mesh-lod-2025/1620503)
- Feature request for a shadows-only LOD level (Nov 2024); a user wrote (Oct 2025) "the new LOD system is incompatible with a shadow LOD"; no Unity staff reply — [Unity Discussions: MESH LOD – shadows-only level](https://discussions.unity.com/t/mesh-lod-please-add-a-shadows-only-level-for-great-performance-gains/1558879)
- GRD skips small-mesh culling in shadow views for renderers that have a LODGroup (uses LOD selection instead) — [InstanceCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceCuller.cs)

### Inferences
- In shadow views the LOD is chosen from the main camera's distance (no separate shadow bias), so a near-camera lamp renders near objects at LOD0 into the shadow map. A manual ShadowsOnly low-poly proxy per furniture family (with the visual mesh set to Cast Shadows Off) is the reliable way to reduce shadow triangles (15M tris).
- LODGroup cross-fade (dither) costs an extra shader variant and draws both LODs during transitions; for indoor short-range views probably not worth it.

### Gaps
- Whether Mesh LOD selection applies to shadow caster passes at all (or always LOD0) was not confirmed from official docs.

## 5. SRP Batcher vs GPU instancing vs BRG; static batching

### Takeaway
SRP Batcher lowers per-draw CPU cost but not draw count and refuses MaterialPropertyBlock renderers; BRG/GRD issues
instanced draws from Burst culling; static batching combines meshes but Unity tells you to turn it off with GRD.

### Cited Findings
- SRP Batcher GameObject requirements: mesh or skinned mesh, not a particle; "The GameObject mustn't use MaterialPropertyBlocks"; shader must use `UnityPerDraw` and `UnityPerMaterial` cbuffers — [Unity 6.4 Manual: SRP Batcher materials](https://docs.unity3d.com/6000.4/Documentation/Manual/SRPBatcher-Materials.html)
- SRP batches group by shader variant; "use as few shader variants as possible"; any number of materials of the same shader is fine — [Unity 6.4 Manual: SRP Batcher](https://docs.unity3d.com/6000.4/Documentation/Manual/SRPBatcher.html)
- Shadow-pass batches break more than opaque ones (different shadow-caster keywords/properties); issue where draws batch in opaque pass but not in shadow pass when SkinnedMeshRenderers interleave — [Unity Discussions: SRP Batcher and Shadows](https://discussions.unity.com/t/breaking-woes-with-srp-batcher-and-shadows/825150); [Issue Tracker](https://issuetracker.unity.com/issues/11246/draw-calls-that-batch-in-opaque-pass-do-not-batch-in-shadow-pass-when-some-of-the-draw-calls-come-from-skinnedmeshrenderer-and-some-come-from-meshrenderer)
- `StaticBatchingUtility.Combine` combines children under a root at run time; children's transforms can't change afterwards — [Unity 6 Scripting API](https://docs.unity3d.com/kr/6000.0/ScriptReference/StaticBatchingUtility.Combine.html)
- GRD docs: disable Static Batching for best GRD performance — [GRD performance](https://docs.unity.com/en-us/engine/current/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/reduce-rendering-work-on-cpu/gpu-resident-drawer-performance)

### Inferences
- With ~900 SetPass calls, the MPB-using renderers are probably each breaking SRP batches; removing MPBs is the prerequisite for both SRP Batcher and GRD.
- Static batching shares one combined vertex buffer but still issues per-renderer draws (sub-mesh ranges) per culling view; it does not reduce per-light shadow culling work.

### Gaps
- No Unity 6 doc found stating how statically batched meshes interact with SRP Batcher in shadow passes.

## 6. Third-party solutions and "move to HDRP?"

### Takeaway
Only one maintained commercial URP cached-shadow asset (Corgi) was found; HDRP natively has cached/OnDemand and mixed
cached shadows, which is why HDRP is the usual answer for many static shadowed lights — at the cost of a pipeline migration.

### Cited Findings
- Corgi Cached Shadows (see section 3) — [Asset Store](https://assetstore.unity.com/packages/tools/particles-effects/corgi-cached-shadows-for-urp-246936)
- HDRP On Demand/On Enable shadow update modes and mixed cached shadow maps — [HDRP 17.1 Shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@17.1/manual/shadow-update-mode.html); [PR #1559](https://github.com/Unity-Technologies/Graphics/pull/1559)
- URP alternatives Unity itself suggests for static areas: cookies instead of realtime shadows; Shadowmask/baked (requires lightmap baking, max 4 overlapping mixed lights) — [Unity 6.4 Manual: Shadows optimization](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)

### Inferences
- Baked shadowmask is not available here (runtime-generated buildings), so URP options reduce to: fewer slices (spot instead of point), fewer casters (proxies, Cast Shadows Off, light range), cheaper submission (GRD after removing MPBs), and custom caching.

### Gaps
- No search results found for other Asset Store URP products specifically for shadow proxies or many-light shadow caching; no public post-mortems of games migrating URP → HDRP for this reason.
