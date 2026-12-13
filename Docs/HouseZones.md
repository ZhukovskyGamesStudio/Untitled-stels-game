# The world and the zones of a house

The user's spoken design brief, 2026-12-07. The danger zones already exist in the generator (`DangerZones`, section 5 of
[LevelRefinementPlan](LevelRefinementPlan.md)), but they had no reason in the world. This document gives the reason and what follows from it.
**Goal:** a player who walks into a house builds the picture in their own head: where it is safe, where the robots work, where the
center is (the most valuable and the most dangerous place), where to go for easy loot and where to go for great things at a risk.

## The world

The apocalypse happened a couple of years ago, and it is still going. An uncontrolled AI (not necessarily evil) has become the main
force on Earth and pursues its own goals. Almost all robots work for it, except the renegades. The closest reference is "Terminator",
but there the machines have already rebuilt everything, while here the rebuild is happening right now and is far from finished.

The AI converts the city to its own needs. The robots need power stations, construction, assembly shops for new robots, data centers
and computing power, antennas, transmitters and communication nodes, disposal and recycling, and repair and modification of robots.
Everything that was convenient for people and is not needed by machines goes to recycling. Example: a sofa is useless to robots, so it
is taken apart: the fabric becomes membranes, the nails go to the smelter, the wood is burned or thrown out.

Thematic echo: Lem's "Invincible" (necroevolution) is the user's favourite book. It is a mood reference, not a plan: we do not rebuild
the robots and zones around it.

## Zones of a house

A zone is how far this part of the house has already been converted for machines.

| Zone | What it is | Who is there | Color in code |
| --- | --- | --- | --- |
| **Living** | The robots have barely done anything yet: the house looks the way people left it | service robots, few | green |
| **Shop** | Partly recycled and sorted, active work is going on | guards, sensors | yellow |
| **Hub** | The most important part of the building: the thing the machines took the house for. The best loot is here, and it is very dangerous | guard robots | red |
| **Dead** | Parts where the robots deliberately do nothing: ruined, half flooded. Machines optimize everything, and spending effort on such places is not worth it, since there are plenty of other zones around | renegades | new |

## The safe zone

There is a safe zone, as in Payday, but built our way: the robots do not try to get in, because it is not worth it.

- **Cannot enter:** the sewer, crawl spaces where a robot does not fit.
- **Will not go without need:** flooded, puddled, half-ruined places (dead zones).
- **During an alarm** the robots search for intruders and climb into some of these places: a target has appeared. In Payday the cops
  do the same during an alarm: they climb into every gap, even the ventilation.

A dead zone is safe from the AI's servants, but not from the renegades who live there.

## What the machines do in each kind of house

| House | Work | Status |
| --- | --- | --- |
| Hospital | repair and modification of robots, possibly assembly of new ones | decided |
| Station | power station | proposal |
| Offices (data center, headquarters) | computing power, communication nodes and antennas | proposal |
| Warehouse | sorting and stocking raw materials | proposal |
| Garage | disposal: machines are taken apart for metal and parts | proposal |
| Residential building | recycling: furniture and household goods are taken apart for materials | proposal |

## How the player learns it

Through the environment, with no text in the face: how everything looks, notes the player finds. Entering a house, the player sees:
it is flooded here, there will be no robots; this is living space, the robots have not done anything yet; here is sorting, work is
going on; and over there is the center.

- **Thresholds** between zones are noticeable but not loud: not a scanner frame and not a pressure door.
- **Light, sound and the look of the transition** between zones are separate work. This is the key to the intended feel of the game.
- **We do not change the robots' looks for now.** We take the existing ones, and some of them may change behavior.

## Rejected

- An alarm as a signal running along a wire: unclear and strange.
- A zone that "turns red" for a while after an alarm: not it. It is enough that it is clear where the center is.
- A hospital that "still heals by the old program".
- Explicit explanations to the player (a sign about the house's work, frames, pressure doors).

## Open questions

- **Panels and relays as targets:** the idea is liked, the form is not. Think it over.
- **Cables that thicken toward the hub, as a compass:** it is unclear whether it will work well. Try it.
- **A link light on a robot:** probably superfluous, but worth trying.
- Which robots move where and whose behavior changes: renegades go to the dead zones, service robots to the living space.
- Where the robots climb during an alarm and where they do not.
- How much of a house is dead and where it comes from (ruins, flooding and ruin openings already exist in the generator).

## Done (branch george-experiment, 2026-12-07)

The first attempt. Claude made every decision below. They are not the user's decisions, and the game tests them.


- **Zones are connected areas** (`DangerZones.Assign`, the generator step `Zones` now runs *before* the furniture). Before, each room
  got its color separately, by depth with a random spread. Now:
  - **The hub** grows from the "heart" of the house: from the safe, and if there is none, from the deepest room of the kind the machines
    took the house for (`DangerZones.HeartType`: hospital: operating rooms, X-ray, laboratories; offices: server rooms and the control
    room; garage: the shop; warehouse: the storage; station: server room, laboratory, control room).
  - A room joins the hub if it opens into the hub or into a corridor next to it, until `RedShare` is reached.
  - **The shop** is the rooms and corridors closest to the hub, up to `YellowShare`.
  - **Living** is the rest; the entrance and the rooms next to it always.
  - The path from the entrance to the exit does not enter the hub, as before.
- **Dead** (`DangerZone.Dead`, the fourth value; the danger order is `DangerZones.Rank`: living and dead 0, shop 1, hub 2).
  - A house gets up to `DeadParts` = 2 parts of `DeadPartRooms` = 3 rooms each, together at most `DeadShare` = 10 % of the area,
    with chance `DeadChance` = 0.8.
  - Parts are chosen far from the hub, dead ends first, on one floor.
  - These are never dead: the path to the exit, corridors, the entrance, the exit, the safe, the storage, the charging room, the control
    room and the hidden room.
  - A part on the ground floor is flooded with chance `FloodChance` = 0.6 (`LevelLayout.Flooded`); the other parts are ruined.
- **Robots:**
  - Servants do not stand or walk their route in dead rooms. After an alarm (`DeadSearchTime` = 60 s) and while a guard is hunting,
    dead rooms join the route (`DangerZones.Patrols(own, room, hunting)`).
  - A renegade stands in a dead room if the house has one: that is its lair, and it carries things there. On its route it walks only in
    its own dead part.
  - A part without a renegade gets one with chance `DeadRenegadeChance` = 0.75 (a kind from the house roster).
  - Dead rooms and their openings have no traps, sensors or cameras.
  - Loot there is `DeadLootBonus` = 4: between living (0) and shop (6).
- **Furniture** (`FurnitureZoner.cs`):
  - The house is first furnished as if there were no zones, then the `ZoneFurniture` pass **replaces** some items in place: the new item
    fits into the footprint of the old one, back to the same wall. So walkability, windows, doors and the point of interest do not suffer
    (the first attempt, adding groups, broke the robots' routes: twice as many groups were thrown out by the walkability check).
  - These are not replaced: tables and counters (terminals and the point of interest are on them), sofas and shelving (the place of the
    point of interest), crates with loot, the item by which a room is recognized (`SignaturesOf`: the meeting-room table, the post
    counter), the hospital equipment and the garage machines; robot rooms, the safe, corridors, the garage boxes and the paint shop.
  - The new item is not taller than the old one where height matters (windows, wall-mounted items), and does not open where nothing
    opened before.
  - Living stays as it was.
  - In the shop 35 % of the items are replaced: sorted stock (crates, boxes, cages, carts, barrels, paper bales).
  - In the hub 65 %: machines by house kind. Hospital: manipulator arms, parts shelves, 3D printers, docking stations (only in the hub;
    the hospital's human rooms still have none). Offices: servers, network cabinets, UPS units, air conditioners, radios. Garage:
    tires, barrels, parts, scrap heaps. Warehouse: crates, cages, batteries. Residential building: sorting, batteries. Station:
    batteries, UPS units, docks. Cable growths everywhere.
  - In the dead zone 20 %: junk (boxes, paper, trash, barrels).
  - From a replaced item the loot is removed, and with chance 50 % one loot point lies on the floor in front of it.
  - Its own random stream (`Salt.ZoneFurniture`): the rest of the house's furniture is the same as without zones.
- **Light** (`RoomLighting.ByZone`, the brightness of the color is kept, since robots see by it):
  - living: human lamps;
  - shop: cold white;
  - hub: turquoise and 20 % darker;
  - dead: the lamps are off for good, and the switch does not turn them on.
- **Look of the dead** (`RuinDecor.PlanDead`, in any style):
  - a ruined room: rubble, soot and oil on the floor, mold and peeling paint on the walls;
  - a flooded room: a film of standing water on the floor (material `FX/FloodWater`, `StyleKit.Flood`) and streaks from the ceiling.
- **Threshold:** a metal strip across the opening between different zones (`FloorDecor.ZoneEdge`; the same as
  between different floors).

Not done yet:
- notes;
- zone sound;
- panels and relays;
- footsteps in water sound like on a floor (the water has no collider);
- the map and the HUD show the dead as living.
