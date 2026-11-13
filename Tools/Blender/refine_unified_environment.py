"""Incremental scene-kit pass; preserves source collections, UV layouts and LODs."""
import bpy, math, sys, json
from pathlib import Path
from mathutils import Vector

root = Path(sys.argv[sys.argv.index('--')+1])
sys.path.insert(0, str(Path(__file__).parent))
from game_art import Model
import refine_landmark_elite_art as shapes

report = {}
editable_only = '--editable-only' in sys.argv


def refresh_images():
    for image in bpy.data.images:
        if not image.filepath: continue
        name = Path(image.filepath).name
        candidates = list((root/'Assets/Resources/Environment').rglob(name))
        if candidates:
            if image.packed_file: image.unpack(method='REMOVE')
            image.filepath = str(candidates[0]); image.reload()
    for mat in bpy.data.materials:
        if not mat.use_nodes:continue
        bsdf=next((n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None)
        if not bsdf:continue
        tex=next((n for n in mat.node_tree.nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith(('Rock_BaseColor','Bark_BaseColor'))),None)
        if not tex:continue
        name='Rock' if tex.image.name.startswith('Rock') else 'Bark'
        path=root/'Assets/Resources/Environment/Surfaces'/(name+'_SurfaceMask.png')
        mask=mat.node_tree.nodes.get('Unity surface mask') or mat.node_tree.nodes.new('ShaderNodeTexImage');mask.name='Unity surface mask'
        mask.image=bpy.data.images.load(str(path),check_existing=True);mask.image.colorspace_settings.name='Non-Color'
        inv=mat.node_tree.nodes.get('Smoothness to roughness') or mat.node_tree.nodes.new('ShaderNodeMath');inv.name='Smoothness to roughness';inv.operation='SUBTRACT';inv.inputs[0].default_value=1
        mat.node_tree.links.new(mask.outputs['Alpha'],inv.inputs[1]);mat.node_tree.links.new(inv.outputs[0],bsdf.inputs['Roughness'])
        normal_path=root/'Assets/Resources/Environment/Surfaces'/(name+'_Normal.png')
        normal_tex=mat.node_tree.nodes.get('Unity normal detail') or mat.node_tree.nodes.new('ShaderNodeTexImage');normal_tex.name='Unity normal detail'
        normal_tex.image=bpy.data.images.load(str(normal_path),check_existing=True);normal_tex.image.colorspace_settings.name='Non-Color'
        nm=mat.node_tree.nodes.get('Surface tangent normals') or mat.node_tree.nodes.new('ShaderNodeNormalMap');nm.name='Surface tangent normals';nm.inputs['Strength'].default_value=.55
        mat.node_tree.links.new(normal_tex.outputs['Color'],nm.inputs['Color']);mat.node_tree.links.new(nm.outputs['Normal'],bsdf.inputs['Normal'])


def export(name, folder, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.hide_set(False); o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    if not editable_only:
        bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,
            object_types={'MESH'},axis_forward='-Z',axis_up='Y',bake_anim=False,
            apply_unit_scale=True,use_mesh_modifiers=False)
    for o in objects: o.hide_set(not o.name.endswith('LOD0')); o.hide_render=not o.name.endswith('LOD0')
    refresh_images(); bpy.ops.file.pack_all()
    report[name] = {o.name:sum(len(p.vertices)-2 for p in o.data.polygons) for o in objects}


for variant in range(4):
    name = 'Boulder'+str(variant)
    path = root/'Art/Environment'/(name+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path))
    meshes = [o for o in bpy.context.scene.objects if o.type=='MESH']
    for obj in meshes:
        if obj.get('unified_kit_20261022'): continue
        for v in obj.data.vertices:
            p = v.co.copy(); phase=variant*1.73
            # Shallow bedding planes and a broad broken face change silhouette,
            # without adding isolated pebbles or changing the collider envelope.
            layer=math.sin(p.z*15+math.sin(p.y*3+phase)*.6)*.013
            p.x=min(p.x,.78+.08*p.z+.035*math.sin(p.y*5+phase))
            p.y=min(p.y,.82+.12*p.z)
            p.x+=layer; p.y+=layer*.4
            v.co=p
        obj.data.update(); obj['unified_kit_20261022']=True
        colors=obj.data.color_attributes.get('SurfaceColor')
        if colors:
            for v in obj.data.vertices:
                # Earth contact darkening and light lichen on sheltered tops.
                t=max(0,min(1,(v.co.z+.65)/1.3))
                colors.data[v.index].color=(.72+.23*t,.75+.23*t,.69+.23*t,1)
    export(name,root/'Assets/Art/Environment/Source',meshes)
    bpy.ops.wm.save_as_mainfile(filepath=str(path))

for name in ['Broadleaf','Pine','Birch','DeadTree']:
    path=root/'Art/Environment'/(name+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path))
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    for obj in meshes:
        if not obj.name.startswith('Wood') or obj.get('unified_kit_20261022'): continue
        for v in obj.data.vertices:
            # Small local bark/ridge relief only close to the trunk; branch and
            # root positions remain unchanged, including the three LOD bounds.
            p=v.co; radius=math.hypot(p.x,p.y)
            if radius<.38 and p.z>.3:
                amount=.008*math.sin(math.atan2(p.y,p.x)*9+p.z*.8)
                if radius>.01: p.x+=p.x/radius*amount; p.y+=p.y/radius*amount
        obj.data.update();obj['unified_kit_20261022']=True
    export(name,root/'Assets/Art/Environment/Source',meshes)
    bpy.ops.wm.save_as_mainfile(filepath=str(path))

for name in ['IndustrialFactory','TerminidNest']:
    path=root/'Art/Environment/Landmarks'/(name+'.blend')
    bpy.ops.wm.open_mainfile(filepath=str(path))
    source=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts=[o for o in source.objects if o.type=='MESH']
    for o in list(parts):
        if o.get('unified_kit_20261022'): bpy.data.objects.remove(o,do_unlink=True);parts.remove(o)
    m=Model.__new__(Model);m.name=name;m.source=source;m.parts=[];m.mat=parts[0].data.materials[0];m.rig=None
    if name=='IndustrialFactory':
        for side in [-1,1]:
            for y in [1.0,2.7,4.4,6.1]:
                # Front fasteners are recessed around existing support bays.
                for x in [3.2,5.9]:
                    shapes.tube(m,'Service panel captive bolt',[(side*x,y,5.12),(side*x,y,5.17)],[.035,.035],sides=8)
            shapes.box(m,'Reinforced equipment access hatch',(side*5.25,1.9,5.16),(1.05,1.25,.08),'armor',bevel=.045)
            shapes.box(m,'Recessed access hatch gasket',(side*5.25,1.9,5.12),(1.16,1.36,.035),'rubber',bevel=.045)
            shapes.tube(m,'Service hatch pull handle',[(side*5.4,1.8,5.23),(side*5.4,2.04,5.23)],[.027,.027],sides=8)
            for z in [-2,2]:
                shapes.tube(m,'Roof pipe thermal jacket',[(side*2.8,8.7,z),(side*2.8,9.1,z)],[.19,.19],sides=12)
    else:
        for i in range(18):
            a=i*math.tau/18
            r=2.25+math.sin(i*2.4)*.15
            shapes.tube(m,'Embedded organic growth seam',[(math.sin(a)*r,.12,math.cos(a)*r),
                (math.sin(a+.035)*(r+.14),.21,math.cos(a+.035)*(r+.14)),
                (math.sin(a+.07)*(r+.31),.09,math.cos(a+.07)*(r+.31))],
                [.018,.028,.008],'tissue',sides=6)
    for o in m.parts:o['unified_kit_20261022']=True
    parts+=m.parts
    for o in list(bpy.data.objects):
        if o.type=='MESH' and o.name.startswith(name+'_LOD'):bpy.data.objects.remove(o,do_unlink=True)
    for o in parts:o.hide_set(False)
    exports=[m.join_export(name+'_LOD'+str(i),parts,ratio) for i,ratio in enumerate([1,.44,.16])]
    export(name,root/'Assets/Art/Landmarks/Source',exports)
    for o in exports:o.hide_render=True;o.hide_set(True)
    bpy.ops.wm.save_as_mainfile(filepath=str(path))

(root/'Art/MaterialPipeline/SceneKit.asset.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('UNIFIED_SCENE_KIT_READY count='+str(len(report)),flush=True)
