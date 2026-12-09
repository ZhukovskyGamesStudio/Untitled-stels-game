# House zones: what george built and what is left of the plan

Review of 2026-12-07, after merging `george` into `sasha` (commit 9744307c). It compares george's three commits —
5acee65e (docs), 19ca7e62 (Z1), f11b8b66 (Z2) — with sections 5–8 of [LevelRefinementPlan](LevelRefinementPlan.md)
and items L2 and L3 of the [Backlog](Backlog.md). The world and the user's decisions: [HouseZones](HouseZones.md).

**In short.** George gave the zones a reason in the world and a look: why each part of the house is dangerous and how
that shows. The gameplay half of the plan is mostly still open: zone shares by house number and team size, doors,
terminals and the objective by zone, the robot leash, alarm tiers, the exit by walking distance and two ways into the
core. Nothing from Z1–Z2 has been played yet; `HouseZones.md` itself says Claude made these choices and play is what
checks them.

## What george added

### The world (`Docs/HouseZones.md`, from the user's voice brief)

An AI is rebuilding the city right now; a zone says how far that part of the house has been converted.

| Zone | What it is | Who is there |
| --- | --- | --- |
| Living (green) | as people left it | a few servants |
| Workshop (yellow) | half sorted, work going on | guards, sensors |
| Core (red) | what the machines took the house for: best loot, most danger | the strongest guards |
| **Dead (new)** | ruined, half flooded — not worth the robots' effort | renegades |

The safe zone works like Payday's, but through the world: robots can't get there (sewer, squeezes) or have no reason
to (dead rooms); during an alarm they search some of those places. Rejected: an alarm running along wires, a zone
that turns red after an alarm, a hospital that still heals, signs and airlock doors.

### Z1 — zones in the generator

Before the merge, `sasha` already had per-room zones (by depth from the entry, with jitter), the robot zone table
(`RobotRoster.ZoneOf`) and the servant/renegade factions. George changed:

- **Connected regions.** The core grows from the house's "heart" (`DangerZones.HeartType`): the vault, else the deepest
  room of the house's own kind — hospital: operating, imaging, labs; offices: server and control rooms; garage: the
  workshop; warehouse: storage. Apartments have no heart type. Core up to `RedShare` 0.2, workshop the rooms nearest
  the core up to `YellowShare` 0.4, living the rest; the entry and its neighbours are always living, and the way out
  never enters the core.
- **Dead parts.** Up to 2 parts of 3 rooms, at most 10 % of the floor, in 80 % of houses; far from the core, dead
  ends first, on one floor; flooded with chance 0.6 on the ground floor. Never the way out, a corridor, the entry,
  the exit, the vault, storage, charging, control or the hidden room.
- **Robots.** Servants avoid dead rooms but search them for 60 s after an alarm and while a guard is hunting. A
  renegade lives in a dead part; a part without one gets one with chance 0.75. No traps, sensors or cameras in dead
  rooms.
- **Loot:** living 0, dead 4, workshop 6, core 14 (a flat bonus).
- **Zone furniture swaps pieces in place:** workshop 35 % stock, core 65 % the kind's machines with cable growths,
  dead 20 % junk. Walkability, windows and the point of interest stay as without zones.
- **Light:** workshop cold white, core teal and 20 % darker, dead rooms' lamps off for good.
- **Look:** rubble, scorch, mould, puddles and leaks in dead rooms; a metal strip in doorways between zones.
- **Not done:** notes, zone sound, switchboards and relays, wet footsteps (the water has no collider), dead on the map.

### Z2 — called robots don't bunch up

The radio passes a point just ahead of where the player ran (on the navmesh). The nearest responder goes to the
point, the next ones to its room's doorways, the rest stand around it from their own side. Same for radio calls and
alarms; only robots that will really come get places. Rules: `BackupPlan`; numbers: Level → Security → Backup.

### Our fixes during the merge

- The gallery over the garage workshop is lit and zoned with the hall (`RoomLighting.LitBy`, `DangerZones.Galleries`):
  a red hall gives a gallery that is a passage yellow; dead does not spread.
- The ceiling test (`CeilingPiecesAvoidStairHolesAndLamps`) skips floor threshold strips.

## Against the plan

✅ done, ⚠️ partly or differently, ❌ not done, ❓ not checked.

| Plan item | Status |
| --- | --- |
| Zones are connected parts of the house | ✅ grown room by room from the heart, not by wing |
| Entry in a low zone, exit in low or medium | ✅ |
| A hard zone never on the only route | ✅ the way out never enters the core |
| Order by walk: low → medium → hard, a second low zone at the far end to breathe | ⚠️ the order roughly holds; dead parts partly play the breathing role |
| **Two ways into the core** (a gate and a hidden one) | ❌ |
| Zones follow the building kind (table in §5) | ⚠️ heart types exist, but garage and apartments differ (below) |
| **Zone shares change from house to house** (low 45 → 25 %, hard 15 → 35 %) | ❌ fixed 20 % and 40 % |
| **Team size changes the zone mix** (L3) | ❌ |
| Robots by zone | ✅ zone and faction tables (ours, from before the merge), renegades in dead rooms |
| Traps by zone | ✅ none in dead rooms, few in living |
| Loot by zone | ⚠️ a flat bonus, not "best of 2–3 draws, a rare per core"; the quota without the core not checked |
| Charging room medium or hard | ✅ |
| **Terminals, objective, points of interest by zone** | ❌ |
| **Doors and locks by zone** | ❌ |
| Light by zone | ⚠️ tints instead of the plan's "core mostly dark, lit by the robots' own glow" |
| How a player knows: thresholds, growths, map tint, sound | ⚠️ threshold strip and cable growths yes; no map tint, no sound |
| **Robot leash** (chase ≤ 15 m outside its zone) | ❌ |
| **Alarm tiers** (living: local; core: wakes the zone and locks its gates) | ❌ Z2 changes how robots arrive, not who comes |
| Utility robots never hurt | ❓ |
| The repairer puts back what players changed | ⚠️ `Repairman` is in the roster; what it does not checked |
| A slot for non-robot hazards | ❌ the water is visual only |
| §7: classes `HazardZones`, `ZoneRules`, `WalkDistance` | ⚠️ not made; built on `DangerZones`/`DangerSettings` — §7 of the plan is out of date |
| **Step 2: exit by walking distance (≥ 120 m), two ways** | ❌ untouched |

Added beyond the plan: the world, the dead zone with renegade lairs, safe places searched on alarm, zone furniture
swaps, backup spread (Z2), the table of what the machines do in each kind of house.

## Where they disagree

1. **The garage's core is the workshop hall.** The garage's heart is the two-storey workshop, which usually comes out
   red and covers most of a small garage. The plan has the hall medium and keeps red for the body shop, scrap press
   and armoured store. Our gallery fix follows george's rule.
2. **Apartments have no heart type:** the core comes from depth only. The plan says the floors the robots rebuilt
   and the attic.
3. **Dead zone vs breathing area** fit together: safe from servants, not from renegades. A design choice to confirm,
   not a conflict.
4. **How the player knows.** The user's brief rejects scanner frames and a zone that turns red, which replaces the
   plan's thresholds section. Light, sound and the look of crossing zones are named as the key to the feel; light and
   the strip are done.
5. **Code names.** The plan named `HazardZones`, `ZoneRules`, `WalkDistance`; george built on the existing
   `DangerZones` and `DangerSettings`. Fine, but §7 of the plan needs updating when we pick this up.

## Next (proposal, not decided)

1. **Zone rules by house:** shares growing with the house number and team size; terminals, objective and doors by
   zone; loot by draws. This is the gameplay half of the plan, and the shares also fix "the red hall eats the garage".
2. **Step 2, the exit by walking distance:** without it "the core hangs off the route" doesn't fully work in big houses.
3. **Leash and alarm tiers:** together with Z2's spread, they make the zones felt in play.
4. **Small fixes:** garage and apartment heart types, dead on the map, wet footsteps.

Before any of these, play a build with Z1–Z2: george's choices are not yet checked by play.
