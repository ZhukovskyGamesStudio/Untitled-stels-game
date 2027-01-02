# Runs: the lobby, saves, the ending

The user's request (2026-12-29): the lobby belongs to a playthrough. A playthrough is one run, played over one or several sessions, saved
between houses, with the team locked; the lobby's settings decide the difficulty, the length, the arachnophobia mode; six players at most.
Their answers to the questions about it: the run starts when everyone has joined and the host starts it, before anyone walks the camp; quitting in
the middle of a house restarts that house; the last house is a special one that ends the run; a new run is made from the main menu, and a
player can have several saved ones.

| Stage | What | State |
| --- | --- | --- |
| 1 | The lobby before the camp, the locked team, difficulty and the arachnophobia mode, six players | built |
| 2 | Saves between houses: several runs to continue | built, not played |
| 3a | The length of a run, chosen in the lobby | built, not played |
| 3b | Its special last house | designed in FinalHouse.md, not built |

## Stage 1: the lobby

**Main menu → New run** (Steam or LAN) opens the lobby: the team by its six places, the settings, Start. Friends join until the host presses
Start; then everyone appears in the camp and nobody else gets in. The clients see the settings and cannot change them.

- **The rules** are `LobbyState` (Core, pure): who gets in (`Join` → `JoinVerdict`), the lock (`Start`), whose place is whose. Before the start a
  place that is left is free; after it the place is kept, and its owner comes back to it — by the Steam id, on a LAN by the computer's id.
  A new connection of a member whose old one still hangs (their game crashed) closes the old one first.
- **The network** is `LobbyNet`: Netcode's connection approval lets in or refuses with a reason (`lobby.refused_*`, shown in the menu), a
  reliable named message carries the lobby to the clients, without the ids. Players and the session object are spawned by the start
  (`GameNetwork`), so nothing of the game exists while the lobby is open.
- **Steam**: the lobby stays joinable after the start, because the team comes back through it. Its data says the run is on and whose it is
  (`team`): friends outside the team see "run under way" in the menu's list and no Join button.
- **The place in the team** (`PlayerController.Slot`, 0–5, given by the server, replicated once) is the colour, the bed and the spawn place. It is
  the same after a reconnect; the connection's number is not.
- **The settings** are `RunTerms`, one byte that travels with every house (`LevelInfo.Terms`), because every peer generates the house itself.
  The difficulty scales the quota, the guards and devices and the time the house's awareness takes to fill (`RunSettings.Easy`, `Hard`: shares of the
  normal numbers; the green rooms' staff stays as it is). The arachnophobia mode takes the spider out of the roster
  (`SecuritySettings.For`), so there is no web and no cocoon either; other robots stand in its place.
- **After a failed run** "Into the camp" starts the next one with the same team and settings.
- The autopilot skips the lobby (`DevFlags.SkipLobby`: hosting starts the run, clients join late). `-host-local` and `-join-local` by hand
  open the lobby.

Host upload with six players: up to 1 MB/s a client at the peak, five clients — about 40 Mbit/s (`SteamNetworkingTransport.SendRateBytes`).

## Stage 2: saves between houses

A run is saved on the host's disk each time the car stops in a house's basement. Leaving in the middle of a house or a drive goes back to the last
arrival; a failed run deletes its save. Each run has one file, `runs/run_<id>.json` in the profile folder, and several runs can wait at once.

- **What is saved** (`RunSave`, Core): the run's and the house's seeds, the house's number and row, the team size it was built for, the terms, the fuel,
  the penalties, the distance; the car's upgrades, cargo, crates, workbench, cassette and teleport charge; Linus's backpack; the errand; every
  member's place, things, hurt legs and lungs and radio. The house is built again from its seed. Things are kept by the id of their kind, so a
  build with new kinds reads old saves. A house of another build may differ: the generator has changed.
- **The camp is not in it**: it stays with the host across runs (`MetaSave`). A reactor part the camp has got since the save is left out when the
  run goes back; what else the camp counted in the house played twice (things burned, people rescued) stays counted.
- **The disk**: `SaveFile` is the only code that writes it (`DependencyTests`), `RunSaves` lists, writes and deletes, `GameSaves` (server) captures the
  run on arrival and continues it in `GameManager.Bind`.
- **Main menu → Continue a run** (`SavedRunsView`, there only while a run is saved) lists them, the last played first. Continuing opens the run's lobby
  the way it was played, over Steam or LAN, because the team is known by ids of that kind.
- **Its lobby** (`LobbyState.Continue`) is locked to the team from the first, with the terms it was started with. The host has the host's place whatever
  their id is now. The host may start without a missing member: their things are kept (`GameReconnects`), in later saves too, and they get them when
  they join. The quota follows the players who are here, the house stays as big as it was built.
- The team stands in the basement beside the car. The autopilot's runs (`DevFlags.SkipLobby`) are not saved.

### Later: safer saves and Steam Cloud

Put off by the user (2026-12-31). Today a crash of the game while saving leaves the old file, but nothing more is guarded.

Safer files, no app id needed:

- Keep the save before the last as a backup, and read it when the last one is broken.
- Make sure the file has reached the disk before it replaces the old one (a power cut).
- Tell the player when a save could not be written; now only the log says so.

Before players have saves worth keeping, because both move the folder (AppData/LocalLow/DefaultCompany/USG):

- A company name instead of Unity's "DefaultCompany"; the old camp and runs are moved with it.
- A folder per Steam account: two people on one computer share the saves now, and Cloud would mix them.

Steam Cloud needs the game's own app id (480 is Steam's public test game). Auto-Cloud needs no code: in the Steamworks settings name `camp.json` and
`runs/run_*.json`. To check with the real id: a failed run's deleted save is deleted in the cloud too; two computers that both changed; a LAN
run on another computer, where only the host surely gets their place (LAN players are known by their computer).

## Stage 3: the length and the last house

- **The length** is one of the lobby's settings (`RunTerms.Length`; short, medium, long — 5, 8 and 12 houses, `RunSettings.HousesOf`; medium unless
  the host changes it). The button says the number of houses. It travels in the same byte as the other terms and is saved with the run; a run saved
  before there was a choice goes on as a medium one.
- **The route** (`GameManager.EnsureRoute` → `RunMap.Houses`) is that long on every peer, so the car's screens show the whole run and nothing more.
  The houses themselves come from the run's seed alone: a longer run begins with the same ones.
- **Until the last house is built** nothing ends the run: past the route's end the next houses come as before, and the car's map begins a new page. With
  the last house the shelter map's sheet must stop at it too (`RouteSheet.Lay` draws three drives on whatever the length).

The last house is the underground data center: [FinalHouse.md](FinalHouse.md).
