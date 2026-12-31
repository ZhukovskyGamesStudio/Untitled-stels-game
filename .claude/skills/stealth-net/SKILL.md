---
name: stealth-net
description: "The USG network layer in detail: the …Net network twins and Bind/PushState/ApplyReplicated, the link interfaces and Offline*Link, IWorldState, the Session facade, who is authoritative, reconnection (GameReconnects). Use before changing replication, RPC, the session, the lobby or reconnection."
---

# stealth-net

Subsystem details moved out of CLAUDE.md. General code rules — the `stealth-code` skill, verification — `stealth-verify`.

## Network

### Network

The game assembly `Stealth.Game` **does not reference** Netcode/Steam (`NetworkBoundaryTests` checks it). Everything network-related lives in `Stealth.Net`:

```
Game (Stealth.Game)                         Network (Stealth.Net)
PlayerController + PlayerInventory   ⇄  PlayerNet + InventoryNet
GameManager (+ RunState)              ⇄  GameManagerNet
Detector (all robots and sensors)      ⇄  DetectorNet
WorldItem                             ⇄  WorldItemNet
Car (the car in the sewer)           ⇄  CarNet
LaserGate                             ⇄  LaserGateNet
Session (facade)                       ⇐  NgoSessionBackend, GameNetwork (ISessionLauncher), Steam*
```

- A game component is a plain `MonoBehaviour` with simple fields. Its **network twin** (`…Net : NetworkBehaviour` on the same object)
  calls `Bind(...)`/`Spawned(...)` on spawn; on the authoritative side it copies the fields into `NetworkVariable`s every frame (`PushState`, writes only the changes; a house's many
  things — `DetectorNet`, `WorldItemNet` — have no such frame: the component says when its state changed, `Detector.Changed`, `WorldItem.PlayingChanged`),
  on the others it applies them (`ApplyReplicated`/`ApplyServerState`/`ApplyOwnerState`). The first values go out in the spawn: the server's
  `OnNetworkSpawn` pushes them (NGO runs it before it sends the spawn); nothing is written before `Spawn` — that logs a warning per object.
- **On a client the robots come before the house**: the server sends them at once, the client builds its house over many frames, so in `OnSpawned` there is no `ActiveLevel.Layout` (or the last house's). A device that shows something taken from
  the layout takes it in `SecurityDevice.OnHouseStands` (called once a house, when it stands dressed and merged); before it the spider's web was seen by the host alone (2026-12-27). `DeviceHouseTests`.
- Every `NetworkTransform` sends **unreliable deltas** (`UseUnreliableDeltas`, set by the builders; `PrefabIntegrityTests.EveryNetworkTransformSendsUnreliableDeltas`):
  a lost delta is outdated by the next, while reliable ones queued up behind a lossy client's link until his house was tens of seconds behind (2026-12-18).
- **The car is placed at the start of its own frame**: `CarTransform` (a `NetworkTransform` whose `OnUpdate` is empty) moves it only when `Car.Update` asks (`ICarLink.PlaceCar`). Netcode's own moment is between Update and LateUpdate, when its riders already sit on their places — the cab shook about them. `CarTransformTests`.
- Messages go through the interfaces from `Scripts/Game/Session.cs`: `IPlayerLink`, `IInventoryLink`, `IGameLink`, `IDetectorLink`. The twin implements them with RPCs
  and calls the game component's server handlers (`OnReviveRequest`, `PickupServer`…). Without a twin (tests, offline) requests go through `Offline*Link` (`Scripts/Game/OfflineLinks.cs`) straight into the server handlers:
  the code that sends does not tell these cases apart (`Link` instead of `m_Link`). Range on the server is one rule, `ServerReach` (a margin for position lag).
- The run for game code and UI — the `Run` facade (`Run.View`, `Run.Items`, `Run.Commands`, `Run.Sewer`…), see `stealth-code`; `GameManager` by name only in its holders: GameManagerNet and the rest of Net, `OfflineLinks`, `Boot`.
- The house state for the scene is `IWorldState` (`World.State`, set by `GameManager.Bind`): what is open by `OpenKeys` keys, the lifts (per lift: `GameManager.LiftAt(i)`, replicated by `GameManagerNet.NetLifts`), the clock; components have no static hooks.
- `Session` is the session facade: `IsServer`, `ServerTime`, `Spawn`/`Despawn` (network prefabs), `Launcher` (menu: host, connect, Steam). Statuses in the menu are only our own words from `net.csv` ("Steam is unavailable", "Could not create a lobby"): technical reasons (`SteamManager.Error`, the lobby code, the reason for a disconnect) go only to the log.
  Without a running session this peer is its own server, time is local, spawning is a plain `Instantiate`.
- Player movement is owner-authoritative (`NetworkTransform` Owner); health, loot and robots are server-authoritative.
- The run rules (fuel and trip cost, penalties, alarms, the hunter, the end of a level) are the pure class `RunState`.
- Steam's callbacks run on a thread of their own (`SteamPump`, made by `SteamManager`): asked for on the main thread they stood waiting up to 1.4 s, and the voice and the network with them. What came is handed on in `SteamManager.Update` (`Drain`), so handlers are main-thread code as before. A new callback is a field of `SteamPump` made in its constructor (never `Callback<T>.Create` elsewhere: one made while the thread runs could miss what came just then); a call that may wait for Steam in the middle of the game goes through `SteamManager.Pump.Post`; one with an answer (`CallResult`) is made on that thread, as `CreateLobby` is.
- The Steam transport (`SteamNetworkingTransport`) gives every connection one fixed send rate, `SendRateBytes` (1 MB/s per client: with five clients that is about 40 Mbit/s of the host's upload at peak): Steam does not measure bandwidth, it sends at its guess clamped to [SendRateMin, SendRateMax], so both are set equal (`SendRates`, `SteamFramingTests`). With only the maximum raised, the minimum's default 256 KB/s held the rate there and a client fell further and further behind in a burst. Unsent data piling up is logged as `[SteamTransport] … KB unsent`.

## The lobby

Hosting opens a lobby, not the game: `LobbyState` (Core, pure) decides who gets in and locks the team at the host's Start, `LobbyNet` carries it
(connection approval on every peer, refusals `lobby.refused_*` as the disconnect reason, the lobby as the named message `stealth.lobby`), `GameNetwork.StartRun` spawns
the players and then the session object. The UI reads `ISessionLauncher.Lobby` and calls `SetTerms`/`StartRun`. While `Lobby` is not `Started` there is no `GameManager` and
no player, though `Session.IsRunning` is true. A player's number is `PlayerController.Slot` (0–5, the lobby's place, kept across reconnects), never the client id.
What the host chose (`RunTerms`) travels in `LevelInfo.Terms`. The autopilot skips it (`DevFlags.SkipLobby`). The design and the next stages (saves, the last house) — [Docs/Runs.md](../../../Docs/Runs.md).

**A saved run** (`ISessionLauncher.Continue`, `Saved`; Docs/Runs.md stage 2): `LobbyState.Continue` locks the lobby to its team from the first (`Locked`, `FromHouse`),
`GameManager.Bind` calls `GameSaves.ContinueServer` instead of a new run; `GameSaves.SaveServer` writes the run on every arrival (`RunSave`, `RunSaves`). State of the run that
must outlive a house is added in three places: `RunSave`, `GameSaves.Capture`, `GameSaves.ContinueServer`. What a player keeps goes through `GameReconnects` (by `Slot`).

## Reconnection

A player who left (`PlayerController.Identity` — a Steam id or a computer id, `ISessionLauncher.LocalPlayerId`) returns with the backpack to where they stood (the same house),
otherwise to the host (`IPlayerLink.PlaceOwner` → `PlayerController.Placement.PlaceFromServer`). A downed player sees the backpack of the one they are watching (`InventoryUI`).
