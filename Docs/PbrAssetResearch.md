# How artists prepare assets for PBR — research notes (2026-11-28)

Web research, done to answer "our objects don't look physically based". The ranking of fixes is a judgement, not a source's.
Frostbite and Naughty Dog PDFs could not be read, so they give no numbers here. Per-material roughness numbers are rare in
authoritative sources; the only table found is Roblox's.

## 1. Albedo (base colour)

Valid range for non-metals, 8-bit sRGB (sources disagree):

| Source | Darkest | Brightest | Metals |
| --- | --- | --- | --- |
| Substance PBR Guide [S1] | 30 tolerant / 50 strict | 240 | 180–255 (70–100 % reflectance) |
| Unity Material Validator [S2] | 50 | 243 | 186–255 |
| Filament [S3] | 10 | 240 | 170–255 |

- Measured real samples go below 50: black cotton ~39–44, black leather ~35–38 (Unity "Dark Dielectric Materials" [S4]).
  Manufactured materials can be darker than natural ones.
- Unity Best Practice [S5] says linear < 0.2 is "too dark" for painted surfaces — much stricter than the others; an outlier.
- Base colour carries **no directional light and no AO** (micro-occlusion only) [S1][S6][S8]; flat in tonality, lower
  contrast than an old diffuse map [S1]. Photo calibration: 18 % grey card = sRGB 124 [S5].

| Material | Unreal, linear [S6] | Filament, sRGB [S3] | physicallybased.info, linear [S7] |
| --- | --- | --- | --- |
| Charcoal | 0.02 | 50 | 0.02 |
| Concrete | 0.51 | 192, 191, 187 | 0.51 |
| Fresh snow | 0.81 | | 0.85 |
| Wood | | 135, 92, 60 | |
| Rubber | | 53 | tyre 0.023 |
| Porcelain | | | 0.745 |
| Office paper | | | 0.79–0.88 |
| Whiteboard | | | 0.87 |

**Tinting neutral greys** (what `generate_surfaces.py` does) is a known technique with known limits [S9]: a multiply
collapses whites to the tint and reads monochrome and bland. Fixes: hue-shift masks, a 2× multiply centred on mid-grey,
brightness/contrast before the multiply. No source measures how much hue variation real textures keep.

## 2. Roughness

- Substance: "the most creative map", tells the story of the surface's condition; start it from the normal map [S1].
- Unreal: variation (scuffs, smudges) belongs in roughness, not in specular [S6]. Marmoset: reflectance stays nearly
  constant inside a material type; variation lives in microsurface [S8]. Unity: scuffs, dirt, scratches, water stains [S5].

Roblox reference [S10]: glossy plastic 0.1 · matte plastic 0.4 · painted metal 0.3 · glossy wood 0.2–0.3 · worn wood
0.7–0.9 · pure metal 0.2–0.3 · worn metal 0.2–0.4 · rubber 0.5–0.6 · cotton/canvas/denim 0.8–0.9 · polyester/nylon
0.6–0.8 · wool/linen 0.9–0.96 · glossy leather 0.2–0.4 · worn leather 0.5–0.7 · marble 0.375. (Its metalness 0.4–0.6 for
silk/velvet is a stylised hack.) physicallybased.info: paper 0.8, concrete 0.5 (idealised, not worn) [S7]. No sourced
numbers for laminate, linoleum, lacquered wood or glazed ceramic.

## 3. Metalness

- **Binary, 0 or 1**; in-between only for dust, dirt and corrosion transitions. **Paint and rust are dielectric**: painted
  metal is 0, only exposed metal 1 [S6][S5][S8][S3]. Substance: 235–255 counts as raw metal [S1].

| Metal (linear F0) | physicallybased.info [S7] | Unreal [S6] |
| --- | --- | --- |
| Aluminium | 0.916, 0.923, 0.924 | 0.913, 0.921, 0.925 |
| Stainless steel | 0.669, 0.639, 0.598 | |
| Iron | 0.53, 0.51, 0.49 | 0.56, 0.57, 0.58 |
| Chrome | 0.654, 0.685, 0.701 | 0.550, 0.556, 0.554 (disagree) |
| Brass | 0.91, 0.78, 0.42 | |
| Copper | 0.93, 0.62, 0.52 | 0.955, 0.637, 0.538 |
| Gold | 1.0, 0.77, 0.31 | 1.0, 0.766, 0.336 |

## 4. Dielectric F0 and extra lobes

- Default 4 % (Unreal Specular 0.5 = Filament reflectance 0.5). Common dielectrics 2–5 %, liquids 2–4 %, gems 5–17 %
  [S1][S3]. Unreal measured Specular: water 0.255, ice 0.224, skin 0.35, quartz 0.57; glass and plastic 0.5 [S6].
  Never lower F0 to make a thing look matte — raise roughness [S6]. Nothing real is below 2 % [S11].
- Unreal multiplies a cavity map into base colour **and** specular [S6].
- Clear coat (own roughness, IOR 1.5): car paint, multi-layer — and, by inference, lacquered wood and varnished floors.
  Anisotropy: brushed metal, hair. Sheen (cloth model): fabric. Clear coat about doubles the specular cost [S3][S11].

## 5. Modelling

- Real objects rarely have sharp edges [S12]; unbevelled models "look like they're made of paper" [S13]. Polycount rule:
  bevel in the mesh when it would be about 1 cm or more, otherwise bake it; two segments are usually enough [S14].
- Mid-poly workflow (AAA hard surface now): real bevels, weighted normals, bigger UV shells, baked edge/thickness/dirt
  masks, layered materials [S15]. Weighted normals fail where small visible faces meet big ones at steep angles [S16].
- Texel density: no standard; 1024 px/m often quoted for first-person (Rainbow Six Siege), some argue 512 is enough [S17].
- Trim sheets follow the project's texel density; 45° normal bevel trims ("Ultimate Trim", Sunset Overdrive) [S18].
- Tiling + unique: material layers blended at run time by vertex colour and height (The Order: 1886, Naughty Dog) [S19];
  Uncharted 4 used "far more texture layers" [S20]; clean and dirty/wet versions of each tiling material blended by vertex
  colour + mask [S21]. Decals for extra specular variation [S22].

## 6. Checks and common mistakes

- Checks: Substance PBR Validate [S23], Unity Material Validator [S2], several lighting setups (never tune for one) [S8],
  grey card [S5].
- Named mistakes: thinking a PBR shader makes the art accurate [S8]; painted metal set metallic [S8][S6]; **AO multiplied
  into albedo, gloss or specular** [S8][S1]; albedo out of range [S1][S2]; uniform roughness without wear [S5][S1];
  unbevelled edges [S12]. Saturation is not in the range rules.

## 7. Night interiors under artificial light

- One dominant fluorescent key; fills raise minimum roughness so they make no hotspots [S22]; box reflection captures per
  room and placed sphere captures for highlights on door frames, stairs and floors; a few clear roughness levels so matte
  and glossy contrast; clutter at walls and in corners [S21]. Evenly fluorescent-lit rooms tend to read flat [S24].
- EN 12464-1: offices 500 lx; hospital corridors at night ~50 lx, warm/neutral white; medical rooms 4000–5000 K [S25][S26].

## Where our pipeline stands against this (checked in code 2026-11-28)

- Scan albedo normalised to neutral grey (`generate_surfaces.py` `scanned`, `colour` 0 by default, big shading flattened)
  × one flat colour per material — the "bland tint" case.
- Steel scan has metal **0.8** in its mask; wear shows "under" metal at 0.4–0.8 (`UnderMetal`) — not binary.
- Baked per-model occlusion goes **into albedo** (`Stealth/Surface`, shape maps, 0.55) — a named mistake.
- Matte surfaces get no room reflection (`RoomProbes.Mirrors`: smoothness < 0.6 and metal < 0.5) and the ambient is black.
- All metals (gold, brass, copper, aluminium) are the steel scan tinted.
- Dielectric F0 fixed at 0.04 — fine for nearly everything we have.
- Look round 18 (`Logs/look18_*.jpg`, the valid rerun) tested reflections on matte, scan colours kept, real metals in the
  hospital kitchen: each changes the frame by 0.4–1.0 of 255 on average (real metals: 2.3 % of pixels) — visible on
  inspection (door kick plates, sink, kettle), none changes how the room reads.

## Top 10 fixes for our pipeline (ranked by expected impact; a judgement)

1. Roughness variation from the per-model bakes (curvature, cavity, AO drive smudges, wear, edge polish) plus a second-scale
   breakup on the tiling scans.
2. Stop normalising scan albedo to grey × one colour: keep the scan's hue and value variation, shift only its mean; or tint
   with a 2× multiply round mid-grey and hue masks. Validate against 30/50–240 sRGB.
3. Correct metals: F0 per metal; anisotropy for brushed steel; painted metal (cabinets, bed frames, chairs) = metalness 0
   with bare edges at 1.
4. Real bevels and weighted normals on every hard edge.
5. Specular reflections of the lamps: per-room probes, SSR, specular occlusion; glossy floors and lacquered desks mirroring
   the ceiling lights are the key night cue.
6. Clear coat (lacquered wood, varnished floors, car paint), sheen (fabric chairs, curtains).
7. AO only on indirect light; never into albedo or roughness; cavity on both diffuse and specular.
8. Grime layer and decals: clean/dirty blends by vertex colour, height or masks; dirt in corners, scuffs, posters, labels.
9. Consistent texel density ~512–1024 px/m; detail normals for close-up surfaces.
10. Look-dev routine: turntables under a neutral HDRI and under the game's lamps, luminance/false-colour validator, lamps
    in physical units with real colour temperatures (office ~4000 K).

## Sources

- S1 Substance PBR Guide part 2 — https://www.adobe.com/learn/substance-3d-designer/web/the-pbr-guide-part-2
- S2 Unity Material Validator — https://docs.unity3d.com/2020.1/Documentation/Manual/MaterialValidator.html
- S3 Filament material properties — https://google.github.io/filament/notes/material_properties.html
- S4 Unity, Dark Dielectric Materials — https://docs-alpha.unity3d.com/cn/2018.1/uploads/ExpertGuides/Dark_Dielectric_Materials.pdf (read through search excerpts)
- S5 Unity Best Practice, materials — https://docs.unity3d.com/2020.2/Documentation/Manual/BestPracticeMakingBelievableVisuals5.html
- S6 Unreal, physically based materials — https://dev.epicgames.com/documentation/en-us/unreal-engine/physically-based-materials-in-unreal-engine
- S7 physicallybased.info — https://physicallybased.info/ , https://api.physicallybased.info/materials
- S8 Marmoset, PBR and You Can Too — https://marmoset.co/posts/physically-based-rendering-and-you-can-too/
- S9 Tint multiply threads — https://polycount.com/discussion/comment/1544561 , https://itch.io/post/18262
- S10 Roblox material reference — https://create.roblox.com/docs/art/modeling/material-reference
- S11 Filament materials — https://google.github.io/filament/Materials.html (search excerpts)
- S12 Unity Best Practice, modelling — https://docs.unity3d.com/2020.2/Documentation/Manual/BestPracticeMakingBelievableVisuals4.html
- S13 The quest for automatic smooth edges — https://blog.runevision.com/2017/01/the-quest-for-automatic-smooth-edges.html
- S14 Polycount bevel threads — https://polycount.com/discussion/comment/2634341 , https://polycount.com/discussion/comment/2658759
- S15 80.lv, mid-poly workflow — https://80.lv/articles/creating-assets-within-the-mid-poly-workflow-in-ue5/
- S16 Polycount, face-weighted normals — https://polycount.com/discussion/comment/1688746
- S17 Texel density threads — https://polycount.com/discussion/comment/2789065 , https://forums.unrealengine.com/t/texel-density-standards-for-aaa-first-person-shooter-games/1646118
- S18 Trim sheets — https://www.patreon.com/posts/lets-talk-about-94999921
- S19 Breaking Down The Order: 1886 — https://medium.com/gametextures/breaking-down-the-order-1886-596621d27ac1
- S20 Naughty Dog layers — https://gameskinny.com/?p=24719 ; https://advances.realtimerendering.com/other/2016/naughty_dog/
- S21 80.lv, realistic interior lighting — https://80.lv/articles/how-to-find-good-lighting-for-realistic-interiors/
- S22 80.lv, night and day interior — https://80.lv/articles/interior-lighting-night-day/
- S23 Substance PBR Validate — https://experienceleague.adobe.com/en/docs/substance-3d-painter/using/effects/filters/advanced-filters/pbr-validate
- S24 80.lv, Favela Barbershop — https://80.lv/articles/the-favela-barbershop-working-with-proportions-and-damaged-surfaces
- S25 Fagerhult, EN 12464-1 — https://www.fagerhult.com/knowledge/light-planning/en-12464-1/lighting-of-indoor-workplaces/standard-en-12464-1-in-brief/
- S26 DIALux, hospital values — https://dialux4.support-en.dial.de/support/solutions/articles/9000080311-standard-values-for-hospitals-
