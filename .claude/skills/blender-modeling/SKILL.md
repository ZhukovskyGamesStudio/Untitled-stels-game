---
name: blender-modeling
description: How to model 3D assets for USG (untitled stels game) in Blender from Python so they look made by an artist, not stacked from boxes — the shapes.py vocabulary (rounded boxes, lofts, lathes, tubes, seams, subdivision, booleans, skin), the review.py contact sheet and mesh check, the look→fix loop with an independent critic, form rules, budgets and Blender 5.2 pitfalls. Use before writing or changing any model in Tools/Blender but people (their bodies, clothes and hair are made by human-models), and when asked to make, improve, compare or review a model — with the designed-model skill (the method).
---

# How to model (Blender from Python)

A model is not code but a picture. Code is written blind, so **every iteration ends with a look**:
a render sheet + a mesh check. Without a look the model is not done. A robot or enemy with a skeleton — the skill `enemy-models` first.

Blender 5.2: `C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe` (not on PATH). Run:
`-b --factory-startup --python-exit-code 1 --python <script> -- <arguments>` (without `--python-exit-code 1` a failed script
returns 0).

## Tools

| File | What it does |
| --- | --- |
| `Tools/Blender/shapes.py` | the shape vocabulary: everything returns a bmesh in world coordinates; `part()` glues them into a role object and finishes it |
| `Tools/Blender/review.py` | a render sheet (8 fixed angles + close-ups + a shading row) and a mesh check with a gate |
| `Tools/Blender/vendor/scenario/` | `bx_audit.py`, `bx_review.py` from scenario-labs/skills (MIT, unedited): the `deliverable` gate is called by `review.py` |
| `Tools/Blender/guard_mk2.py` | an example of a whole model on `shapes.py` (the guard, the game's part contract) |
| `Tools/Blender/meshfix.py` | repair at export (`fix_objects`, called by the `export` of all model scripts): pull hanging pieces in, separate coincident faces, remove double walls and junk, turn inside-out parts outward |
| `Tools/Blender/audit_models.py` | batch check of FBX folders: a Markdown table, the worst on top, the gate messages |
| `Tools/Blender/broken_furniture.py`, `plain_furniture.py` | the containers' other models: broken ones made out of the kind's own FBX, whole look-alikes with nothing to open (`stealth-level`, "Containers that do not open") |

```bash
B="C:/Program Files (x86)/Steam/steamapps/common/Blender/blender.exe"
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/guard_mk2.py -- <scratchpad>/guard.fbx
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/review.py -- <scratchpad>/sheet.png <old.fbx> <new.fbx> --focus 0,-0.05,1.6,0.45
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/review.py -- <scratchpad>/final.png <new.fbx> --shading
```
The sheet: a 4×2 block per model (models top to bottom in the order of the arguments): front · 3/4 · side · back / top · 3/4 back ·
grid · **a 64 px thumbnail** (what reads across a room). `--focus x,y,z,r` — a row of close-ups around a point. The render is Workbench,
about 3 s per model. The role colours: Body grey, Accent orange, Eye light blue, any other names are lilac (which means the game will paint them like Body).
`--shading` is one more row: clay matcap (forms without colour) · a normals-check matcap (a sharp flare = broken shading) ·
**back faces culled on a purple background** (as Unity draws: a purple spot on the model = a hole in the game) · a view from below.

The check (`CHECK …`) prints the triangles by part, the size and the floor, holes (open edges), degenerate faces and **DETACHED** —
pieces that do not touch the rest of the model (> 4 mm). Hanging details are the main defect of generated models, and the eye does not see them.
Every DETACHED is either fixed or knowingly accepted (separate items in a gallery).

**GATE** is the scenario-labs gate (`bx_audit.deliverable`, the `game` profile): hanging and hidden-inside details, **z-fighting**
(two faces in one plane — they flicker in the game), inside-out parts, faces pointing inward (Unity does not draw them), duplicate faces, scale, UV.
A `GATE ERROR` must be fixed before the model goes into the game. The warnings expected from our pipeline: `n-gons` (the loft caps;
Unity triangulates them itself) and `no material` (the role materials are assigned by `AssetBuilder`). To find where exactly a defect is,
compare the face centres, as in `bx_audit.deliverable` (the `find_nearest_range` loop), and print the coordinates.

### Many models at once

```bash
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/audit_models.py -- <scratchpad>/audit.md Assets/_Game/Art/Models/Styles/Realistic --json <scratchpad>/audit.json
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/review.py -- <scratchpad>/lineup.png Assets/_Game/Art/Models/Styles/PerStyle/S16_Derelict/robot_*.fbx --lineup 4 --no-check
```
`audit_models` does 70 models in seconds; furniture, items and the level are checked with the floor as a support (`review.check floor=True`),
robots and characters without it (a wheel that touches the floor but not the body is a defect). `--loose` is a set of separate details (StyleKit).
`--lineup N` is a line-up: every model gets a front and a 3/4 view, N models in a row, the order is in `<sheet>_legend.txt`; this is how the critic
compares styles with each other. Before writing into `Assets`, generate into the scratchpad (the scripts take the output root
as the first argument) and compare the before/after tables.

## The loop

1. **The task and the contract.** The dimensions, where the front is (−Y in Blender = +Z in Unity), which parts the game needs (role names:
   `Body*` / `Accent*` / `Eye*`, for legs `AccentLeg0/1` cut at the knee with `split_at`), the triangle budget.
2. **Big forms (the silhouette).** First 5–8 big lofts/rounded boxes, no details. On the sheet the silhouette and proportions
   must read at the thumbnail size. If they do not, details will not save it.
3. **Medium forms.** Joints, plates, seams (`groove`), panel division, feet, hands.
4. **Small stuff** — only where the eye looks: the head, the face/lens, hands, the front of the body. Empty planes are rest, not unfinished work.
5. **The check**: `review.py` + `--focus` on the main detail. Zero DETACHED, `GATE PASS`, the budget kept; at the end — `--shading`.
6. **An independent critic**: a subagent gets only the PNG and a description (no code and none of my intentions) and answers: a verdict
   old/new, readability at 64 px, proportions, defects, **the top 6 changes by impact**. The template is below. Apply the 2–4 main changes,
   repeat 5–6. Usually 2–3 rounds are enough.
7. Compare **in pairs** (the old and the new on one sheet), not "is it good overall".

## Create or improve a model — the `designed-model` method

Any request "create / remake / improve a model" goes through the **`designed-model`** skill: study the real thing, your own construction with real proportions (the sample is `Tools/Blender/kitchen.py`), materials by part, fine detail baked into maps, a look-dev "before / after" stand, a critic, a review. Here are only the tools.

## The shape vocabulary (`shapes.py`)

| Need | Function | Example |
| --- | --- | --- |
| body, box, slab | `rbox(size, loc, r, seg, taper, rot, vertical_only)` | `rbox((.4,.17,.4), (0,.25,1.38), r=.045, seg=3, taper=(.92,.95))` |
| torso, head, limb, seat, bottle | `loft([(z, a, b, n, x, y), …], seg, round_caps, axis)` — superellipse sections | `n` 2 = ellipse, 3–4 rounded rectangle, 8 = almost a box; `a == 0` — a pole |
| lens, handle, lamp, joint, wheel | `lathe([(r, z), …], seg, axis, loc)` | a ribbed neck — alternate the radii |
| cable, hose, pipe, handrail | `tube(points, radius, res, smooth, radii)` | a Bezier through the points |
| panel seam | `groove(bm, axis, value, width, depth)` | a seam around the shape at height `value` |
| recessed panel | `inset_faces(bm, facing((0,-1,0), min_area), thickness, depth)` | |
| cut-out, hole, slot | `boolean(bm, cutter, "DIFFERENCE")` + `bevel_edges(bm, r)` | a bevel after the cut is a must |
| soft organics from a rough cage | `smooth(bm, levels, crease_angle)` | a cage from `rbox(r=0)` / a low `loft` |
| tentacle, hose, stem, cartoon arm | `skin(points, radii, edges)` | a skeleton + radii |
| ventilation, bolts | `grille(center, w, h, n, axis)`, `bolts(points, r, depth, axis)` | only on flat areas |
| symmetry, tapering | `mirror_x(bm)`, `taper(bm, axis, k0, k1)` | build the left half, mirror it |

`part(name, [bm…])` glues and finishes: smooth shading, sharp edges > 35°, Weighted Normal (flat stays flat,
the bevel catches a highlight), a cube UV in metres. `export_fbx(path, objs)` — the game's orientation, modifiers applied.

## Form rules

- **Not one sharp 90° edge in view.** A bevel of 1–3 % of the detail's size, ≥ 1 cm for big ones; `seg=1–2` for small ones, `seg=3` for big ones.
- **A form is lofted, not stacked.** A torso is one loft with changing sections (the chest wider than the waist, a forward lean), not three boxes.
- **Big / medium / small ≈ 70 / 20 / 10.** First the big masses, then the joints, then the small stuff.
- **Every detail touches its neighbours or goes into them.** A joint (a ball/cylinder) hides the junction of two parts.
- **Readability at 64 px**: the silhouette of the head, shoulders, legs and the main glowing element must be guessable on the thumbnail.
- **Details go on flat areas.** Over a rounding a bolt/grille hangs in the air (DETACHED).
- **Details go into each other by 1–3 cm, not just touch.** A "face to face" junction in the base model falls apart in the style
  families: realistic removes the bevels from edges and sinks the panels, derelict bends and crumples. `meshfix` pulls pieces in up to 7 cm, but a gap is a model error, not a reason for repair.
- **What stands on the floor does not move.** A foot, a wheel, a track: if they lag behind, the body is lowered to them (`meshfix`), otherwise the robot
  would walk in the air. Pull a leg down to the very boot (`limb` to z ≈ 0.04, not 0.1).
- **Humans do not look like robots.** Balls in the shoulders, knees and hands make a character a mannequin: humans get sleeves, mittens, boots;
  hinges are for robots.
- **Details overlap by volume, not by a face.** Two ends in one plane (the bottom of the neck and the bottom of the collar, the top of a belt and the top of the pelvis,
  the frame of a grille in the corners, a tip right up to an end) — z-fighting. Move one detail 2–5 mm into the other.
- Segments: big lofts 28–32, limbs 16–20, joints 12–16, small stuff 8–12. A ball is expensive: for small stuff `seg=12`.
- **Any wall, step, seam, slot — wider than two bevels**, otherwise the bevel is "clamped" across the whole object (scenario-labs, verified in 5.2.1).
- A round cut in a round detail — with a half-segment offset (`rot` by `π/seg`), otherwise stripes and non-manifold edges.
- An intersection of two details head-on looks fake — cover it with a collar, a sleeve, a bevel (a joint, `collar`).
- **Budget**: furniture 0.3–3 thousand triangles, a small item < 1 thousand, a robot/player 6–10 thousand (the main enemy — up to 13 thousand:
  `guard_mk2` 12.5 thousand, the Derelict guard 10.4 thousand). Look at `CHECK … tris`.
- **The part contract beats the critic's advice.** Everything that travels with a leg lives in `AccentLeg*` and is painted with the accent; the hip 0.9 m and the knee
  0.45 m are fixed by the game. Advice like "grey plates on the legs" or "shorten the legs" cannot be carried out without changing the contract — say so directly.

## Pitfalls (Blender 5.2)

- `bisect_plane` exactly through a ring of vertices (a ball/cylinder at the centre of the knee) gives degenerate faces and holes — `split_at` shifts the plane by 0.7 mm.
- Skin: the `skin_vertices` layer appears only **after** the modifier is added — first the modifier, then the radii.
- Curves (`tube`): the caps arrive unwelded — `_evaluated` does `remove_doubles`.
- Auto Smooth is removed in 4.1+: sharp edges are the flag `edge.smooth = False`, subsurf creases are the attribute `crease_edge`.
- Boolean: `solver = "EXACT"`; after a cut — `bevel_edges`, otherwise the edge looks like a knife's.
- FBX: `axis_forward="-Z", axis_up="Y", bake_space_transform=True`, `use_mesh_modifiers=True` (Weighted Normal will apply,
  the normals go to Unity — the normals import is Import by default).
- `style_families.py` replaces only `generate_models.box/cylinder/sphere`; models on `shapes.py` are **not rebuilt** by the style families:
  they have their own per-style variants — the bestiary (`Tools/Blender/bestiary/`, below).
- `lathe`/`loft` close the end rings with discs: a ring or torus from a closed profile cannot be built this way — you need your own revolve.
- `create_icosphere(subdivisions=1)` in 5.2 is a bare icosahedron (20 faces), for a faceted ball you need 2.
- `lang.align` expects a shape centred from −L/2 to L/2 along z; a loft from 0 to L will move by L/2.
- Unity mirrors x on import: a style-kit piece whose two ends differ (a rail's end, a pipe's bend, a corner guard) is exported with `style_kit.export(..., sided=True)`, or it stands the wrong way round (handrails ended open for two builds).
- Model scripts write the FBX straight into `Assets/…` — experiment in the scratchpad, go into the assets when the model is accepted.
- `bmesh.ops.bevel` by default has `segments=0, profile=0.0` — always pass both.
- Read the normals after modifiers from `mesh.corner_normals` (the old API's split normals are gone).
- Render: EEVEE is `BLENDER_EEVEE` (`…_NEXT` crashes); the default is AgX — to compare colours set `Standard` (review.py sets it).
- Sculpt brushes do not work without a window: `sculpt.brush_stroke` does not pass the poll, and `sculpt.mesh_filter`, `paint.mask_flood_fill`,
  `sculpt.symmetrize`, `voxel_remesh` in sculpt mode **crash Blender**. Do organics through `skin`/`smooth`/lofts or SDF
  (smooth-min + `openvdb`, like `Clay` in scenario-labs `bx_sculpt.py`); live brushes only in an open Blender
  (UnityMCP `blender_bridge`).
- Unity drops back faces: a detail with inverted normals becomes a hole in the game. `part()` recalculates the normals, but for
  other people's meshes check with a render with back faces culled.
- **One role — one part of the model**: a second `merge("Body")` in a model script gives `Body.001`, which the prefab loses (that is how the microwave's body and the toilet's lid vanished) — checked by `A69Tests.NoModelHasTwoPartsOfOneName`.

## The bestiary: a style's own robots, sensors and furniture

Recolouring the shared models does not make a style: the players see the same robots in a different paint. So a style has its own
file `Tools/Blender/bestiary/styles/<style>.py` (now `S16_Derelict.py`): a form language (`Lang` in `lang.py` + the furniture dictionary `furniture.py`) and
**its own constructions** of almost all models (`DESIGNS`): the nutcracker guard, the anchor hunter, the watering-can dog, the beacon sorter.
The shared `designs.py` and `props.py` are a sample of the contract, not a template for recolouring. The style brief, the contract and the budgets are in
`bestiary/STYLES.md`. The build `build_bestiary.py` (`--styles`, `--only`, `--set robots|props|all`) checks the original's contract:
the same parts, the centres of wheels/propellers/lidar, the leg joints, the furniture dimensions ±6 cm; `meshfix` does not move moving parts.
To look: `bestiary/review_style.sh <scratch> <style> "" <set>`: the rows `<style>_robots/devices/props.png`.

Lessons:
- one "language" is not enough even for furniture: the edges and handles are not visible from 15 m — every item needs its own construction
  (a sofa is a car seat on a frame, a bath with cushions, a dolmen), otherwise the row matches the neutral one;
- "damage" is a second layer over its own construction, not the construction itself (otherwise the style comes out as the base with cracks);
- a "face to face" junction breaks with any rounding of a style — details go into each other by 5 mm and more;
- an independent critic over the rows (only the PNG + a neutral row for comparison) finds "too much like the base" better than the author.

## Organic things: distance fields and baking (`Tools/Blender/human.py`, `humanlib/`)

(People are made another way — `Tools/Blender/human_pilot`, the skill `human-models` and its parts: clothes cut and hung as cloth, maps
painted texel by texel instead of baked. Take it for anything worn or sewn.)

Organics (body, face, clothes, hair) cannot be assembled from lofts and tubes: seams in the shoulders, a mannequin. The mannequin the people's weights are read on, and the raccoon, are sculpted with **distance
fields** in numpy and baked onto the game mesh — the same path suits any organic character:

- `humanlib/sdf.py`: volumes (`ell`, `cone`, `chain`, `box`), smooth unions and cuts (`smin`, `smax`), folds (`ridge`),
  and `mesh(name, f, lo, hi, h)` — naive surface nets: a dense quad mesh of any topology (a sleeve from the shoulder without a seam).
  The mesh vertices lie in "terraces" up to a fraction of a cell from the surface — `snap` settles them along the field gradient. Orient the faces of the net
  by the gradient (`orient`), and those of the game mesh by the dense one (`build.orient_like`): `recalc_face_normals` on such
  meshes turned half of the faces inside out, and the baking read the sculpture from inside.
- A thin shell (a cuff with a cavity, a belt) must be thicker than 2–3 cells of the grid, otherwise it breaks into crumbs; a closed sleeve end
  that a hand enters is better than a cavity.
- An accessory lying on clothes (a lace, a badge, a band, the end of a scarf) is a layer above the clothes field, intersected with a region
  (`shell(surface, p, lift, thick)` in `human.py`): it repeats the shape of a body of any build by itself.
- `humanlib/build.py`: `paint` (colour and smoothness per vertex of the dense mesh) → `lowpoly` (Decimate with weights "where to keep
  the triangles") → `clean` → `unwrap` / `pack` → `bake` (Cycles on the CPU works without a window, seconds: NORMAL, colour EMIT, AO)
  → `audit` (the `TOPO` lines; zero non-manifold and open edges is a condition of the build).
- To look: `preview=<png>` writes the sheets `*_sculpt`, `*_lit` (EEVEE with the baked maps), `*_lit_face`, `*_takes`
  (every take in three frames); `static=<fbx>` is the mesh in the rest pose for `review.py` (its gate catches what `audit` does not measure:
  coplanar ends of two things at one height, parts with normals inward).
- Several builds at once — by parallel Blender processes (about 10 minutes per human at full resolution, `draft` — a minute).
- Write poses through `anim.Poser`: `bend` (forward / sideways / around the axis — the axes are taken from the bone direction at rest),
  `reach` (the shoulder "where the arm looks", not "how far from the A-pose": an arm raised forward in the A-pose would otherwise go to the middle),
  `lean` for the spine. A critic over the takes sheets finds "the arms give up" and "squats on a stool" better than the author.


**The beast is `Tools/Blender/linus/`** (Linus, the raccoon mule; each file's docstring is its contract). `body.py` — his anatomy as one field,
his measures, and what makes him dear (`kit`: a young animal's large head, low large eyes, short legs). `stuff.py` — worn procedural materials.
`gear.py`, `parts.py` — bags hung by Blender's cloth, webbing, buckles, patches, and the game mesh of each. `tufts.py`, `fur.py` — the coat.
`rig.py`, `takes.py` — the skeleton and the takes. `build.py` and `packs.py` bake with the guards' tools (`guards/kit.py`, `guards/bake.py`) and write the
files; the builder in Unity is `RaccoonBuilder`, the pictures in the game's light — `LinusSheet` (the menu Stealth → Linus Pictures). What he taught:
- **A character people care about is a face first.** Lids as meshes of their own with shapes (`Half` stands out round the ball: a straight line from open
  to shut goes through it), a soft dark pupil in a brown iris, one soft glint, both eyes on the player, inner brows raised, one nicked ear, things
  that are his own (a kerchief with a bottle cap). Ask what the character is for before choosing a look: the finest animal by anatomy was not it.
- **Look at a face in the game's light with its eyes open, half shut and shut** before calling it done. Each showed a fault no open-eyed render had: the
  upper lid's skin must stay at its outer edge and be drawn after the lash line (moved past it, it is a strip across the ball); a lid drawn out to twice its
  height needs a map in one piece (every seam opens); under a ceiling lamp a painted iris is black (the eyes give back a twentieth of their own picture: a third shone in the dark like an enemy's), and a ball this wet has
  no glint from a step away (the lamp's own is under a pixel), so a soft one is painted on the same side of both (and left out of what they give back, or it is a dot in a dark room): without it the eyes are dead;
  no edge of a mesh with shapes is hard (it stays a crack in every shape);
  a whisker thinner than a pixel is a row of dots (they are ribbons the shader turns to the eye and never draws narrower than a pixel: `_Thin`).
- **Measure the real animal before shaping.** Shares of the head's width off photographs (eye, nose, how far apart and how far out the ears lean, where the
  mask ends) and the coat's colours off the same ones: by eye the ears were upright and close, the nose small, the coat grey. He stays dear by two or three
  measures pushed past life (the eyes a quarter larger, the large head, the short legs), not by all of them.
- **Fur is single hairs lying loosely, not pencils.** A tuft drawn as hairs that run together to a point is a scale: a coat of them is stiff flakes. The
  sheet (`tufts.py`) has thin hairs at their true size that start here and there, lean together a little and cross; one in three dark all along, one in three
  black at the tip, the rest pale past a dark root — the grizzled look is theirs (the sheet's blue), not a grey in the colours. Many narrow cards (150,000 triangles
  near, 0.24 ms) over a short coat modelled and baked into the skin's map: the cards alone show bare stripes.
- **A coat is lit by the round of the body.** Every card with a normal, a roll or a shade far from its neighbours' is a leaf. The game has no shadow between
  hairs: what gives the coat its depth is on the points — the roots' light (`LIT`) — and whites stay about 0.6 (0.70 in the colours, by `TIPS`), or a flashlight burns them out and their hairs with them.
- **A coat is combed, or it is a mess** (the user, of wisps that stood off him, each its own way and its own shade): a healthy coat lies low (its ends a quarter of their
  length off the skin, `up`), runs one way (a card's own turn about 3°, the rest a slow wander over the skin), is of even length, and no wisp differs from its neighbour in light; roots much
  darker than the tips (`LIT` of the coat under about 0.7) draw every row of cards as scales. Its life is in single hairs, not in wisps.
- **Hairs thinner than a pixel are cut by their true cover** (`_Spread` of `Stealth/Hair`, with the frames the game blends): cut at one level only the
  thickest clumps are left. So a picture of fur is judged with the game's own smoothing — `LinusSheet` blends its frames as the game does — and beside the approved
  render and the photographs at one size; a soft path-traced preview flatters any fur.
- **A pose is judged from the player's eyes** — 1.6 m up, a step and a half away, from the side as well as the front (the row in `LinusSheet`): a sloping back with the hands
  held before the breast was charming from the front and lay floating from above (the same back over planted hands sits). An animal at rest has its weight on something: hands that hold nothing are on the floor.
- **A lock lies on the skin it grew on, in every pose** (`build.lying`: each point of a card goes as the game skin's face under it, within `APART` of its root's weights). Bound by its
  root alone it stays straight while the skin bends: it sank into a folded knee and a curled back, and only dark tips came out (the user: "jagged"); by the skin alone it is drawn
  out to several times its length where a limb swings up. Measure both over the takes: points under the skin, locks longer than twice. Look at every take in even light from all sides:
  the game's lamp left the sleeping one in the dark, and the fault with it.
- **What he wears must not leave him bald.** Hair grows in under a blanket's rim and beside a strap, lying flat (`gear.FLAT`), as far in as any take slides the thing off him (measured over
  all takes: 44 mm), and a worn thing is bound to all that moves under it (the blanket to the thighs too: its corners stood 30 mm off him as he climbed). The short coat under the
  cards is combed as they are, plain and a little darker (`fur.DEEP`): sharp and pale, every gap in the coat is a spot.
- **A shut eye needs its line, and black skin has a shine** (`build.lid_map`): on a skin as dark as his mask the shine every surface has is brighter than its colour, so a smooth shut lid is a grey
  button in the black fur. The part an open eye keeps hidden is darker and partly a "metal" of its own colour, until in the game it measures near the fur beside it, never lighter (at a fifth of it, it
  was an open black eye); lighter plush along the upper lid's edge draws the arc of a sleeping eye. Blender lights such dark skin otherwise: tune it in `LinusSheet`, from a standing player's eyes too.
- **What is under the clothes is baked with nothing worn** (`under_clothes`): a strap slides off its place in a pose, and the bake had left black there.
- **A strap follows the trunk, not the limb it crosses** (weights by part, `only=`); a girth at the hind legs follows them too, or it falls off when he sits.
  What hangs and is not stiff (the kerchief's corner) has a bone of its own, turned by each pose that tips him up.
- Poses: how far a bone has moved from the stance he is modelled in (`Pose`), hands and feet put where they stand and the limbs solved to them. Look at each
  take from the side the player sees it from: asleep he is seen from the walkway.

## The template for the critic (a subagent, without code)

> You are a senior game 3D artist. You get only renders, on purpose — judge what you see. Context: <what it is, where in the game,
> from what distance it is seen, the budget, what the colours mean>. Image: <path>; layout: <the rows/columns of the sheet, where the old one is, where the new one>.
> Answer: 1) verdict new vs old, 2) silhouette at 64 px, 3) proportions and form language (locations precisely),
> 4) visible defects, 5) top 6 changes ranked by impact, prefer big forms over greebles. Under 450 words.

## The ready scenario-labs set (MIT)

[scenario-labs/skills](https://github.com/scenario-labs/skills) → `skills/dcc/blender`: 15 expert Blender skills, verified
without a window in Blender 5.2.1 (our version). What is useful to us and is not in `shapes.py`/`review.py`:
- `bx_audit.deliverable(objs, profile="game")` — a gate before export: hanging and hidden-inside details, **z-fighting**
  between parts, inside-out parts, faces inward, scale, no UV.
- `bx_review` — the modes matcap / silhouette / normals / wire, `culling=True` (faces inward are purple holes, as in Unity),
  a view from below; in `bx_hardsurface.review` — a glossy matcap and "reflection stripes" (a stripe breaks at a bevel — normals smear).
- `bx_hardsurface`: the stack "design bevel by weights → cuts → a 30° microbevel with Harden Normals → Weighted Normal",
  `shading_audit` (smear: a corner normal deviated > 3° from the flat face; smoothed sharp edges; non-planar faces), clean cuts.
- `critique.md` in every skill is a rubric "what the expert looks at → which code checks it → the threshold". The verdict of the code and of the eyes must
  match: a clean verdict with a bad close-up = a defect that the code does not measure.

## Potential improvements (not done, decided to postpone)

**Live Blender through MCP** (decided to record, not to install yet). It is not there: Blender 5.2 has no add-on,
and Claude has only UnityMCP connected. What it would give:
- real brush sculpting — without a window the brushes do not work, organics run into the quality of the sketch;
- `blender_bridge` in UnityMCP (the same add-on, the socket 127.0.0.1:9876): import a model into the open Unity scene and `compare_screenshot`
  "Blender | Unity" — the model is seen with the real materials and the game's style;
- quick small edits in an open scene without rebuilding the script.

How to install: the add-on `mcp-for-blender` (formerly `blender-mcp`, [ahujasid/blender-mcp](https://github.com/ahujasid/blender-mcp))
in Blender 5.2 (`uvx mcp-for-blender install-addon` or `addon.py` through Preferences → Add-ons) + the MCP server `uvx mcp-for-blender`
only for this project on one's own machine, not into the repository. `DISABLE_TELEMETRY=true` is a must (minimal telemetry is on
by default). A port without a password executes any Python — localhost only. The Blender window is opened by a human, not an agent (focus).
Compatibility with Blender 5 is not claimed — after installation check on a simple scene. The main path stays the script one:
reproducible code + `review.py`.

## Where this comes from

LL3M (agents write Blender code: an API reference + a critic over renders), 3DCodeBench 2026 (the main failures are a wrong API
and hanging details; judging by a picture is more reliable than by code), works on VLM judges (a fixed set of angles and pairwise
comparison work, CLIP similarity does not).
