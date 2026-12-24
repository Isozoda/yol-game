# Turns the 920k-triangle Sketchfab "Hyundai Elantra N (2026)" (geyges, Free Standard licence) into a phone-sized car:
#   blender --background --python prep_elantra.py -- <in.glb> <out.glb> [<preview.png>]
# Result: nose toward -Y (the game's +Z), one 'body' mesh, 'tail' lamps, four 'wheel_*' meshes with their origin
# at the wheel centre, flat-coloured classes of material ('paint' is recoloured by the game).
import bpy, bmesh, math, sys, re
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
PREVIEW = args[2] if len(args) > 2 else None
SCALE = 0.90                       # the game's wheelbase is 2.5 m, the real car's 2.72 m
EXT_BUDGET, INT_BUDGET, WHEEL_BUDGET = 30000, 7000, 2200

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sc = bpy.context.scene

for m in list(bpy.data.materials): m.name = "src_" + m.name       # so that our class names are free

# --- no animations: the doors stay as they were imported (closed)
for o in sc.objects: o.animation_data_clear()
for a in list(bpy.data.actions): bpy.data.actions.remove(a)

def top_of(o):
    while o.parent: o = o.parent
    return o.name

meshes = [o for o in sc.objects if o.type == "MESH"]
group = {o.name: top_of(o) for o in meshes}
for o in meshes:                                   # free every mesh from the hierarchy, keeping its place in the world
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
for o in [o for o in sc.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o, do_unlink=True)

bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.make_single_user(object=True, obdata=True)        # copies that share a mesh must be able to change alone

def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def size(o): return max(o.dimensions)
def kind(o):
    g = group[o.name]
    if "Wheel" in g: return "wheel"
    if "Interior" in g or "Seat" in g: return "interior"
    return "exterior"

# --- drop interior knick-knacks nobody can see
for o in list(meshes):
    if kind(o) == "interior" and size(o) < 0.10:
        meshes.remove(o); bpy.data.objects.remove(o, do_unlink=True)

# --- a few classes of material instead of sixty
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
def classify(mat, obj):
    n = mat.name if mat else ""
    nl = n.lower()
    if "ylspf" in nl or "paintstandardgloss" in nl: return "paint"
    if "glass" in nl and "headlight" not in nl and "bumperlight" not in nl: return "glass"
    if "bumperlight" in nl or nl.startswith("red") and "caliper" not in nl: return "tail"
    if "headlight" in nl or "whitebump" in nl or "orange" in nl: return "tail" if obj.location.y > 0.5 else "lamp"
    if "caliper" in nl: return "caliper"
    if "chrome" in nl or "silver" in nl or "mirror" in nl or "brakedisc" in nl: return "chrome"
    if "tyre" in nl: return "rubber"
    if "leather" in nl or "fabric" in nl or "carpet" in nl or "seat" in nl or "stitch" in nl or "nblue" in nl: return "seat"
    if "interior" in nl or "grey" in nl: return "interior"
    return "black"
unmapped = {}
for o in meshes:
    kinds = []
    for i, slot in enumerate(o.material_slots):
        c = classify(slot.material, o)
        unmapped.setdefault(slot.material.name if slot.material else "-", c)
        kinds.append(c)
    for i, c in enumerate(kinds): o.material_slots[i].material = CLS[c]
    if not kinds: o.data.materials.append(CLS["black"])

# --- decimate to a phone budget
groups = {"exterior": [], "interior": [], "wheel": []}
for o in meshes: groups[kind(o)].append(o)
budget = {"exterior": EXT_BUDGET, "interior": INT_BUDGET, "wheel": WHEEL_BUDGET * 4}
def weight(o):
    n = o.name.lower(); g = group[o.name]
    if "BodyPaint" in g: return 5.0                        # the panels that make the silhouette keep the most detail
    if "WingMirror" in o.name or "wiper" in n or "bamper_rear_part" in n: return 0.3
    if "glass" in n or "bumper" in n or "grill" in n or "light" in n: return 1.5
    return 1.0
for k, objs in groups.items():
    big = [o for o in objs if tris(o) >= 200]; small = [o for o in objs if tris(o) < 200]
    spare = budget[k] - sum(tris(o) for o in small)
    lo, hi = 1e-6, 10.0                                     # find k with sum(min(1, k*w)*tris) == spare
    for _ in range(40):
        mid = (lo + hi) / 2
        if sum(min(1.0, mid * weight(o)) * tris(o) for o in big) > spare: hi = mid
        else: lo = mid
    print("DECIMATE", k, "objects", len(objs), "tris", sum(tris(o) for o in objs), "k", round(lo, 4))
    for o in big:
        r = max(0.01, min(1.0, lo * weight(o)))
        bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
        m = o.modifiers.new("d", "DECIMATE"); m.ratio = r; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=m.name)

# --- wheels: each one a mesh with its origin on the axle
wheel_objs = {}
for o in groups["wheel"]: wheel_objs.setdefault(group[o.name], []).append(o)
placed = []
for g, objs in wheel_objs.items():
    tyre = max(objs, key=lambda o: o.dimensions.z)
    centre = sum((o.matrix_world @ Vector(c) for o in [tyre] for c in tyre.bound_box), Vector()) / 8
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    w = bpy.context.active_object
    sc.cursor.location = centre; bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    placed.append((centre, w))
for centre, w in placed:
    fl = ("F" if centre.y < 0 else "R") + ("L" if centre.x < 0 else "R")
    w.name = "wheel_" + fl
    w.data.name = w.name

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
total = sum(tris(o) for o in sc.objects if o.type == "MESH")
print("RESULT tris", total, [(o.name, tris(o), tuple(round(x, 2) for x in o.location)) for o in sc.objects if o.type == "MESH"])
print("CLASS MAP", unmapped)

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
