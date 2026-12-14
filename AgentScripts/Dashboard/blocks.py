"""Run with blender -b --factory-startup -P AgentScripts/Dashboard/blocks.py."""

from pathlib import Path

import bpy
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)

# HeartMonitor draws one submesh and converts its texture to luminance.
# Keep the roof, lintel and pillars distinct after that conversion.
colors = ['df342b', 'ffca42', '2559ac', '51bb91']
image = bpy.data.images.new('Paint', width=32, height=8)
image.pixels[:] = [v for _ in range(8) for c in colors for _ in range(8)
                   for v in (*[n/255 for n in bytes.fromhex(c)], 1)]
image.pack()
mat = bpy.data.materials.new('Paint')
tree = mat.node_tree
tex = tree.nodes.new('ShaderNodeTexImage')
tex.image = image
tree.links.new(tex.outputs[0], tree.nodes.get('Principled BSDF').inputs['Base Color'])

parts = []


def block(outline, depth, color):
    n = len(outline)
    mesh = bpy.data.meshes.new('Block')
    points = [(x, y, z) for y in (-depth/2, depth/2) for x, z in outline]
    faces = [list(range(n)), list(reversed(range(n, 2*n)))]
    for i in range(n):
        j = (i+1) % n
        faces.append([i, i+n, j+n, j])
    mesh.from_pydata(points, [], faces)
    mesh.materials.append(mat)
    for loop in mesh.uv_layers.new().data:
        loop.uv = ((color+.5)/len(colors), .5)
    obj = bpy.data.objects.new('Block', mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bevel = obj.modifiers.new('Rounded edges', 'BEVEL')
    bevel.width = .055
    bevel.segments = 2
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    parts.append(obj)


for x, color in [(-1, 2), (1, 3)]:
    for z in (0, 1):
        block([(x-.5,z), (x+.5,z), (x+.5,z+1), (x-.5,z+1)], 1, color-z)
block([(-1.55,2), (1.55,2), (1.55,2.55), (-1.55,2.55)], 1.08, 1)
block([(-1.5,2.55), (1.5,2.55), (0,3.8)], 1, 0)

for obj in parts:
    obj.select_set(True)
bpy.ops.object.join()
tower = bpy.context.object
tower.name = tower.data.name = 'Blocks'
for vertex in tower.data.vertices:
    vertex.co = (vertex.co - Vector((0, 0, 1.9))) * .25
bpy.ops.export_scene.gltf(filepath=str(root/'Assets/Common/Models/Blocks.glb'),
                          use_selection=True, export_apply=True)
