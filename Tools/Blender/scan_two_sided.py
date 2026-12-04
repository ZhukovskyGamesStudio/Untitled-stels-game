"""Makes a scanned model's thin parts two-sided in the mesh itself: the faces of the given material slots (a plant's
leaves and stems) get a back copy facing the other way, with its own normals. URP's Lit draws a back face with the
front's normal (lit as if from the other side) or not at all, so a leaf seen from behind was a hole in the plant.

Run:  blender.exe -b --factory-startup --python-exit-code 1 --python Tools/Blender/scan_two_sided.py -- <scan.fbx> <slot>[,<slot>…]
      e.g.  … -- Assets/_Game/Art/External/Models/potted_plant_02.fbx 1
The file is rewritten in place (object names kept: the game's prefab of the scan finds its meshes again); run it once
on a scan as downloaded — a second run would double the leaves again (it refuses: the back copies are tagged).
"""
import sys

import bmesh
import bpy

TAG = "two_sided"


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    path, slots = args[0], {int(k) for k in args[1].split(",")}
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in meshes:
        if o.data.get(TAG):
            raise SystemExit(f"{o.name}: already two-sided")
        me = o.data
        # every corner's normal as the scan has it (its own split normals), by face and corner position
        normals = [n.vector.copy() for n in me.corner_normals]
        by_face = []
        for poly in me.polygons:
            by_face.append({tuple(round(c, 5) for c in me.vertices[me.loops[k].vertex_index].co): normals[k]
                            for k in poly.loop_indices})
        count = len(me.polygons)
        bm = bmesh.new()
        bm.from_mesh(me)
        src = bm.faces.layers.int.new("src_face")
        for f in bm.faces:
            f[src] = f.index
        faces = [f for f in bm.faces if f.material_index in slots]
        copy = bmesh.ops.duplicate(bm, geom=faces)
        back = [g for g in copy["geom"] if isinstance(g, bmesh.types.BMFace)]
        bmesh.ops.reverse_faces(bm, faces=back, flip_multires=False)
        bm.to_mesh(me)
        bm.free()
        # the front keeps the scan's normals, each back copy gets them turned round
        origin = me.attributes["src_face"].data
        custom = [None] * len(me.loops)
        for poly in me.polygons:
            face = by_face[origin[poly.index].value]
            sign = -1.0 if poly.index >= count else 1.0
            for k in poly.loop_indices:
                n = face.get(tuple(round(c, 5) for c in me.vertices[me.loops[k].vertex_index].co))
                custom[k] = (n * sign) if n is not None else poly.normal.copy()
        me.normals_split_custom_set(custom)
        me.attributes.remove(me.attributes["src_face"])
        o.data[TAG] = True
        print(f"{o.name}: {len(back)} faces given a back")
    for o in bpy.context.scene.objects:
        o.select_set(o in meshes)
    # written back the way it was read (Blender's defaults: the object keeps its own turn, nothing baked) — baked, the
    # game imported the plant turned on its side and squashed into its place
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, axis_forward="-Z", axis_up="Y", bake_space_transform=False,
                             object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False,
                             use_custom_props=True)
    print("DONE", path)


main()
