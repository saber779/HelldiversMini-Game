"""Build the original six-legged scavenger asset. Blender 5.2, no add-ons required.

Run: blender --background --python Tools/Blender/create_scavenger.py -- --project <root>
Coordinates and dimensions below are in Unity metres (X right, Y up, Z forward).
The source remains editable; only the export is joined and triangulated.
"""
import argparse
import json
import math
import os
import random
import sys
from pathlib import Path

import bpy
import bmesh
import numpy as np
from mathutils import Vector, Quaternion

args = argparse.ArgumentParser()
args.add_argument('--project', required=True)
args.add_argument('--no-render', action='store_true')
args = args.parse_args(sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else [])
project = Path(args.project)
source_dir = project / 'Art' / 'Scavenger'
export_dir = project / 'Assets' / 'Resources' / 'Enemies' / 'Scavenger'
preview_dir = source_dir / 'Previews'
for folder in (source_dir, export_dir, preview_dir):
    folder.mkdir(parents=True, exist_ok=True)
random.seed(7107)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for block in list(bpy.data.materials):
    bpy.data.materials.remove(block)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.render.fps = 60

def point(v):
    # FBX -> Unity changes handedness. Author forward on +Y so the imported head faces +Z.
    return Vector((v[0], v[2], v[1]))

anatomy = bpy.data.collections.new('01 - Editable anatomy')
scene.collection.children.link(anatomy)
studio = bpy.data.collections.new('03 - Presentation studio (not exported)')
scene.collection.children.link(studio)
regions = {'shell': (.035, .455), 'edge': (.49, .60), 'tissue': (.64, .755),
           'claw': (.79, .89), 'eye': (.925, .975)}

# One UV atlas and one material keep an entire insect to one draw call per LOD.
size = 1024
yy, xx = np.mgrid[0:size, 0:size].astype(np.float32) / size
rng = np.random.default_rng(7107)
grain = rng.random((size, size)).astype(np.float32)
mottle = (np.sin(xx * 41 + np.sin(yy * 24) * 2.5) * np.sin(yy * 57 + xx * 21) + 1) * .5
striations = np.sin(xx * 330 + np.sin(yy * 35) * 1.7) * .5 + .5
height = np.zeros((size, size), np.float32)
colors = np.zeros((size, size, 4), np.float32)
colors[:, :, 3] = 1
smooth = np.zeros((size, size, 4), np.float32)
for key, (lo, hi) in regions.items():
    selected = (yy >= lo - .015) & (yy <= hi + .015)
    v = np.clip((yy - lo) / (hi - lo), 0, 1)
    if key == 'shell':
        # Warm ochre, irregular dark mottling, a worn ivory lip. No metal appearance.
        lip = np.maximum(0, 1 - np.minimum(v, 1-v) / .11) ** 1.6
        base = np.array([.37, .205, .075])
        light = .9 + .19 * mottle + .025 * striations + .035 * grain
        c = base[None, None, :] * light[:, :, None]
        c = c * (1 - lip[:, :, None] * .64) + np.array([.71, .49, .235]) * lip[:, :, None] * .64
        h = .12 * mottle + .018 * striations + .035 * grain
        shine = .27 + .13 * mottle
    elif key == 'edge':
        c = np.array([.60, .39, .155])[None, None, :] * (.8 + .3 * mottle[:, :, None])
        h = .12 * striations + .06 * grain
        shine = yy * 0 + .31
    elif key == 'tissue':
        c = np.array([.105, .125, .078])[None, None, :] * (.72 + .5 * mottle[:, :, None])
        h = .32 * (np.sin(yy * 500) * .5 + .5) + .04 * grain
        shine = yy * 0 + .24
    elif key == 'claw':
        c = np.array([.19, .12, .07])[None, None, :] * (.65 + .5 * v[:, :, None])
        h = .06 * grain + .08 * striations
        shine = yy * 0 + .4
    else:
        c = np.array([.024, .034, .018])[None, None, :] * (1 + mottle[:, :, None] * .7)
        h = .08 * grain
        shine = yy * 0 + .78
    colors[selected, :3] = np.broadcast_to(c, (size, size, 3))[selected]
    height[selected] = h[selected]
    smooth[selected, 3] = shine[selected]
# PNG colour values are converted from scene-linear to sRGB by Blender's save_render.
def save_texture(name, pixels, color_space):
    img = bpy.data.images.new(name, width=size, height=size, alpha=True)
    img.colorspace_settings.name = color_space
    img.pixels.foreach_set(pixels.astype(np.float32).flatten())
    img.filepath_raw = str(export_dir / (name + '.png'))
    img.file_format = 'PNG'
    img.save()
    return img

base_tex = save_texture('Scavenger_BaseColor', colors, 'sRGB')
dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 1.4
dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 1.4
normal = np.stack((-dx, -dy, np.ones_like(dx)), axis=2)
normal /= np.linalg.norm(normal, axis=2)[:, :, None]
normal_tex = save_texture('Scavenger_Normal', np.concatenate((normal * .5 + .5, np.ones((size,size,1))), axis=2), 'Non-Color')
mask_tex = save_texture('Scavenger_MetallicSmoothness', smooth, 'Non-Color')
material = bpy.data.materials.new('Scavenger_Chitin_PBR')
material.diffuse_color = (.44, .26, .10, 1)
material.use_nodes = True
nodes = material.node_tree.nodes
links = material.node_tree.links
bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
bsdf.inputs['Metallic'].default_value = 0
bsdf.inputs['Roughness'].default_value = .62
color_node = nodes.new('ShaderNodeTexImage'); color_node.image = base_tex
links.new(color_node.outputs['Color'], bsdf.inputs['Base Color'])
normal_node = nodes.new('ShaderNodeTexImage'); normal_node.image = normal_tex
normal_map = nodes.new('ShaderNodeNormalMap'); normal_map.inputs['Strength'].default_value = .35
links.new(normal_node.outputs['Color'], normal_map.inputs['Color'])
links.new(normal_map.outputs['Normal'], bsdf.inputs['Normal'])
mask_node = nodes.new('ShaderNodeTexImage'); mask_node.image = mask_tex
roughness = nodes.new('ShaderNodeMath'); roughness.operation = 'SUBTRACT'; roughness.inputs[0].default_value = 1
links.new(mask_node.outputs['Alpha'], roughness.inputs[1])
links.new(roughness.outputs[0], bsdf.inputs['Roughness'])
parts = []

def mesh_part(name, verts, faces, uv, bone, region='shell'):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata([point(v) for v in verts], [], faces)
    mesh.update()
    bm = bmesh.new(); bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(mesh); bm.free()
    obj = bpy.data.objects.new(name, mesh)
    anatomy.objects.link(obj)
    obj.data.materials.append(material)
    layer = mesh.uv_layers.new(name='SurfaceAtlas')
    lo, hi = regions[region]
    shift = random.random()
    for poly in mesh.polygons:
        poly.use_smooth = True
        for loop in poly.loop_indices:
            u, v = uv[mesh.loops[loop].vertex_index]
            layer.data[loop].uv = (u * .9 + shift, lo + v * (hi - lo))
    group = obj.vertex_groups.new(name=bone)
    group.add(list(range(len(verts))), 1.0, 'REPLACE')
    obj['anatomy_note'] = name
    parts.append(obj)
    return obj

def ellipsoid(name, center, radius, bone, region='shell', segments=24, rings=12, ridge=0):
    verts, faces, uv = [], [], []
    for row in range(rings + 1):
        t = math.pi * row / rings
        for col in range(segments + 1):
            a = math.tau * col / segments
            # Flatten belly, sharpen the dorsal central ridge and taper towards the front.
            y = math.cos(t)
            x = math.sin(t) * math.cos(a)
            z = math.sin(t) * math.sin(a)
            z += ridge * max(0, z) ** 3 * (1 - abs(x))
            verts.append((center[0] + x * radius[0], center[1] + z * radius[1], center[2] + y * radius[2]))
            uv.append((col / segments, row / rings))
    for row in range(rings):
        for col in range(segments):
            a = row * (segments + 1) + col
            faces.append((a, a+1, a+segments+2, a+segments+1))
    return mesh_part(name, verts, faces, uv, bone, region)

def tube(name, path, radii, bone, region='shell', sides=12):
    verts, faces, uv = [], [], []
    for row, p in enumerate(path):
        direction = Vector(path[min(row+1, len(path)-1)]) - Vector(path[max(row-1,0)])
        direction.normalize()
        normal = direction.cross(Vector((0,1,0))).normalized()
        if normal.length < .1:
            normal = Vector((1,0,0))
        bitangent = direction.cross(normal).normalized()
        for col in range(sides+1):
            a = col / sides * math.tau
            v = Vector(p) + (normal * math.cos(a) + bitangent * math.sin(a)) * radii[row]
            verts.append(v)
            uv.append((col / sides, row / (len(path)-1)))
    for row in range(len(path)-1):
        for col in range(sides):
            a = row * (sides+1) + col
            faces.append((a, a+sides+1, a+sides+2, a+1))
    faces.append(tuple(reversed(range(sides))))
    faces.append(tuple((len(path)-1)*(sides+1)+col for col in range(sides)))
    return mesh_part(name, verts, faces, uv, bone, region)

def scute(name, center, width, length, height, bone):
    # Closed overlapping carapace: lifted dorsal keel, scalloped sides, thick front lip.
    seg, rows = 24, 12
    verts, uv, faces = [], [], []
    for row in range(rows+1):
        t = row / rows
        w = math.sin(math.pi * t) ** .55 * width
        for col in range(seg+1):
            a = col / seg * math.tau
            x = math.cos(a) * w
            top = math.sin(a)
            arch = max(0, top) ** .7 * height
            arch += max(0, top) ** 4 * height * .20
            arch -= max(0, -top) * height * .16
            corrugation = math.sin(t * math.pi * 5) * .003 * max(0, top)
            verts.append((center[0]+x, center[1]+arch+corrugation,
                          center[2]+(t-.5)*length + abs(x/width)*.045))
            uv.append((col/seg, t))
    for row in range(rows):
        for col in range(seg):
            a = row*(seg+1)+col
            faces.append((a,a+seg+1,a+seg+2,a+1))
    return mesh_part(name,verts,faces,uv,bone)

# The rig is a real armature with deform weights, not object-only primitive animation.
rig_data = bpy.data.armatures.new('Scavenger_Skeleton')
rig = bpy.data.objects.new('Scavenger_Rig', rig_data)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
bone_points = {}
def bone(name, head, tail, parent=None):
    b = rig_data.edit_bones.new(name)
    b.head = point(head); b.tail = point(tail)
    if parent: b.parent = rig_data.edit_bones[parent]
    bone_points[name] = (point(head), point(tail))
    return b
bone('Root', (0,0,0), (0,.18,0))
bone('Thorax', (0,.43,0), (0,.65,0), 'Root')
bone('Abdomen', (0,.41,-.35), (0,.58,-.35), 'Thorax')
bone('Head Joint', (0,.46,.58), (0,.66,.58), 'Thorax')
legs = []
for side, suffix in ((-1,'L'),(1,'R')):
    for index, label in enumerate(('Front','Middle','Rear')):
        z = (.34,-.02,-.36)[index]
        hip = (side*.245,.42,z)
        knee = (side*(.60 if index==1 else .56),.28,z+(.18 if index==0 else -.04 if index==1 else -.20))
        foot = (side*(.82 if index==1 else .76),.035,z+(.36 if index==0 else .03 if index==1 else -.35))
        prefix = 'Leg.'+suffix+'.'+label
        bone(prefix+'.Upper',hip,knee,'Thorax')
        bone(prefix+'.Lower',knee,foot,prefix+'.Upper')
        bone(prefix+'.Foot',foot,(foot[0],foot[1],foot[2]+.12),prefix+'.Lower')
        legs.append((prefix,side,index,hip,knee,foot))
    bone('Jaw.'+suffix, (side*.145,.40,.73),(side*.145,.56,.73),'Head Joint')
    bone('Antenna.'+suffix+'.Base',(side*.15,.59,.67),(side*.29,.65,.91),'Head Joint')
    bone('Antenna.'+suffix+'.Tip',(side*.29,.65,.91),(side*.31,.67,1.12),'Antenna.'+suffix+'.Base')
bpy.ops.object.mode_set(mode='OBJECT')
rig.show_in_front = True
rig.data.display_type = 'OCTAHEDRAL'

ellipsoid('Flexible thorax underside',(0,.38,-.06),(.285,.15,.47),'Thorax','tissue')
ellipsoid('Abdomen soft core',(0,.39,-.55),(.245,.125,.34),'Abdomen','tissue')
scute('Pronotum - broad shoulder shield',(0,.46,.13),.345,.58,.155,'Thorax')
scute('Thorax - central overlapping saddle',(0,.45,-.18),.32,.48,.15,'Thorax')
for i in range(4):
    scute('Abdominal tergite %02d'%(i+1),(0,.46-i*.008,-.36-i*.135),
          .29-i*.025,.28-i*.015,.13-i*.012,'Abdomen')
ellipsoid('Neck membrane',(0,.43,.44),(.19,.13,.17),'Head Joint','tissue')
ellipsoid('Head - wedge shaped cranial shield',(0,.48,.68),(.245,.145,.265),'Head Joint',ridge=.25)
scute('Head dorsal brow',(0,.58,.73),.19,.36,.07,'Head Joint')
for side,suffix in ((-1,'L'),(1,'R')):
    ellipsoid('Eye socket '+suffix,(side*.211,.516,.733),(.054,.048,.103),'Head Joint','edge',20,10)
    ellipsoid('Compound eye '+suffix,(side*.233,.532,.75),(.042,.037,.073),'Head Joint','eye',20,12)
    ellipsoid('Rear sensory eye '+suffix,(side*.183,.565,.622),(.027,.023,.033),'Head Joint','eye',16,8)
    jaw = 'Jaw.'+suffix
    tube('Curved mandible '+suffix,[(side*.14,.41,.75),(side*.25,.40,.85),
         (side*.245,.38,.975),(side*.135,.39,1.065),(side*.065,.405,1.065)],
         [.073,.07,.048,.024,.002],jaw,'claw',16)
    ellipsoid('Mandible basal armour '+suffix,(side*.18,.43,.79),(.088,.074,.11),jaw,'shell',20,10)
    for tooth in range(3):
        z=.88+tooth*.052
        tube('Mandible tooth '+suffix+str(tooth),[(side*.21,.402,z),(side*(.135-tooth*.016),.401,z+.03)],
             [.025,.0015],jaw,'edge',8)
    tube('Antenna proximal '+suffix,[(side*.15,.59,.67),(side*.22,.64,.79),(side*.29,.65,.91)],
         [.02,.016,.014],'Antenna.'+suffix+'.Base','claw',10)
    tube('Antenna distal '+suffix,[(side*.29,.65,.91),(side*.33,.68,1.03),(side*.31,.67,1.12)],
         [.014,.010,.002],'Antenna.'+suffix+'.Tip','edge',10)
    # Small swept lateral spines make the silhouette readable at game camera distance.
    for i in range(3):
        tube('Flank spine '+suffix+str(i),[(side*(.28-i*.02),.48,-.30-i*.18),
             (side*(.40-i*.025),.49,-.37-i*.18),(side*(.42-i*.03),.46,-.43-i*.18)],
             [.037,.025,.002],'Abdomen','claw',10)

for prefix,side,index,hip,knee,foot in legs:
    ellipsoid(prefix+' ball socket',hip,(.073,.064,.072),'Thorax','tissue',16,8)
    upper_mid = tuple((hip[j]+knee[j])*.5 for j in range(3))
    upper_mid = (upper_mid[0],upper_mid[1]+.025,upper_mid[2])
    tube(prefix+' armoured femur',[hip,upper_mid,knee],[.071,.084,.039],prefix+'.Upper','shell',14)
    ellipsoid(prefix+' knee membrane',knee,(.046,.044,.044),prefix+'.Lower','tissue',16,8)
    lower_mid = tuple((knee[j]+foot[j])*.5 for j in range(3))
    tube(prefix+' ridged tibia',[knee,lower_mid,foot],[.041,.039,.019],prefix+'.Lower','shell',12)
    for prong in (-1,1):
        tube(prefix+' hooked tarsal claw '+str(prong),[foot,
            (foot[0]+prong*.022,.025,foot[2]+.09),
            (foot[0]+prong*.028,.019,foot[2]+.15)], [.02,.013,.002],prefix+'.Foot','claw',10)
    tube(prefix+' tibial spur',[lower_mid,(lower_mid[0]+side*.065,lower_mid[1]+.035,lower_mid[2]-.055)],
         [.018,.0015],prefix+'.Lower','claw',8)

for obj in parts:
    obj.parent = rig
    mod = obj.modifiers.new('Deform with Scavenger Skeleton','ARMATURE')
    mod.object = rig

def reset_pose():
    for pb in rig.pose.bones:
        pb.rotation_mode='QUATERNION'
        pb.rotation_quaternion=Quaternion()
        pb.location=(0,0,0)

def rotate_in_model(name, angles):
    # Rotation about model axes, converted into the imported bone's own rest axes.
    from mathutils import Euler
    pb=rig.pose.bones[name]
    model_delta=Euler((math.radians(-angles[0]),math.radians(-angles[2]),math.radians(-angles[1])),'XYZ').to_quaternion()
    rest=pb.bone.matrix_local.to_quaternion()
    pb.rotation_quaternion=rest.inverted() @ model_delta @ rest

def pose_leg(prefix,target):
    bpy.context.view_layer.update()
    upper=rig.pose.bones[prefix+'.Upper']; lower=rig.pose.bones[prefix+'.Lower']
    start=upper.head.copy(); middle=lower.head.copy(); end=lower.tail.copy()
    a=(middle-start).length; b=(end-middle).length
    axis=(target-start).normalized(); d=min((target-start).length,a+b-.0001)
    pole=Vector((math.copysign(1,start.x),0,0))
    pole=(pole-axis*pole.dot(axis)).normalized()
    along=(a*a+d*d-b*b)/(2*d)
    desired=start+axis*along+pole*math.sqrt(max(0,a*a-along*along))
    q=(middle-start).rotation_difference(desired-start)
    mat=upper.matrix.copy(); mat=q.to_matrix().to_4x4() @ mat
    mat.translation=start; upper.matrix=mat
    bpy.context.view_layer.update()
    middle=lower.head.copy(); end=lower.tail.copy()
    q=(end-middle).rotation_difference(start+axis*d-middle)
    mat=lower.matrix.copy(); mat=q.to_matrix().to_4x4() @ mat
    mat.translation=middle; lower.matrix=mat

def make_action(name,frames):
    rig.animation_data_create(); rig.animation_data.action=None
    reset_pose()
    for frame in range(1,frames+2):
        scene.frame_set(frame)
        reset_pose()
        t=(frame-1)/frames
        if name=='Crawl':
            rotate_in_model('Thorax',(1.5,0,math.sin(t*math.tau)*1.3))
            for prefix,side,index,hip,knee,foot in legs:
                phase=(t+(.5 if (index+(side>0))%2 else 0))%1
                stance=.62
                travel=(1-2*phase/stance) if phase<stance else (-math.cos((phase-stance)/(1-stance)*math.pi))
                lift=0 if phase<stance else math.sin((phase-stance)/(1-stance)*math.pi)*.078
                target=point((foot[0],foot[1]+lift,foot[2]+travel*.18))
                pose_leg(prefix,target)
        elif name=='Bite':
            wind=math.sin(min(t/.57,1)*math.pi*.5)*(1-min(max((t-.55)/.24,0),1))
            strike=math.sin(min(max((t-.5)/.5,0),1)*math.pi)
            rotate_in_model('Thorax',(-wind*7+strike*12,0,0))
            rotate_in_model('Head Joint',(-wind*16+strike*17,0,0))
            for side,suffix in ((-1,'L'),(1,'R')):
                rotate_in_model('Jaw.'+suffix,(0,side*(wind*28-strike*13),0))
        else:
            rotate_in_model('Head Joint',(0,math.sin(t*math.tau)*7,0))
            rotate_in_model('Abdomen',(math.sin(t*math.tau)*1.3,0,0))
        for side,suffix in ((-1,'L'),(1,'R')):
            rotate_in_model('Antenna.'+suffix+'.Base',(math.sin(t*math.tau+side)*4,side*math.sin(t*math.tau)*5,0))
            rotate_in_model('Antenna.'+suffix+'.Tip',(math.sin(t*math.tau+side*.5)*6,0,0))
        for pb in rig.pose.bones:
            pb.keyframe_insert('rotation_quaternion',frame=frame,group=pb.name)
            pb.keyframe_insert('location',frame=frame,group=pb.name)
    action=rig.animation_data.action
    action.name=name
    action.use_fake_user=True
    return action

actions={name:make_action(name,frames) for name,frames in [('Idle',120),('Crawl',48),('Bite',42)]}
rig.animation_data.action=actions['Idle']
scene.frame_start=1; scene.frame_end=121; scene.frame_set(1)

# Keep editable pieces in the source. The game gets two triangulated, weighted meshes.
export_collection=bpy.data.collections.new('02 - Game export (LOD0 / LOD1)')
scene.collection.children.link(export_collection)
duplicates=[]
for obj in parts:
    copy=obj.copy(); copy.data=obj.data.copy(); export_collection.objects.link(copy); duplicates.append(copy)
bpy.ops.object.select_all(action='DESELECT')
for obj in duplicates: obj.select_set(True)
bpy.context.view_layer.objects.active=duplicates[0]
bpy.ops.object.join()
lod0=bpy.context.object; lod0.name='Scavenger_LOD0'
tri=lod0.modifiers.new('Game triangles','TRIANGULATE')
bpy.ops.object.modifier_apply(modifier=tri.name)
# Remove coincident poles/seams from the exported skin, without touching source anatomy.
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=.00001); bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode='OBJECT')
lod1=lod0.copy(); lod1.data=lod0.data.copy(); export_collection.objects.link(lod1); lod1.name='Scavenger_LOD1'
bpy.context.view_layer.objects.active=lod1
dec=lod1.modifiers.new('Distant silhouette reduction','DECIMATE'); dec.ratio=.28
bpy.ops.object.modifier_apply(modifier=dec.name)
lod0.hide_render=True; lod1.hide_render=True
lod0.hide_set(True); lod1.hide_set(True)

# Studio is deliberately outside the exported selection.
def move_collection(obj,collection):
    for c in list(obj.users_collection): c.objects.unlink(obj)
    collection.objects.link(obj)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.008))
floor=bpy.context.object; floor.name='Studio ground'; move_collection(floor,studio)
floor_mat=bpy.data.materials.new('Studio charcoal'); floor_mat.diffuse_color=(.055,.065,.063,1)
floor_mat.use_nodes=True
floor_bsdf=next(n for n in floor_mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
floor_bsdf.inputs['Base Color'].default_value=(.055,.065,.063,1)
floor_bsdf.inputs['Roughness'].default_value=.88
floor.data.materials.append(floor_mat)
def area_light(name,location,power,color,size):
    data=bpy.data.lights.new(name,'AREA'); data.energy=power; data.color=color; data.shape='DISK'; data.size=size
    obj=bpy.data.objects.new(name,data); studio.objects.link(obj); obj.location=point(location)
    obj.rotation_euler=(point((0,.3,0))-obj.location).to_track_quat('-Z','Y').to_euler()
area_light('Large warm key',(2.1,3.2,2.3),220,(1,.84,.66),3)
area_light('Cool soft fill',(-2,1.9,.1),160,(.58,.77,1),2.5)
area_light('Rear rim',(0,2.2,-2.4),240,(1,.66,.30),2)
world=bpy.data.worlds.new('Studio world'); world.use_nodes=True; scene.world=world
background=next(n for n in world.node_tree.nodes if n.type=='BACKGROUND')
background.inputs['Color'].default_value=(.07,.09,.11,1)
background.inputs['Strength'].default_value=.35
cam_data=bpy.data.cameras.new('Scavenger presentation'); cam=bpy.data.objects.new('Scavenger presentation',cam_data)
studio.objects.link(cam); scene.camera=cam
cam_data.type='ORTHO'; cam_data.ortho_scale=2.6
def camera_at(position,focus=(0,.32,.05)):
    cam.location=point(position); cam.rotation_euler=(point(focus)-cam.location).to_track_quat('-Z','Y').to_euler()
camera_at((1.8,1.35,2.1))
scene.render.engine='CYCLES'; scene.cycles.samples=32
scene.cycles.use_denoising=True
# The source opens with a useful solid-material camera view, editable anatomy selected.
scene.view_settings.view_transform='AgX'
scene.render.resolution_x=1100; scene.render.resolution_y=850; scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG'
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_perspective='CAMERA'
            area.spaces.active.shading.type='MATERIAL'
            area.spaces.active.shading.color_type='MATERIAL'
            area.spaces.active.clip_end=500

# Export FBX before packing: texture paths remain portable to Unity's adjacent PNGs.
rig.animation_data.action=actions['Idle']; scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
for obj in (rig,lod0,lod1):
    obj.hide_set(False); obj.select_set(True)
bpy.context.view_layer.objects.active=rig
bpy.ops.export_scene.fbx(filepath=str(export_dir/'Scavenger.fbx'),use_selection=True,
    object_types={'ARMATURE','MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
    axis_forward='-Z',axis_up='Y',add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',
    bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True,bake_anim_step=1,bake_anim_simplify_factor=0,
    use_mesh_modifiers=False,path_mode='RELATIVE')
for obj in (lod0,lod1): obj.hide_set(True); obj.hide_render=True
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); bpy.context.view_layer.objects.active=rig
bpy.ops.file.pack_all()
bpy.ops.wm.save_as_mainfile(filepath=str(source_dir/'Scavenger.blend'))

stats={'name':'Scavenger / six-legged scavenging insect','units':'metres','bones':len(rig.data.bones),
       'lod0_vertices':len(lod0.data.vertices),'lod0_triangles':len(lod0.data.polygons),
       'lod1_vertices':len(lod1.data.vertices),'lod1_triangles':len(lod1.data.polygons),
       'editable_parts':len(parts),'actions':{'Idle':2.0,'Crawl':.8,'Bite':.7},
       'textures':'1024 x 1024 base colour, tangent normal, metallic/smoothness atlas',
       'game_animation':'Distance-driven six-legged IK, terrain contact and attack timing use the exported bones.'}
(source_dir/'Scavenger.asset.json').write_text(json.dumps(stats,indent=2),encoding='utf-8')
print('SCAVENGER_ASSET_READY '+json.dumps(stats),flush=True)

if not args.no_render:
    # Prefer CUDA/OptiX, otherwise CPU is a reliable background fallback.
    try:
        prefs=bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type='OPTIX'; prefs.get_devices()
        for device in prefs.devices: device.use=device.type!='CPU'
        if any(device.use for device in prefs.devices): scene.cycles.device='GPU'
    except Exception:
        pass
    views=[('Scavenger_ThreeQuarter',(1.8,1.35,2.1),'Idle',1),
           ('Scavenger_Side',(2.7,.8,.04),'Idle',1),
           ('Scavenger_Top',(.01,3,.05),'Idle',1),
           ('Scavenger_Bite',(1.5,1.05,2.3),'Bite',24),
           ('Scavenger_Crawl',(1.8,1.35,2.1),'Crawl',14)]
    for name,pos,action,frame in views:
        rig.animation_data.action=actions[action]; scene.frame_set(frame); camera_at(pos)
        scene.render.filepath=str(preview_dir/(name+'.png'))
        bpy.ops.render.render(write_still=True)
    rig.animation_data.action=actions['Idle']; scene.frame_set(1); camera_at((1.8,1.35,2.1))
    bpy.ops.wm.save_as_mainfile(filepath=str(source_dir/'Scavenger.blend'))
print('SCAVENGER_BUILD_COMPLETE',flush=True)
