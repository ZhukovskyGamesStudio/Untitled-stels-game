---
name: stealth-code
description: How to write and change code in the USG (untitled stels game) Unity project — layering (pure rules / components / UI presenters), the detector hierarchy and interfaces, prefab-only runtime, networking rules, naming, and checklists for adding a robot, a sensor, a level piece or a UI element. Use before writing or refactoring any C# in Assets/_Game.
---

# How to write code in this project

Read `CLAUDE.md` first (architecture, folder structure). Here — the rules and checklists.

## Three layers

1. **A pure rule** (plain C# / static, no `UnityEngine.Object`, network, physics, `Time.time`).
   Time (`now`, `dt`) and randomness (`System.Random`) are parameters. Everything that decides "what should happen" goes here.
   Every rule is covered by a test in `Tests/Core` (the test assembly of its own layer).
   **A rule's file goes in `Scripts/Core/<Folder>/`** (the `Stealth.Core` assembly, the namespace is the folder's: `Stealth.Level` and so on).
   Core does not see `Stealth.Game`: a component, `ActiveLevel`, `GameManager`, `Tuning`, `Session`, `Sfx` are unavailable from there — the rule gets
   what it needs as a parameter (a settings group, `SpotSet` instead of `PropSpots`) or through an interface. `CoreBoundaryTests` forbid in Core
   `MonoBehaviour`/`ScriptableObject`, references to packages (input, UI, render, navmesh, network) and calls into the scene, the frame and the application
   (`GetComponent`, `Instantiate`, `Destroy`, `Physics`, `NavMesh*`, `Resources`, `Time.`, `Application.`, `Input.`); the exception is `Loc` (strings from `Resources`).
   Holding a `GameObject`/`Transform` as a data field (a prefab in a settings group) is allowed. A type that needs both — split it:
   the pure part in Core, the scene work in Game (`PlayerLooks` / `PlayerPaint`, `PropDressing` / `PropSpots`).
   What is not in Core yet and why — `python Tools/asmdef_map.py --core-files Logs/core_files.txt --mixed`.
2. **A component** (`NetworkBehaviour` / `MonoBehaviour`) — reads input, physics, the network; calls the rule; applies the result.
   No sprawling `if`s with balance inside a component: if the logic grows, move it out into a rule.
3. **A UI presenter** — only shows the elements of a prefab (`Ui.Show`, `Ui.Set`, `UiPool<T>`). What to show is decided by a rule (`ReticleRules`, `HintRules`, `BannerQueue`…).
   Presenters live in `Scripts/UI` (the `Stealth.UI` assembly, above Game). The game does not see UI: the screen reads the game itself; if the game needs something
   from a screen, it is a flag in `UiFocus` (menu, cheat panel, splash) or a static event the screen subscribes to
   (`PlayerController.LocalHit` → `GameHUD.FlashHit`). A screen prefab in a game component's field is a `MonoBehaviour` field
   (`SewerLocation.SignPrefab`), and UI calls the methods (`SewerRoute`). The autopilot is `Scripts/Dev` (`Stealth.Dev`, sees everything). `AssemblyLayerTests` guard the layers.

Example: `RobotController` (body and sensors) → `RobotBrain` (decisions) → `IRobotBody` (what to do with the body).
The brain test works with `FakeBody` and `FakeIntruder` from `Tests/Core/Fakes.cs`.


**No partial classes** (`NoPartialClassTests`, no exceptions). A class is small and does one job;
a bigger job is several classes. A part with its own inputs and state is its own class: a static planner in Core, a plain
class owned by the component. Parts that share one working context get that context as a class of its own
(`PlanContext` for the plan's planners, `BuildSite` for the scene's builders) and take it as a parameter or in the
constructor. Moving code is checked with the fingerprints (`LayoutFingerprint`, `stealth-verify`) where it touches the
generator or the built scene.

How the big components are cut (one pattern for all of them):
- The component keeps its prefab fields, its state properties, its public face to the network and the base class.
- Each subject is a `public sealed class` in a folder beside it, built lazily by the component and holding it as a
  `readonly` back field (`m_Player`, `m_Game`, `m_Robot`, `m_Inv`): `public PlayerHand Hand => m_HandPart ??= new PlayerHand(this);`.
- A member an interface asks of the owner stays on it as a one-line forward (`PlayerController.HitServer` for `IIntruder` → `Vitals.HitServer`);
  a static helper goes to the part it serves (`PlayerHand.HeldLocal`, `PlayerCallouts.MarkTarget`, `InventoryGridView.AddShape`).
- Callers reach a subject's methods through its part: `player.Captivity.FreeServer`, `gm.Crafting.CombineServer`,
  `gm.Sewer.FeedServer`, `inventory.Stash.RequestStash`. A part needs something of the owner — the owner opens it as
  `internal` (one assembly) or `public` (Net, UI, Dev and the tests are other assemblies).
- Where they live: `Scripts/Player/Parts/` (PlayerController), `Scripts/Player/Rig/` (HumanRig), `Scripts/Game/Manager/` (GameManager),
  `Scripts/Enemies/Robot/` (RobotController), `Scripts/Player/Inventory/` (PlayerInventory), `Scripts/UI/Inventory/`
  (InventoryUI), `Scripts/Dev/Scenarios/` (the autopilot's scenario sets on `DevScenarioSet`), `Editor/Builders/` (the asset builder).
- The asset builder is static: `AssetBuilder` keeps the menu items, the batch entry points (`-executeMethod`) and the shared
  helpers (`Prefab`, `Child`, `Paint`, folders); each subject is a static `<Subject>Builder` (`LevelPrefabBuilder`,
  `ActorsBuilder`, `UIBuilder`, `PaperBuilder`, `MaterialsBuilder`…) that sees the helpers through `using static`.

## Runtime objects — only from prefabs

- Forbidden: `new GameObject(...)` + `AddComponent`, `GameObject.CreatePrimitive`, `new Texture2D` for UI, building UI in `OnGUI`.
- Allowed: `Instantiate(prefabField)`, `UiPool<T>` pools over an element prefab, enabling/disabling children built in advance.
- Prefabs are created by `Editor/AssetBuilder.cs` and the builders by subject in `Editor/Builders/` (`LevelPrefabBuilder`, `ActorsBuilder`, `UIBuilder`, `SceneBuilder`, `MaterialsBuilder`…).
  A new prefab: a `Build…()` method in the builder of its subject + a `Prefab(path, Build…)` call + a reference in the field it is instantiated from.
- One `MonoBehaviour` = one file with the same name. Otherwise the prefab gets a "Missing Script" (`PrefabIntegrityTests` catch it).

## What a ray asks for — `LevelMetrics` masks

Never a mask of your own (`~0`, `~(1 << 2)`, `Physics.DefaultRaycastLayers`): say what the ray is (`ConventionTests.RaysTakeTheirMaskFromLevelMetrics`).

- `LightMask` — light: every layer, the ceilings too.
- `SightMask` (`Perception.SightMask`) — a look, a beam, the crosshair: everything solid and every door leaf, an open one too.
- `SolidMask` — a body, a hand, a blow, a sound, a thing put down, the ground under a foot: an open door's leaf is not there.
- `SolidAndCeilingMask` — the same with the ceilings (`CeilingLayer`: kept out of the navmesh and of sight).

## Content — not in the scene

- The scene is only a loader (`Boot`): a new "always needed" thing (a screen, a network prefab) goes in a `GameRoot` field (`Data/Game.asset`), not as a scene object and not as a field of a scene component: a direct reference from the scene builds the asset into both the player and the content — two copies, and a style that looks materials up by object will not recognise them.
- What not every house needs — a `Loadable<T>` reference in a catalog (`LevelArt.RoomProps`, `ShapeMapsContent`), in the house list — `HouseManifest`; load before building, release after (`LevelArt.LoadSteps/ReleaseUnwanted`; styles — house looks, model families, scans: `VisualStyles.LoadSteps/ReleaseUnwanted`). Outside play mode a `Loadable` loads from the project on demand — tests and tools work the same way.
- **The start stays light.** The main thread must never wait for content: Windows calls a window that does not answer for 5 s hung. `StartRoot` (`Data/Content/Start.asset`: the menu, the numbers) loads in one frame, so nothing heavy may be linked from it, the menu or `GameConfig` (`StartRootTests`); all else is a `Loadable` that `Boot` brings in over frames. `Boot.Root != null` / `Boot.WhenReady` — the whole game is in; a menu button that needs it waits through `GameNetwork.OnceLoaded` or is off until then. `Tuning.*` may be read at once, except `Tuning.Styles` / `VisualStyles`: asked for early, they load within the frame (a warning in the log). What `WhenReady` handlers need loaded, `Boot` loads before (`StyleConfig.KeepSteps`).
- Settings — `GameConfig.Load()` / `Tuning`, not `Resources`.

## Network — a separate assembly

- `Stealth.Game` does not reference Netcode and Steam (`NetworkBoundaryTests` will fail). `NetworkBehaviour`, `NetworkVariable`, `Rpc`, `NetworkManager` — only in `Scripts/Net` (`Stealth.Net`).
- A network game object = a game component (`MonoBehaviour`, plain fields) + a **twin** `…Net : NetworkBehaviour` on the same prefab.
  - State: the game component holds the fields; the twin on the authority calls `PushState()` (only the changes → `NetworkVariable`), on the others — `Apply…(...)` into the game component.
  - Client requests: the game component calls a method of a link interface (`IPlayerLink.SendRevive`, `IInventoryLink.RequestPickup`…), the twin sends an RPC,
    on the server it calls the game component's handler (`OnReviveRequest`, `PickupServer`), which **rechecks** the conditions. Without a link (tests) — call the handler directly.
  - Effects for everyone: a link method (`IDetectorLink.BroadcastPulse`, `IGameLink.BroadcastBanner`) → RPC `SendTo.Everyone` → `Receive…/Show…` in the game component.
- Spawning/despawning network prefabs — `Session.Spawn(prefab, pos, rot, configure)` / `Session.Despawn(go)`; do the setup in `configure`, the twin sends it along with the spawn.
- Whether we are the server — the component's `IsServer` (set by the twin) or `Session.IsServer`; shared time — `Session.ServerTime` (deterministic swings of cameras, lidars, lasers).
- A new network object: a game component + a twin in `Scripts/Net` + `AddComponent` of the twin in `Editor/Builders/ActorsBuilder.cs` + a line in `NetworkBoundaryTests.EveryNetworkedGameComponentHasItsTwin`.
- A new field everyone must see: a field in the game component → a `NetworkVariable` + a line in the twin's `PushState`/`Pull`. For `Detector` — a field in `DetectorSnapshot`.
- Test hooks — only in `DevFlags`. Do not add static "ForTest" flags to game classes. The game only reads them (a one-shot flag — `DevFlags.TakeSeed/TakeLevel`), the autopilot sets them — `DevFlagsTests`.

## Static state survives Play



- The editor enters Play without reloading the code (Enter Play Mode Options: no domain reload): a static field keeps what the last Play left in it.

- Every mutable static of the game's code (a field, an auto-property with a setter, a field-like event, a `static readonly` list or dictionary that is filled at run time) is put back by its class's `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` method — usually `static void ResetStatics()`, every static back to its initializer (as a fresh start has it). A static that must outlive a Play says why on its line: `// survives Play: …` (an event a static constructor hooks once, a cache of an asset).

- `StaticStateTests` (Project) checks it by reading the source, for every file outside `Core/` and `Dev/` — no exceptions list. A singleton (`Instance`, `Active`, `Local`) goes back to null, a registry of live components (`All`) is cleared, a hook another layer sets (`Session.Backend`, `VoiceHub.Transport`) goes back to null — its setter's `Awake` runs after the reset; settings reload from the prefs (`GameSettings.EnsureLoaded`).

- A static constructor runs once per code load, not per Play: hook events there only if the reset leaves them alone.



## Work over many frames

The house on the drive goes up while the team talks and rides: the network, the voice and the picture live on the main thread, so
no frame may be long. The one clock is `FrameBudget` (Level/FrameBudget.cs): 6 ms a frame with the game going on, 40 behind a loading screen.

- A job is an iterator run by `FrameBudget.Run(steps)` once a frame. It does as many steps as fit; the jobs of one frame share the time.
- A step asks `if (FrameBudget.Over) yield return true;` between its pieces (inside every loop over objects). After a yield the world
  may have changed: a copied list, null checks, or a "stale" check for the house being another one.
- Waiting for something (a load, destroyed objects to be gone) — `FrameBudget.EndFrame()` before the yield.
- What needs no scene goes to a worker thread: `foreach (var step in FrameBudget.Await(Task.Run(…))) yield return step;`. Read the
  scene's part first, on the main thread; meshes are filled there with `MeshFill`, the main thread only copies them in.
- Outside `Run` (a house built at once, tests) `Over` is never true and `Await` blocks: the same code, in one go.
- Sums that take every core use `BackgroundCores.Options` in `Parallel.For`: their threads run below the usual priority.
- Never `WaitForCompletion`, a synchronous readback or a whole-house `GetComponentsInChildren` loop in one step.

## Fields: public only for another layer

- A field is `public` only when another layer (Core, Game, UI, Net) names it; otherwise `internal` — `[SerializeField] internal`
  where Unity saves it (a component's prefab reference, a config's or a `[Serializable]` group's number). `EncapsulationTests`
  checks it by name over `Scripts/` (fields of private nested types are private already and not checked).
- Each assembly's `AssemblyInfo.cs` opens its internals to `Stealth.Editor`, `Stealth.Dev` and the test assemblies: the asset
  builder wires `[SerializeField] internal` fields as before, tests and the autopilot read them. UI and Net do not see Game's internals.
- The serialized name never changes (no `m_` rename): a field that goes internal keeps its saved value. Never turn a saved field into
  a property (Unity drops properties) and never drop `[SerializeField]` from an internal saved field — the asset silently loses the value.
- Runtime state others only read: `public T X { get; private set; }`. Data another class fills once: `public T X { get; init; }`
  (object initializer only — nobody changes it later). A plain public field is left only where others really write it after construction.
- Reflection over "public fields" misses all of this: take `IsAssembly` fields and `k__BackingField`s too (`LayoutFingerprint`,
  `TuningTests.PrefabsHoldNoTuningNumbers` count `[SerializeField]` fields).

## Dependencies you can read from the code

`Tests/Project/DependencyTests.cs` keeps these; each test's message says how to fix a violation.

- **The run — through `Run`, never `GameManager.Instance`.** `Run.Stats`, `Run.Sewer`, `Run.Camp`, `Run.Cargo`… are the manager's
  parts; `Run.View` (`IRunView`, read only: phase, house, alarm, quota, route, clocks), `Run.Items` (`IItemSpawner`), `Run.Alarm`
  (`IAlarm`), `Run.Commands` (`IRunCommands`) are narrow views of the manager itself. All are null with no game: write `Run.X?.M()`.
  A method that needs the run takes the narrowest of them as a parameter (`IRunView gm`), not `GameManager`. Only the holders
  (GameManager and `Game/Manager/*`, `Run.cs`, `OfflineLinks`, `Boot`, Net, Dev) name `GameManager` (`GameManagerIsReachedOnlyThroughRun`).
  Something new the UI must read → a member of `IRunView`; a new part → a property of `Run`.
- **What a class takes from the run is declared at its head** (A33), one line each, then used by that name:
  ```csharp
  // what it takes from the run (null with no game)
  static bool InRun => Run.Active;
  static IRunView View => Run.View;
  static GameSewer Sewer => Run.Sewer;
  ```
  `Run.` inside a method fails `RunIsTakenOnlyInDependencyDeclarations` — the block is the class's dependency list, like a
  constructor's parameters. Not a field filled in `Awake`: the manager is a session network object (on a client it can
  arrive after the players), the screens and the sound outlive it — so the declaration reads `Run` on every use. If the
  name clashes with a member of the class or its bases, prefix it (`RunItems`, `RunCargo`). Nested types use the outer's.
- **The scene's one-of-a-kind objects too** (A36): a class's own `public static X Instance/Active/Current/Local { get; private set; }`
  (the local player, the car, the sewer, the HUD, the sound director…) is taken the same way, in a second block at the head:
  ```csharp
  // the scene's one-of-a-kind objects it uses (null when there is none)
  static Car TheCar => Car.Active;
  static PlayerController LocalPlayer => PlayerController.Local;
  ```
  Names: `The<Class>`, `LocalPlayer`. A use inside a method fails `SingletonsAreTakenOnlyInDependencyDeclarations` (the test
  finds the singletons itself; the singleton's own file and Net aside). So a class's head lists everything it takes from outside.
- **Static notices are `Signal`s, never static events** (A36, Core/Game/Signal.cs): `Signal`, `Signal<T>`, `<T1,T2>`, `<T1,T2,T3>`
  with `Listen` / `Unlisten` / `Raise`. A listener either lets go itself — `Listen(h)` with `Unlisten(h)` in the same file (a
  component's OnEnable / OnDisable) — or names the scope it lives in, `Listen(h, Scope.House)`; every listener goes when a new Play
  begins `Scope.App`, so a static event's stale handler cannot survive a Play. `EverySignalListenerLetsGoOrNamesItsScope`.
  A signal needs no SubsystemRegistration reset. Instance events (a brain's `StateChanged`, NGO's `OnValueChanged`) stay events.
- **Told, not asked** (2026-12-20): a thing that only waits for the house's state has no `Update`. It derives from `StateInteractable`
  (its `Key` of the state and `Follow()` — set up, and each time that key changes) or follows its keys with a `KeyWatch` (`World.Changed`, `World.LiftChanged`, `World.EntryChanged` (a code safe's keypad)
  are `KeySignal`s: a room's switch is heard by that room's lamps, a drawer by its cupboard, by nobody else — no «something changed, all look»); a part of a
  door derives from `DoorPart` (told by its door). What then moves for a while does it with `WhileMoving` (`Wake()`; its step runs a frame at a
  time until it returns false; `Stop()` in OnDisable). An `Update` is for what really changes every frame — hundreds of doors,
  drawers and items asking «did anything happen?» are the frame's scripts. `ToldNotAskedTests`.
- **A list is walked only when every one in it is needed** (2026-12-20, the user: «why go through all the house's things, if a raycast will do?»). Before a loop over a registry, take the direct way:
  - *what is under the crosshair* — one cast against the aim zones (`AimShape`, layer `AimLayer`; `ReachSearch.Nearest<T>`). A thing worked at by hand is an `IReachTarget`; the asset builder
    (`AimZonesBuilder`) puts a zone over its `AimSpan` into the prefab, one whose span changes calls `FitAim` (`AimZoneTests`);
  - *what is near a point* — the physics: `Detector.Around`, `WorldItem.Around`, `ReachSearch.Near<T>` (doors, grates: whatever has a zone), then measure by the transform;
  - *which one has this number* — `Numbered<T>` behind the keeper's named lookup (`AutoDoor.ByIndex`, `Interactable.Find(kind, index)`, `Detector.Find(netId)`);
  - *what the players opened* — the keys of that kind, `World.State.Opened.Of(OpenKind.Vent)`;
  - *what changed* — the one who changed says so (`Detector.Stirred`/`Marked`, `KeySet.Changed`, a view's `DrawnFrom`), and a replicated list hands on the changed entry, not itself whole;
  - *a wall's openings* — `HousePlan.Openings.In(wall)`.
  A walk is right where all are the answer: a sum over the house, the nearest of all, what is drawn now, 1–6 players. Reset a shared result buffer in `ResetStatics`; read it at once. `WholeListWalkTests` keeps the list of such places.
- **The scene is searched only by `SceneQuery`** (`Level/SceneQuery.cs`: every renderer, the global volume, the view
  camera). Everyone else holds references (fields, registries, `ActiveLevel`). `FindObjectsByType`, `GameObject.Find`, `Camera.main`
  elsewhere fail `SceneIsSearchedOnlyBySceneQuery` (the autopilot aside).
- **Live sets are `Registry<T>`** (Core): the keeper holds `static readonly List<T> s_All` and shows
  `public static readonly Registry<T> All = new(s_All)` — read only for everyone else, `foreach` allocates nothing; only the keeper
  adds, removes and clears (in `OnEnable/OnDisable` and the SubsystemRegistration reset). Find one thing with the keeper's named lookup
  (`AutoDoor/Storage/SafeBox.ByIndex`, `Interactable.Find(kind, index)`, `WorldItem.FirstOf(shape)`, `Detector.Carrying(shape)`) —
  add one there rather than a `FirstOrDefault` of your own. A public static collection anyone can change fails
  `SharedCollectionsAreChangedOnlyByTheirKeeper`; a table filled where declared (`= new() { … }`) is a constant and allowed.
- **A method named as a question changes nothing.** `Is/Has/Can/Get/Find/Count/Should/Was/Will/Contains…` must not write `m_`/`s_`
  fields or call `Add/Remove/Clear…` on them (`QueryNamedMethodsChangeNoFields`; a lazy `??=` cache is fine, `Try…` is an attempt and
  may change state). A method that finds parts and keeps them is `Bind…`, one that shows something is `Show…`, one that asks the
  system now and then is `Poll…`. Methods guarded by `IsServer` end in `Server` (or are `On…Request` handlers); link methods are
  `Send/Request/Broadcast…`.
- **A decision is a Core rule, the component applies it.** A component's `switch` over states with timers inside is a rule waiting to
  be extracted: return an enum of what to do (`RoleRules.Act` → `RoleAct`), keep the side effects in the component, test the rule in
  `Tests/Core`. Dispatchers (`UseKind` → handler) and engine glue stay in the component.

## How long state lives: five layers

| Layer | Lives | Begins (only here — `ScopesBeginOnlyAtTheirBoundaries`) | Declare it as |
| --- | --- | --- | --- |
| Saved | past quitting | — | `Prefs` (this computer's choices: settings, keys, language, voice, looks, network id) `MetaSave` (the camp) or `RunSaves` (the saved runs), both on `SaveFile`; nothing else touches PlayerPrefs or writes the disk (`SavedStateGoesThroughTheSavedLayer`) |
| App | the process (entering Play restarts it) | `Boot` (SubsystemRegistration) | a static put back in its class's SubsystemRegistration reset (`StaticStateTests`): caches, render features, settings read from `Prefs` |
| Session | hosting/joining → back in the menu | `GameManager.Bind` / `Unbind` | a field of `GameManager` or its parts (the manager is the session's object), or `Scoped<T>(Scope.Session, …)` |
| Run | the camp → back in the camp | `GameStarts.StartRunServer`; a client — `ApplyReplicated` on a new run seed | `Scoped<T>(Scope.Run, …)` |
| House | the house built on this peer | `ActiveLevel` (the old one cleared, the next one started) | `Scoped<T>(Scope.House, …)` |

- `Scoped<T>` (Core/Game/Scopes.cs) is made afresh on the first read in a new instance of its scope: nobody clears it, nobody
  forgets to. A scope that begins renews every scope inside it (a new run is a new house too). Several values of one house →
  one private nested class held by one `Scoped` (`GameWalls.HouseWalls`, `GamePlatform.HousePlatform`, `RobotDoorways` claims).
- Never notice a new house by hand (`if (ActiveLevel.Root != m_Root) { clear… }`) — `HouseStateIsScopedNotWatchedByHand`.
- **Replicated state is the exception.** What the server sends to clients (`OpenedKeys`, hacks, votes, cargo, stash, the run's
  numbers) is reset by the server where its scope begins (`GameStarts`: `StartRunServer`, `StartLevelSteps`) and reaches clients by
  replication; it is not a `Scoped` — a client beginning a scope could wipe values that arrived a moment before.

## Style

- Private fields `m_Name`, private statics `s_Name`, everything public and constants — `PascalCase`.
- Identifiers and comments are English; everything the player sees is a key from `Resources/Strings/*.csv` (`key,ru,en`): `Loc.T("hud.x")`, `Loc.F("hud.x", n)`, `Loc.Plural("x", n)`;
  a label in a prefab is `L("key")` in the builder (it adds `LocText`); text over the network — `Loc.Pack(key, args)` → `Loc.Unpack` on each peer. `LocalizationTests` catch
  Cyrillic in code (except `[Tooltip]`, comments, `DevAutomation*` and lines with `// loc-ok`) and keys without a translation.
- Text on screen is evil: nothing obvious, no explanations. An action at the target is a reticle icon (`ReticleRules`), a key is a line in the stack at the bottom right (`HintRules`: `[key] word`).
- `<summary>` on every public type: what it is and what it is for (not a retelling of the code).
- Balance numbers go to configs (`Data/Config/*`; a robot, a device and a laser each have their own config asset `<Prefab>Config` beside the prefab): a field in the right settings group
  (a `[Serializable]` class beside the rule, for example `RunSettings` in `RunState.cs`) with a `[Tooltip]` and a default value.
  A rule gets the group as a parameter (`new RunState(settings)`, `LevelGenerator.Generate(seed, level, building, security)`),
  a component — through `Tuning.Player/Run/Level/Items`, a robot/device — through its own `Profile` field.
- Components in robot and device prefabs **have no** `public float/int` fields (`TuningTests.PrefabsHoldNoTuningNumbers`): references only.
- Geometry and what is not tuned (the cell size, the floor height) are constants (`LevelMetrics`).
- A setting is read as it is — `Tuning.Level.Security.Danger.DeadSearchTime` — never with `?.` and a literal fallback: the default
  lives in the settings class, a second copy of it in a component drifts.
- Distances and yaws on the floor are `FlatMath` (Core/Game: `Distance`, `Length`, `SqrDistance` for comparing, `Yaw`), a smoothstep is
  `Mathf.SmoothStep(0f, 1f, t)`: no private copies (`ConventionTests.FloorMeasuresComeFromFlatMath`); a person's hand or body
  moving from one place to another is `HandMotion.MinJerk` (and `HandMotion.Duration` for how long), not a smoothstep.
- Every `Update`/`LateUpdate`/`FixedUpdate` opens with its own marker — `static readonly Unity.Profiling.ProfilerMarker s_UpdateMark = new("<Class>.Update");` above it, `using var frameMark = s_UpdateMark.Auto();` first in it; a part of a method is `var partMark = s_PartMark.Auto();` … `partMark.Dispose();` (or a using block), never a marker's `Begin`/`End` or `Profiler.BeginSample` (the [Perf] log's recorders do not see it; `ConventionTests.EveryFrameMethodCarriesItsMarker`).
- No `GetComponent` in `Update` over all objects — keep references or use the base class's virtual properties (`Detector.IsChasing`).

## Checklist: a new robot or sensor

1. A value in `RobotKind` (at the end of the enum) → `RobotInfo.Name/Senses` → a line in the roster `RobotRoster.DefaultRobots/DefaultDevices`
   (and in `Data/Config/Level.asset` → Security → Roster, if the asset is already created), `CanUseStairs`, `IsDevice`.
2. A mobile one on the navmesh: only a prefab — `MobileRobot(...)` in `Editor/Builders/ActorsBuilder.cs`; the initial `RobotSenses`/`RobotTraits`/`AnimationSettings`
   from the lambda go into the new `Robot<Kind>Config` (an asset) beside the prefab (it is tuned from then on, the builder does not touch it). A new sense channel — in `RobotController.Sense()` + a formula in `SensorMath` + a test.
   Its own movement: a class `: SecurityDevice`, the sensors in `TickServer()` through `Notice/Forget/Trip`, the visuals in `TickLocal()`; the prefab — `Device<T>(...)`.
   Its numbers are a class `…Profile : DeviceProfile` (its own file in `Scripts/Config`), a field `[SerializeField] internal …Profile Profile` + `protected override DeviceProfile Device => Profile`,
   in the builder `x.Profile = Profile<…Profile>("PrefabName")`.
3. The model — in `Tools/Blender/robots.py` (parts `Body`/`Accent*`/`Eye*`; `AccentLeg*`, `AccentWheel*`, `AccentRotor*`, `AccentHead` are animated automatically).
   The sensor attachments (`SensorRig`: eye, microphones, feelers, nose) are placed by `MobileRobot` itself from `eyePos`/`radius` — check on the `gallery` screenshot that they did not sink into the model.
   A new sense — a new attachment in `robots.py` (`attach_*`) and a line in `SensorRig.Mounts`.
4. `FORCE=1 Tools/dev.sh assets`, `Tools/dev.sh tests` (`PrefabIntegrityTests` check the references and the look), the `gallery` scenario with a screenshot.

## Checklist: a level piece or furniture

1. A prefab in `Editor/Builders/LevelPrefabBuilder.cs` (doors — `DoorBuilder`, house light — `LevelLightBuilder`, spots on furniture — `PropSpotsBuilder`), a field in `LevelArt`, placement in `LevelBuilder`. Furniture: the model in `generate_models.py`, a value at the end of `PropKind`,
   `PropObject(...)` (the collider is the mesh of each part), a place in the room layout (`LevelGenerator.*Quadrant`, quadrant coordinates `Quad.P(u, v)`).
2. If it is layout data — a field in `LevelLayout`, generation in `LevelGenerator` (deterministic from `rng`), a test in `LevelGeneratorTests`.
3. Walkability — `LevelNavMeshTests`; clipping — `LevelBuilderTests.FurnitureDoesNotClip`; the look — the `floors`/`rooms` scenarios.

## Checklist: sound

1. A clip — from a CC0 recording (the recipe in `Tools/Audio/recorded.py`, `import_cc0_sounds.py`) or synthesised — a function in `Tools/Audio/generate_sounds.py` + `write(...)` in `main()`, run the script (details — `stealth-audio`).
2. A field in `SoundBank` + a line in `Editor/Builders/AudioBuilder.cs` (`BuildSoundBank`), `FORCE=1 Tools/dev.sh assets` (`AudioTests.SoundBankHasEveryClip`).
3. A one-shot sound — `Sfx.At(Sfx.Bank?.Clip, position, volume, group)` where the event is visible **on every peer** (replicated state,
   a detector pulse), or `Sfx.Ui(...)` for the own player. Following state (changes, transitions) — in `AudioDirector`, the decisions — in `AudioRules` with a test.
   A loop on an object — `AddLoop(root, clip)` in the builder (`LoopSound` takes volume and range from `Data/Config/Audio`).

## Checklist: a UI element

1. An element prefab in `Editor/Builders/UIBuilder.cs` (`BuildUiElements`) and/or a place on the screen (`BuildHud`/`InventoryScreenBuilder.BuildInventoryScreen`/`MenuBuilder.BuildMenu`).
2. A reference field in the presenter; the selection logic — in a pure class (`HudRules.cs`) with a test.
3. Layout for 1280×720, scaled by the window height (`CanvasScaler`). Check — the `ui` / `menu` scenarios with screenshots.
