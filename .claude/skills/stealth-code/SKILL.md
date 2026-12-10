---
name: stealth-code
description: How to write and change code in the USG (untitled stels game) Unity project — layering (pure rules / components / UI presenters), the detector hierarchy and interfaces, prefab-only runtime, networking rules, naming, and checklists for adding a robot, a sensor, a level piece or a UI element. Use before writing or refactoring any C# in Assets/_Game.
---

# Как писать код в этом проекте

Сначала прочитай `CLAUDE.md` (архитектура, структура папок). Здесь — правила и чек-листы.

## Три слоя

1. **Чистое правило** (plain C# / static, без `UnityEngine.Object`, сети, физики, `Time.time`).
   Время (`now`, `dt`) и случайность (`System.Random`) — параметрами. Сюда — всё, что решает «что должно произойти».
   Каждое правило покрыто тестом в `Tests/Core` (сборка тестов своего слоя).
   **Файл правила — в `Scripts/Core/<Папка>/`** (сборка `Stealth.Core`, неймспейс тот же, что у папки: `Stealth.Level` и т. д.).
   Core не видит `Stealth.Game`: компонент, `ActiveLevel`, `GameManager`, `Tuning`, `Session`, `Sfx` оттуда недоступны — правило получает
   нужное параметром (группа настроек, `SpotSet` вместо `PropSpots`) или через интерфейс. `CoreBoundaryTests` запрещают в Core
   `MonoBehaviour`/`ScriptableObject`, ссылки на пакеты (ввод, UI, рендер, навмеш, сеть) и вызовы сцены, кадра и приложения
   (`GetComponent`, `Instantiate`, `Destroy`, `Physics`, `NavMesh*`, `Resources`, `Time.`, `Application.`, `Input.`); исключение — `Loc` (строки из `Resources`).
   Держать `GameObject`/`Transform` полем данных (префаб в группе настроек) можно. Тип, которому нужно и то, и другое, — дели:
   чистая часть в Core, работа со сценой в Game (`PlayerLooks` / `PlayerPaint`, `PropDressing` / `PropSpots`).
   Что ещё не в Core и почему — `python Tools/asmdef_map.py --core-files Logs/core_files.txt --mixed`.
2. **Компонент** (`NetworkBehaviour` / `MonoBehaviour`) — читает ввод, физику, сеть; вызывает правило; применяет результат.
   Никаких развесистых `if` с балансом внутри компонента: если логика растёт — выноси в правило.
3. **Презентер UI** — только показывает элементы префаба (`Ui.Show`, `Ui.Set`, `UiPool<T>`). Что показывать — решает правило (`ReticleRules`, `HintRules`, `BannerQueue`…).
   Презентеры — в `Scripts/UI` (сборка `Stealth.UI`, над Game). Игра UI не видит: экран сам читает игру; если игре нужно что-то
   от экрана — флаг в `UiFocus` (меню, чит-панель, сплеш) или статическое событие, на которое экран подписывается
   (`PlayerController.LocalHit` → `GameHUD.FlashHit`). Префаб экрана в поле игрового компонента — полем `MonoBehaviour`
   (`SewerLocation.SignPrefab`), методы зовёт UI (`SewerRoute`). Автопилот — `Scripts/Dev` (`Stealth.Dev`, видит всё). Слои стережёт `AssemblyLayerTests`.

Пример: `RobotController` (тело и датчики) → `RobotBrain` (решения) → `IRobotBody` (что сделать телом).
Тест мозга работает с `FakeBody` и `FakeIntruder` из `Tests/Game/Fakes.cs`.


**No partial classes** (`NoPartialClassTests`, no exceptions since 2026-12-09). A class is small and does one job;
a bigger job is several classes. A part with its own inputs and state is its own class: a static planner in Core, a plain
class owned by the component. Parts that share one working context get that context as a class of its own
(`PlanContext` for the plan's planners, `BuildSite` for the scene's builders) and take it as a parameter or in the
constructor. Moving code is checked with the fingerprints (`LayoutFingerprint`, `stealth-verify`) where it touches the
generator or the built scene.

How the big components are cut (one pattern for all of them):
- The component keeps its prefab fields, its state properties, its public face to the network and the base class.
- Each subject is a `public sealed class` in a folder beside it, built lazily by the component and holding it as a
  `readonly` back field (`m_Player`, `m_Game`, `m_Robot`, `m_Inv`): `public PlayerHand Hand => m_HandPart ??= new PlayerHand(this);`.
- A member an interface asks of the owner stays on it as a one-line forward (`PlayerController.HitServer` for `IIntruder` → `Vitals.HitServer`);
  a static helper goes to the part it serves (`PlayerHand.HeldLocal`, `PlayerCallouts.MarkTarget`, `InventoryGridView.AddShape`).
- Callers reach a subject's methods through its part: `player.Captivity.FreeServer`, `gm.Crafting.CombineServer`,
  `gm.Sewer.FeedServer`, `inventory.Stash.RequestStash`. A part needs something of the owner — the owner opens it as
  `internal` (one assembly) or `public` (Net, UI, Dev and the tests are other assemblies).
- Where they live: `Scripts/Player/Parts/` (PlayerController), `Scripts/Player/Rig/` (HumanRig), `Scripts/Game/Manager/` (GameManager),
  `Scripts/Enemies/Robot/` (RobotController), `Scripts/Player/Inventory/` (PlayerInventory), `Scripts/UI/Inventory/`
  (InventoryUI), `Scripts/Dev/Scenarios/` (the autopilot's scenario sets on `DevScenarioSet`), `Editor/Builders/` (the asset builder).
- The asset builder is static: `AssetBuilder` keeps the menu items, the batch entry points (`-executeMethod`) and the shared
  helpers (`Prefab`, `Child`, `Paint`, folders); each subject is a static `<Subject>Builder` (`LevelPrefabBuilder`,
  `ActorsBuilder`, `UIBuilder`, `PaperBuilder`, `MaterialsBuilder`…) that sees the helpers through `using static`.

## Объекты в рантайме — только из префабов

- Нельзя: `new GameObject(...)` + `AddComponent`, `GameObject.CreatePrimitive`, `new Texture2D` для UI, сборка UI в `OnGUI`.
- Можно: `Instantiate(prefabField)`, пулы `UiPool<T>` поверх префаба-элемента, включение/выключение заранее собранных детей.
- Префабы создаёт `Editor/AssetBuilder.cs` и сборщики по смыслу в `Editor/Builders/` (`LevelPrefabBuilder`, `ActorsBuilder`, `UIBuilder`, `SceneBuilder`, `MaterialsBuilder`…).
  Новый префаб: метод `Build…()` в сборщике своего предмета + вызов `Prefab(path, Build…)` + ссылка в поле, откуда его инстанцируют.
- Один `MonoBehaviour` = один файл с тем же именем. Иначе в префабе будет «Missing Script» (`PrefabIntegrityTests` это ловит).

## Контент — не в сцене (P27)

- Сцена — только загрузчик (`Boot`): новое «всегда нужное» (экран, сетевой префаб) — полем `GameRoot` (`Data/Content/Game.asset`), не объектом сцены и не полем компонента сцены: прямая ссылка из сцены построит ассет и в плеер, и в контент — две копии, и стиль, который ищет материалы по объекту, их не узнает.
- Нужное не каждому дому — ссылкой `Loadable<T>` в каталоге (`LevelArt.RoomProps`, `ShapeMapsContent`), в список дома — `HouseManifest`; загрузка до постройки, отпускание после (`LevelArt.LoadSteps/ReleaseUnwanted`; стили — виды домов, семейства моделей, сканы: `VisualStyles.LoadSteps/ReleaseUnwanted`). Вне режима игры `Loadable` грузится из проекта по требованию — тесты и инструменты работают как раньше.
- Настройки — `GameConfig.Load()` / `Tuning`, не `Resources`.

## Сеть — отдельная сборка

- `Stealth.Game` не ссылается на Netcode и Steam (`NetworkBoundaryTests` упадут). `NetworkBehaviour`, `NetworkVariable`, `Rpc`, `NetworkManager` — только в `Scripts/Net` (`Stealth.Net`).
- Сетевой игровой объект = игровой компонент (`MonoBehaviour`, обычные поля) + **двойник** `…Net : NetworkBehaviour` на том же префабе.
  - Состояние: игровой компонент держит поля; двойник на авторитете зовёт `PushState()` (только изменения → `NetworkVariable`), на остальных — `Apply…(...)` в игровой компонент.
  - Запросы клиента: игровой компонент зовёт метод link-интерфейса (`IPlayerLink.SendRevive`, `IInventoryLink.RequestPickup`…), двойник шлёт RPC,
    на сервере вызывает обработчик игрового компонента (`OnReviveRequest`, `PickupServer`), который **перепроверяет** условия. Без link (тесты) — вызывай обработчик сразу.
  - Эффекты для всех: link-метод (`IDetectorLink.BroadcastPulse`, `IGameLink.BroadcastBanner`) → RPC `SendTo.Everyone` → `Receive…/Show…` в игровом компоненте.
- Спавн/деспавн сетевых префабов — `Session.Spawn(prefab, pos, rot, configure)` / `Session.Despawn(go)`; настройку делай в `configure`, двойник отправит её вместе со спавном.
- Сервер ли мы — `IsServer` компонента (выставляет двойник) или `Session.IsServer`; общее время — `Session.ServerTime` (детерминированные качания камер, лидаров, лазеров).
- Новый сетевой объект: игровой компонент + двойник в `Scripts/Net` + `AddComponent` двойника в `Editor/Builders/ActorsBuilder.cs` + строка в `NetworkBoundaryTests.EveryNetworkedGameComponentHasItsTwin`.
- Новое поле, которое должны видеть все: поле в игровом компоненте → `NetworkVariable` + строка в `PushState`/`Pull` двойника. Для `Detector` — поле в `DetectorSnapshot`.
- Тестовые хуки — только в `DevFlags`. Не добавляй статические «ForTest»-флаги в игровые классы. Игра их только читает (флаг на один раз — `DevFlags.TakeSeed/TakeLevel`), ставит автопилот — `DevFlagsTests`.

## Static state survives Play



- The editor enters Play without reloading the code (Enter Play Mode Options: no domain reload): a static field keeps what the last Play left in it.

- Every mutable static of the game's code (a field, an auto-property with a setter, a field-like event, a `static readonly` list or dictionary that is filled at run time) is put back by its class's `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]` method — usually `static void ResetStatics()`, every static back to its initializer (as a fresh start has it). A static that must outlive a Play says why on its line: `// survives Play: …` (an event a static constructor hooks once, a cache of an asset).

- `StaticStateTests` (Project) checks it by reading the source, for every file outside `Core/` and `Dev/` — no exceptions list. A singleton (`Instance`, `Active`, `Local`) goes back to null, a registry of live components (`All`) is cleared, a hook another layer sets (`Session.Backend`, `VoiceHub.Transport`) goes back to null — its setter's `Awake` runs after the reset; settings reload from the prefs (`GameSettings.EnsureLoaded`).

- A static constructor runs once per code load, not per Play: hook events there only if the reset leaves them alone.



## Fields: public only for another layer (A27, 2026-12-10)

- A field is `public` only when another layer (Core, Game, UI, Net) names it; otherwise `internal` — `[SerializeField] internal`
  where Unity saves it (a component's prefab reference, a config's or a `[Serializable]` group's number). `EncapsulationTests`
  checks it by name over `Scripts/` (fields of private nested types are private already and not checked).
- Each assembly's `AssemblyInfo.cs` opens its internals to `Stealth.Editor`, `Stealth.Dev` and the test assemblies: the asset
  builder wires `[SerializeField] internal` fields as before, tests and the autopilot read them. UI and Net do not see Game's internals.
- The serialized name never changes (no `m_` rename): a field that goes internal keeps its saved value. Never turn a saved field into
  a property (Unity drops properties) and never drop `[SerializeField]` from an internal saved field — the asset silently loses the value.
- Runtime state others only read: `public T X { get; private set; }`. Data another class fills once: `public T X { get; init; }`
  (object initializer only — nobody changes it later). A plain public field is left only where others really write it after construction.
- Reflection over "public fields" misses all of this: take `IsAssembly` fields and `k__BackingField`s too (`LayoutFingerprint`,
  `TuningTests.PrefabsHoldNoTuningNumbers` count `[SerializeField]` fields).

## Dependencies you can read from the code (A28–A36, 2026-12-10)

`Tests/Project/DependencyTests.cs` keeps these; each test's message says how to fix a violation.

- **The run — through `Run`, never `GameManager.Instance`.** `Run.Stats`, `Run.Sewer`, `Run.Camp`, `Run.Cargo`… are the manager's
  parts; `Run.View` (`IRunView`, read only: phase, house, alarm, quota, route, clocks), `Run.Items` (`IItemSpawner`), `Run.Alarm`
  (`IAlarm`), `Run.Commands` (`IRunCommands`) are narrow views of the manager itself. All are null with no game: write `Run.X?.M()`.
  A method that needs the run takes the narrowest of them as a parameter (`IRunView gm`), not `GameManager`. Only the holders
  (GameManager and `Game/Manager/*`, `Run.cs`, `OfflineLinks`, `Boot`, Net, Dev) name `GameManager` (`GameManagerIsReachedOnlyThroughRun`).
  Something new the UI must read → a member of `IRunView`; a new part → a property of `Run`.
- **What a class takes from the run is declared at its head** (A33), one line each, then used by that name:
  ```csharp
  // what it takes from the run (null with no game)
  static bool InRun => Run.Active;
  static IRunView View => Run.View;
  static GameSewer Sewer => Run.Sewer;
  ```
  `Run.` inside a method fails `RunIsTakenOnlyInDependencyDeclarations` — the block is the class's dependency list, like a
  constructor's parameters. Not a field filled in `Awake`: the manager is a session network object (on a client it can
  arrive after the players), the screens and the sound outlive it — so the declaration reads `Run` on every use. If the
  name clashes with a member of the class or its bases, prefix it (`RunItems`, `RunCargo`). Nested types use the outer's.
- **The scene's one-of-a-kind objects too** (A36): a class's own `public static X Instance/Active/Current/Local { get; private set; }`
  (the local player, the car, the sewer, the HUD, the sound director…) is taken the same way, in a second block at the head:
  ```csharp
  // the scene's one-of-a-kind objects it uses (null when there is none)
  static Car TheCar => Car.Active;
  static PlayerController LocalPlayer => PlayerController.Local;
  ```
  Names: `The<Class>`, `LocalPlayer`. A use inside a method fails `SingletonsAreTakenOnlyInDependencyDeclarations` (the test
  finds the singletons itself; the singleton's own file and Net aside). So a class's head lists everything it takes from outside.
- **Static notices are `Signal`s, never static events** (A36, Core/Game/Signal.cs): `Signal`, `Signal<T>`, `<T1,T2>`, `<T1,T2,T3>`
  with `Listen` / `Unlisten` / `Raise`. A listener either lets go itself — `Listen(h)` with `Unlisten(h)` in the same file (a
  component's OnEnable / OnDisable) — or names the scope it lives in, `Listen(h, Scope.House)`; every listener goes when a new Play
  begins `Scope.App`, so a static event's stale handler cannot survive a Play. `EverySignalListenerLetsGoOrNamesItsScope`.
  A signal needs no SubsystemRegistration reset. Instance events (a brain's `StateChanged`, NGO's `OnValueChanged`) stay events.
- **The scene is searched only by `SceneQuery`** (`Level/SceneQuery.cs`: every renderer, every light, the global volume, the view
  camera). Everyone else holds references (fields, registries, `ActiveLevel`). `FindObjectsByType`, `GameObject.Find`, `Camera.main`
  elsewhere fail `SceneIsSearchedOnlyBySceneQuery` (the autopilot aside).
- **Live sets are `Registry<T>`** (Core): the keeper holds `static readonly List<T> s_All` and shows
  `public static readonly Registry<T> All = new(s_All)` — read only for everyone else, `foreach` allocates nothing; only the keeper
  adds, removes and clears (in `OnEnable/OnDisable` and the SubsystemRegistration reset). Find one thing with the keeper's named lookup
  (`AutoDoor/Storage/SafeBox.ByIndex`, `Interactable.Find(kind, index)`, `WorldItem.FirstOf(shape)`, `Detector.Carrying(shape)`) —
  add one there rather than a `FirstOrDefault` of your own. A public static collection anyone can change fails
  `SharedCollectionsAreChangedOnlyByTheirKeeper`; a table filled where declared (`= new() { … }`) is a constant and allowed.
- **A method named as a question changes nothing.** `Is/Has/Can/Get/Find/Count/Should/Was/Will/Contains…` must not write `m_`/`s_`
  fields or call `Add/Remove/Clear…` on them (`QueryNamedMethodsChangeNoFields`; a lazy `??=` cache is fine, `Try…` is an attempt and
  may change state). A method that finds parts and keeps them is `Bind…`, one that shows something is `Show…`, one that asks the
  system now and then is `Poll…`. Methods guarded by `IsServer` end in `Server` (or are `On…Request` handlers); link methods are
  `Send/Request/Broadcast…`.
- **A decision is a Core rule, the component applies it.** A component's `switch` over states with timers inside is a rule waiting to
  be extracted: return an enum of what to do (`RoleRules.Act` → `RoleAct`), keep the side effects in the component, test the rule in
  `Tests/Core`. Dispatchers (`UseKind` → handler) and engine glue stay in the component.

## How long state lives: five layers (A34, 2026-12-10)

| Layer | Lives | Begins (only here — `ScopesBeginOnlyAtTheirBoundaries`) | Declare it as |
| --- | --- | --- | --- |
| Saved | past quitting | — | `Prefs` (this computer's choices: settings, keys, language, voice, looks, network id) or `MetaSave` (the camp); nothing else touches PlayerPrefs or writes the disk (`SavedStateGoesThroughTheSavedLayer`) |
| App | the process (entering Play restarts it) | `Boot` (SubsystemRegistration) | a static put back in its class's SubsystemRegistration reset (`StaticStateTests`): caches, render features, settings read from `Prefs` |
| Session | hosting/joining → back in the menu | `GameManager.Bind` / `Unbind` | a field of `GameManager` or its parts (the manager is the session's object), or `Scoped<T>(Scope.Session, …)` |
| Run | the camp → back in the camp | `GameStarts.StartRunServer`; a client — `ApplyReplicated` on a new run seed | `Scoped<T>(Scope.Run, …)` |
| House | the house built on this peer | `ActiveLevel` (the old one cleared, the next one started) | `Scoped<T>(Scope.House, …)` |

- `Scoped<T>` (Core/Game/Scopes.cs) is made afresh on the first read in a new instance of its scope: nobody clears it, nobody
  forgets to. A scope that begins renews every scope inside it (a new run is a new house too). Several values of one house →
  one private nested class held by one `Scoped` (`GameWalls.HouseWalls`, `GameZoo.HouseZoo`, `RobotDoorways` claims).
- Never notice a new house by hand (`if (ActiveLevel.Root != m_Root) { clear… }`) — `HouseStateIsScopedNotWatchedByHand`.
- **Replicated state is the exception.** What the server sends to clients (`OpenedKeys`, hacks, votes, cargo, stash, the run's
  numbers) is reset by the server where its scope begins (`GameStarts`: `StartRunServer`, `StartLevelSteps`) and reaches clients by
  replication; it is not a `Scoped` — a client beginning a scope could wipe values that arrived a moment before.

## Стиль

- Приватные поля `m_Name`, статические приватные `s_Name`, всё публичное и константы — `PascalCase`.
- Идентификаторы и комментарии — английские; всё, что видит игрок, — ключ из `Resources/Strings/*.csv` (`key,ru,en`): `Loc.T("hud.x")`, `Loc.F("hud.x", n)`, `Loc.Plural("x", n)`;
  подпись в префабе — `L("key")` в сборщике (кладёт `LocText`); текст по сети — `Loc.Pack(key, args)` → `Loc.Unpack` у каждого пира. `LocalizationTests` ловят
  кириллицу в коде (кроме `[Tooltip]`, комментариев, `DevAutomation*` и строк с `// loc-ok`) и ключи без перевода.
- Текст на экране — зло: ничего очевидного, никаких объяснений. Действие у цели — иконка прицела (`ReticleRules`), клавиша — строка в стопке справа снизу (`HintRules`: `[клавиша] слово`).
- `<summary>` у каждого публичного типа: что это и зачем (не пересказ кода).
- Числа баланса — в конфиги (`Data/Config/*`; у робота, устройства и лазера — свой `<Префаб>Config.asset` рядом с префабом): поле в нужной группе настроек
  (`[Serializable]` класс рядом с правилом, например `RunSettings` в `RunState.cs`) с `[Tooltip]` и значением по умолчанию.
  Правило получает группу параметром (`new RunState(settings)`, `LevelGenerator.Generate(seed, level, building, security)`),
  компонент — через `Tuning.Player/Run/Level/Items`, робот/устройство — через своё поле `Profile`.
- В компонентах префабов роботов и устройств **не бывает** `public float/int` полей (`TuningTests.PrefabsHoldNoTuningNumbers`): только ссылки.
- Геометрия и то, что не тюнится (размер клетки, высота этажа), — константы (`LevelMetrics`).
- Никаких `GetComponent` в `Update` по всем объектам — держи ссылки или используй виртуальные свойства базового класса (`Detector.IsChasing`).

## Чек-лист: новый робот или датчик

1. Значение в `RobotKind` (в конец перечисления) → `RobotInfo.Name/Senses` → строка в ростере `RobotRoster.DefaultRobots/DefaultDevices`
   (и в `Data/Config/Level.asset` → Security → Roster, если ассет уже создан), `CanUseStairs`, `IsDevice`.
2. Подвижный на навмеше: только префаб — `MobileRobot(...)` в `Editor/Builders/ActorsBuilder.cs`; начальные `RobotSenses`/`RobotTraits`/`AnimationSettings`
   из лямбды попадут в новый `Robot<Kind>Config.asset` рядом с префабом (дальше настраивается он, сборщик его не трогает). Новый канал чувств — в `RobotController.Sense()` + формула в `SensorMath` + тест.
   Своё движение: класс `: SecurityDevice`, датчики в `TickServer()` через `Notice/Forget/Trip`, визуал в `TickLocal()`; префаб — `Device<T>(...)`.
   Его числа — класс `…Profile : DeviceProfile` (свой файл в `Scripts/Config`), поле `public …Profile Profile` + `Device => Profile`,
   в сборщике `x.Profile = Profile<…Profile>("ИмяПрефаба")`.
3. Модель — в `Tools/Blender/robots.py` (части `Body`/`Accent*`/`Eye*`; `AccentLeg*`, `AccentWheel*`, `AccentRotor*`, `AccentHead` анимируются автоматически).
   Насадки-датчики (`SensorRig`: глаз, микрофоны, щупы, нос) ставятся `MobileRobot` сам по `eyePos`/`radius` — проверь на скриншоте `gallery`, что они не утонули в модели.
   Новое чувство — новая насадка в `robots.py` (`attach_*`) и строка в `SensorRig.Mounts`.
4. `FORCE=1 Tools/dev.sh assets`, `Tools/dev.sh tests` (`PrefabIntegrityTests` проверит ссылки и вид), сценарий `gallery` со скриншотом.

## Чек-лист: кусок уровня или мебель

1. Префаб в `Editor/Builders/LevelPrefabBuilder.cs` (двери — `DoorBuilder`, свет дома — `LevelLightBuilder`, места на мебели — `PropSpotsBuilder`), поле в `LevelArt`, постановка в `LevelBuilder`. Мебель: модель в `generate_models.py`, значение в конец `PropKind`,
   `PropObject(...)` (коллайдер — меш каждой части), место в раскладке комнаты (`LevelGenerator.*Quadrant`, координаты квадранта `Quad.P(u, v)`).
2. Если это данные планировки — поле в `LevelLayout`, генерация в `LevelGenerator` (детерминированно от `rng`), тест в `LevelGeneratorTests`.
3. Проходимость — `LevelNavMeshTests`; клиппинг — `LevelBuilderTests.FurnitureDoesNotClip`; внешний вид — сценарии `floors`/`rooms`.

## Чек-лист: звук

1. Клип — из CC0-записи (рецепт в `Tools/Audio/recorded.py`, `import_cc0_sounds.py`) или синтезом — функция в `Tools/Audio/generate_sounds.py` + `write(...)` в `main()`, запусти скрипт (подробно — `stealth-audio`).
2. Поле в `SoundBank` + строка в `Editor/Builders/AudioBuilder.cs` (`BuildSoundBank`), `FORCE=1 Tools/dev.sh assets` (`AudioTests.SoundBankHasEveryClip`).
3. Разовый звук — `Sfx.At(Sfx.Bank?.Clip, позиция, громкость, группа)` там, где событие видно **на каждом пире** (реплицированное состояние,
   пульс детектора), или `Sfx.Ui(...)` для своего игрока. Слежение за состоянием (смены, переходы) — в `AudioDirector`, решения — в `AudioRules` с тестом.
   Петля на объекте — `AddLoop(root, clip)` в сборщике (`LoopSound` берёт громкость и дальность из `Data/Config/Audio`).

## Чек-лист: элемент интерфейса

1. Элемент-префаб в `Editor/Builders/UIBuilder.cs` (`BuildUiElements`) и/или место на экране (`BuildHud`/`InventoryScreenBuilder.BuildInventoryScreen`/`MenuBuilder.BuildMenu`).
2. Поле-ссылка в презентере; логика выбора — в чистом классе (`HudRules.cs`) с тестом.
3. Разметка под 1280×720, масштабируется по высоте окна (`CanvasScaler`). Проверка — сценарии `ui` / `menu` со скриншотами.
