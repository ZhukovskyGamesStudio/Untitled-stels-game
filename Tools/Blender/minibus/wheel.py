"""The minibus's wheel: a light lorry's tyre on a painted steel disc, made once and used four times. It lies on its back away from the van (the axle up,
the outer face to the sky), so its dirt is the same all round and it can turn."""
import math

import bmesh
import bpy
from mathutils import Matrix as M, Vector as V

from guards import kit
from guards.kit import at, box, group, lathe, put

from .trim import put_as_is, rivet, screw  # noqa: F401 (the kit's small things)

AT = V((-7.0, 0.0, 1.5))
R, W, BEAD = 0.36, 0.22, 0.205
X = M.Translation(AT)


def turn(t, r, z, face=0.0):
    """A frame at the angle t, `r` out, `z` up, its x running outwards."""
    return X @ M.Rotation(t, 4, "Z") @ M.Translation((r, 0, z)) @ M.Rotation(face, 4, "Y")


def words(text, r, z, size, start, m):
    """Letters pressed on the tyre's wall, standing round the axle; mirrored: the game mirrors the van."""
    t = start
    for ch in text:
        if ch == " ":
            t += size * 0.5 / r
            continue
        cu = bpy.data.curves.new("c", "FONT")
        cu.body, cu.align_x, cu.align_y, cu.size, cu.extrude = ch, "CENTER", "CENTER", size, 0.0009
        o = bpy.data.objects.new("c", cu)
        bpy.context.scene.collection.objects.link(o)
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(o)
        bm = bmesh.new()
        bm.from_mesh(me)
        wide = max((v.co.x for v in bm.verts), default=0) - min((v.co.x for v in bm.verts), default=0)
        t += wide / 2 / r
        put(bm, m, X @ M.Rotation(t, 4, "Z") @ M.Translation((r, 0, z)) @ M.Rotation(-math.pi / 2, 4, "Z") @ M.Scale(-1, 4, V((1, 0, 0))), 0.0)
        t += (wide / 2 + size * 0.16) / r


def build():
    group("Wheel")
    kit.bind("-", 1.0, 0.95)
    wall = [(BEAD, 0.082), (0.212, 0.095), (0.228, 0.1035), (0.240, 0.1075), (0.2425, 0.1095), (0.246, 0.1095), (0.2485, 0.1075), (0.285, 0.1100), (0.306, 0.1085), (0.3085, 0.1100), (0.3115, 0.1100),
            (0.314, 0.1075), (0.330, 0.1020), (0.3435, 0.0930), (0.3485, 0.0860), (0.3500, 0.0780)]
    tyre = wall + [(0.3500, -0.0780)] + [(r, -z) for r, z in reversed(wall)]
    body = lathe([(r, z) for r, z in tyre], "tyre", X, 120, 0.0, lo=False)
    low = [(BEAD, 0.082), (0.228, 0.1040), (0.285, 0.1105), (0.325, 0.1050), (0.3500, 0.0920), (R, 0.0760), (R, -0.0760), (0.3500, -0.0920), (0.325, -0.1050), (0.285, -0.1105), (BEAD, -0.082)]
    lo = bmesh.new()
    n = 36
    rings = [[lo.verts.new(X @ V((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), z))) for k in range(n)] for r, z in low]
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            lo.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bmesh.ops.recalc_face_normals(lo, faces=lo.faces)
    me = bpy.data.meshes.new("lo")
    lo.to_mesh(me)
    lo.free()
    kit._take(body, me)
    body.reach = 0.014
    # the tread: two shoulders' blocks, two zigzag ribs beside the middle one
    bm = bmesh.new()

    def block(t, z, along, across, lean, top=R):
        made = bmesh.ops.create_cube(bm, size=1)["verts"]
        bmesh.ops.scale(bm, vec=(0.018, along, across), verts=made)
        bmesh.ops.transform(bm, matrix=X @ M.Rotation(t, 4, "Z") @ M.Translation((top - 0.009, 0, z)) @ M.Rotation(lean, 4, "X"), verts=made)
    count = 44
    for k in range(count):
        t = 2 * math.pi * k / count
        step = 2 * math.pi * R / count
        for s in (-1, 1):
            block(t + (0.5 if s > 0 else 0.0) * 2 * math.pi / count, s * 0.0745, step * 0.74, 0.027, s * 0.16, R - 0.0022)
            block(t + 0.25 * 2 * math.pi / count, s * 0.0390, step * 0.86, 0.025, -s * 0.34)
        block(t, 0.0, step * 0.93, 0.030, 0.30)
    put(bm, "tyre", None, 0.0018)
    for s in (0.0, math.pi):
        words("185 R14 C", 0.277, 0.1094, 0.024, s + 0.35, "tyre")
        words("M+S 8PR", 0.277, 0.1094, 0.017, s + 1.75, "tyre")
    # the disc: a flange, the well, the dished face with ten slots, five nuts round a dust cap
    kit.bind("-", 1.0, 1.05)
    face = [(0.2085, 0.0760), (0.2085, 0.0900), (0.2045, 0.0930), (0.2005, 0.0905), (0.1965, 0.0790), (0.1905, 0.0660), (0.1800, 0.0480), (0.1710, 0.0440), (0.1640, 0.0470), (0.1400, 0.0585),
            (0.1180, 0.0660), (0.1090, 0.0650), (0.1030, 0.0600), (0.0560, 0.0580), (0.0500, 0.0600), (0.0470, 0.0600), (0.0, 0.0600)]
    import shapes as s
    under = [(r, z - 0.006) for r, z in face]
    shell = bmesh.new()
    seg = 96
    loops = [[shell.verts.new((r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg), z)) for k in range(seg)] for r, z in face[:-1] + [(0.03, 0.0600), (0.03, 0.054)] + under[-2::-1]]
    for a, b in zip(loops, loops[1:] + loops[:1]):
        for k in range(seg):
            shell.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
    bmesh.ops.recalc_face_normals(shell, faces=shell.faces)
    for k in range(10):
        t = 2 * math.pi * (k + 0.5) / 10
        cut = s.rcyl(0.0125, 0.08, (0, 0, 0), axis="Z", seg=20, r=0.0)
        bmesh.ops.scale(cut, vec=(1, 1.75, 1), verts=cut.verts)
        cut.transform(M.Rotation(t, 4, "Z") @ M.Translation((0.1440, 0, 0.055)))
        shell = s.boolean(shell, cut)
    lo = bmesh.new()
    n = 28
    low = [(0.2110, 0.0780), (0.2045, 0.0940), (0.1965, 0.0800), (0.1750, 0.0450), (0.1180, 0.0665), (0.1030, 0.0600), (0.0490, 0.0600)]
    rings = [[lo.verts.new((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), z)) for k in range(n)] for r, z in low]
    for a, b in zip(rings, rings[1:]):
        for k in range(n):
            lo.faces.new((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    bmesh.ops.recalc_face_normals(lo, faces=lo.faces)
    if sum(f.normal.z for f in lo.faces) < 0:
        bmesh.ops.reverse_faces(lo, faces=lo.faces)
    shell.transform(X)
    lo.transform(X)
    disc = put_as_is(shell, "rim", lo)
    disc.reach = 0.010
    b = disc.hi.modifiers.new("b", "BEVEL")
    b.width, b.segments, b.limit_method, b.angle_limit = 0.0016, 2, "ANGLE", math.radians(40)
    lathe([(0, 0.030), (0.205, 0.030), (0.205, 0.022), (0, 0.022)], "hole", X, 40, 0.0, lo=False)
    lathe([(0.046, 0.058), (0.046, 0.074), (0.043, 0.080), (0.030, 0.0855), (0.012, 0.0875), (0, 0.0875)], "rim", X, 48, 0.0008, lo=14)
    lathe([(0.046, 0.066), (0.0485, 0.0665), (0.0485, 0.0685), (0.046, 0.069)], "steel", X, 48, 0.0, lo=False)
    for k in range(5):
        t = 2 * math.pi * k / 5 + 0.3
        F = turn(t, 0.0785, 0.0585)
        lathe([(0, 0.0035), (0.0165, 0.0035), (0.0165, 0), (0, 0)], "iron", F, 24, 0.0004, lo=False)
        kit.bolts([((0, 0, 0.0095), M.Rotation(1.7 * k, 4, "Z"))], "iron", F, 0.0115, 0.0150)
        lathe([(0, 0.0235), (0.0050, 0.0225), (0.0060, 0.0190), (0.0060, 0.0100), (0, 0.0100)], "iron", F, 16, 0.0, lo=False)
        lathe([(0, 0.0200), (0.0085, 0.0195), (0.0122, 0.0160), (0.0135, 0.0), (0.0135, -0.002)], "iron", F, 6, 0.0, lo=6).hi.hide_render = True      # (the nut's game mesh; its picture is the nut above)
    F = turn(1.25, 0.187, 0.060, 0.35)
    lathe([(0.0042, 0), (0.0042, 0.026), (0.0052, 0.0265), (0.0052, 0.036), (0, 0.037)], "rubber", F, 14, 0.0003, lo=False)
    F = turn(3.9, 0.2050, 0.0905)
    box((0.006, 0.030, 0.007), "zinc", F, 0.001, lo=False)        # the balance weight clipped on the flange
    # the wheel's back: the drum
    lathe([(0, -0.050), (0.120, -0.050), (0.150, -0.030), (0.152, 0.010), (0.205, 0.020), (0.205, -0.080)][::-1], "core", X, 48, 0.0, lo=16)
