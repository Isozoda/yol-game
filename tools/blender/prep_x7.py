# Turns the 89k-triangle Sketchfab "2019 BMW X7 xDrive40i" (FBX) into a phone-sized car:
#   blender --background --python prep_x7.py -- <in.fbx> <out.glb> [<preview.png>]
# Materials are meaningful in this source, so parts are classed by material; the four wheels are merged
# into shared meshes and are split by loose part. Nose is already toward -Y (the game's +Z).
import bpy, math, sys, re
from mathutils import Vector, Matrix
args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
PREVIEW = args[2] if len(args) > 2 else None
EXT_BUDGET, INT_BUDGET, CABIN_BUDGET = 27000, 4000, 22000

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
sc = bpy.context.scene
bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for o in [o for o in sc.objects if o.type != "MESH"]: bpy.data.objects.remove(o, do_unlink=True)
meshes = [o for o in sc.objects if o.type == "MESH"]
pts = [v.co for o in meshes for v in o.data.vertices]
ylo = min(p.y for p in pts); yhi = max(p.y for p in pts)
S = 5.15 / (yhi - ylo)                          # the FBX unit is wrong by ~65x; the real X7 is 5.15 m long
cx = (min(p.x for p in pts) + max(p.x for p in pts)) / 2; cy = (ylo + yhi) / 2; zlo = min(p.z for p in pts)
for o in meshes: o.data.transform(Matrix.Scale(S, 4) @ Matrix.Translation((-cx, -cy, -zlo)))

def tris(o): o.data.calc_loop_triangles(); return len(o.data.loop_triangles)
def select_only(o): bpy.ops.object.select_all(action="DESELECT"); o.select_set(True); bpy.context.view_layer.objects.active = o

# --- one piece per material, then one class per piece
for o in list(meshes):
    if len(o.material_slots) > 1:
        select_only(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.mesh.separate(type="MATERIAL"); bpy.ops.object.mode_set(mode="OBJECT")
meshes = [o for o in sc.objects if o.type == "MESH"]

def mk(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    b.inputs["Alpha"].default_value = alpha
    if alpha < 1: m.blend_method = "BLEND"
    if emit: b.inputs["Emission Color"].default_value = (*emit, 1); b.inputs["Emission Strength"].default_value = 1.5
    return m
CLS = {
    "paint": mk("paint", (0.05, 0.12, 0.45), 0.4, 0.25), "glass": mk("glass", (0.02, 0.03, 0.04), 0.0, 0.05, 0.35),
    "black": mk("black", (0.02, 0.02, 0.022), 0.0, 0.45), "rubber": mk("rubber", (0.012, 0.012, 0.014), 0.0, 0.85),
    "chrome": mk("chrome", (0.75, 0.77, 0.80), 1.0, 0.2), "lamp": mk("lamp", (0.9, 0.9, 0.85), 0.0, 0.1, emit=(1, 0.95, 0.8)),
    "tail": mk("tail", (0.5, 0.02, 0.02), 0.0, 0.2, emit=(0.6, 0, 0)), "interior": mk("interior", (0.05, 0.05, 0.055), 0.0, 0.7),
    "seat": mk("seat", (0.10, 0.10, 0.11), 0.0, 0.6), "rim": mk("rim", (0.55, 0.57, 0.6), 0.9, 0.3),
    "disc": mk("disc", (0.3, 0.3, 0.32), 0.8, 0.4), "plate": mk("plate", (0.9, 0.9, 0.9), 0.0, 0.5),
}
BY_MAT = {"carpaint": "paint", "Windows_glass": "glass", "Panarama_glass": "glass", "Front_lights_glass": "glass", "light_glass": "glass",
          "Front_Lights_emissive": "lamp", "Front_lights_mat_blue": "lamp", "light": "lamp",
          "Back_lights_emissive": "tail", "red_emiss": "tail", "_baked_Back_lights": "tail",
          "Chome_R": "chrome", "Chrome_S": "chrome", "Mirror": "chrome",
          "_baked_Tire": "rubber", "MEtal_R": "rim", "Koleso_support": "rim", "Koleso_tormoz_disk_mat": "disc",
          "_baked_dveri": "interior", "_baked_Potolok": "interior", "_baked_steering wheel_tonel_mtl": "interior", "_baked_Torpeda_mtl": "interior",
          "_baked_front_seats": "seat", "_baked_Back_seat": "seat", "_Nomera": "plate"}
WHEEL = ("rubber", "rim", "disc")
cabin_src = []
for o in list(meshes):
    n = o.material_slots[0].material.name if o.material_slots and o.material_slots[0].material else ""
    c = BY_MAT.get(n, "black")
    if n == "chassis": meshes.remove(o); bpy.data.objects.remove(o, do_unlink=True); continue     # the underbody: nobody sees it
    if c in ("interior", "seat"):                    # a textured copy for the detailed cabin model (loaded only when you sit inside)
        d = o.copy(); d.data = o.data.copy(); d.name = "cabin_" + o.name; d["cls"] = "cabin"
        sc.collection.objects.link(d); sc.collection.objects.unlink(d); cabin_src.append(d)
    o.data.materials.clear(); o.data.materials.append(CLS[c]); o["cls"] = c

def merge(objs, name):
    if not objs: return None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    r = bpy.context.active_object; r.name = name; return r
def decimate(o, r):
    if r >= 0.999 or tris(o) < 60: return
    select_only(o); m = o.modifiers.new("d", "DECIMATE"); m.ratio = r; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=m.name)
def weld(o):
    select_only(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0005); bpy.ops.object.mode_set(mode="OBJECT")

# --- wheels: the wheel classes merged, split by loose part, each piece to its corner
wparts = [o for o in meshes if o["cls"] in WHEEL]
wm = merge(wparts, "wheelsall")
weld(wm)
select_only(wm); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.mesh.separate(type="LOOSE"); bpy.ops.object.mode_set(mode="OBJECT")
pieces = [o for o in sc.objects if o.type == "MESH" and (o.name.startswith("wheelsall"))]
corners = {}
for o in pieces:
    c = sum((Vector(v) for v in o.bound_box), Vector()) / 8
    corners.setdefault(("F" if c.y < 0 else "R") + ("L" if c.x < 0 else "R"), []).append(o)
print("CORNERS", {k: len(v) for k, v in corners.items()})
placed = {}
for key, objs in corners.items():
    for o in objs:
        ratio = 0.55
        decimate(o, ratio)
    # the tyre is the biggest piece made mostly of rubber; its box gives the axle and the radius (arch liners and brake parts stray)
    best = None
    for o in objs:
        names = [sl.material.name if sl.material else "" for sl in o.material_slots]
        cnt = {}
        for poly in o.data.polygons: cnt[names[poly.material_index]] = cnt.get(names[poly.material_index], 0) + 1
        if not cnt or max(cnt, key=cnt.get) != "rubber": continue
        pts = [o.matrix_world @ Vector(v) for v in o.bound_box]
        ext = max(p.y for p in pts) - min(p.y for p in pts)
        if best is None or ext > best[0]: best = (ext, pts)
    pts2 = best[1]
    lo = Vector((min(p.x for p in pts2), min(p.y for p in pts2), min(p.z for p in pts2))); hi = Vector((max(p.x for p in pts2), max(p.y for p in pts2), max(p.z for p in pts2)))
    centre = (lo + hi) / 2; print("TYRE", key, round(hi.y - lo.y, 3), round(hi.z - lo.z, 3), round(hi.x - lo.x, 3))
    keep = []
    for o in objs:                       # anything that sticks out of the tyre's circle is an arch liner or suspension arm: drop it
        pts = [o.matrix_world @ Vector(v) for v in o.bound_box]
        if min(p.y for p in pts) < lo.y - 0.03 or max(p.y for p in pts) > hi.y + 0.03 or min(p.z for p in pts) < lo.z - 0.03 or max(p.z for p in pts) > hi.z + 0.03:
            bpy.data.objects.remove(o, do_unlink=True)
        else: keep.append(o)
    print("KEEP", key, len(keep), "of", len(objs)); objs = keep
    w = merge(objs, "wheel_" + key); sc.cursor.location = centre; select_only(w); bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    w.data.name = w.name; w["cls"] = "done"; placed[key] = (centre, hi.z - lo.z)
print("WHEELS", {k: (tuple(round(c, 2) for c in v[0]), round(v[1], 2)) for k, v in placed.items()})

# --- scale: wheelbase 2.5 m in the game; origin between the axles; tyres on the ground
fy = (placed["FL"][0].y + placed["FR"][0].y) / 2; ry = (placed["RL"][0].y + placed["RR"][0].y) / 2
K = 2.5 / abs(ry - fy)
ymid = (fy + ry) / 2; zground = placed["FL"][0].z - placed["FL"][1] / 2
print("K", K, "ymid", ymid, "zground", zground)

# --- body: merge by class, weld, decimate with weights, then one mesh
rest = [o for o in sc.objects if o.type == "MESH" and not o.name.startswith("wheel_")]
by = {}
for o in rest: by.setdefault(o["cls"], []).append(o)
classes = {}
for c, objs in by.items():
    m = merge(objs, "cls_" + c); m["cls"] = c; weld(m); classes[c] = m
W = {"paint": 4.0, "glass": 1.5, "chrome": 1.5, "lamp": 0.4}
ext = [m for c, m in classes.items() if c not in ("interior", "seat")]; inn = [m for c, m in classes.items() if c in ("interior", "seat")]
for name, group, budget in (("exterior", ext, EXT_BUDGET), ("interior", inn, INT_BUDGET)):
    lo, hi = 1e-6, 10.0
    for _ in range(40):
        mid = (lo + hi) / 2
        if sum(min(1.0, mid * W.get(m["cls"], 1.0)) * tris(m) for m in group) > budget: hi = mid
        else: lo = mid
    print("DECIMATE", name, sum(tris(m) for m in group), "k", round(lo, 4))
    for m in group: decimate(m, max(0.01, min(1.0, lo * W.get(m["cls"], 1.0))))
inner = merge(inn, "inner"); inner.data.name = "inner"
body = merge(ext, "body"); body.data.name = "body"
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT")
idx = [i for i, s in enumerate(body.material_slots) if s.material == CLS["tail"]]
if idx:
    body.active_material_index = idx[0]; bpy.ops.object.material_slot_select(); bpy.ops.mesh.separate(type="SELECTED")
bpy.ops.object.mode_set(mode="OBJECT")
for o in sc.objects:
    if o.type == "MESH" and o not in (body, inner) and not o.name.startswith("wheel_"): o.name = "tail"; o.data.name = "tail"

for o in [o for o in sc.objects if o.type == "MESH"]:
    select_only(o); bpy.ops.object.material_slot_remove_unused()
    # scale about the origin (wheels have their own origin: move it, then scale the mesh)
    o.location = (o.location - Vector((0, ymid, zground))) * K
    o.data.transform(Matrix.Scale(K, 4))
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
# --- the detailed cabin: original textured materials, same placement and scale as the car
CABIN_OUT = OUT.replace(".glb", "_cabin.glb")
for d in cabin_src: sc.collection.objects.link(d)
for d in cabin_src:
    d.location = (d.location - Vector((0, ymid, zground))) * K; d.data.transform(Matrix.Scale(K, 4))
cabin = merge(cabin_src, "cabin"); weld(cabin)
print("CABIN tris before", tris(cabin))
decimate(cabin, min(1.0, CABIN_BUDGET / max(1, tris(cabin))))
for m in cabin.data.materials:                   # baked textures carry an alpha channel: the cabin is solid
    m.blend_method = "OPAQUE"
    if m.use_nodes:
        for l in list(m.node_tree.links):
            if l.to_socket.name == "Alpha": m.node_tree.links.remove(l)
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED": n.inputs["Alpha"].default_value = 1.0
select_only(cabin); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
for im in bpy.data.images:
    if im.size[0] > 1024 or im.size[1] > 1024: im.scale(1024, 1024)
bpy.ops.export_scene.gltf(filepath=CABIN_OUT, export_format="GLB", use_selection=True, export_apply=True, export_yup=True,
                          export_image_format="JPEG", export_cameras=False, export_lights=False, export_animations=False)
print("CABIN", tris(cabin), CABIN_OUT, [m.name for m in cabin.data.materials])
bpy.data.objects.remove(cabin, do_unlink=True)
total = sum(tris(o) for o in sc.objects if o.type == "MESH")
print("RESULT tris", total, [(o.name, tris(o), tuple(round(x, 2) for x in o.location)) for o in sc.objects if o.type == "MESH"])
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True, export_materials="EXPORT",
                          export_cameras=False, export_lights=False, export_animations=False)
print("EXPORTED", OUT)
if PREVIEW:
    sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.render.resolution_x = 1200; sc.render.resolution_y = 600
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    bpy.ops.mesh.primitive_plane_add(size=30); g = bpy.context.active_object
    gm = bpy.data.materials.new("g"); gm.use_nodes = True; gm.node_tree.nodes["Principled BSDF"].inputs[0].default_value = (0.25, 0.25, 0.27, 1); g.data.materials.append(gm)
    bpy.ops.object.light_add(type="SUN"); bpy.context.active_object.data.energy = 4
    bpy.context.active_object.rotation_euler = (math.radians(45), math.radians(10), math.radians(-35))
    for name, loc in (("front", (5.2, -5.0, 2.0)), ("side", (7.5, 0, 1.3)), ("rear", (-5.2, 5.0, 2.0))):
        cam = bpy.data.cameras.new(name); co = bpy.data.objects.new(name, cam); bpy.context.collection.objects.link(co)
        co.location = loc; cam.lens = 38
        co.rotation_euler = (Vector((0, 0, 0.7)) - co.location).to_track_quat("-Z", "Y").to_euler()
        sc.camera = co; sc.render.filepath = PREVIEW.replace(".png", "_" + name + ".png")
        bpy.ops.render.render(write_still=True)
