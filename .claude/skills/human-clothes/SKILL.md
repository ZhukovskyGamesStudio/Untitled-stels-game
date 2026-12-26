---
name: human-clothes
description: How clothes are made for the USG people — tops, trousers, coats, shoes, hats, headphones, glasses — cut as a pattern, hung on the figure by our cloth solver, tailored into a game mesh and painted texel by texel (Tools/Blender/human_pilot patterns.py, dress.py, tailor.py, paint_*.py, shoes.py, hats.py), with recipes for a new garment and all the lists it must be named in, how layers lie over each other through every animation and body slider, how each cloth is told apart, and the faults that were met. Use whenever a garment, shoe, hat or accessory of a person is added, changed or looks wrong — skin or trousers coming through, holes at the collar, puffy or painted-on cloth, spikes in the armpit, a hem in the shoe, blurry fabric. Read human-models first for the order of work and the build.
---

# Clothes

A garment is **cloth that was cut and let fall**, not a thicker body. The user likes these clothes ("very detailed with visible difference in
cloth materials"); keep to the way they are made. What came before — the body's surface pushed outwards — gave puffy rolls and the plasticine look.

## 1. What makes cloth read as cloth

In order of effect:
1. **More cloth than body.** A sleeve is 4–11 % longer than the arm, a body 2–9 % longer than the trunk: the rest gathers over the cuff, in the elbow, above the
   rib. Folds come from this alone; nobody draws a fold.
2. **Weight and stiffness of its own.** A shirt is 0.16 kg/m² and bends at 2e-6, denim 0.45 and 1.2e-5, a padded vest 0.55 and 6e-5.
3. **What it is sewn of**: seams that pucker, rows of stitches, ribs, facings turned in, a pocket with thickness. A garment without seams is a skin.
4. **A weave one can name at half a metre**: twill, fleece with pills, cable knit, corduroy, ripstop.
5. **Wear where a life wears it**: crests paler, knees and cuffs rubbed, mud from the hem up, a stain, a mend.
6. **Left unlike right.** `uneven` and the solver give it; do not mirror a garment.

Budget: a top 8–13 k triangles with its collar or hood, trousers 6–8 k, shoes 3.7–6 k a pair, hats 1.5–2 k, headphones 3.4 k.
Maps 2048² for garments, 1024² for shoes and hats, 512² for glasses; the mask at half.

## 2. The four steps

| Step | File | What it does | Look at |
| --- | --- | --- | --- |
| **dress** (4–25 min) | `patterns.py` numbers, `tops.py` / `bottoms.py` shapes, `sew.py` + `native/cloth.cpp` solver, run by `dress.py` | cuts the cloth round the figure, lays it out as long and wide as it is sewn, lets it fall over what is worn under it → `cloth/<garment>.blend` | the `DRAPE` lines of `logs/dress_<item>.log`: "still moving" 3–35 mm/s for a garment (a collar or hood up to 280), "stretched" (5, 50, 95 % of the threads) about 0.93, 1.00, 1.20. A good line says nothing about how a hood lies: look |
| **tailor** (a few minutes) | `tailor.py`, `seams.py`, `posed.py`, `vents.py`, `game.py` | arms let down, layers put in order, ends turned in, thinned to the game's triangles, islands, weights | `clay` pictures; the triangle count |
| **paint** | `paint.py` → `paint_tops.py`, `paint_bottoms.py`, `paint_shoes.py`, `paint_gear.py`; `cloths.py`, `texel.py` | colour, relief, shine for every texel, by where it was cut | pictures at 0.5 m |
| **pack** | `pack.py`, `morphs.py` | the game's file with sliders and maps | section 6 |

**Every point remembers where it was cut** (`cut`: a place on the resting body). A pattern class turns that place into coordinates a tailor would use, and the
same coordinates place the islands, the seams, the pockets, the wear. That is why a pocket stays a pocket however the cloth hangs. Coordinates of a top:
`x`, `z`, `sleeve`, `armhole` (metres from its seam), `side` (< 0 front), `along` and `round` (down and round the arm), `under` (the underarm seam), `cuff`, `band`
(> 0: in the rib), `u`, `v` (flat cloth). Of trousers: `side`, `out_seam`, `in_seam`, `rise`, `waist`, `hem`, `round`.

`FROM=tailor|paint|pack` begins later (`human-models` section 5): only a changed cut or cloth needs the solver again. A hood or collar is hung with its garment, never alone. The painting must follow every tailor:
an unwrapping is not the same twice, and the pack refuses maps of another one.

## 3. A new top or trousers

Take the nearest garment and change its cut. All sizes in metres.

1. **The cut** — a class in `patterns.py`, in `TOPS` or `BOTTOMS`:

```python
class Joggers(Trousers):
    LEG_END, SLOPE = 0.098, 0.0                 # the hem's height; how much longer behind
    LEG = (0.089, 0.073, 0.050)                 # radius at the hip, the knee, the hem
    CUFF = 0.060                                # a rib round the ankle
    SEWN = dict(length=1.03, loose=1.04, uneven=0.009, cuff=0.040)      # longer and wider than the leg by so much
    CLOTH = dict(weight=0.34, bend=6e-6, hemmed=1.5)                    # kg/m², N·m, how much stiffer the hem is
```

   A top besides: `HEM`, `BAND`, `CUFF`, `ARMHOLE`, `OPENS` (a front opening down to there), the sections `Z`/`WIDE`/`FRONT`/`BACK`, `ARM`, `OVER`, `NECK`, `TUCKED`, `END`
   (a rolled sleeve), `HANGS` (how freely it falls from a belly), `FACING`, `PARTS` (a long coat's opening). Waist and seat are the same for all trousers, so every top
   fits all of them. Pockets are outlines (`polygon`), made thick in `high()`.
2. **What is sewn to the neck** — a branch in `dress.py top()`: `tops.hood`, `collar`, `neckband` or `lapels`.
3. **Triangles** — `tailor.TRIS`; a special piece (a belt, a card on a strap, a cable) by the pattern of the garment that has one.
4. **Paint** — a function in `paint_tops.py` or `paint_bottoms.py`, a line in `paint.py GARMENTS` (section 4). The build paints and packs whatever it hangs, so write five lines first
   (`wash`, the lining darker, `tshirt` under an open neck), look at the `clay` pictures, and paint in earnest when the form is right.
5. **Slot** — `human.py ITEMS`: `"raincoat": ("top", "raincoat")`. An item it does not know is packed as hair.
6. **Build in a trial folder**, look (section 6), show; then into the game.

The figure has his arms held out while the cloth falls. `sew.drape`'s numbers for the solver are at its head; change them only for a cloth that will not come to rest.

**Name it everywhere** (a miss is a garment that exists and nobody can wear, or that no tool looks at):

| Where | What |
| --- | --- |
| `human_pilot/patterns.py`, `dress.py`, `tailor.py`, `paint.py`, `human.py ITEMS` | the steps above |
| `human_pilot/build.sh` | `TOPS`, `TROUSERS`, `SHOES` or `HATS` |
| `human_look.py SLOTS`, `human_layers.py TOPS` or `BOTTOMS`, `human_own.py TOPS`, `human_seen.py` (its default tops) | the look tools |
| `collars.py HOODS` | a top with a hood |
| `HumanLookRules.WearItems` (`HumanLook.cs`) | at the **end** of its slot: saves keep an item by its number. The dice pick by the list's length: random people change, and may wear the new piece |
| `Resources/Strings/menu.csv` | `look.i_<item>`, ru and en |
| `ClothesUnlocks.Found`, `ClothesHanger.ColourOf` | only if it is found in the run and not worn from the start (then `ConspiracyRoomTests`) |
| `StyleConfig.PlayerOutfits` in `Data/Styles/Styles.asset` | only if a department wears it out of the box |

Then what lies on it: a higher neck → `collars.py` and `hair`; trousers fuller than the cargo → `tailor.FULLEST` and the long coats.

## 4. Paint

`texel.Sheet` hands every texel its point of the dense cloth: `s.cut`, `s.piece`, `s.co`, `s.n`, `s.crest` (fold or valley), `s.inner` (the lining). The paint is numpy over a few
million texels: `s.paint(where, colour, smooth, metal)`, `s.shade(k)` multiplies, `s.height` is in metres and becomes the normal map. Colours are written as sRGB hex: `wash`, `dirt` and `zip` take the string,
`s.paint`, `sewn`, `made` and `slanted` take `hexed("5f6166")`.

```python
def joggers(s):                                               # (shortened)
    c = patterns.Joggers(s.cut)
    w = Cloth(s, s.piece == BODY, c, seed=1100)
    w.wash("5f6166", "8b8c8f")                                    # base, and paler where sun and wash took it
    ribs(s, w.k * band, c.u * 2.1)                                # the rib knitting of the waist
    w.pills(…); made(w, c, dark); slanted(w, c, dark)             # wear, seams with their stitches, pockets
    ground(w, c, 0.9)                                             # mud from the hem up
```

In this order: colour and wash, weave, seams (`sewn`, `set_in`, `made`), things sewn on (`patch`, `button`, `zip`), creases, then wear (`pills`, rubbed knees), then dirt
(`dirt`, `spill`, `ground`, `sleeve_grime`, `sweat`), last the lining darker. Ready cloths to begin from: `denim`, `knit` and `cable`, `plaid`, `leather`, fleece in
`paint_tops.fleece`, corduroy in `paint_bottoms.wide`. `denim`, `leather`, `made`, `slanted` and `ground` are in `paint_bottoms.py`, the rest in `cloths.py` or `paint_tops.py`: import what the other file has. A collar or belt has no pattern: `On(u, v)` with metres along and across.

- **Measure weave in real millimetres** (`wide=0.0011` is a thread, `0.0034` a stitch). A weave drawn too big is what "blurry fabric" and "toy" come from.
- Base between 50 and 240 sRGB, metal 0 or 1, no light and no shadow in the colour except where something lies in a fold.
- No words, logos or badges of real makers; letters need ru and en.
- The team's colour is a part of its own (`AccentBand`: the shirt's lanyard, the cargo's cable), taken off the mesh by `game.split_off`: a new one is named at `coloured` in `tailor.py main`. One small thing is enough.

## 5. What lies over what

Every top goes with all trousers, shoes, hats, on every body, in every take. The rules that keep it so are in `tailor.py`; a new garment gets them by its kind:

- Trousers hang over the shoes (`dress.shod`: the widest of all); all others stay inside the worn jeans' outline (`seams.within`), so any top fits over any trousers.
- A top hangs over the jeans and their belt (`over_belt`); tucked, its fold sits on the waistband (`on_the_waist`); a coat's skirts go over the fullest trousers (`over_pockets`).
- The vest has its own shirt under it and is weighed at the shoulder as that shirt.
- What lies on a cloth goes with that cloth, for weights and sliders alike (rule `"over"`, the attribute `under`): each by its own place, they part by millimetres.
- A stiff thing hung on cloth moves whole: `tailor.stiff`, called for the shirt's card alone; another needs its own call.
- **A long coat is open below the waist** in front and behind (`PARTS`, `vents.py`), each side with its own leg: closed, a stepping thigh comes through it.
- Weights are read where the cloth was cut, by the skin's own rule (`seams.weights`), evened over 3 cm at the armpit (`eased`). A trouser hem goes with the foot (`shod_hem`).
- Shoulders are put right **in the Idle pose** and carried back to the rest (`posed.py`): cloth hung on held-out arms stood in a point there.
- Open ends are turned in (`FACING`), or the wearer looks through them. The T-shirt at an open neck lies against the garment's inside.

## 6. Look

`check.py` first, then:

- `human_layers.py -- models=<folder> tops=<item>`: cm² bared through every take, and `looks=stout` for the sliders. Compare with the same for the shirt or the hoodie.
- `human_seen.py`: islands of skin in the cloth from sixteen sides, at rest and `take=Climb,CrouchWalk`. The aim is 0; an open collar shows real skin.
- `human_own.py`: holes the wearer sees looking down at himself. Compare with today's garments.
- `human_beside.py -- <out> who=base outfit=<…> shots=body,torso,feet`: with `clay` for form, `turn=180` from behind, `take=Work`.
- With every kind of neighbour: over the slimmest and the fullest trousers, with boots and flats, with the hood under long hair.

## 7. Shoes, hats, headphones, glasses

- **A shoe** (`shoes.py`) is a class in `KINDS`: sole with a toe spring, upper of stitched panels on a last, padded collar, tongue, laces, a sock. `Shoe` is the
  low trainer; `Canvas`, `Boot`, `Loafer` change its numbers (`OUTLINE`, `SOLE`, `TOP`, the profiles `TY`/`TH`, `PARTS`: each part's share of triangles) and what they are
  built of. Only the left is made. No sliders: a shoe keeps its last. A new outline wider than the widest: hang the trousers again (`shoes.widest`).
- **A hat** (`hats.py`) is a function in `THINGS`: parts as distance fields over the skull, `INSIDE` 2.6 mm off the skin. Its lower edge is a line in `BELOW`, by which the hair is
  pressed. A new hat is named in `BELOW`, in `hats.made`'s list of what is cut at the back, its cloth parts in `hats.CLOTH`, in `cuts.HATS`, `human_look.HATS`, `build.sh` (`HATS`, and `hairs`: messy, crop, buzz, bun and bob have a file for
  each hat, `<style>@<hat>`), and besides the lists of section 3; then `Tools/human_rebuild.sh hair`.
- **Headphones** (`headphones.py`) sit on the ears; hair keeps room for them (`hair.worn`).
- **Glasses** are wires bent round lenses (`hats.wires`); there is no glass in them.
- Everything on the head is weighed to the head bone alone.

## 8. Faults met

| Sign | Cause | Way out |
| --- | --- | --- |
| spikes in the armpit when the arm comes down | weights change over too few millimetres | `tailor.eased` |
| a fin under the arm | a pattern stretched where sleeve meets flank | the masks in `tops.pattern` follow the armhole's edge |
| a hood slid to one shoulder, standing off like a wing | seen on a stiff coated cloth; softer (`bend` 2.2e-5 → 1.5e-5) was better, not cured | look from behind first; begin from the parka's hood and its numbers |
| rings or bumps at the belly and back of a thin coat | the belt's buckle and loops under it print through | look at `q=140`; more air over the belt, or a stiffer cloth |
| a pointed shoulder with a dent under it | shaped with the arms held out | `seams.shouldered` in the Idle pose |
| the heel through the trouser leg at every step | the hem goes with the shin or the foot alone | `shod_hem`: 0.9 at the heel, 0.3 at the instep, none from 0.18 m up |
| skin through a stepping coat | a closed skirt is one wall between two legs | `PARTS` |
| a dark ragged patch | something else in the scene, or the body, a millimetre out of the cloth while the shade was baked | bake with the body `slimmer`, nothing else left in the scene |
| a hole to the floor in the wearer's view | a loose end of the T-shirt, a belt standing off, an unturned edge | `laid`, `tailor.hoop(drawn=True)`, `FACING` |
| lapels or a belt part from the coat on a slider | each read the warp by its own place | rule `"over"` |
| a dark diamond on a lapel | one triangle across its roll | give the roll its triangles (`NECKS`) |
| the belly's cloth follows the body in underneath | the plain warp | `HANGS`, `morphs.hung` |
| a bent card on a stout wearer | the slider bends stiff things too | `stiff` |
| streaks down a shoulder | a pattern that runs down lies flat there | multiply by `w.lie` |
| "painted for another layout" | tailored again without painting | paint |
| the garment is packed as hair | not in `human.py ITEMS` | add it |

## 9. Checklist

- [ ] The real garment studied: what it is sewn of, its cloth's weight, five things one knows it by.
- [ ] Hung in a trial folder; the solver came to rest; the clay picture reads at 4 m before the real paint; the hood or collar seen from behind.
- [ ] Painted in the order of section 4; the weave is in real millimetres; wear has a reason.
- [ ] Layers, holes and own view no worse than the shirt's and the hoodie's; stout, slim and a woman's body; all takes; from behind.
- [ ] Named in every list of section 3; collars, hair and coats built again where its neck, hood or fullness asks for it.
- [ ] Critic, then the user; `Tools/dev.sh humans`; the people's tests.
- [ ] A new way of doing something is in this skill, a new fault in section 8.
