---
name: stealth-commit
description: How to commit and push in the USG (untitled stels game) repo — the branch rule (Claude works in george, never in a colleague's branches), the game version every commit title begins with, English commit message format with a tag and area, what to stage (prefabs and .meta with code, never Builds/Logs/Library), pre-commit checks and when pushing to main is allowed. Use whenever committing, pushing or merging in this project.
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
   `ProjectSettings/ProjectSettings.asset` whose only change is one `preloadedAssets` GUID is Unity's own noise when tests run
   (the GUID is no asset of the project) — `git checkout` it.

## Version

The game's version is `release.major.feature.small`, one place: `GameVersion.Text`, shown in the corner of the main menu.
**Every commit's title begins with it.** Raise it once the change is reviewed and **before its build**, so the
build people play shows the number its commit gets; it goes into the same commit:

| The commit brings | Command | Example |
| --- | --- | --- |
| a small feature or a fix (a rework, a balance change too) | `python Tools/version.py small` | 0.1.2.3 → 0.1.2.4 |
| a feature | `python Tools/version.py feature` | 0.1.2.3 → 0.1.3.0 |
| a major feature | `python Tools/version.py major` | 0.1.2.3 → 0.2.0.0 |
| the first release, the next major one — **only when the user says so** | `python Tools/version.py release` | 0.1.2.3 → 1.0.0.0 |

- One commit raises it once, by the biggest thing in it (compare with `git diff HEAD -- Assets/_Game/Scripts/Core/Game/GameVersion.cs`:
  a change already raised is not raised again after a fix or a second build). In doubt between two — the smaller one.
- Nothing the player gets has changed (docs, skills, tools, tests only) — the number stays, the title still begins with it.
- A merge commit: `git merge --no-commit`, put the higher of the two branches' versions into `GameVersion.cs`, raise it by `small`,
  then commit. Do it with no conflict too: two branches that raised to the same number merge silently and would share it.
  A fast-forward changes nothing.
- Commits before the first versioned one (0.1.0.0, December 2026) have no number; do not rewrite them.

## Message

**Commit messages are in English** (the user's decision; do not rewrite the old Russian commits).
One title line, then if needed a blank line and the details:

```
<version> <Tag> (<area>): <what changed, comma-separated> — <why / result>
```

- The version: `python Tools/version.py` prints it, see above.
- The tag: a step of a series of work is its number (`A36` — the architecture series, `G4` — a step of a plan); a one-off change is
  `F` (a feature), `B` (a bug fixed) or `C` (consistency: cleanups, docs, tools, project settings). The old Russian tags
  and the old `Fix`/`Docs` are history, not examples.
- Area: the subsystems touched, in the words of the skills, comma-separated: `level`, `robots`, `player`, `ui`, `net`, `sewer`, `car`,
  `humans`, `items`, `audio`, `styles`, `architecture`, `assets`, `tests`, `tools`, `build`, `docs`, `project`.
- Write what changed for the game or the developer, not "updated files".
- At the end, the co-author line that the system sets (currently `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`).

Example:

```
0.1.2.4 A2 (architecture): one Detector base class for robots and sensors, RobotBrain apart from NavMeshAgent — robot logic covered by tests

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

Pass a multi-line message through a heredoc or a file (`git commit -F file`) so the quotes do not break.

## After

- `git push origin george`. Check `git status` — the working tree is clean, the branch is not ahead of origin.
- For a large series of changes (several commits), briefly tell the user what was done, what was verified and what was not.
