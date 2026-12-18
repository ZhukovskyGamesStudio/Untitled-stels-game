# Human quality pass (the character generator in Blender)

What the pass over `Tools/Blender/human.py` and `humanlib` found, changed and measured: the shoulder joint, garment
weights, the build's audit, the regression stand. The contracts are untouched: the `Rig`, the bone names, the takes,
the part and slot names, the shape keys and `morph.PARAMS`, the sidecar, the texture formats, the FBX export.

## How it is measured

- **The stand** `Tools/Blender/human_diag.py` (the `stealth-humans` skill): the game's own FBX, each department's
  production preset (shapes, height, outfit), 31 diagnostic poses and 50 frames of the takes. Per pose: stretched cloth
  faces (over 1.35 of their rest edge) and skin faces (over 1.6), and the bone they hang on; **layer pokes** — vertices
  of an inner layer covered by the outer one at rest and more than 1.5 mm out of it in the pose (a layer between them
  still hides it); the trousers' hem over the shoe; the weights' audit; the build audit of every part.
- **Before** is the committed set of models copied aside (`Logs/human_diag/models_before`), measured by the same stand.
- **A/B of the weights** without a rebuild: `human_diag.py … reweight` lays the current rules on the meshes as they are;
  `HUMAN_WEIGHTS` switches each rule off. Every rule below was measured alone on the four presets over 11 poses (stand,
  elbow 90/130°, arms overhead, arms forward 90°, deep squat, knee 90°, Run, CrouchWalk, Work, Climb).
- **Fixed cameras, each part its own colour**: the stand's pictures are `<pose>__<region>.png`, the same framing before
  and after.

## Decisions

1. **The shoulder joint is the skeleton's for every build** (TZ 5.1, option 1). The body's geometry put the joint at
   `J["shoulder"].x × Build.shoulders` while the bone stayed at `J["shoulder"]`: 6.6 cm off at 0.6 and 1.4 (measured by
   `human_shoulder.py`, the `SHOULDER` lines). Now `body.shoulder_at` gives the bone's joint to the trunk, the sleeve, the
   cloth's pattern and the weights; a broad build widens the girdle's flesh round it (`trunk.GIRDLE_BREADTH`, the
   deltoid cap's reach in `arm.sleeve`). Joints stay fixed, so the takes stay shared and the bind pose one.
2. **`eye_size` is the slit's size, not the eyeball's** (TZ 7). Adult eyeballs differ by a millimetre or two; what reads
   as big or small eyes is the opening. The ball stays `face.EYE_R`, the slider widens and opens the slit round it; the
   name and the editor's contract stay as they are.
3. **The production builds live in one place**, `body.BUILDS` (TZ 14): `human_trunk.py` had its own copy that had
   drifted (QA neck 0.84 against 0.90, sysadmin waist 1.22 against 1.28, belly 0.045 against 0.065, hips 1.08 against
   1.10, designer neck 0.82 against 0.88).

## Defects

| Defect | Cause (confirmed) | Files | Verification | Result |
| --- | --- | --- | --- | --- |
| A broad build's deltoid hangs as a separate ball, a narrow one's arm turns inside its own flesh | the geometry's shoulder scaled with `Build.shoulders`, the bone did not | `body.py`, `trunk.py`, `arm.py`, `cloth.py` | `human_shoulder.py` at 0.6 / 1.0 / 1.4, old and new | joint off 0.0 cm at every build; the arm stays attached at 0.6 and 1.4 |
| Forearm skin comes out of the sleeve at a bent elbow | a sleeve's weights read 2–4 cm off the arm kept the upper arm's say below the elbow; the skin under it had little | `human.py` (`onto_body`, `part_weights`, `cuff_weights`) | A/B per rule, 4 presets × 11 poses; stand pictures `elbow_130__elbow` | skin out of the tops −11 / −6 / −2 % (backend, sysadmin, QA), designer +3 % (noise) — against a control build |
| Neck skin comes out over the collar when the head bows | a collar weighted by the distance to the bones takes the neck where the skin has the chest — partly: a collar given the skin's own rule had fewer pokes on QA only | `human.py` (tried and removed) | A/B: half and whole rule, two heights, only on the skin; then rebuilt | not fixed: the rule raised pokes on the sysadmin (+13 %) and the designer (+8 %) and stretched collars +20–60 % |
| Cloth stretched at the armpit and chest with the arms raised | the same: the top's weights read off the body | `human.py` (`onto_body`) | A/B, then rebuilt | see the table |
| The vest's shell had faces facing in (6 edges wound against their neighbours, on the vest and its shirt) | `orient_like` turned each face like the nearest sculpt face; on a 5 mm doubled shell that is the other layer's | `humanlib/build.py` (`orient`) | the new `winding` check of the audit | 0 on every part |
| The stands measured other people than the game | `human_trunk.py` kept its own builds | `human_trunk.py`, `body.py` | the numbers above | one table |

## Hypotheses

- **Confirmed**: the shoulder offset (code and stand); sleeves weighted off the body (A/B); the vest's winding (audit).
- **Refuted**: the neck's pokes are the collar's weights by distance alone — the neck skin's rule on the collar
  helped one preset of four; the trousers' knee ridge is the thigh/shin weights by distance — a blend along the leg raised stretched
  trouser faces by 8–14 % on three presets (rejected); the shoe's shaft leaves the trousers because it follows the
  foot — making it follow the shin raised stretched faces on the boots by 40 % (rejected); the hoodie's hem must be
  read on the body like the rest of the top — laid on the hips it parted from the trousers' waistband (now read in
  place under `HEM_UP`).
- **Noise**: two rebuilds of the same rules differ by up to ±10 % on a preset's sums (the cloth's decimation and the
  shapes' projection are not bit-exact); a change smaller than that is not counted as a result.
- **The metric, corrected on the way**: "out of the outer layer" first counted the skin in a shirt's collar under a
  vest's V as a poke (pictures showed nothing) — a layer between them now hides it; a poke is more than 1.5 mm (a
  half-millimetre threshold counted the cloth's own flutter).

## Before and after (production presets, every pose)

Sums over the 31 diagnostic poses and 50 take frames: layer pokes in vertices, stretched faces.

| Preset | What | Before | New geometry, old weights | After | Weights' share |
| --- | --- | --- | --- | --- | --- |
| backend | skin out of the top | 1570 | 1631 | 1446 | -11 % |
| backend | waistband out of the top | 389 | 706 | 703 | -0 % |
| backend | stretched faces: AccentHead | 6277 | 6277 | 6359 | +1 % |
| backend | stretched faces: BodyClothes.top | 2280 | 2250 | 2450 | +9 % |
| qa | skin out of the top | 2514 | 2487 | 2440 | -2 % |
| qa | waistband out of the top | 191 | 257 | 251 | -2 % |
| qa | stretched faces: AccentHead | 7552 | 7552 | 7738 | +2 % |
| qa | stretched faces: BodyClothes.top | 2472 | 2459 | 2588 | +5 % |
| sysadmin | skin out of the top | 1489 | 1769 | 1666 | -6 % |
| sysadmin | waistband out of the top | 237 | 245 | 241 | -2 % |
| sysadmin | waistband out of the shirt (under the vest) | 47 | 50 | 41 | -18 % |
| sysadmin | stretched faces: AccentHead | 6774 | 6774 | 6801 | +0 % |
| sysadmin | stretched faces: BodyClothes.top | 689 | 690 | 703 | +2 % |
| sysadmin | stretched faces: Outfit.top | 10040 | 10048 | 8617 | -14 % |
| designer | skin out of the top | 1903 | 2100 | 2170 | +3 % |
| designer | waistband out of the top | 585 | 584 | 560 | -4 % |
| designer | stretched faces: AccentHead | 6875 | 6875 | 7084 | +3 % |
| designer | stretched faces: BodyClothes.top | 2027 | 1983 | 1892 | -5 % |

"New geometry, old weights" is a control build (the new shoulder and the rebuilt cloth, `HUMAN_WEIGHTS=none`); the
last column is what the weight rules alone change against it. The trousers and the shoes are the same in all three (the
trouser and shoe rules were rejected); the shoe-out-of-trousers count (the shoe's top leaving the hem's bottom) is the
same in all three and left out.

- **The weight rules** (`body`, `cuff`): skin out of the sleeves and collars −11 % (backend), −6 % (sysadmin), −2 %
  (QA), +3 % (designer, within the noise); the sysadmin's shirt under the vest −14 % stretched faces, the designer's
  jumper −5 %; the backend's hoodie and QA's shirt +9 % / +5 %.
- **The rebuilt geometry** (the fixed shoulder joint in the shoulder shapes, the cloth re-cut): more neck skin out of the
  collars on the presets whose shoulders are far from 1 (sysadmin 1.08: +19 %, designer 0.87: +10 %) and the jeans'
  waistband under the hoodie's hem on the backend (+81 %, a few vertices at the hips a pose). Open, below.


### The worst slider combinations (TZ 11.2)

`human_diag.py … shapes=worst`: each combination on all four presets, at rest (the layers it opens and how far the shape
itself stretches a face) and in three poses (arms overhead, elbow 130°, deep squat); sums over the four.

| Case | Pokes before → after | Stretched faces in the poses before → after | Worst stretch of the shape itself before → after |
| --- | --- | --- | --- |
| shoulders+limbs+ | 579 → 492 | 3244 → 3030 | 3.27 → 3.27 |
| shoulders-limbs- | 540 → 626 | 3175 → 2988 | 3.34 → 4.25 |
| neck-shoulders+ | 834 → 844 | 3208 → 3025 | 6.33 → 6.33 |
| neck-shoulders- | 801 → 798 | 3198 → 2996 | 6.33 → 6.33 |
| waist-belly+ | 503 → 531 | 3218 → 3017 | 7.79 → 7.79 |
| waist+belly+ | 500 → 475 | 3235 → 3025 | 7.84 → 7.84 |
| chest+waist- | 563 → 649 | 3273 → 3043 | 2.02 → 2.65 |
| hips+limbs- | 449 → 546 | 3202 → 3017 | 3.74 → 4.25 |
| hips-limbs+ | 568 → 415 | 3225 → 2993 | 3.91 → 3.91 |
| face_len+chin_fwd+ | 446 → 457 | 3219 → 3012 | 1.59 → 1.59 |
| face_len-chin_fwd- | 439 → 448 | 3219 → 3012 | 3.04 → 3.04 |
| face_len+nose_len+ | 450 → 459 | 3219 → 3012 | 1.62 → 1.62 |
| face_len-nose_len- | 441 → 448 | 3219 → 3012 | 3.05 → 3.05 |
| jaw_w+chin_w- | 443 → 449 | 3219 → 3012 | 1.11 → 1.11 |
| jaw_w-chin_w+ | 432 → 452 | 3219 → 3012 | 1.31 → 1.31 |
| eye_size+eye_open+ | 424 → 443 | 3219 → 3012 | 1.97 → 1.97 |
| eye_size-eye_open- | 424 → 443 | 3219 → 3012 | 1.33 → 1.33 |
| eye_size+eye_deep- | 424 → 443 | 3219 → 3012 | 1.60 → 1.60 |
| eye_size-eye_deep+ | 424 → 443 | 3219 → 3012 | 1.21 → 1.21 |
| eye_tilt+eye_z+ | 424 → 443 | 3219 → 3012 | 1.33 → 1.33 |
| eye_tilt-eye_z- | 424 → 443 | 3219 → 3012 | 1.38 → 1.38 |
| mouth_w+lips+ | 431 → 443 | 3219 → 3012 | 1.10 → 1.10 |
| mouth_w-lips- | 430 → 444 | 3219 → 3012 | 1.09 → 1.09 |
| sex_full | 547 → 583 | 3163 → 2997 | 3.16 → 5.63 |
| sex_soft | 524 → 557 | 3154 → 2976 | 7.80 → 7.80 |

The poses' cloth stretch is down 6 % in every combination (the weight rules). The shape itself stretches more where the
shoulder slider is far off (`shoulders-limbs-` 3.3 → 4.3, `sex_full` with `shoulders+1` 3.2 → 5.6): the girdle's flesh
now changes round a fixed joint instead of the whole arm moving — open.

## Open

- **P0**: neck skin out of the collars on the presets with shoulders far from 1 since the rebuild (sysadmin +19 %,
  designer +10 %; a hypothesis, not checked: the girdle's flesh widening round the fixed joint lifts the trapezius into
  the collar); a few
  trouser waistband vertices come out under the hoodie's hem at the hips (backend, since the rebuild); the knee's ridge in a
  deep squat and the trousers' stretch in squats and the ladder (worst 2.5–10 × an edge — the trousers' field and the
  thigh's weights, not the knee blend); a fist stretches the knuckles' skin (500+ faces × 5: the finger weights at the
  knuckles); the hood folds at the shoulder with the arms overhead.
- **P1**: hands (the fist above), eyes (the slit's jagged edge at 1.3 mm), hair (cards' silhouette) — not touched.
- **P2**: individuality of the four — not touched.

## Reproduce

```bash
cp Assets/_Game/Art/Models/Humans/*.fbx Assets/_Game/Art/Models/Humans/*.json Logs/human_diag/models_before/   # before a change
Tools/human_rebuild.sh base shirt vest jumper parka tracksuit trench headphones                               # the change
blender -b --python Tools/Blender/human_diag.py -- Logs/human_diag/after who=qa [nosheets]                    # each department
python Tools/Blender/human_diag_summary.py Logs/human_diag/before Logs/human_diag/after
```
