"""Lays out the look-dev turntable's pictures (Stealth.EditorTools.LookDev → Logs/lookdev/<piece>__<light>_<turn>[_tag].png).

    python Tools/Art/lookdev_sheet.py                 # every piece: a sheet each (two lights × the turns) and an overview
    python Tools/Art/lookdev_sheet.py --tag ours      # the run made with TAG=ours
    python Tools/Art/lookdev_sheet.py --compare a b   # two runs side by side, piece by piece (first turn, both lights)
    python Tools/Art/lookdev_sheet.py --stats [--tag t] # the surfaces' numbers from a VIEWS=1 run: a table, and a sheet of the views

Writes Logs/lookdev/sheets/<piece>[_tag].jpg, overview[_tag].jpg, compare_<a>_<b>.jpg. Needs Pillow."""
import argparse
import glob
import os
import re

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, "Logs", "lookdev")
OUT = os.path.join(SRC, "sheets")
LIGHTS = ["studio", "lamp"]
LABEL = 34


def font(size=20):
    for name in ("arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def pictures(tag):
    """{piece: {light: {turn: path}}} of one run (tag '' — the untagged one)."""
    found = {}
    pattern = re.compile(r"^(?P<piece>.+)__(?P<light>[a-z]+)_(?P<turn>\d+)(?:_(?P<tag>.+))?\.png$")
    for path in glob.glob(os.path.join(SRC, "*.png")):
        m = pattern.match(os.path.basename(path))
        if not m or (m.group("tag") or "") != tag:
            continue
        found.setdefault(m.group("piece"), {}).setdefault(m.group("light"), {})[int(m.group("turn"))] = path
    return found


def grid(rows, title, cell_max=None):
    """rows: [(label, [paths])] → an image, a label over every row."""
    cell = Image.open(rows[0][1][0]).size
    if cell_max and cell[0] > cell_max:  # (an overview of many pieces: smaller cells; a piece's own sheet keeps its pictures whole)
        cell = (cell_max, round(cell[1] * cell_max / cell[0]))
    cols = max(len(paths) for _, paths in rows)
    sheet = Image.new("RGB", (cols * cell[0], LABEL + len(rows) * (cell[1] + LABEL)), (18, 18, 18))
    draw = ImageDraw.Draw(sheet)
    draw.text((10, 6), title, fill=(255, 255, 255), font=font(22))
    for r, (label, paths) in enumerate(rows):
        y = LABEL + r * (cell[1] + LABEL)
        draw.text((10, y + 6), label, fill=(210, 210, 210), font=font(18))
        for c, path in enumerate(paths):
            sheet.paste(Image.open(path).convert("RGB").resize(cell), (c * cell[0], y + LABEL))
    return sheet


def save(sheet, name):
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name)
    sheet.save(path, quality=90)
    print(path, sheet.size)


VIEWS = ["albedo", "smooth", "metal", "shade"]


def stats(tag):
    """The numbers of a VIEWS=1 run, piece by piece, over the piece's own pixels (the background is magenta) and all its
    turns: how bright its colour is (sRGB, 0-255) and how much of it is darker than 30; its smoothness and how far that
    spreads (the standard deviation: 0 is one gloss all over); how much of it is neither metal nor not; its baked
    shadowing. Pieces of URP/Lit materials have no views (they come out lit): not judged here."""
    import numpy as np
    found = pictures(tag)
    lin = lambda a: np.where(a <= 0.04045, a / 12.92, ((a + 0.055) / 1.055) ** 2.4)
    rows = []
    print(f"{'piece':16s} {'colour':>7s} {'<30':>6s} {'smooth':>7s} {'spread':>7s} {'metal':>6s} {'between':>8s} {'shade':>6s}")
    for piece in sorted(found):
        if not all(v in found[piece] for v in VIEWS):
            continue
        acc = {v: [] for v in VIEWS}
        for turn in sorted(found[piece]["albedo"]):
            imgs = {v: np.asarray(Image.open(found[piece][v][turn]).convert("RGB"), float) / 255 for v in VIEWS}
            a = imgs["albedo"]
            own = ~((a[..., 0] > 0.9) & (a[..., 1] < 0.1) & (a[..., 2] > 0.9))
            # (two pixels in from the outline: an edge pixel may still be part background; and where a scalar view is
            # not grey the surface is not Stealth/Surface — a URP/Lit part came out lit)
            for _ in range(2):
                own[1:-1, 1:-1] &= own[:-2, 1:-1] & own[2:, 1:-1] & own[1:-1, :-2] & own[1:-1, 2:]
            own[0, :] = own[-1, :] = own[:, 0] = own[:, -1] = False
            sm = imgs["smooth"]
            own &= (np.abs(sm[..., 0] - sm[..., 1]) < 0.02) & (np.abs(sm[..., 1] - sm[..., 2]) < 0.02)
            if own.sum() == 0:
                continue
            l = lin(a)
            bright = (0.2126 * l[..., 0] + 0.7152 * l[..., 1] + 0.0722 * l[..., 2])[own]
            acc["albedo"].append(np.where(bright <= 0.0031308, bright * 12.92, 1.055 * bright ** (1 / 2.4) - 0.055) * 255)
            for v in VIEWS[1:]:
                acc[v].append(lin(imgs[v][..., 1])[own])
        if not acc["albedo"]:
            continue
        c, sm, me, sh = (np.concatenate(acc[v]) for v in VIEWS)
        print(f"{piece:16s} {c.mean():7.0f} {(c < 30).mean() * 100:5.1f}% {sm.mean():7.2f} {sm.std():7.3f} {me.mean():6.2f} {((me > 0.1) & (me < 0.9)).mean() * 100:7.1f}% {sh.mean():6.2f}")
        rows.append((piece, [found[piece][v][0] for v in VIEWS]))
    if rows:
        suffix = "_" + tag if tag else ""
        save(grid([(f"{p}: colour · smoothness · metal · baked shadowing", paths) for p, paths in rows], f"what the surfaces are{' (' + tag + ')' if tag else ''}", cell_max=768), f"views{suffix}.jpg")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--tag", default="")
    parser.add_argument("--compare", nargs=2, metavar=("A", "B"))
    parser.add_argument("--stats", action="store_true")
    args = parser.parse_args()
    if args.stats:
        stats(args.tag)
        return
    if args.compare:
        a, b = (pictures("" if t == "-" else t) for t in args.compare)
        rows = []
        for piece in sorted(set(a) & set(b)):
            for light in LIGHTS:
                if light in a[piece] and light in b[piece]:
                    rows.append((f"{piece} · {light}:  {args.compare[0]}  |  {args.compare[1]}", [a[piece][light][0], b[piece][light][0]]))
        if not rows:
            raise SystemExit("nothing in common between the two runs")
        save(grid(rows, f"{args.compare[0]} against {args.compare[1]}", cell_max=768), f"compare_{args.compare[0]}_{args.compare[1]}.jpg")
        return
    found = pictures(args.tag)
    if not found:
        raise SystemExit(f"no pictures{' tagged ' + args.tag if args.tag else ''} in {SRC}")
    suffix = "_" + args.tag if args.tag else ""
    for piece, lights in sorted(found.items()):
        rows = [(light, [lights[light][t] for t in sorted(lights[light])]) for light in LIGHTS if light in lights]
        save(grid(rows, piece + (f" ({args.tag})" if args.tag else "")), f"{piece}{suffix}.jpg")
    # the overview: every piece's first turn in both lights, pieces in rows of six
    pieces = sorted(found)
    for light in LIGHTS:
        have = [p for p in pieces if light in found[p]]
        rows = [(", ".join(have[i:i + 6]), [found[p][light][0] for p in have[i:i + 6]]) for i in range(0, len(have), 6)]
        if rows:
            save(grid(rows, f"{light}{' (' + args.tag + ')' if args.tag else ''}", cell_max=512), f"overview_{light}{suffix}.jpg")


if __name__ == "__main__":
    main()
