"""Garments of real cloth: cut as one piece of single-layer cloth round the body, hung on it by Blender's cloth
simulation (it rests on the shoulders by its own weight; the body and the trousers stop it; ribbed bands are elastic; a
tucked hem is held in the waistband), then made a sculpt the figure's pipeline takes — evened, subdivided, its
construction raised on it (bands, a placket and buttons, pockets, seams), its open ends turned in and closed, painted —
with what lies on it laid on the hung cloth (a hood, drawstrings, a collar).

This is how games make clothes (patterns → simulation → detail → bake); a body's field let out by an offset
(how tops were made before) has no silhouette of its own, does not hang and does not fold.

Every garment is a `Cut` (CUTS): where it ends, how loose it is where, what its cloth is like, what is sewn on it. A
vertex remembers where it was cut (`rest`: the pattern's place on the body in the rest pose): whatever is sewn on is
described there, wherever the cloth has hung to.
"""
from dataclasses import dataclass, replace

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

from . import arm as A
from . import build, clothes, sdf, trunk
from .body import Build, J
from .sdf import cone, ell, gauss, smax, smin, win


@dataclass
class Cut:
    ease_body: float = 0.030        # metres off the body from the chest down …
    ease_shoulder: float = 0.011    # … on the shoulders and at the neck
    ease_sleeve: float = 0.022
    column: float = 0.006           # hangs from the chest and the shoulder blades, this far inside their plumb line (None: follows the waist)
    hem: float = 0.935
    neck: float = 1.540             # the neckline: a plane across the neck's column, lower in front
    neck_tilt: float = 0.28
    neck_r: float = 0.0             # … or (not 0) a round one: its half breadth …
    neck_front: float = 1.25        # … how far forward it may reach, a share of that …
    neck_back: float = 1.505        # … the height it lies at on the nape, and how fast it falls from there to the front
    neck_fall: float = 0.36
    cuff: float = 0.99              # where a sleeve ends along the forearm (0.46: rolled)
    sleeves: bool = True
    armhole: float = 0.090          # a sleeveless one's
    v_neck: float = 0.0             # a sleeveless one's V: the height its point is at
    band_hem: float = 0.055         # ribbed / stitched bands: their widths …
    band_cuff: float = 0.055
    band_neck: float = 0.028
    draw: tuple = (1.0, 1.0, 0.30)  # … and how much each draws in (hem, cuff, neck), times `shrink`
    shrink: float = 0.15
    proud: float = 0.0015           # the bands stand this proud of the cloth
    tucked: bool = False            # the hem is held inside the waistband
    yoke: bool = True               # the shoulders evened after hanging (a drawn neckline gathers them)
    cloth: tuple = (0.30, 14.0, 3.0, 5.0, 9.0)      # mass, tension, compression, shear, bending
    sewn: tuple = ()                # what is sewn on: "pouch", "placket", "chest_pocket", "vest", "knit"
    gloss: float = 0.10
    even: int = 3                   # how much it is evened after hanging (a thick knit does not crease finely)
    frames: int = 60                # how long it hangs (a stiff one settles at once)
    shell: float = 0.0              # (not 0) worn open over another garment: doubled to this thickness, its openings left open
    over_trousers: float = 0.017    # how far off the legs the trousers under it stand (more: over a belt too; the trousers' belt loops stand 12 mm off
                                    # the body — from 12 mm the hem hung on them, and a fuller belly's shape pushed them through the cloth)


WIDEST = -0.046                    # the widest trousers of the wardrobe (human.OUTFITS): a hem hangs over any of them (cut for narrow ones, a jumper's hem let the wide ones through in notches)
WAIST = 1.040                       # the trousers' waistband's top (human.trousers_of)
CUTS = {
    # fleece: thick and soft, loose from the chest down, a ribbed hem on the hips
    "hoodie": Cut(neck_r=0.094, neck_back=1.530, neck_fall=0.42, sewn=("pouch", "seams")),
    # a knitted jumper: closer, hanging over the trousers, deep ribs, a round ribbed neck
    "jumper": Cut(ease_body=0.027, ease_shoulder=0.011, ease_sleeve=0.022, column=0.008, hem=0.900, neck_r=0.088, neck_back=1.508, neck_fall=0.37, band_hem=0.065, band_cuff=0.065,
                  band_neck=0.0, draw=(0.30, 0.8, 0.0), shrink=0.20, proud=0.0032, even=7, cloth=(0.45, 15.0, 5.0, 7.0, 32.0), sewn=("knit", "seams", "crew"), gloss=0.08),
    # a shirt: thin crisp cloth, tucked in, stitched cuffs, a placket with buttons, a breast pocket; its collar is laid on
    "shirt": Cut(ease_body=0.025, ease_shoulder=0.007, ease_sleeve=0.022, column=None, hem=WAIST - 0.035, neck_r=0.078, neck_back=1.518, neck_fall=0.33, band_hem=0.0, band_cuff=0.060,
                 band_neck=0.0, draw=(0.0, 1.6, 0.0), proud=0.0012, tucked=True, yoke=False, cloth=(0.16, 22.0, 6.0, 8.0, 3.0),
                 sewn=("placket", "chest_pocket", "seams", "collar"), gloss=0.2),
    # … its sleeves rolled to the forearm (under a vest)
    "shirt_rolled": Cut(ease_body=0.013, ease_shoulder=0.006, ease_sleeve=0.021, column=None, hem=WAIST - 0.035, neck_r=0.078, neck_back=1.518, neck_fall=0.33, cuff=0.46, band_hem=0.0,
                        band_cuff=0.045, band_neck=0.0, draw=(0.0, 1.0, 0.0), proud=0.0040, tucked=True, yoke=False, cloth=(0.16, 22.0, 6.0, 8.0, 3.0),
                        sewn=("placket", "seams", "collar"), gloss=0.2),
    # a utility vest over a shirt: stiff canvas, a deep V, bound armholes, a zip, four bellows pockets
    "vest": Cut(ease_body=0.027, ease_shoulder=0.023, over_trousers=0.021, shell=0.005, column=None, hem=1.035, neck_r=0.098, neck_back=1.500, neck_fall=0.30, armhole=0.090, sleeves=False, v_neck=1.275, frames=30, band_hem=0.0, band_cuff=0.0, band_neck=0.0,
                draw=(0.0, 0.0, 0.0), yoke=False, cloth=(0.45, 26.0, 8.0, 12.0, 30.0), sewn=("vest",), gloss=0.16),
    # the found clothes (the game's ClothesUnlocks):
    # an anorak ("parka"): thick padded cloth, loose, gathered at the hips, a zip, a pouch, a hood
    "parka": Cut(ease_body=0.042, ease_shoulder=0.016, ease_sleeve=0.030, column=0.004, hem=0.80, neck_r=0.098, neck_back=1.532, neck_fall=0.40,
                 band_hem=0.035, band_cuff=0.045, draw=(0.5, 1.0, 0.3), over_trousers=0.022, cloth=(0.55, 18.0, 6.0, 8.0, 24.0), frames=45,
                 sewn=("pouch", "placket", "seams", "hood"), gloss=0.14),
    # a tracksuit top: close, light and smooth, ribbed hem and cuffs, a zip up the front to a low stand collar
    "tracksuit": Cut(ease_body=0.022, ease_shoulder=0.010, ease_sleeve=0.020, column=0.008, hem=0.930, neck_r=0.082, neck_back=1.520, neck_fall=0.32,
                     band_hem=0.050, band_cuff=0.050, band_neck=0.035, draw=(0.9, 1.0, 0.2), cloth=(0.22, 16.0, 4.0, 6.0, 6.0), sewn=("placket", "seams"), gloss=0.22),
    # a work jacket ("trench"): stiff gabardine, buttoned, a collar laid on; its long hem gathers at the hips (a blouson)
    "trench": Cut(ease_body=0.036, ease_shoulder=0.012, ease_sleeve=0.026, column=None, hem=0.68, neck_r=0.084, neck_back=1.520, neck_fall=0.34,
                  band_hem=0.0, band_cuff=0.050, band_neck=0.0, draw=(0.0, 0.4, 0.0), over_trousers=0.024, yoke=False, cloth=(0.40, 24.0, 8.0, 10.0, 28.0), frames=45,
                  sewn=("placket", "seams", "collar"), gloss=0.12),
}


def _mx(p):
    q = np.array(p, float)
    q[..., 0] = np.abs(q[..., 0])
    return q


def _step(x, lo, hi):
    t = np.clip((x - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def _collider(obj, friction=15.0):
    obj.modifiers.new("Collision", "COLLISION")
    obj.collision.thickness_outer = 0.003
    obj.collision.cloth_friction = friction


def _bisect(bm, co, no):
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True, dist=1e-6)


def _points(me):
    p = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", p)
    return p.reshape(-1, 3)


def _rest(me):
    r = np.empty(len(me.vertices) * 3)
    me.attributes["rest"].data.foreach_get("vector", r)
    return r.reshape(-1, 3)


def _close(bm, depth=0.022):
    """Every open end turned in by `depth` and closed: a hem, a cuff and a neckline with an inside to look into, and a
    solid the baking and the decimation take (a wrist, a neck, the trousers go into it)."""
    # (in: against the cloth's own normal at the edge. Towards the garment's middle, a hem's and a neckline's lip ran
    # up and down inside the cloth, a hair off it — the game mesh showed it through as rags — and a vest's V was
    # closed level with its front, a dark lid over the shirt)
    bm.normal_update()
    rim = [v for v in bm.verts if v.is_boundary]
    way = {v: -v.normal.copy() for v in rim}
    for _ in range(8):                              # (evened along the edge: by each vertex's own normal the lip was a ruffle)
        way = {v: (way[v] + sum((way[e.other_vert(v)] for e in v.link_edges if e.is_boundary), Vector()) * 0.5).normalized() for v in rim}
    into = {tuple(round(x, 6) for x in v.co): way[v] for v in rim}
    edges = [e for e in bm.edges if e.is_boundary]
    seen, loops = set(), []
    for e in edges:
        if e in seen:
            continue
        loop, stack = [], [e]
        while stack:
            x = stack.pop()
            if x in seen:
                continue
            seen.add(x)
            loop.append(x)
            for v in x.verts:
                stack += [y for y in v.link_edges if y.is_boundary and y not in seen]
        loops.append(loop)
    for loop in loops:
        verts = list({v for e in loop for v in e.verts})
        c = sum((v.co for v in verts), Vector()) / len(verts)
        made = bmesh.ops.extrude_edge_only(bm, edges=loop)["geom"]
        new = [g for g in made if isinstance(g, bmesh.types.BMVert)]
        for v in new:
            v.co += into.get(tuple(round(x, 6) for x in v.co), Vector()) * depth + (c - v.co) * 0.14
        bmesh.ops.holes_fill(bm, edges=[g for g in made if isinstance(g, bmesh.types.BMEdge) and g.is_boundary], sides=0)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def _cut(bm, f):
    """Cuts a field's inside (f < 0) out of the cloth along its zero line: every edge that crosses it is split there
    and every face across it divided (faces dropped whole left a saw, which no evening made a line)."""
    bm.verts.ensure_lookup_table()
    verts = list(bm.verts)
    h = dict(zip(verts, f(np.array([v.co[:] for v in verts]))))
    new = set()
    for e in list(bm.edges):
        a, b = e.verts
        if (h[a] < 0) != (h[b] < 0):
            t = float(np.clip(h[a] / (h[a] - h[b]), 0.06, 0.94))
            new.add(bmesh.utils.edge_split(e, a, t)[1])
    for face in list(bm.faces):
        on = [v for v in face.verts if v in new]
        if len(on) == 2:
            try:
                bmesh.utils.face_split(face, on[0], on[1])
            except ValueError:
                pass
    bmesh.ops.delete(bm, geom=[v for v in verts if h[v] < 0], context="VERTS")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.triangulate(bm, faces=[x for x in bm.faces if len(x.verts) > 4])


def _double(bm, thick):
    """The cloth doubled inwards by its thickness, the two layers joined round every edge: a closed shell with its
    openings open (a vest's V and armholes closed by lids showed the lids over the shirt as dark shards)."""
    bm.normal_update()
    verts, faces = list(bm.verts), list(bm.faces)
    rim = [e for e in bm.edges if e.is_boundary]
    inner = {v: bm.verts.new(v.co - v.normal * thick) for v in verts}
    for f in faces:
        bm.faces.new([inner[v] for v in reversed(f.verts)])
    for e in rim:
        a, b = e.verts
        bm.faces.new((a, b, inner[b], inner[a]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


class _Pattern:
    """A cut's measures on a body: its field, its openings, and what is where on it (by a vertex's place at rest)."""

    def __init__(self, b: Build, c: Cut):
        self.b, self.c = b, c
        self.under = replace(b, soft=1.0)          # (cloth is cut for the body's masses, not for its muscles)
        self.S = np.array((J["shoulder"][0] * b.shoulders, J["shoulder"][1], J["shoulder"][2]))
        self.E, self.W = J["elbow"], J["wrist"]
        self.axis = (self.W - self.E) / np.linalg.norm(self.W - self.E)
        self.fore = float(np.linalg.norm(self.W - self.E))
        self.cuff_at = self.E + (self.W - self.E) * c.cuff

    def field(self, p):
        b, c, q = self.b, self.c, _mx(p)
        z = q[..., 2]
        t = np.clip((1.43 - z) / 0.13, 0, 1)
        ease = c.ease_shoulder + (c.ease_body - c.ease_shoulder) * t * t * (3 - 2 * t)
        if c.tucked:                                # into the waistband: inside the trousers there
            ease = 0.004 + (ease - 0.004) * _step(z, WAIST - 0.006, WAIST + 0.030)
        d = np.minimum(trunk.trunk(q, self.under), trunk.neck(q, self.under)) - ease
        if c.column is not None:                    # it hangs from the chest and the shoulder blades, not into the waist
            column = ell(q, (0, 0.004, 1.12), (0.150 * b.chest + c.ease_body, 0.108 * b.chest + c.ease_body + 0.5 * b.belly, 0.34))
            d = smin(d, column + c.column, 0.05)
        if c.sleeves:
            d = smin(d, A.sleeve(q, girth=b.limbs, shoulder=self.S, broad=b.shoulders) - c.ease_sleeve, 0.020)
        return d

    def holes(self, p):
        """The openings that are no planes (< 0 inside them): a round neckline, a sleeveless cut's armholes, a V."""
        c, q = self.c, _mx(p)
        z = q[..., 2]
        hole = np.full(q.shape[:-1], 1.0)
        if c.neck_r:
            hole = self.ring(q)
        if not c.sleeves:
            hole = np.minimum(hole, cone(q, self.S + (-0.058, 0.0, -0.035), self.S + (0.30, 0.0, -0.035), c.armhole, c.armhole))
        if c.v_neck:
            v = np.maximum(c.v_neck + (1.50 - c.v_neck) / 0.070 * q[..., 0] - z, q[..., 1] - 0.03)
            hole = np.minimum(hole, v)
        return hole

    def ring(self, q):
        """A round neckline: metres outside it. Seen from above it is an oval round the neck (`neck_r` its half
        breadth); seen from the side it is a line falling from the nape (`neck_back`: the cloth stays on the back up to
        there — a garment is all but closed behind) forward to the notch (`neck_fall` metres lower per metre: it is
        open in front)."""
        c = self.c
        dy = q[..., 1] - 0.034
        ry = np.where(dy < 0, c.neck_front * c.neck_r, 0.100)
        oval = (np.sqrt((q[..., 0] / c.neck_r) ** 2 + (dy / ry) ** 2) - 1.0) * c.neck_r
        line = (c.neck_back - c.neck_fall * (0.095 - q[..., 1])) - q[..., 2]
        return np.maximum(oval, line) + 1.0 * (q[..., 2] < 1.40)

    def along(self, q):
        return ((q - self.E) @ self.axis) / self.fore

    def bands(self, r):
        """Where the bands are, 0…1 each: the hem's, the cuffs', the neck's."""
        c, q = self.c, _mx(r)
        zero = np.zeros(len(r))
        hem = np.clip((c.hem + c.band_hem - r[:, 2]) / 0.012, 0, 1) if c.band_hem else zero
        cuff = zero
        if c.sleeves and c.band_cuff:
            off = np.linalg.norm((q - self.E) - np.outer((q - self.E) @ self.axis, self.axis), axis=1)
            cuff = np.clip((self.along(q) - (c.cuff - c.band_cuff / self.fore)) / 0.04, 0, 1) * (off < 0.12) * (q[:, 0] > 0.30)
        neck = zero
        if c.band_neck:
            to = self.ring(q) if c.neck_r else ((c.neck - r[:, 2]) + c.neck_tilt * (r[:, 1] - 0.02)) / np.hypot(1.0, c.neck_tilt)
            neck = np.clip((c.band_neck - to) / 0.010, 0, 1) * (r[:, 2] > 1.40)
        return hem, cuff, neck

    def sewn(self, r):
        """What is sewn on, by the pattern: metres every point stands proud of the cloth, and its shade."""
        b, c, q = self.b, self.c, _mx(r)
        x, y, z = q[:, 0], r[:, 1], r[:, 2]
        front = y < 0.0
        on_arm = _step(x, self.S[0] - 0.02, self.S[0] + 0.03) if c.sleeves else np.zeros(len(r))
        hem, cuff, neck = self.bands(r)
        ribbed = np.maximum(np.maximum(hem, cuff), neck)
        up = c.proud * ribbed
        shade = np.ones(len(r))
        if "knit" in c.sewn or "pouch" in c.sewn:                  # ribs: round the body, along the arm
            ribs = 0.86 + 0.07 * np.sin(np.arctan2(r[:, 1], r[:, 0]) * 150)
            arm_ribs = 0.86 + 0.07 * np.sin((q @ np.cross(self.axis, (0, 1.0, 0))) * 900)
            shade = np.where(ribbed > 0.5, np.where(cuff > 0.5, arm_ribs, ribs), shade)
        else:                                                       # a stitched cuff: its edge's seam, a button
            shade = np.where((cuff > 0.3) & (cuff < 0.7), 0.74, shade)
        if "knit" in c.sewn:
            wave = np.where(cuff > 0.5, np.sin((q @ np.cross(self.axis, (0, 1.0, 0))) * 600), np.sin(np.arctan2(r[:, 1], r[:, 0]) * 100))
            up = up + 0.0006 * ribbed * wave
            shade = shade * (0.94 + 0.06 * np.sin(z * 700) * np.sin(np.arctan2(r[:, 1], r[:, 0]) * 90))
        if "seams" in c.sewn and c.sleeves:
            # the armhole's seam round the shoulder's point, the shoulder's seam from the neck to it
            # (a plane across the arm's root; a ball round the shoulder's point touched the back and drew a ring on each blade)
            u = (self.E - self.S) / np.linalg.norm(self.E - self.S)
            seam = gauss((q - self.S) @ u + 0.004, 0.0022) * (np.linalg.norm(q - self.S, axis=1) < 0.105)
            over = gauss(y - 0.018, 0.0020) * (z > 1.43) * (x < self.S[0] - 0.01) * (x > 0.05)
            seam = np.maximum(seam, over)
            up = up - 0.0007 * seam
            shade = shade * (1 - 0.25 * seam)
        if "pouch" in c.sewn:                                       # a hoodie's pouch pocket: a trapezium over the belly
            low = c.hem + c.band_hem + 0.025
            high = low + 0.135
            inside = np.minimum(np.minimum(z - low, high - z), 0.070 + 0.36 * (high - z) - x)
            pocket = np.clip(inside / 0.006 + 0.5, 0, 1) * front * (1 - on_arm)
            up = up + 0.0040 * pocket
            shade = np.where((pocket > 0.15) & (pocket < 0.85), 0.66, shade)
        if "placket" in c.sewn:                                     # a shirt's front: the placket, its stitching, the buttons
            placket = (1 - _step(x, 0.0125, 0.0150)) * front * (z < c.neck)
            up = up + 0.0010 * placket
            shade = np.where((x > 0.0105) & (x < 0.0135) & front, 0.78, shade)
            pitch = 0.088
            dz = (z - (c.neck - 0.028)) % pitch
            dz = np.minimum(dz, pitch - dz)
            button = np.hypot(r[:, 0], dz)
            dome = np.clip(1 - (button / 0.0058) ** 2, 0, 1) * front * (z > WAIST + 0.03)
            up = up + 0.0019 * np.sqrt(dome)
            shade = np.where(dome > 0.05, 0.52, shade)
        if "chest_pocket" in c.sewn:                                # a patch pocket on the left breast, its point down
            cx, top_z, half, deep = 0.085, 1.325, 0.047, 0.105
            point = 0.012 * (1 - np.abs(r[:, 0] - cx) / half)
            inside = np.minimum(np.minimum(half - np.abs(r[:, 0] - cx), top_z - z), z - (top_z - deep) + point)
            patch = np.clip(inside / 0.003 + 0.5, 0, 1) * front
            up = up + 0.0011 * patch
            shade = np.where((patch > 0.1) & (patch < 0.9), 0.72, shade)
            shade = np.where((patch > 0.9) & (np.abs(z - (top_z - 0.016)) < 0.0012), 0.78, shade)       # its hem's stitch
        if "vest" in c.sewn:
            h = self.holes(r)
            bind = (1 - _step(h, 0.008, 0.011))                                         # the bound edges of the armholes and the neck
            up = up + 0.0012 * bind
            shade = np.where(bind > 0.5, 0.80, shade)
            zipper = (1 - _step(x, 0.004, 0.006)) * front
            up = up - 0.0012 * zipper + 0.0014 * gauss(x - 0.011, 0.0035) * front        # the zip's teeth between two stitched edges
            shade = np.where(zipper > 0.5, 0.45, shade)
            shade = np.where(front & (np.abs(x - 0.017) < 0.0012), 0.72, shade)
            for z0, w, hh in ((1.270, 0.040, 0.040), (1.095, 0.050, 0.050)):            # bellows pockets: chest and hip, a flap over each
                dx, dz = np.abs(x - 0.092), np.abs(z - z0)
                box = np.clip(np.minimum(w - dx, hh - dz) / 0.004 + 0.5, 0, 1) * front
                flap = np.clip(np.minimum(w + 0.003 - dx, np.minimum(z - (z0 + hh * 0.35), z0 + hh + 0.004 - z)) / 0.003 + 0.5, 0, 1) * front
                up = up + 0.0075 * box + 0.0030 * flap
                shade = np.where((box > 0.1) & (box < 0.9), 0.62, shade)
                shade = np.where((flap > 0.9), np.minimum(shade, 0.90), shade)
                shade = np.where((flap > 0.1) & (flap < 0.9) & (z < z0 + hh), 0.62, shade)
                stud = np.hypot(x - 0.092, z - (z0 + hh * 0.50)) < 0.0050
                shade = np.where(stud & front, 0.40, shade)
            yoke = gauss(z - 1.395, 0.0016) * (y > 0.03)                                # the back's yoke seam
            shade = shade * (1 - 0.3 * yoke)
            hem_stitch = gauss(z - (c.hem + 0.016), 0.0014)
            shade = shade * (1 - 0.25 * hem_stitch)
        return up, shade


def garment(b: Build, kind="hoodie", k=1.0, frames=None, over=None, tint=(1.0, 1.0, 1.0), log=print):
    """A garment of the cut `kind` (CUTS) hung on a body of this build. {"top": the garment's sculpt (painted: white for
    the game to tint, its seams, bands and what is sewn on a shade darker), and what lies on it — a hoodie's "hood" and
    "strings", a shirt's "collar"}. `k`: the cells' size, times this (a draft); `over`: a garment already hung that
    this one is worn over (a vest over its shirt)."""
    c = CUTS[kind]
    frames = frames or c.frames
    pat = _Pattern(b, c)
    S, E, W, axis = pat.S, pat.E, pat.W, pat.axis
    scene = bpy.context.scene

    def body_f(p):
        d = trunk.body(_mx(p), b)
        # (a sleeve lies on the arm's upper side: the arm is let out under it, or the skin of a bent elbow shows through)
        d = smin(d, A.sleeve(_mx(p), girth=b.limbs, grow=0.010, shoulder=S, broad=b.shoulders), 0.02)
        d = smin(d, np.linalg.norm(_mx(p) - E, axis=-1) - (0.040 * b.limbs + 0.013), 0.02)
        return smax(smax(d, 0.60 - p[..., 2], 0.01), p[..., 2] - 1.62, 0.01)

    # ---- what the cloth lies on
    skin = sdf.mesh("cloth.skin", body_f, (0.0, -0.24, 0.58), (0.62, 0.24, 1.64), 0.006 * k, mirror=True)
    sdf.keep_biggest(skin)
    _collider(skin)
    stops = [skin]
    if not c.tucked:
        legs = sdf.mesh("cloth.trousers", lambda p: smax(clothes.trousers(p, b, ease=c.over_trousers, hem=0.60, waist=WAIST, taper=WIDEST), 0.60 - p[..., 2], 0.004),
                        (0.0, -0.24, 0.58), (0.30, 0.24, 1.06), 0.006 * k, mirror=True)
        _collider(legs)
        stops.append(legs)
    if over is not None:
        _collider(over)

    # ---- the cut: one surface, its ends cut open
    cell = 0.011 * k
    cloth = sdf.mesh("cloth.cut", pat.field, (0.0, -0.30, 0.86), (0.66, 0.30, 1.60), cell, mirror=True)
    sdf.keep_biggest(cloth)
    bm = bmesh.new()
    bm.from_mesh(cloth.data)
    _bisect(bm, (0, 0, c.hem), (0, 0, -1))
    if c.sleeves:
        if not c.neck_r:
            _bisect(bm, (0, 0.02, c.neck), (0, -c.neck_tilt, 1))    # the neckline, on the neck's column: lower in front
        for sg in (1.0, -1.0):
            _bisect(bm, (pat.cuff_at[0] * sg, pat.cuff_at[1], pat.cuff_at[2]), (axis[0] * sg, axis[1], axis[2]))
    if c.neck_r or not c.sleeves:
        _cut(bm, pat.holes)
        # the neckline behind and beside the neck crosses the shoulders' slopes and the furrow between them: evened
        # along itself on the cloth, it runs level across the nape
        edge = [v for v in bm.verts if v.is_boundary and v.co.z > 1.42 and abs(v.co.x) < 0.125 and v.co.y > 0.0]
        mates = [[e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in edge]
        for _ in range(24):
            at = np.array([0.5 * np.array(v.co) + 0.5 * np.mean([m.co[:] for m in ms], 0) for v, ms in zip(edge, mates)])
            at = sdf.snap(pat.field, at, cell)
            for v, co in zip(edge, at):
                v.co = co
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=cell * 0.22)     # (a cut leaves slivers: the cloth pinched on them)
    bm.to_mesh(cloth.data)
    bm.free()
    pts = sdf.points_of(cloth)
    rest = cloth.data.attributes.new("rest", "FLOAT_VECTOR", "POINT")
    rest.data.foreach_set("vector", pts.astype(np.float32).ravel())
    hem_band, cuff_band, neck_band = pat.bands(pts)
    draw = np.maximum(np.maximum(c.draw[0] * hem_band, c.draw[1] * cuff_band), c.draw[2] * neck_band)
    scale = max(1.0, float(draw.max()))
    rib = cloth.vertex_groups.new(name="rib")
    for i in np.nonzero(draw > 0)[0]:
        rib.add([int(i)], float(draw[i] / scale), "REPLACE")
    if c.tucked:
        pin = cloth.vertex_groups.new(name="pin")
        held = _step(-pts[:, 2], -(WAIST + 0.012), -(WAIST - 0.004))
        for i in np.nonzero(held > 0)[0]:
            pin.add([int(i)], float(held[i]), "REPLACE")

    # ---- hang it
    cm = cloth.modifiers.new("Cloth", "CLOTH")
    cs = cm.settings
    cs.quality = 10
    cs.mass, cs.tension_stiffness, cs.compression_stiffness, cs.shear_stiffness, cs.bending_stiffness = c.cloth
    cs.tension_damping = cs.compression_damping = 8.0
    cs.bending_damping, cs.air_damping = 0.5, 2.0
    if draw.max() > 0:
        cs.vertex_group_shrink = "rib"
        cs.shrink_min, cs.shrink_max = 0.0, c.shrink * scale
    if c.tucked:
        cs.vertex_group_mass = "pin"
        cs.pin_stiffness = 1.0
    cc = cm.collision_settings
    cc.use_collision, cc.distance_min, cc.collision_quality, cc.use_self_collision = True, 0.004, 3, False
    scene.frame_start, scene.frame_end = 1, frames
    cm.point_cache.frame_start, cm.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        scene.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    hung = bpy.data.objects.new("hung", bpy.data.meshes.new_from_object(cloth.evaluated_get(dg)))
    scene.collection.objects.link(hung)
    bpy.data.objects.remove(cloth)
    log(f"CLOTH {kind} hung: {len(pts)} verts, {frames} frames")

    # ---- evened; the yoke flat; finer; what is sewn on raised
    bm = bmesh.new()
    bm.from_mesh(hung.data)
    for _ in range(c.even):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    edge = [v for v in bm.verts if v.is_boundary]                   # the free edges wobble: evened along themselves
    mates = [[e.other_vert(v) for e in v.link_edges if e.is_boundary] for v in edge]
    for _ in range(30):
        at = [0.5 * v.co + 0.5 * sum((m.co for m in ms), Vector()) / len(ms) for v, ms in zip(edge, mates)]
        for v, co in zip(edge, at):
            v.co = co
    if c.band_hem:                                                  # a banded hem hangs level: its edge's height evened far along it
        low = min(v.co.z for v in edge)
        hem_edge = [(v, ms) for v, ms in zip(edge, mates) if v.co.z < low + 0.06 and abs(v.co.x) < 0.30]
        for _ in range(60):
            zs = [0.5 * v.co.z + 0.25 * sum(m.co.z for m in ms) for v, ms in hem_edge if len(ms) == 2]
            for (v, ms), z in zip([x for x in hem_edge if len(x[1]) == 2], zs):
                v.co.z = z
    near = set(edge)                                                # … and the cloth beside them (a stiff edge buckles in a ruffle)
    for _ in range(3):
        near |= {e.other_vert(v) for v in near for e in v.link_edges}
    near = [v for v in near if not v.is_boundary]
    for _ in range(8):
        bmesh.ops.smooth_vert(bm, verts=near, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    if c.yoke:
        yoke = [v for v in bm.verts if v.co.z > 1.345 and abs(v.co.x) < 0.24]
        for n in range(14):
            part = [v for v in yoke if v.co.z > 1.345 + 0.006 * n] if n < 8 else yoke
            bmesh.ops.smooth_vert(bm, verts=part, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(hung.data)
    bm.free()
    hung.vertex_groups.clear()                                      # (the bands' and the pins' groups were the simulation's)
    sub = hung.modifiers.new("Subdivision", "SUBSURF")
    sub.levels = sub.render_levels = 2 if k < 1.3 else 1
    dg = bpy.context.evaluated_depsgraph_get()
    top = bpy.data.objects.new("top", bpy.data.meshes.new_from_object(hung.evaluated_get(dg)))
    scene.collection.objects.link(top)
    bpy.data.objects.remove(hung)
    hp, r = _points(top.data), _rest(top.data)
    up, shade = pat.sewn(r)
    sdf.set_points(top, hp + build.normals_of(top) * up[:, None])
    top.data.update()
    hp = _points(top.data)
    n_cloth = len(hp)
    made = {}

    # ---- what lies on it: found on the hung cloth before its ends are closed
    dg = bpy.context.evaluated_depsgraph_get()
    tree = BVHTree.FromObject(top, dg)
    if kind == "hoodie" or "hood" in c.sewn:
        made["hood"] = _hood(tree, c.neck, k)
        made["strings"] = _strings(tree, hp)
    if "crew" in c.sewn:
        made["band"] = _crew(top, tree, r, b, c, tint, k)
    if "collar" in c.sewn:
        made["collar"] = _collar(top, tree, r, c, tint)
    if kind == "shirt":
        made["lanyard"], made["badge"] = _lanyard(top, tree, r, k)

    # ---- the cloth's ends turned in and closed; painted
    bm = bmesh.new()
    bm.from_mesh(top.data)
    if c.shell:
        _double(bm, c.shell)
    else:
        _close(bm)
    bm.to_mesh(top.data)
    bm.free()
    tp = sdf.points_of(top)
    tone = np.ones(len(tp)) * 0.80                                  # (the closing's new vertices: the inside, a shade darker)
    tone[:n_cloth] = shade
    tone = tone * (0.97 + 0.06 * build.noise(tp, 240))
    build.paint(top, np.clip(tone, 0, 1)[:, None] * np.array(tint)[None, :], c.gloss)
    made["top"] = top
    for obj in made.values():
        for poly in obj.data.polygons:
            poly.use_smooth = True
    for obj in stops:
        bpy.data.objects.remove(obj)
    if over is not None:
        # (the garment under it was a collider only while this one hung: its game mesh is copied from it with all its
        # modifiers, and the FBX writer, seeing one that is not the skeleton's, writes the evaluated mesh without its
        # shape keys — a vest's shirt stayed the base's shape while the vest followed the body: a slimmer waist drew
        # the vest in behind the shirt)
        for m in [m for m in over.modifiers if m.type == "COLLISION"]:
            over.modifiers.remove(m)
    scene.frame_set(1)
    return made


def hoodie(b: Build, k=1.0, frames=60, log=print):
    return garment(b, "hoodie", k, frames, log=log)


def _hood(tree, neck, k):
    """A hood lying down: a roll of cloth round the back of the neck (its mouth fallen back), running out before the
    neck's front, and under it a flat flap of doubled cloth down the back, narrowing to the hood's point, its middle
    seam down it."""
    def back_at(z):
        hit = tree.ray_cast(Vector((0.0, 1.0, float(z))), Vector((0, -1, 0)))[0]
        return hit.y if hit is not None else 0.11
    back_z = np.linspace(neck - 0.26, neck, 14)
    back_y = np.array([back_at(z) for z in back_z])

    def hood_f(p):
        p = np.asarray(p, float)
        x, y, z = np.abs(p[..., 0]), p[..., 1], p[..., 2]
        a, c = neck - 0.012, neck - 0.245
        t = np.clip((a - z) / (a - c), 0, 1)
        lie = np.interp(z, back_z, back_y) + 0.013
        flap = smax(smax(x - (0.128 - 0.098 * t ** 1.5), np.abs(y - lie) - 0.013, 0.012), np.maximum(z - a, c - z), 0.02)
        flap = flap + 0.0030 * gauss(x, 0.007) * (y > lie)
        cowl = np.hypot(np.hypot(x, y - 0.020) - 0.090, z - (neck - 0.004)) - 0.021
        return smin(flap, smax(cowl, -(y - 0.012), 0.035), 0.028)

    hood = sdf.mesh("hood", hood_f, (-0.18, -0.04, 1.26), (0.18, 0.30, 1.62), 0.005 * k)
    sdf.keep_biggest(hood)
    build.paint(hood, 0.97, 0.10)
    return hood


def _cords(name, paths, wide, thick):
    """Cords or straps along paths lying on the cloth — each a list of (point, the cloth's normal there): an oval
    section, `wide` across the cloth, `thick` off it."""
    bs = bmesh.new()
    for path in paths:
        rings = []
        for i, (c, n) in enumerate(path):
            way = (path[min(i + 1, len(path) - 1)][0] - path[max(i - 1, 0)][0]).normalized()
            u = way.cross(n).normalized()
            v = way.cross(u)
            rings.append([bs.verts.new(c + u * (np.cos(t) * wide) + v * (np.sin(t) * thick)) for t in np.linspace(0, 2 * np.pi, 8, endpoint=False)])
        for r0, r1 in zip(rings, rings[1:]):
            for i in range(8):
                bs.faces.new((r0[i], r0[(i + 1) % 8], r1[(i + 1) % 8], r1[i]))
        bs.faces.new(rings[0][::-1])
        bs.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bs, faces=bs.faces)
    obj = bpy.data.objects.new(name, bpy.data.meshes.new(name))
    bs.to_mesh(obj.data)
    bs.free()
    bpy.context.scene.collection.objects.link(obj)
    return obj


def _on_front(tree, x, z, off):
    hit = tree.ray_cast(Vector((float(x), -1.0, float(z))), Vector((0, 1, 0)))[0]
    return None if hit is None else Vector((hit.x, hit.y - off, hit.z))


def _strings(tree, hp):
    """The drawstrings: two cords down the chest, on the cloth."""
    front = hp[(np.abs(hp[:, 0]) < 0.03) & (hp[:, 1] < 0), 2].max()
    ahead = Vector((0, -1, 0))
    paths = []
    for sg in (1.0, -1.0):
        path = [_on_front(tree, 0.022 * sg + 0.004 * sg * n / 14, front - 0.012 - 0.011 * n, 0.0045) for n in range(15)]
        paths.append([(q, ahead) for q in path if q is not None])
    strings = _cords("strings", paths, 0.0030, 0.0030)
    build.paint(strings, 0.86, 0.2)
    return strings


def _lanyard(top, tree, r, k):
    """A lanyard and its badge, a thing of their own on the hung cloth: the strap comes out from under the collar's
    leaf each side of the neck (it rises under the leaf and ends there, out of sight) and runs down the chest to a clip — and the badge hangs from the
    clip, off the cloth. (Two straps that began under the collar's points ended in the air.)"""
    th, line, centre, out = _neckline(top, r)
    ahead, up = Vector((0, -1, 0)), np.array((0.0, 0.0, 1.0))
    low = 1.226                                                     # where the straps meet at the clip
    paths = []
    for sg in (1.0, -1.0):
        side = np.nonzero((th * sg > np.radians(38.0)) & (th * sg < np.radians(52.0)))[0]
        side = side[np.argsort(np.abs(th[side]))]                   # from the front round to the nape
        first = line[side[0]]
        zs = np.linspace(low, first[2] - 0.006, 30)
        xs = np.interp(zs, [low, 1.30, 1.41, first[2]], [0.0035, 0.024, 0.041, abs(first[0])])
        path = [(q, ahead) for q in (_on_front(tree, sg * x, z, 0.0022) for x, z in zip(xs, zs)) if q is not None]
        path += [(Vector(line[i] + out[i] * 0.0015 + up * 0.001), Vector(out[i])) for n, i in enumerate(side)]
        paths.append(path)
    lanyard = _cords("lanyard", paths, 0.0055, 0.0011)
    build.paint(lanyard, 1.0, 0.25)
    at = _on_front(tree, 0.0, 1.165, 0.0)
    y = at.y - 0.0065                                               # (the badge hangs clear of the cloth)

    def badge_f(p):
        plate = sdf.box(p, (0.0, y, 1.165), (0.027, 0.0016, 0.040), 0.003)
        clip = sdf.box(p, (0.0, y - 0.0012, low - 0.010), (0.0065, 0.0026, 0.013), 0.002)       # a metal clip the straps end in
        return np.minimum(plate, clip)
    badge = sdf.mesh("badge", badge_f, (-0.04, y - 0.012, 1.11), (0.04, y + 0.012, 1.25), 0.0011 * k)
    gp = sdf.points_of(badge)
    clip = (gp[:, 2] > 1.2055) | ((np.abs(gp[:, 0]) < 0.0065) & (gp[:, 2] > 1.196) & (gp[:, 1] < y - 0.0012))
    photo = (np.abs(gp[:, 0] + 0.006) < 0.012) & (np.abs(gp[:, 2] - 1.174) < 0.014)
    lines = (gp[:, 2] < 1.154) & (np.sin(gp[:, 2] * 900) > 0.2) & (np.abs(gp[:, 0]) < 0.02)
    col = np.where(photo[:, None], (0.25, 0.3, 0.38), np.where(lines[:, None], (0.3, 0.3, 0.32), (0.86, 0.86, 0.84)))
    col = np.where(clip[:, None], (0.55, 0.56, 0.58), col)
    build.paint(badge, col, np.where(clip, 0.8, 0.55))
    return lanyard, badge


def _neckline(top, r, turns=96):
    """The hung neckline as a smooth closed curve: the angle round the neck of each of its points (0 in front, ±pi
    behind), the points, their centre and the way out from the neck at each."""
    hp = _points(top.data)
    edge = np.zeros(len(hp), bool)
    bm = bmesh.new()
    bm.from_mesh(top.data)
    for v in bm.verts:
        edge[v.index] = v.is_boundary
    bm.free()
    ring = hp[edge & (r[:, 2] > 1.40) & (np.abs(r[:, 0]) < 0.12)]
    centre = ring.mean(0)
    ang = np.arctan2(ring[:, 0] - centre[0], -(ring[:, 1] - centre[1]))
    order = np.argsort(ang)
    ang, ring = ang[order], ring[order]
    th = np.linspace(-np.pi, np.pi, turns, endpoint=False) + np.pi / turns
    pa = np.concatenate([ang[-8:] - 2 * np.pi, ang, ang[:8] + 2 * np.pi])
    line = np.stack([np.interp(th, pa, np.concatenate([ring[-8:, i], ring[:, i], ring[:8, i]])) for i in range(3)], 1)
    for _ in range(10):
        line = 0.5 * line + 0.25 * (np.roll(line, 1, 0) + np.roll(line, -1, 0))
    out = line - centre
    out[:, 2] = 0
    out /= np.linalg.norm(out, axis=1, keepdims=True)
    return th, line, centre, out


def _crew(top, tree, r, b, c, tint, k, high=0.021, turns=96):
    """A crew neck's ribbed band, knitted apart and sewn on as a real one is: a strip of rib round the hung neckline,
    its seam just under the cloth's edge, rising and turning in to lie on the neck a few millimetres off it all round
    (the cloth's own edge, cut and drawn in, stood off the neck with a gap behind and ran in a saw). Ribs along it."""
    th, line, centre, out = _neckline(top, r, turns)
    up = np.array((0.0, 0.12, 1.0)) / np.hypot(0.12, 1.0)                       # (the neck leans forward)
    neck = lambda q: np.minimum(trunk.neck(_mx(q), b), trunk.trunk(_mx(q), b))
    rows = []
    def on_cloth(q, lift):
        hit, normal, _, _ = tree.find_nearest(Vector(q))
        return np.array(hit + normal * lift) if hit is not None else q
    for i in range(turns):
        p, o = line[i], out[i]
        seam = on_cloth(p - up * 0.015, 0.0015)                                # sewn on 15 mm below the cloth's edge …
        cover = on_cloth(p - up * 0.003, 0.0035) + up * 0.002                  # … over the edge, its cut and turned lip under the band
        top_ = p + up * high
        for _ in range(12):                                                    # the top edge on the neck, 3 mm off
            top_ = top_ - o * (float(neck(top_[None])[0]) - 0.003)
        mid = 0.5 * (cover + top_) + o * 0.0020                                # (a rib band rounds out a little)
        rows.append([p - up * 0.010 - o * 0.004, seam, cover, mid, top_])
    rows = np.array(rows)
    nrow = rows.shape[1]
    for j in range(1, nrow):                                                   # evened round the neck
        for _ in range(6):
            rows[:, j] = 0.5 * rows[:, j] + 0.25 * (np.roll(rows[:, j], 1, 0) + np.roll(rows[:, j], -1, 0))
    cb = bmesh.new()
    grid = [[cb.verts.new(rows[i, j]) for j in range(nrow)] for i in range(turns)]
    for i in range(turns):
        for j in range(nrow - 1):
            cb.faces.new((grid[i][j], grid[(i + 1) % turns][j], grid[(i + 1) % turns][j + 1], grid[i][j + 1]))
    me = bpy.data.meshes.new("band")
    cb.to_mesh(me)
    cb.free()
    band = bpy.data.objects.new("band", me)
    bpy.context.scene.collection.objects.link(band)
    centre_v = Vector(centre)
    if sum((pp.normal.dot(pp.center - centre_v) for pp in me.polygons)) < 0:
        me.flip_normals()
    sb = band.modifiers.new("Subdivision", "SUBSURF")
    sb.levels = sb.render_levels = 2
    so = band.modifiers.new("Solidify", "SOLIDIFY")
    so.thickness, so.offset, so.use_even_offset = 0.0035, -1.0, True                # (inward, towards the neck)
    dg = bpy.context.evaluated_depsgraph_get()
    done = bpy.data.meshes.new_from_object(band.evaluated_get(dg))
    band.modifiers.clear()
    band.data = done
    bp = sdf.points_of(band)
    ang = np.arctan2(bp[:, 0] - centre[0], -(bp[:, 1] - centre[1]))
    ribs = 0.86 + 0.08 * np.sin(ang * 110)                                     # the ribs run up the band
    sdf.set_points(band, bp + build.normals_of(band) * (0.0005 * np.sin(ang * 110))[:, None])
    build.paint(band, (ribs * (0.97 + 0.05 * build.noise(bp, 240)))[:, None] * np.array(tint)[None, :], c.gloss)
    return band


LEAF_OVER = 0.006                                                      # how far a collar's leaf keeps off the cloth (_collar)


def _collar(top, tree, r, c, tint, stand=0.020, turns=96):
    """A shirt's collar, built on the hung neckline itself: a stand rising from it round the neck, open in front, and a
    leaf folded out and down over the stand, short behind and running to a point each side of the opening."""
    th, line, centre, out = _neckline(top, r, turns)
    up = np.array((0.0, 0.10, 1.0)) / np.hypot(0.10, 1.0)                       # (the neck leans forward: the stand with it)
    a = np.abs(th)
    gap = np.radians(7.0)
    # the leaf's length: short behind, longest at its front edge — a point collar: the front edge and the outer edge
    # meet in a corner (longest a hand round from the front, the leaf ended in a rounded tab, a schoolgirl's collar)
    length = 0.036 + 0.036 * (1.0 - np.clip((a - gap) / np.radians(62.0), 0.0, 1.0)) ** 1.3
    rows = []
    for i in range(turns):
        p, o = line[i], out[i]
        h = stand * (0.80 + 0.20 * _step(a[i], 0.3, 1.6))                      # (a little lower in front)
        fall = length[i]
        prof = [p - up * 0.012 + o * 0.0005, p + o * 0.0010, p + up * h * 0.6 - o * 0.0035, p + up * h - o * 0.0065,       # the stand, from inside the neckline
                p + up * (h + 0.0030) - o * 0.0020,                                                                       # the fold
                p + up * (h - fall * 0.45) + o * (0.0040 + 0.06 * fall), p + up * (h - fall) + o * (0.0085 + 0.20 * fall)]   # the leaf
        rows.append(prof)
    rows = np.array(rows)
    # the points spread: the leaf's lower part is turned round the neck away from the opening (its front edge runs down
    # and out from the stand, as a collar's does, not straight down)
    for j, turn in ((5, np.radians(3.0)), (6, np.radians(7.0))):
        dt = turn * np.clip(1.0 - (a - gap) / np.radians(45.0), 0.0, 1.0) * np.sign(th)
        q = rows[:, j] - centre
        ca, sa = np.cos(dt), np.sin(dt)
        rows[:, j, 0] = centre[0] + q[:, 0] * ca - q[:, 1] * sa         # (the angle as _neckline's: atan2(x, -y))
        rows[:, j, 1] = centre[1] + q[:, 1] * ca + q[:, 0] * sa
    # the leaf lies on the cloth, never in it, and over what lies on the cloth under it: a lanyard runs round the neck in
    # the fold (its cord 1.1 mm thick, 1–2 mm over the cloth) — held 3.5 mm off, the subdivided leaf came down to a
    # millimetre over the cord and any build's shape put the cord through it: orange shards at the collar's points
    for i in range(turns):
        for j in (5, 6):
            hit, normal, _, _ = tree.find_nearest(Vector(rows[i, j]))
            if hit is None:
                continue
            off = Vector(rows[i, j]) - hit
            if (off - normal * off.dot(normal)).length < 0.004 and off.dot(normal) < LEAF_OVER:   # (over the cloth, not past its edge)
                rows[i, j] = np.array(hit + normal * LEAF_OVER)
    cb = bmesh.new()
    grid = [[cb.verts.new(rows[i, j]) for j in range(7)] for i in range(turns)]
    for i in range(turns - 1):
        if th[i] < 0 < th[i + 1]:                                              # open in front
            continue
        for j in range(6):
            if j >= 3 and (min(a[i], a[i + 1]) < gap):                         # the leaf starts beside the opening
                continue
            cb.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    for j in range(6):                                                         # (closed behind, where the angle wraps)
        cb.faces.new((grid[-1][j], grid[0][j], grid[0][j + 1], grid[-1][j + 1]))
    bmesh.ops.delete(cb, geom=[v for v in cb.verts if not v.link_faces], context="VERTS")
    bmesh.ops.recalc_face_normals(cb, faces=cb.faces)
    me = bpy.data.meshes.new("collar")
    cb.to_mesh(me)
    cb.free()
    collar = bpy.data.objects.new("collar", me)
    bpy.context.scene.collection.objects.link(collar)
    # the cloth's thickness, then finer
    centre_v = Vector(centre + np.array((0, 0, 0.02)))
    if sum((p.normal.dot(p.center - centre_v) for p in me.polygons)) < 0:
        me.flip_normals()
    # (finer first, then the thickness: a thin shell rounded by the subdivision afterwards was a 5 mm cardboard with a
    # tube for an edge and round points; this way the edge is a crisp strip and the points stay corners)
    sb = collar.modifiers.new("Subdivision", "SUBSURF")
    sb.levels = sb.render_levels = 2
    sb.boundary_smooth = "PRESERVE_CORNERS"
    so = collar.modifiers.new("Solidify", "SOLIDIFY")
    so.thickness, so.offset, so.use_even_offset = 0.0032, 1.0, True
    dg = bpy.context.evaluated_depsgraph_get()
    done = bpy.data.meshes.new_from_object(collar.evaluated_get(dg))
    collar.modifiers.clear()
    collar.data = done
    cp = sdf.points_of(collar)
    build.paint(collar, (0.97 + 0.05 * build.noise(cp, 240))[:, None] * np.array(tint)[None, :], c.gloss)
    return collar
