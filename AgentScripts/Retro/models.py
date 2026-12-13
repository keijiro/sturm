"""Run with blender -b --factory-startup -P AgentScripts/Retro/models.py."""

from math import cos, sin, pi, hypot
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
bpy.ops.wm.read_factory_settings(use_empty=True)

# HeartMonitor reads a single base texture. Sample the middle of each
# swatch so adjacent faces can share an edge without bleeding across it.
colors = ['f73551', 'ff8215', 'ffdc17', '31d955', '225bff', 'ecfaff',
          'ffbd16', 'ff527d', '18c9ff', 'fffefe', 'ffce1b']


def palette(colors):
    image = bpy.data.images.new('Swatches', width=len(colors)*8, height=8)
    image.pixels[:] = [v for _ in range(8) for c in colors for _ in range(8)
                       for v in (*[n/255 for n in bytes.fromhex(c)], 1)]
    image.pack()
    mat = bpy.data.materials.new('Enamel')
    tree = mat.node_tree
    tex = tree.nodes.new('ShaderNodeTexImage')
    tex.image = image
    tree.links.new(tex.outputs[0], tree.nodes.get('Principled BSDF').inputs['Base Color'])
    return mat


mat = palette(colors)
verts, faces, swatches = [], [], []


def face(indices, color):
    faces.append(indices)
    swatches.append(color)


def loft(rings, color):
    start = len(verts)
    n = len(rings[0])
    for i, ring in enumerate(rings):
        base = len(verts)
        verts.extend(ring)
        if i:
            for j in range(n):
                a, b = base+j, base+(j+1)%n
                shade = color[j] if isinstance(color, list) else color
                face([a-n, b-n, b, a], shade)
    cap = color[0] if isinstance(color, list) else color
    face(list(range(start, start+n)), cap)
    face(list(range(base, base+n)), cap)


def oval(x, y, z, w, h, d, color, tilt=0):
    rings = []
    for t in (-1.34, -.72, 0, .72, 1.34):
        ring = []
        for j in range(8):
            a = (j+.5)*pi/4
            u, v = w*cos(a)*cos(t), h*sin(t)
            ring.append((x+u*cos(tilt)-v*sin(tilt), y+v*cos(tilt)+u*sin(tilt),
                         z+d*sin(a)*cos(t)))
        rings.append(ring)
    loft(rings, color)


def export(name, size, offset):
    mesh = bpy.data.meshes.new(name)
    center = Vector([(max(axis)+min(axis))/2 for axis in zip(*verts)])
    scale = size / (2*max((Vector(v)-center).length for v in verts))
    points = [(Vector(v)-center)*scale for v in verts]
    # glTFast reverses X on import. Face the audience at zero spin.
    mesh.from_pydata([(-x, -z, y) for x, y, z in points], [], faces)
    mesh.materials.append(mat)
    uv = mesh.uv_layers.new()
    for poly, index in zip(mesh.polygons, swatches):
        for i in poly.loop_indices:
            uv.data[i].uv = ((index+.5)/len(colors), .5)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    assert all(e.is_manifold for e in bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.gltf(filepath=str(root/'Assets/Retro/Art'/f'{name}.glb'),
                              use_selection=True, export_apply=True)
    obj.location.x = offset
    verts.clear()
    faces.clear()
    swatches.clear()


# Crown the arch across its width so the bands catch different amounts of light.
profile = [(1,.12), (.96,.18), (.87,.20), (.75,.22), (.63,.22),
           (.51,.20), (.41,.17), (.37,.12)]
profile += [(r,-z) for r,z in reversed(profile)]
bands = [0,0,1,2,3,4,4]
loft([[(r*cos(i*pi/12), r*sin(i*pi/12), z) for r,z in profile]
      for i in range(13)], bands+[4]+bands[::-1]+[0])
for s in (-1,1):
    oval(.70*s,.02,0,.32,.29,.32,5)
    oval(.98*s,-.07,0,.23,.21,.24,5)
    oval(.42*s,-.085,0,.23,.20,.24,5)
    oval(.71*s,-.13,.15,.28,.19,.23,5)
export('Rainbow', 1.24, -1.4)

# Cross sections in the plane perpendicular to each stroke.
octagon = [(1,.46),(.55,1),(-.55,1),(-1,.46),
           (-1,-.46),(-.55,-1),(.55,-1),(1,-.46)]


def stroke(path, color):
    rings = []
    for i,(x,y,z,w,d) in enumerate(path):
        a,b = path[max(0,i-1)], path[min(i+1,len(path)-1)]
        dx,dy = b[0]-a[0], b[1]-a[1]
        length = hypot(dx,dy)
        rings.append([(x-u*w*dy/length,y+u*w*dx/length,z+v*d) for u,v in octagon])
    loft(rings, color)


# The back runs out to the knuckles as one surface. Keep the palm
# narrower on the inside so the curled fingers still stand proud of it.
hand = []
for y,left,right,d in [
    (-32,-26,0,9),(-28,-32,23,12),(-23,-34,34,15),(-16,-35,38,17),
    (-8,-35,41,18),(3,-34,42,18),(13,-30,41,17),(19,-27,39,14),
    (22,-24,34,10)]:
    w = right-left
    hand.append([(left+w*u,y,d*v) for u,v in [
        (.81,.08),(.60,.56),(.32,.95),(.10,.78),(0,.40),(0,-.35),
        (.14,-.79),(.43,-1),(.76,-.96),(.94,-.72),(1,-.37),(.97,-.13)]])
# Fan the upper edge into the thumb, leaving the index knuckle exposed.
for x,y,z,w,d in [
    (-11,25,1,11,9),(-9,29,2,9,9),(-8,35,2,8,8),
    (-9,42,2,7,7),(-12,46,2,5,5),(-14,47,2,3,3)]:
    hand.append([(x+w*u,y,z+d*v) for u,v in [
        (.91,.40),(.55,.83),(0,1),(-.55,.83),(-.91,.40),(-1,0),
        (-.91,-.40),(-.55,-.83),(0,-1),(.55,-.83),(.91,-.40),(1,0)]])
loft(hand,10)
for y,x,w,r in [(13,2,31,7.7),(0,3,33,7.6),(-12,5,30,7),(-23,6,25,6)]:
    rings = []
    for t,rise,depth,factor,angle in [
        (0,0,12,.52,0),(.12,0,15,.91,0),(.44,1,16,1,0),
        (.78,3,14,.98,.4),(.96,3,9,.95,1.0),(.98,2,5,.90,1.57),
        (.89,1,-2,.78,2.3),(.72,0,-5,.55,2.8)]:
        rings.append([(x+w*t+v*r*sin(angle)*factor, y+rise+u*r*factor,
                       depth+v*r*cos(angle)*factor) for u,v in octagon])
    loft(rings,6)
stroke([(-36,-37,0,18,13),(-34,-35,0,21,16),
        (-22,-25,0,22,16),(-20,-23,0,20,14)],4)
oval(-24,-36,16,4,4,2,9)
export('ThumbsUp', 1.13, 0)

# Pass behind the upper loop, then bring the spiral in front of the stem.
clef = [
    (-16,-42,0,3),(-12,-46,0,3),(-6,-46,0,3),(0,-43,0,3),
    (3,-37,0,3),(4,-28,0,3),(3,-10,-2,3),(1,10,-4,3),
    (-1,26,-5,3),(-1,35,-5,3.5),(2,42,-4,4),(7,47,-3,4),
    (12,48,-1,4),(16,44,0,4),(17,37,1,4.5),(15,30,2,5),
    (10,24,4,5.5),(2,18,5,6),(-9,11,5,6),(-18,4,4,6),
    (-23,-4,3,6),(-24,-12,2,5.5),(-21,-20,1,5),(-15,-26,0,4),
    (-6,-29,-4,3.5),(4,-29,-7,3.5),(13,-26,-4,4),(19,-20,0,5),
    (21,-13,2,5),(19,-6,4,5),(14,-1,6,5),(7,1,7,5),
    (0,0,7,4.5),(-6,-4,6,4),(-9,-10,5,3.5),(-8,-15,4,2.5),
    (-5,-18,4,1)]
stroke([(x,y,z,w,w*1.12) for x,y,z,w in clef],2)
oval(-16,-40,0,9,9,9,2)
for x,y,z,c in [(-45,17,-10,7),(-26,22,-7,7),(36,-9,11,8)]:
    oval(x,y,z,8,6.6,6,c,.43)
    stroke([(x+5,y,z,2.2,2.5),(x+7,y+21,z,2.2,2.5)],c)
stroke([(-40,37,-10,3,3),(-17,43,-7,3,3)],7)
stroke([(41,12,11,3,3),(49,8,10,3.5,3),(54,3,8,2,2)],8)
export('Music', 1.18, 1.4)


colors = ['ffdf12', '22160f']
mat = palette(colors)
angles = [i*pi/16 for i in range(32)]
depth = .10
loft([[(cos(a),sin(a),z) for a in angles] for z in (-depth,depth)],0)


def imprint(outline):
    # A small offset keeps the markings clear of the face at grazing angles.
    for side in (-1,1):
        loft([[(x,y,side*z) for x,y in outline] for z in (depth-.005,depth+.002)],1)


for x in (-.33,.33):
    imprint([(x+.16*cos(i*pi/6),.22+.24*sin(i*pi/6)) for i in range(12)])

smile = []
for sign in (1,-1):
    for i in range(-7,8):
        a = sign*i*pi/18
        smile.append(((.60+.08*sign)*sin(a),.01-(.53+.08*sign)*cos(a)))
    for i in range(1,5):
        t = a+i*pi/5
        smile.append((.60*sin(a)+sign*.08*sin(t),.01-.53*cos(a)-sign*.08*cos(t)))
imprint(smile)
export('Smiley', 1.01, 2.8)
