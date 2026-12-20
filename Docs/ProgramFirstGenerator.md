# Program-first generator (design, 2026-12-20)

The user's decision of 2026-12-20: decide what the house holds first and build the building around it, instead of drawing an
outline and fitting rooms into it. Hospitals first. Stage 1, the brief, is built (`HospitalBrief.Of` → `HouseBrief`, nothing
reads it yet); the later stages are design, and names in them that the code does not have are proposals.

## The user's decisions (2026-12-20)

1. Rooms are the real sizes times 1.5 (each type's minimum still the smallest room its furniture fits in).
2. A smaller top floor: yes, try it.
3. Street wings first; loop wings stay in the plan.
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
  them holding the main job; the rest workshop (yellow); by `DeadChance`, up to two dead parts of up to three unclaimed rooms
  each, at the far end of the back of the house and of the last workshop department upstairs (`DeadParts`, `DeadPartRooms`,
  `DeadShare`; `DeadFromHouse` needs the house's number, which the brief does not take yet). With zones off the house is all
  yellow, but the cores are still chosen: the main job and the robots' rooms are in them. A core takes 70–80% of its department's floor area: its inner rooms; the rooms where the
  department meets its neighbours and the main corridor's mouth stay yellow, so a core is entered through a workshop edge.
  `DangerZones` stays for the other kinds; only the choice moves from rooms to departments.
- **Claims**: rooms the level needs, named here instead of found later:
  - the entry hatch's plant room off the lobby (today `HatchPlacer.EntryHatch`);
  - the exit room: a wet room on the ground floor, far from the entry, which the crawl ducts can reach (today
    `HatchPlacer.ExitRoom`); the way from the entry to the exit never crosses a core department;
  - the main job (vault or the hostage's cage), the storage room, the robots' control and charging rooms, the hidden room;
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

The building's shape comes from the brief. Today's seven hospital masses stay — they are what makes two hospitals look
different from outside — but the order is reversed: the mass is chosen first, the brief's departments are dealt to its wings
(public ones on the wing with the street front, wards on the long facades, the back of the house on the wing away from the
street), and each wing's length then follows from the departments on it. A wing is laid out in one of two ways:

- **Street**: one main corridor along the wing, rooms either side. The first to build.
- **Loop**: two corridors round a core of support rooms (stores, utilities, stairs, lifts), rooms with windows outside; real
  ward floors. Named "loop" here because `BlockScheme.Racetrack` is the office's scheme and this is the hospital's own
  (`house-kinds-own-layouts`).

The court stays a choice of the massing (inside a U, a ring or between wings, as `HospitalCourt` does now on the spine).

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
- spare length is filled in order: the department's optional rooms, fillers of its kind (stores, offices, staff rooms), a wider
  waiting area or day room; spare of more than about 15% on a floor sends a department up or down in the brief, before any
  geometry;
- the top floor may be smaller than the one below: whole wings or the ends of wings left off it. The roof of the floor below
  is then a terrace there, with a parapet (and, where the top floor's doors open onto it, a way out onto it: open air, a
  different view, a way round). This needs a footprint per floor: the plan keeps one grid but each floor its own footprint,
  `LevelBuilder` builds a roof over the part of a floor with nothing above it, and the site and the view from outside read
  the shape per floor. Stair and lift cores stand inside the smallest floor's footprint, so they still stack; the brief puts
  on the top floor the departments that fit what is left (theatres, labs, administration).

Fixed points, placed by the massing: the lobby on the street front; stair cores at the ends of the spine and by the lobby (at
least two ways down from every floor, far apart: today's `WaysUpOk` becomes this rule); lift cores by the lobby (visitors) and
on the clinical side (beds), their landings opening onto corridors (`LiftPlanner.Seal`); the sloped vent risers' strips beside a
plain facade room on every floor (`RiserPlanner`, reserved before any wall); the outer doors, the emergency door into the
emergency department (`OuterDoors`). Departments fill the stretches between fixed points; one may be split round a core, never
by another department.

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
2. **One wing, one floor** — the plan built: `StreetWing.Plan` lays a floor of the brief out as one street wing (`WingPlan`:
   the lobby, cores, rooms and spare as rectangles; `StreetWingTests`; pictures `PlanPictures.WriteHospitalWings`). Still to
   do: the wing turned into a `HousePlan` floor (rooms, walls, doors onto the corridor) behind a switch, so the game can walk it.
3. **The whole building**: the masses with departments dealt to wings, the shared footprint and its fillers, the cores, risers,
   outer doors, the court, all floors; small, medium and large.
3b. **The smaller top floor**: a footprint per floor, the roof terraces and their parapets, the builder's roofs.
4. **Into the level**: hatches, zones and claims read from the brief; the switch on for hospitals.
5. **Loop wings**.
6. **The old hospital path removed**: the spine carving, `TypeHospital`, the hospital exceptions in the level steps; the floor
   tests turned into fact tests. Shared code stays.

## Open questions

- The size table's numbers (floors, departments, areas) are a first guess, to be tuned by playtests.
- Whether the terrace is a way in or out (a hatch, a ladder) or only a place to cross: decided when 3b is built.
