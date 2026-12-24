# Builds the village sedan for the game. Run:  blender --background --python make_sedan.py -- <out.glb> [<preview.png>]
# Car axes: the nose points to -Y in Blender, which becomes +Z in the game. Size matches CarSim (wheelbase 2.5, track 1.5).
import bpy, bmesh, math, sys
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/sedan.glb"
PREVIEW = argv[1] if len(argv) > 1 else None

bpy.ops.wm.read_factory_settings(use_empty=True)

def mat(name, rgb, metal=0.0, rough=0.5, alpha=1.0, emit=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (emit[0], emit[1], emit[2], 1)
        b.inputs["Emission Strength"].default_value = 2.0
    return m

M = {
    "paint": mat("paint", (0.05, 0.12, 0.45), 0.4, 0.25),
    "glass": mat("glass", (0.03, 0.045, 0.06), 0.0, 0.05),
    "black": mat("black", (0.02, 0.02, 0.025), 0.0, 0.5),
    "rubber": mat("rubber", (0.012, 0.012, 0.014), 0.0, 0.85),
    "chrome": mat("chrome", (0.78, 0.8, 0.84), 1.0, 0.2),
    "lamp": mat("lamp", (0.95, 0.93, 0.85), 0.0, 0.1, emit=(1, 0.95, 0.8)),
    "tail": mat("tail", (0.55, 0.02, 0.02), 0.0, 0.2, emit=(0.6, 0, 0)),
    "plate": mat("plate", (0.92, 0.92, 0.9), 0.0, 0.5),
}
SLOT = {k: i for i, k in enumerate(M)}

def P(x, h, z):                       # car coordinates (x right, h up, z forward) -> Blender
    return Vector((x, -z, h))

def new_obj(name, bm, mats):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for k in mats: me.materials.append(M[k])
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob

def smooth(ob, angle=40):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))
    ob.select_set(False)

def loft(stations, rings, closed_caps=True):
    """stations: list of z; rings: list of ring point lists (x,h) of the same length."""
    bm = bmesh.new()
    vs = [[bm.verts.new(P(x, h, z)) for (x, h) in ring] for z, ring in zip(stations, rings)]
    n = len(vs[0])
    faces = []
    for s in range(len(vs) - 1):
        for i in range(n):
            j = (i + 1) % n
            faces.append(bm.faces.new((vs[s][i], vs[s][j], vs[s + 1][j], vs[s + 1][i])))
    if closed_caps:
        bm.faces.new(vs[0][::-1]); bm.faces.new(vs[-1])
    return bm, faces

def box(name, mname, c, size, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[2], v.co.z * size[1]))   # size = (x, height, length)
    ob = new_obj(name, bm, [mname])
    ob.location = P(*c)
    if bevel > 0:
        m = ob.modifiers.new("b", "BEVEL"); m.width = bevel; m.segments = 2
    return ob

# ---------------------------------------------------------------- lower body
Z = [-2.05, -1.97, -1.5, -0.6, 0.6, 1.3, 1.92, 2.05]
TOP = [0.80, 0.95, 0.99, 0.96, 0.93, 0.90, 0.83, 0.66]
BOT = [0.46, 0.34, 0.27, 0.26, 0.26, 0.27, 0.32, 0.42]
W = [0.70, 0.83, 0.89, 0.90, 0.90, 0.89, 0.85, 0.70]
rings = []
for top, bot, w in zip(TOP, BOT, W):
    a = w * 0.80
    rings.append([(-a, bot), (a, bot), (w, bot + 0.14), (w, top - 0.26), (w * 0.965, top - 0.07),
                  (w * 0.64, top), (-w * 0.64, top), (-w * 0.965, top - 0.07), (-w, top - 0.26), (-w, bot + 0.14)])
bm, _ = loft(Z, rings)
body = new_obj("body", bm, ["paint"])
sub = body.modifiers.new("s", "SUBSURF"); sub.levels = 1; sub.render_levels = 1

# wheel arches
for sx in (-1, 1):
    for sz in (-1, 1):
        bpy.ops.mesh.primitive_cylinder_add(radius=0.43, depth=0.5, vertices=24, location=P(sx * 0.9, 0.33, sz * 1.25), rotation=(0, math.pi / 2, 0))
        cut = bpy.context.active_object
        bm2 = body.modifiers.new("arch", "BOOLEAN"); bm2.object = cut; bm2.operation = "DIFFERENCE"; bm2.solver = "EXACT"
        cut.hide_set(True); cut.hide_render = True
        cut.name = "cut"

# ---------------------------------------------------------------- cabin (glass with paint roof)
CZ = [-1.70, -1.28, 0.10, 0.98]
CR = [  # base half width, base h, roof half width, roof h
    (0.76, 0.97, 0.70, 0.99),
    (0.79, 0.97, 0.60, 1.45),
    (0.80, 0.95, 0.62, 1.47),
    (0.77, 0.92, 0.72, 0.97)]
rings = [[(-b, bh), (b, bh), (r, rh), (-r, rh)] for b, bh, r, rh in CR]
bm, faces = loft(CZ, rings)
cabin = new_obj("cabin", bm, ["glass", "paint"])
# the roof (face between roof corners) is paint, the rest glass
bpy.context.view_layer.objects.active = cabin
me = cabin.data
for p in me.polygons:
    c = p.center
    p.material_index = 1 if (p.normal.z > 0.9 and c.z > 1.2) else 0
bpy.ops.object.shade_flat()
bev = cabin.modifiers.new("b", "BEVEL"); bev.width = 0.03; bev.segments = 2

# pillars and roof rails (paint) so the greenhouse reads as a car
def beam(name, mname, a, b, t=0.06):
    pa, pb = P(*a), P(*b)
    d = pb - pa
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * t, v.co.y * t, v.co.z * d.length))
    ob = new_obj(name, bm, [mname])
    ob.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    ob.location = (pa + pb) / 2
    return ob

for sx in (-1, 1):
    beam("Apillar", "paint", (sx * 0.775, 0.93, 0.97), (sx * 0.625, 1.475, 0.10), 0.07)
    beam("Cpillar", "paint", (sx * 0.765, 0.98, -1.68), (sx * 0.605, 1.455, -1.28), 0.10)
    beam("Bpillar", "paint", (sx * 0.80, 0.955, -0.47), (sx * 0.625, 1.47, -0.47), 0.08)
    beam("rail", "paint", (sx * 0.605, 1.455, -1.28), (sx * 0.625, 1.475, 0.10), 0.06)
    beam("belt", "black", (sx * 0.80, 0.955, -1.45), (sx * 0.80, 0.95, 0.90), 0.035)

# ---------------------------------------------------------------- details
box("grille", "black", (0, 0.58, 2.03), (0.80, 0.18, 0.06), 0.02)
box("bumperF", "black", (0, 0.36, 2.0), (1.50, 0.22, 0.18), 0.04)
box("bumperR", "black", (0, 0.38, -2.0), (1.50, 0.22, 0.18), 0.04)
box("plateF", "plate", (0, 0.38, 2.10), (0.50, 0.12, 0.02))
box("plateR", "plate", (0, 0.66, -2.07), (0.50, 0.12, 0.02))
for sx in (-1, 1):
    box("headlight", "lamp", (sx * 0.64, 0.72, 1.98), (0.32, 0.09, 0.10), 0.03)
    box("tail", "tail", (sx * 0.64, 0.84, -2.0), (0.42, 0.10, 0.12), 0.03)
    box("skirt", "black", (sx * 0.895, 0.30, 0.0), (0.04, 0.12, 1.45), 0.02)
    box("mirror", "paint", (sx * 0.91, 1.02, 0.55), (0.14, 0.09, 0.10), 0.03)
    box("doorline1", "black", (sx * 0.90, 0.62, -0.46), (0.01, 0.55, 0.02))
    box("doorline2", "black", (sx * 0.90, 0.62, 0.50), (0.01, 0.55, 0.02))
    box("handle", "chrome", (sx * 0.905, 0.80, 0.20), (0.015, 0.03, 0.16), 0.005)
    box("handleR", "chrome", (sx * 0.905, 0.80, -0.75), (0.015, 0.03, 0.16), 0.005)

# ---------------------------------------------------------------- wheels (separate objects, axle on X, origin at the centre)
def wheel(name, pos):
    bpy.ops.mesh.primitive_cylinder_add(radius=0.33, depth=0.22, vertices=28, location=pos, rotation=(0, math.pi / 2, 0))
    tyre = bpy.context.active_object; tyre.name = name
    tyre.data.materials.append(M["rubber"])
    bev = tyre.modifiers.new("b", "BEVEL"); bev.width = 0.05; bev.segments = 3
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    smooth(tyre, 50)
    # the rim: a disc on the outer face and a few spokes
    side = 1 if pos[0] > 0 else -1
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.235, radius2=0.235, depth=0.025)
    for v in bm.verts: v.co = Vector((v.co.z, v.co.y, v.co.x))          # cone axis -> X
    for v in bm.verts: v.co.x += side * 0.118
    rim = new_obj(name + "_rim", bm, ["chrome"])
    rim.parent = tyre; rim.location = (0, 0, 0)
    for k in range(5):
        a = k * math.tau / 5
        b = bmesh.new(); bmesh.ops.create_cube(b, size=1.0)
        for v in b.verts:
            y, z = v.co.y * 0.05, v.co.z * 0.42
            v.co = Vector((v.co.x * 0.02 + side * 0.130, y, z))
        bmesh.ops.rotate(b, cent=(side * 0.130, 0, 0), matrix=__import__("mathutils").Matrix.Rotation(a, 3, "X"), verts=b.verts)
        for v in b.verts: v.co.z += 0
        sp = new_obj(name + "_sp%d" % k, b, ["black"])
        sp.parent = tyre
    return tyre

for nm, sx, sz in (("wheel_FL", -1, 1), ("wheel_FR", 1, 1), ("wheel_RL", -1, -1), ("wheel_RR", 1, -1)):
    wheel(nm, P(sx * 0.75, 0.33, sz * 1.25))

# the body shade
smooth(body, 35)
# under the car
box("floor", "black", (0, 0.30, 0), (1.45, 0.05, 3.7))

# ---------------------------------------------------------------- bake the arches, then drop the cutters
bpy.context.view_layer.objects.active = body
body.select_set(True)
for m in list(body.modifiers):
    bpy.ops.object.modifier_apply(modifier=m.name)
body.select_set(False)
for o in [o for o in bpy.data.objects if o.name.startswith("cut")]:
    bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- export
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", export_apply=True, export_yup=True,
                          export_materials="EXPORT", export_cameras=False, export_lights=False)
print("EXPORTED", OUT)

# ---------------------------------------------------------------- preview
if PREVIEW:
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = 16; sc.cycles.device = "CPU"
    sc.render.resolution_x = 1200; sc.render.resolution_y = 600
    world = bpy.data.worlds.new("w"); sc.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.72, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0)); g = bpy.context.active_object
    g.data.materials.append(mat("ground", (0.25, 0.25, 0.27), 0, 0.9))
    bpy.ops.object.light_add(type="SUN", location=(4, -4, 8)); bpy.context.active_object.data.energy = 4
    bpy.context.active_object.rotation_euler = (math.radians(45), math.radians(10), math.radians(-35))
    for name, loc in (("front", (5.2, -5.0, 2.0)), ("side", (7.5, 0, 1.3))):
        cam = bpy.data.cameras.new(name); co = bpy.data.objects.new(name, cam); bpy.context.collection.objects.link(co)
        co.location = loc; cam.lens = 38
        d = Vector((0, 0, 0.7)) - co.location
        co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
        sc.camera = co
        sc.render.filepath = PREVIEW.replace(".png", "_" + name + ".png")
        bpy.ops.render.render(write_still=True)

if "--debug" in sys.argv:
    for o in bpy.data.objects:
        if o.name.startswith("wheel_FR"):
            print("DBG", o.name, tuple(round(x,3) for x in o.matrix_world.translation), [tuple(round(c,3) for c in (o.matrix_world @ Vector(v)))  for v in o.bound_box][:2])
