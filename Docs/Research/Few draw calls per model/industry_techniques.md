# Industry techniques for multi-part, multi-material props with one or few materials / draw calls

Research date: 2026-12-02. About 25 tool calls. Several primary sources could not be read: the GDC Vault (login wall), the Polycount wiki (connection refused), the Naughty Dog and Gears 4 PDFs (over 10 MB), and the Tripo3D page (HTTP 403 and 503). Where only secondary or community material was found, this is stated. Anything under "Inferences" is my reasoning or general knowledge, not a sourced claim.

## Trim sheets: how studios use them for hard-surface props and architecture

### Takeaway
A trim sheet is one texture set of horizontal strips that tile along one axis. Many meshes reuse it by laying out their UVs differently, so a whole kit shares one material. The best-documented studio case is Insomniac's "Ultimate Trim" (Sunset Overdrive, GDC 2015): strips with baked 45-degree bevel normals on 90-degree box edges, and a standard layout so materials can be swapped without changing UVs. I found no primary source for Naughty Dog, Star Citizen, Arkane, or Ubisoft trim practice.

### Cited Findings
- "The Ultimate Trim: Texturing Techniques of Sunset Overdrive", Morten Olsen (Insomniac), GDC 2015, Visual Arts track. The abstract describes it as a texturing technique "utilizing a certain trim layout and normal map structure" that addressed production speed, memory usage and performance. — [GDC Vault](https://gdcvault.com/play/1022323/The-Ultimate-Trim-Texturing-Techniques)
- Community reconstructions of the technique (secondary, Polycount threads summarised by search). A standard trim layout lets trim materials be swapped between assets without changing UVs. The sheet is a series of horizontal strips with 45-degree normal-map bevels, and each strip has roughly twice the vertical resolution of the previous one. The normal map is baked from a high-poly trim onto a plane. It suits 90-degree edges: on an already bevelled mesh the baked bevel folds onto itself and causes shading errors. Reported pitfalls are dark AO seams and padding questions. — [Polycount comment](https://polycount.com/discussion/comment/2618735/); [Polycount thread](https://polycount.com/discussion/192445/sunset-overdrive-uv-mapping-tips-for-3ds-max); [Polycount comment](https://polycount.com/discussion/comment/2793276)
- Justen Lazzaro's Substance "Ultimate Trim generator" (80.lv, 20 May 2019) exists because generating consistent 45-degree normal bevels by hand is slow. It supports up to 12 full-width and 12 partial-width trim segments, outputs a mask for each segment plus a height map, and takes a custom bevel input. — [80.lv](https://80.lv/articles/ultimate-trim-generator-for-substance)
- Roblox's "Mystery of Duvall Drive" showcase (official Roblox docs) treats trim maps as "simple repeatable textures" reused by laying out UVs differently. One wood trim set covered both furniture and architecture, and one packaged material was applied to every asset using that set. Trims should stay clean: assets needing heavy grime get a unique 1:1 map instead. Sizes: the leather trim uses a 1024 normal, a 512 base colour and a 256 roughness map, with no metalness map. Colour, roughness and metalness maps "can often be reduced 1–2x" without visible loss. The couch gets four colour variations from one material. — [Roblox Creator Docs](https://create.roblox.com/docs/resources/the-mystery-of-duvall-drive/materialize-the-world)
- 80.lv environment breakdowns (portfolio-scale, not AAA studio sources):
  - A Haussmann street where every piece of architecture and some props use the same trim sheet; copying the texel density of existing pieces keeps new pieces seamless. — [80.lv Haussmann](https://80.lv/articles/how-to-model-texture-a-moody-environment-featuring-architecture-of-haussmann-belle-epoque-styles)
  - A space-station kit: set texel density against a reference plane, then scale each UV shell to it and move it onto the right strip of the trim sheet. — [80.lv space station](https://80.lv/articles/see-how-to-set-up-a-space-station-modular-environment-with-maya-unreal-engine-5)
  - A sci-fi cockpit: topology is planned so each panel becomes its own UV island laid onto the trim, and trim parts should not be scaled because they were made to scale. — [80.lv cockpit](https://80.lv/articles/how-to-build-a-sci-fi-cockpit-for-a-game)
- A trim sheet is "the same as tile, but repeated in one direction" (horizontal or vertical). This comes from MY.GAMES' remaster blog. — [MY.GAMES](https://about.my.games/blog/397-trim-sheets-tilemaps-and-terrain-how-we-remaster-game-maps)
- Texel density is hard to keep uniform on trim-sheet meshes. One suggested mitigation is to keep trim textures low in surface detail so the disparity shows less (search-summarised, Roblox DevForum). — [Roblox DevForum](https://devforum.roblox.com/t/3171223)
- No primary source on Star Citizen (CIG) trim or layer practice turned up. The Substance magazine has a Star Citizen texturing article that I did not read. — [Adobe Substance magazine](https://www.adobe.com/products/substance3d/magazine/star-citizen-texturing-sci-fi-open-world-game-substance.html)
- Insomniac's Spider-Man GDC 2019 session on building Manhattan (Benno, Mullen, McAuliffe) covered materials, textures, models and Substance Designer. The 80.lv write-up does not mention trims. — [80.lv](https://80.lv/articles/spider-man-a-deep-dive-into-the-look-creation-of-manhattan)

### Inferences
- How one trim sheet holds several "materials": the sources show it two ways. One is a separate trim set per material family, as in Roblox's wood set and leather set. The other is per-strip masks, as the Lazzaro tool outputs, feeding a shader that assigns metal, paint or rubber values per strip, or simply strips painted with different albedo, roughness and metalness in the same texture set. A door could map its frame to a painted-metal strip, its handle to a chrome strip and its seal to a rubber strip, all inside one UV layout and one material. This works only if every part's surface reads well as tileable strip detail.
- Practical rule seen across breakdowns: choose one texel density per kit (often stated as pixels per metre) and scale UV shells to it. Strips are authored at real size and must not be scaled non-uniformly.

### Gaps
- Exact Ultimate Trim strip heights, density figures and memory savings: the slides are behind the GDC Vault login.
- Naughty Dog (Uncharted 4, The Last of Us Part II), Ubisoft, Arkane and CIG trim specifics: no primary source found in the time available.

## Texture atlases and shared UV layouts; mip bleeding, padding, tiling

### Takeaway
An atlas packs several parts' unique textures into one image, so the parts can share one material. Sub-rects cannot use hardware wrapping. The usual fix is to repeat in only one axis (trims), wrap UVs per sub-rect in the shader (which breaks mip derivatives), or use a texture array. Padding must cover the lowest mip level that will be sampled. At deep mips, padding stops working.

### Cited Findings
- Padding is "pretty much the universal solution" to atlas bleeding (Polycount). One Unreal forum user reports that about 20 px of padding on every side was enough. — [Polycount](https://polycount.com/discussion/comment/2335280); [UE forum](https://forums.unrealengine.com/t/lod-atlas-nearest-neighbor-preserve-hard-edges-mipmap/13424)
- Padding rule from a forum post (not verified against an authoritative source): the minimum padding is the filter's footprint at the coarsest mip used, times 2^n at each finer level. The same poster calls the Polycount wiki guidance vague. — [gamedev.net](https://nene.gamedev.net/forums/topic/699809-uv-maps-with-linear-filtering-problem)
- In Unity: "at mip 8 no amount of padding can overcome this". The poster recommends texture arrays, which avoid the padding, mip and 0–1 UV issues. A UV offset in the shader fixes only the first mip. — [Unity Discussions](https://discussions.unity.com/t/fundamental-flaw-in-unitys-mip-maps-and-atlased-textures/644618)
- Wrapping tiling UVs inside a sub-rect gives a seam that appears only with mipmaps. The cause is UV derivatives computed per 2x2 pixel quad across the discontinuity; the fix is explicit gradients (`textureGrad` or `SampleGrad`). — [gamedev.net](https://gamedev.net/forums/topic/713104-texture-bleed-when-using-tiling-mipmaps/5451510)
- Substance Painter's dilation (padding) "stretches" border pixels until they meet another island or the texture edge, to avoid wrong colours at lower resolutions. — [Adobe docs](https://experienceleague.adobe.com/en/docs/substance-3d-painter/using/technical-support/workflow-issues/export-issues/texture-dilation-or-padding)
- Unity texture arrays have no import pipeline: they are created from code, in the editor or at run time, and `Graphics.CopyTexture` fills slices. Shaders sample them with a float3 UV whose z is the slice index. All slices share size and format. — [Unity Texture2DArray](https://docs.unity3d.com/ScriptReference/Texture2DArray.html); [Unity manual 2021.3](https://docs.unity3d.com/2021.3/Documentation/Manual/class-Texture2DArray.html)

### Inferences
- Per-prop atlas versus per-kit atlas. A per-prop atlas means one unique UV layout and one texture set per prop: best quality and simple, but memory grows with every prop. A per-kit trim or atlas spreads one texture across many props: low memory and a single material across the kit, but parts must fit the strips. Many productions mix the two: a unique 1:1 texture for hero shapes, and trims or tiling materials for the rest (this matches the Roblox guidance above).
- For a door-sized prop sharing a texture with its handle, hinges and glass frame, a per-prop atlas with 8–16 px of padding at 1–2K is routine. Only tiling surfaces (wood grain over a 2 m door leaf) need a trim strip or the texture-array route.

### Gaps
- No studio-published padding numbers (for example "N px at 2K") were found beyond forum rules of thumb.

## UDIMs: what they are and engine support; relevance to door-sized props; the Tripo3D article

### Takeaway
UDIM puts UVs on a grid of 0–1 tiles (1001, 1002, …), each with its own image. It is a film and VFX standard for very large unique detail. Unreal supports it only through (Streaming) Virtual Texturing, where the tiles import as one VT asset and sampling costs more. Unity has no native UDIM support. For a door-sized game prop, UDIM brings no benefit over one texture set or an atlas, and it typically means one material slot or texture per tile.

### Cited Findings
- UDIM concept: each whole UV tile can have its own image map within the same surface (Foundry Modo docs). Blender documents the same workflow. — [Foundry](https://learn.foundry.com/modo/content/help/pages/uving/udim_workflow.html); [Blender manual](https://docs.blender.org/manual/en/dev/modeling/meshes/uv/workflows/udims.html)
- Unreal Engine: textures named `BaseName.####` (for example `MyTexture.1001.png`) import as a single Virtual Texture asset. This needs VT support enabled in Project Settings, VT Streaming on the textures and virtual samplers in materials. Tiles can have different resolutions, and Epic states that sampling a virtual texture costs more than a regular texture. — [Epic docs: Streaming Virtual Texturing](https://dev.epicgames.com/documentation/en-us/unreal-engine/streaming-virtual-texturing-in-unreal-engine)
- Unreal community reports: a UDIM shows only its first tile when VT is off (UE4 era), and a 2025 thread complains that "UDIMs are completely and utterly broken in 5.6". — [UE forum 2025](https://forums.unrealengine.com/t/udims-are-completely-and-utterly-broken-in-5-6/2602124); [UE forum VT](https://forums.unrealengine.com/t/virtual-textures-udim-support-cant-be-enabled/2674552)
- Unity: in an Adobe community thread (May 2024), a user finds Unity does not support UDIMs, and Adobe staff point to a workaround of plugging maps in manually. Older forum advice is to export one material slot per UDIM tile. Godot has a third-party "UDIM Shader Material". — [Adobe community](https://community.adobe.com/questions-59/udims-and-unity-aaarrghhh-629187); [UE forum (older)](https://forums.unrealengine.com/t/udim-textures-in-ue4/415978); [Godot asset](https://godotengine.org/asset-library/asset/2818)
- Adobe's Substance magazine has an article on texturing multi-UDIM heavy machinery and vehicles. I did not read it. — [Adobe](https://www.adobe.com/products/substance3d/magazine/texturing-multi-udim-assets-for-heavy-machinery-and-vehicles.html)
- **Tripo3D article** ("HD UDIM Workflow for Large Hard Surface Assets: A Practical Guide"). The page itself returned 403 and 503 errors, so this rests on search snippets only:
  - It argues UDIMs suit large, close-up hard-surface pieces (mechs, vehicles, architecture).
  - It advises seams along hard edges and panel lines, and trim sheets or vertex painting for repeating industrial parts such as pipes and rails.
  - It suggests using Tripo AI to generate a base texture from a blockout, claiming this "cuts days" off texturing.
  - Tripo publishes many sibling pages of the same template (UDIM for characters, "8K PBR for AI film assets").

  — [Tripo3D](https://www.tripo3d.ai/blog/explore/hd-model-udim-workflow-for-large-hard-surface-assets); [sibling page](https://www.tripo3d.ai/blog/explore/hd-model-udim-workflow-for-ultra-detailed-characters)

### Inferences
- **Reliability of the Tripo article:** it is vendor content-marketing (SEO, part of a templated series) that promotes the vendor's own AI tool. Its general advice (seams on hard edges, trims for repeating parts) is standard and correct. From the snippets it gives no engine-specific caveats: that Unity has no native UDIM, and that Unreal needs Virtual Texturing with its extra sampling cost. I could not read its full text, so I cannot rule out that it covers them. Treat it as a low-authority overview, not a production reference.
- **Relevance to this project (Unity 6, URP):** UDIM is not useful for a door-sized prop. A door, window or lamp fits easily in one 0–1 tile at 1–2K. In Unity, UDIM tiles would have to become separate materials (more draw calls, the opposite of the goal), a baked atlas, or a Texture2DArray with tile index → slice in a custom shader. The array is the only route that keeps one material, and it amounts to building our own "UDIM" from texture arrays.

### Gaps
- Full Tripo article text: blocked (403 and 503).
- No official Unity statement on UDIM was found; the "no native support" conclusion comes from community threads plus the absence of any UDIM mention in Unity's docs.

## Palette and gradient texture workflow (Synty, Kenney, "colour palette atlas")

### Takeaway
Low-poly asset makers point each face's UVs at a flat colour cell in one tiny texture, so a whole kit, or a whole game, uses one material, and recolouring means editing the palette. Smoothness, metal and emission per cell are handled by parallel tiny maps with the same layout, or by a separate material. I found no Synty or Kenney documentation confirming their exact conventions.

### Cited Findings
- Palette-atlas idea: one small texture of flat colour strips, each face's UV placed in a cell, giving "one material and one draw call per asset instead of one per colour". Editing cell N recolours every object that uses it. Removing a colour shifts the later cells, which is the one edit that is not free. Use point (nearest) filtering, and keep strips wider than 1 px so filtering does not bleed between them. — [Low Poly Palette docs](https://superhivemarket.com/products/low-poly-palette/docs); [Swatch Kit](https://superhivemarket.com/products/swatch-kit); [Swatch Kit FAQ](https://superhivemarket.com/products/swatch-kit/faq)
- Swatch Kit's case for the method: the alternative is "dozens of materials", which is slow in engines and tedious to recolour. — [Swatch Kit](https://superhivemarket.com/products/swatch-kit)
- "UV Colorize": models are coloured not by materials, vertex colour or painting, but by one material with a PNG palette and UVs shifted onto the colours. — [GitHub UV-Colorize](https://github.com/RouBroeck/UV-Colorize)
- Synty-related tooling: the Unity Asset Store tool "Palette Fusion" merges solid-colour palettes into one texture and material, and demonstrates it on Synty models. A user importing Synty models notes they come without MTL files, so they show a single white material until the palette texture is assigned. — [Palette Fusion](https://assetstore-fallback.unity.com/packages/tools/painting/palette-fusion-texture-color-palette-optimizer-compressor-217131); [itch.io](https://itch.io/t/814630/importing-synty-polygon-models)
- Godot "Atlas Recolor" exists to recolour KayKit, Tiny Treats and Kenney atlas textures, which implies those packs use shared colour atlases. — [Godot asset library](https://godotengine.org/asset-library/asset/4780)
- A "palette and gradient texturing" guide for a crate series covers unwrapping UVs into palette and gradient cells. — [themattempire gitbook](https://themattempire.gitbook.io/documentation/asset-creation/the-crate-series/palette-and-gradient-texturing/unwrapping-uvs)

### Inferences
- Per-cell PBR: the usual approach (general knowledge, not sourced here) is extra tiny maps with the identical cell layout: metallic and smoothness packed in one map, emission in another. Alternatively, emission goes to a separate small material. Gradient cells (vertical ramps) give cheap fake AO or height shading.
- The look is flat, stylised colour. It does not match a realistic PBR stealth game unless it is combined with a detail or tiling layer.

### Gaps
- No official Synty or Kenney pipeline documentation was found.

## Vertex colour / material-ID masks, layered materials, and when studios split meshes

### Takeaway
AAA studios ship layered materials. A small number of tiling material layers is blended by vertex colour or masks (Naughty Dog's blend shaders; Ready at Dawn up to 4 layers). Mask-driven layering is also cooked down for speed (Gears of War 4's "Smelter"). Material IDs stored in vertex colour or an RGBA mask let one draw call carry several material responses. Meshes are still split for moving parts, transparency, different shaders, culling and LOD; I found no source listing these rules, so that part is inference.

### Cited Findings
- "The Technical Art of Uncharted 4" (SIGGRAPH 2016, Brinck, Maximov and Jiang): rendering and shader features by Naughty Dog's tech artists. The paper is online, but its PDF was too large to fetch. — [SIGGRAPH archive](https://history.siggraph.org/learning/the-technical-art-of-uncharted-4-by-brinck-and-maximov); [paper index](https://advances.realtimerendering.com/other/2016/naughty_dog/index.html)
- A secondary article on Ready at Dawn's The Order: 1886 describes vertex colours plus height maps blending up to four material layers at run time, "similar to" Naughty Dog's blend shaders on Uncharted. — [Medium / GameTextures](https://medium.com/gametextures/breaking-down-the-order-1886-596621d27ac1)
- "Gears of War 4: Creating a Layered Material System for 60fps" (SIGGRAPH 2017, Penty and Wong, The Coalition):
  - Artists layer "dozens of materials" with full tuning control; the result is cooked in-engine by a material cooker called the "Smelter" for efficient run-time use.
  - Their motivation: exposing full material controls is too costly at 60 fps.

  — [SIGGRAPH archive](https://history.siggraph.org/learning/gears-of-war-4-creating-a-layered-material-system-for-60fps)
- In the generic Unreal layered-material workflow, an RGB or RGBA mask texture holds one channel per material, and you need one fewer mask than materials. Unreal's newer Material Layers is a GUI for the same idea. — [UE layered-material tutorial](https://3dreference.notion.site/Multi-Material-Layer-Blending-0c1e486963cd4a868950920bf30e6373); [Epic docs: Material Layers](https://dev.epicgames.com/documentation/unreal-engine/using-material-layers-in-unreal-engine)
- Cyberpunk 2077 uses a "multilayered" material: a mask set selects which layer (from a material library) applies where (modding docs, secondary). — [CDPR modding docs](https://github.com/CDPR-Modding-Documentation/Cyberpunk-Modding-Docs/blob/main/for-mod-creators-theory/materials/multilayered/README.md)
- Splash Damage, Gears Tactics (80.lv, 11 Aug 2020): run-time "Climate Aware" and "Temperature Aware" material systems use procedural, vertically projected masks plus height maps for wetness and burn. Painting puddles in vertex colour per tile "was not an option". Fire influence per mesh is capped to the 4 nearest sources, and soot uses deferred decals for performance. — [80.lv](https://80.lv/articles/how-splash-damage-built-efficient-material-systems-for-gears-tactics)
- A UE5 plugin unpacks 9 scalar ID masks from one RGBA vertex-colour layer. — [80.lv](https://80.lv/articles/breakdown-vertex-color-to-id-masks-ue5-plugin)
- Valve Source's `$tintmasktexture` uses a mask to limit which parts of a texture take the per-object tint colour, an early example of mask plus per-instance parameter. — [Valve Developer Wiki](https://developer.valvesoftware.com/wiki/$tintmasktexture)

### Inferences
- I found no sources on Sea of Thieves, Astroneer, Townscaper or Teardown material-ID practice. From general knowledge, Teardown is voxel-based with a palette per object, so it is not comparable. Treat these as unverified.
- When studios split meshes anyway (general practice):
  - moving or animated parts that are not skinned: door leaf versus frame, a switch toggle;
  - transparency or glass, which needs its own pass and sorting;
  - a genuinely different shader (emissive screens, foliage, decals);
  - different LOD or culling needs (small details culled earlier);
  - parts that must be hidden or destroyed independently.

## Lamp and switch state changes without separate meshes

### Takeaway
The usual pattern is an emissive or tint mask (a vertex colour channel or a mask texture), plus a per-instance or per-renderer parameter (colour, intensity) set at run time. Valve's tint mask and Unity's per-instance properties are documented forms of this.

### Cited Findings
- Unity supports per-instance shader properties (for example colour) for GPU instancing. If an instance lacks the property, the value comes from the material. — [Unity 6.6 manual](https://docs.unity3d.com/Manual/gpu-instancing-per-instance-properties.html)
- Unity's SRP Batcher (URP and HDRP) "reduces the CPU time Unity requires to prepare and dispatch draw calls for materials that use the same shader variant". It reduces render-state changes, not the number of draw calls: "You can still use as many different materials with the same shader as you want." Material data persists in GPU constant buffers. Not supported in the Built-in pipeline. — [Unity 6.0 manual: SRP Batcher](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/srpbatcher/srpbatcher)
- Valve's `$tintmasktexture` confines per-object tint to masked regions. — [Valve Developer Wiki](https://developer.valvesoftware.com/wiki/$tintmasktexture)
- In Filament, emissive acts as extra diffuse albedo and is "mostly useful" with HDR and bloom. — [Filament materials](https://google.github.io/filament/main/materials.html)

### Inferences
- For a lamp: put the bulb or shade region in a vertex-colour channel (or an emission mask in the texture). In the shader, emission = mask × _EmissionColor × _Intensity, with the colour set per renderer.
- In Unity URP, a `MaterialPropertyBlock` per renderer is the classic tool, but my understanding (not confirmed on the fetched page) is that it can make the renderer incompatible with the SRP Batcher. Alternatives:
  - a few material variants (lamp on, off, red), which the SRP Batcher handles cheaply as long as they share a shader variant;
  - a per-instance property under GPU instancing.

## Trade-offs and recommendations for indie projects

### Takeaway
In Unity URP, the SRP Batcher makes "many materials with one shader variant" cheap on the CPU. Material count matters less than shader-variant count and draw-call count. Merging a prop's parts into one mesh with one material cuts draw calls. Trims and palettes cut memory and authoring effort, at the cost of uniqueness. Layered or mask shaders shift cost from CPU and memory to GPU ALU and samplers, which The Coalition says is too expensive uncooked at 60 fps.

### Cited Findings
- SRP Batcher batches by shader variant, not material: "use as few shader variants as possible". — [Unity SRP Batcher](https://docs.unity.com/en-us/engine/6000.0/manual/analysis/graphics-performance-profiling/in-urp/reduce-draw-calls-urp/srpbatcher/srpbatcher)
- Layered materials are costly at run time unless cooked (Gears 4). — [SIGGRAPH archive](https://history.siggraph.org/learning/gears-of-war-4-creating-a-layered-material-system-for-60fps)
- Virtual-texture (UDIM) sampling is more expensive than a regular sample. — [Epic docs](https://dev.epicgames.com/documentation/en-us/unreal-engine/streaming-virtual-texturing-in-unreal-engine)
- Trim maps reduce texture memory, and a unique 1:1 map is used where wear or grime must be specific. — [Roblox Creator Docs](https://create.roblox.com/docs/resources/the-mystery-of-duvall-drive/materialize-the-world)

### Inferences (my synthesis for a Unity 6 URP indie stealth game)
- **Cheapest win:** each Unity submesh is its own draw call. Within a prop, merge static parts that share a shader into one submesh with one material: one texture set via a per-prop atlas, or trim strips. Keep separate meshes only for moving parts (door leaf, handle if animated), glass, and emissive parts that need their own shader or state.
- **For a realistic look:** combine a shared kit trim sheet (frames, mouldings, panels, metal strips) with a small per-prop unique atlas for hero details (handles, switch plates). Use one PBR shader everywhere, so the SRP Batcher keeps state changes low even with several materials.
- **For states (lamp colour, switch LED):** use a vertex-colour emission mask with a per-renderer colour, or a few material variants of the same shader.
- **Skip:** UDIM in Unity, and a fully palette-collapsed approach for realistic props. Use a palette texture only for small flat-colour parts (cables, LEDs, buttons) inside an atlas.
- **Authoring effort:**
  - Trims need upfront planning: layout, texel density, bevel bakes.
  - Atlases need padding discipline: 8–16 px at 2K is the usual community figure, and more if low mips show bleed.
  - Layered or mask shaders need tech-art time and add GPU cost.
