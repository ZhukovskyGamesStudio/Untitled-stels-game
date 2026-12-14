"""The hand's speed over a filmed reach (Tools/human_reach.sh FILM=1): one picture per place from the [ReachFilm] lines
of the log — the speed (m/s) and the distance to the place (m) over time, a bell and a fall to zero is a person's reach."""
import collections
import re
import sys

from PIL import Image, ImageDraw

log, out = sys.argv[1], sys.argv[2]
runs = collections.defaultdict(list)
for line in open(log, encoding="utf-8", errors="ignore"):
    m = re.match(r"\[ReachFilm\] (\S+) (\S+) ([\d.,]+) ([\d.,]+) ([\d.,]+)", line)
    if m:
        who, place, t, v, d = m.groups()
        runs[f"{who}_{place}"].append(tuple(float(x.replace(",", ".")) for x in (t, v, d)))
W, H, PAD = 640, 300, 40
for name, rows in runs.items():
    im = Image.new("RGB", (W, H), (28, 28, 32))
    g = ImageDraw.Draw(im)
    tmax = max(r[0] for r in rows) or 1
    vmax = max(max(r[1] for r in rows), 0.5)
    dmax = max(max(r[2] for r in rows), 0.1)
    x = lambda t: PAD + (W - 2 * PAD) * t / tmax
    y = lambda v, top: H - PAD - (H - 2 * PAD) * v / top
    g.line([(PAD, H - PAD), (W - PAD, H - PAD)], fill=(90, 90, 90))
    g.line([(x(r[0]), y(r[2], dmax)) for r in rows], fill=(120, 170, 230), width=2)
    g.line([(x(r[0]), y(r[1], vmax)) for r in rows], fill=(240, 200, 110), width=2)
    g.text((PAD, 8), f"{name}: speed (yellow, peak {vmax:.2f} m/s), distance to the place (blue, from {dmax:.2f} m); {tmax:.1f} s", fill=(220, 220, 220))
    im.save(f"{out}/{name}_speed.png")
print(f"speed plots: {len(runs)}")
