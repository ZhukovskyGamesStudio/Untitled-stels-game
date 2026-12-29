# Program-first generator (design, 2026-12-20)

The user's decision of 2026-12-20: decide what the house holds first and build the building around it, instead of drawing an
outline and fitting rooms into it. Hospitals first. Stage 1, the brief, is built (`HospitalBrief.Of` → `HouseBrief`),
and so are the later ones up to 5, behind a switch that is off in the code's defaults and on in `Data/Config/Level.asset` while the hospitals are playtested; names below that the code does not have are proposals.

## The user's decisions (2026-12-20)

1. Rooms are the real sizes times 1.5 (each type's minimum still the smallest room its furniture fits in).
2. A smaller top floor: yes, try it.
3. Street wings first; loop wings after them (both built).
4. A hospital of N floors has N − 1 core (red) departments; a core takes 70–80% of its department.
5. Small, medium and large hospitals, chosen in the settings for playtests: the number of floors and the building's perimeter
   follow from the size, through the number of departments and rooms.

## Why

Today a hospital is made outline first (`PlanGenerator.Generate`):

1. `RoomProgram.Make` rolls a room program (types and areas per floor) that only sizes the footprint
   (`ProgramPlanner.FootprintArea`); `HospitalProfile` rolls the character and counts (exams, imaging, labs, theatres, day
   rooms, the emergency entrance, the lobby's front and depth, the lifts);
2. a mass of wings (`BlockMassPlanner.BlockMass`: figure8, comb, deep, pinwheel, campus, cross, stagger), the lobby, stair
   halls and lift cores reserved (`LobbyPlanner`, `LiftPlanner`), the spine and the light court (`HospitalSpine`,
   `HospitalCourt`), a block grid cut round them and corridors carved (`BlockPlanner`, `CorridorNetwork`);
3. the blocks split into rooms (`BlockZoner`), the spine's stretches named departments (`HospitalUnit`), rooms typed to fit
   whatever spaces came out (`BlockRoomTypes.TypeHospital`), galleries and atriums (`RoomTyper`), the sloped vent risers
   sealed (`RiserPlanner`), walls, doorways, pockets unshaped where they cut a room off (`OpeningPlanner`);
4. the plan is rejected if a room cannot be reached, or — for the first 8 of 16 attempts — if the floors' ways up fail
   (`LevelGenerator.DrawPlan`, `WaysUpOk`); 60 hospitals measured: 2.4 attempts on average, 36 of 60 retried at least once;
5. the level steps, each choosing its rooms with its own filter: the hatches (`HatchPlacer`), the main job, storage, the
   danger zones (`DangerZones`: three small cores in a hospital, up to two dead parts of up to three rooms), charging rooms,
   the hidden room, wards — with special rooms excluded by hand in each of them.

So the program comes first only as counts and a total area. Where a department goes, how big its rooms are and on which floor
are found after the geometry. The costs, from the hospital wayfinding work (`Docs/HospitalWayfinding.md`):

- a rule is met by luck and tested as a floor over sample houses (the lobby onto the main corridor in at least 70% of test
  hospitals, signs leading to their department in at least 90%); one change elsewhere (reserving the light court) reshuffles
  every later roll and the measured values drift towards the floor;
- rooms end up the wrong size for their purpose (a 33 m² pharmacy too small for its stock layout; consulting rooms 3–4 times
  the real size, `Docs/HospitalResearch.md`);
- special rooms leak into steps that did not know about them (a camera in a dead room, a red zone's machines in the court).

## The pipeline

| Stage | Decides | From |
| --- | --- | --- |
| 1. Brief | variant, departments, their rooms with sizes, the floor of each department, the order from the entrance, danger per department, the claims (main job, storage, hatches, exit, landmarks…) | the house seed only |
| 2. Massing | the mass of wings and which departments each wing holds, the footprint, the spine, stair and lift cores, the court, the riser strips, the outer doors | the brief |
| 3. Floor plans | each department's stretch, each room's rectangle, corridors, doorways, galleries | the brief + the massing |
| 4. Networks | crawl ducts and grates (`VentPlan`), stair holes, lift landings, the hidden room's illusion walls | the plans + the claims |
| 5. Level | hatches at their claimed rooms, zones from the brief, furniture, guards, doors' kinds, the site round the building | the plans + the brief |

Each stage reads only what the stages before it decided. New rolls take streams of their own: one `Salt` per stream
(the brief's: `BriefSize`, `BriefDepartments`, `BriefLandmarks`, `BriefDanger`, `BriefClaims`, `BriefCourt`, `BriefDead`; proposed for
the later stages: `MassWings`, `FloorLineup`), so a change in one stage
does not shift another's rolls (unlike today, where reserving a court reshuffled the corridors).

## 1. The brief

`HouseBrief` (pure, Core, `Scripts/Core/Level/Brief`; made by `HospitalBrief.Of(seed, building, danger)`): everything a
hospital is to have, before any geometry. It takes over what is rolled today in pieces. Its departments (`BriefDepartment`:
unit, floor, order, zone, core share) hold their rooms (`BriefRoom`: type, smallest, usual and biggest m², `DepthClass`,
`RoomNeeds`, `BriefClaim`, dead or not).

- **Variant**: `HospitalCharacter` and `ClinicRooms.SpecialtyOf`, by the house seed, as now; and all of `HospitalProfile`'s
  other choices (emergency entrance, lobby front and depth, two pairs of doors, visitor lifts, a bed lift), which
  `LobbyPlanner`, `LiftPlanner` and `OuterDoors` read today. `RoomProgram` stays for the other kinds of house; a hospital's
  program is the brief.
- **Departments**: the `HospitalUnit`s the variant has, each with its room schedule.
- **Room schedule**: per department, each room with a type, a count, a size range (min, preferred, max m²), a depth class
  (below) and flags: needs a window, no window, a second door, public, staff only. Optional rooms (an extra store, an extra
  office) are marked: they are what gives when a floor is full.
- **Size**: small, medium or large (below), which sets the floors, the departments and the room counts.
- **Floors**: the ground floor holds what the public and the ambulances reach (lobby and reception, outpatients, emergency with
  its own door, imaging, the pharmacy) and the back of the house (morgue, archive, stores, lockers); wards, intensive care,
  theatres and labs above, by the variant's rules; the theatres on the top floor. The rest are dealt biggest first to the floor
  least full for its size, then moved and swapped while that evens the floors (one footprint for all floors; the top one
  smaller, `TopFloorShare`); the administration, labs, more clinics and a ward may share the ground floor; two wards on one
  floor, or a ward on the ground floor, cost more. The number of floors comes from the size; every upper floor has at least
  two departments.
- **Order and danger**: the departments ordered by how far they are from the entrance: floor by floor, on the ground floor the
  outpatients first, the back of the house last. Danger per department: the outpatients round the lobby living (green); N − 1
  core (red) departments for a hospital of N floors (two floors: one core, four floors: three, as today's
  `DangerSettings.HospitalSpread` has), one on every upper floor (theatres, intensive care, labs, a ward… first), the first of
  them holding the main job, in a room of its own; the rest workshop (yellow); by `DeadChance`, up to two dead parts of up to three unclaimed rooms
  each, at the far end of the back of the house and of the last workshop department upstairs (`DeadParts`, `DeadPartRooms`,
  `DeadShare`; the zones step drops them, and the red, in a house before `DeadFromHouse` and `RedFromHouse`). With zones off the house is all
  yellow, but the cores are still chosen: the main job and the robots' rooms are in them. A core takes 70–80% of its department's floor area: its inner rooms; the rooms where the
  department meets its neighbours and the main corridor's mouth stay yellow, so a core is entered through a workshop edge.
  `DangerZones` stays for the other kinds; only the choice moves from rooms to departments.
- **Claims**: rooms the level needs, named here instead of found later:
  - the entry hatch's plant room by the lobby, its door on the corridor (`HatchPlacer.EntryHatch`);
  - the exit room: a wet room on the ground floor, far from the entry, which the crawl ducts can reach
    (`HatchPlacer.ExitRoom`); the way from the entry to the exit never crosses a core department;
  - the main job (vault or the hostage's cage), the storage room, the robots' charging rooms, the hidden room, and the control room in a
    workshop department below the top floor (never a core: the camera and hacking terminals stand in the yellow zone only);
  - the prison (user, 2026-12-21: every house always has one): a cell of its own (`RoomType.Prison`) in a workshop department,
    upstairs where there is one, below the top floor; no other house's brief yet — there `Prison.Ensure` turns a deep plain room into it;
  - the landmark per floor (café, waiting hall, light court), in the floor's first department that is no core.
  Later steps read the claims instead of filtering rooms with their own exceptions (`ChargingRooms`, `StorageRooms`,
  `HouseFeatures`, `FurnitureZoner`, `Wards`).

Example (a general hospital, 4 floors, about 5,600 m²):

| Floor | Departments, from the lobby outwards | Danger |
| --- | --- | --- |
| 1 (ground) | lobby + reception, outpatients (6 consulting, 2 treatment), pharmacy, imaging (2 X-ray, CT), emergency (own entrance), services at the back (morgue, archive, stores, lockers, the exit room) | green near the lobby, a dead part at the morgue's end |
| 2 | ward A (12 bedrooms round a nurse station), day room, café | the ward a core |
| 3 | intensive care (6 bays), ward B | intensive care a core |
| 4 | theatres (2 + recovery, scrub, sterile store), labs, administration | theatres a core with the main job; a dead part |

### Size

The size is a setting (Data/Config/Level → Building → Hospital Brief: `SizeWeights`, and `ForcedSize` for playtests), rolled
per house from the weights;
it decides the floors, how many departments and how many rooms in each, and with them the building's perimeter:

| Size | Floors | Departments | About |
| --- | --- | --- | --- |
| Small | 2 | 5–7: outpatients, imaging, pharmacy, services, one ward, theatres or labs | 2,500–3,500 m² |
| Medium | 3 | 8–10 | 4,000–5,000 m² |
| Large | 4 | 11–13: two wards, intensive care, theatres, labs, administration… | 5,500–7,000 m² |

The variant picks which departments within the count (a clinic: more consulting rooms, no emergency, no wards; an acute
hospital: emergency and imaging grow). Robot numbers and loot follow the size through the existing per-area settings; the
playtests tell which size plays best.

### Room sizes

Real sizes (`Docs/HospitalResearch.md`: consulting 13 m², treatment 10–14, a bedroom 18 for one bed / 28 for two plus a 5 m²
bathroom, a theatre 42–55, a recovery bay 10–12) are too small for our furniture and for players and robots moving through. The
brief's sizes are the real ones times 1.5 (consulting 20 m², a two-bed bedroom 42 + its 7.5 m² bathroom, a theatre 63–83),
and each type's minimum is also the smallest room its furnishing fits in (the pharmacy's stock layout needs 36 m²). One table
of sizes per room type, in the settings (Hospital Brief → `Rooms`: real smallest, usual and biggest m², the least for its
furniture, depth class, needs; `RoomScale` 1.5), not in code. The brief's rooms grow or shrink together, between their
smallest and biggest, to bring the building (rooms plus `CirculationShare` of corridors, cores and walls) into its size's range;
optional rooms go first when it is too big. A house whose rooms at their usual sizes fall short of its size by more than half a
department takes the next departments its character wants, before the floors are dealt (so every department gets its floor,
its zone and its claims). Then each floor's rooms grow or shrink so the full floors are equally full (the lobby counted on the
ground floor) and the top floor is `TopFloorShare` of one as far as its own rooms reach — smaller still if they cannot, its
terraces bigger; what that cannot even out gets a department's main room (optional) on the lightest full floor, spread over
its departments, beds, consulting rooms, labs and offices before stores. The landmarks have sizes of their own (`LandmarkArea` for the café and the
waiting hall, `CourtArea` for the court: real 24–56 and 36–80 m², as big as today's plans give them).

## 2. Massing

The building's shape comes from the brief (`HospitalBuilding.Plan` → `BuildingPlan`, stages 3 and 5): a street wing along
the street with the lobby on it, and up to three more wings off it. `HospitalMass` lists the shapes:

| Shape | Wings off the street wing |
| --- | --- |
| block | none: the street wing alone, thick (always a loop) |
| ell, tee | one back, at its far end or in its middle |
| jay | one forward, at its far end (the main door in a forecourt; at most `ForwardLength` 32 m) |
| u, f | two back, at its start and end, or in its middle and at its end; the court between them |
| quad | as u, but joined about at the longer wing's far end (`QuadTo` 26 m at most): a deep yard closed all round |
| zed, cross | one forward and one back, at the two ends or about across from each other |
| embrace | two forward, at its start and end: the lobby between them behind a forecourt |
| aitch | one forward, two back with the court between them |
| wye | two forward round the forecourt, one back in the middle |

A dental or eye clinic takes only the compact ones (block, ell, tee, jay, u, quad), a hospital any but the block
(`HospitalMass.Weight`: a weight for each of the two).

**The entrance** (`HospitalEntrance`, stream `Salt.BriefEntrance`, weights `StreetWingSettings.Entrances`): the lobby at the
front's corner; in the front's middle, a room or a wing on both sides of it (`BuildingPlan.LobbyAt`; the visitors' lift goes
with it, across the corridor, `LiftAt`; always in the embrace and the wye, elsewhere where the wings forward leave room);
or at the wing's narrow end (`Gable`): the main door in that end, the street along it, the house going back from it. The
stair core stays at the wing's start in all three.

Each shape comes in several layouts of its wings (which are loops, below). Every shape in every layout is really built —
a few milliseconds each — and the seed (stream `Salt.BriefMass`) picks among those that fit: no wing more than 4 m past
`StreetWingSettings.MaxWingLength` (66 m), no floor more than `MostFill` (a third) fillers, the fewest wings
without a room of the brief on some floor (`Bare`: a corridor to a far stair and nothing else read as empty; a back door left to
another department than the services counts as one more), all floors together at most
`ShapeWaste` (a quarter) bigger than the tightest (where no shape keeps to a limit, the nearest to it); first a name, by its weight (`HospitalMass.Weight`: the shapes that
seldom fit weigh more), then a layout, one with corridors that go round where any fits. Half the houses are turned over left
to right. So over many seeds no shape is much more than a fifth of the hospitals (user, 2026-12-21: the old generator's buildings
varied more; its seven masses were the measure).

Each floor's rooms, in the brief's order (departments in order, each department's deep
rooms first, then the biggest, its dead rooms last), are cut into the wings in order: the first ones on the street wing, the
back of the house on the wings away from it. The cuts keep the sum of the wings' longest floors least; a cut inside a
department costs 6 m of wing (`SplitCost`), so a department runs on into the next wing only when that saves more. Each
wing's length then follows from its longest floor. A wing is laid out in one of two ways:

- **Street**: one main corridor along the wing, rooms either side. Each side keeps one depth along the wing
  (the front standard, the back deep where a department on that wing, on any floor, has deep rooms), so a room's area is its
  width; deep rooms on the deep side, the rest to the side that would end sooner. Where another wing stands against a side,
  a room that needs a window lets one that needs none go there first, or goes to the other side.
- **Loop**: two corridors round a core of one or two rows of inner rooms (`BuildingWing.CoreRows`): what wants no window
  (stores, utilities, the nurses' posts, the control room, the charging rooms) goes there first, consulting rooms and offices where the core would
  end no later than the facades (not the emergency department's); a corridor crosses the core every `LoopCross` 24 m and at the
  street wing's start, the far stair hall closes the loop. Real ward floors. Named "loop" here because `BlockScheme.Racetrack`
  is the office's scheme and this is the hospital's own (`house-kinds-own-layouts`).

The court is the open yard between two wings back when the building has them (only a house whose brief has a court takes such
a shape); a corridor past it joins the two wings on every floor below the top (`BuildingPlan.Bridge`, `BridgeFrom`), so the
corridors go round it. Otherwise the court is a ground-floor room on a wing, as the brief has it.

### Depth classes

A side of a corridor keeps one depth along a department, so rooms on it differ only in width:

| Class | Depth | Rooms |
| --- | --- | --- |
| Shallow | 4–5 m | stores, utilities, offices, consulting rooms |
| Standard | 6–7 m | bedrooms with their bathroom, treatment, labs, the pharmacy |
| Deep | 8–10 m | theatres, CT, the morgue, the café, the waiting hall |

With the depth fixed, a room's area is its width: a 24 m² consulting room at 6 m deep is 4 m wide. A department's length is the
sum of its rooms' widths, split between the two sides; a wing's length is the sum of its departments'. That is why the outline
follows from the brief and needs no retries. A department with deep rooms on a wing of shallow ones takes the deep side of
that wing along its whole stretch (the wing's depth is the deepest side its departments need); where that would leave the other
floors' rooms on that side too deep, the deep rooms go to the wing whose depth already fits them.

### One footprint for all floors

The plan is one grid and one footprint for all floors (`HousePlan`, `PlanContext.Footprint`); stairs, lifts and the spine
stack. So:

- the floor that needs the most length on a wing sets that wing's length; the other floors have spare length there;
- the rooms beside spare length widen into it, up to `StreetWingSettings.Overgrow` (a third) past their biggest
  (`HospitalBuilding.Stretch`: fewer, roomier rooms; user, 2026-12-21: too many empty rooms); the rest is filled with filler
  rooms of the department beside it (`FillerType`: rooms of its own work by turns — treatment, day and staff rooms, offices,
  meeting rooms; in a loop's core treatment, lockers, meeting, one store in five, staff rooms; from `FillerLeast` to
  `FillerWidth` wide each), a niche where no room fits. This is
  about a tenth of a floor's whole area (a sixth of its rooms'), the top floor's too (it is built smaller, below). Moving a department up or down in the brief when a floor
  has much to spare is not built;
- the top floor is smaller than the ones below (built): the floors below the top set the footprint, the top floor's rooms
  fill the wings in order — the street wing first, each as far as the floors below make it, 2 m short of it
  (`TopSlack`: what it lays out may come out longer than it estimates), a department cut only where that saves more than a
  split costs — and the street wing is built over whole all the same (its far stairs are the top floor's second way down,
  far from the first), what its rooms leave filler; each wing back past its rooms (`BuildingWing.TopLength`) is a roof
  terrace (`WingSpaceKind.Terrace`) up to its far stairs, which rise onto it as a stair house; a wing back may have no top
  floor at all (its terrace reached through the
  corridor to it or over the next terrace), except the first wing off the street wing, whose beds' lift always comes up; a terrace
  shallower than 4 m (a fire ladder's gap in its railing) is built over. The top floor comes out about four fifths of the one below in a medium
  hospital, seven tenths in a large one (about a seventh of it filler), as the brief's top floor at `TopFloorShare` asked; a
  small hospital's two floors hold about as much each (the brief keeps the top floor of two whole, the ground floor having
  the lobby besides), so its top floor is as big as the ground floor, seldom a terrace. A loop is closed by a crossing before
  its terrace. The terrace is a place to cross: open air, a different view, the way round
  to the far stairs; `LevelBuilder` builds a roof over the part of a floor with nothing above it and a parapet round the
  terrace (stage 4). The brief puts on the top floor the departments that fit what is left (theatres, labs,
  administration).

Fixed points, placed by the massing: the lobby on the street front; stair cores at the ends of the spine and by the lobby (at
least two ways down from every floor, far apart: today's `WaysUpOk` becomes this rule); lift cores by the lobby (visitors) and
on the clinical side (beds), their landings opening onto corridors (`LiftPlanner.Seal`); the outer doors, the emergency door into
the emergency department (`OuterDoors`). Departments fill the stretches between fixed points; one may be split round a core, never
by another department. As built in stage 3: the stair core at the street wing's start on its back side, the visitors' lift by it or across from a lobby in the middle,
a stair core across every wing's far end, the beds' lift at the start of the first wing off the street wing; a corridor through the street
wing's side to each wing off it; the doors to the street (`BuildingPlan.Doors`): the lobby's, the emergency department's
first room with a facade, the back of the house's last living room with one. The sloped vent risers' strips stay with
`RiserPlanner` on the level's plan (stage 4), reserved before any wall as now.

## 3. Floor plans

On each floor, in each wing, each department gets its stretch in the brief's order, and its rooms are lined up on the two sides
by depth class and flags: rooms that need a window on the facade side, rooms with no window on the court or core side, public
rooms on the main corridor, staff rooms behind. Doors: one per room onto the corridor, a second where the schedule says (a
theatre to its scrub room, a bedroom to its bathroom). Galleries over the court and atriums (`RoomTyper.Galleries`,
`RoomTyper.Atriums`) as now. Rooms are rectangles, so no pocket cuts a room off and the unshaping loop is not needed.

The checks of today become construction: every room touches a corridor, so none is unreached; the cores' places make the ways
up. One check is left: every required room of the brief got a place of at least its smallest size; when it fails, the brief
drops an optional room or moves a department, instead of the whole plan being redrawn.

## 4. Networks

On the finished plans: the crawl ducts over the ceilings and their grates (`VentPlan`: the arrival room to the exit room first,
which the exit claim makes possible), stair holes, lift landings, the hidden room's illusion walls at the claimed room.

## 5. Level

The level steps after the plan stay (`LevelGenerator`'s steps from the hatches on), with three changes: the hatches go to their
claimed rooms; each room's zone comes from its department's danger; the steps that pick special rooms read the claims. The
site round the building (`YardPlan`, `EntrancePorch`, `CityPlan`) reads the building's bounds as now.

## What changes

| Today | Becomes |
| --- | --- |
| 16 plan attempts, the first 8 held to `WaysUpOk` | one plan: stair cores at fixed points, every room on a corridor |
| `RoomProgram` and `HospitalProfile` rolled separately, departments found after the geometry | `HouseBrief` (for hospitals; `RoomProgram` stays for other kinds) |
| `BlockRoomTypes.TypeHospital` typing rooms after the fact, `KeepReachable`, `JoinScraps`, the unshaping loop | rooms typed in the brief, placed by type, rectangles on corridors |
| `DangerZones` choosing cores and dead parts room by room in a hospital | danger per department in the brief (`DangerZones` stays for other kinds) |
| exclusion lists in `ChargingRooms`, `StorageRooms`, `HouseFeatures`, `FurnitureZoner`, `Wards` | claims in the brief |
| floors in tests (lobby onto the main corridor in ≥ 70%, signs right in ≥ 90%) | tests of facts (the lobby is on the spine, every sign is right) |

What stays: the wayfinding work (department colours, signs, floor numbers, landmarks: `Wayfinding`), the furnishing, the
level steps, the code shared with other kinds (`BlockMassPlanner`, `LobbyPlanner`, `FloorZoner`, `DangerZones`, `RoomProgram`),
and every other house kind's own layout.

## Stages

Each stage keeps the full test set green; the old hospital path stays until the new one passes the hospital and wayfinding
tests, then its hospital-only parts go.

1. **The brief** (pure, no geometry) — built: `HouseBrief` from the seed for every hospital variant, with tests
   (`HouseBriefTests`: sizes, rooms within their sizes and their furniture's, even floors, order, danger, claims,
   determinism, the variant's counts).
2. **One wing, one floor** — built as a plan, then grown into stage 3 (one wing per floor of different lengths could not stack).
3. **The whole building** — built as a plan: `HospitalBuilding.Plan` → `BuildingPlan` (the wings, each floor's rooms, fillers,
   corridors, lobby, cores and niches as rectangles, the doors to the street, the court between two wings), all sizes;
   `BuildingPlanTests`; pictures `PlanPictures.WriteHospitalBuildings`. The vent risers moved to stage 4.
3b. **The smaller top floor** — built as a plan: the top floor fills the wings in order, roof terraces past it with the far
   stairs rising onto them (`BuildingPlanTests.TheTopFloorIsSmallerItsTerracesAtTheWingsFarEnds`); the parapets and roofs
   are stage 4's.
4. **Into the level** — 4a built behind a switch (`BuildingSettings.ProgramFirstHospitals`): `BuildingLevel` turns the
   building into the level's `HousePlan` one cell for one — each space a room with its brief type, department and
   landmark, a floor's corridors one room, the stair cores halls — a stair wherever the hall above is one, at a core's two
   places floor by floor in turn (a far core's two facade ends; the street wing's start core, twice a far core's length,
   its two halves), against the facade, its flights running in — a lift's place sealed round its well (`PlanLift`, its doors by `LiftPlanner.Doorways`),
   niches sealed, the court a room open to the roof, the vent risers by `RiserPlanner`; doorways: one per room onto the
   corridor (narrow where its wall there is under 3.6 m; open for the lobby, the stair halls, the nurse stations, the café and the waiting
   hall), the court's into the room beside it of its department, the street doors at the building's. `LevelGenerator` takes
   the brief's floors and profile and draws that one plan (no attempts, no fallback); every later level step runs on it as
   on today's. Then the ways from room to room (`FloorDoorways.Passages`; user, 2026-12-21: no holes and paths between rooms):
   a second door for an inner room with the corridor on two sides, and the settings' budget of doors, breaches, holes, windows
   without glass, vents and slots between neighbours (`LoopsPerRoom`, `VentsPerRoom`, `SqueezesPerRoom`), one in a room under
   28 m², three in a bigger one; none into a room the brief names, a theatre, a scanner, the morgue, the pharmacy, the archive or a plant room, only crawl ways into a
   bedroom, a nurse station or a utility room. Bare rooms are filled once more at a narrower aisle (`WallFurnisher.LineBare`).
   `ProgramFirstHospitalTests` (whole levels: every room reached, stairs in their halls, lifts, the main door, the brief's
   rooms).
   4b, built: the terraces walkable (user, 2026-12-21: gas out there like the street, a fire ladder down from each, robots
   go out on them) — `HousePlan.Terraces`, the floor below's roof under them, railings round their open edges
   (`TerraceRails`), a door onto each from the top floor's corridor and from its stair house (the wing's far stairs rise into
   a hall on the top floor), a fire ladder up from the street (`PlanFireLadder`, a lid-less `ShaftLadder`, the city's fire
   ladder for its rungs), `LevelLayout.IsInside` by the point's own floor; the builder's roofs over any floor with less
   above it; vent risers between every floor pair (`PlanContext.RiserRuns`: a slope's strip through a row of rooms along a
   facade where no one room holds it; through bedrooms, whose windows it takes, only where nothing else holds one;
   `ProgramFirstHospitalTests` checks its 12 houses).
   The brief read by the level steps: a room knows its department and claim (`PlanRoom.Claim`, `HousePlan.Claimed`); the
   entry hatch, the exit (the arrival tunnel turned so the sewer's passage can come up in its room: `Basement.YawUnder`), the main job (vault
   or cage), the storage room, the hidden room (on its facade, no window in it), a charging room in every core (the settings'
   yellow one found as before) go to their claimed rooms, and no other step takes one; the zones are the departments'
   (`DangerZones.FromBrief`), the house's number still deciding whether there are red and dead rooms. For it the brief
   gives the main job, the charging rooms and the storage room rooms of their own size (`MainJobArea`, `ChargingArea`,
   `StorageArea`), not the core's biggest room: a theatre's floor is taken by its table. The brief's
   other stores stay stores, their doors like any other room's. A wall too short for the 2.4 m window has the narrow one (1.2 m, from 2.4 m of
   wall: `LevelGeometry.WindowCuts`, `LevelArt.WindowNarrow`). Left: the switch on by default.
5. **Loop wings and more shapes** — built as part of `HospitalBuilding` (above, "Massing"): loops, wings forward, the corridor
   past the court, the shape picked among all that fit (`BuildingPlanTests.TheCorridorsGoRoundInNearlyEveryHospital`,
   `ALoopsInnerRoomsDoWithoutAWindow`, `TheBuildingsTakeManyShapes`). Still long: straight corridors of 50–65 m, half
   as long again as the old generator's.
6. **The old hospital path removed**: the spine carving, `TypeHospital`, the hospital exceptions in the level steps; the floor
   tests turned into fact tests. Shared code stays.

## Open questions

- The size table's numbers (floors, departments, areas) are a first guess, to be tuned by playtests.
