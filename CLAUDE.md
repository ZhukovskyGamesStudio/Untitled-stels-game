# CLAUDE.md — USG (untitled stels game)

A co-op stealth roguelike (core-loop prototype). Design document: https://claude.ai/artifact/GdaGu25vZ1ezVUmZ8KWFap.
Overview for people, controls and the robot table — [README.md](README.md). This file holds only what every task needs;
subsystem details are in the skills (table below), the generator's design is in [Docs/HouseGenerator.md](Docs/HouseGenerator.md).

- Unity **7000.0.0a22** (Unity 7, since A112), URP Forward+, the new Input System (through `Controls`, not `Keyboard.current`).
- Network: Netcode for GameObjects 3.2, Steam transport (Steamworks.NET, AppID 480) or UnityTransport UDP 7777.
- UI: uGUI (legacy `Text`), the riveted-steel look (`MetalBuilder`), paper only for paper things (the task note, the stash board — `PaperBuilder`): colours only from `UiPalette`, fonts from `Art/Fonts` (PT Sans/Narrow/Mono, Caveat). Player text only by keys from `Resources/Strings/*.csv` (`key,ru,en`), see `stealth-ui`.
- Navmesh: com.unity.ai.navigation, baked at runtime; the `Stairs` area is for legged robots only, `Ladder` for the mule only.
- Language: every document (this file, README, skills, `Docs/`), comment and commit is English; talk to the user in the language they write in.

## Branches

Claude works in `george` and makes no branches of its own; `main` only when asked. Never commit or push to the colleague's
(Sasha's) branches; merge them into `george` when asked. How to commit — the `stealth-commit` skill.

## Skills — read before working in a subsystem

| Skill | When |
| --- | --- |
| `stealth-code` | any C# change: layers, network, naming, checklists (new robot, sensor, level piece, UI) |
| `stealth-verify` | checking: tests, asset rebuild, build, autopilot, screenshots |
| `stealth-commit` | commit, push, merge |
| `stealth-robots` | robots, sensors, perception, light for stealth, alarm, hacking, reinforcements |
| `stealth-level` | house generator, location layouts, furniture, stairs, crawlways, city, utilities |
| `stealth-house-features` | house features, tasks, doors, locks, safes, terminals, everything on E |
| `stealth-sewer-car` | hatches, basement, sewer, car, shredder and fuel, the drive between houses |
| `stealth-items` | inventory, classes, tools, crafting, the item in hand |
| `stealth-ui` | HUD, menus, texts and languages, keys, map, pings, marks |
| `stealth-styles` | visual styles, style architecture, materials, rendering |
| `human-models` | **first** for how people look: what a request needs, the order of work, the build, the checks; then the part's own skill |
| `human-body` | the figure, skin and eyes, faces, the creator's sliders, how joints bend |
| `human-clothes` | garments cut and hung as cloth, shoes, hats, their painted maps |
| `human-hair` | hairstyles, beards, brows, the hair atlases and shader |
| `stealth-humans` | people in the game: rig, takes, IK, grips, wardrobe and character creator |
| `stealth-audio` | sounds, music, voice chat |
| `stealth-net` | replication, RPC, session, reconnecting |
| `blender-modeling` | any model in `Tools/Blender` (the tools) |
| `designed-model` | create or improve a model: the pilot method (fridge, kitchen, lockers) |
| `enemy-models` | a new or remade enemy at the guards' and the nurse's quality: concept, body, bake, skeleton, takes, builder, tests |

**Write new details into your subsystem's skill**, not here. CLAUDE.md holds only what concerns every task.

## Commands

Unity will not start in batchmode while the project is open in the editor — then everything goes through its MCP bridge (port 6400).
From a Windows terminal: `Tools\dev.ps1 SEED=8 ward` (cmd.exe: `Tools\dev.cmd …`) runs `dev.sh` under Git Bash, settings before the verb.

```bash
Tools/dev.sh cycle                  # one Unity run: missing assets + tests of what changed (as tests) + development build
NOASSETS=1 NOTESTS=1 Tools/dev.sh cycle   # skip steps (NOPLAYER=1 — no build, FULL=1 — full build)
Tools/dev.sh tests                  # compile + tests of the changed assemblies and those above them; ALL=1 — all; FILTER=Stealth.Tests.HousePlanTests — only these (through the open editor when it is up)
Tools/dev.sh assets                 # build missing assets; FORCE=1 — all; REBUILD_UI=1 — UI; REBUILD=RobotGuard,Safe — these prefabs
BUILD=release Tools/dev.sh player   # player of a variant: dev | release | devship | ship (Shipping — compressed) → Builds/<variant>, see stealth-verify
PLANS="7:3,42:5" Tools/dev.sh plans # house plan pictures in Logs/plans/
SEED=8 LEVEL=5 Tools/dev.sh run gallery   # autopilot: [AUTOTEST] log + screenshots in Builds/shots/<scenario> (SEEDS=7,42 — a window per seed)
# Editor open:
python Tools/unity_mcp.py refresh_unity '{"mode":"force","scope":"all","compile":"request"}'   # compile; errors — read_console
python Tools/unity_mcp.py execute_menu_item '{"menu_path":"Stealth/Build Player/Release"}'     # build and other Stealth menu items
python Tools/comfy.py "brass key icon" --count 4 --out Logs/comfy/key.png   # pictures with the local ComfyUI (--start, --cutout, --size 256x256)
FILTER=Stealth.Tests.SpaceAudit Tools/dev.sh tests   # a report by name (open editor or not) → Logs/space_audit.txt
```

Logs: `Logs/tests.log`, `Logs/build_assets.log`, `Logs/build_player.log`, `Builds/host.log`, `Builds/client*.log`.
Autopilot scenarios — `Scripts/Dev/DevAutomation*.cs` (assembly `Stealth.Dev`); test hooks — `DevFlags` (unused in normal play).

## Layout of `Assets/_Game`

```
Scripts/<Audio|Config|Enemies|Game|Items|Level|Player|Vehicles>  components (asmdef Stealth.Game — no Netcode, no Steam)
Scripts/UI/           screens, HUD, menus (Stealth.UI — above Game: Game knows nothing of UI)     Scripts/Dev/  autopilot (Stealth.Dev)
Scripts/Core/<same folders>  pure rules and data (Stealth.Core: cannot see Game, no components, no scene — CoreBoundaryTests)
Scripts/Net/          network layer (Stealth.Net): NGO, Steam, network twins
Editor/AssetBuilder + Builders/  asset generator (Stealth.Editor)      Tests/<Core|Game|UI|Net|Project>/  tests by layer (Stealth.Tests.*)
Data/Config/          settings: Player, Run, Level, Items, Perception, Audio      Data/Config/GameConfig.asset — the settings root
Data/Styles/          visual styles and StyleKit                                  Data/  LevelArt, ItemVisuals, NetworkPrefabs, SoundBank
Prefabs/<Level|Props|Robots|Sensors|Items|Player|Vehicles|UI|Network|FX|Audio|StyleKit>   (a robot's/sensor's config sits next to its prefab)
Art/<Models|Materials|Audio|Textures|Sprites|Shaders|External>   models — FBX from Tools/Blender, sounds — from Tools/Audio, CC0 — CREDITS.md
Resources/Strings/*.csv   all texts      Scenes/Game.unity — the only scene
```

## Architecture

1. **Pure rules** — plain C# classes with no `MonoBehaviour`, network or physics (`RobotBrain`, `LevelGenerator`, `RunState`, `HousePlan`, `Furnisher`, `*Rules`, `*Math`…).
   Decisions and tests live here; time and randomness come in as parameters. They sit in `Scripts/Core` — a separate assembly `Stealth.Core` that
   does not reference Game: a rule cannot call a component, the component passes what the rule needs as a value or an interface ([Docs/AssemblyMap.md](Docs/AssemblyMap.md)).
2. **Components** — thin `MonoBehaviour`s: they tie rules to input, physics and the scene.
3. **UI presenters and sound** — `GameHUD`, `InventoryUI`, `GameMenu`, `AudioDirector`: they only show elements built beforehand in prefabs.
   Assemblies are layers: Core ← Game ← UI, Net ← Dev; a lower one cannot see a higher one (`AssemblyLayerTests`). When the game needs something from a screen —
   `UiFocus` (a menu is open) or an event the screen subscribes to (`PlayerController.LocalHit`).
4. **Network** — the `Stealth.Net` assembly, the only place with Netcode/Steam (checked by `NetworkBoundaryTests`). A game component
   has a network twin `…Net` (PlayerNet, GameManagerNet, DetectorNet…), requests go through link interfaces (`IPlayerLink`, `IGameLink`…),
   without a network — through `Offline*Link`. Player movement is owner-authoritative, everything else is the server's. Details — `stealth-net`.

Robots and sensors derive from `Detector` (`RobotController` on the navmesh, `SecurityDevice` for devices); `IIntruder`, `IHackable`,
`IRobotBody` cut the logic loose from the engine (fakes of the Core contracts in `Tests/Core/Fakes.cs`, of the network links in `Tests/Game/Fakes.cs`). Details — `stealth-robots`.

The run loop: a house (`RunPhase.Playing`) → sewer and car (`Sewer`) → the next house or `Failed`. Loot is the car's fuel, the stash is the mule's crate.
**Content loads per house** (P27, `Docs/Backlog.md`): the game is Unity 6.6 built-in content (`Data/Content`, built by `ContentBuild` before the player build); the scene is only the `Boot` loader. It opens with `Data/Content/Start.asset` (`StartRoot`: the menu and the settings' numbers, 3 MB, in one go) and loads the rest behind the splash and the loading screen, over frames: `Data/Game.asset` (`GameRoot`: session, player, network prefabs, screens), the audio director, the styles. What not every house needs is a `Loadable<T>` reference in a catalogue, not a direct one (themed furniture `LevelArt.RoomProps`, model maps `ShapeMapsContent`, hairstyles `WearItem` — held while worn); a house's list is `HouseManifest`. The scene and the player's prefabs do not reference catalogues.
Every peer builds the level itself from the shared seed (`LevelGenerator.Generate` → `ActiveLevel.Load`, only from `LevelArt` prefabs); navmesh, loot and robots — on the server only.

**Randomness only from the seed.** The run seed (`GameManager.RunSeed`) → house seeds (`LevelRandom.LevelSeed`) → a separate stream for every purpose
(`RandomChannel`) and object (`LevelRandom.Next`). `UnityEngine.Random` is banned in game code (`LevelRandomTests`). A new roll is a new
channel or stream so the others do not shift; its salt is a named constant in `Salt`, one per stream.

## Settings

Everything tuned for balance lives in ScriptableObject configs, not in code.

| Asset | What is inside |
| --- | --- |
| `Data/Config/Player` | movement, jump, step noise, gas, revive, hacking, team (map, pings) |
| `Data/Config/Run` | fuel and drive cost, penalties, alarms, reinforcements, car |
| `Data/Config/Level` | building size, room types, darkness, openings, security and roster, loot, features |
| `Data/Config/Items` | loot colours, safes, tasks, crafting |
| `Data/Config/Perception` | robots' sight, light, hearing, vibration |
| `Data/Config/Audio` | group volumes, range, music, voice chat |
| `Data/Config/Meta` | the survivors' camp (metaprogression): building thresholds, what levels unlock, reactor part ranges — [Docs/Metaprogression.md](Docs/Metaprogression.md) |
| `Prefabs/Robots|Sensors/<Prefab>Config` | each robot's and device's numbers (prefabs hold no numbers — `TuningTests`) |

- Pure rules get their settings group as a parameter (`RunSettings`, `BuildingSettings`…); without it, the code's defaults (which the tests see).
- Components read settings through `Tuning` (`Tuning.Level.Security`…).
- The builder creates configs once and **never overwrites them** (not even with `FORCE=1`); a new field in an old asset gets its default.
- Host and clients must run one build: the level is deterministic from the configs.

## Assets from code

`Editor/AssetBuilder.cs` and the builders `Editor/Builders/*Builder.cs` create materials, sprites, all prefabs, `LevelArt`, the network prefab list and the scene.
The **Stealth → Build Missing Assets** menu builds what is missing (manual edits survive), **Rebuild All Assets** (`FORCE=1`) overwrites everything;
paths never change — GUIDs and network hashes stay stable. Changed a prefab's structure in code — rebuild and commit the prefabs with the code.
The scene is not rebuilt in "missing only" mode: a new scene object appears after `FORCE=1`.
Models — `Tools/Blender/*.py` (before export `meshfix.fix_objects`; afterwards roll back the FBX files the script rewrote that you did not change:
`git diff --name-only --diff-filter=M Assets/_Game/Art/Models | grep -v -e <yours> | xargs git checkout --`; without `--diff-filter=M`
deleted files come back too, without `grep -v` — your remade models as well), sounds — CC0 recordings `python Tools/Audio/import_cc0_sounds.py` + synthesis `python Tools/Audio/generate_sounds.py` (order — `stealth-audio`), icons — `python Tools/Art/generate_icons.py`.

## Tests

Tests are split by layer assemblies: `Stealth.Tests.Core`, `.Game`, `.UI`, `.Net` (a test sits in the lowest layer it compiles in)
and `Stealth.Tests.Project` (checks of all code: no partial, assembly layers, texts in code, conventions, docs — always run). `Tools/dev.sh tests` and `cycle`
run only the tests of what changed: a changed file → its assembly → the test assemblies that reference it (directly or through others;
`Tools/test_scope.py`, from `git status`, `SINCE=<ref>` — also `git diff <ref>`). A Core change runs nearly everything, a UI change — the UI and Net tests;
a changed asset or project setting — everything; scans of all assets (`Category("Assets")`) and reports (`Category("Report")`) — only with a changed asset or by name. The whole set (`ALL=1`) takes 1–2 min. Test houses are shared (`Tests/Core/TestHouses.cs`,
room level — `Tests/Game/RoomsTestHouses.cs`): each is generated once per run, sets `Corpus`, `Offices`, `Kinds`, `First(kind, n)`; a loop of your own over seeds — only if the shared ones are too few; a house the test changes is its own `LevelGenerator.Generate`.

## Code rules (details — `stealth-code`)

- At runtime **build no objects in code** (`new GameObject` + `AddComponent`, `CreatePrimitive`, procedural textures): only `Instantiate` prefabs from fields/`LevelArt`.
- One `MonoBehaviour` — one file of the same name.
- **No partial classes**: a class does one job, a big job is several classes (`NoPartialClassTests`); a big component's parts are classes of their own, see `stealth-code`.
- Logic that can be checked without the engine goes into a pure class with a test.
- A balance number goes into a settings group (with `[Tooltip]`); constants are only geometry and what is never tuned.
- The server decides, clients show; game code has no `NetworkVariable`/`Rpc`/`NetworkManager`.
- `m_Name`, `s_Name`, public members and constants — `PascalCase`; comments and identifiers in English, player text by keys (ru + en).
- As little text on screen as possible: keys go in the hint stack, interactivity is a reticle icon.
- A bug you find — fix it and, where possible, cover it with a test.
- **Review before build** (every session, since 2026-12-22): after a change, first a review by a fresh subagent and the fixes it confirms, only then a build (`Tools/dev.sh cycle`, `player`, an asset or content rebuild). Never start a build before or beside the review: a build of code that is about to change is wasted time. A compile or a filtered test run is not a build.
- **No bad examples**: an agent copies what it sees. One way to do each thing; a rule without a check is a wish, a test pins it (`ConventionTests`: the list of old exceptions only shrinks). Skills and `Docs/` describe only the present; a stale name in them fails `DocDriftTests` (the list — `python Tools/doc_drift.py`). The debt — the "Consistency" section of `Docs/Backlog.md`.

## Hand-off points for the colleague

- Voice chat — its own stack ([Docs/VoiceChat.md](Docs/VoiceChat.md), the `stealth-audio` skill).
- Items: `ItemCatalog` (shape + colour), placement — `LootPlanner`, in the world — `WorldItem`, inventory — `PlayerInventory`.
- Metaprogression: the run's total `GameManager.RunTotal`, the end — `GameManager.Phase == RunPhase.Failed`.
- A new robot, sensor or network object — the checklists in `stealth-code`.
