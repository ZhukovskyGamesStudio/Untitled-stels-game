# Metaprogression: the survivors' camp

The user's voice brief of 2026-12-04, assembled into a specification and a plan. The main feedback from a player who tried the game:
it needs metaprogression. **Design goal:** friends enter the game, see at once what can be built today, pick one goal and
go to complete it. The goal must be clear and reachable; it does not have to fit into one evening. The game offers nothing
in plain text: the goals are visible on the board and on the empty sites for buildings. What the buildings will give, the players do not know in advance: it is
a riddle that makes them want to build.

## 1. Entering the game without waiting

Now: the choice screen (`StartScreen`, `GameChoosing`): everyone stands in a semicircle by the car, picks a class and an item, presses
"Ready", then runs to the car (`Boarding`). **This goes away.**

Target:
- A player (host or client) enters, sits on the edge of his own bed in the bunkroom, chooses **only the look** (the character editor,
  `HumanLookPrefs`, `HumanLookStage`) and stands up already in the camp. Nobody waits for anybody, everyone walks where they like.
- Class and starting item are chosen **in the camp, at the buildings** (section 3). While there is no building, there is nothing to choose: the first run
  goes with empty hands.
- **The run starts when all players are in the car and it has driven into the tunnel.** "All" means everyone connected, including someone
  still in the look editor: until he has come out into the camp and sat down, the car does not move.
- A failed run (`RunPhase.Failed`) → the results sheet → the button "To camp" (instead of "New run"): everyone is back in the camp, the new buildings
  already stand.
- Joining in the middle of a run works as now (straight into the current house), the look is not chosen: the player arrives with the currently saved character.
- While a player is choosing, he stands at his slot's place in front of the car (each slot has its own place, nobody is moved around). The choice is among saved characters; the editor is in the main menu, as before.

## 2. The camp

The empty first sewer (`RunMap.StartDepth`, the start fork) is the team's **bunker** ([BunkerCamp.md](BunkerCamp.md)): a research
facility the team rebuilt for itself under the city, run by a captured and reprogrammed AI that has no body. No living people but the team
and the personnel it rescues. In the hall:
- the team's car in its bay behind the blast gates, and the tunnel entrances (the route fork, as now);
- four stations for the buildings (section 3), each used by it, its paper notice on the wall beside it; before it is built — bare or broken;
- the **progress board** (section 4) in the operations room;
- the traces of the team living there: a kitchen, a stove, beds, shelves, crates, string lights; the AI's cameras and screens.

**Layout (`CampPlan`, BunkerCamp.md section 3).** On the hall's 3 × 3 cells (`SewerHall.MakeCamp`) stands an old facility's building —
each room's floor slab and ceiling, outer walls round the rooms, its front over the blast gates; behind the middle of its far wall is the
**car bay**, the sewer, two cells deep: the car stands in it, and from its far cell three
tunnels leave — left, straight and right, **to three different locations** (`RunMap`: the first column always has three houses of different
kinds). Partitions on the cell lines make nine small rooms that open into one another through wide doorless openings; only the washroom
has a door. Looking at the bay: the **outfitting room** (the crew rig — the class — and the dispenser — the start item — side by side, the
last room before the gates), the **airlock** (the blast gates into the bay and
a cordon of crates before the car, a 1.2 m gap: a person passes, the 1.9 m car does not), the **quarters** (the barracks); the
**common room** (the newcomers' seats, the stove, the kitchen), the **generator room** (the reactor), the washroom; the **operations
room** (the AI's terminal and the board), the **server room** (the AI's core), the **bunkroom** (the team's beds). Each
player has their own bed there (`CampSeat` at `CampPlan.Beds`, up to 8, the bed by the place in the team, `PlayerController.Slot`): they come into the
bunker standing in front of it (`CampPlan.StandBy`); a new player sits on its edge while choosing a look (`CampPlan.Seat`), the camera
across the room looking straight at them (`PickingRules.Camera`); when they have chosen, they stand up in front of it
(`GameManager.StandUpServer`). While they are in the session the bed is made up with their Steam nickname on a strip of tape, otherwise its
blanket lies folded.

**The bunker grows with progress.** A station grows a part per level of its building (`CampPlan.StationParts`); the rest of the bunker comes
by stages of settledness (the sum of the levels of all buildings, `MetaRules.CampStage`): the AI's core grows into its glazed cabinet, racks
and screens fill the server and operations rooms, its cameras appear in every room but the washroom; the kitchen and the long table come, the washroom opens.

**The AI's errands** (M13; the chief's, now the AI's terminal in the operations room: `CampPlan.Chief`, `CampChief`). While it has a task — the team is in the
camp, there is no task, something is not yet built — a big yellow "!" hangs over the console (the icon `exclaim`, without a backing), and every 11 seconds it
calls the players aloud, without text on the screen: to one — "IT guy, you…", to several — "IT guys, you…" (`CampChiefRules`; the voice is the
Windows system speech synthesis, `Tools/Audio/generate_voices.py`: Russian — the male voice Pavel, English — Zira, lower and slower,
`SoundBank.ChiefVoice`, one clip per phrase and language; "ready for the first sortie?" — only while no
house has been completed). E is a talk: the server gives the team a **task — the nearest undiscovered camp goal** (`MetaRules.ChiefErrand`:
the building that has the least left to its next level out of its step; on a tie — in the order HR, store, barracks, reactor),
and the AI says what to do. The task is visible to everybody on a separate blue sticky note under the tasks at the top left ("Explore the district
0/1": the building's counter out of its threshold, `ObjectiveRules.Errand`), replicated by `GameManagerNet`; when the counter has reached it, the line
is crossed out and disappears, and in the camp the AI gives the next one. When one is given or done, the cards at the top left slide out by themselves for
4.5 s (`TabPanelRules.NewsSeconds`); in the camp they are open all the time, the heading is "Camp". On the stand of an unbuilt building —
a "?" and under it the goal of the first level ("Explore 1 house", `CampStand.GoalLine`). The task lives as long as the session lasts (it is not written to the camp file).

The camp hall is brighter than the sewer: a lamp on every blank wall and every free column, 3 times brighter and farther (`SewerPlan.CampLampBoost/CampLampRange`),
the bunker's own lights — the stove, string lights, bulbs, the AI's amber glow — are 1.8 times brighter than the prefabs (`CampLightBoost`; the stands in the sewer under the houses keep theirs).

## 3. Buildings

The progress is counted by **five all-time counters**, each growing its own building. The level is derived from the counter and the thresholds in
the config: the thresholds can be changed without migrating saves.

| Building | Grows from | Thresholds (all time) | What it opens |
| --- | --- | --- | --- |
| **Tools** (`CampBuilding.Hr`, once the HR tent) | houses completed | 1 / 3 / 7 | a class per level: screwdriver → keyboard → tablet (`ItemCatalog.ClassTools`) |
| **Supplies** (was the food store) | items burned in the engine | 50 / 150 / 350 / 750 | starting items: level 1 — flashlight and medkit, then + coffee, + finder, + boots (`ItemCatalog.StartItems`) |
| **Barracks** (living tents) | people rescued | 1 / 3 / 7 | special stalls in the sewer under the houses: draughtsman → collector → stub |
| **Reactor** (the story one) | parts brought | 3 parts | not decided yet (game modes or something else cool), a stub at the start |
| **Radio station** | big vaults opened (the house's main job, `MetaProgress.VaultOpened`) | 1 / 2 / 4 / 7 | a radio per level: jamming → dynamo → musical → echoing (`RadioKind`); the drifting one everybody has from the start |

The store and HR grow in parallel: the team can lose on the third house and come back to two new buildings at once.

**At a building** (by E): Tools — choose a class for yourself from the open ones, Supplies — choose a starting item, the radio station — choose a radio. The choice is per
player and is remembered for him (a repeat choice changes it, a click on the chosen one removes it — but a radio is always carried: it is only changed for another); the items go into the backpack when the car
leaves the camp, anew every run, so they cannot be stocked up in advance. The closed options are shown as question marks, and an unbuilt
building's stand with a "?" does not open.

### Barracks: stalls in the sewer

With the growth of the barracks a stall sometimes stands in the sewer under a house (the chance and the place are by the house seed, a separate `RandomChannel`):
- **Level 1 Draughtsman** — lets you pick one of two blueprints (`BlueprintSheet`, crafting in the body) and take it for free.
- **Level 2 Collector** — trades one item for two random ones one colour lower: yellow → two purple, purple → two blue,
  blue → two green, green → two grey.
- **Level 3** — a stub, we will think of it later.

### Radio station: the radios

Every player always carries a radio (it is no item: it cannot be lost, dropped or handed over), and **there is no perfect one: each has a fault**, the
player picks which one to live with. The fault is in the speaker's radio: everyone hears it in their voice, near by too.

| Radio | Fault |
| --- | --- |
| Drifting (`Drift`, open from the start) | the voice's speed and pitch wander slowly: now a dull bass, now helium |
| Jamming (`Jam`) | some lines go out a few seconds late, some are said twice |
| Dynamo (`Dynamo`) | no battery: Space has to be pressed all the time to talk (it does not jump then) |
| Musical (`Music`) | everything said is tuned to a melody |
| Echoing (`Echo`) | the voice is also heard from a second place, one room of the house: where the speaker is cannot be told |

A radio carries any distance, quieter, duller and with more static the further. How it sounds and the numbers — [VoiceChat.md](VoiceChat.md), «Radios».

### Reactor: parts

- Three parts, each a unique item of shape **square 4×4** (the 6×4 backpack holds it, but almost nothing else); you move slower with it.
- Part N **is guaranteed to lie in every house** once its distance is covered: 900 / 2200 / 4000 fuel (M12; was 1000 / 3000 / 7000) spent on
  drives (see question 1), until it is handed in. Two identical ones never appear at once: if the part is in someone's backpack, in the body or lying
  in a house, a new one does not appear.
- Found a part → it must be carried to the car (in the backpack or in the body) and **driven to the next house**: in the sewer under
  it stands a **courier**. You give him the part, he leaves with it for the camp, and one more part appears in the reactor.
- A part can be burned in the engine, but it is not worth it: it gives little fuel, and then it appears again.
- A failed run with a part: the part is lost and appears again later.

## 4. The progress board

The board in the camp, a line per building:
- **Not built yet:** instead of the name a "?", the condition and the count: "Complete 1 house — 0/1". What will appear is not said.
- **Built:** the name, the level, what is already open; the next step — the condition and the count ("Complete 3 houses — 1/3"), the reward is "?".
- All four lines are visible from the very start: this is the menu of goals for today.
- What has just been opened is shown once on returning to the camp (a paper sticky note "new"), then as an ordinary line.

## 5. Saving

- The progress belongs to the **host**: a file in `Application.persistentDataPath` on the host, JSON with a version. Clients see the host's progress
  (its counters are replicated), and do not accumulate their own.
- The file holds only the counters (houses, burned items, rescued, handed-in parts) and what has already been shown as "new". The levels
  are always derived from the counters, not stored separately.
- We save when a counter changed (after a house, handing in a part, a failed run) and on exit. The write is atomic (a temporary file →
  rename), a broken file → progress from scratch and a warning in the log.
- The F4 cheat panel: the "Camp" tab — set the counters, reset the progress. In the menu — "Reset camp progress" with a confirmation.

## 6. What is counted

| Counter | When +1 | Where in the code now |
| --- | --- | --- |
| House completed | the team drove to the next house (the car arrived in its basement). Escaping from a house and getting stuck without fuel does not count | `RunState.Advance` → arrival (`GameArrival`) |
| Item burned | every item sent into the engine (from the hands and from the mule's crate) | `GameManager.Sewer.BurnServer` |
| Person rescued | a hostage's cell is opened | `GameManager.Objective.FreeHostageServer` |
| Part handed in | the courier under the next house accepted the part | new |
| Run distance | fuel spent on the drive | `RunState.Advance(cost)` |

## 7. Decisions and open questions

Decided by the user on 2026-12-04:
- The courier stands **under the next house**: the part must be carried to the car and driven there.
- A house is completed when the team **drove to the next one**.
- Rescued — a hostage's cell is opened.
- The thresholds (houses 1/3/7/15, store 50/150/350/750, barracks 1/3/7) are fine; a step does not have to fit into an evening.

Decided by Claude (M4, confirm when convenient): the choice at a stand does not put the item in at once but is remembered; the items are handed out when the car leaves
the camp — otherwise one could choose, put it into the body and choose again.

Open (default for now):
1. **Distance for the parts — per run or all time?** By default — **per run**: "distance" is how far the team
   has driven in this run. At the current drive prices (335, 450, 590… +225 per house) 1260 fuel is the 4th house, 3080 the 6th, 5600 the 8th (for one player; for a team — earlier). If all time, the first
   part would appear already in the second run, and the reactor would become a matter of time, not skill.
2. What the reactor gives — a stub, until it is thought up.

## 8. Development plan

Complexity as in `Docs/Backlog.md`: **S** — a few hours, **M** — about a day, **L** — several days.

### Stage A — a playable first goal (core: "came in → see a goal → drove a house → it got built")

| # | Task | Subsystems | Complexity |
| --- | --- | --- | --- |
| M1 | ✅ 2026-12-04. **Rules and saving.** The pure `MetaProgress` (counters), `MetaRules` (levels, next step, what is open, board lines), `MetaSettings` in the new config `Data/Config/Meta` (thresholds, what the levels open, part distances; stall chances are in M10); `MetaSave` — JSON on the host. Tests: levels by thresholds, openings, board lines with "?", reading an old/broken file | Config, Game, tests | M |
| M2 | ✅ 2026-12-04. **Counters in the run.** +1 at the places of section 6 on the server (`GameManager.Camp`), the run distance is `RunState.FuelSpent`, saving on the host 2 s after a change and on exit, the autopilot does not touch the file (`DevFlags.CampFile`), replication to clients through `GameManagerNet` | Game, Net | S |
| M3 | ✅ 2026-12-04. **Entering without waiting.** Remove readiness and the run to the car (`Picking`, `Boarding`, `StartScreen`, `StartSlotView`, `PickingRules`); after connecting — the look editor → appearing in the camp; the "in the editor" state is replicated; the car leaves only when everyone connected is seated; failure → "To camp" | Game, UI, Net | M |
| M4 | ✅ 2026-12-04. **Class and item choice at the buildings.** The stands `CampStand` (`UseKind.CampStand`) in the camp hall at HR and the food store (`SewerPlan.CampStands`, a temporary prefab — two crates and a form with a "?"), the form screen `CampPickScreen` with open options and a "?" instead of closed ones; without a building — a "?" and it does not open; the first run without items; the server checks the choice (`GameManager.CampSite.CampPickAllowed`), the items are given when leaving the camp (`GiveCampLoadoutsServer`) | Game, Items, UI | M |
| M5 | ✅ 2026-12-04. **The camp hall (rough).** The first sewer's hall is always a tall box of 3 × 5 cells with tunnels in the far wall (`SewerHall.MakeCamp`); `CampPlan` is the pure layout: the sites of the four buildings with stands in front of them, the board's place, tents, campfires, string lights, a table, decks, a bed over four stages of settledness (`MetaRules.CampStage` by the sum of levels, thresholds `MetaSettings.CampStages` = 2/5/9), the residents' places for M9; the buildings are `CampBuildingView` with a child per level (0 — a marked empty site); draft models `Tools/Blender/camp.py`, each building has its own tarpaulin colour; everything lies in the sewer prefab (a separate set in the content catalogue was not needed) | Level, Sewer | L |
| M6 | ✅ 2026-12-04. **The progress board.** A board on two posts at the hall's entrance, facing those entering (`CampPlan.Board`), with the form `CampBoardView`: a line per building from `MetaRules.Board` — a "?" or the name and level, what is open (`MetaRules.OpenKeys`), the next level's goal in the plural (`camp.goal.*`), the count and a "?" instead of the reward, a yellow sticky note "new!"; the notes are removed when the car leaves the camp (`MetaRules.MarkAllSeen` in `DepartServer`); texts by keys (ru/en) | UI | M |
| M7 | ✅ 2026-12-04. The "Camp" cheat tab (a button for every level of every building, "Camp from scratch": `Cheat.SetCamp/ResetCamp` → `GameManager.CampSite.CheatCampServer/ResetCampServer`), "Reset camp" in settings with a confirmation by a second press (visible to the host and in the main menu; in the menu it rewrites this machine's `camp.json`), the sound `camp_level` — a warm arpeggio when the team enters the camp with something new on the board or a level grows while it is there (`AudioRules.CampChime`) | UI, Audio | S |

After stage A — a build and the user's play: check whether the goal is clear from the doorstep.

### Stage B — filling in

| # | Task | Subsystems | Complexity |
| --- | --- | --- | --- |
| M8 | ✅ 2026-12-04. **Camp models.** `Tools/Blender/camp.py` was redone from the ComfyUI concepts (`Logs/comfy/camp`): a big tent on three frames (the tarpaulin sags between them, a folded-back flap over a dark entrance, sandbags at the corners, guy lines), a small A-frame (patches, flaps tied up, a sleeping bag in the door), a shed with a sagging awning, a campfire barrel (hoops, slits, flame tongues, a grate), a string light on poles in concrete buckets, a plank table with gaps and benches, a bed with seedlings and cabbage under a lamp and a watering can, a marked site (stakes, tape, a flag, a pallet, boards, bricks); new: a food-store rack with tins, jars and boxes, sacks on a pallet (`camp_sacks`), a plank deck (`camp_deck`), a board under a tin roof (`camp_board`), the reactor — scaffolding of pipes with a waist, cradles with guides, cables to the console with hazard stripes, the part — a canister with a glowing core in a cage. Their own materials: patches, burlap, sleeping bag, tins, cardboard, ropes (without shadows). The big tents on the sites are moved back, in front of them — the food store's rack and sacks, HR's crates. No partitions were made | Art, Blender | L |
| M9 | ✅ 2026-12-04 (partly). **Residents.** The camp's people are characters of the look editor (`CampResidentRules.LookOf`: its own stream `Salt.CampPeople`, the same in every run and for every peer), assembled like the hostage and the players (`People.Make`: the template skeleton, the style's wardrobe, the slot's paints); they stand at rest or squat by the campfires (`CampResident.Crouch`), the head turns to the nearest player within 6 m in front (`CampResidentRules.HeadTurn`, up to 75° sideways and 30° up-down); at the stand of every built building is its keeper (`CampResident.Keeper`, to the side of the stand at 1.3 m); each has a body capsule (`Level/Sewer/Camp/CampPerson`) — you cannot walk through the people. Beanies, caps, backpacks and those seated at the table are in M13; **not done:** capes, scarves, home-made vests, patches | Humans, Art | L |
| M10 | ✅ 2026-12-04. **Barracks stalls.** In every sewer under a house `SewerPlan` chooses the stall's place (its own stream `Salt.Stalls`): the middle of a blank cell wall without openings and not by the entrance, first the cells with more walls (niches and corners — off to the side of the driveways), back to the wall, face to the hall; whether it stands and which one — by the host's camp (`MetaRules.StallHere`: the chance by barracks level `MetaSettings.StallChance` = 35/45/55 %, the kind — any of the open ones). The stall (`Level/Sewer/Stall`, `SewerStallView`): an awning on four poles over a counter of crates, behind it the keeper — each kind has its own person, the same everywhere (`SewerStallRules.KeeperLook`), head to the player; the **draughtsman** puts two different blueprints of this run on the counter (`SewerStallRules.Offers`, drawn as in a house) — E takes one into the backpack (if it is full — onto the counter), the other goes away; the **collector** for a coloured item in the hand puts two random items one colour lower on the counter (`Trade`); the **stranger** (level 3) — a stub "nothing to offer yet". One deal per stall (`OpenKeys.Stall`), the server rechecks (`GameManager.CampSite.StallServer`); the camp's people and the keepers are a shared component `Resident` | Sewer, Items, UI | M |
| M11 | ✅ 2026-12-04. **Reactor parts.** A new item `ItemCatalog.Reactor` (a 4 × 4 square, the colour byte is the part number, golden): a canister with a glowing core in a brass cage (`camp.py reactor_item` → `item_reactor_model.fbx`, the icon `item_icons.py`); with it in the backpack you move slower (`MetaSettings.PartCarrySpeed` = 0.75); it burns for almost nothing (`ReactorFuelCells` = 2 grey cells) — and since it is gone, it will appear again. At the start of every house the server (`SpawnReactorPartServer`) puts a part in a place free of loot, if the run's distance earned it and there is no part in the house, in the backpacks, in the body, on the shelves, racks or workbench (`MetaRules.PartToSpawn`, its own stream `Salt.ReactorPart`); the house where it lay is `GameManager.PartHouse` (replicated). Under every next house by a blank wall of the hall (not by a stall) a **courier** waits — always the same person (`ReactorCourier`, `MetaRules.CourierHere`); E with the part in the backpack — the part goes to the camp (`Camp.PartDelivered`), the reactor has one more part (the reactor stages — `CampBuildingView`, M5/M8). A failed run — the part is lost, later it appears again | Items, Level, Sewer, Player | M–L |
| M12 | ✅ 2026-12-04 (by calculation, not by play). **Balance.** The part distances were calculated from the drive prices (`RunSettings.Quotas` 240/320/420/540/680, then +160): it was 1000/3000/7000 — parts in the 5th, 7th and 11th house, the third almost unreachable; then **900/2200/4000** — the 4th, 6th, 8th house for one player (for a team the prices are higher — earlier; `Data/Config/Meta`); since 2026-12-24, with the prices up by 40 % (335/450/590/755/950, then +225), **1260/3080/5600** — the same houses. Stalls slightly more often: **40/50/60 %** by barracks level (a stall in every second or third sewer). The building thresholds (houses 1/3/7/15, store 50/150/350/750, barracks 1/3/7) and the camp stages (2/5/9) are kept — the user approved them, check by play. The step with a part is 0.75, a part in the fire is 2 grey cells. A cheat to check: a part from F4 → "Items" — the courier waits for it from the next house. What the reactor gives — `Docs/Backlog.md` MP1 | Config | S |
| M13 | ✅ 2026-12-04. **The chief and his tasks, light, clothes.** The chief at the HR tent with a "!" and calling phrases, by E — a task to the nearest goal on a sticky note visible to all (section 2); the camp hall is brighter; residents in knitted beanies and caps (`human.py` `beanie`, `cap`, hairstyles under them `<hairstyle>@beanie/@cap`), some with backpacks (`camp_backpack`, on the chest bone), three sit on the benches of the common table (`CampResident.Seated`, the sitting pose of `HumanRig`) | Level, Humans, UI | M |
| M14 | ✅ 2026-12-04. **The new camp layout from the sketch.** A 3 × 3 room and the car bay behind a cordon of crates, three tunnels from the bay to three different locations, the zones: a board with chairs, barracks, a campfire with the newcomers' seat barrels (nickname on the barrel, they sit while choosing a look, the camera from the fire), the reactor in the middle, the food store with tables and racks by level, HR with the chief; models `camp_campfire`, `camp_chair`, `camp_seat` | Level, Game, Art | M |
| M15 | 2026-12-25 (built, not played). **The bunker.** The camp becomes the team's bunker ([BunkerCamp.md](BunkerCamp.md)): nine rooms behind partitions with wide openings, the washroom's door, the blast gates and the cordon in the airlock; each building a station in its room with a part per level (`CampPlan.StationParts`, `BunkerBuilder`), the room pieces by stage; the AI's terminal instead of the chief, eight scavenged seats round the common room's rug, the rescued personnel in the quarters by the barracks' level; models `Tools/Blender/bunker_*.py`; doors posed open, not used; **not done:** the courier and the stalls under the houses as machines, the AI's sounds | Level, Game, Art | L |

### Order and dependencies

M1 → M2 → M3 → M4 → M5 → M6 → M7 go in sequence: each step rests on the previous one. M8 and M9 can be done in parallel with
M3–M7 (the models will replace M5's temporary prefabs). M10 and M11 come after M5 (they need a sewer with places for stalls), they do not
depend on each other.

### What changes for the colleague

- In `CLAUDE.md` metaprogression is written as a junction point for Sasha (`GameManager.RunTotal`, `RunPhase.Failed`). If he has
  already started it — agree before M1; if not — the junction point is now `MetaRules` and the `Meta` config, and the line in `CLAUDE.md` should be corrected.
- The class choice screen goes away; the class and the item are at the camp's buildings.
