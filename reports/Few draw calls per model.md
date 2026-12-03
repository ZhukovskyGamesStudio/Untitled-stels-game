# Merge by motion, not by material

**A multi-part prop costs one draw call per renderer per submesh in every pass, whatever its materials. The way to make it cheap is to split it only where it moves or turns transparent. Then let each vertex, not each submesh, say which material it is.** URP's SRP Batcher makes each draw cheaper but does not remove any draws ([SRP Batcher 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher.html)). The hospital door, at 33 renderers and 7 materials, therefore costs about 33 draws in the colour pass. It costs the same again in every depth and shadow view that sees it. Studios collapse such props in three ways:

- **Texture maps on a shared or unique UV layout**: trims, atlases, UDIMs.
- **Layered or ID-driven shaders**, where vertex colour or masks select material responses.
- **Per-instance parameters** for state.

They still split meshes for moving parts, glass and different shaders. For this project the best route needs no re-unwrapping of ~1000 generated models:

- extend `Stealth/Surface` with a global **material table** that each vertex indexes;
- move the flat-colour URP Lit materials onto it;
- after `VisualStyles.Dress`, merge each prop's rigid groups into one single-submesh mesh, shared across identical instances;
- drop static parts (frames, switches, lamp housings, window frames) into the existing `MeshBatcher` room batches, which then also collapse from one submesh per material to one;
- carry lamp and lock state in the free bits of `unity_RendererUserValue`.

A door goes from **33 draws to 1–3**. In the measured corridor views the four worst classes (doors, windows, switches, ceiling lamps) total **122–389 renderers and would shrink to roughly 15–40**. That cuts the view from **330–810 to roughly 220–460 renderers**, a 33–48% cut before room batches collapse further. These are estimates from the stated counts and have not been measured. UDIM has no Unity support and is irrelevant at door scale. The Tripo3D article is vendor marketing with sound generic advice.

## A door costs 33 draws per pass, and materials are not the reason

Unity's own description of the SRP Batcher is precise. It "reduces the CPU time Unity requires to prepare and dispatch draw calls" for materials sharing a **shader variant**, keeps material data in persistent GPU buffers, and lets you "use as many materials as you like, as long as they share a shader" ([SRP Batcher 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher.html)). What it does not do is merge draws. Each submesh maps to a material slot and is drawn separately. Unity's batching manual says a draw is submitted "for each visible sub mesh" even after static batching ([DrawCallBatching 5.0](https://docs.unity3d.com/500/Documentation/Manual/DrawCallBatching.html)). An issue-tracker bug shows multi-submesh models counted per submesh in the DepthNormals pass ([Unity issue tracker](https://issuetracker.unity3d.com/issues/deferred-rendering-models-with-multiple-submeshes-are-forwarded-into-depthnormals-submeshes-count-2-times)). No Unity 6 page states "one draw per submesh" in so many words, so the Frame Debugger's draw count inside each `RenderLoopNewBatcher.Draw` batch is the check ([SRPBatcher-Profile](https://docs.unity3d.com/Manual/SRPBatcher-Profile.html)).

That reframes the door. Its seven materials are a secondary problem: six of them are flat-colour URP Lit while the rest of the game draws with `Stealth/Surface`. Each switch between the two shaders starts a new SRP batch. That inflates SetPass calls, but the draw count stays the same. The primary problem is **33 renderers**, each re-culled, sorted and submitted in:

- the colour pass;
- any depth prepass;
- every shadow view of every shadowed lamp that reaches it.

The earlier shadow research found that each room lamp is a point light with six views, with about 30 shadow views in a typical frame. It also found that doors, players and robots stay out of the static shadow merges because they move. So a door's renderer count multiplies by its shadow views. A door seen by two shadowed lamps can cost well over 100 draws a frame, and it is a large share of a 6–8.5 ms main thread spent preparing draws.

Unity 6.3 added the tool that makes per-instance state free of this problem. `MeshRenderer.SetShaderUserValue(uint)` sets one 32-bit value per renderer, which shaders read as `unity_RendererUserValue`. Unity staff say it "does not interfere with batching": a constant in `UnityPerDraw` under the SRP Batcher, and a 32-bit buffer fetch under the GPU Resident Drawer. In their 900-renderer benchmark, MaterialPropertyBlocks did worst because they split batches ([Unity Discussions: RSUV](https://discussions.unity.com/t/renderer-shader-user-value-customize-your-visual-per-renderer/1682526)). The value is not serialized and must be set at run time. The project already uses it: `ShapeMaps.Pack` (`Assets/_Game/Scripts/Level/ShapeMaps.cs`) packs the texture-array slot into bits 0–15, the UV set into bits 16–17 and a "merged" flag into bit 18. **Bits 19–31 are free**, 13 bits per renderer, enough for a lamp colour index, a lock state and an on/off flag.

## Studios split by motion and transparency, then let textures or IDs carry the materials

The team's technical artist describes the standard texturing path. Concrete next to metal on one object is done "just with texture maps": trims, UDIMs, nothing fancy. The rule that matters is that on the unwrap the parts lie as **separate, non-overlapping islands**, and everything else is painted in Substance Painter. On the modelling side, the artist adds three rules:

- remove extra vertices on flat surfaces;
- keep the silhouette;
- hide UV seams so they are not visible from the model's main viewing angles.

This matches what the published record shows. Each technique moves the "which material is this pixel" decision out of the submesh list and into data:

- **Trim sheets.** Horizontal strips that tile along one axis, reused across a kit by laying out UVs differently. Insomniac's "Ultimate Trim" for Sunset Overdrive standardised the strip layout and baked 45° bevel normals onto 90° edges, so materials could be swapped without new UVs ([GDC Vault](https://gdcvault.com/play/1022323/The-Ultimate-Trim-Texturing-Techniques); [Polycount reconstruction](https://polycount.com/discussion/comment/2618735/)). Roblox's Duvall Drive showcase used one wood trim set for both furniture and architecture. It kept unique 1:1 maps only where heavy grime had to be specific, and often cut colour, roughness and metal maps "1–2x" in size without visible loss ([Roblox Creator Docs](https://create.roblox.com/docs/resources/the-mystery-of-duvall-drive/materialize-the-world)).
- **Atlases.** These pack unique per-part textures into one image. Their known weakness is mip bleed: padding is "pretty much the universal solution" ([Polycount](https://polycount.com/discussion/comment/2335280)), but at deep mips "no amount of padding can overcome this". Texture arrays avoid the problem entirely ([Unity Discussions](https://discussions.unity.com/t/fundamental-flaw-in-unitys-mip-maps-and-atlased-textures/644618)). Practitioners cite about 16 px at 4K as a minimum and 32 px as safe ([Polycount: padding](https://polycount.com/discussion/191707/padding)).
- **Palette textures.** The low-poly route: each face's UVs point at a flat colour cell in one tiny texture, giving "one material and one draw call per asset instead of one per colour" ([Low Poly Palette docs](https://superhivemarket.com/products/low-poly-palette/docs)).
- **Layered and ID-driven materials.** The AAA route. Ready at Dawn's The Order: 1886 blended up to four layers by vertex colour and height, "similar to" Naughty Dog's blend shaders ([Medium / GameTextures](https://medium.com/gametextures/breaking-down-the-order-1886-596621d27ac1)). The Coalition built a layered system for Gears of War 4 and cooked it down with a tool called the "Smelter", because full layer controls were too expensive at 60 fps ([SIGGRAPH archive](https://history.siggraph.org/learning/gears-of-war-4-creating-a-layered-material-system-for-60fps)). Cyberpunk 2077's "multilayered" material picks library layers through mask sets ([CDPR modding docs](https://github.com/CDPR-Modding-Documentation/Cyberpunk-Modding-Docs/blob/main/for-mod-creators-theory/materials/multilayered/README.md)). One UE5 plugin decodes nine material-ID masks from a single RGBA vertex colour ([80.lv](https://80.lv/articles/breakdown-vertex-color-to-id-masks-ue5-plugin)).
- **Mask plus per-object parameter.** This handles state. Valve's `$tintmasktexture` confines a per-object tint to masked regions ([Valve Developer Wiki](https://developer.valvesoftware.com/wiki/$tintmasktexture)), which is the ancestor of "lock lamp colour from the renderer's user value".

No source lists the rules for when studios split meshes anyway. General practice is consistent, though:

- parts that move without skinning (door leaf against frame, a switch rocker);
- transparency, which needs its own pass and back-to-front sorting;
- a genuinely different shader;
- parts that need different culling or LOD, or that must be hidden or destroyed on their own.

Everything else is one mesh. Transparency is the hardest of these. URP draws it after opaques, sorted per renderer or submesh with no depth write ([Unity forum: submesh sort](https://forum.unity.com/threads/setsubmesh-draw-order.760223/)), so see-through glass is always at least one extra draw. Alpha-to-coverage needs MSAA, and Unity's own Shader Graph docs warn about its artifacts and overhead ([URP Unlit shader graph](https://docs.unity3d.com/kr/current/Manual/urp/prebuilt-shader-graphs-urp-unlit.html)). The project uses FXAA, so the realistic options for small door windows are opaque fake glass or one transparent draw.

### UDIM solves a problem this game does not have, and the Tripo3D article oversells it

UDIM gives each 0–1 UV tile its own image within one surface ([Foundry](https://learn.foundry.com/modo/content/help/pages/uving/udim_workflow.html)). It exists for film-scale unique detail on large assets. **Unity has no UDIM support.** Its Streaming Virtual Texturing, which is experimental and documented only for HDRP Shader Graph, "does not support UDIM Textures" ([SVT requirements 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/svt-requirements-compatibility.html)). Substance users wire each tile's maps into separate materials by hand ([Adobe community](https://community.adobe.com/t5/substance-3d-painter-discussions/udims-and-unity-aaarrghhh/td-p/14604864)). In Unity, then, a UDIM means one material per tile, which is the opposite of the goal. Unreal does better only through Virtual Texturing, whose sampling Epic says costs more than a regular texture ([Epic docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/streaming-virtual-texturing-in-unreal-engine)). A door, window or lamp fits comfortably in one 1–2K tile.

The only UDIM-like construction worth having in Unity is "tile index → texture-array slice", which this project already has in its shape-map arrays. When the technical artist names UDIMs alongside trims, that is sound for an Unreal or offline pipeline. Here, the same intent (many unique tiles, one material) is best served by the arrays.

The **Tripo3D article** ([Tripo3D](https://www.tripo3d.ai/blog/explore/hd-model-udim-workflow-for-large-hard-surface-assets)) returned HTTP 403 and 503 to fetching, so this assessment rests on search snippets. It is part of a templated series of SEO pages ([sibling page](https://www.tripo3d.ai/blog/explore/hd-model-udim-workflow-for-ultra-detailed-characters)). It promotes the vendor's AI texture generator and claims it "cuts days" off texturing. Its general advice is standard and correct: seams on hard edges, and trims or vertex paint for repeated pipes and rails. Nothing in the snippets mentions that Unity lacks UDIM or what virtual texturing costs. Treat it as a low-authority overview, not a production reference.

## The generated models already have the hard half: per-vertex texture identity

The technical artist's path is a unique non-overlapping unwrap per model, painted in Substance. It is the right path for hero props, and the hand-made "designed" models already follow it by baking detail maps per model into texture-array slices. It is the wrong first move for the other ~1000 generated models. The Blender `part()` helper gives every part a cube projection "in metres": world-scale, overlapping, tiling UVs. Baking those parts into one texture set per model would add a new step to the pipeline: unwrap, pack, bake per pass.

Blender 5.3 can script that step. It has `uv.pack_islands(margin_method='FRACTION', shape_method='CONCAVE', rotate_method='CARDINAL')` and `udim_source='CUSTOM_REGION'`. Bakes go to a shared image with `use_clear=False`. Metal and masks need an Emission rewire, because there is **no METALLIC or BASE_COLOR bake type** ([devtalk](https://devtalk.blender.org/t/metallic-option-for-cycles-baking/20920); [Blender bug T69826](https://developer.blender.org/T69826)). The cost is the problem: it means texture memory for ~1000 new maps, and the style system loses the ability to re-dress parts with different materials at run time.

Most of these models' materials are flat colour plus shape maps already stored in arrays, so a per-model texture adds nothing a **material table** cannot give. The table works like this:

- A small global texture (or buffer) has one row per `Stealth/Surface` material: base colour, metal, smoothness, wear colour, dirt colour, emission and a surface-texture index.
- Each vertex carries its row number.
- The shader reads the row instead of `UnityPerMaterial` when a bit in `unity_RendererUserValue` says so.

This is the palette idea from the low-poly world, but indexed per vertex rather than by squashing UVs into a cell. Squashing would destroy the UVs that the wear, dirt and shape maps need. It is also the layered-material idea reduced to its cheapest form: one fetch, no blending.

Vertex attributes are ordinary mesh data and impose no SRP Batcher or GPU Resident Drawer constraints ([SRP Batcher materials 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/SRPBatcher-Materials.html); [GRD compatibility 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/make-object-compatible-gpu-rendering.html)). A global texture is not a per-material property either, so it does not break batching. That is an inference, consistent with the CBUFFER rules on the same page.

The shader is already halfway there. `SurfaceForward.hlsl` reads a per-vertex texture-array slice from `TEXCOORD3` when the "merged" bit is set, which is how `MeshBatcher` room meshes keep each model's own baked maps. Vertex colour is unused by `Stealth/Surface`, and UV4–7 are free (`Mesh.SetUVs` takes channels 0–7 ([Mesh.SetUVs 6.6](https://docs.unity3d.com/ScriptReference/Mesh.SetUVs.html))). The material row can go in `TEXCOORD3`'s unused components or in UV4.

Because the merge happens **in Unity at run time, after `VisualStyles.Dress`**, Unity code writes the row from whatever material the style chose. The Blender side therefore barely changes, and the FBX colour-space pitfalls do not arise. Blender exports colours as sRGB by default, and Unity does not linearise mesh colours ([Unity issue tracker](https://issuetracker.unity3d.com/issues/meshrenderer-inconsistent-vertex-colors-when-using-linear-color-space)), so IDs authored in Blender would need `colors_type='LINEAR'` or a UV channel. Blender's only new duty is structural: every part that moves sits under a named child with its origin on the hinge (`object.origin_set(type='ORIGIN_CURSOR')`), so Unity can group parts by rigid body.

The technical artist's modelling rule matters independently of draw calls. The frame submits **6–10 M triangles**. The earlier shadow research found 11–13 M of a 15–17 M peak going to shadow views at LOD0, because URP has no shadow LOD. Removing redundant vertices on flat panels is therefore one of the few GPU-side wins available. Generated boxes and lofts should dissolve coplanar edge loops before export, and the shapebake normal maps should carry bevels rather than geometry.

`Mesh.CombineMeshes` merges into one submesh only when told to. It does not group inputs by material, needs CPU-readable meshes, and needs `IndexFormat.UInt32` above 65,535 vertices ([CombineMeshes 6.2](https://docs.unity3d.com/6000.2/Documentation/ScriptReference/Mesh.CombineMeshes.html)). With the table, grouping by material is no longer needed: all opaque parts on `Stealth/Surface` become one submesh.

Two cautions apply to merging. A merged mesh is culled by its total bounds, so merge within a room, never across rooms. Run-time merged meshes are unique per instance, which wastes the GPU Resident Drawer's strength of instancing one shared mesh ([GPU Resident Drawer 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/urp/gpu-resident-drawer.html)). The fix is a cache keyed by (prefab, style), so every identical door in a house shares one leaf mesh. Mesh LOD and static batching do not mix: static batching always uses LOD0 ([Mesh LOD 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/lod/mesh-lod-introduction.html)). Neither matters here unless Mesh LOD is adopted later.

### What each part of a door becomes

| Part | Today | After | How |
|---|---|---|---|
| Frame (ClinicFrame, frame metal, hinge knuckles on frame) | ~10 renderers | 0 own renderers | Merged into the room's `MeshBatcher` batch; material row per vertex |
| Leaf, its hinges, handles, lock body, Gold trim, PropAccent | ~15 renderers | 1 renderer, 1 submesh | Run-time merge after Dress; pivot at hinge; shared mesh per (prefab, style) |
| Lock lamps (LockLamp ×6) | 6 renderers | 0 extra | In the leaf mesh; vertex "lamp channel"; colour index and on/off in RSUV bits 19–31 |
| Door glass (×2) | 2 renderers | 0 or 1 | Opaque fake glass (dark, glossy, reflection probe) in the leaf submesh, or one transparent submesh |
| Animated handle (if kept) | own renderer | 0 extra | Static on the leaf, or rotated in the vertex shader around a per-vertex pivot with the angle in RSUV |

Lock lamps must live on the moving leaf, or on a small separate "state" renderer. If they are merged into the static room batch, they lose their per-renderer value. Light switches and ceiling-lamp housings follow the frame pattern. Their emissive parts either stay one renderer each with RSUV state, or read a per-room light-state buffer indexed by a per-vertex room number, which removes them entirely. Static window glass can merge per room into one transparent mesh, since flat panes in one room rarely need sorting against each other.

## Ranked recommendation for this project

All reductions below are derived from the stated corridor counts and part breakdown. **None has been measured.** The main-thread gain should scale roughly with the draws removed, because that thread is mostly URP preparing and submitting draws. Expect a share of the 6–8.5 ms, not a guaranteed figure, and measure it.

| # | Change | Effort | Expected reduction | Risk |
|---|---|---|---|---|
| 1 | **Measure one door and one corridor** in the Frame Debugger: draws per SRP batch, batch breaks between URP Lit and `Stealth/Surface`, depth prepass and shadow-view counts | Hours | Turns every estimate here into fact | None |
| 2 | **Move the flat-colour URP Lit materials to `Stealth/Surface`** with a scripted converter, keeping one shader variant | 1–3 days | SetPass calls and SRP batch breaks fall; draws unchanged. Prerequisite for 3–5 | Look shifts where Lit and Surface BRDFs differ; check with turntables |
| 3 | **Material table + per-vertex row** in `Stealth/Surface` (all passes, including ShadowCaster and DepthOnly), with a mode bit in RSUV; reserve bits 19–31 for state | 2–4 days | Enables 4–5; one extra texture fetch per pixel (the frame is CPU-bound) | Bit budget is tight; document the layout next to `ShapeMaps.Pack` |
| 4 | **Run-time part merge after Dress**: one mesh and one opaque submesh per rigid group (plus glass), cached per (prefab, style) | 3–5 days | Door 33 → 1–3 draws; door parts 71–253 → about 6–20 per view; also in every shadow view of the door | Code that finds child parts by name (DoorState, hinges, handles) must point at the merged groups |
| 5 | **Static parts into room batches, and room batches to one opaque submesh**: frames, switches, lamp housings, window frames | 2–4 days on `MeshBatcher` | Switches 16–46 → ~0, windows 13–49 → ~3–10, lamps 22–41 → ~4–10; every room batch drops from one draw per material to one | Bounds stay per room; RoomCulling granularity unchanged |
| 6 | **State without renderers**: lock and lamp colours in RSUV, room light state in a global buffer | 1–2 days | Lets lamps and switches stay merged | Must be set on every peer from replicated state (RSUV is not serialized) |
| 7 | **Glass**: opaque fake for door windows; one transparent mesh per room for static windows | 1 day | Removes 1–2 draws per door and most window glass draws | Look; robots' vision is physics-based, so no gameplay change expected |
| 8 | **Asset hygiene**: dissolve coplanar loops on generated flat surfaces; keep silhouettes; hide seams from main views | Ongoing in `Tools/Blender` | GPU triangles, notably in shadow views | Shapebake normals must still read |
| 9 | **Later**: trial the GPU Resident Drawer once shared merged meshes and no MPBs are in place; trims for architecture kits; per-model Substance-style unwraps only for hero props | Weeks | Instancing of identical doors and lamps into single draws | GRD gains vary; users report anything from none to regressions |

Rejected options:
- **UDIM.** No Unity support.
- **Palette UV collapse.** Destroys the UVs that wear and shape maps need.
- **Baking every generated model into its own texture set.** A new pipeline step plus memory, and it gains nothing over the table for flat colours.
- **Dithered glass.** Without TAA it shows as noise.
- **Static batching.** Incompatible with the GPU Resident Drawer, and Unity advises disabling it in URP ([Choose draw-call method 6.2](https://docs.unity3d.com/6000.2/Documentation/Manual/optimizing-draw-calls-choose-method.html)).

## Conclusion

The industry's real lesson is that "material" is a shading decision, not a mesh boundary. Studios moved it into textures, masks and IDs long ago, and they keep mesh boundaries only for motion, transparency and culling. This project arrived at the same place sideways: it already identifies each vertex's texture-array slice in merged meshes and already uses a batching-safe per-renderer value. Extending that to a per-vertex material row is a small step that turns the style system's per-part materials from a cost into free data.

The payoff compounds beyond doors. Once room batches are one submesh, the per-room shadow-only merges from the shadow plan become nearly free to build. The same merged-and-shared door meshes are exactly what the GPU Resident Drawer needs, should the remaining submission cost call for it.
