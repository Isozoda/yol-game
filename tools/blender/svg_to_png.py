# blender --background --python svg_to_png.py -- <in_dir> <out_dir>   (white icon on a clear background, 256 px)
import bpy, sys, os, glob
from mathutils import Vector
inp, out = sys.argv[sys.argv.index("--") + 1:][:2]
for f in sorted(glob.glob(os.path.join(inp, "*.svg"))):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_curve.svg(filepath=f)
    objs = [o for o in bpy.context.scene.objects if o.type == "CURVE"]
    lo = Vector((1e9, 1e9, 0)); hi = Vector((-1e9, -1e9, 0))
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            lo.x = min(lo.x, w.x); lo.y = min(lo.y, w.y); hi.x = max(hi.x, w.x); hi.y = max(hi.y, w.y)
    # the viewBox is 24 x 24, so frame that square around the centre of the drawing
    size = max(hi.x - lo.x, hi.y - lo.y)
    centre = (lo + hi) / 2
    cam = bpy.data.cameras.new("c"); cam.type = "ORTHO"; cam.ortho_scale = size * 1.0
    co = bpy.data.objects.new("c", cam); bpy.context.collection.objects.link(co)
    co.location = (centre.x, centre.y, 10); bpy.context.scene.camera = co
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "FLAT"; sc.display.shading.color_type = "SINGLE"; sc.display.shading.single_color = (1, 1, 1)
    sc.display.render_aa = "16"
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = 256
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    sc.render.filepath = os.path.join(out, os.path.splitext(os.path.basename(f))[0] + ".png")
    bpy.ops.render.render(write_still=True)
    print("ICON", sc.render.filepath)
