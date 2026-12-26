---
name: human-models
description: How to make, remake or extend the USG people (players, the hostage, camp residents, stall owners) at the realistic quality the user approved — the high-level method. Decides what a request really needs (a look made of sliders and clothes, a new garment, a new hairstyle, a change of the face or body, a new figure), the order of work with the user's approvals, the build that puts Blender's work into the game, which tool shows what, the critic's brief, what one part's change does to the others, and how models stay fit for the character creator and the animations. Use FIRST for any request about a human character's looks — "make a new character", "a woman in a raincoat", "he looks like plastic", "add clothes", "better faces", "new hairstyles" — then the part's own skill, human-body, human-clothes or human-hair.
---

# Human models

One realistic person, dressed from a wardrobe, reshaped by sliders: every human in the game is that. This skill says what to make, in
which order, and how it gets into the game; the parts have skills of their own.

| Read | For |
| --- | --- |
| `human-body` | the figure, skin and eyes, faces and ready faces, sliders, hands, what the weights are read on |
| `human-clothes` | garments cut and hung as cloth, shoes, hats, headphones, glasses, their painted maps |
| `human-hair` | hairstyles, beards, brows and stubble, the strands' atlases, the hair shader |
| `stealth-humans` | the game's side: rig, takes, IK, grips, the wardrobe's and the creator's code, who is dressed by what |
| `stealth-code`, `stealth-verify` | C# rules, tests, builds, who may run Unity |

Not for people: `designed-model`'s look-dev stand and `shapebake.py`, `blender-modeling`'s `shapes.py` and `meshfix.py`, the bestiary. The critic's
template in `blender-modeling` is for people too.

## 1. What is really asked for

Most requests for "a new character" need no modelling. Decide this first and say it to the user in one line.

| The request | What it is | Costs |
| --- | --- | --- |
| a person of a certain sort: "a tired woman of forty in a parka" | a **look**: sliders, a ready face, hair, colours, clothes that exist. Players make it in the creator; a ready face is a line in `HumanFaces.cs` (`human-body`); a department's outfit is `StyleConfig.PlayerOutfits`; residents and hostages are rolled by the rules named in `stealth-humans` | minutes, no Blender |
| "add a raincoat", new shoes, a hat | a **wardrobe item** (`human-clothes`) | several rounds; hanging a garment runs 4–25 minutes each time |
| a hairstyle, a beard | a **hair item** (`human-hair`) | often a row of numbers and a minute a try; a new kind of hair (a new drawing, a new way of laying it) is a task of its own |
| "faces look the same", "she looks like a man" | sliders, the skin's maps or the shader (`human-body`) | a slider's change packs every item again |
| "the arm breaks when he climbs" | weights or takes, not the model (`human-body` for weights, `stealth-humans` for takes) | changed weights: every garment tailored and packed again |
| a child, a giant, an old man's bent body: outside every slider | **a second figure**. The game has one model, one skeleton, one set of takes; a second one doubles the wardrobe | ask the user before anything: what it is for, whether sliders and clothes would do |

Never a real person's likeness: the people are fictional. No downloads and no paid generation without the user's yes.

## 2. What the approved quality is

**Liked by the user:** realistic people as detailed as the robot guards beside them; tired, worn, post-apocalyptic; types like on photos of
real programmers; clothes "very detailed with visible difference in cloth materials". **Rejected, not to be tried again without the user's
word:** a toy with a big head and button eyes; a smooth "plasticine" figure; a mesh from a generator ("as bad as possible"); hair with "distinct patches of hair textures, long pike-like pieces
of geometry"; hair painted on the skin.

What makes it read as real, in order of effect:
- **Made the way the real thing is made.** Cloth is cut longer and wider than the body and falls by itself; a shoe is a sole, an upper and laces
  on a last; hair grows from the scalp in clumps. Clothes modelled as "the body, a little thicker" were the plasticine figure.
- **A material for each thing**: fleece, denim, twill, knit, leather, skin, hair are told apart at 3 m by weave, folds and gloss, not by colour.
- **Wear with a reason**: seams faded, knees and cuffs worn, grime where hands and ground reach. Even wear reads as computer-made.
- **Asymmetry**: a crooked nose, folds that differ left and right, a parting off the middle.
- **Shade inside things**: hair darker in its depth, a hood's hollow, the space under a hem. Flat light there spoils the best shape.

Numbers (in the game now):

| | Triangles | Maps |
| --- | --- | --- |
| the base file: skin, eyes, four pairs of brows, hoodie, jeans, sneakers, a hairstyle | 59.9 k; the limit in `check.py` is 60 k, so there is no room in it | skin 2048², each item its own |
| a dressed person | 45–61 k | |
| a top; trousers | 8–13 k; 6–8 k | 2048² base and normal, mask at half |
| shoes; hats and headphones | 4–6 k; 1.5–3.4 k | 1024² (glasses 512²) |
| a hairstyle | 10–30 k, most near 23 k | the shared strands' atlas 2048² |

Say it to the user before going over. In play four people are on screen, mostly 2–8 m away, faces close in the creator.

## 3. How a model reaches the game

```
Tools/Blender/human_pilot/*.py ──(steps' files: Logs/human_build)──▶ human_base.fbx, human_base__<item>.fbx + .json, maps
        ──Tools/dev.sh humans (HumansBuilder)──▶ prefabs HumanRig_*, Wear/base/<item>, StyleConfig.Wardrobe
```

What must stay true, or the creator and the animations break:
- **One skeleton, joints never move.** Sliders bend the flesh round them; the takes play on every build. Height is a scale in the game.
- **Every mesh but the shoes carries the sliders' shapes**, all read from one warp of space (`humanlib/shape.py`), so cloth goes with the skin
  under it. Nobody writes a shape by hand.
- **Parts are painted by name**: `Outfit.<slot>` its own colours, `AccentBand.<slot>` the team's colour, `Hair.<slot>` cards, `AccentHead` skin,
  `Sclera` eyes, `Brows0`…`Brows3`.
- **Saves count by number**: a new hairstyle, garment or slider goes at the **end** of its list in `HumanLook.cs`.
- **The game draws only the front of a face.** Blender draws both: a face wound inwards looks right there and is a hole in the game.
- At most four bones a point; a player sees his own chest, sleeves and hands in first person.

## 4. The order of work

Do not begin a step before the one above has shown what it must.

| Step | Shows, before the next begins |
| --- | --- |
| 1. Say what the request is (section 1); look at today's state with the tools below | what reads as cheap now, in the user's own words; what must survive |
| 2. Study the real thing: photos in your knowledge or on the web (looking only), how it is made, of what, five to eight things that make it recognisable at 5 m | a short plan in words. For a new direction in looks — **the user's choice** first |
| 3. **One pilot** in a trial folder: one garment, one face, two or three unlike hairstyles | beside today's version and a guard in the same light; section 6's checks clean |
| 4. Critic, two or three rounds (section 7) | the critic finds only small things |
| 5. Code review of the scripts by a subagent, its fixes | no open finding |
| 6. Pictures old / new to the user | **the user's word on the look.** Without it nothing is rolled out |
| 7. The rest, the same way; every piece looked at by itself | a sheet of all of them; those below the rest are fixed or named |
| 8. Build into the game: check, prefabs, tests (Unity: ask for the slot when sessions share it) | tests as before or better |
| 9. Look in the game's own light: the creator's pictures, the wearer's own view | pictures sent; what was **not** seen in the running game said plainly |
| 10. Hand-over: the part's skill says what is true now, `Docs/Backlog.md` what is left | a fresh reader can rebuild it |

A pilot first is what worked each time: the user judged one person, then three hairstyles, and only then "remake the rest". A whole set made
before a verdict is work at risk: three earlier ways of making people were rejected whole.

## 5. Build

Blender's path is `BLENDER` of `Tools/paths.sh` (`B` below: `source Tools/paths.sh; B="$BLENDER"`); in scripts use `C:/…` paths, never `/tmp` or `/c/…`; `PYTHONUTF8=1`.

```bash
TRIAL=<scratchpad>/coat Tools/human_rebuild.sh raincoat     # built and left there, the game untouched: every pilot
Tools/human_rebuild.sh shirt afro afro@hat                  # these items, into the game
FROM=paint Tools/human_rebuild.sh shirt                     # begin at a step: dress → tailor → paint → pack
Tools/human_rebuild.sh head                                 # skin, eyes, brows, stubble, the atlases, and the base
Tools/human_rebuild.sh base                                 # the base alone: a take changed
JOBS=8 Tools/human_rebuild.sh hair                          # every hairstyle with its cuts under hats, and the beard: about 8 minutes
JOBS=8 Tools/human_rebuild.sh <…>                           # how many Blenders at once (default 3)
Tools/dev.sh humans                                         # Unity: the people's prefabs, under a minute
```

- **The steps' files live in `Logs/human_build`** (1–2 GB, not in git): the hung cloth, the head, the maps. An item is built on the others' files.
  In a checkout without that folder only a run with no names works, about two hours: copy the folder from the checkout that built last instead (`cp -a`: the
  file times say what the game has taken).
- **A trial folder needs them too**: `mkdir <trial> && cp -r Logs/human_build/. <trial>/` first, or the item has no head and no jeans to lie on.
- **After a trial is accepted, build it into the game by `human_rebuild.sh`**, never by copying files into `Assets`: files copied past
  `Logs/human_build` leave the old version there, and a later build brings it back.
- Runs over two minutes go to the background; a killed build leaves `<folder>/.lock`, remove it when no build is running.
- `check.py` runs at the end of every build: a `FAULT` line stops the copy into the game. `NEW <item>` only names an item the game has not got yet.

What a change makes others do:

| Changed | Build again |
| --- | --- |
| a slider's warp (`shape.py`) | `head`, then `FROM=pack` for everything (minutes); the shirt `FROM=tailor` if the trunk moved |
| weights: trunk, arm, hand rules | `FROM=tailor` for everything, `Tools/dev.sh humans`, then `Tools/human_audit.sh`; a hand also `Tools/held_grips.sh` |
| `figure.blend` or the mannequin | `human_fit.py`, `human_skin.py`, then everything |
| the jeans | every top (hung over them); all other trousers `FROM=tailor` (they stay inside the jeans' outline) |
| the cargo trousers | the long coats `FROM=tailor` |
| the shirt's cut | the vest too (it has that shirt under it) |
| a shoe wider or higher than all others | every pair of trousers |
| a top's neck or hood | `collars.py` (`human-hair`, section 5), then `hair` (what hangs lies on the highest collar of the wardrobe) |
| a hat's edge or shape (`hats.BELOW`) | `hair` |
| the strands' atlas (`locks.py`) | `head` for the map, then `hair` |
| the skin's paint (`skin.py`) | `head` |
| a take (`anim.py`) | `base`, `Tools/dev.sh humans`, then `Tools/human_audit.sh` |

## 6. See it before Unity does

Look at the ends of the sliders, at the takes and from behind — not only at the rest pose from the front: that is where every fault was.

| Question | Tool (each file's head has the arguments) |
| --- | --- |
| does it keep the game's rules? | `human_pilot/check.py -- <folder> [item …]` |
| what is it worth beside a guard and beside the old one? | `human_beside.py` (`shots=`, `clay`: is it the form or the paint; `tag=before`) |
| does skin or another layer come through? | `human_layers.py` (takes and sliders, in cm²), `human_seen.py` (islands, sixteen sides) |
| what does the wearer see looking down? | `human_own.py` (holes in % of his view) |
| hairstyles, many on a sheet; hair in the game's own shading | `human_pilot/heads.py`; `human_pilot/hairview.py` |
| faces | `human_pilot/faces.py` (`men`, `women`, `women+<file of new lines>`, or a .json of any people; `live` while a slider is being made) |
| a slider's ends | `human_shapes.py` |
| defects in numbers, two builds compared | `Tools/human_quality.sh` (`stealth-humans`) |
| in the game's light (Unity) | `Tools/human_look.sh` (the creator's stage; `hair`, `faces`, `close`), `Tools/human_own_view.sh`, `Tools/human_details.sh` |

**A trial's own files must be named, by full paths, or the tool shows the game's**: `models=<trial>/Models/Humans textures=<trial>/Textures/Humans` for `human_beside.py` and `human_seen.py`,
`models=` alone for `human_layers.py` and `human_own.py`; the two folders come after the picture for `heads.py` and after the list for `faces.py`; `human_shapes.py` takes the
.fbx; `check.py` and `hairview.py` take `<trial>` itself. `q=` of `human_beside.py` is the picture's size and samples in percent (60; 100 for the user). `take=Climb` shows its first frame: say `frame=` too.

Judge a pair of pictures, never one alone, and always at 0.5 m, 3 m and 8 m. A number says that something is wrong, a picture says whether it matters.

## 7. The critic

A subagent with pictures only: no code, none of your intentions. The user did not accept edits made "by my own eye"; the critic's rounds were. Give it:
the context (who is seen, from which distance, the budget, that skeleton and rest pose are fixed), old and new in the same light, a guard as the bar,
and what is known and accepted. Ask for:

1. the verdict new against old, and against the guard: would a player call anything cartoonish or made by a program?
2. silhouette and proportions at 4 m and in the dark;
3. defects with the picture's name and the exact place, worst first, and how visible at 2 m;
4. which pieces of a set fall below the rest;
5. the five or six changes with the most effect, each marked form, paint or light.

Apply the first two to four, look again. A finding that the contract forbids (bone positions, the rest pose) is answered, not done.

## 8. Into the game

A **wardrobe item**: the lists it must be named in are in `human-clothes` and `human-hair`. Then:

```bash
Tools/dev.sh humans
FILTER="Stealth.Tests.HumanLookTests;Stealth.Tests.HumanRigTests;Stealth.Tests.WardrobeTests" Tools/dev.sh tests     # full names, `;` between them
```

- `HumanLookTests` holds every slider to every item (cloth within 4 mm of the skin's move), and that each item of the lists is in the wardrobe;
  `WardrobeTests` that hair loads only while worn; `HumanRigTests` that the takes play as authored.
- Texts for the creator go to `Resources/Strings/menu.csv` in Russian and English.
- Then the whole set (`ALL=1`): shaders, content and conventions have tests of their own.
- The builder reads what is in the folder: a deleted item's prefab, texts and list entries are yours to remove.

## 9. Traps

| Sign | Cause | Way out |
| --- | --- | --- |
| the old hair or garment is back after a small rebuild | `Logs/human_build` was older than the game | always build through `human_rebuild.sh`; bring the folder up to date |
| right in Blender, blind or torn in the game | faces wound inwards | orient by the field or the skin; look with back faces culled (`human_own.py` counts them) |
| fine at rest, skin through the cloth on a stout or climbing person | looked at one pose | `human_layers.py` with `looks=` and all takes before showing anybody |
| maps in patches | painted for another unwrapping | paint after every tailor; the pack refuses it, do not get round it |
| everything is 5 % better and nobody sees it | details before form | clay picture at 4 m first; fix the silhouette |
| a "small" new mesh fails the base's budget | the base has a few dozen triangles left | an own item, not a part of the base |
| "looks flat" in the game, fine in Blender's pictures | the path tracer has light the game has not | `hairview.py` for hair, `Tools/human_look.sh` for the rest |
| a whole day in the wrong file | the pipeline before this one is still in the repository | see below |

**Old tools, not to be used:** `human_clothes.py`, `human_head.py`, `human_hairdo.py`, `human_headwear.py`, `human_shoe.py`, the `human_hairpack*` scripts, the
clothes and hair in `human.py` and `humanlib/cloth.py`, `Docs/HumanQuality.md`'s advice on them. They made the models the user called weak. From
`humanlib` the present pipeline takes the weights, the skeleton, the takes, the sliders and the figure's map.

## 10. Checklist

- [ ] Said what kind of request it is; the user chose where a direction was to be chosen.
- [ ] A pilot in a trial folder, beside the old one and a guard; critic's rounds done; the user approved the look.
- [ ] `check.py` without `FAULT`; layers, own view and sliders' ends looked at; triangles and maps within section 2.
- [ ] Built through `human_rebuild.sh`; everything in the "changed → build again" table done.
- [ ] Named in all the lists (the part's skill), at the end of those that saves count by; texts in ru and en.
- [ ] Reviewed by a subagent before the Unity run; the people's tests, then the whole set.
- [ ] The creator's pictures looked at one by one; what was not seen in the running game is said.
- [ ] The part's skill says what is true now; `python Tools/doc_drift.py` is clean.
