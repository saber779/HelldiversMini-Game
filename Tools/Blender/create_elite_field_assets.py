"""Five elite UV/PBR/sculpt-bake models and authored attack/charge clips.
Blender --background --python this_file -- PROJECT [kind ...]
"""
import sys, math, json, shutil
from pathlib import Path
import bpy, numpy as np
from mathutils import Vector, Quaternion, Euler
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model, point, REGIONS

ROOT=Path(sys.argv[sys.argv.index('--')+1]).resolve()
ART=ROOT/'Art/EliteField';ART.mkdir(exist_ok=True)
BASE=ART/'Baselines';BASE.mkdir(exist_ok=True)
KINDS=['Charger','Titan','BileSpewer','Hulk','AnnihilatorTank']
selected=sys.argv[sys.argv.index('--')+2:]
REPORT=ART/'EliteAssets.json'
report=json.loads(REPORT.read_text(encoding='utf8')) if REPORT.exists() else {}
bpy.context.preferences.filepaths.save_version=0

def smooth(t):t=max(0,min(1,t));return t*t*(3-2*t)
def bell(t,a,b,c):return smooth((t-a)/max(.001,b-a))*(1-smooth((t-b)/max(.001,c-b)))
def yup(v):return (v.x,v.z,v.y)
def extent(obj):
    lo=Vector([min(v.co[k] for v in obj.data.vertices) for k in range(3)])
    hi=Vector([max(v.co[k] for v in obj.data.vertices) for k in range(3)])
    return lo,hi,(lo+hi)*.5,hi-lo
def bind(obj,rig):
    obj.parent=rig;mod=obj.modifiers.new('Retained skeleton','ARMATURE');mod.object=rig
def restore(rig):
    rig.animation_data_create();rig.animation_data.action=None
    for bone in rig.pose.bones:bone.rotation_mode='QUATERNION';bone.rotation_quaternion=Quaternion();bone.location=(0,0,0);bone.scale=(1,1,1)
    bpy.context.view_layer.update()

def sculpt_form(base,rig,kind):
    # Change the actual silhouette, with material boundaries and joint sockets
    # retained. Broad planar tapers avoid simply decorating a rectangular block.
    tags=np.full(len(base.data.vertices),.15,np.float32)
    for loop in base.data.loops:tags[loop.vertex_index]=base.data.uv_layers['Atlas'].data[loop.index].uv.y
    groups={g.index:g.name for g in base.vertex_groups};bounds={}
    for vertex in base.data.vertices:
        if not vertex.groups:continue
        name=groups[max(vertex.groups,key=lambda g:g.weight).group]
        if name not in bounds:bounds[name]=[vertex.co.copy(),vertex.co.copy()]
        else:
            for axis in range(3):bounds[name][0][axis]=min(bounds[name][0][axis],vertex.co[axis]);bounds[name][1][axis]=max(bounds[name][1][axis],vertex.co[axis])
    organic=kind in ('Charger','Titan','BileSpewer');changed=0
    for vertex in base.data.vertices:
        if not vertex.groups:continue
        name=groups[max(vertex.groups,key=lambda g:g.weight).group];tag=tags[vertex.index]
        armor=.03<tag<.31;shell=.58<tag<.83
        if organic and not shell or not organic and not armor:continue
        lo,hi=bounds[name];span=hi-lo;center=(lo+hi)*.5;p=vertex.co.copy();z=max(0,min(1,(p.z-lo.z)/max(.01,span.z)))
        if organic and name in ('Thorax','Abdomen.01','Abdomen.02','Head Joint'):
            front=max(0,min(1,(p.y-lo.y)/max(.01,span.y)))
            if name=='Head Joint':
                p.x=center.x+(p.x-center.x)*(1-.25*front)
                p.z=center.z+(p.z-center.z)*(.86 if kind=='Charger' else .92)
            else:
                p.x=center.x+(p.x-center.x)*(.88+.12*math.sin(math.pi*front))
                if z>.55:p.z-=span.z*(z-.55)*.10
                if kind=='Titan':p.z+=span.z*.04*math.sin(front*math.pi)*max(0,1-abs((p.x-center.x)/max(.01,span.x*.5)))
        elif kind=='Hulk' and name in ('Chest','Spine','Pelvis','Head Joint'):
            if name=='Chest':
                taper=.76+.24*min(1,z/.72)
                p.x=center.x+(p.x-center.x)*taper
                if z>.80:p.y=center.y+(p.y-center.y)*(1-(z-.8)*1.0)
            elif name=='Pelvis':p.x=center.x+(p.x-center.x)*(.78+.22*z)
            elif name=='Head Joint':p.x=center.x+(p.x-center.x)*(.66+.34*z)
        elif kind=='AnnihilatorTank' and name in ('Root','Turret Joint'):
            ux=abs((p.x-center.x)/max(.01,span.x*.5));uy=abs((p.y-center.y)/max(.01,span.y*.5))
            # Rounded/chamfered rectangle projection, plus a sloped turret skirt.
            if ux+uy>1.30:
                shrink=1-(ux+uy-1.30)*.20
                p.x=center.x+(p.x-center.x)*shrink;p.y=center.y+(p.y-center.y)*shrink
            if name=='Turret Joint':
                p.x=center.x+(p.x-center.x)*(1-z*.16)
                p.y=center.y+(p.y-center.y)*(1-z*.12)
        if (vertex.co-p).length>.00001:changed+=1
        vertex.co=p
    base.data.update();return changed

def geometry(m,base,rig,kind):
    organic=kind in ('Charger','Titan','BileSpewer')
    # Derive every attachment from the real skeletal model, at its current scale.
    for bone in rig.data.bones:
        if organic and (bone.name.endswith('.Lower') or bone.name=='Head Joint'):
            a=bone.head_local;b=bone.tail_local;length=bone.length
            if length<.09:continue
            scale=min(.10,max(.025,length*.065))
            for band in range(3):
                p=a.lerp(b,.12+band*.10)
                axis=(b-a).normalized();u=axis.cross(Vector((0,0,1)))
                if u.length<.01:u=axis.cross(Vector((0,1,0)))
                u.normalize();v=axis.cross(u).normalized()
                path=[yup(p+(u*math.cos(t)+v*math.sin(t))*scale) for t in np.linspace(0,math.tau,17)]
                m.tube('Layered arthrodial rim',path,[scale*.12]*17,bone.name,'tissue',6)
        elif not organic and bone.name.startswith(('Arm.','Forearm.','Barrel Recoil')):
            a=bone.head_local;b=bone.tail_local;length=bone.length
            if length<.1:continue
            r=max(.018,min(.085,length*.07));side=-1 if a.x<0 else 1
            offset=Vector((side*r*2,0,0))
            m.tube('Shielded hydraulic return line',[yup(a+offset),yup(a.lerp(b,.3)+offset*1.25),yup(a.lerp(b,.8)+offset)],
                [r*.36]*3,bone.name,'rubber',10)
    # Ridges follow actual vertices and inherit their exact blended bone weights.
    from mathutils.kdtree import KDTree
    tree=KDTree(len(base.data.vertices))
    for v in base.data.vertices:tree.insert(v.co,v.index)
    tree.balance()
    lo,hi,center,span=extent(base)
    upper='Thorax' if organic else 'Turret Joint' if kind=='AnnihilatorTank' else 'Chest'
    if upper not in rig.data.bones:upper='Root'
    for side in (-1,1):
        for row in range(4 if organic else 3):
            p=center+Vector((side*span.x*.22,span.y*(.20-row*.12),span.z*.18))
            nearest,index,_=tree.find(p);vertex=base.data.vertices[index]
            # Small lip/growth bump lies directly over the retained shell surface.
            normal=vertex.normal.copy();anchor=nearest+normal*.002
            size=max(.018,min(.11,span.magnitude*.012))
            detail=m.ball('Embedded cuticle boss' if organic else 'Recessed hull fixing',yup(anchor),
                (size,size*.40,size*.8),upper,'ochre' if organic else 'steel',12,6)
            detail.vertex_groups.clear()
            for g in vertex.groups:
                group=detail.vertex_groups.new(name=base.vertex_groups[g.group].name)
                group.add(list(range(len(detail.data.vertices))),g.weight,'REPLACE')
    if kind=='AnnihilatorTank':
        for side in (-1,1):
            for i in range(6):
                # Deck grilles, low-profile lifting points and service hatches.
                p=(side*span.x*.23,lo.z+span.z*.43,center.y-span.y*.19+i*span.y*.035)
                m.box('Recessed deck exhaust slat',p,(span.x*.20,.025,span.y*.017),'Root','rubber',.004)
            for z in (-.15,.12):
                p=(side*span.x*.25,lo.z+span.z*.44,center.y+span.y*z)
                m.box('Hull service hatch',p,(span.x*.19,.035,span.y*.17),'Root','armor',.015)
    return len(m.parts)

def image_save(image,path):image.filepath_raw=str(path);image.file_format='PNG';image.save()
def bake(near,material,folder,kind):
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=12
    for obj in scene.objects:obj.hide_render=obj!=near
    for mod in list(near.modifiers):near.modifiers.remove(mod)
    near.hide_set(False);bpy.ops.object.select_all(action='DESELECT');near.select_set(True);bpy.context.view_layer.objects.active=near
    # Copy the current atlas material so the editable source parts retain UV0.
    mat=material.copy();near.data.materials.clear();near.data.materials.append(mat)
    nodes=mat.node_tree.nodes;links=mat.node_tree.links
    uv=nodes.new('ShaderNodeUVMap');uv.uv_map='Atlas'
    for node in list(nodes):
        if node.type=='TEX_IMAGE':links.new(uv.outputs['UV'],node.inputs['Vector'])
    layer=near.data.uv_layers.new(name='SurfaceUV');near.data.uv_layers.active=layer
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.006);bpy.ops.object.mode_set(mode='OBJECT')
    out=next(n for n in nodes if n.type=='OUTPUT_MATERIAL');original=out.inputs['Surface'].links[0].from_socket
    base=next(n for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith('Roster_BaseColor'))
    packed=next(n for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith('Roster_MetallicSmoothness'))
    emission=nodes.new('ShaderNodeEmission');emission.inputs['Strength'].default_value=1
    target=nodes.new('ShaderNodeTexImage');nodes.active=target
    generated={}
    def capture(name,mode,socket=None):
        image=bpy.data.images.new(kind+'_'+name,width=2048,height=2048,alpha=True)
        image.colorspace_settings.name='sRGB' if name in ('BaseColor','Emission') else 'Non-Color'
        target.image=image;nodes.active=target
        if socket is not None:links.new(socket,emission.inputs['Color']);links.new(emission.outputs[0],out.inputs['Surface'])
        else:links.new(original,out.inputs['Surface'])
        bpy.ops.object.bake(type=mode,margin=12,use_clear=True)
        pixels=np.empty(2048*2048*4,np.float32);image.pixels.foreach_get(pixels)
        generated[name]=pixels.reshape(2048,2048,4)
        image_save(image,folder/(name+'.png'));bpy.data.images.remove(image)
    capture('BaseColor','EMIT',base.outputs['Color'])
    glow=nodes.new('ShaderNodeTexImage');glow.image=bpy.data.images.load(str(ROOT/'Assets/Resources/Enemies/Roster/Surfaces/Roster_Emission.png'))
    links.new(uv.outputs['UV'],glow.inputs['Vector']);capture('Emission','EMIT',glow.outputs['Color'])
    split=nodes.new('ShaderNodeSeparateColor');links.new(packed.outputs['Color'],split.inputs[0])
    combine=nodes.new('ShaderNodeCombineXYZ');links.new(split.outputs['Red'],combine.inputs['X']);links.new(packed.outputs['Alpha'],combine.inputs['Z'])
    capture('Packed','EMIT',combine.outputs[0]);source=generated.pop('Packed');data=np.zeros_like(source);data[:,:,0]=source[:,:,0];data[:,:,3]=source[:,:,2]
    # Each species has a different cuticle / coating response while preserving
    # isolated steel, optic and living-tissue regions from its source atlas.
    data[:,:,3]=np.clip(data[:,:,3]*(.90 if kind=='Charger' else 1.05 if kind=='BileSpewer' else .96),.03,.85)
    packedImage=bpy.data.images.new(kind+'_Metallic',width=2048,height=2048,alpha=True);packedImage.colorspace_settings.name='Non-Color'
    packedImage.pixels.foreach_set(data.ravel());image_save(packedImage,folder/'MetallicSmoothness.png');bpy.data.images.remove(packedImage);(folder/'Packed.png').unlink()
    capture('Occlusion','AO')
    high=near.copy();high.data=near.data.copy();scene.collection.objects.link(high);high.name=kind+' Dense sculpt source'
    bpy.context.view_layer.objects.active=high
    sub=high.modifiers.new('Dense authoring topology','SUBSURF');sub.subdivision_type='SIMPLE';sub.levels=2;bpy.ops.object.modifier_apply(modifier=sub.name)
    tags=np.full(len(high.data.vertices),.15,np.float32)
    for loop in high.data.loops:tags[loop.vertex_index]=high.data.uv_layers['Atlas'].data[loop.index].uv.y
    normals=[v.normal.copy() for v in high.data.vertices];organic=kind in ('Charger','Titan','BileSpewer')
    lo,hi,_,span=extent(high);scale=max(.5,span.magnitude/5)
    for vertex,normal in zip(high.data.vertices,normals):
        p=vertex.co;tag=tags[vertex.index]
        shell=.58<tag<.83;armor=.03<tag<.44;tissue=.845<tag<.91
        amount=0
        if organic and shell:
            ridge=math.sin(p.y*51/scale+math.sin(p.x*21/scale)*2+p.z*9)
            pores=math.sin(p.x*149/scale)*math.sin(p.y*173/scale)
            amount=(.0017*ridge+.0005*pores)*scale
        elif organic and tissue:amount=.0025*scale*math.sin(p.y*60/scale+p.x*7)
        elif not organic and armor:amount=scale*(.00035*math.sin(p.x*110/scale+p.y*9)+.0007*math.sin(p.x*31/scale)*math.sin(p.z*37/scale))
        vertex.co+=normal*amount
    high.data.update();high.hide_render=False;high.hide_set(False)
    bpy.ops.object.select_all(action='DESELECT');near.select_set(True);high.select_set(True);bpy.context.view_layer.objects.active=near
    scene.render.bake.use_selected_to_active=True;scene.render.bake.cage_extrusion=.018*scale;scene.render.bake.max_ray_distance=.06*scale
    capture('Normal','NORMAL');scene.render.bake.use_selected_to_active=False
    high.hide_set(True);high.hide_render=True
    near.data.uv_layers.remove(near.data.uv_layers['Atlas']);near.data.uv_layers.active=near.data.uv_layers['SurfaceUV']
    links.new(original,out.inputs['Surface'])
    triangles=sum(len(face.vertices)-2 for face in high.data.polygons)
    print('ELITE_SCULPT_BAKE_READY',kind,'sourceTriangles',triangles,'maps',5,flush=True)
    return triangles

def rotate(rig,name,angles):
    pb=rig.pose.bones.get(name)
    if pb is None:return
    delta=Euler(tuple(math.radians(a) for a in (-angles[0],-angles[2],-angles[1])),'XYZ').to_quaternion()
    basis=pb.bone.matrix_local.to_quaternion();pb.rotation_quaternion=basis.inverted()@delta@basis

def actions(rig,kind):
    labels=['Attack']+(['Special'] if kind in ('Charger','Titan','Hulk') else [])
    for label in labels:
        restore(rig);old=bpy.data.actions.get(label)
        if old:bpy.data.actions.remove(old)
        duration=1.0 if label=='Attack' else 2.2;frames=round(duration*60)
        bpy.context.scene.render.fps=60
        for frame in range(frames+1):
            t=frame/frames;bpy.context.scene.frame_set(frame+1)
            for pb in rig.pose.bones:pb.rotation_quaternion=Quaternion()
            anticipation=bell(t,0,.35,.64);strike=bell(t,.42,.64,.96);settle=bell(t,.64,.82,1)
            if label=='Special':
                brace=smooth(t/.34)*(1-smooth((t-.70)/.30));release=bell(t,.66,.76,1)
                rotate(rig,'Thorax',(-14*brace+8*release,0,0));rotate(rig,'Head Joint',(-18*brace+9*release,0,0))
                rotate(rig,'Abdomen.01',(7*brace-5*release,0,0));rotate(rig,'Abdomen.02',(4*brace,0,0))
                rotate(rig,'Chest',(10*brace-7*release,0,0));rotate(rig,'Spine',(5*brace,0,0))
                for side,suffix in [(-1,'L'),(1,'R')]:
                    rotate(rig,'Arm.'+suffix,(-27*brace+12*release,side*8*brace,side*-5*brace))
                    rotate(rig,'Forearm.'+suffix,(-18*brace+6*release,0,0))
            elif kind=='Charger':
                rotate(rig,'Thorax',(-11*anticipation+14*strike-2*settle,0,0));rotate(rig,'Head Joint',(-21*anticipation+29*strike,0,0))
                rotate(rig,'Abdomen.01',(5*anticipation-7*strike,0,0))
            elif kind in ('Titan','BileSpewer'):
                rotate(rig,'Thorax',(-9*anticipation-6*strike+3*settle,0,0));rotate(rig,'Head Joint',(-15*anticipation+9*strike-2*settle,0,0))
                rotate(rig,'Abdomen.01',(7*anticipation-10*strike+3*settle,0,0));rotate(rig,'Abdomen.02',(4*anticipation-7*strike,0,0))
            elif kind=='Hulk':
                rotate(rig,'Pelvis',(3*anticipation-2*strike,0,0));rotate(rig,'Spine',(-4*anticipation+7*strike,0,0))
                rotate(rig,'Chest',(-7*anticipation+11*strike-3*settle,-3*anticipation+4*strike,0))
                rotate(rig,'Arm.R',(-17*anticipation+10*strike,4*anticipation,0));rotate(rig,'Forearm.R',(-11*anticipation+9*strike,0,0))
                rotate(rig,'Arm.L',(-9*anticipation+7*strike,-5*anticipation,0));rotate(rig,'Head Joint',(-4*anticipation+6*strike,0,0))
            else:
                rotate(rig,'Turret Joint',(-2*anticipation+4*strike-1*settle,0,0));rotate(rig,'Barrel Recoil',(-4*strike+1.2*settle,0,0))
            if label=='Attack' and kind in ('Charger','Titan','BileSpewer'):
                for side,suffix in [(-1,'L'),(1,'R')]:rotate(rig,'Jaw.'+suffix,(-3*anticipation,side*(20*anticipation+15*strike),0))
            for pb in rig.pose.bones:
                if pb.name!='Root' and not pb.name.startswith(('Leg.','Wheel.')):pb.keyframe_insert('rotation_quaternion',frame=frame+1,group=pb.name)
        action=rig.animation_data.action;action.name=label;action.use_fake_user=True
        bpy.context.scene.frame_start=1;bpy.context.scene.frame_end=frames+1
        folder=ROOT/f'Assets/Animations/Enemies/Source/{kind}';folder.mkdir(exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT');rig.hide_set(False);rig.select_set(True);bpy.context.view_layer.objects.active=rig
        bpy.ops.export_scene.fbx(filepath=str(folder/(label+'.fbx')),use_selection=True,object_types={'ARMATURE'},axis_forward='-Z',axis_up='Y',
            add_leaf_bones=False,bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_simplify_factor=0,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS')
    return labels

for kind in KINDS:
    if selected and kind not in selected:continue
    source=ROOT/f'Art/Enemies/{kind}/{kind}_Skeletal.blend';backup=BASE/(kind+'.blend')
    if not backup.exists():shutil.copy2(source,backup)
    bpy.ops.wm.open_mainfile(filepath=str(backup));rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    rest={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones};restore(rig)
    old=bpy.data.objects[kind+'_LOD0'];base=old.copy();base.data=old.data.copy();bpy.context.scene.collection.objects.link(base);base.name='Elite original game skin'
    base.hide_set(False)
    sculpted=sculpt_form(base,rig,kind)
    collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    m=Model.__new__(Model);m.name=kind;m.rig=rig;m.source=collection;m.parts=[];m.mat=base.data.materials[0]
    geometry(m,base,rig,kind)
    for obj in m.parts:bind(obj,rig)
    for obj in list(bpy.data.objects):
        if obj.name in (kind+'_LOD0',kind+'_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
    near=m.join_export(kind+'_LOD0',[base]+m.parts)
    folder=ROOT/f'Assets/Resources/Enemies/Roster/{kind}/Surfaces';folder.mkdir(exist_ok=True)
    highTriangles=bake(near,m.mat,folder,kind);bind(near,rig)
    far=near.copy();far.data=near.data.copy();bpy.context.scene.collection.objects.link(far);far.name=kind+'_LOD1';far.hide_set(False)
    bpy.context.view_layer.objects.active=far
    for mod in list(far.modifiers):far.modifiers.remove(mod)
    mod=far.modifiers.new('Distant silhouette','DECIMATE');mod.ratio=.26;bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=far.modifiers.new('Game triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name);bind(far,rig)
    restore(rig);bpy.ops.object.select_all(action='DESELECT')
    for obj in (near,far,rig):obj.hide_set(False);obj.select_set(True)
    bpy.context.view_layer.objects.active=near
    bpy.ops.export_scene.fbx(filepath=str(ROOT/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
    labels=actions(rig,kind)
    assert rest=={b.name:tuple(b.head_local)+tuple(b.tail_local) for b in rig.data.bones},'Changed skeleton '+kind
    restore(rig)
    for obj in (far,base):obj.hide_render=True;obj.hide_set(True)
    near.hide_render=False;near.hide_set(False)
    preview=bpy.data.materials.new(kind+' Dedicated PBR');preview.use_nodes=True
    nodes=preview.node_tree.nodes;links=preview.node_tree.links;bsdf=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    color=nodes.new('ShaderNodeTexImage');color.image=bpy.data.images.load(str(folder/'BaseColor.png'));links.new(color.outputs['Color'],bsdf.inputs['Base Color'])
    normal=nodes.new('ShaderNodeTexImage');normal.image=bpy.data.images.load(str(folder/'Normal.png'));normal.image.colorspace_settings.name='Non-Color'
    nm=nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=.65;links.new(normal.outputs['Color'],nm.inputs['Color']);links.new(nm.outputs['Normal'],bsdf.inputs['Normal'])
    packed=nodes.new('ShaderNodeTexImage');packed.image=bpy.data.images.load(str(folder/'MetallicSmoothness.png'));packed.image.colorspace_settings.name='Non-Color'
    channels=nodes.new('ShaderNodeSeparateColor');links.new(packed.outputs['Color'],channels.inputs[0]);links.new(channels.outputs['Red'],bsdf.inputs['Metallic'])
    rough=nodes.new('ShaderNodeMath');rough.operation='SUBTRACT';rough.inputs[0].default_value=1;links.new(packed.outputs['Alpha'],rough.inputs[1]);links.new(rough.outputs[0],bsdf.inputs['Roughness'])
    near.data.materials.clear();near.data.materials.append(preview)
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(source))
    report[kind]={'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),'sculptTriangles':highTriangles,
        'bonesPreserved':len(rest),'sculptedSilhouetteVertices':sculpted,'detailParts':len(m.parts),'maps':5,'resolution':2048,'uniqueUV':True,'authoredActions':labels}
    REPORT.write_text(json.dumps(report,indent=2),encoding='utf8')
    print('ELITE_FIELD_ASSET_PASS',kind,json.dumps(report[kind]),flush=True)
print('ELITE_FIELD_ART_COMPLETE',flush=True)
