# Unity 6 URP: rendering multi-part, multi-material props in few draw calls

Scope: Unity 6.0–6.7 URP, PC, DX11/DX12. Each fact gives the Unity doc version it was read from. Lines marked **[inference]** are
reasoning, not sourced. Budget note: about 20 tool calls. Some sub-pages (Texture2DArray sampling, URP DOTS-instancing shader page)
returned 404 at the version used, so those details are in Gaps or marked inference.

## 1. Draw cost model in URP with the SRP Batcher (per renderer, per submesh, or per variant?)

### Takeaway
The SRP Batcher does **not** reduce the number of draw calls. It makes each draw cheaper on the CPU by keeping material data on
the GPU and only updating per-object data. A "batch" (and roughly a SetPass call) breaks on a **shader variant** change, not on a
material change. Each submesh of a renderer is still its own draw call, so one MeshRenderer with 6 submeshes and 6 materials is
6 draws. If all 6 materials share one shader variant, those 6 draws can sit inside one SRP batch.

### Cited Findings
- The SRP Batcher "reduces the CPU time Unity requires to prepare and dispatch draw calls" for materials that use the same shader
  variant. It reduces render-state changes between draw calls, not the number of draw calls. It merges sequences of bind+draw commands,
  and each sequence is an "SRP batch" (Unity 6.2 manual) — [SRP Batcher intro 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher.html)
- Material properties persist in GPU constant buffers. If a material doesn't change, there is no state change. Per-object engine
  properties live in a large per-object GPU buffer. "Use as few shader variants as possible"; "you can use as many materials as you
  like, as long as they share a shader" (6.2) — [SRP Batcher intro 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher.html)
- In the Frame Debugger (Window > Analysis), Render Opaques > RenderLoopNewBatcher.Draw lists SRP batches. Each one shows its draw call
  count, its keywords, and why it did not batch with the previous one. Many SRP batches with few draws each usually means too many
  shader variants (Unity 6.3 LTS manual) — [SRPBatcher-Profile 6.3](https://docs.unity3d.com/Manual/SRPBatcher-Profile.html)
- Each submesh maps to one material slot of the Renderer. If there are more materials than submeshes, the last submesh is drawn again
  with each extra material, one on top of the next. That is an extra pass, not free (older MeshRenderer manual, 2019–2021; the behaviour has not been documented as changed) — [MeshRenderer manual 2021.1](https://docs.unity3d.com/2021.1/Documentation/Manual/class-MeshRenderer.html)
- The legacy batching manual says that even after static batching, "a draw call is submitted for each sub mesh … for each visible sub
  mesh", and that the emphasis should be on reducing batches rather than draws (Unity 5.0 manual, old) — [DrawCallBatching 5.0](https://docs.unity3d.com/500/Documentation/Manual/DrawCallBatching.html)
- Unity's issue tracker has a bug where models with several submeshes are drawn into the DepthNormals pass with each submesh counted twice. This confirms that submeshes are drawn one by one in each pass — [Unity issue tracker](https://issuetracker.unity3d.com/issues/deferred-rendering-models-with-multiple-submeshes-are-forwarded-into-depthnormals-submeshes-count-2-times)
- Priority when several methods are on: (1) SRP Batcher (plus static batching if enabled), (2) GPU instancing including GPU Resident
  Drawer/BRG, (3) dynamic batching. Each GameObject uses only one. "Avoid using the MaterialPropertyBlock API in URP and HDRP."
  For objects that differ only in properties such as colour, use Material Variants and share materials (6.2) — [Choose draw-call method 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/optimizing-draw-calls-choose-method.html)

### Inferences
- **[inference]** A 33-renderer, 7-material door costs about 33+ draws per pass: each renderer × submesh is one draw. In URP
  Forward+ that is repeated in DepthOnly/DepthNormals (if a depth prepass or SSAO is on) and in each shadow-casting light's shadow pass.
  The SRP Batcher makes those draws cheap but does not remove them. With 7 materials on one shader variant, SetPass calls stay low, but
  the draw count and the per-draw culling and setup do not drop.
- **[inference]** To actually reach 2–3 draws you need fewer (renderer × submesh) pairs: merge parts into one mesh, and merge
  submeshes by giving them one material (opaque) plus one for transparent glass, and maybe one for a moving part.
- **[inference]** The "Batches" and "SetPass calls" in the Game view Stats window measure different things. SetPass counts shader-pass
  or variant binds. A door with 7 materials on one Lit variant could show 1 SetPass but 33 draws in the Frame Debugger.

### Gaps
- No Unity 6 manual page states "one draw per submesh" in so many words. The evidence is the old 5.0 batching page, the material-slot
  semantics and the issue tracker. Confirm on the project in the Frame Debugger (draw count inside the RenderLoopNewBatcher batch).
- No published per-draw CPU cost in microseconds for SRP Batcher draws.

## 2. One material with per-vertex data (vertex colour, UV2–7, Texture2DArray) and SRP Batcher / GPU Resident Drawer compatibility

### Takeaway
Per-vertex data (colour, extra UVs carrying a material ID or PBR values) is ordinary mesh data and has no batching constraints. SRP
Batcher compatibility only needs material properties in one `UnityPerMaterial` CBUFFER and engine properties in `UnityPerDraw`, with
no MaterialPropertyBlock. The GPU Resident Drawer also needs a DOTS-instancing-capable shader, a MeshRenderer, no MPB, no
OnRenderObject-style callbacks, and no real-time GI. URP Lit and URP Shader Graph shaders meet these out of the box.

### Cited Findings
- SRP Batcher requirements: the renderer must be a mesh or skinned mesh, not particles. It "mustn't use MaterialPropertyBlocks", and
  its shader must be compatible. Custom shaders declare all built-in engine properties in one CBUFFER `UnityPerDraw` (for example
  `unity_ObjectToWorld`, `unity_SHAr`) and all material properties in one CBUFFER `UnityPerMaterial`. All URP and HDRP lit and unlit
  shaders are compatible except the particle ones. You can check compatibility in the shader Inspector (6.2) — [SRPBatcher-Materials 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher-Materials.html)
- GPU Resident Drawer requirements: Forward+ (set on the Universal Renderer), compute-shader support (no GLES), MeshRenderer, SRP
  Batcher on, GRD set to "Instanced Drawing", and Graphics > "BatchRendererGroup Variants" = Keep All, which makes builds longer. It
  groups objects into "Hybrid Batch Group" draws, which you can see in the Frame Debugger. Gains are biggest when many objects share a
  mesh. It turns off and avoids static batching (6.2) — [GPU Resident Drawer 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/gpu-resident-drawer.html)
- GRD compatibility. It excludes an object if the object has no MeshRenderer, uses light probes set to "Use Proxy Volume", uses
  real-time GI, uses a shader without DOTS instancing support, moves between one camera finishing and another starting, uses the
  MaterialPropertyBlock API, or has a per-instance callback such as OnRenderObject. You can opt out by hand with a
  "Disallow GPU Driven Rendering" component, optionally applied to children (6.2) — [Make object compatible with GRD 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/make-object-compatible-gpu-rendering.html)
- "Static batching isn't compatible with the BRG API or GPU Resident Drawer" (6.2) — [Choose draw-call method 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/optimizing-draw-calls-choose-method.html)
- BRG / DOTS instancing: "Every shader that BRG uses must support DOTS Instancing." Unity passes one 32-bit metadata integer per DOTS
  Instanced property, usually an offset into a GraphicsBuffer that holds instance data and stays on the GPU. Instances that share a
  value can read it from the same location (6.2) — [DOTS instancing shaders 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/dots-instancing-shaders.html)
- URP Lit.shader (Graphics repo, master) pulls in DOTS support with `#include_with_pragmas ".../ShaderLibrary/DOTS.hlsl"`, uses
  `#pragma target 4.5` in its GBuffer pass, and gets its material CBUFFER from `LitInput.hlsl` — [URP Lit.shader source](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader)
- Mesh UV channels: Unity has 8 UV channels, but older Shader Graph exposed only UV0–UV3. That is an old forum thread; current Shader
  Graph UV node lists UV0–UV7 (see Gaps) — [Unity Discussions: more than 4 UV sets](https://discussions.unity.com/t/more-than-4-uv-sets-in-shader-graph/741170)
- Texture2DArray: Unity documents it as an array of 2D textures with the same size, format and flags. You can import one from a source
  texture split into cells (flipbook) or build it in script with the `Texture2DArray` API. There is a manual page on sampling it in
  HLSL (6.2) — [Texture arrays landing 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/class-Texture2DArray.html)

### Inferences
- **[inference]** A per-vertex material ID (for example in UV2.x, or vertex colour A) that selects a slice of a Texture2DArray, or a
  row in a small PBR-parameter lookup texture, is compatible with SRP Batcher, GRD and static batching. Vertex attributes are not
  material properties, so no CBUFFER rule applies. This is the standard way to collapse 7 opaque materials into 1.
- **[inference]** In URP HLSL the core macros are `TEXTURE2D_ARRAY(_Tex); SAMPLER(sampler_Tex);` and
  `SAMPLE_TEXTURE2D_ARRAY(_Tex, sampler_Tex, uv, index)` from Core RP `Common.hlsl`/API headers. Shader Graph has a "Sample Texture 2D
  Array" node. All slices must share resolution and format, so mixed-resolution parts need padding or a shared texel density.
  (These macros are from memory; the 6.2 sampling page returned 404.)
- **[inference]** The cheapest form for small metal or paint parts needs no textures at all: store albedo, metallic and smoothness per
  vertex (vertex colour RGB = albedo, UV2 = (metallic, smoothness, materialID)). Unity's import of vertex colour and of extra UV sets
  from FBX is standard.
- **[inference]** A custom HLSL shader that must keep SRP Batcher + GRD compatibility must declare its properties inside
  `CBUFFER_START(UnityPerMaterial)` and, for GRD, also add a `UNITY_DOTS_INSTANCING_START(MaterialPropertyMetadata)` block for any
  property you want per-instance, plus `#pragma multi_compile _ DOTS_INSTANCING_ON` / target 4.5. Writing the shader in Shader Graph
  avoids this by hand.

### Gaps
- The URP page "Support DOTS Instancing in a custom shader" returned 404 at the guessed URL, so the exact macro names
  (`UNITY_DOTS_INSTANCED_PROP`, `UNITY_ACCESS_DOTS_INSTANCED_PROP_WITH_DEFAULT`) are unsourced here.
- I did not confirm whether the Unity 6 Shader Graph UV node exposes UV4–UV7. The forum thread saying "only 4" is old.

## 3. Per-renderer values without breaking batching: SetShaderUserValue / unity_RendererUserValue

### Takeaway
Since **Unity 6.3** (landed 6000.3.0a5), `MeshRenderer.SetShaderUserValue(uint)` and `SkinnedMeshRenderer.SetShaderUserValue(uint)`
set one 32-bit uint per renderer. Shaders read it as `unity_RendererUserValue`. Unity staff say it does not break SRP Batcher batching
and works with the GPU Resident Drawer. It is the intended replacement for a MaterialPropertyBlock when you need a per-instance value
such as lamp colour or on/off state. The project's Unity 6.6 (6000.6.0f1) has it.

### Cited Findings
- API: `MeshRenderer.SetShaderUserValue(uint)`, documented in the 6.3 LTS, 6.5, 6.6, 6.7 and 7000.0 script references. There are also
  versions for SkinnedMeshRenderer, SpriteRenderer, SpriteShapeRenderer and TilemapRenderer — [ScriptReference MeshRenderer.SetShaderUserValue (6.3 LTS)](https://docs.unity3d.com/ScriptReference/MeshRenderer.SetShaderUserValue.html); [6.6 script reference](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/meshrenderer/setshaderuservalue)
- The search summary of the official docs says the value is always 0 in the Built-in pipeline and during lightmap and light-probe
  baking. It is not serialized: it is not saved and resets when the object is reloaded. It is SRP-only. (Search summary of the RSUV
  intro / API pages, not read in full) — [RSUV intro](https://docs.unity3d.com/Manual/renderer-shader-user-value-intro.html)
- Unity staff (arnaud-carre) say: a 32-bit uint per renderer, introduced in Unity 6.3, readable in HLSL as `unity_RendererUserValue`.
  It adds no CPU overhead and does not interfere with batching. With the standard SRP Batcher it is a constant in the UnityPerDraw
  buffer. With GRD it is a 32-bit SSBO fetch, so one GRD draw can cover many objects with different values. In their benchmark
  (900 renderers with unique colours), GRD+RSUV was fastest and MPBs did badly because they split batches. Bits are shader-defined;
  the benchmark used 24 bits RGB + 8 bits uniform scale. URP and HDRP shader code already declare the variable — [Unity Discussions: RSUV](https://discussions.unity.com/t/renderer-shader-user-value-customize-your-visual-per-renderer/1682526)
- Unity staff (FredMoreau) say it landed in 6000.3.0a5 and a getter was planned for a later version. In Shader Graph, a Custom
  Function node with `Out = unity_RendererUserValue;` works. RSUV is not a general MPB replacement. "MPB × SRP Batcher" compatibility
  is on the roadmap. "Material Runtime Variants" is a more general approach but is unlikely to match RSUV's per-renderer performance — [Unity Discussions: RSUV](https://discussions.unity.com/t/renderer-shader-user-value-customize-your-visual-per-renderer/1682526)
- The 6.6 manual example packs an 8-bit-per-channel colour into the low 24 bits
  (`(b<<16)|(g<<8)|r`) and decodes it with shifts and masks in HLSL. In Shader Graph it uses a reflection-exported custom HLSL function
  (`#include "ShaderApiReflectionSupport.hlsl"`, `UNITY_EXPORT_REFLECTION`, `<sg:ProviderKey>`), which then shows up as a node
  "RSUV > Decode Color". It also shows Entities Graphics use through
  `[MaterialProperty("unity_RendererUserValuesPropertyEntry")]` (Unity 6.6) — [Set and use the RSUV, 6.6](https://docs.unity.com/en-us/engine/current/manual/materials-and-shaders/shaders/renderer-shader-user-value/set-and-use)

### Inferences
- **[inference]** For a door: put lamp state or colour (for example 8 bits RGB332, or an index into a small palette), open/locked
  flags and a wear seed into the 32 bits. Lamps, indicator LEDs and emissive panels across all doors can then share one material and
  stay in one SRP batch or one GRD draw. Bits are tight: there is one uint per renderer, so all per-instance state of a merged door
  must fit in 32 bits.
- **[inference]** Because the value is not serialized, it must be set at run time (on spawn, and again after any reload). With
  netcode, set it on every peer from replicated state.
- **[inference]** Rendering Layers (`renderingLayerMask`) are another per-renderer integer, but they are meant for light and decal
  layering. Using them as shader data is a hack and would interfere with the light layer feature. RSUV is the clean channel.

### Gaps
- I did not read the RSUV intro page in full; the "not serialized" and "0 during baking" claims come from a search summary of it.
- No source checked whether RSUV is applied in shadow caster and depth passes. **[inference]** It is in UnityPerDraw, so it should be
  available in every pass.

## 4. UDIM in Unity

### Takeaway
Unity does not import or render UDIM tile sets. There is no UDIM texture type, and Streaming Virtual Texturing (still experimental,
and only documented for HDRP Shader Graph) explicitly does not support UDIM. UDIM content must be converted: bake into an atlas
(one UV0 0–1 space), pack tiles into a Texture2DArray indexed by tile number (`floor(uv)`), or split into per-tile materials.

### Cited Findings
- The SVT requirements page (6.2) says "This feature is experimental and not ready for production use" and "It also does not support
  UDIM Textures, or merging tiled image files into one large texture." It names HDRP Shader Graph as the supported path and says
  nothing about URP — [SVT requirements 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/svt-requirements-compatibility.html)
- An old Unity forum staff reply: "We don't support UDIM yet but we are definitely thinking about how to best support it" — [Unity Discussions: UDIM materials](https://discussions.unity.com/t/udim-materials/739988)
- A 2017 Unity Labs/Industry blog shows a "Multi-material Editor" custom inspector. It assigns textures to per-tile materials named by
  UDIM convention. It is an editor workflow, not runtime UDIM — [Unity blog: multi-material for UDIM](https://blog.unity.com/cn/industry/multi-material-using-custom-inspectors-and-scriptable-objects-for-udim-materials)
- Substance users report that without UDIM support in Unity, each tile's maps must be wired by hand into separate materials — [Adobe community thread](https://community.adobe.com/t5/substance-3d-painter-discussions/udims-and-unity-aaarrghhh/td-p/14604864)

### Inferences
- **[inference]** UDIM → Texture2DArray is the closest equivalent that stays one material and one draw. Keep UV tiles in the mesh
  (u in [0,N)), and in the shader use `slice = floor(uv.x)` (+ 10·floor(uv.y) if needed) and `frac(uv)` to sample. All tiles must have
  the same resolution. Mip and derivative seams at tile borders follow the usual atlas rules, but within a slice there is no bleed.
  With `frac()` you need `SAMPLE_TEXTURE2D_ARRAY_GRAD` using derivatives of the unwrapped UV, or a seam appears where islands cross
  tile borders. Islands normally don't cross.
- **[inference]** For a door with 7 small materials, an atlas or array is overkill. Per-vertex PBR parameters plus one shared detail
  or trim array is usually enough.

### Gaps
- I found no Unity 6.x statement (manual or roadmap) on UDIM plans. Status of SVT in URP for 6.x is not confirmed.

## 5. Mesh combining at run time: CombineMeshes, StaticBatchingUtility, limits

### Takeaway
`Mesh.CombineMeshes(combine, mergeSubMeshes, useMatrices, hasLightmapData)` merges into one submesh when all parts share a material,
or into one submesh per input when they don't. It does **not** group inputs by material, so you must do that yourself (combine
per material, then combine those results with `mergeSubMeshes:false`). Inputs must be CPU-readable. Meshes over 65535 vertices
need `IndexFormat.UInt32`. In URP the manual recommends disabling static batching, which is also incompatible with the GPU Resident
Drawer. Merged meshes are culled as one bounding box, and Mesh LOD is not used by static batching.

### Cited Findings
- Signature `CombineMeshes(CombineInstance[] combine, bool mergeSubMeshes = true, bool useMatrices = true, bool hasLightmapData = false)`.
  With mergeSubMeshes = true, all instances become one submesh; use this when instances share material and topology. With false,
  "each instance is placed in its own sub-mesh". Meshes "must be readable from the CPU"; unreadable ones are skipped with a warning.
  hasLightmapData requires a shared lightmap. "Combining meshes can improve performance by reducing the number of renderers" (6.2) — [Mesh.CombineMeshes 6.2](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Mesh.CombineMeshes.html)
- Index format: 16-bit by default ("takes less memory and bandwidth"), which "supports up to 65535 vertices in a mesh". 32-bit
  indices are not guaranteed on all platforms (for example Mali-400), but that does not matter on PC DX11/12 (6.2) — [Mesh.indexFormat 6.2](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Mesh-indexFormat.html)
- URP/HDRP: "Disable static batching"; static batching isn't compatible with BRG/GRD; GRD is preferred (6.2) — [Choose draw-call method 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/optimizing-draw-calls-choose-method.html)
- The GRD page suggests disabling static batching for better results (6.2) — [GPU Resident Drawer 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/gpu-resident-drawer.html)
- Mesh LOD (6.2+): "static batching and GPU instancing always use LOD0" (6.2) — [Mesh LOD intro 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/lod/mesh-lod-introduction.html)
- Unity forum thread on merging submeshes with multiple materials (community practice: group by material first) — [Unity Discussions: merging submeshes](https://discussions.unity.com/t/merging-submeshes-with-multiple-materials/722401)

### Inferences
- **[inference]** A static door frame (never moves) can be merged into the room's or wall's combined mesh at level build. Under the
  SRP Batcher this removes renderers; under GRD it can reduce instancing efficiency, because GRD gains most when many renderers share
  one mesh. If GRD is the main path, a better unit is "one door mesh asset shared by every door". Doors are identical except for
  colour or state, which goes in RSUV, so all doors in view collapse into one instanced draw per submesh. That can beat merging each
  frame into unique wall geometry.
- **[inference]** Culling granularity: a combined mesh is culled by its total bounds. Merging a door into a whole-room mesh means
  the room is drawn whenever any part is visible. Shadow casting does the same per light. Merge only within one room or cell.
- **[inference]** Moving parts (leaf, handle, lock bolt) cannot be merged with the frame unless you move them by skinning or vertex
  animation. Practical split: frame (static, merged or one renderer) + leaf with its fittings (one renderer, one opaque submesh) +
  glass (one transparent submesh or renderer). That gives the 2–3 draws the objective asks for.
- **[inference]** The project already has a `MeshBatcher`/`PropBatches` (skill `stealth-styles`), so the run-time combining path
  exists. Check whether its output stays SRP-Batcher and GRD friendly (unique meshes per batch reduce GRD instancing).

### Gaps
- `StaticBatchingUtility.Combine` details for Unity 6 (vertex limits per batch: the classic 64k-vertex batch split) were not fetched.
- Behaviour of `CombineMeshes` with source meshes that carry Mesh LOD index ranges is not documented. **[inference]** LOD data is
  probably lost; regenerate with `Mesh.SetLods` / the Mesh LOD generator after combining.

## 6. Transparent parts (glass) in URP

### Takeaway
Transparent surfaces render in the Transparent queue after opaques, sorted back-to-front per renderer or submesh, with no depth
write. So glass is always at least one extra draw and cannot share an opaque draw. Options that remove it: opaque glass (a
reflective, darkened opaque surface), alpha-clipped or dithered glass in the opaque pass, or alpha-to-coverage. URP Lit supports
`AlphaToMask[_AlphaToMask]` in its forward pass. Shader Graph support for A2C is disputed in community sources.

### Cited Findings
- URP Lit.shader ForwardLit pass uses `Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]`, `ZWrite[_ZWrite]`, and
  `AlphaToMask[_AlphaToMask]` (hidden property `_AlphaToMask`, default 0) — [URP Lit.shader source](https://raw.githubusercontent.com/Unity-Technologies/Graphics/master/Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader)
- Community sources conflict on Shader Graph A2C. One says it was added to URP shaders and Shader Graph in 2022 and is automatic for
  alpha-cutout shaders. Others say Shader Graph can't enable it, and the workaround is copying generated code and adding
  `AlphaToMask On` — [Unity Discussions: alpha to coverage](https://discussions.unity.com/t/implement-alpha-to-coverage-better-handling-of-alpha-for-vr-on-mobile/775677); [forum thread 823503](https://forum.unity.com/threads/alpha-to-coverage.823503/)
- The URP Unlit Shader Graph doc warns against A2C when alpha and threshold are constant across a material, because of artifacts and
  unnecessary MSAA overhead (Unity 6.0) — [URP prebuilt Unlit shader graph 6.0](https://docs.unity3d.com/kr/current/Manual/urp/prebuilt-shader-graphs-urp-unlit.html)
- Sorting is applied per submesh, not per mesh (community report) — [Unity forum: SetSubMesh draw order](https://forum.unity.com/threads/setsubmesh-draw-order.760223/)
- A forum report says that in Unity 6, Depth Priming is forced off when MSAA is on. That matters if you rely on MSAA for A2C — [Unity Discussions: depth priming + MSAA](https://discussions.unity.com/t/depth-priming-msaa-and-shader-artifacts/1560911)

### Inferences
- **[inference]** A2C only helps with MSAA on. Without MSAA it degrades to alpha clip. If the project uses FXAA/SMAA/TAA without MSAA,
  dithered (screen-door) opacity in the opaque pass, smoothed by TAA, is the A2C-like option. It also writes depth, so robots' vision
  or other depth effects see the glass as solid. That may or may not be wanted.
- **[inference]** For small door windows, the cheapest look is often opaque "glass": dark, high smoothness, reflection probe, slight
  emissive or interior-mapping fake. It has zero extra draws and lives in the same submesh as the leaf via a per-vertex material ID.
  If you need see-through, keep one transparent submesh. Several doors' glass on one material and variant then share one SRP batch,
  even though each is a separate draw.

### Gaps
- No official Unity 6 statement on whether URP Shader Graph exposes alpha-to-coverage (see conflicting sources above).

## 7. Unity-specific tools: Mesh Baker, ProBuilder, Mesh LOD (6.2+)

### Takeaway
Unity 6.2 added **Mesh LOD**: LODs generated on import and stored in the same mesh's index buffer, so one renderer and no extra
GameObjects. It does not apply under static batching or GPU instancing paths (LOD0 only), and GRD is needed for LOD cross-fade with
Mesh LOD. Mesh LOD with LOD Group is not recommended. It is not fully compatible with ProBuilder (staff). Third-party Mesh Baker is the
usual asset-store combiner/atlaser. I did not research it in depth.

### Cited Findings
- Mesh LOD (6.2): Unity "stores each LOD in the index buffer of the original mesh". Only triangle topology. Entities Graphics,
  Particle System, VFX Graph, static batching and GPU instancing always use LOD0. Skinned meshes deform LOD0 whatever LOD is shown.
  Using it with LOD Group "is not recommended". There is no LOD-index visualisation. `Graphics.RenderMeshInstanced/Indirect/Primitives`
  need `forceMeshLod` in RenderParams. LOD cross-fade with Mesh LOD needs the GPU Resident Drawer. Its memory footprint is smaller
  than LOD Group — [Mesh LOD intro 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/lod/mesh-lod-introduction.html)
- `Mesh.MeshData.SetLod` / `Mesh.SetLods` script APIs exist to set LOD index ranges, per submesh (6.2 / 6.6 references) — [Mesh.MeshData.SetLod](https://docs.unity3d.com/ScriptReference/Mesh.MeshData.SetLod.html); [Mesh.SetLods 6.6](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/mesh/setlods)
- Unity staff in the Mesh LOD 2025 thread: Mesh LOD is not yet fully compatible with ProBuilder — [Unity Discussions: Mesh LOD 2025](https://discussions.unity.com/t/mesh-lod-2025/1620503)
- Unity 6.6 manual has a Mesh LOD generator page — [Mesh LOD generator 6.6](https://docs.unity3d.com/Manual/lod/mesh-lod-generator.html)

### Inferences
- **[inference]** Mesh LOD fits merged meshes well: one renderer per door, with LODs inside its index buffer. Run-time combined meshes
  (CombineMeshes) do not get LODs automatically. Either generate LODs per source in the editor and build combined meshes there, or call
  the generator or SetLods after combining.
- **[inference]** Fewer submeshes also make Mesh LOD cheaper: each submesh needs its own LOD ranges, and at far LODs small submeshes
  (screws, lamp) become draws with almost no triangles.

### Gaps
- Mesh Baker, Unity's own material or texture combiners, and ProBuilder merge were not researched (tool budget).
- Whether Mesh LOD is honoured for GRD-instanced renderers is not stated. The intro says "GPU instancing … always use LOD0" but also
  that cross-fade needs GRD. This looks contradictory or unclear; check on the 6.6 "Mesh LOD runtime quality" page or in the Frame
  Debugger.
