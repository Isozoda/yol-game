# Turns the 260k-triangle Sketchfab "2018 BMW M5 F90" (Res1n, CC BY) into a phone-sized car:
#   blender --background --python prep_m5.py -- <in.glb> <out.glb> [<preview.png>]
# The source is a messy FBX conversion: every part sits at the origin with its position baked in,
# and the four tyres / rims / brake discs are each ONE mesh, so the wheels are split by loose part.
import bpy, math, sys, re
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
PREVIEW = args[2] if len(args) > 2 else None
SCALE = 2.5 / 2.97                      # the game's wheelbase is 2.5 m, the real car's 2.97 m
EXT_BUDGET, INT_BUDGET = 27000, 5000

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sc = bpy.context.scene
for m in list(bpy.data.materials): m.name = "src_" + m.name
for o in sc.objects: o.animation_data_clear()
meshes = [o for o in sc.objects if o.type == "MESH"]
for o in meshes:
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
for o in [o for o in sc.objects if o.type == "EMPTY"]: bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.make_single_user(object=True, obdata=True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
turn = Matrix.Scale(SCALE, 4) @ Matrix.Rotation(-math.pi / 2, 4, "Z")      # nose to -Y (the game's +Z), game size
for o in meshes: o.data.transform(turn)

def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def short(o): return (o.name.split("m5_")[-1].lower() if "m5_" in o.name else o.name.lower()).replace("trim", "tr1m")   # "trim" contains "rim"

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
    "disc": mk("disc", (0.3, 0.3, 0.32), 0.8, 0.4),
}
DELETE = ("engine", "steel_embossed", "metal_003", "undercarriage", "rim_blurred", "blkplastic", "sticker", "m_chassis", "fuel", "badge", "logo")
def kind(o):
    n = short(o)
    if any(k in n for k in DELETE): return "delete"
    if "tyre" in n or "rim" in n or "brake" in n: return "wheel"
    if any(k in n for k in ("int_", "interior", "interplastic", "leather", "seat", "steer", "stiches", "speaker", "button", "ao2", "roof2",
                            "plastic_nodet", "decals", "vent", "instrument", "am_", "h4343", "alc", "carbon_3")): return "interior"
    return "exterior"
def cls(o):
    n = short(o)
    if "tyre" in n: return "rubber"
    if "brake_disk" in n: return "disc"
    if "caliper" in n: return "caliper"
    if "rim" in n: return "rim"
    if "carpaint" in n: return "paint"
    if "glass" in n: return "glass"
    if any(k in n for k in ("lightemissive", "blinkerfront", "whitetransp", "bright_2")): return "lamp"
    if any(k in n for k in ("rearligh", "redg", "reartail", "rearred", "reargfs")): return "tail"
    if "chromey" in n or "silverside" in n or "mirror" in n or "chro" in n: return "chrome"
    if kind(o) == "interior": return "seat" if any(k in n for k in ("leather", "seat", "stiches")) else "interior"
    return "black"

for o in list(meshes):
    if kind(o) == "delete": meshes.remove(o); bpy.data.objects.remove(o, do_unlink=True)
for o in meshes:                                   # glTF import splits vertices at every UV seam: weld them, or Decimate tears holes
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode="OBJECT")
cabin_src = []
for o in meshes:
    if kind(o) == "interior":                      # a textured copy for the detailed cabin (loaded only when you sit inside)
        d = o.copy(); d.data = o.data.copy(); d.name = "cabin_" + o.name; d["cls"] = "cabin"
        sc.collection.objects.link(d); sc.collection.objects.unlink(d); cabin_src.append(d)
for o in meshes:
    c = cls(o); o.data.materials.clear(); o.data.materials.append(CLS[c]); o["cls"] = c; o["kind"] = kind(o)

# --- wheels: merge every wheel part, split into loose pieces, hand each piece to the nearest corner
def decimate(o, r):
    if r >= 0.999 or tris(o) < 60: return
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    m = o.modifiers.new("d", "DECIMATE"); m.ratio = r; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=m.name)
WR = {"rubber": 0.55, "rim": 0.55, "disc": 0.6, "caliper": 0.6}
parts = []
for o in [o for o in meshes if o["kind"] == "wheel"]:
    decimate(o, WR.get(o["cls"], 0.6))
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="LOOSE"); bpy.ops.object.mode_set(mode="OBJECT")
corners = {}
for o in [o for o in sc.objects if o.type == "MESH" and (o.get("kind") == "wheel")]:
    c = sum((Vector(v) for v in o.bound_box), Vector()) / 8
    key = ("F" if c.y < 0 else "R") + ("L" if c.x < 0 else "R")
    corners.setdefault(key, []).append(o)
placed = {}
for key, objs in corners.items():
    pts = [Vector(v) for o in objs for v in o.bound_box]          # every part of one wheel: the box centre is the axle
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts))); hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    centre = (lo + hi) / 2
    print("CORNER", key, len(objs), tuple(round(x, 2) for x in lo), tuple(round(x, 2) for x in hi))
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    w = bpy.context.active_object
    sc.cursor.location = centre; bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    w.name = "wheel_" + key; w.data.name = w.name; w["kind"] = "done"
    # one material slot per class used (parts carried their own materials through the join)
    placed[key] = (round(centre.x, 2), round(centre.y, 2), round(centre.z, 2), tris(w))
print("WHEELS", placed)

# --- decimate exterior / interior to a phone budget
groups = {"exterior": [], "interior": []}
for o in sc.objects:
    if o.type == "MESH" and o.get("kind") in groups: groups[o["kind"]].append(o)
def weight(o):
    c = o["cls"]
    if c == "paint": return 4.0
    if c in ("glass", "chrome"): return 1.5
    if c == "lamp": return 0.35
    return 1.0
for k, objs in groups.items():
    budget = EXT_BUDGET if k == "exterior" else INT_BUDGET
    big = [o for o in objs if tris(o) >= 200]; small = [o for o in objs if tris(o) < 200]
    spare = budget - sum(tris(o) for o in small)
    lo, hi = 1e-6, 10.0
    for _ in range(40):
        mid = (lo + hi) / 2
        if sum(min(1.0, mid * weight(o)) * tris(o) for o in big) > spare: hi = mid
        else: lo = mid
    print("DECIMATE", k, len(objs), sum(tris(o) for o in objs), "k", round(lo, 4))
    for o in big: decimate(o, max(0.01, min(1.0, lo * weight(o))))

# --- one body, tail lamps on their own
rest = [o for o in sc.objects if o.type == "MESH" and not o.name.startswith("wheel_")]
def joined(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    r = bpy.context.active_object; r.name = name; r.data.name = name; return r
rest_in = [o for o in rest if o.get("kind") == "interior"]; rest_out = [o for o in rest if o.get("kind") != "interior"]
inner = joined(rest_in, "inner")
body = joined(rest_out, "body")
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT")
idx = [i for i, s in enumerate(body.material_slots) if s.material == CLS["tail"]]
if idx:
    body.active_material_index = idx[0]; bpy.ops.object.material_slot_select()
    bpy.ops.mesh.separate(type="SELECTED")
bpy.ops.object.mode_set(mode="OBJECT")
for o in sc.objects:
    if o.type == "MESH" and o not in (body, inner) and not o.name.startswith("wheel_"): o.name = "tail"; o.data.name = "tail"
for o in [o for o in sc.objects if o.type == "MESH"]:
    bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.material_slot_remove_unused()
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
# --- the detailed cabin: original textured materials
def lowest(o): return min((o.matrix_world @ Vector(v)).z for v in o.bound_box)
dropped = [d for d in cabin_src if lowest(d) > 5.0]      # the head-liner and roof parts above the driver's eyes would only hide the road
print("CABIN dropped", [d.name for d in dropped])
cabin_src = [d for d in cabin_src if d not in dropped]
for d in dropped: bpy.data.objects.remove(d)
for d in cabin_src: sc.collection.objects.link(d)
bpy.ops.object.select_all(action="DESELECT")
for d in cabin_src: d.select_set(True)
bpy.context.view_layer.objects.active = cabin_src[0]; bpy.ops.object.join()
cabin = bpy.context.active_object; cabin.name = "cabin"
print("CABIN tris before", tris(cabin))
decimate(cabin, min(1.0, 22000 / max(1, tris(cabin))))
for m in cabin.data.materials:
    m.blend_method = "OPAQUE"
    if m.use_nodes:
        for l in list(m.node_tree.links):
            if l.to_socket.name == "Alpha": m.node_tree.links.remove(l)
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED": n.inputs["Alpha"].default_value = 1.0
for im in bpy.data.images:
    if im.size[0] > 1024 or im.size[1] > 1024: im.scale(1024, 1024)
bpy.ops.object.select_all(action="DESELECT"); cabin.select_set(True); bpy.context.view_layer.objects.active = cabin
bpy.ops.export_scene.gltf(filepath=OUT.replace(".glb", "_cabin.glb"), export_format="GLB", use_selection=True, export_apply=True, export_yup=True,
                          export_image_format="JPEG", export_cameras=False, export_lights=False, export_animations=False)
print("CABIN", tris(cabin), len(cabin.data.materials))
bpy.data.objects.remove(cabin, do_unlink=True)
total = sum(tris(o) for o in sc.objects if o.type == "MESH")
print("RESULT tris", total, [(o.name, tris(o), tuple(round(x, 2) for x in o.location), tuple(round(x, 2) for x in o.dimensions)) for o in sc.objects if o.type == "MESH"])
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
