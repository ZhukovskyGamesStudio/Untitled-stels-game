# Robots made of parts (plan, 2026-12-13)

**Goal.** A robot is a short list of parts: model, animation set, behaviour, faction, sounds. Changing one part
(another model, other senses, another voice) does not rebuild the robot's prefab.

## Where it stood

One prefab per kind (`Prefabs/Robots/Robot<Kind>.prefab`), assembled by code (`ActorsBuilder.MobileRobot`, `DangerBuilder`).
That one prefab baked in:

| Part | Baked by | Separate? |
| --- | --- | --- |
| Model, materials, joint pivots | `Model`, `Paint`, `RobotRigBaker.Pivots` | no |
| Legs, drag arm, worker arm | `ProceduralLegs.Bake`, `DragArm` (reparent model parts) | no |
| Collider and agent size, eye point | model bounds + typed `eyePos` | no |
| Glowing parts (`Status.Renderers/Ears`) | parts named `Eye*`, split by `Senses.HasEyes` at build time | no |
| Motor loop | `MotorFor(prefab name)` | no |
| Voice loops | `GuardSounds` (guard only) | no |
| Steps, voice pitch, attack sounds | code tables by kind (`AudioRules.StepOf/VoicePitch`, `RobotTelegraph`) | code |
| Extras: battery, cargo slot, tracer, mimic bait, tripod | builder per kind | no |
| Senses, traits, windup, animation numbers | `Robot*Config.asset` (`RobotProfile`) | **yes** |
| Faction, zone, name | `RobotRoster` / `RobotInfo` tables | code |

The robot logic itself hardly asks the kind (`Scripts/Enemies` has no `Kind ==` branch): behaviour already comes from
data (`RobotTraits.Role`, `Attack`, senses).

## The new shape

```
Robot<Kind>.prefab  (shell: network object, agent, capsule, RobotController, RobotAnimator, DetectorNet,
                     a motor LoopSound and a voice GuardSounds with no clips, RobotParts)
  RobotParts.Definition ──► Robot<Kind>.asset  (RobotDefinition)
                               Body       ──► Prefabs/Robots/Bodies/Robot<Kind>Body.prefab  (RobotBody)
                               Animation  ──► Robot<Kind>Animation.asset  (RobotAnimationSet)
                               Behaviour  ──► Robot<Kind>Config.asset     (RobotProfile: senses + traits, as before)
                               Sounds     ──► Robot<Kind>Sounds.asset     (RobotSoundSet)
                               Faction    (enum)
```

- **`RobotParts`** (on the shell) puts the robot together in `Awake`, before the other components wake
  (`DefaultExecutionOrder(-200)`): instantiates the body under the shell, gives the controller its behaviour, the
  animator its model and arm, the capsule and the agent the body's size, the status lights the body's lamps (which lamp
  is the eye is decided here, by the behaviour's `HasEyes`), the sound components their clips. Edit-mode tools and tests
  call `RobotParts.Assemble(go)` themselves (no `Awake` in edit mode). Idempotent.
- **`RobotBody`** (root of a body prefab) is everything that follows from the model and nothing else: the model
  transform with its baked pivots, `ProceduralLegs`, the drag-arm pivots and joints, the eye and HUD points, the lens
  and lamp renderers, the status light, the cargo slot, the capsule radius/height/centre, model-bound extras (the guard's
  battery). The builder makes it from the FBX; nothing in it knows the robot's numbers.
- **`RobotAnimationSet`** holds `AnimationSettings` (bob, lean, step stride/time/lift…). First created from the old
  profile's `Animation` (so nothing tuned is lost); the profile's own copy is no longer read for a robot with parts.
- **`RobotSoundSet`**: motor loop and pitch, the three voice loops, steps and their volume, voice lines on/off and pitch,
  windup and strike clips. Empty fields fall back to the old code tables while robots move over.
- **`RobotDefinition.Faction`** is what `Detector.Faction` reads at run time. The level generator (Core, every peer)
  still reads `RobotRoster.FactionOf/ZoneOf` (a test keeps the two equal until phase 3).
- The builder creates definitions, animation and sound sets **once and never overwrites them**, like the configs.
  Rebuilding the body prefab (`REBUILD=RobotGuardBody`) or swapping a reference in the definition changes the robot; the
  shell, its GUID and its network hash stay.

## Phases

1. **Guard pilot** (this change): the parts above, the guard on them, every test green; the other robots untouched.
2. **The other mobile robots**: listener (tripod rig), thumper, sweeper (lidar) — the worker and the drone are done —
   the danger robots. Extras that are code (`MimicBait`, `TripodRig`, `RobotLidar`, tracer) become body parts or
   add-on prefabs listed in the definition. Then the old fields on `RobotController`/`RobotAnimator` and the code-table
   fallbacks in `AudioRules`/`RobotTelegraph` go.
3. **Kind tables to data**: faction, zone, name, stairs from the definitions into the roster settings the generator
   already gets (`RosterSettings`), so Core reads data, not switches; `RobotRoster.FactionOf/ZoneOf` go.
4. **One shared shell** (optional): the kind sent with the spawn (`DetectorNet`), every peer assembling the parts —
   one network prefab for all mobile robots. Worth it only if per-kind shells get in the way.
5. **Devices** (camera, turret, spider, vacuum, lidar, live floor): their behaviour is their class, so for them only
   the model, the config and the sounds split off. **Started with the ceiling motion sensor (2026-12-14)**, see below.

## Devices made of parts (the motion sensor first)

```
SensorMotion.prefab  (shell: network object, MotionSensor, RobotAnimator, DetectorNet, DeviceParts)
  DeviceParts.Definition ──► SensorMotion.asset  (DeviceDefinition)
                                Body       ──► Prefabs/Sensors/Bodies/SensorMotionBody.prefab  (DeviceBody + MotionSensorRig)
                                Behaviour  ──► SensorMotionConfig.asset   (MotionSensorProfile, as before)
                                Sounds     ──► SensorMotionSounds.asset   (DeviceSoundSet: motor, voice lines)
                                Faction    (enum)
```

- **`DeviceParts`** (on the shell, `DefaultExecutionOrder(-200)`) instantiates the body, calls
  `SecurityDevice.UseParts(definition, body)` — the device's class takes its typed config (`UseBehaviour`) and the parts it
  moves (`UseBody`: the motion sensor's heads and necks from `MotionSensorRig`) — then gives the status lights the body's
  lenses and light, the HUD its point, the animator the model, the motor its clip.
- **`DeviceBody`**: model, HUD point, lenses (parts named `Eye…`), lamps, status light. What a device moves of its own is a
  component beside it on the body prefab (`MotionSensorRig`: `Heads`, `Necks`).
- **`DeviceSoundSet`**: motor and voice lines; a line is found by its clip's name (`MotionSensorVoice.ClipName`). The builder
  adds newly recorded `sensor_motion_*` clips to the set and never removes one (the lines left the shared `SoundBank`).
- Tools and tests assemble either kind of shell with `MadeOfParts.Assemble(go)` (`AssembledRobot`, `AttackShots.PlaceRobotPrefab`).
- Another device: `DeviceBodyRoot` + `DeviceDefinitionAsset<TProfile>` + `DeviceShell<T>` in `BuildActors`, its class overrides
  `UseBehaviour` (and `UseBody` if it moves parts of its model).

## What checks it

- `RobotPartsTests` (Game): the motion sensor's shell holds no model, assembling gives it body, config, heads, necks, eyes,
  sounds and faction, every device definition is complete and its faction the roster's, its lines come from its sound set;
  the guard's shell holds no model; assembling gives it its body, takes, drag arm, lamps,
  capsule, sounds; a definition's faction matches the roster; every part a definition names exists.
- The old prefab checks run on the assembled robot (`LegTests`, `RobotTests`, `PrefabIntegrityTests`, `LightLeakTests`,
  `NetworkBoundaryTests`).

## The guard's three looks (2026-12-24)

The guard is a skinned model with takes: its body prefab carries `RobotTakes` (animator, legs, the free arm) instead of
`ProceduralLegs`, and it comes in three looks — `RobotGuard`, `RobotGuardB`, `RobotGuardC` — built by
`GuardBuilder` from one file. The looks work as the nurse's below. Details — `stealth-robots`, "The guards".

## The nurse: the second robot on parts, in three looks (2026-12-14)

`RobotNurse.prefab` is a shell like the guard's. She comes in three looks — the uniform, the corset and the short dress, one machine on one wheel —
and each look is a shell with a definition of its own: `RobotNurse.asset` (body `RobotNurseBody`),
`RobotNurseCorset.asset` and `RobotNurseMicro.asset`, the last two made by `ActorsBuilder.RobotLookAsset`: only the body
differs, the behaviour, the animation set and the sound set are the same assets. The extra shells are listed in
`GameManager.RobotLooks`; the server spawns one of a kind's looks by the house's seed (`RobotRoster.LookOf`), so the look
needs no replication of its own. This is phase 4's question answered the other way for now: a look is a prefab, not a
value sent with the spawn — the parts are put together in `Awake`, before any replicated value arrives.

New on `RobotBody` for her: a weapon shown in one of two places (`WeaponStowed`, `WeaponDrawn`). Like the guard she is a skinned model
with takes (`NurseBuilder`, `RobotTakes`).
Her behaviour — `stealth-robots`, "The nurse".

## The worker: a robot on parts without a skeleton (2026-12-27)

`RobotWorker.prefab` is a shell, `RobotWorker.asset` names its body `RobotWorkerBody`, its own animation and sound sets and
its behaviour, the same `RobotWorkerConfig.asset` as before. The body is rigid pieces (`WorkerBuilder`): the model on its springs with the arm's pivots
and the cargo slot (`RobotBody.ArmUpper`, `ArmFore`, `ArmHand`, `ArmFingers`, `CargoSlot`: `RobotParts` hands them to
`RobotAnimator`), the wheels beside it (`TruckBody`, `TruckRide`). Details — `stealth-robots`, "The worker".
