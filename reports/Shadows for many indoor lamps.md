# Cache the static, draw the dynamic

The "proper way" exists, and every shipped engine uses it: **render static casters into a cached shadow map once, then each frame draw only the dynamic casters on top**. Unreal 4's own example cut Shadow Depths for three point lights from **14.89 ms to 0.9 ms** this way ([UE4 docs](https://docs.unrealengine.com/4.26/BuildingWorlds/LightingAndShadows/LightMobility/DynamicLights)). DOOM 2016, HDRP's "mixed cached shadows", UE5's Virtual Shadow Maps and the receiver-aware culling paper by Bittner et al. all follow the same pattern. **Unity 6.6 URP has no such mode, and neither does Unity 7's URP**. It re-renders every shadowed light's atlas slices every frame, the Static Shadow Caster flag does nothing in URP, and the only caching code is reserved for XR Quad Views ([UUM-59785](https://issuetracker.unity.com/issues/16654/static-shadow-caster-from-hdrp-flag-does-nothing); [Unity 7 manual](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)). Here a cache would therefore be a custom render feature, weeks of work with real risk. The cheaper path comes first, and it targets this game's actual cost: **shadow views × casters per view**.

The room lamps are **point lights, not spotlights**. Each is a 9.5 m point light with a cookie that blocks upward light, so **each renders six shadow views every frame**, including an upward face the cookie never uses. The game already hides rooms the camera cannot see (`RoomCulling`) and merges furniture per room (`PropBatches`). The remaining waste is two things: casters in *visible* rooms that a lamp's faces see through walls, and per-material draws that a shadow pass doesn't need.

The ranked plan:
1. Measure, including whether URP already skips cube faces that miss the camera.
2. Switch off lamps whose light cannot reach any room the camera sees.
3. Replace shadow casting by the visual meshes with **one single-material, shadow-only merged mesh per room**.
4. Restrict each lamp's casters to its own and adjoining rooms.
5. Re-test spot lamps or a shorter range.
6. Turn on Split Graphics Jobs on DX12.
7. Remove MaterialPropertyBlocks for the SRP Batcher and the GPU Resident Drawer.
8. Build a custom cached atlas only if 60 fps on low presets is still out of reach. It would skip the +Y face, cull faces against the camera and time-slice far lamps.

Filtering techniques (VSM, SAVSM, PCSS-style contact hardening) cost GPU time and do nothing for this CPU-bound frame.

## The project's lamps cost six views each, and the views see through walls

`AssetBuilder.Level.cs` builds `RoomLight` as a `LightType.Point` with a 9.5 m range and soft shadows. A cookie blocks all upward light, and the code comment says the point light was chosen because "precise shadows in every direction keep it inside the room".

`LightBudget.cs` caps the shadow atlas at 17.5 units: two "sharp" room lamps at 6 units each plus three at 1.5. That is **about five shadowed room lamps, so about 30 shadow views**, plus a 1-unit pool for small spots. Its own notes record that at 44 units "the shadows alone took 15–30 ms a frame". This fits URP: the slice count is hard-coded at **1 for a spot and 6 for a point**, and every point-light face gets its own culling split and draw list, with a FOV bias that makes faces overlap ([ShadowUtils.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/ShadowUtils.cs); [AdditionalLightsShadowCasterPass.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)). The Unity manual says a shadowed point light costs about six spot lights ([Shadows optimization](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)).

The game already culls a lot. `RoomCulling` sets `forceRenderingOff` on the contents of rooms the camera cannot see into, and on other storeys and far wings. A renderer switched off that way also casts no shadow; step 1 should confirm this in the Frame Debugger. `PropBatches` merges furniture into one mesh per room cell and the shell into 10 m groups. Its own notes say this was done because thousands of renderers "cost the frame far more in culling, sorting and shadow culling than their triangles do".

What is left is still large. About 7000 caster draws over about 30 views is **a couple of hundred draws per view**. Each face frustum is 9.5 m deep, so a lamp's faces draw every *visible* room within range, through the walls between them. Each merged room mesh is still several draws, one per material or per MaterialPropertyBlock slice, though a depth-only shadow pass needs only one.

The jump from about 4M triangles with the lamps off to 15–17M with them on means **11–13M triangles go to shadow passes**. They are drawn at LOD0 for each face, since URP has no shadow LOD or LOD bias ([Mesh LOD shadow-level request](https://discussions.unity.com/t/mesh-lod-please-add-a-shadows-only-level-for-great-performance-gains/1558879)). The +Y face of every room lamp is pure waste because of the cookie. Removing it would mean forking the URP package, because the six-face count is hard-coded.

## What Unity's URP offers, and what it lacks

URP's levers are **fewer views, fewer casters per view, or cheaper submission**:
- per-light resolution tiers (256/512/1024);
- an atlas up to 8192²;
- per-light soft-shadow quality (4 taps on Low, 16 on High);
- a per-light near plane and bias;
- `ShadowCastingMode` Off/On/TwoSided/ShadowsOnly, which URP and the GPU Resident Drawer both respect ([UniversalRenderPipelineAsset.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.universal/Runtime/Data/UniversalRenderPipelineAsset.cs); [InstanceCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceCuller.cs)).

The **light Culling Mask filters shadow casters** as well as lit receivers ([Issue Tracker](https://issuetracker.unity.com/issues/9149/shadows-are-not-cast-when-the-lights-cullingmask-and-the-gameobjects-layer-do-not-match)). Unity's manual recommends the proxy trick: "Use a simplified mesh with Shadows Only enabled… Turn off Cast Shadows on the original mesh" ([Shadows optimization](https://docs.unity3d.com/6000.4/Documentation/Manual/shadows-optimization.html)).

URP lacks five things:
1. **Caching or update modes.** HDRP has Every Frame, On Enable and On Demand plus mixed static and dynamic caches ([HDRP shadow update mode](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/shadow-update-mode.html)).
2. **GPU occlusion culling for shadow views.** The GPU Resident Drawer's occluder works only from camera depth ([InstanceOcclusionCuller.cs](https://github.com/Unity-Technologies/Graphics/blob/6000.6/staging/Packages/com.unity.render-pipelines.core/Runtime/GPUDriven/InstanceOcclusionCuller.cs)).
3. **Shadow LOD.**
4. **Any way to drop chosen cube faces.**
5. **Any time-slicing**: every visible shadowed light's slices are rendered every frame.

The URP commits after 6.6 improve bias, precision and PCSS, and none of them adds caching. The "Shadow Maps Caching" roadmap item now returns a 404 ([commit log](https://github.com/Unity-Technologies/Graphics/commits/master/Packages/com.unity.render-pipelines.universal/Runtime/Passes/AdditionalLightsShadowCasterPass.cs)). The **Unity 7 URP shadow-optimization page** matches the 6.4 page section for section. Its only run-time control is toggling shadowed lights with `Light.enabled` by distance and **fading `intensity` to hide the pop** (`DynamicLightController.cs` in the Universal 3D sample) ([Unity 7 manual](https://docs.unity.com/en-us/engine/7000.0/manual/lighting-overview/lighting/shadows-in-urp/shadows-optimization)).

Whether URP's native culling already skips a point-light face whose frustum misses the camera frustum is **unknown**. It does cull casters per face, but nothing found says it drops whole faces. That gap matters for the research below.

The **GPU Resident Drawer** reaches shadow views with instanced BatchRendererGroup draws and per-split small-mesh culling in Burst jobs. However, it **excludes renderers that use MaterialPropertyBlocks**, and it skips skinned meshes ([Make objects compatible](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/make-object-compatible-gpu-rendering.html)). The SRP Batcher refuses MPB renderers too ([SRP Batcher materials](https://docs.unity3d.com/6000.4/Documentation/Manual/SRPBatcher-Materials.html)). That makes the texture-array-slice MPBs the likely cause of the roughly 900 SetPass calls. Unity claims GRD cuts CPU time by "up to 50%", but users report anywhere from no gain to regressions ([Resident Drawer performance](https://discussions.unity.com/t/resident-drawer-performance/1554861)).

The user's optimization sources add little on shadows. The **Unity 6 e-book** says to:
- disable Cast Shadows "whenever possible" to cut draw calls;
- avoid shadowed point lights;
- use cookies or fake shadows;
- use light layers;
- enable **Split Graphics Jobs** on DX12/Vulkan.

Its central lighting advice is to bake, which cannot apply here ([Unity 6 e-book, pp. 67–71, 96](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)). **makaka.org** and **Unity's project-configuration guide** say nothing on shadows ([makaka](https://makaka.org/unity-tutorials/optimization); [Unity PCA](https://unity.com/how-to/project-configuration-and-assets)). The **high-end graphics guide** repeats the same advice: light layers, spots instead of shadowed points, cookies, and faking a light in a shader ([High-end graphics guide](https://unity.com/how-to/performance-optimization-high-end-graphics)). None of them covers the atlas, caster culling or caching. One cheap lever from the e-book is unused here: `ProjectSettings.asset` has **Graphics Jobs off for Windows**, with **Direct3D11 ahead of DX12**.

## What engines and papers do, and which parts transfer

### Caching static depth is the shipped answer

**DOOM 2016** keeps all shadowed lights in one 8k atlas. A light that shadows only static geometry keeps its tile untouched. When a monster walks under it, the cached static depth is composited and only the dynamic meshes are redrawn ([Courrèges](https://www.adriancourreges.com/blog/2016/09/09/doom-2016-graphics-study)). **HDRP mixed cached shadows** blit the cached map into the dynamic atlas, then draw the dynamic casters ([HDRP shadows](https://docs.unity3d.com/Packages/com.unity.render-pipelines.high-definition@16.0/manual/Shadows-in-HDRP.html)). **UE5 VSM** keeps separate static and dynamic page caches ([Epic VSM docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/virtual-shadow-maps-in-unreal-engine)).

Bittner, Mattausch, Silvennoinen and Wimmer describe the research version. When a shadow map is statically focused, they rebuild only the region that moving objects cover, at their old and new positions. With a static 4K² map this came **close to the cost of rendering with no shadows at all** ([Bittner et al., Shadow Caster Culling](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)). Fixed room lamps over static furniture are exactly that case.

### Culling decides the cost of cube maps

The omnidirectional-shadow survey by Navrátil, Kobrtek and Zemčík (read through Kobrtek's thesis chapter) tested two kinds of culling:
- **Per-face caster culling** with bounding spheres.
- **Camera-aware face culling.** Each cube face's frustum is tested against the camera frustum on the CPU, and a face that cannot contribute to the view is not rendered.

Face culling **saved up to 83%**: often only one face was needed and rarely all six. Fully culled cube maps ran at **about 20% of the naive frame time**: 127.5 fps against 19.1 fps in the 3M-vertex scene ([Kobrtek thesis, Ch. 4](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)).

That was a single light on 2012 hardware, measured in fps rather than CPU submission time, so it gives a direction rather than a number for this game. Indoors, the lamp in the player's own room needs most faces. A lamp seen through a doorway may need only one or two. **No point-light test exists in URP terms**, and step 1 must check whether URP already drops faces that miss the camera.

**Receiver-aware caster culling** goes further. The camera's visible receivers form a mask in light space, and a caster is drawn only if its projected bounds touch the mask. Bittner et al. measured **3–10× on city scenes and 1.5–2× in a Left 4 Dead 2 scene**, for example Vienna at 21.6 ms → 2.9 ms ([Bittner et al.](https://arisilvennoinen.github.io/Publications/Shadow_Caster_Culling_for_Efficient_Shadow_Mapping.pdf)). All of their tests used directional lights, so it is **untested on point lights**, and it needs occlusion-query plumbing URP does not expose. This game's equivalent is cheap and CPU-side: the room graph knows which rooms the camera sees and which rooms each lamp can light.

On the caster side, GPU-driven culling in Assassin's Creed Unity culled **30–80% of shadow triangles** ([Aaltonen & Haar, SIGGRAPH 2015](https://advances.realtimerendering.com/s2015/aaltonenhaar_siggraph2015_combined_final_footer_220dpi.pdf)). Screen-space contact shadows restore the small detail that shadow maps can drop ([Bend Studio](https://www.bendstudio.com/blog/inside-bend-screen-space-shadows/)); this project already has `ContactShadows`.

### Fewer projections and time-slicing come with caveats

Tetrahedron mapping (4 views) and dual-paraboloid mapping (2 views) reduce the number of views, but they are the wrong lever here.

**Dual-paraboloid** is non-linear while the rasterizer interpolates linearly. Large triangles cast wrong shadows unless the scene is finely tessellated, and there is a seam between the halves. Walls and floors made of large quads are the worst case. In the survey's heavy scene, optimized cube maps beat it, and they looked better at every resolution ([Kobrtek thesis](https://www.fit.vut.cz/study/phd-thesis-file/746/746.pdf)). Its texel density is also uneven, and about 21% of the texture goes unused ([Kosmonaut](https://kosmonautblog.wordpress.com/2017/03/25/shadow-filtering-for-pointlights/)).

**Tetrahedron mapping** has no measured comparison with cube maps in any source found. Neither projection exists in URP, so either would need a custom atlas and custom sampling in every lit shader.

**Time-slicing** means updating far lamps every 2nd to 10th frame, or cube faces round-robin. It is common advice, but moving shadows then lag. For a stealth game, where a player's or robot's shadow is information, that is acceptable only for the dynamic overlay of distant lamps. Users also reported unsatisfying results with time-sliced cached updates in Unreal and HDRP; those reports come from search summaries only. In URP it is possible only inside a custom pass. Corgi Cached Shadows renders additional-light shadows over several frames, but it cannot mix static and dynamic casters ([Unity Discussions](https://discussions.unity.com/t/released-corgi-cached-shadows-for-urp-bake-your-real-time-shadows-for-mobile-games/914013)).

### Filtering is GPU-only

Several of the techniques users recommend change how the shadow map is sampled, not how many casters are drawn, so **none of them reduces CPU render preparation**:
- **Point-light PCF in a 2D atlas**: URP already stores the six faces as 2D tiles ([Kosmonaut](https://kosmonautblog.wordpress.com/2017/03/25/shadow-filtering-for-pointlights/)).
- **Variance and summed-area variance shadow maps**: these need float depth and depth² channels and blur or table passes, and they suffer light bleeding where shadows overlap ([GPU Gems 3, ch. 8](https://developer.nvidia.com/gpugems/gpugems3/part-ii-light-and-shadows/chapter-8-summed-area-variance-shadow-maps)). Overlapping furniture shadows in rooms make that bleeding a real cost.
- **Contact-hardening PCSS variants**, roughly 16 Vogel-disk samples plus a blocker search ([gamedev.net, via search snippets](https://gamedev.net/tutorials/programming/graphics/contact-hardening-soft-shadows-made-fast-r4906)).

Their only relevance is the "smaller map, softer filter" trade on the GPU side.

### Community advice agrees

The **r/GraphicsProgramming thread** "How to optimize shadows in your rendering engine" was transcribed from the user's screenshots and not checked independently ([thread](https://www.reddit.com/r/GraphicsProgramming/comments/lf7yes/how_to_optimize_shadows_in_your_rendering_engine/)). Its author lists:
- don't render shadows every frame (every 2nd, 5th or 10th, accepting lag);
- **draw static objects' shadows once and reuse the depth**, with static lights;
- use 16-bit depth;
- use low-resolution maps softened by VSM, EVSM or PCF;
- skip casters beyond a radius from the light.

Commenters add:
- proxy geometry to cull shadows the camera cannot see;
- tetrahedron or dual-paraboloid mapping (the latter "easier but has artifacts");
- testing the camera frustum against the light frustum;
- for sun cascades, "pancaking", depth bounds and frustum punch-through.

A **Unity forum thread** reached the proxy answer. Visible meshes were set to Cast Shadows Off, and the copies were merged into one **Shadows Only** mesh, which "drastically" cut the caster count. It has three caveats:
- merging moved one user's bottleneck to the **GPU**;
- a ~1k-polygon proxy for a ~100k-polygon car gave a **self-shadowing mismatch**;
- duplicating *skinned* meshes doubles their skinning cost ([Unity forum thread](https://discussions.unity.com/raw/647550); [post 13](https://discussions.unity.com/t/optimizing-large-amount-of-shadow-casters/647550/13)).

None of these threads gives frame-time numbers.

## Ranked recommendation

The gains follow from the stated counts and the mechanisms above. **None has been measured in this project**; step 1 exists for that. Compared with the first draft, the new research moves lamp visibility up to step 2: it is the survey's frustum test applied at room granularity, and it is the cheapest change.

| # | Change | Effort | Expected gain | Risk |
|---|---|---|---|---|
| 1 | **Measure** with the Frame Debugger and Profiler: draws and triangles per shadow view and per lamp face; whether URP already skips faces that miss the camera; whether `forceRenderingOff` rooms are absent from shadow lists; why batches break | Hours | Turns every estimate below into fact; tells whether face culling needs a custom pass | None |
| 2 | **Hard lamp visibility from the room graph.** `LightBudget` today only pushes lamps of unseen rooms back in its order (`+Unseen`), and they still take budget if it is left. Instead, give a lamp no shadows and culling mask 0 unless its room is shown by `RoomCulling`, or its range reaches a shown room through an opening. Fade intensity on switching | Hours to 1 day | Typical views drop from about five shadowed point lamps (30 views) to those that can matter. Room-level camera-aware culling, the idea behind the survey's up-to-83% face saving | A lamp whose light falls through a doorway into view must stay on, so "reaches a shown room" must follow openings. Popping without the fade |
| 3 | **Single-material shadow merges per room.** Set Cast Shadows Off on the visual `PropBatches` and shell merges. `MeshBatcher` also emits one ShadowsOnly mesh per room or shell group with one plain material. Walls and boxy furniture keep their real geometry; only dense models get low-poly stand-ins. Small props are dropped and `ContactShadows` covers them | 1–3 days (`MeshBatcher` exists) | Each room becomes one draw per view instead of one per material or MPB slice. Shadow triangles fall by the proxy ratio. The MPB problem disappears from shadow passes | Self-shadowing mismatch where proxies are simplified; the frame may become GPU-bound. Doors, players and robots stay separate, and skinned meshes are never duplicated |
| 4 | **Room-scoped caster masks**: shadow merges go on a few "room-colour" layers, with neighbouring rooms in different colours. Each lamp's Culling Mask includes the visual layer, the dynamic layer, its own room, and the rooms it lights through openings | 2–3 days on top of #3 | Removes visible-but-walled-off rooms from each face: the receiver-aware idea (1.5–10× in Bittner et al., untested on point lights) done on the CPU from the room graph | Mask mistakes leak shadowless light, so test over the corpus of houses. Rendering layers are not confirmed to filter casters per light; use the Culling Mask |
| 5 | **Re-test the room lamp**: a wide downward spot (6 views become 1), or a shorter range. Also try High→Medium soft shadows on lower presets | 1 day to try | A spot cuts room-lamp views 6×; a shorter range shrinks every frustum; softness is GPU-only | Look change; texels spread thin on wide spots; `LightBudget` costs need retuning |
| 6 | **Split Graphics Jobs on DX12**, with DX12 first in the API list | Hours | Spreads the remaining submission over worker threads; no source gives a number | DX12 driver behaviour; test in builds |
| 7 | **Remove MaterialPropertyBlocks** (put the slice in the material or a DOTS-instanced property), then trial the GPU Resident Drawer | 1–2 weeks | SRP Batcher batching back (the ~900 SetPass); GRD becomes possible (up to 50% claimed, regressions reported) | Broad change; more variants and longer build times |
| 8 | **Custom cached shadow pass** as a render feature, or a patched embedded URP. Per lamp it keeps a five-face static cube (no +Y), built at house load and when a nearby door moves. Each frame it copies the static depth and draws only players, robots and doors in range. It skips faces that miss the camera and lamps whose rooms are unseen, and refreshes far lamps' dynamic overlay every 2nd–4th frame | 3–6 weeks | The industry answer. Static work drops to near zero per frame (UE4 14.89 → 0.9 ms; Bittner's incremental update came close to the no-shadow cost) | The pass must own the atlas layout and the lit shaders' shadow sampling (Forward+ light data needs a custom shadow index); a fork ties the project to a patched URP. Lagging dynamic shadows on time-sliced lamps |

Rejected options:
- **Moving to HDRP** gets native mixed cached shadows, but it means migrating `Stealth/Surface` and the whole look, a bigger job than #8.
- **Shadowmask baking** needs offline lightmaps.
- **Tetrahedron or dual-paraboloid mapping** saves views but not caster submission, and needs a custom atlas plus shader. DPSM fails on large quads.
- **VSM, SAVSM and PCSS variants** are GPU-only.
- **Unshadowed or cookie-only room lamps** break the rule that walls keep light inside a room. `LightBudget` already covers the acceptable version by switching far lamps off entirely.

## Conclusion

The project's suspicion is right: there is a proper way, and URP doesn't ship it. The research adds a sharper lesson. Even the shipped cache owes most of its speed to **not drawing what the camera cannot see**. For cube maps that means culling faces, as in the survey's 5× gain, and for casters it means culling against visible receivers, as in Bittner's 1.5–10×. This game already has the ideal tool for both in its room graph, and it already uses it for the camera. Extending it to lamps (step 2) and to each lamp's casters (step 4) is the CPU-side, URP-compatible version of the research results. The single-material shadow merges in step 3 then make each remaining view cost a handful of draws.

If steps 1–5 reach the target, the cache becomes a low-preset optimization. If they don't, everything they build (visibility per lamp, per-room shadow meshes, caster masks) is exactly the input the custom pass in step 8 needs, so none of that work is lost.
