# Poses the rigged scan "Rigged T-Pose Human Male" (Mike Alger, CC BY) as a driver and bakes it into one mesh:
#   blender --background --python prep_person.py -- <in.glb> <out.glb> <scale> [<preview.png>]
# The game has no skeleton animation, so the pose is applied to the mesh. Origin = the hip joint, facing -Y (the game's +Z).
import bpy, math, sys
from mathutils import Vector, Quaternion
args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT, SCALE = args[0], args[1], float(args[2])
PREVIEW = args[3] if len(args) > 3 else None
TRIS = 6500

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == "ARMATURE")
meshes = [o for o in sc.objects if o.type == "MESH" and o.parent == arm]
for o in [o for o in sc.objects if o.type == "MESH" and o not in meshes]: bpy.data.objects.remove(o, do_unlink=True)

bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode="POSE")
import re
def pb(n): return next(b for b in arm.pose.bones if re.fullmatch("mixamorig_%s_\\d+" % n, b.name))
def world_head(b): return arm.matrix_world @ b.head
def aim(name, child, target):
    """Rotate bone `name` about its head so that the line to `child`'s head points along `target`."""
    b, c = pb(name), pb(child)
    cur = (c.head - b.head).normalized()
    q = cur.rotation_difference(Vector(target).normalized())
    M = b.matrix.copy(); t = M.translation.copy()
    M.translation = Vector((0, 0, 0)); M = q.to_matrix().to_4x4() @ M; M.translation = t
    b.matrix = M; bpy.context.view_layer.update()
# facing -Y, up Z.  Legs forward on the seat, shins down, arms forward to the wheel.
aim("LeftUpLeg", "LeftLeg", (0.10, -1, 0.12));  aim("RightUpLeg", "RightLeg", (-0.10, -1, 0.12))
aim("LeftLeg", "LeftFoot", (0.02, -0.30, -1));  aim("RightLeg", "RightFoot", (-0.02, -0.30, -1))
aim("LeftArm", "LeftForeArm", (0.22, -0.40, -0.90)); aim("RightArm", "RightForeArm", (-0.22, -0.40, -0.90))
aim("LeftForeArm", "LeftHand", (0.10, -1.0, 0.30)); aim("RightForeArm", "RightHand", (-0.10, -1.0, 0.30))
aim("Spine", "Spine1", (0, 0.10, 1))
bpy.ops.object.mode_set(mode="OBJECT")

hip = world_head(pb("Hips"))
for o in meshes:
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    o.shape_key_clear()
    for m in list(o.modifiers):
        if m.type == "ARMATURE": bpy.ops.object.modifier_apply(modifier=m.name)
    mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
bpy.data.objects.remove(arm, do_unlink=True)
# one mesh, one material (all of them use the same diffuse texture)
bpy.ops.object.select_all(action="DESELECT")
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]; bpy.ops.object.join()
p = bpy.context.active_object; p.name = "person"; p.data.name = "person"
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
mat0 = p.material_slots[0].material
for s in p.material_slots: s.material = mat0
bpy.ops.object.material_slot_remove_unused()
for im in bpy.data.images:
    if im.size[0] > 1024: im.scale(1024, 1024)
p.data.calc_loop_triangles(); before = len(p.data.loop_triangles)
m = p.modifiers.new("d", "DECIMATE"); m.ratio = min(1.0, TRIS / before); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=m.name)
p.data.calc_loop_triangles()
for v in p.data.vertices: v.co = (v.co - hip) * SCALE
p.matrix_world.identity()
print("PERSON tris", before, "->", len(p.data.loop_triangles), "hip", tuple(round(x, 3) for x in hip),
      "bbox", [tuple(round(c, 2) for c in (min(v.co[i] for v in p.data.vertices) for i in range(3)))], [tuple(round(max(v.co[i] for v in p.data.vertices), 2) for i in range(3))])
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True, export_materials="EXPORT",
                          export_cameras=False, export_lights=False, export_animations=False, export_image_format="JPEG", export_jpeg_quality=80)
print("EXPORTED", OUT)
if PREVIEW:
    sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.render.resolution_x = 900; sc.render.resolution_y = 600
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.65, 0.7, 1)
    bpy.ops.object.light_add(type="SUN"); bpy.context.active_object.data.energy = 4; bpy.context.active_object.rotation_euler = (0.8, 0.2, -0.6)
    for name, loc in (("side", (4, 0, 0.3)), ("front", (0.8, -3.5, 0.6))):
        cam = bpy.data.cameras.new(name); co = bpy.data.objects.new(name, cam); sc.collection.objects.link(co); co.location = loc; cam.lens = 40
        co.rotation_euler = (Vector((0, 0, 0.2)) - co.location).to_track_quat("-Z", "Y").to_euler(); sc.camera = co
        sc.render.filepath = PREVIEW.replace(".png", "_" + name + ".png"); bpy.ops.render.render(write_still=True)
