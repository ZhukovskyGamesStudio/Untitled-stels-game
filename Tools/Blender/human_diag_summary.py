"""A summary of human_diag.py's metrics: one line a pose per person, the worst first; with two folders, before → after.

Run:  python Tools/Blender/human_diag_summary.py <diag folder> [<diag folder after>] [totals] [> report.md]
      (totals: only each person's sums over every pose)
"""
import json
import os
import sys


def load(folder):
    out = {}
    for who in sorted(os.listdir(folder)):
        p = os.path.join(folder, who, "metrics.json")
        if os.path.exists(p):
            out[who] = json.load(open(p))
    return out


def score(m):
    """One number for a pose: vertices out of the layer over them, millimetres of ankle gap, cloth edges torn."""
    layers = sum(v["out"] for v in m["layers"].values())
    gap = sum(max(0.0, -v) for v in m["ankle"].values())
    torn = sum(d["stretched"] + d["collapsed"] for n, d in m["parts"].items())
    return layers, gap, torn


def table(a, b=None):
    lines = ["| who | pose | layers out | ankle overlap mm (L/R) | stretched+collapsed | worst stretch |", "|---|---|---|---|---|---|"]
    for who, r in a.items():
        for pose, m in r["poses"].items():
            la, ga, ta = score(m)
            ank = "/".join(f"{m['ankle'].get(s, 0):.0f}" for s in "LR")
            worst = max((d["worst"] for d in m["parts"].values()), default=1)
            if b and who in b and pose in b[who]["poses"]:
                mb = b[who]["poses"][pose]
                lb, gb, tb = score(mb)
                ankb = "/".join(f"{mb['ankle'].get(s, 0):.0f}" for s in "LR")
                worstb = max((d["worst"] for d in mb["parts"].values()), default=1)
                lines.append(f"| {who} | {pose} | {la} → {lb} | {ank} → {ankb} | {ta} → {tb} | {worst} → {worstb} |")
            else:
                lines.append(f"| {who} | {pose} | {la} | {ank} | {ta} | {worst} |")
    return "\n".join(lines)


def audit(a, b=None):
    lines = ["| who | part | hard errors | slivers | folded | weight jumps>0.8 | influences 1/2/3/4 |", "|---|---|---|---|---|---|---|"]
    for who, r in a.items():
        for part, x in r["audit"].items():
            i = x["metrics"]["influences"]
            row = f"| {who} | {part} | {x['errors']} | {x['warn']['slivers']} | {x['warn']['folded']} | {x['weights']['jumps_over_0_8']} | {i['1']}/{i['2']}/{i['3']}/{i['4']} |"
            if b and who in b and part in b[who]["audit"]:
                y = b[who]["audit"][part]
                j = y["metrics"]["influences"]
                row = (f"| {who} | {part} | {x['errors']} → {y['errors']} | {x['warn']['slivers']} → {y['warn']['slivers']} | {x['warn']['folded']} → {y['warn']['folded']} | "
                       f"{x['weights']['jumps_over_0_8']} → {y['weights']['jumps_over_0_8']} | {i['1']}/{i['2']}/{i['3']}/{i['4']} → {j['1']}/{j['2']}/{j['3']}/{j['4']} |")
            lines.append(row)
    return "\n".join(lines)


def totals(a, b=None):
    """Each person's sums over every pose: the vertices out of each layer pair, the stretched faces of each part."""
    lines = ["| who | what | " + ("before | after | change |" if b else "sum |"), "|---|---|" + ("---|---|---|" if b else "---|")]

    def sums(m):
        out = {}
        for pose in m["poses"].values():
            for k, v in pose["layers"].items():
                out[f"poke {k}"] = out.get(f"poke {k}", 0) + v["out"]
            for k, d in pose["parts"].items():
                out[f"stretched {k}"] = out.get(f"stretched {k}", 0) + d["stretched"]
        return out
    for who in a:
        x = sums(a[who])
        y = sums(b[who]) if b and who in b else None
        for k, v in x.items():
            if not v and not (y and y.get(k)):
                continue
            if y is None:
                lines.append(f"| {who} | {k} | {v} |")
            else:
                w = y.get(k, 0)
                lines.append(f"| {who} | {k} | {v} | {w} | {100 * (w - v) / max(v, 1):+.0f} % |")
    return "\n".join(lines)


if __name__ == "__main__":
    a = load(sys.argv[1])
    b = load(sys.argv[2]) if len(sys.argv) > 2 else None
    if "totals" in sys.argv[3:]:
        print(totals(a, b))
    else:
        print("## Totals\n\n" + totals(a, b) + "\n\n## Poses\n\n" + table(a, b) + "\n\n## Parts at rest\n\n" + audit(a, b))
