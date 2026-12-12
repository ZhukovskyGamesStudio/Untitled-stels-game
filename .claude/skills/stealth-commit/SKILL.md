---
name: stealth-commit
description: How to commit and push in the USG (untitled stels game) repo — the branch rule (Claude works in george, never in a colleague's branches), English commit message format with a tag and area, what to stage (prefabs and .meta with code, never Builds/Logs/Library), pre-commit checks and when pushing to main is allowed. Use whenever committing, pushing or merging in this project.
---

# Как коммитить

## Ветки

- Claude работает в `george` и своих веток (feature/…, fix/…) **не создаёт**.
- Коллега (Саша) называет свои ветки как хочет: в них не коммитить и не пушить; слить его ветку в `george` — только по просьбе.
- В `main` — только по явной просьбе пользователя (merge `george` → `main`, без force-push).
- Перед работой: `git status` чистый, `git pull --ff-only` своей ветки.

## Перед коммитом

1. `Tools/dev.sh tests` (или `Tools/dev.sh cycle`) — всё зелёное (тесты затронутых сборок и тех, что над ними; `ALL=1` — весь набор, 1–2 мин). Если менялись ассеты или геймплей — ещё сборка и сценарий (скилл `stealth-verify`).
2. Код, который меняет структуру префабов, коммитится **вместе** с пересобранными префабами (`FORCE=1 Tools/dev.sh assets`).
3. Каждому новому файлу и папке в `Assets/` — свой `.meta`. Перемещать ассеты только `git mv` вместе с `.meta` (сохраняет GUID и ссылки).
4. Не коммитить: `Builds/`, `Logs/`, `Library/`, `Temp/`, `UserSettings/`, `*.csproj`, `*.slnx`, скриншоты автотестов.

## Сообщение

**С 2026-12-07 сообщения коммитов — по-английски** (решение пользователя; старые коммиты по-русски не переписывать).
Одна строка-заголовок, потом при необходимости пустая строка и подробности:

```
<Tag> (<area>): <what changed, comma-separated> — <why / result>
```

- Тег — короткий номер шага серии работ: `R20`, `A3`, `Iteration 4`; для разовой правки — `Fix`, `Tests`, `Docs`.
- Область: `controls`, `ui`, `levels`, `robots`, `architecture`, `assets`, `net`, `tests`, `build`, `docs`.
- Пиши, что изменилось для игры или разработчика, а не «обновил файлы».
- В конце — строка соавторства, которую задаёт система (сейчас `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).

Пример:

```
A2 (architecture): one Detector base class for robots and sensors, RobotBrain apart from NavMeshAgent — robot logic covered by tests

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

Многострочное сообщение передавай через heredoc или файл (`git commit -F file`), чтобы не ломались кавычки.

## После

- `git push origin george`. Проверить `git status` — рабочее дерево чистое, ветка не опережает origin.
- Крупную серию изменений (несколько коммитов) — кратко описать пользователю: что сделано, что проверено, что нет.
