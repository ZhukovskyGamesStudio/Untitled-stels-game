# Assembly map and split plan

Status: analysis only, nothing moved yet (2026-12-09). Re-run the numbers with
`python Tools/asmdef_map.py --layers --types --json Logs/asmdef_map.json`.

## Today

| asmdef | Holds | References |
| --- | --- | --- |
| `Stealth.Game` (`Scripts/`) | **the whole game**: Audio, Config, Enemies, Game, Items, Level, Player, UI, Vehicles (~500 files, ~95k lines) | Navigation, InputSystem, uGUI, URP |
| `Stealth.Net` (`Scripts/Net/`) | NGO twins, Steam, session backend (14 files) | Game, Netcode, Transport, Steamworks |
| `Stealth.Editor` | asset builder, content build (~26k lines) | everything, incl. TestRunner |
| `Stealth.Tests.EditMode` | tests (~28k lines) | Game, Net, Netcode |

The one boundary the compiler enforces is "no Netcode/Steam in game code". Everything else
(pure rules vs components vs UI) is a convention, and any edit recompiles all of `Stealth.Game`
plus the three assemblies above it.

## How it was measured

`Tools/asmdef_map.py` parses `Assets/_Game/Scripts` with regexes, not Roslyn. It strips comments
and strings, collects the declared types, and counts an identifier as a type use unless it is a
member access (`PropKind.Cage`), a declared name (`string Storage`), an assignment target, or a
method call that shares a type's name. Nested types count only as `Outer.Inner`. It is accurate
enough to rank edges. Check any single edge by eye before you act on it.

Each type gets one of three kinds:
- **unity**: derives (transitively) from MonoBehaviour, ScriptableObject and the like;
- **scene**: no such base, but touches the scene (GetComponent, Instantiate, Physics, Time, Resources…);
- **pure**: neither.

## Finding 1: the folders are domains, not layers, and they form one cycle

All nine game folders are one strongly connected group. Distinct types used, row → column:

```
             Audio Config Enemie   Game  Items  Level    Net Player     UI Vehicl
  Audio          .      3      6      5      .     13      .      9      2      .
  Config         .      .      8      6      8     10      .     11      .      2
  Enemies        6     14      .     12      3     34      .      8      .      1
  Game           9      5     11      .     21     98      .     17      5     12
  Items          3      1      .      7      .     25      .      3      2      .
  Level          3     20     11     18     18      .      .     12      3      4
  Net            2      .      4     24      2      4      .      8      .      5
  Player         7      1      8     26     14     35      .      .      5      6
  UI             8      1      4     26      7     25      .     31      .     12
  Vehicles       3      1      .      7      7      6      .      6      2      .
```

The cycles run through a few hub types that every domain uses:

| Hub | Kind | Used by (files) |
| --- | --- | --- |
| `ActiveLevel` (Level) | static state of the built house | Game 53, Enemies 8, UI 3, … |
| `PlayerController` (Player) | MonoBehaviour | Game 34, Level 28, Enemies 19, UI 14 |
| `GameManager` (Game) | MonoBehaviour | UI 14, Player 12, Vehicles 8, Enemies 7, Level 6 |
| `Detector` / `RobotController` (Enemies) | MonoBehaviour | Game 19+14, Player 8+5, Level 6 |
| `Session`, `World`, `Loc`, `DevFlags` (Game) | statics | everywhere |
| `Tuning` (Config) | static over the config assets | Game 18, Level 15, Player 10, Enemies 7 |
| `Storage`, `WorldItem`, `ItemCatalog` (Items) | MonoBehaviour / pure | Level 31, Game 17+16 |

**Conclusion:** one assembly per folder (`Stealth.Level`, `Stealth.Enemies`, …) is not worth it.
It would need an interface for every hub and for ~100 cross-domain component types, and the
domains really are one game. Keep them as namespaces inside one assembly.

## Finding 2: a layer split is cheap

Most of the code that matters already obeys the three layers from `stealth-code`. It only leaks
through a handful of members that sit in the wrong file.

### Core (pure rules and data)

There are 549 types that are not Unity objects, about 47k lines.

| | Types | Lines |
| --- | --- | --- |
| Clean today: name no Unity type, even transitively | 414 | ~14k |
| After the four cuts below | 488 | **~38k** |
| Unity types (stay in Game) | 207 | ~40k |

Why only 14k today: a few pure types name one component member each, and every pure type
that uses them drops out too. Biggest casualties: `PlanGenerator` (5.2k lines), `Furnisher`
(4.4k), `LevelGenerator`, `ArchitecturePlanner`, `HouseFeatures`, `LevelLayout`, `HousePlan`,
`ItemCatalog`, `LootPlanner`, `RunState`, `Cargo`.

**Core cuts.** Each is one member moved to a pure type, or a type moved out of a component's file:

| # | Leak | Fix | Frees |
| --- | --- | --- | --- |
| C1 | `LevelBuilder.Rectangles / LightSpots / WindowSpots / WindowCuts / StairBands / Wall / KeepsMoving` are static geometry inside the MonoBehaviour-facing builder. `LightMood`, `RoomLighting` and `ActiveLevel` live in `LevelBuilder.cs`. | Move the static geometry to a pure `LevelGeometry`. Give `LightMood` and `RoomLighting` their own files. | Furnisher, ArchitecturePlanner, HouseFeatures, VentPlan, DangerZones → LevelLayout → PlanGenerator, HousePlan, LevelGenerator: **~20k lines** |
| C2 | `Storage.Follows` (string helper on the component), used by `StorageMath` | Move it into `StorageMath` | ItemCatalog → LootPlanner, MetaRules, TeamStash, … |
| C3 | `StashCart.Cell`, `StashCart.Place` used by `Cargo`, `PackWrap`, `CarShelves` | Move them to a pure `CartGrid` | the car bed rules |
| C4 | `RoomLight.TallCone` (const on the component) used by `RoomLighting` | Move it to `RoomLighting` | RoomLighting, PanelLights |
| C5 | `PlayerInputState` declared in `PlayerMotor.cs` | Give it its own file | DevFlags → BuildVariants → Controls, Upscalers, GasView |
| C6 | `KeyCapView.WheelCode` used by `HudRules` | Move it to `KeyBinding` | HintRules, HudRules |
| C7 | `StorageBotAnimator.CalledLayer / XrayLayer` used by `StorageBotRules` | Move the consts to the rules | StorageBotRules |
| C8 | `PropSpots` / `SpotPose` used by `PropDressing` | Split the pure spot data from the component | PropDressing |
| C9 | Plain types declared inside component files: `UseKind` (Interactable.cs), `SoundMaterial` (SoundBlocker.cs), `InventoryEntry` (PlayerInventory.cs), `GameSound` (SoundBank.cs), `DoorSound` (AutoDoor.cs), `BatteryRules` (BatteryGauge.cs), `LightMath` (RoomLight.cs), `Style*` structs (VisualStyle.cs, StyleKit.cs), `AudioMix` / `VoiceSettings` (AudioConfig.cs), `CityMesh` (LevelArt.cs), `Arrival` (Scripts/Game/Manager/GameArrival.cs) | One file each | needed for C1–C8 to compile, mechanical |

The cuts are simulated in `report_types`. C1–C3 move Core from ~14k to ~38k lines. What stays out
after them belongs in Game anyway: `LevelBuilder`, `VisualStyles`, `ShadowCache`, `Perception`,
`RoomCulling`, `MarkedThings`, `VoiceHub`, `PropBatches`, `Tuning`, `Sfx` (a facade over `AudioDirector`).

`Loc`, `Session.ServerTime`-style statics and `Resources` are not scene objects. Core keeps a
normal UnityEngine reference (rules use `Vector3`, `Mathf`, `Rect`), so `noEngineReferences`
is not an option. A test bans scene APIs in Core instead (see Rules).

### UI on top

Lower layers name UI components in only ~10 places:

| From | Uses | Fix |
| --- | --- | --- |
| `PlayerController` (×8), `Car` (×2) | `GameMenu.IsOpen`, `CheatPanel.IsOpen` | a static `UiFocus.MenuOpen` in Game, set by the menus |
| `PlayerController` | `GameHUD.Instance.FlashHit` | an event or `IHudLink` that the HUD registers |
| `SewerLocation` | `RouteSignView`, `CampBoardView` | they are world-space level props: move them to Level |
| `AudioDirector`, `CampChief` | `Ui.Show/Set` helpers, `StudioSplash` | `Ui` helpers go to Game; the splash calls audio, not the other way |
| `DevAutomation*` | `GameHUD`, `GameMenu`, `CheatPanel`, `StashBoard` | goes to `Stealth.Dev` (below) |

### Dev on top

`Game/DevAutomation*.cs` is 42 files and ~6.3k lines of autopilot that the game never calls
(only `DevFlags` mentions it). It goes into its own assembly that references everything. It stays
on the network prefab: a script reference is a GUID, not an assembly name.

## Target

```
Stealth.Editor ─┬─────────────────────────────────────────────┐
Stealth.Tests ──┤                                             │
                ├─ Stealth.Dev   (autopilot, ~6k)             │
                ├─ Stealth.Net   (NGO, Steam: as today)       │
                ├─ Stealth.UI    (HUD, menus, map, ~8k)       │
                │        │                                    │
                └────────┴──── Stealth.Game (components, Config assets, Tuning, hubs, ~45k)
                                     │
                               Stealth.Core (rules, data, settings groups, enums,
                                             link interfaces, ~38k)
```

- **Core** references only UnityEngine, plus the packages its pure types need (none expected).
  Namespaces stay as they are (`Stealth.Level.Furnisher` keeps its name), so no `using` lines change.
- **Game** = today's `Stealth.Game` minus Core, UI and Dev.
- **Net** references Core and Game. The link interfaces (`IPlayerLink`, `IGameLink`, …) can go
  down to Core once their signatures name no components; today `IPlayerLink` names `Detector`.
- **Tests** can later split into `Tests.Core` (rules, compile against Core only) and `Tests.Game`.

### Compile time

Today any edit recompiles ~95k lines of game code plus ~54k of Editor and Tests. After the
split, editing a component or the UI skips Core (~38k), and editing UI skips Game as well.
Editor and Tests still recompile. The gain is real but moderate. The main gain is that the
compiler enforces the layers.

## Rules once split

- Core must not declare a Unity-object type, and must not call scene APIs (GetComponent,
  Find*, Instantiate, Physics, Time, Camera). A test in the spirit of `NetworkBoundaryTests`
  checks this, with an allow-list (`Loc` loading through `Resources`).
- Game must not reference UI or Dev. The asmdef graph enforces this.
- A new rule or data type goes to Core. If it needs a component, the component passes it in
  as a value or behind an interface.

## Order of work

1. Core cuts C9 and then C1–C8. These are code moves inside one assembly, safe at every step:
   tests must stay green after each. **Done (2026-12-09).** Where things went: `LevelGeometry`
   (the static geometry; `KeepsMoving` stayed in the builder, it reads renderers), `CartGrid`,
   `StorageMath.Follows`, `RoomLighting.AtriumCone`, `KeyBinding.WheelCode`,
   `StorageBotRules.XrayLayer / CalledLayer`, `SpotSet` (the spots as data; `PropDressing.Plan`
   takes it, `PropSpots.Set` makes it). C9 split ~50 plain types out of component files, as
   `Tools/asmdef_map.py --mixed` lists them. Measured after: type-level Core 495 types,
   ~38.6k lines. The mixed files left with a component are the Net twins' message structs and
   `UiElements.cs` (`Ui` goes to Game, not Core).
2. Create `Stealth.Core` and move the clean files. Use `Tools/asmdef_map.py --layers` to list
   what is clean and what still blocks, and `--mixed` for files that hold Core and non-Core
   types side by side (pure rules next to a non-Core rule, such as `HintRules` in `HudRules.cs`).
   **Done (2026-12-09).** `Scripts/Core/<domain>/` holds 215 files (~41k lines of code), the same
   namespaces as before; `Stealth.Core` references nothing but the engine, and Game, Net, Editor
   and Tests reference it. It compiled on the first try: the regex map had found every edge.
   Kept in Game on purpose (they act on the scene, the frame or the app): `Session`, `World`,
   `NavBake`, `FrameBudget`, `FrameEvents`, `PerfProfile`, `GameContent`, `MetaSave`,
   `MaterialGloss`, `LookTarget`, `PlayerPaint` (split from the pure `PlayerLooks`), `ChoiceList`,
   `Ui`, `DevWindow`, `VoiceHub`. `CoreBoundaryTests` keep it so: no Unity objects, no package
   references, no scene calls (`Loc` may load its tables from `Resources`).
3. UI cuts, then `Stealth.UI`. **Done (2026-12-09).** `UiFocus` (`PauseMenu`, `CheatPanel`, `Splash`) in
   Game, written by the screens; `PlayerController.LocalHit`, an event the HUD subscribes to; the
   sewer's sign and camp board stay in UI, `SewerLocation` holds them as `MonoBehaviour` fields
   (it only puts and switches them; `SewerRoute` in UI fills the sign). `CampChief` sets its mark
   active itself.
4. `Stealth.Dev`. **Done with step 3**: the autopilot used the HUD and the menus, so it had to
   leave Game together with UI. `Scripts/Dev`, namespace still `Stealth.Game`. `AssemblyLayerTests`
   keep Game from naming UI, Net or Dev, UI from Net or Dev, Net from UI or Dev.
5. Update the boundary tests, the `stealth-code` skill and `CLAUDE.md` (structure, layers).

Risks checked: no `[SerializeReference]` (that stores assembly names), no `Type.GetType` by
string, scripts on prefabs are referenced by GUID. `m_EditorClassIdentifier` in two assets
still says `Assembly-CSharp`; it is editor-only and already stale.
