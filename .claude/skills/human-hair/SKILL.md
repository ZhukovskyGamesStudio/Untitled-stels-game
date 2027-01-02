---
name: human-hair
description: How hair is made for the USG people — hairstyles, beards, brows, stubble, hair under hats — as cards grown from the scalp strand by strand (Tools/Blender/human_pilot grown.py, cuts.py, falls.py, tied.py, beards.py, locks.py), with recipes for a new hairstyle, the strands' atlases, the shade counted inside the hair, the Stealth/Hair shader, the viewer that draws hair without Unity, how it hangs on collars and follows the head, and the faults that were met. Use whenever a hairstyle, haircut, beard, moustache, eyebrows or stubble is added, changed or looks wrong — bald patches, spikes, flat or plastic shine, a "wig", hair through the skin or clothes — and before touching the hair shader or a hat's edge. Read human-models first for the order of work and the build.
---

# Hair

Hair is **cards**: strips with a picture of a lock, some thousands a head. All 44 hairstyles are grown by one engine from numbers; none is
drawn by hand, none comes from a bought pack. A new one is usually a row of numbers or a function of ten lines.

**The user's rules and words.** No hair is painted on the skin, not even stubble. What was rejected: "distinct patches of hair textures, long
pike-like pieces of geometry, looks not detailed and buggy" — strips that narrowed to a point, over a sculpted shell that read as a wig. The
trial of three strand-by-strand styles was liked, and the rest was remade that way.

## 1. What makes hair read as hair

In order of effect:
1. **Layers with a job each.** `full` covers the skin, `half` is the mass, `thin` is what one sees, `few` is single hairs off the outline. Most cards are in
   the middle two; without the last the head is a helmet.
2. **Clumps that begin together and end apart.** Every card leans to a guide; the drawing thins out at its end. A card that narrows is a spike.
3. **Shade inside.** The hairs between a point and the light are counted when the style is made; deep hair is dark and warm. Without it every
   card is as bright as the next and one sees the cards.
4. **A hairline that thins out**: short, sparse cards over patches of single hairs. A border drawn at one height is a cap.
5. **Shine together or not at all**: straight hair has a band of light, frizz and clipped hair nearly none (`SHEEN`).
6. **Something out of order**: a stray lock, a parting off the middle, ends of unlike length.

Numbers: 10–30 k triangles a style, most near 23 k; the beard 16 k, stubble 4 k. A card is 18–23 mm wide in the lowest layer, 5–8 mm in the
highest. One head filling the screen costs about 0.6 ms, at 2 m 0.15 ms. There is no lighter version for distance.

Real strands (thousands of curves) were weighed and left: other games pay milliseconds and hundreds of megabytes for them, and Unity's package
draws them fast only in the other render pipeline.

## 2. The files

| File in `Tools/Blender/human_pilot` | Holds |
| --- | --- |
| `cuts.py` | the way in for **all** of them (`STYLES`), and the short cuts: messy, tousled, curls, crop, chopped, close, buzz, fade, undercut, quiff, flames, halves, forelock; the tables `SHEEN`, `HANGS` |
| `falls.py` | what hangs: `FALLS`, a row a style (bob, long, veil, curtains, sidepart, layered, wavy, ringlets, bouffant…); fringe, tendrils, how it lies on collars |
| `tied.py` | drawn hair, knots and the ponytail (bun, topknot, loops, pineapple), mohawk, dreads, cornrows, afro |
| `beards.py` | the beard with its moustache |
| `grown.py` | the engine: guides, cards, layers, hairline, tubes and plaits, the counting |
| `hair.py` | what hair stands on: `hairline`, `comb`, `worn` (room for the headphones), ears, weights; makes the four brows, the lashes' place, the stubble |
| `locks.py`, `strands.py` | the two atlases, drawn hair by hair: `hair_locks.png` for hairstyles and the beard, `hair_strands.png` for brows, lashes, stubble |
| `under.py` | hair pressed under a hat (`pressed`), drawn in under a head torch's straps (`strapped`) |
| `collars.py` | the highest collar of the wardrobe all round the neck |
| `hairview.py`, `heads.py` | looking (section 6) |

Each file's head explains its method; read the head of the file you change.

## 3. How a style is laid

A style is a function `style(head) → parts`. The usual one, from `cuts.py`:

```python
def crop(head):
    up, flow = top(1.690, 1.738), pushed(0.35, -0.75, 0.0)               # 1 on the top of the head; the way it is combed
    long_ = lambda q: 0.010 + 0.027 * up(q)                              # metres, by where the root is
    high = lambda q: 0.0022 + 0.0080 * up(q)                             # how far it stands off
    m = Mane.combed(head, 230, inside(0.000, 0.004), flow, long_, high, 11, stray=0.42, sink=0.05, soon=0.8, worn=hair.worn)
    return [felt(…), under(head, flow), *clipped(…), *coat(m, …, half=dict(points=5, gather=0.7)), *edge(head, flow, …)]
```

1. **Guides** — `Mane.combed`: 90–260 lines walk over the skull as `flow` combs them. `stray`: how far each leaves its way (0.03 drawn tight, 0.2 neat,
   0.45 messy, 0.9 every way). `soon`, `sink`: how early it rises, how much it falls again. `leaves`: where it lets go of the skull and hangs.
   What hangs free is `falls.fallen` instead.
2. **Cards** — `coat(m)` lays the four layers; each card starts at its own root and gathers to a guide that runs its way. Change one layer by
   its name: `thin=dict(count=…, gather=…)`. The words are explained at `Mane.cards`; those used most: `count`, `wide`, `gather` (how much of a lock
   it is), `own` (its own wander), `roll`, `points`, `out`/`bulge` (how round the lock is), `share` (of the guide's length), `free`, `blunt`, `over`.
3. **What lies under** — `felt` (hair on the scalp itself, inside the hairline), `under` (patches of hairs over its rim), `clipped` for shaved sides.
4. **The hairline** — `edge`.
5. `made` joins it, presses it under a hat, counts the hairs and hangs it on the bones.

Units are metres; the face looks to −y, his left is +x; the crown is at z 1.783, the ears' middle at 1.648, the jaw at 1.572. Everything takes its
randomness from a seed: the same numbers give the same hair.

**Kinds of drawings** (`kind=`): `hair` picks short, mid or long by the card's length; `curl`, `ring` (small curls), `ringlet`, `frizz`, `beard`. A curl's turns
are in the drawing, the card only hangs. A drawing for 6 cm on a card of 2 is a brush: add a drawing rather than stretch one.

## 4. Recipes

**It hangs (from a bob to the waist)** → a row of `FALLS` in `falls.py`; the comment over the table names every word. Begin with the nearest row:

```python
"wavy": dict(parted=0.002, ends=(1.548, 1.538, 1.530), uneven=0.012, layers=(0.40, 0.08), wave=(0.0140, 0.100), front=(-0.066, 0.060), high=0.007),
```

`parted` (x of the parting, `None` to all sides, `"back"`), `ends` (heights before, beside, behind him), `layers` (which share ends how much higher), `wave` (how
far, how long), `flick` (ends out or in), `front` (how far the curtains come before the face), `fringe`, `kind`, `cut` (blunt ends), `long` (the rest is clipped).

**It stands or lies on the head** → a function in `cuts.py`, begun as a copy of the nearest style, put into `CUTS`. Write first how it is combed
(`flow`), then the length, then the height; look; only then the layers.

**It is tied or braided** → `tied.py`: `knot_at` (where), `drawn` (everything to the nearest knot), `coiled` (the knot), `tube` (ropes, dreads), `plaits` (braids),
`cloud` (an afro). Many small knots: locks between them are short, so many more of them.
- `drawn` combs straight to the knot. That is right for a knot at the ears' height or above; to a lower tie the shortest way from the forehead is down over the face: `first=` is a place behind him
  what grows before the ears is combed to first. A parting with the hair swept along the forehead was tried for the ponytail: from the front it was a short cut combed over.
- `tail` is what hangs from a tie: a middle line that falls off the neck and over the collars, locks round it. A combed head takes some 20 k triangles, so 8–9 k are left for it.
- A tail's parts are marked `"hangs"` (the last of a part): a hat does not press them, or they tear at its edge. Hair that falls from the scalp is pressed as usual.

**A beard** → a function in `beards.py` by the pattern of `beard`: where it grows (`hair.bearded`), chin and cheeks unlike in length, the moustache with
guides of its own. Weighed by its roots, so it goes with the jaw. Stubble is `hair.stubble`: patches, blended and not cut out.

**Brows** → a row of `hair.BROWS` (ends, arc, spread, length, `thin`, `lash`). Styles 0 and 2 are men's, 1 and 3 women's: a woman's brow begins hardly lower than
its middle, or she frowns. The four are parts of the base, `Brows0`…`Brows3`; their material is `HumansBuilder.BrowMaterial`, firmer than hair (`_Opacity` over 1, little light
through them): a few thin hairs on bright skin, lit as a head of hair they are a pale haze whatever the hair's colour.

**Then name it** everywhere (a miss is a style that exists and nobody can wear):

| Where | What |
| --- | --- |
| `cuts.py` | comes by itself from `FALLS`, `CUTS` or `tied.STYLES`; its shine in `SHEEN` if not 1.7; in `HANGS` if it hangs or stands far off the head (`tied.py` has a `SHEEN` and a `HANGS` of its own) |
| `human_pilot/under.py` | a bun, a knot, a crest: `STANDS` (and `BEHIND`, `HIGHER` when it sits where the band goes), or the head torch flattens it |
| `human_pilot/build.sh` | `GROWN` (one file for every hat, `<style>@hat`) |
| `Tools/Blender/human_look.py` | `HAIRS`: do this first, or `human_beside.py` says "no such item" |
| `HumanLookRules.HairStyles` (`Scripts/Core/Player/HumanLook.cs`) | at the **end**: saves keep a style by its number. The dice pick by the list's length and take the face from the same roll: the camp's people, the stalls' keepers and the courier get other hair and faces. Tell the user |
| `Resources/Strings/menu.csv` | `look.hair_<style>` in ru and en |
| `Data/Styles/Styles.asset` | by `Tools/dev.sh humans`, not by hand |

The build is one minute a style and one more for its hat: `TRIAL=<folder> Tools/human_rebuild.sh <style> <style>@hat` (`human-models` section 5).
A beard is a wardrobe item of the slot `beard`: `cuts.STYLES` and `SHEEN`, the test `style == "beard"` in `cuts.py` (weighed by its roots), `build.sh` (where `beard` stands beside `$GROWN`, and in
`hairs`), `human.py ITEMS`, `human_look.py SLOTS`, then the game's lists of `human-clothes`.

## 5. What it must live with

- **Hats press hair, they do not cut it away** (`under.py`): flat under the lining, let out under the edge (`hats.BELOW`), left out where nobody sees it.
- **A head torch lies over the whole hairstyle**: no cut of its own but a shape, `under_torch` (`under.strapped`, added by `pack.drawn_in` to every style, never to an `@` cut),
  which the game sets while the torch is worn (`HumanLookRules.ShapeWeight`, `onHead`). Hair is squeezed to 3 mm under the band and the strap over the crown and swells out to its own
  form within 9 cm. What stands on the crown — a bun, a crest — is named in `under.STANDS` and stays up, the strap going into it; so does hair deeper than 5–6 cm (`deep`). What is
  tied where the battery sits is tied higher with the torch on (`HIGHER`: the neat bun).
  Look: `hairview.py … bob+torch` (`loose=1`: as it was).
  messy, crop, buzz, bun and bob have a file for each hat, all others one for every hat. Another edge of a hat: `Tools/human_rebuild.sh hair`.
- **Headphones**: `hair.worn` keeps room for the band and the pads. Pass it to every mane that stands on the head.
- **Collars**: what hangs lies on the highest collar of the wardrobe and falls into a hood. A new or changed neck: `"$B" -b --factory-startup --python-exit-code 1 --python
  Tools/Blender/human_pilot/collars.py -- <folder with every top's items>`, then `Tools/human_rebuild.sh hair`. It writes `human_hair/_collars.npz` in the repository, from a trial folder too.
- **Weights**: hair on the head takes those of the skin under it; what hangs goes by the head to the jaw, then the neck, then the chest
  (`falls.weigher`, by `HANGS`). By the nearest skin a turned head tore the afro: the nearest is now the neck, now the head.
- **Ears stay clear** (`hair.in_the_ear`); long hair may go over them (`over=True`).
- **Sliders** read the same warp as the skin, at the pack: nothing to do.
- **Loading**: a hairstyle's prefab is loaded while worn. Never refer to one from anything always loaded (`stealth-humans`, Wardrobe).

## 6. Look

```bash
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/hairview.py -- <trial> dump <style> …
python Tools/Blender/human_pilot/hairview.py <trial> <out.png> <style>:yaw=0 <style>:yaw=120 <style>:yaw=0,far=4 light=stage tone=3
```

- `hairview.py` draws with the game shader's own maths and without Unity: half a minute a picture, two or three minutes for nine (in the background). `span=0.42` for what hangs below the
  jaw, or its end is cut off. **Dump again after every build**: an old dump shows
  the old hair. `tone=1…7` are the game's hair colours: look at black (shape is lost), brown, blond (every gap shows). `light=lamp` is one
  ceiling lamp. `items=<folder>` puts an older build beside this one. `show=cards` and `show=shade` say whether a fault is shape or light.
- Views that found faults: front, three quarters, side, **behind**, from above, and `far=4`; what hangs also
  in a take, with the neck and shoulders moving: `human_beside.py -- <out> who=base outfit=hoodie,jeans,sneakers,<style> take=Climb frame=20 turn=150 shots=head models=<trial>/Models/Humans
  textures=<trial>/Textures/Humans`. It is for where the hair lies; its shine is not the game's.
- `heads.py` puts many on a sheet, for the critic and the user: which fall below the rest?
- In the game (Unity, with its slot): `TAG=before HAIR_STYLES=messy,curls Tools/human_look.sh close`, then `TAG=after`: pictures and milliseconds.

## 7. Colour, atlas and shader

- **The atlases are numbers, not colours**: red how light a hair is, green a number of the hair's own (its tint, its shine), blue which way it runs, alpha its
  shape. The game multiplies by the hair's colour, so one picture serves all seven.
- `locks.py`: hairs in millimetres at true scale (0.105 mm a texel), in four densities a kind. A new drawing goes into `LATER`, at the end:
  a drawing's number is its seed, and one put in between redraws all after it. **The 2048² sheet is full**: a new drawing takes the place of
  a spare one of its kind, or the sheet grows (tell the user: it is loaded with every person).
- Import: BC7, anisotropy 8 (without it cards seen along their length smear into bands); `HumanRigTests` holds it.
- **The count**: `grown.counted` stores in the third and fourth UV how many hairs lie towards each side of a point, in the card's own axes, so the shade turns
  with the head. `hair.facing` keeps the faces to the side of their normals, or the import turns those axes over.
- **The shader** is `Art/Shaders/Hair.shader`, its head says how it is lit; its values are set in `HumansBuilder.HairCardMaterial`, with the reason for each beside it.
  Change the shader or a value → the same in `hairview.py` (`MATERIAL`, `lobes`), or the viewer lies from then on.
- A hair material begins as a copy of URP's Lit: a property named like one of Lit's keeps Lit's value unless it is set there (`_SpecColor` was Lit's dark grey, and no hair
  shone whatever the strength said; `HumanRigTests.EveryHairMaterialShines`).
- **The cut's edge.** Under TAA and the upscalers every pixel cuts at a level of its own, another each frame (`_HairDither`, `ScreenSmoothing`), and the frames blend. For that hair
  marks itself in the camera normals' alpha (−1), and our temporal filter keeps its old frames there (`StealthByHair` in `StealthTemporalAA.hlsl`): it took every gap between
  hairs for a surface just uncovered, and hair's edges sparkled. With several samples a pixel (the creator) the alpha goes to coverage.
- The depth passes cut by the same `SampleBaseMap`: a pass that cuts otherwise balds the card. No coverage-keeping mips: a lock keeps its coverage by itself.
- What lies under the cards (`felt`: card x 0) has 15 % of the shine: its faces are big and flat, and each glinted as a pale patch between the locks.

## 8. Faults met

| Sign | Cause | Way out |
| --- | --- | --- |
| spikes, "pikes" | cards that narrow, drawings that run to one point | the drawing thins out; `taper` near 1; more `few` |
| a wig, a helmet | cards over a sculpted shell; no `few`; one hairline height | grown from the scalp; `edge` over `under` |
| a tuft or a crater at the whorl | half of two opposite ways is no way | the engine's `agree`; curly hair `about_the_whorl`, `levelled` |
| long hair goes through the skull | points spread evenly along the line | `ease` 1.5 (closer near the root); more `points` |
| waves come out straight | each lock waves in its own time | in step with its neighbours: `step_of` |
| skin shows at the temple | a card's side went in, its middle did not | the engine lifts both; look from three quarters |
| a dark rim round clipped hair | the felt's edge shows | begin it 2–3 cm in (`hairline(q) - 0.030`…), let `clipped` cover |
| dark rungs behind the hairline, seen in blond | the big locks' roots stand in a row like a comb's teeth | short fine cards over them (`roots` in `tied.drawn`) |
| a crop shines like a plastic cap | all of `SHEEN` for hairs that stand every way | 0.6–1.4 |
| frizz is a heap of chips | drawn up to the card's edges | a puff that thins to every side (`locks.frizzed`) |
| a skin fade is blotches | patches scattered thinner and thinner | a drawing that thins out downwards (`dots`) |
| holes in a cloud of hair | spread evenly on the scalp, not in the cloud | `tied.cloud` spreads it over the cloud |
| hair across the neck | rooted lower than it is cut, no guide of its own | none grows there but the hairline's (`falls.hung`) |
| rows of boards in a big wave | too few points for a rise of 2 cm | 26 points |
| a solid black clump on the shoulder | a card's two edges laid on the collar each by itself | move them together (`falls.laid`) |
| a bald ring round the ear | whole patches dropped | drop only the faces that reach into it |
| 7 cm long shreds under a hat | half a card pressed, half let out | `under.pressed` drops the torn ones |
| the picture does not change | an old dump, or `Logs/human_build` not used | dump again; build by `human_rebuild.sh` |

## 9. Checklist

- [ ] The nearest style was the beginning; combing, length, height were right before the layers.
- [ ] Seen from six sides in black, brown and blond, under one lamp, at 4 m; what hangs also in a take.
- [ ] Under a hat, with the head torch, with headphones, over the hoodie's hood and the coat's collar.
- [ ] 10–30 k triangles; no skin through it but where it is meant to.
- [ ] Named in every list of section 4; texts in ru and en; `Tools/dev.sh humans`, the people's tests.
- [ ] A critic and then the user saw it beside the others.
- [ ] Shader changed → `hairview.py` changed with it. New kind of fault → a line in section 8.
