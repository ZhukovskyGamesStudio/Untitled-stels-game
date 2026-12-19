"""The skin the game shows — the figure's head with the neck down into a collar, the forearms and the hands (everything else is
always under clothes) — cut out of human_body/figure.blend, its UV islands packed into the game's 2048 atlas.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_skin.py
then: python Tools/Blender/human_skin_maps.py        (the maps: the painted hair off the skin, the game's channels)

Writes human_body/skin.npz, which human.py builds the base from: points, triangles, per corner the atlas' UV and the source's,
normals (the sculpt's corner normals its own map was
baked for, and the form's), which piece each triangle is of (0 the head, 1 the left hand, 2 the right one), the weights of the figure's own rig.
Run again only after figure.blend changes.
"""
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import figure  # noqa: E402

SIZE, SOURCE_SIZE = 2048, 4096
PAD = 6                                 # pixels between two islands
EYE_PX = 320                            # the side of the eyes' own square (both eyes look the same)
FOREARM, THIN, FULL = 0.34, 0.014, 0.445      # the bare forearm's upper cut (a share of it from the elbow), how much thinner it runs there, where it is whole again
CHEST, NAPE = 1.400, 1.472                    # the neck's cut: in front, and behind (y over BACK)
BACK, WIDE = 0.052, 0.105
# the lowest neckline of the wardrobe round the neck (0° the front, ±180° the nape; metres): from a little under it down the skin
# is never seen and runs inwards as a funnel — the collars lie into the trapezius, as the mannequin's narrow neck let them
NECKLINE = ((0, 30, 60, 90, 120, 150, 180), (1.446, 1.460, 1.489, 1.536, 1.536, 1.518, 1.508))
TUCK, TUCK_OVER = 0.011, 0.028               # over that line the skin sinks by so much, from so far up, metres: the collar bones' heads and the trapezius stood through the edges of collars
NECK_Y, UNDER, STEEP, EASE = 0.018, 0.001, 0.55, 0.005      # the neck's middle (y), how far under the neckline it starts, metres in per metre down, how softly


def corner_data():
    with bpy.data.libraries.load(figure.SOURCE) as (_, to):
        to.objects = ["Body"]
    m = to.objects[0].data
    n, l = len(m.vertices), len(m.loops)
    x = np.empty(n * 3, np.float32)
    m.vertices.foreach_get("co", x)
    uv = np.empty(l * 2, np.float32)
    m.uv_layers.active.data.foreach_get("uv", uv)
    part = np.empty(n, np.int32)
    m.attributes["part"].data.foreach_get("value", part)
    normal = np.array([c.vector for c in m.corner_normals], float)
    m.calc_loop_triangles()
    tri = np.empty(len(m.loop_triangles) * 3, np.int32)
    m.loop_triangles.foreach_get("loops", tri)
    lv = np.empty(l, np.int32)
    m.loops.foreach_get("vertex_index", lv)
    tri = tri.reshape(-1, 3)
    return x.reshape(-1, 3).astype(float), lv[tri], uv.reshape(-1, 2)[tri].astype(float), normal[tri], part


def vertex_normals(x, tri):
    c = np.cross(x[tri[:, 1]] - x[tri[:, 0]], x[tri[:, 2]] - x[tri[:, 0]])
    n = np.zeros_like(x)
    for k in range(3):
        a, b = x[tri[:, (k + 1) % 3]] - x[tri[:, k]], x[tri[:, (k + 2) % 3]] - x[tri[:, k]]
        ang = np.arccos(np.clip((a * b).sum(1) / np.maximum(np.linalg.norm(a, axis=1) * np.linalg.norm(b, axis=1), 1e-12), -1, 1))
        np.add.at(n, tri[:, k], c / np.maximum(np.linalg.norm(c, axis=1, keepdims=True), 1e-12) * ang[:, None])
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def rounded(x, tri, data, w, sag=0.00055, rounds=2):
    """Edges that cut a corner of the round form (by the normals at their ends the surface would stand more than `sag` off
    them) split in the middle, the new point put on the round: the skull's and the neck's outline stop being a polygon.
    `data`: per-corner arrays, halved along; `w`: per-vertex ones."""
    for _ in range(rounds):
        n = vertex_normals(x, tri)
        e = np.sort(np.concatenate([tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]), axis=1)
        edges, inv = np.unique(e, axis=0, return_inverse=True)
        inv = inv.ravel().reshape(3, -1).T                                  # per triangle: its edges 01, 12, 20
        a, b = edges.T
        ab = x[b] - x[a]
        bulge = (-(ab * n[a]).sum(1)[:, None] * n[a] + (ab * n[b]).sum(1)[:, None] * n[b]) / 8.0
        length = np.linalg.norm(ab, axis=1)
        off = np.linalg.norm(bulge, axis=1)
        calm = (n[a] * n[b]).sum(1) > 0.60
        border = np.bincount(inv.ravel(), minlength=len(edges)) < 2
        split = (off > sag) & (off < 0.20 * length) & calm & (length > 0.004) & ~border
        new_at = np.full(len(edges), -1)
        new_at[split] = len(x) + np.arange(split.sum())
        x = np.concatenate([x, (x[a] + x[b])[split] / 2 + bulge[split]])
        w = np.concatenate([w, (w[a] + w[b])[split] / 2])
        T, D = [], [[] for _ in data]
        for t, v in enumerate(tri):
            m = new_at[inv[t]]
            mids = [(i, int(m[i])) for i in range(3) if m[i] >= 0]
            ids = list(v) + [int(k) for k in m]                              # 0 1 2 the corners, 3 4 5 the middles of 01 12 20
            if not mids:
                faces = [(0, 1, 2)]
            elif len(mids) == 3:
                faces = [(0, 3, 5), (3, 1, 4), (5, 4, 2), (3, 4, 5)]
            elif len(mids) == 1:
                i = mids[0][0]
                faces = [(i, 3 + i, (i + 2) % 3), (3 + i, (i + 1) % 3, (i + 2) % 3)]
            else:
                i = next(k for k in range(3) if m[k] < 0)                    # the whole edge i–i+1, the corner across it i+2
                p, q, r = i, (i + 1) % 3, (i + 2) % 3
                faces = [(p, q, 3 + q), (p, 3 + q, 3 + r), (3 + r, 3 + q, r)]
            for f in faces:
                T.append([ids[k] for k in f])
                for d, out in zip(data, D):
                    c = d[t]
                    out.append([c[k] if k < 3 else (c[k - 3] + c[(k - 2) % 3]) / 2 for k in f])
        tri, data = np.array(T), [np.array(d) for d in D]
        print(f"ROUNDED: {split.sum()} edges split, {len(tri)} triangles")
    return x, tri, data, w


def islands(tri, uv):
    """Which UV island each triangle is of."""
    key = np.unique(np.concatenate([tri.reshape(-1, 1), np.round(uv.reshape(-1, 2) * 1e5).astype(int)], 1), axis=0, return_inverse=True)[1].ravel().reshape(-1, 3)
    up = np.arange(key.max() + 1)

    def root(i):
        while up[i] != i:
            up[i] = up[up[i]]
            i = up[i]
        return i
    for a, b, c in key:
        ra = root(a)
        up[root(b)] = ra
        up[root(c)] = root(ra)
    r = np.array([root(i) for i in key[:, 0]])
    return np.unique(r, return_inverse=True)[1].ravel()


def mask_of(px, cell):
    """An island's triangles (pixels) as a bitmap of cells, grown by the padding."""
    lo = px.reshape(-1, 2).min(0)
    q = (px - lo + PAD) / cell
    w, h = (np.ceil(q.reshape(-1, 2).max(0) + PAD / cell)).astype(int)
    out = np.zeros((h, w), bool)
    for t in q:
        x0, y0 = np.floor(t.min(0)).astype(int)
        x1, y1 = np.ceil(t.max(0)).astype(int)
        gx, gy = np.meshgrid(np.arange(x0, x1) + 0.5, np.arange(y0, y1) + 0.5)
        d = (t[1, 0] - t[0, 0]) * (t[2, 1] - t[0, 1]) - (t[1, 1] - t[0, 1]) * (t[2, 0] - t[0, 0])
        if abs(d) < 1e-12:
            continue
        u = ((gx - t[0, 0]) * (t[2, 1] - t[0, 1]) - (gy - t[0, 1]) * (t[2, 0] - t[0, 0])) / d
        v = ((t[1, 0] - t[0, 0]) * (gy - t[0, 1]) - (t[1, 1] - t[0, 1]) * (gx - t[0, 0])) / d
        e = 0.75 / max(min(x1 - x0, y1 - y0), 1)
        out[y0:y1, x0:x1] |= (u > -e) & (v > -e) & (u + v < 1 + e)
    r = int(np.ceil(PAD / cell))
    big = out.copy()
    for dy in range(-r, r + 1):
        for dx in range(-r, r + 1):
            big |= np.roll(np.roll(out, dy, 0), dx, 1)
    return big, lo


def pack(pieces, cell=8):
    """[(island's pixels (n, 3, 2))] → [(turns by 90°, offset)]: each where its bitmap first fits, the largest first."""
    n = SIZE // cell
    sheet = np.zeros((n, n), bool)
    sheet[:EYE_PX // cell, n - EYE_PX // cell:] = True                        # (the eyes' square: the bottom right corner)
    place = [None] * len(pieces)
    for i in sorted(range(len(pieces)), key=lambda i: -np.ptp(pieces[i].reshape(-1, 2), axis=0).prod()):
        best = None
        for turn in range(4):
            px = turned(pieces[i], turn)
            bits, lo = mask_of(px, cell)
            h, w = bits.shape
            if h > n or w > n:
                continue
            F = np.fft.irfft2(np.fft.rfft2(sheet.astype(float), (2 * n, 2 * n)) * np.conj(np.fft.rfft2(bits.astype(float), (2 * n, 2 * n))), (2 * n, 2 * n))[:n - h + 1, :n - w + 1]
            free = np.argwhere(F < 0.5)
            if len(free):
                y, x = min(free, key=lambda f: (f[0] + h) ** 2 + (f[1] + w) ** 2)
                score = (y + h) ** 2 + (x + w) ** 2
                if best is None or score < best[0]:
                    best = (score, turn, np.array((x, y)) * cell + PAD - lo, bits, y, x)
        if best is None:
            return None
        _, turn, off, bits, y, x = best
        sheet[y:y + bits.shape[0], x:x + bits.shape[1]] |= bits
        place[i] = (turn, off)
    print(f"PACKED {len(pieces)} islands, {100 * sheet.mean():.0f} % of the atlas")
    return place


def turned(px, turn):
    for _ in range(turn):
        px = np.stack([-px[..., 1], px[..., 0]], -1)
    return px


def occlusion(x, n, rays=128, far=0.09):
    """How open each point is to the world round it (0 shut … 1 open), by rays over the figure's own skin."""
    bvh, _ = figure.tree()
    k = np.arange(rays) + 0.5
    r, a = np.sqrt(k / rays), np.pi * (1 + 5 ** 0.5) * k
    disc = np.stack([r * np.cos(a), r * np.sin(a), np.sqrt(1 - r * r)], 1)      # (cosine-weighted)
    out = np.ones(len(x))
    for i, (p, w) in enumerate(zip(x, n)):
        u = np.cross(w, (0.0, 0, 1) if abs(w[2]) < 0.9 else (1.0, 0, 0))
        u /= np.linalg.norm(u)
        d = disc @ np.stack([u, np.cross(w, u), w])
        shut = 0.0
        for v in d:
            hit = bvh.ray_cast(p + w * 0.0012, v, far)
            if hit[0] is not None:
                shut += 1 - hit[3] / far
        out[i] = 1 - shut / rays
    return out


def part_of(x, tri, first):
    """The points of the neck's skin (not the mouth's inside, not the arms')."""
    on = np.zeros(len(x), bool)
    on[tri[~np.isin(first, figure.MOUTH)]] = True
    return on & (np.abs(x[:, 0]) < 0.30) & (x[:, 2] < 1.56)


def funnel(x, tri, neck):
    """The neck's skin under every top's neckline drawn in to a column that narrows downwards."""
    at = x[neck]
    way = at[:, :2] - (0, NECK_Y)
    r, az = np.linalg.norm(way, axis=1), np.degrees(np.arctan2(way[:, 0], -way[:, 1]))
    line = np.interp(np.abs(az), *NECKLINE) - UNDER
    # the skin's own radius at that line, round the neck
    near = np.abs(at[:, 2] - line) < 0.012
    d = np.abs((az[:, None] - az[near][None] + 180) % 360 - 180)
    w = np.exp(-(d / 12) ** 2) + 1e-12
    own = (w * r[near]).sum(1) / w.sum(1)
    deep = np.maximum(line - at[:, 2], 0)
    most = np.maximum(own - STEEP * deep * deep / (deep + EASE), 0.45 * own)
    keep = np.where(deep > 0, np.minimum(r, most), r)
    out = x.copy()
    t = np.clip((line + TUCK_OVER - at[:, 2]) / TUCK_OVER, 0, 1)
    sunk = (TUCK * t * t * (3 - 2 * t))[:, None] * vertex_normals(x, tri)[neck]
    keep = np.maximum(keep - (sunk[:, :2] * way).sum(1) / np.maximum(r, 1e-9), 0.4 * own)
    out[neck, 2] -= sunk[:, 2]
    out[neck, :2] = (0, NECK_Y) + way * (keep / np.maximum(r, 1e-9))[:, None]
    print(f"FUNNEL {(keep < r - 1e-5).sum()} points drawn in, up to {1000 * (r - keep).max():.0f} mm")
    return out


def main():
    x, tri, uv, normal, part = corner_data()
    src = figure.source()
    j = figure.joints()
    c = x[tri].mean(1)
    E, W = j["forearm.L"], j["hand.L"]
    along = lambda p: (np.stack([np.abs(p[:, 0]), p[:, 1], p[:, 2]], 1) - E) @ (W - E) / ((W - E) @ (W - E))
    arm = (np.abs(c[:, 0]) > 0.36) & (along(c) > FOREARM)
    neck = (c[:, 2] > CHEST) & (np.abs(c[:, 0]) < WIDE + 0.5 * np.clip(c[:, 2] - 1.56, 0, 1)) & ((c[:, 1] < BACK) | (c[:, 2] > NAPE))
    p0 = part[tri[:, 0]]
    keep = (np.isin(p0, figure.SKIN) & (arm | neck)) | np.isin(p0, figure.MOUTH)
    tri, uv, normal = tri[keep], uv[keep], normal[keep]
    used, tri = np.unique(tri, return_inverse=True)
    tri = tri.reshape(-1, 3)
    x, w, part = x[used], src["w"][used], part[used]
    print(f"KEPT {len(tri)} triangles")
    geo = vertex_normals(x, tri)
    print("NORMALS differ from the form's by %.1f° on the average" % np.degrees(np.arccos(np.clip((normal * geo[tri]).sum(-1), -1, 1))).mean())
    x, tri, (uv, normal, first), w = rounded(x, tri, [uv, normal, np.repeat(part[tri[:, 0]][:, None, None], 3, 1).astype(float)], w)
    first = np.round(first[:, 0, 0]).astype(int)
    normal /= np.maximum(np.linalg.norm(normal, axis=-1, keepdims=True), 1e-9)

    whole = x.copy()
    # the forearm runs thin to its cut, inside any sleeve
    t = along(x)
    side = np.where(x[:, 0] < 0, -1.0, 1.0)[:, None] * np.array((1.0, 0, 0)) + np.array((0, 1.0, 1.0))
    q = x * side
    axis = E + t[:, None] * (W - E)
    off = q - axis
    r = np.maximum(np.linalg.norm(off, axis=1, keepdims=True), 1e-9)
    thin = THIN * np.clip((FULL - t) / (FULL - FOREARM), 0, 1) * (np.abs(x[:, 0]) > 0.36)
    x = np.where((thin > 0)[:, None], (axis + off / r * np.maximum(r - thin[:, None], 0.35 * r)) * side, x)

    x = funnel(x, tri, part_of(x, tri, first))

    form = vertex_normals(whole, tri)
    open_ = occlusion(whole, form)
    isl = islands(tri, uv)
    groups = [np.where(isl == k)[0] for k in range(isl.max() + 1)]
    px = []
    for g in groups:
        scalp = x[tri[g]].reshape(-1, 3)[:, 2].max() > 1.77
        px.append(uv[g] * SOURCE_SIZE * (2.2 if scalp else 1.0))              # (the crown's island came in a tenth of the face's density)
    out = np.zeros_like(uv)
    turn_of = np.zeros(len(tri), np.int8)
    for size in np.arange(1.0, 0.7, -0.02):                                       # (as large as it fits)
        place = pack([p * size for p in px])
        if place:
            break
    print(f"ISLANDS at {100 * size:.0f} % of the source's density")
    px = [p * size for p in px]
    for g, p, (turn, off) in zip(groups, px, place):
        out[g] = (turned(p, turn) + off) / SIZE
        turn_of[g] = turn
    assert out.min() > 0 and out.max() < 1
    mouth = np.isin(first, figure.MOUTH)
    # the mouth's inside (seen as a hair of dark between the lips) came with three sheets on one edge: each of its islands its own points
    key = np.where(mouth, isl + 1, 0)[:, None] * len(x) + tri
    back = np.unique(key)
    tri = np.searchsorted(back, key)
    x, w, open_, form = (a[back % len(x)] for a in (x, w, open_, form))
    c = x[tri].mean(1)
    piece = np.where(np.abs(c[:, 0]) > 0.30, np.where(c[:, 0] > 0, 1, 2), 0).astype(np.int8)
    np.savez_compressed(os.path.join(figure.DIR, "skin.npz"), x=x.astype(np.float32), tri=tri.astype(np.int32), uv=out.astype(np.float32), source_uv=uv.astype(np.float32),
                        normal=normal.astype(np.float32), piece=piece, turn=turn_of, open=open_.astype(np.float32), island=isl.astype(np.int16), mouth=mouth, form=form.astype(np.float32), w=w.astype(np.float32), bones=np.array(src["names"]))
    for k, name in enumerate(("head", "hand.L", "hand.R")):
        print(f"PIECE {name}: {(piece == k).sum()} triangles")


if __name__ == "__main__":
    main()
