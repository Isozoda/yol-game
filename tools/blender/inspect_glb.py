# blender --background --python inspect_glb.py -- <file.glb>   : prints what is inside a car model
import bpy, sys
from mathutils import Vector
f = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f)
tot = 0; lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
rows = []
for o in bpy.context.scene.objects:
    t = 0
    if o.type == "MESH":
        o.data.calc_loop_triangles(); t = len(o.data.loop_triangles); tot += t
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3): lo[i] = min(lo[i], w[i]); hi[i] = max(hi[i], w[i])
    rows.append((o.name, o.type, t, o.parent.name if o.parent else "-", tuple(round(x, 2) for x in o.matrix_world.translation), [m.name for m in o.data.materials] if o.type == "MESH" else []))
for r in rows: print("OBJ", r)
print("TOTAL TRIS", tot, "BBOX", tuple(round(x, 2) for x in lo), tuple(round(x, 2) for x in hi))
print("MATERIALS", [m.name for m in bpy.data.materials])
print("IMAGES", [(i.name, tuple(i.size)) for i in bpy.data.images])
print("ACTIONS", [(a.name, round(a.frame_range[1], 1)) for a in bpy.data.actions])
