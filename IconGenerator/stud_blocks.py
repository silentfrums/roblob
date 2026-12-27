# Renders the tumbling cartoon stud block that floats in the jelly, as plain grey tones. cartoon_blocks.py adds the colors.
# blender -b --factory-startup -P IconGenerator/stud_blocks.py -- OUTFOLDER
import bpy, sys, math
from mathutils import Matrix, Vector
out = sys.argv[sys.argv.index('--') + 1]; FRAMES, SIZE = 24, 384
sc = bpy.context.scene
for o in list(bpy.data.objects): bpy.data.objects.remove(o)

def flat(name, back=False):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    t = m.node_tree; t.nodes.clear(); o = t.nodes.new('ShaderNodeOutputMaterial'); e = t.nodes.new('ShaderNodeEmission'); t.links.new(e.outputs[0], o.inputs[0])
    if back: e.inputs[0].default_value = (0, 0, 0, 1); m.use_backface_culling = True; return m
    g = t.nodes.new('ShaderNodeNewGeometry'); d = t.nodes.new('ShaderNodeVectorMath'); d.operation = 'DOT_PRODUCT'; d.inputs[1].default_value = Vector((-.45, -.45, .77)).normalized()
    r = t.nodes.new('ShaderNodeValToRGB'); r.color_ramp.interpolation = 'CONSTANT'; c = r.color_ramp.elements
    c[0].position = 0; c[0].color = (.1, .1, .1, 1); c[1].position = .22; c[1].color = (.4, .4, .4, 1); x = c.new(.72); x.color = (1, 1, 1, 1)
    t.links.new(g.outputs['Normal'], d.inputs[0]); t.links.new(d.outputs['Value'], r.inputs[0]); t.links.new(r.outputs[0], e.inputs[0]); return m
face, ink = flat('face'), flat('ink', True)
parts = []
bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.scale = (2, 2, 1.1); bpy.ops.object.transform_apply(scale=True); parts.append(o)
for x in (-.5, .5):
    for y in (-.5, .5):
        bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=.33, depth=.34, location=(x, y, .70)); parts.append(bpy.context.object)
root = bpy.data.objects.new('root', None); sc.collection.objects.link(root)
for p in parts:
    p.data.materials.append(face); p.data.materials.append(ink); p.parent = root
    b = p.modifiers.new('b', 'BEVEL'); b.width = .05; b.segments = 3; b.limit_method = 'ANGLE'
    m = p.modifiers.new('ink', 'SOLIDIFY'); m.thickness = .075; m.offset = 1; m.use_flip_normals = True; m.material_offset = 1; m.use_rim = False
cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); cam.data.type = 'ORTHO'; cam.data.ortho_scale = 3.5; cam.location = (0, -8, 0); cam.rotation_euler = (math.pi / 2, 0, 0); sc.camera = cam
sc.render.engine = next(e for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT') if e in [i.identifier for i in sc.render.bl_rna.properties['engine'].enum_items]); sc.eevee.taa_render_samples = 8
sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = SIZE; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.view_settings.view_transform = 'Standard'
axis = Vector((.35, .25, 1)).normalized(); start = Matrix.Rotation(math.radians(32), 4, 'X') @ Matrix.Rotation(math.radians(18), 4, 'Y')
for i in range(FRAMES):
    root.matrix_world = start @ Matrix.Rotation(2 * math.pi * i / FRAMES, 4, axis); sc.render.filepath = f'{out}/{i:02d}.png'; bpy.ops.render.render(write_still=True)
