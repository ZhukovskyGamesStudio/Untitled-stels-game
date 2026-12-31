#!/usr/bin/env python3
"""Which test assemblies a change asks for: the tests of every assembly it touches and of every assembly above it.

A changed file belongs to the assembly whose folder holds it (the deepest .asmdef above it). A test assembly runs when it
or anything it references, directly or through others, is touched — a change in Stealth.Core runs the tests of Core,
Game, UI and Net; a change in Stealth.UI only those of UI and of what stands on UI. Stealth.Tests.Project (scans of the
whole code: no partial classes, assembly layers, texts in code) runs always. A changed asset (a prefab, a config, a
model, a string table) or a package or project setting runs everything: the tests read them. Docs, tools and skills run
nothing beyond the project checks.

Tests that scan the built assets (Category "Assets": every texture, material or model checked against its rule) run only
with everything, when an asset changed: code cannot change what they read (a change to the asset builder shows in the
assets it rebuilds). The reports (Category "Report") never run with a scope: they are run by name.

The change is what `git status` shows (uncommitted and untracked files), plus `git diff <SINCE>` when SINCE is given.

usage: python Tools/test_scope.py [--since <ref>] [--format names|regex|exclude] [--why]
  names  (default) the assemblies, ';'-separated: Unity's -assemblyNames / TestRunnerApi Filter.assemblyNames
  regex  a test-name regex for the same tests (the open editor's runner takes test groups, not assemblies)
  exclude  the categories left out of the scoped run, Unity's -testCategory ("!Report;!Assets"); empty for all
  ALL    printed instead of names when everything is to run
"""
import argparse
import glob
import json
import os
import re
import subprocess
import sys

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
GAME = "Assets/_Game/"
ALWAYS = "Stealth.Tests.Project"
IGNORED = {"ProjectSettings/ProjectSettings.asset",  # rewritten by every build (the build number), never a real change
           "Assets/_Game/Scripts/Core/Game/GameVersion.cs"}  # raised by every commit; its test is in the project checks


def asmdefs():
    """name -> (folder relative to ROOT with a trailing slash, references, is a test assembly)"""
    out = {}
    for path in glob.glob(os.path.join(ROOT, GAME, "**", "*.asmdef"), recursive=True):
        d = json.load(open(path, encoding="utf-8-sig"))
        folder = os.path.relpath(os.path.dirname(path), ROOT).replace("\\", "/") + "/"
        out[d["name"]] = (folder, d.get("references", []), "UNITY_INCLUDE_TESTS" in d.get("defineConstraints", []))
    return out


def changed_files(since):
    files = set()
    st = subprocess.run(["git", "status", "--porcelain", "-uall"], cwd=ROOT, capture_output=True, text=True, encoding="utf-8").stdout
    for line in st.splitlines():
        path = line[3:]
        for p in path.split(" -> "):
            files.add(p.strip().strip('"'))
    if since:
        diff = subprocess.run(["git", "diff", "--name-only", since], cwd=ROOT, capture_output=True, text=True, encoding="utf-8").stdout
        files |= {l.strip() for l in diff.splitlines() if l.strip()}
    return sorted(f for f in files if f not in IGNORED)


def owner(path, asms):
    """The assembly a code file belongs to: the deepest asmdef folder above it."""
    best = None
    for name, (folder, _, _) in asms.items():
        if path.startswith(folder) and (best is None or len(folder) > len(asms[best][0])):
            best = name
    return best


def scope(files, asms):
    """(the test assemblies to run or None for all, the reasons)"""
    touched, why, everything = set(), [], None
    for f in files:
        if f.endswith(".meta") and (os.path.isdir(os.path.join(ROOT, f[:-5])) or not os.path.splitext(f[:-5])[1]): continue  # a folder's meta
        code = f.endswith(".cs") or f.endswith(".asmdef") or f.endswith(".cs.meta") or f.endswith(".asmdef.meta")
        if f.startswith(GAME) and code:
            a = owner(f, asms)
            if a:
                touched.add(a); why.append((a, f))
        elif f.startswith("Assets/") or f.startswith("Packages/") or f.startswith("ProjectSettings/"):
            everything = everything or f
    if everything:
        return None, summary(why) + [f"{everything}: an asset or a setting -> all tests"]

    def closure(name, seen=None):
        seen = seen if seen is not None else set()
        for r in asms.get(name, (None, [], None))[1]:
            if r in asms and r not in seen:
                seen.add(r); closure(r, seen)
        return seen

    tests = {ALWAYS}
    for name, (_, _, is_test) in asms.items():
        if is_test and ({name} | closure(name)) & touched:
            tests.add(name)
    return sorted(tests), summary(why)


def excluded(tests):
    """The categories a scoped run leaves out (Unity's -testCategory): the reports and the asset scans."""
    return "" if tests is None else "!Report;!Assets"


def summary(why):
    """One line per touched assembly: how many files, the first of them."""
    by = {}
    for a, f in why: by.setdefault(a, []).append(f)
    return [f"{a}: {len(fs)} file(s), {fs[0]}" + (" ..." if len(fs) > 1 else "") for a, fs in sorted(by.items())]


def test_regex(tests, asms):
    """A regex over the full test names of the classes in those test assemblies (namespace.Class.Method)."""
    names = set()
    for t in tests:
        folder = os.path.join(ROOT, asms[t][0])
        for path in glob.glob(os.path.join(folder, "**", "*.cs"), recursive=True):
            text = open(path, encoding="utf-8", errors="replace").read()
            if re.search(r"\[Explicit\b", text): continue  # (a report, run only by name: FILTER=…)
            ns = re.search(r"^\s*namespace\s+([\w.]+)", text, re.M)
            for c in re.findall(r"^\s{4}public\s+(?:sealed\s+|static\s+|abstract\s+)*class\s+(\w+)", text, re.M):
                names.add(re.escape((ns.group(1) + "." if ns else "") + c))
    return "^(" + "|".join(sorted(names)) + r")\b"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--since", default=os.environ.get("SINCE"))
    ap.add_argument("--format", choices=["names", "regex", "exclude"], default="names")
    ap.add_argument("--why", action="store_true")
    a = ap.parse_args()
    asms = asmdefs()
    tests, why = scope(changed_files(a.since), asms)
    if a.why:
        for w in why: print("  " + w, file=sys.stderr)
        print("tests: " + ("all" if tests is None else ", ".join(tests)) + ("" if tests is None else " (without the asset scans)"), file=sys.stderr)
    if a.format == "exclude":
        print(excluded(tests))
    elif tests is None:
        print("ALL")
    elif a.format == "names":
        print(";".join(tests))
    else:
        print(test_regex(tests, asms))


if __name__ == "__main__":
    main()
