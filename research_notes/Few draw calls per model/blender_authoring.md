# Blender-side authoring for one-material props (Blender 4.2–5.x, Python, FBX to Unity)

Source notes. "RNA dump" below means: on 2026-12-02 I ran headless Blender 5.3.0 (the build installed on this machine,
`C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe`, hash 02f0899d78e3) and printed each operator's RNA
properties (`op.get_rna_type().properties`). That is a primary source for the 5.3 API. It is not proof that a parameter
existed in 4.2. docs.blender.org returned HTTP 403 to the fetch tool, so I could not quote the online manual or API pages.
"FBX exporter source" means the bundled `5.3/scripts/addons_core/io_scene_fbx/export_fbx_bin.py`, which I read directly.
"Join test" means a headless 5.3 script that joined three cubes named Body / Accent / Eye.

The project already uses some of this: `Tools/Blender/shapebake.py:193` and `humanlib/build.py:175` call
`uv.pack_islands(rotate=True, margin_method="FRACTION", margin=…, scale=True)`. `edgebake.py:67` and `humanlib/build.py:289`
bake through `EMIT` and `NORMAL`. `enrich.py` and `humanlib/build.py` create FLOAT_COLOR colour attributes.

## 1. Baking several materials of one object into one texture set

### Takeaway
Use Cycles `bpy.ops.object.bake`. Each material needs an active Image Texture node that points to the same target image,
and `use_clear=False` must be set after the first pass. The 5.3 bake has no Metallic or Base Color pass. For albedo, use
`DIFFUSE` with only the Color filter. For metal, smoothness, masks or anything else, rewire each material into an Emission
shader and bake `EMIT`. This rewiring is the standard workaround, and the project's bake scripts already rely on it.
Pack the UVs with `uv.pack_islands` using `margin_method='FRACTION'`. Set the bake `margin` in pixels, large enough for
the mip levels the asset will actually show.

### Cited Findings
- 5.3 `bpy.ops.object.bake` parameters (RNA dump):
  - `type` ∈ {COMBINED, AO, SHADOW, POSITION, NORMAL, UV, ROUGHNESS, EMIT, ENVIRONMENT, DIFFUSE, GLOSSY, TRANSMISSION}. There is **no METALLIC and no BASE_COLOR/ALBEDO type**.
  - `pass_filter` ⊂ {NONE, EMIT, DIRECT, INDIRECT, COLOR, DIFFUSE, GLOSSY, TRANSMISSION}.
  - `margin` (int px, default 16) and `margin_type` ∈ {ADJACENT_FACES, EXTEND} (default EXTEND).
  - `use_selected_to_active`, `cage_extrusion`, `max_ray_distance`, `use_cage`, `cage_object`.
  - `normal_space` ∈ {OBJECT, TANGENT}, with `normal_r/g/b` axis swizzles.
  - `target` ∈ {IMAGE_TEXTURES, VERTEX_COLORS}, `save_mode` ∈ {INTERNAL, EXTERNAL}, `use_clear` (default False), `use_split_materials`, `uv_layer` (override of the active UV map).
  - The same settings persist on `scene.render.bake` (`BakeSettings`), which also has `view_from` ∈ {ABOVE_SURFACE, ACTIVE_CAMERA}. — RNA dump (Blender 5.3.0)
- `target='VERTEX_COLORS'` lets a bake write straight into a colour attribute instead of an image. This suits per-part PBR values (see §3). — RNA dump
- Multi-material to one image: add an Image Texture node with the same new image to every material, select it as the active node in each, and bake. If the image clears between parts, untick Clear Image. Cycles fails with "no active image" if some material lacks the node. A fallback is to duplicate and re-unwrap the object, give it one material, and bake Selected to Active. — [BlenderArtists thread](https://blenderartists.org/t/can-i-bake-multiple-materials-on-an-object-into-a-single-texture/1342354)
- No native Metallic bake. Common workarounds: connect Metallic into Roughness and bake ROUGHNESS, or route the value through Emission. A Blender devtalk post calls the emission route the "ugly workaround" used for unsupported channels. — [devtalk: Metallic option for Cycles baking](https://devtalk.blender.org/t/metallic-option-for-cycles-baking/20920); [devtalk: we need albedo, metallic…](https://devtalk.blender.org/t/texture-baking-we-need-albedo-metallic-specular-subsurface-scattering-amount-and-subsurface-scattering-color/25635)
- A bug report says metallic=1 materials bake black in DIFFUSE/COMBINED. That is why albedo of metals needs the Color-only filter or an emission rewire. — [Blender bug T69826](https://developer.blender.org/T69826)
- 5.3 `bpy.ops.uv.pack_islands` parameters (RNA dump):
  - `rotate` (bool, default True) and `rotate_method` ∈ {ANY, CARDINAL, AXIS_ALIGNED, AXIS_ALIGNED_X, AXIS_ALIGNED_Y}.
  - `scale` (bool), `merge_overlap` (bool).
  - `margin_method` ∈ {SCALED, ADD, FRACTION} (default SCALED) and `margin` (float 0..1, default 0.001).
  - `pin` and `pin_method` ∈ {SCALE, ROTATION, ROTATION_SCALE, LOCKED}.
  - `shape_method` ∈ {CONCAVE, CONVEX, AABB} (default CONCAVE).
  - `udim_source` ∈ {CLOSEST_UDIM, ACTIVE_UDIM, ORIGINAL_AABB, CUSTOM_REGION}.
- History of these options: the Add / Scaled / Fraction margin modes date from 3.3–3.4, with Fraction added in 3.4 as a slower, exact option. The shape option (Bounding Box / Exact (concave) / Convex hull) came in 3.6. — [3.6 modeling release notes](https://wiki.blender.org/release_notes/3.6/modeling/); [commit: margin as a fraction](https://developer.blender.org/rBc2256bf7f714bbd41388af3e184b3d84b496fbf3)
- A 4.0-beta bug report says islands rotated even with Rotate disabled. Pass `rotate=False` explicitly, or `rotate_method='CARDINAL'` to allow only 90° steps (useful for trims and stripes). — [issue #113139](https://projects.blender.org/blender/blender/issues/113139)
- Other 5.3 UV operators (RNA dump):
  - `uv.average_islands_scale(scale_uv, shear)`: equalises texel density before packing.
  - `uv.smart_project(angle_limit, margin_method, rotate_method, island_margin, area_weight, correct_aspect, scale_to_bounds)`.
  - `uv.lightmap_pack(PREF_PACK_IN_ONE, PREF_MARGIN_DIV…)`.
  - `uv.arrange_islands`, `uv.align_rotation`, `uv.randomize_uv_transform`.
- Padding for mipmaps:
  - Practitioner guidance is about 16 px at 4096² as a minimum that is seamless for roughly 4 mips, or 32 px as the safer value.
  - Padding means bleed per island, not the gap between islands.
  - A GameDev.net post argues the wiki numbers are suggestions, not a proof, and that what is needed depends on the coarsest mip that will be sampled.
  - — [Polycount: padding](https://polycount.com/discussion/191707/padding); [Polycount comment](https://polycount.com/discussion/comment/1943725); [GameDev.net thread](https://nene.gamedev.net/forums/topic/699809-uv-maps-with-linear-filtering-problem); [Substance Painter: dilation/padding](https://experienceleague.adobe.com/en/docs/substance-3d-painter/using/technical-support/workflow-issues/export-issues/texture-dilation-or-padding)
- Add-ons:
  - **SimpleBake** (paid): a "merged bake" of several objects into one shared texture set, plus "bake to target" with ray distance and cage. It reads mixes of Principled BSDF and Emission. Alpha and "multiple objects to one texture set" cannot be combined, and users report that PBR mode ignores the Bake-tab settings. — [Superhive listing](https://superhivemarket.com/products/simplebake---simple-pbr-and-other-baking-in-blender-2?search_id=49702049); [BlenderArtists thread](https://blenderartists.org/t/addon-simplebake-simple-pbr-and-other-baking-in-blender-2-8/1186081)
  - **Material Combiner** (free, GitHub Grim-es): atlases diffuse colours and textures to cut draw calls. You set the atlas size and the size of each texture, and colour-only materials get 32 px. Normal and specular combining exists only in old version 2.0.3.3, and UV-bounds splitting only in 1.1.6.3. It depends on node names, so a non-English UI breaks it. — [GitHub README](https://github.com/Grim-es/material-combiner-addon)
  - Others found but not evaluated: Principled Baker, PBR Texture Bakery, Easy Bake, Texture Atlas (PBR packing), Lazy Atlas. — search results above, e.g. [Texture Atlas — PBR](https://superhivemarket.com/products/texture-atlas--pbr)

### Inferences
- A scripted recipe for a script-built prop. These are inference steps that combine the findings above:
  1. Join the parts (§5).
  2. Add a new UV map named e.g. `Bake`, keeping the original UVs for the detail maps. Run `average_islands_scale` and then `pack_islands(margin_method='FRACTION', margin≈pad_px/size, shape_method='CONCAVE')`.
  3. Create one image per output.
  4. For each pass, put an Image Texture node bound to the pass image into every material and make it `nodes.active`.
  5. Bake the passes:
     - albedo: `bake(type='DIFFUSE', pass_filter={'COLOR'}, margin=pad, use_clear=…)`
     - normal: `bake(type='NORMAL', normal_space='TANGENT')`. Unity is +Y (OpenGL), so keep POS_Y.
     - roughness: `bake(type='ROUGHNESS')`
     - metal, smoothness, emission mask: temporarily link the wanted input into an Emission node feeding the Material Output, then `bake(type='EMIT')`.
     - emission: `EMIT` with the original wiring.
  6. Pack the channels in numpy or the compositor to match the target (URP Lit wants metal in R and smoothness in A).
  7. Replace all slots with one material and set the active UV to `Bake`.
- Baked parts that keep their own detail maps (shapebake output) bake correctly as long as their source UV map is used by their node trees and the target image is addressed through `uv_layer='Bake'`. This needs a check that the Image Texture nodes of the source maps name their UV map explicitly (UV Map node). Otherwise they would read the active or render UV, which after the switch is `Bake`. (Inference; this is a likely pitfall.)
- For flat-colour parts, baking is overkill. A palette or vertex colour (§2, §3) gives the same result with no texture memory.

### Gaps
- I could not confirm from documentation in which version (4.0–4.2) `rotate_method` was added to `pack_islands`. 5.3 has it, and the online API pages returned 403.
- No authoritative source gives an exact padding formula. The numbers above are forum consensus.
- I did not verify SimpleBake's current version features beyond its store listing.

## 2. Palette workflow (collapse a face's UVs into a colour cell)

### Takeaway
I found no maintained standard add-on for this. It is a short bmesh script: for each face, take `material_index` (or the
part name), look up a cell in an N×N palette image, and write every loop UV of that face to the cell centre (or shrink it
into the cell with an inset). Smoothness, metal and emission per cell go into parallel palette images that share the same
cell layout, or into a second channel set (§3).

### Cited Findings
- After join, `material_index` per polygon identifies the source part: Body=0, Accent=1, Eye=2, six faces each in the test. Materials and UV maps are merged by name. — Join test (Blender 5.3)
- Material Combiner already does "colour-only material → small solid patch in the atlas" (32 px per colour material), which is a palette-like atlas. — [GitHub README](https://github.com/Grim-es/material-combiner-addon)
- `pack_islands` with `udim_source='CUSTOM_REGION'` exists in 5.3. It can pack the islands of one part into one rectangle of the atlas, so a textured part and palette cells can share one sheet. — RNA dump

### Inferences
- Script sketch (inference):
  ```python
  bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.get("Bake") or bm.loops.layers.uv.new("Bake")
  for f in bm.faces:
      cx, cy = cell_center(f.material_index)        # (i % N + .5)/N, (i // N + .5)/N
      for l in f.loops: l[uv].uv = (cx, cy)
  bm.to_mesh(me)
  ```
- With point UVs, mips never bleed as long as cells are at least 2^k px for the lowest mip used. Example: an 8×8 palette of 16 px cells at 128² stays clean down to the 8² mip. Use point or bilinear filtering with cells of 4 px or more and sample at the cell centre.
- Per-cell PBR encoding options:
  - (a) A second small texture with the same grid: R=metal, A=smoothness (URP MetallicGloss layout), and G or B for an emission mask or AO.
  - (b) An emission colour palette as a third grid.
  - (c) Put roughness/metal in vertex colour and keep only albedo in the palette.
- Parts with baked detail maps cannot be collapsed to a point. They keep a real island. A mixed sheet has a region for detail islands (packed with CUSTOM_REGION) plus a palette strip.

### Gaps
- I found no add-on or published script specifically for "material → palette cell" in Blender 4.x/5.x. Gradient/palette add-ons exist on markets but were not checked.

## 3. Material ID / PBR parameters in vertex colours or extra UV channels

### Takeaway
The FBX exporter writes **every** colour attribute and **every** UV map. UV maps are 2D, stored as float32 in Blender and
written as float64. Colours are written as the sRGB or linear float value depending on `colors_type`. Unity does not
convert mesh vertex colours to linear in a linear-space project, so for data (IDs, metal, smoothness) export with
`colors_type='LINEAR'` and treat the values as raw data in the shader. For exact integer IDs, an extra UV channel is safer
than 8-bit colour.

### Cited Findings
- 5.3 `export_scene.fbx` options (RNA dump):
  - `colors_type` ∈ {NONE, SRGB, LINEAR} (default SRGB) and `prioritize_active_color` (default False). The tooltip says it puts the active colour first "since some other software can discard other color attributes besides the first one".
  - `mesh_smooth_type` ∈ {OFF, FACE, EDGE, SMOOTH_GROUP} (default OFF = "Normals Only") and `use_tspace`.
  - `use_triangles`, `use_custom_props`, `batch_mode` ∈ {OFF, SCENE, COLLECTION, SCENE_COLLECTION, ACTIVE_SCENE_COLLECTION}.
  - `apply_scale_options`, `bake_space_transform` (marked experimental), `object_types`, `axis_forward` (-Z) and `axis_up` (Y).
- FBX exporter source (5.3, `export_fbx_bin.py` lines 1303–1395):
  - Colours: `vcolnumber = len(me.color_attributes)`. With `SRGB` it reads the `color_srgb` property, otherwise the raw `color`. Each layer is written as `LayerElementColor` ByPolygonVertex/IndexToDirect. POINT-domain colours are expanded to per-corner. Byte colours are read as float32 and written as float64.
  - UVs: every `me.uv_layers` entry is written as `LayerElementUV` index 0..n, named after the UV map, ByPolygonVertex.
  - Tangents (`use_tspace`) are computed per UV map, and only for tri/quad meshes. The exporter warns and skips tangents if a polygon has more than 4 vertices.
- Colour attribute API (5.3): `geometry.color_attribute_add(domain ∈ {POINT, CORNER}, data_type ∈ {FLOAT_COLOR, BYTE_COLOR})`, or `me.color_attributes.new(name, type, domain)`. Both value types expose `color` (linear) and `color_srgb`. — RNA dump and join test
- Generic attribute data types in 5.3 include FLOAT, INT, FLOAT2, FLOAT4, INT8, INT32_2D, BYTE_COLOR and FLOAT_COLOR. Only colour attributes and UV maps (FLOAT2 on the CORNER domain) reach FBX through the paths above. — RNA dump; FBX exporter source
- Version history: 3.2 made colour-attribute values scene-linear. Before 3.4, FBX exported only Face Corner + Byte colours, and 3.4 broadened that to all domains and types. Older exporters wrote only the first layer, which is the problem `prioritize_active_color` was added for. — [issue #104214](https://projects.blender.org/blender/blender-addons/issues/104214); [issue #104827](https://projects.blender.org/blender/blender/issues/104827); [devtalk sRGB/Linear FBX](https://devtalk.blender.org/t/srgb-linear-color-values-and-fbx-exports/10049) (FBX does not specify the colour space)
- Unity: "everything outside of UI does not do color conversion" of vertex colours in linear projects, so vertex colours do not match between linear and gamma. The shader must linearise if a value is meant as a colour. — [Unity issue tracker](https://issuetracker.unity3d.com/issues/meshrenderer-inconsistent-vertex-colors-when-using-linear-color-space); [Unity forum](https://discussions.unity.com/t/linear-color-space-same-color-supplied-once-as-vertex-color-once-as-a-shader-property-different-results/167094)
- Unity UV channels: `Mesh.SetUVs(channel 0..7)` map to TEXCOORD0..7 and accept Vector2, 3 or 4. — [Unity 6.6 Mesh.SetUVs](https://docs.unity3d.com/ScriptReference/Mesh.SetUVs.html)
- Flat shading and split normals in 4.1+: Auto Smooth was replaced by the "Smooth by Angle" modifier node group. A mesh now behaves like Auto Smooth at 180°, and custom normals are used when present. — [4.1 modeling release notes](https://developer.blender.org/docs/release_notes/4.1/modeling/). In 5.3, `object.shade_flat(keep_sharp_edges)` and `object.shade_auto_smooth(use_auto_smooth, angle)` exist, and the mesh exposes `normals_domain` (FACE / POINT / CORNER) and `corner_normals`. — RNA dump and join test

### Inferences
- An 8-bit colour stores IDs exactly up to 256 per channel. Exported as float64 and stored by Unity at 8 bits (UNorm8) or 32-bit float depending on import settings, k/255 round-trips if the shader decodes with `round(c*255)`. Store IDs at cell centres, e.g. (k+0.5)/N, so that rounding cannot flip a value. With `colors_type='SRGB'`, raw data values would be gamma-encoded on export, so use LINEAR for data.
- An extra UV map (e.g. named `PBR`: u = metal, v = smoothness, or u = ID) exports as float and arrives as UV1 (TEXCOORD1) if it is the second map. It is precise and immune to the colour-space problem. Cost: 8 bytes per vertex. Two maps give 4 scalars. Unity imports FBX UV sets as 2D, so a third or fourth component needs another map. That FBX UV sets import as 2D is my inference; the Unity docs found only cover the API.
- Constant per-part values do not interpolate across faces, because a part's faces are all the same value. Faces on a part boundary already have split corners after joining separate parts, since they were separate meshes. So vertex attributes do not bleed across part seams. If parts are merged with `remove_doubles` they would bleed, so do not weld parts that have different IDs.
- Keep the default FBX `mesh_smooth_type='OFF'` (Normals Only) and set "Normals: Import" in Unity. Then Blender's corner normals (flat, Smooth by Angle or custom) carry over. Apply or keep the Smooth by Angle modifier with `use_mesh_modifiers=True`.

### Gaps
- No official Unity documentation states how FBX vertex colours are stored (UNorm8 vs float) or whether the importer does any colour-space conversion. The tracker entries are bug reports, one marked Won't Fix. This needs a test import in Unity 6.6.
- I did not verify how Unity orders several FBX UV sets (by layer index, presumably).

## 4. Trim sheets in Blender

### Takeaway
Trim authoring is either manual or done with an add-on. Fitting by script is simple: select the faces of an island, compute
the island's UV bounding box, and scale and translate it into the trim rectangle (u0..u1, v0..v1). Optionally stretch only
along the trim axis, and rotate by 90° steps (`pack_islands(rotate_method='CARDINAL')` or `uv.align_rotation`) so that the
long side runs along the strip.

### Cited Findings
- **PropGon UV Trim** (free, on the Blender Extensions platform, GPL-3 source on GitHub): Trim Layout defines divisions, and Fit to Trim snaps a selected island into a trim slot. — [extensions.blender.org](https://extensions.blender.org/add-ons/propgon-uv-trim/); [docs](https://superhivemarket.com/products/propgon-uv-trim/docs)
- **Trim Mapper** (paid, 4.2 LTS+): "Trim Unwrap" does seam by angle, unwrap, rectify to a rectangle, orient and stack. It also opens closed loops such as pipes. — [Superhive](https://superhivemarket.com/products/trim-mapper)
- **TrimForge** (paid): a Fit snap mode with uniform scale that keeps the aspect ratio. — [Superhive docs](https://superhivemarket.com/products/trimforge--trim-sheet-workflow/docs)
- **TrimSlayer** (paid): fit to trim cell, which splits, cuts and packs. — [Superhive](https://superhivemarket.com/products/trimslayer)
- **Trimmer** (free extension): simple trim texturing with 90° rotation of fitted trims. — [extensions.blender.org](https://extensions.blender.org/add-ons/trimmer/)
- **UVToolkit** (extension): a general UV toolset. Search results did not show any trim-fit feature. — [extensions.blender.org](https://extensions.blender.org/add-ons/uv-toolkit/reviews/?page=2)
- 5.3 UV helpers usable in a script: `uv.align_rotation(method, axis)`, `uv.arrange_islands`, `pack_islands(udim_source='CUSTOM_REGION', rotate_method='CARDINAL'|'AXIS_ALIGNED_X'…)`. — RNA dump

### Inferences
- Trims mostly suit modular level pieces (rails, panels, edge strips). A single prop gains less from a shared trim than from its own bake, unless many props share it. Shared sheets also let several props batch with one material (inference).
- Script recipe:
  1. Seam along the strip edges.
  2. Run `uv.unwrap`, then follow active quads or rectify.
  3. Rotate the island so its long axis is U.
  4. Scale V to the trim height, keeping U at texel density so it tiles along U if the trim repeats horizontally.
  5. Offset V into the trim row.
  A trim must run edge to edge in U for wrapping to work, and in V it needs padding to the neighbouring trim.

### Gaps
- I found no add-on called "Trim tools" as such. The feature lists above come from store and extension pages, not from testing.

## 5. Joining parts, pivots and multiple objects

### Takeaway
`bpy.ops.object.join()` keeps the **active** object's name, origin and transform. It concatenates material slots and
merges UV maps by name, so a part without a same-named map gets an empty one. Join the rigid group per moving part:
frame and leaf (door), body and lid. Keep each moving part as its own object, with its origin at the hinge, parented to the
static root. Then export the hierarchy in one FBX, so Unity gets child transforms to rotate.

### Cited Findings
- Join test (5.3): after joining Body (active), Accent and Eye, the result was named "Body" at Body's location. Materials were [Body, Accent, Eye], UV maps were ["UVMap", "Other"] (merged by name, the extra map kept), and `material_index` per source part was 0/1/2. `object.join` takes no parameters in the RNA dump.
- `object.origin_set(type ∈ {GEOMETRY_ORIGIN, ORIGIN_GEOMETRY, ORIGIN_CURSOR, ORIGIN_CENTER_OF_MASS, ORIGIN_CENTER_OF_VOLUME}, center)`: place the 3D cursor on the hinge axis, then use `ORIGIN_CURSOR`. — RNA dump
- FBX export settings: `use_space_transform` (default True) writes axis conversion into object rotations. `bake_space_transform` bakes it into the mesh data and is flagged "experimental, known broken with armatures". `object_types` filters to MESH/EMPTY, and `batch_mode` gives one file per collection. — RNA dump
- The project's exporters already use `apply_scale_options="FBX_SCALE_ALL"`, `axis_forward="-Z"`, `axis_up="Y"`, and `bake_space_transform=True` for static meshes (`Tools/Blender/human.py:1581`). — repo

### Inferences
- Without Python ops, bmesh is an alternative to `object.join`:
  1. For each part, take `bm.from_mesh(part.data)`.
  2. Transform it with `part.matrix_world` relative to the target.
  3. Remap materials into the target's slot list.
  4. Copy the UVs into a layer with the same name.
  This needs no selection or context, which helps in batch scripts, but material and UV mapping becomes your job.
- With one material, drop slots after the bake: `me.materials.clear()` and append one, and set all `material_index=0`. Otherwise Unity creates several submeshes, and therefore several draw calls, even if every slot points to the same material.
- Naming for Unity: the FBX node names become GameObject names. Use stable names such as `Door`, `Door/Leaf` and `Leaf_Hinge`, so that code can look up children. Names stay stable when the object name does not change between exports.
- Moving parts in one FBX share the material, but each child renderer is its own draw call unless Unity batches it (SRP Batcher, static batching only for static parts). So "one mesh per rigid part" is the floor.

### Gaps
- I did not test how Unity's importer orders submeshes after slots are removed. That is standard behaviour, but not checked here.

## 6. Decals vs baked detail

### Takeaway
Practitioner consensus: bake permanent detail into the prop's own maps (screws, panel lines, embossed text) when the
prop is final and unique. Use decals or mesh decals (floating quads that use a shared decal or trim sheet) for things that
vary between instances (labels, warning stickers, grime), need higher resolution than the prop's texel density, or are
emissive or text. The sources are forums and vendor blogs, so this is practitioner opinion, not an authoritative rule.

### Cited Findings
- Bake permanent machined panels and screws, and use decals for details that must change independently (scorch, grime). — [Tripo3D blog](https://www.tripo3d.ai/blog/explore/ai-3d-model-generator-and-decals-versus-baked-details) (vendor, weak source)
- A common hybrid: bevel and cut the big forms into the mesh, and use floating decals mainly for emissive and text elements. The normal map carries micro detail and decals. — [Polycount](https://polycount.com/discussion/comment/2576899); [Polycount](https://polycount.com/discussion/comment/2706551/)
- Decal detail kept out of the base normal map can have higher resolution than the base texture. — [Polycount](https://polycount.com/discussion/comment/2696989)
- Mesh decals avoid the shearing of projected decals and can wrap around edges, but they render through a translucent-style path. — [Unreal docs: mesh decals](https://dev.epicgames.com/documentation/unreal-engine/using-mesh-decals-in-unreal-engine)
- Cost depends on overlap and material complexity. One poster suggests profiling 20–30 overlapping decals. — [Polycount](https://polycount.com/discussion/227421/src)

### Inferences
- With a draw-call budget, a floating decal quad is part of the same mesh and the same material only if its texture lives in the same atlas, for example as a label strip in the prop's own atlas. Then it costs no extra draw call, only overdraw and alpha. A separate decal material adds one draw call per prop unless many props share the decal sheet. For text in two languages (project rule: words need ru and en), a decal swapped per language is cheaper than two baked albedos (inference).
- Small screws on a prop seen at game distance are usually under a few pixels. Baking them into normal and AO (as shapebake does) is cheaper than geometry or decals.

### Gaps
- I found no hard numbers on draw-call or overdraw costs of mesh decals in Unity URP Forward+.
