# USG (untitled stels game) — core-loop prototype

A cooperative stealth roguelike. Design document: https://claude.ai/artifact/GdaGu25vZ1ezVUmZ8KWFap

Unity 7000.0.0a22 (Unity 7), URP, Netcode for GameObjects 3.2, Steamworks.NET (AppID 480 / Spacewar for development).

## How to run

- Scene: `Assets/_Game/Scenes/Game.unity`.
- **Via Steam:** "New run (Steam)", "Invite friends" in the lobby, then "Start" when everyone is in: after that only this team gets in (up to six players). The run is saved at every house: "Continue a run" in the menu goes on from the last one with the same team. The friend joins from the invitation or through "Join Game" in Steam.
- **On one PC / on a LAN:** "New run (LAN)" in one window, "Join by IP" in the other (UDP, port 7777), then "Start" in the first. The autopilot also starts two windows: `Tools/dev.sh run` (see `stealth-verify`).
- The assets (materials, level, robot and UI prefabs, the scene) are built by code: menu **Stealth → Build Missing Assets** builds only what is missing (manual prefab edits are kept), **Stealth → Rebuild All Assets** rebuilds everything. Windows build: **Stealth → Build Player → Development / Release / Development Shipping / Release Shipping** (cheats and the console exist only in the two Development builds; Shipping is compressed; folders `Builds/Dev`, `Builds/Release`, `Builds/DevelopmentShipping`, `Builds/ReleaseShipping`).
- Placeholder models are generated in Blender: `generate_models.py` (office, player, items) and `robots.py` (robots and sensors):
  `blender.exe -b --factory-startup --python Tools/Blender/robots.py -- Assets/_Game/Art/Models` (they are put into subfolders).
- Sounds and music are synthesised by the script `python Tools/Audio/generate_sounds.py` (numpy + scipy) into `Assets/_Game/Art/Audio`;
  which clip plays where is set in `Data/SoundBank.asset`, volumes and ranges in `Data/Config/Audio.asset`.
  The robot voice ("Intruder detected", "Pursuing", "Intruder lost") comes from `python Tools/Audio/generate_voices.py`
  (the Russian Windows speech-synthesis voice plus "robot" processing).
- How the code is organised and how to work with it — [CLAUDE.md](CLAUDE.md).

## How to tune the balance

All the knobs are ScriptableObject configs; you can edit them in the inspector even while the game runs in the editor:
`Assets/_Game/Data/Config/` — **Player** (movement, stamina, noise, gas, hacking), **Run** (quota, alarms, reinforcements),
**Level** (building size, rooms, how many guards and which kinds from which house, loot), **Items** (value and frequency of the colours),
**Audio** (volume of the sound groups, hearing range, footsteps, music changes);
every robot, device and laser has its own config next to its prefab — `Prefabs/Robots/RobotTurretConfig.asset`, `Prefabs/Sensors/SecurityCameraConfig.asset`, and so on
(eyes, hearing, speeds, range, aiming time, animation…). Prefabs and configs are separate files and can be changed independently.
More in the settings section of [CLAUDE.md](CLAUDE.md).

## Playing with a friend through Steam

1. Both run the same build (Steam is running, you are friends).
2. One of you presses "New run (Steam)": the lobby opens. "Start" begins the run for everyone in it.
3. On the right of the second player's main menu, under "Friends playing", a row with the host's name appears — "Join". The list refreshes by itself every 5 seconds.
   Other ways: "Invite friends" in the lobby, or "Join Game" for the friend in the Steam friends list.
4. If the builds differ, the row says "different version" — update to the same one.

**The team** is IT people. In the main menu ("Appearance") each player can make as many characters as they like: face, build,
hairstyle and any outfit — top, trousers, shoes, headwear, glasses, beard; the selected one is played. While there is no character, the player is
one of four ready-made people (backend developer, tester, sysadmin, designer) according to the place in the lobby. The class gives only the main
item and does not affect the looks. The player's colour is on small things only:
the shirt's lanyard, the cable on the cargo trousers, the tape on the headphones.

## Controls

| Key | Action |
| --- | --- |
| WASD | walk (quick acceleration, sharp stop) |
| Shift | run — loud (stamina is turned off: you can run as long as you like; it is switched on in `Data/Config/Player` → Stamina) |
| Space | jump (onto furniture, over a lidar beam, a moving laser near the floor) |
| Ctrl (hold) / C (toggle) | crouch — quiet, lets you crawl into a vent and under a laser |
| LMB on an item | hold and drag it into the backpack (the camera stays still while the button is held); a click puts it into the first free spot |
| Tab (hold) | "hands": a cursor, drag items between the backpack, its quick slots and the hand, the body's head, belt and feet slots (the panel at the right), the floor and the stash at the hatch; R rotates, T mirrors |
| E (hold) | lift an ally (unconscious) · hack a device or a robot from behind or from the side (1.75 s, lasts 30 s; if you step away the progress is kept) |
| 1 / 2 / 3 | take the thing in that quick slot (the row above the backpack) into the hand; the held thing goes into the slot; an empty slot takes the held thing back. Rebindable in Settings → Controls |
| E / F (hold) at furniture | E — open one drawer or door, quietly · F — knock the whole piece open with a fist, a boot, a hip: everything flies out at once, and it is loud |
| E at a hatch | open or close the shaft cover (like a crate or a shelf) |
| E at a crate, a med table, a workbench, a keyed door | search a crate · lie down on the med table (hospital: cures every trauma, once per house) · auto bench (car workshop: car upgrades) · open a door with a key |
| R | use the item in your hand — any of them: flashlight (on/off), first-aid kit, coffee, tablet, hammer, stunner (all robots and cameras in the house freeze for 10 s)…; the hint at the bottom right appears when there is something to use in your hand |
| Speaker | drop it from the backpack onto the floor — it starts playing after 1.5 s, and the nearest robot drives over to switch it off |
| In the car | E — get in/out · W/S — gas and reverse · A/D — steering · Space — brake · H — horn · E at the hood — pour loot into the tank · drop an item over the truck bed and it lands in the bed |
| E at the bench in the truck bed | open the bench: a 4 × 4 grid above the backpack, drag items in and press "Combine". The recipes are different every run and are hinted by blueprints; a known result is shown above the button; a failed combination breaks one item with a 50% chance |
| E at a door | open or close (robots do not open a closed door at once and close it behind them; a door you opened they do not close) |
| E at a locked door (hold) | padlock (residential building) — pick it, robots' electronic lock (red window) — hack it; robots walk through such doors |
| E at a terminal | security terminal: watch the house cameras — the mouse or A/D turns the camera on the screen (while it is in your hands it notices nobody, and cameras do not see whoever sits at the terminal), LMB/RMB — another camera, Q — mark a robot from the camera · hacking terminal: hold E — hack the robot on the screen (3 charges per house); A/D or LMB/RMB — another one, Space — stand up |
| E at a safe | crack the safe: turn the dial with the mouse, listen to the clicks, LMB/E — try a digit (a mistake clanks loudly) |
| Q or MMB (wheel) | ping and mark are one action: a robot or an item under the crosshair is marked for the whole team (12 s through walls, on the map), otherwise a "here" ping at the point |
| E at a map terminal | map of the whole building (there is no map on the HUD): floors — wheel, A/D or LMB/RMB; players, robots and devices, lasers, the entrance and the exit, street doors, the stash and other terminals; north is up, Space — stand up |
| Esc | pause and **all the controls** with key rebinding; settings (sensitivity, FOV, inversion, head bob, crouch mode, volume, music) |
| G | at a hatch — put everything from the backpack into the team stash |
| F4 | cheat panel for tests, tabs: cheats · locations (start a house of any type, including test rooms) · items in front of you · car upgrades to any level |
| K or Esc → "I'm stuck" | pull you out to the nearest free spot (once per 8 s) |
| LMB / RMB while unconscious | watch through another ally's eyes (ping and mark work from their eyes) |

Any key can be rebound: Esc → click a key in the list → press the new one (or a mouse button). It is saved at once,
and the hints in the game already name the new keys. From the main menu — the "Controls" button. The language (Russian / English) is set in the same settings.

**The screen.** There is almost no text. The crosshair turns into an icon when E will do something (lock, crate, seat, tank…), and fades if
it cannot be done right now (no key). The keys needed right now are a semi-transparent stack at the bottom right: "[G] put everything away", "[H] horn".
At the bottom left, on a steel plate, are three gauges: an eye (the brighter it is around you, the wider it is open: this is how robots see you),
an ear (how loud you are) and a lightning bolt (the team's free hack charges); over them a row of icons — your traumas and whatever is on you
for now (a stun, a net, gas, coffee, the nurse's after-effects…).

**Traumas.** A fall from over 6 m without boots hurts the legs (you walk slower); breathing laughing gas until you pass out without a gas mask
hurts the lungs (you cough now and then, and robots hear it). Traumas stay from house to house until a first-aid kit or the med table cures
them all, or a bandage cures one. Boots, a gas mask and the belt bag work only worn — in the body's slots.

**The map.** At first the map is empty. Wherever someone from the team has walked and looked, the fog clears: you see the outlines of rooms,
doors, stairs and furniture. The map does not open through walls, but it does through a doorway. The map is shared: one scouts,
the others carry loot and see what was explored.

How a robot notices you can be seen on the robot itself: a camera eye — sees, microphones — hears, probes into the floor — feels footsteps.

**A hit.** Every hit from a robot knocks you down. Robots do not touch someone who is lying down: the robot says "Intruder eliminated" and leaves —
lie there until it is out of sight; you do not get up alone — only an ally can lift you, or a guard carries you to its prison. A new kind of robot
is always met in the house where it first appears. A camera that notices you beeps faster and faster.

**How robots notice.** Nothing triggers instantly: above a robot that is noticing you, a suspicion bar fills up.
The worse it can see you, the slower it fills: farther away, behind furniture only part of the body is visible (15% of the body from 5 m — almost never),
at the edge of the view, crouching, standing still, and the less light is on you: the light of all the lamps around, the moon and the ambient light
is counted, with obstacles taken into account (standing in the spot of a desk lamp or in the moonlight by a window is dangerous). Above the inventory is an indicator
"in shadow / dim / visible / in the light". Behind its back a robot feels you very weakly — you can sneak up and hack it.
Footsteps are heard more quietly the farther away they are and the more obstacles there are: a wall muffles more than a closed door, a door more than furniture,
the floor between storeys almost everything. Everything else that sounds is heard too: drawers, doors, locks, switches, things picked up or dropped, a jump, the car's horn —
the heavier, the farther (`Data/Config/Player.asset`, Noise). One quiet step — the robot turns around, several — it goes to check. Once the bar is full,
the robot stops and says "Intruder detected": one and a half seconds to hide. Then "Pursuing" —
it runs to where it last saw you. How fast it notices anything — `Data/Config/Perception.asset`.

**Two hatches and their stashes.** A house has two hatches: the **entrance** (in the lobby — the team climbs up here from the car) and the **exit** (in another room
on the ground floor, far from the entrance). Each has its own stash board: the entrance stash holds what came up from the truck bed of the car;
into the sewer the team takes down only what is in the backpacks and in the exit stash — the rest must be carried across the house.
There is no selling any more: loot is fuel for the car.

**The car and the sewer.** A run begins in the sewer next to the team pickup. The sewer is different every time (length, segments, light,
rubbish): a brick vault, the road is a steel grate over water. The pickup has 4 seats (driver, passenger, two in the bed). The engine eats
anything: E at the hood — loot from the backpack (what is held, worn or in a quick slot stays; with none there, everything from the bed) becomes **fuel**. Items are simply thrown into the bed:
they lie flat on the cells, as in the backpack, and when the bottom is full — in a second layer on top. The driver drives into one of the open tunnels of the hall (above each is a panel: what house it is,
floors, guards, cameras, darkness, locked doors) — a 3 s countdown, and while the house is being built you can see the car driving through the tunnel; then
the screen goes dark, and the team is sitting in the entrance hatch of the new house. The trip burns the house's "quota": if there is not enough fuel, the car will not go;
if all the remaining loot is not enough either, the sewer floods and the run is over.

**You can leave a house at any moment.** F at a hatch — hide in the hatch: the cover opens, you sit inside and peek out at floor level
(you can look, not walk), robots do not see you, and a caption above says whom we are waiting for. To climb out — F again. When everyone who can walk is in the exit hatch
(those lying unconscious stay behind: each makes the road more expensive, and they come back themselves with an empty backpack), a 5-second countdown starts —
and the team is in the **sewer**, but on the far side of the gate: the car stands behind it. Pull the lever — the gate opens, get in and drive.
The route is like in Slay the Spire: from each house there are 1–3 ways onward.

**House types.** An office (it can be a business centre, a data centre, a warehouse, a headquarters): more loot and it is worth more, and the
robot-programming console keeps one stunner for each player. A hospital: the med table — cures every trauma,
once per house per player. A car workshop: the auto bench — car upgrades for the whole run (the engine — it is also the shredder on the hood, the trunk, Linus's backpack,
three levels each, and uniques: teleport — a red button on the glove box), its own recipes in every run. Everywhere: **crates** (some of the shelves and stacks of boxes) — search them, there is loot inside; **keyed doors** (yellow lamp) lock off
a separate part of the house, the key block lies in another place; sometimes there is a **hidden room**: its entrances are closed by an illusion of a wall, you can walk
straight through, robots do not go there, and on the map it is not visible from outside.

**The bench and its items.** Houses contain **blueprints** (the recipe's items and a "?" in place of the result; they can be turned in for fuel — the more complex, the more expensive).
From a base item and random items the bench makes: an improved screwdriver (once per house, permanently takes apart any robot or sensor — this is not hacking, it takes no slot — drops a circuit board,
wires, a chip), an improved keyboard (3 hacking slots instead of 2), an improved minimap (sensors, locked doors, searched crates),
a double espresso (while running you slam into a robot — it is switched off for 10 s), jumping boots (a jump onto a second-floor balcony), a gas mask
(60 s in gas instead of 15), a heavy hammer (a hole in the floor between storeys, once per house per player — "tired arms"), a robot-motion sensor (placed
on the floor, marks passing robots as Q), a chess detector (two more chess pieces in each house) and an improved
fuel finder (a ring of lamps shows in which direction the nearest loot is).

**Locked doors and safes.** From house 2, some of the sliding doors are locked (red lamp): the player picks the lock in 3 s (hold E),
robots pass freely — you can slip through behind them. A safe is cracked with a minigame: a dial with numbers 0–39, the closer to the right
number, the louder the clicks; three digits — and valuable loot falls out of the safe. A wrong attempt clanks loudly — robots with
microphones will come to check.

## The building

The generator (`Scripts/Level`) builds an office from rooms on a grid, **2–4 floors**. The size depends only on the kind of building and the seed (`Data/Config/Level` → Sizes): large buildings from the very first house, it does not depend on the number of
players or the house number. With each house the guards and the quota grow (fixed numbers, `Data/Config/Run` → Quotas; a house always has loot for at least two quotas),
with the team the guards, the loot density and the quota grow (+half for each player after the first). The abandoned complex appears only from the fourth house.
Stairs are in the corners of rooms, with openings and railings.
Rooms: open space, office, meeting room, kitchen, server room, storage (loot on shelves), restroom, lounge, lobby with a reception desk.
The layout follows real offices: clusters of desks with partitions, a kitchenette along the wall, rows of racks, shelving, a lounge.
**Light:** two ceiling panels per room with soft shadows, desk lamps and floor lamps, green "Exit" signs above the doors,
backlit vending machines, the moon shines through the windows (stripes from the blinds), bloom. In dark rooms the lamps are off — only the signs, forgotten lamps
and the moon; where the light does not reach, it is completely dark (there is no ambient light, walls and floors cast shadows). Flickering lamps, a few seconds of red light on every floor when an alarm is raised (a loudspeaker voice says on which floor the intruder is, and the robots go there and search it for a minute), sliding doors (closed ones block the view),
**vent crawlspaces** (crouching only) and **narrow gaps** in the walls (squeeze through standing) — robots cannot get through either; **terminals** on desks (cameras, hacking from a distance), windows with frames and blinds. Outside — thick gas: a couple of metres from the wall the house can no longer be seen. Loot is worth more on the upper floors and in the dark.

## Robots and sensors

| Who | How it notices | How to get past | Floors |
| --- | --- | --- | --- |
| Guard | eyes; hears noises and comes to look (asleep on its dock it does not; with a flat battery it gives up soon) | outside the cone, behind furniture, crouching, darkness; quiet work; step aside from its staff or duck under the sweep | takes stairs |
| Listener | a tape recorder on a tripod with a microphone on a boom: blind, stands still; only while it hears it moves — propped on its three kneed legs over the floor, the walls and the ceiling — and strikes with the microphone | freeze — in silence it neither moves nor strikes | tripod — its own floor |
| Drone | camera from above, raises the alarm, throws a net | cover overhead, a step aside while the net flies | flies everywhere |
| Spider (a sewing machine on needles) | blind: feels its web of string, rushes round the walls and leaps | do not touch the web; its needle stops drawn up — dodge | its own room |
| Vacuum (ceiling) | laser fan from the ceiling to the floor | stay out from under the fan: go around while it faces away, or hack it | its own room |
| Turret | eyes, aims with a laser and shoots | get out of its aim within a second | stands still |
| Thumper | an armchair on felt hammers: smothers all sound round it and hears only what is inside | keep out of its hush, or be silent in it | eight legs |
| Sweeper | lidar right at the floor (red line) — blind and deaf; leaves no puddles; never attacks — it raises the alarm | stand on a chair, a table, a table-tennis table; jump over the line | wheels — its own floor |
| Sorter | sees only loot of its own colour | do not carry that colour | takes stairs |
| Worker | a little truck with an arm: eyes (deaf) — does not fight, informs; carries loot in its bed | walk up and take it from the bed (E) — it notices the loss only at the stash and raises the alarm | wheels — its own floor |
| Polluter | a washing machine on wheels: notices no one, pours out sticky goo that spreads through doorways and down the stairs | go around the goo or wait until it dries | wheels — its own floor |
| Lidar | a beam at floor level | jump over | stands still |
| Motion sensor | any movement (the faster, the sooner it notices): four heads turn to it, then scan | freeze | on the ceiling, in the middle of a room |
| Live floor | steps, over a whole guarded room (one a house) | it goes on for 4 s and off for 2.6 s: while it is red stand on the furniture, dash when it goes dark; or hack its box on the wall | a control box with a clock dial and a lamp; violet studs in the floor at rest |
| Warden (green zone) | eyes — does not fight, informs after 3 s | never shuts a door: locks shut ones — hacked locks again, padlocks — three per charge, then recharges at a dock | wheels — its own floor |
| Repairman (green) | a toolbox on legs with a lamp: eyes — does not fight, informs | puts the grilles of crawlspaces and vents back, climbs the wall to ceiling ones | legs — takes stairs |
| Smoke machine (green) | nothing | every ~20 s puffs a cloud of smoke: you can see a couple of steps in it | wheels — its own floor |
| Relay (yellow) | nothing: calls with a player's voice from the voice chat and a "help" ping, in the live floor's room | do not believe the voice, hack it | stands still |
| Nurse (yellow, renegade, hospital only) | eyes and ears; walks her own ward and raises no alarm; puts you to sleep with a syringe and drags you to a cot; if she sees a guard dragging a player, she knocks the guards out with her hammer and takes the player for herself | you wake up on your own, but with one after-effect: scrambled controls, a swimming room, teammates' voices backwards, haunted ears or wrong colours; a guard she hit is off for ~25 s | one wheel — its own floor |
| Mimic (yellow, renegade) | sleeps as a "crate" until someone searches it | look closely at the crate: a seam and tucked-in legs | legs |
| Salesman (yellow, renegade) | a soda water machine: eyes; runs to a person and talks loudly | everyone who has ears comes to the noise | wheels — its own floor |
| Armed guard (red) | eyes, shoots from afar | get out of direct line of sight between shots | arrives on the house clock |
| Driller (red) | a meat grinder on tracks: eyes and ears; breaks doors and drills straight through walls to the target | do not hide behind a wall | tracks — its own floor |
| Exterminator (red) | a gas stove in a gas mask: eyes; up close it releases a cloud of laughing gas | get out of the cloud | its own floor |
| Banshee (red, renegade) | a bunch of street loudspeakers: blind, goes toward sound; its screech deafens everyone nearby | crouch, silence | hovers, takes stairs |
| Maniac (red, renegade) | picks one player and sees only them; carries them to its lair | rescue them from the lair | takes stairs |
| Camera, laser barriers | view / beams (low, blinking, moving) | timing, crouch, jump | — |

Robots talk over the radio (they call their neighbours to check a place), and a "?" and a "!" are visible above them.
For the first 8 seconds of a level the sensors are off.

**Zones and danger.** The rooms of a house are green (staff only, almost no traps), yellow (guards, traps) and red (the worst and the best loot); the path from the entrance to the exit never goes through a red one. The house clock is danger: alarms, hacks and falls move it forward, reinforcements arrive by it, and after a set minute — armed guards. The car's servants (alarm, radio) carry a fallen player to the prison — a cell of its own in every house; renegades do not raise the alarm and live on their own (the spider hangs you in a cocoon). One hit and you lie down, you will not get up yourself: an ally lifts you by holding E, a carrier can be hacked so it drops the body.

## Hand-off points for the colleague

- **Voice chat:** done (`Docs/VoiceChat.md`): the voice comes from the player's mouth, is duller behind walls, with the room's echo; the server turns it into noise with `NoiseSystem.EmitServer` — robots hear it. Settings — pause → Settings, the second column; push-to-talk — `CapsLock`.
- **Items:** for now `ItemCatalog` (shape + colour), placement — `LootPlanner`. For real items — replace the catalog and `WorldItem`; the inventory works with a shape in cells.
- **Meta-progression:** the run result is `GameManager.RunTotal`, the end of the run is `GameManager.Phase == Failed`.
- **A new robot:** the checklist is in `.claude/skills/stealth-code/SKILL.md` (a value in `RobotKind`, a row in `RobotRoster`, a prefab in `Editor/Builders/ActorsBuilder.cs`, a description in `RobotInfo`).

## Tests and autopilot

- `Tools/dev.sh tests` — EditMode tests (movement, health and gas, inventory, generation and navmesh of floors, building a level from prefabs, the robots' "brain", sensors, HUD hints, prefab integrity, the boundary with the network layer, furniture does not clip into walls, team stash, sound).
- `Tools/dev.sh assets` (`FORCE=1` — overwrite everything) / `BUILD=dev|release|devship|ship Tools/dev.sh player` — build the assets / the Windows build of a variant in batchmode.
- `Tools/dev.sh run <scenario> [clients]` — run the build with the autopilot; it writes `[AUTOTEST]` to the log and saves screenshots to `Builds/shots/<scenario>`.
  Variables: `SEED`, `LEVEL`, `PEACEFUL=1`, `HOSTILE=1`, `KINDS=Guard,Drone`, `RESW/RESH`.
  Scenarios: `full`, `coop`, `move`, `ui`, `menu`, `floors`, `rooms`, `vent`, `perf`, `gallery` (all the robots, with `HOSTILE=1` — a reaction check), `lasers`, `radio`, `hack`.
