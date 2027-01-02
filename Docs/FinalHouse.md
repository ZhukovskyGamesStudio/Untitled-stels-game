# The final house: the underground data center

The last house of a run ([Runs.md](Runs.md), stage 3). Design only, nothing is built.

**The user's words (2026-12-31):** a big underground data center whose floors go down instead of up; a mix of human machinery and AI stuff. The
players open the way to the main hub and disable its defences, bring the Engine from the car to the hub, feed it enough fuel, and start the chain
reaction. "This level is the culmination of the journey."

Everything below that is not in those words is a proposal.

## 1. The idea in one paragraph

The whole run, the engine has eaten loot to carry the team to the next house. Here it makes its last trip: the team takes it out of the car, lowers it
to the AI's hub and feeds it until it runs away. "The Engine" is taken to be the car's shredder, the thing the loot is burned in. So nothing new has
to be explained: the players have fed it in every house.

## 2. The building

Five storeys down, the car at the top. The way down is the way into the AI: the zones of [HouseZones.md](HouseZones.md), stacked.

| Storey | What people built | What the AI made of it | Zone |
| --- | --- | --- | --- |
| −1 | freight dock (the car stands here), security post, reception | almost nothing | green |
| −2 | offices, canteen, control room | sorted and half taken apart | green, yellow |
| −3 | server halls in rows, batteries, cooling | the halls still run, for the AI; charging rooms | yellow |
| −4 | cooling plant, generators, stores | racks cut open and rejoined, cables through walls, cooling ducts rebuilt | yellow, red |
| −5 | the vault the center was built round | **the hub**: a hall two storeys high, no human furniture left | red |

- **Its own layout, no other house's with other numbers.** One freight shaft goes through all storeys in the middle; the halls stand round it in rings.
  The stairs do not run straight through: each storey's way down is at another side, so every storey has to be crossed.
- No windows, no street, no city: the only way in and out is the tunnel the car came by.
- About 9000–11000 m² in all, the size of the biggest houses now, spread over more storeys.

## 3. The four goals

**1. Open the way.** The freight shaft is closed by three armoured shutters, under −2, −3 and −4. Each belongs to one defence of the hub, run from a
control room on its storey:

| Defence | What it does while it is on | How it is turned off |
| --- | --- | --- |
| Cameras and turrets | guard the shaft's landings | the hacking terminal in the control room on −2 |
| Laser gates | close the halls' main aisles | the three vault consoles, spread over −3 |
| Robots' charging | keeps the hub's guards rested | the power dials of −4 set to zero |

Turning one off opens its shutter. All three use what players already know. The team goes down on foot, by the stairs and the ducts.

**2. Bring the engine.** Unbolted from the car (a long hold, two people faster), it stands on a freight trolley. One person pushes it at a crouching
pace, each further one makes it faster, up to three; whoever pushes has no free hands. It is loud on concrete and quiet on the lift. It takes the
freight lift only, never the stairs. Robots do not break it, but they come to the noise.

**3. Feed it.** Locked into its place in the hub it runs on loot as in the car, and each thing burned is loud. The fuel it needs is that house's quota,
shown on the engine. **What is left in the tank comes along with it** (but for one drive's worth, section 5), and so does what lies in the car and in Linus's backpack: whoever saved on the way has less to
steal here. The house holds twice the quota, as every house does. The engine's upgrades count as before: each level needs 10 % less.

**4. Start the chain reaction.** At full fuel, one long pull of the lever. The hub fails storey by storey, from the bottom up.

## 4. Everything learned, for a team that is geared up

The user (2026-12-31): this house should have all the elements of the game so far, and be made for players who are geared up.

- **Every skill of the run is asked for once more**: hiding, ducts, hacking and its slots, locks and safes, the consoles, cameras and power dials, crafted
  things, Linus, fetching each other out of captivity. Every kind of robot met so far may stand here, each in the zone it belongs to.
- **Its strength is set for the gear, not for the house's number alone**: more guards of the red zone, more devices, locks that want the better tools. A team that
  arrives with nothing finds the bench and the parts for it on −1 and −2, so it is hard but never lost at the door.
- **The tension grows with depth.** The first two goals are a normal house: stealth decides. The engine running in the hub is loud, so feeding it is the climax:
  some carry loot, some draw the robots away. Here the gear pays off: what was saved up on the way is what holds the robots off.

## 5. The end: back to the car

The user's choice (2026-12-31): the team runs back to the car.

- The lever starts a countdown. The hub fails from the bottom up: each storey loses its light, then its floor is lost to anyone still on it. The freight
  lift dies with the lever, so the way is five storeys of stairs and ducts, across every storey, with the whole house awake.
- **The car still drives without the engine.** The engine makes fuel out of loot; the car's own motor only burns it. One drive's fuel stays in the car's
  tank when the engine is taken out, so the last drive is always paid.
- It leaves as after any house: everyone who is conscious sits in it. When the countdown ends it leaves with whoever is aboard. The run is won when at
  least one person is; with nobody aboard it is lost.
- The last drive out of the tunnel is the ending, with the results of the whole run on the car's screens. Then the camp.

## 6. What the game has, and what is new

| Has | New |
| --- | --- |
| storeys under the street (the apartment block's basement), without windows and doors | the sewer and car **beside the top storey**: today they are 8 m under the house's lowest floor |
| lifts, up to three, with replicated state | a freight lift that takes a trolley, stopped by shutters |
| a data center's rooms, racks, cooling, batteries; cable growth, conduits | the hub, the AI's own rooms, the shaft |
| turrets, cameras, lasers, consoles, power dials, terminals | one switch that ties a defence to a shutter |
| the shredder, its fuel, its upgrades | the engine as a thing outside the car, pushed by several people |
| failing a run | winning one: a new phase, the storeys failing, the last drive with the results of the whole run |

**The main risk is the first row.** The code tells "in the sewer" from "in the house" by height alone (`LevelLayout.Underground`, about twenty places: gas, fog, light,
culling, sound, the alarm, the robots). In this building the car is above most of the house. That question has to be asked of the layout instead of
the height, and it comes first: everything else stands on it.

## 7. Order of work

1. Where the sewer is, asked of the layout; all other houses unchanged (their fingerprints prove it).
2. The building: storeys, shaft, rings, stairs, zones, with plan pictures to judge before anything is modelled.
3. Shutters and defences. 4. The engine, the trolley, the freight lift. 5. The hub: feeding, the lever, the end, winning.
6. The look: the hub and the AI's rooms, from concepts first. 7. This house after the last of the run's route (5, 8 or 12 houses, chosen in the lobby: [Runs.md](Runs.md)).

**Where it stands (2027-01-02).** Of step 2 the plan is there, and only the plan: `BuildingSettings.Final` → `FinalPlanner`, held by
`FinalPlanTests` over 40 seeds (every room reached, the shaft through all storeys, each storey crossed from stair to stair, the hub two
storeys high under its gallery, every goal's rooms). No house in the game uses it: there is no `HouseKind` for it, no furniture, guards, zones
or start yet. Each room knows what it is for (`PlanRoom.Role`, `FinalRole`). Seeds differ in where the shaft stands (each side's halls have
their own depth), in which way the building is turned, in the order of the rooms and where the ways through the halls run. Two of them:

![Seed 1](Images/FinalHouse/plan_1.png)
![Seed 2](Images/FinalHouse/plan_2.png)

Step 1 was left for after the building is approved: the car must stop beside the top storey, and today the sewer's depth is a constant that
many parts read. A cheat to start this house directly comes with that. Quitting inside it restarts it from the dock, as any house (stage 2 of Runs.md).
