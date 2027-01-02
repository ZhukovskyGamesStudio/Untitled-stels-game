# The bunker: the camp becomes the team's own workshop shelter

The user's request of 2026-12-25 and their clarification the same day. The start location — the survivors' camp of tents and people — becomes a
**bunker the players' characters rebuilt themselves**: an old underground facility or cellar turned into a place for research and tinkering, where
they also live. What the tents and their keepers did for metaprogression and run preparation is done by **benches, computer terminals and weird
handmade machines**. The bunker is run by a **captured and reprogrammed AI** that has no body but controls the computers and machines. The only
living people are the players and the **personnel they rescued**.

This page is the design (stage 1). The concepts are Blender renders (`Tools/Blender/concepts/bunker_*.py` → `Logs/concepts/bunker/`); models and
game work start only after the user's remarks on them.

**What stays** (`Docs/Metaprogression.md`): the four all-time counters and their thresholds, what each level opens, picking a class and a starting
item, the goals as a riddle ("?"), the board, the errands with the "!" and the voice, three reactor parts handed in under the next house, choosing a
look on joining, up to 8 players' places, the car bay behind a barrier with a 1.3 m gap, the three tunnels, the save file (old saves load as they are:
names and models change, not the counters). The players' human models, wardrobe and rig are not touched.

## 1. The look: pre-war tech and scavenged scrap

Every station is built by the team from two sources, and both must read in every piece:
- **Pre-war tech** — clean, precise, advanced: off-white and graphite composite casings, sealed modules, ribbon cables, small bright displays, a
  robot's sensor head or a facility terminal taken from a house upstairs (the houses' "Quiet facility" world).
- **Scavenged scrap and analogue parts** — rusty sheet steel riveted on, plywood and planks, car parts (a radiator, a headlamp, a seat), jerry
  cans, hose clamps, duct tape, cable bundles strapped with zip ties, analogue gauges and toggle switches, CRT monitors, string lights.

The rule of thumb: a precise core in a crude frame. Nothing is painted to match; every bench is different.

**Light.** The bunker's light is the team's: one lamp a room on its cord over the work, the corners left dark, clamp lamps, a car headlamp as a work light, string lights, CRT glow. The AI's own
colour is **amber** (its screens and its status lamps), so its presence is visible everywhere it reaches; the enemies' blue / yellow / red never
appear as lamps. Power comes from the generator room (the reactor): at the start the bunker runs on a diesel generator and is dim.

**Traces of people.** Every room has a set of what its people leave behind (`CampPieceKind.Traces…`, one a room in `CampRoom`'s order, at every stage): plans and photographs on the walls, boots and coats by the way out, a robot's leg in pieces on a sheet, washing on a line, firewood, cards on a crate, dirt trodden in where people walk, oil where they work, the old facility's painted line from the gates to the reactor. Models `Tools/Blender/bunker_traces.py` (laid out from the room's middle in the plan's axes), pictures without a word on them `Tools/Art/generate_bunker_papers.py` → `Covers/bunker_papers.png`, `Covers/bunker_marks.png`. What of it is solid: `CampPlan.TraceSolids` (move a box in the model, move it there too).

## 2. The AI

A security AI captured from a house and reprogrammed by the team. It has **no body**: its **core** is a pre-war computer module (the sealed brain
box of a big facility robot, its sensor head still attached) wired into scrap computers in the server room. It speaks through the bunker's
loudspeakers and its screens, watches through cameras the team has hung in the rooms (a small camera with an amber lamp that turns to follow a
player), and moves things through the machines it controls.

- **It replaces the chief.** The "!" and the calls ("IT guy, you…") come from the **AI's terminal** in the operations room: the "!" hangs over the
  terminal, the voice comes from the loudspeakers (Windows speech synthesis as now, made thinner and more synthetic). E at the terminal: the AI
  gives the errand and a dot-matrix printer by it prints the slip (the blue sticky note in the HUD stays as it is).
- **It speaks for every station.** E at a station opens the station's screen; the AI's amber cursor is on it.
- **It grows with the camp stage** (the sum of building levels, thresholds 2/5/9): stage 0 — the core alone on a workbench, one CRT, one speaker;
  1 — a rack of scrap computers round it and cameras in the main rooms; 2 — a second rack and a tape drive, a wall of small monitors in the ops
  room; 3 — the core in a glass cabinet with cooling, its sensor head on a moving arm that turns to the player, every screen answering when it talks.

Name: no personal name; the team calls it by what it is — proposed **"the Bunker"** in speech and "AI" on screens (ru: «Бункер», «ИИ»).

## 3. The bunker: rooms

The bunker is a set of small rooms on the existing hall's footprint (3 × 3 cells of 8 m), divided by partition walls the team put up — breeze
blocks, plywood, sheet steel. Rooms open into one another through wide doorless openings (3.2 m, a steel lintel above); the only doors are the
washroom's (a narrow 0.9 m doorway from the generator room, its single way in) and the toilet's and shower's own cubicles inside it. The pre-war
blast gates lead from the airlock into the garage. A room not open yet has a tarp hung across its openings. The car bay and its three tunnels stay as they are
(the garage). The rooms keep today's zones, so `CampPlan`'s places stay meaningful:

| Cell (looking at the bay) | Room | Holds |
| --- | --- | --- |
| near the bay, left | **Outfitting room** | the class station (Tools, `CampBuilding.Hr`), the radio station and the starting-item station (Supplies: the dispenser) side by side: the team kits out here, the last room before the gates |
| near the bay, middle | **Airlock to the garage** | the barrier and the turnstile before the car bay, coat hooks, a boot rack; the pre-war blast gates into the garage are at least 3.4 m clear wide and 3.0 m clear high (the car is 6.4 × 2.36 × 2.68 m; it waits past them and never drives through) |
| near the bay, right | **Quarters** | bunks (the barracks): the rescued personnel live here |
| middle, left | **Common room and kitchen** | a stove made of an oil drum, a rug, old seats round it, a kitchen corner, a table |
| middle | **Generator room** | the reactor: a diesel generator at first, the reactor frame built round it |
| middle, right | **Washroom** | behind the bunker's one door (from the generator room): a toilet cubicle and a barrel-shower cubicle, each with its own door, a washing machine, a drying line |
| back, left | **Operations room** | the AI terminal with the "!", the progress board (a pinboard, later a monitor wall), a map table |
| back, middle | **Server room** | the AI's core and racks |
| back, right | **Bunkroom** | the team's eight beds, each player's own: they come in by it and sit on it while picking their look |

**Traces of the team living here**: unmade beds, mugs, a kettle on a camping stove, posters and photos, laundry, a dartboard, a radio, boots by the
door, notes taped to screens, a half-repaired robot leg on a bench, cable runs along every wall.

**How it comes alive** (the camp stage, 0–3, thresholds 2/5/9 kept):

| Stage | Power and light | The rooms |
| --- | --- | --- |
| 0 | a diesel generator; a few bare bulbs, the CRT of the AI | the common room, the ops room and the garage in use; the others behind tarps and rubble, dark |
| 1 | more bulbs, string lights in the common room | the kitchen corner works, the outfitting room and the bunkroom cleared |
| 2 | clamp lamps and work lights in every room | the quarters and washroom open, posters and photos, cameras in every room |
| 3 | the reactor's light: steady white strip lights, the bunker humming | everything open and lived in: plants under a grow lamp, a hammock, a bar shelf |

## 4. The stations

Each building of the progress becomes one **station**: a handmade machine with a screen of the AI. Level 0 is the empty corner — a tarp over a pile
of parts, a "?" note taped to the wall — so the goal is still a riddle. Every level adds a **visible piece of the machine**, so the silhouette and the
light change, not only a number.

### 4.1 Outfitting room — the specialist rig (classes: screwdriver → keyboard → tablet)

A **wall rig of three tool stations** on a frame of scaffold pipes, each built round its class's tool; picking a class is taking that station's kit.

| Level | Look |
| --- | --- |
| 0 | a bare scaffold frame, a tarp over a pile of parts, a "?" note |
| 1 | the screwdriver bench: a vice, a pegboard of tools, a car headlamp as a work light |
| 2 | + the keyboard station: a CRT terminal, a car-seat chair, cables in loops |
| 3 | + the tablet dock: a pre-war charging cradle in a scrap frame, a row of glowing tablets |

### 4.2 Outfitting room — the dispenser (starting items: flashlight + medkit → coffee → finder → boots)

A **pre-war vending machine gutted and rebuilt** as the team's dispenser: its glass front shows the items, the AI's screen sits where the coin slot was.

| Level | Look |
| --- | --- |
| 0 | a dead vending machine lying on its back, shelves empty |
| 1 | upright and lit, flashlights and medkits behind the glass, one rack of shelves |
| 2 | + a coffee contraption bolted to its side (a pressure tank, a gauge, copper pipes, a jug) |
| 3 | + a test rig for the finders on top (an antenna, a dish, an oscilloscope) |
| 4 | + a boot press beside it (a lever press with a pre-war servo), a conveyor from full shelves |

### 4.2a Outfitting room — the radio station (radios: jamming → dynamo → musical → echoing)

Beside the crew rig, along the same wall; built from the camp's own models (`CampPlan.StationParts`).

| Level | Look |
| --- | --- |
| 0 | its parts in crates |
| 1 | the radio desk: a valve radio with a wire antenna up to the ceiling, a headset, a lit dial |
| 2 | + a stand of monitors beside it |
| 3 | + a tape cabinet |
| 4 | + two loudspeakers on the wall |

### 4.3 Quarters — the bunks and the rescued personnel (stalls under the houses)

**Rescued personnel are people**: they live in the quarters and work for the team. A rescued person takes a bunk; the bunks multiply with the level.
Their handiwork is what the AI sends to the stalls under the houses (4.7).

**The user's direction (2026-12-25), to be designed:** each rescued person is a character of their own, tied to the game's plot and the
progression. The team finds a particular person in a house and rescues them, and that person then gets their own place in the bunker — for
example, a rescued bartender appears behind a bar counter serving drinks. So the bunker gains places by whom the team has rescued, not only by
building levels; who can be found, where, what each one does and how this meets the barracks' levels is still open.

| Level | Look |
| --- | --- |
| 0 | one camp bed and a sleeping bag, the room dark |
| 1 | a double bunk of scaffold pipes and pallets, a lamp, a locker; one rescued person |
| 2 | two more bunks, curtains on a wire, a heater; three rescued people |
| 3 | a third bunk row, lockers with photos, a TV on a crate; seven rescued people |

### 4.4 Generator room — the reactor (reactor parts: 0 → 3)

At first a **diesel generator** on a pallet with jerry cans around it. The reactor is a pre-war core the team assembles beside it; each part handed in
fills one of three cradles, and the room — and with it the whole bunker — gets more power.

| Parts | Look |
| --- | --- |
| 0 | the diesel generator, its exhaust hose up to the ceiling, an empty scaffold frame with three cradles |
| 1 | one part in its cradle, cables to a switchboard, a dim glow |
| 2 | two parts, a cooling loop made of a car radiator and a fan, gauges lit |
| 3 | three parts: the core lit white, the generator stopped and covered, the room humming |

### 4.5 Operations room — the AI terminal and the board (the chief's errands, the progress board)

The AI's main terminal (a pre-war console in a frame of plywood and rusty steel, a dot-matrix printer, a microphone, a loudspeaker) and the progress
board on the wall, its content as now. It grows with the AI (section 2).

### 4.6 Common room and bunkroom — where the team lives

The campfire becomes a **stove made from an oil drum** with a chimney pipe on a rug; old seats round it (a sofa end, a car seat, a tyre
stack) in the corners clear of the openings. A kitchen corner beside it. The team sleeps in the **bunkroom**: eight pre-war steel dormitory
beds the team carried down (`bunker_crew_bed`), three along each side wall and two along the back, one per player. A player comes into the
bunker standing in front of their bed and, while picking their look, sits on its edge, the start screen's camera across the room; while
they are in the session their bed is made up with their nickname on a strip of tape on its front rail (`bunker_crew_bedding`), otherwise
its blanket lies folded (`bunker_crew_bedding_folded`).

### 4.7 Under the houses — the courier and the stalls

The people under the houses become things the AI runs remotely:
- **Courier** (reactor parts): a **remote-controlled cart** the AI drives through the sewers — a pre-war robot base with a crate on it, a camera on a
  stick with an amber lamp, an antenna. Levels by parts handed in: 0 — a bare cart; 1 — a padded cradle and a second camera; 2 — a lid that closes
  over the part, a work light.
- **Stalls** (barracks): a **kiosk** of scrap round a pre-war machine, the AI on a small screen: the **plotter** (two blueprints; a drafting
  plotter that draws them), the **trader** (collector: a sorting hopper with a scale) and the **sealed crate** (the stranger, a stub: a locked box
  with one camera). Their levels follow the barracks as before.

## 5. Names (working names)

The user keeps these as working names: the rooms may change in the next design steps.

| Now | Proposed (en) | Proposed (ru) |
| --- | --- | --- |
| camp | the Bunker | Бункер |
| HR tent | Tools (user, 2026-12-28): the crew rig, in the Outfitting room | Инструменты |
| food store | Supplies (user, 2026-12-25): the dispenser, in the Outfitting room | Припасы |
| barracks | Quarters | Жилой отсек |
| reactor | Generator room | Генераторная |
| radio station | Radio station, in the Outfitting room | Радиостанция |
| chief | the AI | ИИ |
| board | Operations room | Штаб |

## 6. Work after approval (stage 3, for the record)

Partition walls with wide openings, the washroom's doors and room dressing as new camp pieces placed by `CampPlan` per stage; the stations as building prefabs with a child per level
(as `CampBuildingView` does now); the AI terminal instead of `CampChief` (the "!" and the calls move to it), cameras in the rooms; the courier and the
stalls as machines; rescued personnel as the residents in the quarters by the barracks' level; sounds (generator, hum, the AI's voice filter), texts
in ru and en, tests for the layout and the per-level pieces, the skills and `Docs/Metaprogression.md` updated. Models by the `designed-model` method.

## 7. The models

74 models from `Tools/Blender/bunker_*.py` on the shared vocabulary `bunker_parts.py` (run any script with an absolute output root;
several model names comma-separated; **never straight into `Assets/`** for a piece that wears its own sheet, see below); every one passes the review gate with no detached pieces, about 322k triangles in all. The ones the
bunker uses are in `Assets/_Game/Art/Models/Sewer/Bunker/`; the courier, the kiosk and its machines, the poster, the cable run and the tarp curtain wait
outside `Assets/` for their prefabs (no model sits in the project without one).

| Script | Models |
| --- | --- |
| `bunker_shell.py` | four wall kinds (blocks with an opening, solid blocks, plywood on studs, steel sheet), the washroom wall, toilet and shower cubicles, the blast gate, the tarp curtain of a closed room, a cable run |
| `bunker_ai.py`, `bunker_ops.py` | the AI's mainframe and terminal bench (stage 1–2) and its glazed cabinet (stage 3), screen shelves, rack, tape drive, cable tray, camera, speaker; the operations console, screen bank, board, monitor rack, map table |
| `bunker_crew.py`, `bunker_supply.py` | the crew rig bays (bare, bench, keyboard, seat, radio, dock), the rebuilt dispenser with its add-ons (coffee, tester, press), the fallen one, the supply shelf |
| `bunker_quarters.py`, `bunker_power.py` | cot, bunk and its curtain, locker, heater, TV on a crate, the crew's bed and its bedding (made, folded); the diesel open and under a tarp; the reactor frame with its vessel and the cooling and hood add-ons |
| `bunker_common.py`, `bunker_dressing.py` | stove, kitchen, long table, rug, string lights, eight scavenged seats; crates, jerrycans, workbench, wall shelf, poster |
| `bunker_courier.py` | the courier at levels 0–2, the kiosk, the plotter at levels 1–3, the trader at 2–3, the sealed case |

**What the pieces wear.** The furniture and the machines (51 models; the five seats that stand nowhere have none) wear a sheet of their own each, `Art/Textures/Bunker/<name>_base / _normal /
_mask`: the years are baked into it — rubbed paint, rust from the edges, grease where hands go, dirt in the corners, labels, the grain of each
board. All such parts are one mesh `Worn` (what swings with a door n: `WornDoor<n>`); what glows, glass and printed papers stay parts of their own.
The shell (walls, floors, ceilings, gates, cubicles), the string lights and the traces (`traces_*`) keep the shared tiled materials.
`SurfaceTests.EveryPieceOfTheBunkerWearsItsOwnBakedSheet` holds it. To change such a piece:
1. its model script into a folder of your own (`bunker_crew.py -- <folder> rig_bench`: `<folder>/Sewer/Bunker/`, below `<models>`), the parts named by what they are made of;
2. what the parts are made of in `Tools/Blender/bunker/looks.py` (a common table part → material of `stuff.py`, the piece's own differences, the
   sheet's size), and a look at it without the bake: `bunker/bake.py -- <models> <somewhere> rig_bench look=<pictures> bare`;
3. `bunker/bake.py -- <models> Assets/_Game/Art rig_bench` (a minute or two a piece on the graphics card): it writes the merged model and its
   three maps, and refuses a model that is baked already;
4. `REBUILD=` the prefabs it stands in (`Bunker<Kind>`, a station's `BunkerHr`, `BunkerStorehouse`…, `BunkerSeat`, `BunkerTerminal`), then a look at the rooms in the
   game's light: `Stealth → Bunker Pictures` (`BunkerPictures`: every room from two corners → `Logs/bunker/rooms`; `STAGE=`, `ONLY=Bunkroom`, `TAG=before`).

Facts the code relies on:
- **Add-ons share the origin of the piece they fit** (the dispenser's coffee, tester and press; the reactor's cooling and hood; the bunk's
  curtain; the kiosk's machines; the AI tray with the core and the cabinet). The AI pieces' origin is the bench's middle on the floor, the
  wall at y +0.46 (the mainframe stands to its left, so the core is not centred on its origin).
- **Doors**: the blast gate's leaves `BodyDoorR0` / `BodyDoorL1` (what moves with them `<Role>Door0/1`) open only toward the garage; the
  washroom wall and both cubicles have `BodyDoor0` on Blender +X opening toward −Y. In the game they stand posed open
  (`BunkerBuilder.PoseOpen`), not used.
- **Part-name prefixes** get their materials in `BunkerBuilder.PartMaterial`: Worn (the piece's own sheet), and for what is not baked Blocks, Poured, Paint, Screed, Plywood, Galv, Composite, Graphite, Screen, Amber,
  Copper, Rubber, Fabric, Tape, Enamel, Glass, Paper, Canvas. Amber is the AI's colour. The shell's concrete, oil paint and slab (Blocks, Poured,
  Paint, Screed) are `Art/Textures/Surfaces/concrete_poured|oil_paint|concrete_slab`, made in their own colours by `Tools/Art/generate_concrete.py`.
- **Nothing in the bunker is loot**: tins, jars and tools are baked, no `Loose*` parts.
- The car session builds the car's AI terminal pieces; one set of AI camera, screen and speaker should serve both.

## 8. In the game (first version)

`CampPlan` lays the bunker out (pure, `BunkerLayoutTests`), `BunkerBuilder` builds its prefabs (`Prefabs/Level/Sewer/Bunker`), `SewerLocation`
puts them in the run's first sewer. What differs from the plan above:
- **The bunker is a building, the sewer is outside it** (user, after the first play): every room has the old facility's floor slab and its
  ceiling at 3.2 m with a lamp in the middle (the partitions reach it), poured-concrete outer walls painted grey-green below go round the rooms
  (`bunker_shell.py`: `bunker_floor`, `bunker_ceiling`, `bunker_outer_wall`), and over the blast gates the building's front closes the bay's
  vault as one sees it from the car (`bunker_front`). The hall's sewer tiles — the grate floor, the vaults, the columns, the lamps — stand only
  in the car's bay past the front (`CampPlan.SewerCell/SewerCorner/InSewer`).
- **The class and the start item are picked in one room by the gates** (the outfitting room; the user): the crew rig and the dispenser stand
  there side by side, the operations room took the crew room's place at the back. The start-item station is called **Supplies**
  (was the food store; user).
- **The team's bunkroom** (user: a living room with beds, each player comes in by their bed) took the supply room's place; its
  shelves went to the outfitting room, the workbench to the server room, against the reactor's wall, and the newcomers' seats round the stove gave way
  to the beds (three old seats stay round the rug).
- **Each station is used at the station itself** (the user: the crate counters went to their stations): `CampStand` is the point by the
  station (aimed at anywhere on the station's front: a tall 1.15 m capsule round the point; the rig's and the dispenser's fronts, the quarters' locker corner by the bay, the reactor's side), its paper notice — "?" and what builds it, then the building's name — taped on the wall beside the station.
- **Every room is lit from stage 0** by its ceiling lamp (the building's own light), not dark until opened.
- **Bounced light as in the houses** (`CampLight`): ceilings and upper walls are lit by what the floor sends back, and no lamp shines
  through a partition or over a lintel. A new wall kind or opening goes into `CampPlan.Passage` / `CampLightPlan` too.
- **A station's room is open before it is built** (not behind a tarp): a tarp hid the stand with what builds the station; the bare or
  broken station shows it is not built. The tarp curtain waits outside `Assets/`.
- **The AI's cameras all come at stage 1** (every room but the washroom), not the main rooms first.
- **Doors stand open**: the washroom's from stage 2, the cubicles' and the blast gates' always; none is used yet.
- **The team's wiring** runs along the outer walls of seven rooms (`bunker_traces.py` `wiring`, part of each room's traces): three leads tied to the old
  conduit under the ceiling, sagging between the ties, drops to sockets, the radio and a speaker, in five of them the feed of the room's lamp across the ceiling.
- **Not in yet**: the courier and the stalls under the houses (still people), the poster, the AI's sounds and voice filter
  (the terminal speaks with the chief's voice lines).
- **The car stands clear of the gates**: the bigger van (2.4 m wide, 6.6 m long) waits with its tail 1.2 m past the blast gates' frame
  (`SewerPlan.CampCarAhead`), so one walks out between them and its rear doors open.
