# House generator 2.0: design

Goal: houses where the rooms differ strongly from each other (any length and shape: rectangular, angular, rounded, on one floor
and on two or three) and that still stay good stealth levels: loops to go around, cover, dark corners,
dangerous open halls, vertical lines of sight. Everything stays deterministic from the seed and is built from prefabs.

## 1. What is wrong now

A house is a grid of 10 x 10 m cells. A room is a cell (or several cells with no wall between them). Walls and doors
(`HousePlan.Walls`), furniture by quarters of a cell (`Quadrants`), the stairs in a corner of a cell, light and dark by cell,
the map (`MapSketch`), the architectural decor (`ArchitecturePlanner`), sensors, autopilots and tests (~25 files) all rest on this grid.
So the variety is limited not by the generator but by the data model, and the model is what we change first.

## 2. Data model: a floor plan of polygons

```
HousePlan
  Footprint[floor]          outline of the building on a floor (not necessarily a rectangle: L, U, with an inner courtyard, setbacks)
  Rooms                     Room: Id, Type, Floor, Levels (1..3 floors high), Outline (polygon), Tags
  Walls                     WallSeg: A, B (a segment, may be diagonal), Floor, Height, RoomLeft/RoomRight (−1 = street)
  Openings                  on a wall segment: Door / Open / Vent / Squeeze / Window, position t and width
  Voids                     holes in the floors: atriums, stairwells (+ railings along the edge)
  Stairs                    the stairs: type (corner U-shaped, straight flight, open in an atrium), floors, place
  Raster[floor]             0.5 m raster: the room Id in each cell, for fast queries "where am I", free floor, dark
```

- **A room outline** is an orthogonal polygon on a 0.5 m step plus "corner treatment": a 45° cut, a rounding by an arc
  (an arc is a polyline of segments of ~0.8 m), and whole special shapes: circle/octagon (rotunda), trapezoid.
- **Walls are derived from the outlines**, not set: the shared border of two rooms is one wall, the border with the street is an
  outer wall. We merge collinear pieces, and at the joints there are columns (like the corner posts now).
- **The raster is the source of truth for queries** (`RoomAt(point)`, is there free space for furniture, is the point dark, which
  part the map has opened); the polygons are for geometry. The old APIs (`RoomCenterAt`, `IsDarkAt`, `Neighbours`)
  stay but work by rooms, not by cells, so consumers change as little as possible.

## 3. Generation pipeline (top down, the way an architect works)

1. **House program.** The house type (`HouseKind`, already in the route: now only Office) sets the list of spaces:
   how many, what areas, who is next to whom (kitchen by the lounge, meeting rooms by the hall, server room deep inside, toilets by
   the corridor), the depth of privacy (lobby at the entrance → open offices → private offices → server room/vault with loot).
2. **Building mass.** The outline of the first floor (rectangle, L, U, courtyard, "dumbbell") and the floors above (setbacks, a
   terrace on the roof of the lower one). It grows with the house, as now.
3. **Zoning.** We cut the outline into areas for the program: recursive division (BSP) with weighted areas,
   then **spine corridors** (the common zone): straight, with a bend, ring-shaped; the spaces are strung on a spine.
   Neighboring areas merge into L/T/U shapes, and some halls are through, with no corridor ("open space").
4. **Shape.** Each room gets a shape grammar by type: cut or round the corners, a niche, a bay window, columns in a big
   hall, a rotunda instead of a rectangle. Plus **set pieces**, ready-made vignettes (a round hall with a reception desk, a glass
   meeting room, a server hall with a raised floor, a director's office with a safe) inserted by the program: memorable places.
5. **Vertical.** Atriums (a hole through 2-3 floors with galleries and railings), double-height halls (warehouse, lobby, server room),
   mezzanines, open stairs inside an atrium, stairwells. An atrium is a vertical line of sight and sound.
6. **Connectivity.** A graph of doors on adjacencies: a skeleton (everything is reachable) + loops (stealth needs ways around) + secret
   paths (crawl spaces, gaps) as alternatives; we limit dead ends and the path length to loot. We compute the graph metrics and check them with a test.
7. **Filling.** Furniture is a layout grammar over the polygon, not over quarters: "along the wall" (strips by the walls going
   around doors and windows), "islands" in the center (clusters of desks, a meeting table), "passages" (keep 1.2 m from doors),
   columns and niches as places for cover. It works on the raster of free floor, so it fits any shape.
8. **Guards, light, loot.** Patrols along corridor loops, cameras at corners with a good view (computed on the raster), lasers in
   openings, dark and flicker by room, loot by depth of privacy.

Each step is pure C# with its own random stream (`RandomChannel`), as now; from the house seed it is the same house on all peers.

## 4. How it is built in Unity (the "prefabs only" rule stays)

- Walls: a straight segment is a stretched cube block (as now), a diagonal is the same block rotated; an arc is a chain of short
  blocks with posts at the joints. Openings cut the segment (jambs, lintel), and doors stand in an opening of any direction.
- Floors and ceilings: the floor polygon minus the voids → 0.5 m raster → maximal rectangles → stretched slabs;
  the edge is under the walls, so no steps are visible. An atrium is a hole + a railing along the edge (a railing prefab).
- The navmesh is baked at runtime, and the shape does not matter to it. The `Stairs` zone for stairs stays.
- Windows are on outer segments where the length allows; on arcs there are none.
- The style decor (`ArchitecturePlanner`) already works by "wall faces": we teach it diagonals and arcs (baseboards bend as a
  chain, panels only on straight pieces).
- `MeshBatcher` merges by room, not by cell.

## 5. Stealth gameplay that must be recalculated

- **Perception across floors:** now "the same floor" means by floor index. In an atrium a robot on the gallery must see and hear the
  bottom, and a ceiling muffles sound only where it exists: `Perception` asks the plan whether there is a slab between the points.
- **Map:** `MapSketch` draws segments and polygons (diagonals and arcs), and an atrium is visible on both floors.
- **Dark and light** are by room; in a big hall there are several lamps by a layout, and some may be off:
  dark islands inside the hall.
- **Narrow places:** a long corridor is a dangerous straight line of sight; the generator must give niches, columns or turns in
  corridors longer than ~15 m.

## 6. Tool: a house plan as a picture, without running the game

`Tools/dev.sh plans` (an EditMode test or a batch method) writes SVG floor plans for 20 seeds: rooms in different colors,
doors, crawl spaces, stairs, atriums, furniture, patrols, cameras, metrics (loops, dead ends, depth). Iterations on the generator
take seconds, and a "critic by pictures" (as for models) judges variety and readability. This is the first thing we write.

## 7. Checks (tests)

Determinism; everything is reachable (graph and navmesh); walls do not intersect or overlap; a door is at least the width of the opening plus jambs;
furniture does not intersect walls, doors, stairs and each other; railings along the whole edge of the voids; variety metrics on 100 seeds
(shares of room shapes, spread of areas, number of atriums, loops/dead ends in corridors); a budget for the number of walls and slabs (performance).

## 8. Stages

| # | What | Visible in the game |
| --- | --- | --- |
| 0 | The `HousePlan` model + the current generator moved into it unchanged + SVG plans + adapters for the old APIs | nothing changes (a check that the base holds) |
| 1 | The new pipeline: program, building mass (L/U/courtyard), BSP zoning, corridors, rectangular and L/T/U rooms of any size, door graph with loops, furniture by grammar | rooms of any length and shape, corridors, houses of different shapes |
| 2 | Corners and special shapes: 45° cuts, roundings, rotundas, octagons, columns, niches, set pieces | angular and rounded rooms |
| 3 | Vertical: atriums, halls 2-3 floors high, galleries, open stairs; perception and map through the voids | rooms of several floors |
| 4 | House types (office, bank, laboratory, hotel…), balance, variety metrics, autopilots | houses of different character |

### What is done (2026-11-12)

All stages 0-4 are in the code: `HousePlan` (0.5 m raster, walls from borders + slanted/arc segments, openings on walls, gallery railings),
`PlanGenerator` (mass bar/L/T/U/courtyard/H + an annex, lobby at the facade, stair halls, corridors, BSP by size classes, L/T merges,
corner cuts and roundings with "pockets", rotundas and octagons, atriums 2-3 floors high with galleries, Kruskal connectivity + loops, crawl spaces, gaps),
`Furnisher` (furniture on any room shape, passages of 1.25 m, `EnsureWalkable` removes barrier furniture), `HouseKinds` (office, business center,
data center, warehouse, headquarters: they change the room program and the shapes). `LevelGenerator` is "generate and check": up to 16 plan variants, the
first one where every room can be reached is taken. Plan pictures: `Tools/dev.sh plans`.

Not done: columns, niches and set pieces; floor setbacks (an upper floor smaller than the lower one); open stairs in an atrium; corner cuts are perhaps too frequent;
generation takes ≈ 0.6 s on a big house.

## 9. Open decisions

- Whether to make house types other than the office (stage 4), and which.
- How "real" an architecture we want, against a "game" one (mazelike, secret passages).
- The size of a house in meters now grows by a 10 m grid; the new generator allows smooth growth: how to tie it to the quota and the team.
