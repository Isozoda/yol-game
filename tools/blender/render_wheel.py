# Renders the Volkswagen steering wheel (Sketchfab, see docs/ASSET_LICENSES.md) from the driver's seat as a transparent PNG
# for the on-screen wheel:  blender -b --python render_wheel.py -- in.glb out.png
import bpy, sys, math
from mathutils import Vector, Matrix
SRC, OUT = sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sc = bpy.context.scene
meshes = [o for o in sc.objects if o.type == "MESH"]
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pts = [v.co.copy() for o in meshes for v in o.data.vertices]
lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
print("BBOX", tuple(round(c, 3) for c in lo), tuple(round(c, 3) for c in hi))
c = (lo + hi) / 2
for o in meshes: o.data.transform(Matrix.Translation(-c))
size = hi - lo
# the thin axis is the wheel's axis
axis = min(range(3), key=lambda i: size[i])
print("THIN AXIS", "xyz"[axis], [round(x, 3) for x in size])
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
bpy.ops.object.light_add(type="AREA"); L = bpy.context.active_object; L.data.energy = 400; L.data.size = 4
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.render.film_transparent = True
sc.render.resolution_x = 768; sc.render.resolution_y = 768
cam = bpy.data.cameras.new("c"); co = bpy.data.objects.new("c", cam); sc.collection.objects.link(co); cam.type = "ORTHO"
d = max(size[i] for i in range(3) if i != axis) * 1.04; cam.ortho_scale = d
loc = Vector((0, 0, 0)); loc[axis] = -1.5 * max(size)
for sign in (-1, 1):
    loc[axis] = sign * 1.5 * max(size)
    co.location = loc
    co.rotation_euler = (Vector((0, 0, 0)) - loc).to_track_quat("-Z", "Z" if axis != 2 else "Y").to_euler()
    L.location = loc + Vector((0, 0, 1)) * 2 if axis != 2 else loc + Vector((0, 1, 0)) * 2
    sc.camera = co; sc.render.filepath = OUT.replace(".png", "_%s.png" % ("a" if sign < 0 else "b")); bpy.ops.render.render(write_still=True)
