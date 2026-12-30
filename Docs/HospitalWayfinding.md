# Hospital wayfinding

From the user's playtest of 2026-12-20: in a hospital players easily get lost — partly its size, partly no landmarks, partly
too many rooms shuffled around. The user's decisions: build all five parts below, keep the hospital's size (4500–6400 m²,
3–4 floors), and keep the floors different — **the same spine on every floor, rooms of their own**.

## Why players got lost (the plan before this work)

- Every upper floor cut its own blocks and grew its own corridors from the stair it arrives at (`BlockPlanner.PlanFloor`,
  done after "one floor four times", 2026-11-26), and the stairs did not stack: each stair hall was drawn near the one below
  with a little play (`LobbyPlanner.ReserveHalls`). Only the lifts stood at the same place on every floor.
- No main corridor: the corridors grew from the lobby to whichever block was cheapest next, plus four loops (`CorridorNetwork`).
- Room types were rolled block by block over the whole floor (`BlockRoomTypes.TypeHospital`): no part of a floor had an identity.
- One finish for the whole house (`HospitalProfile.FinishOf`); no signs, no room or floor numbers; the map only at terminals.

## The parts

| Part | What | Where |
| --- | --- | --- |
| A1 | **Stairs stack**: a hospital's stair core is two halls side by side, the same two on every floor — floors 0→1, 2→3 in one, 1→2 in the other; the extra stairs the same | `LobbyPlanner.ReserveHalls`, `ExtraHalls` |
| A2 | **The spine**: one main corridor (3 m) drawn once per house — from the lobby to every stair hall, every lift landing and down every wing of the mass, long straights, few turns, kept off the facade — and laid on every floor; each floor cuts its blocks on either side of it (no block across it) and grows its own side corridors from it, with fewer loops | `HospitalSpine` (new), `BlockPlanner.PlanFloor` |
| B | **Departments**: the floor's parts between the spine's branches are its departments (admissions, imaging, a ward, labs, theatres…); a department's rooms are typed together in its part | `BlockRoomTypes.TypeHospital` |
| C | **Wayfinding marks**: a colour per department on a stripe along the corridor's walls, hanging signs with arrows where corridors meet (departments, stairs, exit; ru + en), a floor number beside every stairwell door; the corridors and the lobby joined straight | `Wayfinding`, `WaySign`, `FloorSign`, `WaySignPlacer`, `FloorDoorways.JoinCirculation` |
| D | **A landmark per floor** on the main corridor, open to it: a café or a waiting hall by turns up the floors (D1); a light court through the floors (D2) | `BlockRoomTypes.PickLandmark`, `LandmarkFurnishing`, `FloorDoorways` |
| E | **"You are here" boards** at the lift lobbies and stairs: the floor's department plan; reading one marks it on the map | prop + `ExplorationMap` |

Order: A1, A2, then B, C, D, E. Every part is gated on the hospital and draws no roll from another kind's stream
(`house-kinds-own-layouts`); new rolls get their own `Salt`.

## Status

- A1, A2 — done (2026-12-20): stacked stair halls, `HospitalSpine` on every floor; the full test set green.
- B — done (2026-12-20): the spine cut at its forks into stretches of 14 m at the most, every floor split into the same
  5–11 parts (a part under 90 m² joins a neighbour); each part of a floor is one `HospitalUnit` — the ground floor's
  outpatients round the lobby, diagnostics, services (the back of the house), emergency; above the ward, intensive care,
  the theatres, a teaching hospital's labs; a part nobody took is the administration's offices. 30 hospitals: 78% of the
  rooms that belong to a department stand in its part. `PlanRoom.Unit` is what C colours and signs.
- C — built (2026-12-20), not yet played:
  - `Wayfinding.Of(layout)` (Core, hospitals only) colours every corridor cell with its department: a cell beside a
    department's room takes it, the rest by the nearest. A stripe over a corridor's handrail (`WallFaceDecor`; to the rail itself
    before 2026-12-29, three loud colours to a corridor) is cut into runs of one colour, none under 1 m, and `StyleKit.UnitBands` paints each run (`Paint_Unit_*`).
  - Signs: where lanes meet (corridor wider than 4 m both ways), every lane leaving it (3 m or longer) gets a hanging
    sign at its mouth, read by whoever comes along it. Rows: each department, the stairs and (ground floor) the exit,
    with the arrow along the shortest walk (corridors, lobby, stair halls; between rooms only through doorways), at most
    five, none for what is already in sight. `Wayfinding.Follow` walks the arrows; 30 hospitals: 95% of the
    department rows lead there.
  - One design of signs a house (2026-12-29, the user's references; `HospitalProfile.SignsOf`, `SignDesign`), the one
    that goes with its finish (2026-12-30): blue or claret in an aluminium frame, satin grey between black ends, sage or teal
    with round corners — room plates, hanging signs and floor numbers alike, a
    prefab each (`LevelArt.WaySigns/FloorSigns/RoomPlates`, `WayfindingBuilder`). A department's row on a hanging sign
    also says which rooms are there (`RoomPlates.RangeOf`: 201–212). Doorway strips are pale grey rubber (`HouseLook.Threshold`).
  - A floor number (`FloorSign`, "1 этаж" / "Floor 1": the ground floor is the first) beside each stairwell door: 80–90%
    of them; a stairwell whose opening takes its whole short wall has none. The ducts leave a gap where a sign hangs.
  - `FloorDoorways.JoinCirculation`: a hospital's corridors, lobby and stair halls are joined directly wherever they
    share a wall (a door, else an arch), so the lobby opens onto the main corridor (37 of 40; the rest share no wall).
  - Not done: door frames in the department colour and a floor line along the spine.
- D1 — built (2026-12-20), not yet played (the user chose a waiting hall, a café and a light court, each open to the
  corridor): `PlanRoom.Landmark`. On each floor, right after the theatres and before the departments take their rooms,
  `PickLandmark` takes the room with the longest wall on the main corridor (the 3 m main way the corridor network carved;
  at least 4 m of wall, 28–90 m², 4 m deep) nearest the floor's stairs, a lounge by type; a café or a waiting hall by turns
  up the floors, which first by the house (`Salt.Landmarks`). Its walls onto corridors stand open, the whole wall
  (`FloorDoorways.OnLandmark`). `LandmarkFurnishing`: the café's counter with the coffee machine (and its fridge), round
  tables with chairs, plants; the waiting hall's television with a row of seats, rows back to back or a round bench
  planter in the middle, plants, a water cooler. 30 hospitals: 97% of the floors have one, 98% of them open and furnished.
  The plan pictures show them (café brown, waiting hall gold).
- D2 — built (2026-12-20), not yet played: the light court (`HospitalCourt`). Six hospitals in ten (by the house) try for
  one: a rectangle 8–12 m along a straight run of the spine's trunk and 6–10 m deep, just past the main way's band, clear
  of the lobby, every floor's stair halls and the lifts by a metre, with 4 m of rooms behind it — where no such place is,
  against the facade. It is a block of its own on every floor (`BlockPlan.Courts`, reserved in `BlockPlanner.PlanFloor`:
  nothing cuts it, no corridor crosses it), its ground-floor room `Fixed` (no scrap joins it) and open up to the roof
  (`RoomTyper.Atriums`: a hospital's court all its floors); the ground floor's landmark (`Landmark.Court`, then no café or
  waiting hall there), open to its corridor, a garden (`LandmarkFurnishing`: round benches round planters, planters
  between benches, planter walls, benches, a sculpture); every floor above looks down into it over a gallery along the
  main corridor. 40 hospitals: 18 have one, every one to the roof, with its galleries. Landmarks are kept out of the
  charging and storage rooms, the hidden room and the features' rooms, and out of the zones' furniture swap (they stay
  what they are). The garden is no way: a room beside it still opens onto a corridor (`ReachCorridors`, `KeepReachable`). Not done: signs whose way runs through a stair hall read as "the lane ends" to `Wayfinding.Follow`
  (91% reached with courts, 95% without; the test holds 90%).

## Room plates (built 2026-12-29)

Every room behind a door off a corridor, the lobby or a hall has a plate by its door: a number (the storey and two digits, along
the corridors, a department's rooms in a row), what the room is, a strip of its department's colour. Rules: `RoomPlates`, names:
`RoomTitles`, texts: `room.*` in `level.csv`. Whose an examination or treatment room and an office is — a cardiologist's, an
infusion room, the accounts — is dealt once a house by `HospitalPosts` (`PlanRoom.Post`), and the furniture follows it too. What the robots took keeps its former room's plate (below); the hidden room has none.

## Signs of the building (built 2026-12-30)

The user: the signs looked like something from outside the game, a prison had an "Isolation room" plate, some signs should be
damaged, and rich hospitals write the doctor's name.

- **Drawn with the scene.** Letters, strips and arrows are lit by the room's own lamps (`Art/Shaders/SignInk.shader`), scratched
  where the plate is, under the same anti-aliasing; before, they were laid over the finished picture and dimmed once a second.
  A plate throws a soft shade on its wall and gathers dust. The marks are pictures of `Tools/Art/generate_sign_marks.py`.
- **The house's colours.** The design goes with the hospital's finish and its handrails (`SignDesign`, `HospitalProfile.FinishOf`).
- **The robots' rooms** keep what the hospital had there (`RoomTitles.Former`, by department and seed); 30 % of these plates are
  crossed out or stamped by the robots (`SignWear.MarkShare`): few, because the mark gives the room away.
- **Names** (`HospitalNames`, 40 made-up people, keys `person.N`): surgical and teaching hospitals and the clinics have a strip under the
  plate, of the others two in ten; half have a handwritten paper card, the rest nothing.
- **Damage** (`SignWear`): 10 % of the plates where names are on strips, 26 % elsewhere — askew, a letter off, cracked, hanging on
  one screw, gone with its pale patch and screw holes. Direction signs stay readable: at most 1.7° askew and one or two letters off a row.
