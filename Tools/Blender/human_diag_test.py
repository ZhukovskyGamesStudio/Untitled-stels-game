"""The stand's own tests: every measure of humanlib/measure.py on meshes made for it, where the answer is known
beforehand. Until these pass, no number of human_diag.py is to be used for a decision (Tools/human_quality.sh runs them
first and stops on a failure).

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_diag_test.py -- [<report.json>]
"""
import json
import math
import os
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from humanlib import anim, body, build, clothes, measure as M, skin  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
RESULTS, NOW = [], [""]


def check(what, got, want, tol=0.0):
    """One known answer: the number (within the tolerance named here, beforehand) or the thing itself."""
    ok = abs(got - want) <= tol if isinstance(want, (int, float)) and not isinstance(want, bool) and got is not None else got == want
    RESULTS.append(dict(test=NOW[0], what=what, got=got if isinstance(got, (int, float, str, bool, type(None))) else str(got), want=want if isinstance(want, (int, float, str, bool)) else str(want),
                        tolerance=tol, ok=bool(ok)))
    if not ok:
        print(f"TEST FAIL {NOW[0]}: {what}: got {got}, want {want} ± {tol}")


# --------------------------------------------------------------------------- made meshes

def plane(size=0.1, n=10, z=0.0, up=True, hole=None):
    """A square sheet in xy about the origin, faces up; `hole`: no faces where hole(x, y) of the cell's middle."""
    g = np.linspace(-size / 2, size / 2, n + 1)
    co = np.array([(x, y, z) for y in g for x in g])
    t = []
    for j in range(n):
        for i in range(n):
            if hole and hole((g[i] + g[i + 1]) / 2, (g[j] + g[j + 1]) / 2):
                continue
            a, b, c, d = j * (n + 1) + i, j * (n + 1) + i + 1, (j + 1) * (n + 1) + i + 1, (j + 1) * (n + 1) + i
            t += [(a, b, c), (a, c, d)]
    t = np.array(t, int)
    return co, t if up else t[:, ::-1]


def box(lo, hi):
    lo, hi = np.array(lo, float), np.array(hi, float)
    co = np.array([[(lo, hi)[k >> i & 1][i] for i in range(3)] for k in range(8)])
    q = [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]
    return co, np.array([t for a, b, c, d in q for t in ((a, b, c), (a, c, d))])


def tube(r, z0, z1, n=96, rows=40, top=None, low=None):
    """A closed can about z, faces out (`top`, `low`: its upper and lower end by angle instead of z1 and z0)."""
    th = np.arange(n) * 2 * math.pi / n
    co = [(r * math.cos(t), r * math.sin(t), (low(t) if low else z0) + ((top(t) if top else z1) - (low(t) if low else z0)) * k / rows) for k in range(rows + 1) for t in th]
    t = []
    for k in range(rows):
        for i in range(n):
            a, b = k * n + i, k * n + (i + 1) % n
            t += [(a, b, b + n), (a, b + n, a + n)]
    lo, hi = len(co), len(co) + 1
    co += [(0, 0, z0), (0, 0, min(c[2] for c in co[rows * n:]))]
    for i in range(n):
        t += [(lo, (i + 1) % n, i), (hi, rows * n + i, rows * n + (i + 1) % n)]
    return np.array(co), np.array(t)


def covered_by(inner, outers, **kw):
    s = M.Surface(*inner)
    smp = M.Samples(s.co, s.tris, per_mm2=0.5)
    c = M.cover(*smp.place(s), M.merged([M.Surface(*o) for o in outers]), **kw)
    stats, rows = M.coverage(smp, c, s.links)
    return stats, rows, c, smp


AREA = 100.0 * 100.0        # the test sheet's, mm²
BIG = dict(size=0.2, n=20)  # (a layer wider than the sheet under it: no edge of its own in play)


def states(c):
    return {M.STATES[k] for k in np.unique(c["state"])}


# --------------------------------------------------------------------------- 11.1 / 11.2: one layer under another

def test_covered():
    st, _, c, _ = covered_by(plane(), [plane(z=0.005, **BIG)])
    check("states", states(c), {"covered"})
    check("exposed mm²", st["exposed_area_mm2"], 0.0)
    check("covered mm²", st["covered_area_mm2"], AREA, 0.5)
    check("gap mm", float(np.median(c["gap"])) * 1e3, 5.0, 0.01)
    check("distance mm", float(c["distance"].max()) * 1e3, 5.0, 0.01)


def test_out_by_1_mm():
    st, _, c, _ = covered_by(plane(z=0.001), [plane(**BIG)])
    check("states", states(c), {"penetrating"})
    check("significant mm²", st["exposed_area_mm2"], 0.0)
    check("shallow mm²", st["shallow_area_mm2"], AREA, 0.5)
    check("depth mm", st["max_penetration_mm"], 1.0, 0.01)


def test_out_by_0_3_mm():
    st, _, _, _ = covered_by(plane(z=0.0003), [plane(**BIG)])
    check("shallow mm² (under half a millimetre: not written down)", st["shallow_area_mm2"], 0.0)
    check("depth mm", st["max_penetration_mm"], 0.3, 0.01)


def test_out_by_2_mm():
    st, rows, c, _ = covered_by(plane(z=0.002), [plane(**BIG)])
    check("states", states(c), {"penetrating"})
    check("exposed mm²", st["exposed_area_mm2"], AREA, 0.5)
    check("penetrating mm²", st["penetrating_area_mm2"], AREA, 0.5)
    check("depth mm", st["max_penetration_mm"], 2.0, 0.01)
    check("clusters", len(rows), 1)


def test_hole_in_the_layer():
    """An 80 × 80 mm hole 5 mm over the sheet: bare through it, two holes are two defects."""
    st, rows, c, _ = covered_by(plane(), [plane(z=0.005, hole=lambda x, y: abs(x) < 0.04 and abs(y) < 0.04, **BIG)])
    check("exposed mm²", st["exposed_area_mm2"], 6400.0, 64.0)
    check("states", states(c), {"covered", "exposed"})
    check("penetrating mm²", st["penetrating_area_mm2"], 0.0)
    check("clusters", len(rows), 1)
    st, rows, _, _ = covered_by(plane(), [plane(z=0.005, hole=lambda x, y: 0.01 < abs(x) < 0.04 and abs(y) < 0.02, **BIG)])
    check("two holes mm²", st["exposed_area_mm2"], 2400.0, 60.0)
    check("two holes: clusters", len(rows), 2)
    check("two holes: the larger, mm²", st["largest_cluster_mm2"], 1200.0, 40.0)


def test_hole_between_vertices():
    """A sheet of two triangles with no vertex at the hole: the old count, by vertices alone, saw nothing."""
    inner = plane(n=1)
    st, _, c, smp = covered_by(inner, [plane(z=0.005, hole=lambda x, y: abs(x) < 0.02 and abs(y) < 0.02, **BIG)])
    corners = smp.area == 0
    check("bare corners", int(M.open_to_eye(c)[corners].sum()), 0)
    check("exposed mm²", st["exposed_area_mm2"], 1600.0, 80.0)


def test_crossing_layers():
    """A sheet through another at a slope: out of it on one side of the line x = 0."""
    co, t = plane(n=20)
    co = co.copy()
    co[:, 2] = co[:, 0] * 0.1                                            # ± 5 mm at the edges
    st, _, c, _ = covered_by((co, t), [plane(**BIG)])
    check("states", states(c) - {"exposed"}, {"covered", "penetrating"})
    # more than 1.5 mm out: from x = 15 mm on, 35 of 100 mm
    check("exposed mm²", st["exposed_area_mm2"], 3500.0, 60.0)
    check("depth mm", st["max_penetration_mm"], 5.0, 0.05)
    x = M.crossings(M.Surface(co, t), M.Surface(*plane(**BIG)))
    check("the cut's length mm", float(x["length_mm"].sum()), 100.0, 1.0)


def test_farther_than_reach():
    """70 mm apart is past the 60 mm reach: bare, never covered — on either side of it."""
    for z, side in ((0.07, "over it"), (-0.07, "under it")):
        st, _, c, _ = covered_by(plane(), [plane(z=z, **BIG)])
        check(f"layer 70 mm {side}: states", states(c), {"no_surface_nearby"})
        check(f"layer 70 mm {side}: exposed mm²", st["exposed_area_mm2"], AREA, 0.5)
        check(f"layer 70 mm {side}: covered mm²", st["covered_area_mm2"], 0.0)
        check(f"layer 70 mm {side}: the distance kept, mm", float(c["distance"].min()) * 1e3, 70.0, 0.01)
    # (closed round it as a garment is: the same)
    st, _, c, _ = covered_by(box((-0.02,) * 3, (0.02,) * 3), [box((-0.09,) * 3, (0.09,) * 3)])
    check("a box 70 mm inside a box: states", states(c), {"no_surface_nearby"})


def test_nothing_there():
    st, _, c, _ = covered_by(plane(), [(np.zeros((0, 3)), np.zeros((0, 3), int))])
    check("states", states(c), {"no_surface_nearby"})
    check("exposed mm²", st["exposed_area_mm2"], AREA, 0.5)


def test_layer_between():
    """Out of the outer layer but under another one: hidden (a shirt's collar in a vest's neck)."""
    st, _, _, _ = covered_by(plane(z=0.004), [plane(**BIG)])
    check("without it, exposed mm²", st["exposed_area_mm2"], AREA, 0.5)
    st, _, c, _ = covered_by(plane(z=0.004), [plane(**BIG), plane(z=0.008, **BIG)])
    check("with it, exposed mm²", st["exposed_area_mm2"], 0.0)


def test_double_shell():
    """Under a 5 mm shell (a vest) whose inner wall faces the skin: covered, though the nearest wall faces it."""
    shell = box((-0.1, -0.1, 0.003), (0.1, 0.1, 0.008))
    st, _, c, _ = covered_by(plane(), [shell])
    check("states", states(c), {"covered"})
    check("reason", {M.REASONS[k] for k in np.unique(c["reason"])}, {"a sheet of the outer layer lies over it"})
    st, _, c, _ = covered_by(plane(z=0.011), [shell])
    check("3 mm out of it: exposed mm²", st["exposed_area_mm2"], AREA, 0.5)
    check("3 mm out of it: depth mm", st["max_penetration_mm"], 3.0, 0.01)


def test_beside_another_limb():
    """Skin out of its sleeve and facing the garment's thick body beside it: that is no cover."""
    sleeve, trunk = plane(z=-0.003, **BIG), box((-0.2, -0.2, 0.02), (0.2, 0.2, 0.25))
    st, _, c, _ = covered_by(plane(), [sleeve, trunk])
    check("states", states(c), {"penetrating"})
    check("exposed mm²", st["exposed_area_mm2"], AREA, 0.5)


def test_unknown():
    co, t = plane(z=-0.005, **BIG)
    t = t.copy()
    t[::2] = t[::2, ::-1]                                                # (half of the faces turned over: no side to tell)
    st, _, c, _ = covered_by(plane(), [(co, t)])
    check("states", states(c), {"unknown"})
    check("unknown mm²", st["unknown_area_mm2"], AREA, 0.5)
    check("covered mm²", st["covered_area_mm2"], 0.0)


def test_density():
    """The same hole on sheets of 8 and of 3200 triangles: one area."""
    hole = plane(z=0.005, hole=lambda x, y: abs(x) < 0.03 and abs(y) < 0.03, **BIG)
    for n in (2, 10, 40):
        st, _, _, _ = covered_by(plane(n=n), [hole])
        check(f"{2 * n * n} triangles: exposed mm²", st["exposed_area_mm2"], 3600.0, 80.0)


# --------------------------------------------------------------------------- 1.4: triangles that cut each other

def test_crossings():
    a = M.Surface(np.array([(-1, -1, 0), (1, -1, 0), (0, 1, 0.0)]) * 0.01, [(0, 1, 2)])
    b = M.Surface(np.array([(0, 0, -0.5), (0, 0, 0.5), (0, -3, 0.0)]) * 0.01, [(0, 1, 2)])
    x = M.crossings(a, b)
    check("one pair", len(x["pairs"]), 1)
    check("the cut, mm", float(x["length_mm"][0]), 10.0, 0.01)
    check("the depth, mm", float(x["depth_mm"][0]), 5.0, 0.01)
    check("its middle, mm from (0, -5, 0)", float(np.linalg.norm(x["points"][0].mean(0) - (0, -0.005, 0))) * 1e3, 0.0, 0.01)
    apart = M.Surface(b.co + (0.03, 0, 0), b.tris)
    check("apart: none", len(M.crossings(a, apart)["pairs"]), 0)
    near = M.Surface(np.array([(-1, -1, 0.02), (1, -1, 0.02), (0, 1, 0.02)]) * 0.01, [(0, 1, 2)])
    check("0.2 mm over each other: none", len(M.crossings(a, near)["pairs"]), 0)


def test_contact_or_cut():
    co, t = box((-0.02, -0.02, 0), (0.02, 0.02, 0.02))
    floor = M.Surface(*plane(size=0.1, n=1))
    for deep, want in ((0.0002, False), (0.003, True)):
        s = M.crossing_stats(M.crossings(M.Surface(co - (0, 0, deep), t), floor))
        check(f"a box {deep * 1e3} mm into a floor is a cut", s["intersection_count"] > 0, want)
        check(f"a box {deep * 1e3} mm into a floor: depth mm", s["max_intersection_depth_mm"], deep * 1e3, 0.01)


def test_self_crossing():
    s = M.Surface(*plane(n=10))
    check("a flat sheet", len(M.crossings(s)["pairs"]), 0)
    co, t = box((-0.02,) * 3, (0.02,) * 3)
    check("a box (its neighbours touch)", len(M.crossings(M.Surface(co, t))["pairs"]), 0)
    two = np.concatenate([co, co + (0.03, 0.005, 0.005)])
    x = M.crossings(M.Surface(two, np.concatenate([t, t + 8])))
    check("a mesh of two boxes 10 mm into each other cuts itself", len(x["pairs"]) > 0, True)
    seen = set(map(tuple, x["pairs"].tolist()))
    check("… already so at rest: not counted", len(M.crossings(M.Surface(two, np.concatenate([t, t + 8])), skip=seen)["pairs"]), 0)


# --------------------------------------------------------------------------- 1.5: the ankle

KNEE, ANKLE = (0, 0, 0.5), (0, 0, 0.1)


def fit(leg, shoe):
    return M.ankle_fit(M.Surface(*leg), M.Surface(*shoe), KNEE, ANKLE)


def test_seen():
    """An eye sees the floor of an open cup, none the floor of a closed can, and the skin under a far board from the side."""
    up = np.array([[0.0, 0.0, 1.0]])
    floor = np.array([[0.0, 0.0, 0.01]])
    co, t = tube(0.05, 0.0, 0.1)
    wall = M.Surface(co, t[:2 * 96 * 40])                                     # (the wall alone: no caps)
    lid = np.array([(-0.1, -0.1, 0.1), (0.1, -0.1, 0.1), (0.1, 0.1, 0.1), (-0.1, 0.1, 0.1)])
    two = np.array([(0, 1, 2), (0, 2, 3)])
    check("the floor of a cup", bool(M.seen(floor, up, [wall])[0]), True)
    check("the floor of a can with a lid", bool(M.seen(floor, up, [wall, M.Surface(lid, two)])[0]), False)
    check("the cup's middle, sideways only", bool(M.seen(np.array([[0.0, 0.0, 0.05]]), np.array([[1.0, 0.0, 0.0]]), [wall], off=40)[0]), False)
    check("under a board 100 mm off", bool(M.seen(np.zeros((1, 3)), up, [M.Surface(lid, two)])[0]), True)


def test_bare_inside():
    """A floor 100 mm under the lid of a closed can: no cover within reach, and no eye to see it — told apart, not exposed."""
    s = M.Surface(*plane(0.02))
    smp = M.Samples(s.co, s.tris)
    at, way, ok = smp.place(s)
    can = M.Surface(*tube(0.05, -0.05, 0.1))
    c = M.cover(at, way, ok, can, reach=0.03)
    check("as open air", M.coverage(smp, c, s.links)[0]["unseen_area_mm2"], 0.0)
    bare = M.open_to_eye(c)
    shut = bare.copy()
    shut[bare] = ~M.seen(at[bare], way[bare], [can])
    a, b = M.coverage(smp, c, s.links)[0], M.coverage(smp, c, s.links, shut)[0]
    check("seen by none", b["exposed_area_mm2"], 0.0)
    check("kept apart, all of it", b["unseen_area_mm2"], a["exposed_area_mm2"], 0.2)


def test_ankle_over():
    f = fit(tube(0.06, 0.08, 0.5), tube(0.045, 0.0, 0.14))
    check("overlap mm", f["axial_overlap_min_mm"], 60.0, 0.5)
    check("gap mm", f["radial_gap_median_mm"], 15.0, 0.1)
    check("open mm²", f["open_area_mm2"], 0.0)
    check("shoe out mm²", f["shoe_out_area_mm2"], 0.0)


def test_ankle_slanted_cap():
    """A hem closed inside by a cap that leans 20° is still no wall: the gap is the walls', nothing of the shoe is out."""
    f = fit(tube(0.06, 0.08, 0.5, top=None, low=lambda t: 0.08 + 0.02 * math.cos(t)), tube(0.045, 0.0, 0.14))
    check("gap mm", f["radial_gap_min_mm"], 15.0, 0.1)
    check("shoe out mm²", f["shoe_out_area_mm2"], 0.0)


def test_ankle_bare():
    """20 mm of air all round: 2π · 52.5 · 20 mm² (the radius between the two walls')."""
    f = fit(tube(0.06, 0.16, 0.5), tube(0.045, 0.0, 0.14))
    check("overlap mm", f["axial_overlap_max_mm"], -20.0, 0.5)
    check("open mm²", f["open_area_mm2"], 2 * math.pi * 52.5 * 20, 150)
    check("open round %", f["open_angle_percent"], 100.0)


def test_ankle_bare_on_one_side():
    """A hem cut high over a quarter of the shin: the cloth's lowest is under the shoe's highest (the old measure's
    'overlap' of +40 mm), and the quarter stands bare."""
    f = fit(_high_hem(), tube(0.045, 0.0, 0.14))
    check("overlap, the most, mm", f["axial_overlap_max_mm"], 40.0, 0.5)
    check("overlap, the least, mm", f["axial_overlap_min_mm"], -30.0, 0.5)
    check("open round %", f["open_angle_percent"], 25.0, 4.2)


def _high_hem():
    """The can upside down: its upper end (by angle) turned to the bottom."""
    top = lambda t: 0.40 if (t % (2 * math.pi)) >= math.pi / 2 else 0.33
    co, t = tube(0.06, 0.0, 0.40, top=top)
    co = co * (1, -1, -1) + (0, 0, 0.5)
    return co, t


def test_ankle_shoe_out():
    f = fit(tube(0.045, 0.08, 0.5), tube(0.050, 0.0, 0.14))
    check("shoe out, mm", f["shoe_out_max_mm"], 5.0, 0.1)
    check("overlap is there all the same, mm", f["axial_overlap_min_mm"], 60.0, 4.0)
    check("shoe out mm²", f["shoe_out_area_mm2"], 2 * math.pi * 50 * 60, 2 * math.pi * 50 * 5)


# --------------------------------------------------------------------------- 11.3: deformation

def shape(move, n=10, kind="skin", carried=None):
    co, t = plane(n=n)
    L = M.Links(t, len(co))
    new = move(co.copy())
    d, faces, r, ratio = M.deformation(co, new, L, kind, carried)
    return d, faces, L


def test_rigid():
    a = math.radians(140)
    R = np.array([(1, 0, 0), (0, math.cos(a), -math.sin(a)), (0, math.sin(a), math.cos(a))])
    co, t = plane()
    _, n0 = M.face_normals(co, t)
    d, _, _ = shape(lambda c: c @ R.T + (0.1, 0.2, 0.3), carried=n0 @ R.T)
    check("edge max", d["edge_max"], 1.0, 0.001)
    check("edge min", d["edge_min"], 1.0, 0.001)
    check("damaged mm²", d["damaged_area_mm2"], 0.0)
    check("turned over", d["inverted_tris"], 0)


def test_uniform_scale():
    d, _, _ = shape(lambda c: c * 1.2)
    check("edge p50", d["edge_p50"], 1.2, 0.001)
    check("edge p99", d["edge_p99"], 1.2, 0.001)
    check("area p50", d["area_p50"], 1.44, 0.001)
    check("damaged mm²", d["damaged_area_mm2"], 0.0)


def test_stretch_one_way():
    """Twice as long along x: of 320 edges 110 along x at 2, 110 along y at 1, 100 slanted at √2.5."""
    d, faces, L = shape(lambda c: c * (2, 1, 1))
    check("edges", d["edges"], 320)
    check("edges over 1.6 (along x)", d["edges_over_1_6"], 110)
    check("edges over 1.35 (x and slanted)", d["edges_over_1_35"], 210)
    check("edge max", d["edge_max"], 2.0, 0.001)
    check("slanted", d["edge_p50"], math.sqrt(2.5), 0.001)
    check("stretched mm² (every face has an edge along x)", d["stretched_area_mm2"], AREA, 0.5)
    check("one area", len(M.clusters(faces["stretched"], L)), 1)
    d, _, _ = shape(lambda c: c * (0.4, 1, 1))
    check("squeezed edges", d["edges_under_0_45"], 110)
    check("area p50", d["area_p50"], 0.4, 0.001)


def test_collapse():
    """One corner of the sheet's corner triangle pulled onto the opposite side: one triangle of no area, one thin."""
    co = np.array([(0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0.0)]) * 0.01
    t = np.array([(0, 1, 2), (1, 3, 2)])
    new = co.copy()
    new[0] = (0.005, 0.005, 0)
    d, faces, _, _ = M.deformation(co, new, M.Links(t, 4))
    check("collapsed", d["collapsed_tris"], 1)
    check("degenerate", d["degenerate_tris"], 1)
    check("collapsed mm²", d["collapsed_area_mm2"], 50.0, 0.1)
    new[0] = (0.0045, 0.0045, 0)                                          # (a tenth of its height left: collapsed, not dead)
    d, _, _, _ = M.deformation(co, new, M.Links(t, 4))
    check("at 10 %: collapsed", d["collapsed_tris"], 1)
    check("at 10 %: degenerate", d["degenerate_tris"], 0)
    new[0] = (0.004, 0.004, 0)
    check("at 20 %: not collapsed", M.deformation(co, new, M.Links(t, 4))[0]["collapsed_tris"], 0)


def test_turned_over():
    co = np.array([(0, 0, 0), (1, 0, 0), (0, 1, 0), (1, 1, 0.0)]) * 0.01
    t = np.array([(0, 1, 2), (1, 3, 2)])
    new = co.copy()
    new[0] = (0.01, 0.01, 0)                                               # (the corner pulled across to the far side)
    d, faces, _, _ = M.deformation(co, new, M.Links(t, 4))
    check("turned over", d["inverted_tris"], 1)
    check("turned over mm²", d["inverted_area_mm2"], 50.0, 0.1)
    check("its area is whole: not collapsed", d["collapsed_tris"], 0)


def test_one_edge_or_an_area():
    """A spike at one vertex and a torn band: the same worst edge, told apart by the area."""
    n = 20
    mid = (n + 1) * (n // 2) + n // 2

    def spike(c):
        c[mid, 2] = 0.05
        return c
    d1, f1, L = shape(spike, n=n)
    g1 = M.clusters(f1["stretched"], L)
    check("the spike: one cluster", len(g1), 1)
    check("the spike: mm² (the 6 faces round it)", d1["stretched_area_mm2"], 6 * 12.5, 0.1)

    def bands(c):                                                          # (two bands, 25 mm each, pulled to three times their length)
        x = c[:, 0] + 0.05
        c[:, 0] = x + 2 * (np.clip(x, 0.01, 0.035) - 0.01) + 2 * (np.clip(x, 0.06, 0.085) - 0.06)
        return c
    d2, f2, L = shape(bands, n=n)
    g2 = M.clusters(f2["stretched"], L)
    check("two bands: clusters", len(g2), 2)
    check("two bands: mm²", d2["stretched_area_mm2"], 5000.0, 1.0)
    check("two bands: percent", d2["damaged_area_percent"], 50.0, 0.1)


# --------------------------------------------------------------------------- 11.4: weights

BONES = ["hips", "spine", "chest", "arm.L", "arm.R"]


def weights_of(rows, n=10, size=0.1, at=0.0):
    co, t = plane(size=size, n=n)
    co = co + (at, 0, 0)
    W = np.array([rows(i, c) for i, c in enumerate(co)], float)
    return M.weight_stats(W, BONES, co, M.Links(t, len(co)))[0]


def test_weights():
    d = weights_of(lambda i, c: (1, 0, 0, 0, 0))
    check("one bone: influences", d["influences"]["1"], 121)
    check("one bone: faults", (d["unweighted"], d["over_four"], d["off_one"], d["other_side"], d["jumps_over_0_5"]), (0, 0, 0, 0, 0))
    d = weights_of(lambda i, c: (.25, .25, .25, .25, 0), at=0.1)
    check("four bones", (d["influences"]["4"], d["over_four"]), (121, 0))
    d = weights_of(lambda i, c: (.2, .2, .2, .2, .2) if i < 7 else (1, 0, 0, 0, 0))
    check("five bones on seven vertices", d["over_four"], 7)
    d = weights_of(lambda i, c: (0,) * 5 if i < 3 else (1, 0, 0, 0, 0))
    check("no weights on three", (d["unweighted"], d["off_one"]), (3, 0))
    d = weights_of(lambda i, c: (.5, .45, 0, 0, 0) if i < 11 else (.5, .495, 0, 0, 0))
    check("a sum of 0.95 on eleven (0.995 is let be)", d["off_one"], 11)


def test_weights_sides():
    """The left arm's bone on a sheet over the middle: wrong on the right beyond 20 mm — x of -48, -38, -28 mm."""
    d = weights_of(lambda i, c: (0, 0, 0, 1, 0), at=0.002)
    check("the left bone on the right side", d["other_side"], 3 * 11)
    d = weights_of(lambda i, c: (0, 0, 0, 0, 1), at=0.2)
    check("the right bone on the left", d["other_side"], 121)


def test_weights_jumps():
    """A step between two columns: every edge across it — 11 level, 10 slanted."""
    d = weights_of(lambda i, c: (1, 0, 0, 0, 0) if c[0] < 0.001 else (0, 1, 0, 0, 0))
    check("jumps over 0.8", d["jumps_over_0_8"], 21)
    check("their faces' mm² (one column)", d["steep_area_mm2"], 1000.0, 0.5)
    d = weights_of(lambda i, c: (.8, .2, 0, 0, 0) if c[0] < 0.001 else (.2, .8, 0, 0, 0))
    check("a step of 0.6: over 0.5, not 0.8", (d["jumps_over_0_5"], d["jumps_over_0_8"]), (21, 0))


def test_cut():
    full = np.array([(.3, .25, .2, .15, .1), (1, 0, 0, 0, 0)])
    kept = full.copy()
    kept[0, 4] = 0
    kept /= kept.sum(1, keepdims=True)
    d, lost = M.cut_loss(full, kept)
    check("cut vertices", d["cut"], 1)
    check("lost", d["lost_max"], 0.1, 1e-4)
    check("the strongest bone's gain", d["dominant_weight_change_max"], 0.3 / 0.9 - 0.3, 1e-4)
    check("the strongest stays", d["dominant_changed"], 0)


# --------------------------------------------------------------------------- topology (build.audit_report)

def _object(co, t, name="t"):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(map(float, c)) for c in co], [], [tuple(map(int, f)) for f in t])
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def test_topology():
    co, t = box((-0.02,) * 3, (0.02,) * 3)
    h = lambda o: build.audit_report(o)["hard"]
    r = h(_object(co, t))
    check("a box", tuple(r[k] for k in ("non_manifold", "open_edges", "zero_area", "loose", "winding", "inside_out")), (0, 0, 0, 0, 0, 0))
    check("a box turned inside out", h(_object(co, t[:, ::-1]))["inside_out"], 1)
    check("his eyeballs face outwards", [h(p.lo)["inside_out"] for p in skin.pieces() if p.name.startswith("eye.")], [0, 0])
    check("a box without a face: open edges", h(_object(co, t[1:]))["open_edges"], 3)
    bad = t.copy()
    bad[0] = bad[0][::-1]
    check("a face turned over: edges wound wrong", h(_object(co, bad))["winding"], 3)
    check("a loose vertex", h(_object(np.concatenate([co, [(1, 1, 1)]]), t))["loose"], 1)
    check("a fin: an edge of three faces", h(_object(np.concatenate([co, [(0, 0, 0.5)]]), list(map(tuple, t)) + [(0, 1, 8)]))["non_manifold"], 1)
    flat = np.concatenate([co, [(0.5, 0, 0), (0.6, 0, 0), (0.7, 0, 0)]])
    check("a face of no area", h(_object(flat, list(map(tuple, t)) + [(8, 9, 10)]))["zero_area"], 1)
    L = M.Links(t, 8)
    check("links: closed, 18 edges", (L.closed, len(L.edges)), (True, 18))
    check("links: a face turned over", int(M.Links(bad, 8).wound.sum()), 3)


# --------------------------------------------------------------------------- where on the body

def test_regions():
    J = body.J
    at = lambda a, b, t: J[a] + (J[b] - J[a]) * t
    ch = clothes.hand_chains()
    pts = {"upper_arm": at("shoulder", "elbow", 0.55), "elbow": J["elbow"], "forearm": at("elbow", "wrist", 0.5), "cuff": at("elbow", "wrist", 0.9),
           "shoulder": J["shoulder"] + (0.01, 0, 0.05), "hand": at("wrist", "knuckle", 0.5), "knuckles": np.array(ch["middle"][0]), "fingers": np.array(ch["index"][2]),
           "thigh": at("hip", "knee", 0.5), "knee": J["knee"], "shin": at("knee", "ankle", 0.5), "ankle": J["ankle"] + (0, 0, 0.03), "foot": J["ball"], "head": J["crown"],
           "neck": np.array((0.05, 0.0, 1.52)), "collar": np.array((0.07, 0.0, 1.45)), "chest": np.array((0.05, -0.1, 1.3)), "waist": np.array((0.1, -0.08, 1.08)),
           "hips": np.array((0.12, 0.05, 0.95)), "crotch": np.array((0.02, 0.0, 0.85)), "armpit": np.array((0.15, 0.0, 1.34))}
    got = M.regions(np.array(list(pts.values())), J, ch)
    for want, g in zip(pts, got):
        check(want, str(g), want)
    check("every region has its point", set(pts), set(M.REGIONS))
    check("the right side alike", str(M.regions(np.array([J["elbow"] * (-1, 1, 1)]), J, ch)[0]), "elbow")


# --------------------------------------------------------------------------- the stand's own steps

def test_build_of_a_preset():
    """The Build a preset's sliders stand for (human_look.build_of) is the person's own, for all four."""
    import human_look
    from humanlib import face, morph
    side = dict(params=[p[0] for p in morph.PARAMS] + morph.PAINTS)
    made = morph.presets(body.BUILDS["base"], face.PEOPLE["base"].face, face.PEOPLE, body.BUILDS, {"backend": 1, "qa": 1, "sysadmin": 1, "designer": 1}, 0.07)
    builds = {}
    for p in made:
        b = builds[p["who"]] = human_look.build_of(side, p["values"])
        for k, v in vars(body.BUILDS[p["who"]]).items():
            if k == "bust":                                                # (no slider of its own: a woman in the game has the "sex" shape's 8 mm, whatever her BUILDS say)
                v = 0.008 if p["values"][0] else 0.0
            check(f"{p['who']} {k}", round(float(getattr(b, k)), 4), round(float(v), 4), 0.001)
    check("four builds, none alike", len({tuple(round(float(x), 3) for x in vars(b).values()) for b in builds.values()}), 4)


def test_skinning():
    """The stand poses by its own arithmetic (human_look.skin): the same as Blender's armature, to a micron."""
    import human_look
    from mathutils import Quaternion
    rig = anim.skeleton()
    co, t = tube(0.05, 0.9, 1.5, n=12, rows=12)
    o = _object(co, t, "skin")
    names = [b.name for b in rig.data.bones]
    W = np.zeros((len(co), len(names)))
    W[:, names.index("spine")] = np.clip((1.3 - co[:, 2]) * 4, 0, 1)
    W[:, names.index("chest")] = 1 - W[:, names.index("spine")]
    for n in ("spine", "chest"):
        g = o.vertex_groups.new(name=n)
        for i, w in enumerate(W[:, names.index(n)]):
            g.add([i], float(w), "REPLACE")
    m = o.modifiers.new("a", "ARMATURE")
    m.object = rig
    rig.pose.bones["chest"].rotation_quaternion = Quaternion((1, 0, 0), 0.7)
    rig.pose.bones["spine"].rotation_quaternion = Quaternion((0, 0, 1), 0.3)
    bpy.context.view_layer.update()
    ours = human_look.skin(co, W, human_look.bone_moves(rig))
    theirs = human_look.evaluated(o)
    check("the farthest vertex, µm", float(np.linalg.norm(ours - theirs, axis=1).max()) * 1e6, 0.0, 1.0)


def test_takes_keep_the_height():
    """A take that keys the rig's own scale (the exporter does) leaves the preset's height alone, and moves its bones."""
    import human_look
    rig = anim.skeleton()
    rig.animation_data_create()
    rig.keyframe_insert("scale", frame=1)
    b = rig.pose.bones["chest"]
    b.rotation_mode = "QUATERNION"
    b.rotation_quaternion = (0.8, 0.6, 0.0, 0.0)
    b.keyframe_insert("rotation_quaternion", frame=1)
    b.rotation_quaternion = (1, 0, 0, 0)
    human_look.bones_only(rig.animation_data.action)
    rig.scale = (0.93,) * 3
    bpy.context.scene.frame_set(1)
    check("the height", float(rig.matrix_world.to_scale().x), 0.93, 1e-6)
    check("the bone plays", float(b.rotation_quaternion.x), 0.6, 1e-5)


def test_summary():
    """The verdict of a comparison: no call inside the builds' own noise, none without a control."""
    import human_diag_summary as S
    check("nothing found, all told", S.status("ankle_open_area_mm2", 0, 9, {"ankle.L unknown_cells": 0, "skin>top unknown_area_mm2": 5.0}), "PASS")
    check("nothing found, some not told", S.status("ankle_open_area_mm2", 0, 9, {"ankle.L unknown_cells": 3}), "UNKNOWN")
    check("a layer not told", S.status("exposed_area_mm2", 0, 9, {"skin>top unknown_area_mm2": 5.0}), "UNKNOWN")
    check("never measured", S.status("exposed_area_mm2", 0, 0, {}), "UNKNOWN")
    check("found, some not told", S.status("exposed_area_mm2", 2, 9, {"skin>top unknown_area_mm2": 5.0}), "FAIL")
    check("inside the noise", S.verdict(100.0, 96.0, noise=10.0), "WITHIN NOISE")
    check("past it, down", S.verdict(100.0, 60.0, noise=10.0), "BETTER")
    check("past it, up", S.verdict(100.0, 140.0, noise=10.0), "WORSE")
    check("noise not measured", S.verdict(100.0, 60.0, noise=None), "UNKNOWN (noise not measured)")
    check("nothing either time", S.verdict(0.0, 0.0, noise=None), "SAME")
    n = S.spread([10.0, 12.0, 11.0, 13.0, 9.0])
    check("median of five", n["median"], 11.0)
    check("deviation", n["sd"], 1.5811, 0.0001)
    check("95 % half width (t = 2.776)", n["ci95"], 1.963, 0.001)
    check("fewer than five runs is no noise", S.spread([1.0, 2.0])["enough"], False)


if __name__ == "__main__":
    for name, fn in list(globals().items()):
        if name.startswith("test_") and callable(fn):
            NOW[0] = name[5:]
            bpy.ops.wm.read_factory_settings(use_empty=True)
            try:
                fn()
            except Exception as ex:                                          # (a test that falls over has failed)
                import traceback
                traceback.print_exc()
                check("ran", f"{type(ex).__name__}: {ex}", "ran")
    bad = [r for r in RESULTS if not r["ok"]]
    if argv:
        os.makedirs(os.path.dirname(os.path.abspath(argv[0])), exist_ok=True)
        with open(argv[0], "w", encoding="utf-8") as f:
            json.dump(dict(tests=len({r["test"] for r in RESULTS}), checks=len(RESULTS), failed=len(bad), blender=bpy.app.version_string, results=RESULTS), f, indent=1)
    print(f"TESTS {len({r['test'] for r in RESULTS})} tests, {len(RESULTS)} checks, {len(bad)} failed")
    if bad:
        raise SystemExit(1)
