# Human quality (the character generator in Blender)

How the people of `Tools/Blender/human.py` and `humanlib` are measured, the numbers of the four production presets before
and after the cloth's and the hand's new weights, the defects still open, and what no number covers yet. The generator's contracts stand: the `Rig`, the bone names, the takes, the
part and slot names, the shape keys and `morph.PARAMS`, the sidecar, the texture formats, the FBX export.

Rules of this page: a number comes with its unit and the way it was measured; nothing is called fixed by looking at a
picture; what could not be measured is `UNKNOWN`, never a pass; there is no overall score.

## How it is measured

- **The stand**: `Tools/human_quality.sh` (the `stealth-humans` skill has the arguments) — the game's own FBX, each
  department's preset (shapes, height, outfit, its own `Build`), every frame of the ten takes (892), the diagnostic poses,
  the joints' sweeps by 5° (by 1° where a defect sets in) and the pairs of angles: 1 366–1 590 poses a person.
- **The measures** (`humanlib/measure.py`): areas in mm² of the rest shape and lengths of cuts in mm, each with the place,
  the faces, the depth and the weights there. Not counts of vertices: those change with the mesh's density.
- **The tests** (`human_diag_test.py`, 40 tests, 221 checks): every measure against a shape whose answer is known. A run
  starts with them and stops if one fails.
- **One defect** is one place (region, side, measure) of one mesh over all the poses; its value is the worst pose's.
- **Checks in every run**: the stand's skinning against Blender's own (within 0.01 mm); the weights of the files against
  the weight rules as they are now.

## What the earlier numbers got wrong

The stand this one replaces counted vertices over 31 poses and 50 take frames. Each fault below was reproduced: the old
code and the new on the same models, ten poses.

| Fault | What it did | Found on the presets |
| --- | --- | --- |
| The layer over a point was looked for within a set reach; nothing there read as "covered" | a false pass just where the layers part the most | synthetic planes at 61, 100 and 300 mm passed; on the people only 3 vertices (backend's waistband) |
| In or out was read off the nearest face's normal | wrong both ways at rims, on the doubled vest, under a collar | skin under the top, vertex cases wrong (bare called covered / covered called bare): backend 86 / 119 of 8 820, QA 108 / 272 of 9 530, sysadmin 331 / 230 of 1 030, designer 130 / 166 of 8 780 |
| QA's trousers were measured as the layer under the shirt; the shirt is tucked into them | "QA's waistband 191 → 251" was not a defect's number | 48 of 90 vertex cases wrong; the order of the layers is now measured at rest |
| Layers never compared at all | blind | sysadmin: the shirt under the vest 464 877 mm², the shirt in the trousers 124 776, the skin under the shirt 50 511; QA: the shirt in the trousers 69 023 |
| The takes key the rig's own scale: after the first played frame the preset stood at the base's height | stretch counted against the wrong rest | `Run_012`, stretched edges: QA 22 read as 31, designer 17 as 24, backend 38 as 37 |
| The weights' A/B (`reweight`) took the base's `Build` and left the forearm's bone out | a difference where the rules had not changed | vertices off by over 0.05: backend's hoodie 105, QA's shirt 134, sysadmin's shirt 437, designer's jumper 146; now 0 on every part |
| The ankle was the lowest point of the hem against the highest of the shoe | a gap on one side hidden by an overlap on the other | in a deep squat it read a growing overlap (165–195 mm); a bare quarter of a synthetic ankle passed |
| `score()` summed vertices, edges and millimetres; turned-over faces were not looked for | one number that could fall while a defect grew | removed; cloth turned inside out, up to 24 789 mm² in one place, had never been reported |

So the sums once given here for the last pass (skin out of the sleeves −11 % on the backend, the waistband 389 → 703, and
the rest) are **withdrawn**: neither the gains nor the losses they showed are known. The causes found by reading the code
and by the shoulder stand (below) do not rest on them.

The new stand had faults of its own, found by its tests and repeats and mended before these numbers: end caps inside a
garment counted as bare (now `unseen`, apart); a sole kept flat in the hip's sweep turned the ankle by 115° (poses of the
takes reach −26…74°); `ankle_open_area_mm2` read PASS with cells it could not tell.

## The baseline

`Logs/human_quality/baseline` (commit `a9cd00892`, the models of that commit, the weights as built into the files). A cell:
places with a defect · the worst one, mm² or mm. The threshold is 0 for each. 1 038 places in all, 873 of them hurt in the
game's own takes, not only in the diagnostic poses.

| Metric | backend | qa | sysadmin | designer |
| --- | --- | --- | --- | --- |
| `exposed_area_mm2` | 24 · 6 190 | 15 · 3 934 | 36 · 18 430 | 24 · 3 516 |
| `stretched_area_mm2` | 40 · 181 843 | 36 · 154 844 | 52 · 254 293 | 39 · 152 410 |
| `squeezed_area_mm2` | 44 · 11 145 | 37 · 11 756 | 50 · 19 970 | 37 · 23 695 |
| `collapsed_area_mm2` | 37 · 4 412 | 24 · 2 678 | 39 · 3 670 | 27 · 10 778 |
| `inverted_area_mm2` | 43 · 14 667 | 37 · 12 401 | 50 · 18 053 | 34 · 24 789 |
| `intersection_length_mm` | 19 · 810 | 17 · 759 | 48 · 1 267 | 22 · 680 |
| `self_intersection_length_mm` | 48 · 3 453 | 44 · 2 251 | 62 · 5 325 | 49 · 2 006 |
| `ankle_open_area_mm2` | UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN |
| `ankle_shoe_out_mm2` | 2 · 92 | 2 · 28 | UNKNOWN | UNKNOWN |

- **Repeatable**: the same models measured again (the key frames and every pose outside the takes, 50 081 rows)
  gave the same numbers to the last digit.
- **`exposed`** is nearly all `opening` (91 places of 99): along the garment's own edge, where it may only be sliding. What slide
  is allowed is a person's decision; until there is a tolerance the zero threshold stands.
- **Between builds**: five rebuilds, below; `compare` answers `UNKNOWN` without them.

## What was changed, and what it did

The weights of one mesh set are weighed anew without a rebuild (`reweight=base`), so each rule was measured alone on the same
geometry; the numbers of the rules are sums over the same 17–32 poses, before → after, backend / QA / sysadmin / designer. The rules are in
`humanlib/skinning.py` and `human.hand_weights`; each has its name in `HUMAN_WEIGHTS`.

| Rule | What it does | Gained | Cost |
| --- | --- | --- | --- |
| `legs` — trousers and belt by where they lie | a long pass across the groin and at the knee instead of the distance to the bones (the pelvis kept a third of the thighs' inner side down to the knee) | stretched −67 / −68 / −51 / −71 % | squeezed +149 / +45 / +145 / −31 %; the backend's and QA's trousers fold up more |
| the trousers' legs cut apart (geometry, `human.legs_apart`) | a 5 mm slit up to 0.80 m; the lowest face shared by both legs was at 0.55–0.71 m | severe stretch −24…−47 % | trousers through themselves over all poses up on three of four |
| `hem` — a top's hem by the trousers' rule | the layers at the waist go together | without it the designer's trousers show 51 718 → 398 275 mm² | the jumper's hem stretches about twice as much |
| `neck` — collar, band and hood by the neck skin's pass | skin and cloth round the neck move as one | bare over the collar −42 / −19 / −31 / −53 %, cuts −27 / −75 / −57 / −74 % | the neck's skin stretched +8…9 % |
| `tops` — a pass from the trunk to the arm twice as wide | the same few faces at the armpit no longer take it all | sleeves stretched −13 / −26 / −15 / −10 %, turned inside out −12 / −21 / −10 / −12 % | collapsed +98 % (QA), +52 % (designer) |
| `hand` — long passes over the knuckles and the thumb's root | a fist bends over centimetres, not millimetres | stretched −50 %, inside out −56 %, through itself −21 % on all four | the worst squeezed place up (backend 1 961 → 3 149 mm²) |
| the shirt's tail under the vest (`TUCKED_BAND`) | goes with the trousers a little higher: it came out through them at a bent hip | shirt over the trousers, worst 3 083 → 1 493 mm² | that hidden tail stretched +22 % |

Skin, hands and tops kept their geometry to the last digit; of the meshes only the trousers changed.

**The whole run** (every take frame, pose and sweep; places with a defect · the worst one, mm² or mm; baseline → now, 1077 places against 1 038):

| Metric | backend | qa | sysadmin | designer |
| --- | --- | --- | --- | --- |
| `exposed_area_mm2` | 24 · 6 190 → 20 · 8 565 | 15 · 3 934 → 15 · 1 624 | 36 · 18 430 → 36 · 19 148 | 24 · 3 516 → 25 · 3 576 |
| `stretched_area_mm2` | 40 · 181 843 → 42 · 79 600 | 36 · 154 844 → 42 · 54 912 | 52 · 254 293 → 53 · 88 169 | 39 · 152 410 → 42 · 62 250 |
| `squeezed_area_mm2` | 44 · 11 145 → 42 · 14 800 | 37 · 11 756 → 31 · 12 339 | 50 · 19 970 → 45 · 24 811 | 37 · 23 695 → 38 · 20 491 |
| `collapsed_area_mm2` | 37 · 4 412 → 40 · 5 722 | 24 · 2 678 → 25 · 5 205 | 39 · 3 670 → 43 · 5 257 | 27 · 10 778 → 36 · 4 223 |
| `inverted_area_mm2` | 43 · 14 667 → 44 · 13 262 | 37 · 12 401 → 37 · 10 721 | 50 · 18 053 → 49 · 20 015 | 34 · 24 789 → 40 · 19 670 |
| `intersection_length_mm` | 19 · 810 → 17 · 698 | 17 · 759 → 21 · 619 | 48 · 1 267 → 47 · 1 509 | 22 · 680 → 22 · 724 |
| `self_intersection_length_mm` | 48 · 3 453 → 53 · 1 150 | 44 · 2 251 → 49 · 732 | 62 · 5 325 → 63 · 1 661 | 49 · 2 006 → 56 · 941 |
| `ankle_open_area_mm2` | UNKNOWN | UNKNOWN | UNKNOWN | UNKNOWN |
| `ankle_shoe_out_mm2` | 2 · 92 → 2 · 92 | 2 · 28 → 2 · 28 | UNKNOWN | UNKNOWN |

What these two columns hide: a place is a region of a mesh, so spreading one tear over the thigh adds places while the tear shrinks. The
count is no measure of quality.

**Worse than the baseline**, over all the poses (sums, not the worst place):

- the designer's jumper: stretched +32 %, collapsed +100 %, inside out +14 % — the hem between the pelvis and the thighs (its worst place
  on the trunk 12 025 → 56 303 mm²);
- trousers squeezed: backend +216 %, sysadmin +143 %, QA +68 %; their folds at the knee collapse more;
- cuts between the trousers and the top at the waist: backend +247 %, designer +195 %, QA +142 %, sysadmin +59 % (a cut under the cloth is not seen by
  itself; `exposed` says whether something came out), and poking out that was not there: trousers through the top on the backend and the designer (worst 520 and
  5 440 mm²), the sysadmin's shirt through the trousers (worst 1 199 mm²);
- the trousers' waistband on the backend shows +11 %, its worst place 6 190 → 8 565 mm² (Climb_007);
- shoulders and armpits with the arms overhead: the worst stretch is up on all four (below).

### Noise between builds

Five builds of one source without the cache, each measured with the old rules and with the new (24 poses): the noise (2√2 standard
deviations) is 0 on nearly every part and at most 8 % of a sum, 11 % of a worst place (the waist layers, the collar, the designer's jumper). The spread that matters is the hung cloth's
age: a garment taken from the cache differs from one hung afresh by more than five fresh ones do from one another. So the change was asked on both:
it has the same direction on the fresh builds and on the shipped ones in 178 of 187 part-and-measure pairs; seven of the other nine are changes of under 5 % on the fresh builds,
one is the sysadmin's collapsed skin (−16 % fresh, +44 % shipped), one the designer's worst waistband (+16 % fresh, 0 shipped).

### Tried and turned down (measured, not shipped)

- The vest with the sleeves' wide pass: its sides went up with the collar bone, stretched +90 %, the shirt out of it +23 %.
- Half of the upper arm's bone on the vest: the shirt showed half as much, the vest stretched +189 %.
- The throat's pass shorter (1.445–1.505 m): the neck 7–8 % less bare on QA and the sysadmin and its skin 8 % less stretched, but the worst squeezed place
  up 15–28 % and the cloth round it stretched +3…10 %. Higher (1.47–1.60 m): the skin stretched +7…11 %. A trade, not a clear loss: 1.445–1.565 m lies between.
- More triangles kept at the knee: worse; kept at the elbow and the armpit: no gain (edges of 11–16 cm across the elbow remain).
- The shirt's tail bound higher still (0.98–1.06 m): nothing comes out, but it is stretched +63 % and turned inside out +92 %.

## Open P0 defects

As they are now. x left, y back, z up, at rest. An id brings its defect back: `Tools/human_quality.sh repro <run> <id>` writes `debug/<id>.blend` (the faces
selected, the weights as colours) and pictures (`Logs/` is not in git: on another machine run the stand first).

| Defect | backend / qa / sysadmin / designer | Worst: id | pose | centre at rest, mm | weights there | Worst in the takes |
| --- | --- | --- | --- | --- | --- | --- |
| Neck bare over the collar, mm² | 681 / 1 624 / 1 532 / 932 | `qa_neck_mid_exposed_AccentHead_01` | CrouchIdle_001 | (6, -26, 1533) | head 0.52, neck 0.35, chest 0.12 | 1 624, qa CrouchIdle_001 |
| Neck through the collar, mm of cut | — / 3 / 397 / — | `sysadmin_neck_mid_intersection_AccentHead_01` | Terminal_106 | (-7, -56, 1554) | head 1.00 | 397, sysadmin Terminal_106 |
| Waist layers parted, mm² | 8 565 / 281 / 2 338 / 3 576 | `backend_hips_R_exposed_Outfit-bottom_01` | Climb_007 | (-12, 113, 981) | hips 0.68, spine 0.17, thigh.R 0.10 | 8 565, backend Climb_007 |
| Trousers stretched at the crotch and thighs, mm² | 50 130 / 54 912 / 88 169 / 50 059 | `sysadmin_crotch_mid_stretched_Outfit-bottom_01` | sweep_hip_115 | (33, 9, 890) | hips 0.36, thigh.L 0.32, thigh.R 0.25 | 72 363, sysadmin Run_015 |
| Trousers turned inside out at the knee, mm² | 13 262 / 7 670 / 20 015 / 15 460 | `sysadmin_knee_R_inverted_Outfit-bottom_01` | deep_squat | (-93, 95, 521) | thigh.R 0.61, shin.R 0.39 | 18 871, sysadmin CrouchWalk_002 |
| Trousers through themselves at the crotch, mm | 734 / 544 / 1 631 / 646 | `sysadmin_thigh_mid_self_intersection_Outfit-bottom_01` | deep_squat | (-17, 55, 632) | thigh.L 0.49, thigh.R 0.36, shin.R 0.07 | 943, sysadmin CrouchWalk_013 |
| Fist: skin stretched, mm² | 1 431 / 1 165 / 1 430 / 1 228 | `backend_hand_L_stretched_AccentHead_01` | Climb_030 | (520, -54, 977) | thumb.1.L 0.37, hand.L 0.35, thumb.2.L 0.14 | 1 431, backend Climb_030 |
| Fist: skin turned inside out, mm² | 1 832 / 1 468 / 1 723 / 1 548 | `backend_hand_L_inverted_AccentHead_01` | hand_fist | (491, -30, 967) | hand.L 0.45, index.1.L 0.11, ring.1.L 0.10 | 647, sysadmin Climb_044 |
| Fist: fingers through each other, mm | 890 / 655 / 854 / 679 | `backend_fingers_L_self_intersection_AccentHead_01` | hand_fist | (543, -3, 918) | ring.3.L 0.11, thumb.2.L 0.10, little.3.L 0.09 | 686, backend Climb_019 |
| Shoulder and armpit stretched, mm² | 79 600 / 54 312 / 54 542 / 62 250 | `backend_armpit_L_stretched_BodyClothes-top_01` | arms_overhead | (169, 9, 1341) | upper_arm.L 0.30, chest 0.28, upper_arm_half.L 0.14 | 54 262, backend Climb_016 |
| Shoulder and armpit turned inside out, mm² | 10 548 / 10 721 / 10 590 / 10 044 | `qa_armpit_R_inverted_BodyClothes-top_01` | arm_0_elbow_0 | (-193, -2, 1292) | upper_arm.R 0.35, chest 0.27, upper_arm_half.R 0.15 | 10 044, designer Down_001 |
| Top through itself at the shoulder, mm | 1 078 / 641 / 1 661 / 941 | `sysadmin_upper_arm_L_self_intersection_Outfit-top_01` | hand_behind_head | (210, -42, 1291) | upper_arm.L 0.70, chest 0.10, forearm_twist.1.L 0.08 | 828, backend Climb_027 |
| Sleeve turned inside out at the elbow, mm² | 5 292 / 5 421 / 7 508 / 5 090 | `sysadmin_forearm_L_inverted_Outfit-top_01` | hand_behind_head | (339, -35, 1216) | forearm_twist.1.L 0.52, upper_arm.L 0.47, forearm_twist.2.L 0.01 | 6 400, sysadmin Climb_003 |
| Forearm through the sleeve, mm of cut | 698 / 619 / 1 210 / 652 | `sysadmin_hand_R_intersection_AccentHead_01` | sweep_elbow_140 | (-472, -30, 1034) | forearm_twist.2.R 0.20, thumb.1.R 0.20, hand.R 0.19 | 1 168, sysadmin Run_010 |
| Trunk squeezed in a bow, mm² | 3 778 / 2 161 / 19 970 / 6 168 | `sysadmin_waist_L_squeezed_Outfit-top_01` | crunch | (38, -164, 1148) | spine 0.38, hips 0.33, chest 0.29 | 6 168, designer Run_015 |
| Shoe bare under the hem, mm² | 2 502 / 726 / 2 516 / 2 395 | `sysadmin_ankle_L_exposed_Outfit-feet_01` | Run_022 | (105, 76, 100) | shin.L 0.70, foot.L 0.30 | 2 516, sysadmin Run_022 |
| Shoe through the hem, mm of cut | 379 / 132 / 358 / 434 | `designer_foot_L_intersection_Outfit-feet_01` | Run_022 | (75, -163, 25) | foot.L 0.50, toe.L 0.48, shin.L 0.01 | 434, designer Run_022 |
| Shirt out of the vest, mm² | — / — / 19 148 / — | `sysadmin_shoulder_L_exposed_Outfit-top_01` | sweep_shoulder_fwd_113 | (206, 55, 1376) | upper_arm_half.L 0.32, upper_arm.L 0.30, chest 0.18 | 16 443, sysadmin Climb_008 |

None of the P0 families is closed: every threshold is 0 and every family still has places over it. What is left, the largest first:

- **Trousers**: the stretch at the crotch is a third of what it was and still the largest area; what is left is the hip bent past 100°.
- **Shoulders with the arms overhead**: no weights tried lowered the worst place; keeping more triangles there did not either. The cause
  is not proven; a corrective shape has not been tried.
- **The designer's hem**: the jumper hangs over the trousers to 0.90 m and has to follow both the pelvis and the thighs.
- **The shirt out of the vest at the armhole**: no rule tried moved it without tearing the vest.
- **The neck** is still bare over the collar in the crouch takes (681–1 624 mm²); through it, it comes only on the sysadmin, in the terminal take.

### The extreme sliders

25 worst combinations in nine poses, the mean over them of the worst pose, baseline → now:

| What | backend | qa | sysadmin | designer |
| --- | --- | --- | --- | --- |
| trousers stretched, mm² | 269 990 → 67 073 | 224 846 → 56 385 | 384 454 → 120 247 | 293 580 → 64 235 |
| skin out of the top, mm² | 3 261 → 2 461 | 5 334 → 4 457 | 5 503 → 4 114 | 4 564 → 2 464 |
| fist: skin stretched, mm² | 7 038 → 3 133 | 5 515 → 2 290 | 6 608 → 2 795 | 5 830 → 2 412 |
| **top stretched, mm²** | 117 162 → 153 291 | 100 942 → 117 501 | no change (vest) | 85 653 → 127 207 |
| trousers collapsed, mm² | 4 998 → 11 912 | 3 830 → 8 845 | 3 908 → 15 839 | 2 252 → 9 063 |

So the shoulders at the extreme sliders are **not fixed**: with the arms overhead the top's stretch grew by 16–49 %. The case of `shoulders+limbs+`:
backend 133 666 → 155 915, QA 107 373 → 129 400, designer 105 939 → 133 100 mm². What turns inside out there fell on the backend and QA (−44, −37 %).

In the baseline (`baseline_shapes`) the shape alone stretches an edge of the vest
4.25 × at `shoulders-limbs-` and 5.63 × at `sex_full` (sysadmin, at rest). Against the preset itself, its worst pose to
the case's worst, whole mesh:

| Case | Preset | What | Own → at the extreme | Pose |
| --- | --- | --- | --- | --- |
| `shoulders+limbs+` | designer | jumper stretched, mm² | 83 560 → 105 939 | arms_overhead |
| `shoulders+limbs+` | backend | hoodie stretched, mm² | 116 018 → 133 666 | arms_overhead |
| `shoulders+limbs+` | backend | trousers stretched, mm² | 267 245 → 315 540 | deep_squat |
| `shoulders-limbs-` | sysadmin | skin out of vest and shirt, mm² | 5 003 → 7 740 | Climb_025 |
| `sex_full` | sysadmin | vest squeezed, mm² | 30 813 → 58 156 | rest |
| `waist+belly+` | QA | shirt through the trousers, mm of cut | 0 → 770 | deep_squat |

One slider at a time, at rest (`baseline_single`, 185 cases a person), the worst is the sysadmin's waist at its least
(33 214 mm² of the vest squeezed) and the belly at its most (QA's shirt stretched over 20 468 mm²). A hundred random mixtures
(`baseline_random`, seed 1, nine poses) went past the worst combinations in two places: the forearm through the hoodie's
sleeve 442 → 1 114 mm (backend, `random_1_077`, elbow_130) and skin out of the vest and shirt 5 003 → 8 110 mm² (sysadmin,
`random_1_010`, Climb_025).

## No reliable measure yet

None of these may be called good, or fixed, by the stand:

| What | Why |
| --- | --- |
| Eyes: the lids against the ball, the share covered, holes round the slit | no measure written |
| Mouth: the lips against the face, open rims, the beard in the lips | no measure written |
| Hair and beards: the scalp covered, cards through hats, glasses, headphones, the collar | cards are open sheets: neither "inside" nor "covered" means anything for them |
| Whether an accessory sits right | no measure written |
| What a slider does (its direction, its evenness, what else it moves) | no anatomical landmarks on the mesh |
| An opening at a garment's own edge | measured, but the allowed slide has to be set by a person |
| The ankle between hem and shoe | some of the cells round the shin cannot be told (up to 81); there is no skin of the leg to see bare |
| Cuts of meshes that are joined or already cut at rest | left out near the joint at rest |
| Parts of a layer out of its cover at rest (up to 1 276 mm², the shirt in the vest) | out of the domain, only listed |
| The game's own corrections (the crouch's fit, the arms' IK, the feet on the floor) | the stand poses the takes as they are in the file |

Measured by the same means: the trench, the parka and the tracksuit on the backend only, the weights alone (trousers through them
−53 / −64 / −53 %; the trench coat itself stretched +12 %, through itself +25 %). **Not run yet**: joggers, flares, the other people and every mix, the sliders two by two, the sliders in every frame of the takes.

## Decisions

1. **The shoulder joint is the skeleton's for every build.** The body's geometry put the joint at
   `J["shoulder"].x × Build.shoulders` while the bone stayed at `J["shoulder"]`: 6.6 cm off at 0.6 and 1.4 (measured by
   `human_shoulder.py`, the `SHOULDER` lines). `body.shoulder_at` gives the bone's joint to the trunk, the sleeve, the
   cloth's pattern and the weights; a broad build widens the girdle's flesh round it (`trunk.GIRDLE_BREADTH`, the
   deltoid cap's reach in `arm.sleeve`). Joints stay fixed, so the takes stay shared and the bind pose one.
2. **`eye_size` is the slit's size, not the eyeball's.** Adult eyeballs differ by a millimetre or two; what reads
   as big or small eyes is the opening. The ball stays `face.EYE_R`, the slider widens and opens the slit round it.
3. **The production builds live in one place**, `body.BUILDS`, for the presets as they are sculpted; the stand takes a
   preset's `Build` from the sliders the game applies (the designer's bust is 0.008 by them, 0.006 in `BUILDS`).

## Causes found

| Defect | Cause | Where |
| --- | --- | --- |
| A broad build's deltoid hung as a separate ball, a narrow one's arm turned inside its own flesh | the geometry's shoulder scaled with `Build.shoulders`, the bone did not | `body.py`, `trunk.py`, `arm.py`, `cloth.py`; joint off 0.0 cm now |
| The vest's shell had faces facing in | `orient_like` turned each face like the nearest sculpt face; on a 5 mm doubled shell that is the other layer's | `humanlib/build.py` (`orient`); the audit's `winding` is 0 on every part |
| Sleeves weighted off the body | weights read 2–4 cm off the arm kept the upper arm's say below the elbow | `human.py` (`onto_body`, `part_weights`, `cuff_weights`); how much it gained is to be measured anew |

The shoe's shaft following the shin was turned down by the withdrawn counts; its harm and its use are not known, and trying it again
takes an A/B on this stand.

## Reproduce

```bash
cp Assets/_Game/Art/Models/Humans/*.fbx Assets/_Game/Art/Models/Humans/*.json Logs/human_quality/<before>_models/   # before a change
Tools/human_quality.sh before models=Logs/human_quality/<before>_models                  # the baseline
FROM=tailor Tools/human_rebuild.sh base shirt vest jumper parka tracksuit trench headphones          # the change
Tools/human_quality.sh after                                                             # the models as they are
python Tools/Blender/human_diag_summary.py compare before=Logs/human_quality/before after=Logs/human_quality/after repeats=<run>,<run>,<run>,<run>,<run>
```
