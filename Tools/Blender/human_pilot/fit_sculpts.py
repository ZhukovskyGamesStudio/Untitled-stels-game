"""The sculpted hairstyles as groom.py reads them, out of human_hairpack.py's files: for a style resculpted or a new one.

  1. blender.exe -b … --python Tools/Blender/human_hairpack.py -- <folder> <style …>, <folder> being <somewhere>/Models/Humans with
     human.py's own hats in it: the hair under them is cut by them
  2. blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/human_pilot/fit_sculpts.py -- <folder> <style …>
     → human_hair/fitted/<style[@hat]>.npz, human_hair/<style>.png (its light and dark, from <somewhere>/Textures/Humans)
  3. a new one: its kind of hair in groom.STYLES; build.sh <trial folder> <style> <style>@hat

_head.npz is the skin of the head they were fitted to (refit.py): that of human.py's human_base.fbx, not of the one built here."""
import glob
import os
import shutil
import sys

import bpy
import numpy as np

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "human_hair")


def fitted(path):
    """x: points, hundredths of a millimetre; t: triangles; uv: their corners', /65535; w: weights of `bones`, /255."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    o = next(q for q in bpy.data.objects if q.type == "MESH")
    me, m = o.data, np.array(o.matrix_world)
    me.calc_loop_triangles()
    x = np.array([v.co[:] for v in me.vertices]) @ m[:3, :3].T + m[:3, 3]
    t = np.array([q.vertices[:] for q in me.loop_triangles])
    uv = np.array([q.uv[:] for q in me.uv_layers[0].data])[np.array([q.loops[:] for q in me.loop_triangles])]
    w = np.zeros((len(x), len(o.vertex_groups)))
    for v in me.vertices:
        for g in v.groups:
            w[v.index, g.group] = g.weight
    on = np.nonzero(w.max(0) > 0)[0]
    return dict(x=np.round(x * 1e5).astype(np.int32), t=t.astype(np.uint16 if len(x) < 65536 else np.int32), uv=np.round(uv * 65535).astype(np.uint16),
                w=np.round(w[:, on] * 255).astype(np.uint8), bones=[o.vertex_groups[int(i)].name for i in on])


def main():
    folder, styles = os.path.abspath(sys.argv[sys.argv.index("--") + 1]), sys.argv[sys.argv.index("--") + 2:]
    for path in sorted(glob.glob(os.path.join(folder, "human_base__*.fbx"))):
        name = os.path.basename(path)[len("human_base__"):-4]
        style = name.split("@")[0]
        if style not in styles:
            continue
        np.savez_compressed(os.path.join(OUT, "fitted", name + ".npz"), **fitted(path))
        if name == style:
            shutil.copy(os.path.join(folder, "..", "..", "Textures", os.path.basename(folder), f"human_base__{style}_outfit_base.png"), os.path.join(OUT, style + ".png"))
        print("FITTED", name)


main()
