# The colour-mad eyes: design and first build

The fifth after-effect of the nurse's sedative (the user's request, 2026-12-14): for a while the player sees the house in
bright, wrong colours: walls, floors, ceilings, furniture, robots and other players each changed in its own way. It is
the most complex one, so this design came before any code.

**Decided (2026-12-15):** both lies are in: robots look harmless and teammates look hostile. Duration 40 s (my pick,
between the dizziness and the hearing ones), palette candy and toy-shop (my pick).

## What it is for

The other four after-effects attack one sense each: the keys (muddle), balance (dizziness), speech (backwards) and hearing
(haunted ears). This one attacks **sight's reading of danger**. A stealth player reads the house by colour: robot status
lights (blue sees, yellow hears, red alarm), lit and dark rooms, the green or red zone lamp. The debuff scrambles that
reading for 30–45 s. It is never fully blind: the player can still sneak, just not trust what they see.

## How it looks, by kind of thing

| What | What the player sees | Why |
| --- | --- | --- |
| Walls | Candy pastels in broad bands that crawl slowly upward (world height + time): pink, mint, lemon, lilac | The room still reads as a room, but feels wrong |
| Floors | A loud two-colour checkerboard in world XZ (0.8 m squares), its two colours swapping hue every few seconds | Strong motion cue under the feet, slightly sickening |
| Ceilings | A deep saturated violet-to-teal gradient with a slow shimmer | Keeps "up" readable while the walls swim |
| Furniture | Each piece one flat toy-plastic colour (hashed from its position), glossy, with a thin dark outline from a rim term | Looks like a toy-shop version of the room |
| Robots | **Lie: harmless.** Soft pastel (baby pink, mint) with their status glow turned into a calm warm white | The dangerous ones stop looking dangerous |
| Other players | **Lie: hostile.** Chrome-grey with a red "alarm" rim glow, like a robot in chase | Teammates look like threats |
| Lamps and screens | Bloom up, hue cycling slowly | The light sources sell the trip |
| Whole screen | Gentle chromatic aberration at the edges, a slow breathing of saturation | Ties it together; fades in and out like the dizziness |

Gameplay never changes: robots see and hear exactly as before. Only the haunted player's own peer renders it.

## How it would be built (the recommendation before the build)

The game draws most surfaces with its own shader `Stealth/Surface` (all styles' walls, floors, ceilings and furniture).
Robots, glows and some families use `Universal Render Pipeline/Lit`, and people use `Stealth/Skin` and `Stealth/Hair`.

**Recommended: recolour inside the shaders, keyed by a per-material "class".**
- Each material gets a class: wall, floor, ceiling, furniture, robot, player or glow. The builders already know what
  every material is for (`SurfacesBuilder`, `StyleKitBuilder`, `ActorsBuilder`, `HumansBuilder`), so they write it as a
  material property.
- A global shader value `_Hallucinate` (0..1, set only on the haunted player's peer, with the same fade-in and fade-out as
  the dizziness) blends the albedo toward that class's hallucination colour. It is computed from world position and time,
  so there are no textures and no extra passes.
- `Stealth/Surface`, `Skin` and `Hair` get the blend directly. Materials on URP Lit (robots, glows) would have to move to
  `Stealth/Surface` or to a small wrapper shader; this is the largest single job and the main risk.
- Cost: a few ALU per pixel while active, nothing while off (the global value is 0, the branch is uniform). No new
  render targets.
- A light full-screen pass on top (the existing post-image path) adds the chromatic aberration and the breathing
  saturation.

**Rejected:** a full-screen recolour only. It is cheap, but it cannot tell a robot from a wall, so the "lie" about robots and
teammates is impossible. An ID buffer via URP rendering layers could tell them apart, but it adds an extra target and
variant churn in Forward+, against the frame-cost plan.

## What the first build has (2026-12-15)

- `Sedation.Colours`, the fifth kind: `WakeWith` cycles five, `ColoursTime` 40 s, `ColoursFade` 3 s in, 6 s out
  (`AilmentRules.Colours`, tested), replicated as `PlayerController.ColoursUntil`.
- Walls, floors, ceilings and furniture: in `Stealth/Surface` itself (`Art/Shaders/Haunted.hlsl`). No material classes
  were needed: a room's finish already says so (`_Finish` 1) and its facing tells a wall from a floor or a ceiling; a
  thing's toy colour is hashed from its model's map slice and its paint.
- Robots, devices and other players: two RenderObjects passes (`HauntRobots`, `HauntPeople`) draw them again over
  themselves with `Stealth/HauntedActors`, picked by rendering layers 8 and 9 that `Stealth.Level.HauntedSight` gives
  their renderers. Lit by the house's lamps, so the lie never makes a robot easier to see in the dark. Robots' status
  glow is covered (not turned warm white: the pass cannot tell a lamp part from the body).
- Not built yet: the edge chromatic aberration and breathing saturation (a post effect), hue-cycling lamps and screens,
  and recolouring of the few materials still on URP Lit (some family props and glows). Not seen in the game yet.
