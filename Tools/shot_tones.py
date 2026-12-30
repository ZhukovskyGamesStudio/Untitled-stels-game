#!/usr/bin/env python3
"""Where a set of screenshots sits in tone and colour: a stand-in for the waveform and vectorscope URP does not have.

    python Tools/shot_tones.py Builds/shots/kindrooms            # writes Builds/shots/kindrooms/tones.txt, prints one line
    python Tools/shot_tones.py Builds/shots/a Builds/shots/b     # one table and one line a folder
    python Tools/shot_tones.py --hud 0 --print Logs/pictures     # the whole frame; the table to the screen as well

`Tools/dev.sh run <scenario>` calls it on the scenario's shots. What it reports, per picture and over the set (medians):

    tone      the picture's median, 10th, 90th and 99th percentile, as sRGB code values of the luminance (0-255)
    <15  <6   share of the picture darker than code 15 (shadow detail most screens still show) and code 6 (most do not)
    >235      share near white
    neutral   share of the pixels above code 25 with almost no colour (saturation under 8 %): a picture with none has
              no white to judge by
    hue       the 30-degree hue sector that holds most of the colour (saturation-weighted, pixels above code 25), its
              share, and the share of the next one: one sector with most of the colour is a picture of one hue

The bottom fifth of each frame is left out by default (the HUD lives there): --hud 0 measures the whole frame.
Needs Pillow and numpy; without them it says so and exits quietly (a run does not fail for it).
"""
import argparse
import glob
import os
import sys

SECTORS = ["red", "orange", "yellow", "lime", "green", "spring", "cyan", "azure", "blue", "violet", "magenta", "rose"]
KEYS = ["p50", "p10", "p90", "p99", "under15", "under6", "over235", "neutral", "hue1", "hue2"]


def measure(path, hud, np, Image):
    im = Image.open(path).convert("RGB")
    im.thumbnail((640, 640), Image.BILINEAR)
    px = np.asarray(im).astype(np.float64)
    if hud > 0:
        px = px[: max(1, int(round(px.shape[0] * (1.0 - hud))))]
    lin = np.where(px <= 10.31475, px / 255.0 / 12.92, ((px / 255.0 + 0.055) / 1.055) ** 2.4)
    y = 0.2126 * lin[..., 0] + 0.7152 * lin[..., 1] + 0.0722 * lin[..., 2]
    code = np.where(y <= 0.0031308, 12.92 * y, 1.055 * np.maximum(y, 1e-9) ** (1 / 2.4) - 0.055) * 255.0
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    mx, mn = px.max(axis=2), px.min(axis=2)
    d = mx - mn
    sat = np.where(mx > 0, d / np.maximum(mx, 1.0), 0.0)
    safe = np.maximum(d, 1.0)
    hue = np.where(mx == r, ((g - b) / safe) % 6.0, np.where(mx == g, (b - r) / safe + 2.0, (r - g) / safe + 4.0)) * 60.0
    hue = (hue + 15.0) % 360.0  # sectors centred on red (0), orange (30), yellow (60)...
    coloured = (code > 25.0) & (sat > 0.08)
    hist = np.histogram(hue[coloured], bins=12, range=(0.0, 360.0), weights=sat[coloured])[0]
    total = hist.sum()
    order = np.argsort(hist)[::-1]
    return {
        "p50": float(np.percentile(code, 50)), "p10": float(np.percentile(code, 10)),
        "p90": float(np.percentile(code, 90)), "p99": float(np.percentile(code, 99)),
        "under15": float((code < 15).mean() * 100), "under6": float((code < 6).mean() * 100),
        "over235": float((code > 235).mean() * 100),
        "neutral": float((sat[code > 25.0] < 0.08).mean() * 100) if (code > 25.0).any() else 0.0,
        "hue1": float(hist[order[0]] / total * 100) if total > 0 else 0.0,
        "hue2": float(hist[order[1]] / total * 100) if total > 0 else 0.0,
        "sector": SECTORS[int(order[0])] if total > 0 else "-",
        "hist": hist,
    }


def report(folder, hud, np, Image):
    files = sorted(f for f in glob.glob(os.path.join(folder, "*.png")))
    if not files:
        return None, None
    rows = [(os.path.basename(f), measure(f, hud, np, Image)) for f in files]
    med = {k: float(np.median([m[k] for _, m in rows])) for k in KEYS}
    hist = np.sum([m["hist"] for _, m in rows], axis=0)  # (raw sums: a picture without colour does not dilute the set's shares)
    if hist.sum() > 0:
        hist = hist / hist.sum()
    order = np.argsort(hist)[::-1]
    main = f"{SECTORS[int(order[0])]} holds {hist[int(order[0])] * 100:.0f}% of the colour" if hist.sum() > 0 else "no colour"
    head = f"{'picture':<64} {'tone':>5} {'p10':>4} {'p90':>4} {'p99':>4} {'<15':>6} {'<6':>6} {'>235':>6} {'neutral':>8}  hue"
    lines = [f"{os.path.basename(os.path.normpath(folder))}: {len(rows)} pictures, the bottom {hud:.0%} left out" if hud > 0
             else f"{os.path.basename(os.path.normpath(folder))}: {len(rows)} pictures, whole frames", head]
    for name, m in rows:
        lines.append(f"{name[:64]:<64} {m['p50']:5.0f} {m['p10']:4.0f} {m['p90']:4.0f} {m['p99']:4.0f} {m['under15']:5.1f}% {m['under6']:5.1f}% "
                     f"{m['over235']:5.1f}% {m['neutral']:7.1f}%  {m['sector']} {m['hue1']:.0f}% (next {m['hue2']:.0f}%)")
    lines.append(f"{'median of the set':<64} {med['p50']:5.0f} {med['p10']:4.0f} {med['p90']:4.0f} {med['p99']:4.0f} {med['under15']:5.1f}% "
                 f"{med['under6']:5.1f}% {med['over235']:5.1f}% {med['neutral']:7.1f}%")
    lines.append("colour by hue sector over the set: " + ", ".join(f"{SECTORS[int(i)]} {hist[int(i)] * 100:.0f}%" for i in order[:4]))
    one = (f"tones: median code {med['p50']:.0f} (99th {med['p99']:.0f}), under code 15 {med['under15']:.1f}%, under 6 {med['under6']:.1f}%, "
           f"neutral {med['neutral']:.1f}%, {main}")
    return lines, one


def main():
    ap = argparse.ArgumentParser(description="Tone and hue measure of screenshot sets")
    ap.add_argument("folders", nargs="+")
    ap.add_argument("--hud", type=float, default=0.2, help="share of the frame's bottom left out (the HUD), 0-0.9; default 0.2")
    ap.add_argument("--print", action="store_true", dest="show", help="print the table as well as the summary line")
    ap.add_argument("--no-file", action="store_true", help="do not write tones.txt into the folder")
    args = ap.parse_args()
    try:
        import numpy as np
        from PIL import Image
    except ImportError as e:
        print(f"tones: not measured ({e}; pip install pillow numpy)")
        return 0
    hud = min(max(args.hud, 0.0), 0.9)
    for folder in args.folders:
        lines, one = report(folder, hud, np, Image)
        if lines is None:
            continue
        if not args.no_file:
            with open(os.path.join(folder, "tones.txt"), "w", encoding="utf-8") as f:
                f.write("\n".join(lines) + "\n")
        if args.show:
            print("\n".join(lines))
        print(one)
    return 0


if __name__ == "__main__":
    sys.exit(main())
