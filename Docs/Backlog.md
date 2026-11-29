# Backlog

One list of planned work, merged 2026-11-28 from the user's list of 2026-11-27, the level refinement plan
(`Docs/LevelRefinementPlan.md`), the playtest notes and the visual work. Gathered from notes, not re-checked against the
code: an item marked *(check)* may already be done.

Difficulty: **S** — a few hours, one system; **M** — a day or so, several files and tests; **L** — several days, design
needed or many systems.

## Bugs

| # | Item | Difficulty |
| --- | --- | --- |
| B1 | ~~Rough pale edges on locker doors and inner edges, in game only~~ — fixed 2026-11-29 (doors and drawers bake apart from the carcass); waits for the user's play | M |
| B7 | Models lose their form at a distance: panel lines and door gaps fade (wardrobe, access kiosk). Measured 2026-11-29 (scenario `distance`, reports in `Docs/Research/`): the cause is TAA (URP's resolve). Tried: TAA tuning and quality 3 — little; STP — sharp but jagged and crawling (rejected); MSAA — rejected; TAA at render scale 1.5 — crisp but 20–40 fps in play. Kept plain TAA; motion vectors already complete. Postponed: DLAA / FSR Native AA with Unity 6.7, wider seams in models | L |
| B6 | Stripes on the nurse station desk front ("shadow acne"), not the texture; suspect a lamp's shadow at a grazing angle. (The bands on lockers and walls in the STP play were an open vent grille's louvres in the ceiling lamp's light — kept on purpose, scenario `stripes`) | S |
| B2 | Faint grid pattern in the flashlight's pool on dark steel, in game only; suspects screen bounce, contact shadows, TAA | M |
| B3 | Rare: the whole picture goes black (walls and lamps black, chairs speckled) — waits for a way to reproduce | M |
| B4 | ~~Lidar rays pass through walls~~ — done 2026-11-28 (`Perception.BeamLength`) | S |
| B5 | Hand pose wrong when holding various items | M |

## Level generation

| # | Item | Difficulty |
| --- | --- | --- |
| L1 | Exit room far from the entry, a long route between them (entry-to-exit walk is short now) | M |
| L2 | Hazard zones: low (harmless utility robots that raise the alarm), medium (traps, dangerous robots), hard (more enemies, new hazards); riskier zones — rarer loot, more terminals and objectives | L |
| L3 | Team size changes difficulty (number of hazard zones, loot density, zone mix), not the building | M |
| L4 | Some house types only in later houses; quota fixed per stage and growing, a house guarantees loot for 2× quota *(check)* | M |
| L5 | Generator road-map step 6: how much of the house stealth routes cover, a guaranteed hidden path | M |
| L6 | Warehouse layout scores worse than the others | M |
| L7 | Biggest headquarters takes 8 s to generate | M |

## Robots and hacking

| # | Item | Difficulty |
| --- | --- | --- |
| R1 | Sound-reacting robots hear every sound: drawers, safe dial and lock-picking, doors | M |
| R2 | Hacking revamp: the keyboard gets a range, remote hacking by line of sight, target picked with the crosshair (to design) | L |

## Linus (mule)

| # | Item | Difficulty |
| --- | --- | --- |
| N1 | ~~Highlight him green through walls while he is called~~ — done 2026-11-28 | S |
| N2 | Sent to the exit, he puts the loot into the car | M |

## Map and HUD

| # | Item | Difficulty |
| --- | --- | --- |
| H1 | ~~Separate map icons for stairs going up and going down~~ — done 2026-11-28 | S |
| H2 | ~~HUD fuel bar shows every checkpoint, not only the minimum~~ — done 2026-11-28 (`FuelBarRules`) | S |
| H3 | Update the hand-held map at a map terminal | M |
| H4 | Add the sewer level to the map | M |

## Rendering and performance

| # | Item | Difficulty |
| --- | --- | --- |
| P1 | Frame-rate spikes when entering a new room or turning the camera | L |
| P2 | Measure the outside-environment culling again (built 2026-11-27) | S |
| P3 | Bounce light from lit floors ×2 with shadows into the game (chosen; only in the test scenario now), with a shadow budget | M |
| P4 | Our own lighting formula (Fresnel, Burley diffuse, rectangular lamp highlights): built, off in the game — decide and switch on | M |
| P5 | Material layers: sheen (cloth), clear coat (varnish, car paint), anisotropy (brushed metal) | L |
| P6 | Decals | M |
| P7 | Reflections in mirrors | M |
| P8 | Runtime GI: Unity's Surface Cache GI tried and rolled back, check again later | L |

## Models and materials

| # | Item | Difficulty |
| --- | --- | --- |
| M1 | ~~Commit the bookshelf fix and the uncommitted kitchen / model / shader work~~ — done 2026-11-28 | S |
| M2 | ~~Old-locker leftovers: `StorageMath.LockerFloor` numbers, `OutsideTests` locker bounds~~ — done 2026-11-28 | S |
| M3 | ~~Door hinges counted the handles in; furniture sticking out past its footprint~~ — done 2026-11-28 (`FootprintTests`) | S |
| M4 | ~~Laminate texture's sideways wipe streaks~~ — done 2026-11-28 | S |
| M5 | Materials for walls, ceilings and floors — room finishes on our surface shader started, uncommitted | M |
| M6 | Designed detail (skill `designed-model`) for more furniture, starting with what is seen most | L |
| M7 | Baked shape maps for items (0 of 137) and level pieces — doors, frames (0 of 34) | M |

## Audio and text

| # | Item | Difficulty |
| --- | --- | --- |
| A1 | Ladder climbing: boot-on-rung and hand-grab sounds synced to the climb (user: not now) | M |
| A2 | Russian versions of words drawn into textures (postponed) | M |
