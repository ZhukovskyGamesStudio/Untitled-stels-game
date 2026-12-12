---
name: stealth-verify
description: How to verify a change in the USG (untitled stels game) Unity project without the editor — EditMode tests, rebuilding generated assets, the Windows player build, autopilot scenarios with [AUTOTEST] logs and screenshots, two-instance network runs, and the usual pitfalls. Use after any code or asset change, before committing, and when asked to "check", "test", "screenshot" or "build".
---

# Как проверять изменения

Проверка — это код **и** глаза: тесты + прогон билда с автопилотом + просмотр скриншотов.
Все команды — из корня репозитория в Git Bash. Unity должна быть закрыта (иначе batchmode падает: проект занят).

## 0. Быстрый цикл

`Tools/dev.sh cycle` — ассеты, тесты и development-билд за один запуск Unity (старт редактора — минута-две, раньше платили трижды);
если с прошлого такого билда менялся только код, билд «только скрипты» (`Builds/Dev/dev_build_stamp.txt`). Пропуск шагов —
`NOASSETS=1` / `NOTESTS=1` / `NOPLAYER=1`, полный билд — `FULL=1`. Скорость (2026-12-06): «менялся только код» — по **содержимому** файлов (`DevCycle.ContentStamp`, хэши — `Library/ContentStampHashes.txt`), не по времени: сборщик пересохраняет ассеты без изменений; при полном билде в логе `[Cycle] content changed since the last full build: …` — какие файлы его вызвали (новая «дрожь» сборщика — чинить порядок, а не терпеть). Билд «только скрипты» контент не собирает (`ContentBuild.IsComplete`). После переименования сериализуемого класса или поля — `FULL=1`: старый контент со старыми именами иначе останется. Отдельные команды ниже — когда нужен один шаг.

**Model loop (2026-12-08).** One model or material changed: `Tools/dev.sh quick` (a cycle without the tests; ~6 min with
Library/Builds on the NVMe), plus `NOASSETS=1` when no prefab has to be made anew from code (missing-only assets rebuild
none; `REBUILD=<Prefab>` when one does). Where the time goes, one material changed, full cycle: assets 128 s, tests ~310 s,
content ~85 s for dev (loose files since 2026-12-08, only changed files rewritten; an archive — release and shipping — is written whole for any change, ~400 s), player ~50 s. What made it 36 min
before: (1) **D: is a 5400 rpm hard disk** — the content archive crawled at ~0.2 MB/s with Unity idle; keep Library and
Builds on an SSD (the main checkout moved to `E:\Projects\Untitled-stels-game`, SATA SSD, 2026-12-08); (2) **two batch Unitys
at once** (another worktree's) — the machine has 8 threads: the same content build took 459 s beside another Unity and
87 s alone; (3) surface sets saved all ~2000 materials every run (fixed: `SurfaceMaterial` leaves one made the same as on
disk clean — log `[Builder] surface sets: N materials unchanged`). The asset step logs each `styles:` part's time.

**Четыре варианта плеера** (`BuildVariant`, 2026-12-07): `BUILD=dev|release|devship|ship Tools/dev.sh player` (без `BUILD` — Release, `DEV=1` — Development; меню Stealth → Build Player → …).

| Вариант | Читы (F4, призрак F5) и консоль Unity | Сжатие | Папка |
| --- | --- | --- | --- |
| Development (`dev`, его же собирает `cycle`) | есть (`BuildOptions.Development`, профайлер) | нет | `Builds/Dev` |
| Release (`release`) | нет | нет | `Builds/Release` |
| Development Shipping (`devship`) | есть | LZ4 | `Builds/DevelopmentShipping` |
| Release Shipping (`ship`) | нет | LZ4 | `Builds/ReleaseShipping` |

- Читы есть только в development-плеере, редакторе и под автопилотом (`BuildVariants.HasCheats` = `Debug.isDebugBuild || DevFlags.AutotestCheats`, его ставит `-autotest`): панель не открывается, клавиши F4/F5 не читаются и не видны в настройках (`Controls.Offered`), сервер-релиз отвергает чит клиента (`PlayerController.OnCheatRequest`). Под `-autotest` читы работают в любом варианте — сценарии в релизе идут так же. Флаги командной строки (`-autotest`, `-peaceful`) релиз не отключает.
- Сжатие Shipping: данные плеера — `BuildOptions.CompressWithLz4`, контент — `BuildCompression.LZ4Runtime` (быстрый LZ4, не LZ4HC: `BuildCompression.LZ4` у Unity — это LZ4HC, 3,3 ГБ жал ~19 мин); `COMPRESSION=lz4hc|none` — для сравнения. Простые варианты — без сжатия: быстро собирать. Замер 2026-12-07: контент LZ4 — 131 с (кэш шейдеров тёплый), 3,3 → 1,9 ГБ; плеер Release Shipping целиком ~2,1 ГБ против 3,6 ГБ у Release. Метка движка (`Builds/ContentStamp.txt`, чистить ли кэш шейдеров) — одна на обе папки: кэш общий.
- Content — one folder per layout (2026-12-08): `Builds/DevContent` for dev as **loose files** (`BuildVariants.LooseContent`: a changed model rewrites only its own files — 85 s and 1 MB instead of 398 s and the whole 3.5 GB archive), `Builds/ReleaseContent` for release as one uncompressed archive, `Builds/ShippingContent` for both shipping players as one LZ4 archive; give other players a release or shipping build (one file, not ~11,500). Each folder has a stamp `<folder>Done.txt` (`Builds/DevContentDone.txt`…) (layout, compression and `DevCycle.ContentStamp` of the files it was built from): with the same files the content is not rebuilt (`ContentBuild.Ensure`, log `[Content] up to date`); dev and release no longer share content, so a release after a dev cycle builds its own archive once; `FULL=1` or `CLEANCONTENT=1` rebuild it. Building `Builds/DevContent` deletes the dev cycle's stamp (its next build is a full one).
- `Tools/dev.sh run` гоняет development-плеер; `BUILD=release` (и т. п.) — плеер другого варианта (проверка «последний цикл удачен» — только для `Builds/Dev`).

Сценарии автопилота не ловят большинство багов, что находит игрок: не считай прогон сценария проверкой, гоняй его только по просьбе.

## 1. Тесты

**Which tests run** (since 2026-12-09): the tests sit in one assembly per layer — `Stealth.Tests.Core`, `.Game`, `.UI`, `.Net`
(a test goes to the lowest layer it compiles in) and `Stealth.Tests.Project` (scans of the whole code: no partial classes,
assembly layers, texts in code; it always runs). `Tools/dev.sh tests` and `cycle` run only what the change asks for
(`Tools/test_scope.py`, from `git status`; `SINCE=<ref>` adds `git diff <ref>`): every touched assembly's tests and those of
the assemblies above it — Core touched runs Core, Game, UI and Net; UI touched runs UI and Net (PrefabIntegrity lives in
Net); an asset, a package or a project setting runs everything; docs and tools only the project checks. The first lines
of the output say why (`Stealth.UI: 2 file(s), …` / `tests: …`). `ALL=1` runs every test, `FILTER=` only the named ones.
A change to `Stealth.Editor` or `Stealth.Dev` runs no test of its own (no test references them): the compile is the check.
Reports and debug runs are `[Explicit("…"), Category("Report")]` (`ReportTestTests` checks the pair): Unity runs the explicit
tests of the assemblies it is given, so a run by assembly leaves the category out (`-testCategory "!Report"`, the cycle's
`Filter.categoryNames`); start a report by name — `FILTER=Stealth.Tests.SpaceAudit Tools/dev.sh tests`.
Tests that scan the built assets (every texture, material or model against its rule) are `[Test, Category("Assets")]`:
a run by assembly leaves them out too (`-testCategory "!Report;!Assets"`, `Tools/test_scope.py --format exclude`), since
code cannot change what they read; a changed asset runs everything, them included. A new test that loads all assets of a
kind belongs in the category; one that checks code against a single asset does not.

**Refactoring the generator or the architecture** (moving code, no change meant): `LayoutFingerprint` (explicit, not in the
normal run) hashes every house's `LevelLayout`, the decor `ArchitecturePlanner` lays on built houses and the built scene
(every object's path, transform and components). Run it before and
after and compare: `FILTER=Stealth.Tests.LayoutFingerprint Tools/dev.sh tests`, then diff `Logs/layout_fingerprint.txt`
`Logs/decor_fingerprint.txt` and `Logs/scene_fingerprint.txt` with the copies you kept. Same lines — same houses.
Тест должен идти миллисекунды: генерация дома (`LevelGenerator.Generate`) дорогая — бери общие дома `TestHouses`
(генерируются один раз на весь прогон), не генерируй десятки своих; статистику по сотням сидов проверяй на чистой функции,
которая принимает решение, а не на целых домах.

**Весь набор (`ALL=1`) — 1–2 минуты** (замер по классам и самые долгие тесты — `Logs/test_times.txt`, его пишет каждый `cycle`); деления
на медленные нет. Дома для тестов — только из `TestHouses`: `Make` (тот же дом второй раз не генерируется), общие наборы `Corpus`,
`Offices` (статистика офисного генератора), `Kinds` (дом каждого типа), `First(вид, n)` (уровень комнат — `RoomsTestHouses`) — набор генерируется разом на
8 потоках. Тест, которому нужны свои десятки домов, — сначала подумай, не подойдёт ли общий набор; новый тест дольше 2–3 с — повод
переделать его. Редактор открыт — `Tools/dev.sh tests` идёт через него (MCP), `BATCH=1` — всё равно batchmode.

```bash
Tools/dev.sh tests
```
Внизу вывода — `tests: total=… passed=… failed=…` и упавшие с сообщениями; выше — ошибки компиляции `error CS…`.
Новое правило → новый тест в сборке его слоя: `Assets/_Game/Tests/Core` для чистого правила, `Tests/Game` для компонента
(фейки — `Tests/Game/Fakes.cs`), `Tests/UI`, `Tests/Net`; проверка всего кода по файлам — `Tests/Project`. `PrefabIntegrityTests` проверяют, что в префабах нет пустых ссылок и Missing Script.

## 2. Ассеты (если менялись префабы, материалы, UI, сцена или их сборка)

```bash
FORCE=1 Tools/dev.sh assets   # всё из кода заново
Tools/dev.sh assets           # только недостающее
```
Успех — строка `[Builder] Assets built`. После — снова `Tools/dev.sh tests`.

A forced rebuild gives every object inside an asset a new random file id, so git lists hundreds of files. What really
changed: `python Tools/asset_drift.py` (assets that differ in content, with their lines); `--revert-ids` checks out the
id-only ones. The committed assets equal a forced rebuild (A25): after `FORCE=1` the tool should list only what your
builder change meant to change — anything else is a builder that gives a different result when its asset already exists
(Print kept a tint, the web copied before it was set, the clouds' blend), fix the builder. "Build missing" never touches
an existing asset: a builder change to one needs `FORCE=1` (or `REBUILD=<prefab>`) and its assets committed with it.

## 3. Билд и автопилот

```bash
BUILD=release Tools/dev.sh player            # → [Builder] Player build: Succeeded, Release … → Builds/Release/USG.exe
SEED=42 Tools/dev.sh run ui                  # один хост
Tools/dev.sh run full 1                      # хост + клиент по сети (UDP)
SEED=8 LEVEL=5 Tools/dev.sh run gallery      # все роботы; HOSTILE=1 — с проверкой реакции; KINDS=Guard,Drone — выборочно
```
Переменные: `SEED`, `LEVEL`, `PEACEFUL=1`, `HOSTILE=1`, `KINDS`, `RESW`/`RESH` (разрешение).
Билд для замеров: `GFXJOBS=off|split|native|legacy` (по умолчанию плеер — нативные графические задачи на DX11, с 2026-12-03; сборщик потом возвращает их), `GFXAPI=d3d12` (запуск с `-force-d3d12`), `IL2CPP=1`.
Прогоны идут **без звука и за другими окнами** (не забирают фокус — пользователь параллельно работает): `Tools/launch_quiet.py`
+ `DevWindow`. `SOUND=1` — со звуком, `FRONT=1` — обычное окно. Звук включай, только если действительно его слушаешь.
Вывод: строки `[AUTOTEST <сценарий>]` с измерениями, сводка исключений из логов, список скриншотов в `Builds/shots/<сценарий>/`.

Какой сценарий смотреть:
| Изменение | Сценарии |
| --- | --- |
| движение, камера | `move` |
| HUD, инвентарь, склад у люка, подсказки | `ui` (лог `stash:`), `menu` |
| звук | `ui` (лог `audio: music …, one-shots …`); на слух — только руками в билде |
| здание, лестницы, лазы, двери | `floors`, `rooms`, `vent`, `perf` |
| роботы и датчики | `gallery` (+`HOSTILE=1`), `hack`, `radio`, `lasers`, `hunter` |
| удар и падение, подметальщик, сейсмик, груз рабочих | `newbots` |
| визуальные стили | `styles` (5 замороженных кадров × все стили, имена `<кадр>__<стиль>`; `RESW=1600 RESH=900` для крупных кадров) |
| свет, тени, протечки света | `darkbox` (лог `inside max … → BLACK`, по группам ламп), `rooms` (лог `light in <комната>`: какие лампы светят на игрока и что их загораживает) |
| как быстро замечают (зрение, слух, предупреждение, голос) | `detect` (лог: время до «Обнаружен», длина предупреждения, голосовые фразы; скриншоты шкалы) |
| сеть, общий цикл, склад по сети | `full 1` (у клиента `stash: in -> …; back -> …`), `coop 1` |

## 4. Смотреть скриншоты

Открывай PNG (Read) и проверяй глазами: элемент на месте, текст не обрезан, нет розовых материалов, робот виден и отличим,
подсказка соответствует ситуации. Числа из `[AUTOTEST]` сверяй с ожиданием (например, `climb: … reached=True`).

## Подводные камни

- Нет `tests.xml` / `Scripts have compiler errors` — читай `error CS` в выводе или `Logs/tests.log`.
- **Сломанный шейдер билд не останавливает**: плеер собирается, `cycle` выходит с 0, а дом рисуется нерабочим шейдером (стены без отделки, мебель чёрная). Ошибка — только строка `Shader error in '…'` в `Logs/cycle.log` (не в `Logs/build_player.log` — тот от релизного билда); теперь `cycle` на ней **падает** и стирает штамп билда (следующий цикл собирает всё заново: билд «только код» шейдеры не компилирует и ошибку не покажет), а `ShaderCompileTests` компилирует каждый проход своих шейдеров под D3D с тремя наборами ключей (без ключей; лампы; набор Forward+, которым рисует игра — без него цикл ламп и своё освещение вырезает препроцессор). `run` отказывается запускать плеер после упавшего цикла (`Builds/last_cycle.txt`; `STALE=1` — всё равно) и рядом с другим `USG.exe` (`ALONGSIDE=1`). После правки `.shader`/`.hlsl` — `FILTER=ShaderCompileTests Tools/dev.sh tests`. Первый кадр сценария сверяй с прошлым прогоном: другой вид «как сейчас» = сломана сборка, а не найден результат.
- **Автопилот играет с настройками по умолчанию** (`DevFlags.DefaultSettings`: `GameSettings` не читает и не пишет PlayerPrefs) — раньше размер текстур, сглаживание и поле зрения брались из игры разработчика, и кадры одного сценария отличались день ото дня.
- **Сравнение вариантов (`look`)**: первый вариант снимается ещё раз в конце (`…_again`) — разница между двумя его кадрами и есть шум прогона, меньшее — не находка; пробы комнат переснимаются под каждый вариант; вариант, меняющий грейд, копирует профиль вместе с компонентами (копия одного профиля делит компоненты с игрой — правки оставались на все следующие варианты).
- Сколько это длится: `run look` — около 35 с, `cycle` без тестов — 2 мин (только код) или ~6 мин (менялись ассеты/шейдеры: полный билд), все тесты — ~7 мин.
- Unity MCP может не подключаться (редактор открыт на другом проекте) — используй batchmode-команды выше.
- Сценарий завис — у `run` нет таймаута; запускай через `timeout 300 Tools/dev.sh run …`.
- Скриншот «не туда» не всегда баг игры: сначала проверь, куда автопилот поставил камеру (`DevAutomation*.cs`).
- Мебель/окна: после правки раскладки гоняй тесты — `FurnitureDoesNotClip` пишет пары «что x во что» с координатами.
- Steam не проверить на одном аккаунте: для сетевых проверок — локальный UDP (`run … 1`).
- **Замеры как у игрока** (`Tools/dev.sh run`, 2026-11-30): автопилот играет с настройками по умолчанию (размер текстур Half) и без Steam — длинные кадры игрока могут не повториться. `MYSETTINGS=1` — со своими сохранёнными настройками (ничего не записывает), `STEAM=1` — со Steam, `FULLSCREEN=1` — во весь экран, `RESW/RESH` — разрешение, `SHADOWBUDGET=20` — бюджет теней ламп, `SHAPESKIP=1` — массивы карт моделей на уровень меньше. Сценарии: `bench` (стоя и поворачиваясь, свет и пробы вкл/выкл), `lamps` (кадры коридоров и больших комнат — что гасит бюджет теней), `texmem` (что лежит в памяти текстур). Development-билд, сыгранный руками, сам пишет в `Player.log` строки `[Perf] spike` и `[Perf] minute` (`-noperflog` — без них). Регулярные кадры по 120–150 мс раз в ~5 с — переполнение видеопамяти, а не рендер: смотри `gfx memory peak` в строке `[Perf] minute`.
- **Встроенный контент (P27):** билд плеера сначала собирает контент (`ContentBuild` → the variant's content folder, see the line on content above; меню Stealth → Build Content) и кладёт его в StreamingAssets (a full player build empties the player's old content first; a player build that had to build content is never scripts-only); сценарий `content` проверяет цепочку в плеере (найти каталог, загрузить, отпустить). Если batch-Unity после успешного билда не выходит (лог кончился, процесс жив) — это зависание на выходе: билд готов, процесс можно снять.
- **Unity зависает на выходе** (6000.6.0f1, пойман cdb 2026-12-02): после работы один поток крутится в выходном хуке аллокатора (`_mi_auto_process_done` → `_mi_page_free_collect`) — бесконечно, ¾ ядра. `taskkill` не берёт («нет экземпляра»: процесс уже выходит); снимает `Tools/kill_stuck_unity.ps1 <pid>` (завершает его поток). Несколько таких — и тайминги стендов и сборки врут (за ночь их набралось 7: 5 ядер из 8). Защита: каждый batch-метод кончается `BatchExit.Quit(code)` (`TerminateProcess` до хука; не `EditorApplication.Exit`), `Tools/dev.sh` (`unity_watched`) через 2 мин после строки результата снимает застрявший поток сам. Перед замером — `Get-Process Unity`: лишних быть не должно.
- **Загрузка по дому (P27):** сценарий `houses` — четыре дома подряд через чит (больница, мастерская, жилой, офис): после каждого — сколько видов тематической мебели держится загруженными, слоты карт моделей и память; в логе `[Content] N kinds … let go`. Сцена — только загрузчик (`Boot`): экраны, сессия, игрок и сетевые префабы — из корня контента `Data/Content/Game.asset`.
