"""Two complete geometry/UV/PBR samples, preserving current rigs and animation files."""
import bpy,math,sys,shutil,json
import numpy as np
from pathlib import Path
from mathutils import Vector,Quaternion
from mathutils.kdtree import KDTree
sys.path.insert(0,str(Path(__file__).parent))
from game_art import Model,REGIONS,point

root=Path(sys.argv[sys.argv.index('--')+1]).resolve()
art=root/'Art/CombatEvolution';(art/'Baselines').mkdir(parents=True,exist_ok=True)
report={}
anatomy='--anatomy' in sys.argv
if anatomy:
    from enemy_anatomy_detail import enrich,bake_relief

def extent(obj):
    lo=Vector(tuple(min(v.co[i] for v in obj.data.vertices) for i in range(3)))
    hi=Vector(tuple(max(v.co[i] for v in obj.data.vertices) for i in range(3)))
    return lo,hi,(lo+hi)*.5,hi-lo

def region(obj,name):
    lo,hi=REGIONS[name]
    for uv in obj.data.uv_layers.active.data:uv.uv.y=lo+(uv.uv.y%1)*(hi-lo)

def bevel(obj,width=.008):
    bpy.context.view_layer.objects.active=obj
    mod=obj.modifiers.new('Functional edge chamfer','BEVEL');mod.width=width;mod.segments=2
    bpy.ops.object.modifier_apply(modifier=mod.name)
    for face in obj.data.polygons:face.use_smooth=False

def panel(m,name,front,depth,bone,region_name='armor'):
    count=len(front);vertices=front+[(x,y,z-depth) for x,y,z in front]
    faces=[tuple(range(count)),tuple(reversed(range(count,2*count)))]
    faces.extend((i,(i+1)%count,(i+1)%count+count,i+count) for i in range(count))
    obj=m.mesh(name,vertices,faces,bone,region_name);bevel(obj);return obj

def surface_weights(source,obj):
    tree=KDTree(len(source.data.vertices))
    for v in source.data.vertices:tree.insert(v.co,v.index)
    tree.balance();obj.vertex_groups.clear()
    groups=[obj.vertex_groups.new(name=g.name) for g in source.vertex_groups]
    for v in obj.data.vertices:
        _,index,_=tree.find(v.co)
        for g in source.data.vertices[index].groups:groups[g.group].add([v.index],g.weight,'REPLACE')

def warrior(m,parts,rig):
    removed=[]
    for obj in parts:
        name=obj.name.lower();lo,hi,c,span=extent(obj)
        if name.startswith(('swept scythe','curved mandible','articulated knee collar')):removed.append(obj);continue
        if 'cranial armour' in name:
            for v in obj.data.vertices:
                t=(v.co.y-lo.y)/max(.01,span.y)
                v.co.x=c.x+(v.co.x-c.x)*(1-.15*t)
                v.co.z=c.z+(v.co.z-c.z)*.85
        if 'dorsal plate' in name:
            # The central keel and irregular rim are part of the shell itself.
            for v in obj.data.vertices:
                u=(v.co.x-c.x)/max(span.x*.5,.01);t=(v.co.y-lo.y)/max(span.y,.01)
                top=max(0,(v.co.z-c.z)/max(span.z,.01))
                v.co.z+=span.z*(.13*math.exp(-u*u*22)*math.sin(math.pi*t)+.035*math.sin(t*31+u*8))*top
            owner=obj.vertex_groups[0].name
            # Surface-following growth seams copy the shell's blended weights.
            for side in (-1,1):
                path=[]
                for i in range(13):
                    t=.12+i/12*.76;a=(.24 if side>0 else .76)*math.pi
                    w=math.sin(math.pi*t)**.55*span.x*.50
                    x=c.x+math.cos(a)*w
                    y=lo.y+t*span.y
                    nearest=min(obj.data.vertices,key=lambda v:(v.co.x-x)**2+(v.co.y-y)**2+max(0,c.z-v.co.z)*4)
                    path.append((nearest.co.x,nearest.co.z+.002,nearest.co.y))
                seam=m.tube('Embedded cuticle growth ridge',path,[.0045]*len(path),owner,'ochre',5)
                surface_weights(obj,seam)
        if 'compound eye' in name:
            for v in obj.data.vertices:
                delta=v.co-c;v.co=c+delta*Vector((1.05,1.1,1.05))
        if name.endswith('femur'):
            # Femur armour tapers into the actual knee, rather than a uniform tube.
            for v in obj.data.vertices:
                t=(v.co.z-lo.z)/max(span.z,.01)
                v.co.x=c.x+(v.co.x-c.x)*(.84+.16*math.sin(math.pi*t))
    for obj in removed:parts.remove(obj);bpy.data.objects.remove(obj,do_unlink=True)
    for side,suffix in [(-1,'L'),(1,'R')]:
        elbow=rig.data.bones['Forearm.'+suffix].head_local;p=Vector((elbow.x,elbow.z,elbow.y))
        path=[];radii=[]
        for i in range(19):
            t=i/18
            q=p+Vector((side*(.12*t-.27*t*t),.04*t+.39*t*t,.63*t-.08*t*t))
            path.append(tuple(q));radii.append(.11*(1-t)**.85+.002)
        blade=m.tube('Curved hardened raptorial blade',path,radii,'Forearm.'+suffix,'ochre',12)
        # Flatten the cutting section, retaining a broad connected elbow socket.
        for v in blade.data.vertices:
            row=v.index//13;center=point(path[min(row,18)]);t=min(row,18)/18
            v.co.x=center.x+(v.co.x-center.x)*(1-.58*math.sin(math.pi*t*.5))
        jaw=rig.data.bones['Jaw.'+suffix].head_local;p=Vector((jaw.x,jaw.z,jaw.y))
        path=[tuple(p+Vector((side*(.20*t-.32*t*t),-.026*math.sin(math.pi*t),.28*t))) for t in np.linspace(0,1,15)]
        m.tube('Hooked sclerotized mandible',path,[.05*(1-t)**.6+.001 for t in np.linspace(0,1,15)],'Jaw.'+suffix,'ochre',10)
        for i in range(3):
            start=p+Vector((side*.025,-.012,.06+i*.058))
            m.tube('Mandible biting denticle',[tuple(start),tuple(start+Vector((-side*.055,.01,.025)))],[.014,.001],'Jaw.'+suffix,'ochre',6)
    # Thoracic breathing slots sit along the side of the exoskeleton.
    for side in (-1,1):
        for i in range(4):
            p=(side*(.39-i*.012),.83,.17-i*.19)
            m.ball('Recessed thoracic spiracle',p,(.012,.036,.045),'Thorax' if 'Thorax' in rig.data.bones else 'Root','rubber',10,6)

def trooper(m,parts,rig):
    obsolete=('chest raised border','chamfered breastplate','sloped split chest armour','central sternum connector','robot fingers')
    for obj in list(parts):
        name=obj.name.lower()
        if name.startswith(obsolete):parts.remove(obj);bpy.data.objects.remove(obj,do_unlink=True);continue
        lo,hi,c,s=extent(obj)
        for v in obj.data.vertices:
            vertical=(v.co.z-lo.z)/max(s.z,.01);front=(v.co.y-lo.y)/max(s.y,.01)
            if name.startswith('load bearing torso'):
                v.co.x=c.x+(v.co.x-c.x)*(.67+.33*vertical)
            elif name.startswith('recessed skull'):
                v.co.x=c.x+(v.co.x-c.x)*(.70+.30*vertical)
                v.co.y=c.y+(v.co.y-c.y)*(.82+.18*vertical)
                v.co.z-=max(0,front-.4)*.035
            elif name.startswith('shoulder pauldron'):
                v.co.x=c.x+(v.co.x-c.x)*(.73+.27*vertical)
                v.co.y=c.y+(v.co.y-c.y)*(.78+.22*vertical)
                v.co.z+=.025*(1-front)
            elif name.startswith('forearm armour') or 'thigh armour' in name or 'shin armour' in name:
                v.co.x=c.x+(v.co.x-c.x)*(.60+.40*vertical)
                v.co.y=c.y+(v.co.y-c.y)*(.72+.28*vertical)
            elif name.endswith(' boot'):
                v.co.x=c.x+(v.co.x-c.x)*(1-.22*front)
                v.co.z=lo.z+(v.co.z-lo.z)*.72
            elif name.startswith('red optical lens'):
                v.co.z=c.z+(v.co.z-c.z)*.55
        obj.data.update()
    for side,suffix in [(-1,'L'),(1,'R')]:
        front=[(side*.018,1.435,.19),(side*.20,1.42,.19),(side*.257,1.30,.185),
            (side*.17,1.00,.228),(side*.018,1.025,.25)]
        panel(m,'Anatomically tapered chest shell',front,.035,'Chest')
        panel(m,'Recessed rib insert',[(side*.18,1.24,.19),(side*.26,1.27,.15),(side*.22,1.06,.16),(side*.15,1.04,.20)],.022,'Chest','steel')
        for i in range(3):m.box('Chest heat exchanger inset',(side*.105,1.335-i*.049,.231),(.11,.013,.008),'Chest','rubber',.002)
        p=rig.data.bones['Head Joint'].head_local;head=Vector((p.x,p.z,p.y))
        panel(m,'Sloped jaw cheek',[(side*.025,head.y-.07,head.z+.151),(side*.125,head.y-.045,head.z+.125),
            (side*.087,head.y-.135,head.z+.13),(side*.025,head.y-.145,head.z+.15)],.025,'Head Joint','armor')
        m.tube('Exposed jaw hinge',[(side*.118,head.y-.065,head.z+.1),(side*.143,head.y-.065,head.z+.1)],[.028,.028],'Head Joint','steel',12)
        for bone_name in ['Arm.'+suffix,'Leg.'+suffix+'.0.Lower']:
            bone=rig.data.bones[bone_name];p=Vector((bone.head_local.x,bone.head_local.z,bone.head_local.y))
            m.tube('Recessed servo hub',[tuple(p+Vector((side*.035,0,0))),tuple(p+Vector((side*.082,0,0)))],[.060,.048],bone_name,'steel',12)
        bone=rig.data.bones['Forearm.'+suffix];p=Vector((bone.head_local.x,bone.head_local.z,bone.head_local.y))
        for finger in range(3):
            a=p+Vector(((finger-1)*.035,-.14,.25));b=a+Vector((0,-.035,.048));c=b+Vector((0,.012,.035))
            m.tube('Articulated mechanical gripping digit',[tuple(a),tuple(b),tuple(c)],[.014,.013,.009],'Forearm.'+suffix,'steel',7)
        foot=rig.data.bones['Leg.'+suffix+'.0.Foot'].head_local;p=Vector((foot.x,foot.z,foot.y))
        for section in range(3):m.box('Segmented toe armour',tuple(p+Vector(((section-1)*.06,.055,.12))),(.052,.035,.12),'Leg.'+suffix+'.0.Foot','steel',.005)
        m.tube('Torso protected hydraulic line',[(side*.20,1.27,-.17),(side*.18,1.05,-.18),(side*.11,.93,-.10)],[.017,.017,.013],'Chest','rubber',8)

def save_image(image,path):
    image.filepath_raw=str(path);image.file_format='PNG';image.save()

def bake_surface(near,mat,folder):
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=12
    for obj in scene.objects:obj.hide_render=obj!=near
    near.hide_set(False);bpy.ops.object.select_all(action='DESELECT');near.select_set(True);bpy.context.view_layer.objects.active=near
    nodes=mat.node_tree.nodes;links=mat.node_tree.links
    uv=nodes.new('ShaderNodeUVMap');uv.uv_map='Atlas'
    for node in list(nodes):
        if node.type=='TEX_IMAGE':links.new(uv.outputs['UV'],node.inputs['Vector'])
    layer=near.data.uv_layers.new(name='SurfaceUV');near.data.uv_layers.active=layer
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62),island_margin=.008);bpy.ops.object.mode_set(mode='OBJECT')
    out=next(n for n in nodes if n.type=='OUTPUT_MATERIAL');original=out.inputs['Surface'].links[0].from_socket
    base=next(n for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith('Roster_BaseColor'))
    packed=next(n for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.name.startswith('Roster_MetallicSmoothness'))
    emission=nodes.new('ShaderNodeEmission');emission.inputs['Strength'].default_value=1
    target=nodes.new('ShaderNodeTexImage');nodes.active=target
    result={}
    def capture(name,kind,socket=None):
        image=bpy.data.images.new(name,width=2048,height=2048,alpha=True)
        image.colorspace_settings.name='sRGB' if name=='BaseColor' else 'Non-Color'
        target.image=image;nodes.active=target
        if socket is not None:links.new(socket,emission.inputs['Color']);links.new(emission.outputs[0],out.inputs['Surface'])
        else:links.new(original,out.inputs['Surface'])
        bpy.ops.object.bake(type=kind,margin=12,use_clear=True)
        pixels=np.empty(2048*2048*4,np.float32);image.pixels.foreach_get(pixels)
        result[name]=pixels.reshape(2048,2048,4)
        save_image(image,folder/(name+'.png'));bpy.data.images.remove(image)
    capture('BaseColor','EMIT',base.outputs['Color'])
    glow=nodes.new('ShaderNodeTexImage');glow.image=bpy.data.images.load(str(root/'Assets/Resources/Enemies/Roster/Surfaces/Roster_Emission.png'))
    links.new(uv.outputs['UV'],glow.inputs['Vector']);capture('Emission','EMIT',glow.outputs['Color'])
    split=nodes.new('ShaderNodeSeparateColor');links.new(packed.outputs['Color'],split.inputs[0])
    combine=nodes.new('ShaderNodeCombineXYZ');links.new(split.outputs['Red'],combine.inputs['X']);links.new(packed.outputs['Alpha'],combine.inputs['Z'])
    capture('PackedSource','EMIT',combine.outputs[0])
    source=result.pop('PackedSource');packed_image=bpy.data.images.new('MetallicSmoothness',width=2048,height=2048,alpha=True)
    packed_image.colorspace_settings.name='Non-Color';data=np.zeros_like(source);data[:,:,0]=source[:,:,0];data[:,:,3]=source[:,:,2]
    packed_image.pixels.foreach_set(data.ravel());save_image(packed_image,folder/'MetallicSmoothness.png');bpy.data.images.remove(packed_image)
    (folder/'PackedSource.png').unlink()
    capture('Normal','NORMAL');capture('Occlusion','AO')
    if anatomy:bake_relief(near,folder,capture)
    # UV0 must be the uniquely packed bake, including after FBX import.
    near.data.uv_layers.remove(near.data.uv_layers['Atlas']);near.data.uv_layers.active=near.data.uv_layers['SurfaceUV']
    links.new(original,out.inputs['Surface'])
    return result

for kind,refine in [('Warrior',warrior),('Trooper',trooper)]:
    source=root/f'Art/Enemies/{kind}/{kind}_Skeletal.blend';backup=art/'Baselines'/(kind+'.blend')
    if not backup.exists():shutil.copy2(source,backup)
    bpy.ops.wm.open_mainfile(filepath=str(backup));rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
    rest={b.name:(list(b.head_local),list(b.tail_local)) for b in rig.data.bones}
    rig.animation_data.action=None
    for bone in rig.pose.bones:bone.rotation_quaternion=Quaternion();bone.location=(0,0,0);bone.scale=(1,1,1)
    bpy.context.view_layer.update()
    collection=next(c for c in bpy.data.collections if c.name.startswith('01 - Editable'))
    parts=[o for o in collection.objects if o.type=='MESH']
    m=Model.__new__(Model);m.name=kind;m.parts=[];m.source=collection;m.rig=rig;m.mat=parts[0].data.materials[0]
    refine(m,parts,rig)
    if anatomy:enrich(m,parts,rig,kind)
    for obj in m.parts:
        obj.parent=rig;mod=obj.modifiers.new('Weighted skeleton','ARMATURE');mod.object=rig
    parts.extend(m.parts)
    for obj in list(bpy.data.objects):
        if obj.type=='MESH' and obj.name in (kind+'_LOD0',kind+'_LOD1'):bpy.data.objects.remove(obj,do_unlink=True)
    near=m.join_export(kind+'_LOD0',parts);folder=root/f'Assets/Resources/Enemies/Roster/{kind}/Surfaces';folder.mkdir(exist_ok=True)
    bake_surface(near,m.mat,folder)
    far=near.copy();far.data=near.data.copy();bpy.context.scene.collection.objects.link(far);far.name=kind+'_LOD1'
    bpy.context.view_layer.objects.active=far
    for mod in list(far.modifiers):far.modifiers.remove(mod)
    mod=far.modifiers.new('Distant silhouette','DECIMATE');mod.ratio=.27;bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=far.modifiers.new('Game triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=far.modifiers.new('Weighted skeleton','ARMATURE');mod.object=rig
    bpy.ops.object.select_all(action='DESELECT')
    for obj in (near,far,rig):obj.hide_set(False);obj.select_set(True)
    bpy.context.view_layer.objects.active=near
    bpy.ops.export_scene.fbx(filepath=str(root/f'Assets/Resources/Enemies/Roster/{kind}/{kind}.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH'},axis_forward='-Z',axis_up='Y',add_leaf_bones=False,bake_anim=False,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=False)
    for obj in parts:obj.hide_render=False
    near.hide_render=True;near.hide_set(True);far.hide_render=True;far.hide_set(True)
    assert rest=={b.name:(list(b.head_local),list(b.tail_local)) for b in rig.data.bones},'Skeleton changed'
    if bpy.data.actions.get('Idle'):rig.animation_data.action=bpy.data.actions['Idle']
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(source))
    report[kind]={'parts':len(parts),'addedParts':len(m.parts),'nearTriangles':len(near.data.polygons),'farTriangles':len(far.data.polygons),
        'bones':len(rest),'uniqueUV':True,'bakedPBR':5,'textureResolution':2048}
    print('QUALITY_SAMPLE_READY '+kind+' '+json.dumps(report[kind]),flush=True)
(art/'QualitySamples.asset.json').write_text(json.dumps(report,indent=2),encoding='utf8')
print('QUALITY_SAMPLES_COMPLETE models=2 uniqueUV=YES bakedPBR=10',flush=True)
