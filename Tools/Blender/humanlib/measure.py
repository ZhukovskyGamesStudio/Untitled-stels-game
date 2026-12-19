"""What the humans' stand measures, and nothing about whose mesh it is: surfaces as arrays in, numbers out.

Every function here has a synthetic test with a known answer (Tools/Blender/human_diag_test.py): a number of this file
that has no such test is not to be used for a decision. Lengths in metres in, millimetres (and mm²) out.

  Surface          a triangle mesh with its search tree, normals and neighbours
  samples / place  points spread over faces by area, the same points on any pose of the mesh
  cover            each point against the layer(s) over it: covered, exposed, penetrating, no_surface_nearby, unknown
  seen             whether any eye outside could see a point at all
  coverage         the areas of those states, the depths, the defect clusters
  crossings        pairs of triangles that cut each other, the line of the cut, how deep
  ankle_fit        a trouser leg over a shoe: overlap, radial gap, open air, round the shin by angle
  deformation      edges, triangles and connected areas against the rest shape
  weight_stats     influences, sums, sides, jumps between neighbours
  clusters         connected groups of faces
"""
import math

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

MM, MM2 = 1e3, 1e6

REACH = 0.06            # a layer farther than this from a point is not "over" it
POKE = 0.0015           # an inner layer this far out of the outer one shows through it
SHALLOW = 0.0005        # … and from here on it is written down, before it shows
SHEET = 0.012           # a wall entered and left within this is one sheet of cloth (a collar's leaf, a vest's shell), not a limb
TOUCH = 1e-5            # on the surface itself

COVERED, EXPOSED, PENETRATING, NOTHING_NEAR, UNKNOWN = range(5)
STATES = ("covered", "exposed", "penetrating", "no_surface_nearby", "unknown")
REASONS = ("the outer layer lies over it", "a sheet of the outer layer lies over it", "on the outer surface",
           "inside the closed outer layer, its wall out of reach along the normal",
           "the outer layer is near but not over it", "stands out of the outer layer",
           "no outer surface within reach", "its own normal is turned over", "nearest to an open rim: no side to tell",
           "nearest to faces wound against each other")


# --------------------------------------------------------------------------- surfaces

def unit(v):
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-20)


def face_normals(co, tris):
    """(areas, unit normals) of triangles."""
    n = np.cross(co[tris[:, 1]] - co[tris[:, 0]], co[tris[:, 2]] - co[tris[:, 0]])
    return 0.5 * np.linalg.norm(n, axis=1), unit(n)


class Links:
    """What a mesh's triangles share, whatever the pose: edges, the two faces of each, open and badly wound ones."""

    def __init__(self, tris, count):
        self.tris, self.count = np.asarray(tris, int).reshape(-1, 3), count
        t = self.tris
        he = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
        face = np.tile(np.arange(len(t)), 3)
        key = np.sort(he, 1)
        self.edges, inv, n = np.unique(key, axis=0, return_inverse=True, return_counts=True) if len(t) else (np.zeros((0, 2), int), np.zeros(0, int), np.zeros(0, int))
        inv = inv.ravel()
        self.face_edges = inv.reshape(3, -1).T                         # (edge of corner k to k+1)
        self.uses = n
        order = np.argsort(inv, kind="stable")
        start = np.concatenate([[0], np.cumsum(n)])[:-1] if len(n) else np.zeros(0, int)
        self.edge_faces = np.full((len(self.edges), 2), -1)
        if len(n):
            self.edge_faces[:, 0] = face[order[start]]
            two = n > 1
            self.edge_faces[two, 1] = face[order[start[two] + 1]]
        fwd = (he[:, 0] == key[:, 0]).astype(int)
        ahead = np.bincount(inv, weights=fwd, minlength=len(n)) if len(n) else np.zeros(0)
        self.rim = n == 1
        self.wound = (n == 2) & (ahead != 1)                           # (two faces running the edge the same way: one is turned over)
        self.closed = bool(len(n)) and bool((n == 2).all())
        self.rim_vert = np.zeros(count, bool)
        self.rim_vert[self.edges[self.rim].ravel()] = True
        self.wound_face = np.zeros(len(t), bool)
        bad = self.edge_faces[self.wound]
        self.wound_face[bad[bad >= 0]] = True

    def neighbours(self):
        """[(face, face)] of faces that share an edge."""
        return self.edge_faces[(self.edge_faces[:, 1] >= 0)]


class Surface:
    def __init__(self, co, tris, links=None):
        self.co = np.asarray(co, float)
        self.tris = np.asarray(tris, int).reshape(-1, 3)
        self.links = links or Links(self.tris, len(self.co))
        self.area, self.n = face_normals(self.co, self.tris)
        self._bvh = self._vn = self._en = None

    @property
    def bvh(self):
        if self._bvh is None:
            self._bvh = BVHTree.FromPolygons(self.co.tolist(), self.tris.tolist(), all_triangles=True)
        return self._bvh

    @property
    def vert_normals(self):
        """By the faces' angles at the vertex (with them a nearest point's side is told right at a corner too)."""
        if self._vn is None:
            out = np.zeros_like(self.co)
            for k in range(3):
                a = self.co[self.tris[:, k]]
                u, v = unit(self.co[self.tris[:, (k + 1) % 3]] - a), unit(self.co[self.tris[:, (k + 2) % 3]] - a)
                ang = np.arccos(np.clip((u * v).sum(1), -1, 1))
                np.add.at(out, self.tris[:, k], self.n * ang[:, None])
            self._vn = unit(out)
        return self._vn

    @property
    def edge_normals(self):
        if self._en is None:
            ef = self.links.edge_faces
            n = self.n[ef[:, 0]].copy()
            two = ef[:, 1] >= 0
            n[two] += self.n[ef[two, 1]]
            self._en = unit(n)
        return self._en

    def side(self, p, loc, face):
        """(signed distance of p from the surface at its nearest point `loc` on `face`, 0 known | 8 rim | 9 wound):
        the side by the normal of what the nearest point is on — a face, an edge or a corner."""
        a, b, c = self.co[self.tris[face]]
        v0, v1, v2 = b - a, c - a, loc - a
        d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
        den = d00 * d11 - d01 * d01
        if den < 1e-24:
            return 0.0, 9
        v = (d11 * d20 - d01 * d21) / den
        w = (d00 * d21 - d01 * d20) / den
        bar = (1 - v - w, v, w)
        low = [k for k in range(3) if bar[k] < 1e-4]
        n, why = self.n[face], 0
        if len(low) == 2:
            k = ({0, 1, 2} - set(low)).pop()
            i = self.tris[face, k]
            n = self.vert_normals[i]
            why = 8 if self.links.rim_vert[i] else 0
        elif len(low) == 1:
            e = self.links.face_edges[face, (low[0] + 1) % 3]
            n = self.edge_normals[e]
            why = 8 if self.links.rim[e] else 0
        if self.links.wound_face[face]:
            why = 9
        d = p - loc
        ln = math.sqrt(d @ d)
        return math.copysign(ln, d @ n), why


def merged(surfaces):
    """Several surfaces as one (all that can lie over a layer)."""
    surfaces = list(surfaces)
    if len(surfaces) == 1:
        return surfaces[0]
    at, cos, tris = 0, [], []
    for s in surfaces:
        cos.append(s.co)
        tris.append(s.tris + at)
        at += len(s.co)
    return Surface(np.concatenate(cos), np.concatenate(tris))


# --------------------------------------------------------------------------- samples

class Samples:
    """Points spread over a mesh's faces by area — each face's middle, then more by a low-discrepancy sequence, every
    one standing for its share of the face — and the faces' corners (no area of their own: they find the deepest)."""

    def __init__(self, co, tris, faces=None, per_mm2=1 / 30.0):
        tris = np.asarray(tris, int)
        faces = np.arange(len(tris)) if faces is None else np.asarray(faces, int)
        area, _ = face_normals(np.asarray(co, float), tris[faces]) if len(faces) else (np.zeros(0), None)
        n = np.maximum(1, np.ceil(area * MM2 * per_mm2)).astype(int)
        self.face = np.repeat(faces, n)
        self.area = np.repeat(area / n, n) * MM2
        first = np.concatenate([[0], np.cumsum(n)])[:-1].astype(int) if len(n) else np.zeros(0, int)
        k = np.arange(len(self.face)) - np.repeat(first, n)
        # (R2: the plane's golden ratio; folded into the triangle, the same for every run)
        u, v = (0.5 + k * 0.7548776662466927) % 1, (0.5 + k * 0.5698402909980532) % 1
        over = u + v > 1
        u, v = np.where(over, 1 - u, u), np.where(over, 1 - v, v)
        u, v = np.where(k == 0, 1 / 3, u), np.where(k == 0, 1 / 3, v)
        self.bary = np.stack([1 - u - v, u, v], 1)
        # the corners, one each
        corner = tris[faces].ravel()
        _, at = np.unique(corner, return_index=True)
        self.face = np.concatenate([self.face, np.repeat(faces, 3)[at]])
        self.area = np.concatenate([self.area, np.zeros(len(at))])
        self.bary = np.concatenate([self.bary, np.eye(3)[np.tile(np.arange(3), len(faces))[at]]]) if len(at) else self.bary
        self.tris = tris

    def __len__(self):
        return len(self.face)

    def keep(self, mask):
        out = object.__new__(Samples)
        out.face, out.area, out.bary, out.tris = self.face[mask], self.area[mask], self.bary[mask], self.tris
        return out

    def place(self, surface):
        """(points, outward normals, whether the normal can be trusted) on a pose of the mesh."""
        t = surface.tris[self.face]
        p = (surface.co[t] * self.bary[:, :, None]).sum(1)
        n = unit((surface.vert_normals[t] * self.bary[:, :, None]).sum(1))
        # (a face turned over against its own corners' normals tells no outside)
        return p, n, (n * surface.n[self.face]).sum(1) > 0.0


# --------------------------------------------------------------------------- coverage

def cover(points, normals, trusted, outer, reach=REACH):
    """Each point of an inner layer against the layer(s) over it.

    Covered is only what something is seen over: along the point's normal, within `reach`, the outer layer's wall met
    from inside (or a thin sheet, both its walls). No wall there is never "covered": the point then stands out of the
    layer (penetrating: the layer is behind it), beside it (exposed), or has no outer surface within reach at all
    (no_surface_nearby — as open to the eye as exposed). Returns {state, reason: codes of STATES / REASONS,
    distance: metres to the nearest outer surface (whatever the reach), signed: the same with its side, + outside,
    gap: metres along the normal to the cover (nan without one), near: the nearest points}."""
    n = len(points)
    state, reason = np.full(n, UNKNOWN, np.int8), np.zeros(n, np.int8)
    distance, signed, gap = np.full(n, np.inf), np.full(n, np.nan), np.full(n, np.nan)
    near = np.full((n, 3), np.nan)
    bvh, fn, closed = outer.bvh, outer.n, outer.links.closed
    for i in range(n):
        p, way = points[i], normals[i]
        vp, vw = Vector(p), Vector(way)
        loc, _, face, dist = bvh.find_nearest(vp)
        if loc is None:                                                # (an empty outer layer)
            state[i], reason[i] = NOTHING_NEAR, 6
            continue
        loc = np.array(loc)
        near[i], distance[i] = loc, dist
        signed[i], why = outer.side(p, loc, face)
        if not trusted[i]:
            reason[i] = 7
            continue
        if dist > reach:
            state[i], reason[i] = NOTHING_NEAR, 6
            continue
        if dist <= TOUCH:
            state[i], reason[i], gap[i] = COVERED, 2, 0.0
            continue
        hit, _, f, d = bvh.ray_cast(vp, vw, reach)
        if hit is not None:
            if fn[f] @ way > 0:
                state[i], reason[i], gap[i] = COVERED, 0, d
                continue
            # met from outside: a thin sheet covers (left again at once), another limb's garment does not
            hit2, _, f2, d2 = bvh.ray_cast(hit + vw * 1e-5, vw, SHEET)
            if hit2 is not None and fn[f2] @ way > 0:
                state[i], reason[i], gap[i] = COVERED, 1, d
                continue
        behind = (p - loc) @ way / dist                                # 1: the nearest wall is straight behind the point
        if why and (why == 9 or behind > 0.5):
            reason[i] = why
        elif signed[i] < 0 and closed:
            state[i], reason[i] = COVERED, 3
        elif signed[i] > 0 and behind > 0.5:
            state[i], reason[i] = PENETRATING, 5
        else:
            state[i], reason[i] = EXPOSED, 4
    return dict(state=state, reason=reason, distance=distance, signed=signed, gap=gap, near=near)


def open_to_eye(c, poke=POKE):
    """Which points the outer layer leaves bare: beside it, without it, or out of it by more than `poke`."""
    s = c["state"]
    return (s == EXPOSED) | (s == NOTHING_NEAR) | ((s == PENETRATING) & (c["distance"] > poke))


def seen(points, normals, occluders, off=90.0, ways=64, far=3.0):
    """Which points an eye somewhere outside could see: any of `ways` directions within `off` degrees of the normal leaves
    past every one of `occluders` (surfaces). An end cap inside a garment has nothing over it along its normal
    and is seen from nowhere."""
    k = np.arange(ways) + 0.5
    z, t = 1 - k / ways * (1 - math.cos(math.radians(off))), np.pi * (1 + 5 ** 0.5) * k
    r = np.sqrt(1 - z * z)
    out = np.zeros(len(points), bool)
    for i, (p, n) in enumerate(zip(points, normals)):
        x = unit(np.cross(n, (1.0, 0.0, 0.0) if abs(n[0]) < 0.9 else (0.0, 1.0, 0.0)))
        y = np.cross(n, x)
        at = Vector(p + n * 1e-4)
        for d in (r * np.cos(t))[:, None] * x + (r * np.sin(t))[:, None] * y + z[:, None] * n:
            if all(s.bvh.ray_cast(at, Vector(d), far)[0] is None for s in occluders):
                out[i] = True
                break
    return out


def coverage(samples, c, links, shut=None):
    """The numbers of a layer under another: `samples` (those that ought to be covered), `c` their cover(); `shut`: which
    of them no eye can reach (`seen`) — bare inside the clothes: an area of its own, neither covered nor exposed."""
    state, area, dist = c["state"], samples.area, c["distance"]
    bare = open_to_eye(c)
    unseen = bare & shut if shut is not None else np.zeros(len(bare), bool)
    bare = bare & ~unseen
    poke = state == PENETRATING
    known = np.isfinite(dist)
    total = float(area.sum())
    a = lambda m: round(float(area[m].sum()), 1)
    mm = lambda x: round(float(x) * MM, 2)
    out = dict(domain_area_mm2=round(total, 1), samples=int(len(samples)),
               covered_area_mm2=a((state == COVERED) | (poke & ~bare & ~unseen)), exposed_area_mm2=a(bare), unseen_area_mm2=a(unseen),
               exposed_area_percent=round(100 * float(area[bare].sum()) / max(total, 1e-9), 3),
               penetrating_area_mm2=a(poke & bare), shallow_area_mm2=a(poke & (dist > SHALLOW) & ~bare & ~unseen),
               no_surface_area_mm2=a((state == NOTHING_NEAR) & bare), unknown_area_mm2=a(state == UNKNOWN),
               max_exposure_mm=mm(dist[bare & known].max()) if (bare & known).any() else 0.0,
               p95_exposure_mm=mm(np.percentile(dist[bare & known], 95)) if (bare & known).any() else 0.0,
               max_penetration_mm=mm(dist[poke].max()) if poke.any() else 0.0)
    groups = clusters(np.unique(samples.face[bare]), links)
    rows = []
    for faces in groups:
        m = bare & np.isin(samples.face, faces)
        deep = np.nonzero(m)[0][np.argmax(np.where(known[m], dist[m], 0))]
        rows.append(dict(faces=faces, area_mm2=float(area[m].sum()), samples=np.nonzero(m)[0], deepest=int(deep),
                         max_depth_mm=float(dist[m & poke].max() * MM) if (m & poke).any() else 0.0,
                         max_distance_mm=float(dist[m & known].max() * MM) if (m & known).any() else 0.0,
                         penetrating_share=float(area[m & poke].sum() / max(area[m].sum(), 1e-9))))
    rows.sort(key=lambda r: -r["area_mm2"])
    out["clusters"] = len(rows)
    out["largest_cluster_mm2"] = round(rows[0]["area_mm2"], 1) if rows else 0.0
    return out, rows


def islands(uncovered, links, most_mm2, area):
    """Uncovered faces shut in by covered ones (a hole in the layer over them at rest), not an end that is meant open:
    connected groups smaller than `most_mm2`, with no open rim of their own mesh."""
    out = []
    for faces in clusters(uncovered, links):
        if area[faces].sum() * MM2 < most_mm2:
            out.append(faces)
    return np.concatenate(out) if out else np.zeros(0, int)


# --------------------------------------------------------------------------- connected groups

def clusters(faces, links):
    """Faces grouped by shared edges: [face indices]."""
    faces = np.asarray(faces, int)
    if not len(faces):
        return []
    mine = np.zeros(len(links.tris), bool)
    mine[faces] = True
    nb = links.neighbours()
    nb = nb[mine[nb].all(1)]
    root = {int(f): int(f) for f in faces}

    def find(i):
        while root[i] != i:
            root[i] = root[root[i]]
            i = root[i]
        return i
    for a, b in nb.tolist():
        a, b = find(a), find(b)
        if a != b:
            root[max(a, b)] = min(a, b)
    out = {}
    for f in root:
        out.setdefault(find(f), []).append(f)
    return [np.array(sorted(v)) for v in out.values()]


# --------------------------------------------------------------------------- triangles that cut each other

def _edge_hits(p, q, tri):
    """Where segments p→q cross triangles (n, 3, 3): (hit mask, points)."""
    e1, e2 = tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]
    d = q - p
    h = np.cross(d, e2)
    a = (e1 * h).sum(1)
    scale = np.linalg.norm(np.cross(e1, e2), axis=1) * np.linalg.norm(d, axis=1)
    ok = np.abs(a) > 1e-9 * np.maximum(scale, 1e-30)
    f = np.where(ok, 1 / np.where(ok, a, 1), 0)
    s = p - tri[:, 0]
    u = f * (s * h).sum(1)
    w = np.cross(s, e1)
    v = f * (d * w).sum(1)
    t = f * (e2 * w).sum(1)
    e = 1e-9
    return ok & (u >= -e) & (v >= -e) & (u + v <= 1 + e) & (t >= -e) & (t <= 1 + e), p + d * t[:, None]


def crossings(a, b=None, skip=None):
    """Pairs of triangles of two surfaces (or of one with itself, its neighbours left out) that cut each other:
    dict(pairs (n, 2), points (n, 2, 3) the ends of each cut, length_mm, depth_mm — how far the less deep of the two
    reaches through the other's plane). `skip`: pairs (as a set) not to count (a fold already there at rest)."""
    own = b is None
    b = a if own else b
    cand = np.array(a.bvh.overlap(b.bvh), int).reshape(-1, 2)
    if own and len(cand):
        cand = cand[cand[:, 0] < cand[:, 1]]
        ta, tb = a.tris[cand[:, 0]], a.tris[cand[:, 1]]
        cand = cand[~(ta[:, :, None] == tb[:, None, :]).any((1, 2))]
    if skip and len(cand):
        cand = np.array([c for c in map(tuple, cand.tolist()) if c not in skip], int).reshape(-1, 2)
    empty = dict(pairs=np.zeros((0, 2), int), points=np.zeros((0, 2, 3)), length_mm=np.zeros(0), depth_mm=np.zeros(0))
    if not len(cand):
        return empty
    A, B = a.co[a.tris[cand[:, 0]]], b.co[b.tris[cand[:, 1]]]
    hits, pts = [], []
    for k in range(3):
        for S, T in ((A, B), (B, A)):
            h, x = _edge_hits(S[:, k], S[:, (k + 1) % 3], T)
            hits.append(h)
            pts.append(x)
    hits, pts = np.stack(hits, 1), np.stack(pts, 1)
    got = hits.any(1)
    if not got.any():
        return empty
    cand, A, B, hits, pts = cand[got], A[got], B[got], hits[got], pts[got]
    # the cut's two ends: the farthest apart of its points
    first = pts[np.arange(len(pts)), hits.argmax(1)]
    d = np.where(hits, np.linalg.norm(pts - first[:, None], axis=2), -1)
    second = pts[np.arange(len(pts)), d.argmax(1)]
    na, nb = a.n[cand[:, 0]], b.n[cand[:, 1]]
    through = lambda T, n, o: (lambda s: np.minimum(np.maximum(s, 0).max(1), np.maximum(-s, 0).max(1)))(((T - o[:, None]) * n[:, None]).sum(2))
    depth = np.minimum(through(A, nb, B[:, 0]), through(B, na, A[:, 0]))
    length = np.linalg.norm(second - first, axis=1) * MM
    # (a cut along an edge is met by the faces on both its sides: one cut, counted once)
    ends = np.round(np.sort(np.stack([first, second], 1), axis=1), 7).reshape(len(first), -1)
    once = np.zeros(len(first), bool)
    once[np.unique(ends, axis=0, return_index=True)[1]] = True
    return dict(pairs=cand, points=np.stack([first, second], 1), length_mm=np.where(once, length, 0.0), depth_mm=depth * MM)


CONTACT_MM = 0.5        # a cut shallower than this is two layers lying on each other


def crossing_stats(x):
    cut = x["depth_mm"] > CONTACT_MM
    return dict(intersection_count=int(cut.sum()), contact_count=int((~cut).sum()), intersection_length_mm=round(float(x["length_mm"][cut].sum()), 1),
                max_intersection_depth_mm=round(float(x["depth_mm"].max()), 2) if len(cut) else 0.0)


# --------------------------------------------------------------------------- the ankle

CAP = 0.8               # a face turned this far along the shin is an end cap, not a wall


def _wall(surface, at, way, axis, far):
    """Metres from an axis point out to the surface's wall, met from inside (a hem's or a shaft's own end cap crossed on
    the way is let by); nan: none; inf: a wall met from outside first — the axis runs out of it, no radius to tell."""
    at, way_, gone = Vector(at), Vector(way), 0.0
    for _ in range(4):
        hit, _, f, d = surface.bvh.ray_cast(at, way_, far - gone)
        if hit is None:
            return np.nan
        gone += d
        along, out = abs(surface.n[f] @ axis), surface.n[f] @ way > 0
        if along < CAP and out:
            return gone
        if along < 0.5:
            return np.inf
        at, gone = hit + way_ * 1e-5, gone + 1e-5
    return np.nan


def _end(surface, ankle, u, way, inside, outside, far):
    """The height along the shin where a wall ends, between one where it is and one where it is not."""
    for _ in range(6):
        mid = 0.5 * (inside + outside)
        if np.isfinite(_wall(surface, ankle + u * mid, way, u, far)):
            inside = mid
        else:
            outside = mid
    return 0.5 * (inside + outside)


def ankle_fit(leg, shoe, knee, ankle, above=0.15, below=0.08, step=0.004, angles=48, far=0.25):
    """A trouser leg over a shoe, both cut across by planes down the shin (knee → ankle, from `above` the ankle to
    `below` it along the shin) and read by angle round it: how far the hem reaches down over the shoe's top at each
    angle (the least of them, not the cloth's lowest against the shoe's highest point), the radial gap between them,
    where neither is (open air: the figure has no leg's skin to show there) and where the shoe's wall is outside the
    cloth's. mm, mm²; cells the axis gives no radius for: unknown_cells."""
    knee, ankle = np.asarray(knee, float), np.asarray(ankle, float)
    u = unit(ankle - knee)
    x = unit(np.cross(u, (1.0, 0.0, 0.0) if abs(u[0]) < 0.9 else (0.0, 1.0, 0.0)))
    y = np.cross(u, x)
    hs = np.arange(-above, below + 1e-9, step)
    th = np.arange(angles) * 2 * math.pi / angles
    R = np.full((2, len(hs), angles), np.nan)
    for j, t in enumerate(th):
        way = x * math.cos(t) + y * math.sin(t)
        for i, h in enumerate(hs):
            at = ankle + u * h
            R[0, i, j] = _wall(leg, at, way, u, far)
            R[1, i, j] = _wall(shoe, at, way, u, far)
    cloth, sole = R
    has_c, has_s = np.isfinite(cloth), np.isfinite(sole)
    lost = np.isinf(cloth) | np.isinf(sole)
    low, top = np.full(angles, np.nan), np.full(angles, np.nan)                           # the hem and the shoe's top edge, at each angle
    for j, t in enumerate(th):
        way = x * math.cos(t) + y * math.sin(t)
        if has_c[:, j].any():
            i = len(hs) - 1 - has_c[::-1, j].argmax()
            low[j] = hs[i] if i == len(hs) - 1 or lost[i + 1, j] else _end(leg, ankle, u, way, hs[i], hs[i + 1], far)
        if has_s[:, j].any():
            i = has_s[:, j].argmax()
            top[j] = hs[i] if i == 0 or lost[i - 1, j] else _end(shoe, ankle, u, way, hs[i], hs[i - 1], far)
    over = low - top
    both = has_c & has_s
    gap = (cloth - sole)[both]
    cell = step * 2 * math.pi / angles
    air = np.where(np.isfinite(over), np.maximum(-over, 0), 0)                            # metres of nothing between them, at each angle
    r = np.nanmean(np.where(np.isfinite(R), R, np.nan), axis=(0, 1)) if np.isfinite(R).any() else np.zeros(angles)
    r = np.where(np.isfinite(r), r, np.nanmean(r) if np.isfinite(r).any() else 0)
    poke = both & (sole - cloth > POKE)
    known = np.isfinite(over)
    mm = lambda v: round(float(v) * MM, 1)
    return dict(axial_overlap_min_mm=mm(over[known].min()) if known.any() else None, axial_overlap_median_mm=mm(np.median(over[known])) if known.any() else None,
                axial_overlap_max_mm=mm(over[known].max()) if known.any() else None,
                radial_gap_median_mm=mm(np.median(gap)) if len(gap) else None, radial_gap_max_mm=mm(gap.max()) if len(gap) else None,
                radial_gap_min_mm=mm(gap.min()) if len(gap) else None,
                open_area_mm2=round(float((air * r).sum() * 2 * math.pi / angles * MM2), 1), open_angle_percent=round(100 * float((air > 0.0005).mean()), 1),
                shoe_out_area_mm2=round(float(np.where(poke, sole, 0).sum() * cell * MM2), 1),
                shoe_out_max_mm=mm((sole - cloth)[poke].max()) if poke.any() else 0.0,
                unknown_cells=int(lost.sum()), cells=int(lost.size))


# --------------------------------------------------------------------------- deformation

STRETCH = {"skin": 1.6, "cloth": 1.35}
SQUEEZE, COLLAPSE = 0.45, 0.15
QUANTILES = (50, 90, 95, 99)


def deformation(rest, co, links, kind="skin", carried=None):
    """A mesh in a pose against its rest shape. `carried`: each face's rest normal turned as its bones turned (without
    it, the rest normal itself): a face whose normal points the other way than that is turned over. Returns (numbers,
    {metric: faces}): the faces of each kind of damage."""
    rest, co, e, t = np.asarray(rest, float), np.asarray(co, float), links.edges, links.tris
    l0 = np.linalg.norm(rest[e[:, 0]] - rest[e[:, 1]], axis=1)
    l1 = np.linalg.norm(co[e[:, 0]] - co[e[:, 1]], axis=1)
    ok = l0 > 1e-6
    r = np.where(ok, l1 / np.maximum(l0, 1e-9), 1.0)
    a0, n0 = face_normals(rest, t)
    a1, n1 = face_normals(co, t)
    whole = a0 > 1e-10
    ratio = np.where(whole, a1 / np.maximum(a0, 1e-15), 1.0)
    want = n0 if carried is None else carried
    dead = a1 < 1e-10
    flipped = whole & ~dead & ((n1 * want).sum(1) < 0)
    over = STRETCH[kind]
    fr = r[links.face_edges] if len(t) else np.zeros((0, 3))
    faces = dict(stretched=np.nonzero((fr > over).any(1))[0], squeezed=np.nonzero((fr < SQUEEZE).any(1))[0],
                 collapsed=np.nonzero(whole & (ratio < COLLAPSE))[0], inverted=np.nonzero(flipped)[0])
    n, nt = max(1, len(r)), max(1, len(t))
    total = float(a0.sum())
    # (a face counts whole, however many of its edges are over: areas of the rest shape, so a torn face is not worth more)
    hurt = np.unique(np.concatenate(list(faces.values()))) if len(t) else np.zeros(0, int)
    q = np.percentile(r, QUANTILES) if len(r) else np.ones(4)
    qa = np.percentile(ratio, (1, 5, 50, 95, 99)) if len(t) else np.ones(5)
    cnt = lambda m: int(np.count_nonzero(m))
    out = dict(edge_min=round(float(r.min()), 3) if len(r) else 1.0, edge_max=round(float(r.max()), 3) if len(r) else 1.0,
               **{f"edge_p{k}": round(float(v), 3) for k, v in zip(QUANTILES, q)},
               edges=len(r), edges_over_1_35=cnt(r > 1.35), edges_over_1_6=cnt(r > 1.6), edges_under_0_45=cnt(r < SQUEEZE),
               edges_over_1_35_percent=round(100 * cnt(r > 1.35) / n, 3), edges_over_1_6_percent=round(100 * cnt(r > 1.6) / n, 3),
               edges_under_0_45_percent=round(100 * cnt(r < SQUEEZE) / n, 3),
               **{f"area_p{k}": round(float(v), 3) for k, v in zip((1, 5, 50, 95, 99), qa)},
               tris=len(t), collapsed_tris=len(faces["collapsed"]), degenerate_tris=cnt(dead), inverted_tris=len(faces["inverted"]),
               collapsed_percent=round(100 * len(faces["collapsed"]) / nt, 3), inverted_percent=round(100 * len(faces["inverted"]) / nt, 3),
               **{f"{k}_area_mm2": round(float(a0[v].sum() * MM2), 1) for k, v in faces.items()},
               damaged_area_mm2=round(float(a0[hurt].sum() * MM2), 1), damaged_area_percent=round(100 * float(a0[hurt].sum()) / max(total, 1e-12), 3),
               surface_area_mm2=round(total * MM2, 1))
    return out, faces, r, ratio


# --------------------------------------------------------------------------- weights

def weight_stats(W, names, co, links, centre=0.02):
    """The skin weights of a mesh: W (vertices, bones), `co` the rest positions (the figure's own axes: x its left).
    (numbers, {vertices unweighted / over_four / off_one / other_side, edges jump_0_8})."""
    W = np.asarray(W, float)
    e = links.edges
    has = W > 1e-4
    count, total = has.sum(1), W.sum(1)
    side = np.array([1 if n.endswith(".L") else (-1 if n.endswith(".R") else 0) for n in names])
    wrong = ((side[None] > 0) & (co[:, :1] < -centre) | (side[None] < 0) & (co[:, :1] > centre)) & (W > 0.01)
    jump = np.abs(W[e[:, 0]] - W[e[:, 1]]).max(1) if len(e) else np.zeros(0)
    area, _ = face_normals(np.asarray(co, float), links.tris)
    steep = (jump[links.face_edges] > 0.5).any(1) if len(links.tris) else np.zeros(0, bool)
    bad = dict(unweighted=np.nonzero(count == 0)[0], over_four=np.nonzero(count > 4)[0], off_one=np.nonzero((count > 0) & (np.abs(total - 1) > 0.01))[0],
               other_side=np.nonzero(wrong.any(1))[0])
    out = dict(vertices=len(W), unweighted=len(bad["unweighted"]), over_four=len(bad["over_four"]), off_one=len(bad["off_one"]),
               influences={str(k): int((count == k).sum()) for k in range(1, 5)}, other_side=int(wrong.sum()),
               max_weight_min=round(float(W.max(1)[count > 0].min()), 3) if (count > 0).any() else 0.0,
               jumps_over_0_5=int((jump > 0.5).sum()), jumps_over_0_8=int((jump > 0.8).sum()),
               jumps_over_0_5_percent=round(100 * float((jump > 0.5).mean()), 3) if len(jump) else 0.0,
               steep_area_mm2=round(float(area[steep].sum() * MM2), 1), steep_area_percent=round(100 * float(area[steep].sum() / max(area.sum(), 1e-12)), 3))
    return out, bad, jump


def cut_loss(full, kept):
    """What keeping the strongest bones took off each vertex: `full` the weights before (rows summing to 1 or so),
    `kept` after (renormalised)."""
    full = full / np.maximum(full.sum(1, keepdims=True), 1e-12)
    lost = np.where(kept > 0, 0.0, full).sum(1)
    first = full.argmax(1)
    at = np.arange(len(full))
    return dict(vertices=len(full), cut=int((lost > 1e-4).sum()), lost_mean=round(float(lost.mean()), 4) if len(lost) else 0.0,
                lost_max=round(float(lost.max()), 4) if len(lost) else 0.0, dominant_changed=int((first != kept.argmax(1)).sum()),
                dominant_weight_change_max=round(float(np.abs(kept[at, first] - full[at, first]).max()), 4) if len(lost) else 0.0,
                helper_weight_change_max=round(float(np.abs(kept - full).max()), 4) if len(lost) else 0.0), lost


# --------------------------------------------------------------------------- where on the body

REGIONS = ("head", "neck", "collar", "shoulder", "armpit", "chest", "waist", "hips", "crotch", "upper_arm", "elbow", "forearm", "cuff", "hand", "knuckles",
           "fingers", "thigh", "knee", "shin", "ankle", "foot")


def regions(points, joints, fingers=None):
    """The region of the body each point (rest shape, the figure's own size) is in: by its place against the joints
    (body.J), never by whose mesh it is. `fingers`: {name: [knuckle, joint, joint, tip]} of the left hand."""
    p = np.array(points, float)
    p[:, 0] = np.abs(p[:, 0])
    J = {k: np.asarray(v, float) for k, v in joints.items()}

    def along(a, b):
        d = b - a
        ln = np.linalg.norm(d)
        t = (p - a) @ d / ln
        return t, np.linalg.norm(p - (a + np.clip(t, 0, ln)[:, None] * d / ln), axis=1), ln
    tu, du, lu = along(J["shoulder"], J["elbow"])
    tf, df, lf = along(J["elbow"], J["wrist"])
    th, dh, _ = along(J["wrist"], J["knuckle"])
    tk, _, lk = along(J["knee"], J["ankle"])
    out = np.full(len(p), "chest", object)
    z, x = p[:, 2], p[:, 0]
    out[z < 1.16] = "waist"
    out[z < 1.00] = "hips"
    out[(z < 0.93) & (z > 0.78) & (x < 0.06)] = "crotch"
    leg = (z < 0.90) & (out != "crotch")
    out[leg] = "thigh"
    out[leg & (z < J["knee"][2] + 0.075)] = "knee"
    out[leg & (z < J["knee"][2] - 0.075)] = "shin"
    out[leg & (z < J["ankle"][2] + 0.085)] = "ankle"
    out[z < J["ankle"][2] - 0.010] = "foot"
    out[(z > 1.43) & (x < 0.125)] = "collar"
    out[(z > 1.485) & (x < 0.125)] = "neck"
    out[z > 1.565] = "head"
    arm = np.minimum(np.minimum(du, df), dh)
    limb = (x > 0.135) & (arm < 0.11) & ((tu > 0.02) | (df < 0.09) | (dh < 0.09)) & (z > 0.70)
    out[(x > 0.10) & (z > 1.36) & (z < 1.56) & (tu < 0.075)] = "shoulder"
    inner = (x > 0.10) & (x < 0.215) & (z > 1.26) & (z <= 1.375)
    s = limb & (tu >= 0.075)
    out[s] = "upper_arm"
    out[inner & (tu < 0.14)] = "armpit"
    fore = limb & (tf > 0) & (df <= du + 0.02)
    out[fore] = "forearm"
    out[limb & (np.linalg.norm(p - J["elbow"], axis=1) < 0.065)] = "elbow"
    out[fore & (tf > lf - 0.075)] = "cuff"
    hand = limb & (th > 0)
    out[hand] = "hand"
    if fingers:
        near, at = np.full(len(p), 1e9), np.zeros(len(p))
        kn = np.full(len(p), 1e9)
        for name, c in fingers.items():
            c = [np.asarray(q, float) for q in c]
            if name != "thumb":
                kn = np.minimum(kn, np.linalg.norm(p - c[0], axis=1))
            first = True
            for a, b in zip(c, c[1:]):
                t, d, _ = along(a, b)
                if first:
                    d = np.where(t < 0, 1e9, d)
                    first = False
                near = np.minimum(near, d)
        out[hand & (near < 0.014)] = "fingers"
        out[hand & (kn < 0.016)] = "knuckles"
    return out
