"""The headlamp's picture: a real lamp — a bowl, a bulb under its shade, a lens moulded into ribs — looked at straight on, dark and lit: what the game's
flat glass shows. Writes <folder>/van_lamp_base.png and van_lamp_lit.png."""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector as V

SIZE, R = 512, 0.062


def _mat(name, colour, rough, metal=0.0, glass=0.0, glow=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value, b.inputs["Metallic"].default_value = (*colour, 1), rough, metal
    b.inputs["Transmission Weight"].default_value = glass
    if glow:
        b.inputs["Emission Color"].default_value, b.inputs["Emission Strength"].default_value = (*glow[0], 1), glow[1]
    return m


def _mesh(name, bm, m):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new(name, me)
    o.data.materials.append(m)
    bpy.context.scene.collection.objects.link(o)
    return o


def _grid(f, n, top):
    """A disc's height field f(x, y)."""
    bm = bmesh.new()
    g = [[bm.verts.new((r * math.cos(t), r * math.sin(t), f(r * math.cos(t), r * math.sin(t)))) for t in [2 * math.pi * k / (4 * n) for k in range(4 * n)]] for r in [top * i / n for i in range(1, n + 1)]]
    mid = bm.verts.new((0, 0, f(0, 0)))
    for k in range(4 * n):
        bm.faces.new((mid, g[0][k], g[0][(k + 1) % (4 * n)]))
        for a, b in zip(g, g[1:]):
            bm.faces.new((a[k], b[k], b[(k + 1) % (4 * n)], a[(k + 1) % (4 * n)]))
    return bm


def render(folder):
    """The two pictures, in a scene of their own."""
    from guards.bake import device
    was = bpy.context.window.scene if bpy.context.window else bpy.context.scene
    sc = bpy.data.scenes.new("lamp")
    bpy.context.window.scene = sc
    device()
    lit = []
    for on in (False, True):
        for o in list(sc.collection.objects):
            bpy.data.objects.remove(o)
        ribs = lambda x, y: 0.0019 * abs(math.sin(x * 330)) * (1 if abs(y) < 0.036 else 0.55) + 0.0011 * abs(math.sin(y * 240)) * (abs(y) >= 0.036)
        _mesh("bowl", _grid(lambda x, y: (x * x + y * y) / (4 * 0.0185) - 0.052, 48, R), _mat("bowl", (0.80, 0.80, 0.78), 0.20, 1.0))
        top = _grid(lambda x, y: 0.006 - 1.1 * (x * x + y * y) + ribs(x, y), 90, R)
        _mesh("lens", top, _mat("lens", (0.93, 0.96, 0.95), 0.04, 0.0, 1.0))
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=16, radius=0.0085)
        bmesh.ops.scale(bm, vec=(1, 1, 1.5), verts=bm.verts)
        bmesh.ops.translate(bm, vec=(0, 0, -0.030), verts=bm.verts)
        _mesh("bulb", bm, _mat("bulb", (0.9, 0.88, 0.8), 0.2, glow=((1.0, 0.90, 0.72), 1.0) if on else None))
        bm = _grid(lambda x, y: -0.014 - 9 * (x * x + y * y), 10, 0.0095)
        _mesh("shade", bm, _mat("shade", (0.75, 0.74, 0.72), 0.16, 1.0))
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, segments=64, radius1=R, radius2=R, depth=0.07, cap_ends=False)
        bmesh.ops.translate(bm, vec=(0, 0, -0.03), verts=bm.verts)
        _mesh("wall", bm, _mat("wall", (0.05, 0.05, 0.05), 0.6))
        cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
        cam.data.type, cam.data.ortho_scale, cam.location = "ORTHO", 2 * R * 1.015, (0, 0, 0.5)
        sc.collection.objects.link(cam)
        sc.camera = cam
        if not on:
            for at, size, power in (((0.5, 0.9, 1.1), 0.7, 9), ((-0.8, 0.3, 0.9), 0.5, 4), ((0.1, -0.9, 0.7), 0.9, 2.5)):
                l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))
                l.data.size, l.data.energy, l.location = size, power, at
                l.rotation_euler = (-V(at)).to_track_quat("-Z", "Y").to_euler()
                sc.collection.objects.link(l)
        w = bpy.data.worlds.new("lampworld")
        w.use_nodes = True
        bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
        bg.inputs[0].default_value, bg.inputs[1].default_value = (0.20, 0.21, 0.22, 1), 0.0 if on else 0.9
        sc.world = w
        sc.render.resolution_x = sc.render.resolution_y = SIZE
        sc.cycles.samples, sc.cycles.use_denoising, sc.cycles.max_bounces = 700, True, 24
        sc.view_settings.view_transform = "Standard"
        path = os.path.join(folder, f"van_lamp_{'lit' if on else 'base'}.png")
        sc.render.image_settings.file_format, sc.render.image_settings.color_mode = "PNG", "RGB"
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True, scene=sc.name)
        lit.append(path)
    bpy.context.window.scene = was
    for o in list(sc.collection.objects):
        bpy.data.objects.remove(o)
    bpy.data.scenes.remove(sc)
    return lit


def dusty(paths, seed=5):
    """Road film on the lens, thicker low and at the rim; a couple of flies."""
    rng = np.random.default_rng(seed)
    for path, film in zip(paths, ((0.33, 0.30, 0.24), (0.55, 0.42, 0.26))):
        img = bpy.data.images.load(path)
        a = np.empty(SIZE * SIZE * 4, np.float32)
        img.pixels.foreach_get(a)
        a = a.reshape(SIZE, SIZE, 4)
        y, x = np.mgrid[0:SIZE, 0:SIZE] / (SIZE - 1) * 2 - 1
        n = np.zeros((SIZE, SIZE))
        for cells, k in ((5, 0.5), (13, 0.3), (40, 0.2)):
            g = rng.random((cells + 1, cells + 1))
            i, j = (y + 1) / 2 * cells, (x + 1) / 2 * cells
            i0, j0 = np.minimum(i.astype(int), cells - 1), np.minimum(j.astype(int), cells - 1)
            f, e = i - i0, j - j0
            f, e = f * f * (3 - 2 * f), e * e * (3 - 2 * e)
            n += k * (g[i0, j0] * (1 - f) * (1 - e) + g[i0 + 1, j0] * f * (1 - e) + g[i0, j0 + 1] * (1 - f) * e + g[i0 + 1, j0 + 1] * f * e)
        d = np.clip(0.10 + 0.55 * (n - 0.35) + 0.22 * np.clip(-y, 0, 1) + 0.5 * np.clip(np.hypot(x, y) - 0.8, 0, 1), 0, 0.72)[..., None]
        rng = np.random.default_rng(seed)
        if film[0] > 0.5:                                         # lit: hottest before the bulb, falling to the rim, every rib a bright and a dark line
            r, ribs = np.hypot(x, y), 0.5 + 0.5 * np.cos(x * R * 660)
            a[..., :3] *= ((0.42 + 1.05 * np.exp(-(r / 0.55) ** 2)) * (0.70 + 0.34 * ribs) * (1 - 0.22 * (np.abs(np.abs(y) - 0.58) < 0.012)))[..., None]
            a[..., :3] *= np.stack([np.ones_like(r), 1 - 0.10 * r, 1 - 0.30 * r], -1)
            cap = np.clip((0.165 - r) / 0.03, 0, 1)[..., None]    # (the bulb's cap against its own light)
            a[..., :3] = a[..., :3] * (1 - cap) + cap * np.array((0.62, 0.48, 0.30)) * (0.55 + 2.2 * r[..., None])
        else:                                                     # dark: the bowl's silver through the ribs — the sky in its upper half, the road in its lower, a dull cap on the bulb
            r, ribs = np.hypot(x, y), 0.5 + 0.5 * np.cos(x * R * 660)
            sky = np.clip((y + 0.55) / 1.1, 0, 1)
            sky = sky * sky * (3 - 2 * sky)
            v = 1.35 * (0.17 + 0.30 * sky + 0.30 * np.exp(-((np.hypot(x * 0.8, y + 0.15) - 0.62) / 0.13) ** 2) * (y > -0.15) * np.clip((y + 0.15) * 3, 0, 1)) * (0.50 + 0.95 * ribs ** 3)
            v = v * (1 - 0.28 * (np.abs(np.abs(y) - 0.58) < 0.012)) * (1 - 0.45 * np.clip((r - 0.84) / 0.16, 0, 1))
            cap = np.clip((0.165 - r) / 0.012, 0, 1)
            v = v * (1 - 0.55 * np.clip((0.215 - r) / 0.02, 0, 1)) * (1 - cap) + cap * (0.16 + 0.42 * np.exp(-((x + 0.05) ** 2 + (y - 0.06) ** 2) / 0.004))
            a[..., :3] = (0.12 * a[..., :3].mean(-1) + 0.94 * v)[..., None] * np.array((0.96, 1.0, 1.0))
        keep = a[..., :3].copy()
        a[..., :3] = keep * (1 - d) + np.array(film) * d * (keep.mean(-1, keepdims=True) * 0.9 + (0.10 if film[0] < 0.5 else 0.0))
        for _ in range(4):
            cx, cy, r = rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), rng.uniform(0.006, 0.014)
            a[np.hypot(x - cx, (y - cy) * 0.7) < r, :3] *= 0.25
        a[..., 3] = 1
        img.pixels.foreach_set(a.ravel())
        img.save()
        bpy.data.images.remove(img)


def dirty_glass(folder, size=1024, seed=9):
    """van_glass.png: how dirty the panes are. The upper half is the windscreen (two arcs the wipers keep clear), the lower half two side panes
    (dust at the rubber, runs). Colour and, in alpha, how much of the view they take."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:size, 0:size] / size

    def noise(u, v, cells):
        g = rng.random((257, 257))
        i, j = v * cells[1], u * cells[0]
        i0, j0 = np.floor(i).astype(int), np.floor(j).astype(int)
        f, e = i - i0, j - j0
        f, e = f * f * (3 - 2 * f), e * e * (3 - 2 * e)
        at = lambda a, b: g[a % 257, b % 257]
        return at(i0, j0) * (1 - f) * (1 - e) + at(i0 + 1, j0) * f * (1 - e) + at(i0, j0 + 1) * (1 - f) * e + at(i0 + 1, j0 + 1) * f * e

    def cloud(u, v, k=(1, 1)):
        return sum(w * noise(u, v, (c * k[0], c * k[1])) for c, w in ((4, 0.4), (9, 0.27), (23, 0.18), (61, 0.15)))
    dust = np.zeros((size, size))
    top = yy >= 0.5
    u, v = xx, (yy - 0.5) * 2                                     # the windscreen: 2.28 m x 1.14 m of the sheet
    X, Y = (u - 0.5) * 2.28, v * 1.14
    n = cloud(u, v, (2, 1))
    d = 0.13 + 0.26 * (n - 0.35) + 0.40 * np.exp(-Y / 0.09) + 0.30 * np.exp(-(1.06 - np.abs(X)) / 0.07) + 0.15 * np.clip(Y - 0.6, 0, 1)
    for px in (-0.66, 0.02):                                      # where each wiper turns: it swings from lying right to standing
        r, t = np.hypot(X - px, Y + 0.02), np.degrees(np.arctan2(Y + 0.02, X - px))
        inside = np.clip((r - 0.16) / 0.01, 0, 1) * np.clip((0.66 - r) / 0.006, 0, 1) * np.clip((t - 8) / 2, 0, 1) * np.clip((112 - t) / 2, 0, 1)
        smear = 0.05 + 0.10 * noise(r, t / 300, (150, 3)) * (0.5 + 0.5 * noise(u, v, (6, 6)))
        edge = np.exp(-np.abs(r - 0.665) / 0.005) * (t > 8) * (t < 112) * 0.07 * (0.4 + noise(u, v, (30, 30))) + np.exp(-np.abs(t - 113) / 0.9) * (r > 0.16) * (r < 0.66) * 0.10
        d = np.where(inside > 0, d * (1 - inside) + smear * inside, d) + edge
    dust[top] = d[top]
    for k in (0, 1):
        u, v = xx * 2 - k, yy * 2
        here = (~top) & (u >= 0) & (u < 1)
        n = cloud(u + 3 * k, v + k)
        near = np.minimum(np.minimum(u, 1 - u) * 1.0, np.minimum(v, 1 - v) * 0.8)
        runs = noise(u + k, v * 0.5, (46, 2)) * noise(u, v, (9, 3))
        d = 0.07 + 0.20 * (n - 0.38) + 0.38 * np.exp(-near / 0.030) + 0.26 * np.exp(-v / 0.10) + 0.30 * np.clip(runs - 0.35, 0, 1)
        dust[here] = d[here]
    dust = np.clip(dust, 0.02, 0.80)
    dark, pale = np.array((0.055, 0.070, 0.070)), np.array((0.52, 0.47, 0.38))
    a = np.empty((size, size, 4), np.float32)
    a[..., :3] = dark + (pale - dark) * np.clip(dust * 1.25, 0, 1)[..., None]
    a[..., 3] = np.clip(0.30 + 0.62 * dust, 0, 1)
    img = bpy.data.images.new("van_glass", size, size, alpha=True)
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(a.ravel())
    img.filepath_raw, img.file_format = os.path.join(folder, "van_glass.png"), "PNG"
    img.save()
    bpy.data.images.remove(img)
