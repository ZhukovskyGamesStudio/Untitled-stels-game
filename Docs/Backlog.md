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
| B6 | ~~Stripes on the nurse station desk front~~ — gone 2026-11-30: the lamps' shadow bias 0.2 (ab72fc47) and the rebuilt station (batch 4); look-dev with and without lamp shadows (`Logs/lookdev/sheets/compare_b6_b6noshadow.jpg`) shows no bands; waits for the user's play | S |
| B2 | Faint grid pattern in the flashlight's pool on dark steel, in game only; suspects screen bounce, contact shadows, TAA | M |
| B3 | Rare: the whole picture goes black (walls and lamps black, chairs speckled) — waits for a way to reproduce | M |
| B4 | ~~Lidar rays pass through walls~~ — done 2026-11-28 (`Perception.BeamLength`) | S |
| B5 | Hand pose wrong when holding various items | M |
| B9 | ~~Blotchy hospital walls~~ — fixed 2026-11-30: the kit's "plaster" texture (`generate_textures.py plaster()`, 12 kit walls) without painted cracks (they repeated every 2 m) and with a third of its slow mottle; before/after `Logs/surfaces/room_*_wall_after_b9{before,after}.png`; waits for the user's play | S |
| B8 | Light leaks at wall seams (play of 2026-11-29): a bright line along the wall base in a dark corridor with a bench, and a vertical line with specks in the corner of a wood-panel studio. Not reproduced: the `darkbox` scenario is broken (builds no box, measures the entry banner) — fix it first. Suspects: walls butt against posts and the floor without overlap (`LevelBuilder.WallPiece`), hairline gaps in the shadow map, widened by the ceiling lamps' shadow bias 0.2 (`AssetBuilder.Level.ShadowedLight`); possible fixes — overlapping joints or shadow-only seals, a lower bias. 2026-11-30: new scenario `leaks` (`Tools/dev.sh run leaks`, `-rooms N`): only the room lamps on, each room's own off in turn, its wall bases and corners shot (Builds/shots/leaks) and the brightest pixel logged — 10 rooms of a garage, 10 of a hospital (seeds 8/5, 42/3): every lit patch came through a doorway, no line at a wall base or up a corner. Not reproduced there: the leak needs its place (an office corridor with a bench, the wood-panel studio) — run `leaks` on that house | M |

## Level generation

| # | Item | Difficulty |
| --- | --- | --- |
| L1 | Exit room far from the entry, a long route between them (entry-to-exit walk is short now) | M |
| L2 | Hazard zones: low (harmless utility robots that raise the alarm), medium (traps, dangerous robots), hard (more enemies, new hazards); riskier zones — rarer loot, more terminals and objectives | L |
| L3 | Team size changes difficulty (number of hazard zones, loot density, zone mix), not the building | M |
| L4 | Some house types only in later houses; quota fixed per stage and growing, a house guarantees loot for 2× quota *(check)* | M |
| L5 | Generator road-map step 6: how much of the house stealth routes cover, a guaranteed hidden path | M |
| L6 | Warehouse layout scores worse than the others | M |
| L7 | Biggest headquarters takes 8 s to generate — measured 2026-11-30 (`GenerationTimings`, Explicit → Logs/generation_timings.txt): the biggest of 6 late headquarters 10.8 s = drawing the plan 8.75 s (accepted at the 3rd attempt: ~2.9 s a plan, two thrown away) + furnishing 1.4 s, walk checks 0.1 s; office 6 s, business 4.7 s, warehouse 2.5 s. Next: profile inside PlanGenerator (which stage of a plan), and why a headquarters plan fails its check (room counts / areas / corridors / types or an unreachable room). It is generated in the background during the drive: it matters only when the drive is shorter | M |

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
| P9 | Perf follow-ups from the spike hunt (2026-11-29): DONE: shape maps were held twice in video memory (5.8 → 1.9 GB at full textures, 100 ms frames gone); DONE 2026-11-30: room probes re-rendered every lamp's shadow maps for each cube face (13–20 ms a face on entering new rooms / a new floor) — lamps cast no shadows while a probe renders, frames over 18 ms on the 25-room walk 199 → 71; DONE 2026-11-30: fewer shadowed lamps — `LightBudget.Budget` 20 → 17.5 (seven shadowed room lamps → five, lamps of rooms the camera sees first, small spots from their own `SmallBudget`, an off flashlight takes nothing; bench in a lit hospital at 1440p: frames over 18 ms in the lit phases 377 → 200; shots of corridors and big rooms, scenario `lamps`, as at 20 — at 16 a lobby went dark); FOUND 2026-11-30 (hand play): the ~130 ms frames every ~5 s are video memory overflow at texture size Full — textures ~5.5 GB + ~4.4 GB graphics on an 8 GB card, the driver pages and presenting waits (`Gfx.WaitForGfxCommandsFromMainThread`/`WaitForLastPresentation`, CPU and GPU ~7 ms); the same bench at Half (2.2 GB) has none (`MYSETTINGS=1` runs a scenario with the developer's saved settings) — to do: texture mipmap streaming (P12), Full stays a choice (P13); left: the lamps' shadow maps themselves cost ~3.5 ms every frame and the remaining 25–35 ms frames (`PERFOFF=shadows` shows the gain: median 11.1 → 7.6 ms) — fewer or cheaper shadow casters (small props, robots), cached shadows for lamps that don't move; shader/PSO warm-up (Unity 6 GraphicsStateCollection, none now), GC ~14 KB/frame (LightBudget.Scan FindObjectsByType + HashSet each second, RoomCulling Task per look), levels of detail for our furniture, try GPU Resident Drawer + GPU occlusion, texture mipmap streaming | M |
| P10 | DONE 2026-11-30 (P27: the models' maps stream per slot from the built content, a new size reloads them at once). Was: Texture size up without a restart: now a size bigger than at startup applies after a restart (ShapeLibrary frees the original maps once packed; read back from disk mid-game they copied as garbage — black, blotched furniture). Try reading them back cleanly: wait until the card really has them before Graphics.CopyTexture (or another reload path), then repack; check with the `look` scenario `-texsize` up from Quarter. Tried 2026-11-30: `GetNativeTexturePtr()` on every picture before the copy (to make the card hold the reloaded texture) — still garbage (the egg chair and the floor lamp's base dark after Half → Full, `Logs/p10_look_{none,Full}`); reverted. Next idea: keep the top mips on the CPU side (a readable copy) or re-import via `Resources.Load` of a separate asset per size | M |
| P11 | Low priority: move to Unity 7 (7000.0, alpha installed: 7000.0.0a22) once it is out of alpha. Researched 2026-11-30: the editor on CoreCLR (no player speed-up promised), URP 17.7 as in 6.7 (no between-frame lamp shadow caching: its new cache is for XR views only), the Built-in pipeline gone, DLSS/DLAA and FSR2 in URP without the `ENABLE_UPSCALER_FRAMEWORK` define 6.6/6.7 need (B7: DLAA for the far panel lines; DLSS for GPU headroom) — worth trying the define in 6.6 first | L |
| P12 | Texture mipmap streaming with a memory budget (`QualitySettings.streamingMipmapsActive`, `streamingMipmapsMemoryBudget`, importer `streamingMipmaps`): only what the camera needs at full size — the stalls at Full on 8 GB cards (P9), and what many games do anyway. In progress 2026-11-30 | M |
| P13 | Graphics settings and presets: texture size stays a player's choice (no cap by video memory); presets (low/medium/high/ultra) that set texture size, smoothing, shadow budget, probes, bounce; a hint when the chosen size does not fit the card (`SystemInfo.graphicsMemorySize`) | M |
| P14 | GPU Resident Drawer (URP asset: Instanced Drawing; Graphics: BatchRendererGroup Variants = Keep All) — our cost is draw submission; gains grow with meshes shared by many objects, our merged meshes are unique (check per-prop instancing); `Stealth/Surface` and other own shaders need DOTS instancing. Book "Optimize your game performance… Unity 6" p.93–95 | M |
| P15 | GPU occlusion culling (URP asset checkbox, needs P14): walls and floors hide most of a multi-floor house; baked occlusion does not work for generated houses. Book p.95 | S |
| P16 | Spot lights instead of point lights where a lamp's shadow is needed downwards only (one shadow map instead of six), or an unshadowed lamp with a cube cookie; URP has no on-demand shadow update for point lights. Book p.70 | M |
| P17 | Rendering layers per room for lamps and their shadow casters: a lamp's shadow faces draw only its own room's objects. Book p.71 | M |
| P18 | `Camera.layerCullDistances`: small clutter (props on tables, decor) culled at a short distance — fewer draws. Book p.86 | S |
| P19 | DirectX 12 + Split Graphics Jobs (Player → Graphics Jobs Mode = Split): draw submission over worker threads, our bottleneck; risks — first-use PSO hitches (needs warm-up, P9), different present behaviour, own passes to test. Book p.96 | M |
| P20 | IL2CPP for release builds (Mono for iteration): faster C# (robots, perception, UI), slower builds; small for our render-bound frames. Book p.50, unity.com "project configuration and assets" | S |
| P21 | Measure on a release build too; Player → Stack Trace off for Log and Warning; no per-frame `Debug.Log` (log flushes make spikes). Book p.11, p.41–42, makaka.org | S |
| P22 | Reflection probes: tight culling mask and low cube size on re-renders, time slicing (pictures at load are taken at once). Book p.68 | S |
| P23 | Texture upload: `QualitySettings.asyncUploadBufferSize` ≈ the largest texture in MB, `asyncUploadTimeSlice`; Read/Write off on every texture (doubles memory) — the upload hitches on loading a house. Book p.31, unity.com | S |
| P24 | Shader warm-up: `GraphicsStateCollection` / `ShaderVariantCollection.WarmUp` at load (first-use `Shader.CreateGPUProgram` hitches; more so on DX12); variant stripping. Book p.61 | M |
| P25 | Garbage: cut per-frame allocations (incremental GC is on, but its write barriers cost up to ~1 ms). Book p.23–24 | S |
| P26 | SRP Batcher hygiene: few shaders and keywords, many materials are fine; static batching for unmoving shared-material meshes (we merge with MeshBatcher). Book p.74–75, p.82 | S |
| P27 | **Load per level, not everything at start** (user, 2026-11-30): now one scene and `LevelArt` link every prefab — every house kind's furniture, every robot, every style's variants — so all of it (and their models, materials, textures) is in memory all the time; the models' map arrays pack all 278 models while a house shows ~100. To be: assets by address (Addressables or bundles with our loader), grouped — always (players, sewer, car, UI, shared shell), per house kind, per furniture set, per robot, per style; the generator's plan gives the list, it loads (async, during the loading screen / the drive), then the house is built; only the shader variants and model maps it uses are warmed and packed (spare slots for loot and reinforcements arriving later); leaving a house releases its assets. Every peer computes the same list from the seed. Plan approved 2026-11-30 (`~/.claude/plans/humble-knitting-minsky.md`): baseline (step 0, `Logs/baseline_p27.txt`: Full 3.9 GB graphics, 3548 materials, 1.85 GB model-map arrays in every house) — DONE; storybook and the Clean/Lofi/Lowpoly/Toy families removed (0b) — DONE, one style; content foundation on Unity 6.6 content directories (no Addressables package: `Loadable<T>` in catalogues under `Data/Content`, `ContentBuild` before every player build, `GameContent` registers it) — DONE; model maps streamed per house (`ShapeLibrary` slots on demand, free list, neutral until loaded; arrays at Full 1853 → 640 MB, graphics 3.9 → 2.7 GB, the 5-second stalls gone: bench p99.9 107–138 → 17–47 ms) — DONE, also P10 (a bigger texture size applies at once); the player build a thin boot (3a: one content root `Data/Content/Game.asset` — config, session, player, networked prefabs, screens, audio; `Boot` makes them, `GameNetwork` registers the prefabs; the scene links nothing — every asset built once) — DONE; the themed furniture per house (3b/3c: `HouseManifest.PropKinds`, `LevelArt.RoomProps` loadable, loaded before the build — async on the drive, at once otherwise — and let go after; office-like houses place ~half of the 208, apartments 16; scenario `houses`) — DONE. The style's variants per house (step 4, 2026-12-01): each model family a loadable `FamilyContent` (versions, wear, kit, scans, palette share), each house kind's look loadable, scans loaded with a house placing their furniture (`PropReplacement.Kinds`); Realistic kept, Derelict only with the abandoned house — DONE. Left: robots, the maps' arrays shrinking from their peak, shaders, a loading screen and arrival waiting for every peer. DONE 2026-12-01 (playtest: big drops outside the house): from outside only the rooms behind the near walls are drawn (`RoomSight.SeeFromOutside`, through open outer doors as far as open doors go), no probe pictures outside — median frame outside 33 → 17–18 ms; city mesh not readable in play (122 → 60 MB); arrival waits for every peer, boot screen, Unity's stuck exit fixed (A98). Found on the way: the `sewer` scenario's autopilot never steers the car into a tunnel any more (the car stops in the hall) — not the loading; to look at. **The main perf issue — before other optimizations; starts after george has pushed his work and the team agrees** | L |
| P8 | Runtime GI: Unity's Surface Cache GI tried and rolled back, check again later | L |

## Models and materials

| # | Item | Difficulty |
| --- | --- | --- |
| M1 | ~~Commit the bookshelf fix and the uncommitted kitchen / model / shader work~~ — done 2026-11-28 | S |
| M2 | ~~Old-locker leftovers: `StorageMath.LockerFloor` numbers, `OutsideTests` locker bounds~~ — done 2026-11-28 | S |
| M3 | ~~Door hinges counted the handles in; furniture sticking out past its footprint~~ — done 2026-11-28 (`FootprintTests`) | S |
| M4 | ~~Laminate texture's sideways wipe streaks~~ — done 2026-11-28 | S |
| M5 | ~~Materials for walls, ceilings and floors~~ — done 2026-11-29: real finishes (glazed tiles with grout, metro, mosaic, porcelain, terrazzo, vinyl, carpet tiles, acoustic and plaster ceilings, wallpapers, painted block; Tools/Art/generate_finishes.py), scanned floors and walls moved onto Stealth/Surface, several looks per room type paired with their floors by the seed (offices, toilets, kitchens, clinics, flats, hospital) | M |
| M6 | Designed detail (skill `designed-model`) for more furniture — 2026-11-29: chair, guest chair, desk, doctor desk, cabinet, night table, armchair, sofa, trash bin, water cooler rebuilt (desk, sofa, armchair still shown as scans in the realistic family: AssetBuilder.Families.RealisticProps). Next: critic round two (upholstery seams and sag, cabinet paint clouds, night-table lamp size, doctor-desk front gradient), then bar stool, floor lamp, round table, medicine cabinet, coffee table, operator chair, credenza, server rack, bookshelf Batch 2 (2026-11-29, second night): bar stool, bean bag, lab bench, credenza, hand dryer, low shelf, medicine cabinet, meeting chair, mirror sink, operator chair, server rack, standing desk, wall cabinet. Critic notes left: wall cabinet blank (wider door gaps, bigger pulls), hand dryer details too small at 2–4 m, bean bag too glossy (fabric grain, creases), desk screens plain blue, door seams hairlines at 3–6 m (≈3 mm dark gaps), gloss even within a material (roughness variation), bar stool seat welt. Batch 3 (2026-11-29, two critic rounds): meeting, conference and executive tables, reception desk (office_tables.py); bookshelf, tall bookcase, metal shelving (office_shelves.py); whiteboard, coat rack (now the CoatRack prefab's model; garments on the same hooks), desk partition, printer (a desk printer on a stand, no longer a second copier), copier (office_boards.py); hospital bed, double bed, wardrobe, dresser (home_beds.py). Critic notes left: roughness and tone variation within a material (what the scans have and ours don't), the coat-rack garments read as glossy rubber, the partition's top fabric strip too glossy, the abandoned family (StyleProps/Derelict) still swaps 11 of them for its own. Batch 4 (2026-11-30, two critic rounds): gurney, nurse station, waiting seats, IV stand (hospital_ward.py); operating table, theatre lights, x-ray, server-room cart (hospital_theatre.py); bathtub, flat toilet, toilet stall, urinal, wash basin (bathrooms.py); tool chest, tyre rack, engine stand, the garage work station (garage_shop.py). Several are over the triangle budget (x-ray 7.7k, stall 7k, gurney 8k, work station 21k). Batch 5 (2026-11-30): washing machine, dishwasher, microwave, coffee machine (home_appliances.py); dining table, kitchen island, pantry, vanity, shoe cabinet (home_kitchen.py); treadmill, bench, bike, dumbbell rack (gym.py); pool table, foosball, arcade (now one model in every style: the realistic arcade_cabinet retired), CT scanner (game_room.py). Batch 6: supervisor and console desks, work table, kiosk (control_desks.py); network cabinet, UPS, tape library, video wall (server_room.py); reading table, globe, card catalogue, carrel, lectern (library.py); speed gates, hall bench, mailboxes, hook rail (now the HallHooks prefab's model), side table (lobby_hall.py). Powder coat: relief 1.0 → 0.45 and fewer scuffs on dark paint (hammered metal, marble veins — the critic). Batch 7 (2026-11-30): mixing desk, drum kit, mic stand, amp (studio.py); guitar stand, synth stand, vocal booth (studio2.py); sleep pod (now opens at its foot: the nap room stands it head to the wall), bunk bed, daybed, sofa booth (rest_rooms.py). Left: vending machine (has a realistic model of its own), garage cars and lifts, the gym's rowing machine and punching bag, items (M7); plant / boxes left to scans | L |
| M9 | ~~Blotchy wear over whole faces of baked furniture~~ — fixed 2026-11-29: the edge channel (G) of all 288 shape masks re-baked from the bevel's bend (`Tools/Blender/edgebake.py`; whole faces of thin or overlapped parts were "edge" and wore through in blotches), pale kept furniture with less clouds and floor dirt, powder coat clouds halved, the medicine cabinet's floating door plate, mirrors metal | M |
| M8 | Walls, floors and ceilings read flat (user, 2026-11-29): painted plaster has little relief and wall corners are sharp box edges; carpet, vinyl and acoustic ceilings react to the lamps alike (most light is soft room fill; only surfaces above smoothness 0.6 mirror the room) — more relief and sheen difference per finish, corner beads / rounded plaster corners, check floor highlights under lamps | M |
| M7 | Baked shape maps for items (0 of 137) and level pieces — 2026-11-29: 15 door leaves and the lift baked (screw heads, sheet wave); steel door louvre plate and storage door chevrons now dark (`BodyDark` → DoorShadow). Left: items, hardware (hinges, levers), flat door frame on plain Metal (no surface variant) | M |

## Metaprogression

| # | Item | Difficulty |
| --- | --- | --- |
| MP1 | **What the reactor gives** (Docs/Metaprogression.md, open question 2): three parts handed to the courier finish it, and now nothing happens. Ideas to choose from: (a) a new mode — a «night run» with the lights out and richer houses, or an endless run; (b) the camp gets power: lit garlands everywhere, the stalls stand in every sewer, a fourth stall kind; (c) the car: a third shredder lane or a bigger tank for the rest of the game; (d) a story ending — the survivors leave the sewers (credits, then the camp starts over with a bonus). Decide with the user, then build | L |
| MP2 | New clothes for the camp's people (capes, scarves, home-made vests, patches, hats, backpacks) and seated residents — left out of M9 (models of people take 10–15 min a piece, seats need furniture in the camp) | L |
| MP3 | Play-test the camp's numbers (M12 set them by reckoning, not by play): building thresholds, stall chances, part distances, the walk with a part | S |

## Audio and text

| # | Item | Difficulty |
| --- | --- | --- |
| A1 | Ladder climbing: boot-on-rung and hand-grab sounds synced to the climb (user: not now) | M |
| A2 | Russian versions of words drawn into textures (postponed) | M |
