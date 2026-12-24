# Turns the 920k-triangle Sketchfab "Mercedes G-class W263 (Lexyc16, CC BY) into a phone-sized car:
#   blender --background --python prep_gclass.py -- <in.glb> <out.glb> [<preview.png>]
# Result: nose toward -Y (the game's +Z), one 'body' mesh, 'tail' lamps, four 'wheel_*' meshes with their origin
# at the wheel centre, flat-coloured classes of material ('paint' is recoloured by the game).
import bpy, bmesh, math, sys, re, os
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
PREVIEW = args[2] if len(args) > 2 else None
SCALE = 2.5/1.91                       # the game's wheelbase is 2.5 m, the real car's 2.72 m


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sc = bpy.context.scene

for m in list(bpy.data.materials): m.name = "src_" + m.name       # so that our class names are free


for m in list(bpy.data.materials): m.name = "src_" + m.name
for o in sc.objects: o.animation_data_clear()
def top_of(o):
    while o.parent and o.parent.parent and o.parent.parent.name != "root": o = o.parent
    return o.parent.name if o.parent else o.name
meshes = [o for o in sc.objects if o.type == "MESH"]
group = {o.name: o.parent.name if o.parent else o.name for o in meshes}
for o in meshes:
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
for o in [o for o in sc.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.make_single_user(object=True, obdata=True)
def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def mk(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    b.inputs["Alpha"].default_value = alpha
    if alpha < 1: m.blend_method = "BLEND"
    if emit: b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = 1.5
    return m
CLS = {
    "paint": mk("paint", (0.05, 0.12, 0.45), 0.4, 0.25),
    "glass": mk("glass", (0.02, 0.03, 0.04), 0.0, 0.05, 0.35),
    "black": mk("black", (0.02, 0.02, 0.022), 0.0, 0.45),
    "rubber": mk("rubber", (0.012, 0.012, 0.014), 0.0, 0.85),
    "chrome": mk("chrome", (0.75, 0.77, 0.80), 1.0, 0.2),
    "lamp": mk("lamp", (0.9, 0.9, 0.85), 0.0, 0.1, emit=(1, 0.95, 0.8)),
    "tail": mk("tail", (0.5, 0.02, 0.02), 0.0, 0.2, emit=(0.6, 0, 0)),
    "interior": mk("interior", (0.05, 0.05, 0.055), 0.0, 0.7),
    "seat": mk("seat", (0.10, 0.10, 0.11), 0.0, 0.6),
    "caliper": mk("caliper", (0.5, 0.02, 0.02), 0.0, 0.4),
    "rim": mk("rim", (0.55, 0.57, 0.6), 0.9, 0.3),
}

PAINT2 = os.environ.get('P2','chrome')
MAP = {"001": "paint", "002": PAINT2, "003": "black", "004": "glass", "005": "plate", "006": "rim", "007": "rubber", "008": "rim",
       "009": "black", "012": "black", "013": "tail", "014": "chrome", "015": "chrome"}
CLS["plate"] = mk("plate", (0.9, 0.9, 0.9), 0.0, 0.5)
for o in meshes:
    for slot in o.material_slots:
        slot.material = CLS[MAP[slot.material.name.split(".")[-1]]]
wheel_objs = {}
for o in meshes:
    if group[o.name].startswith("Circle"): wheel_objs.setdefault(group[o.name], []).append(o)
placed = []
for g, objs in wheel_objs.items():
    tyre = max(objs, key=lambda o: o.dimensions.z)
    centre = sum((tyre.matrix_world @ Vector(c) for c in tyre.bound_box), Vector()) / 8
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    w = bpy.context.active_object
    sc.cursor.location = centre; bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    placed.append((centre, w))
for centre, w in placed:
    w.name = "wheel_" + ("F" if centre.y < -0.9 else "R") + ("L" if centre.x < 0 else "R"); w.data.name = w.name
# --- the car: one 'body' plus the tail lamps as their own mesh (the game lights them when you brake)
rest = [o for o in sc.objects if o.type == "MESH" and not o.name.startswith("wheel_")]
bpy.ops.object.select_all(action="DESELECT")
for o in rest: o.select_set(True)
bpy.context.view_layer.objects.active = rest[0]
bpy.ops.object.join()
body = bpy.context.active_object; body.name = "body"; body.data.name = "body"
# split the tail lamps off by material
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT")
idx = [i for i, s in enumerate(body.material_slots) if s.material == CLS["tail"]]
if idx:
    body.active_material_index = idx[0]; bpy.ops.object.material_slot_select()
    bpy.ops.mesh.separate(type="SELECTED")
bpy.ops.object.mode_set(mode="OBJECT")
for o in sc.objects:
    if o.type == "MESH" and o != body and not o.name.startswith("wheel_"): o.name = "tail"; o.data.name = "tail"
for o in [o for o in sc.objects if o.type == "MESH"]:
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.material_slot_remove_unused()

# --- scale to the game's size, smooth the shading
bpy.ops.object.select_all(action="SELECT")
for o in sc.objects:
    if o.type == "MESH":
        bpy.context.view_layer.objects.active = o; o.select_set(True)
        o.location *= SCALE; o.scale *= SCALE
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
for o in sc.objects:
    if o.type == "MESH":
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
# --- the source car floats and sits off-centre: put the middle of the axles on the origin and the tyres on the ground
wf = [o for o in sc.objects if o.name.startswith("wheel_F")]; wr = [o for o in sc.objects if o.name.startswith("wheel_R")]
shift = Vector((0, -(wf[0].location.y + wr[0].location.y) / 2, -(wf[0].location.z - wf[0].dimensions.z / 2)))
for o in sc.objects:
    if o.type == "MESH": o.location += shift
print("SHIFT", tuple(round(c, 3) for c in shift))
total = sum(tris(o) for o in sc.objects if o.type == "MESH")
print("RESULT tris", total, [(o.name, tris(o), tuple(round(x, 2) for x in o.location)) for o in sc.objects if o.type == "MESH"])

bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True, export_materials="EXPORT",
                          export_cameras=False, export_lights=False, export_animations=False)
print("EXPORTED", OUT)

if PREVIEW:
    sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.cycles.device = "CPU"
    sc.render.resolution_x = 1200; sc.render.resolution_y = 600
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    bpy.ops.mesh.primitive_plane_add(size=30); g = bpy.context.active_object
    gm = bpy.data.materials.new("g"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.25, 0.25, 0.27, 1); g.data.materials.append(gm)
    bpy.ops.object.light_add(type="SUN"); bpy.context.active_object.data.energy = 4
    bpy.context.active_object.rotation_euler = (math.radians(45), math.radians(10), math.radians(-35))
    for name, loc in (("front", (5.2, -5.0, 2.0)), ("side", (7.5, 0, 1.3)), ("rear", (-5.2, 5.0, 2.0))):
        cam = bpy.data.cameras.new(name); co = bpy.data.objects.new(name, cam); bpy.context.collection.objects.link(co)
        co.location = loc; cam.lens = 38
        co.rotation_euler = (Vector((0, 0, 0.6)) - co.location).to_track_quat("-Z", "Y").to_euler()
        sc.camera = co; sc.render.filepath = PREVIEW.replace(".png", "_" + name + ".png")
        bpy.ops.render.render(write_still=True)
