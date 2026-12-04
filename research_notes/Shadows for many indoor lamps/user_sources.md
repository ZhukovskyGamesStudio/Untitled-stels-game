# What three user-supplied Unity optimization sources say about shadow cost and CPU render-preparation cost

Sources and short names used below:
- **EBOOK**: "Optimize your game performance for consoles and PCs in Unity (Unity 6 edition)". Local PDF, © 2024, 127 pages. The PDF page index equals the printed page number. Path: `C:\Users\Xnum\Documents\Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf`. The text was extracted with pypdf, so images and diagrams were not read.
- **MAKAKA**: https://makaka.org/unity-tutorials/optimization ("Unity Optimization Tips: Mobile & Desktop", updated 16 Oct 2026; mostly mobile and general advice).
- **UNITY-PCA**: https://unity.com/how-to/project-configuration-and-assets (undated, © 2026 footer, links to the Unity 6000.0 docs; it is largely the "Assets" and "Project configuration" chapters of the e-book republished as a web page).

Target project context: Unity 6.6 URP Forward+. Buildings are generated at run time, so there is no offline lightmap bake and no baked occlusion. About 10–30 shadowed spot and point lamps are visible. Each frame has about 7000 shadow-caster draws, about 15M triangles and about 900 SetPass calls, and the main thread spends about 10 ms in render preparation. GPU Resident Drawer (GRD) is off.

## Shadows: what the sources recommend, and what applies when nothing can be baked offline

### Takeaway
The sources say very little about realtime shadows. Only the e-book addresses them. It recommends turning shadow casting off per renderer and per light wherever possible ("to reduce draw calls"), avoiding shadowed point lights (each one needs 6 shadow passes, against 1 for a spot light), using cookies or fake shadows instead, and shrinking shadow-map resolution. Its main lighting advice is to bake, which this project cannot do offline. None of the three sources covers URP shadow distance, cascades, the additional-lights shadow atlas, per-light resolution tiers, shadowmask/mixed lighting or shadow-caster culling.

### Cited Findings
- **Disable shadows (EBOOK p.70, "Disable shadows").** Shadow casting can be turned off per MeshRenderer and per light. The book says to disable it "whenever possible" because this reduces draw calls. In other words, it frames shadow cost explicitly as draw-call (CPU) cost. — [EBOOK p.70](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Point lights (EBOOK p.70).** Avoid shadows on point lights. A shadowed point light needs **six shadow-map passes**, while a spot light needs one. Swap point lights for spot lights where dynamic shadows are truly needed. If dynamic shadows can be avoided, give point lights a cubemap **light cookie** instead. — [EBOOK p.70](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Fake shadows (EBOOK p.70).** Instead of real shadows, use a blurred texture on a quad or simple mesh, or blob shadows from a custom shader. — [EBOOK p.70](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Shadow-map render target size (EBOOK p.84, "Reduce the size of shadow mapping render targets", console section).** HDRP High Quality defaults to a 4K shadow map. Reduce the resolution, measure the change in frame cost, and adjust the light settings to make up for lost quality. — [EBOOK p.84](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Shadow pass as depth-only GPU work (EBOOK pp.84–86, "Utilize Async Compute").** During shadow-map generation the GPU does depth-only rendering with little pixel work, leaving many wavefronts idle. Compute work such as SSAO can run in parallel during that time. In the PS4 Pro case study, several optimizations "shaved several milliseconds" off shadow mapping, the lighting pass and atmospherics, and the frame went from about 45 ms (GPU-bound, p.81) to 30 fps (p.86). The individual shadow savings are not broken out. — [EBOOK pp.81, 84–86](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Geometry and tessellation shaders run twice (EBOOK p.82).** These shaders run once in the depth pre-pass and again in the shadow pass, so moving that work into compute shaders keeps the vertex shader cheap. — [EBOOK p.82](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Bake lightmaps (EBOOK p.67).** The book calls lighting that is never computed per frame "the fastest option". Baked lighting runs "2–3 times faster for two-per-pixel lights". Baked shadows avoid the cost of realtime shadows. The Progressive GPU Lightmapper bakes up to about 10× faster in some cases. — [EBOOK p.67](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **GPU Lightmapper (EBOOK p.71).** It is production ready in Unity 6 and needs a GPU with at least 2 GB. It also adds "a new API for moving light probe positions at runtime", which the book says is particularly useful for procedurally generated content. — [EBOOK p.71](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Adaptive Probe Volumes (EBOOK pp.68–69).** APV is Unity 6 probe-based GI. URP supports per-vertex sampling for low-end devices. Probe data streams from disk. Lighting scenarios can be baked and blended (for example day/night). APV supports sky occlusion, and a C# baking API bakes APV separately from lightmaps. All of this is still a baked workflow. — [EBOOK pp.68–69](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Light layers / culling mask (EBOOK p.71, "Use Light Layers").** In scenes with many lights, separate objects into layers and limit each light to a culling mask. — [EBOOK p.71](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Fewer lights, shader tricks (EBOOK pp.57, 70).** Forward rendering costs more with every light. Where possible, fake an effect such as rim lighting in a shader instead of adding a light. — [EBOOK pp.57, 70](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Forward+ (EBOOK p.57).** Forward+ culls lights spatially rather than per object, which raises the number of lights a frame can use. URP Forward culls lights per object and shades in one pass, while Built-in uses one pass per light. Deferred (p.59) makes extra *non-shadow-casting* lights cheap. This implies that shadow-casting lights stay expensive on every path, although the book does not say so outright. — [EBOOK pp.57, 59](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Realtime reflection probes (EBOOK p.68).** The book calls them "very costly in terms of batches". Prefer Baked. If Realtime is needed in URP, avoid Every Frame and use Refresh Mode, Time Slicing or Via Scripting. Use culling masks and low resolution. — [EBOOK p.68](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **MAKAKA** has no recommendations on shadows, lights, lightmaps or light probes. Its only render-setting tip is in the URP section: turning off Depth and Opaque textures gives a large boost, especially for AR/VR. — [MAKAKA](https://makaka.org/unity-tutorials/optimization)
- **UNITY-PCA** has no section on shadows or lights. — [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)

### Inferences
- These apply to the project as it is, with no offline bake: turn off Cast Shadows on renderers that do not need it (small props, ceiling-hidden parts, the back sides of furniture), on the theory that every caster is one draw per shadow view. Switch shadowed point lamps to spot lamps where the look allows, which cuts 6 passes to 1. Give non-shadowed lamps cookies. Lower the per-light shadow resolution and measure. Use light layers to limit what each lamp lights. Of the e-book items, these are the ones that bear directly on the ~7000 shadow-caster draws.
- The e-book's statement that a point light with shadows means 6 passes matters a lot at 10–30 lamps. Every point lamp re-submits its casters six times, so caster count × face count is probably the main factor behind 7000 draws. This is an inference; the sources do not measure it.
- Lightmaps, baked shadows, shadowmask and baked APV do not apply to buildings generated at run time unless something is baked per prefab or per room module. The sources do not discuss that option. The GPU Lightmapper's runtime light-probe-moving API (p.71) is the one item aimed at procedural content, but it only moves probes; it does not compute their lighting at run time.
- Realtime reflection-probe advice applies only if the game uses realtime probes.

### Gaps
- None of the three sources covers URP shadow distance, cascade count or splits, the size of the additional-lights shadow atlas, per-light shadow resolution tiers (Low/Medium/High), soft-shadow quality, shadow-caster culling, caching shadow maps only for lights that changed, or update modes. The e-book's only shadow-resolution note is about HDRP.
- No source gives a shadow-cost measurement for many local lights.
- No source covers mixed lighting or shadowmask for procedural scenes.

## GPU Resident Drawer, GPU occlusion culling, SRP Batcher, BRG, static/dynamic batching, LOD, culling groups, layerCullDistances, per-light layer culling

### Takeaway
The e-book recommends the SRP Batcher with few shader variants, GPU instancing, static batching (including `StaticBatchingUtility` at run time for procedural levels), dynamic batching only for very small meshes, GRD ("Instanced Drawing") for CPU-bound draw-heavy scenes, GPU occlusion culling (which needs GRD), Split Graphics Jobs, `Camera.layerCullDistances`, sector-based culling, LOD Groups and light layers. It gives no numbers for GRD or GPU occlusion culling. Mesh LOD, CullingGroup and direct BatchRendererGroup use are not covered by any of the three sources.

### Cited Findings
- **Draw-call cost (EBOOK p.74, "Use draw call batching").** Each draw call is resource intensive, and state changes between calls, such as material switches, cost CPU time. PC and console can push many draws, but the book says the overhead is still "high enough" to be worth cutting. — [EBOOK p.74](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **SRP Batcher (EBOOK p.74; p.82).**
  - Enable it in the Pipeline Asset under Advanced.
  - With compatible shaders, it reduces GPU setup between draws, keeps material data in GPU memory, and can speed up CPU rendering time "significantly".
  - Use fewer shader variants with a minimal number of keywords to improve SRP batching.
  - The console section (p.82) adds that it batches Bind and Draw commands. Use as many materials as needed but only a small number of compatible shaders (for example URP Lit and Unlit).
  - [EBOOK pp.74, 82](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **SetPass calls (EBOOK p.73, "Watch the rendering statistics").** SetPass is the number of shader-pass switches, and each one adds CPU overhead. The Stats window also shows CPU Main, CPU Render, Batches, Tris and Verts. The book notes that editor fps does not reflect build performance, so profile builds. — [EBOOK p.73](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **GPU instancing (EBOOK p.74; p.81).** Use it for many identical mesh+material objects by ticking Enable Instancing on the material. Limiting the number of distinct models cuts batches; the book says an artful scene can still avoid looking repetitive. — [EBOOK pp.74, 81](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Static batching (EBOOK pp.74–75).** It works for non-moving meshes that share a material. It is more efficient than dynamic batching but uses more memory. Mark meshes Batching Static so they are combined at build time. **`StaticBatchingUtility` lets you build static batches at run time, "for example, after generating a procedural level"**. — [EBOOK pp.74–75](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf). MAKAKA ("Static Game Objects and Batching") says the same in brief: mark objects static, share a material, enable Static Batching in Player Settings. — [MAKAKA](https://makaka.org/unity-tutorials/optimization)
- **Dynamic batching (EBOOK p.75).** Use it only with many low-poly meshes of **at most 300 vertices each and 900 vertex attributes in total**. Otherwise the CPU wastes time looking for batch candidates. — [EBOOK p.75](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Batching rules (EBOOK p.75).**
  - Use few textures, and atlas them.
  - Bake lightmaps at the largest atlas size.
  - Avoid `Renderer.material`, which silently duplicates the material and breaks batches; use `sharedMaterial`.
  - Compare static and dynamic batch counts with total draw calls in the Profiler or Stats.
  - Texture atlasing to save draw calls also appears on EBOOK p.28 and in UNITY-PCA ("Atlas your textures").
  - [EBOOK pp.28, 75](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)
- **GPU Resident Drawer (EBOOK pp.93–95).**
  - It is a GPU-driven rendering system for URP and HDRP, meant to cut CPU time.
  - Turn it on in the Pipeline Asset with **Instanced Drawing**. The **BatchRendererGroup Variants** setting must be **Keep All**.
  - CPU-bound games with many draw calls "can improve" as the draw count falls. The gain depends on scene scale and how much instancing the scene uses: "the more instanceable objects", the larger the benefit.
  - No numbers are given.
  - [EBOOK pp.93–95](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **GPU occlusion culling (EBOOK pp.95–96).** It is available in URP and HDRP, works together with GRD, and cuts overdraw. Turn it on with the GPU Occlusion checkbox in the Pipeline Asset. Debug it via Window > Rendering > Occlusion Culling. No numbers are given. It is not baked, so it is the occlusion option that fits run-time generated levels. — [EBOOK pp.95–96](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **BatchRendererGroup** is mentioned only as the variants setting that GRD needs (p.95). The book gives no advice on using the BRG API directly. — [EBOOK p.95](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Split Graphics Jobs (EBOOK p.96).** It spreads render-command work across cores and cuts synchronization between the main thread and graphics job threads. The gain grows with draws per frame. It is supported on DX12 and Vulkan. Set it under Player > Other Settings > Graphics Jobs Mode > **Split**. The book recommends always using Split instead of the legacy and native modes. The console section (p.82) also says to turn on Graphics Jobs to take load off the render thread. — [EBOOK pp.82, 96](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Frustum and layer culling (EBOOK pp.86–87, "Culling").**
  - Culling runs per camera, and frustum culling runs as jobs on worker threads.
  - `Camera.layerCullDistances` sets a cull distance for each of the 32 layers, shorter than farClipPlane; 0 means use farClipPlane. This lets small objects be culled at a shorter distance.
  - Layer culling is applied first and is a cheap bitmask test, but it adds up with very many GameObjects. In that case, split the world into **"sectors"** and disable the ones outside the frustum to relieve the layer and frustum culling.
  - [EBOOK pp.86–87](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Baked occlusion culling (EBOOK p.87; p.81).**
  - It is baked in the editor from Static Occluder and Occludee flags and needs extra disk, CPU and RAM.
  - The book's example: rendering another room is unnecessary when its door is closed.
  - The console section warns that occlusion culling moves work from GPU to CPU, so profile to confirm it pays off.
  - MAKAKA adds that baked occlusion needs Occlusion Areas, and the camera must stay inside them or objects vanish. Smaller areas are more precise but slower to bake and larger on disk.
  - [EBOOK pp.81, 87](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [MAKAKA](https://makaka.org/unity-tutorials/optimization)
- **LOD (EBOOK p.92).** Switch distant objects to lower-resolution meshes with simpler materials and shaders using an LOD Group. The book gives no budgets or distances. MAKAKA ("LOD levels on 3D objects") adds:
  - LOD is chosen by how much of the screen the object covers, which can behave oddly for partly hidden or buried objects.
  - Artists must author the low meshes.
  - The terrain example keeps 9 active terrains around the player instead of more than 30.
  - [EBOOK p.92](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [MAKAKA](https://makaka.org/unity-tutorials/optimization)
- **Extra cameras (EBOOK pp.88–90).** Every camera culls and renders, with overhead even when idle; the book cites up to 1 ms of CPU per camera on mobile. In URP, prefer a Render Objects renderer feature (filtered by queue and LayerMask) to stacked cameras. — [EBOOK pp.88–90](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Frame Debugger (EBOOK p.76; MAKAKA "Unity Frame Debugger").** Find objects that render unnecessarily and disable them. The Frame Debugger ties each draw to a GameObject. MAKAKA notes it also shows why a draw was not batched with the previous one. The e-book says only native GPU profilers give exact per-draw timing. — [EBOOK p.76](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [MAKAKA](https://makaka.org/unity-tutorials/optimization)

### Inferences
- These apply to a 6.6 URP Forward+ procedural game:
  - The SRP Batcher with few shader variants. SetPass is about 900, which points to many shader variants or keywords.
  - GRD Instanced Drawing with BRG Variants set to Keep All, plus GPU occlusion culling, which is the only occlusion option that needs no bake. The book ties GRD's benefit to "instanceable objects", which suits repeated furniture prefabs.
  - Split Graphics Jobs on DX12.
  - `layerCullDistances` for small props.
  - "Sectors" (rooms or floors) turned off outside the view.
  - Runtime `StaticBatchingUtility` after generation.
  - Shared materials.
  - Fewer distinct models and materials.
- Static batching and GRD overlap. The e-book does not discuss combining them; as far as I know, GRD skips statically batched renderers, so the project should pick one per renderer set. This needs checking in Unity docs, since these sources do not cover it.
- Baked occlusion culling (Umbra) does not apply to run-time-generated buildings.
- Whether GRD and GPU occlusion culling also cut **shadow-caster** draws is not stated in these sources.

### Gaps
- None of the sources covers Mesh LOD (the Unity 6.x automatic mesh LOD), LOD cross-fade, or LOD bias.
- None covers the CullingGroup API, per-light shadow culling, or rendering layers as they apply to shadows.
- No numbers are given for GRD, GPU occlusion culling or Split Graphics Jobs.
- There is no guidance on GRD constraints, such as which renderers or shaders are skipped, or MaterialPropertyBlock use.

## Triangle and LOD budgets, and any concrete numbers

### Takeaway
None of the sources gives a triangle budget. They advise removing unseen faces, avoiding microtriangles and high polygon *density* (especially in the distance), and moving detail into normal maps. The concrete numbers are few: dynamic batching limits of 300 and 900, 6 vs 1 shadow passes, lightmaps 2–3× faster, the GPU lightmapper up to 10× faster, frame budgets of 33.33 and 16.66 ms, about 10 ns per ProfilerMarker, up to 1 ms per idle camera on mobile, and a 4K HDRP shadow-map default.

### Cited Findings
- **Polygon counts (EBOOK pp.28–29, "Check your polygon counts").**
  - Higher-resolution models cost memory and possibly GPU time.
  - Delete faces the camera never sees; the book's example is the back of a cupboard against a wall.
  - "Polygon density", not count, is usually the real bottleneck on modern GPUs, and microtriangles can badly hurt GPU performance.
  - Do an art pass to reduce polygon count on distant objects.
  - Use textures and normal maps instead of dense meshes, and bake detail, even specular, into textures.
  - UNITY-PCA repeats this, asking whether background geometry needs about half a million polygons (the e-book says "a million").
  - [EBOOK pp.28–29](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)
- **Mesh import (EBOOK p.30; UNITY-PCA "Mesh import settings").**
  - Turn off Read/Write, which otherwise keeps a copy in both system and GPU memory.
  - Turn off rigs and BlendShapes when unused, and normals and tangents if they are surely unused.
  - Mesh compression saves disk only, not runtime memory.
  - Player Vertex Compression is set per channel.
  - UNITY-PCA adds Optimize Mesh Data, which strips channels that materials do not use.
  - These settings affect memory and bandwidth, not draw count.
  - [EBOOK p.30](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)
- **Large hierarchies (EBOOK p.51; UNITY-PCA).** Flatten parenting that is not needed. Smaller hierarchies let transform updates run across threads, while deep ones add transform computation and GC cost. — [EBOOK p.51](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)
- **Player and Quality settings (EBOOK p.50; UNITY-PCA).** Turn off Auto Graphics API and drop unused APIs to avoid extra shader variants. Drop unused quality levels. Use IL2CPP for better runtime performance at the cost of build time. — [EBOOK p.50](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf); [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)
- **Numbers collected:**
  - 6 shadow passes per shadowed point light vs 1 per spot (p.70)
  - Lightmapped scenes 2–3× faster for two per-pixel lights (p.67)
  - GPU lightmapper up to 10× faster, with a 2 GB minimum (pp.67, 71)
  - Dynamic batching limits of 300 vertices and 900 attributes (p.75)
  - HDRP High default shadow map of 4K (p.84)
  - PS4 Pro case: about 45 ms GPU-bound, optimized to 30 fps (pp.81, 86)
  - Up to 1 ms CPU per camera on mobile (p.89)
  - About 10 ns per ProfilerMarker (p.15)
  - Frame budgets of 33.33 ms at 30 fps and 16.66 ms at 60 fps (p.16)
  - Autoconnect Profiler adds 5–10 s to startup (p.12)
  - Profiler records 300 frames by default, up to 2000 (p.13)
  - [EBOOK](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)

### Inferences
- 15M triangles at 1440p (about 3.7M pixels) means many sub-pixel triangles. By the e-book's density/microtriangle argument, distant LOD and removing unseen faces (for example, wall-facing backs of furniture, which also cast shadows) are the relevant fixes. The shadow passes multiply the triangle count, since every caster is drawn again per shadow view.

### Gaps
- No triangle, draw-call or SetPass budget for PC is given in any source.
- No LOD screen-size thresholds are given.
- No before/after measurements for GRD, the SRP Batcher or LOD are given.

## Profiling the frame to find these costs (CPU-bound render thread / main thread)

### Takeaway
The e-book's method:
- Profile a development build on the target device and compare saved captures before and after (Profile Analyzer).
- Use the Timeline view and the Gfx markers to tell CPU-bound from GPU-bound: render thread in Camera.Render means CPU-bound on draw submission; Gfx.PresentFrame means GPU-bound.
- Use Call Stacks rather than Deep Profiling.
- Use the Frame Debugger for batching breaks and unneeded draws, and native tools (PIX, Nsight, RenderDoc) for per-draw GPU timing.

### Cited Findings
- **Workflow (EBOOK pp.9–15).**
  - Profile early, on the target device, with development builds.
  - Turn on only the profiler modules you need.
  - Save the .data capture, change one thing, and compare.
  - Deep Profiling is heavy (each marker costs about 10 ns), so prefer the **Call Stacks** toolbar option.
  - [EBOOK pp.9–15](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **CPU vs GPU bound (EBOOK p.18, "Determine if you are GPU-bound or CPU-bound").**
  - `Gfx.WaitForCommands` means the render thread is waiting on the main thread.
  - `Gfx.WaitForPresentOnGfxThread` means the main thread is waiting on the render thread, which may mean GPU-bound.
  - If the render thread spends its time in `Camera.Render`, the game is CPU-bound and may be spending too long sending draw calls.
  - If the time is in `Gfx.PresentFrame`, the game is GPU-bound or waiting on VSync.
  - The book points to the "Common Profiler markers" docs.
  - [EBOOK p.18](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Frame time over fps (EBOOK pp.16–18).** Measure frame time in ms against a budget, not fps. — [EBOOK pp.16–18](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Tools (EBOOK pp.19–20).**
  - The Unity Frame Debugger shows what the CPU submits.
  - For GPU-side detail: RenderDoc, PIX (DX12), NVIDIA Nsight Graphics, Visual Studio Graphics Diagnostics.
  - CPU profilers: Superluminal, VTune, AMD uProf.
  - Project Auditor does static analysis of settings and scripts.
  - [EBOOK pp.19–20](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **Shader optimization when CPU-bound (EBOOK p.59).** Optimizing shaders will not raise frame rate when the game is CPU-bound. — [EBOOK p.59](file:///C:/Users/Xnum/Documents/Optimize_your_game_performance_for_consoles_and_PCs_in_Unity_Unity_6_edition_e-book.pdf)
- **MAKAKA "Profiling".**
  - Use a development build with Autoconnect Profiler rather than the editor.
  - The **Highlights** module (Unity 2023.2+, off by default) reports whether the frame-rate target is met and whether the game is CPU- or GPU-bound.
  - Use Hierarchy for focused digging, Raw Hierarchy to count calls to a Unity method, and Timeline for a frame overview, with links to GameObjects.
  - The Profile Analyzer shows min/max/mean and compares two data sets.
  - The Frame Debugger lists draws grouped by hierarchy, with counts, and explains batch breaks.
  - [MAKAKA](https://makaka.org/unity-tutorials/optimization)
- **UNITY-PCA** has no profiling guidance. — [UNITY-PCA](https://unity.com/how-to/project-configuration-and-assets)

### Inferences
- For the project's ~10 ms of main-thread render preparation:
  - Use the Timeline to see whether the time sits in culling, shadow-caster culling, or draw submission (main thread vs render/graphics-job threads).
  - Use the Frame Debugger to count shadow-caster draws per light and to see why batches break.
  - Use Profile Analyzer compare captures before and after each toggle: GRD, Split Graphics Jobs, casters off, point→spot.
  - All of these are available in Unity 6.6.

### Gaps
- None of the sources names the URP-specific markers for shadow-caster culling or setup (for example the main and additional lights shadow-caster passes, or culling jobs), or explains how to read them.
- No guidance on the Rendering profiler module counters for shadow casters.
