"""Names in the docs that the code no longer has.

Every `CamelCase` name and file name in backticks in CLAUDE.md, README.md, the skills and Docs/ must exist in the
code (Assets/_Game *.cs/*.csv, Tools *.py/*.sh) or as a file in the repo. A stale name is a bad example: an agent
looks for it or makes it again. Unity API names show up too: add them to ENGINE.

    python Tools/doc_drift.py            # every document
    python Tools/doc_drift.py stealth-ui # only documents whose path has this
"""
import glob
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENGINE = {
    "OnGUI", "BoxCast", "SetLookAtPosition", "PascalCase", "SerializeReference", "GlobalIllumination",
    "InitializeBakedGIData", "LitMetaPass", "LitInput", "GetNativeTexturePtr", "GraphicsStateCollection",
    "ShaderVariantCollection", "BakeNavMeshAsync", "UserSettings", "SendUserFile", "IsSpecularSetup",
}
SKIP_DIRS = {".git", "Library", "Logs", "Builds", "Temp", "__pycache__"}


def code_names():
    text, files = [], set()
    for root, dirs, names in os.walk(ROOT):
        dirs[:] = [d for d in dirs if d not in SKIP_DIRS]
        files.update(names)
        rel = os.path.relpath(root, ROOT).replace("\\", "/")
        if rel.startswith(("Assets/_Game", "Tools")):
            for n in names:
                if n.endswith((".cs", ".csv", ".py", ".sh")):
                    with open(os.path.join(root, n), encoding="utf-8-sig", errors="ignore") as f:
                        text.append(f.read())
    return set(re.findall(r"\b[A-Z][A-Za-z0-9]*\b", "\n".join(text))), files


def stale(path, names, files):
    with open(path, encoding="utf-8", errors="ignore") as f:
        ticks = re.findall(r"`([^`\n]+)`", f.read())
    out = set()
    for tick in ticks:
        out.update(w for w in re.findall(r"\b([A-Z][a-z]+(?:[A-Z][a-z0-9]*)+)\b", tick) if w not in names)
        out.update(fn for fn in re.findall(r"([\w.-]+\.(?:cs|py|sh|asset|prefab|md))\b", tick)
                   if os.path.basename(fn) not in files)
    return sorted(out - ENGINE)


def main():
    only = sys.argv[1] if len(sys.argv) > 1 else ""
    names, files = code_names()
    docs = [os.path.join(ROOT, p) for p in ("CLAUDE.md", "README.md")]
    docs += glob.glob(os.path.join(ROOT, ".claude/skills/*/SKILL.md")) + glob.glob(os.path.join(ROOT, "Docs/*.md"))
    total = 0
    for doc in docs:
        rel = os.path.relpath(doc, ROOT).replace("\\", "/")
        if only not in rel:
            continue
        found = stale(doc, names, files)
        total += len(found)
        if found:
            print(f"{rel} ({len(found)}): {', '.join(found)}")
    print(f"{total} stale names")


if __name__ == "__main__":
    main()
