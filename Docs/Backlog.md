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
| B8 | Light leaks at wall seams (play of 2026-11-29): a bright line along the wall base in a dark corridor with a bench, and a vertical line with specks in the corner of a wood-panel studio. Not reproduced: the `darkbox` scenario is broken (builds no box, measures the entry banner) — fix it first. Suspects: walls butt against posts and the floor without overlap (`LevelBuilder.WallPiece`), hairline gaps in the shadow map, widened by the ceiling lamps' shadow bias 0.2 (`AssetBuilder.Level.ShadowedLight`); possible fixes — overlapping joints or shadow-only seals, a lower bias | M |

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
| P1 | Frame-rate spikes when entering a new room or turning the camera — 2026-11-29 (scenario `spikes`, `PerfProfile.Spikes`): room reflection probes rendered lamp shadows in every face (25–45 ms) and the shadow budget had grown to ~25 lamps; probes now without shadows and seeing only their room, budget back to ~7 lamps (2 sharp): hitches over 33 ms on a 30-room walk 135 → 1, main thread 16.8 → 11.4 ms, GPU 13.7 → 7.9 ms. Left: shader/PSO warm-up (none), GC ~14 KB/frame (LightBudget.Scan, RoomCulling), GPU Resident Drawer, LODs for furniture | L |
| P2 | Measure the outside-environment culling again (built 2026-11-27) | S |
| P3 | Bounce light from lit floors ×2 with shadows into the game (chosen; only in the test scenario now), with a shadow budget | M |
| P4 | Our own lighting formula (Fresnel, Burley diffuse, rectangular lamp highlights): built, off in the game — decide and switch on | M |
| P5 | Material layers: sheen (cloth), clear coat (varnish, car paint), anisotropy (brushed metal) | L |
| P6 | Decals | M |
| P7 | Reflections in mirrors | M |
| P9 | Perf follow-ups from the spike hunt (2026-11-29): DONE: shape maps were held twice in video memory (5.8 → 1.9 GB at full textures, 100 ms frames gone); left: shader/PSO warm-up (Unity 6 GraphicsStateCollection, none now), GC ~14 KB/frame (LightBudget.Scan FindObjectsByType + HashSet each second, RoomCulling Task per look), levels of detail for our furniture, try GPU Resident Drawer + GPU occlusion, texture mipmap streaming | M |
| P10 | Texture size up without a restart: now a size bigger than at startup applies after a restart (ShapeLibrary frees the original maps once packed; read back from disk mid-game they copied as garbage — black, blotched furniture). Try reading them back cleanly: wait until the card really has them before Graphics.CopyTexture (or another reload path), then repack; check with the `look` scenario `-texsize` up from Quarter | M |
| P8 | Runtime GI: Unity's Surface Cache GI tried and rolled back, check again later | L |

## Models and materials

| # | Item | Difficulty |
| --- | --- | --- |
| M1 | ~~Commit the bookshelf fix and the uncommitted kitchen / model / shader work~~ — done 2026-11-28 | S |
| M2 | ~~Old-locker leftovers: `StorageMath.LockerFloor` numbers, `OutsideTests` locker bounds~~ — done 2026-11-28 | S |
| M3 | ~~Door hinges counted the handles in; furniture sticking out past its footprint~~ — done 2026-11-28 (`FootprintTests`) | S |
| M4 | ~~Laminate texture's sideways wipe streaks~~ — done 2026-11-28 | S |
| M5 | ~~Materials for walls, ceilings and floors~~ — done 2026-11-29: real finishes (glazed tiles with grout, metro, mosaic, porcelain, terrazzo, vinyl, carpet tiles, acoustic and plaster ceilings, wallpapers, painted block; Tools/Art/generate_finishes.py), scanned floors and walls moved onto Stealth/Surface, several looks per room type paired with their floors by the seed (offices, toilets, kitchens, clinics, flats, hospital) | M |
| M6 | Designed detail (skill `designed-model`) for more furniture — 2026-11-29: chair, guest chair, desk, doctor desk, cabinet, night table, armchair, sofa, trash bin, water cooler rebuilt (desk, sofa, armchair still shown as scans in the realistic family: AssetBuilder.Families.RealisticProps). Next: critic round two (upholstery seams and sag, cabinet paint clouds, night-table lamp size, doctor-desk front gradient), then bar stool, floor lamp, round table, medicine cabinet, coffee table, operator chair, credenza, server rack, bookshelf Batch 2 (2026-11-29, second night): bar stool, bean bag, lab bench, credenza, hand dryer, low shelf, medicine cabinet, meeting chair, mirror sink, operator chair, server rack, standing desk, wall cabinet. Critic notes left: wall cabinet blank (wider door gaps, bigger pulls), hand dryer details too small at 2–4 m, bean bag too glossy (fabric grain, creases), desk screens plain blue, door seams hairlines at 3–6 m (≈3 mm dark gaps), gloss even within a material (roughness variation), bar stool seat welt. Batch 3 (2026-11-29, two critic rounds): meeting, conference and executive tables, reception desk (office_tables.py); bookshelf, tall bookcase, metal shelving (office_shelves.py); whiteboard, coat rack (now the CoatRack prefab's model; garments on the same hooks), desk partition, printer (a desk printer on a stand, no longer a second copier), copier (office_boards.py); hospital bed, double bed, wardrobe, dresser (home_beds.py). Critic notes left: roughness and tone variation within a material (what the scans have and ours don't), the coat-rack garments read as glossy rubber, the partition's top fabric strip too glossy, the abandoned family (StyleProps/Derelict) still swaps 11 of them for its own. Batch 4 (2026-11-30, two critic rounds): gurney, nurse station, waiting seats, IV stand (hospital_ward.py); operating table, theatre lights, x-ray, server-room cart (hospital_theatre.py); bathtub, flat toilet, toilet stall, urinal, wash basin (bathrooms.py); tool chest, tyre rack, engine stand, the garage work station (garage_shop.py). Several are over the triangle budget (x-ray 7.7k, stall 7k, gurney 8k, work station 21k). Next candidates: washing machine, shoe cabinet, CT scanner, beds and sofas of the flats, garage cars and lifts, room-theme sets (gym, game room, studio, library), vending machine; plant / boxes left to scans | L |
| M9 | ~~Blotchy wear over whole faces of baked furniture~~ — fixed 2026-11-29: the edge channel (G) of all 288 shape masks re-baked from the bevel's bend (`Tools/Blender/edgebake.py`; whole faces of thin or overlapped parts were "edge" and wore through in blotches), pale kept furniture with less clouds and floor dirt, powder coat clouds halved, the medicine cabinet's floating door plate, mirrors metal | M |
| M8 | Walls, floors and ceilings read flat (user, 2026-11-29): painted plaster has little relief and wall corners are sharp box edges; carpet, vinyl and acoustic ceilings react to the lamps alike (most light is soft room fill; only surfaces above smoothness 0.6 mirror the room) — more relief and sheen difference per finish, corner beads / rounded plaster corners, check floor highlights under lamps | M |
| M7 | Baked shape maps for items (0 of 137) and level pieces — 2026-11-29: 15 door leaves and the lift baked (screw heads, sheet wave); steel door louvre plate and storage door chevrons now dark (`BodyDark` → DoorShadow). Left: items, hardware (hinges, levers), flat door frame on plain Metal (no surface variant) | M |

## Audio and text

| # | Item | Difficulty |
| --- | --- | --- |
| A1 | Ladder climbing: boot-on-rung and hand-grab sounds synced to the climb (user: not now) | M |
| A2 | Russian versions of words drawn into textures (postponed) | M |
