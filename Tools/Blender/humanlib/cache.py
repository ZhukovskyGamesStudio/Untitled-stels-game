"""A disk cache of the slow steps of a human's build (Tools/Blender/cache/, not in git): the dense sculpts, the hung
cloth, the editor's shapes. A rebuild that changed only the paint, or one part, takes the rest from here.

A sculpt is reused only if its field is still the same field: the field is asked again at the cached mesh's vertices
and at fixed random points of its box, and every answer must be what it was when the mesh was made (a change anywhere
in the field — a moved nostril, a new pocket — changes some of them). No hand-kept keys or versions to forget.
"""
import hashlib
import os

import bpy
import numpy as np

DIR = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "cache")
ENABLED = os.environ.get("HUMAN_CACHE", "1") != "0"


def _file(kind, key):
    return os.path.join(DIR, f"{kind}_{hashlib.sha1(key.encode()).hexdigest()[:24]}.npz")


def sources_hash(*modules):
    """A hash of the source files of the given modules (the shapes' and the cloth's code)."""
    h = hashlib.sha1()
    for m in modules:
        with open(m.__file__, "rb") as f:
            h.update(f.read())
    return h.hexdigest()


# --------------------------------------------------------------------------- meshes to arrays and back

def mesh_arrays(obj, prefix=""):
    me = obj.data
    n, loops, polys = len(me.vertices), len(me.loops), len(me.polygons)
    co = np.empty(n * 3, np.float64); me.vertices.foreach_get("co", co)
    vi = np.empty(loops, np.int32); me.loops.foreach_get("vertex_index", vi)
    ls = np.empty(polys, np.int32); me.polygons.foreach_get("loop_start", ls)
    lt = np.empty(polys, np.int32); me.polygons.foreach_get("loop_total", lt)
    sm = np.empty(polys, bool); me.polygons.foreach_get("use_smooth", sm)
    out = {prefix + "co": co, prefix + "vi": vi, prefix + "ls": ls, prefix + "lt": lt, prefix + "sm": sm}
    names = []
    for a in me.color_attributes:
        if a.domain == "POINT" and a.data_type == "FLOAT_COLOR":
            c = np.empty(n * 4, np.float32); a.data.foreach_get("color", c)
            out[prefix + "col_" + a.name] = c
            names.append(a.name)
    out[prefix + "colnames"] = np.array(names)
    return out


def mesh_from(name, d, prefix=""):
    co, vi, ls, lt, sm = (d[prefix + k] for k in ("co", "vi", "ls", "lt", "sm"))
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(co) // 3); me.vertices.foreach_set("co", co)
    me.loops.add(len(vi)); me.loops.foreach_set("vertex_index", vi)
    me.polygons.add(len(ls)); me.polygons.foreach_set("loop_start", ls); me.polygons.foreach_set("loop_total", lt)
    me.polygons.foreach_set("use_smooth", sm)
    me.update(calc_edges=True)
    for cn in d[prefix + "colnames"]:
        a = me.color_attributes.new(str(cn), "FLOAT_COLOR", "POINT")
        a.data.foreach_set("color", d[prefix + "col_" + str(cn)])
    obj = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(obj)
    return obj


# --------------------------------------------------------------------------- sculpts

def _probes(lo, hi, n=20000):
    rng = np.random.default_rng(12345)
    lo, hi = np.asarray(lo, float), np.asarray(hi, float)
    return lo + rng.random((n, 3)) * (hi - lo)


def sculpt(key, name, f, lo, hi, make):
    """The sculpt of field f in the box: from the cache if f answers as it did, else made (`make()`) and cached."""
    if not ENABLED:
        return make()
    path = _file("sculpt", key)
    probes = _probes(lo, hi)
    if os.path.exists(path):
        try:
            d = np.load(path)
            co = d["co"].reshape(-1, 3)
            if np.array_equal(f(co), d["at_verts"]) and np.array_equal(f(probes), d["at_probes"]):
                obj = mesh_from(name, d)
                print(f"CACHE sculpt {name}: reused")
                return obj
        except Exception as ex:                                  # (a file of an older layout: made again)
            print(f"CACHE sculpt {name}: unreadable ({ex})")
    obj = make()
    d = mesh_arrays(obj)
    co = d["co"].reshape(-1, 3)
    os.makedirs(DIR, exist_ok=True)
    np.savez(path, at_verts=f(co), at_probes=f(probes), **d)
    # (the fresh sculpt rebuilt from its arrays, as a cached one is: the same order of edges — the game mesh cut from it,
    # and the shapes cached by that mesh's vertices, come out the same on the next build)
    bpy.data.objects.remove(obj, do_unlink=True)
    return mesh_from(name, d)


# --------------------------------------------------------------------------- whole steps by a key of their inputs

def objects(kind, key, names, make):
    """Objects made by `make()` (a dict name -> object), cached under `key` (a hash of everything they depend on)."""
    if not ENABLED:
        return make()
    path = _file(kind, key)
    if os.path.exists(path):
        try:
            d = np.load(path)
            out = {n: mesh_from(n, d, n + "/") for n in names}
            print(f"CACHE {kind}: reused")
            return out
        except Exception as ex:
            print(f"CACHE {kind}: unreadable ({ex})")
    made = make()
    data = {}
    for n in names:
        data.update(mesh_arrays(made[n], n + "/"))
    os.makedirs(DIR, exist_ok=True)
    np.savez(path, **data)
    return made


def arrays(kind, key, make):
    """A dict of arrays made by `make()`, cached under `key`."""
    if not ENABLED:
        return make()
    path = _file(kind, key)
    if os.path.exists(path):
        try:
            d = np.load(path)
            return {k: d[k] for k in d.files}
        except Exception as ex:
            print(f"CACHE {kind}: unreadable ({ex})")
    out = make()
    os.makedirs(DIR, exist_ok=True)
    np.savez(path, **out)
    return out
