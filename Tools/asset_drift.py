"""What a forced asset rebuild (FORCE=1 Tools/dev.sh assets) really changed.

Every forced rebuild gives the objects inside prefabs and assets new random file ids, so `git status` lists hundreds of
files even when nothing changed. This compares each modified YAML asset with HEAD with the ids taken out (and numbers
rounded to 3 decimals, mesh bytes ignored) and prints only the assets whose content differs, with their changed lines.

usage: python Tools/asset_drift.py [--lines N] [--revert-ids]
  --lines N      changed lines shown per asset (default 8)
  --revert-ids   git checkout the assets that differ only by their ids (the rebuild's noise)
"""
import argparse
import re
import subprocess
import sys
from collections import Counter

NUMBER = re.compile(r"-?\d+(?:\.\d+)?(?:e-?\d+)?")
YAML = (".mat", ".prefab", ".asset", ".controller", ".unity", ".anim", ".overrideController")


def norm(line):
    line = re.sub(r"&-?\d+", "&X", line)
    line = re.sub(r"fileID: -?\d+", "fileID: X", line)
    line = re.sub(r"(_typelessdata|m_IndexBuffer|data): [0-9a-f]+", r"\1: HEX", line)
    return NUMBER.sub(lambda m: f"{round(float(m.group()), 3):g}", line).rstrip()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--lines", type=int, default=8)
    ap.add_argument("--revert-ids", action="store_true")
    a = ap.parse_args()
    status = subprocess.run(["git", "status", "--porcelain"], capture_output=True, text=True, encoding="utf-8").stdout
    files = [l[3:] for l in status.splitlines() if l.startswith(" M Assets/") and l.endswith(YAML)]
    ids_only, real = [], []
    for f in files:
        old = subprocess.run(["git", "show", "HEAD:" + f], capture_output=True).stdout.decode("utf-8", "replace").splitlines()
        new = open(f, encoding="utf-8", errors="replace").read().splitlines()
        co, cn = Counter(map(norm, old)), Counter(map(norm, new))
        gone, added = list((co - cn).elements()), list((cn - co).elements())
        if not gone and not added:
            ids_only.append(f)
            continue
        real.append(f)
        print(f"== {f} (-{len(gone)} +{len(added)})")
        for l in gone[:a.lines]: print("  -", l.strip()[:160])
        for l in added[:a.lines]: print("  +", l.strip()[:160])
    print(f"\n{len(real)} assets changed in content, {len(ids_only)} only in their object ids", file=sys.stderr)
    if a.revert_ids and ids_only:
        for i in range(0, len(ids_only), 200):
            subprocess.run(["git", "checkout", "--"] + ids_only[i:i + 200], check=True)
        print(f"reverted {len(ids_only)} id-only assets", file=sys.stderr)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
