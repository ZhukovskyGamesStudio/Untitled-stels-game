---
name: human-body
description: The body and face of the USG people — the sculpted figure and its skeleton, the mannequin that skin and cloth take their weights from, skin and eyes painted texel by texel with the Stealth/Skin shader, the character creator's sliders (humanlib/shape.py), the ready men's and women's faces (HumanFaces.cs), hands, shoulders and how joints bend. Use whenever a person's face, skin, eyes, build, body shape, hands or joints are added, changed or look wrong — a new ready face or preset, a new slider, "make them look like a woman / older / tired", plastic or grey skin, staring eyes, a pinched armpit, a candy-wrapped forearm — and before touching skin.py, shape.py, trunk.py or arm.py. Read human-models first for the order of work and the build.
---

# Body and face

There is **one body for everybody**: a sculpted, retopologised man with his own skeleton. A woman, a stout man, an old face are the same mesh under
the character creator's sliders. So a new *person* is numbers; a new *body* is a remake of every garment, take and slider, and nobody has asked for one.

**The user's verdict**: "Face: well enough, but there is room for improvement — skin tones, subsurface scattering (maybe?)". The skin has no light
through it yet, and its tone is not a player's choice: it goes by the slot. That is the open direction; start from section 4.

## 1. Which kind of work is it

| Asked for | Do | Cost |
| --- | --- | --- |
| a character ("a tired man of fifty") | a ready face: one line of text (section 2) | no build in Blender |
| something no slider reaches | a new slider or another reach of one (section 3) | the head, then every item packed again |
| skin, freckles, eyes, dirt | the maps or the shader (section 4) | the head made again, no garment touched |
| a joint that bends badly | the rules of the weights (section 6) | every garment tailored and packed again |
| another preset of a department | men's faces `face.PEOPLE`, women's `shape.FACES`, builds `body.BUILDS`, heights `human.HEIGHTS`; then `python Tools/Blender/human_presets.py`, `Tools/dev.sh humans` | no build in Blender |

## 2. A person out of sliders

A ready face is a line in `Scripts/Core/Player/HumanFaces.cs`, in the men's or the women's list: name, brows, hairstyle, slider values from −1 to 1 (0 is
the sculpted man; paint from 0 to 1).

```csharp
new("old", "sysadmin", "buzz", "lip_colour 0.3, folds 1, lid 1, nose_len 0.8, nose_out 0.4, ear 0.9, cheek -0.7, face_len 0.3, eye_shadow 0.7, mouth_w 0.4, lips -0.8, smile -0.4, brow 0.4"),
```

- **What makes a man's or a woman's face is three things together**: the shape `sex_face`, the skin that goes with it (`soft_base`, laid over by the same number:
  little of the sculpt's bags, creases and dirt), and the brows (`backend`, `sysadmin` men's; `qa`, `designer` women's, with longer lashes). One alone does not
  do it: with the man's skin the best shape still frowned out of hollow eyes.
- **Four to six strong moves (0.6–1), a few small ones to go with them, the rest at 0.** Every slider at 0.2 is the average face again. What one remembers of a
  face: its length and width, the jaw, the nose from the side, how deep the eyes lie, the brows, the hair.
- The body's form (`sex`) and the face's are two numbers; the build (`shoulders`, `waist`, `belly`, `hips`, `limbs`, `soft`) is not in a ready face.
- **Age** is what "old" above does: folds, heavy lids, a longer nose and ear, thin lips and cheeks. On a woman `sex_face 1` smooths away more of the crease than `folds 1` gives
  back: lower it to 0.55–0.65 (under 0.5 the game takes the face for a man's) and hold the form with a smaller brow, jaw and chin. There is no wrinkle map per person, so faces
  read as 45–50 at most: say so when an older one is asked for. **Tired** is `eye_shadow`, `lid` and the mouth's corners down (`smile` below 0).
- **Only these go into a face line**: `skull_w` … `ear`, `lip_colour`, `eye_shadow`, `sex_face` (`HumanFaces.FaceParams`); any other name breaks the class at its first use. Stubble
  is an item of the beard's slot, the hair's colour is the look's: a face line cannot bring grey hair, so judge its age with dark hair too. Its hairstyle is put on only when the
  "Man" or "Woman" button makes the person over; the arrows leave the hair as it is.
- Names and order: `HumanLookRules.Params`. Those a player sees are `EditorSliders`.
- A list's length decides what the dice roll: a new face changes random people. Tests: `HumanLookTests`.

**Look** without Unity, the new faces after the old ones: `<new.txt>` holds lines written as in `HumanFaces.cs` (a full path; for men `men+<new.txt>`):

```bash
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/faces.py -- <out.png> women+<new.txt> cols=4 turns=0,35
```

Is each new one somebody else at once? `clay` shows whether that is form or only hair. Then in the game: `Tools/human_look.sh faces`.

## 3. Sliders

`humanlib/shape.py`: a slider's end is a **smooth warp of the space the figure stands in**, one function a slider, giving how far each point goes. It is read at
the vertices of the skin, the clothes, the hair and the hats alike, so no layer comes through another, whatever is added up. Joints stay where they
are, so every take plays on every build; height is the model's scale.

A new slider or another reach:
1. The function (`Where` gives a point's share of head, trunk, arm, leg and the way out of a limb) and its line in `PARAMS` with the size of both ends (a share, or metres: its neighbours show which).
   **A new slider goes after `sex_face`, the very end of everything**: saves count on the order, and the base's description is `morph.PARAMS` + `morph.PAINTS` + `sex_face`
   (`human.py`, `human_presets.py`: put it after that in both, and its value in `morph.presets`), as is `HumanLookRules.Params`. From `stubble` on `HumanLookRules.Range` gives 0…1: a slider with two
   ends needs an exception there and in `HumanLookRules.Random` (its roll for these leans to the lower end, here −1); a slider of the face also goes into `HumanFaces.FaceParams`, or the ready faces
   and their arrows leave it as it was. One more slider is one more roll of the dice: random people change. The look travels as a string of 128 bytes with room for a few more.
2. `folding(points, weights)` says how near a mix comes to turning space inside out: check the ends and the worst sums; well over 0. For the eyes, the lids
   against the ball.
3. `Tools/human_rebuild.sh head`, which stops at its check where the old items no longer go with the skin; then `FROM=pack Tools/human_rebuild.sh`; after a change of the trunk also the
   shirt `FROM=tailor` (its card has moves of its own); `Tools/dev.sh humans`.
4. Look: `human_shapes.py` (every end, `face` for the head), `human_layers.py` with `looks=`, and the sums a player will find: belly + narrow shoulders, everything at 1.
5. For the player: `EditorSliders`, `EditorKeys`, the texts in ru and en, and the menu's prefab built again (`REBUILD_UI=1 Tools/dev.sh assets`).

- An eyeball moves whole with its centre; the lids slide over it. `eye_size` is the size of the slit: real eyeballs hardly differ.
- Cloth hangs from a belly instead of following it in underneath (`morphs.hung`). Shoes keep their last. A shape that moves a piece less than 0.3 mm is not written on it.
- Normals of the shapes are not imported: Unity's own drew dark spots at the nose and the mouth.
- No shapes in the takes: Blender writes a value of each into every animation, and the look would be overwritten (`HumanTakesPostprocessor` takes them out).

## 4. Skin and eyes

`human_pilot/skin.py` paints what lies between a clean sculpt and a person, over the figure's own maps: 2048², one for everybody.

- **Colour**: light skin is about sRGB (196, 148, 124), and that is the map times the person's tone: not a white map with a tone over it.
- **The tone** is the look's parameter `skin` (`HumanLookRules.SkinTone`: five stops from pale to deep, mixed between), a slider of the creator, saved and sent with the look; each
  department's own — `PlayerLooks.DepartmentSkin`. `HumanRig.ApplyLook` lays it on every `AccentHead…` piece: a person without that call is chalk white. Random people take it from a
  roll they made before, so the camp's people keep their faces; on deep skin they get dark hair and eyes (`DeepSkin`).
  Red where blood is near (cheeks, nose, ears, knuckles, finger tips), yellower on the forehead, darker lids.
- **Relief**: pores of 0.2–0.4 mm, a millimetre apart, largest on the nose and beside it.
- **Shine by place**: 0.5 down the middle of the face, 0.38 on the cheeks. One value all over is plastic.
- **No hair on the skin** (the user's rule): brows, lashes and stubble are cards (`human-hair`).
- **What makes a person is masks**, laid by `Art/Shaders/Skin.shader` and `SkinInput.hlsl`: freckles, lips, the shadow round the eyes, the iris' colour (`_SkinAmounts`, `_IrisColor`,
  set by `HumanRig.ApplyLook`): paint1 green freckles, blue lips; paint2 red the eyes' shadow; paint3 blue the iris. The other channels are black: a new kind of paint takes one of
  them, a slider, and **a second vector of amounts**: all four numbers of `_SkinAmounts` are taken. They live in a property block outside the material's buffer, so the SRP batcher is
  off for skin.
- **Eyes**: the white is warm, greys to its edge and has a few veins; the iris a neutral grey the game tints, a dark rim, the pupil 39 % of it; the upper lid's shade is painted on
  the ball (its own shading cannot know the lid); the cornea a small bulge, or there is no glint. At rest the upper lid covers a millimetre of the iris: a whole ring of white stares.

After a change of `skin.py`: `Tools/human_rebuild.sh head` (into a `TRIAL` folder first), look with `human_beside.py who=base shots=head,face,profile,hand`, then beside a guard, then
`Tools/human_look.sh close` for the game's light. Judge skin in the game's light: the shader is not in Blender's pictures.

**How light falls on it** (`SurfaceLighting.hlsl`, the blocks of `STEALTH_SKIN`; worked out per pixel, no blur of the screen: that costs the same however small a face is):
- each colour runs past the edge of the light by its own reach (`STEALTH_SKIN_REACH`: red far, green less, blue least) and sees a smoother face than the one below it: a soft reddish
  edge in place of a grey line;
- a lamp's shadow is asked for a little nearer the lamp where the skin turns away (`StealthSkinDeep`), or the head's own shadow cuts that edge off;
- two shines, a broad one and a thin oily one over it.
Change a number by `close`, before and after, with the cost it prints. **Missing**: a fine pore pattern that repeats, for close by.

## 5. The figure and the mannequin

- **The figure** (`Tools/Blender/human_body/figure.blend`, its maps beside it) is what one sees: skin, eyes, skeleton. `human_skin.py` cuts the head with the neck and the forearms with the
  hands out of it into `skin.npz`; the rest is under clothes and is not made. The neck runs inwards as a funnel under `NECKLINE`: a top with a lower neckline moves that line.
- **The mannequin** (the parametric body: `humanlib/body.py`, `trunk.py`, `arm.py`) is what the **rules of the weights** are written on. A point is taken to it and the rule read there. Change
  it for the bending's sake, never for the look: nobody sees it.
- `human_fit.py` maps the one onto the other (`fit.npz`): run it again if either changes. `humanlib/figure.py` `carry` goes to the figure, `uncarry` back, exactly: skin must
  read its weights where the cloth over it reads its own.
- **The throat is the exception**: the figure's head joint is 4 cm over the mannequin's, so the skull begins by his own (`human.head_weights(own=)`), or the throat swings 16 mm through every collar in a crouch.
- **Fingers**: the joints lie in the middle of the figure's own fingers; 4 mm off, and the palm goes into every bar held. A finger's first bone takes only the finger's skin (`humanlib/skin.py KNUCKLE`, `ROUND`).
- The game is told how thick palm and fingers are and lives with arms 4 cm shorter than the mannequin's: what to measure after changing them is in `stealth-humans`, "How the people are made".
- **Faces are wound outwards.** Blender draws both sides, the game the front one: eyeballs wound inwards looked right in Blender and blind in the game.

## 6. How it bends

Weights are read from **shapes**, not from the distance to bones; the rules are alike for skin and cloth, so layers bend together.

- **Shoulder** (`trunk.weights`): arm or trunk by whose surface is nearer. By the bones' distance the side beside a hanging arm was lifted like a curtain. The top of the shoulder goes with the clavicle.
- **`upper_arm_half.L/R`**: turns by half the arm's turn and carries the skin between. Without it an arm over the head twists to a neck at its root.
- **`forearm_twist.1…3.L/R`**: the forearm turns by thirds from the wrist to the elbow; without them it is a sweet wrapper. `arm.twist_split` shares the weights.
- **The joint stays the skeleton's for every build** (`body.shoulder_at`): `shoulders` widens the flesh round it. Scaled with the build, a broad man's deltoid hung as a ball round a joint 6 cm inside.
- Who sets these helper bones, how the takes move the clavicle, curl a loose hand and grip: `stealth-humans`, "Hands and shoulders in the takes".
- **Four bones a vertex** is all the game takes: `check.py` holds it.

Stands (Blender only): `Tools/human_arm.sh <out> [hand|draft|skin]` (the hand in six poses, the arm in eight), `Tools/human_trunk.sh <out> <who> [draft] [poses=01,04]` (eleven poses, five sides),
`human_shoulder.py -- <out> <shoulders> new` (weights in colours, the joint as dots). They draw the mannequin: they judge bending, not looks. `Tools/human_quality.sh` measures what comes out of what in mm².

After a changed rule: `FROM=tailor Tools/human_rebuild.sh`, `Tools/dev.sh humans`, `Tools/human_audit.sh` (what the game plays against the takes).

**Not closed**: a bump behind the shoulder with the arms over the head; a shelf across the belly bent by 60°; no folds in the armpit.

**Building shapes from fields** (the mannequin, or any new organic thing by this way) — what was paid for:
- A limb's thickness as a broken line leaves a ring at every kink: only smoothed curves (`arm._curve`). A trunk is one volume by cross-sections, not a sum of balls.
- Relief is the surface pushed out by a window with slopes of centimetres. Masses melted together give a breast on a man's chest, domes for shoulder blades, sausages for fingers.
- Fingers that touch melt together and pull webs: 2 mm between them. A crease as deep at its ends as in its middle is a scratch.
- The trapezius belongs to the trunk, not to the neck: as neck, its skin stood out over every collar.
- The hand is 10.5 % of the height and the head 7.2 to the height: do not shrink the first or enlarge the second when a figure "looks off"; look at the shoulders and the clothes.

## 7. Faults met

| Sign | Cause | Way out |
| --- | --- | --- |
| a woman looks like a man in make-up | shape without the soft skin or without her brows | the three together (section 2) |
| she frowns | the brow dips towards the nose | it begins hardly lower than its middle (`hair.BROWS`) |
| faces look alike | many sliders, each a little | three or four strong ones, other hair |
| a long pointed chin with a dark shadow under it | chin forward and lower face narrowed, judged on a stand | judge it as the game dresses it |
| eyes stare | the whole iris is seen; white as paper | the lid over a millimetre of it; the white greyed to its edge |
| eyes dead | no cornea, no lid's shade | section 4 |
| grey or chalky skin | a white map with a tone over it | the skin's colour is in the map |
| plastic skin | one shine all over, no pores | by place (section 4) |
| dark spots at nose and mouth in the game | shapes' normals imported | they stay off |
| skin through the collar in a crouch | the throat read by the mannequin's joint | `own=` |
| the look is lost when a take plays | shapes in the take | `HumanTakesPostprocessor` |
| the check stops after `head` | the items have the old sliders | that is expected: `FROM=pack` next |

## 8. Checklist

- [ ] The kind of work named (section 1), the cheapest chosen.
- [ ] A new face stands among the old ones and is somebody else, in clay too; both forms, four skin tones, seven hair colours do not break it.
- [ ] Sliders: ends and sums looked at on the body **and** dressed; `folding` over 0; order kept; texts in ru and en.
- [ ] Skin judged in the game's light, beside a guard, near and at 4 m.
- [ ] Changed bending seen in all takes, from behind too; `human_quality` no worse than before.
- [ ] `check.py` without `FAULT`; `Tools/dev.sh humans`; `HumanLookTests`, `HumanRigTests`.
- [ ] A critic, then the user. New trap → section 7.
