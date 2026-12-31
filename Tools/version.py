#!/usr/bin/env python3
"""The game's version (release.major.feature.small), kept in Assets/_Game/Scripts/Core/Game/GameVersion.cs.

    python Tools/version.py            # prints it
    python Tools/version.py small      # a small feature or a fix:  0.1.2.3 -> 0.1.2.4
    python Tools/version.py feature    # a feature:                 0.1.2.3 -> 0.1.3.0
    python Tools/version.py major      # a major feature:           0.1.2.3 -> 0.2.0.0
    python Tools/version.py release    # a major release:           0.1.2.3 -> 1.0.0.0

Raising writes the file and prints the new version. When to raise which: the stealth-commit skill.
"""
import os
import re
import sys

FILE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets/_Game/Scripts/Core/Game/GameVersion.cs")
PARTS = ["release", "major", "feature", "small"]


def raised(version, part):
    """The version with this part one higher and the ones after it 0."""
    numbers = [int(n) for n in version.split(".")]
    i = PARTS.index(part)
    return ".".join(str(n) for n in numbers[:i] + [numbers[i] + 1] + [0] * (len(PARTS) - 1 - i))


def main():
    args = sys.argv[1:]
    if len(args) > 1 or (args and args[0] not in PARTS):
        sys.exit(__doc__)
    with open(FILE, encoding="utf-8", newline="") as f:  # (newline="": the file's line ends stay as they are)
        code = f.read()
    found = re.findall(r'Text = "(\d+(?:\.\d+){3})";', code)
    if len(found) != 1:
        sys.exit(f"no single version in {os.path.normpath(FILE)} (a merge left unresolved?)")
    version = found[0]
    if args:
        version = raised(version, args[0])
        with open(FILE, "w", encoding="utf-8", newline="") as f:
            f.write(code.replace(f'"{found[0]}"', f'"{version}"'))
    print(version)


if __name__ == "__main__":
    main()
