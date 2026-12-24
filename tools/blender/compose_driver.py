# Puts the posed driver into a car GLB (see prep_person.py) and renders a see-through side view, to pick the seat position.
#   blender -b --python compose_driver.py -- car.glb person.glb out.png x y z
import bpy, sys, math
from mathutils import Vector
car, person, out = sys.argv[-6:-3]; x, y, z = (float(v) for v in sys.argv[-3:])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=car)
sc = bpy.context.scene
for o in sc.objects:
    if o.type == "MESH":
        print("PART", o.name, tuple(round(c, 2) for c in o.location), tuple(round(c, 2) for c in o.dimensions))
        for s in o.material_slots:
            m = s.material; m.blend_method = "BLEND"; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Alpha"].default_value = 0.18
before = set(sc.objects)
bpy.ops.import_scene.gltf(filepath=person)
for o in set(sc.objects) - before:
    if o.parent is None: o.location += Vector((x, y, z))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.6, 0.65, 0.7, 1)
bpy.ops.object.light_add(type="SUN"); bpy.context.active_object.data.energy = 4; bpy.context.active_object.rotation_euler = (0.8, 0.2, -0.6)
sc.render.engine = "CYCLES"; sc.cycles.samples = 12; sc.render.resolution_x = 1200; sc.render.resolution_y = 500
for name, loc in (("side", (8, 0, 0.8)), ("front", (0.2, -7, 1.0))):
    cam = bpy.data.cameras.new(name); co = bpy.data.objects.new(name, cam); sc.collection.objects.link(co); co.location = loc; cam.lens = 55
    co.rotation_euler = (Vector((0, 0, 0.7)) - co.location).to_track_quat("-Z", "Y").to_euler(); sc.camera = co
    sc.render.filepath = out.replace(".png", "_" + name + ".png"); bpy.ops.render.render(write_still=True)
