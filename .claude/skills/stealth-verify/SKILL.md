---
name: stealth-verify
description: How to verify a change in the USG (untitled stels game) Unity project without the editor — EditMode tests, rebuilding generated assets, the Windows player build, autopilot scenarios with [AUTOTEST] logs and screenshots, two-instance network runs, and the usual pitfalls. Use after any code or asset change, before committing, and when asked to "check", "test", "screenshot" or "build".
---

# How to verify changes

Verification is code **and** eyes: tests + a build run with the autopilot + looking at the screenshots.
All commands run from the repository root in Git Bash. Unity must be closed (otherwise batchmode fails: the project is busy).

## 0. The quick cycle

`Tools/dev.sh cycle` — assets, tests and a development build in one Unity launch (the editor takes a minute or two to start);
if only code has changed since the last such build, the build is "scripts only" (`Builds/Dev/dev_build_stamp.txt`). Skipping steps —
`NOASSETS=1` / `NOTESTS=1` / `NOPLAYER=1`, a full build — `FULL=1`. Speed: "only code changed" is decided by the **content** of the files (`DevCycle.ContentStamp`, hashes in `Library/ContentStampHashes.txt`), not by time: the builder re-saves assets without changes; on a full build the log has `[Cycle] content changed since the last full build: …` — which files caused it (a new "jitter" of the builder — fix the order, do not put up with it). The "scripts only" build does not build content (`ContentBuild.IsComplete`). After renaming a serializable class or field — `FULL=1`: otherwise the old content with the old names stays. The separate commands below are for when you need one step.

**Model loop.** One model or material changed: `Tools/dev.sh quick` (a cycle without the tests; ~6 min with
Library/Builds on the NVMe), plus `NOASSETS=1` when no prefab has to be made anew from code (missing-only assets rebuild
none; `REBUILD=<Prefab>` when one does). Where the time goes, one material changed, full cycle: assets 128 s, tests ~310 s,
content ~85 s for dev (loose files, only changed files rewritten; an archive — release and shipping — is written whole for any change, ~400 s), player ~50 s. What makes it slow:
(1) **a hard disk** (5400 rpm) — the content archive crawls at ~0.2 MB/s with Unity idle; keep Library and
Builds on an SSD (the main checkout is `E:\Projects\Untitled-stels-game`, SATA SSD); (2) **two batch Unitys
at once** (another worktree's) — the machine has 8 threads: the same content build takes 459 s beside another Unity and
87 s alone; (3) surface sets saved all ~2000 materials every run (`SurfaceMaterial` leaves one made the same as on
disk clean — log `[Builder] surface sets: N materials unchanged`). The asset step logs each `styles:` part's time.

**The four player variants** (`BuildVariant`): `BUILD=dev|release|devship|ship Tools/dev.sh player` (without `BUILD` — Release, `DEV=1` — Development; the menu items Stealth → Build Player → … are called by the agent: `execute_menu_item` through the MCP bridge).

| Variant | Cheats (F4, ghost F5) and the Unity console | Compression | Folder |
| --- | --- | --- | --- |
| Development (`dev`, the one `cycle` builds) | yes (`BuildOptions.Development`, profiler) | none | `Builds/Dev` |
| Release (`release`) | no | none | `Builds/Release` |
| Development Shipping (`devship`) | yes | LZ4 | `Builds/DevelopmentShipping` |
| Release Shipping (`ship`) | no | LZ4 | `Builds/ReleaseShipping` |

- Cheats exist only in the development player, the editor and under the autopilot (`BuildVariants.HasCheats` = `Debug.isDebugBuild || DevFlags.AutotestCheats`, set by `-autotest`): the panel does not open, the keys F4/F5 are not read and not shown in the settings (`Controls.Offered`), a release server rejects a client's cheat (`PlayerController.OnCheatRequest`). Under `-autotest` the cheats work in any variant — scenarios run the same in release. The command-line flags (`-autotest`, `-peaceful`) are not disabled by release.
- Shipping compression: the player data is `BuildOptions.CompressWithLz4`, the content is `BuildCompression.LZ4Runtime` (fast LZ4, not LZ4HC: Unity's `BuildCompression.LZ4` is LZ4HC, 3.3 GB took ~19 min to compress); `COMPRESSION=lz4hc|none` — for comparison. The plain variants are uncompressed: fast to build. Measured: content LZ4 — 131 s (shader cache warm), 3.3 → 1.9 GB; the whole Release Shipping player ~2.1 GB against 3.6 GB for Release. The engine stamp (`Builds/ContentStamp.txt`, whether to clear the shader cache) is one for both folders: the cache is shared.
- Content — one folder per layout: `Builds/DevContent` for dev as **loose files** (`BuildVariants.LooseContent`: a changed model rewrites only its own files — 85 s and 1 MB instead of 398 s and the whole 3.5 GB archive), `Builds/ReleaseContent` for release as one uncompressed archive, `Builds/ShippingContent` for both shipping players as one LZ4 archive; give other players a release or shipping build (one file, not ~11,500). Each folder has a stamp `<folder>Done.txt` (layout, compression and `DevCycle.ContentStamp` of the files it was built from): with the same files the content is not rebuilt (`ContentBuild.Ensure`, log `[Content] up to date`); dev and release do not share content, so a release after a dev cycle builds its own archive once; `FULL=1` or `CLEANCONTENT=1` rebuild it. Building `Builds/DevContent` deletes the dev cycle's stamp (its next build is a full one). The exception is a build into a folder of its own (`PLAYERDIR=Builds/X BUILD=dev Tools/dev.sh player`, run by `PLAYERDIR=Builds/X Tools/dev.sh run …`): it rewrites `Builds/DevContent` from the files it is built from and leaves the cycle's stamp (`ContentBuild`, `SceneBuilder.PlayerDir == null`), so with the files put back the next quick cycle is "scripts only" and copies the other build's content into `Builds/Dev` (2026-12-26: a fix was first timed with another build's shaders) — after such a build of other files run the next cycle with `FULL=1`.
- `Tools/dev.sh run` runs the development player; `BUILD=release` (and so on) — the player of another variant (the check "the last cycle succeeded" is only for `Builds/Dev`).

Autopilot scenarios do not catch most of the bugs a player finds: do not count a scenario run as verification, run it only on request.

**Only whether it compiles**, without Unity (20 s for everything, beside a running editor too): `python Tools/cs_check.py [Stealth.Editor Stealth.Tests.Game …]` — the named assemblies and those under them, by the compiler settings of Unity's last run. It makes no `.meta` files and does not replace the tests.

## 1. Tests

**Which tests run:** the tests sit in one assembly per layer — `Stealth.Tests.Core`, `.Game`, `.UI`, `.Net`
(a test goes to the lowest layer it compiles in) and `Stealth.Tests.Project` (scans of the whole code: no partial classes,
assembly layers, texts in code; it always runs). `Tools/dev.sh tests` and `cycle` run only what the change asks for
(`Tools/test_scope.py`, from `git status`; `SINCE=<ref>` adds `git diff <ref>`): every touched assembly's tests and those of
the assemblies above it — Core touched runs Core, Game, UI and Net; UI touched runs UI and Net (PrefabIntegrity lives in
Net); an asset, a package or a project setting runs everything; docs and tools only the project checks. The first lines
of the output say why (`Stealth.UI: 2 file(s), …` / `tests: …`). `ALL=1` runs every test, `FILTER=` only the named ones.
A change to `Stealth.Editor` or `Stealth.Dev` runs no test of its own (no test references them): the compile is the check.
Reports and debug runs are `[Explicit("…"), Category("Report")]` (`ReportTestTests` checks the pair): Unity runs the explicit
tests of the assemblies it is given, so a run by assembly leaves the category out (`-testCategory "!Report"`, the cycle's
`Filter.categoryNames`); start a report by name — `FILTER=Stealth.Tests.SpaceAudit Tools/dev.sh tests`.
Tests that scan the built assets (every texture, material or model against its rule) are `[Test, Category("Assets")]`:
a run by assembly leaves them out too (`-testCategory "!Report;!Assets"`, `Tools/test_scope.py --format exclude`), since
code cannot change what they read; a changed asset runs everything, them included. A new test that loads all assets of a
kind belongs in the category; one that checks code against a single asset does not.

**Refactoring the generator or the architecture** (moving code, no change meant): `LayoutFingerprint` (explicit, not in the
normal run) hashes every house's `LevelLayout`, the decor `ArchitecturePlanner` lays on built houses and the built scene
(every object's path, transform and components). Run it before and
after and compare: `FILTER=Stealth.Tests.LayoutFingerprint Tools/dev.sh tests`, then diff `Logs/layout_fingerprint.txt`
`Logs/decor_fingerprint.txt` and `Logs/scene_fingerprint.txt` with the copies you kept. Same lines — same houses.
A test must take milliseconds: generating a house (`LevelGenerator.Generate`) is expensive — take the shared `TestHouses` houses
(generated once for the whole run), do not generate dozens of your own; check statistics over hundreds of seeds on the pure function
that makes the decision, not on whole houses.

**The whole suite (`ALL=1`) takes 1–2 minutes** (the timing by class and the longest tests are in `Logs/test_times.txt`, written by every `cycle`); there is
no split into slow ones. Houses for tests come only from `TestHouses`: `Make` (the same house is not generated a second time), the shared sets `Corpus`,
`Offices` (statistics of the office generator), `Kinds` (a house of each kind), `First(kind, n)` (the room level is `RoomsTestHouses`) — a set is generated at once on
8 threads. A test that needs dozens of its own houses — first think whether a shared set would do; a new test longer than 2–3 s is a reason to
rework it. With the editor open `Tools/dev.sh tests` goes through it (MCP), `BATCH=1` — batchmode all the same.

```bash
Tools/dev.sh tests
GRAPHICS=1 FILTER='Stealth.Tests.LampBakeTests;Stealth.Tests.LampBakeDoorsTests' Tools/dev.sh tests   # with the graphics card: tests that need one are skipped (Ignored) in a normal run `LampBakeTimings` times a big house's lamp shadows on the card and compares its maps with the ones its first run kept (`Logs/bake_*.bin`); `ShapeArrayTimings` times making and growing the models' maps' arrays.
```
At the bottom of the output is `tests: total=… passed=… failed=…` and the failed ones with messages; above it are the compile errors `error CS…`.
A new rule → a new test in the assembly of its layer: `Assets/_Game/Tests/Core` for a pure rule, `Tests/Game` for a component
(the fakes of the network links are `Tests/Game/Fakes.cs`, of the Core contracts — `Tests/Core/Fakes.cs`; the level art and the player prefab come from `TestAssets`), `Tests/UI`, `Tests/Net`; the check of all code by files is `Tests/Project`. `PrefabIntegrityTests` check that prefabs have no empty references and no Missing Script.

## 2. Assets (if prefabs, materials, UI, the scene or their builder changed)

```bash
FORCE=1 Tools/dev.sh assets   # everything from code anew
Tools/dev.sh assets           # only the missing
```
Success is the line `[Builder] Assets built`. Afterwards — `Tools/dev.sh tests` again.

A forced rebuild gives every object inside an asset a new random file id, so git lists hundreds of files. What really
changed: `python Tools/asset_drift.py` (assets that differ in content, with their lines); `--revert-ids` checks out the
id-only ones. The committed assets equal a forced rebuild: after `FORCE=1` the tool should list only what your
builder change meant to change — anything else is a builder that gives a different result when its asset already exists
(Print kept a tint, the web copied before it was set, the clouds' blend), fix the builder. "Build missing" never touches
an existing asset: a builder change to one needs `FORCE=1` (or `REBUILD=<prefab>`) and its assets committed with it.

## 3. Build and autopilot

```bash
BUILD=release Tools/dev.sh player            # → [Builder] Player build: Succeeded, Release … → Builds/Release/USG.exe
SEED=42 Tools/dev.sh run ui                  # one host
Tools/dev.sh run full 1                      # host + a client over the network (UDP)
SEED=8 LEVEL=5 Tools/dev.sh run gallery      # all robots; HOSTILE=1 — with a reaction check; KINDS=Guard,Drone — selectively
```
Variables: `SEED`, `LEVEL`, `PEACEFUL=1`, `HOSTILE=1`, `KINDS`, `RESW`/`RESH` (resolution).
A build for measurements: `GFXJOBS=off|split|native|legacy` (by default the player uses native graphics jobs on DX11; the builder then restores them), `GFXAPI=d3d12` (launch with `-force-d3d12`), `IL2CPP=1`.
Runs go **without sound and behind other windows** (they do not take focus — the user works in parallel): `Tools/launch_quiet.py`
+ `DevWindow`. `SOUND=1` — with sound, `FRONT=1` — an ordinary window. Turn sound on only if you really listen to it.
The output: the lines `[AUTOTEST <scenario>]` with measurements, a summary of exceptions from the logs, a list of screenshots in `Builds/shots/<scenario>/`.

Which scenario to watch:
| Change | Scenarios |
| --- | --- |
| movement, camera | `move` |
| HUD, inventory, the stash at the hatch, hints | `ui` (log `stash:`), `menu` |
| sound | `ui` (log `audio: music …, one-shots …`); by ear — only by hand in the build |
| building, stairs, crawl spaces, doors | `floors`, `rooms`, `vent`, `perf` |
| frame cost on the card, what an alarm costs | `geometry` (each kind of thing in sight switched off in turn), `passes` (each full-screen pass and part of the surface shader), `seen` (what ends with no pixel on screen, what has tiny triangles, the surfaces' shader: the most a cut there could save), `steps` (each step of the reflections, the moon's shadows of still things), `trials` (changes that show: timed and shot beside the picture as it is), `alarm`; trust the on/off pairs, not whole-frame totals between two runs |
| what steel and gloss mirror | `steel` (log: which rooms hold a reflection picture, its light level by level beside the camera's own six views; shots with the screen's reflections, the pictures, neither) |
| how the robots look in a lit room | `botlooks` (+`BOTS=Guard,Drone`, `KINDS=Lobby`; each with and without the screen's reflections and its room's) |
| robots and sensors | `gallery` (+`HOSTILE=1`), `hack`, `radio`, `lasers` |
| hit and fall, the sweeper, the seismic, the workers' load | `newbots` |
| look and materials | `look` (comparison of variants; `RESW=1600 RESH=900` for large frames) |
| light, shadows, light leaks | `darkbox` (log `inside max … → BLACK`, by lamp groups), `leaks`, `rooms` (log `light in <room>`: which lamps light the player and what blocks them) |
| how fast they notice (sight, hearing, warning, voice) | `detect` (log: time to "Detected", warning length, voice phrases; screenshots of the gauge) |
| network, the shared cycle, the stash over the network | `full 1` (the client has `stash: in -> …; back -> …`), `coop 1` |

## 4. Look at the screenshots

Open the PNG (Read) and check with your eyes: the element is in place, the text is not cut off, no pink materials, the robot is visible and distinct,
the hint matches the situation. Compare the numbers from `[AUTOTEST]` with the expectation (for example `climb: … reached=True`).

## Pitfalls

- No `tests.xml` / `Scripts have compiler errors` — read `error CS` in the output or `Logs/tests.log`.
- **A broken shader does not stop the build**: the player is built, `cycle` exits with 0, but the house is drawn with a broken shader (walls without finish, furniture black). The error is only a line `Shader error in '…'` in `Logs/cycle.log` (not in `Logs/build_player.log` — that is from a release build); `cycle` **fails** on it and erases the build stamp (the next cycle builds everything anew: a "code only" build does not compile shaders and will not show the error), and `ShaderCompileTests` compiles every pass of its shaders under D3D with three sets of keys (no keys; lamps; the Forward+ set the game draws with — without it the preprocessor strips the lamp loop and its own lighting). `run` refuses to start the player after a failed cycle (`Builds/last_cycle.txt`; `STALE=1` — start anyway) and beside another `USG.exe` (`ALONGSIDE=1`). After changing a `.shader`/`.hlsl` — `FILTER=ShaderCompileTests Tools/dev.sh tests`. Compare the first frame of a scenario with the previous run: a different look "as now" means the build is broken, not that a result was found.
- **The autopilot plays with the default settings** (`DevFlags.DefaultSettings`: `GameSettings` neither reads nor writes PlayerPrefs) — otherwise texture size, antialiasing and field of view would be taken from the developer's game, and the frames of one scenario would differ from day to day.
- **Comparing variants (`look`)**: the first variant is shot once more at the end (`…_again`) — the difference between its two frames is the run's noise, anything smaller is not a finding; the room probes are reshot under each variant; a variant that changes the grade copies the profile together with the components (a copy of one profile shares components with the game — the changes stayed on all the following variants).
- How long it takes: `run look` — about 35 s, `cycle` without tests — 2 min (code only) or ~6 min (assets/shaders changed: a full build), all the tests — ~7 min.
- Unity MCP may not connect (the editor is open on another project) — use the batchmode commands above.
- A scenario hangs — `run` has no timeout; run it as `timeout 300 Tools/dev.sh run …`.
- A screenshot "in the wrong place" is not always a game bug: first check where the autopilot put the camera (`DevAutomation*.cs`).
- Furniture/windows: after changing the layout run the tests — `FurnitureDoesNotClip` writes the pairs "what x into what" with coordinates.
- Steam cannot be checked on one account: for network checks — local UDP (`run … 1`).
- **Measurements like the player's** (`Tools/dev.sh run`): the autopilot plays with the default settings (texture size Half) and without Steam — the player's long frames may not repeat. `MYSETTINGS=1` — with your own saved settings (writes nothing), `SMOOTHING=DlssBalanced` — with this smoothing (the enum's name; the log must say `[Picture] upscaler …`, else it ran as TAA; do not write it into the registry: what the Claude app writes there the game does not see), `STEAM=1` — with Steam, `FULLSCREEN=1` — full screen, `RESW/RESH` — resolution, `SHADOWBUDGET=20` — the lamp shadow budget, `SHAPESKIP=1` — the model map arrays one level lower. Scenarios: `bench` (standing and turning, light and probes on/off), `lamps` (frames of corridors and large rooms — what the shadow budget turns off), `texmem` (what lies in texture memory). A development build played by hand writes lines `[Perf]` into `Player.log` itself while it has the focus (`-noperflog` — without them, `-perfunfocused` — behind other windows too): `spike` a long frame, and once a minute `minute` the spread, `cpu` what the main thread worked without its waits and without this reading, by place, `house`, `phases` and `top` — on what (main thread only). A spike names the frame methods that took it (each component's `<Class>.Update` marker; the measuring build makes every marker at start, so a robot's first frame is named too). Regular frames of 120–150 ms about every 5 s are video memory overflow, not rendering: look at `gfx memory peak` in the `[Perf] minute` line.
- **Built-in content:** the player build first builds the content (`ContentBuild` → the variant's content folder, see the line on content above; the menu item Stealth → Build Content) and puts it into StreamingAssets (a full player build empties the player's old content first; a player build that had to build content is never scripts-only); the scenario `content` checks the chain in the player (find the catalog, load, release). If batch Unity does not exit after a successful build (the log ended, the process is alive) — it is a hang on exit: the build is ready, the process can be killed.
- **Shader variants a build compiles:** `ShaderVariantFilter` (an `IPreprocessShaders`, after URP's own stripping) drops what `ShaderVariantRules` says no frame can ask for: the two fog curves the game never sets (`FOG_LINEAR`, `FOG_EXP`) from every shader, and from the game's own shaders (`Stealth/…`) the variants without fog, where the pass has the same variant with fog — together three of every four variants of a lit pass (2026-12-25, fragment: Stealth/Surface 192 → 48, Stealth/Lit 96 → 24, Stealth/Skin 384 → 96). **So the fog is never switched off in anything that runs in the player** — not `RenderSettings.fog = false`, not a second scene with its own render settings: a scenario that wants clear air calls `ClearAir()` / `RestoreAir()` of `DevScenarioSet` (`DevFlags.ClearAir`: the same fog at no density, the same picture). A dropped variant the game does ask for is no error anywhere: the player draws with the nearest one it has (here: the same shader with the fog on) — so a rule goes in only with a test of what it rests on (`ShaderVariantRulesTests`), and what the lights, cameras and materials of a frame decide stays in every combination. What a build saw and kept: `Logs/shader_variants.txt` (counts for every pass, each variant's keywords for the game's own shaders); `KEEPVARIANTS=1` drops nothing. `ShaderVariantRules.Version` and that switch are in the content's stamps: change the version with the rules, and the next build is a clean content build (every shader through the filter again; compiled variants still come from the shader compiler's cache). Which variants a run asks for: `TRACESHADERS=<full Windows path> Tools/dev.sh run <scenario>` (one window) writes a trace when the player quits; a traced line of a `Stealth/` lit shader with no `FOG_EXP2` is a frame drawn with the fog off. Missing from the list and asked for all the same (2026-12-25): only the off variants of `_SCREEN_SPACE_REFLECTION` and `_WRITE_SMOOTHNESS`, dropped by URP itself. The slowest variants (the surface shader's with soft widening shadows, cookies and SSAO, 14.5 min each) are ones the game draws: fewer variants do not shorten them.
- **Unity hangs on exit** (caught with cdb): after the work one thread spins in the allocator's exit hook (`_mi_auto_process_done` → `_mi_page_free_collect`) — forever, ¾ of a core. `taskkill` does not take it ("no instance": the process is already exiting); `Tools/kill_stuck_unity.ps1 <pid>` removes it (terminates its thread). A few of them — and the timings of the stands and the build lie. The protection: every batch method ends with `BatchExit.Quit(code)` (`TerminateProcess` before the hook; not `EditorApplication.Exit`), `Tools/dev.sh` (`unity_watched`) removes the stuck thread itself 2 min after the result line. Before measuring — `Get-Process Unity`: there must be no extras.
- **Loading per house:** the scenario `houses` — four houses in a row through the cheat (hospital, workshop, apartment block, office): after each — how many kinds of themed furniture stay loaded, the model map slots and memory; the log has `[Content] N kinds … let go`. The scene is only a loader (`Boot`): the screens, session, player and network prefabs come from `Data/Game.asset`, loaded behind the splash and the loading screen. How the start went is in `Player.log`: `[Boot] the loading screen in … s` and `[Boot] the whole game loaded in … s (… files, … known at the start), ready after … s; longest frame … ms (in what)`; measure it cold too (after a restart of the computer or a fresh build: the first read of the files is ten times slower).
