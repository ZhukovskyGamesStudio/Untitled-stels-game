---
name: stealth-ui
description: "USG interface: the riveted-steel look with paper for paper things (UiPalette, fonts, metal and paper sprites, the MetalBuilder and PaperBuilder builders, screen resolutions, UiSheet), texts only by keys (Loc, Resources/Strings/*.csv, LocText), a HUD almost without text (the reticle ReticleRules, the key stack HintRules, the gauges and the conditions row StatusRules, the quick slots and the body slots), controls Controls/GameAction, the camera terminal, the F4 cheat panel (tabs: cheats, locations, items, car), the map/pings/marks (ExplorationMap, MapSketch, MapView, PingBoard, MarkedXray), the house clock and titles, hack slots, world-space text, the studio splash. Use before changing the HUD, menus, texts, icons, keys or the map."
---

# stealth-ui

Details of the subsystem, moved out of CLAUDE.md. General code rules are in the `stealth-code` skill, verification is in `stealth-verify`.

## The look of the interface: steel, and paper for paper things

The HUD and the backpack are worn riveted steel (the user's reference of 2026-12-18): dark plates with rivets (`UiPalette.Steel`),
recessed wells, bevelled item slots, gauges of lit segments, etched off-white text (`Etch`, `EtchSoft`, `EtchFaint`), amber for fuel and
what to mind (`Amber`), a blueprint's cyan for the body (`Glow` on `Blueprint`), red for danger and traumas (`Alert`), green for ready
(`Ready`); a player's name on steel is `EtchOf(team)`, the house clock's plate reddens by `HeatSteel(heat)`. The sprites are painted by
`python Tools/Art/generate_metal_ui.py` → `Art/Sprites/UI/Metal`: each piece is a height map (frames raised and chamfered, panels sunk,
bolts domed) under layers of material (painted gunmetal worn bare on the edges, grime and rust in the crevices, leather, canvas), lit from
the top left; drawn at `RES` (3) sprite pixels a UI unit and imported at 100 × `MetalBuilder.Res` pixels per unit, so sizes and the
9-slice borders (its `BORDERS`, in UI units) stay as they were while the sprites are sharp on big screens. The pieces: `plate`,
`plate_light`, `well`, `slot`, `pocket` (one cell of an item grid), `bar` / `bar_off` (a lit segment / an empty one's rim), `keycap`,
`button`, `button_hot`, `tab`, `grid`, `body`, `warn`, `plus`, `screw`, `lamp`/`lamp_glow` (the zone bulb), and, from `python Tools/Art/generate_bag_ui.py` (real cloth: the
game's own scans), `bag` and `pouch` (the open backpack and belt bag seen from above, at the inventory's exact size: nothing stretches) and
`bag_cell` (a cell of their lining: threads, not pressed steel). The bricks are `Editor/Builders/MetalBuilder.cs`: `Plate`, `Well`, `SlotFrame`, `Pocket`, `KeyCapFace`, `ButtonFace`,
`TabFace`, `Etched` (text on steel with a dark drop), `Caption`, `Rule` (a seam between rows), `Badge` (a stencil with a rim: the steel
rubber stamp), `MetalBar`, `Segments` (a gauge: each segment has a rim in the gauge's colour, unlit ones are `SegmentOff`, so an empty
gauge still reads), `Blueprint` + `WarnMark` (the body panel), `BagFrame`/`PouchFrame`/`BagCell`, `Slip` (a well under a text a presenter shows and hides).
`UiLookTests.TextOnSteelReads` and `TheBlueprintMapReads` hold the contrast. Everything on screen is steel: the menus (main, pause,
settings and its pages, the keys list, the look page, the cheat panel) and the HUD's screens (the start, camp-pick and upgrade
screens, the drive report, the safe, the terminals' hack list, the bench, the key hints) are plates (`MetalBuilder.Sheet`/`Plate`),
the shared controls (`UiElements.Button`, `Slider`, `Toggle`, `Dropdown`, `InputField`) steel with `MetalBuilder.ControlColors`. The
map (`MapView`: the big map, the tablet, the map terminals) is a blueprint: white walls and bright marks on `Blueprint`, rooms
`BlueprintFloor`. Paper stays only for paper things: the house's task note, the chief's errand, the stash board, the route sheet and
notices in the world.

The paper look is office paper: printed forms on warm off-white paper (`UiPalette.Paper`), stickers with handwritten text,
tape, a clip, a red stamp, highlighter markers. The user picked it out of a hundred directions (No. 53 "Bureaucratic form" +
No. 54 "Office cooler and stickers", `Logs/comfy/ui100`).

- **Colours only from `UiPalette`** (`Scripts/Core/UI/UiPalette.cs`): paper (`Paper`, `PaperShade`, `PaperDim` for the world, the copies `CarbonPink/Yellow`,
  the menu desk `Desk`), ink (`Ink`, `InkSoft`, `InkFaint`, the rules `Rule`), the stamp `Stamp`, the pen `Pen`, `Good`/`Warn`, the stickers `Note*`,
  the markers `Mark*`; over 3D there is `OnWorld` with an ink outline (`Rim`), `Danger`/`Caution`/`Exit`. A player's name on paper is `InkOf(team)`
  (team colours are bright and do not read on paper). `UiLookTests` holds the text contrast (WCAG) on every paper.
  Do not add new `new Color(...)` in presenters.
- **Fonts** (`Art/Fonts`, OFL, `CREDITS.md`): `Face.Sans` is the form text, `Bold` is headings and buttons, `Caps` (PT Sans Narrow Bold) is
  capital captions and stamps, `Mono` (PT Mono) is whatever is "typed in": numbers, timers, keys, `Hand` (Caveat) is the handwriting on stickers.
  All have PT Mono as the fallback font (the arrows ←↑→↓ exist only in it); ★ ✓ ■ are in none of them — do not use them (a test checks all the characters of the string tables).
- **Sprites** — `python Tools/Art/generate_paper_ui.py` (ComfyUI's Python: needs Pillow) → `Art/Sprites/UI/Paper`: `card` (the HUD card with a shadow
  inside — one Image, a presenter can hide and tint it), `paper` + `shadow` (menu sheets), `sticky`, `tape`, `clip`, `stamp_frame`/`stamp_ink`,
  `box`, `button`, `checkbox`/`tick`/`cross`, `highlight`, `keycap`, `pin`, `sticker`, `graph`/`lines` (tiles), `dial_face`/`dial_knob`/`pointer`.
  The icons in `Art/Sprites/Icons` stay "white with a dark outline": on paper they look like an ink drawing, `Image.color` tints the fill.
- **The builder** — the bricks are in `Editor/Builders/PaperBuilder.cs`: `Ink` (text on paper), `WorldTxt` (over the world), `Card`, `Sheet` (a sheet with a shadow —
  children lie on the paper), `Note`/`NoteBack`, `Tape`, `Clip`, `RuleLine`, `Caption`, `Stamp`, `FormBox`, `PaperBar` (a bar — a form box +
  a marker), `Slip` (a slip under a text that a presenter hides and shows: a sibling before it + `UiBacking`, with `fit` — by the width of the words).
  Do not hang an image on a node that has shadow children: a child is drawn over its parent.
- **Screen resolutions**: `CanvasScaler` is `ScaleWithScreenSize` 1280×720, mode **Expand**: the 1280×720 layout is always fully visible
  (scaled by the tighter side), the extra room is at the edges, where the corner panels are pinned; nothing is cropped at 4:3 and 16:10. The central windows
  are no larger than 1280×720 (the map is 940×660). Anchoring to a world point goes through `Canvas.rect.size`; cards at the feet use `UiMath.KeepOnScreen`.
- **Look without the game** — `Editor/UiSheet.cs`: the menu Stealth → UI Sheet, or batchmode with graphics
  (`Unity.exe -batchmode -projectPath . -executeMethod Stealth.EditorTools.UiSheet.RenderBatch`) → `Logs/ui/<frame>_<w>x<h>.png`:
  the HUD in the game and on a light background, the terminal, the map, big moments, results, the safe, lamps, the start, the backpack, the menu, pause, settings, cheats, styles,
  inscriptions in the world — at 1280×720, 1024×768, 2560×1080, 1920×1080, over old game screenshots (there may be an old HUD under them).

## Texts, languages and the HUD

### Texts, languages and the HUD

**Texts only by key.** `Loc` (`Scripts/Core/Game/Loc.cs`, namespace `Stealth`) reads all `Resources/Strings/*.csv` (UTF-8, `key,ru,en`, quotes per RFC 4180,
`\n` is a line break, lines with `#` are section headings; a key lives in exactly one file). `Loc.T(key)`, `Loc.F(key, args)`, `Loc.Plural(key, n)` (`key.one/few/many`); the text of another key can be inserted into a string — `{=key}` (the raccoon's name: `{=name.raccoon}`, `{=name.raccoon.gen}`, `{=name.raccoon.dat}` — the name changes in one place, `RaccoonTests` checks that the inserted keys exist);
no translation — Russian, no key — the key itself. The language is a player setting (pause → Settings, PlayerPrefs `stealth.lang`), by default it is the system language;
`Loc.Version`/`Loc.Changed` are for caches. Captions in prefabs are `L("key")` in the builder → the `LocText` component. Text that travels over the network (banners)
travels as a key: `Loc.Pack(key, args)` (an argument `@key` is a key too), every peer does `Loc.Unpack` in its own language. `LocalizationTests`: all strings have ru and en,
the same `{n}`, the keys from the code are in the tables, no Cyrillic is left in the code (except `[Tooltip]`, comments, `DevAutomation*`, lines with `// loc-ok`).

**A HUD almost without text** (`GameHUD`, decisions are in `HudRules.cs`; `GameHUD` holds the prefab references and the frame order, the display is done by its parts in `Scripts/UI/Hud`, by screen zone: `HudPrompts` the reticle and prompts, `HudOverlays` everything over the view (among it the ailment veil — `GameHUD.AilmentVignette` by `UiMath.AilmentVeil`: a pale throb while deaf from a shriek, a slow pink haze under the nurse's drug, a dark red beat while a hard landing still slows the walk, `PlayerLoadout.Limp`; the user 2026-12-18), `HudLoadingFade`, `HudDetection` the arcs and marks of robots (the arcs are thin mesh arcs close round the crosshair, `ArcShape` — crisp at any resolution, feathered edges and fading ends; each glides after its robot and fades in and out, the user 2026-12-18: the old picture arcs were big and jagged), `HudStatus` the card at bottom left and the hack slots, `HudHouseCard` the column at top left, `HudClock`, `HudMaps`, `HudCallouts`, `HudTeam`, `HudDriveReport`; a new prefab field goes in `GameHUD`, its display goes in a part): the reticle is a dot or an icon of what E will do with the thing **the reticle looks at**
(`Aim`, `PlayerController.View`: the E target is among what the line of sight passes through, not the nearest; `Interactable` has `AimRadius`) (`ReticleRules`: pick up, hack, lock,
safe, crate, med table, workbench, key, lever, seat, tank, terminal, take), dim if it cannot be done now, a ring is a hold; in the drone's net —
a hand and a ring of getting free, whatever is in the reticle (`PromptContext.StruggleProgress` = `PlayerController.StruggleShare`). The keys of the moment are a stack
at bottom right (`HintRules` → `HintView`/`KeyCapView`: a drawn key or mouse + one word, semi-transparent; the most important at the bottom; nothing obvious
like WASD). At bottom left, on a plate, three gauges of lit segments: the eye (illumination, 8 frames from closed to open), the ear (noise: the
speaker's 0–3 waves) and the lightning (the team's free hack charges, in a house: one segment per slot, `GameHUD.HackCells`); the segments
are `HudRules.LitCells`. Over the plate the **row of conditions** (`HudStatus.ShowConditions` → `StatusRules.Active`, the order of
`Condition`): hurt legs and lungs (red: they last until healed), then the deafness, the net, laughing gas, coffee, the espresso's ram, tired arms
and the nurse's after-effects — muddle, dizzy, voices backwards, haunted ears, colour-mad eyes (amber: they wear off); none while downed.
The icons are `status_<condition>` (and `tired_arms`). The icons are drawn by `python Tools/Art/generate_icons.py` → `Art/Sprites/Icons` (white with a dark outline, tinted by `Image.color`). The house tasks are a torn scrap of paper taped under the clock plate (`PaperBuilder.ScrapBack`, sprite `scrap` from `python Tools/Art/generate_paper_ui.py --only scrap`; rows `TaskRowView`: a checkbox and handwriting), the chief's errand a bluish scrap under it, the team is a plate at top right (`TeamRowView`: the name in the player's colour, then their hurt legs and lungs or a word).

Linus's backpack board (`StashBoard`): all sizes are set anew from the number of rows and the "burn" note (`Fit`/`SetSell` → `Layout`, the paper is `StashBoard.Size`). There is no "stash all" button on the board: it is a key in the hint stack — `[G] stash all` (`HintRules`, for Linus with things, and with an open cursor too). Only the backpack's and the belt's grids go — to Linus, onto the car's floor, into the engine; what is in the hand, worn or in a quick slot stays (`Backpack.Equipped`).

**The frame counter** is the checkbox "Show FPS and frame time" in Settings → Graphics (`GameSettings.ShowFps`, off by default): `GameHUD.FpsLabel` at top centre, outside `Content` (visible on the start screen too), the numbers come from the pure `FrameMeter` (an average over half a second: frames per second and milliseconds per frame), the string `hud.fps`.

## Controls and the camera terminal

**The lobby** of a new run is `LobbyView`, a page of the menu (`MenuBuilder.BuildLobby`), shown while the session runs and its `Lobby` has not started: the six places in the
team's colours, the difficulty, the run's length and the arachnophobia mode (the host's to change), Start. See `stealth-net`.

**Saved runs** are `SavedRunsView` (`MenuBuilder.BuildSavedRuns`), a page of the main menu behind "Continue a run" (hidden while there are none): fixed rows `SavedRunRowView`,
a page at a time, delete on the second press; a saved run's lobby shows the missing members faint and the house it goes on from (`LobbyView.StatusOf`).

**Settings** (`GameMenu`, the builder `MenuBuilder.BuildSettings`): a menu of four pages — audio (volume, music, voice chat), controls (the mouse and the key list `ControlsPanel` next to it), gameplay (field of view, bob, language), graphics (all picture options: anti-aliasing and upscalers, texture size, lamp shadows with a switch "visible rooms only" for "no limit" (grey at another budget), light range — drop-down lists `ChoiceList`, the builder `ListIn`, the header is written by `GameMenu.UpdateChoiceLists`; VSync, shadow cache, FPS; there are no presets yet). Every page has "Defaults", "Apply", "Back" (`SettingsRules`: what belongs to a page, whether anything is unapplied; `SettingsStore`: take, apply, save all the values at once). An edit takes effect at once (the volume is audible), "Apply" saves (active only if there are changes), "Back" and Esc return the last applied state, "Defaults" resets only its own page. A key, the language and voice wait for "Apply" too. To measure the old textures, use `DevFlags.OldTextures`.


**Controls** — `Controls` (`Scripts/Player`): the actions `GameAction` with default keys, remapping (PlayerPrefs), reading the devices.
Game code asks `Controls.Held/Pressed(GameAction.X)`, not `Keyboard.current`; texts for the player name keys through `Controls.Label`.
A new action goes in `GameAction` and `Controls.All` (name, group, key), it appears by itself in the list on pause (`ControlsPanel`).

**Terminals have no HUD screen but the map terminal's** (the big map `GameHUD.BigMap`, one floor at a time, flipped by the wheel, A/D or the mouse buttons: `PlayerController.TerminalFloor`):
the cameras, the floor maps for whoever stands by and the hack list are shown by the terminal's own monitors, the look goes to them from the body's own eyes
(`SecurityTerminal.LookFrom`); the maps (`MapView` with `WholeHouse`, one monitor per floor) are canvases `UI.TerminalScreens`, shot by an ortho camera into the
screens' render texture twice a second, the hack list is a world-space canvas on the monitor, the camera pictures are a render texture once a second (`SecurityTerminal.Feed`). In detail — `stealth-house-features`.
Whoever sits at a terminal (`PlayerController.AtTerminal`, `IPlayerLink.SendTerminal`) is not seen by the cameras; a ping and a mark come from his eyes. The map has north at the top.

## The cheat panel, the map, pings, marks

**The cheat panel (F4)** exists only in the development player and the editor (`BuildVariants.HasCheats`; in release F4 and F5 are not read and not visible in settings — `Controls.Offered`, the build variants are in `stealth-verify`). `CheatPanel` in the HUD, five tabs (`CheatPanel.Tab`, the buttons `Tabs` on top, the pages `Pages`; the open tab is highlighted and remembered):
**cheats** — turn off all robots, invulnerability (gas does not take him either; turning it on at once lifts him, clears the traumas, removes the net and the deafness and takes him out of a robot's hands or captivity — `PlayerController.RestoreServer`), invisibility to robots (`PlayerController.Invisible` is part of `IsDown`; no noise, no trace), the quota, teleport to the hatch, the whole map;
**locations** — start a house of any type (a button for every `HouseKind`, and the test rooms: at any moment — in a house, in the sewer, on a drive, after a failure; `Cheat.StartHouse + kind` → `GameMoves.SwitchHouseServer`, behind the loading screen, the seed is chosen by `HouseKinds.SeedOf`, the house number stays the same);
**items** — a button for every shape of `ItemCatalog.Shapes` (the caption is `ItemCatalog.ShortName`: **the name only, no points**, every thing has its own key `item.name.<id>`; the points are in the `Describe` tooltip) and a row of colours on top: an item of the chosen colour appears in front of the player at chest level and falls, not into a wall (`Cheat.SpawnItem`, `GameManager.Cheats.CheatItemServer`, the point is `CheatArgs.InFront`);
**camp** — a row for every camp building with buttons for levels 0–4 (above the ceiling they are hidden, the current one is highlighted; `Cheat.SetCamp` → `GameManager.CampSite.CheatCampServer`: a counter to the level threshold, `MetaRules.CountFor`) and "Camp from scratch" (`Cheat.ResetCamp`); in the menu settings there is "Reset the camp" (`GameMenu.CampReset`, the second press confirms, visible to the host and in the main menu);
**car** — a row for every `CarUpgrade` with buttons for levels 0–3 (above the upgrade's ceiling the buttons are hidden, unfinished upgrades have no row), the current level is highlighted: at once to any level, up and down (`Cheat.SetUpgrade` → `CarUpgrades.Set`, the mule's crate follows the kennel);
A cheat has one `int` argument (`CheatArgs`: on/off, shape + colour, upgrade + level); the server executes it (`IPlayerLink.SendCheat(cheat, arg)` → `PlayerController.CheatServer`). The scenario is `cheats`.
**The map, pings, marks.** `ExplorationMap` is what the team has seen (plan cells of 0.5 m, opened by a fan of rays from the eyes: a ray stops at a wall,
passes into a door opening — past a door a wedge of the room opens that is visible through it; `HousePlan.SightShare`; the grid goes out to `Margin` = 8 m beyond the house —
outside, the yard opens within the radius `TeamSettings.OutsideRevealRadius`, on the map it is `MapPart.Ground`);
the server opens around all players, `GameManagerNet` replicates the bits (`NetworkList<ulong>`, [0] = the house seed), the client also does it around itself.
`MapSketch` turns what is visible into rectangles (floor, walls with openings, stairs, furniture from `LevelShell.Props`, the hatch), `MapView` draws
the map; on every seen stair there is an icon of where it leads (`MapSketch.StairMarks`: up from this floor, down — the one that came from below; for a stack of flights both are side by side, `MarkApart`; the icons `stairs_up`/`stairs_down` from `generate_icons.py`, the fields `MapView.StairsUp/StairsDown`). A map terminal's live floors are laid out a floor a frame, and once for a terminal nobody is near as soon as the house stands (`TerminalScreens.Rehearsal`: the first drawing was a 40 ms frame in the middle of a walk). **There is no map on the HUD** (no minimap, no M key): the map is at the **map terminal** (`TerminalKind.Map`, `SecuritySettings.MapTerminals` = 2 desks
after the hacking and camera terminals, each the farthest from the previous ones, not a control-room console; with no desks (a residential house) — a kiosk stand instead of an armchair, a cabinet, a nightstand or a wardrobe (not smaller than its base): `LevelLayout.KioskTerminals`; the screen is `screen_map`): whoever sits at it sees the whole building (`MapView.WholeHouse`: its own
`ExplorationMap` with `RevealAll`, the hidden room as a blank wall) on the HUD's big map a floor at a time (and on the terminal's monitors, one monitor per floor, `MonitorRules.MapFloors`, up to three) and on it — the players,
all robots and devices (grey ones are hacked; a device is at the mount point, not the lens), lasers (`LaserSpots`), the entrance, the exit, street doors, the storage and terminals; what has been explored (the team's `ExplorationMap`)
still counts — for the task "Find the exit" and for tests. **Mark captions on the map do not lie on walls** (`MapView.LabelPlace(point, floor size, half-width, scale, walls)`, a pure rule: the places in order — under the mark, above it, beside it level, leaning to the edge, then a line or two farther, then half a word aside (a hatch off the middle of a small room); the first one inside the floor and not on the ink of walls and doors is taken, and if none is free — where the overlap is smaller; the ink is `MapView.InkOf(sketch, scale)`). That is how the captions of fixed marks stand — entrance, exit, storage; for moving ones (robots, players) the caption is under the mark: otherwise it would jump from side to side. Checked by `MapAndTeamTests.AMapLabelKeepsOffTheWallsInk`, `TheHatchesLabelsOnTheMapOfAWholeHouseLieOnNoWall`. A ping and a robot mark are `IPlayerLink.SendPing/SendMark` → `GameManager.CalloutServer` → `IGameLink.BroadcastPing`
→ `PingBoard` on every peer; a marked robot is `DetectorSnapshot.MarkedUntil`, its models are on the `Marked` layer (8), the `MarkedXray` feature on
`PC_Renderer` draws them through walls as one silhouette (`Art/Shaders/MarkedXray.shader`: a mask into the stencil → an outline outside the mask → a fill
exactly once per pixel; three RenderObjects features, passes 0–2). The settings are `PlayerConfig.Team`. Hacking and opening — only without a wall

## The house clock, results, hack slots

**The fuel bar** on the house card: its length is the most expensive path farther on, the fill is what has been collected, a tick at the price of each path from the nearest fork (one for an equal price; the one the team is going for now is higher, the reached ones are pale) — `FuelBarRules.Marks`, `GameManager.RouteCosts`, the template `GameHUD.FuelTick`.
**The house clock and results.** The clock (`GameManager.HouseClockAt`, replicated) **runs up** from the moment the team came up into the house; the panel at top left under the house panel (`HudClock.ShowHouseClock`, after the difficulty timer of Risk of Rain) shows the time, **the second at which the next reinforcement robot will come**, the bar to it, and turns redder with every one that has come (`HouseClockRules.Heat`, with a ceiling). At the moment of entry everyone gets a full-screen banner "The robots are LOOKING for you", nothing else (`ShowEntryBanner`). The server counts per player (`Scripts/Game/Manager/GameStats.cs` → `HouseStats`: fuel, falls, ally lift-ups, metres, noise, talking, hacks, things picked up, locks, crouching, "got caught", hard landings) and on leaving the house sends everyone the titles (`IGameLink.BroadcastHouseStats`): to each one, what he stood out in more than the others ("The Breadwinner", "Fond of Lying Down", "The Chatterbox"…, `HouseStats.Titles`); the results panel covers the whole drive (`HudDriveReport.ShowHouseStats`).
**Hack slots** in the HUD: free ones are blue lightning bolts on the left, occupied ones are a grey icon of the hacked kind (`HackSlotRules`; the kind is in the key `OpenKeys.HackSlot(slot, kind)`, `GameManager.Hacks.HackedKind`), the next one to be replaced is always on the left. The icons of robot and device kinds are `generate_icons.py robot_*` (and on the terminal map: `MapView.KindIcons`).

## Style, world-space text, spectating

the owner, the client has no navmesh). There is one **style** — "Quiet facility" (`stealth-styles`); there is no style choice.
**World-space text** (the tunnel panels, the storage board) is on the `WorldText` layer (9): the ordinary passes do not draw it, the `WorldText` RenderObjects draws it after
post-processing — nothing eats the letters. A hospital's signs are not such text: they are drawn with the scene and lit by the room as the plate under them (`Art/Shaders/SignInk.shader` on every graphic, the canvas handing over normals and tangents, not on the world-text layer; drawn only near the camera — `SignReach`). The hospital's hanging signs (`WaySign`: floor, then rows of a colour swatch, an arrow, the department's name `way.<unit>` and its rooms' numbers; five designs, one a house — `HospitalProfile.SignsOf`) and floor numbers (`FloorSign`, `way.floor_n`/`way.floor`) rewrite themselves on `Loc.Changed`; prefabs by `WayfindingBuilder`. A downed player looks through an ally's eyes (`PlayerController.Watching`) — **exactly with his camera**: every frame the owner publishes the pose of his camera in the axes of his own body and the FOV (`ViewOffset`/`ViewTurn`/`ViewFov` → `PlayerNet.PushView`, threshold 1 mm / 0.1°), the spectator puts the camera in the same place relative to the shown body, catching up between network ticks (`PlayerRules.FollowView`, a jump larger than `WatchCut` — at once: the terminal picture), so the sway, the crouching, the shaking and the view from the terminal camera are visible; the ally's body is drawn for him as for the owner (`WatchedHere` → `UpdateOwnLook`: the head is a shadow, the body is hung from the eyes `HumanRig.Eyes`). He sees his own lying body whole (`PlayerController.BodyView.ShowOwnBody`). **One's own body in first person**: the owner sees his human below him — chest, arms, legs: the body is hung from the eyes every frame (`HumanRig.Eyes`, `HumanMath.OwnShift`: the view is in the body's own eyeballs, `HumanRig.EyesNow` — details in `stealth-humans`; when standing the body shifts only horizontally — the feet on the floor — and the view comes to the eyes' height, `HumanRig.EyeHeight`; **sitting in the car the body does not move** — the thighs on the cushion, while the camera moves to the seated head, `OwnBackBusy` in front of it, `HumanMath.SeatEyes`, in the body's axes and with a smooth catch-up `SeatEyeEase` (with the breathing of the Sit pose the camera swayed and the dashboard shook on the road): pulled up to the eyes of a standing figure, the body went into the seat back), he has no head: what is on the head (`HumanMath.OnTheHead`) and the skin (`HumanRig.Skin`) are only a shadow, and the skin without head and neck is visible (`HumanRig.OwnSkin`, the mesh is cut out by the builder — `OwnViewBuilder`, humans are imported readable). A thing in the hand in first person is held by the body's own right hand: the anchor of the thing is `HumanRig.Grip`, the hand is put on it by IK (`HumanRig.HoldInView`, in detail — `stealth-humans`); there are no separate "view hands". While the flashlight is lit, the own body casts no shadows at all (`UpdateOwnLook`: the light mask does not cut off shadows in Forward+). Pictures of what the player sees from himself, without the game — the menu `Stealth → Human Own View Pictures` (`HumanOwnViewSheet`, `Tools/human_own_view.sh`) → `Logs/poses/_own`. A downed player can **call** (`GameAction.CallHelp`, Z): a ping onto his own body `PingKind.Help` (one per player, lives `MarkDuration`), his model is visible to everyone through walls while the call has not faded (`PlayerController.Callouts.ShowCalling`, the `Marked` layer).

## The studio splash

**The studio splash** is `StudioSplash` in the menu prefab (Unity's splash is off, `PlayerSettings.SplashScreen.show`): the Zhukovsky Games wing, once per launch,
not shown to the autopilot; the menu music is silent for the duration of the splash.

**The loading screen** is `LoadingScreen` (where to, a bar, percents; built by `LoadingBuilder` twice — in the menu over its pages, in the HUD
over `LoadingFade`). At the launch it stands after the splash until the whole game is in, the menu's music too (`Boot.Loading/Progress/Failed`;
content that fails: a message and Quit). In the game it stands while the team is taken to another place without a drive — the cheat panel's
houses and platforms, a client putting its house up (`GameMoves`, `IRunView.Moving/MoveTitle/MoveProgress`) — and until the black opens
(the player placed, the light solved: `HudLoadingFade`). Behind it the house goes up over frames of up to 40 ms (`FrameBudget.Covered`), the
server's rules rest, each owner's body waits deep under the house (`PlayerPlacement.StandAside`). How far the bar is — `LoadingSteps`
(Core): each `BootStep`/`HouseStep` has its usual seconds; new long work takes a step of its own (`FrameBudget.Begin`). The autopilot's
`GameManager.StartHouseServer` still puts a house up in one frame.

**The "Items" tab of the cheat panel** has no colour choice and no old tetris pieces (`ItemCatalog.IsPiece`): every thing has an icon at left and a small name, a thing appears with its own rarity; the check button "Only interactive" (highlighted when on) hides what is only fuel (`ItemCatalog.Interactive`, `CheatPanel.Shown`).

**The held item, the tooltip, the blueprint.** The hand key `GameAction.UseHand` is R (shared with rotation in the backpack: `Controls.SharedOnPurpose`). **Everything a held thing does is on R** (the flashlight, the battery, the medkit, the tablet, the hammer, the stunner…: `PlayerController.Hand.UpdateHand`, the prompt is `HudPrompts.HandUse`); things have no separate keys. Under the hand slot there is only "Hand", with no key: the key is a row of the stack at bottom right, and only when the hand holds something to use (`HudPrompts.HandUse`). The inventory tooltip is the name and the points, **without colour** (`ItemCatalog.Describe`: "Gloves · 20 pts", a blueprint is "Blueprint · N pts", with no list of things: they are drawn on it; the test `CraftingTests.ATooltipNamesTheThingAndItsPointsButNeverItsColour`). The tooltip (`InventoryUI.Tooltip`) is as wide as its words up to `TooltipWidth` 420, beyond that it wraps and grows in height (a `UiBacking` slip behind it), at the right and bottom edge it goes the other way. A blueprint in the grid (`InventoryBenchView.DrawBlueprint`): all the things of the recipe and the result — as many as fit, large (`BlueprintLayout.Fit`), the result is always in the bottom right cell on a sticker in the colour of the type of what it gives (`ItemTypes.ColorOf(result)`, `BlueprintLayout.Place`).

**The radio on the body panel** (`InventoryUI.RadioRow`, under the blueprint): the picture (`radio_<kind>` from `generate_icons.py`) and the name of the radio the player carries, not a slot; under the cursor the tooltip says what is wrong with it (`RadioRules.EffectKey`). While one talks over the dynamo radio the hint stack shows Space (`PromptContext.CranksRadio`).

**The cards at top left appear only on TAB.** The column `GameHUD.TopLeftColumn` (the house card with fuel, the house clock, the task sticker) slides out from the left while `GameAction.Hands` is held (TAB, the same that opens the hands) or the reticle is on the car's shredder (`UseTarget is CarHopper`: how much fuel is needed — without TAB), and slides back when released (`TabPanelRules`: `Open` — not over the menu and the cheat panel, the selection screen, the drive and the end of the run; for a downed, stunned player, on the ladder, in the car and in the sewer — allowed; `Step`/`X` — 0.22 s, ease-out; a hidden one is beyond the edge and off; the "+N" of fuel travels with the card). The fuel card and the clock plate join into one riveted stack (the column's spacing is negative: the frames overlap; icons `hud_pump` and `hud_clock`). On the clock plate's left edge an old filament bulb in a bolted brass socket (sprites `lamp` and `lamp_glow` of one size, drawn over each other) lights in the colour of the danger zone the player stands in (`GameHUD.ZoneTab` is its light; outside the house the bulb is dark). Where an awareness stage begins (`HouseClockRules.StageTicks`: patrol, search) the meter has a small amber notch on its top and bottom edges (`GameHUD.ClockTicks`, 8 in the builder, the unused hidden), moved by `HudClock` into the nearest gap between two segments. **The hack counter** at bottom left is only with the hacker's keyboard in hand (`HackSlotRules.Shown`, `PlayerController.HoldsKeyboard`).

**The furniture room (cheat)** — the button "Furniture room" on the "Locations" tab next to the test rooms (`CheatPanel.Showroom`, `Cheat.Showroom` → `GameManager.Showroom.ShowroomServer`): it moves all players to a flat grey ground with all the game's furniture. How it works — `stealth-level`.

**The robot room (cheat)** — the button "Robot room" next to "Furniture room" (`CheatPanel.Zoo`, `Cheat.Zoo` → `GameManager.Zoo.ZooServer`): one robot of every kind in its own pen, which it does not leave. The device — `stealth-level`.

## Edits of 02.12.2026

- The record bar at the safe (`SafeScope`) is a bare dark strip with a faint grid, without a backing sheet and a frame around it (it took much room).
- The house results on the drive are not a HUD but world canvases: `UI/DriveScreen` on the van's own screens, `UI/DriveReport` in front of a car without them (see `stealth-sewer-car`); the tunnel plates darken by the light.
- The character editor: without the "Template" and the "custom" variants (see `stealth-humans`). Its title row carries "Man", "Woman" and the ready faces' arrows (`LookBuilder`, `GameMenu.MakeLook`/`MakeFace`, the rule — `HumanFaces`).

## Keys and buttons (02.12.2026, at the user's request)

- **One key per action.** E is everything you look at (a shelf, a crate, a shaft hatch, a gate lever…), R is everything in the hand.
- **A ping and a mark are one action** on two keys: `GameAction.Ping` is Q (the main one), `GameAction.PingAlt` is MMB (the second); `Controls.PingPressed()` → `Callout(true)`: a robot or a thing in the reticle is marked, otherwise a ping to the point.
- **The end of the run is a button** `GameHUD.RunOverToCamp` ("Into the camp") on the failure sheet (the sheet has its own Canvas + GraphicRaycaster, the cursor is free in the `Failed` phase), not a key.
- **The "Items" tab**: the height of the cells is counted in the builder from the number of things (6 columns, everything fits in 450), the icon from the left edge of the button (`R()` has pivot = anchor), the text to the right of it, `Truncate` + best fit; `CheatPanelTests.EveryButtonOfEveryPageLiesOnThePanelAndNoNameRunsOverItsIcon` holds that nothing sticks out.

**The route sheet on the held shelter map.** `RouteSheetView` on a world-space canvas over the `HeldMap` sheet (`ActorsBuilder.BuildRouteSheet`): `RunMap` lays as many columns at the run's start as the lobby chose (`RunSettings.HousesOf`: 5, 8 or 12); the map item's colour byte is where it was found (`RouteSheet.Stamp`/`Found`, set by `GameStocking.HideShelterMap`), so the sheet shows that house and, through `RouteSheet.Lay`, every house reachable three drives on from it for good (a map with colour 0 follows the team); every house by its kind's pen icon (`house_<kind>` from `generate_paper_ui.py house_kinds`, `RouteSheetView.KindIcons`); a conspiracy theorist's house one or two ahead is circled red (`ring` sprite); no prices on it.
