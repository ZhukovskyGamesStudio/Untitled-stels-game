---
name: designed-model
description: The method for creating or improving a model in USG so it reads as a real, made thing — the way the pilot pieces (fridge, stove, kitchen counter, sink, lockers, filing cabinet) were remade, which the user praised. Study the real object, build its construction in its own script with real proportions, separate materials per part with PBR-correct values, fine detail baked into its maps (shapebake), then a before/after look-dev turntable, an independent art critic and a code review. Starts by deciding whether a CC0 scan (Poly Haven) fits better than our own model. Use whenever the user asks to create, remake, improve or detail a model (furniture, appliance, item, level piece; not people, their clothes or hair, which human-models covers), together with blender-modeling (the tools).
---

# Designed model: work the way the pilots were made

The method of the pilot models (fridge, stove, kitchen counter, sink, lockers, filing cabinet): the user approved the result and asks
**"when I ask you to create or improve a model, work the same way"**. This skill is the method; the tools (`shapes.py`, `review.py`, `meshfix`, the gate,
the critic template) are in `blender-modeling`, read both. Code samples: `Tools/Blender/kitchen.py` (fridge, lockers, kitchen counter),
`rooms_wet.py` (sink, stove), `rooms2_work.py` (filing cabinet: `shapebake.detail`).

## What has been established (do not rediscover)

- **Form gives the most.** Changes to the shader, roughness, enamel and reflections each move the frame by ≤ 1/255 (measured
  on the stand), while form — rolled edges, dark gaps, handles and a plinth of a different material — is visible at once. Start with form; the shader and materials are a tool too: change them and propose changes when you see a benefit, and measure on the stand.
- **Polygons and high-poly are allowed** (the user: "don't forbid it"). Add them and propose them where they give form: roundings,
  curves, soft and cast details, large bevels in the mesh; the small stuff goes into baked maps. Remember: on a flat plain face extra polygons
  do not change the lighting by themselves — you need the form they carry.
- **A box with a pressed-in panel and one coat of paint** is "drawn", "cartoon" furniture. A thing is recognised by
  how it is made: stamped steel with a rolled edge, chipboard with edging, a cast-iron grate, a rubber gasket.

## The furniture contract with the player (checked by `FurnitureContractTests`)

The player must not see doors that do not open and things that look like items but cannot be taken. The rules:
- **What opens in real life opens in the game.** Every door, drawer, lid is a movable part with a cavity behind it (`s.cupboard`,
  a drawer is a front panel + `s.tray` in one object). Names (`Items.Storage`): `BodyDrawer{n}` slides out; `BodyDoor{n}` is on a
  side hinge, the side follows the pair rule, better to say it explicitly with `BodyDoorL{n}`/`BodyDoorR{n}` — the hinge is on the furniture's **own** left/right side
  (as for a person facing you: L is to the right of the viewer = Blender +X); `BodyFlap{n}` folds down (oven);
  `BodySash{n}` slides up (hood glass). n is one number across the whole model. What moves with the part is `<Role>Door{n}`/`Drawer{n}`/
  `Flap{n}`/`Sash{n}` (glass, handle). Parts open forward (Blender −Y); if they open only backward, all go backward, and the kind is in
  `PropOpening.OpensAtBack`. The kind is in `PropOpening.Opens` (one list for everything: the builder sets `Storage` from it).
- **Nothing that looks like an item may be baked.** A keyboard on a desk, a mouse, a book, a magazine, shoes, a stethoscope is a separate object
  `Loose<Item>{n}` (the shape id from `ItemCatalog` with a capital letter: `LooseGamekeyboard0`, `LooseMouse0`, `LooseBook1`): the builder removes it
  and remembers the place (`PropSpots`); a real item sometimes lies there (`PropDressing`, `DressingSettings.SpotChance`). Clothes and whatever
  should not be there are simply removed. The keyboard of a console (terminal, control desk) is part of the console and stays `Keys`.
- **Decor neither glows nor blinks.** Indicators, badges, furniture LEDs use the material `IndicatorOff`, not a lamp; screens stand still
  (`LiveScreens.Animated` = false).
- Map baking (`shapebake`) itself knows all the movable parts and does not bake `Loose*` and clock hands (`ALWAYS_SWAPPED`).
- Model sizes are not touched without the user's decision (the size audit is `Stealth.EditorTools.SizeAudit` → `Logs/size_audit.csv`;
  shots of an item as the game dresses it are `PropSheet`).

## Steps

### 1. Study the real thing (before code)

Write down briefly, in the reply or in the script's docstring:
- **How it is made** and from what: which parts in which material (enamel, steel, rubber, plastic, laminate, glass, cast iron).
- **Real sizes**: the overall size, a worktop height of 0.9, a freezer 0.56 / fridge 1.12 m, a plinth of 8–10 cm, a door thickness of 4 cm.
- **What makes it recognisable from 3–5 m** — 5–8 features (for a fridge: the rolled door edge catches the lamp, the dark gasket line,
  the light handle bar, the shadow under the doors). This is the model's plan; everything smaller than ~3 cm goes into maps (step 5).
- **The game contract** that must not be broken: the footprint along the front together with the handle (`PropFootprints.Foot`, the X axis is mirrored), the part roles
  (`Body*`/`Accent*`/`Trim*`/`Eye*`), the movable `BodyDoor{n}` / `BodyDrawer{n}` (`Items.Storage`), the hinge at Blender +X (Unity mirrors —
  the handles are at −X), the compartment floor (an item stands on the bottom of the door + 1 cm at full height — `StorageMath.LootPose`: no shelves lower than ~0.6 m),
  the footprint tests (`OutsideTests`, `FurnitureDoesNotClip`).

### 2. Its own script, one model

- A model is a function in a themed script (like `kitchen.py`), with a docstring "what this thing is and what reads in it", exported through
  `meshfix.fix_objects(..., floor=True, pinned=meshfix.moving)` — whatever moves with a door is attached together with it.
- Furniture that opens has no models of its own per style: make **one model for all styles** in `Props/<name>.fbx`, add the name
  to `build_bestiary.OPENING` (otherwise the bestiary builds its own for the styles), delete the family versions `<name>__<family>.fbx` (+ `.meta`, their maps),
  remove the old `model_<name>` from `generate_models.py`, leaving a comment where it lives now.
- First in the scratchpad: the output root is the first argument, take `<scratch>/Models` (the maps go to `<root>/../Textures/Shapes`,
  that is, also into the scratchpad); to `Assets/_Game/Art/Models` when the model is accepted.

### 3. Construction: proven numbers

| Detail | What works |
| --- | --- |
| Steel door | rolled edge 14–18 mm (`r`; 4 mm on lockers with louvres), the face convex by 5 mm (`door_panel`: the highlight glides over the door instead of "is or isn't") |
| Gap around a door, drawer | 4–12 mm, **dark**: a gasket (rubber) or a shadow; this is the main line of the thing's drawing |
| Handle | a 30 mm bar on posts, projecting 2–3.5 cm (`bar_handle`); a 22–30 mm rod disappears at 64 px |
| Plinth | recessed 5–6 cm, dark plastic 8–10 cm, a grille and feet — separate the thing from the floor |
| Shaker facade | frame 65 mm, panel recessed 8 mm (`shaker(..., thickness=0.065, depth=-0.008)`: the defaults are 40 / 6 mm) |
| Worktop | an overhang of 2.5 cm over the doors, a rounded front edge, a lip at the wall |
| Stove | cast-iron grates 10 mm on feet, knobs with a skirt, oven glass recessed 15 mm, the panel flush with the door |
| Detail "for the eye" | hinge covers, a nameplate, a number plate, louvres — only on the face of the thing, on a flat place |

Proportions are real; details enter each other by 2–5 mm (not face to face). The furniture budget is up to ~3.5 thousand triangles
(the fridge is 3.2 thousand).

### 4. Materials per part

- A part of a different material gets its own name: `AccentHandle`, `AccentKick`, `AccentGasket`, `AccentGrate`, `AccentGlass`, `Trim` (worktop).
  What moves with a door is `Accent…Door{n}` / `Trim…Door{n}`, with a drawer `Accent…Drawer{n}`: the number is **at the very end of the name**, `Door`/`Drawer`
  occurs once in the name (`StorageMath.Follows` reads the number after the first occurrence; a name with the number in the middle, like "Accent, Door1, Handle" run together, will not move).
- A material is a rule in `SurfacesBuilder.PartSurfaces` `"Prefab/name prefix" → (surface, colour)`; a new part without its own
  rule gets the material by the prefab's role (often the wrong one: check `Logs/lookdev/materials.md` of the stand). The role of a worktop is decided by the model (the sink has
  `Trim`, the kitchen counter has `Accent`) — look at the prefab's rules. Examples: enamel `gloss` `CFD0CE`,
  handle steel `steel` `B6BABC`, rubber `rubber` `2A2A2D`, plinth `plastic_rough` `303236`, cast iron `powdercoat` `232325`, dark glass
  `ceramic` `1B1D20`, laminate `laminate`.
- PBR (`Docs/PbrAssetResearch.md`): the albedo of a non-metal is 50–240 sRGB, a metal is 0 or 1, **paint and enamel are not metal**, roughness
  tells about the condition, do not paint shading into the albedo. After the stand, the table `Logs/lookdev/materials.md` checks the ranges.
- After changing parts, **two** runs of `Tools/dev.sh assets` (the first with `REBUILD=<Prefab>`): the surface sets are built before
  the prefab, so the materials of new parts appear from the second run.

### 5. Small detail goes into maps

- `shapebake.detail("<name>", [bmesh…], waves=0.0005, wavy=("Body",))` before export: screws and weld spots (`rivets`), stamped
  panels and ribs (`plate`), the sheet's waviness. To bake a model: `SHAPEBAKE=fridge,stove` — FBX names separated by commas (without it the script bakes
  only `shapebake.PILOT`); ≈ 1–1.5 min per model at 2048.
- Parts that the game hides and swaps (the books of a bookcase) go into `shapebake.SWAPPED`, otherwise their shadows get baked onto the empty shelf.
- Every door and drawer (and what moves on them: the name ends in `Door{n}`/`Drawer{n}`, as in `StorageMath.Follows`) is baked separately from the body
  (`shapebake._group`): otherwise a closed door bakes a shadow and foreign normals onto the body's edge — an open door has a ragged pale edge
  and dark spots. The price: a closed door has no baked dark slit along the gap.
  Rebake selectively — `ONLY=fridge,lockers Tools/Blender/shapebake_all.sh` (the list means only these, without the pilots).
- Whatever slides out or opens is baked "open" (hidden faces at full density); check with `OPEN=1` (step 7).
- **The detail lies on the face, it does not hang in front of it**: `plate`/`rivets` — with the middle in the plane of the face (`plate` of thickness 2×`proud`,
  centre = the face), for a convex (crown) face 0.3–0.5 mm inward. A 5.5 mm plate in front of a medicine cabinet door bakes as
  a "lid": the whole facade is a shaded corner, dirty grey. Check: the mean R and B of the mask over the large faces are not below ~0.6.
- Channel G (edge) is the bending of the normal by a 6 mm bevel (Bevel), minus inner corners (by channel B); "AO inward" marks whole thin parts
  and faces with a detail recessed under them as edge — wear in patches over the whole facade, do not do this. Rebake only G on ready FBX,
  without rewriting the models: `blender … --python Tools/Blender/edgebake.py -- Assets/_Game/Art [name,name]` (~10 s per model).

### 6. Check in Blender

`review.py … --shading` the old and the new on one sheet: `GATE PASS`, 0 DETACHED, no magenta holes, the budget. A 64 px thumbnail:
do the gaps, handles, plinth read.

### 7. The look-dev stand: before and after

- Shoot the old one before the build: `TAG=before`; after — `TAG=ours`. The editor must be closed; launch with graphics, without `-quit`:
  `ONLY=Fridge,Stove "$UNITY" -batchmode -projectPath . -executeMethod Stealth.EditorTools.LookDev.Batch -logFile Logs/lookdev.log`
  (`$UNITY` is the path to Unity 7000.0.0a22, as in `Tools/dev.sh`; `ONLY` is the **prefab** names from `Prefabs/Props`, `StyleKit/Things`,
  `StyleKit/Scanned`, `Items`; `SIZE` is 1536 by default: judge edges on a large frame, not on 512), then
  `python Tools/Art/lookdev_sheet.py --compare before ours` → `Logs/lookdev/sheets/compare_before_ours.jpg`.
  After the run the editor re-saves `ProjectSettings/QualitySettings.asset`: if the file was clean before the run (`git status`),
  restore it with `git checkout -- ProjectSettings/QualitySettings.asset`; if it had changes of its own — leave it and tell the user.
- Both lights: `studio` (what the model is worth) and `lamp` (what the game will do; it is harsher than the game's — there is no bounced light).
  Additionally: `OPEN=1` (doors and drawers open — the insides, the ends), `TEXHALF=1` (half textures, as in the game by default).
- Beside it for scale — the scans `sofa_02`, `ArmChair_01` (no house wears them since 2026-12-30: our sofa and armchair, `upholstery.py`, do), `drawer_cabinet`: rich ones in the same render.
- Send the comparison sheets to the user (`SendUserFile` if available; otherwise the file paths).

### 8. Critic, review, check

- **The critic by pictures** — a subagent gets only the stand's sheets and a description (the template is in `blender-modeling`), plus: "compare with the
  scanned pieces in the same light; what still reads as a generated box". Apply the 2–4 main fixes, repeat; usually 2–3 rounds.
- **Code review** by a subagent after every change (the user's rule): especially the movable parts, `StorageMath.Follows`, `PartSurfaces`,
  the footprints.
- Tests (the whole EditMode), the build; the models have not been opened in the game — say so. The user plays by themselves: give a list of what to look at
  (open the doors and drawers, up close and from 4 m, under a lamp and a flashlight).

## A scan or our own model

First decide whether our own model is needed at all. Scans (CC0) win on material — colour, roughness and wear are taken from the real thing —
and on organic things (upholstery, cushions, carving, plants, boxes); ours win where the game needs control.

| Thing | What to take |
| --- | --- |
| Static, with character: a sofa, an armchair, a plant, decor, boxes, lamps, lobby and lounge furniture, appliances that do not open | **a scan first**, if a suitable one exists |
| Opens (doors, drawers, loot inside, hinges — `Items.Storage`) | **our own model**: a scan is one mesh, it would have to be rebuilt |
| Repeats by the dozen per house (an office chair, a desk, a filing cabinet) and is needed in per-house colours and wear | **our own model** (scans are one-offs, often antiques: the "chair" scan turned out to be a wooden armchair) |

- Sources: **Poly Haven** (CC0 models, no attribution) is the main one; ambientCG — surfaces only; Megascans/Fab — the licence is
  for Unreal only, we **must not**; Sketchfab — check the licence of each model. Every download needs the user's permission;
  CC0 gets an entry in CREDITS.md.
- The price of a scan: its own 2–4K textures (not in the shared arrays, not merged into room batches), often tens of thousands of triangles — LODs are needed
  (A75). Dozens of scans are fine, hundreds are not. Different sources mean different texture density, colour and scale: watch the
  unity within one room.
- Hooking up: `Tools/Art/fetch_cc0.py` → `Art/External/Models`, a "scan → our model" line in `FamiliesBuilder.RealisticProps`
  (replaces ours in the Realistic family, fitting into its footprint; a test counts the replacements).
- For our own model a scan is a **reference**: proportions, where and how it wears; the scanned surfaces (`generate_surfaces.py
  scanned`) are the source of its materials.
- Before converting many things: a trial — the 20–30 most visible static things, the suitable scans beside ours on the LookDev stand,
  plus triangles and memory in a real room.

## What the player actually sees

- In the default style (S16, the Realistic family) furniture is replaced three times: `Styles/PerStyle/S16_Derelict/<name>__S16_Derelict.fbx`
  (the bestiary, by mesh name), `Styles/<Family>/Props/<name>__<family>.fbx` (style_families) and the CC0 scans
  (`FamiliesBuilder.RealisticProps`: table, sofa, armchair are scans). A new model is visible only if all three are removed: delete the copies
  (FBX + meta + their maps in Shapes), remove `model_<name>` from generate_models.py and the line from MODELS of the old script (leaving a comment
  where the model is now), add the name to `build_bestiary.DESIGNED`, and the scan line from `RealisticProps` (the scan-replacement test counts them).
- The check is the LookDev stand: it dresses a prefab with a style as the game does; what the stand showed is what is in the game.
- The fourth place of replacement is the family of the abandoned facility (`Art/Models/StyleProps/Derelict/<name>.fbx`, `derelict_props.py`,
  `Families.BuildDerelictProps`, it looks up by the Body mesh of our model): `DESIGNED` does not touch it. If a prefab is switched to another model
  (coat stand: `coat_stand_bare` → `coat_rack`), the abandoned replacement suddenly starts to match — its drip stand hides the coats.
- The last export into `Assets` must be with `SHAPEBAKE`: an export without it writes an FBX without the UV set `Shape`, while the old maps
  stay — `ShapeMapsTests` catches "maps baked for a model whose file is not there". The check is importing the FBX
  and listing `uv_layers` of every mesh.
- Check the place of loot on a model (`b.Item` in `Furnisher*.cs`) by **surfaces**, not by vertices: a long cue on a billiard table
  has vertices only at the ends, so by vertices the middle of the table seems empty. Points on triangles (a barycentric
  grid) above the worktop, the distance from the place to the nearest one; the model's X axis is mirrored — the place must be free for both signs of x
  (the frame's axis n is Blender −y, it is known).
- Dark wood (≤ 75 sRGB) under one ceiling lamp goes black: the sides away from the lamp lose all form. Walnut and wenge are 7A5034…9C7650.
- Helper subagents for models work in parallel (each its own script, the brief is `Logs/designed/*`): they must not revert other people's FBX
  and must not touch Unity; the `PartSurfaces` rules, removing copies, the two asset runs with `REBUILD=<prefabs>`, the stand and the review come after all of them.

## Pitfalls

- A door's hinge is computed from the mesh of the door itself, without what moves on it (`Storage.WorldBounds(panelOnly)`): a handle on posts
  would move the axis 2–3 cm in front of the door. `StorageTests.ADoorSwingsAboutItsOwnFrontEdgeNotItsHandle` checks this — add
  new furniture with doors to its list.
- The X axis of models is mirrored on import: hinges, handles, an asymmetric `PropFootprints.Foot` are mirrored.
- `meshfix` pulls hanging parts to the body — doors and what is on them must be in `pinned`, otherwise a handle will "stick" to the body.
- Trial stands do not repeat the game: there is no solved bounced light, contact shadows or TAA — what is visible
  only in the game (stripes, a grid) look for in the game.
- A directional texture (laminate wipe marks, the grain of powder paint) draws stripes under grazing light — that is not the model.
- The models script also rewrites other people's FBX: roll back **only the changed ones that are not yours** —
  `git diff --name-only --diff-filter=M Assets/_Game/Art/Models | grep -v -e fridge -e lockers | xargs git checkout --`
  (the names of the remade ones go into `grep -v`). Without `--diff-filter=M` the command would also restore the deleted family versions from step 2.
