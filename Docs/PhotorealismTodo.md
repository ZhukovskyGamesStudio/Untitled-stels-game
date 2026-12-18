# Photorealism to-do

Date: 2026-12-12. Everything proposed, started or noticed during the gi-trial rendering work that is **not finished**, plus
routes not yet evaluated. Gathered from the trial's work log, the audits and the research reports; not re-checked line by
line against the code, except where an item says so.

**State.** Nothing of the gi-trial worktree is committed (branch `claude/gi-trial-86942c`, several thousand changed files,
most of them re-serialised materials). The user has parked performance ("later, when the render itself is better").
User's standing preferences: physically accurate lighting, flat ceiling panels, real fixtures with a reason to exist,
no accent tricks; picture judged in motion, not in stills.

**Tags.** `[open]` never started · `[partial]` started / first pass · `[parked]` set aside by the user or waiting for a
decision · `[idea]` not yet evaluated · `[open?]` unsure whether done: verify first · `[rejected]` tried or decided
against (section 19, do not repeat). `P…`, `B…`, `M…` are rows of `Docs/Backlog.md`.

**Sources.** Work log gi-trial.md, light-output-audit.md, pbr-research-3.md, asset-audit-2.md (side-session notes);
`reports/*.md`; `Docs/PbrAssetResearch.md`; skill `stealth-styles` (last sections describe what the trial built).

**Already in the trial (context, not to-do):** per-room radiosity as the default bounce (`RoomRadiosity`, `StyleGrade.RoomGI` 1,
instant on a switch), furniture and passages in the solve, window / screen / moon emitters, ceiling grid of troffers with
night and dead-lamp states, carried panels, furniture shade of carried light and of the bounce (`StealthFurnitureSky`),
size-aware lamp shadows (PCSS), GTAO mode, own BRDF + LTC panel highlights, flat-panel cookie, one lamp white, lamp faces
from their light (`LightMath.FaceGlow`), metals table and albedo limits (`PhysicalMaterials`), finishes at measured gloss,
`Finishes` variants + 491 audited part rules, micro-shadowing, multi-bounce AO, day/night weather, cove skirting, ceiling edge.

## 0. Priority order (2026-12-13)

The user's order: look first (per-house look, sun and moon, variety), then performance with graphics presets. Within that,
by gain for the picture over cost. Research before each item: our notes, then the web (how artists author assets, PBR
papers, shipped runtime renderers).

1. **Per-house look** — lamp colour temperature and tint per house kind (and per room where real buildings differ),
   grade and palette per house; motivated by real practice (the per-house look research notes, outside the repo). Small
   details that say "hospital" or "flat".
2. **Sun and moon lower, per house** — elevation and bearing drawn per house from its seed (`HouseWeather.SkyRotation`),
   lower for deeper window patches (the low sun and moon research notes, outside the repo); check patches, shadow quality, robots.
3. **Look bugs from the walk video** (section 20): dark lobby, dark window frame, lamp shades clipping white.
4. **Variety of materials and models** — per-instance tint jitter and a shared detail normal (shader bundle), enamel and
   glaze gloss, ceramic relief, carpet normal, old 512 px kit pictures, scans keeping their hue, cove per floor, the
   `wear.png` sRGB fix; then models not yet designed (section 9).
5. **Exposure and tonemapping** — AgX tested fairly, bloom as veiling glare, exposure policy per room (section 4).
6. **Light quality** — panel diffuse from the rectangle, photometric fixture table, emitters at their light's brightness
   (monitors, vending, table lamps, sewer, street) (section 2).
7. **Lit fork** for stock-Lit materials (robots, players, items get the room light; also removes the property blocks —
   a frame-time win) (sections 1, 14).
8. **Reflections** — normalised by local light, horizon fade, f0 clamp (section 5).
9. **Shadows** — real source sizes for small lamps, capsule shadows for bodies (section 3).
10. **Performance and graphics presets** — once the look satisfies: cuts from section 15, a setting for every feature
    that costs frame time or changes the look, presets that reach 60 fps (Low) to 120+ (High).

**Done 2026-12-16 (first pass, not played):** items 7 and 9, and of 8 the horizon fade and the f0 clamp.
- Own lit shader for everything opaque that is not a `Stealth/Surface`: room light per pixel, our lighting, no property blocks.
  Skin and hair read the room's light too. The old per-object harmonics (a property block each) are gone.
- Soft shade of players and robots in the light of panels that have no shadow map.
- **Left of 8:** reflections normalised by the local light. It needs pictures to compare and costs compile time.

**Done 2026-12-13 (first pass, not played):**
- Per-house lamp light: `HouseLook.Light` (kelvin, Duv tint, rooms of another kind) → `LampColour.White` (Planckian
  locus, Kim et al. fit, von Kries to an eye adapted to `Perception.LampAdapted` 4500 K: a 4000 K tube draws the old lamp
  white). Hospital 5000 K (+2 green; wards and nurse desk 4000, theatres and imaging 5500, morgue 5500 +4), office 4000 +3,
  business 3800, headquarters 3500 (lobby, meeting 3000), data centre 5500 (servers 6000), warehouse 4200 with a 2200 K
  sodium store, garage 4500 +5 with a 3200 K office, flats 2900 (living, bedroom 2700; stairwell, corridor, lobby 4000 +4),
  abandoned 4300 +6 (lab 5000, server 5500). Grades of those houses no longer warm or cool the picture. Brightness kept:
  robots see the same. Sheet `Logs/houses_light.jpg`.
- Sun and moon per house: `HouseWeather.SkyRotation` — elevation 15–28° by day and by night, any bearing, from the
  weather channel's stream 1; aimed before the build (`AimSky`), so the bounce solve's window patches follow. Moon colour
  silvery (0.7, 0.8, 1). Scenario `sky` shoots rooms whose windows face it (lamps on and off); no leaks seen at 17–30°.
- Per-piece shade of merged furniture (`PieceHue`, `StyleWorld.PieceVary` 0.04; none for a piece with a part drawn on
  its own) and the window-frame bounce fix (`RoomGI.hlsl`: a face in a wall reads the eye's side). Built and shot
  (`Logs/houses_pieces2.jpg`). **Compile cost lesson:** the shade first multiplied the albedo per pixel — the albedo runs
  through every light loop and the forward pass compiled 8x longer (Surface compile test 37 → 300 s, a player build
  ~2.5 h); on the lit colour at the end it is 54 s. Time `ShaderCompileTests` after any Surface change, with a real code
  change (a comment does not miss the cache). Fog after the shade (correct in gas: no outline of a fogged piece) costs again: test 54 → 163 s, the
  forward pass ~2x CPU (player build 46 → 82 min). User's decision (2026-12-14): keep
  the correct fog order and pay the slower build. Cheaper build time should come from fewer variants (strip unused
  keywords), not from the fog order. The player is DX11 only (DX12 measured slower in Unity and is
  unused; `ContentBuild.Dx11Only` sets it before every build), which halves the shader compile.
- Enamel and glaze relief (`gloss` 0.035 → 0.25, `ceramic` relief 1 → 3: mean tilt 0.97° and 1.17°), carpet tile normal
  0.5 → 0.25 (33° → 13.5°).
- Tone curve A/B (`tonemap` scenario, `Logs/tonemap_sheet.jpg`): AgX at default contrast lifts the picture ~30 % and
  flattens it; AgX contrast 1.45 / mid-grey 0.16 keeps the brightness near Neutral with softer lamp highlights; bloom as
  veiling glare (no threshold, 5 %) is barely visible. **User chose AgX firm** (2026-12-13): `StyleTonemap.AgX`,
  `StyleGrade.AgxContrast` 1.45, `AgxMidGrey` 0.16 in S16_Derelict (it was ACES, not Neutral, before).

**Done 2026-12-14 (not played):**
- Player is DirectX 11 only (`ContentBuild.Dx11Only`, ProjectSettings): half the shader compile.
- **Standing lamps in the bounce** (floor, desk, table lamps, reading light, pod strip — 31 in hospital seed 8): before, only
  ceiling lamps fed `RoomRadiosity`, so a room lit by such lamps had no bounce and the ceiling over an open shade was black.
  Each lamp is two parts of the solve: its drawn cone (bounce only) and its shade's open top as an upward glow
  (`ShadeGlow.UpShare`: floor lamp 0.6, bedside drums 0.5 of the cone's light — open-top cloth shades are "general diffuse"
  luminaires, 40–60 % up; the desk lamp's metal cone 0). A/B in the lobby (`STANDING=0` in `walkrec`,
  `Logs/walk/ab2_*.jpg`): a slight warm lift of ceiling and walls next to the panels' light; the gain is meant for rooms lit
  by lamps alone (flats at night) — not shot yet.
- Lampshades under AgX: still near-white but with a gradient, no longer a flat cut-out; left as is.

**Done 2026-12-15 — item 6, light quality (first pass, built, not played):**
- Fittings give their lumens (`CeilingGridSettings.PanelLumens` 3600, `LouvreLumens` 4500, `DiscLumens` 1400,
  `BattenLumens` 3000 → `CeilingGrid.OutputOf`), and the grid hangs them √(output) farther apart (`PitchOf(type, fixture, s)`):
  louvres ~3.35 m, discs ~1.9 m, battens ~2.75 m; light per m² as the room type asks, so robots see about the same.
- A grid fixture that is a light of its own lights diffusely from its face (`StealthRectIrradiance`: cosine form factor
  × π / area, under the light's window, shadow and screen AO; Burley at the face's own N·L): wall tops and tall furniture
  next to it no longer get the point form's runaway cosine/d². Far off it equals the point lamp with the cosine cookie.
  Global `_StealthRectDiffuseOff` 1 = the old point path. Room solve and robots keep the point model. Cloth sheen from
  these fixtures is gone on this path (small).
- Emitters: monitors' `PropScreen` 0.23 → 0.47 linear (≈ the room glow they give); X-ray film viewer has its own white
  `ViewerLit` front (≈ 1.2, from its light; dead glass in the derelict family); table lamps' in-shade picture light
  `PictureShare` 0.5 → 0.15 (the table top under it ~2600 lx, not ~8700), and the shade's up light in the bounce now
  follows that light (it followed the robots' lamp).
- Left as gameplay or per-house tuning (not changed): desk lamp light (I 1.25, robots see it), vending front light,
  exit sign, robot status lights, keypad, car dome, sewer and street lamps.

Waiting for the user (not started without an answer): corridors dimmer for the picture only or for gameplay too (20);
exit sign and robot status light brightness (2); the night window pane (10); street lighting on or off in the fiction (10).

## 1. Global illumination and bounce

- [x] [partial] **Fork of URP Lit that reads the room light**: `Stealth/Lit`, 2026-12-16, not played; glass and the city stay on URP's. Frame time not measured (the per-object property blocks were set-pass 1014 → 368, render thread 4.6 → 3.2 ms). Left: no specular anti-aliasing there (Surface has it).
- [ ] [open] Until then: a renderer keeps its block for the first 10–20 s of a house (dropping takes the list's turn, 24 a frame); a stock-Lit part inside a merged prop batch gets ambient only.
- [ ] [open] The house's merged shell on stock URP Lit ("Wall", "Floor": bare structure behind finishes) gets no room light.
- [ ] [open] `StealthFurnitureSky` leftovers (each shader build ≈ 35 min, bundle): mip level snaps (faint steps in the shade beside furniture); `RoomGIDirectAt` read in rooms with no carried fixture; `_StealthProbeGI` light not hidden; walls are not in the height map; a pale cabinet shades the floor as a black one; loot deep in a rack gets a quarter of the bounce; uv early-out outdoors if ambient ever is not black.
- [ ] [open] Carried light on characters arrives about a second late and needs RoomGI on; eye adaptation reads carried light but not key lights.
- [ ] [open] Bounce stays steady under a flickering lamp and under the alarm's pulse (`Output` is steady by design); alarm pulse is not in carried highlights either. Decide whether the pulse should show in the bounce.
- [ ] [open] Light through openings: open passages, breaches, railings and inner windows link rooms; **doors never do**. Playtest: "no idea if light from the other room is calculated"; a lone soft pool on a dark floor with a hard cut at the frame. Decide whether an open door leaf passes bounce, and how a doorway's beam shape is kept (a diffuse patch loses it).
- [ ] [open] Interior window link (`EdgeType.InnerWindow`, `RoomFill.Grid.Window`) was never shot.
- [ ] [open] No highlight through an open doorway from a carried panel of the next room.
- [ ] [open] Probe reconstruction: the six-value ambient cube is the bluntest basis. Try a higher-contrast non-negative reconstruction (Geomerics non-linear L1 form, a ~25 % directionality boost as in Ghost of Tsushima), bent-normal lookup. No precedent on ambient cubes; `pbr-research-3` expects no visible gain from SH at a 0.5 m grid — test against the Cycles room before building.
- [ ] [open] Picture vs robots: the bounce is picture-only, a player on the shadow side of a lit room looks lit while robots count dark; under a flat panel the picture is 2.26× the count, 4 m aside equal, 7 m aside 0.6×. Options: a small GI term in `Perception` from `m_GiProbes`; perception counting the panel's shape. Balance decision.
- [ ] [open] Robots' perception numbers were not retuned for the work-room kit and the grid (rooms more even, ~1.6× the total in work rooms; grid as the house starts 0.10–0.20 vs old 0.6–0.8). `LightBudget` and the alarm's light floor were tuned for one lamp per 70 m².
- [ ] [open] First solve is 5 s in the background for a 106-room hospital; if it has to be faster: coarser wall/ceiling patches or hierarchical gathering.
- [ ] [open] Time the light lag after a switch (the 5 s mechanism is gone, but no scenario shoots a switch over time).
- [ ] [open?] Day weather: verify that the sun patch through windows feeds the solve (`Parts.Moon` × the day's `SunShown`) and reads right; by night the moon's bounce is physically invisible (see 19).
- [ ] [parked] Unity Surface Cache GI (P8): retest once on DX12 with thick walls when Unity 7 leaves alpha. See 19 for why not now.

## 2. Direct light, fixtures, photometry

- [ ] [open] **Panel diffuse light from the rectangle, not from a point** (StealthRectDiffuse via `PolygonIrradiance`, `SurfaceLighting.hlsl` panel branch): wall tops and tall furniture near a panel get the right gradient; +2 polygon integrals per panel light. Check energy on one floor point (the 2.26 on-axis gain lives in the cookie path). Room solve and perception keep the point model.
- [ ] [open] Settle by measurement where `PoolGain` 2.26 enters the LTC highlight (`rawColor` has no cookie): specular-to-diffuse balance of a panel on one floor point.
- [ ] [open] **Photometric fixture table in config**: lumens, face area, lobe, colour class per fixture type. Now all four grid fixtures (panel, louvre, disc, batten) give the same light whatever their size; only panel and batten fit ~3600 lm; the disc gives 2–3× what such a fitting can.
- [ ] [open] Lobe per fixture type instead of the ideal cosine (25 % of lumens in 60–90°, upper walls slightly over-lit): cos^1.35 lensed troffer, cos^1.7 prismatic, batwing for a parabolic louvre (cookie, not LTC); diffuser emission dimming toward grazing view as measured.
- [ ] [parked] Colour temperature by room type (warm ward 3000–3500 K, neutral corridor 4000 K, cool examination): a free, motivated variety. `LampUnify` 1 removes it and also the zones' colour cue on ceiling lamps (`Docs/HouseZones.md` still promises it); one number gives it back. User's decision; then update HouseZones.md / ZonesReview.md.
- [ ] [open] More real fixture families (models + rules): bed-head luminaire with up and down light, surface batten / pendant with an uplight share (lights the ceiling, inverts the wall gradient — back corridors, workshops), perimeter wall-wash slot, low-bay for halls. Uplight fractions are unsourced. Must stay motivated, never decorative.
- [ ] [partial] Night states (Full / Night / Single + dead panels, dead circuits, flickerers exist). Left: a Night/Single room cannot be switched fully on; an unpowered room's switch still looks live; no emergency state (1 lx escape route, exit signs as the brightest thing); no sensor-held corridors; nurse-desk 300 lx island and bed-head watch lights; real practice dims corridors evenly rather than alternating lit and dead fixtures.
- [ ] [open] Grid housekeeping: a lamp moved aside for a grate leaves the tile lattice; ceiling trays dodge panels with the old big lamp's clearance; houses without a suspended ceiling keep the old big lamp (one per 70 m², no real counterpart).
- [ ] [open] Tall rooms: their lamps are spots without cookie (gain 1) next to low rooms' 2.26 — look at the garage hall (also still dark after P42, seed 916066491; suspect `RoomLighting.TallRoom`).
- [ ] [open] `HouseExposure`, `LampWhite`, `LampUnify` live in code defaults only; the content stamp ignores `*.cs` — serialise them or build `FULL=1` when one changes.
- [ ] [open] Per-frame cost of ~500 `RoomLight.Update` not measured.
- **Emitters whose face and light disagree** (light-output-audit.md section 8; anchor 1 scene unit ≈ 200 nits; read its "face now" values with the 2026-12-12 correction):
- [ ] [open] Monitors and TVs (`PropScreen.mat`): face 0.23 for a room glow of 0.40 (~3× too dim) → 0.4–0.6 linear, or lower `StyleGrade.ScreenGlow`.
- [ ] [open] Vending machine: `VendingGlass` 0.35 vs a light of I 0.8 → face ~1.5 or light 0.2–0.3.
- [ ] [parked] Exit sign: light I 0.35 is 15–40× a real sign (→ 0.02–0.05), face 1.6. It is a stealth light: gameplay decision.
- [ ] [open] Table lamps: the pool under the shade is 5–10× too hot (`PictureShare` 0.5 → ~0.1); desk lamp light 2–4× strong (I 1.25). Night/side tables, reading table, sleep pod with the new `LampLit` / `ShadeGlow` were never shot in a room.
- [ ] [open] `LampBulb` (decor without a Light: door lamps, lift, jukebox, carrel, executive desk) stays dim; X-ray film viewer box should be ~10 linear (now under 0.5); keypad backlight 5–25× too bright; car dome light ~20× too strong.
- [ ] [open] Sewer lamps: `UndergroundLights` 3.2 × I 5.5 is 35–70× a real bulkhead (tunnel lit like an office), `SewerGlow` far too dim for that light. Street lamps I 15 → 4–5 for 30–50 lx; town windows 3–15× too bright for the anchor (they must read through the gas).
- [ ] [parked] Robot status lights: I 2.5 lights the floor like a 1500 cd lamp from an 870-nit eye; physical would be 0.02–0.08. Gameplay choice. The robot's cyan beam reads as a hard saturated wedge (playtest).
- [ ] [open] Old big lamp: its cores are now lost in its face; rule `LightLeakTests.DimDecor` still holds decor under 1 — revisit which emitters may leave it.
- [ ] [open] Furniture lights need a visible source: lights were removed from ClinicBench, MedFridge, MedicineCabinet; fume hood, X-ray viewer and display case keep theirs (`EquipmentLight`, `WorkLights`). Add an emissive LED strip / puck at the light's place, or drop the light.
- [ ] [open?] Playtest: "lamps go off over seconds, indirect follows seconds later" — the indirect part is fixed; verify how long the lamp's own fade is.
- [ ] [idea] Small lamps on glossy surfaces as sphere/tube lights (Karis representative point: roughness widened by source radius / distance); URP does not hand the radius to the forward loop — a constant radius per light class is possible.

## 3. Shadows

- [x] [partial] Source sizes, 2026-12-16, not played: desk lamp shade 7 cm, table lamps 10 cm, floor lamp 16 cm (`LevelLightBuilder.DeskShade` …). The flashlight, status lamps and bare sewer bulbs stay at 2.5 cm: that is about their real size.
- [ ] [open] Size-aware shadows not checked on Low presets or other graphics APIs; if `-softshadows` or a preset lowers the soft quality, the scaled bias (`RoomLight.SizeAwareBias` ×3.5) is 3.5× too large (the test pins the asset, not the dev flag). `UI/LookStage.prefab` has its own bias.
- [x] [partial] **Bodies in carried light**: capsule shade (`BodyShades`), 2026-12-16, not played. Left: the raccoon; what crosses the notch of a room that is not a rectangle; stock skin and hair take no such shade. Was: capsule (or ellipsoid) ambient shadows for players and robots toward the dominant direction of the local probe; Unreal quotes 0.29 ms for a ten-capsule character at 1080p. Furniture is already covered by the height map.
- [ ] [open?] Contact shadows for the first centimetres: the project has `ContactShadows`; verify it still works under carried panels and PCSS lamps, and whether it is the suspect of B2 (grid pattern in the flashlight pool).
- [ ] [open] Under a grid only 1–few key panels per room are shadowed lights; the rest shade only through the 0.5 m probes and the furniture height map: no fine shadows from carried panels. Judge in motion whether corridors (one fixture dominates: a body's shadow should shorten, vanish and reappear) need more key lights.
- [ ] [open] Light leaks: B8 (bright line along a wall base, vertical line in a corner; not reproduced — run `leaks` on that house; `darkbox` scenario is broken) and the wall-corner leak deferred at the shadow-cache play. `leaks` was not run on the ceiling grid.
- [ ] [open?] Shadow cache pass hard-codes `SetGlobalDepthBias(1.0, 2.5)` and never sets `_ZClip`, while URP 17.7 uses GetSlopeScaleDepthBias (report "Shadows on Unity 7", item 5): correctness risk; verify whether fixed.
- [ ] [open] Blind stripes blur into plain patches at a steep moon (36°) under the soft filter — the directional light's own softness.
- [ ] [parked] More shadowed lamps for big halls: room rendering layers (P44) or our own visibility bake at load (P45), user's choice pending; fading lamps in and out of the budget (P32); fewer / simpler casters (P33).

## 4. Exposure, tonemapping, bloom, lens

Now (`S16_Derelict`): ACES, exposure +1.35, `EyeAdapt` 1.8 stops, `HouseExposure` 0, bloom 0.1 / threshold 1.2 / scatter 0.6, chromatic aberration 0, lens distortion 0, vignette 0.2, grain 0.2.

- [ ] [open] **AgX, tested fairly**: `StyleTonemap` has only Neutral / Aces / None though URP 17.7 ships AgX (`agxContrast`, `agxMidGrey`). Out of the box it was flatter and lifted the dark room (mean 13.7 → 28.7), so it needs lower exposure and contrast added; A/B in ward, lobby, corridor, dark room; check UI colours.
- [ ] [open] **Bloom as veiling glare**: threshold 0, intensity 0.03–0.08, scatter 0.7–0.85 instead of a threshold; now the threshold is taken before exposure, so bloom does not move with eye adaptation. Lamp faces are now ~9–84 linear, so re-judge after any change.
- [x] [partial] **Exposure policy per room** (2026-12-15, `EyeExposure`, `VisualStyles.TickEye`): metered by the mean solved light of the eye's room (`RoomFillField.RoomLightAt`: its probes with every burning panel's direct light, whichever the light budget draws — lamps as they burn, night state, windows; no metering pass, not the pixels, not one probe), the picture moves 1 − 1/`EyeCompression` (3.5) of the room's stops from `EyePivot` (0.13 × RoomGI: keeps the old deepest lift where it was), up to `EyeAdapt` 1.8 brighter and `EyeStopDown` 0.7 darker, fast into a brighter room (`EyeToBright` 3/s) and slow into a darker one (`EyeToDark` 0.6/s); tests `EyeExposureTests`. Not played: the pivot is derived, not measured in rooms. Left: a bright lamp face in view does not stop it down; no lift on the street or in the sewer; the new numbers live in code defaults (`FULL=1` build, as `HouseExposure`).
- [ ] [open] Seen in shots and not explained: a lit ceiling panel reads dimmer when its room is lit; the dark room's ceiling is rather bright; lit ward floor under lamps about one stop hot (measured before the last balance — re-measure).
- [ ] [open] Screen reflections clamp the reflected colour at 4 (`Reflect`: `maxColorValue`) while panel faces are now far above it.
- [ ] [open] Banding in dark gradients: HDR colour buffer is 32-bit (R11G11B10); try 64-bit and dither; keep grain only as dither. Vignette 0.2 and grain 0.2 were never A/B'd cleanly (the round that tested them was voided).
- [ ] [parked] Day: sun and window glow are 5–100× under daylight against the lamps; raising them needs exposure to follow by day.
- [ ] [idea] Mesopic look tied to real scene luminance (desaturation and blue-green shift below ~3–5 cd/m²) instead of blue lamps — only once night states are in.
- [ ] [idea] Local exposure / local tonemapping (bilateral grid, 0.3–0.6 ms est.) for a lit room seen from a dark one. Changes how dark rooms read: a stealth decision; the reports say not one that lifts shadows.
- [ ] [open?] FOV 65 made furniture read bigger and less toy-like (look round 5) — that round's verdicts were voided by a harness bug; re-test.

## 5. Reflections and specular

- [ ] [open] **Reflection normalised by local light**: scale the probe term by (room bounce + lamps here) / (what the probe says arrives), clamp 0.25–4, weighted by roughness. Fixes dull steel going black where SSR misses and a cabinet in shade shining as if lit. One cube read at the last mip.
- [ ] [open] Do the room probes draw the emissive lamp faces? If yes, glossy floors get a panel twice (LTC + probe/SSR) above `RoomProbes.MirrorFrom`; look round 12 saw the double count (experiment `NoLampsInProbes` only). Check one probe face now that faces are ~18 linear.
- [ ] [open] Pale rectangle on a floor (ward, X-ray room): not reproduced; suspect was the probe box edge on floors mirroring at `MirrorFrom` 0.4 — back at 0.6 now; confirm in play.
- [ ] [open] Bright streak of a lamp's highlight on painted walls at grazing angles, and the roller stipple showing with `_GrazeSheen` (compare `_GrazeSheenOff=1`); judge in motion.
- [ ] [open] **Floors show lamps only as soft blobs — no visible reflection of windows or furniture.** Routes: SSR quality on large floors (half resolution, min smoothness 0.2, fade 0.45 now); distance-based probe roughness (sharp at contact, blurred far; needs our own cube read); a second specular lobe (below); planar reflection (section 18).
- [ ] [open] Second specular lobe (`_Haze`, `_HazeSpread`): sharp core inside a wide dim halo on buffed vinyl, sealed terrazzo, lacquer, glazed tile — one lobe reads either "wet" or dull. About +30–40 % lighting cost where used; tune against photographs.
- [x] Horizon fade of reflections (R against the geometric normal) — stops light leaking into reflections at bevels and normal maps; ~10 instructions; in `StealthFragmentPBR` since 2026-12-16, not played.
- [ ] [partial] `b.f0` clamped to 1 (2026-12-16); left the F82 edge tint. Was: metal tints go over 1 (gold 1.41). Low priority with it: F82 edge tint for aluminium and chrome.
- [x] [partial] Metals built without `SetSurface` keep old values: robots, hatches, the scanned family's metal rule, sewer metal, grate and water done (2026-12-13). Left: city (`AssetBuilder.City` `metal`), style kit (`AssetBuilder.StyleKit` `metal`), the camp, the raccoon.
- [ ] [open] Roughness from normal-map variance baked into gloss mips (build-time, `generate_finishes.py` + builder; custom mips must survive import): stable distant gloss on wood, terrazzo, scans. Specular AA constants: variance 0.159 is in, clamp is 0.3 (paper: 0.42); the per-light projected-space filter is not built.
- [ ] [open] Room probes re-shot while walking: ReflectionProbes.Update 6.7 ms vs 1.9 in the unchanged build. Replace `RenderProbe` with our own cube draw of the room's merged meshes (est. 0.2–0.5 ms vs ~37 ms a probe); [open?] verify whether SSAO is off on probe cameras and the 60 s refresh is dropped.
- [ ] [open] Two BRDFs side by side: `Real_*` scan materials and everything stock-Lit shade with URP's, the rest with ours (do it with the Lit fork of section 1).
- [ ] [open] Ducts: grilles are flat black rectangles; white blotches were dulled by `UtilDuct` relief ×0.25 / sheen ×0.7, not played.
- [ ] [open] Mirrors that reflect (P7).

## 6. Ambient occlusion

- [ ] [open?] **Which occlusion is live, and its cost.** The notes hold two settings: GTAO, radius 1.5 m, intensity 1, direct 0.2 (DefaultVolumeProfile, 2026-12-09) and SSAO intensity 0.85, radius 0.55, direct 0.5 (`PC_Renderer`, 2026-12-10). Measured in the trial: 2.6–3.3 ms at 1440p (not measured apart in the unchanged build; an earlier scenario saw "no measurable difference"). Settle with `perf`.
- [ ] [open] Corner dirt of `Stealth/Surface` reads the AO picture, so any wider or stronger AO doubles wall grime (gain was halved; still −1.7/255 vs −1.0 before). Give the grime its own source.
- [ ] [open] Fade the screen-space radius out near one probe spacing (0.5 m): room-scale occlusion is already in the solve (inference, no sourced radius).
- [ ] [open?] `_ShapeShade` 0.55 multiplies the model's baked AO into albedo for every light (a named PBR mistake); with micro-shadowing in, lower or remove it so it is not counted twice.
- [ ] [idea] Bent normals (XeGTAO port, +25 % of the AO pass): probe lookup direction, specular cone, directional attenuation of unshadowed light. `pbr-research-3` does not recommend it now (occlusion is not a lever in these rooms).
- [ ] [idea] One half-resolution visibility-bitmask pass replacing SSAO + ScreenBounce (AO and short-range colour bleed from one march, thin objects do not over-darken, room-ID leak guard); est. 1–1.5 ms against the two passes' ~4.6–5.3 ms in the trial. High effort.
- [ ] [open] Calibrate AO radius and furniture occluder strength against the Cycles room (as XeGTAO's own settings were tuned).

## 7. Materials and textures

- [x] [partial] **Glass and window panes** (2026-12-13): one recipe, `Glass()` in `AssetBuilder.Materials` — URP Lit premultiplied (reflection kept whole, the diffuse faded), near-black tint (diffuse share ~1 %), alpha = what it takes from the view (0.08 window, 0.12 prop glass, 0.5 tinted car windows), smoothness 0.97, the room probe's reflection, no point highlights (the playtest's "bright sphere highlights"; a lamp shows as its picture in the probe). Windows, prop and stair glass, machine panes, garage cars' windows, scan cover glass. Mirrors silver 0.94. Fixes: the derelict family no longer gives transparent materials an opaque scan (`FamilyLook`), the palette no longer sets glass smoothness 0.25 (`VisualStyles.Recolor`). Open: no refraction and no SSR on glass (probe only: glass in a dark room or beyond the probes' reach shows nothing, the outside face of a window mirrors the room inside); `DoorGlass` (sliding doors' satin glass) and `CarGlass` (team car, tuned in play) unchanged; no dirty glass for the abandoned house; Cycles reference (`room_reference.py`) scales glass specular by alpha, so it now shows glass almost invisible; new Lit variants cost one ~20 min player build.
- [x] [partial] **Live mirrors** (2026-12-13): the nearest mirror in the local player's own room, in view and within 4.5 m, shows the room live — players, robots, the player's own body whole (head included, `LiveMirror.WholeBody` → `PlayerController.MirrorBody`, restored exactly after). Prefab `Level/LiveMirror` (one per house, `LevelArt.LiveMirror`): a camera at the eye's mirror image with an oblique near plane at the glass (`MirrorMath`, tests `MirrorMathTests`), linear HDR into `Screens/mirror.renderTexture` (1280×720 half), shown by `Stealth/MirrorView` on the mirror's own mesh 2 mm in front (screen UV, x flipped, × state picture × 0.9). The glass side comes from its room (not the eye); marked robots stay in the reflection with their x-ray outlines held off for that camera (`XrayPasses.Hold`); feed cameras no longer film the view (TransparentFX out). Other mirrors keep the room probe. Dev scenario `mirrors` (`-housekind`, `-count`) shoots live / probe / near and dumps the raw picture. Brightness (same day): the reflection was ~3× darker than the room. Causes, all fixed: the camera type was not kept by the prefab (now set in `LiveMirror.Awake`: Game, so the room fill and gas passes run for it); with no shadow maps of its own its shadowed lamps read an empty map (LightBudget lights them without shadows for that camera); the oblique lens broke every pass that reads distance from `_ZBufferParams` (SSAO off for the mirror; ScreenBounce's contact shading and bounce radius now take the eye depth from the reconstructed position; near/far set to match the lens, near at the nearest point of the glass for the Forward+ light bins; own Lengyel matrix `MirrorMath.Oblique` with a 20× long lens, test `TheObliqueLensKeepsTheWholeRoomInItsDepthRange`; culling by a plain frustum); the state sheet (painted grey ~0.65) multiplied the picture — now read against its clean level 0.8. Gas starts at the glass for the mirror's camera (`_GasFromGlass`); SSR and FXAA skipped for it. Cost: 2.6 ms a frame while a mirror is live (dev player, 1080p, office restroom). Open: lamps light the reflection without shadows (a neighbour room's lamp may leak through a wall in it); a mirror seen from another room stays a probe; a knocked-out player watching a teammate sees him headless in a mirror.
- [ ] [open] Thin translucency (`_Transmit`): privacy curtains, blinds, lampshades, light diffusers glow from behind; needs a normal-offset or unshadowed short-range fetch.
- [ ] [open] Clear coat (lacquered wood, sealed floors, car paint) and anisotropy (brushed steel) — P5. Wait until the single smooth lobe with gloss variation has been judged; the isotropic LTC table cannot follow anisotropy.
- [ ] [open] Cloth lobe adds energy: base × (1 − sheen·E_sheen), ambient sheen from the lobe's own albedo instead of `0.06 + 0.3·rim³`; integrate our lobe offline and fit.
- [ ] [open] Diffuse corrections (small): Burley renormalisation at high roughness; diffuse gives up `specAlbedo·energy`, not single-scatter only; EON only for acoustic tile and concrete.
- [ ] [open] Parts the material kinds cannot say (`#` rows in `material-audit-1..4.tsv`): glass, mirror, wire mesh, clear plastic, foam, cork; parts that mix materials need a model split.
- [ ] [open] After the audit: orphan materials of replaced names in `Data/Styles/Surfaces/*`; dev tools find metals by "_steel" in the name (`DevAutomation.Layouts/Look/Sheens`).
- [ ] [open] Albedo out of range: `Clinic_Ceiling` 0.885; other kinds' walls 0.74–0.80 (Home, white tiles) left; 26 colour rules under 0.015 linear (133 under 0.03). [open?] verify what `PhysicalMaterials.Albedo` (0.02–0.85) does not reach. Add an albedo validation view (sRGB 30–240).
- [ ] [open?] Lab bench worktop and shelf frame flat black under a lamp (`LabBench/Accent` → `Rack`, powdercoat; real epoxy is satin); supply-shelf reams dark in the game, white in the Cycles export (one of the two maps the parts wrong). Check after the material audit.
- [ ] [open] `ClinicDoorBaked` laminate still 0.46–0.50 (own baked mask, needs a rebake); 65 flat-mask kit materials (plain / acoustic / concrete ceilings at 0.10) are outside the gloss table and its test.
- [ ] [open] Enamel and glaze are optically flat: `gloss()` strength 0.035 → 0.25 (orange peel, a living highlight on the fridge), `ceramic()` relief 1.0 → 3.0. Checked 2026-12-12: still the old values.
- [ ] [open] Anisotropic filtering 4 → 8 or 16 on room finishes (floors, walls, ceilings are seen at grazing). Checked: still 4.
- [x] [done] Old 512 px kit pictures (`Ceiling_Plain`, `Floor_Lino`, `Wall_Panels`, `Floor_Carpet*` and the rest of the old kit's finishes in house looks) were remade as real finishes on 2026-12-13 (`FamiliesBuilder` `Finish(...)`, reflectance kept by `RoomFinishTests`); found done 2026-12-14. Still open from it: `Real_CeilingTiles` is gridless paint despite its name; `carpet_tile()` normal 33° mean → ~14°.
- [ ] [open] `Clinic_Guard` (wall guard) wears the floor vinyl's flecks → its own plain surface.
- [ ] [open] Wall macro unevenness from the cached scan `plastered_wall_04` (low-passed lightness ±0.012, normal 0.5): real trowel unevenness instead of band noise. No download.
- [ ] [partial] Vinyl floor: weld seam, heel scuffs, hairlines are in `vinyl()`; chips enlarged in the big-surfaces pass. Verify in a corridor at grazing that the lamp streak stays one streak with fine breaks; optional mop smears from cached `Smear006` at ±0.02.
- [ ] [open?] Glazed tiles got per-tile lean and albedo joints; the user's kitchen close-up ("no gloss, grout no depth") was not re-shot. Tile joints with their own height (parallax) were never tried.
- [ ] [deferred] Per-instance tint jitter ±3 % lightness by position hash (every cabinet, bed, ceiling tile is the same white) and one shared detail normal (512 px, 0.25 m, faded by 3 m; mask B is free for its strength). Shader work: bundle. **Deferred by the user 2026-12-14** (the ~80 min shader build): do together with the `wear.png` sRGB fix and the cavity shade (asset-audit-2 item 11) in one shader round.
- [x] [done] Scan albedo normalised to neutral grey × one flat colour, 2026-12-14: measured each scan's own hue variation (sd of chroma round its mean) — plastics, porcelain, paper, steel, linen, jersey, felt, leather 0–2.5 %: nothing to keep, their blandness is the flat colour, not the normalising. Wool bouclé (19 %) is a glen check with pink and yellow stripes: kept neutral on purpose (plaid on every office chair). Cardboard (7 %: its torn patches' grey fibre) now keeps it, `colour=0.8` like the woods. The floor and wall scans (`Scan(...)` in `FamiliesBuilder`) never lost their colour (their tint only scales). Sources: Substance Sampler Color Variation / Colorize (keep luminosity), OmniPBR tint as multiplier.
- [ ] [open] Gloss variation only where it shows (highlight width goes with roughness²): glossy floors, doors, laminate, around handles — fine and directional, never blobs (the "wet floor" lesson); none on flat ceilings. Laminate, plaster ceiling and carpet gloss are constant.
- [ ] [parked] Floors keep no dirt or traffic wear (earlier decision: patches read as stains). If revisited: clean/dirty blend by generator masks (kick height, wall-floor junction, under furniture), or decals (P6).
- [ ] [open] The gloss-unit → roughness table behind "finishes at measured gloss" is a derivation: verify on the look-dev stand. Walls were kept at the low-sheen end (mid range showed smudges as greasy blotches).
- [ ] [open] Much of the hospital's cyan cast is in the wall paint and floor materials themselves, not in lamps or grade.
- [ ] [parked] Scans that would need a download (user's permission): mineral-fibre ceiling tile, sheet vinyl / linoleum, glazed wall tile set, 2K wear overlays (Smear006, Fingerprints002, Scratches003).

## 8. Large surfaces and junctions (walls, floors, ceilings, trim)

- [ ] [partial] **Ceiling edge strip** (`DecorKind.CeilingEdge`): now a shadow-line trim with a dark 10 mm reveal, also on posts and correct in tall rooms (2026-12-12). Left: still subtle from across a room; outside corners unmitred; no test for posts or tall rooms.
- [ ] [open] No test for a room-look ceiling at 14 mm (`CeilingGrid.TileDrop`); `ArchitecturePlanner.HangsInAGrid` ignores multi-level rooms.
- [x] [partial] **Coved skirting** (`DecorKind.CoveBase`, `kit_cove`), 2026-12-14: the cove is now of its room's own floor, the sheet or tile turned up the wall as an integral flash cove is (`ArchitecturePlanner.CoveOf` → `DecorPiece.Variant`, `StyleDecor.MaterialFor(..., variant)`), its pattern at the floor's tile size; rooms without a floor of their own keep the house's `Fin_Vinyl`. Test `ArchitectureTests.ACovedSkirtingIsOfItsRoomsOwnFloor`; seen in a hospital ward (beige vinyl curving up under the blue guard band). Open: other house kinds still use the dark wood baseboard; a tiled floor's cove shows its tiles cut along the cove, not a separate cove tile.
- [ ] [open] Fully tiled walls with `Lower == null` still get a baseboard (`ArchitecturePlanner.TilesToTheFloor` covers only a tiled lower band); the gym padding rule is built but not shot.
- [ ] [open] Thresholds under door frames (frames meet the floor bare).
- [ ] [open] T-bar relief of the ceiling grid (flat in the texture); a shadow gap exists in the albedo only.
- [ ] [open] Wall paint has no visible micro-relief from standing distance.
- [ ] [open] Wall corners are sharp box edges: corner beads / rounded plaster corners (M8); wall rail and door casing shapes are plain dark boxes; no hospital crash rail.
- [ ] [open] Likely bugs seen in play shots: a dark slatted object and a black square hole in ceilings.
- [ ] [open?] Suspended ceilings everywhere they hang: Business / DataCenter looks partly moved to `Fin_Acoustic`; rooms with no ceiling named (Lounge, NapRoom, GameRoom, Library, Hall) fall to gridless `Real_CeilingTiles` while troffers hang in them.

## 9. Models and furniture

- [ ] [open] Method stays `designed-model` (study the real thing, construction, per-part materials, baked detail, turntable, critic). Finding to keep: hospital furniture alone under a directional shadowed light reads fine — the flat look came from even light, so judge models under the room's light too.
- [x] [partial] Critic notes left (M6), round of 2026-12-14 (look-dev before/after, independent critic): **bean bag** leather → woven polyester (`fabric`), matt now — left: no gravity folds, shallow seat dent; **partition frame** on its own `anodised` surface (the steel scan without dents, spots, polish; `generate_surfaces.anodised`, no slow waves, smoothness 0.55) — it read as crumpled foil; every `aluminium` part gets it; **hand dryer** (`tech_units.py`) nozzle bigger and forward of the cover, the badge a real dark plate, a bigger lens — left: lens still small, grey grime blotches on the white cover under a hard lamp (wear, not the model); **wall cabinet** (`wall_units.py`) gap 6 → 8 mm, edges 4 → 7 mm, pulls 18 → 24 cm — the critic still sees a hairline gap at 2–4 m and streaky door fronts (laminate's grain reads brushed): second pass the same day: the cause was the laminate's relief, a 4–16 mm pebble at 4° mean tilt that a grazing lamp turned into stucco on every melamine door, desk and drawer (49 materials); now a 2–5 mm pebble at 2.35° (`generate_surfaces.laminate`), the doors read smooth with their gap and rounded edges. Faint horizontal bands on the doors under the stand's hard lamp only are its shadow acne, not the material. Stale: the partition's fabric strip (matt wool now), desk screens plain blue (the stand only; the game gives desks pictures, `ScreenLooks`), coat-rack garments (no prefab has garments: `AssetBuilder.Variants.HookGarments` is never called — racks stand empty). Not done: upholstery seams and sag, bar stool welt (reads fine on the stand), door seams at 3–6 m (judge in game with DLAA).
- [ ] [open] Shape maps for items (0 of 137), hardware (hinges, levers), the flat door frame on plain Metal (M7). Base window (252 triangles) and lamp panel (72) are unbevelled with no shape maps; which variant the hospital loads was not confirmed.
- [ ] [open] Things inside furniture: bottles and boxes are blocks with a label rectangle, items in the medicine cabinet flat dark-red blocks, its lower compartment black, drawer interiors one flat tone.
- [ ] [open] Benches and worktops are bare: clutter at hand reach (detail where players look closely; bare large surfaces are fine if the light is good).
- [ ] [open] Panel lines and door gaps fade at a distance (B7, cause TAA): re-judge with DLAA (now a setting); otherwise wider seams in the models.
- [ ] [open] Levels of detail and triangle budgets (P35, P39): several designed pieces are over budget (work station 21k, gurney 8k, x-ray 7.7k, stall 7k).
- [ ] [parked] Scans vs our designed models for desk, sofa, armchair and others (still shown as scans in the realistic family); the abandoned family still swaps 11 pieces for its own. Decision pending since 2026-11-29.
- [x] [partial] Vending machine (2026-12-14, `machines.vending_window`): the whole front a 7 cm door with its seam round the sides and top, a recessed black kick plate, eight 5 mm compressor vents low at the back of each side, hinge knuckles, a grey bay instead of a white lightbox; and the `gloss` enamel (every gloss thing: fridge, stove, cars…) got a 2.5–7 mm orange peel instead of a 3–33 cm wave at the same ~1° tilt — sides read hammered under a grazing lamp. Glass (same day): the pane was already transparent URP glass (91 % through, Fresnel reflections from the room probe); now it also takes the lamps' glint (highlights on) and a used pane's marks in its shine only — soft finger smears and palm prints at 1.0–1.5 m, a cloth's wipe arcs, dust low (`generate_surfaces.pane` → `Surfaces/pane/mask.png`, `AssetBuilder.Smudged`, mapped once over the pane); face-on in a dim room it stays nearly invisible, as real glass does — judge in game under ceiling panels. Bay light (same day): the even 0.3 glow of `MachineLit` → 0.1 (the white bay's own interreflection) plus a real LED strip — a spot behind the glass's top (`AssetBuilder.BayLight`, an `EquipmentLight`, no shadows, not a `LightSource`) that lights only rendering layer 1 (“Light Layer 1”: lining, shelves, spirals, goods), so neither the case nor the wall behind; top shelves brighter, fading down, shelf undersides darker. A neighbouring machine catches ~5 % of it (no own layer each). The machine now counts as furniture in the room-fill solve (`EquipmentLight`). Last fixes (same day): the hinge side's "rust" blotches were the `gloss` texture's own fingermarks (14 % of every gloss surface, 2–12 cm, at every height) mirroring the bright floor — no shader term (each switched off on the stand, `SET=`) — now 4 % and fainter drops, which also cleans the hand dryer's cover (its grey belly left is shading: it faces the floor); the header got a thin dark bezel. Left: the header's glow is the shared dim `MachineGlow` (not raised: decor stays under 1).
- [x] [partial] Rowing machine and punching bag designed (2026-12-14, `gym.py`; the old ones in `rooms2_body.py` / `rooms_fit.py` are out of their `MODELS`). **Rower**: an air ergometer — open moulded housing with domed side covers pierced by 18 radial slots over a dark ten-blade fan, a red damper lever by the hub, the handle parked on a hook with its chain into a guide, the monitor tipped up to the rower on a bent arm, two pale footplates with heel cups and blue straps on a bracket, an anodised fluted rail with a steel track, a moulded seat with two hollows on four rollers, front wheels and a rubber end stop (8.5k triangles). **Bag**: a polyethylene base with carry grips, shoulder ribs and a yellow fill cap, a rubber bellows neck, a red vinyl body of four panels bellied ~6 % and puckered at the seams, between black end panels with piping and a flat sewn top (5.9k). Two critic rounds and a code review (the drum was closed — the fan never showed; the monitor face was buried; plates and hook floated; stitches baked sideways: all fixed). Left (critic): more drive detail at the rower's front; vinyl sheen and creases only from the surface, not modelled. Not played.
- [x] [partial] Garage lifts and the car on stands (`Tools/Blender/garage.py`, prefabs LiftCar, LiftEmpty, CarOnStands): a floor-plate two-post lift — blue powder-coated channel columns open on their inner face with the locking ladder, base plates with anchor bolts, sheave caps, door guards, carriages with dark two-stage arms and rubber pads (raised: under the sill at the jacking points between the arches; empty: swung in along the columns), the power unit (motor, white oil tank, green button, hose) and a raised diamond-plate cover between the posts; the car on the lift has an underside (pan, subframe, rear beam and springs, drive shafts, discs, oil pan, tank, exhaust with silencers, oily brown); the car on stands sits on red ratchet stands with saddles, the bare hubs show bright discs and red calipers, the loose rims are steel. Rules in `PartSurfaces` (`LiftCar/AccentLift…`, AccentUnder…, `CarOnStands/AccentStand…`). Left: the sedan itself (body, wheels, interior) is not remade — the next garage item; wear on the lift columns (chips at the plates and pivots, drip under the power unit) is the shader's general wear only.
- [x] [partial] The sedan (`garage.sedan`: CarParked, CarHoodOpen, LiftCar, CarOnStands, and the street's `city_sedan`): a late-eighties four-door notchback. The body is one grid built from its plan (rounded corners), side profile (hood, deck, boot; sill and overhangs) and one cross-section (a rocker turned under, a flank swelling a little below the middle, a crisp shoulder line, a crowned top), with the arches cut and the panel gaps of the doors, hood and boot pressed in only where they belong (`seam`); bumpers in the body colour wrap round the corners (`plan_band`) with black rubbing strips and an air dam; the cabin is tinted glass with a painted roof and A/C pillars a few millimetres over it, a black B pillar, belt seals and a cowl; curved dark arch liners; tyres with shoulders and tread grooves, five-spoke alloys with nuts (the street copy keeps light tyres and plain discs); the open hood is a thin panel off the top surface, 50° up (under 1.75 m: `SpaceRulesTests`). Left: the windscreen has no black frit border; the interior is still blocks; the street copy is about 20k triangles (was 10k).
- [ ] [open?] White equipment's bump read as stucco in the Cycles export; plastic / powdercoat reliefs were since retuned for the 2K scans — verify on the CT scanner and a medicine cabinet (highlight should be a compact streak).

## 10. Windows, sky, outside, day and night

- [ ] [open] Weather (day or night per house, `HouseWeather`, `StyleSky`) is built and **not played**; open question whether day should change what robots see.
- [ ] [open] **The window pane**: the facade pane is an opaque unlit slab. From a lit room a night window should be a dark mirror of the room (one pane R ≈ 0.077, double glazing ≈ 0.14, smoothness ≥ 0.95, box-projected probe or SSR); by design it shows the gas outside — design call.
- [ ] [open] Night: the window glow lights the room ~27× more than what the window shows (gas 0.004). Lower the glow or raise the gas / sky behind the glass. Day: the outside seen through the glass is 70–350× darker than an overcast sky.
- [ ] [open] Neighbour buildings' windows are flat white / pale-blue rectangles (no interior, no frame); street lamp globes barely stand out.
- [ ] [open] The user's favourite look — a dark room lit warm through blinds from a street lamp — works only where one global moon direction happens to face the windows. Route: a static shadowed spot outside a window (the shadow cache holds it), per street-side room; it would be a `LightSource` robots count (a player in a stripe is seen) unless made picture-only.
- [ ] [open] Is warm window light consistent with a foggy green night outside (user's question)? Real towns: 1–4 lx window patch, warm or neutral, 10–100× the room around it; in a dead city windows read black. Decide the fiction (street lighting on or off), then moon phase could be a per-level parameter (idea).
- [ ] [open] After the moon retune: direction 22° is new for robots too; `MoonShown` draws it brighter than robots count; outdoors and other rooms were "not looked at".
- [ ] [parked] Neighbouring buildings as prebaked models or part of the cubemap (user's idea): measured — would help memory, load time and the windows' look, not the frame rate. Town was trimmed by distance instead (triangles not re-counted; parked cars near the house changed).
- [ ] [open] Sky cubemap brightness was never read against the anchor (only its multipliers).

## 11. Atmosphere and particles

- [ ] [open] The game's own gas (`GasFog`) with the new light: not looked at in a dark room with a flashlight; ~3.5 ms of GPU in one trial measurement.
- [ ] [idea] Dust motes in light shafts (particles lit by the room's probes) near windows and under dead panels — light, not fog. Must not lift blacks.
- Volumetric fog: see 19.

## 12. Anti-aliasing and image quality

- [ ] [open] The user plays TAA + FXAA, no upscaler; FXAA ≈ 1.5 ms. DLSS / DLAA / FSR 2 exist as settings (P41): judge the trial picture under DLAA (sharp far detail, B7) and DLSS Quality (frees GPU for the look); SSR ghosts under upscalers.
- [ ] [open] B2: faint grid pattern in the flashlight's pool on dark steel (suspects screen bounce, contact shadows, TAA).
- [ ] [open] Specular shimmer in motion on bevels and rolled edges with the new gloss levels: judge with `_SpecularAAOff`.
- [ ] [idea] Mild sharpening after TAA (CAS / RCAS) instead of FXAA on top of TAA.
- Banding and dither: section 4.

## 13. Content and lighting design

- [ ] [open] Contrast comes from the building's state, not from decoration: lit against unlit rooms, dimmed corridors, desk islands, bed-head lights, exit signs, screens, a window patch (three to nine stops of motivated range). A fully lit office is physically low-contrast (ceiling : wall : floor within about 2×) — do not chase contrast inside it.
- [ ] [open] Dress rooms that are already dark (equipment glow, screens, window light) rather than adding dark rooms; "half the room unlit", "some lit and unlit rooms look really ugly" (playtests).
- [ ] [parked] A house state with ceiling lamps dimmed or off plus task lights (the Blender bench's best tiles): changes what robots see — a stealth balance decision.
- [ ] [idea] Occupancy-sensor corridors (lights rise for a robot or a player, 15–20 min hold) — real practice and a stealth verb.
- [ ] [open] Decals (P6): posters, labels, signage, scuffs at kick height, leaks under dead panels, stains on ceiling tiles; clean/dirty variants.
- [ ] [open] Dead diffusers: grey now (`LampPanel` albedo 0.62); slightly dirty / yellowed would separate them further from lit ones in dim rooms.
- [ ] [open] Ceiling variety by building age: lensed panels, prismatic lenses, parabolic louvres (dark upper walls — a period look for one building type, not a default).

## 14. Characters, robots, held items

- [x] Players, robots and items are stock Lit: room light by per-renderer SH (late after a switch), URP's BRDF, no furniture-style shade, no capsule shadow — sections 1, 3, 5. Done 2026-12-16 by `Stealth/Lit` and `BodyShades` (not played).
- [ ] [open] Robots' and hatches' metal at `_Metallic 0.35` (not by the metals table).
- [ ] [open] Held item and hands: B5 (hand pose wrong with various items); flashlight shadow size (section 3).
- [ ] [idea] Skin, hair, eye and cloth shading of the human models under the new light (own shaders Skin / Hair exist) — not looked at in this trial.

## 15. Performance needed to afford the above (parked by the user)

- [ ] [parked] **GPU gap**: trial 13.5–18 ms vs 8.9 ms unchanged at 1440p (hospital seed 8, TAA + FXAA, RTX 3070; separate runs differ by 2–3 ms — compare only switches flipped inside one run, `PERFQUICK=1 … run perf`). Costs: fixture rectangle highlights (LTC) ≈ 2.5–3 ms (height-map walks < 1), SSAO 2.6–3.3, ScreenBounce ≈ 2, FXAA ≈ 1.5, SSR ≈ 1 (the last three are in the unchanged build too).
- [ ] [parked] Candidate cuts (each changes the look): highlights only from the strongest / nearest N fixtures per pixel or room, or only on surfaces glossier than now (cut-off is roughness 0.8); SSAO at half resolution or a smaller radius; drop FXAA under TAA.
- [ ] [parked] Property blocks cost set-pass calls (1014 → 368 without) — the Lit fork (section 1) removes them.
- [ ] [parked] Per-marker GPU recorders gave only FrameTime.GPU on this card; a review suspects WrapAroundWhenCapacityReached — one more try if pass timings are wanted (or RenderDoc, `Tools/renderdoc_frame.sh`).
- [ ] [parked] Whole-house views of `perf`: 10–19 fps vs 36–69, main thread 54–103 ms with 0.4–1.6 MB of garbage a frame — not looked into. Outside the house: 22–24 ms from the house's own rooms seen from outside (not the town, not lamp shadows); "no town" reading slower is unexplained.
- [ ] [parked] "Screen effects off" for the Low preset (SSAO, SSR, bounce off together removes the normals prepass: −2.1 ms, P41); presets reaching 60 fps (P36).
- [ ] [open] **2026-12-16/17 performance nights** (goal: the original build's frame rate, no spikes). Done: exact shader cuts, lamp caching (StillLamps + anchors, ShadowCache per-caster data), soft-shadow search/filter from tables, furniture-sky walk unrolled, URP fallback copy and the dev-only probe-diffuse branch out of `Stealth/Surface`. Hospital p50 13.7 → 13.0 ms, garage 11.2 → 10.8 (original 10.1 / 7.5); the whole remaining gap is the lit pass (RenderDoc: garage 12.3 vs 7.9, hospital 18.8 vs 10.0 replay ms), shadow-map drawing equals the original. Biggest parts (shader lab, replay ms garage / hospital): lamp shadows 1.95 / 3.0, grid fixtures' carried walk 0.8 / 1.8 (switch `-perfoff carried`, few pixels in two views — user to judge), furniture sky 0.66 / 0.61, room light 0.62 / 0.72, panels 0.64 / 0.37. Next ideas: `_StealthRects` as a StructuredBuffer (dynamic cbuffer indexing), fewer shadow taps where the penumbra is narrow (look change).
- [ ] [open] **Shader lab** (fast way to time a shader idea, ~1 min instead of a build): capture a frame of the dev player in RenderDoc, compile the variant offline with pinned registers, swap it into the capture and time the replay against neighbouring base runs; identity swap reproduces the frame (0 pixels, ±0.03 ms). Step counts from traces do not predict time — only timing does. Its scripts lived in a session scratchpad: worth moving into `Tools/` if kept.
- [ ] [open] Build cost: a `Stealth/Surface` edit is ~35 min (384 variants), a new URP define 1–2 h+; `.hlsl`-only edits do not reach the player without touching `Surface.shader` or `CLEANCONTENT=1` — bundle shader items.

## 16. Tools and verification

- [ ] [open] **Commit decision**: sort the worktree into what stays; before committing: `ProjectSettings.asset` has a `preloadedAssets` guid swapped by the editor (not ours). Then write the kept details into `stealth-styles`.
- [ ] [open] Cycles ground truth (`roomexport` + `Tools/Blender/room_reference.py`): the exporter still writes a static batch once per renderer (script drops copies); glass in a merged mesh casts a solid shadow; `SCREEN_GAIN` 4. Use it to calibrate sections 1, 3, 6; add a photograph-against-render comparison for one room.
- [ ] [open] No A/B exists of micro-shadowing / multi-bounce AO / wider specular AA alone (first seen together after the clean content build).
- [ ] [open] Scenarios missing or broken: a switch shot over time; grid corridor shots face a wall; `leaks` on the grid; table lamps, gym padding, interior windows not shot; `darkbox` builds no box.
- [ ] [open] Tests: `GlowLampTests.AFaceSetAsNumbersIsDrawnAtThoseNumbers` needs a graphics device (skipped by the normal `-nographics` run); `HouseFeatureTests` point-of-interest check was relaxed to allow one miss — look before merging; ceiling-edge tests of section 8.
- [ ] [open] Dev tools out of date: `b_ours` / `c_panels` comparisons equal the baseline; LookDev / SurfaceRoom default to URP shading; globals not reset by `VisualStyles.Restore`; `Trial()` values reset by a style re-apply; look rounds 1, 3, 4, 5 were never rerun after the harness fixes.
- [ ] [open] **Red NullReferenceException** seen once in the development console in a `bigsurf` ward shot: not in `Builds/host.log`, cause unknown, not checked against the earlier build. Separate: NullReference in `SewerLocation.BranchAt` / `SewerRoute.Update` in the grid scenario's corridor run (not from this work).
- [ ] [open] Pitfalls to script away: after `FORCE=1` the first test run fails 4 `HumanRigTests` (second cycle passes); `MaterialGloss.Mean` caches by path (regenerate masks with the editor closed); a new `DevAutomation.<Name>.cs` twice overwrote an existing scenario file.

## 17. Unfixed playtest issues that affect the look

From the plays of 2026-12-10 and 2026-12-11; fixes built after them are **not played yet** (lamp glow, dead diffusers, table lamps, ducts, weather, furniture shade, material audit, lamp faces, big surfaces, trim).

- [ ] [open] "Shading is inconsistent; some lit and unlit rooms look really ugly"; "everything shaded the same except the moon patch — one modern feature in an old game".
- [ ] [open] Surfaces and furniture "flat and simple, lacking detail both from shading and design"; "only metal looks right; paint, tile, ceiling, door respond to light alike"; the user's later read: what lacks is material diversity per object and light/shadow interaction, not texture size.
- [ ] [open] "Models look worse with better lighting": no contact shadow where furniture meets wall and floor (walls are not in the height map), sharp edges, uniform colour.
- [ ] [open] Waiting room: floor wet near / matt far; uniform dirty wall patches. Corridor "wet floor with dark patches" was traced to the vinyl gloss map (evened since) — confirm.
- [ ] [open] Wall highlight streaks of panels; flat black duct grilles; glass highlights; hot pool in the medicine cabinet (lights removed there).
- [ ] [open] Kitchen close-up: tile without gloss, grout without depth, fridge without highlight, no contact darkening.
- [ ] [open] Small lit rooms read "early 2000s": one hue, no light-dark range, plain walls, the lamp a white rectangle.
- [ ] [parked] Frame rate: 30 fps outside, 54–58 in wards at the time; 36–55 fps in the "winners" build.

## 20. From the before/after walk video (2026-12-12)

- [x] **Lobby stays dark** (hospital seed 8, frame 20 of the walk) — not a lighting bug (2026-12-14): the house's bounce solve finishes ~8 s after the start and the walk recorded after a fixed 6 s; the ceiling lit up 2 s into the walk (frames 55 → 60, top third 33 → 79). `walkrec` now waits for `RoomFillField.GIReady`; solved, the lobby frame is 78 mean against 28 (`Logs/walk/ab2_0020.jpg`).
- [partial] **The house's bounce solve is slow**: hospital seed 8 (181 rooms, 276 lamp groups, 256 windows, 138 screens, 31 standing lamps) took 22.5–26 s off the main thread. Done 2026-12-14 (`RoomRadiosity.Room.SolveAll`, not played): each room's visibility tables are built once on all cores; the bounce and gather walk only the set bits of a row through flat position/normal/area arrays instead of every pair through 80-byte patch copies; all of a room's lights (lamp groups, windows, moon, screens, standing lamps) are solved in one pass, so a pair's form factor is worked out once per round for all of them; rooms of 500+ patches spread their rows over all cores; rooms start biggest first. Now **14.1–14.5 s** (own lights 12.0 s, passages 2.0 s). Results are the same: test `SolvingARoomsLightsTogetherGivesWhatSolvingEachAloneGives` (bit-identical, big room included); the walk frames are within run-to-run noise. Tried and dropped: storing each pair's share (CSR) was faster again but held about 600 MB for this house. Then the rays (same day): each room keeps its own copy of the cells round it (whose cell, furniture heights) instead of asking the house-wide tables at every cell; a ray within one storey works out its storey once, not per cell; a ray inside a rectangular room skips the stretch outside the box round its furniture; borrowed probes cast no rays. Same answers: test `TheRoomsOwnCopyOfTheCellsGivesTheSameLightAsTheHouseTables` (dev switch `RoomRadiosity.NoRoomTables`, an L over two storeys and a lamp next door behind a tall cabinet — the case a review caught). The solve's stages are now timed apart: **11.5–12.8 s** in all — visibility 6.7–7.4 s (41 s CPU), the rooms' own lights 3.0–3.6 s (17 s CPU), passages 1.8 s; slowest single room 2.2 s. Next routes: probes in one column share their path across the plan (three heights, one walk), coarser wall/ceiling patches far from the probes, solving the entrance rooms first. **Behind loading (2026-12-14, not built or played):** a peer reports its house built only once `RoomFillField.LightReady(seed)` (at most `Arrival.LightWait` 40 s), so the car drives on in the tunnel until every peer's light is solved; a new session's black screen waits for it too (`LoadingRules.LightGiveUp` 40 s). The ceilings no longer light up after the player sees the house.
- [ ] [open] **Window frame goes dark** seen from a lit corridor into a dark room (last frame of the walk): not the furniture height map; likely frame faces in the wall plane read the dark room's probe cell (`RoomGI.hlsl`), a shader fix.
- [ ] [partial] **Furniture grounding**: contact pass lengthened, sky share 0.88, GTAO tightened; chairs and the round table still float a little. Next: a floor contact term from the furniture height map, or per-lamp contact shade not averaged over 8 lamps.
- [partial] **Lamp shades clip to flat white** (`_InnerPeak` 2, test requires > 1.5; the lamp's own Light alone clips them). Under AgX (2026-12-14) they keep a soft gradient; recheck at night in a flat.
- [ ] [partial] **Walls too clean**: orange peel and darker scuffs added; far walls still read smooth. Next: decals (leaks, scuffs at trolley height), darkening near door handles.
- [ ] [open] **Flat, even office light**: physically right, but little mood and few dark places for stealth; a lighting-design question (night states, task lights, fewer panels left on).
- [ ] [waiting for the user's decision] **Corridors brighter than rooms** (about 1.5x): dimming them to 0.6 of a room fixed the washed corridor but also changes the light robots see the player by, so it was taken back out (2026-12-12). **Question: dim corridors for the picture only (robots see as before), or for gameplay too?** The same choice applies to leaving more panels on at night.
- [x] [partial] **Surface maps too uniform** (user's observation 2026-12-12; research reports/PBR material authoring practice.md, and its audit of our pipeline, outside the repo). Measured on screen (LookDev `VIEWS=1`, SurfaceRoom `SURFVIEW=1`): a painted wall's smoothness 0.544 +- 0.018. Cause: the shader's uneven sheen, edge polish, dust and satin fingerprints (`_SheenVary`, `_EdgePolish`, `_Dust`, `_SmudgeSheen`) were 0 on every material. Done: all four set by the builders (`SetSurface`, `WallPaint`, `Finish`, `KitWear`), sheen variation strongest mid-range so chrome does not clip to a mirror, scans get a 5-40 cycles-a-tile band in sheen and normals (`scanned(meso=)`), grey metalness in the kit made 0 or 1, steel mask metal 1, test `MaterialRangeTests`.
- [x] [partial] **Patterns in the textures, not only in the shader** (user's request 2026-12-12). Per surface: `generate_surfaces.story()` (wiping streaks along the grain, hand-polished patches, dried spots, scuffs, sheet dents, brushed lines) and `scanned(cavity=)`, set for steel, powder coat, plastics, leather, ceramic, cardboard, woods, gloss, laminate, terrazzo. Per model: `Tools/Art/shape_story.py` writes each baked mask's alpha (0.5 nothing; handled near edges shinier, grime out of crevices duller and darker, wiped faces) for all 287 models, read by `Stealth/Surface` with `_SheenVary`; `shapebake_all.sh` re-adds it after a bake, `MaterialRangeTests` checks every mask has it. Measured gain is small on top of the shader's terms (prop smoothness spread 0.132 -> 0.136 median). Open: the pattern is derived from the bake, not authored (no per-part story: a handle, a seat, a door's push plate); wipe noise is in UV space (steps at seams possible); surfaces drawn in code other than gloss/laminate/terrazzo, and walls/floors (no model mask) have only the tile's story.
- [ ] [open] **wear.png is read as sRGB** though it holds four masks (a third of what was drawn). Every wear number was tuned by eye against that; read as drawn, edge wear bares ~4x the edges and scratches come out ~6x (tried and reviewed 2026-12-12). Fixing it means retuning `_EdgeWear`, `_Scratches`, `_Smudges`, `_Stains` everywhere, or rescaling the channels in the shader.
- [x] [partial] **Rooms darker than real ones** — lifted 2026-12-12 on the user's word ("try to lift it"). Office and home finishes now sit in the lighting standard's range: walls 0.27 -> 0.56 (`Real_BeigeWall`), plasters 0.60-0.62, `Paint_White` 0.74, sage / slate 0.45 / 0.40, ceilings 0.47-0.68 -> 0.80 (`Real_CeilingTiles`, `Fin_Acoustic`, `Ceiling_Plain`), carpets 0.04-0.15 -> 0.09-0.20, concrete floors 0.03-0.15 -> 0.18-0.24, panelling 0.011 -> 0.06, flats' wallpapers 0.09-0.22 -> 0.33-0.45 and floors -> 0.09-0.25; dark scans are tinted above 1. `RoomFinishTests` holds the ranges for office, business, headquarters, data centre, flats, hospital. Picture only (perception reads lamps, not surfaces). Open: the settled picture gains less than the numbers say, because the eye adaptation lowers exposure as the bounce rises; `RoomRadiosity.Bounces = 4` now cuts ~9 % of the bounce at these reflectances; a few texels exceed albedo 1 (`Home_StairFloor` grid lines, `Home_Wallpaper*`, `Real_ConcreteClean`, 1-3 %); scans' `_WearColor` does not follow the tint (scratches darker than the lifted floor); dado bands, coves and the 135 furniture colours at the 0.02 floor were not touched; warehouse and garage not looked at. **Kept (user, 2026-12-13)**: the lifted colours stay; if rooms end too bright overall, fix it later by fewer lit lamps and closed windows, not by darkening finishes.
- [x] [kept] **Shader gloss patterns off** (2026-12-13): global `_ShaderSheenOn` = 0 (default) drops the smoothness patterns laid from the shared wear/relief maps (clouds, wipes, fingerprint and scratch gloss, burnish from screen edges); gloss comes from the surface and model textures, dirt and dust still dull. Walk: 0.3–0.9 % of pixels change, calmer blotches on duct boxes; walls unchanged. Kept by the user (2026-12-13: per-surface tuning instead); 1 brings the old look back.
- [ ] [open] **Occlusion in the albedo**: `_ShapeShade` 0.55 on every material, walls darkened at floor and ceiling by `_Contact`; physically it belongs to indirect light only. Try 0 with RoomGI carrying it.
- [ ] [open] **Robots, doors, window frames, hatches, cars are flat URP/Lit** (one colour, no maps, no wear; 133 materials; metal 0.35 at `FamiliesBuilder.cs:520`): give them entries in `MaterialSurfaces`.
- [x] [partial] **Robots and devices on real surfaces** (2026-12-13): the 12 robot and device materials (`Art/Materials/Robots`, what every robot wears in every style — most kinds are `Invariant`, the family versions never reached them) are Stealth/Surface: service shells moulded plastic (satin; sorter and vacuum gloss), industrial bodies, limbs and the laser posts powder-coated steel; their own colours kept (`AssetBuilder.Materials` `Robot(...)`, remade from fixed colours each build). Window frames of the scanned family powder coat (`FamilySurfaces`). LookDev now finds robot and sensor prefabs. Open: wheels are one merged part with their hubs (no rubber tyres without splitting the models); sensor mounts `attach_*` have no UVs (one texel); door glass, stair glass and windows have no glass surface; the `gallery` scenario shows nothing (the camera stands in gas — broken in the old build too); `DoorShadow` gets the style's Furniture smoothness 0.25 at runtime (palette quirk; fixed for surface materials in the next round, DoorShadow itself is URP Lit and still gets it).
- [x] [partial] **Old kit finishes without maps** (done for every finish a house look uses, 2026-12-13): 25 materials moved off the flat mask onto surfaces of their own, same reflectance — new finishes in `generate_finishes.py` (`tile_small`, `tile_checker`, `wallpaper_damask`, `wall_panel`, `padding`, `epoxy`, `corrugated`, `diamond_plate`, `grating`, `rubber_floor`), plaster ceiling, carpet tile, vinyl, tile floor, herringbone and concrete scans; trims on powder coat and rubber. Gloss marks (`story()`) added to glazed tiles, floor tile, block, metal ceiling, rubber, stone. `RoomFinishTests.EveryRoomFinishHasItsOwnReliefAndSheen` holds it. Open: 37 unused old kit finishes still flat; `story()` scuff width is in N-pixels (half as wide at 2048); the data centre's floor lost its two-tone tile look (now sheet vinyl); vault walls lost their rivets.
- [x] [partial] **Car, sewer metals, hatch on real surfaces** (2026-12-13): the car's paint is gloss powder coat (orange, light wear), its trim powder coat, black parts rough plastic, tyres rubber, seats leather (`BuildCarMaterials` `Made`); the car bench's worktop timber, pegboard laminate, radio window gloss plastic (`FamilySurfaces`); the scanned family's metal rule no longer makes half-metal flat grey (0.35): bare `Metal` is steel, the rest powder coat (`FamilyLook`) — the hatch and props outside houses; sewer rails and pipes steel, stripes powder coat (years worn), grate full metal, water no metal. Runtime: the palette's recolour no longer overwrites `_Smoothness` of Stealth/Surface materials (`VisualStyles.Recolor`, `OnSurface`) — the style's Furniture 0.25 had made every surface material on its list near matt. LookDev finds `Prefabs/Vehicles`. Open: wheels are tyre and hub in one part (the hub is rubber too); the sewer grate is still URP Lit (alpha clip); car glass unchanged; not seen in the game.
- [ ] [open] **Edges of unbaked models**: 38 robots, 5 sensors, 143 items, kit trims, fixtures, door hardware, windows, vents export hard or plainly smoothed edges; call `shapes.finish` (bevel + weighted normals) in `generate_models.py`, `robots.py`, `style_kit.py`, `style_families.py`. Needs a model re-export of everything.
- [ ] [open] **Texel density spans 11x** (wall paint 819 px/m, cloth 9309 at 2048; the player halves them): import cloth, wool, felt, leather at 512-1024, keep walls and floors full size.
- [ ] [open] **No roughness from normal variance in the mips** (Toksvig at import); the shader's specular AA is screen-space only.
- [ ] [open] Metal rooms (`Vault_Floor`, `Booth_Floor`, `Shop_Ceiling`, `Floor_Diamond` now full metal) may read near-black with lamps out: not looked at in the game.
- [ ] [idea] Video tooling: `walkrec` scenario + `Logs/walk/merge_walk.py`; baseline worktree `.claude/worktrees/gi-base`. Hide the HUD and add head bob for a more game-like capture.

## 18. Other possible routes not yet evaluated

General techniques for a photoreal real-time interior, not tested here. All `[idea]`; cost and fit unknown unless said.

- [ ] [idea] **Hardware ray tracing on the RTX 3070** — shadows, AO, reflections, GI. Check availability: in the reports URP had ray-traced effects only in HDRP and a roadmap promise for URP in 7.x; the project runs DX11 (DX12 measured slower on this alpha). UnifiedRayTracing runs in the player against runtime meshes — a building block for our own ray-traced shadows of key panels or a ray-traced room solve.
- [ ] [idea] Ray-traced (or compute-BVH) visibility inside the per-room solve: exact shade from furniture and walls instead of the 2D heightfield; still solved once per house.
- [ ] [idea] DDGI-style probe volume updated at runtime with rays, kept per room (our room graph stops the leaks DDGI cannot); gives moving doors and bodies a place in the bounce.
- [ ] [idea] Adaptive Probe Volumes: bake is editor-only today (only pre-baked scenarios blend at runtime); watch for a runtime bake or sky occlusion in Unity 7.x.
- [ ] [idea] ReSTIR DI for many shadowed fixtures / ReSTIR GI: needs hardware RT and a denoiser; reports put it out of reach on a 3070 at 1440p — re-check only with an upscaler.
- [ ] [idea] Radiance cascades (screen-space or world-space): no temporal history; a thesis measured 2 / 6 / 26 ms at low / medium / high with flicker at low.
- [ ] [idea] SDF or voxel GI (Brixelizer-style, ~1.7 ms at 1080p published): voxel size against our thin walls is the known problem.
- [ ] [idea] Third-party GI for URP (Radiant GI, HTrace WSGI, Lumina): none lists Unity 7 or publishes frame times; re-check when Unity 7 is out of alpha.
- [ ] [idea] Per-room visibility volume baked at load (P45) used also for soft area shadows of carried panels (cone-trace toward each panel's rectangle).
- [ ] [idea] Light cookies from IES profiles or light functions for non-diffuse fittings (spots, wall packs, torches); for diffuse troffers the reports expect no visible return.
- [ ] [idea] Screen-space shadows (Bend Studio style) for small lights and the flashlight; translucent / coloured shadows through glass and curtains.
- [ ] [idea] Parallax-corrected box probes are in use; add several probes or a proxy shape for L-shaped and multi-level rooms.
- [ ] [idea] Planar reflection for the largest glossy floor in view (corridor, lobby) — one extra camera, hard in a multi-room view; or SSR with a temporal filter and contact hardening on High.
- [ ] [idea] Screen-space refraction and rough (frosted) glass via the opaque colour pyramid (the opaque copy was removed in P46: it would come back).
- [ ] [idea] Subsurface scattering for skin, wax, plastic lamp covers.
- [ ] [idea] Parallax occlusion mapping or tessellation for tile joints, brick, floor seams (shallow scans were tested and rejected in 2026-11; joints with their own height never tried).
- [ ] [idea] Triplanar / stochastic (histogram-preserving) tiling and macro variation maps against repetition on large walls and floors.
- [ ] [idea] Mesh decals or DBuffer decals with their own roughness (footprints, drips, tape, edge wear), also for extra specular variation.
- [ ] [idea] Photogrammetry or more CC0 scans for hero props and surfaces with real colour variation (downloads need the user's permission).
- [ ] [idea] Trim sheets with 45° normal bevels for architectural trim (casings, rails, skirting) instead of box meshes.
- [ ] [idea] Histogram or illuminance-metered auto-exposure (meter light, not pixels); Unity 7 promises physical light units and auto-exposure for URP — check what alpha a22 has beyond the Fixed exposure volume.
- [ ] [idea] Lens: physically based bloom kernel, subtle lens dirt on bright fixtures, restrained vignette; depth of field for held items and inspect views; motion blur (per-object, low) — each must be judged against "implies a cheap lens".
- [ ] [idea] Colour management: Khronos PBR Neutral was judged unsuited (short shoulder) and Tony McMapface untested; a grading LUT authored against photographs of real hospital / office interiors.
- [ ] [idea] HDR display output (the scene already has a wide range: lamp faces, exit signs, screens).
- [ ] [idea] God rays through blinds and doorways without froxel fog (screen-space or mesh shafts), tied to the real light — must not read as fog (user's verdict on volumetric fog).
- [ ] [idea] Fixture life: ballast flicker patterns, warm-up of fluorescent tubes on a switch, colour and output drift per fixture age (±30 % room to room is realistic), a tube out in a louvre tray.
- [ ] [idea] Emissive screens with moving content lighting the room in time with the picture (screens already feed the solve at a fixed colour).
- [ ] [idea] Cloth and hair shading (Charlie sheen with energy conservation, Kajiya-Kay / Marschner hair), eye shading (cornea refraction, wet highlight) for characters seen close.
- [ ] [idea] Wet surfaces after a leak or cleaning (lower roughness, darker albedo) placed by the generator as a motivated gloss variation.
- [ ] [idea] Camera feel: slight handheld sway, a less wide FOV (see section 4), exposure that holds in doorways.

## 19. Tried and dropped — do not repeat

- [rejected] **Volumetric fog** (URP hidden `VOLUMETRIC_FOG`): wired, shot, removed. User: at visible densities it reads as real fog, not as light; lifts blacks; +0.5–0.9 ms; the define costs a ~2 h shader rebuild and 4× lit variants without a stripper.
- [rejected] **Accent downlights / wall-wash rows** ("wall rows", "panel 40 % + wall rows"): good in stills; user: would feel artificial, more so in motion — use as little as possible. Also a hospitality idiom, not office or hospital practice.
- [rejected] **Stronger uniform fill or bounce**: RoomFill ×4 read as fog / a photo filter; GI ×2 washed out; bounce ×1.8 with house exposure −0.8 made lit rooms flatter. Bounce stays ×1 (most of the gain comes by 0.4–0.6).
- [rejected] Screen fill (`RoomFill`) on top of GI: adds ~3 %, not needed.
- [rejected] Up lights at lamp floor hits: a gentle ceiling glow only; shadowless ones leak into dark rooms; 41–80 extra lights a view.
- [rejected] Moon bounce in the solve ×1 and ×5: a physically right bounce of a moon patch is 1/30–1/100 of a lamp, invisible at fixed exposure.
- [rejected] Probe GI from room reflection probes (look rounds 9–12): brightens what is already lit, leaves ceilings and cabinet insides black, double-counts panels.
- [rejected] **Unity Surface Cache GI** (not taken now): light ~10× too weak, replaces ambient, leaks at thin walls by its own docs, ~4 s warm-up, no published cost, compute fallback only on DX11.
- [rejected] Third-party GI assets, Lumen-style cache, surfels, runtime lightmap bakers, wide-range auto-exposure: leaks, lag, no Unity 7 support or far over budget (report 1).
- [rejected] AO as a lever: no AO at all is only 2.2–2.5 % brighter; GTAO ×2 and ×4 ground furniture a little and double the wall grime; radius ×2.5 gives dirty blotches; SSAO at 1.5 m is unusable (noisy, every surface dirty); GTAO compute path + temporal filter looked the same.
- [rejected] **Two-pass / cut-off fixture loop** (walk and rough highlight only for fixtures lighting the pixel ≥ 1/10 of the strongest): 15.4 vs 15.8 ms, no gain, 0.4–0.7 % of pixels changed; taken back.
- [rejected] Furniture wear features `_SheenVary`, `_EdgePolish`, `_Dust`, `_SmudgeSheen`: no visible difference at room distance (turntable: 0.1–0.3/255 on pale pieces). Only a dark glossy worktop gains.
- [rejected] Walls at mid-range gloss (0.63, mirroring the room): smudges and clouds show as greasy blotches.
- [rejected] SSR thresholds 0.5/0.62: dull steel went black in blotches; back to 0.2/0.45 with walls and ceilings kept out of the trace in the shader.
- [rejected] `RoomProbes.MirrorFrom` 0.4: "wet" floors and a pale floor rectangle; mirrors add almost nothing in lit rooms from standing height (a floor mirrors 6–8 % at 50–60°). Back to 0.6.
- [rejected] Louvred fittings alone, panels and probe reflections alone, material response and wear under even light (Blender bench): little change — gloss is only worth what the light gives it to reflect.
- [rejected] Chroma ×0.5 on albedo against the cyan cast: the cast does not move.
- [rejected] Warm lamp white (1, 0.8, 0.58): too sepia for a lit hospital; neutral (1, 0.94, 0.85) kept.
- [rejected] Contrast +10 in the grade; AgX out of the box (see section 4 for the fair re-test).
- [rejected] Brute-force grid (every panel a shadowed point lamp): lobby 10.8 → 14.1 ms, kitchen 12.1 → 16.6 ms; replaced by carried panels.
- [rejected] Downward spot instead of the point room lamp (P29: 1.5–2.5 ms faster but dim and uneven); Deferred / Deferred+, per-light shadow LOD (P43); GPU Resident Drawer (1 ms slower, P30); DX12 + split jobs (P40); STP upscaler and MSAA (B7); smaller far shadow maps / 16384² atlas.
- [rejected] Retuning the one global moon as a street lamp for every room: lights only rooms whose windows face it; made robots count the moon ~7× brighter until split into raw × `MoonShown`.
- [rejected] Not recommended by `pbr-research-3`: DFG LUT instead of the analytic fit, Kulla-Conty on top of ours, anisotropic GGX (LTC table is isotropic), per-class dielectric F0 table (all within 0.039–0.053), Khronos PBR Neutral for scenes with light sources in view, LTC sheen (sampler slots), FFT glare.
- [rejected] IES import for diffuse troffers; stochastic ray-traced shadows (MegaLights) in a forward renderer — report 2, "not now".
