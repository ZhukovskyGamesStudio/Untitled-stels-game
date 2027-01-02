# The bigger car

The team's van made bigger and wider, so that a player stands and walks in it upright, its inside arranged anew. **The user approved
this layout on 2026-12-25 ("we can start with that and do changes along the way"). What is built and what is not: section 6.** How it
works in the code — the `stealth-sewer-car` skill; "today" below is the van before.

The user's wishes (2026-12-25): six seats with the driver's, two or three of them in front, the rest a worn couch along a wall, found
somewhere and put in; the results of a house seen from the front row and from the couch; a free and wide middle; a terminal of the same
AI as in the bunker, a crafting station, a place for Linus, storage. This page is the layout that came out of them.

## 1. What is wrong with today's van

| | Today |
| --- | --- |
| Height inside | 1.53 m; a player is 1.80 m standing and 1.10 m crouched, so everyone crouches |
| Walkway | 0.53 m at its narrowest, beside the second row; a player's body is 0.50 m wide |
| Floor one can walk on | 3.0 m² out of 6.5 m² behind the front seats (what a body 0.5 m wide can cover, walking in from the sliding door) |
| Cab | walled off: from its three seats one gets out through the doors only |
| Things to use | the workbench is 0.65 m over the floor; the radio and the teleport button are on the dash, out of sight of the back seats |

## 2. The size

The van is built after the GAZelle family. The bigger one follows that family's own step up, the city minibus with a high roof:
GAZelle Next Citiline, about 6.1 × 2.1–2.2 × 2.7 m, wheelbase 3.745 m
([sizes](https://autodeal.com.ph/cars/gaz/gazelle-next/citiline), [maker's brochure](https://os-automotive.com/upload/iblock/ab9/GAZelle_NEXT_BUS-citiline_A64R42_210x297_Eng_2019.pdf)).
Ours is a little wider and longer than the real one: a player's body needs more room to pass than a real passenger does.
The nose, the dash, the pedals and the wheel keep their shape, so the van keeps its face and the driver's poses hold.

| | Today | New | |
| --- | --- | --- | --- |
| Body length | 5.5 m | **6.4 m** | with bumpers about 6.7 m |
| Body width | 2.06 m | **2.36 m** | with mirrors about 2.7 m |
| Roof | 2.20 m | **2.68 m** | with the hatch 2.76 m, with the aerial laid back 2.81 m |
| Wheelbase | 2.9 m | **3.7 m** | |
| Height inside | 1.53 m | **2.01 m** | 0.21 m over a standing player |
| Sliding and rear doors, height | 1.37 m | **1.89 m** | one steps in upright |
| Floor behind the front seats | 6.5 m² | **9.4 m²** | |

**Turning.** A longer wheelbase turns wider. With the steering angle raised from 34° to 40° the turning circle stays today's
(radius about 4.4 m). A simulation with the car's own rules of motion took this body from the camp's bay into a side tunnel, and
from a hall's first cell into a side mouth, forward only, without backing up (`CampPlanTests.TheWholeVanTurnsIntoASideTunnelWithoutBacking`).

## 3. The layout

Everything stands along the walls, from the front to the rear:

| Driver's side | Door side |
| --- | --- |
| the driver's seat | the front passenger's seat |
| **the couch**, 2.3 m, four places, windows behind it | the sliding door |
| | **the AI's terminal**, 0.8 m, the wide screen over it: across from the couch |
| **the loot floor**, 1.6 m, up to the rear doors, two shelves over it | **the workbench**, 1.3 m |
| | **the cabinet**, 0.85 m, by the rear doors: Linus's bed below, the four crates over him, his pack on top |

| | Today | New |
| --- | --- | --- |
| Seats | 8 | 6: two in front, four on the couch |
| Narrowest place on the way | 0.53 m | **1.0 m** between the couch and the workbench; 0.93 m past the loot floor's edge, which one can step over |
| The same with the couch taken | 0.53 m | 0.66 m past their feet; a player's body is 0.50 m wide |
| Floor one can walk on (measured as in section 1) | 3.0 m² | 5.6 m², the loot floor counted |
| Loose loot that lies without touching | about 50 small things or 10 of two cells, on the whole floor | the same, on the loot floor and its shelves |

**Two in front, not three.** A third front seat closes the way from the cab to the back, and the couch has room for four. The game's lobby
takes six players, so every place can be taken.

**Storage goes up, not along.** Two crates side by side and two over them, with Linus's bed underneath, take 0.85 m of wall; four in a row
would take twice that and leave no room for the terminal. How high a crate stands does not matter in use: E at any of them opens all of
them in one window, as today. The trunk upgrade still adds crates one by one; a bay not bought yet is closed with a net.

**The middle stays free.** Today loose loot lies all over the floor, the walkway too. In the new car it lies only on the loot floor and on
the two shelves over it.

**The rear wheel** stands in the couch's last 0.3 m: the couch is sawn out round its housing and the cut boarded with plywood.

## 4. What one uses inside

| | Today | New |
| --- | --- | --- |
| **Couch** | two rows of van seats | faded corduroy, one back cushion from another couch, a split arm under duct tape, a crocheted blanket, bolted to the floor with steel angles, a lap belt screwed on for each place |
| **AI's terminal** | none | the bunker's own kind: a pre-war console and a tube screen with amber letters, a printer, a loudspeaker, scrap computers under it, the AI's camera under the ceiling |
| **Results of a house** | one sheet outside the windscreen | **two screens in the car** with the same picture: a wide one on the wall across from the couch, 1.0 × 0.6 m, 1.7 m from the eyes; a small one, 0.5 × 0.3 m, over the middle of the dash between the two front seats, 0.9 m from their eyes and below their view of the road. The sheet outside goes |
| **Workbench** | a low worktop, 0.65 m over the floor | a worktop at standing height, 0.90 m, a board of tools over it, bins, drawers, a lamp |
| **Crates** | a stack on the floor | the cabinet's four bays with wire fronts: one sees what is inside |
| **Linus** | a cushion by the rear doors | a bed of planks with a blanket and a small lamp under the crates, by the rear doors; his pack lies on top of the cabinet, 0.55 m under the ceiling: the biggest one fits lying |
| **Loose loot** | anywhere on the floor | the loot floor inside the rear doors, chequer plate with a low yellow edge, 1 m²; two shelves over it with a net along the front, 0.7 m² each |
| **Radio** | in the dash | stays there, in reach of both front seats; two loudspeakers in the panel over the windscreen for those behind |
| **Fuel, teleport button** | in the dash | stay there for the front seats; a big dial and a second button in the panel over the windscreen for those who stand behind them. Before the teleport is bought, a blank cover is screwed over its place |

The luggage net with bedrolls over the couch and the bars along the ceiling are decoration.

**What the terminal does.** The Bunker's AI speaks from it to the team, by itself only when something has happened: an errand is done, the
way on is fuelled, a drive begins (it asks to look at the screens), the car has arrived. Asked with E, it says what to do now: the errand
and how far it is, or the fuel still missing, or that the car is ready; in the camp it gives the errand, as the chief there does. The line
is typed on its tube and spoken from its loudspeaker; at rest the tube shows the errand and the fuel. Its eye under the ceiling turns after
whoever stands nearest: a look, no more. The upgrades are still bought at the garage's bench.

**How today's rules change:**

- *A seat gets its own direction.* Today everyone who sits is turned to the road; on the couch one faces the wide screen, and can still turn
  the head to the windscreen.
- *Moving over* from seat to seat works across the whole car.
- *Leaving a front seat:* E on the door's handle leads outside, as today; E at nothing leads into the walkway, right behind the seats.
- *Getting up* anywhere inside one stands upright; today one is put in a crouch.
- *Loose loot* goes to the loot floor and the shelves, wherever in the car it is let go.
- *The teleport button* works standing too; today only from a front seat.

What stays: the car leaves when everyone sits, and nobody gets up on the drive to the next house, which takes seconds. The terminal, the
workbench and the crates are used while the car stands, or while someone drives it through the sewer. The shredder stays under the bonnet,
fed from outside.

## 5. What changes outside the car

- **The route sign at a tunnel's mouth.** Its lower edge was at 2.47 m: the new roof would hit it. It hangs at 2.93 m now, on short
  hangers made anew. The aerial, 3.1 m, is laid back.
- **The basement stop.** The ladder still stands across from the sliding door; the nose and the tail each reach about half a metre further, and the
  stash spot and the arrival places move with them.
- **The camp's bay.** The camp is the bunker now ([BunkerCamp.md](BunkerCamp.md)): the car waits in the bay past its blast gates, its tail 1.2 m beyond
  their frame, so one walks out between them and the rear doors open (`SewerPlan.CampCarAhead`; `CampPlanTests.TheVanWaitsClearOfTheBunkersGates`).
- **Outside look.** Behind the sliding door the side is blind: the terminal and the workbench stand there. The paint is drawn again for the new
  sheet metal, the headlights move outward, the rear axle goes 0.8 m back.
- **The tunnels out of the halls.** After the first play: the turns into them were hard. They are 6.0 m wide now (4.6 m before), the hall's
  mouths, the bricked-up ones, the bars and the adapter to the wide tunnel with them; the halls' shapes stay as they roll. The full lock
  holds up to 4 m/s, and at top speed the wheels turn 17° (14° before: with the longer wheelbase the circle had grown from 12 to 15 m). By a
  simulation of the whole hull at 4 m/s: the room to spare went from 1.0 m (0.1 m in the worst tenth of the turns, 9 % not possible at all
  without backing) to 1.7 m (1.4 m, none).

After the first play inside the car too: the lamps are a dim warm yellow (they were white and bright), and the engine's three levels differ
at a glance — a zinc funnel; an orange guard, a second motor and its cabinet; a press on two rams, a red pressure bottle and gold teeth.
The loot thrown in keeps off the funnel and the press (`Shredder.InTheMouth`).

Fits as it is: the sewer gate (0.45 m over the roof), the drive tunnel. The garage house's doors are not driven through.

Wheelbase and steering angle are defaults in `CarPhysics.cs`; `Data/Config/Run` does not hold them yet.

## 6. What is built

| | State |
| --- | --- |
| The van's model, its outside with its paint, its inside | done: `Tools/Blender/van.py`, `minibus/` (the outside, the cab, the couch), `van_interior.py`, `van_upgrades.py` |
| The prefab's builder, the rules of section 4, the two screens, the terminal | done: `VanBuilder`, `VanTerminalBuilder`, `Car`, `CarTerminal`, `CarAiRules` |
| The sign, the basement's stop, the camp's bay | done |
| The AI's voice | English only: the computer it was made on has no Russian voice, so in Russian the tube is read and the English line heard. `python Tools/Audio/generate_voices.py --ai` where «Microsoft Pavel» is installed adds the Russian ones |

Ideas left for later: the route map on the wide screen once the team has found one; crates that show what is in them.
