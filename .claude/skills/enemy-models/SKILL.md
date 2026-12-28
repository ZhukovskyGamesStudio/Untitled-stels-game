---
name: enemy-models
description: How to make or remake a USG enemy (gunner, maniac, warden, any humanoid or wheeled robot) at the quality of the guards and the nurse, from the idea to the tested prefab — study and concept, the user's approvals, a body built from Python with dense shapes baked onto a game mesh, skeleton and animation takes, the Unity builder, attacks in time with their windup, several looks of one kind, pictures, critics, tests, and the traps already paid for. Use whenever an enemy or robot needs a new model, a new look, a skeleton, animations or attack takes. With blender-modeling (form rules, review.py, the critic's brief) and stealth-robots (behaviour, telegraph, robots made of parts).
---

# Enemy models

The guards (`Tools/Blender/guards`, `GuardBuilder`) and the nurse (`Tools/Blender/nurses`, `NurseBuilder`) are the measure. The guard is the
pattern for a body on legs with a kit per look, the nurse for a machine in different dresses, on a wheel, with two weapons.

| Read | For | Not used here |
| --- | --- | --- |
| `blender-modeling` | form rules, `review.py`, the critic's brief, FBX pitfalls | `shapes.py`, `meshfix.py`, its triangle budgets, the bestiary |
| `designed-model` | studying the real thing, construction before surface | `shapebake.py`, the look-dev stand, `PartSurfaces` |
| `stealth-robots` | "Robots made of parts", "Several looks of a kind", "The arm that drags a body", "Ready — act", "Switched-off poses", the guards, the nurse, "The gunner's rotary gun" (the user's decisions: do not redesign it) | |
| `stealth-code`, `stealth-verify` | C# rules, builds, tests, who may run Unity | |

## 1. What guard quality is

**Liked by the user:** realistic, post-apocalyptic, worn; a machine somebody made and somebody else repaired with found things; an
original design. **Rejected:** simple, smooth, cartoonish; a figure that lost its character in the remake. Before a remake, ask what of
the old design must survive (figure, attitude, number of looks): the first new nurse kept the style and lost these, and was redone.

What makes it read as real, in order of effect:
- **Construction.** Plates with visible thickness over a frame, gaps with mechanics behind them, motors at the joints, pistons that reach
  from part to part, cables that begin and end somewhere, straps and clamps that hold what they seem to hold. Real hands with fingers.
- **A material for each part**: painted steel, bare steel, rubber, cloth, leather, glass, each with its own gloss. Few colours, one accent.
- **Wear with a reason**: paint gone in clusters at edges and round screws, grime from the floor up, rust under breaks, repairs. An even
  line of wear on every edge reads as computer-made.
- **Asymmetry**: a missing plate, a bandaged joint, a tilted pelvis or head. Nothing perfectly level or mirrored.
- **A silhouette of its own** at 5 m, and one lens that is clearly where it looks from.

Numbers (what is in the game now):

| | Guard | Nurse |
| --- | --- | --- |
| Triangles shown | 18–22 k (body 13.4 k, a kit 4.5–8.9 k) | 28–30 k |
| Maps | 2048², base + normal + mask for the body and for each kit | the same for the machine and for each dress |
| Texture density | — | 0.8 px/mm machine, 1.0 dress |
| Bones, at most 4 a vertex | 23 | 43 (cloth chains, two weapons) |
| Takes at 30 frames a second | 9 | 19 |
| Files | one FBX, 3.9 MB, all looks | an FBX a look, 10.8 MB each |

Aim at 20–30 k triangles; tell the user before going over. A map is 4–7 MB as PNG: share one body atlas between the looks.

## 2. The order of work

Do not begin a step before the one above has shown what it must.

| Step | Shows, before the next begins |
| --- | --- |
| 1. Study: real machines and people of that trade, what the enemy does, its config, its present model beside a guard (section 5, Styles, says which file the game shows) | what reads as cheap now, what must survive, which arms, weapons and moves the game needs |
| 2. Concept: 2–4 directions as sketches or rough renders | **the user's choice**. No downloads and no paid generation without their yes |
| 3. Body as dense shapes, no baking, one look as the pilot | stands beside a guard in the same light: figure and silhouette right before any small detail |
| 4. Game mesh and bake | the checks of section 7 clean; critic rounds until the critic accepts it beside the guard (2–3) |
| 5. Other looks on the same body; code review of the scripts | each differs in silhouette, not only in colour |
| 6. Pictures old / new / guard | **the user's approval of the look**. Nothing goes into the game before it |
| 7. Skeleton, base takes, then blows | sheets of every take from two sides, short clips; a critic on pictures; then the user |
| 8. The game: builder, rules, tests, docs | review first, fixes, then the Unity run (ask for the slot when sessions share it) |
| 9. `AttackShots` pictures, the whole test set | look at every picture yourself; send the best to the user |
| 10. Hand-over: the robot's section in `stealth-robots`, a note with what is not done | a fresh reader can rebuild the model from the commands in it |

**The critic** is a subagent with pictures only (brief — `blender-modeling`): new, old and a guard under one light, full figure at 5 m, then
head, chest, hands, legs, back close up, and a dim-lamp frame. Ask: *would you accept it beside the guard; what gives it away; the
six changes with the most effect*. It looks for flat clean areas, even wear, plates without thickness, parts that end in the air, polygonal
outlines, clean parts next to the floor, noise where the eye wants rest. For takes: weight, wind-up, whether the blow reaches, feet that
slide, arms that give up, how poses differ in silhouette. Fix the first two to four points, look again; stop when it only finds small things.

## 3. The Blender tools

Blender in `B` (the path is in `blender-modeling`). The output root is the first argument: always the scratchpad. When the model is accepted copy
`Models` and `Textures` from there into `Assets/_Game/Art`: the nurse's build also leaves `.blend` files in its root, which Unity would import.

```bash
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/guards/build.py -- <root> [only=Body,KitC] [nobake]
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurses/build.py -- <root> machine [--quick] [--size 2048] [--nobake]
"$B" -b --factory-startup --python-exit-code 1 --python Tools/Blender/nurses/build.py -- <root> uniform [--draft] [--quick] [--nobake] [--still]
```

- Guard: about a minute a mesh; `nobake` when only takes changed. Nurse: `machine` first, then the looks; all four about 15 minutes with
  baking (RTX 3070), under 5 without. `--draft`: the dense shapes as they are into `<look>.blend`, for the first looks. `--quick`: fewer
  samples. `--still`: no takes.
- Leaves `Models/Robots/…fbx`, `Textures/<Name>/<name>_<mesh>_{base,normal,mask}.png`, and for the nurse `machine.blend`, `<look>_rig.blend`.
- Run bakes in the background, no more than two renders at a time: seven at once crashed the graphics driver.

| File | A new enemy |
| --- | --- |
| `guards/kit.py`, `guards/bake.py` | **share, do not edit**: a change there means baking the guards and the nurse again |
| `nurses/stuff.py` | **import, do not edit** (the nurse's `made_by` counts it too): corrections and finer tools on top of the kit (`outward`, `clearance`, `plate`, `prof`, `sides`, `bar`, `cut`, `to`, `between`, `by_height`). Not `stuff.materials`: it puts the nurse's wheel mud (`floor_dirt`) on everything; start from `kit.materials()` and add yours with `mat` / `enamel` |
| `guards/rig.py` (`about`, `turn`, `frame`, `bend`, `ease`, `keys`, `wave`) | import the helpers; for a body on legs copy its `BONES`, `skeleton`, `Pose`, `walk`, `run`, `TAKES`, `animate` as the start (they read their own module's `BONES`) |
| `nurses/rig.py` (`Pose`, `Take`, `hang`, `animate`) | copy for wheels, held weapons, hanging cloth |
| `guards/blows.py`, `nurses/blows.py` | copy the shape (`key`, `strike`), write your own key poses and base stance |
| `guards/build.py` | copy for one file with kits: the simpler start. **First rename `Textures/Guard`, `guard_` and `Models/Robots/Guard/guard.fbx` in it**, or copying into `Art` overwrites the guard. Add `outward` and `clearance` (section 8), which it does not call |
| `nurses/build.py` | copy for a shared body in different dresses. Yours to replace: `LOOKS`, `TAKES`, `RIGID`, `mover`, `shapes`, `solids`, `rigged`, what `made_by` hashes, the `Nurse` folders and `nurse_` names |
| `workers/build.py`, `workers/truck.py` | copy for a machine without a skeleton: rigid pieces, an atlas each for what is looked at and for the works (baked side by side), `check` — every motion of the game tried on the game mesh. Its Unity side is `WorkerBuilder` |
| `rigid_draft.py`, `rigid_build.py`, `rigid_shots.py` | **the shorter way for a machine without a skeleton**: write only a module with `NAME`, `build()`, `baked_with(p)`, `check(c)` (pattern — `exterminators/stove.py`); draft, bake, check and pictures are done by these. Unity side — `RigidRobot`, `MachineBody` (`stealth-robots`, "Robots in rigid pieces"). Several can be made side by side, two Blenders at a time |
| `drones/build.py`, `drones/drone.py`, `rigid.py` | the same for a flyer with one atlas; `rigid.py` is what both share (bake, export, the check of what cuts into what). Its Unity side is `DroneBuilder` |
| `polluters/build.py`, `polluters/washer.py` | the same with bare sheets (`carrier`) for a liquid the game's shader draws. Its Unity side is `PolluterBuilder` |
| the body, the kits, the materials' colours | write anew in `Tools/Blender/<enemy>/` |

**How the kit works.** Each call (`surf`, `limb`, `lathe`, `box`, `wire`, `pipe`, `motor`, `piston`, `hose`, `strap`, `wrap`, `hand`…) makes a dense shape
with a procedural worn material and beside it its game mesh with fewer sides; the dense one is baked onto the game one. Before the shapes say
which atlas (`group`) and which bone. **How a bone is given depends on the build you copied**: with the guards' it is `bind("hips")`, `bind_between` for a
cable or a ram, `bind_by` for weights of your own; with the nurse's always `bind(to("Accent", "pelvis"))`, a role and a bone, or in the bone's place
`between(…)` / `by_height(…)`: a bare bone name stops that build with "has no bone". `limb` makes no shape, it returns the surface for `surf`.
`mat` makes a material: base paint, a second coat, worn edges, scratches, rust, grime. Outlines are rows `(z, half width, half depth, x, y)`.
The model looks along −Y, its left is +x, metres, z = 0 is the floor. The rest pose is a natural stance, not a T: weapons in the hands, weight on one side.

**Bake rules.** Small things live in the maps only: the kit gives no game mesh to a wire thinner than 2.1 mm in radius or a box whose two smaller sides are
under 8.5 mm (or that is under 16 mm long). Standing free they are not there at all: use `bar`, or a thicker wire.
What moves over something else is baked alone, or it leaves its shadow there; so is what a look may hide. Read the log: "found no shape" stays under 1 % of the texels, fill about 50 %, the same density for body and kit.
The order of the parts decides the unwrap: do not reorder the script of a baked mesh and then use `--nobake`.

## 4. Skeleton and takes

- Poses are written as **how far each bone moved from the stance it was modelled in**, in the model's space; hands and feet by where they
  should be, the elbow or knee by a pole. A thing in the hand leads: place the tool, let the wrist and arm follow, limit the wrist's bend.
- Every take is an action keyed on each frame, named as `RobotTake` names it. A looped one ends as it begins; one that is played once begins and ends in
  the stance of the takes around it.
- The least set: Idle (with small life: breath, a shift of weight, a glance), a move or two, Rest if it docks, Off (its own collapse, not a sag), Drag if it
  carries bodies, the blows. Waiting for something: an odd habit now and then, not every few seconds.
- Walking: a planted foot goes back at exactly `SPEED` metres a second, and `GuardBuilder.WalkSpeed` / `RunSpeed` repeat those numbers.
- **Blows**: 60 frames, landing at `HIT` = 0.55 in the script and `BlowRules.Hit` in the game. The game plays them by hand (animator float `Blow`), so the
  windup in the config stretches the first part whatever its length. Key poses: drawn back and held (readable at 5 m), driven through with the whole
  body, past the target, back. Two to four blows with different silhouettes, each with its own way to dodge.
- A weapon taken from the body: model it twice in the file (stowed and in the hand), both in exactly one place at the frame of the change.
- Cloth (general): stiff pieces go on bones; a long hem needs one chain per leg, pivoted at hip and knee, or thighs come through; keep it heavy and damped;
  simulate a loop three times over and take the last, or it kicks at the seam.

## 5. The game's side

**A robot made of parts.** Body prefab + definition + shell (`stealth-robots`). Kinds still built by `ActorsBuilder.MobileRobot` (gunner, maniac, warden…)
have to be moved to parts first: `RobotDefinitionAsset`, `RobotShell`, as in `ActorsBuilder` for the guard and in `DangerBuilder` for the nurse.
Keep the shell's path `Prefabs/Robots/Robot<Kind>.prefab` (GUID, network hash) and give the same name `Robot<Kind>` to `RobotDefinitionAsset`, or
the tuned `Robot*Config.asset` is not found; the definition, animation and sound assets are new. Carry over what the old lambda set after
`MobileRobot` (drag arm, gun, `GivePatch`). What `MobileRobot` gave by itself you now give in the sounds lambda: the
motor (`MotorFor`), the steps and voice pitch the kind has in `AudioRules` (`StepOf`…). What `RobotBody` has no field for needs
one there, a line in `RobotParts.Wire` and one in `PrefabIntegrityTests.Optional`. The gunner needs three: `Gun`, `Muzzle` (the server shoots from it), `Tracer`.
`RobotGun` itself must change too: find its robot with `GetComponentInParent`, and turn empty links that the arm's bones follow after the take (as
`RobotTakes.PutArm` does): now it turns pivots cut out by part names, about joints fixed in the model's space. Settle this before the model is cut.

**A builder of its own** (`<Enemy>Builder`, static, in `Editor/Builders`) on `RiggedRobots`:
1. `ConfigureModel(fbx, ImportVersion, Loops)`, `ConfigureMaps(folder, prefix)`; add its folder to the skips in `AssetBuilder.ConfigureModelImport`,
   or the common import takes the skeleton away.
2. One animator controller, made once and shared by all looks: a state per take named as the take, no transitions (`RobotTakes` cross-fades), `AddBlows` for the blows.
3. The body: `RobotBody` with `Model`; the file under it turned 180° about Y; `Make` for the materials; `Stand(skins)` **before** hanging anything on a bone.
4. Fields: `Radius`, `Height`, `AgentHeight`, `CenterY`; `Eye`/`Point` at the lens; `StatusLight` (`ActorsBuilder.StatusLight`, a little ahead of the face, so it lights the floor
   and not the forehead); `Lens` = the part named exactly `Eye` with `SensorGlow`; `CargoSlot` if it may carry a key; `WeaponStowed` / `WeaponDrawn`.
5. `RobotTakes`: `Animator`, `Gait` (on a wheel too, unless rules of its own pick the takes), and either `Wheel` (one; more need code) with
   `WheelRadius`, or `Hips`, `Legs`, `AnkleHeight`, `ToeHeight` and the staff arm.
6. `RiggedRobots.DragArm(…, palm)`; a carrier's config also needs a reachable `RobotTraits.DragGrip`.

**5 and 6 are not optional today**: `RobotTakes` reads the dragging `Hand` every frame, and without a `Wheel` also `Hips` and `StaffHand`. An enemy with no staff,
on tracks, flying, or with no free arm throws every frame until you add those checks to `RobotTakes` (with no `Legs` skip `PutFeet` whole: its shift would be endless), with a
test and the empty fields' lines in `PrefabIntegrityTests.Optional`. This includes the warden: it drags nobody.

Bones and rigid parts are found by name by your builder only; the lens is `Eye`. A pivot whose name begins with `AccentWheel`, `AccentRotor`, `AccentDrill` or `AccentLeg` and ends in
`_Pivot` is also turned by `RobotAnimator`: name yours differently when the takes own it. Points copied from the script (`EyeAt`, `PalmAt`,
`WheelRadius`, speeds) are in the robot's own space: x is mirrored, forward is +z.

**Which take is shown.** With `RobotTakes` on the body, `RobotAnimator` adds no lean, bob or breath (the startle and the roll in turns stay). The guards' set (Idle, Move, Rest, Off, blows)
needs no new rules (`RobotTakeRules.TakeOf`), but its controller must be like theirs: `Move` is a blend of Walk and Run by the parameter `Speed` at the rate `Stride`.
A set of its own: a pure class beside `NurseTakes` in Core that picks from `RobotMotion` with time and seed as parameters. `RobotTakes` knows only that one class so far, in five
places: `Setup`, `Play`, `Shows`, `Drops`, `WeaponInHand` (without the last `WeaponDrawn` never shows). Give both classes one interface rather than a second flag.
New `RobotTake` values go **before `Thrust`** unless they are blows (`Strikes` and `Fade` count everything from there on as one). Every peer picks by itself from replicated
state: decide what a late joiner, a robot switched off mid-move and a called-off attack show, and never start with a transitional take.

**Attacks.** Harm and timing are the server's (`RobotTelegraph`, `Windup`); a take only shows them. Two ways:
- *Same harm, different looks* (nurse): no `RobotTraits.Blows`; each peer picks the blow it shows (`RobotTakes.Shows`, which asks `NurseTakes`).
- *Blows that are dodged differently* (guard, `AttackKind.Hit` only): `RobotTraits.Blows` with `BlowSettings` each; the server picks and sends a pulse.

A new blow goes at the **end** of `StaffBlow` (configs store the number) and into `BlowRules.TakeOf`. To be sent it also needs `BlowRules.OfPulse`, which lets only the guards'
four through, and a larger `PerSide` (above the greatest blow, at most 20: pulses from 64 on mean lifting), with `BlowRulesTests`. Forgotten, the harm still lands, but
peers see no windup or another robot's blow. A shot, a net, a shriek show only the common lean over Idle until you write code for a take of their own.

A stronger effect gets a longer windup. A gesture before a fight has to fit into the config's `WarningTime` (mostly 1.5 s), one before carrying into `LiftTime`.

**Several looks**: details differ → kits in one file (guard); the whole outside differs → a file a look with the shared machine inside (nurse). Either way
`ActorsBuilder.RobotLookAsset` gives one behaviour, animation and sound set; the shells go into `GameManager.RobotLooks` through the builder's `Look`; the house seed picks one.

**Styles.** Take the kind's `robot_<kind>` out of `VisualStyles.Styled` if it is there (gunner, maniac, warden and others are), or the style shows its own
`Art/Models/Styles/PerStyle/S16_Derelict/robot_<kind>__S16_Derelict.fbx` and paint over yours (for those kinds that file, not
`Models/Robots`, is the model players know). Do it before the asset run: that run rewrites
`Data/Styles/Styles.asset` without the kind's old meshes and deleted materials; it goes into the commit.

**Configs are never overwritten by the builder**: numbers in its lambda only fill a new `Robot*Config.asset`. Edit an existing one by hand, and say so in the skill.

```bash
REBUILD=Robot<Kind>Body,Robot<Kind> Tools/dev.sh assets              # every look's body and shell by name
ONLY=guard,nurse TILE=768 Tools/attack_shots.sh                      # Logs/attacks/<robot>_<blow>.png; exact names, a look is a name (nursecorset)
LOOKS=1 ONLY=guard Tools/attack_shots.sh                             # at rest; HACKED=1 switched off, LOW=1 from below
```
The results of `LOOKS=1` are `looks*.png`. In `AttackShots` list every new shell in `Mobile`, an attacker in `Robots` too, and
give it its blows (now chosen by a name that begins with "Guard" or "Nurse"). `RobotGun` is not stepped there: add that for the gunner. A carrier:
`ONLY=gunner Tools/drag_shots.sh` → `Logs/drag/` (its list — `DragShots.Robots`).

## 6. Tests to write

Patterns: `GuardTests`, `NurseTests` (both run the assembled robot by hand, frame by frame, with `GuardTests.Run`), `NurseTakesTests`, `BlowRulesTests`, `RobotTakeRulesTests`, `RobotPartsTests`.

- Looks share behaviour, animation, sounds and controller; every skin's material has its maps in all four slots; no model in the shell.
- Every take is in the animator, loops or not as meant, and lasts as long as the rule that waits for it.
- It stands upright and faces forward: lens at eye height and ahead, tools on the right side, soles (or wheel) on the floor.
- Feet do not slide at patrol and chase speed and are heard; turning on the spot it steps; a wheel rolls as far as the body goes.
- The dragging hand reaches the ankle; the tool stays in the hand through each blow, ends its windup at `Hit`, and points at the target there.
- A weapon that changes place makes no jump: compare real vertices, allow ~1 cm (import compression moves an arm's end by about 6 mm).
- Switched off it takes its own pose and stays; a late joiner sees the right take.

## 7. Checks in Blender before the user or Unity sees it

- `review.py … --shading` on the FBX: `GATE PASS`, no DETACHED piece, no z-fighting. `meshfix` is **not** run on these models: it moves pieces, and the maps are baked for where they are.
- `"$B" … --python Tools/Blender/enemy_checks.py -- a.fbx [b.fbx …]`, ten seconds a file: triangles by part, bones, takes with their lengths, and the next two.
- Inside-out pieces, missing in Unity: none (the nurse 0; the guard's `Body` still has 37 small ones, `KitA` 1).
- What a player would see through: a ray whose first hit is a face's back is a hole in Unity (the nurse: under 1 %, all deep inside; the guard 2.3 %).
- Dense details far (> 4.5 mm) from every game face vanish or float: list them, give them a `bar` or `wire`, or sink them.
- Baked faces that are nearly black, listed by part: each one is explained or fixed.
- Over every take: how deep parts cut into each other, legs through cloth, how far a hand misses its grip, wrist angle, the greatest speed of a hand or tool from frame to frame.
- Pictures with the baked maps on the game mesh, never only the dense shapes: beside a guard, in the light of one dim lamp too.

## 8. Traps

| Sign | Cause | Way out |
| --- | --- | --- |
| A box is missing or see-through in Unity, black in the maps | `kit.put` takes the normals from before the turn: a box turned over comes out inside out (the guards' build does not correct it) | `stuff.outward()` after all shapes, before the bake |
| Bolts and plates on boxes bake as black discs | baking rays start inside them: a box's face is moved out only by ~58 % of its `reach` | after `outward`: `stuff.clearance(lambda p: p.group)` (what is baked together); keep `reach` under 7.5 mm, above it the bake looks deep |
| Grey flakes, torn triangles on thin plates and cloth | a closed sheet simplified as a whole cuts through itself | `stuff.plate`: face, rim and back made apart |
| Rings or steps on smooth bodies | the kit reads outlines in straight pieces | set `kit.prof = stuff.prof`, `kit._sides = stuff.sides`, in every check script too, or it checks another model |
| A shadow of the arm, wheel or a hidden part on the body | baked together | bake movers and parts a look hides alone (`mover`, `kind`, `compose` in `nurses/build.py`) |
| Maps in patches, or the build refuses with "scripts have changed" | the look is joined to an older body; even a changed comment counts | build `machine`, then every look. `--nobake` only if no shape and no material changed, or you get the patches. Never filter that message out of a log |
| The model is 100 times too big or lies down | FBX settings | copy `export` from `nurses/build.py` as it is |
| Blender finds no file | Git Bash gave it `/tmp/…` or `/c/…` inside a script | `C:/…` paths; in a new worktree check that FBX files are real and not LFS pointers |
| A diff over the whole file | `sed -i` in Git Bash turned CRLF into LF | edit with Python, keep line endings |
| The new pose is not in the game | clip ranges or loops kept from the old import | change `ImportVersion` with settings or loops; retimed takes are noticed by `ConfigureModel` |
| Changed thresholds or states of the controller are not in the game | `REBUILD` keeps a controller that already has all the clips | delete the `.controller` and `REBUILD` **every** look's body in the same run (the same after adding a take): it gets a new GUID, a body left out loses its animator |
| A robot without a staff or a free arm throws every frame | see "not optional today" in section 5 | the missing checks in `RobotTakes` |
| Looks after the first stand still | the controller was made anew for each body and the earlier reference died | one shared controller, made once (`Shared` in the builders) |
| Hung parts are turned or shifted | the file comes in posed by some take | `RiggedRobots.Stand` first |
| The whole body jumps by ~10° as it notices something | the common startle on top of the take | log a part's place frame by frame to find it; leave the startle out for that take (`m_Recoil` in `RobotAnimator`) |
| The old attack still shows or sounds after the server called it off | the windup runs on by itself on each peer | `RobotTakes.Drops` and the same case in `RobotTelegraph` |
| Arms cut through the body in fast or falling takes, tools flip | targets out of reach or an elbow with no room | move the target, turn the chest, try elbow poles; more steadying makes it worse |
| Only one look in the pictures | `ONLY=` wants exact names | name every look |

## 9. Checklist

- [ ] The user chose the concept; what must survive of the old design is written down.
- [ ] Its own folder in `Tools/Blender`; `guards/kit.py` and `guards/bake.py` untouched; the entry script's docstring has the commands.
- [ ] Beside the guard: critic says yes, checks of section 7 clean, triangles and maps within section 1. The user approved the look.
- [ ] Takes: loops close, blows land at `HIT`, windups read at 5 m, Off is its own pose. Seen by a critic and the user.
- [ ] Builder: import skip, maps, one controller, `Stand`, lens, status light, takes, drag arm, cargo. Constants equal to the script's.
- [ ] `VisualStyles.Styled`, `Styles.asset`, the lists of `AttackShots` and `DragShots`, `GameManager.RobotLooks` looked at; the config edited by hand where needed.
- [ ] Other robots' prefabs unchanged but for file ids (`python Tools/asset_drift.py`); other people's FBX rolled back.
- [ ] Tests of section 6; code review and its fixes before the Unity run; then the whole set.
- [ ] `AttackShots`: every blow, at rest, switched off, all looks, looked at one by one.
- [ ] The robot's section in `stealth-robots` says what is true now; the old model's scripts and lines are gone or marked; `python Tools/doc_drift.py` is clean.
- [ ] Said plainly what was not seen in the running game.
