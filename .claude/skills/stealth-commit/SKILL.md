---
name: stealth-commit
description: How to commit and push in the USG (untitled stels game) repo — the branch rule (Claude works in george, never in a colleague's branches), English commit message format with a tag and area, what to stage (prefabs and .meta with code, never Builds/Logs/Library), pre-commit checks and when pushing to main is allowed. Use whenever committing, pushing or merging in this project.
---

# How to commit

## Branches

- Claude works in `george` and **does not create** its own branches (feature/…, fix/…).
- The colleague (Sasha) names his branches as he likes: do not commit or push to them; merge his branch into `george` only when asked.
- `main` only at the user's explicit request (merge `george` → `main`, no force-push).
- Before work: `git status` is clean, `git pull --ff-only` your own branch.

## Before committing

1. `Tools/dev.sh tests` (or `Tools/dev.sh cycle`) — all green (tests of the touched assemblies and those above them; `ALL=1` — the whole set, 1–2 min). If assets or gameplay changed — also a build and a scenario (the `stealth-verify` skill).
2. Code that changes the prefab structure is committed **together** with the rebuilt prefabs (`FORCE=1 Tools/dev.sh assets`).
3. Every new file and folder in `Assets/` has its own `.meta`. Move assets only with `git mv` together with the `.meta` (keeps the GUID and the references).
4. Do not commit: `Builds/`, `Logs/`, `Library/`, `Temp/`, `UserSettings/`, `*.csproj`, `*.slnx`, autotest screenshots.

## Message

**Commit messages are in English** (the user's decision; do not rewrite the old Russian commits).
One title line, then if needed a blank line and the details:

```
<Tag> (<area>): <what changed, comma-separated> — <why / result>
```

- The tag is the short number of a step in a series of work: `R20`, `A3`, `Iteration 4`; for a one-off change — `Fix`, `Tests`, `Docs`.
- Area: `controls`, `ui`, `levels`, `robots`, `architecture`, `assets`, `net`, `tests`, `build`, `docs`.
- Write what changed for the game or the developer, not "updated files".
- At the end, the co-author line that the system sets (currently `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).

Example:

```
A2 (architecture): one Detector base class for robots and sensors, RobotBrain apart from NavMeshAgent — robot logic covered by tests

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

Pass a multi-line message through a heredoc or a file (`git commit -F file`) so the quotes do not break.

## After

- `git push origin george`. Check `git status` — the working tree is clean, the branch is not ahead of origin.
- For a large series of changes (several commits), briefly tell the user what was done, what was verified and what was not.
