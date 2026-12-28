"""What an enemy's FBX must show before Unity sees it (the skill enemy-models, section 7); changes no file.

  blender -b --factory-startup --python-exit-code 1 --python Tools/Blender/enemy_checks.py -- <a.fbx> [b.fbx …]

For each file: triangles by part, bones, takes with their lengths in frames; closed pieces whose faces look inward (Unity drops
back faces: such a piece is missing in the game), by part and place; and how much of the model a player would see from behind —
rays from all round, the share whose first hit is a face's back, by piece. About ten seconds a file. A file with several kits
(the guard's) is checked with all of them on, as it lies in the file.
"""
import math
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

SHOWN = 8          # how many of the worst places are listed
STEP = 0.009       # metres between the rays
ELEVATIONS = (-35, -10, 10, 35, 65)
TURNS = 16


class Islands:
    """Vertices joined into pieces."""

    def __init__(self, count):
        self.parent = list(range(count))

    def find(self, x):
        while self.parent[x] != x:
            self.parent[x] = self.parent[self.parent[x]]
            x = self.parent[x]
        return x

    def join(self, a, b):
        self.parent[self.find(a)] = self.find(b)


def pieces(obj):
    """(points in the model's space, faces as welded vertex numbers by piece): FBX splits a vertex at every sharp edge."""
    points = [obj.matrix_world @ v.co for v in obj.data.vertices]
    first = {}
    same = [first.setdefault(tuple(round(x, 5) for x in p), i) for i, p in enumerate(points)]
    islands = Islands(len(points))
    for f in obj.data.polygons:
        for i in f.vertices:
            islands.join(same[i], same[f.vertices[0]])
    by_piece = {}
    for f in obj.data.polygons:
        by_piece.setdefault(islands.find(same[f.vertices[0]]), []).append([same[i] for i in f.vertices])
    return points, by_piece


def closed(faces):
    edges = {(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))}
    return all((b, a) in edges for a, b in edges)


def volume(points, faces, middle):
    """Signed: below zero the faces look inward."""
    return sum((points[f[0]] - middle).dot((points[f[k]] - middle).cross(points[f[k + 1]] - middle))
               for f in faces for k in range(1, len(f) - 1)) / 6


def inside_out(obj, points, by_piece):
    count = bad = turned = 0
    places = []
    for faces in by_piece.values():
        if not closed(faces):
            continue
        count += 1
        corners = [points[i] for f in faces for i in f]
        middle = sum(corners, Vector()) / len(corners)
        v = volume(points, faces, middle)
        if v < -1e-9:
            bad += 1
            turned += len(faces)
            size = tuple(round((max(c[k] for c in corners) - min(c[k] for c in corners)) * 1000) for k in range(3))
            places.append((v, tuple(round(x, 3) for x in middle), size))
    print(f"INSIDE OUT {obj.name}: {bad} of {count} closed pieces ({turned} faces)")
    for _, at, size in sorted(places)[:SHOWN]:
        print(f"    at {at}, {size[0]} x {size[1]} x {size[2]} mm")
    return bad


def seen_from_behind(parts):
    """parts: [(object, points, faces by piece)]"""
    points, faces, owner = [], [], []
    for obj, own, by_piece in parts:
        start = len(points)
        points += own
        for piece, fs in by_piece.items():
            faces += [[start + i for i in f] for f in fs]
            owner += [(obj.name, start + piece)] * len(fs)
    low = Vector(min(p[k] for p in points) for k in range(3))
    high = Vector(max(p[k] for p in points) for k in range(3))
    middle, reach = (low + high) / 2, (high - low).length / 2
    rays = range(-int(reach / STEP) - 1, int(reach / STEP) + 2)
    tree = BVHTree.FromPolygons(points, faces)
    total, hits = 0, {}
    for elevation in ELEVATIONS:
        for turn in range(TURNS):
            e, a = math.radians(elevation), 2 * math.pi * turn / TURNS + elevation * 0.01
            way = -Vector((math.cos(e) * math.sin(a), -math.cos(e) * math.cos(a), math.sin(e)))
            right = way.cross(Vector((0, 0, 1))).normalized()
            up = right.cross(way)
            for i in rays:
                for j in rays:
                    if (i * i + j * j) * STEP * STEP > reach * reach:
                        continue
                    at, normal, face, _ = tree.ray_cast(middle + right * (i * STEP) + up * (j * STEP) - way * (reach + 1), way)
                    if face is None:
                        continue
                    total += 1
                    if normal.dot(way) > 0.05:
                        h = hits.setdefault(owner[face], [0, Vector()])
                        h[0] += 1
                        h[1] += at
    print(f"SEEN FROM BEHIND: {100 * sum(h[0] for h in hits.values()) / max(1, total):.2f} % of the rays")
    for (name, _), (n, at) in sorted(hits.items(), key=lambda x: -x[1][0])[:SHOWN]:
        print(f"    {n} rays, {name} at {tuple(round(x, 3) for x in at / n)}")


def check(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    # the pose the model was made in, not a take's frame
    for rig in (o for o in bpy.data.objects if o.type == "ARMATURE"):
        rig.data.pose_position = "REST"
        print(f"BONES {rig.name}: {len(rig.data.bones)}")
    bpy.context.view_layer.update()
    parts = []
    triangles = {}
    for obj in sorted((o for o in bpy.data.objects if o.type == "MESH"), key=lambda o: o.name):
        triangles[obj.name] = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        parts.append((obj, *pieces(obj)))
    print(f"TRIANGLES {sum(triangles.values())}: {triangles}")
    takes = sorted((a.name.split("|")[-1], round(a.frame_range[1] - a.frame_range[0])) for a in bpy.data.actions)
    print(f"TAKES {len(takes)}: {takes}")
    bad = sum(inside_out(*p) for p in parts)
    seen_from_behind(parts)
    return bad


if __name__ == "__main__":
    for fbx in sys.argv[sys.argv.index("--") + 1:]:
        print("FILE", fbx.replace("\\", "/").split("/")[-1])
        check(fbx)
