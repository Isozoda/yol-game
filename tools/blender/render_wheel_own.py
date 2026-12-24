import bpy,math
bpy.ops.wm.read_factory_settings(use_empty=True)
def mat(c,r=0.45):
    m=bpy.data.materials.new("m");m.use_nodes=True;b=m.node_tree.nodes["Principled BSDF"];b.inputs["Base Color"].default_value=c;b.inputs["Roughness"].default_value=r;return m
dark=mat((0.05,0.05,0.055,1),0.55);metal=mat((0.55,0.56,0.6,1),0.25)
def add(o,m):
    o.data.materials.append(m);bpy.ops.object.shade_smooth()
# rim: torus facing camera (camera along -Y looking +Y => ring in XZ plane)
bpy.ops.mesh.primitive_torus_add(major_radius=1.0,minor_radius=0.12,major_segments=64,minor_segments=24,rotation=(math.radians(90),0,0));add(bpy.context.object,dark)
# hub
bpy.ops.mesh.primitive_cylinder_add(radius=0.30,depth=0.16,rotation=(math.radians(90),0,0));add(bpy.context.object,dark)
bpy.ops.mesh.primitive_cylinder_add(radius=0.16,depth=0.19,rotation=(math.radians(90),0,0));add(bpy.context.object,metal)
# 3 spokes (left, right, bottom)
for ang in (0,180,270):
    a=math.radians(ang)
    bpy.ops.mesh.primitive_cube_add(size=1,location=(math.cos(a)*0.55,0,math.sin(a)*0.55))
    o=bpy.context.object;o.scale=(0.55,0.07,0.09);o.rotation_euler=(0,-a,0);add(o,dark)
cam=bpy.data.cameras.new("c");cam.type='ORTHO';cam.ortho_scale=2.6
co=bpy.data.objects.new("c",cam);bpy.context.collection.objects.link(co);co.location=(0,-6,0);co.rotation_euler=(math.radians(90),0,0);bpy.context.scene.camera=co
for loc,e in(((3,-4,4),5),((-4,-3,-2),2)):
    l=bpy.data.lights.new("l","SUN");l.energy=e;lo=bpy.data.objects.new("l",l);bpy.context.collection.objects.link(lo);lo.rotation_euler=(math.radians(50),0,math.radians(30 if loc[0]>0 else -40))
bpy.context.scene.world=bpy.data.worlds.new("w");bpy.context.scene.world.color=(0.4,0.4,0.4)
s=bpy.context.scene;s.render.film_transparent=True;s.render.resolution_x=s.render.resolution_y=512;s.render.image_settings.color_mode='RGBA'
s.render.filepath="/tmp/claude-1000/s/564333458623/scratchpad/ram/wheel_own.png";bpy.ops.render.render(write_still=True)
