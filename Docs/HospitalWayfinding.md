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
| C | **Wayfinding marks**: a colour per department (the corridor band, door frames, a floor line along the spine), hanging signs with arrows at the spine's crossings (departments, stairs, lifts, exit; ru + en), big floor numbers in stair halls and lift lobbies | decor, `WallThings`, strings |
| D | **A landmark per floor** on the spine: a light court, a waiting hall, a café or a chapel — one memorable place seen from the corridor | planner + furnisher |
| E | **"You are here" boards** at the lift lobbies and stairs: the floor's department plan; reading one marks it on the map | prop + `ExplorationMap` |

Order: A1, A2, then B, C, D, E. Every part is gated on the hospital and draws no roll from another kind's stream
(`house-kinds-own-layouts`); new rolls get their own `Salt`.

## Status

- A1, A2 — done (2026-12-20): stacked stair halls, `HospitalSpine` on every floor; the full test set green.
- B — done (2026-12-20): the spine cut at its forks into stretches of 14 m at the most, every floor split into the same
  5–11 parts (a part under 90 m² joins a neighbour); each part of a floor is one `HospitalUnit` — the ground floor's
  outpatients round the lobby, diagnostics, services (the back of the house), emergency; above the ward, intensive care,
  the theatres, a teaching hospital's labs; a part nobody took is the administration's offices. 30 hospitals: 78% of the
  rooms that belong to a department stand in its part. `PlanRoom.Unit` is what C colours and signs. Next: C.
